using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>28 Dec 2026: the redundant pair, as this controller keeps it (Settings.Pair). Never copied to the other controller.</summary>
public class PairSettings
{
    /// <summary>off, main or backup.</summary>
    public string Role { get; set; } = "off";
    /// <summary>The other controller over the first and the second link (two separate networks, e.g. the LAN and a direct cable).</summary>
    public string? Peer { get; set; }
    public string? Peer2 { get; set; }
    public string? PeerName { get; set; }
    /// <summary>The pair's shared key (base64, protected like other secrets).</summary>
    public string? Key { get; set; }
    public DateTime? PairedAt { get; set; }
    /// <summary>This controller drives the screens now; Epoch counts the changes over (the higher one wins).</summary>
    public bool Active { get; set; }
    public long Epoch { get; set; }
    /// <summary>Take over by itself when the active controller fails, after this many seconds.</summary>
    public bool Auto { get; set; } = true;
    public int TakeoverSec { get; set; } = 4;
    /// <summary>Step 6, one address: an IP address the active controller carries on its network card (operators, keypads).</summary>
    public string? SharedIp { get; set; }
    public int SharedPrefix { get; set; } = 24;
    public string? SharedNic { get; set; }
    /// <summary>Screens switched alone to this controller because only their output of the other one failed.</summary>
    public List<string> Partial { get; set; } = new();
    public DateTime? LastChange { get; set; }
    public string? LastChangeWhy { get; set; }
}

/// <summary>
/// 28 Dec 2026 (Wall Pro: more cameras and controller redundancy, part 2): the redundant pair. Two V-Servers draw the
/// same wall all the time, the main on each screen's input 1 and the backup on input 2. The active one copies its whole
/// setup to the other (layouts, sources with their passwords, users, schedules, alarms, and every live change). The other
/// checks over two separate links, every second, that the active one really draws new pictures; when it does not, for a
/// few seconds, it switches the screens to its own input and takes over the schedules, alarms and recordings. Only one
/// does those at a time. It never goes back by itself: an administrator returns the wall to the main controller.
/// When a single output of the main fails, only the screens on that output are switched.
///
/// Messages between the two are signed with the pair's key (X-Pair: time.HMAC) and the setup copy is encrypted with it
/// (AES-GCM), so passwords travel only between the pair. Pairing uses a one-time code shown on the main controller.
/// </summary>
public class Redundancy : BackgroundService
{
    readonly Store _store; readonly EngineLink _engine; readonly ScreenControl _screens; readonly IServiceProvider _sp;
    readonly HttpClient _http;
    public static Redundancy? Instance;

    /// <summary>True while this controller is one of a pair and the other one drives the wall: schedules, tours, alarms,
    /// recordings and source alerts wait, and changes are made on the active controller.</summary>
    public static bool Standby => Instance?.IsStandby ?? false;
    public bool IsStandby => P.Role != "off" && !P.Active;
    PairSettings P => _store.Settings.Pair ??= new PairSettings();

    public Redundancy(Store store, EngineLink engine, ScreenControl screens, IServiceProvider sp)
    {
        _store = store; _engine = engine; _screens = screens; _sp = sp; Instance = this;
        // The other controller makes its own certificate; the pair's key, not the certificate, proves who it is.
        _http = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) { Timeout = TimeSpan.FromSeconds(1.5) };
    }

    // ---------------------------------------------------------------- what the console shows
    public record LinkState(bool Ok, DateTime? At, string? Error);
    LinkState _l1 = new(false, null, null), _l2 = new(false, null, null);
    JsonNode? _peerHealth; DateTime? _peerHealthAt; DateTime? _syncedAt; string? _syncedRev; string? _syncError;
    DateTime? _badSince; string _badWhy = "";
    readonly List<object> _events = new();

    public object View() => new
    {
        role = P.Role, active = P.Active, standby = IsStandby, peer = P.Peer, peer2 = P.Peer2, peerName = P.PeerName, pairedAt = P.PairedAt,
        auto = P.Auto, takeoverSec = P.TakeoverSec, sharedIp = P.SharedIp, sharedPrefix = P.SharedPrefix, sharedNic = P.SharedNic, epoch = P.Epoch,
        partial = P.Partial, lastChange = P.LastChange, lastChangeWhy = P.LastChangeWhy,
        link1 = _l1, link2 = _l2, peerHealth = _peerHealth, peerHealthAt = _peerHealthAt, syncedAt = _syncedAt, syncError = _syncError,
        failing = _badSince != null ? new { since = _badSince, why = _badWhy } : null,
        me = Health(), code = _code is var (c, until) && until > DateTime.UtcNow ? new { c, until } : null,
        screens = _store.Screens.Select(x => new { x.Id, x.Name, x.Input, x.InputBackup, x.Output, x.InputNow }),
        events = _events.TakeLast(20).Reverse(),
    };

    void Event(string what, string res = "OK")
    {
        _events.Add(new { at = DateTime.UtcNow, what, res }); if (_events.Count > 100) _events.RemoveAt(0);
        _store.Log(Actor.System, "Redundancy", what, res);
    }

    /// <summary>This controller's own health, as the other one reads it: is its engine really drawing?</summary>
    (bool drawing, double fps, double age) Drawing()
    {
        var age = _engine.StatusAt is DateTime t ? (DateTime.UtcNow - t).TotalSeconds : 999;
        var fps = (double?)_engine.Status?["fps"] ?? 0;
        return (_engine.Connected && age < 2.5 && fps >= 5, fps, age);
    }
    public object Health()
    {
        var (drawing, fps, age) = Drawing();
        return new
        {
            name = Environment.MachineName, role = P.Role, active = P.Active, epoch = P.Epoch, drawing, fps, statusAge = Math.Round(age, 1),
            missing = _store.MissingOutputs, partial = P.Partial.Count, rev = Rev(), version = typeof(Store).Assembly.GetName().Version?.ToString(3),
        };
    }

    // ---------------------------------------------------------------- pairing (step 2)
    (string code, DateTime until)? _code;
    /// <summary>On the main controller: a one-time code, valid ten minutes, to type on the backup.</summary>
    public string NewCode()
    {
        var c = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8");
        _code = (c, DateTime.UtcNow.AddMinutes(10));
        Event("Pairing code made (valid for 10 minutes)");
        return c;
    }

    /// <summary>On the main controller, called by the backup with the code: returns the pair's key.</summary>
    int _wrongCodes;
    public (object? reply, string? error) Accept(string code, string? name, string? addr, string? addr2, IPAddress? from)
    {
        if (_code is not var (c, until) || until < DateTime.UtcNow || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(c), Encoding.ASCII.GetBytes(code ?? "")))
        {
            if (_code != null && ++_wrongCodes >= 10) { _code = null; _wrongCodes = 0; Event("Pairing code cancelled after 10 wrong tries", "Warning"); }   // no guessing
            return (null, "The pairing code is wrong or has expired. Make a new one on the main controller.");
        }
        _wrongCodes = 0;
        if (P.Role == "backup") return (null, "This controller is a backup itself.");
        _code = null;
        var key = RandomNumberGenerator.GetBytes(32);
        var s = _store.Settings; var p = s.Pair ??= new PairSettings();
        p.Role = "main"; p.Active = true; p.Epoch = Math.Max(p.Epoch, 1); p.Key = Secrets.Protect(Convert.ToBase64String(key)); p.PairedAt = DateTime.UtcNow; p.PeerName = name;
        var ip = from == null ? null : from.IsIPv4MappedToIPv6 ? from.MapToIPv4() : from;
        p.Peer = string.IsNullOrWhiteSpace(addr) ? (ip != null ? (Room.HttpsPort > 0 ? $"https://{ip}:{Room.HttpsPort}" : $"http://{ip}:{EngineLink.HttpPort}") : null) : Norm(addr);
        p.Peer2 = string.IsNullOrWhiteSpace(addr2) ? null : Norm(addr2);
        _store.SaveSettings(s);
        Event($"Paired with the backup controller {name} ({p.Peer}{(p.Peer2 != null ? ", " + p.Peer2 : "")})");
        _lastPushed = null;   // copy everything at once
        return (new { key = Convert.ToBase64String(key), name = Environment.MachineName, epoch = p.Epoch }, null);
    }

    /// <summary>On the backup controller: joins the main one with its address (and the second link's) and the code.</summary>
    public async Task<string?> Join(string addr, string? addr2, string code, string? myAddr, string? myAddr2)
    {
        addr = Norm(addr); addr2 = string.IsNullOrWhiteSpace(addr2) ? null : Norm(addr2);
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var r = await _http.PostAsJsonAsync(addr + "/api/pair/accept", new { code, name = Environment.MachineName, addr = myAddr, addr2 = myAddr2 }, cts.Token);
            var j = JsonNode.Parse(await r.Content.ReadAsStringAsync(cts.Token));
            if (!r.IsSuccessStatusCode) return (string?)j?["error"] ?? $"The main controller answered {(int)r.StatusCode}.";
            var s = _store.Settings; var p = s.Pair ??= new PairSettings();
            p.Role = "backup"; p.Active = false; p.Epoch = (long?)j?["epoch"] ?? 1; p.Key = Secrets.Protect((string?)j?["key"]); p.PairedAt = DateTime.UtcNow;
            p.Peer = addr; p.Peer2 = addr2; p.PeerName = (string?)j?["name"]; p.Partial.Clear();
            _store.SaveSettings(s);
            Event($"Joined the main controller {p.PeerName} as its backup");
            return null;
        }
        catch (Exception e) { return "Could not reach the main controller at " + addr + ": " + e.Message; }
    }
    static string Norm(string a)
    {
        a = a.Trim().TrimEnd('/');
        if (!a.Contains("://")) a = "https://" + a;
        if (Uri.TryCreate(a, UriKind.Absolute, out var u) && u.IsDefaultPort && !a[(a.IndexOf("://") + 3)..].Contains(':')) a = $"{u.Scheme}://{u.Host}:{(u.Scheme == "https" ? 8443 : 8080)}";   // the V-Server's usual ports
        return a;
    }

    public async Task Unpair(Actor who, bool tellPeer)
    {
        if (tellPeer && P.Role != "off") await Call("POST", "/api/pair/peer-off", new { });
        var s = _store.Settings; var wasActive = P.Active || P.Role == "off";
        if (!wasActive) await SharedAddress(false);
        s.Pair = new PairSettings(); _store.SaveSettings(s);
        _store.Log(who, "Redundancy", "Left the redundant pair: this controller works on its own again");
    }

    // ---------------------------------------------------------------- signed calls between the two
    byte[]? KeyBytes() => P.Key is string k && Secrets.Unprotect(k) is string b ? Convert.FromBase64String(b) : null;

    static string Sign(byte[] key, string method, string path, byte[] body, long ts)
    {
        var msg = Encoding.UTF8.GetBytes($"{ts}\n{method}\n{path}\n{Convert.ToHexString(SHA256.HashData(body))}");
        return ts + "." + Convert.ToHexString(HMACSHA256.HashData(key, msg));
    }
    /// <summary>True when a request carries a valid signature of this pair (made in the last minute).</summary>
    public bool Verify(string method, string path, byte[] body, string? header)
    {
        if (KeyBytes() is not byte[] key || string.IsNullOrEmpty(header) || header.IndexOf('.') is var dot && dot <= 0) return false;
        if (!long.TryParse(header[..dot], out var ts) || Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ts) > 60) return false;
        var want = Sign(key, method, path, body, ts);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(want), Encoding.ASCII.GetBytes(header));
    }

    async Task<(JsonNode? j, string? err)> CallOne(string? baseUrl, string method, string path, object? body, TimeSpan? timeout = null)
    {
        if (string.IsNullOrEmpty(baseUrl) || KeyBytes() is not byte[] key) return (null, "not set");
        try
        {
            var bytes = body == null ? Array.Empty<byte>() : JsonSerializer.SerializeToUtf8Bytes(body, Json.Opts);
            using var req = new HttpRequestMessage(new HttpMethod(method), baseUrl + path);
            if (body != null) req.Content = new ByteArrayContent(bytes) { Headers = { ContentType = new("application/json") } };
            req.Headers.Add("X-Pair", Sign(key, method, path, bytes, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(1.5));
            using var r = await _http.SendAsync(req, cts.Token);
            var t = await r.Content.ReadAsStringAsync(cts.Token);
            if (!r.IsSuccessStatusCode) return (null, $"{(int)r.StatusCode} {(t.Length > 120 ? t[..120] : t)}");
            return (t.Length > 0 ? JsonNode.Parse(t) : new JsonObject(), null);
        }
        catch (Exception e) { return (null, e is TaskCanceledException ? "no answer" : e.Message); }
    }
    /// <summary>Over the first link, else the second.</summary>
    async Task<JsonNode?> Call(string method, string path, object? body, TimeSpan? timeout = null)
    {
        var (j, _) = await CallOne(P.Peer, method, path, body, timeout);
        if (j != null) return j;
        (j, _) = await CallOne(P.Peer2, method, path, body, timeout);
        return j;
    }

    // ---------------------------------------------------------------- copying the setup (step 3)
    string? _lastPushed; DateTime _lastPushAt;
    bool _dirty = true;
    int _soon;
    /// <summary>A change on the active controller goes to the other one within a quarter of a second (not at the next check).</summary>
    public void MarkDirty(string what)
    {
        if (what is "engine" or "logs") return;
        _dirty = true;
        if (P.Role == "off" || !P.Active || KeyBytes() == null || Interlocked.Exchange(ref _soon, 1) == 1) return;
        _ = Task.Run(async () => { await Task.Delay(250); Interlocked.Exchange(ref _soon, 0); try { await _pushLock.WaitAsync(); try { await Push(false); } finally { _pushLock.Release(); } } catch { } });
    }
    readonly SemaphoreSlim _pushLock = new(1, 1);

    /// <summary>What is copied, with the passwords readable (they are sealed to this PC otherwise); a fingerprint of it.</summary>
    JsonObject SetupDoc()
    {
        var doc = JsonSerializer.SerializeToNode(_store.Export(), Json.Opts)!.AsObject();
        // What changes all the time on its own is not part of the setup: source and screen states.
        foreach (var s in doc["sources"]?.AsArray() ?? new JsonArray()) if (s is JsonObject o) { o.Remove("state"); o.Remove("fmt"); }
        foreach (var s in doc["screens"]?.AsArray() ?? new JsonArray()) if (s is JsonObject o) { o.Remove("state"); o.Remove("detail"); o.Remove("inputNow"); }
        if (doc["settings"] is JsonObject st) { st.Remove("pair"); st.Remove("knownOutputs"); }
        Open(doc);
        return doc;
    }
    static void Open(JsonNode? n)   // dpapi:... -> the password itself, marked
    {
        if (n is JsonObject o) foreach (var k in o.Select(kv => kv.Key).ToList()) { if (o[k] is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith("dpapi:")) o[k] = "\u0001" + (Secrets.Unprotect(s) ?? ""); else Open(o[k]); }
        else if (n is JsonArray a) for (int i = 0; i < a.Count; i++) { if (a[i] is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith("dpapi:")) a[i] = "\u0001" + (Secrets.Unprotect(s) ?? ""); else Open(a[i]); }
    }
    static void Seal(JsonNode? n)   // marked passwords -> sealed to this PC
    {
        if (n is JsonObject o) foreach (var k in o.Select(kv => kv.Key).ToList()) { if (o[k] is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith("\u0001")) o[k] = Secrets.Protect(s[1..]); else Seal(o[k]); }
        else if (n is JsonArray a) for (int i = 0; i < a.Count; i++) { if (a[i] is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith("\u0001")) a[i] = Secrets.Protect(s[1..]); else Seal(a[i]); }
    }
    string? _rev; DateTime _revAt;
    string Rev()
    {
        if (_rev != null && !_dirty && DateTime.UtcNow - _revAt < TimeSpan.FromSeconds(10)) return _rev;
        _rev = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SetupDoc().ToJsonString())))[..16]; _revAt = DateTime.UtcNow;
        return _rev;
    }

    byte[] Seal(byte[] plain)
    {
        var key = KeyBytes()!; var nonce = RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var ct = new byte[plain.Length];
        using (var g = new AesGcm(key, 16)) g.Encrypt(nonce, plain, ct, tag);
        return nonce.Concat(tag).Concat(ct).ToArray();
    }
    byte[]? Unseal(byte[] box)
    {
        if (KeyBytes() is not byte[] key || box.Length < 28) return null;
        var plain = new byte[box.Length - 28];
        try { using var g = new AesGcm(key, 16); g.Decrypt(box[..12], box[28..], box[12..28], plain); return plain; } catch { return null; }
    }

    async Task Push(bool force)
    {
        if (!_dirty && !force && DateTime.UtcNow - _lastPushAt < TimeSpan.FromSeconds(30)) return;
        _dirty = false;
        var doc = SetupDoc(); var text = doc.ToJsonString();
        var rev = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16]; _rev = rev; _revAt = DateTime.UtcNow;
        if (rev == _lastPushed && !force && DateTime.UtcNow - _lastPushAt < TimeSpan.FromSeconds(30)) return;
        var box = Convert.ToBase64String(Seal(Encoding.UTF8.GetBytes(text)));
        var r = await Call("POST", "/api/pair/sync", new { rev, epoch = P.Epoch, box }, TimeSpan.FromSeconds(10));
        _lastPushAt = DateTime.UtcNow;
        if (r != null && (bool?)r["ok"] == true) { if (rev != _lastPushed) { _syncedAt = DateTime.UtcNow; } _lastPushed = rev; _syncedRev = rev; _syncError = null; }
        else { _syncError = "The other controller did not take the copy"; _dirty = true; }
    }

    /// <summary>On the standby controller: takes the active one's setup.</summary>
    public (bool ok, string? error) Receive(string rev, long epoch, string box)
    {
        if (!IsStandby) return (false, "This controller drives the wall itself.");
        if (epoch < P.Epoch) return (false, "An older copy.");
        var plain = Unseal(Convert.FromBase64String(box)); if (plain == null) return (false, "The copy could not be opened with the pair's key.");
        if (rev == _syncedRev) return (true, null);
        var doc = JsonNode.Parse(plain)!.AsObject(); Seal(doc);
        // This controller's own outputs and state stay as they are; the rest becomes the active controller's.
        if (doc["settings"] is JsonObject st) st["knownOutputs"] = JsonSerializer.SerializeToNode(_store.Settings.KnownOutputs, Json.Opts);
        using var d = JsonDocument.Parse(doc.ToJsonString());
        var keepStates = _store.Sources.ToDictionary(x => x.Id, x => (x.State, x.Fmt)); var keepScreens = _store.Screens.ToDictionary(x => x.Id, x => (x.State, x.Detail, x.InputNow));
        _store.Import(d.RootElement);
        foreach (var s in _store.Sources) if (keepStates.TryGetValue(s.Id, out var k)) { s.State = k.State; s.Fmt = k.Fmt; }
        foreach (var x in _store.Screens) if (keepScreens.TryGetValue(x.Id, out var k)) { x.State = k.State; x.Detail = k.Detail; x.InputNow = k.InputNow; }
        _syncedRev = rev; _syncedAt = DateTime.UtcNow; _dirty = false;
        return (true, null);
    }

    // ---------------------------------------------------------------- the loop: health (step 4) and takeover (step 5)
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        _store.Changed += MarkDirty;
        await Task.Delay(3000, ct).ContinueWith(_ => { });
        if (P.Role != "off" && P.Active) await SharedAddress(true);
        while (!ct.IsCancellationRequested)
        {
            try { await Tick(); } catch (Exception e) { _syncError = e.Message; }
            await Task.Delay(1000, ct).ContinueWith(_ => { });
        }
    }

    async Task Tick()
    {
        if (P.Role == "off" || KeyBytes() == null) { _badSince = null; return; }
        // Both links, at the same time.
        var t1 = CallOne(P.Peer, "GET", "/api/pair/health", null);
        var t2 = string.IsNullOrEmpty(P.Peer2) ? Task.FromResult<(JsonNode?, string?)>((null, "not set")) : CallOne(P.Peer2, "GET", "/api/pair/health", null);
        var (h1, e1) = await t1; var (h2, e2) = await t2;
        var now = DateTime.UtcNow;
        _l1 = new(h1 != null, h1 != null ? now : _l1.At, e1); _l2 = new(h2 != null, h2 != null ? now : _l2.At, string.IsNullOrEmpty(P.Peer2) ? null : e2);
        var h = h1 ?? h2;
        if (h != null) { _peerHealth = h; _peerHealthAt = now; }

        if (P.Active)
        {
            // The other one says it took over (a later change over): this controller steps back.
            if (h != null && (bool?)h["active"] == true && ((long?)h["epoch"] ?? 0) > P.Epoch) { await StepBack($"{P.PeerName ?? "the other controller"} took over the wall"); return; }
            if (h != null) { await _pushLock.WaitAsync(); try { await Push(false); } finally { _pushLock.Release(); } }
            _badSince = null;
            return;
        }

        // ---- standby: is the active controller really drawing? ----
        if (h != null && ((long?)h["epoch"] ?? 0) > P.Epoch) { P.Epoch = (long)h["epoch"]!; _store.SaveSettings(_store.Settings); }
        string? bad = null;
        if (h == null) bad = string.IsNullOrEmpty(P.Peer2) ? "no answer from it" : "no answer on either link";
        else if ((bool?)h["active"] != true) bad = null;   // nobody active: an administrator decides (both just paired, or both returned)
        else if ((bool?)h["drawing"] != true) bad = $"its wall engine is not drawing ({(double?)h["fps"] ?? 0} pictures a second, last report {(double?)h["statusAge"] ?? 0} s ago)";
        if (bad != null)
        {
            _badSince ??= now; _badWhy = bad;
            if (P.Auto && (now - _badSince.Value).TotalSeconds >= Math.Clamp(P.TakeoverSec, 2, 60))
                await TakeOver($"{P.PeerName ?? "The active controller"}: {bad}", Actor.System);
            return;
        }
        _badSince = null;
        // One output of the active controller failed: switch only the screens on that output to this controller.
        if (h?["missing"] is JsonArray miss)
        {
            var gone = miss.Select(x => (string?)x ?? "").Where(x => x.Length > 0).ToHashSet();
            var hit = _store.Screens.Where(x => !string.IsNullOrEmpty(x.Output) && gone.Any(g => g.Contains(x.Output!, StringComparison.OrdinalIgnoreCase) || x.Output!.Contains(g, StringComparison.OrdinalIgnoreCase))
                                               && !P.Partial.Contains(x.Id) && !string.IsNullOrEmpty(MyInput(x))).ToList();
            if (hit.Count > 0)
            {
                await _screens.SwitchTo(P.Role == "backup", Actor.System, hit.Select(x => x.Id), "an output of the other controller failed");
                P.Partial.AddRange(hit.Select(x => x.Id)); _store.SaveSettings(_store.Settings);
                Event($"{string.Join(", ", hit.Select(x => x.Name))}: switched to this controller because {string.Join(", ", gone)} of {P.PeerName ?? "the other controller"} failed", "Warning");
                Alert($"Screen{(hit.Count == 1 ? "" : "s")} {string.Join(", ", hit.Select(x => x.Name))} now shown by the {(P.Role == "backup" ? "backup" : "main")} controller", false);
            }
        }
    }

    string? MyInput(Screen x) => P.Role == "backup" ? x.InputBackup : x.Input;

    /// <summary>This controller drives the wall: its screens' inputs, the shared address, schedules, alarms and recordings.</summary>
    public async Task<string?> TakeOver(string why, Actor who)
    {
        if (P.Role == "off") return "This controller is not part of a pair.";
        if (P.Active) return "This controller drives the wall already.";
        var s = _store.Settings; P.Active = true; P.Epoch++; P.LastChange = DateTime.UtcNow; P.LastChangeWhy = why; P.Partial.Clear(); _store.SaveSettings(s);
        _badSince = null;
        var lines = await _screens.SwitchTo(P.Role == "backup", who, null, "take over");
        await SharedAddress(true);
        _ = Call("POST", "/api/pair/yield", new { epoch = P.Epoch, why });   // the other one steps back if it still can
        var bad = lines.Count(l => l.StartsWith("ERR"));
        Event($"Took over the wall ({why}). {lines.Count} screen{(lines.Count == 1 ? "" : "s")} switched" + (bad > 0 ? $", {bad} did not confirm" : ""), "Warning");
        Alert($"The {(P.Role == "backup" ? "backup" : "main")} controller {Environment.MachineName} took over the wall: {why}", false);
        _dirty = true;
        return null;
    }

    /// <summary>The other controller drives the wall now: wait, without changing the screens.</summary>
    public async Task StepBack(string why)
    {
        if (!P.Active) return;
        var s = _store.Settings; P.Active = false; P.LastChange = DateTime.UtcNow; P.LastChangeWhy = why; P.Partial.Clear(); _store.SaveSettings(s);
        await SharedAddress(false);
        Event($"Standing by: {why}", "Warning");
    }

    /// <summary>Step 7: an administrator gives the wall back to the main controller (it never goes back by itself).</summary>
    public async Task<string?> ReturnToMain(Actor who)
    {
        if (P.Role == "off") return "This controller is not part of a pair.";
        if (P.Role == "main")
        {
            var h = await Call("GET", "/api/pair/health", null);
            if (P.Active)
            {
                // Screens the backup took alone (one output of this controller had failed): all screens back to this input.
                if (((int?)h?["partial"] ?? 0) == 0) return "The main controller drives the wall already.";
                await _screens.SwitchTo(false, who, null, "back to the main controller");
                await Call("POST", "/api/pair/clear", new { });
                Event("Screens switched back to the main controller by " + who.Name);
                return null;
            }
            if (!Drawing().drawing) return "The wall engine of this controller is not drawing: repair it before giving the wall back to it.";
            var s = _store.Settings; P.Active = true; P.Epoch = Math.Max(P.Epoch, (long?)h?["epoch"] ?? 0) + 1; P.LastChange = DateTime.UtcNow; P.LastChangeWhy = "returned by " + who.Name; P.Partial.Clear(); _store.SaveSettings(s);
            await _screens.SwitchTo(false, who, null, "back to the main controller");
            await SharedAddress(true);
            await Call("POST", "/api/pair/yield", new { epoch = P.Epoch, why = "the wall was returned to the main controller" });
            Event($"The wall was returned to the main controller by {who.Name}");
            Alert($"The wall is back on the main controller {Environment.MachineName}", true);
            _dirty = true;
            return null;
        }
        // On the backup: ask the main controller to take the wall back.
        var r = await Call("POST", "/api/pair/resume", new { by = who.Name }, TimeSpan.FromSeconds(20));
        if (r == null) return "The main controller does not answer.";
        return (string?)r["error"];
    }

    /// <summary>Step 8: "Test takeover": the other (standby) controller takes over now, as if this one had failed.</summary>
    public async Task<string?> TestTakeover(Actor who)
    {
        if (P.Role == "off") return "This controller is not part of a pair.";
        if (IsStandby) return await TakeOver("test by " + who.Name, who);
        var r = await Call("POST", "/api/pair/takeover", new { why = "test by " + who.Name }, TimeSpan.FromSeconds(20));
        if (r == null) return "The other controller does not answer.";
        return (string?)r["error"];
    }

    public void ClearPartial() { if (P.Partial.Count == 0) return; P.Partial.Clear(); _store.SaveSettings(_store.Settings); }

    public void SetOptions(bool? auto, int? sec, string? ip, int? prefix, string? nic)
    {
        var s = _store.Settings;
        if (auto is bool a) P.Auto = a;
        if (sec is int t) P.TakeoverSec = Math.Clamp(t, 2, 60);
        if (ip != null) P.SharedIp = ip.Trim().Length == 0 ? null : ip.Trim();
        if (prefix is int pf) P.SharedPrefix = Math.Clamp(pf, 8, 30);
        if (nic != null) P.SharedNic = nic.Trim().Length == 0 ? null : nic.Trim();
        _store.SaveSettings(s);
        if (P.Active) _ = SharedAddress(true);
    }

    void Alert(string text, bool ok)
    {
        try { _sp.GetService<Alerts>()?.Notify(new Alerts.AlertEvent("Redundancy", "Redundant pair", ok, text, DateTime.UtcNow)); } catch { }
    }

    // ---------------------------------------------------------------- one address (step 6)
    /// <summary>The active controller carries the shared IP address on its network card; the standby one gives it up.
    /// Windows only (netsh); the address answers a few seconds later, when the network has learnt where it is now.</summary>
    async Task SharedAddress(bool on)
    {
        if (string.IsNullOrEmpty(P.SharedIp) || !OperatingSystem.IsWindows() || !IPAddress.TryParse(P.SharedIp, out var ip)) return;
        var nic = P.SharedNic ?? NicFor(ip);
        if (nic == null) { Event("The shared address " + P.SharedIp + " fits no network card of this controller: choose the card", "Warning"); return; }
        var mask = PrefixMask(P.SharedPrefix);
        var args = on ? $"interface ipv4 add address name=\"{nic}\" address={ip} mask={mask} skipassource=true" : $"interface ipv4 delete address name=\"{nic}\" address={ip}";
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("netsh", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var pr = System.Diagnostics.Process.Start(psi)!; var o = await pr.StandardOutput.ReadToEndAsync(); await pr.WaitForExitAsync();
            if (pr.ExitCode != 0 && !(on && o.Contains("already", StringComparison.OrdinalIgnoreCase)) && !(!on && o.Contains("not found", StringComparison.OrdinalIgnoreCase)))
                Event($"The shared address {ip} could not be {(on ? "added" : "removed")}: {o.Trim()}", "Warning");
            else if (on) Event($"This controller answers on the shared address {ip}");
        }
        catch (Exception e) { Event("The shared address: " + e.Message, "Warning"); }
    }
    static string PrefixMask(int prefix) { uint m = prefix <= 0 ? 0 : uint.MaxValue << (32 - prefix); return new IPAddress(BitConverter.GetBytes((uint)IPAddress.HostToNetworkOrder((int)m))).ToString(); }
    string? NicFor(IPAddress ip)
    {
        var want = BitConverter.ToUInt32(ip.GetAddressBytes(), 0); var mask = (uint)IPAddress.HostToNetworkOrder((int)(P.SharedPrefix <= 0 ? 0 : uint.MaxValue << (32 - P.SharedPrefix)));
        foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            foreach (var u in n.GetIPProperties().UnicastAddresses)
                if (u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !u.Address.Equals(ip) && (BitConverter.ToUInt32(u.Address.GetAddressBytes(), 0) & mask) == (want & mask)) return n.Name;
        return null;
    }
}
