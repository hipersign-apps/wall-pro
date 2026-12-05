using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 0.9 step 3, bring your own meeting: a laptop running Teams, Zoom, Meet or Webex uses the room's camera, microphone
/// and speakers. The room side is byom-room.html, kept running by this class in a small off-screen Edge window on
/// the controller: it opens the room camera and microphone (with echo cancellation) and plays the laptop's meeting
/// sound on the room speakers, so the cancellation hears what the room hears. The laptop side is connect.html
/// (inside the Hipersign Room Connect app): it receives the camera and microphone and sends the meeting sound back.
/// Media goes peer to peer (WebRTC); only signalling passes through here:
///   laptop → server: offer is never sent by the laptop; {type:"answer"|"ice"} relayed to the room page
///   room   → server: {type:"devices", cams, mics, speakers}, {type:"offer"|"ice"} relayed to the laptop, {type:"live", ...}
///   server → room:   {type:"laptop", name, cam, mic, speaker}, {type:"bye"}, {type:"config", cam, mic, speaker}
///   server → laptop: {type:"joined", room}, {type:"ended", reason}
/// </summary>
public class Byom : BackgroundService
{
    readonly Store _store;
    readonly Room _room;
    readonly ILogger<Byom> _log;
    readonly object _lock = new();
    Room.Peer? _roomPage, _laptop;
    string? _laptopName, _laptopFrom;
    DateTime _since;
    JsonNode? _devices, _live;
    Process? _browser;
    string? _browserProblem;

    public Byom(Store store, Room room, ILogger<Byom> log) { _store = store; _room = room; _log = log; room.Ended += () => Disconnect("The meeting has ended. Thank you!"); }

    Settings S => _store.Settings;
    public bool RoomPageOnline { get { lock (_lock) return _roomPage != null; } }
    /// <summary>1.0: the laptop using the room's camera and microphone, if any.</summary>
    public string? LaptopName { get { lock (_lock) return _laptop == null ? null : _laptopName; } }

    /// <summary>4 Dec 2026: the room camera is switched off for the laptop (privacy); the microphone keeps working.</summary>
    bool _camOff;
    public bool CameraSending { get { lock (_lock) return _laptop != null && !_camOff; } }
    /// <summary>1.7: a laptop is connected, so the room page may hold the camera (the engine must leave it alone).</summary>
    public bool LaptopConnected { get { lock (_lock) return _laptop != null; } }
    public async Task SetCamera(bool on, Actor who)
    {
        Room.Peer? rp; lock (_lock) { _camOff = !on; rp = _roomPage; }
        if (rp != null) await rp.Post(new { type = "cam", on });
        _store.Log(who, "Room", on ? "Room camera on for the laptop" : "Room camera off for the laptop (microphone still on)");
        _store.Touch("room");
    }

    public object View() { lock (_lock) return new
    {
        on = S.ByomOn, roomPage = _roomPage != null, browser = _browserProblem, camOff = _camOff,
        laptop = _laptop == null ? null : new { name = _laptopName, from = _laptopFrom, since = _since.ToString("o") },
        devices = _devices, live = _live, camera = S.ByomCamera, mic = S.ByomMic, speaker = S.ByomSpeaker
    }; }

    // 1.6e: with face recognition on, the room page sends a camera frame every 3 s while it holds the camera.
    object Config() => new { type = "config", cam = S.ByomCamera, mic = S.ByomMic, speaker = S.ByomSpeaker, faces = S.AiOn && (S.AiFaces || S.AiPresence || S.AiFraming || S.AiPtzTrack), framing = S.AiOn && S.AiFraming };

    /// <summary>1.8 one-touch join: the booked meeting's link goes to the laptop connected with Room Connect, which opens
    /// it in Teams, Zoom, Meet or Webex with the room's camera, microphone and speakers already chosen.</summary>
    public async Task<string?> Join(string url, string title)
    {
        Room.Peer? lp; lock (_lock) lp = _laptop;
        if (lp == null) return "Connect a laptop with Room Connect first, then press Join: the meeting opens on it with the room's camera, microphone and speakers.";
        await lp.Post(new { type = "join", url, title });
        return null;
    }

    /// <summary>1.7: the part of the camera picture the laptop's call should show (null = all of it).</summary>
    public async Task SendFraming(double[]? crop)
    {
        Room.Peer? rp; lock (_lock) rp = _laptop != null ? _roomPage : null;
        if (rp != null) try { await rp.Post(new { type = "framing", crop = crop ?? new double[4] }); } catch { }
    }

    public async Task SettingsChanged()
    {
        Room.Peer? rp; lock (_lock) rp = _roomPage;
        if (rp != null) await rp.Post(Config());
        if (!S.ByomOn) await Disconnect("Bring your own meeting was switched off.");
    }

    public async Task Disconnect(string reason)
    {
        Room.Peer? lp, rp; lock (_lock) { lp = _laptop; rp = _roomPage; }
        if (lp != null) { await lp.Post(new { type = "ended", reason }); try { await lp.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "ended", CancellationToken.None); } catch { } }
        if (rp != null) await rp.Post(new { type = "bye" });
        lock (_lock) _camOff = false;   // the next meeting starts with the camera allowed again
    }

    // ---------- the room page (off-screen Edge on the controller) ----------
    public async Task ServeRoom(WebSocket ws, CancellationToken ct)
    {
        var me = new Room.Peer { Ws = ws };
        Room.Peer? old, lp;
        // 1.1: one room media page only. A second one (an extra window or tab) is told to close itself, and the
        // running one keeps its camera and microphone.
        lock (_lock) old = _roomPage;
        if (old != null && old.Ws.State == WebSocketState.Open)
        {
            await me.Post(new { type = "close", reason = "Another room media window is already running." });
            try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "duplicate", CancellationToken.None); } catch { }
            return;
        }
        lock (_lock) { _roomPage = me; lp = _laptop; }
        await me.Post(Config());
        if (lp != null) await me.Post(new { type = "laptop", name = _laptopName });
        _store.Touch("room");
        try
        {
            await foreach (var msg in Room.Messages(ws, ct))
            {
                var t = Room.TypeOf(msg);
                if (t is "offer" or "ice") { lock (_lock) lp = _laptop; if (lp != null) await lp.Relay(msg); }
                else if (t == "devices") { lock (_lock) _devices = JsonNode.Parse(msg); _store.Touch("room"); }
                else if (t == "live") { lock (_lock) _live = JsonNode.Parse(msg); }
                else if (t == "problem") { var why = (string?)JsonNode.Parse(msg)?["text"]; _store.Log(Actor.System, "Room", "Bring your own meeting: " + why); lock (_lock) lp = _laptop; if (lp != null) await lp.Post(new { type = "problem", text = why }); }
            }
        }
        finally { lock (_lock) if (_roomPage == me) { _roomPage = null; _live = null; } _store.Touch("room"); }
    }

    // ---------- the laptop (Hipersign Room Connect) ----------
    public async Task ServeLaptop(WebSocket ws, string code, string name, string from, CancellationToken ct)
    {
        var me = new Room.Peer { Ws = ws };
        if (!S.ByomOn) { await me.Post(new { type = "ended", reason = "This room does not offer its camera and microphone. An administrator can switch it on in the Wall Pro console: Meeting room → Bring your own meeting." }); return; }
        if (_room.CheckCode(code, from) is string bad) { await me.Post(new { type = "ended", reason = bad }); return; }
        name = string.IsNullOrWhiteSpace(name) ? "Laptop" : name.Trim()[..Math.Min(40, name.Trim().Length)];
        Room.Peer? rp, old;
        lock (_lock) { old = _laptop; rp = _roomPage; }
        if (old != null && _laptopFrom != from)
        { await me.Post(new { type = "ended", reason = $"{_laptopName} is using the room's camera and microphone. Ask them to disconnect first." }); return; }
        if (old != null) try { await old.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "replaced", CancellationToken.None); } catch { }
        if (rp == null) { await me.Post(new { type = "ended", reason = "The room's camera and microphone are not ready yet (the room media window is not running). Try again in a minute." }); return; }
        lock (_lock) { _laptop = me; _laptopName = name; _laptopFrom = from; _since = DateTime.UtcNow; }
        _store.Log(new Actor("byom", name, Roles.Operator), "Room", $"{name} is using the room's camera and microphone (from {from})");
        _store.Touch("room");
        _room.MeetingStarting();
        await me.Post(new { type = "joined", room = S.RoomName });
        bool camOff; lock (_lock) camOff = _camOff;
        await rp.Post(new { type = "laptop", name, camOff });
        try
        {
            await foreach (var msg in Room.Messages(ws, ct))
            {
                var t = Room.TypeOf(msg);
                if (t is "answer" or "ice") { lock (_lock) rp = _roomPage; if (rp != null) await rp.Relay(msg); }
                else if (t == "restart") { lock (_lock) rp = _roomPage; if (rp != null) await rp.Post(new { type = "laptop", name }); }
            }
        }
        finally
        {
            bool mine; lock (_lock) { mine = _laptop == me; if (mine) { _laptop = null; _laptopName = null; _laptopFrom = null; } rp = _roomPage; }
            if (mine)
            {
                if (rp != null) await rp.Post(new { type = "bye" });
                _store.Log(new Actor("byom", name, Roles.Operator), "Room", $"{name} stopped using the room's camera and microphone");
                _store.Touch("room");
            }
        }
    }

    // ---------- keeps the room page running in Edge (Windows) ----------
    static string? FindBrowser()
    {
        var env = Environment.GetEnvironmentVariable("WALLPRO_BYOM_BROWSER");
        if (!string.IsNullOrEmpty(env)) return File.Exists(env) ? env : null;
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
        {
            var p = Path.Combine(root, "Microsoft", "Edge", "Application", "msedge.exe");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(4000, ct).ContinueWith(_ => { });
        var fails = 0; var lastLaunch = DateTime.MinValue; var tries = 0;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var since = DateTime.UtcNow - lastLaunch;
                if (!S.ByomOn) { Kill(); _browserProblem = null; tries = 0; }
                else if (RoomPageOnline) { tries = 0; fails = 0; _browserProblem = null; }
                // 1.1: start the window only when no room page is connected, give it a minute to load, and stop
                // after three tries (Edge can hand the window to an Edge that is already open and exit at once,
                // which used to open a new window every few seconds). Then try again every 10 minutes.
                else if (since < TimeSpan.FromSeconds(60) || (tries >= 3 && since < TimeSpan.FromMinutes(10)))
                {
                    if (tries >= 3) _browserProblem = "The room media window did not start. Close any open \"Hipersign room media\" windows; Wall Pro tries again every 10 minutes.";
                }
                else
                {
                    if (tries >= 3) tries = 0;
                    Kill();
                    tries++; lastLaunch = DateTime.UtcNow;
                    var exe = FindBrowser();
                    if (exe == null) _browserProblem = OperatingSystem.IsWindows() ? "Microsoft Edge is not installed; the room camera and microphone need it." : "The room media window runs on Windows only.";
                    else
                    {
                        var profile = Path.Combine(_store.DataDir, "byom-browser");
                        var url = $"http://127.0.0.1:{EngineLink.HttpPort}/byom-room.html?t={Uri.EscapeDataString(S.RoomToken)}";
                        // Off-screen app window: real devices, sound to the chosen speaker, never on the wall. Permission
                        // prompts are answered automatically (it only ever opens this local page).
                        var args = $"--app=\"{url}\" --user-data-dir=\"{profile}\" --use-fake-ui-for-media-stream --autoplay-policy=no-user-gesture-required " +
                                   "--window-position=-32000,-32000 --window-size=480,360 --no-first-run --no-default-browser-check --disable-features=Translate,msEdgeSidebarV2 " +
                                   "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling " +
                                   (Environment.GetEnvironmentVariable("WALLPRO_BYOM_BROWSER_ARGS") ?? "");
                        _browser = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = false });
                        if (fails++ > 0) _store.Log(Actor.System, "Room", $"Room media window started again (try {tries})");
                    }
                }
            }
            catch (Exception e) { _browserProblem = "Could not start the room media window: " + e.Message; _log.LogWarning(e, "BYOM browser"); }
            await Task.Delay(TimeSpan.FromSeconds(5), ct).ContinueWith(_ => { });
        }
        Kill();
    }

    void Kill() { try { if (_browser != null && !_browser.HasExited) _browser.Kill(true); } catch { } _browser = null; }
}
