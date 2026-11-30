using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>1.0: a controller enrolled in a central console (stored on the central console).</summary>
public class Device
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Site { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTime Enrolled { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeen { get; set; }
    public string? Version { get; set; }
    public string? Ip { get; set; }
    public string? Console { get; set; }
    /// <summary>The last status the controller sent (saved every few minutes so the page has something after a restart).</summary>
    public JsonNode? Status { get; set; }
    public List<FleetEvent> Events { get; set; } = new();
}
public record FleetEvent(DateTime At, string Level, string Text);

/// <summary>1.0: one controller's room use on one day (central console).</summary>
public class UsageDay
{
    public string Id { get; set; } = "";        // device|yyyy-MM-dd
    public string Device { get; set; } = "";
    public string Day { get; set; } = "";
    public int Minutes { get; set; }             // minutes the room was in use
    public int Meetings { get; set; }
    public int Shares { get; set; }
    public int Byom { get; set; }
    public int Booked { get; set; }              // minutes booked on the calendar
    public int Draw { get; set; }                // minutes something was drawn
}

/// <summary>1.0: a one-time code that lets a controller join (central console).</summary>
public class EnrolCode
{
    public string Id { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public string Site { get; set; } = "";
    public DateTime Expires { get; set; }
    public string By { get; set; } = "";
}

/// <summary>
/// 1.0 central management, the central side. Controllers at any site connect out to this one (over HTTPS 8443, so it
/// works through firewalls and NAT), send their status, picture, problems and room use, and take commands.
///   POST /fleet/enrol {code,id,name,site,version} → {device, token, central}       (one-time code made on the Sites page)
///   wss /ws/fleet (X-Fleet-Id, X-Fleet-Token)
///     controller → {type:"hello"|"status"|"thumb"|"event"|"usage"|"result"}
///     central → {type:"cmd", req, cmd, ...}
/// </summary>
public class Fleet
{
    readonly Store _store;
    readonly ConcurrentDictionary<string, Room.Peer> _online = new();
    readonly ConcurrentDictionary<string, byte[]> _thumbs = new();
    readonly ConcurrentDictionary<string, TaskCompletionSource<JsonNode?>> _waiting = new();
    readonly ConcurrentDictionary<string, DateTime> _saved = new();
    public static event Action<string, string>? Problem;   // device name, text: feeds the central console's own alerts
    public static event Action<Device, JsonNode?>? Reported;      // 1.4: every status (rollouts follow updates with it)
    public static event Action<Device, JsonNode>? UpdateProgress; // 1.4: a controller's download / install progress
    public static Func<Device, JsonNode, Task>? TunnelMessage;     // 1.4: remote console traffic (awaited: slows the controller down)
    public static event Action<string>? WentOffline;
    /// <summary>1.4: sends a raw message to a connected controller.</summary>
    public async Task<bool> Send(string id, string json)
    {
        if (!_online.TryGetValue(id, out var p)) return false;
        await p.Relay(json); return true;
    }
    /// <summary>1.4: adds a line to a controller's events.</summary>
    public void Note(string id, string level, string text) { var d = _store.Devices.FirstOrDefault(x => x.Id == id); if (d != null) AddEvent(d, level, text); }

    public Fleet(Store store) { _store = store; }

    public bool IsOnline(string id) => _online.ContainsKey(id);
    public byte[]? Thumb(string id) => _thumbs.TryGetValue(id, out var t) ? t : null;

    // ---------- enrolment ----------
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    static string Normal(string code) => new string((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    public (string code, DateTime expires) NewCode(string site, Actor who)
    {
        const string abc = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no 0/O, 1/I
        var raw = new string(Enumerable.Range(0, 8).Select(_ => abc[RandomNumberGenerator.GetInt32(abc.Length)]).ToArray());
        var c = new EnrolCode { Id = Store.NewId("ec"), CodeHash = Hash(raw), Site = site, Expires = DateTime.UtcNow.AddDays(2), By = who.Name };
        _store.SaveEnrolCode(c);
        _store.Log(who, "Sites", $"Made a code to add a controller{(site.Length > 0 ? " to " + site : "")}");
        return (raw[..4] + "-" + raw[4..], c.Expires);
    }

    public (Device dev, string token)? Enrol(string code, string id, string name, string site, string? version, string ip, string? console)
    {
        var h = Hash(Normal(code));
        var ec = _store.EnrolCodes.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(x.CodeHash), Encoding.ASCII.GetBytes(h)) && x.Expires > DateTime.UtcNow);
        if (ec == null) return null;
        _store.DeleteEnrolCode(ec.Id);                                   // one controller per code
        id = new string((id ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '-').Take(64).ToArray());
        if (id.Length < 6) id = Store.NewId("dev");
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var dev = _store.Devices.FirstOrDefault(d => d.Id == id) ?? new Device { Id = id };
        dev.Name = string.IsNullOrWhiteSpace(name) ? id : name.Trim()[..Math.Min(60, name.Trim().Length)];
        dev.Site = ec.Site.Length > 0 ? ec.Site : (string.IsNullOrWhiteSpace(site) ? "Main site" : site.Trim()[..Math.Min(60, site.Trim().Length)]);
        dev.TokenHash = Hash(token); dev.Enrolled = DateTime.UtcNow; dev.Version = version; dev.Ip = ip; dev.Console = console;
        dev.Events.Insert(0, new FleetEvent(DateTime.UtcNow, "info", "Joined the central console"));
        _store.SaveDevice(dev);
        _store.Log(new Actor("fleet", dev.Name, Roles.Operator), "Sites", $"Controller {dev.Name} ({ip}) joined {dev.Site}");
        return (dev, token);
    }

    public Device? Check(string? id, string? token) =>
        id == null || token == null ? null : _store.Devices.FirstOrDefault(d => d.Id == id && d.TokenHash.Length > 0 &&
            CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(d.TokenHash), Encoding.ASCII.GetBytes(Hash(token))));

    // ---------- the controllers' connections ----------
    public async Task Serve(Device dev, WebSocket ws, string ip, CancellationToken ct)
    {
        var me = new Room.Peer { Ws = ws };
        if (_online.TryGetValue(dev.Id, out var old)) try { await old.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "replaced", CancellationToken.None); } catch { }
        _online[dev.Id] = me;
        dev.Ip = ip; dev.LastSeen = DateTime.UtcNow;
        AddEvent(dev, "ok", "Online");
        _store.Touch("fleet");
        try
        {
            await foreach (var msg in Room.Messages(ws, ct))
            {
                JsonNode? m; try { m = JsonNode.Parse(msg); } catch { continue; }
                dev.LastSeen = DateTime.UtcNow;
                switch ((string?)m?["type"])
                {
                    case "hello":
                        dev.Version = (string?)m!["version"]; dev.Console = (string?)m["console"];
                        if ((string?)m["name"] is string nm && nm.Length > 0 && dev.Name.Length == 0) dev.Name = nm;
                        Save(dev, force: true); break;
                    case "status":
                        var prevProblems = dev.Status?["problems"]?.AsArray().Select(x => (string?)x).ToHashSet() ?? new();
                        dev.Status = m!["status"]?.DeepClone();
                        foreach (var p in dev.Status?["problems"]?.AsArray().Select(x => (string?)x) ?? Enumerable.Empty<string?>())
                            if (p != null && !prevProblems.Contains(p)) { AddEvent(dev, "problem", p); Problem?.Invoke(dev.Name, p); }
                        foreach (var p in prevProblems)
                            if (p != null && dev.Status?["problems"]?.AsArray().Any(x => (string?)x == p) != true) AddEvent(dev, "ok", "Solved: " + p);
                        Save(dev); _store.Touch("fleet");
                        try { Reported?.Invoke(dev, dev.Status); } catch { }
                        break;
                    case "httpres": case "httpbody": case "wsmsg": case "wsclose":
                        if (TunnelMessage != null) await TunnelMessage(dev, m!);
                        break;
                    case "upd":
                        try { UpdateProgress?.Invoke(dev, m!); } catch { }
                        _store.Touch("fleet"); break;
                    case "thumb":
                        try { _thumbs[dev.Id] = Convert.FromBase64String((string?)m!["jpeg"] ?? ""); } catch { }
                        break;
                    case "event":
                        AddEvent(dev, (string?)m!["level"] ?? "info", ((string?)m["text"] ?? "")[..Math.Min(300, ((string?)m["text"] ?? "").Length)]); break;
                    case "usage":
                        foreach (var d in m!["days"]?.AsArray() ?? new JsonArray()) SaveUsage(dev, d);
                        break;
                    case "result":
                        if ((string?)m!["req"] is string req && _waiting.TryRemove(req, out var tcs)) tcs.TrySetResult(m);
                        break;
                }
            }
        }
        finally
        {
            if (_online.TryGetValue(dev.Id, out var cur) && cur == me)
            {
                _online.TryRemove(dev.Id, out _);
                try { WentOffline?.Invoke(dev.Id); } catch { }
                AddEvent(dev, "problem", "Offline");
                Problem?.Invoke(dev.Name, "Offline");
                Save(dev, force: true); _store.Touch("fleet");
            }
        }
    }

    void AddEvent(Device dev, string level, string text)
    {
        lock (dev.Events)
        {
            // The status diff and the controller's own alert often report the same thing; keep one.
            if (text is not ("Online" or "Offline") && dev.Events.Take(10).Any(e => e.Text == text && e.Level == level && DateTime.UtcNow - e.At < TimeSpan.FromMinutes(2))) return;
            dev.Events.Insert(0, new FleetEvent(DateTime.UtcNow, level, text)); if (dev.Events.Count > 100) dev.Events.RemoveRange(100, dev.Events.Count - 100);
        }
        Save(dev, force: level != "info");
    }
    void Save(Device dev, bool force = false)
    {
        if (!force && _saved.TryGetValue(dev.Id, out var at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(5)) return;
        _saved[dev.Id] = DateTime.UtcNow;
        _store.SaveDevice(dev);
    }
    void SaveUsage(Device dev, JsonNode? d)
    {
        var day = (string?)d?["day"]; if (day == null || !System.Text.RegularExpressions.Regex.IsMatch(day, @"^\d{4}-\d{2}-\d{2}$")) return;
        int I(string k) => Math.Clamp((int?)d![k] ?? 0, 0, 100000);
        _store.SaveUsage(new UsageDay { Id = dev.Id + "|" + day, Device = dev.Id, Day = day, Minutes = Math.Min(1440, I("minutes")), Meetings = I("meetings"), Shares = I("shares"), Byom = I("byom"), Booked = Math.Min(1440, I("booked")), Draw = Math.Min(1440, I("draw")) });
    }

    /// <summary>Sends a command and waits for the controller's answer.</summary>
    public async Task<JsonNode?> Command(string id, object cmd, int timeoutMs = 8000)
    {
        if (!_online.TryGetValue(id, out var p)) return null;
        var req = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        var tcs = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting[req] = tcs;
        var node = JsonSerializer.SerializeToNode(cmd, Json.Opts)!.AsObject(); node["type"] = "cmd"; node["req"] = req;
        await p.Relay(node.ToJsonString());
        var done = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs));
        _waiting.TryRemove(req, out _);
        return done == tcs.Task ? tcs.Task.Result : null;
    }

    public void Remove(string id)
    {
        if (_online.TryRemove(id, out var p)) _ = p.Post(new { type = "removed" }).ContinueWith(_ => p.Ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "removed", CancellationToken.None));
        _thumbs.TryRemove(id, out _);
        _store.DeleteDevice(id);
    }

    public object View(Device d) => new
    {
        d.Id, d.Name, d.Site, d.Version, d.Ip, d.Console, online = IsOnline(d.Id), lastSeen = d.LastSeen?.ToString("o"), enrolled = d.Enrolled.ToString("o"),
        status = d.Status, thumb = _thumbs.ContainsKey(d.Id)
    };
}

/// <summary>
/// 1.0 central management, the controller side: joins a central console with a one-time code, then keeps an outgoing
/// connection to it, reporting status, a small picture of the wall, problems, events and room use, and running the
/// console's commands through the same command processor as Telnet (acting as "Central console", an administrator).
/// The central console's certificate is remembered at joining and checked on every connection.
/// </summary>
public class FleetAgent : BackgroundService
{
    readonly Store _store;
    readonly IServiceProvider _sp;
    readonly ILogger<FleetAgent> _log;
    ClientWebSocket? _ws;
    CancellationTokenSource? _kick;
    public string? Problem { get; private set; }
    public DateTime? ConnectedSince { get; private set; }
    public static readonly Actor Central = new("central", "Central console", Roles.Admin);

    // Room use counted here, a minute at a time, and sent per day.
    readonly Dictionary<string, UsageDay> _days = new();
    bool _wasInUse; HashSet<string> _seenPresenters = new(); bool _byomWas;

    public FleetAgent(Store store, IServiceProvider sp, ILogger<FleetAgent> log)
    {
        _store = store; _sp = sp; _log = log;
        Alerts.Raised += e => Send(new { type = "event", level = e.Ok ? "ok" : "problem", text = $"{e.Name}: {(e.Ok ? "recovered" : e.Detail)}" });
        try { foreach (var u in JsonSerializer.Deserialize<List<UsageDay>>(File.ReadAllText(UsagePath), Json.Opts) ?? new()) _days[u.Day] = u; } catch { }
    }
    string UsagePath => Path.Combine(_store.DataDir, "usage.json");
    Settings S => _store.Settings;
    public bool Joined => !string.IsNullOrEmpty(S.CentralUrl) && !string.IsNullOrEmpty(S.CentralToken);
    public bool Connected => _ws?.State == WebSocketState.Open;

    static string Base(string url)
    {
        url = url.Trim().TrimEnd('/');
        if (!url.Contains("://")) url = "https://" + url;
        var u = new Uri(url);
        return u.IsDefaultPort && u.Scheme == "https" ? $"https://{u.Host}:8443" : $"{u.Scheme}://{u.Host}:{u.Port}";
    }

    /// <summary>Joins a central console. The certificate it shows now is the one trusted from then on.</summary>
    public async Task<string> Join(string url, string code, string site, Actor who)
    {
        var b = Base(url); string? thumb = null;
        using var h = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, cert, _, _) => { thumb = cert?.GetCertHashString(); return true; } };
        using var http = new HttpClient(h) { Timeout = TimeSpan.FromSeconds(10) };
        var lic = _sp.GetRequiredService<Licence>().Current();
        var lan = Room.LanAddresses().FirstOrDefault();
        HttpResponseMessage r;
        try
        {
            r = await http.PostAsync(b + "/fleet/enrol", JsonContent.Create(new { code, id = Environment.GetEnvironmentVariable("WALLPRO_DEVICE_ID") ?? lic.Machine, name = (Environment.GetEnvironmentVariable("WALLPRO_DEVICE_NAME") ?? Environment.MachineName) + (S.RoomName is { Length: > 0 } rn && rn != "Meeting room" ? " · " + rn : ""), site,
                version = typeof(Store).Assembly.GetName().Version?.ToString(3), console = lan == null ? null : $"http://{lan}:{EngineLink.HttpPort}" }));
        }
        catch (Exception e) { throw new InvalidOperationException($"Cannot reach {b}: {(e.InnerException ?? e).Message}"); }
        var j = JsonNode.Parse(await r.Content.ReadAsStringAsync());
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException((string?)j?["error"] ?? $"The central console answered {(int)r.StatusCode}.");
        S.CentralUrl = b; S.CentralToken = Secrets.Protect((string)j!["token"]!); S.CentralDevice = (string?)j["device"]; S.CentralPin = b.StartsWith("https") ? thumb : null;
        S.CentralName = (string?)j["central"] ?? b; S.CentralSite = (string?)j["site"] ?? site;
        _store.SaveSettings(S);
        _store.Log(who, "Sites", $"Joined the central console {S.CentralName} ({b}), site {S.CentralSite}");
        _kick?.Cancel();
        return S.CentralName!;
    }

    public void Leave(Actor who)
    {
        _store.Log(who, "Sites", $"Left the central console {S.CentralName}");
        S.CentralUrl = null; S.CentralToken = null; S.CentralPin = null; S.CentralDevice = null; S.CentralName = null; S.CentralSite = null;
        _store.SaveSettings(S); _kick?.Cancel();
    }

    readonly SemaphoreSlim _sendLock = new(1, 1);
    void Send(object m) { _ = SendAsync(m); }
    async Task SendAsync(object m)
    {
        var ws = _ws; if (ws?.State != WebSocketState.Open) return;
        var b = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(m, Json.Opts));
        await _sendLock.WaitAsync();
        try { await ws.SendAsync(b, WebSocketMessageType.Text, true, CancellationToken.None); } catch { }
        finally { _sendLock.Release(); }
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        _ = Task.Run(() => CountUse(stop));
        var wait = 2;
        while (!stop.IsCancellationRequested)
        {
            _kick = CancellationTokenSource.CreateLinkedTokenSource(stop);
            if (!Joined) { Problem = null; await Task.Delay(Timeout.Infinite, _kick.Token).ContinueWith(_ => { }); continue; }
            try { await Run(_kick.Token); wait = 2; }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                Problem = e is WebSocketException or HttpRequestException or TaskCanceledException ? $"Cannot reach the central console ({(e.InnerException ?? e).Message})" : e.Message;
            }
            ConnectedSince = null; _store.Touch("settings");
            await Task.Delay(TimeSpan.FromSeconds(wait), _kick.Token).ContinueWith(_ => { });
            wait = Math.Min(60, wait * 2);
        }
    }

    async Task Run(CancellationToken ct)
    {
        var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("X-Fleet-Id", S.CentralDevice ?? "");
        ws.Options.SetRequestHeader("X-Fleet-Token", Secrets.Unprotect(S.CentralToken) ?? "");
        var pin = S.CentralPin; string? seen = null;
        ws.Options.RemoteCertificateValidationCallback = (_, cert, _, _) => { seen = cert?.GetCertHashString(); return pin == null || string.Equals(seen, pin, StringComparison.OrdinalIgnoreCase); };
        var uri = new Uri(S.CentralUrl!.Replace("https://", "wss://").Replace("http://", "ws://") + "/ws/fleet");
        try { await ws.ConnectAsync(uri, ct); }
        catch (Exception) when (pin != null && seen != null && !string.Equals(seen, pin, StringComparison.OrdinalIgnoreCase))
        { throw new InvalidOperationException("The central console shows a different security certificate than when this controller joined. If it was reinstalled, leave and join again."); }
        catch (WebSocketException e) when (e.Message.Contains("401") || e.Message.Contains("403"))
        { throw new InvalidOperationException("The central console no longer knows this controller (it was removed). Join again with a new code."); }
        _ws = ws; Problem = null; ConnectedSince = DateTime.UtcNow; _store.Touch("settings");
        var tunnel = new TunnelAgent(SendAsync);
        var lan = Room.LanAddresses().FirstOrDefault();
        await SendAsync(new { type = "hello", version = typeof(Store).Assembly.GetName().Version?.ToString(3), name = Environment.MachineName, console = lan == null ? null : $"http://{lan}:{EngineLink.HttpPort}" });
        using var loop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var pump = Task.Run(async () =>
        {
            var n = 0;
            while (!loop.IsCancellationRequested)
            {
                try
                {
                    await SendAsync(new { type = "status", status = Status() });
                    if (n % 4 == 0) await SendThumb();
                    if (n % 20 == 0) await SendAsync(new { type = "usage", days = UsageDays(8) });
                } catch { }
                n++;
                await Task.Delay(15000, loop.Token).ContinueWith(_ => { });
            }
        });
        try
        {
            await foreach (var msg in Room.Messages(ws, ct))
            {
                JsonNode? m; try { m = JsonNode.Parse(msg); } catch { continue; }
                if ((string?)m?["type"] == "removed") { _store.Log(Central, "Sites", "The central console removed this controller"); S.CentralToken = null; _store.SaveSettings(S); break; }
                if ((string?)m?["type"] == "cmd") _ = Task.Run(() => Do(m!));
                else if ((string?)m?["type"] is "http" or "httpin" or "httpcancel" or "wsopen" or "wsmsg" or "wsclose") tunnel.Handle(m!);
            }
        }
        finally { loop.Cancel(); tunnel.Reset(); _ws = null; try { ws.Dispose(); } catch { } }
    }

    async Task SendThumb()
    {
        var jpg = await _sp.GetRequiredService<EngineLink>().Snapshot(480);
        if (jpg is { Length: > 0 }) await SendAsync(new { type = "thumb", jpeg = Convert.ToBase64String(jpg) });
    }

    async Task Do(JsonNode m)
    {
        var req = (string?)m["req"]; object res;
        try
        {
            switch ((string?)m["cmd"])
            {
                case "command":   // any control command, as on Telnet
                    var line = ((string?)m["text"] ?? "").Trim();
                    if (line.Length == 0 || line.Length > 500) throw new ArgumentException("Empty command.");
                    var reply = _sp.GetRequiredService<Commands>().Run(line, Central);
                    _store.Log(Central, "Sites", "Command from the central console: " + line);
                    res = new { ok = !reply.StartsWith("ERR"), text = reply }; break;
                case "layouts":
                    res = new { ok = true, walls = _store.Walls.Select(w => new { w.Id, w.Name, onWall = _store.OnWallOf(w.Id), layouts = _store.Layouts.Where(l => Store.SameWall(l.WallId, w.Id)).Select(l => new { l.Id, l.Name }) }) }; break;
                case "recall":
                    var lay = _store.Layouts.FirstOrDefault(l => l.Id == (string?)m["id"]) ?? throw new ArgumentException("No such layout.");
                    var r = _sp.GetRequiredService<Commands>().Run($"RECALL {lay.Name}", Central);
                    res = new { ok = !r.StartsWith("ERR"), text = r }; break;
                case "thumb":
                    await SendThumb(); res = new { ok = true }; break;
                case "restartengine":
                    _sp.GetRequiredService<Supervisor>().Restart(Central); res = new { ok = true, text = "Wall engine restarting" }; break;
                case "endmeeting":
                    await _sp.GetRequiredService<Room>().EndMeeting(Central); res = new { ok = true, text = "Meeting ended" }; break;
                case "screens":
                    var on = (bool?)m["on"] ?? true;
                    var rs = await _sp.GetRequiredService<ScreenControl>().Power(on, Central);
                    res = new { ok = true, text = $"Screens {(on ? "on" : "off")}" }; break;
                case "update":   // 1.4: install an update package sent by the central console
                    var waitIdle = (bool?)m["waitIdle"] ?? true;
                    res = RemoteUpdate.Start(m, S.CentralUrl!, S.CentralPin, S.CentralDevice ?? "", Secrets.Unprotect(S.CentralToken) ?? "",
                        Path.Combine(_store.DataDir, "updates"), () => UpdateBusy(waitIdle), SendAsync, _store, Central);
                    break;
                default: throw new ArgumentException("Unknown command.");
            }
        }
        catch (Exception e) { res = new { ok = false, text = e.Message }; }
        var node = JsonSerializer.SerializeToNode(res, Json.Opts)!.AsObject(); node["type"] = "result"; node["req"] = req;
        var b = Encoding.UTF8.GetBytes(node.ToJsonString());
        var ws = _ws; if (ws?.State != WebSocketState.Open) return;
        await _sendLock.WaitAsync();
        try { await ws.SendAsync(b, WebSocketMessageType.Text, true, CancellationToken.None); } catch { } finally { _sendLock.Release(); }
    }

    /// <summary>What the central console shows for this controller.</summary>
    object Status()
    {
        var link = _sp.GetRequiredService<EngineLink>(); var h = _sp.GetRequiredService<Health>().Now;
        var room = _sp.GetRequiredService<Room>(); var lic = _sp.GetRequiredService<Licence>().Current();
        var bk = _sp.GetRequiredService<Booking>(); var byom = _sp.GetRequiredService<Byom>(); var alarms = _sp.GetRequiredService<Alarms>().Now;
        var now = DateTime.UtcNow; var cur = bk.On ? bk.Current(now) : null; var next = bk.On ? bk.Next(now) : null;
        var problems = Alerts.Active.Select(a => $"{a.Name}: {a.Detail}").ToList();
        if (!link.Connected) problems.Insert(0, "Wall engine not running");
        if (lic.State is "expired" or "invalid" or "trial-over") problems.Add("Licence: " + lic.Message);
        foreach (var a in alarms) problems.Add("Alarm: " + a.Name + (a.Acked ? " (acknowledged)" : ""));
        var gpu = h.Gpus.FirstOrDefault();
        return new
        {
            at = now.ToString("o"), version = typeof(Store).Assembly.GetName().Version?.ToString(3), machine = Environment.MachineName,
            engine = new { running = link.Connected, fps = (double?)link.Status?["fps"], gpu = (string?)link.Adapters?[0]?["name"] },
            health = new { cpu = h.CpuLoad, cpuTemp = h.CpuTemp, mem = h.MemUsedPct, disk = h.Disks.Select(d => (double?)d.FreePct).DefaultIfEmpty(null).Min(), gpuTemp = gpu?.Temp, gpuLoad = gpu?.Load, uptime = h.UptimeSec },
            problems,
            walls = _store.Walls.Select(w => new { w.Name, layout = _store.Layouts.FirstOrDefault(l => l.Id == _store.OnWallOf(w.Id))?.Name, displays = w.Cols * w.Rows }),
            room = new
            {
                name = S.RoomName, inUse = room.InUse || byom.LaptopName != null, presenters = room.Presenters.Count, waiting = room.Waiting.Count, signage = _sp.GetRequiredService<Signage>().Playing,
                byom = byom.LaptopName, meeting = cur == null ? null : new { title = bk.Title(cur), end = cur.End.ToString("o") },
                next = next == null ? null : new { title = bk.Title(next), start = next.Start.ToString("o") }
            },
            licence = new { state = lic.State, edition = lic.Edition, customer = lic.Customer, displays = lic.Displays, expires = lic.Expires, daysLeft = lic.DaysLeft },
            update = UpdateState(),
            caps = new[] { "update", "tunnel" },   // 1.4: what the central console may ask of this controller
            panels = _store.Panels.Count(p => p.LastSeen > now.AddMinutes(-6)),
            alarms = alarms.Count
        };
    }

    static object UpdateState()
    {
        var st = Updates.ReadStatus();
        return new { package = Updates.Installed()?.Version, state = st.State, from = st.From, to = st.To, message = st.Message, updated = st.Updated == default ? null : st.Updated.ToString("o") };
    }

    /// <summary>1.4: why an update must wait (recording, or a room in use when the rollout asks to wait for that).</summary>
    string? UpdateBusy(bool waitIdle)
    {
        if (_sp.GetRequiredService<Recorder>().Busy) return "A recording is running or being saved.";
        if (!waitIdle) return null;
        var room = _sp.GetRequiredService<Room>();
        if (room.InUse || _sp.GetRequiredService<Byom>().LaptopName != null || _sp.GetRequiredService<Ink>().Active) return "The room is in use.";
        var bk = _sp.GetRequiredService<Booking>();
        if (bk.On && (bk.Current(DateTime.UtcNow) != null || bk.Next(DateTime.UtcNow) is { } n && n.Start - DateTime.UtcNow < TimeSpan.FromMinutes(10))) return "A meeting is on or about to start.";
        return null;
    }

    // ---------- room use, counted every minute ----------
    async Task CountUse(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(60 - DateTime.Now.Second % 60), stop).ContinueWith(_ => { });
            try
            {
                var room = _sp.GetRequiredService<Room>(); var byom = _sp.GetRequiredService<Byom>(); var ink = _sp.GetRequiredService<Ink>(); var bk = _sp.GetRequiredService<Booking>();
                var day = DateTime.Now.ToString("yyyy-MM-dd");
                if (!_days.TryGetValue(day, out var u)) _days[day] = u = new UsageDay { Day = day };
                var laptop = byom.LaptopName != null;
                var inUse = room.InUse || laptop || ink.Active;
                if (inUse) u.Minutes++;
                if (inUse && !_wasInUse) u.Meetings++;
                _wasInUse = inUse;
                foreach (var p in room.Presenters.Select(p => p.Name + "|" + p.Slot)) if (_seenPresenters.Add(p)) u.Shares++;
                if (!inUse) _seenPresenters.Clear();
                if (laptop && !_byomWas) u.Byom++;
                _byomWas = laptop;
                if (bk.On && bk.Current(DateTime.UtcNow) != null) u.Booked++;
                if (ink.Active) u.Draw++;
                foreach (var old in _days.Keys.Where(k => string.CompareOrdinal(k, DateTime.Now.AddDays(-35).ToString("yyyy-MM-dd")) < 0).ToList()) _days.Remove(old);
                if (DateTime.Now.Minute % 5 == 0) File.WriteAllText(UsagePath, JsonSerializer.Serialize(_days.Values.ToList(), Json.Opts));
            }
            catch (Exception e) { _log.LogDebug(e, "usage"); }
        }
    }
    object UsageDays(int n) => _days.Values.Where(d => string.CompareOrdinal(d.Day, DateTime.Now.AddDays(-n).ToString("yyyy-MM-dd")) >= 0)
        .Select(d => new { d.Day, d.Minutes, d.Meetings, d.Shares, d.Byom, d.Booked, d.Draw }).ToList();
}
