using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// Link to the Wall Engine over a local TCP socket (127.0.0.1:5251), one JSON message per line.
/// The server owns the truth (layouts, sources); the engine only draws what it is sent and reports back.
/// See docs/ENGINE-PROTOCOL.md.
/// </summary>
public class EngineLink : BackgroundService
{
    public static readonly int Port = int.TryParse(Environment.GetEnvironmentVariable("WALLPRO_ENGINE_PORT"), out var ep) ? ep : 5251;   // env: tests with several servers
    readonly Store _store;
    readonly ILogger<EngineLink> _log;
    readonly object _wlock = new();
    TextWriter? _writer;   // the real engine's socket, or (24 Dec 2026) the simulator's virtual engine
    TcpClient? _client;
    static readonly object _detectLock = new();   // 22 Dec 2026: capture detection is one step
    // Wall snapshots, per wall: the request waiting, and the last picture with its time.
    readonly Dictionary<string, (TaskCompletionSource<byte[]?>? wait, DateTime at, byte[]? pic)> _snaps = new();
    string _outputsSig = "";

    public bool Connected => _writer != null;
    public string? Version { get; private set; }
    public JsonNode? Status { get; private set; }
    /// <summary>28 Dec 2026 (redundant pair): when the engine last reported (once a second while it draws).</summary>
    public DateTime? StatusAt { get; private set; }
    public JsonNode? AudioIn { get; private set; }
    public JsonNode? AudioOut { get; private set; }
    public JsonNode? Windows { get; private set; }
    public bool RdpHelper { get; private set; }
    public string? GStreamer { get; private set; }
    /// <summary>0.8 hardware check: graphics cards, GStreamer elements and capture devices the engine reported.</summary>
    public JsonNode? Adapters { get; private set; }
    public JsonNode? Elements { get; private set; }
    public JsonNode? Devices { get; private set; }

    /// <summary>The capture channel of an input address: "dshow:<name>" (DirectShow) and "<name>" are one channel.</summary>
    public static string Channel(string? addr)
    {
        var a = (addr ?? "").Trim();
        return a.StartsWith("dshow:", StringComparison.OrdinalIgnoreCase) ? a[6..].Trim() : a;
    }
    public static bool SameChannel(string? a, string? b) => string.Equals(Channel(a), Channel(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 31 Dec 2026: true when the engine is connected, has sent its device list, and this capture input's device is not
    /// in it (a card that was renumbered or removed, a webcam that was unplugged). Unknown counts as present.
    /// </summary>
    public bool DeviceGone(Source s)
    {
        if (s.Type != SourceTypes.Hdmi || string.IsNullOrWhiteSpace(s.Addr) || !Connected || Devices is not JsonArray list) return false;
        bool Listed(string? a) => list.Any(d => string.Equals((string?)d?["name"], a, StringComparison.OrdinalIgnoreCase));
        if (Listed(s.Addr)) return false;
        // The extra "dshow:<name>" entry of a channel that is in the list, and has its own entry, under its normal name.
        if (s.Addr.StartsWith("dshow:", StringComparison.OrdinalIgnoreCase) && Listed(Channel(s.Addr)))
            return _store.Sources.Any(x => x.Id != s.Id && x.Type == SourceTypes.Hdmi && string.Equals(x.Addr, Channel(s.Addr), StringComparison.OrdinalIgnoreCase));
        return !list.Any(d => SameChannel((string?)d?["name"], s.Addr));
    }
    public DateTime? ConnectedAt { get; private set; }
    public event Action? StatusChanged;
    public event Action? HelloReceived;
    /// <summary>0.9: a touch on the room screen while drawing is on (ev down/move/up, id, x, y 0..1).</summary>
    public event Action<JsonNode>? InkInput;
    /// <summary>1.3 recording: the engine's replies (rec, rec-end) and its list of running recordings in each status.</summary>
    public event Action<JsonNode>? RecordingMessage;
    public event Action<JsonArray>? RecordingStatus;

    /// <summary>0.8 licensing: small text shown on every display (null when licensed).</summary>
    public static Func<string?>? Watermark;
    /// <summary>0.8 alarms: sources to outline in red (value = blink, i.e. not yet acknowledged).</summary>
    public static Func<Dictionary<string, bool>>? Highlight;

    public EngineLink(Store store, ILogger<EngineLink> log)
    {
        _store = store; _log = log;
        _store.Changed += what => { if (what is "wall" or "sources" or "layouts" or "onwall" or "settings" or "all" or "alarms" or "nodes") SendScene(); };
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();   // never hold up the web server's start
        var listener = new TcpListener(IPAddress.Loopback, Port);
        // 22 Dec 2026 (V-Server crash): on Windows "reuse address" lets a second control server listen on the same port,
        // so two servers (and two engines) could run side by side. Windows gets the port to itself; Linux keeps
        // reuse address (there it only skips the wait after a restart).
        if (OperatingSystem.IsWindows()) listener.ExclusiveAddressUse = true;
        else listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        // A previous copy still closing (or another program) may hold the port: keep the console up and keep trying.
        for (var tries = 0; ; tries++)
        {
            try { listener.Start(); break; }
            catch (SocketException e) when (!ct.IsCancellationRequested)
            {
                if (tries % 12 == 0) _log.LogWarning("Engine port 127.0.0.1:{Port} is busy ({Msg}); trying again", Port, e.Message);
                try { await Task.Delay(5000, ct); } catch (OperationCanceledException) { return; }
            }
        }
        _log.LogInformation("Waiting for the wall engine on 127.0.0.1:{Port}", Port);
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(ct); } catch (OperationCanceledException) { break; }
            _ = Task.Run(() => Serve(client, ct), ct);
        }
        listener.Stop();
    }

    async Task Serve(TcpClient client, CancellationToken ct)
    {
        client.NoDelay = true;
        using var _ = client;
        var stream = client.GetStream();
        var reader = new StreamReader(stream, new UTF8Encoding(false));
        var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        // 22 Dec 2026: one engine at a time. A second connection (an engine left over from a server that crashed, or a
        // copy started by hand) replaces the first; the first is closed so the two never both get scenes.
        TcpClient? old;
        lock (_wlock) { _writer = writer; old = _client; _client = client; if (VirtualEngine) { VirtualEngine = false; _virtualStop?.Cancel(); } }   // a real engine wins over the simulator
        if (old != null) { _store.Log(Actor.System, "Engine", "A second wall engine connected; the earlier connection was closed", "Warning"); try { old.Close(); } catch { } }
        ConnectedAt = DateTime.UtcNow;
        SendScene();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line == null) break;
                if (line.Length > 0) Handle(line);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
        bool current;
        lock (_wlock) { current = _writer == writer; if (current) { _writer = null; _client = null; } }
        if (!current) return;   // replaced by a newer engine connection: leave its state alone
        Status = null; ConnectedAt = null;
        StatusChanged?.Invoke();
    }

    void Handle(string line)
    {
        JsonNode? msg;
        try { msg = JsonNode.Parse(line); } catch { return; }
        switch ((string?)msg?["type"])
        {
            case "hello":
                Version = (string?)msg["version"];
                RdpHelper = (bool?)msg["rdp"] ?? false;
                GStreamer = (string?)msg["gstreamer"];
                Adapters = msg["adapters"]?.DeepClone(); Elements = msg["elements"]?.DeepClone();
                HelloReceived?.Invoke();
                break;
            case "inkinput":   // 0.9: a touch on the room's screen
                InkInput?.Invoke(msg);
                break;
            case "rec":
            case "rec-end":
            case "rec-exported":
                RecordingMessage?.Invoke(msg);
                break;
            case "status":
                Status = msg; StatusAt = DateTime.UtcNow;
                if (msg["recordings"] is JsonArray recs) RecordingStatus?.Invoke(recs);
                // 1.2: remember every display output seen; one that disappears (cable out, screen dead) is reported.
                if (msg["outputs"] is JsonArray outs)
                {
                    var now = outs.Select(o => OutputLabel(o)).Where(x => x.Length > 0).Distinct().ToList();
                    var st = _store.Settings;
                    // QA: Windows can renumber outputs (DISPLAY1 → DISPLAY5) after a driver update or a reboot. As long as
                    // at least as many outputs as before are there, the new names simply become the known ones; only
                    // fewer outputs than before counts as a display gone.
                    var missing = new List<string>();
                    if (now.Count >= st.KnownOutputs.Count)
                    {
                        if (!now.OrderBy(x => x).SequenceEqual(st.KnownOutputs.OrderBy(x => x))) { st.KnownOutputs = now; _store.SaveSettings(st); }
                    }
                    else
                    {
                        int gone = st.KnownOutputs.Count - now.Count;
                        missing = st.KnownOutputs.Where(x => !now.Contains(x)).ToList();
                        if (missing.Count != gone) missing = new List<string> { gone == 1 ? "1 display output" : $"{gone} display outputs" };
                    }
                    if (!missing.SequenceEqual(_store.MissingOutputs)) { _store.MissingOutputs = missing; _store.Touch("engine"); }
                }
                // Several walls are placed on the engine's outputs: when the outputs change, place them again.
                if (_store.ExtraWalls.Count > 0 && msg["outputs"]?.ToJsonString() is string sig && sig != _outputsSig) { _outputsSig = sig; SendScene(); }
                if (msg["sources"] is JsonArray arr)
                {
                    var seen = new HashSet<string>();
                    foreach (var s in arr)
                    {
                        var id = (string?)s?["id"] ?? ""; seen.Add(id);
                        _store.SetSourceState(id, (string?)s?["state"] ?? "idle", (string?)s?["fmt"]);
                        if (s?["peak"] is JsonNode pk) _store.Peaks[id] = (int?)pk ?? -100; else _store.Peaks.TryRemove(id, out _);
                        if (s?["still"] is JsonNode sn) _store.Picture[id] = ((int?)sn ?? 0, (int?)s?["black"] ?? 0); else _store.Picture.TryRemove(id, out _);
                    }
                    foreach (var k in _store.Picture.Keys.Where(k => !seen.Contains(k)).ToList()) _store.Picture.TryRemove(k, out _);
                    // Sources the engine is no longer decoding go back to idle.
                    foreach (var s in _store.Sources.Where(x => x.State != "idle" && !seen.Contains(x.Id)).ToList())
                        _store.SetSourceState(s.Id, "idle", null);
                }
                StatusChanged?.Invoke();
                break;
            case "devices":
                Devices = msg["list"]?.DeepClone();
                AudioIn = msg["audioIn"]?.DeepClone(); AudioOut = msg["audioOut"]?.DeepClone(); Windows = msg["windows"]?.DeepClone();
                StatusChanged?.Invoke();
                // Capture devices the engine can see. New ones become HDMI sources automatically.
                // 22 Dec 2026 (V-Server): the check and the save were two steps on threads that run at once, and four
                // engine connections reporting together gave four "Input N" sources for one Magewell channel. Locked.
                // 31 Dec 2026 (first 14-input controller, 19 entries): a channel listed through DirectShow ("dshow:<name>")
                // is the same channel as "<name>", and new inputs are numbered in card and channel order.
                if (msg["list"] is JsonArray devs)
                    lock (_detectLock)
                    foreach (var name in devs.Select(d => (string?)d?["name"]).Where(n => !string.IsNullOrWhiteSpace(n)).OrderBy(n => n!.StartsWith("dshow:", StringComparison.OrdinalIgnoreCase)).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList())
                    {
                        if (name == null) continue;
                        if (_store.Sources.Any(s => s.Type == SourceTypes.Hdmi && SameChannel(s.Addr, name))) continue;
                        var n = _store.Sources.Count(s => s.Type == SourceTypes.Hdmi) + 1;
                        // Blackmagic DeckLink inputs come as "decklink:N"; their sound is in the signal.
                        var deck = name.StartsWith("decklink:");
                        _store.SaveSource(new Source { Id = Store.NewId("h"), Name = deck ? $"SDI {int.Parse(name[9..]) + 1}" : $"Input {n}", Type = SourceTypes.Hdmi, Addr = name, Fmt = "Detected", AudioDevice = deck ? "embedded" : null });
                        _store.Log(Actor.System, "Source", $"Found capture input \"{name}\"");
                    }
                break;
            case "snapshot" when (bool?)msg["png"] == true:
            case "srcsnap" when (bool?)msg["png"] == true:
            {
                var key = (string?)msg["type"] == "srcsnap" ? "src:" + (string?)msg["id"] : "wall:" + (string.IsNullOrEmpty((string?)msg["wall"]) ? "main" : (string?)msg["wall"]);
                byte[]? b = null;
                try { b = Convert.FromBase64String((string?)msg["jpeg"] ?? ""); } catch { }
                lock (_pngs) if (_pngs.Remove(key, out var t)) t.TrySetResult(b is { Length: > 0 } ? b : null);
                break;
            }
            case "snapshot":
            {
                var wid = (string?)msg["wall"]; if (string.IsNullOrEmpty(wid)) wid = "main";
                if ((bool?)msg["noink"] == true) wid += ":noink";
                byte[]? b = null;
                try { b = Convert.FromBase64String((string?)msg["jpeg"] ?? ""); } catch { }
                lock (_snaps)
                {
                    var cur = _snaps.GetValueOrDefault(wid);
                    _snaps[wid] = (null, DateTime.UtcNow, b ?? cur.pic);
                    cur.wait?.TrySetResult(b);
                }
                break;
            }
            case "srcsnap":
            {
                var id = (string?)msg["id"] ?? "";
                byte[]? jpg = null;
                try { jpg = Convert.FromBase64String((string?)msg["jpeg"] ?? ""); } catch { }
                var info = new SourcePicture(jpg, (string?)msg["state"] ?? "", (string?)msg["detail"] ?? "", (bool?)msg["controllable"] ?? false, (int?)msg["w"] ?? 0, (int?)msg["h"] ?? 0);
                lock (_srcSnaps) { _srcSnapCache[id] = (info, DateTime.UtcNow); if (_srcSnaps.Remove(id, out var t)) t.TrySetResult(info); }
                break;
            }
            case "log":
                _store.Log(Actor.System, "Engine", (string?)msg["text"] ?? "", (string?)msg["level"] == "warn" ? "Warning" : "OK");
                break;
        }
    }

    // ---------- 24 Dec 2026: the Simulator's virtual wall engine ----------
    /// <summary>A browser page (the Simulator) drawing the wall instead of the engine, when no real engine is connected.</summary>
    public bool VirtualEngine { get; private set; }
    public bool RealEngine { get { lock (_wlock) return _client != null; } }
    CancellationTokenSource? _virtualStop;
    sealed class LineWriter : TextWriter
    {
        readonly Action<string> _on; public LineWriter(Action<string> on) { _on = on; }
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void WriteLine(string? value) { if (value != null) _on(value); }
        public override void Write(char value) { }
    }
    /// <summary>Serves a virtual engine over a WebSocket until it closes or a real engine connects. clean turns each
    /// message into what a browser may see (no passwords, media as console addresses). False when a real engine is on.</summary>
    public async Task<bool> ServeVirtual(System.Net.WebSockets.WebSocket ws, Func<string, string?> clean, CancellationToken ct)
    {
        var ch = System.Threading.Channels.Channel.CreateUnbounded<string>();
        var vw = new LineWriter(line => { var c = clean(line); if (c != null) ch.Writer.TryWrite(c); });
        var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_wlock)
        {
            if (_client != null) return false;
            _virtualStop?.Cancel(); _virtualStop = stop; _writer = vw; VirtualEngine = true;
        }
        ConnectedAt = DateTime.UtcNow; _store.Log(Actor.System, "Simulator", "The simulator's virtual wall is drawing the wall");
        SendScene();
        var sender = Task.Run(async () =>
        {
            try { await foreach (var line in ch.Reader.ReadAllAsync(stop.Token)) await ws.SendAsync(Encoding.UTF8.GetBytes(line), System.Net.WebSockets.WebSocketMessageType.Text, true, stop.Token); }
            catch { }
        });
        var buf = new byte[1 << 16]; var sb = new MemoryStream();
        try
        {
            while (!stop.IsCancellationRequested && ws.State == System.Net.WebSockets.WebSocketState.Open)
            {
                var r = await ws.ReceiveAsync(buf, stop.Token);
                if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                sb.Write(buf, 0, r.Count);
                if (sb.Length > 16 << 20) break;   // a picture larger than 16 MB: not from our page
                if (r.EndOfMessage) { var line = Encoding.UTF8.GetString(sb.ToArray()); sb.SetLength(0); if (line.Length > 0) Handle(line); }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or System.Net.WebSockets.WebSocketException or IOException) { }
        bool current;
        lock (_wlock) { current = _writer == vw; if (current) { _writer = null; VirtualEngine = false; } }
        stop.Cancel(); ch.Writer.TryComplete();
        try { await sender; } catch { }
        if (current) { Status = null; ConnectedAt = null; StatusChanged?.Invoke(); _store.Log(Actor.System, "Simulator", "The simulator's virtual wall closed"); }
        try { if (ws.State == System.Net.WebSockets.WebSocketState.Open) await ws.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch { }
        return true;
    }

    public bool Send(object msg)
    {
        var line = JsonSerializer.Serialize(msg, Json.Opts);
        lock (_wlock)
        {
            if (_writer == null) return false;
            try { _writer.WriteLine(line); return true; } catch { _writer = null; return false; }
        }
    }

    /// <summary>Everything the engine needs to draw the layout on each wall.</summary>
    public object BuildScene()
    {
        var main = (Dictionary<string, object?>)WallScene(_store.Wall, true);
        if (_store.ExtraWalls.Count > 0)
        {
            main["region"] = RegionOf(_store.Wall);
            main["walls"] = _store.ExtraWalls.Select(w =>
                {
                    var d = (Dictionary<string, object?>)WallScene(w, false);
                    d["region"] = w.Network ? null : RegionOf(w);
                    d["virtual"] = w.Network;   // 1.5: drawn off-screen for its display nodes only
                    return d;
                })
                .Where(d => d["region"] != null || (bool)d["virtual"]!).ToList();
        }
        return main;
    }

    object WallScene(Wall wall, bool isMain)
    {
        var lay = isMain ? _store.OnWallLayout : _store.OnWallLayoutOf(wall.Id);
        var wins = new List<object>();
        // 14 Dec 2026: maintenance: no windows, a black wall or the maintenance slide on every display.
        var mt = _store.Settings.Maintenance;
        if (mt.On) lay = null;
        var hl = Highlight?.Invoke() ?? new();
        if (lay != null)
            foreach (var w in lay.Wins.OrderBy(w => w.Z))
            {
                var s = _store.Sources.FirstOrDefault(x => x.Id == w.Src);
                if (s == null) continue;
                if (Supervisor.SafeUntil > DateTime.UtcNow && Supervisor.LiveVideo(s.Type)) continue;   // 22 Dec 2026: crash-loop guard
                wins.Add(new
                {
                    w.Id, w.X, w.Y, w.W, w.H, w.Z, caption = w.Cap ? (string.IsNullOrWhiteSpace(w.Label) ? s.Name : w.Label) : null,
                    border = hl.ContainsKey(s.Id) ? "#e5484d" : w.Border ? w.Bcol : null, w.Crop, audio = w.Aud,
                    fit = w.Fit, opacity = w.Opacity, rotate = w.Rotate, flipH = w.FlipH, flipV = w.FlipV, labelPos = w.LabelPos,
                    vol = w.Vol, audioPrio = w.AudioPrio,
                    bright = w.Bright, contrast = w.Contrast, sat = w.Sat, hue = w.Hue, temp = w.Temp, gamma = w.Gamma, sharp = w.Sharp, key = w.Key, keyTol = w.KeyTol,
                    borderW = hl.ContainsKey(s.Id) ? Math.Max(w.BorderW, 10) : w.BorderW, blink = hl.TryGetValue(s.Id, out var bl) ? bl : w.Blink,
                    src = SrcDef(s, true)
                });
            }
        return new Dictionary<string, object?>
        {
            ["type"] = "scene",
            ["wallId"] = wall.Id,
            ["layout"] = lay?.Name,
            ["mode"] = _store.Settings.EngineMode,
            ["wall"] = new { wall.Name, wall.Cols, wall.Rows, wall.Dw, wall.Dh, Bg = mt.On ? "#000000" : string.IsNullOrEmpty(lay?.Bg) ? wall.Bg : lay!.Bg, wall.Bezel, wall.Led, wall.OutW, wall.OutH, wall.LedX, wall.LedY, wall.CabW, wall.CabH },
            ["background"] = lay?.BgImage is string bi && _store.Sources.FirstOrDefault(x => x.Id == bi && x.Type == SourceTypes.Image) is Source bs ? UriFor(bs) : null,
            ["backgroundId"] = lay?.BgImage,   // 24 Dec 2026: for the simulator's virtual wall (it shows the picture by its id)
            ["transition"] = _store.Settings.TransitionMs,
            ["shrink"] = _store.Settings.ShrinkPictures,   // 28 Dec 2026 (more cameras)
            ["lowBelow"] = _store.Settings.LowStreamBelow,
            ["watermark"] = Watermark?.Invoke(),
            ["message"] = mt.On ? (mt.Show == "black" ? null : new { text = mt.Text, style = "info", pos = "full", blink = false, span = true }) : _store.Settings.Messages.FirstOrDefault(m => Store.SameWall(m.Wall, wall.Id) && (m.Until == null || m.Until > DateTime.UtcNow)) is WallMessage wm
                ? new { text = wm.Text, style = wm.Style, pos = wm.Pos, blink = wm.Blink, span = wm.Span } : null,
            ["labels"] = new { size = _store.Settings.LabelSize, color = _store.Settings.LabelColor, bg = _store.Settings.LabelBg, bgOpacity = _store.Settings.LabelBgOpacity },
            ["audio"] = new { volume = _store.Settings.MasterVolume, mute = _store.Settings.MasterMute, @out = _store.Settings.AudioOut },
            // Sources the engine keeps running although they are not on the wall, to report their signal (room laptop cable).
            ["watch"] = isMain ? WatchList() : new List<object>(),
            ["windows"] = wins
        };
    }

    /// <summary>Room sources the engine keeps running off the wall, to see when someone starts presenting.</summary>
    List<object> WatchList()
    {
        var list = new List<object>();
        if (_store.Settings.RoomHdmi is string rh && _store.Sources.FirstOrDefault(x => x.Id == rh) is Source hs) list.Add(SrcDef(hs, false));
        if (_store.Settings.RoomMiracast && _store.Sources.FirstOrDefault(x => x.Id == "r-miracast") is Source ms) list.Add(SrcDef(ms, false));
        // 1.5: operator screens being sent now keep listening off the wall.
        // 1.7: counting people keeps the room camera running (unless it is already on the wall, or a laptop's call holds it).
        if (AiPresence.Instance?.WantsEngineCamera == true && _store.Settings.RoomCamera is string rc && _store.Sources.FirstOrDefault(x => x.Id == rc) is Source cs
            && !(_store.Settings is { RoomLayout: "camera", OnWall: "L-room" })) list.Add(SrcDef(cs, false));
        foreach (var id in Operators.LiveSenders.Keys) if (_store.Sources.FirstOrDefault(x => x.Id == id && x.Type == SourceTypes.Sender) is Source os) list.Add(SrcDef(os, false));
        return list;
    }

    public object SrcDef(Source s, bool withItems) => new
    {
        s.Id, s.Type, s.Name, uri = UriFor(s), s.Backup, uriLow = s.Type == SourceTypes.Stream ? s.AddrLow : null, s.Transport, s.LowLatency, s.Loop, s.ReconnectSec, s.Reload, s.Zoom,
        s.User, secret = Secrets.Unprotect(s.Secret), s.Width, s.Height, s.AudioDevice,
        // 1.2: speakers and delay come from the first window on a wall that plays this source's sound; the same values
        // go with every message about the source, so the engine never sees two versions of it.
        audioOut = SoundOf(s.Id)?.AudioOut, audioDelay = SoundOf(s.Id)?.AudioDelay ?? 0,
        s.Color, s.Bg, s.Speed, s.Interval,
        // A source cycle carries the sources it shows, so the engine can keep them all running.
        items = withItems && s.Type == SourceTypes.Cycle
            ? s.Items.Select(id => _store.Sources.FirstOrDefault(x => x.Id == id)).Where(x => x != null && x.Type != SourceTypes.Cycle).Select(x => SrcDef(x!, false)).ToList()
            : null
    };

    /// <summary>1.3: the speakers a source plays on (null = the default).</summary>
    public string? SoundDeviceOf(string srcId) => SoundOf(srcId)?.AudioOut;
    Win? SoundOf(string srcId)
    {
        foreach (var w in _store.Walls)
            if ((Store.SameWall(w.Id, "main") ? _store.OnWallLayout : _store.OnWallLayoutOf(w.Id)) is Layout l)
                if (l.Wins.FirstOrDefault(x => x.Src == srcId && x.Aud) is Win win) return win;
        return null;
    }

    /// <summary>The control server's own HTTP port, for pages the engine loads from it (PDF viewer).</summary>
    public static int HttpPort = 8080;

    string UriFor(Source s) => s.Type switch
    {
        SourceTypes.Share => $"http://127.0.0.1:{HttpPort}/room-receiver.html?slot={Uri.EscapeDataString(s.Addr)}&t={Uri.EscapeDataString(_store.Settings.RoomToken)}",
        SourceTypes.Welcome => $"http://127.0.0.1:{HttpPort}/room-welcome.html?t={Uri.EscapeDataString(_store.Settings.RoomToken)}",
        SourceTypes.Document => $"http://127.0.0.1:{HttpPort}/docview.html?id={Uri.EscapeDataString(s.Id)}&t={Uri.EscapeDataString(s.Token ?? "")}",
        SourceTypes.Media or SourceTypes.Image => Path.Combine(_store.MediaDir, s.Addr),
        _ => s.Addr
    };

    // 2 Jan 2027 (V-Server: one save of the display settings sent the same scene 19 times, and the engine went through
    // every one): a scene that is word for word the one this engine already has is not sent again. A new connection
    // (another writer) always gets it.
    string? _sceneSent; object? _sceneSentTo;
    public void SendScene()
    {
        var scene = BuildScene();
        var line = JsonSerializer.Serialize(scene, Json.Opts);
        bool same;
        lock (_wlock)
        {
            same = _writer != null && ReferenceEquals(_writer, _sceneSentTo) && line == _sceneSent;
            if (!same) { _sceneSent = line; _sceneSentTo = _writer; }
        }
        if (!same && !Send(scene)) lock (_wlock) { _sceneSent = null; _sceneSentTo = null; }
        if (NodeList?.Invoke() is object n) Send(new { type = "nodes", list = n });   // 1.5 display nodes
    }
    /// <summary>1.5: the display node streams the engine should serve (set by Nodes).</summary>
    public static Func<object>? NodeList;

    // ---------- soft KVM and live source pictures ----------
    readonly Dictionary<string, TaskCompletionSource<SourcePicture?>> _srcSnaps = new();
    readonly Dictionary<string, (SourcePicture pic, DateTime at)> _srcSnapCache = new();

    /// <summary>A picture of one source, started on demand if it is not on the wall. Cached for 100 ms per source.</summary>
    public async Task<SourcePicture?> SourceSnapshot(Source s, int width)
    {
        TaskCompletionSource<SourcePicture?> tcs;
        lock (_srcSnaps)
        {
            if (_srcSnapCache.TryGetValue(s.Id, out var c) && DateTime.UtcNow - c.at < TimeSpan.FromMilliseconds(40)) return c.pic;
            if (!_srcSnaps.TryGetValue(s.Id, out tcs!))
            {
                tcs = new TaskCompletionSource<SourcePicture?>(TaskCreationOptions.RunContinuationsAsynchronously);
                _srcSnaps[s.Id] = tcs;
                if (!Send(new { type = "srcsnap", id = s.Id, width = Math.Clamp(width, 160, 1920), src = SrcDef(s, true) })) { _srcSnaps.Remove(s.Id); return null; }
            }
        }
        var done = await Task.WhenAny(tcs.Task, Task.Delay(2000));
        if (done == tcs.Task) return tcs.Task.Result;
        lock (_srcSnaps) { _srcSnaps.Remove(s.Id); return _srcSnapCache.TryGetValue(s.Id, out var c) ? c.pic : null; }
    }

    readonly Dictionary<string, TaskCompletionSource<byte[]?>> _pngs = new();
    /// <summary>1.3: a full-quality PNG of a wall (source == null) or of one source.</summary>
    public async Task<byte[]?> Png(string? wallId, Source? source, int width)
    {
        var wid = string.IsNullOrEmpty(wallId) ? "main" : wallId;
        var key = source != null ? "src:" + source.Id : "wall:" + wid;
        TaskCompletionSource<byte[]?> tcs;
        lock (_pngs)
        {
            if (!_pngs.TryGetValue(key, out tcs!))
            {
                tcs = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pngs[key] = tcs;
                object m = source != null
                    ? new { type = "srcsnap", id = source.Id, width = Math.Clamp(width, 160, 1920), src = SrcDef(source, true), png = true }
                    : new { type = "snapshot", width = Math.Clamp(width, 160, 3840), wall = wid == "main" ? "" : wid, noink = false, png = true };
                if (!Send(m)) { _pngs.Remove(key); return null; }
            }
        }
        var done = await Task.WhenAny(tcs.Task, Task.Delay(6000));
        if (done == tcs.Task) return tcs.Task.Result;
        lock (_pngs) _pngs.Remove(key);
        return null;
    }

    /// <summary>Keyboard and mouse events for a VNC, RDP or web source.</summary>
    public bool Input(Source s, JsonElement events) => Send(new { type = "input", id = s.Id, src = SrcDef(s, true), events });

    /// <summary>A small JPEG of what a wall shows right now. Cached for 700 ms so many consoles cost one frame.</summary>
    public async Task<byte[]?> Snapshot(int width, string? wallId = null, bool fresh = false, bool noInk = false)
    {
        var wid0 = string.IsNullOrEmpty(wallId) ? "main" : wallId;
        var wid = noInk ? wid0 + ":noink" : wid0;
        TaskCompletionSource<byte[]?> tcs;
        lock (_snaps)
        {
            var cur = _snaps.GetValueOrDefault(wid);
            if (fresh)   // 0.9 whiteboard save: always a new, larger picture
            {
                tcs = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (cur.wait != null && !cur.wait.Task.IsCompleted) { var old = cur.wait; tcs.Task.ContinueWith(t => old.TrySetResult(t.Result)); }
                _snaps[wid] = (tcs, cur.at, cur.pic);
                if (!Send(new { type = "snapshot", width = Math.Clamp(width, 160, 3840), wall = wid0 == "main" ? "" : wid0, noink = noInk })) return null;
                goto wait;
            }
            if (cur.pic != null && DateTime.UtcNow - cur.at < TimeSpan.FromMilliseconds(700)) return cur.pic;
            if (cur.wait != null && !cur.wait.Task.IsCompleted) tcs = cur.wait;
            else
            {
                tcs = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
                _snaps[wid] = (tcs, cur.at, cur.pic);
                if (!Send(new { type = "snapshot", width = Math.Clamp(width, 160, 1920), wall = wid0 == "main" ? "" : wid0, noink = noInk })) return null;
            }
        }
        wait:
        var done = await Task.WhenAny(tcs.Task, Task.Delay(fresh ? 4000 : 1500));
        if (fresh) return done == tcs.Task ? tcs.Task.Result : null;
        lock (_snaps) return done == tcs.Task ? tcs.Task.Result : _snaps.GetValueOrDefault(wid).pic;
    }

    /// <summary>1.2: a display output's name for the missing-display check: the monitor's own name if known, and the output.</summary>
    // The output's own name (DISPLAY3) is the key: the monitor's name is read from its EDID and may come a moment later.
    public static string OutputLabel(JsonNode? o) => ((string?)o?["name"] ?? "").Replace(@"\\.\", "");
    /// <summary>Desktop rectangle of a wall from the engine's outputs (null = no outputs known, or none assigned).</summary>
    object? RegionOf(Wall w)
    {
        if (Status?["outputs"] is not JsonArray outs || outs.Count == 0) return null;
        var claimed = _store.ExtraWalls.SelectMany(x => x.Monitors).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mine = outs.Where(o => o != null && (w.Monitors.Count > 0
            ? w.Monitors.Contains((string?)o["name"] ?? "", StringComparer.OrdinalIgnoreCase)
            : w.Id == "main" && !claimed.Contains((string?)o["name"] ?? ""))).ToList();
        if (mine.Count == 0) return null;
        int L(JsonNode o, string k) => (int?)o[k] ?? 0;
        var x0 = mine.Min(o => L(o!, "x")); var y0 = mine.Min(o => L(o!, "y"));
        var x1 = mine.Max(o => L(o!, "x") + L(o!, "w")); var y1 = mine.Max(o => L(o!, "y") + L(o!, "h"));
        return new { x = x0, y = y0, w = x1 - x0, h = y1 - y0 };
    }
}

/// <summary>
/// Starts WallEngine.exe and restarts it if it ever exits, so a crash costs a second or two, not a dark wall.
/// Runs only on Windows and only when the engine is installed next to the server.
/// </summary>
public class Supervisor : BackgroundService
{
    readonly Store _store;
    readonly EngineLink _link;
    readonly ILogger<Supervisor> _log;
    Process? _proc;
    Stopwatch? _restartClock;
    public string EnginePath { get; }
    public bool Enabled => OperatingSystem.IsWindows() && File.Exists(EnginePath);
    public int Restarts { get; private set; }

    public Supervisor(Store store, EngineLink link, ILogger<Supervisor> log, IConfiguration cfg)
    {
        _store = store; _link = link; _log = log;
        EnginePath = cfg["EnginePath"] ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "engine", "WallEngine.exe"));
        _link.HelloReceived += () =>
        {
            if (_restartClock == null) return;
            var s = _restartClock.Elapsed.TotalSeconds; _restartClock = null;
            _store.Log(Actor.System, "Engine", $"Wall engine back in {s:0.0} s; restored {_store.OnWallLayout?.Name}");
        };
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!Enabled) { _log.LogWarning("Engine not started: {Path} not found (or not Windows). Start it by hand to test.", EnginePath); return; }
        var backoff = 1000;
        CloseLeftoverEngines();
        while (!ct.IsCancellationRequested)
        {
            // 14 Dec 2026: stopped for maintenance: wait until the time is up or someone starts it.
            while (Paused && !ct.IsCancellationRequested) await Task.Delay(1000, ct).ContinueWith(_ => { });
            if (ct.IsCancellationRequested) break;
            var started = DateTime.UtcNow;
            try
            {
                _proc = Process.Start(new ProcessStartInfo(EnginePath, $"--server 127.0.0.1:{EngineLink.Port}")
                { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(EnginePath)! });
                if (_proc == null) throw new Exception("Process.Start returned null");
                await _proc.WaitForExitAsync(ct);
                if (ct.IsCancellationRequested) break;
                var code = _proc.ExitCode;
                if (Paused) { backoff = 1000; continue; }
                // 22 Dec 2026: exit code 2 = another engine already runs (one per PC): an engine left over from a server
                // that crashed. Close it, then start ours.
                if (code == 2) { CloseLeftoverEngines(); }
                var why = CrashReason(code, started);
                NoteCrash(code);
                if (_restartClock == null)
                {
                    _store.Log(Actor.System, "Engine", $"Wall engine stopped (exit code {code}{why}); restarting", "Warning");
                    _restartClock = Stopwatch.StartNew();
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e)
            {
                _store.Log(Actor.System, "Engine", "Could not start the wall engine: " + e.Message, "Error");
            }
            // A crash loop backs off up to 30 s; a long healthy run resets the delay.
            backoff = DateTime.UtcNow - started > TimeSpan.FromMinutes(2) ? 1000 : Math.Min(backoff * 2, 30000);
            Restarts++;
            await Task.Delay(_restartClock != null && backoff <= 2000 ? 300 : backoff, ct).ContinueWith(_ => { });
        }
        try { _link.Send(new { type = "quit" }); _proc?.WaitForExit(1500); if (_proc is { HasExited: false }) _proc.Kill(); } catch { }
    }

    // ---------- 22 Dec 2026 (V-Server crash): leftover engines, crash reasons, a crash-loop guard ----------
    /// <summary>Engines still running that this server did not start (left over from a server that crashed).</summary>
    void CloseLeftoverEngines()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(EnginePath)))
            {
                if (_proc != null && !_proc.HasExited && p.Id == _proc.Id) continue;
                string? path = null; try { path = p.MainModule?.FileName; } catch { }
                if (path != null && !string.Equals(Path.GetFullPath(path), Path.GetFullPath(EnginePath), StringComparison.OrdinalIgnoreCase)) continue;   // another install's display-node player
                _store.Log(Actor.System, "Engine", $"Closed a wall engine left over from an earlier start (process {p.Id})", "Warning");
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }
        }
        catch { }
    }

    /// <summary>The last crash the engine recorded (crash\engine-crash.json): for the diagnose file and the console.</summary>
    public static JsonNode? LastCrash { get; private set; }
    static string CrashName(long code) => (uint)code switch
    {
        0xC0000005 => "access violation", 0xC0000409 => "stopped by a fatal error", 0xC00000FD => "stack overflow",
        0xC0000374 => "memory damaged (heap)", 0xC0000017 or 0xC000012D => "out of memory", 0x80000003 => "breakpoint", _ => ""
    };
    string CrashReason(int code, DateTime started)
    {
        var name = CrashName(code);
        string where = "";
        try
        {
            var f = Path.Combine(Keeper.DataDir, "crash", "engine-crash.json");
            if (File.Exists(f) && File.GetLastWriteTimeUtc(f) >= started.AddSeconds(-1))
            {
                var j = JsonNode.Parse(File.ReadAllText(f)); LastCrash = j;
                var mod = (string?)j?["module"]; var off = (string?)j?["offset"]; var what = (string?)j?["what"];
                where = !string.IsNullOrEmpty(what) ? $"; {what}" : !string.IsNullOrEmpty(mod) && mod != "unknown" ? $" in {mod} at {off}" : "";
            }
        }
        catch { }
        return (name.Length > 0 ? $", {name}" : "") + where;
    }

    readonly List<DateTime> _crashes = new();
    /// <summary>While set, the wall shows no live video (capture inputs, video files, streams): the crash-loop guard.</summary>
    public static DateTime? SafeUntil { get; private set; }
    void NoteCrash(int code)
    {
        if (code == 0 || code == 2) return;   // a normal exit, or the one-engine-per-PC rule
        var now = DateTime.UtcNow;
        _crashes.Add(now); _crashes.RemoveAll(t => now - t > TimeSpan.FromMinutes(3));
        if (_crashes.Count >= 4 && (SafeUntil == null || SafeUntil < now))
        {
            SafeUntil = now.AddMinutes(10); _crashes.Clear();
            _store.Log(Actor.System, "Engine", "The wall engine stopped 4 times in 3 minutes. For 10 minutes the wall shows no live video (capture inputs, video files, streams and cameras); pictures, web pages and messages stay. Then everything is tried again. The reason of the last stop is in the event log line before this one and in the diagnose file.", "Error");
            _store.Touch("engine");
            _ = Task.Delay(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1))).ContinueWith(_ => { if (SafeUntil <= DateTime.UtcNow) { SafeUntil = null; _store.Log(Actor.System, "Engine", "Live video is back on the wall after the crash-loop pause"); _link.SendScene(); } });
        }
    }
    public static bool LiveVideo(string type) => type is SourceTypes.Hdmi or SourceTypes.Media or SourceTypes.Stream;   // cameras are streams

    // ---------- 14 Dec 2026: stop the engine for maintenance ----------
    public DateTime? PausedUntil { get; private set; }
    public bool PausedForever { get; private set; }
    public string PausedBy { get; private set; } = "";
    public bool Paused
    {
        get
        {
            if (PausedForever) return true;
            if (PausedUntil is DateTime u) { if (DateTime.UtcNow < u) return true; PausedUntil = null; _store.Done("engine"); _store.Log(Actor.System, "Engine", "Maintenance time is up: starting the wall engine again"); }
            return false;
        }
    }
    /// <summary>Stops the engine for minutes (0 = until someone starts it); the wall shows the Windows desktop meanwhile.</summary>
    public void Pause(Actor who, int minutes)
    {
        PausedForever = minutes <= 0; PausedUntil = minutes > 0 ? DateTime.UtcNow.AddMinutes(minutes) : null; PausedBy = who.Name;
        _store.Done("engine");
        _store.Log(who, "Engine", minutes > 0 ? $"Stopped the wall engine for maintenance ({minutes} min)" : "Stopped the wall engine for maintenance (until started)", "Warning");
        if (!_link.Send(new { type = "quit" }) && _proc is { HasExited: false }) { try { _proc.Kill(); } catch { } }
        _ = Task.Delay(3000).ContinueWith(_ => { try { if (_proc is { HasExited: false }) _proc.Kill(); } catch { } });
    }
    public void Resume(Actor who)
    {
        if (!PausedForever && PausedUntil == null) return;
        PausedForever = false; PausedUntil = null; PausedBy = "";
        _restartClock = Stopwatch.StartNew(); _store.Done("engine"); _store.Log(who, "Engine", "Started the wall engine again after maintenance");
    }

    /// <summary>Asks the engine to quit; the loop above starts it again and logs how long that took.</summary>
    public void Restart(Actor who)
    {
        _store.Log(who, "Engine", "Restart of the wall engine requested");
        _restartClock = Stopwatch.StartNew();
        if (!_link.Send(new { type = "quit" }) && _proc is { HasExited: false }) { try { _proc.Kill(); } catch { } }
        _ = Task.Delay(3000).ContinueWith(_ => { try { if (_proc is { HasExited: false } && !_link.Connected) _proc.Kill(); } catch { } });
    }
}

public record SourcePicture(byte[]? Jpeg, string State, string Detail, bool Controllable, int W, int H);
