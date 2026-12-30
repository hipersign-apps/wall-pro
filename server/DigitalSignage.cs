using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 12 Dec 2026: Hipersign Sign Pro, phase 1. Players (Android, Windows, any browser) pair with a 6-digit code and
/// get their own key. Each player downloads a bundle — its schedule, the layouts and playlists in it and the media they
/// use — keeps the media in its own storage and works out what to play from its schedule by itself, so it keeps playing
/// when the network or this server is down. It reports every 30 s: what it is showing, its screen, proof of play, and a
/// screenshot when asked. Alerts override everything on the screens they are sent to.
/// </summary>
public class DigitalSignage
{
    readonly Store _store; readonly Licence _lic; readonly LightVideos _light;
    public DigitalSignage(Store store, Licence lic, LightVideos light) { _store = store; _lic = lic; _light = light; Directory.CreateDirectory(Dir); Directory.CreateDirectory(ShotDir); }
    public string Dir => Path.Combine(_store.DataDir, "signage");
    string ShotDir => Path.Combine(Dir, "shots");

    // ---------- pairing (as touch panels: the screen shows a code, an editor types it in the console) ----------
    record Pair(string Code, DateTime Created, string Ip) { public string? Key; public string? PlayerId; public string? Name; }
    readonly ConcurrentDictionary<string, Pair> _pairs = new();
    void Prune() { foreach (var kv in _pairs) if (DateTime.UtcNow - kv.Value.Created > TimeSpan.FromMinutes(30)) _pairs.TryRemove(kv.Key, out _); }
    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public (string id, string code)? PairStart(string ip)
    {
        Prune();
        if (_pairs.Count >= 100 || _pairs.Values.Count(p => p.Ip == ip) >= 5) return null;
        string code;
        do code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"); while (_pairs.Values.Any(p => p.Code == code));
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _pairs[id] = new Pair(code, DateTime.UtcNow, ip);
        return (id, code);
    }
    public object? PairPoll(string id)
    {
        Prune();
        if (!_pairs.TryGetValue(id, out var p)) return null;
        if (p.Key == null) return new { state = "waiting", code = p.Code };
        _pairs.TryRemove(id, out _);
        return new { state = "paired", key = p.Key, id = p.PlayerId, name = p.Name };
    }
    public DsPlayer? PairApprove(string code, string name, List<string> groups, string orientation, Actor who)
    {
        Prune();
        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        var kv = _pairs.FirstOrDefault(x => x.Value.Code == code && x.Value.Key == null);
        if (kv.Value == null) return null;
        var key = Store.NewKey() + Store.NewKey();
        var pl = new DsPlayer { Id = Store.NewId("dp"), Name = name.Length > 0 ? name : $"Screen {_store.DsPlayers.Count + 1}", KeyHash = Hash(key), Ip = kv.Value.Ip, Groups = groups, Orientation = Orient(orientation) };
        _store.SaveDs(pl);
        kv.Value.Key = key; kv.Value.PlayerId = pl.Id; kv.Value.Name = pl.Name;
        _store.Log(who, "Signage", $"Paired screen {pl.Name} ({kv.Value.Ip})");
        return pl;
    }
    /// <summary>24 Dec 2026 (Simulator): a virtual screen, paired at once (no code to type).</summary>
    public (DsPlayer player, string key) SimScreen(string name, string orientation, Actor who)
    {
        var key = Store.NewKey() + Store.NewKey();
        var pl = new DsPlayer { Id = Store.NewId("dp"), Name = name, KeyHash = Hash(key), Ip = "simulator", Orientation = Orient(orientation), Sim = true, SimKey = key };
        _store.SaveDs(pl); _store.Log(who, "Simulator", $"Made the virtual screen {pl.Name}");
        return (pl, key);
    }
    public static string Orient(string? o) => o is "portrait" or "portrait-left" ? o : "landscape";

    public DsPlayer? ByKey(string? key)
    {
        if (string.IsNullOrEmpty(key) || key.Length < 20) return null;
        var h = Hash(key);
        return _store.DsPlayers.FirstOrDefault(p => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(p.KeyHash), Encoding.ASCII.GetBytes(h)));
    }

    // ---------- live state (memory) ----------
    public class Live { public DateTime Seen; public string Showing = ""; public string Now = ""; public string Content = ""; public string Error = ""; public bool Online => DateTime.UtcNow - Seen < TimeSpan.FromSeconds(90); public DateTime? ShotAt; public int Cached; public int Needed; public long CacheMb;
        // 13 Dec 2026: what the box says about itself, whether it is in its off hours, and its last log.
        public JsonObject? Dev; public bool Asleep; public string[] Log = Array.Empty<string>(); public DateTime? LogAt;
        // 30 Dec 2026: the file being downloaded now, and the videos that did not play smoothly on this screen (kept until they do).
        public JsonObject? Dl; public ConcurrentDictionary<string, JsonObject> Slow = new(); }
    readonly ConcurrentDictionary<string, Live> _live = new();
    readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _cmds = new();
    public Live? LiveOf(string id) => _live.TryGetValue(id, out var l) ? l : null;
    /// <summary>15 Dec 2026: is this screen's player app older than the one this controller hands out? Android app 1.0.N,
    /// Windows player 0.9.N (N is the controller's build number); browsers have no app.</summary>
    /// <summary>16 Dec 2026: the build number of the player apps this server hands out. The apps folder (next to the
    /// server, or mounted from the Sign Pro Cloud host) may carry a VERSION file ("222") when the apps are newer or older
    /// than the server itself; otherwise the server's own build number.</summary>
    public static int AppsBuild
    {
        get
        {
            try
            {
                var f = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "android", "VERSION"));
                if (File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim().Split('.').Last(), out var v) && v > 0) return v;
            }
            catch { }
            return typeof(Store).Assembly.GetName().Version?.Build ?? 0;
        }
    }
    public static bool AppIsOld(string app)
    {
        var n = AppsBuild;
        foreach (var pre in new[] { "1.0.", "0.9." })
            if (app.StartsWith(pre) && int.TryParse(app[pre.Length..], out var v)) return v < n;
        return false;
    }
    /// <summary>Sends "update" to every online screen with an older app (or to the given ones). Returns how many got it
    /// and how many of those are Android boxes that will ask on their screen (not set up as kiosk).</summary>
    public (int Sent, int Ask) UpdatePlayers(IEnumerable<string>? only = null)
    {
        int sent = 0, ask = 0; var set = only?.ToHashSet();
        foreach (var p in _store.DsPlayers)
        {
            if (set != null && !set.Contains(p.Id)) continue;
            var l = LiveOf(p.Id); if (l?.Seen is not DateTime seen || DateTime.UtcNow - seen > TimeSpan.FromSeconds(90) || l.Dev is not JsonObject dv) continue;
            var app = (string?)dv["app"] ?? ""; if (!AppIsOld(app) && set == null) continue;
            if (!app.StartsWith("1.0.") && !app.StartsWith("0.9.")) continue;
            Command(p.Id, "update"); sent++;
            if (app.StartsWith("1.0.") && (bool?)dv["owner"] != true) ask++;
        }
        return (sent, ask);
    }
    public void Command(string id, string cmd) => _cmds.GetOrAdd(id, _ => new()).Enqueue(cmd);
    public string? ShotPath(string id) { var p = Path.Combine(ShotDir, Path.GetFileName(id) + ".jpg"); return File.Exists(p) ? p : null; }

    /// <summary>A player's report: status, proof of play and maybe a screenshot. Answers with the commands waiting for it.</summary>
    public object Report(DsPlayer p, JsonObject b, string ip)
    {
        var now = DateTime.UtcNow;
        var l = _live.GetOrAdd(p.Id, _ => new Live());
        var wasOnline = l.Online;
        l.Seen = now; l.Showing = Str(b, "showing", 200); l.Now = Str(b, "now", 400); l.Content = Str(b, "content", 80); l.Error = Str(b, "error", 300);
        l.Cached = (int?)b["cached"] ?? 0; l.Needed = (int?)b["needed"] ?? 0; l.CacheMb = (long?)b["cacheMb"] ?? 0;
        var wasAsleep = l.Asleep; l.Asleep = b["asleep"] is JsonValue av && av.TryGetValue<bool>(out var ab) && ab;
        if (b["dev"] is JsonObject dv && dv.ToJsonString().Length < 2000) l.Dev = JsonNode.Parse(dv.ToJsonString()) as JsonObject;
        l.Dl = b["dl"] is JsonObject dl ? new JsonObject { ["name"] = Str(dl, "name", 120), ["pct"] = Math.Clamp(Int(dl, "pct"), 0, 100) } : null;
        if (b["smooth"] is JsonArray sm)
            foreach (var x in sm.Take(20).OfType<JsonObject>())
            {
                var id = Str(x, "id", 40); if (id.Length == 0) continue; var why = Str(x, "why", 10);
                if (why is not ("net" or "box")) l.Slow.TryRemove(id, out _);
                else if (l.Slow.Count < 50 || l.Slow.ContainsKey(id)) l.Slow[id] = new JsonObject { ["id"] = id, ["name"] = Str(x, "name", 120), ["why"] = why, ["pct"] = Math.Clamp(Int(x, "pct"), 0, 100), ["at"] = now.ToString("o") };
            }
        if (b["log"] is JsonArray lg) { l.Log = lg.Take(300).Select(x => x is JsonValue xv && xv.TryGetValue<string>(out var xs) ? (xs.Length > 300 ? xs[..300] : xs) : "").ToArray(); l.LogAt = now; _store.Touch("signage"); }
        if (wasAsleep != l.Asleep) _store.Touch("signage");
        var changed = p.Ip != ip || p.Platform != Str(b, "platform", 80) || p.Version != Str(b, "version", 40) || p.Width != ((int?)b["w"] ?? 0) || p.Height != ((int?)b["h"] ?? 0);
        p.Ip = ip; p.Platform = Str(b, "platform", 80); p.Version = Str(b, "version", 40); p.Width = (int?)b["w"] ?? 0; p.Height = (int?)b["h"] ?? 0;
        if (changed || p.LastSeen == null || now - p.LastSeen > TimeSpan.FromMinutes(5)) { p.LastSeen = now; _store.SaveDsQuiet(p); }
        else p.LastSeen = now;
        // Proof of play: what played, where and how long.
        if (b["plays"] is JsonArray plays && plays.Count > 0)
        {
            var sb = new StringBuilder();
            foreach (var x in plays.Take(500).OfType<JsonObject>())
                sb.AppendLine(JsonSerializer.Serialize(new { t = Str(x, "t", 40), p = p.Id, i = Str(x, "item", 40), n = Str(x, "name", 120), k = Str(x, "kind", 20), s = Math.Clamp((int?)x["secs"] ?? 0, 0, 86400), z = Str(x, "zone", 40), c = Str(x, "content", 80) }));
            lock (_playLock) File.AppendAllText(Path.Combine(Dir, $"plays-{now:yyyy-MM-dd}.jsonl"), sb.ToString());
        }
        Uptime(p.Id, now);
        // 13 Dec 2026: proof-of-play photos of advertisers' items (the player takes one an hour per item and screen).
        if (b["pops"] is JsonArray pops)
            foreach (var x in pops.Take(3).OfType<JsonObject>())
            {
                var img = Str(x, "img", 1_500_000); if (img.Length < 100 || !img.Contains(',')) continue;
                try
                {
                    var t = DateTime.TryParse(Str(x, "t", 40), null, System.Globalization.DateTimeStyles.RoundtripKind, out var tt) ? tt.ToUniversalTime() : now;
                    var day = t.ToLocalTime().ToString("yyyy-MM-dd"); var dir = Path.Combine(Dir, "pop", day); Directory.CreateDirectory(dir);
                    var item = new string(Str(x, "item", 40).Where(char.IsLetterOrDigit).ToArray());
                    var file = $"{p.Id}_{item}_{t.ToLocalTime():HHmmss}.jpg";
                    File.WriteAllBytes(Path.Combine(dir, file), Convert.FromBase64String(img[(img.IndexOf(',') + 1)..]));
                    lock (_playLock) File.AppendAllText(Path.Combine(Dir, "pop", $"pop-{day}.jsonl"), JsonSerializer.Serialize(new { t = t.ToString("o"), p = p.Id, i = item, n = Str(x, "name", 120), f = file }) + "\n");
                }
                catch { }
            }
        if (Str(b, "shot", 4_000_000) is { Length: > 100 } shot && shot.Contains(','))
        {
            try { File.WriteAllBytes(Path.Combine(ShotDir, p.Id + ".jpg"), Convert.FromBase64String(shot[(shot.IndexOf(',') + 1)..])); l.ShotAt = now; } catch { }
        }
        if (!wasOnline) { _store.Touch("signage"); }
        var cmds = new List<string>();
        if (_cmds.TryGetValue(p.Id, out var q)) while (q.TryDequeue(out var c)) cmds.Add(c);
        return new { cmds, v = Version(p) };
    }
    readonly object _playLock = new();
    static int Int(JsonObject b, string k) => b[k] is JsonValue v && v.TryGetValue<double>(out var x) ? (int)Math.Clamp(x, -1e9, 1e9) : 0;
    static string Str(JsonObject b, string k, int max) { var s = b[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : ""; return s.Length > max ? s[..max] : s; }

    // Minutes online per player and day (one per minute at most), for the uptime report.
    readonly ConcurrentDictionary<string, DateTime> _lastMinute = new();
    void Uptime(string id, DateTime now)
    {
        var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        if (_lastMinute.TryGetValue(id, out var m) && m == minute) return;
        _lastMinute[id] = minute;
        lock (_playLock) File.AppendAllText(Path.Combine(Dir, $"uptime-{now.ToLocalTime():yyyy-MM-dd}.txt"), id + "\n");
    }

    // ---------- the bundle a player plays from ----------
    /// <summary>A hash of everything that makes up a player's bundle, so it fetches the bundle again only when it changed.</summary>
    public string Version(DsPlayer p) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(BundleCore(p, "", false), Json.Opts))))[..16];

    public object Bundle(DsPlayer p, string key) => BundleCore(p, key, true);

    object BundleCore(DsPlayer p, string key, bool withVersion)
    {
        var events = _store.DsEvents.Where(e => e.On && (e.Until == null || e.Until > DateTime.UtcNow) && Targets(e.Players, e.Groups, p)).OrderByDescending(e => e.Priority).ThenByDescending(e => e.Created).ToList();
        var def = p.Default.Length > 0 ? p.Default : _store.Settings.DsDefault;
        var contents = events.Select(e => e.Content).Append(def).Where(c => c.Length > 0).Distinct().ToList();
        var layouts = new Dictionary<string, object>(); var playlists = new Dictionary<string, object>(); var media = new Dictionary<string, object>();
        Dictionary<string, object> ks;
        lock (_bundleLock) { kiosks = new(); _bp = p; foreach (var c in contents) AddContent(c, layouts, playlists, media, key); ks = kiosks; }
        if (_store.Settings.DsBrand.Logo is { Length: > 0 } logo) AddMedia(logo, media, key);
        var (mark, locked) = Mark(p);
        var bundle = new Dictionary<string, object?>
        {
            ["player"] = new { p.Id, p.Name, p.Orientation },
            ["entries"] = events.Select(e => new { e.Id, e.Name, e.Content, e.Days, e.From, e.To, start = e.StartDate, end = e.EndDate, e.Priority, until = e.Until?.ToString("o") }),
            ["def"] = def,
            ["layouts"] = layouts, ["playlists"] = playlists, ["media"] = media, ["kiosks"] = ks, ["screen"] = new { tzId = Iana(Zone(p)), hours = p.Hours, volume = p.Volume, player = p.Player, restartAt = p.RestartAt, watchdog = p.Watchdog, nudge = p.Nudge, chase = p.Chase, audience = p.Audience && _lic.Ai().Allowed, sync = p.Sync, span = p.Span }, ["brand"] = _store.Settings.DsBrand, ["counters"] = _store.Settings.DsCounters,
            ["alerts"] = Alerts(p).Select(a => new { a.Id, a.Text, a.Style, a.Pos, until = a.Until?.ToString("o") }),
            ["mark"] = mark, ["locked"] = locked,
            // 16 Dec 2026 (R1): the controller's USB signing key, so the box takes only this controller's sticks.
            ["usbKey"] = UsbSigning.PublicKey(_store.DataDir),
        };
        if (withVersion)
        {
            bundle["v"] = Version(p);
            bundle["now"] = DateTime.UtcNow.ToString("o");
            bundle["tz"] = (int)Zone(p).GetUtcOffset(DateTime.UtcNow).TotalMinutes;
        }
        return bundle;
    }

    public static bool Targets(List<string> players, List<string> groups, DsPlayer p) =>
        (players.Count == 0 && groups.Count == 0) || players.Contains(p.Id) || groups.Any(g => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase));

    // ---------- 15 Dec 2026: what a screen plays and why ----------
    /// <summary>The same rule the player uses (signage.html entryOn), in the controller's time.</summary>
    // ---------- 15 Dec 2026: time zones. Each screen can have its own; "" = the account's (this server's) zone. ----------
    public static TimeZoneInfo Zone(DsPlayer p) => FindZone(p.Tz) ?? TimeZoneInfo.Local;
    public static TimeZoneInfo? FindZone(string id) { if (string.IsNullOrWhiteSpace(id)) return null; try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { return null; } }
    /// <summary>The IANA name ("Asia/Dubai") a player can use with Intl; Windows names are converted.</summary>
    public static string Iana(TimeZoneInfo z) => z.HasIanaId ? z.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(z.Id, out var i) ? i! : "";
    public static DateTime LocalNow(DsPlayer p) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone(p));
    public static DateTime ToZone(DsPlayer p, DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc, DateTimeKind.Utc), Zone(p));
    static DateTime ToUtc(TimeZoneInfo z, DateTime local) { try { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), z); } catch { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.AddHours(1), DateTimeKind.Unspecified), z); } }
    /// <summary>Every zone a screen can be given, with its offset now (for the console's list).</summary>
    public static List<object> Zones()
    {
        var u = DateTime.UtcNow;
        return TimeZoneInfo.GetSystemTimeZones().Select(z => (z, id: Iana(z))).Where(x => x.id.Length > 0 && x.id.Contains('/') && !x.id.StartsWith("Etc/")).GroupBy(x => x.id).Select(g => g.First())
            .Select(x => (x.id, off: (int)x.z.GetUtcOffset(u).TotalMinutes)).OrderBy(x => x.off).ThenBy(x => x.id)
            .Select(x => (object)new { id = x.id, off = x.off, label = $"(UTC{(x.off < 0 ? "−" : "+")}{Math.Abs(x.off) / 60:00}:{Math.Abs(x.off) % 60:00}) {x.id.Replace('_', ' ')}" }).ToList();
    }

    public static bool EntryOn(DsEvent e, DateTime local) => EntryOn(e, local, null);
    public static bool EntryOn(DsEvent e, DateTime local, DateTime? utc)
    {
        if (e.Until != null && (utc ?? local.ToUniversalTime()) >= e.Until.Value) return false;
        int day = (int)local.DayOfWeek, min = local.Hour * 60 + local.Minute; var date = local.ToString("yyyy-MM-dd");
        static int? Hm(string s) => s.Length == 5 && int.TryParse(s[..2], out var h) && int.TryParse(s[3..], out var m) ? h * 60 + m : null;
        int? f = Hm(e.From), t = Hm(e.To);
        if (e.Days.Count > 0 && !e.Days.Contains(day))
            if (!(f != null && t != null && f > t && min < t && e.Days.Contains((day + 6) % 7))) return false;
        if (e.StartDate.Length > 0 && string.CompareOrdinal(date, e.StartDate) < 0) return false;
        if (e.EndDate.Length > 0 && string.CompareOrdinal(date, e.EndDate) > 0) return false;
        if (f == null || t == null || f == t) return true;
        return f < t ? min >= f && min < t : min >= f || min < t;
    }
    /// <summary>The moments when what plays could change: every entry's start and end time on each day, each midnight,
    /// and each Play now's end (exact, instead of steps).</summary>
    static IEnumerable<DateTime> Moments(List<DsEvent> live, DateTime now, int days, TimeZoneInfo z)
    {
        static int? Hm(string s) => s.Length == 5 && int.TryParse(s[..2], out var h) && int.TryParse(s[3..], out var m) ? h * 60 + m : null;
        var set = new SortedSet<DateTime>();
        for (var d = 0; d <= days; d++)
        {
            var day = now.Date.AddDays(d); set.Add(day);
            foreach (var e in live) foreach (var hm in new[] { Hm(e.From), Hm(e.To) }) if (hm is int m) set.Add(day.AddMinutes(m));
        }
        foreach (var e in live) if (e.Until is DateTime u) set.Add(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(u.Kind == DateTimeKind.Local ? u.ToUniversalTime() : u, DateTimeKind.Utc), z));
        return set.Where(t => t > now && t <= now.AddDays(days));
    }
    /// <summary>For the list of screens: why it plays what it plays now, and when that next changes (within 24 hours).</summary>
    public object Why(DsPlayer p)
    {
        var z = Zone(p); var utc = DateTime.UtcNow; var now = TimeZoneInfo.ConvertTimeFromUtc(utc, z);
        var live = _store.DsEvents.Where(e => e.On && (e.Until == null || e.Until > utc) && Targets(e.Players, e.Groups, p)).OrderByDescending(e => e.Priority).ThenByDescending(e => e.Created).ToList();
        string Win(DateTime t) => live.FirstOrDefault(e => EntryOn(e, t, ToUtc(z, t)))?.Id ?? "";
        var w = Win(now); var ev = live.FirstOrDefault(e => e.Id == w);
        string? next = null;
        foreach (var t in Moments(live, now, 1, z)) { if (t > now.AddHours(24)) break; if (Win(t) != w) { next = t.ToString("yyyy-MM-ddTHH:mm"); break; } }
        var def = p.Default.Length > 0 ? p.Default : _store.Settings.DsDefault;
        return new { source = ev != null ? (ev.Until != null ? "playnow" : "schedule") : def.Length == 0 ? "nothing" : p.Default.Length > 0 ? "screen-default" : "default",
            entry = ev?.Id ?? "", name = ev?.Name ?? "", content = ev?.Content ?? def, until = ev?.Until?.ToString("o"), next, entries = live.Count,
            tz = Iana(z), local = now.ToString("yyyy-MM-ddTHH:mm"), off = (int)z.GetUtcOffset(utc).TotalMinutes };
    }
    /// <summary>Everything that decides what this screen plays: the entries that reach it (with how they reach it and
    /// whether they play now), its default, the alerts on it and the next changes over 7 days.</summary>
    public object Plan(DsPlayer p)
    {
        var z = Zone(p); var utc = DateTime.UtcNow; var now = TimeZoneInfo.ConvertTimeFromUtc(utc, z);
        var all = _store.DsEvents.Where(e => Targets(e.Players, e.Groups, p) && (e.Until == null || e.Until > utc)).OrderByDescending(e => e.Priority).ThenByDescending(e => e.Created).ToList();
        var live = all.Where(e => e.On).ToList();
        var def = p.Default.Length > 0 ? p.Default : _store.Settings.DsDefault;
        string Win(DateTime t) => live.FirstOrDefault(e => EntryOn(e, t, ToUtc(z, t)))?.Id ?? "";
        var winNow = Win(now);
        // Next changes: what plays, in 15-minute steps over the next 7 days (the first 24 changes).
        var changes = new List<object>(); var last = winNow;
        foreach (var t in Moments(live, now, 7, z))
        {
            if (changes.Count >= 14) break;
            var w = Win(t); if (w == last) continue; last = w;
            var ev = live.FirstOrDefault(e => e.Id == w);
            changes.Add(new { at = t.ToString("yyyy-MM-ddTHH:mm"), entry = w, name = ev?.Name ?? "", content = ev?.Content ?? def, isDefault = ev == null });
        }
        var l = LiveOf(p.Id);
        return new
        {
            player = new { p.Id, p.Name, p.Groups, p.Sync, online = l != null && l.Seen is DateTime se && utc - se < TimeSpan.FromSeconds(90), now = l?.Now, showing = l?.Showing, content = l?.Content },
            serverTime = now.ToString("yyyy-MM-ddTHH:mm"), tz = Iana(z), tzOwn = p.Tz.Length > 0, off = (int)z.GetUtcOffset(utc).TotalMinutes,
            playing = winNow.Length > 0 ? new { source = live.First(e => e.Id == winNow).Until != null ? "playnow" : "schedule", entry = winNow, content = live.First(e => e.Id == winNow).Content }
                : (object)new { source = def.Length == 0 ? "nothing" : p.Default.Length > 0 ? "screen-default" : "default", entry = "", content = def },
            entries = all.Select(e => new
            {
                e.Id, e.Name, e.Content, e.Priority, e.On, e.Days, e.From, e.To, start = e.StartDate, end = e.EndDate, until = e.Until?.ToString("o"),
                playNow = e.Until != null || e.Priority == 11,
                how = e.Players.Contains(p.Id) ? "screen" : e.Groups.FirstOrDefault(g => p.Groups.Contains(g)) is string g ? "group:" + g : "all",
                others = e.Players.Count(x => x != p.Id) + e.Groups.Count(x => !p.Groups.Contains(x)),
                state = !e.On ? "off" : e.Id == winNow ? "playing" : EntryOn(e, now, utc) ? "hidden" : "waiting",
            }),
            screenDefault = p.Default, allDefault = _store.Settings.DsDefault,
            alerts = Alerts(p).Select(a => new { a.Id, a.Text, a.Style, until = a.Until?.ToString("o") }),
            changes,
        };
    }

    public IEnumerable<DsAlert> Alerts(DsPlayer p) => _store.DsAlerts.Where(a => (a.Until == null || a.Until > DateTime.UtcNow) && Targets(a.Players, a.Groups, p));

    Dictionary<string, object> kiosks = new(); readonly object _bundleLock = new();
    void AddContent(string c, Dictionary<string, object> layouts, Dictionary<string, object> playlists, Dictionary<string, object> media, string key)
    {
        if (c.StartsWith("layout:") && _store.DsLayouts.FirstOrDefault(l => l.Id == c[7..]) is DsLayout l)
        {
            layouts[l.Id] = new { l.Id, l.Name, l.Shape, l.Bg, l.Width, l.Height, zones = l.Zones };
            foreach (var z in l.Zones.Where(z => z.Kind == "playlist" && z.Playlist.Length > 0)) AddPlaylist(z.Playlist, playlists, media, key);
        }
        else if (c.StartsWith("playlist:")) AddPlaylist(c[9..], playlists, media, key);
        // 13 Dec 2026: a touch kiosk, with what its buttons open and its attract loop.
        else if (c.StartsWith("kiosk:") && (c == "kiosk:draft" && _draft != null ? _draft : _store.DsKiosks.FirstOrDefault(k => k.Id == c[6..])) is DsKiosk k)
        {
            if (kiosks.ContainsKey(k.Id)) return;   // 24 Dec 2026: kiosks linked by language buttons link back
            kiosks[k.Id] = k;
            foreach (var kl in k.Langs ?? new()) if (kl.Kiosk.Length > 0) AddContent("kiosk:" + kl.Kiosk, layouts, playlists, media, key);
            if (k.Attract.Length > 0) AddPlaylist(k.Attract, playlists, media, key);
            AddMedia(k.BgSrc, media, key); AddMedia(k.Design?.Banner ?? "", media, key);   // 19 Dec 2026: the banner and button pictures
            foreach (var b in k.AllButtons().Where(b => b.Image.Length > 0)) AddMedia(b.Image, media, key);
            foreach (var b in k.AllButtons().Where(b => b.Info is { Picture.Length: > 0 })) AddMedia(b.Info!.Picture, media, key);   // 24 Dec 2026: information cards
            foreach (var b in k.AllButtons())
                if (b.Target.StartsWith("playlist:")) AddPlaylist(b.Target[9..], playlists, media, key);
                else if (b.Target.StartsWith("media:")) AddMedia(b.Target[6..], media, key);
        }
    }

    DsPlayer? _bp;   // the screen whose bundle is being made (under _bundleLock)
    DsKiosk? _draft;  // 19 Dec 2026: the kiosk being edited, for the editor's live preview (under _bundleLock)
    public object PreviewKiosk(DsPlayer p, DsKiosk draft) { lock (_bundleLock) { _draft = draft; try { return Bundle(p, ""); } finally { _draft = null; } } }
    void AddPlaylist(string id, Dictionary<string, object> playlists, Dictionary<string, object> media, string key)
    {
        if (playlists.ContainsKey(id) || _store.DsPlaylists.FirstOrDefault(x => x.Id == id) is not DsPlaylist pl) return;
        var items = Flatten(pl, 0).ToList();
        // 18 Dec 2026 (R4): an ad break becomes the slots booked for this screen today (none booked: nothing plays there).
        if (items.Any(i => i.Kind == "ads")) items = items.SelectMany(i => i.Kind == "ads" ? DsAds.Expand(_store, i, _bp) : new List<DsItem> { i }).ToList();
        // 18 Dec 2026 (Adipoly's decision): rules are in every plan. Only the audience conditions (people watching, counted
        // by the camera) stay in the Private AI add-on: without it they are left out and the rest of the rule still holds.
        if (!_lic.Ai().Allowed && items.Any(i => i.When != null && (i.When.Kind == "audience" || (i.When.Also?.Any(a => a.Kind == "audience") ?? false))))
            items = items.Select(i =>
            {
                if (i.When == null) return i;
                var conds = new[] { i.When }.Concat(i.When.Also ?? new()).Where(w => w.Kind != "audience").ToList();
                if (conds.Count == 1 + (i.When.Also?.Count ?? 0)) return i;
                var c = JsonSerializer.Deserialize<DsItem>(JsonSerializer.Serialize(i))!;
                if (conds.Count == 0) { c.When = null; return c; }
                var top = JsonSerializer.Deserialize<DsWhen>(JsonSerializer.Serialize(conds[0]))!; top.Also = conds.Count > 1 ? conds.Skip(1).ToList() : null; c.When = top; return c;
            }).ToList();
        playlists[id] = new { pl.Id, pl.Name, pl.Shuffle, items };
        foreach (var i in items.Where(i => i.Kind == "media")) { AddMedia(i.Src, media, key); foreach (var r in i.Rot ?? new()) AddMedia(r, media, key); }
        // 18 Dec 2026 (R4): the picture of a spotlight or price-tag widget too.
        foreach (var i in items.Where(i => i.Kind == "widget" && i.Widget is { Type: "spotlight" or "pricetag" })) AddMedia(i.Widget!.Name, media, key);
        // 12 Dec 2026: pictures used on designer slides travel with the playlist too.
        foreach (var i in items.Where(i => i.Kind == "design" && i.Design != null))
        {
            AddMedia(i.Design!.BgSrc, media, key);
            foreach (var e in i.Design.Els) AddMedia(e.Src, media, key);
        }
    }
    void AddMedia(string id, Dictionary<string, object> media, string key)
    {
        if (string.IsNullOrEmpty(id) || media.ContainsKey(id)) return;
        if (_store.Sources.FirstOrDefault(s => s.Id == id) is Source s && FileFor(_bp, s) is string f)
        {
            var fi = new FileInfo(f);
            media[s.Id] = new { url = $"/signage/media/{s.Id}?k={Uri.EscapeDataString(key)}&t={fi.LastWriteTimeUtc.Ticks:x}", type = s.Type == SourceTypes.Media ? "video" : s.Type == SourceTypes.Document ? "pdf" : "image", size = fi.Length, tag = fi.LastWriteTimeUtc.Ticks.ToString("x"), s.Name, dur = s.Duration };
        }
    }

    /// <summary>A playlist's items with nested playlists opened up (3 levels at most, no loops).</summary>
    IEnumerable<DsItem> Flatten(DsPlaylist pl, int depth)
    {
        foreach (var i in pl.Items)
        {
            if (i.Kind == "playlist")
            {
                if (depth < 3 && i.Src != pl.Id && _store.DsPlaylists.FirstOrDefault(x => x.Id == i.Src) is DsPlaylist sub)
                    foreach (var j in Flatten(sub, depth + 1)) yield return j;
            }
            // 12 Dec 2026: a file past its expiry date in the media library no longer plays.
            else if (i.Kind != "media" || _store.Sources.Any(s => s.Id == i.Src && !MediaInfo.Expired(s))) yield return i;
        }
    }

    /// <summary>12 Dec 2026: "now serving" counters. A number steps up or down (A 042 → A 043 keeps its letters and
    /// zeros); any text can be set. Screens see the change within 5 seconds, without restarting what they play.</summary>
    public (string? value, string? err) Counter(string name, string? value, string? step)
    {
        lock (_playLock)
        {
            var st = _store.Settings; var cur = st.DsCounters.TryGetValue(name, out var v) ? v : "0";
            string nv;
            if (value != null) { nv = value.Trim(); if (nv.Length > 20) return (null, "At most 20 characters."); }
            else if (step is "next" or "prev")
            {
                var m = System.Text.RegularExpressions.Regex.Match(cur, @"^(.*?)(\d+)$");
                if (!m.Success) nv = step == "next" ? cur + "1" : cur;
                else { var n = long.Parse(m.Groups[2].Value) + (step == "next" ? 1 : -1); if (n < 0) n = 0; nv = m.Groups[1].Value + n.ToString().PadLeft(m.Groups[2].Value.Length, '0'); }
            }
            else if (step == "reset") nv = System.Text.RegularExpressions.Regex.Replace(cur, @"\d+$", mm => new string('0', mm.Value.Length - 1) + "1");
            else return (null, "Say value, or step next, prev or reset.");
            st.DsCounters[name] = nv; if (st.DsCounters.Count > 50) return (null, "At most 50 counters.");
            _store.SaveSettings(st); _store.Touch("signage");
            return (nv, null);
        }
    }

    /// <summary>30 Dec 2026: the file this screen plays: the original, or the lighter copy when the screen is set to it and
    /// the copy is ready.</summary>
    public string? FileFor(DsPlayer? p, Source s) => MediaFile(s) is not string f ? null : p?.Quality == "hd" && _light.For(s) is string l ? l : f;
    public string? MediaFile(Source s)
    {
        if (s.Type is not (SourceTypes.Image or SourceTypes.Media or SourceTypes.Document)) return null;   // 12 Dec 2026: PDFs too (page by page)
        var path = Path.Combine(_store.MediaDir, Path.GetFileName(s.Addr));
        return File.Exists(path) ? path : null;
    }

    // ---------- licence ----------
    /// <summary>The mark a player shows over its content, and whether the product is locked (licence ended).</summary>
    public (string? mark, bool locked) Mark(DsPlayer p)
    {
        var st = _lic.ProductState("signage");
        if (Licence.On(st))
        {
            if (st.State == "licensed" && st.Qty > 0 && !p.Sim)   // 24 Dec 2026: virtual screens (Simulator) use no licence
            {
                var rank = _store.DsPlayers.Where(x => !x.Sim).OrderBy(x => x.Paired).ThenBy(x => x.Id).ToList().FindIndex(x => x.Id == p.Id);
                if (rank >= st.Qty) return ($"Not licensed: this licence covers {st.Qty} screen{(st.Qty == 1 ? "" : "s")}", false);
            }
            // 16 Dec 2026 (R1): the free plan shows a small mark in a corner.
            if (st.Tier == "free") return ("free:Hipersign Sign Pro · free", false);
            return (null, false);
        }
        return (st.State == "expired" ? "Licence expired" : "Unlicensed copy", true);
    }
    public int Allowed() { var st = _lic.ProductState("signage"); return st.State == "licensed" && st.Qty > 0 ? st.Qty : st.State is "licensed" or "trial" ? int.MaxValue : 0; }

    // ---------- reports ----------
    /// <summary>13 Dec 2026 (advertiser reports): only some screens (null = all) and items whose name has q, or whose
    /// media carries the tag (a campaign or an advertiser).</summary>
    public object PlayReport(DateTime fromLocal, DateTime toLocal, HashSet<string>? only = null, string? q = null, string? tag = null)
    {
        var tagItems = TagItems(tag);
        var perHour = new int[24]; var cell = new Dictionary<(string item, string player), (int plays, long secs)>();
        var items = new Dictionary<string, (string name, string kind, int plays, long secs)>();
        var perPlayer = new Dictionary<string, (int plays, long secs)>();
        var perDay = new SortedDictionary<string, int>();
        for (var d = fromLocal.Date; d <= toLocal.Date; d = d.AddDays(1))
        {
            // Files are named by UTC day; a local day can touch two of them.
            foreach (var day in new[] { d.AddDays(-1), d, d.AddDays(1) }.Distinct())
            {
                var f = Path.Combine(Dir, $"plays-{day:yyyy-MM-dd}.jsonl"); if (!File.Exists(f)) continue;
                foreach (var line in SafeLines(f))
                {
                    JsonObject? o; try { o = JsonNode.Parse(line) as JsonObject; } catch { continue; }
                    if (o == null || !DateTime.TryParse((string?)o["t"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) continue;
                    var lt = t.ToLocalTime(); if (lt.Date != d) continue;
                    var key = ((string?)o["i"] ?? "") + "|" + ((string?)o["k"] ?? "");
                    var secs = (int?)o["s"] ?? 0;
                    var pid0 = (string?)o["p"] ?? "";
                    if (only != null && !only.Contains(pid0)) continue;
                    if (!string.IsNullOrWhiteSpace(q) && ((string?)o["n"] ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (tagItems != null && !tagItems.Contains((string?)o["i"] ?? "")) continue;
                    perHour[lt.Hour]++;
                    var ck = ((string?)o["i"] ?? "", pid0); var cv = cell.GetValueOrDefault(ck); cell[ck] = (cv.plays + 1, cv.secs + secs);
                    var cur = items.TryGetValue(key, out var x) ? x : ((string?)o["n"] ?? "", (string?)o["k"] ?? "", 0, 0L);
                    items[key] = (cur.Item1, cur.Item2, cur.Item3 + 1, cur.Item4 + secs);
                    var pid = (string?)o["p"] ?? "";
                    var pp = perPlayer.TryGetValue(pid, out var y) ? y : (0, 0L);
                    perPlayer[pid] = (pp.Item1 + 1, pp.Item2 + secs);
                    perDay[lt.ToString("yyyy-MM-dd")] = perDay.GetValueOrDefault(lt.ToString("yyyy-MM-dd")) + 1;
                }
            }
        }
        var uptime = new Dictionary<string, int>();
        for (var d = fromLocal.Date; d <= toLocal.Date; d = d.AddDays(1))
        {
            var f = Path.Combine(Dir, $"uptime-{d:yyyy-MM-dd}.txt"); if (!File.Exists(f)) continue;
            foreach (var id in SafeLines(f)) uptime[id] = uptime.GetValueOrDefault(id) + 1;
        }
        // 12 Dec 2026: online time is counted against the minutes the screen could have been online in the period
        // (from when it was added, up to now), not the whole period: a screen added today showed 0% for the week.
        double Possible(DsPlayer p)
        {
            var start = fromLocal.Date; var paired = p.Paired.ToLocalTime(); if (paired > start) start = paired;
            var end = toLocal.Date.AddDays(1); var nowL = DateTime.Now; if (nowL < end) end = nowL;
            return Math.Max(1, (end - start).TotalMinutes);
        }
        return new
        {
            from = fromLocal.ToString("yyyy-MM-dd"), to = toLocal.ToString("yyyy-MM-dd"),
            items = items.Select(kv => new { item = kv.Key.Split('|')[0], name = kv.Value.name, kind = kv.Value.kind, plays = kv.Value.plays, secs = kv.Value.secs }).OrderByDescending(x => x.plays).Take(500),
            perHour,
            // Plays of each item on each screen (the items most played, for the advertiser's table).
            cells = cell.Select(kv => new { item = kv.Key.item, player = kv.Key.player, plays = kv.Value.plays, secs = kv.Value.secs }).OrderByDescending(x => x.plays).Take(2000),
            players = _store.DsPlayers.Where(p => only == null || only.Contains(p.Id)).Select(p => new { p.Id, p.Name, plays = perPlayer.GetValueOrDefault(p.Id).Item1, secs = perPlayer.GetValueOrDefault(p.Id).Item2, onlineMin = uptime.GetValueOrDefault(p.Id), uptimePct = Math.Min(100, Math.Round(100.0 * uptime.GetValueOrDefault(p.Id) / Possible(p), 1)) }),
            perDay = perDay.Select(kv => new { day = kv.Key, plays = kv.Value }),
        };
    }
    /// <summary>13 Dec 2026: what belongs to a campaign (media tag): its media (a media play is recorded by the media's
    /// id) and the playlist items showing them (designed slides and proof photos are recorded by the item's id).</summary>
    HashSet<string>? TagItems(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var media = _store.Sources.Where(x => (x.Tags ?? new()).Contains(tag, StringComparer.OrdinalIgnoreCase)).Select(x => x.Id).ToHashSet();
        return _store.DsPlaylists.SelectMany(p => p.Items).Where(i => (i.Kind == "media" && media.Contains(i.Src)) || (i.Kind == "design" && i.Design != null && i.Design.Els.Any(e => media.Contains(e.Src))))
            .Select(i => i.Id).Concat(media).ToHashSet();
    }
    /// <summary>13 Dec 2026: people watching each screen now (the audience counter), for audience rules.</summary>
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int n, DateTime at)> _aud = new();
    public void SetAudience(string pid, int n) => _aud[pid] = (n, DateTime.UtcNow);
    public int? Audience(string pid) => _aud.TryGetValue(pid, out var x) && DateTime.UtcNow - x.at < TimeSpan.FromSeconds(30) ? x.n : null;

    /// <summary>13 Dec 2026: proof-of-play photos between two local days, newest first.</summary>
    public List<object> Pops(DateTime fromLocal, DateTime toLocal, HashSet<string>? only, string? q, string? tag = null)
    {
        var tagItems = TagItems(tag);
        var list = new List<(DateTime t, object o)>();
        for (var d = fromLocal.Date; d <= toLocal.Date; d = d.AddDays(1))
        {
            var f = Path.Combine(Dir, "pop", $"pop-{d:yyyy-MM-dd}.jsonl"); if (!File.Exists(f)) continue;
            foreach (var line in SafeLines(f))
            {
                JsonObject? o; try { o = JsonNode.Parse(line) as JsonObject; } catch { continue; } if (o == null) continue;
                var pid = (string?)o["p"] ?? ""; var n = (string?)o["n"] ?? "";
                if (only != null && !only.Contains(pid)) continue;
                if (!string.IsNullOrWhiteSpace(q) && n.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (tagItems != null && !tagItems.Contains((string?)o["i"] ?? "")) continue;
                DateTime.TryParse((string?)o["t"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t);
                list.Add((t, new { t = (string?)o["t"], player = _store.DsPlayers.FirstOrDefault(x => x.Id == pid)?.Name ?? pid, name = n, url = $"/api/ds/pop/{d:yyyy-MM-dd}/{(string?)o["f"]}" }));
            }
        }
        return list.OrderByDescending(x => x.t).Take(500).Select(x => x.o).ToList();
    }
    public string? PopFile(string day, string file)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(day, @"^\d{4}-\d\d-\d\d$") || !System.Text.RegularExpressions.Regex.IsMatch(file, @"^[A-Za-z0-9_]+\.jpg$")) return null;
        var f = Path.Combine(Dir, "pop", day, file); return File.Exists(f) ? f : null;
    }
    static IEnumerable<string> SafeLines(string f) { try { return File.ReadAllLines(f); } catch { return Array.Empty<string>(); } }

    /// <summary>Proof of play older than a year is deleted.</summary>
    public void Clean()
    {
        foreach (var f in Directory.EnumerateFiles(Dir, "*-????-??-??.*"))
            if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-400)) try { File.Delete(f); } catch { }
        // Proof-of-play photos: kept 120 days.
        var pop = Path.Combine(Dir, "pop");
        if (Directory.Exists(pop))
            foreach (var d in Directory.EnumerateDirectories(pop))
                if (DateTime.TryParse(Path.GetFileName(d), out var day) && day < DateTime.Now.Date.AddDays(-120)) try { Directory.Delete(d, true); File.Delete(Path.Combine(pop, $"pop-{Path.GetFileName(d)}.jsonl")); } catch { }
    }

    // ---------- ready-made layouts ----------
    public record Template(string Id, string Name, string Shape, DsZone[] Zones);
    static DsZone Z(string id, string name, double x, double y, double w, double h, string kind = "playlist") => new() { Id = id, Name = name, X = x, Y = y, W = w, H = h, Kind = kind };
    public static readonly Template[] Templates =
    {
        new("full", "Full screen", "landscape", new[] { Z("main", "Main", 0, 0, 100, 100) }),
        new("main-ticker", "Main with a ticker", "landscape", new[] { Z("main", "Main", 0, 0, 100, 90), Z("ticker", "Ticker", 0, 90, 100, 10, "ticker") }),
        new("split", "Two halves", "landscape", new[] { Z("left", "Left", 0, 0, 50, 100), Z("right", "Right", 50, 0, 50, 100) }),
        new("main-side", "Main and side", "landscape", new[] { Z("main", "Main", 0, 0, 70, 100), Z("side", "Side", 70, 0, 30, 100) }),
        new("lbar", "L-bar", "landscape", new[] { Z("main", "Main", 0, 0, 75, 85), Z("side", "Side", 75, 0, 25, 85), Z("clock", "Clock", 75, 85, 25, 15, "clock"), Z("ticker", "Ticker", 0, 85, 75, 15, "ticker") }),
        // 18 Dec 2026 (R3): live TV (a live input item) with offers at the side and a ticker and clock below, 16:9 for the TV picture.
        new("tv-lbar", "TV + L-bar (live input)", "landscape", new[] { Z("tv", "Live TV", 0, 0, 76, 76), Z("side", "Offers", 76, 0, 24, 76), Z("ticker", "Ticker", 0, 76, 76, 24, "ticker"), Z("clock", "Clock", 76, 76, 24, 24, "clock") }),
        new("grid4", "Four quarters", "landscape", new[] { Z("q1", "Top left", 0, 0, 50, 50), Z("q2", "Top right", 50, 0, 50, 50), Z("q3", "Bottom left", 0, 50, 50, 50), Z("q4", "Bottom right", 50, 50, 50, 50) }),
        new("menu3", "Menu board, three columns", "landscape", new[] { Z("header", "Header", 0, 0, 100, 14, "text"), Z("c1", "Column 1", 0, 14, 33.34, 86), Z("c2", "Column 2", 33.34, 14, 33.33, 86), Z("c3", "Column 3", 66.67, 14, 33.33, 86) }),
        new("p-full", "Portrait, full screen", "portrait", new[] { Z("main", "Main", 0, 0, 100, 100) }),
        new("p-three", "Portrait, three parts", "portrait", new[] { Z("top", "Top", 0, 0, 100, 30), Z("middle", "Middle", 0, 30, 100, 55), Z("bottom", "Bottom", 0, 85, 100, 15) }),
        new("p-ticker", "Portrait with a ticker", "portrait", new[] { Z("main", "Main", 0, 0, 100, 92), Z("ticker", "Ticker", 0, 92, 100, 8, "ticker") }),
    };
}
