using System.Security.Cryptography;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.4 control room: operator PCs running the Hipersign Operator app. The operator pushes the mouse past one edge of
/// their screens and the pointer carries on across the wall (drawn by the engine with their name); moving back over the
/// same edge of the wall returns it to the PC. Clicks, scrolling and keys go to the computer window (VNC, RDP, web
/// page) under the pointer, through the same input path and checks (rights, the one-person-at-a-time lock) as the
/// console. Messages (JSON, one per WebSocket frame):
///   app → server: hello {machine, version, edge, wall, screenW, screenH}; enter {at}; move {dx, dy}; btn {b, down};
///                 wheel {dy}; key {code, key, down, mods}; leave
///   server → app: welcome {walls}; leave {at}; denied {text}
/// </summary>
public class Operators
{
    readonly Store _store; readonly EngineLink _link; readonly WallOwners _owners;
    static readonly string[] Colors = { "#e5484d", "#3e63dd", "#30a46c", "#f76b15", "#8e4ec6", "#0091ff", "#d6409f", "#12a594" };
    public Operators(Store store, EngineLink link, WallOwners owners) { _store = store; _link = link; _owners = owners; }

    public class Pc
    {
        public string Id = "", Machine = "", User = "", Version = "", Ip = "", Edge = "top", Wall = "main", Color = "#3e63dd";
        public int ScreenW = 1920, ScreenH = 1080;
        public DateTime Since = DateTime.UtcNow, Seen = DateTime.UtcNow;
        public bool OnWall; public double X, Y; public string? Focus; public DateTime Sent;
        public WebSocket? Ws; public Actor? Who;
        /// <summary>1.5 operator node: what this PC sends to the wall ("monitor:1", "region", "window:…" → source id),
        /// and whether the operator lets people control this PC from the wall.</summary>
        public readonly ConcurrentDictionary<string, string> Sends = new(); public bool AllowControl;
    }
    readonly ConcurrentDictionary<string, Pc> _pcs = new();
    /// <summary>How many different operator PCs are connected now (for System → Licence).</summary>
    public int Machines() => _pcs.Values.Where(x => x.Machine.Length > 0 && x.Ws?.State == WebSocketState.Open).Select(x => x.Machine).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    public IEnumerable<object> View() => _pcs.Values.OrderBy(p => p.Machine).Select(p => new
    {
        p.Id, machine = p.Machine, user = p.User, version = p.Version, ip = p.Ip, edge = p.Edge, wall = p.Wall, onWall = p.OnWall, color = p.Color,
        online = p.Ws?.State == WebSocketState.Open, since = p.Since.ToString("o"), seen = p.Seen.ToString("o"),
    });

    public async Task Serve(HttpContext c, Actor who, WebSocket ws)
    {
        var pc = new Pc { Id = Guid.NewGuid().ToString("N")[..10], Ws = ws, Who = who, User = who.Name, Ip = c.Connection.RemoteIpAddress?.ToString() ?? "" };
        pc.Color = Colors[_pcs.Count % Colors.Length];
        _pcs[pc.Id] = pc;
        _store.Touch("operators");
        try
        {
            await Send(pc, new { t = "welcome", walls = _store.Walls.Where(w => who.CanWall(w.Id)).Select(w => new { w.Id, w.Name }), version = typeof(Store).Assembly.GetName().Version?.ToString(3), engine = _link.Connected });
            await foreach (var msg in Room.Messages(ws, c.RequestAborted))
            {
                JsonNode? m; try { m = JsonNode.Parse(msg); } catch { continue; }
                pc.Seen = DateTime.UtcNow;
                try { await Handle(pc, m!); } catch (Exception e) { await Send(pc, new { t = "denied", text = e.Message }); }
            }
        }
        finally
        {
            Hide(pc);
            _pcs.TryRemove(pc.Id, out _);
            foreach (var sid in pc.Sends.Values.Distinct()) SetFmt(sid, $"{pc.Machine} disconnected");   // its screens are not live now
            SyncLive();
            if (pc.Machine.Length > 0) _store.Log(who, "Control", $"Operator PC {pc.Machine} disconnected");
            _store.Touch("operators");
        }
    }

    Wall WallOf(Pc pc) => _store.Walls.FirstOrDefault(w => Store.SameWall(w.Id, pc.Wall)) ?? _store.Wall;
    static async Task Send(Pc pc, object o)
    {
        var ws = pc.Ws; if (ws?.State != WebSocketState.Open) return;
        try { await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(o, Json.Opts), WebSocketMessageType.Text, true, CancellationToken.None); } catch { }
    }

    async Task Handle(Pc pc, JsonNode m)
    {
        var w = WallOf(pc); double W = w.Cols * w.Dw, H = w.Rows * w.Dh;
        switch ((string?)m["t"])
        {
            case "hello":
                {   // 10 Dec 2026 (note 26): operator PCs are counted on the licence (different PCs connected at once).
                    var mach = Clip((string?)m["machine"], 60);
                    var others = _pcs.Values.Where(x => x != pc && x.Machine.Length > 0 && x.Ws?.State == WebSocketState.Open).Select(x => x.Machine).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    var (allowed, why) = Licence.Instance?.Seats("operator") ?? (int.MaxValue, "");
                    if (!others.Contains(mach, StringComparer.OrdinalIgnoreCase) && others.Count >= allowed)
                    {
                        await Send(pc, new { t = "denied", text = allowed == 0 ? why : $"{why} {others.Count} operator PC{(others.Count == 1 ? " is" : "s are")} connected now ({string.Join(", ", others)})." });
                        _store.Log(pc.Who!, "Control", $"Operator PC {mach} refused: the licence allows {allowed} operator PC{(allowed == 1 ? "" : "s")}", "Refused");
                        try { await pc.Ws!.CloseAsync(WebSocketCloseStatus.PolicyViolation, "licence", CancellationToken.None); } catch { }
                        return;
                    }
                }
                pc.Machine = Clip((string?)m["machine"], 60); pc.Version = Clip((string?)m["version"], 20);
                pc.Edge = (string?)m["edge"] is "top" or "bottom" or "left" or "right" ? (string)m["edge"]! : "top";
                var wall = (string?)m["wall"];
                pc.Wall = _store.Walls.Any(x => Store.SameWall(x.Id, wall) && pc.Who!.CanWall(x.Id)) ? (string.IsNullOrEmpty(wall) ? "main" : wall) : "main";
                pc.ScreenW = Math.Clamp((int?)m["screenW"] ?? 1920, 320, 30000); pc.ScreenH = Math.Clamp((int?)m["screenH"] ?? 1080, 240, 30000);
                _store.Log(pc.Who!, "Control", $"Operator PC {pc.Machine} connected (mouse to {WallOf(pc).Name} past the {pc.Edge} edge)");
                _store.Touch("operators");
                break;
            case "enter":
                if (!pc.Who!.CanWall(w.Id)) { await Send(pc, new { t = "leave", at = (double?)m["at"] ?? 0.5, why = "You have no access to this wall." }); return; }
                var at = Math.Clamp((double?)m["at"] ?? 0.5, 0, 1);
                // Coming up from the top of the PC's screens, the pointer appears at the bottom of the wall, and so on.
                (pc.X, pc.Y) = pc.Edge switch { "top" => (at * W, H - 2), "bottom" => (at * W, 2.0), "left" => (W - 2, at * H), _ => (2.0, at * H) };
                pc.OnWall = true; pc.Focus = null;
                Draw(pc, true); _store.Touch("operators");
                break;
            case "move":
                if (!pc.OnWall) return;
                // The wall is crossed with about the same hand movement as the PC's screens.
                var g = Math.Max(1.0, Math.Max(W / pc.ScreenW, H / pc.ScreenH));
                pc.X += ((double?)m["dx"] ?? 0) * g; pc.Y += ((double?)m["dy"] ?? 0) * g;
                var back = pc.Edge switch { "top" => pc.Y > H, "bottom" => pc.Y < 0, "left" => pc.X > W, _ => pc.X < 0 };
                if (back)
                {
                    var along = pc.Edge is "top" or "bottom" ? pc.X / W : pc.Y / H;
                    Hide(pc); await Send(pc, new { t = "leave", at = Math.Clamp(along, 0, 1) }); return;
                }
                pc.X = Math.Clamp(pc.X, 0, W - 1); pc.Y = Math.Clamp(pc.Y, 0, H - 1);
                Draw(pc, false);
                Forward(pc, new JsonObject { ["k"] = "move" }, false);
                break;
            case "btn":
                if (!pc.OnWall) return;
                var down = (bool?)m["down"] == true;
                if (down) pc.Focus = Under(pc)?.src.Id;   // keys go to the window last clicked
                Forward(pc, new JsonObject { ["k"] = down ? "down" : "up", ["b"] = Math.Clamp((int?)m["b"] ?? 0, 0, 2) }, false);
                break;
            case "wheel":
                if (pc.OnWall) Forward(pc, new JsonObject { ["k"] = "wheel", ["dy"] = Math.Clamp((double?)m["dy"] ?? 0, -2000, 2000) }, false);
                break;
            case "key":
                if (!pc.OnWall || pc.Focus == null) return;
                Forward(pc, new JsonObject { ["k"] = "key", ["code"] = Clip((string?)m["code"], 40), ["key"] = Clip((string?)m["key"], 40), ["down"] = (bool?)m["down"] == true, ["mods"] = (int?)m["mods"] ?? 0 }, true);
                break;
            case "leave":
                Hide(pc); break;
            // ---------- 1.5 operator node ----------
            case "send":
                await StartSend(pc, m); break;
            case "sendstop":
                if (pc.Sends.TryRemove(Clip((string?)m["key"], 200), out var sid)) { SetFmt(sid, "Not sending now"); SyncLive(); }
                break;
            case "sendinfo":
                if (pc.Sends.TryGetValue(Clip((string?)m["key"], 200), out var iid))
                    SetFmt(iid, $"{pc.Machine} · {Clip((string?)m["what"], 80)} · {(int?)m["w"] ?? 0}\u00d7{(int?)m["h"] ?? 0} · {Clip((string?)m["encoder"], 40)}");
                break;
            case "control":
                pc.AllowControl = (bool?)m["on"] == true; _store.Touch("operators");
                break;
        }
    }

    // ---------- 1.5 operator node: an operator PC sends its screen (or part of it) to the wall ----------
    public const int SenderPortBase = 9100, SenderPorts = 64;
    /// <summary>10 Dec 2026: the last operator port answers a small UDP echo, so the Operator app's "Test connection" can
    /// tell a blocked firewall or network (no echo) from a wall engine that does not listen (echo, but no picture).</summary>
    public const int EchoPort = SenderPortBase + SenderPorts - 1;
    public static void StartEcho()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var u = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Any, EchoPort));
                while (true)
                {
                    var r = await u.ReceiveAsync();
                    if (r.Buffer.Length is > 0 and <= 64 && System.Text.Encoding.ASCII.GetString(r.Buffer).StartsWith("HSWP-ECHO"))
                        await u.SendAsync(System.Text.Encoding.ASCII.GetBytes("HSWP-ECHO-OK"), r.RemoteEndPoint);
                }
            }
            catch (Exception e) { Console.WriteLine("Operator echo port " + EchoPort + ": " + e.Message); }
        });
    }
    /// <summary>"Operator PC" sources some PC is sending now: the engine keeps these listening even off the wall,
    /// so the app connects at once and the Sources page shows the picture.</summary>
    public static readonly ConcurrentDictionary<string, byte> LiveSenders = new();
    void SyncLive()
    {
        var now = _pcs.Values.SelectMany(p => p.Sends.Values).ToHashSet();
        var changed = false;
        foreach (var id in LiveSenders.Keys) if (!now.Contains(id)) changed |= LiveSenders.TryRemove(id, out _);
        foreach (var id in now) changed |= LiveSenders.TryAdd(id, 0);
        if (changed) _store.Touch("sources");
    }

    /// <summary>Finds or makes the "Operator PC" source for this PC and what it sends, and tells the app where to send:
    /// the UDP port (SRT, the engine listens there) and the passphrase that encrypts the picture.</summary>
    async Task StartSend(Pc pc, JsonNode m)
    {
        var key = Clip((string?)m["key"], 200); var label = Clip((string?)m["label"], 80);
        if (key.Length == 0 || pc.Machine.Length == 0) return;
        var tag = pc.Machine + "|" + key;
        var src = _store.Sources.FirstOrDefault(x => x.Type == SourceTypes.Sender && x.Sender == tag);
        if (src == null)
        {
            var used = _store.Sources.Where(x => x.Type == SourceTypes.Sender).Select(x => int.TryParse(x.Addr, out var p) ? p : 0).ToHashSet();
            var port = Enumerable.Range(SenderPortBase, SenderPorts - 1).FirstOrDefault(p => !used.Contains(p));   // the last port is the echo test
            if (port == 0) { await Send(pc, new { t = "denied", text = $"This controller already has {SenderPorts} operator screens. Delete some on the Sources page." }); return; }
            src = new Source
            {
                Id = Store.NewId("o"), Type = SourceTypes.Sender, Sender = tag, Name = $"{pc.Machine} – {(label.Length > 0 ? label : key)}",
                Addr = port.ToString(), Secret = Secrets.Protect(Convert.ToHexString(RandomNumberGenerator.GetBytes(16))), LowLatency = true,
                Width = Math.Clamp((int?)m["w"] ?? 1920, 64, 8192), Height = Math.Clamp((int?)m["h"] ?? 1080, 64, 8192), Fmt = "Operator PC " + pc.Machine,
            };
            _store.SaveSource(src);
            _store.Log(pc.Who!, "Sources", $"New operator screen source \"{src.Name}\" (port {port})");
        }
        else
        {
            var w = Math.Clamp((int?)m["w"] ?? src.Width, 64, 8192); var h = Math.Clamp((int?)m["h"] ?? src.Height, 64, 8192);
            if (w != src.Width || h != src.Height) { src.Width = w; src.Height = h; _store.SaveSource(src); }
        }
        pc.Sends[key] = src.Id; SyncLive();
        _store.Log(pc.Who!, "Control", $"{pc.Machine} started sending {(label.Length > 0 ? label : key)} to the wall (source \"{src.Name}\")");
        // 10 Dec 2026 (note 18): the app says plainly when the wall engine is not running (nothing listens on the port then).
        await Send(pc, new { t = "send", key, id = src.Id, name = src.Name, port = int.Parse(src.Addr), pass = Secrets.Unprotect(src.Secret), latency = 120, engine = _link.Connected });
    }

    void SetFmt(string srcId, string fmt)
    {
        var s = _store.Sources.FirstOrDefault(x => x.Id == srcId); if (s == null || s.Fmt == fmt) return;
        s.Fmt = fmt; _store.SaveSource(s);
    }

    /// <summary>Which PCs are sending now (for the Sources page: "Live from <machine>").</summary>
    public bool Sending(string srcId) => _pcs.Values.Any(p => p.Sends.Values.Contains(srcId));
    /// <summary>For the Sources page: whether the PC is sending now, and whether its operator allows control from the wall.</summary>
    public object SenderView(string srcId)
    {
        var pc = _pcs.Values.FirstOrDefault(p => p.Sends.Values.Contains(srcId));
        return new { live = pc != null, machine = pc?.Machine, control = pc?.AllowControl == true };
    }

    /// <summary>Mouse and keyboard for an "Operator PC" source go to that PC, if its operator allows control from the wall.
    /// Returns an error to show, or null when sent.</summary>
    public string? InputToSender(Source s, JsonElement events)
    {
        var pc = _pcs.Values.FirstOrDefault(p => p.Sends.Values.Contains(s.Id));
        if (pc == null) return "That operator PC is not sending its screen now.";
        if (!pc.AllowControl) return $"The operator at {pc.Machine} does not allow control from the wall (Hipersign Operator → \"Let others control this PC from the wall\").";
        var key = pc.Sends.First(kv => kv.Value == s.Id).Key;
        _ = Send(pc, new { t = "input", key, events });
        return null;
    }

    static string Clip(string? s, int n) => (s ?? "").Length > n ? s![..n] : s ?? "";

    void Draw(Pc pc, bool now)
    {
        // At most 60 updates a second to the engine.
        if (!now && DateTime.UtcNow - pc.Sent < TimeSpan.FromMilliseconds(16)) return;
        pc.Sent = DateTime.UtcNow;
        _link.Send(new { type = "pointer", id = pc.Id, wall = pc.Wall, x = pc.X, y = pc.Y, name = pc.User, color = pc.Color });
    }
    void Hide(Pc pc)
    {
        if (!pc.OnWall) return;
        pc.OnWall = false; pc.Focus = null;
        _link.Send(new { type = "pointer", id = pc.Id, hide = true });
        _store.Touch("operators");
    }

    /// <summary>The topmost window under the pointer that takes mouse and keyboard, and the pointer's place in its source picture.</summary>
    (Source src, double fx, double fy)? Under(Pc pc, string? only = null)
    {
        var lay = _store.Layouts.FirstOrDefault(l => l.Id == _store.OnWallOf(WallOf(pc).Id)); if (lay == null) return null;
        foreach (var w in lay.Wins.OrderByDescending(x => x.Z))
        {
            if (pc.X < w.X || pc.Y < w.Y || pc.X >= w.X + w.W || pc.Y >= w.Y + w.H) continue;
            var s = _store.Sources.FirstOrDefault(x => x.Id == w.Src);
            if (s == null || s.Type is not (SourceTypes.Vnc or SourceTypes.Rdp or SourceTypes.Web or SourceTypes.Sender)) return null;   // the top window does not take input
            if (only != null && s.Id != only) return null;
            // Where in the window, then in the visible (cropped) part of the source picture.
            double u = (pc.X - w.X) / w.W, v = (pc.Y - w.Y) / w.H;
            if (w.Fit == "fit" && s.Width > 0 && s.Height > 0)
            {
                var c = w.Crop ?? new double[4];
                double sw = s.Width * (100 - c[0] - c[2]) / 100, sh = s.Height * (100 - c[1] - c[3]) / 100;
                double k = Math.Min(w.W / sw, w.H / sh), pw = sw * k / w.W, ph = sh * k / w.H;
                u = (u - (1 - pw) / 2) / pw; v = (v - (1 - ph) / 2) / ph;
                if (u < 0 || u > 1 || v < 0 || v > 1) return null;
            }
            var cr = w.Crop ?? new double[4];
            if (w.FlipH) u = 1 - u; if (w.FlipV) v = 1 - v;
            double fx = (cr[0] + u * (100 - cr[0] - cr[2])) / 100, fy = (cr[1] + v * (100 - cr[1] - cr[3])) / 100;
            return (s, Math.Clamp(fx, 0, 1), Math.Clamp(fy, 0, 1));
        }
        return null;
    }

    void Forward(Pc pc, JsonObject ev, bool toFocus)
    {
        var hit = Under(pc, toFocus ? pc.Focus : null);
        if (hit == null && toFocus && pc.Focus != null)
        {   // keys: the window last clicked, even if the pointer moved off it
            var s = _store.Sources.FirstOrDefault(x => x.Id == pc.Focus); if (s == null) return;
            if (!pc.Who!.CanSource(s.Id) || _owners.KvmGuard(pc.Who, s) != null) return;
            Send(s, ev); return;
        }
        if (hit is not var (src, fx, fy)) return;
        if (!pc.Who!.CanSource(src.Id)) return;
        if (_owners.KvmGuard(pc.Who, src) is string busy)
        {   // somebody else is using it: tell the operator now and then
            if ((string?)ev["k"] is "down") _ = Send(pc, new { t = "denied", text = busy });
            return;
        }
        if (!ev.ContainsKey("x") && (string?)ev["k"] != "key") { ev["x"] = fx; ev["y"] = fy; }
        Send(src, ev);
    }
    void Send(Source s, JsonObject ev)
    {
        using var doc = JsonDocument.Parse("[" + ev.ToJsonString() + "]");
        if (s.Type == SourceTypes.Sender) { InputToSender(s, doc.RootElement.Clone()); return; }
        _link.Input(s, doc.RootElement.Clone());
    }
}
