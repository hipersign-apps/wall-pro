using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.5 display nodes: small PCs (Hipersign Display Node app) and Android boxes at displays anywhere on the network.
/// The engine draws each node's part of a wall off-screen and serves it as encrypted MPEG-TS over SRT (UDP 9200–9263,
/// one port per node); the node plays it full screen. SRT delivers every packet at send time + a fixed delay, so the
/// nodes of one wall show the same frame at (nearly) the same moment.
///
/// Pairing: a node makes its own id and secret key on first start and connects to /ws/node. A new node shows a
/// six-digit code on its screen; an admin approves it in the console (checking the code) and picks a wall and display.
/// After that the key is the node's proof; a node whose key does not match is refused.
///   node → server: hello {id, key, machine, kind, version, screenW, screenH}; state {playing, fmt, fps, error}
///   server → node: pair {code, controller}; idle {name, text}; play {name, port, pass, latency, w, h}; identify {name}; denied {text}
/// </summary>
public class Nodes
{
    public const int PortBase = 9200, Ports = 64, Latency = 120;
    const int MaxPending = 30;
    readonly Store _store; readonly EngineLink _link;

    class Conn
    {
        public string Id = ""; public WebSocket Ws = null!; public DateTime Since = DateTime.UtcNow;
        public bool Playing; public string Fmt = "", Error = ""; public double Fps;
        public readonly SemaphoreSlim SendLock = new(1, 1);
    }
    readonly ConcurrentDictionary<string, Conn> _on = new();

    public Nodes(Store store, EngineLink link)
    {
        _store = store; _link = link;
        EngineLink.NodeList = Streams;
        // A wall that changes size or is deleted changes what each node is sent.
        _store.Changed += what => { if (what is "wall" or "nodes" or "all") _ = PushAll(); };
    }

    public bool Online(string id) => _on.TryGetValue(id, out var c) && c.Ws.State == WebSocketState.Open;

    static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>Where on its wall a node's picture comes from (0..1 of the wall), and the stream size.</summary>
    (Wall wall, double x, double y, double w, double h, int pw, int ph)? Part(DisplayNode n)
    {
        if (!n.Approved || n.Wall == null) return null;
        var wall = _store.Walls.FirstOrDefault(w => w.Id == n.Wall);
        if (wall == null) return null;
        double x = 0, y = 0, w = 1, h = 1; double partW = wall.Width, partH = wall.Height;
        if (n.Col >= 0 && n.Row >= 0 && n.Col < wall.Cols && n.Row < wall.Rows)
        { x = (double)n.Col / wall.Cols; y = (double)n.Row / wall.Rows; w = 1.0 / wall.Cols; h = 1.0 / wall.Rows; partW = wall.Dw; partH = wall.Dh; }
        // The node's own screen size, at most the part's size and 4K, keeping the part's shape.
        double k = Math.Min(1, Math.Min(Math.Max(320, n.ScreenW) / partW, Math.Max(180, n.ScreenH) / partH));
        k = Math.Min(k, Math.Min(3840 / partW, 2160 / partH));
        return (wall, x, y, w, h, (int)(partW * k) & ~1, (int)(partH * k) & ~1);
    }

    static int AutoKbps(int w, int h, int fps) => Math.Clamp((int)(12000.0 * w * h * fps / (1920.0 * 1080 * 30)), 3000, 40000);

    /// <summary>For the engine: the streams to serve now (approved, placed and online nodes only).</summary>
    object Streams() => _store.Nodes.Where(n => Online(n.Id)).Select(n => (n, p: Part(n))).Where(x => x.p != null).Select(x =>
    {
        var (n, p) = (x.n, x.p!.Value);
        return new
        {
            id = n.Id, wall = p.wall.Id == "main" ? "" : p.wall.Id, x = p.x, y = p.y, w = p.w, h = p.h, width = p.pw, height = p.ph,
            fps = n.Fps, kbps = n.Kbps > 0 ? n.Kbps : AutoKbps(p.pw, p.ph, n.Fps), port = n.Port, pass = Secrets.Unprotect(n.Secret) ?? "", latency = Latency
        };
    }).ToList();

    public IEnumerable<object> View()
    {
        var eng = (_link.Status?["nodes"] as JsonArray)?.Where(e => e != null).ToDictionary(e => (string?)e!["id"] ?? "", e => e!) ?? new();
        return _store.Nodes.OrderBy(n => n.Approved).ThenBy(n => n.Name).Select(n =>
        {
            _on.TryGetValue(n.Id, out var c);
            var p = Part(n);
            eng.TryGetValue(n.Id, out var st);
            return new
            {
                n.Id, n.Name, n.Machine, n.Kind, n.Approved, code = n.Approved ? null : n.Code, n.Wall, n.Col, n.Row, n.Fps, n.Kbps, n.Port,
                n.ScreenW, n.ScreenH, n.Version, n.Ip, added = n.Added.ToString("o"), seen = n.Seen.ToString("o"),
                online = c?.Ws.State == WebSocketState.Open,
                stream = p == null ? null : new { w = p.Value.pw, h = p.Value.ph, kbps = n.Kbps > 0 ? n.Kbps : AutoKbps(p.Value.pw, p.Value.ph, n.Fps),
                    live = (bool?)st?["live"] ?? false, encoder = (string?)st?["encoder"] ?? "", error = (string?)st?["error"] ?? "",
                    frames = (long?)st?["frames"] ?? 0, skipped = (long?)st?["skipped"] ?? 0 },
                player = c == null ? null : new { playing = c.Playing, fmt = c.Fmt, fps = c.Fps, error = c.Error },
            };
        });
    }

    // ---------- the node's connection ----------
    public async Task Serve(HttpContext ctx, WebSocket ws)
    {
        Conn? conn = null;
        try
        {
            await foreach (var msg in Room.Messages(ws, ctx.RequestAborted))
            {
                JsonNode? m; try { m = JsonNode.Parse(msg); } catch { continue; }
                var t = (string?)m?["t"];
                if (conn == null)
                {
                    if (t != "hello") continue;
                    conn = await Hello(ctx, ws, m!);
                    if (conn == null) return;
                    continue;
                }
                if (t == "state")
                {
                    conn.Playing = (bool?)m!["playing"] ?? false; conn.Fmt = Clip((string?)m["fmt"], 80);
                    conn.Error = Clip((string?)m["error"], 200); conn.Fps = (double?)m["fps"] ?? 0;
                    if (_store.Nodes.FirstOrDefault(x => x.Id == conn.Id) is DisplayNode n) n.Seen = DateTime.UtcNow;   // the console's list asks every 5 s
                }
            }
        }
        catch (Exception) { }
        finally
        {
            if (conn != null && _on.TryGetValue(conn.Id, out var cur) && cur == conn)
            {
                _on.TryRemove(conn.Id, out _);
                if (_store.Nodes.FirstOrDefault(x => x.Id == conn.Id) is DisplayNode n) { n.Seen = DateTime.UtcNow; _store.SaveNode(n, quiet: true); }
                _store.Touch("nodes");   // its stream stops
            }
        }
    }

    async Task<Conn?> Hello(HttpContext ctx, WebSocket ws, JsonNode m)
    {
        var id = (string?)m["id"] ?? ""; var key = (string?)m["key"] ?? "";
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-f0-9]{8,32}$") || key.Length < 16 || key.Length > 200)
        { await Raw(ws, new { t = "denied", text = "This display node sent an invalid id; reinstall the Display Node app." }); return null; }
        var n = _store.Nodes.FirstOrDefault(x => x.Id == id);
        var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "";
        var machine = Clip((string?)m["machine"], 60);
        if (n == null)
        {
            if (_store.Nodes.Count(x => !x.Approved) >= MaxPending)
            { await Raw(ws, new { t = "denied", text = "Too many displays are waiting for approval on this controller. Approve or remove some in the console." }); return null; }
            n = new DisplayNode
            {
                Id = id, KeyHash = Hash(key), Machine = machine, Name = machine.Length > 0 ? machine : "Display " + id[..4],
                Code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"),
            };
            _store.Log(Actor.System, "Display", $"Display node {n.Name} ({ip}) asks to join; code {n.Code}");
        }
        else if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(n.KeyHash), Encoding.ASCII.GetBytes(Hash(key))))
        {
            _store.Log(Actor.System, "Display", $"Refused display node {n.Name} from {ip}: its key does not match");
            await Raw(ws, new { t = "denied", text = "This controller knows this display node with another key. Remove it in the console (Display nodes) and it can pair again." });
            return null;
        }
        n.Machine = machine.Length > 0 ? machine : n.Machine;
        n.Kind = (string?)m["kind"] == "android" ? "android" : "windows";
        n.Version = Clip((string?)m["version"], 30);
        n.ScreenW = Math.Clamp((int?)m["screenW"] ?? 1920, 320, 7680); n.ScreenH = Math.Clamp((int?)m["screenH"] ?? 1080, 180, 4320);
        n.Ip = ip; n.Seen = DateTime.UtcNow;
        var conn = new Conn { Id = id, Ws = ws };
        if (_on.TryGetValue(id, out var old)) { try { await old.Ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, "connected again", CancellationToken.None); } catch { } }
        _on[id] = conn;
        _store.SaveNode(n);   // "nodes": the engine starts its stream; consoles see it online
        await Push(n);
        return conn;
    }

    /// <summary>Tells one node what to show.</summary>
    public async Task Push(DisplayNode n)
    {
        if (!_on.TryGetValue(n.Id, out var c)) return;
        object msg;
        if (!n.Approved) msg = new { t = "pair", code = n.Code, controller = Environment.MachineName };
        // 10 Dec 2026 (note 26): past the licence's number of display nodes (after a smaller licence), the newest wait.
        else if (Licence.Instance?.Seats("nodes") is var (allowed, why) && _store.Nodes.Where(x => x.Approved).OrderBy(x => x.Port).ToList().FindIndex(x => x.Id == n.Id) >= allowed)
            msg = new { t = "idle", name = n.Name, text = "Not licensed: " + why };
        else if (Part(n) is { } p)
            msg = new { t = "play", name = n.Name, port = n.Port, pass = Secrets.Unprotect(n.Secret) ?? "", latency = Latency, w = p.pw, h = p.ph,
                        label = p.wall.Name + (n.Col >= 0 ? $" – display {n.Row * p.wall.Cols + n.Col + 1}" : " (whole wall)") };
        else msg = new { t = "idle", name = n.Name, text = "Approved. Choose a wall for this display in the console (Display nodes)." };
        await Send(c, msg);
    }
    async Task PushAll() { foreach (var n in _store.Nodes.ToList()) try { await Push(n); } catch { } }

    public async Task<bool> Identify(DisplayNode n)
    {
        if (!_on.TryGetValue(n.Id, out var c)) return false;
        await Send(c, new { t = "identify", name = n.Name });
        return true;
    }

    // ---------- console actions ----------
    public string? Approve(Actor a, DisplayNode n, string? code)
    {
        if (n.Approved) return null;
        if (code != null && code.Trim() != n.Code) return "The code does not match the one on that display.";
        var used = _store.Nodes.Where(x => x.Approved).Select(x => x.Port).ToHashSet();
        var port = Enumerable.Range(PortBase, Ports).FirstOrDefault(p => !used.Contains(p));
        if (port == 0) return $"This controller serves up to {Ports} display nodes.";
        n.Approved = true; n.Port = port; n.Code = "";
        n.Secret = Secrets.Protect(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        _store.SaveNode(n);
        _store.Log(a, "Display", $"Approved display node {n.Name} ({n.Ip})");
        return null;
    }

    public string? Set(Actor a, DisplayNode n, JsonElement b)
    {
        if (b.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String && Clip(nm.GetString(), 60) is { Length: > 0 } name) n.Name = name;
        if (b.TryGetProperty("wall", out var w))
        {
            var wid = w.ValueKind == JsonValueKind.String ? w.GetString() : null;
            if (!string.IsNullOrEmpty(wid) && _store.Walls.All(x => x.Id != wid)) return "That wall does not exist.";
            n.Wall = string.IsNullOrEmpty(wid) ? null : wid;
        }
        if (b.TryGetProperty("col", out var col) && col.TryGetInt32(out var ci)) n.Col = ci;
        if (b.TryGetProperty("row", out var row) && row.TryGetInt32(out var ri)) n.Row = ri;
        if (n.Wall != null && _store.Walls.FirstOrDefault(x => x.Id == n.Wall) is Wall wl && (n.Col >= wl.Cols || n.Row >= wl.Rows)) return "That display is not on this wall.";
        if (n.Col < 0 || n.Row < 0) { n.Col = -1; n.Row = -1; }
        if (b.TryGetProperty("fps", out var f) && f.TryGetInt32(out var fi)) n.Fps = fi >= 55 ? 60 : fi <= 27 ? 25 : 30;
        if (b.TryGetProperty("kbps", out var k) && k.TryGetInt32(out var ki)) n.Kbps = ki <= 0 ? 0 : Math.Clamp(ki, 1000, 80000);
        _store.SaveNode(n);
        var place = n.Wall == null ? "no wall" : $"{_store.Walls.First(x => x.Id == n.Wall).Name}, {(n.Col >= 0 ? $"display {n.Col + 1},{n.Row + 1}" : "whole wall")}";
        _store.Log(a, "Display", $"Display node {n.Name}: {place}, {n.Fps} fps");
        return null;
    }

    public void Remove(Actor a, DisplayNode n)
    {
        _store.DeleteNode(n.Id);
        if (_on.TryRemove(n.Id, out var c)) _ = Task.Run(async () =>
        {
            try { await Send(c, new { t = "denied", text = "This display was removed from the controller. It will ask to join again." }); await c.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "removed", CancellationToken.None); } catch { }
        });
        _store.Log(a, "Display", $"Removed display node {n.Name}");
    }

    // ---------- helpers ----------
    static string Clip(string? s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s[..n] : s; }
    static async Task Send(Conn c, object msg)
    {
        if (c.Ws.State != WebSocketState.Open) return;
        await c.SendLock.WaitAsync();
        try { await Raw(c.Ws, msg); } catch { } finally { c.SendLock.Release(); }
    }
    static Task Raw(WebSocket ws, object msg) =>
        ws.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(msg, Json.Opts)), WebSocketMessageType.Text, true, CancellationToken.None);
}
