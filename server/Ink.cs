using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 0.9 annotation and whiteboard. Everyone in the meeting can draw over what the room screen shows, or on a plain
/// whiteboard, from the touch panel, a laptop or phone (room code), the web console, or the room's touch screen.
/// The drawing is kept here (pages of strokes) and drawn by the engine over the main wall; drawing pages show the
/// room picture without the drawing and draw the strokes themselves. Pages can be saved as a picture or a PDF and
/// downloaded with a QR code. End meeting clears it.
///
/// Positions are 0..1 of the main wall; widths are fractions of the wall height.
/// Client → server (/ws/ink): {op:"begin",id,tool,color,width,p:[x,y]} {op:"pts",id,p,replace} {op:"text",id,p,text,color,width}
///   {op:"erase",p,r} {op:"undo"} {op:"clear"} {op:"board",on,bg} {op:"page",n} {op:"newpage"} {op:"delpage"} {op:"lock",on}
///   {op:"save",fmt:"jpg"|"pdf"} {op:"screen",tool,color,width}
/// Server → client: {type:"state",...} {type:"add",stroke} {type:"pts",id,p,replace} {type:"del",ids} {type:"saved",url,name} {type:"error",text}
/// </summary>
public class Ink
{
    public class Stroke
    {
        public string Id { get; set; } = "";
        public string Tool { get; set; } = "pen";
        public string Color { get; set; } = "#e5484d";
        public double Width { get; set; } = 0.004;
        public List<double> P { get; set; } = new();
        public string? Text { get; set; }
        [System.Text.Json.Serialization.JsonIgnore] public string Owner { get; set; } = "";
    }
    sealed class Client
    {
        public required Room.Peer Peer;
        public required string Id, Name, Color, Ticket;
        public bool Host;
    }

    static readonly string[] Palette = { "#e5484d", "#3d63f0", "#16a34a", "#f59e0b", "#8b5cf6", "#ec4899", "#0ea5e9", "#111827" };
    static readonly HashSet<string> Tools = new() { "pen", "hl", "line", "arrow", "rect", "ellipse", "text" };
    const int MaxStrokes = 3000, MaxPoints = 6000, MaxPages = 30;

    readonly Store _store;
    readonly EngineLink _link;
    readonly object _lock = new();
    readonly List<List<Stroke>> _pages = new() { new() };
    int _page;
    bool _board, _locked;
    string _bg = "#ffffff";
    readonly ConcurrentDictionary<string, Client> _clients = new();
    readonly Dictionary<uint, string> _touch = new();          // room screen pointer id -> stroke id
    (string tool, string color, double width) _screen = ("pen", "#e5484d", 0.004);
    int _seq;
    readonly ConcurrentDictionary<string, (string path, DateTime until)> _saved = new();

    public Ink(Store store, EngineLink link, Room room)
    {
        _store = store; _link = link;
        link.HelloReceived += () => SendEngine();
        link.InkInput += OnTouch;
        room.Ended += () => { Reset(); return Task.CompletedTask; };
        store.Changed += what => { if (what is "settings" or "all") SendEngine(); };
        Directory.CreateDirectory(SavedDir);
        foreach (var d in Directory.GetDirectories(SavedDir)) try { if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddDays(-1)) Directory.Delete(d, true); } catch { }
    }

    string SavedDir => Path.Combine(_store.DataDir, "saved");
    List<Stroke> Cur => _pages[_page];
    public bool Active { get { lock (_lock) return _board || _pages.Any(p => p.Count > 0); } }
    public object Summary() { lock (_lock) return new { board = _board, pages = _pages.Count, page = _page + 1, strokes = Cur.Count, people = _clients.Count, locked = _locked }; }

    // ---------- engine ----------
    void SendEngine()
    {
        object msg;
        lock (_lock) msg = new { type = "ink", board = _board, bg = _bg, input = _store.Settings.RoomTouchInk, strokes = Cur.Select(EngineStroke).ToList() };
        _link.Send(msg);
    }
    static object EngineStroke(Stroke s) => new { id = s.Id, tool = s.Tool, color = s.Color, width = s.Width, p = s.P, text = s.Text };

    // ---------- clients ----------
    async Task Broadcast(object msg, Client? except = null)
    {
        foreach (var c in _clients.Values) if (c != except) await c.Peer.Post(msg);
    }
    object State(Client c)
    {
        lock (_lock) return new
        {
            type = "state", page = _page + 1, pages = _pages.Count, board = _board, bg = _bg, locked = _locked,
            aspect = _store.Wall.Cols * _store.Wall.Dw / (double)Math.Max(1, _store.Wall.Rows * _store.Wall.Dh),
            room = _store.Settings.RoomName, touchScreen = _store.Settings.RoomTouchInk,
            strokes = Cur.Select(EngineStroke).ToList(), people = _clients.Count,
            you = new { id = c.Id, name = c.Name, color = c.Color, host = c.Host, canDraw = c.Host || !_locked }, ticket = c.Ticket
        };
    }
    async Task StateAll() { foreach (var c in _clients.Values) await c.Peer.Post(State(c)); }

    public string? SnapTicketOk(string? t) => t != null && _clients.Values.Any(c => c.Ticket == t) ? t : null;

    public async Task Serve(WebSocket ws, string name, bool host, CancellationToken ct)
    {
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        var c = new Client
        {
            Peer = new Room.Peer { Ws = ws }, Id = id, Name = string.IsNullOrWhiteSpace(name) ? (host ? "Host" : "Guest") : name.Trim()[..Math.Min(30, name.Trim().Length)],
            Color = Palette[Interlocked.Increment(ref _seq) % Palette.Length], Ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), Host = host
        };
        _clients[id] = c;
        await c.Peer.Post(State(c));
        await Broadcast(new { type = "people", people = _clients.Count }, c);
        try
        {
            await foreach (var raw in Room.Messages(ws, ct))
            {
                if (raw.Length > 200_000) continue;
                JsonNode? m; try { m = JsonNode.Parse(raw); } catch { continue; }
                try { await Handle(c, m!); } catch (Exception e) { await c.Peer.Post(new { type = "error", text = e.Message }); }
            }
        }
        finally
        {
            _clients.TryRemove(id, out _);
            await Broadcast(new { type = "people", people = _clients.Count });
        }
    }

    static List<double> Pts(JsonNode? n, int max)
    {
        var l = new List<double>();
        if (n is JsonArray a) foreach (var v in a) { if (l.Count >= max * 2) break; if (v is JsonValue jv && jv.TryGetValue<double>(out var d) && double.IsFinite(d)) l.Add(Math.Round(Math.Clamp(d, -0.05, 1.05), 4)); }
        if (l.Count % 2 == 1) l.RemoveAt(l.Count - 1);
        return l;
    }
    static string Col(string? c) => c != null && System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$") ? c : "#e5484d";

    async Task Handle(Client c, JsonNode m)
    {
        var op = (string?)m["op"];
        bool can; lock (_lock) can = c.Host || !_locked;
        string Sid() => c.Id + ":" + ((string?)m["id"] ?? "")[..Math.Min(20, ((string?)m["id"] ?? "").Length)];
        switch (op)
        {
            case "begin" when can:
            case "text" when can:
            {
                var s = new Stroke { Id = Sid(), Tool = op == "text" ? "text" : Tools.Contains((string?)m["tool"] ?? "") ? (string)m["tool"]! : "pen",
                    Color = Col((string?)m["color"]), Width = Math.Clamp((double?)m["width"] ?? 0.004, 0.0005, 0.2), P = Pts(m["p"], 1), Owner = c.Id,
                    Text = op == "text" ? ((string?)m["text"] ?? "")[..Math.Min(200, ((string?)m["text"] ?? "").Length)] : null };
                if (s.P.Count < 2 || (op == "text" && string.IsNullOrWhiteSpace(s.Text))) return;
                lock (_lock) { if (Cur.Count >= MaxStrokes) throw new InvalidOperationException("This page is full. Start a new page."); Cur.RemoveAll(x => x.Id == s.Id); Cur.Add(s); }
                _link.Send(new { type = "inkadd", stroke = EngineStroke(s) });
                await Broadcast(new { type = "add", stroke = EngineStroke(s) }, c);
                break;
            }
            case "pts" when can:
            {
                var sid = Sid(); var p = Pts(m["p"], MaxPoints); var replace = (bool?)m["replace"] ?? false;
                lock (_lock)
                {
                    var s = Cur.LastOrDefault(x => x.Id == sid); if (s == null) return;
                    if (replace) s.P = p; else if (s.P.Count / 2 + p.Count / 2 <= MaxPoints) s.P.AddRange(p); else return;
                }
                _link.Send(new { type = "inkpts", id = sid, p, replace });
                await Broadcast(new { type = "pts", id = sid, p, replace }, c);
                break;
            }
            case "erase" when can:
            {
                var p = Pts(m["p"], 1); if (p.Count < 2) return;
                var r = Math.Clamp((double?)m["r"] ?? 0.02, 0.003, 0.2); var aspect = _store.Wall.Cols * _store.Wall.Dw / (double)Math.Max(1, _store.Wall.Rows * _store.Wall.Dh);
                List<string> gone;
                lock (_lock)
                {
                    bool Near(Stroke s)
                    {
                        if (s.Tool is "line" or "arrow" or "rect" or "ellipse" && s.P.Count >= 4)
                        {   // shapes: near any edge point sampled along the outline
                            double x1 = s.P[0], y1 = s.P[1], x2 = s.P[^2], y2 = s.P[^1];
                            for (int i = 0; i <= 24; i++)
                            {
                                double t = i / 24.0, x, y;
                                if (s.Tool is "line" or "arrow") { x = x1 + (x2 - x1) * t; y = y1 + (y2 - y1) * t; }
                                else if (s.Tool == "ellipse") { var a = t * Math.PI * 2; x = (x1 + x2) / 2 + Math.Cos(a) * (x2 - x1) / 2; y = (y1 + y2) / 2 + Math.Sin(a) * (y2 - y1) / 2; }
                                else { var q = t * 4; var k = (int)Math.Min(3, q); var f = q - k; (x, y) = k switch { 0 => (x1 + (x2 - x1) * f, y1), 1 => (x2, y1 + (y2 - y1) * f), 2 => (x2 - (x2 - x1) * f, y2), _ => (x1, y2 - (y2 - y1) * f) }; }
                                if (Math.Pow((x - p[0]) * aspect, 2) + Math.Pow(y - p[1], 2) < r * r) return true;
                            }
                            return false;
                        }
                        for (int i = 0; i + 1 < s.P.Count; i += 2)
                            if (Math.Pow((s.P[i] - p[0]) * aspect, 2) + Math.Pow(s.P[i + 1] - p[1], 2) < r * r) return true;
                        return false;
                    }
                    gone = Cur.Where(s => (c.Host || s.Owner == c.Id || !_locked) && Near(s)).Select(s => s.Id).ToList();
                    Cur.RemoveAll(s => gone.Contains(s.Id));
                }
                if (gone.Count == 0) return;
                _link.Send(new { type = "inkdel", ids = gone });
                await Broadcast(new { type = "del", ids = gone });
                break;
            }
            case "undo" when can:
            {
                string? last;
                lock (_lock) { last = Cur.LastOrDefault(s => s.Owner == c.Id)?.Id; if (last != null) Cur.RemoveAll(s => s.Id == last); }
                if (last == null) return;
                _link.Send(new { type = "inkdel", ids = new[] { last } });
                await Broadcast(new { type = "del", ids = new[] { last } });
                break;
            }
            case "clear" when can:
                lock (_lock) Cur.Clear();
                SendEngine(); await StateAll();
                Log(c, $"Cleared page {_page + 1} of the drawing");
                break;
            case "board" when can:
                lock (_lock) { _board = (bool?)m["on"] ?? !_board; if ((string?)m["bg"] is "#ffffff" or "#1b1f27" or "#0f3d2e") _bg = (string)m["bg"]!; }
                SendEngine(); await StateAll();
                Log(c, _board ? "Whiteboard on" : "Whiteboard off");
                break;
            case "page" when can:
                lock (_lock) _page = Math.Clamp(((int?)m["n"] ?? 1) - 1, 0, _pages.Count - 1);
                SendEngine(); await StateAll();
                break;
            case "newpage" when can:
                lock (_lock) { if (_pages.Count >= MaxPages) throw new InvalidOperationException($"Up to {MaxPages} pages."); _pages.Insert(_page + 1, new()); _page++; }
                SendEngine(); await StateAll();
                break;
            case "delpage" when can:
                lock (_lock) { if (_pages.Count > 1) { _pages.RemoveAt(_page); _page = Math.Min(_page, _pages.Count - 1); } else _pages[0].Clear(); }
                SendEngine(); await StateAll();
                break;
            case "lock" when c.Host:
                lock (_lock) _locked = (bool?)m["on"] ?? !_locked;
                await StateAll();
                Log(c, _locked ? "Only the host can draw" : "Everyone can draw");
                break;
            case "screen" when c.Host:
                _screen = (Tools.Contains((string?)m["tool"] ?? "") && (string?)m["tool"] != "text" ? (string)m["tool"]! : "pen", Col((string?)m["color"]), Math.Clamp((double?)m["width"] ?? 0.004, 0.0005, 0.2));
                break;
            case "save":
                var r2 = await Save((string?)m["fmt"] == "pdf");
                await c.Peer.Post(new { type = "saved", url = r2.url, name = r2.name, pages = r2.pages });
                Log(c, $"Saved the drawing ({r2.name})");
                break;
            default:
                if (!can) await c.Peer.Post(new { type = "error", text = "The host has locked drawing." });
                break;
        }
    }

    void Log(Client c, string what) => _store.Log(new Actor("ink:" + c.Id, c.Name, Roles.Operator), "Room", what);

    // ---------- the room's touch screen ----------
    void OnTouch(JsonNode m)
    {
        if (!_store.Settings.RoomTouchInk) return;
        var ev = (string?)m["ev"]; var pid = (uint?)m["id"] ?? 0; double x = (double?)m["x"] ?? 0, y = (double?)m["y"] ?? 0;
        x = Math.Round(x, 4); y = Math.Round(y, 4);
        string? sid; lock (_lock) _touch.TryGetValue(pid, out sid);
        if (ev == "down" || sid == null)
        {
            if (ev == "up") return;
            var s = new Stroke { Id = "screen:" + Interlocked.Increment(ref _seq), Tool = _screen.tool, Color = _screen.color, Width = _screen.width, P = new() { x, y }, Owner = "screen" };
            lock (_lock) { if (Cur.Count >= MaxStrokes) return; Cur.Add(s); _touch[pid] = s.Id; }
            _link.Send(new { type = "inkadd", stroke = EngineStroke(s) });
            _ = Broadcast(new { type = "add", stroke = EngineStroke(s) });
            return;
        }
        var shape = _screen.tool is "line" or "arrow" or "rect" or "ellipse";
        List<double> pts;
        lock (_lock)
        {
            var s = Cur.LastOrDefault(k => k.Id == sid); if (s == null) { _touch.Remove(pid); return; }
            if (shape) { s.P = new() { s.P[0], s.P[1], x, y }; pts = s.P.ToList(); }
            else { if (s.P.Count / 2 >= MaxPoints) return; s.P.Add(x); s.P.Add(y); pts = new() { x, y }; }
            if (ev == "up") _touch.Remove(pid);
        }
        _link.Send(new { type = "inkpts", id = sid, p = pts, replace = shape });
        _ = Broadcast(new { type = "pts", id = sid, p = pts, replace = shape });
    }

    // ---------- clearing and saving ----------
    public void Reset()
    {
        lock (_lock) { _pages.Clear(); _pages.Add(new()); _page = 0; _board = false; _locked = false; _touch.Clear(); }
        SendEngine();
        _ = StateAll();
    }

    /// <summary>Saves every page (as the room screen shows it, with the drawing) as a JPEG (one page) or a PDF.</summary>
    public async Task<(string url, string name, int pages)> Save(bool pdf)
    {
        int count, keep;
        lock (_lock) { count = _pages.Count; keep = _page; }
        var width = Math.Min(3840, _store.Wall.Cols * _store.Wall.Dw);
        var pics = new List<byte[]>();
        var pagesToSave = pdf ? Enumerable.Range(0, count).ToList() : new List<int> { keep };
        foreach (var i in pagesToSave)
        {
            object msg;
            lock (_lock) msg = new { type = "ink", board = _board, bg = _bg, input = _store.Settings.RoomTouchInk, strokes = _pages[i].Select(EngineStroke).ToList() };
            _link.Send(msg);
            var jpg = await _link.Snapshot(width, null, fresh: true) ?? throw new InvalidOperationException("The wall engine did not send a picture. Is it running?");
            pics.Add(jpg);
        }
        SendEngine();   // back to the current page
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
        var dir = Path.Combine(SavedDir, token); Directory.CreateDirectory(dir);
        var stamp = DateTime.Now.ToString("yyyy-MM-dd-HHmm");
        var room = new string((_store.Settings.RoomName ?? "Room").Where(ch => char.IsLetterOrDigit(ch) || ch == ' ').ToArray()).Trim().Replace(' ', '-');
        var name = pdf ? $"{room}-{stamp}.pdf" : $"{room}-{stamp}.jpg";
        await File.WriteAllBytesAsync(Path.Combine(dir, name), pdf ? Pdf.FromJpegs(pics) : pics[0]);
        _saved[token] = (Path.Combine(dir, name), DateTime.UtcNow.AddDays(1));
        var host = Room.LanAddresses().FirstOrDefault() ?? "127.0.0.1";
        return ($"http://{host}:{EngineLink.HttpPort}/saved/{token}/{Uri.EscapeDataString(name)}", name, pics.Count);
    }

    public string? SavedFile(string token, string name)
    {
        if (_saved.TryGetValue(token, out var f) && f.until > DateTime.UtcNow && Path.GetFileName(f.path) == name && File.Exists(f.path)) return f.path;
        // after a restart: the folder is still there for a day
        if (!System.Text.RegularExpressions.Regex.IsMatch(token, "^[0-9a-f]{24}$")) return null;
        var p = Path.Combine(SavedDir, token, Path.GetFileName(name));
        return File.Exists(p) && File.GetCreationTimeUtc(p) > DateTime.UtcNow.AddDays(-1) ? p : null;
    }
}

/// <summary>A minimal PDF with one JPEG per page (no library needed).</summary>
public static class Pdf
{
    static (int w, int h) JpegSize(byte[] j)
    {
        for (int i = 2; i + 9 < j.Length;)
        {
            if (j[i] != 0xFF) { i++; continue; }
            var mk = j[i + 1];
            if (mk is >= 0xC0 and <= 0xCF && mk != 0xC4 && mk != 0xC8 && mk != 0xCC) return ((j[i + 7] << 8) | j[i + 8], (j[i + 5] << 8) | j[i + 6]);
            i += 2 + ((j[i + 2] << 8) | j[i + 3]);
        }
        return (1920, 1080);
    }
    public static byte[] FromJpegs(List<byte[]> jpegs)
    {
        var ms = new MemoryStream(); var offs = new List<long>();
        void W(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b); }
        W("%PDF-1.4\n%âãÏÓ\n");
        int n = jpegs.Count, obj = 3;   // 1 catalog, 2 pages, then per page: page, content, image
        offs.Add(ms.Position); W("1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n");
        offs.Add(ms.Position); W($"2 0 obj << /Type /Pages /Count {n} /Kids [{string.Join(" ", Enumerable.Range(0, n).Select(i => $"{3 + i * 3} 0 R"))}] >> endobj\n");
        foreach (var j in jpegs)
        {
            var (w, h) = JpegSize(j);
            double pw = 842, ph = Math.Round(842.0 * h / w, 2);   // A4 width in landscape, keep the picture's shape
            var content = $"q {pw} 0 0 {ph} 0 0 cm /Im0 Do Q";
            offs.Add(ms.Position); W($"{obj} 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 {pw} {ph}] /Resources << /XObject << /Im0 {obj + 2} 0 R >> >> /Contents {obj + 1} 0 R >> endobj\n");
            offs.Add(ms.Position); W($"{obj + 1} 0 obj << /Length {content.Length} >> stream\n{content}\nendstream endobj\n");
            offs.Add(ms.Position); W($"{obj + 2} 0 obj << /Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {j.Length} >> stream\n");
            ms.Write(j); W("\nendstream endobj\n");
            obj += 3;
        }
        var xref = ms.Position;
        W($"xref\n0 {offs.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offs) W($"{o:D10} 00000 n \n");
        W($"trailer << /Size {offs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return ms.ToArray();
    }
}
