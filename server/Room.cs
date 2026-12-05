using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// Meeting room mode: up to four people share their screens from a browser (WebRTC, no app), the wall changes layout
/// by itself, and End meeting clears everything and changes the code.
///
/// Signalling only passes through here; the video goes straight from the laptop to the engine's web view
/// (room-receiver.html, one per share slot). Messages:
///   presenter → server: {type:"offer"|"ice", ...}        relayed to that slot's receiver
///   receiver  → server: {type:"answer"|"ice", ...}       relayed to the presenter
///   server → presenter: {type:"slot", slot}, {type:"ready"} (receiver is listening, send an offer), {type:"ended", reason}
///   server → receiver:  {type:"presenter", name}, {type:"stop"}
/// </summary>
public class Room
{
    public const int Slots = 4;
    public static int HttpsPort = 8443;
    readonly Store _store;
    readonly ScreenControl _screens;
    readonly object _lock = new();
    readonly Dictionary<string, Pending> _pending = new();
    bool _wired;                      // the room's HDMI cable has a picture
    DateTime _idleSince = DateTime.UtcNow;
    bool _asleep;

    public record Pending(string Id, string Name, string From, DateTime Since, TaskCompletionSource<bool> Answer);
    public List<Pending> Waiting { get { lock (_lock) return _pending.Values.OrderBy(p => p.Since).ToList(); } }
    public bool Wired => _wired;
    readonly Peer?[] _senders = new Peer?[Slots + 1];
    readonly Peer?[] _receivers = new Peer?[Slots + 1];
    readonly ConcurrentDictionary<string, (int fails, DateTime since)> _codeFails = new();

    public record Presenter(int Slot, string Name, string From, DateTime Since);

    internal sealed class Peer
    {
        public required WebSocket Ws;
        public readonly SemaphoreSlim Send = new(1, 1);
        public Presenter? Who;
        public async Task Post(object msg)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(msg, Json.Opts);
            await Send.WaitAsync();
            try { if (Ws.State == WebSocketState.Open) await Ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
            catch { }
            finally { Send.Release(); }
        }
        public async Task Relay(string json)
        {
            await Send.WaitAsync();
            try { if (Ws.State == WebSocketState.Open) await Ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None); }
            catch { }
            finally { Send.Release(); }
        }
    }

    public Room(Store store, ScreenControl screens) { _store = store; _screens = screens; }

    public List<Presenter> Presenters
    {
        get
        {
            lock (_lock)
            {
                var list = _senders.Where(p => p?.Who != null).Select(p => p!.Who!).ToList();
                if (_airplay != null) list.Add(_airplay);
                if (_miracast != null) list.Add(_miracast);
                return list.OrderBy(p => p.Slot).ToList();
            }
        }
    }

    // ---------- Miracast (Android, Windows laptops) ----------
    // Windows' Wireless Display app receives the phone; the engine captures it as r-miracast and reports
    // "playing" with "Connected: <name>" while someone projects. Miracast is "screen 9" in lists.
    public const int MiracastSlot = 9;
    Presenter? _miracast;
    /// <summary>Set by the Miracast service: ends the projection (restarts the Wireless Display app).</summary>
    public Action? KickMiracast;

    void FollowMiracast()
    {
        var src = _store.Sources.FirstOrDefault(x => x.Id == "r-miracast");
        var on = _store.Settings.RoomMiracast && src?.State == "playing";
        var name = src?.Fmt is string f && f.Contains(": ") ? f[(f.IndexOf(": ") + 2)..].Trim() : "Miracast device";
        if (name.Length == 0) name = "Miracast device";
        bool changed = false;
        lock (_lock)
        {
            if (on && (_miracast == null || _miracast.Name != name)) { _miracast = new Presenter(MiracastSlot, name, "Miracast", _miracast?.Since ?? DateTime.UtcNow); changed = true; }
            else if (!on && _miracast != null) { _miracast = null; changed = true; }
        }
        if (!changed) return;
        _store.Log(new Actor("share", name, Roles.Operator), "Room", on ? $"{name} started projecting with Miracast" : "Miracast projection ended");
        _store.Touch("room");
        if (on) Wake();
        ApplyLayout();
    }

    // ---------- AirPlay (iPhone, iPad, Mac) ----------
    // The AirPlay helper (AirPlay.cs) reports devices; AirPlay is "screen 0" and shows as the r-airplay source.
    Presenter? _airplay;
    string? _airplayAdmitted;
    int _airplayConnections;
    /// <summary>Set by the AirPlay helper: drops the device that is mirroring (restarts the helper).</summary>
    public Action? KickAirPlay;

    /// <summary>A device asks to mirror. Answers at once, or after the host approves when approval is on.</summary>
    public async Task<bool> AirPlayRequest(string name, string model)
    {
        name = string.IsNullOrWhiteSpace(name) ? (string.IsNullOrWhiteSpace(model) ? "iPhone or iPad" : model.Trim()) : name.Trim();
        name = name[..Math.Min(40, name.Length)];
        var from = "AirPlay" + (string.IsNullOrWhiteSpace(model) ? "" : $" ({model.Trim()})");
        if (_store.Settings.RoomApprove)
        {
            var p = new Pending(Store.NewId("q"), name, from, DateTime.UtcNow, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            lock (_lock) _pending[p.Id] = p;
            _store.Touch("room");
            // The device waits for the answer; UxPlay gives up after a minute.
            var done = await Task.WhenAny(p.Answer.Task, Task.Delay(TimeSpan.FromSeconds(55)));
            lock (_lock) _pending.Remove(p.Id);
            _store.Touch("room");
            if (done != p.Answer.Task || !p.Answer.Task.Result)
            {
                _store.Log(Actor.System, "Room", $"AirPlay from {name} was {(done == p.Answer.Task ? "declined" : "not answered")}");
                return false;
            }
        }
        lock (_lock) _airplayAdmitted = name;
        if (_airplayConnections > 0) AirPlayStarted();
        return true;
    }

    /// <summary>Number of open AirPlay connections, from the helper.</summary>
    public void AirPlayConnections(int n)
    {
        bool start = false, stop = false;
        lock (_lock)
        {
            _airplayConnections = n;
            if (n > 0 && _airplay == null && _airplayAdmitted != null) start = true;
            if (n == 0) { _airplayAdmitted = null; stop = _airplay != null; }
        }
        if (start) AirPlayStarted();
        if (stop) AirPlayEnded();
    }

    /// <summary>The helper stopped (crash, settings change): nobody is mirroring any more.</summary>
    public void AirPlayReset() { lock (_lock) { _airplayAdmitted = null; _airplayConnections = 0; } if (_airplay != null) AirPlayEnded(); }

    void AirPlayStarted()
    {
        string name;
        lock (_lock)
        {
            if (_airplay != null || _airplayAdmitted == null) return;
            name = _airplayAdmitted;
            _airplay = new Presenter(0, name, "AirPlay", DateTime.UtcNow);
        }
        _store.Log(new Actor("share", name, Roles.Operator), "Room", $"{name} started mirroring with AirPlay");
        _store.Touch("room");
        Wake();
        ApplyLayout();
    }

    void AirPlayEnded()
    {
        Presenter? was; lock (_lock) { was = _airplay; _airplay = null; }
        if (was == null) return;
        _store.Log(new Actor("share", was.Name, Roles.Operator), "Room", $"{was.Name} stopped mirroring with AirPlay");
        _store.Touch("room");
        ApplyLayout();
    }

    // ---------- presenters ----------
    /// <summary>Checks a room code typed by a visitor; null when right, otherwise the reason. Ten wrong codes block that address for ten minutes.</summary>
    public string? CheckCode(string code, string from)
    {
        if (_codeFails.TryGetValue(from, out var f) && f.fails >= 10 && DateTime.UtcNow - f.since < TimeSpan.FromMinutes(10)) return "Too many wrong codes. Wait ten minutes and try again.";
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes((code ?? "").Trim()), Encoding.UTF8.GetBytes(_store.Settings.RoomCode)))
        {
            _codeFails.AddOrUpdate(from, _ => (1, DateTime.UtcNow), (_, v) => DateTime.UtcNow - v.since > TimeSpan.FromMinutes(10) ? (1, DateTime.UtcNow) : (v.fails + 1, v.since));
            return "That code is not right. Check the code on the screen.";
        }
        _codeFails.TryRemove(from, out _);
        return null;
    }

    public async Task ServeSender(WebSocket ws, string code, string name, string from, CancellationToken ct)
    {
        var me = new Peer { Ws = ws };
        if (CheckCode(code, from) is string bad) { await me.Post(new { type = "ended", reason = bad }); return; }
        name = string.IsNullOrWhiteSpace(name) ? "Presenter" : name.Trim()[..Math.Min(40, name.Trim().Length)];
        if (_store.Settings.RoomApprove)
        {
            var p = new Pending(Store.NewId("q"), name, from, DateTime.UtcNow, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            lock (_lock) _pending[p.Id] = p;
            _store.Touch("room");
            await me.Post(new { type = "pending" });
            var done = await Task.WhenAny(p.Answer.Task, Task.Delay(TimeSpan.FromMinutes(3), ct).ContinueWith(_ => { }));
            lock (_lock) _pending.Remove(p.Id);
            _store.Touch("room");
            if (done != p.Answer.Task || !p.Answer.Task.Result)
            {
                await me.Post(new { type = "ended", reason = done == p.Answer.Task ? "The host declined your share." : "The host did not answer. Try again." });
                return;
            }
        }
        int slot = 0;
        lock (_lock)
        {
            for (int i = 1; i <= Slots && slot == 0; i++) if (_senders[i] == null) slot = i;
            if (slot > 0) { me.Who = new Presenter(slot, name, from, DateTime.UtcNow); _senders[slot] = me; }
        }
        if (slot == 0) { await me.Post(new { type = "ended", reason = $"{Slots} people are already sharing. Ask one of them to stop." }); return; }
        _store.Log(new Actor("share", name, Roles.Operator), "Room", $"{name} started sharing on screen {slot} (from {from})");
        await me.Post(new { type = "slot", slot });
        _store.Touch("room");
        Wake();
        ApplyLayout();
        Peer? rx; lock (_lock) rx = _receivers[slot];
        if (rx != null) { await rx.Post(new { type = "presenter", name }); await me.Post(new { type = "ready" }); }
        try
        {
            await foreach (var msg in Messages(ws, ct))
            {
                var t = TypeOf(msg);
                if (t is "offer" or "ice") { lock (_lock) rx = _receivers[slot]; if (rx != null) await rx.Relay(msg); }
            }
        }
        finally
        {
            bool mine;
            lock (_lock) { mine = _senders[slot] == me; if (mine) _senders[slot] = null; rx = _receivers[slot]; }
            if (mine)
            {
                if (rx != null) await rx.Post(new { type = "stop" });
                _store.Log(new Actor("share", name, Roles.Operator), "Room", $"{name} stopped sharing on screen {slot}");
                _store.Touch("room");
                ApplyLayout();
            }
        }
    }

    // ---------- the engine's receiver pages ----------
    public async Task ServeReceiver(WebSocket ws, int slot, CancellationToken ct)
    {
        if (slot < 1 || slot > Slots) return;
        var me = new Peer { Ws = ws };
        Peer? old, tx;
        lock (_lock) { old = _receivers[slot]; _receivers[slot] = me; tx = _senders[slot]; }
        if (old != null) { try { await old.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "replaced", CancellationToken.None); } catch { } }
        if (tx?.Who != null) { await me.Post(new { type = "presenter", name = tx.Who.Name }); await tx.Post(new { type = "ready" }); }
        try
        {
            await foreach (var msg in Messages(ws, ct))
            {
                var t = TypeOf(msg);
                if (t is "answer" or "ice") { lock (_lock) tx = _senders[slot]; if (tx != null) await tx.Relay(msg); }
                else if (t == "hello") { lock (_lock) tx = _senders[slot]; if (tx?.Who != null) { await me.Post(new { type = "presenter", name = tx.Who.Name }); await tx.Post(new { type = "ready" }); } }
            }
        }
        finally { lock (_lock) if (_receivers[slot] == me) _receivers[slot] = null; }
    }

    // ---------- operator actions ----------
    public async Task Stop(int slot, Actor who, string reason = "The host stopped your share.")
    {
        if (slot == MiracastSlot)
        {
            if (_miracast == null) return;
            _store.Log(who, "Room", $"Stopped {_miracast.Name}'s Miracast projection");
            KickMiracast?.Invoke();
            return;
        }
        if (slot == 0)
        {
            Presenter? ap; lock (_lock) ap = _airplay;
            if (ap == null) return;
            _store.Log(who, "Room", $"Stopped {ap.Name}'s AirPlay mirroring");
            KickAirPlay?.Invoke();
            return;
        }
        Peer? tx; lock (_lock) tx = slot is >= 1 and <= Slots ? _senders[slot] : null;
        if (tx == null) return;
        _store.Log(who, "Room", $"Stopped {tx.Who?.Name}'s share on screen {slot}");
        await tx.Post(new { type = "ended", reason });
        try { await tx.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "stopped", CancellationToken.None); } catch { }
    }

    /// <summary>0.9: End meeting also ends anything else tied to the meeting (the laptop using the room's camera).</summary>
    public event Func<Task>? Ended;

    /// <summary>4 Dec 2026: when the current meeting started (Start meeting, a booked meeting, or the first share); null
    /// after End meeting.</summary>
    public DateTime? MeetingSince { get; private set; }

    /// <summary>4 Dec 2026: Start meeting: screens on, the meeting room on the wall, the camera stays off until someone
    /// turns it on (or a laptop asks for it with Room Connect).</summary>
    public void StartMeeting(Actor who)
    {
        MeetingSince ??= DateTime.UtcNow;
        _store.Log(who, "Room", "Started the meeting");
        Wake();
        ShowRoom?.Invoke();
        ApplyLayout(force: true);
        _store.Touch("room");
    }
    /// <summary>Set at start: puts the meeting room layout on the wall.</summary>
    public Action? ShowRoom;

    public async Task EndMeeting(Actor who)
    {
        MeetingSince = null;
        if (Ended != null) try { await Ended(); } catch { }
        for (int i = 0; i <= Slots; i++) await Stop(i, who, "The meeting has ended. Thank you!");
        await Stop(MiracastSlot, who);
        var s = _store.Settings;
        s.RoomCode = Store.NewCode();
        if (s.RoomLayout != "auto") s.RoomLayout = "auto";
        _store.SaveSettings(s);
        List<Pending> waiting; lock (_lock) waiting = _pending.Values.ToList();
        foreach (var p in waiting) p.Answer.TrySetResult(false);
        _store.Log(who, "Room", "Ended the meeting: shares stopped, room camera off, new sharing code");
        ApplyLayout(force: true);
        _idleSince = DateTime.UtcNow;
        if (s.RoomScreens && _store.Screens.Count > 0) { _asleep = true; _ = _screens.Power(false, who); }
    }

    public bool Answer(string id, bool ok, Actor who)
    {
        Pending? p; lock (_lock) _pending.TryGetValue(id, out p);
        if (p == null) return false;
        _store.Log(who, "Room", $"{(ok ? "Approved" : "Declined")} {p.Name}'s share");
        p.Answer.TrySetResult(ok);
        return true;
    }

    /// <summary>Called every second: follows the HDMI cable's signal and puts the screens to sleep when the room is idle.</summary>
    public void Tick()
    {
        var st = _store.Settings;
        var hdmi = st.RoomHdmi == null ? null : _store.Sources.FirstOrDefault(x => x.Id == st.RoomHdmi);
        var wired = hdmi?.State == "playing";
        if (wired != _wired)
        {
            _wired = wired;
            _store.Log(Actor.System, "Room", wired ? $"Laptop cable connected ({hdmi!.Name})" : "Laptop cable disconnected");
            _store.Touch("room");
            if (wired) Wake();
            ApplyLayout();
        }
        FollowMiracast();
        var busy = _wired || Presenters.Count > 0 || Waiting.Count > 0;
        if (busy) { MeetingSince ??= DateTime.UtcNow; _idleSince = DateTime.UtcNow; return; }
        // 1.0: the idle screen keeps the screens on during its hours.
        if (st.RoomSleepMin > 0 && !_asleep && StayOn?.Invoke() != true && Occupied?.Invoke() != true && st.OnWall == "L-room" && _store.Screens.Count > 0 && DateTime.UtcNow - _idleSince > TimeSpan.FromMinutes(st.RoomSleepMin))
        {
            _asleep = true;
            _store.Log(Actor.System, "Room", $"Nobody presented for {st.RoomSleepMin} minutes: screens off");
            _ = _screens.Power(false, Actor.System);
        }
    }

    /// <summary>Someone is presenting: switch the screens on if the room is set up to do that or they were put to sleep.</summary>
    void Wake()
    {
        _idleSince = DateTime.UtcNow;
        if (_store.Screens.Count == 0) return;
        if (_asleep || _store.Settings.RoomScreens)
        {
            _asleep = false;
            _ = _screens.Power(true, Actor.System);
        }
    }

    /// <summary>1.7: true while the room camera sees people (the screens stay on).</summary>
    public Func<bool>? Occupied;
    public bool Asleep => _asleep;

    /// <summary>1.7: someone walked in: screens on and the welcome screen, without starting a meeting.</summary>
    public void WakeForPeople()
    {
        _idleSince = DateTime.UtcNow;
        if (_store.Screens.Count == 0 || !_asleep) return;
        _asleep = false;
        _store.Log(Actor.System, "Room", "Someone walked in: screens on");
        _ = _screens.Power(true, Actor.System);
        if (_store.Settings.OnWall == "L-room") ApplyLayout();
        _store.Touch("room");
    }

    /// <summary>1.7: the room has been empty for a while: screens off (unless someone is still sharing).</summary>
    public void SleepEmpty(int minutes)
    {
        if (_asleep || InUse || _store.Screens.Count == 0) return;
        _asleep = true;
        _store.Log(Actor.System, "Room", $"Nobody in the room for {minutes} minute{(minutes == 1 ? "" : "s")}: screens off");
        _ = _screens.Power(false, Actor.System);
        _store.Touch("room");
    }

    /// <summary>1.0: set at start: true while the idle screen should keep the screens on.</summary>
    public Func<bool>? StayOn;

    /// <summary>0.9: someone is sharing, waiting or plugged in.</summary>
    public bool InUse => _wired || Presenters.Count > 0 || Waiting.Count > 0;

    /// <summary>0.9: a booked meeting is about to start: screens on (if the room switches them), welcome screen on the wall.</summary>
    public void MeetingStarting()
    {
        MeetingSince ??= DateTime.UtcNow;
        _idleSince = DateTime.UtcNow;
        if (_store.Screens.Count > 0 && (_asleep || _store.Settings.RoomScreens)) { _asleep = false; _ = _screens.Power(true, Actor.System); }
        ApplyLayout();
        _store.Touch("room");
    }

    public void NewCode(Actor who)
    {
        _store.Settings.RoomCode = Store.NewCode(); _store.SaveSettings(_store.Settings);
        _store.Log(who, "Room", "New sharing code");
    }

    /// <summary>In automatic room mode, builds the "Meeting room" layout from who is sharing and puts it on the wall.</summary>
    public void ApplyLayout(bool force = false)
    {
        var st = _store.Settings;
        if (!st.RoomAuto && !force) return;
        var shares = Presenters.Select(p => p.Slot == 0 ? "r-airplay" : p.Slot == MiracastSlot ? "r-miracast" : $"r-share{p.Slot}").ToList();
        if (_wired && st.RoomHdmi != null) shares.Insert(0, st.RoomHdmi);  // the cable comes first
        var W = (double)_store.Wall.Width; var H = (double)_store.Wall.Height;
        var wins = new List<Win>();
        int z = 0;
        // Presenters' sound plays (a video in a shared tab); the welcome screen and cameras stay silent.
        void Add(string src, double x, double y, double w, double h, bool cap = true) =>
            wins.Add(new Win { Id = Store.NewId("w"), Src = src, X = Math.Round(x), Y = Math.Round(y), W = Math.Round(w), H = Math.Round(h), Z = ++z, Cap = cap, Fit = "fit", Aud = src.StartsWith("r-share") || src == st.RoomHdmi });
        var mode = st.RoomLayout;
        if (mode == "auto") mode = shares.Count switch { 0 => "welcome", 1 => "full", 2 => "side", _ => "quad" };
        if (shares.Count == 0 && mode != "camera") mode = "welcome";
        switch (mode)
        {
            case "welcome": Add("r-welcome", 0, 0, W, H, false); break;
            case "full": Add(shares[0], 0, 0, W, H, false); break;
            case "side":
                if (shares.Count < 2) { Add(shares[0], 0, 0, W, H, false); break; }
                Add(shares[0], 0, 0, W / 2, H); Add(shares[1], W / 2, 0, W / 2, H); break;
            case "quad":
                for (int i = 0; i < 4; i++) Add(i < shares.Count ? shares[i] : "r-welcome", (i % 2) * W / 2, (i / 2) * H / 2, W / 2, H / 2, i < shares.Count);
                break;
            case "camera":
                var cam = _store.Sources.FirstOrDefault(x => x.Id == st.RoomCamera);
                Add(shares.Count > 0 ? shares[0] : "r-welcome", 0, 0, W, H, false);
                if (cam != null) Add(cam.Id, W * 0.70, H * 0.68, W * 0.28, H * 0.28);
                break;
        }
        var lay = _store.Layouts.FirstOrDefault(l => l.Id == "L-room");
        if (lay == null) return;
        string Sig(IEnumerable<Win> ws) => string.Join(";", ws.OrderBy(w => w.Z).Select(w => $"{w.Src}@{w.X},{w.Y},{w.W},{w.H},{w.Cap}"));
        if (Sig(lay.Wins) != Sig(wins)) { lay.Wins = wins; _store.SaveLayout(lay); }
        // A share never takes over a wall that is showing something else (a control room, say): it only changes
        // the wall while the Meeting room layout is on it. End meeting and the room layout buttons bring it back.
        if (st.OnWall != lay.Id && force) { _store.StopTour(Actor.System); _store.SetOnWall(lay.Id); }
    }

    // ---------- helpers ----------
    internal static string TypeOf(string json) { try { return JsonNode.Parse(json)?["type"]?.GetValue<string>() ?? ""; } catch { return ""; } }

    internal static async IAsyncEnumerable<string> Messages(WebSocket ws, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var buf = new byte[64 * 1024];
        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            using var ms = new MemoryStream();
            WebSocketReceiveResult r;
            try
            {
                do
                {
                    r = await ws.ReceiveAsync(buf, ct);
                    if (r.MessageType == WebSocketMessageType.Close) yield break;
                    ms.Write(buf, 0, r.Count);
                    if (ms.Length > 256 * 1024) yield break;  // signalling messages are small
                } while (!r.EndOfMessage);
            }
            catch { yield break; }
            yield return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    /// <summary>Addresses laptops on the network can reach this PC at, best first.</summary>
    public static List<string> LanAddresses()
    {
        var list = new List<(string ip, int rank)>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var props = ni.GetIPProperties();
            foreach (var a in props.UnicastAddresses)
            {
                if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                var ip = a.Address.ToString();
                if (ip.StartsWith("169.254.")) continue;
                var rank = (props.GatewayAddresses.Count > 0 ? 0 : 2) + (ni.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || ni.Name.Contains("vEthernet") ? 1 : 0);
                list.Add((ip, rank));
            }
        }
        return list.OrderBy(x => x.rank).Select(x => x.ip).Distinct().ToList();
    }
}

/// <summary>A self-signed certificate for the HTTPS port, made once and kept in the data folder.
/// Browsers only allow screen sharing from secure pages, so wireless sharing needs it.</summary>
public static class Certs
{
    /// <summary>1.1: the certificate HTTPS uses now: the organisation's own if one is installed, else the built-in self-signed one.</summary>
    public static X509Certificate2? Current;
    static X509Certificate2? _builtIn;
    static bool _custom;
    const string CustomFile = "https-own.pfx";

    public static object Info()
    {
        var c = Current;
        return new { own = _custom, subject = c?.GetNameInfo(X509NameType.SimpleName, false) ?? "", issuer = c?.GetNameInfo(X509NameType.SimpleName, true) ?? "",
            expires = c?.NotAfter.ToString("yyyy-MM-dd") ?? "", names = c == null ? new List<string>() : Names(c) };
    }
    static List<string> Names(X509Certificate2 c)
    {
        var ext = c.Extensions.OfType<X509SubjectAlternativeNameExtension>().FirstOrDefault();
        var l = new List<string>();
        if (ext != null) { l.AddRange(ext.EnumerateDnsNames()); l.AddRange(ext.EnumerateIPAddresses().Select(i => i.ToString())); }
        return l;
    }
    static string? Check(X509Certificate2 c)
    {
        if (!c.HasPrivateKey) return "The file has no private key. Export the certificate with its private key (.pfx).";
        if (c.NotAfter < DateTime.Now) return "This certificate has expired.";
        if (c.NotBefore > DateTime.Now) return "This certificate is not valid yet.";
        return null;
    }
    public static void LoadCustom(string dataDir, string? protectedPw)
    {
        _builtIn ??= Current;
        var path = Path.Combine(dataDir, CustomFile);
        if (!File.Exists(path) || protectedPw == null) return;
        try
        {
            var c = new X509Certificate2(path, WallPro.Secrets.Unprotect(protectedPw) ?? "", X509KeyStorageFlags.Exportable);
            if (Check(c) == null) { Current = c; _custom = true; }
        }
        catch (Exception e) { Console.WriteLine("Own HTTPS certificate not loaded: " + e.Message); }
    }
    public static string? SaveCustom(string dataDir, byte[] pfx, string pw)
    {
        X509Certificate2 c;
        try { c = new X509Certificate2(pfx, pw, X509KeyStorageFlags.Exportable); }
        catch { return "The file could not be opened: check it is a .pfx/.p12 file and the password is right."; }
        if (Check(c) is string err) return err;
        if (Current == null) return "HTTPS is not running on this controller.";
        _builtIn ??= Current;
        File.WriteAllBytes(Path.Combine(dataDir, CustomFile), pfx);
        Current = c; _custom = true;
        return null;
    }
    public static void RemoveCustom(string dataDir)
    {
        try { File.Delete(Path.Combine(dataDir, CustomFile)); } catch { }
        if (_builtIn != null) Current = _builtIn;
        _custom = false;
    }

    /// <summary>4 Dec 2026: for the /trust page: is the certificate the organisation's own, does it name the address the
    /// browser used, and its fingerprint (to compare on the PC).</summary>
    public static object Trust(string host)
    {
        var c = Current;
        if (c == null) return new { https = false };
        var names = Names(c);
        var covers = names.Any(n => string.Equals(n, host, StringComparison.OrdinalIgnoreCase)) || host is "localhost" or "127.0.0.1";
        return new { https = true, own = _custom, covers, names, subject = c.GetNameInfo(X509NameType.SimpleName, false), expires = c.NotAfter.ToString("yyyy-MM-dd"),
            sha256 = Convert.ToHexString(SHA256.HashData(c.RawData)) };
    }

    /// <summary>A small Windows command file: adds the certificate to the signed-in user's trusted roots (Windows asks once to
    /// confirm). No administrator rights needed; for every user of the PC, import the .cer into Local Computer instead.</summary>
    public static string TrustScript(X509Certificate2 c)
    {
        var b64 = Convert.ToBase64String(c.RawData);
        var sb = new System.Text.StringBuilder();
        sb.Append("@echo off\r\n");
        sb.Append("rem Hipersign Wall Pro: trust the security certificate of the controller " + Environment.MachineName + "\r\n");
        sb.Append("rem so that the console on https, port " + Room.HttpsPort + ", opens without the Not secure warning.\r\n");
        sb.Append("set F=%TEMP%\\wallpro-" + Environment.MachineName + ".cer\r\n");
        sb.Append("> \"%F%.b64\" echo -----BEGIN CERTIFICATE-----\r\n");
        for (int i = 0; i < b64.Length; i += 64) sb.Append(">> \"%F%.b64\" echo " + b64.Substring(i, Math.Min(64, b64.Length - i)) + "\r\n");
        sb.Append(">> \"%F%.b64\" echo -----END CERTIFICATE-----\r\n");
        sb.Append("certutil -f -decode \"%F%.b64\" \"%F%\" >nul\r\n");
        sb.Append("del \"%F%.b64\"\r\n");
        sb.Append("echo Windows will ask you to confirm installing the certificate \"" + c.GetNameInfo(X509NameType.SimpleName, false) + "\". Choose Yes.\r\n");
        sb.Append("certutil -user -addstore Root \"%F%\"\r\n");
        sb.Append("if errorlevel 1 (echo The certificate was not installed.) else (echo Done. Close the browser completely and open the console again with https.)\r\n");
        sb.Append("del \"%F%\"\r\npause\r\n");
        return sb.ToString();
    }

    public static X509Certificate2 LoadOrCreate(string dataDir)
    {
        var path = Path.Combine(dataDir, "https.pfx");
        var pw = "wallpro-local";
        if (File.Exists(path))
        {
            try
            {
                var c = new X509Certificate2(path, pw, X509KeyStorageFlags.Exportable);
                if (c.NotAfter > DateTime.Now.AddDays(30)) return c;
            }
            catch { }
        }
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest($"CN=Hipersign Wall Pro ({Environment.MachineName})", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost"); san.AddDnsName(Environment.MachineName);
        san.AddIpAddress(IPAddress.Loopback);
        foreach (var ip in Room.LanAddresses()) san.AddIpAddress(IPAddress.Parse(ip));
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
        using var cert = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(10));
        File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, pw));
        return new X509Certificate2(path, pw, X509KeyStorageFlags.Exportable);
    }
}

/// <summary>Runs the room's once-a-second checks (cable signal, idle sleep).</summary>
public class RoomTicker : BackgroundService
{
    readonly Room _room; readonly Signage _sig;
    public RoomTicker(Room room, Signage sig) { _room = room; _sig = sig; }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { _room.Tick(); } catch { }
            try { _sig.Tick(); } catch { }
            await Task.Delay(1000, ct).ContinueWith(_ => { });
        }
    }
}
