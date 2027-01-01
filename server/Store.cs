using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace WallPro;

/// <summary>
/// All configuration lives in one SQLite file (wallpro.db) as JSON documents, so a backup is one file
/// and the schema can grow without migrations. Reads come from memory; every change is written through.
/// </summary>
public class Store
{
    readonly object _lock = new();
    readonly string _cs;
    public string DataDir { get; }
    public string MediaDir { get; }

    public Wall Wall { get; private set; } = new();
    /// <summary>0.8: other walls driven by this controller (the main wall is <see cref="Wall"/>).</summary>
    public List<Wall> ExtraWalls { get; private set; } = new();
    public IEnumerable<Wall> Walls => new[] { Wall }.Concat(ExtraWalls);
    public Wall WallById(string? id) => string.IsNullOrEmpty(id) || id == "main" ? Wall : ExtraWalls.FirstOrDefault(w => w.Id == id) ?? Wall;
    public Wall WallOf(Layout l) => WallById(l.WallId);
    public string? OnWallOf(string? wallId) => string.IsNullOrEmpty(wallId) || wallId == "main" ? Settings.OnWall : ExtraWalls.FirstOrDefault(w => w.Id == wallId)?.OnWall;
    public Layout? OnWallLayoutOf(string? wallId) { var id = OnWallOf(wallId); return Layouts.FirstOrDefault(l => l.Id == id) ?? Layouts.FirstOrDefault(l => SameWall(l.WallId, wallId)); }
    /// <summary>1.4 routing: a layout's windows in reading order (top to bottom, then left to right); window 1 is the first.</summary>
    public static List<Win> Reading(Layout l) => l.Wins.OrderBy(w => Math.Round(w.Y / 10)).ThenBy(w => w.X).ThenBy(w => w.Z).ToList();
    public static bool SameWall(string? a, string? b) => (string.IsNullOrEmpty(a) ? "main" : a) == (string.IsNullOrEmpty(b) ? "main" : b);
    public bool IsOnAnyWall(string layoutId) => Settings.OnWall == layoutId || ExtraWalls.Any(w => w.OnWall == layoutId);
    public Settings Settings { get; private set; } = new();
    public List<Source> Sources { get; private set; } = new();
    public List<Layout> Layouts { get; private set; } = new();
    public List<Schedule> Schedules { get; private set; } = new();
    public List<Screen> Screens { get; private set; } = new();
    public List<User> Users { get; private set; } = new();
    public List<AccessGroup> Groups { get; private set; } = new();
    public List<AlarmRule> AlarmRules { get; private set; } = new();
    public List<Panel> Panels { get; private set; } = new();
    public List<LocalBooking> Bookings { get; private set; } = new();
    public List<Device> Devices { get; private set; } = new();
    public List<EnrolCode> EnrolCodes { get; private set; } = new();
    public List<UsageDay> Usage { get; private set; } = new();
    public List<Recording> Recordings { get; private set; } = new();
    public List<Rollout> Rollouts { get; private set; } = new();
    public List<DisplayNode> Nodes { get; private set; } = new();
    public List<Space> Spaces { get; private set; } = new();
    // 12 Dec 2026: Hipersign Sign Pro.
    public List<DsPlayer> DsPlayers { get; private set; } = new();
    public List<DsPlaylist> DsPlaylists { get; private set; } = new();
    public List<DsLayout> DsLayouts { get; private set; } = new();
    public List<DsKiosk> DsKiosks { get; private set; } = new();
    public List<DsEvent> DsEvents { get; private set; } = new();
    public List<DsAlert> DsAlerts { get; private set; } = new();
    public List<LedProc> LedProcs { get; private set; } = new();
    public List<DsChange> DsChanges { get; private set; } = new();

    /// <summary>Raised after any change, with a word for what changed (wall, sources, layouts, ...).</summary>
    public event Action<string>? Changed;

    public Store(string dataDir)
    {
        DataDir = dataDir;
        MediaDir = Path.Combine(dataDir, "media");
        Directory.CreateDirectory(MediaDir);
        _cs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataDir, "wallpro.db") }.ToString();
        using var c = Open();
        Exec(c, "PRAGMA journal_mode=WAL;");
        Exec(c, "CREATE TABLE IF NOT EXISTS docs(kind TEXT NOT NULL, id TEXT NOT NULL, json TEXT NOT NULL, PRIMARY KEY(kind,id));");
        Exec(c, "CREATE TABLE IF NOT EXISTS logs(id INTEGER PRIMARY KEY AUTOINCREMENT, t TEXT, user TEXT, cat TEXT, ev TEXT, res TEXT);");
        Load(c);
        if (Users.Count == 0) Seed();
        if (string.IsNullOrEmpty(Settings.ApiKey)) { Settings.ApiKey = NewKey(); Put("settings", "main", Settings); }
        EnsureRoom();
    }

    /// <summary>Meeting room pieces added in 0.3: built-in sources for the welcome screen and four wireless shares,
    /// the "Meeting room" layout, and the room code and token. Runs at every start, so upgrades get them too.</summary>
    void EnsureRoom()
    {
        // 1.0: LED cabinet test pattern (added to existing installs too).
        if (!Sources.Any(x => x.Id == "p-cab"))
            SaveSourceRaw(new Source { Id = "p-cab", Name = "LED cabinets", Type = SourceTypes.Pattern, Addr = "cabinets", Fmt = "Generated by the engine" });
        if (!Sources.Any(x => x.Id == "r-welcome"))
            SaveSourceRaw(new Source { Id = "r-welcome", Name = "Welcome screen", Type = SourceTypes.Welcome, Addr = "welcome", Fmt = "Room name, clock and sharing code" });
        for (int i = 1; i <= 4; i++)
            if (!Sources.Any(x => x.Id == $"r-share{i}"))
                SaveSourceRaw(new Source { Id = $"r-share{i}", Name = $"Wireless share {i}", Type = SourceTypes.Share, Addr = i.ToString(), Fmt = "Laptop screen shared from a browser" });
        if (!Sources.Any(x => x.Id == "r-airplay"))
            SaveSourceRaw(new Source { Id = "r-airplay", Name = "AirPlay", Type = SourceTypes.AirPlay, Addr = AirPlayVideoPort.ToString(), Fmt = "iPhone, iPad or Mac screen mirroring" });
        if (!Sources.Any(x => x.Id == "r-miracast"))
            SaveSourceRaw(new Source { Id = "r-miracast", Name = "Miracast", Type = SourceTypes.Miracast, Addr = "Wireless Display", Fmt = "Android phone or Windows laptop (Wireless Display app)" });
        if (!Layouts.Any(l => l.Id == "L-room"))
        {
            var l = new Layout { Id = "L-room", Name = "Meeting room", Desc = "Changes by itself as presenters share", Wins = { new Win { Id = NewId("w"), Src = "r-welcome", X = 0, Y = 0, W = Wall.Width, H = Wall.Height, Z = 1, Cap = false } } };
            Layouts.Add(l); Put("layout", l.Id, l);
        }
        var changed = false;
        if (string.IsNullOrEmpty(Settings.RoomCode)) { Settings.RoomCode = NewCode(); changed = true; }
        if (string.IsNullOrEmpty(Settings.RoomToken)) { Settings.RoomToken = NewKey(); changed = true; }
        if (changed) Put("settings", "main", Settings);
    }
    /// <summary>Local UDP port on which the AirPlay helper hands the engine its video.</summary>
    public const int AirPlayVideoPort = 5300;
    public static string NewCode() => RandomNumberGenerator.GetInt32(1000, 10000).ToString();

    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }
    static void Exec(SqliteConnection c, string sql) { using var cmd = c.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery(); }

    void Load(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT kind,id,json FROM docs";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var kind = r.GetString(0); var json = r.GetString(2);
            switch (kind)
            {
                case "wall":
                    var wl = JsonSerializer.Deserialize<Wall>(json, Json.Opts)!;
                    if (r.GetString(1) == "main") { wl.Id = "main"; Wall = wl; } else { wl.Id = r.GetString(1); ExtraWalls.Add(wl); }
                    break;
                case "settings": Settings = JsonSerializer.Deserialize<Settings>(json, Json.Opts)!; break;
                case "source": Sources.Add(JsonSerializer.Deserialize<Source>(json, Json.Opts)!); break;
                case "layout": Layouts.Add(JsonSerializer.Deserialize<Layout>(json, Json.Opts)!); break;
                case "schedule": Schedules.Add(JsonSerializer.Deserialize<Schedule>(json, Json.Opts)!); break;
                case "screen": Screens.Add(JsonSerializer.Deserialize<Screen>(json, Json.Opts)!); break;
                case "user": Users.Add(JsonSerializer.Deserialize<User>(json, Json.Opts)!); break;
                case "group": Groups.Add(JsonSerializer.Deserialize<AccessGroup>(json, Json.Opts)!); break;
                case "alarm": AlarmRules.Add(JsonSerializer.Deserialize<AlarmRule>(json, Json.Opts)!); break;
                case "panel": Panels.Add(JsonSerializer.Deserialize<Panel>(json, Json.Opts)!); break;
                case "booking": Bookings.Add(JsonSerializer.Deserialize<LocalBooking>(json, Json.Opts)!); break;
                case "device": Devices.Add(JsonSerializer.Deserialize<Device>(json, Json.Opts)!); break;
                case "enrol": EnrolCodes.Add(JsonSerializer.Deserialize<EnrolCode>(json, Json.Opts)!); break;
                case "usage": Usage.Add(JsonSerializer.Deserialize<UsageDay>(json, Json.Opts)!); break;
                case "recording": Recordings.Add(JsonSerializer.Deserialize<Recording>(json, Json.Opts)!); break;
                case "rollout": Rollouts.Add(JsonSerializer.Deserialize<Rollout>(json, Json.Opts)!); break;
                case "node": Nodes.Add(JsonSerializer.Deserialize<DisplayNode>(json, Json.Opts)!); break;
                case "space": Spaces.Add(JsonSerializer.Deserialize<Space>(json, Json.Opts)!); break;
                case "dsplayer": DsPlayers.Add(JsonSerializer.Deserialize<DsPlayer>(json, Json.Opts)!); break;
                case "dsplaylist": DsPlaylists.Add(JsonSerializer.Deserialize<DsPlaylist>(json, Json.Opts)!); break;
                case "dslayout": DsLayouts.Add(JsonSerializer.Deserialize<DsLayout>(json, Json.Opts)!); break;
                case "dskiosk": DsKiosks.Add(JsonSerializer.Deserialize<DsKiosk>(json, Json.Opts)!); break;
                case "dsevent": DsEvents.Add(JsonSerializer.Deserialize<DsEvent>(json, Json.Opts)!); break;
                case "dsalert": DsAlerts.Add(JsonSerializer.Deserialize<DsAlert>(json, Json.Opts)!); break;
                case "ledproc": LedProcs.Add(JsonSerializer.Deserialize<LedProc>(json, Json.Opts)!); break;
                case "dschange": DsChanges.Add(JsonSerializer.Deserialize<DsChange>(json, Json.Opts)!); break;
            }
        }
        Sources.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal));
    }

    void Put(string kind, string id, object doc)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO docs(kind,id,json) VALUES($k,$i,$j) ON CONFLICT(kind,id) DO UPDATE SET json=$j";
        cmd.Parameters.AddWithValue("$k", kind); cmd.Parameters.AddWithValue("$i", id);
        cmd.Parameters.AddWithValue("$j", JsonSerializer.Serialize(doc, doc.GetType(), Json.Opts));
        cmd.ExecuteNonQuery();
    }

    void Del(string kind, string id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM docs WHERE kind=$k AND id=$i";
        cmd.Parameters.AddWithValue("$k", kind); cmd.Parameters.AddWithValue("$i", id);
        cmd.ExecuteNonQuery();
    }

    public static string NewId(string prefix) => prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    // ---------- writes (all go through here so the engine and consoles hear about them) ----------
    public void Done(string what) => Changed?.Invoke(what);
    /// <summary>Tells listeners (consoles, the engine link) that something changed without saving anything.</summary>
    public void Touch(string what) => Done(what);

    public void SaveWall(Wall w)
    {
        lock (_lock)
        {
            if (string.IsNullOrEmpty(w.Id) || w.Id == "main") { w.Id = "main"; Wall = w; Put("wall", "main", w); }
            else { Upsert(ExtraWalls, w, x => x.Id); Put("wall", w.Id, w); }
        }
        Done("wall");
    }
    public void DeleteWall(string id)
    {
        if (id == "main") return;
        lock (_lock)
        {
            ExtraWalls.RemoveAll(w => w.Id == id); Del("wall", id);
            foreach (var l in Layouts.Where(l => l.WallId == id).ToList()) { Layouts.Remove(l); Del("layout", l.Id); foreach (var s in Schedules.Where(s => s.Lay == l.Id).ToList()) { Schedules.Remove(s); Del("schedule", s.Id); } }
        }
        Done("wall"); Done("layouts");
    }
    /// <summary>A manual recall ends a running layout tour, so the operator's choice stays on the wall.</summary>
    public void StopTour(Actor who)
    {
        if (!Settings.TourOn) return;
        Settings.TourOn = false; SaveSettings(Settings);
        Log(who, "Layout", "Layout tour stopped");
    }
    public void SaveSettings(Settings s) { lock (_lock) { Settings = s; Put("settings", "main", s); } Done("settings"); }
    /// <summary>Puts a layout on its own wall (the main wall's choice lives in the settings, the others' on the wall).</summary>
    public void SetOnWall(string layoutId)
    {
        lock (_lock)
        {
            var l = Layouts.FirstOrDefault(x => x.Id == layoutId);
            var extra = l == null || string.IsNullOrEmpty(l.WallId) || l.WallId == "main" ? null : ExtraWalls.FirstOrDefault(w => w.Id == l.WallId);
            if (extra != null) { extra.OnWall = layoutId; Put("wall", extra.Id, extra); }
            else { Settings.OnWall = layoutId; Put("settings", "main", Settings); }
        }
        Done("onwall");
    }

    public void SaveSource(Source s) { lock (_lock) { Upsert(Sources, s, x => x.Id); Put("source", s.Id, s); } Done("sources"); }
    /// <summary>1 Jan 2027: the sources in the order chosen on the Sources page (new ones at the end).</summary>
    public List<Source> OrderedSources()
    {
        lock (_lock)
        {
            if (Settings.SourceOrder.Count == 0) return Sources.ToList();
            var at = new Dictionary<string, int>(); foreach (var id in Settings.SourceOrder) at.TryAdd(id, at.Count);
            return Sources.OrderBy(s => at.TryGetValue(s.Id, out var i) ? i : int.MaxValue).ToList();   // (stable)
        }
    }
    /// <summary>Puts these sources in this order, in the places they have now between the others: a part of the list (one
    /// folder, a search, what this user may see) can be arranged without moving the rest. Null = the original order.</summary>
    public List<string> ArrangeSources(List<string>? ids)
    {
        List<string> all;
        lock (_lock)
        {
            if (ids == null) Settings.SourceOrder = new();
            else
            {
                all = OrderedSources().Select(s => s.Id).ToList(); var known = all.ToHashSet();
                ids = ids.Where(known.Contains).Distinct().ToList(); var moving = ids.ToHashSet(); var n = 0;
                Settings.SourceOrder = all.Select(id => moving.Contains(id) ? ids[n++] : id).ToList();
            }
            Put("settings", "main", Settings); all = OrderedSources().Select(s => s.Id).ToList();
        }
        Done("sourceorder"); return all;   // (only the lists on screen: the engine is not told, nothing on a wall changes)
    }
    public void DeleteSource(string id)
    {
        lock (_lock)
        {
            Sources.RemoveAll(s => s.Id == id); Del("source", id);
            foreach (var l in Layouts.Where(l => l.Wins.Any(w => w.Src == id)).ToList())
            { l.Wins.RemoveAll(w => w.Src == id); Put("layout", l.Id, l); }
        }
        Done("sources");
    }
    /// <summary>
    /// 22 Dec 2026 (V-Server): one capture channel, one source. A race in the capture detection gave four sources for
    /// one Magewell channel; each of them opened the channel. Duplicates (HDMI inputs with the same device) are merged:
    /// the one on a wall is kept (the oldest if several or none are), layout windows and room settings that point at
    /// the others are moved to it, and the others are removed. Returns what was merged, for the event log.
    /// </summary>
    public List<(string kept, List<string> removed)> MergeDuplicateCaptureInputs()
    {
        var done = new List<(string, List<string>)>();
        lock (_lock)
        {
            foreach (var g in Sources.Where(x => x.Type == SourceTypes.Hdmi && !string.IsNullOrWhiteSpace(x.Addr))
                                     .GroupBy(x => x.Addr!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList())
            {
                var onWall = g.Where(x => Layouts.Any(l => l.Wins.Any(w => w.Src == x.Id))).ToList();
                var keep = (onWall.Count > 0 ? onWall : g.ToList()).OrderBy(x => x.Id, StringComparer.Ordinal).First();
                var gone = g.Where(x => x.Id != keep.Id).ToList();
                foreach (var d in gone)
                {
                    foreach (var l in Layouts.Where(l => l.Wins.Any(w => w.Src == d.Id)).ToList())
                    { foreach (var w in l.Wins.Where(w => w.Src == d.Id)) w.Src = keep.Id; Put("layout", l.Id, l); }
                    foreach (var cy in Sources.Where(x => x.Type == SourceTypes.Cycle && x.Items.Contains(d.Id)).ToList())
                    { cy.Items = cy.Items.Select(i => i == d.Id ? keep.Id : i).Distinct().ToList(); Put("source", cy.Id, cy); }
                    if (Settings.RoomHdmi == d.Id) Settings.RoomHdmi = keep.Id;
                    if (Settings.RoomCamera == d.Id) Settings.RoomCamera = keep.Id;
                    Sources.RemoveAll(x => x.Id == d.Id); Del("source", d.Id);
                }
                Put("settings", "main", Settings);
                done.Add((keep.Name, gone.Select(x => x.Name).ToList()));
            }
        }
        if (done.Count > 0) { Done("sources"); Done("layouts"); }
        return done;
    }
    /// <summary>1.2 signal health from the engine: seconds the picture has not changed, and seconds it has been black.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int still, int black)> Picture = new();
    /// <summary>1.2 sound meters: the newest peak (dB) of each source with sound.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Peaks = new();
    /// <summary>1.2: display outputs seen before that the engine no longer reports.</summary>
    public List<string> MissingOutputs { get; set; } = new();
    /// <summary>1.3: a recordings-drive problem for the alerts (null = fine).</summary>
    public string? RecordProblem { get; set; }
    /// <summary>Engine state updates are frequent; they skip the database.</summary>
    public void SetSourceState(string id, string state, string? fmt)
    {
        var s = Sources.FirstOrDefault(x => x.Id == id);
        if (s == null || (s.State == state && (fmt == null || s.Fmt == fmt))) return;
        s.State = state; if (fmt != null) s.Fmt = fmt;
        Done("sourcestate");
    }

    public void SaveLayout(Layout l) { lock (_lock) { Upsert(Layouts, l, x => x.Id); Put("layout", l.Id, l); } Done("layouts"); }
    public void DeleteLayout(string id)
    {
        lock (_lock)
        {
            Layouts.RemoveAll(l => l.Id == id); Del("layout", id);
            foreach (var s in Schedules.Where(s => s.Lay == id).ToList()) { Schedules.Remove(s); Del("schedule", s.Id); }
        }
        Done("layouts");
    }

    public void SaveSchedule(Schedule s) { lock (_lock) { Upsert(Schedules, s, x => x.Id); Put("schedule", s.Id, s); } Done("schedules"); }
    public void SaveScreen(Screen x) { lock (_lock) { Upsert(Screens, x, y => y.Id); Put("screen", x.Id, x); } Done("screens"); }
    public void DeleteScreen(string id) { lock (_lock) { Screens.RemoveAll(x => x.Id == id); Del("screen", id); } Done("screens"); }
    public void DeleteSchedule(string id) { lock (_lock) { Schedules.RemoveAll(s => s.Id == id); Del("schedule", id); } Done("schedules"); }

    public void SaveUser(User u) { lock (_lock) { Upsert(Users, u, x => x.Id); Put("user", u.Id, u); } Done("users"); }
    public void DeleteUser(string id) { lock (_lock) { Users.RemoveAll(x => x.Id == id); Del("user", id); } Done("users"); }
    public void SaveGroup(AccessGroup g) { lock (_lock) { Upsert(Groups, g, x => x.Id); Put("group", g.Id, g); } Done("users"); }
    public void SaveRecording(Recording r) { lock (_lock) { Upsert(Recordings, r, x => x.Id); Put("recording", r.Id, r); } Done("recordings"); }
    public void DeleteRecording(string id) { lock (_lock) { Recordings.RemoveAll(x => x.Id == id); Del("recording", id); } Done("recordings"); }
    /// <summary>1.3: where recordings go (created on first use).</summary>
    public string RecordDir => string.IsNullOrWhiteSpace(Settings.RecordDir) ? Path.Combine(DataDir, "recordings") : Settings.RecordDir!;
    public void SaveAlarm(AlarmRule r) { lock (_lock) { Upsert(AlarmRules, r, x => x.Id); Put("alarm", r.Id, r); } Done("alarms"); }
    public void SaveDevice(Device d) { lock (_lock) { Upsert(Devices, d, x => x.Id); Put("device", d.Id, d); } Done("fleet"); }
    public void DeleteDevice(string id) { lock (_lock) { Devices.RemoveAll(x => x.Id == id); Del("device", id); foreach (var u in Usage.Where(u => u.Device == id).ToList()) { Usage.Remove(u); Del("usage", u.Id); } } Done("fleet"); }
    public void SaveEnrolCode(EnrolCode c) { lock (_lock) { EnrolCodes.RemoveAll(x => x.Expires < DateTime.UtcNow); Upsert(EnrolCodes, c, x => x.Id); Put("enrol", c.Id, c); } }
    public void DeleteEnrolCode(string id) { lock (_lock) { EnrolCodes.RemoveAll(x => x.Id == id); Del("enrol", id); } }
    public void SaveNode(DisplayNode n, bool quiet = false) { lock (_lock) { Upsert(Nodes, n, x => x.Id); Put("node", n.Id, n); } if (!quiet) Done("nodes"); }
    public void DeleteNode(string id) { lock (_lock) { Nodes.RemoveAll(x => x.Id == id); Del("node", id); } Done("nodes"); }
    public void SaveRollout(Rollout r) { lock (_lock) { Upsert(Rollouts, r, x => x.Id); Put("rollout", r.Id, r); } Done("fleet"); }
    public void DeleteRollout(string id) { lock (_lock) { Rollouts.RemoveAll(x => x.Id == id); Del("rollout", id); } Done("fleet"); }
    public void SaveUsage(UsageDay u) { lock (_lock) { Upsert(Usage, u, x => x.Id); Put("usage", u.Id, u); } }
    public void SavePanel(Panel p) { lock (_lock) { Upsert(Panels, p, x => x.Id); Put("panel", p.Id, p); } Done("panels"); }
    public void SaveBooking(LocalBooking b) { lock (_lock) { Upsert(Bookings, b, x => x.Id); Put("booking", b.Id, b); } Done(b.Space == "" ? "room" : "spaces"); }
    public void DeleteBooking(string id) { string sp; lock (_lock) { sp = Bookings.FirstOrDefault(x => x.Id == id)?.Space ?? ""; Bookings.RemoveAll(x => x.Id == id); Del("booking", id); } Done(sp == "" ? "room" : "spaces"); }
    public void SaveSpace(Space s) { lock (_lock) { Upsert(Spaces, s, x => x.Id); Put("space", s.Id, s); } Done("spaces"); }
    public void DeleteSpace(string id) { lock (_lock) { Spaces.RemoveAll(x => x.Id == id); Del("space", id); foreach (var b in Bookings.Where(b => b.Space == id).ToList()) { Bookings.Remove(b); Del("booking", b.Id); } } Done("spaces"); }
    // 12 Dec 2026: Sign Pro. "signage" is what consoles and players hear about.
    public void SaveDs(DsPlayer x) { lock (_lock) { Upsert(DsPlayers, x, y => y.Id); Put("dsplayer", x.Id, x); } Done("signage"); }
    public void SaveDs(DsPlaylist x) { lock (_lock) { Upsert(DsPlaylists, x, y => y.Id); Put("dsplaylist", x.Id, x); } Done("signage"); }
    public void SaveDs(DsLayout x) { lock (_lock) { Upsert(DsLayouts, x, y => y.Id); Put("dslayout", x.Id, x); } Done("signage"); }
    public void SaveDs(DsKiosk x) { lock (_lock) { Upsert(DsKiosks, x, y => y.Id); Put("dskiosk", x.Id, x); } Done("signage"); }
    public void SaveDs(DsEvent x) { lock (_lock) { Upsert(DsEvents, x, y => y.Id); Put("dsevent", x.Id, x); } Done("signage"); }
    public void SaveDs(DsAlert x) { lock (_lock) { Upsert(DsAlerts, x, y => y.Id); Put("dsalert", x.Id, x); } Done("signage"); }
    /// <summary>Saves a player's last-seen details without telling every console (players report every 30 s).</summary>
    public void SaveDsQuiet(DsPlayer x) { lock (_lock) { Put("dsplayer", x.Id, x); } }
    public void DeleteDs(string kind, string id)
    {
        lock (_lock)
        {
            switch (kind)
            {
                case "dsplayer": DsPlayers.RemoveAll(x => x.Id == id); break;
                case "dsplaylist": DsPlaylists.RemoveAll(x => x.Id == id); break;
                case "dslayout": DsLayouts.RemoveAll(x => x.Id == id); break;
                case "dskiosk": DsKiosks.RemoveAll(x => x.Id == id); break;
                case "dsevent": DsEvents.RemoveAll(x => x.Id == id); break;
                case "dsalert": DsAlerts.RemoveAll(x => x.Id == id); break;
                default: return;
            }
            Del(kind, id);
        }
        Done("signage");
    }
    // 12 Dec 2026: LED processors (NovaStar) that Wall Pro controls.
    public void SaveLed(LedProc x) { lock (_lock) { Upsert(LedProcs, x, y => y.Id); Put("ledproc", x.Id, x); } Done("led"); }
    public void SaveChange(DsChange x)
    {
        lock (_lock)
        {
            Upsert(DsChanges, x, y => y.Id); Put("dschange", x.Id, x);
            // Keep every pending change and the last 200 decided ones.
            foreach (var old in DsChanges.Where(c => c.Status != "pending").OrderByDescending(c => c.Decided ?? c.At).Skip(200).ToList()) { DsChanges.Remove(old); Del("dschange", old.Id); }
        }
        Done("signage");
    }
    public void DeleteLed(string id) { lock (_lock) { LedProcs.RemoveAll(x => x.Id == id); Del("ledproc", id); } Done("led"); }
    public void DeletePanel(string id) { lock (_lock) { Panels.RemoveAll(x => x.Id == id); Del("panel", id); } Done("panels"); }
    public void DeleteAlarm(string id) { lock (_lock) { AlarmRules.RemoveAll(x => x.Id == id); Del("alarm", id); } Done("alarms"); }
    public void DeleteGroup(string id) { lock (_lock) { Groups.RemoveAll(x => x.Id == id); Del("group", id); } Done("users"); }

    static void Upsert<T>(List<T> list, T item, Func<T, string> key)
    {
        var i = list.FindIndex(x => key(x) == key(item));
        if (i >= 0) list[i] = item; else list.Add(item);
    }

    public Layout? OnWallLayout => Layouts.FirstOrDefault(l => l.Id == Settings.OnWall) ?? Layouts.FirstOrDefault(l => SameWall(l.WallId, "main"));

    // ---------- event log ----------
    /// <summary>22 Dec 2026: every event-log entry, for the support log.</summary>
    public event Action<(string user, string cat, string ev, string res)>? Logged;
    public void Log(Actor who, string cat, string ev, string res = "OK")
    {
        try { Logged?.Invoke((who.Name, cat, ev, res)); } catch { }
        using (var c = Open())
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO logs(t,user,cat,ev,res) VALUES($t,$u,$c,$e,$r)";
            cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("$u", who.Name); cmd.Parameters.AddWithValue("$c", cat);
            cmd.Parameters.AddWithValue("$e", ev); cmd.Parameters.AddWithValue("$r", res);
            cmd.ExecuteNonQuery();
        }
        Done("logs");
    }

    public List<LogEntry> Logs(string? q, string? cat, int limit = 300)
    {
        var list = new List<LogEntry>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) { where.Add("(ev LIKE $q OR user LIKE $q)"); cmd.Parameters.AddWithValue("$q", "%" + q + "%"); }
        if (!string.IsNullOrWhiteSpace(cat) && cat != "All") { where.Add("cat=$c"); cmd.Parameters.AddWithValue("$c", cat); }
        cmd.CommandText = "SELECT id,t,user,cat,ev,res FROM logs" + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "") + " ORDER BY id DESC LIMIT $l";
        cmd.Parameters.AddWithValue("$l", Math.Clamp(limit, 1, 5000));
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new LogEntry { Id = r.GetInt64(0), T = r.GetString(1), User = r.GetString(2), Cat = r.GetString(3), Ev = r.GetString(4), Res = r.GetString(5) });
        return list;
    }

    // ---------- backup ----------
    // QA: users are in the backup too (password hashes only), so a replacement controller can take over completely.
    public object Export() => new { version = 2, wall = Wall, walls = ExtraWalls, settings = Settings, sources = Sources, layouts = Layouts, schedules = Schedules, screens = Screens, groups = Groups, alarms = AlarmRules, users = Users };

    public void Import(JsonElement doc)
    {
        lock (_lock)
        {
            if (doc.TryGetProperty("wall", out var w)) { Wall = w.Deserialize<Wall>(Json.Opts)!; Wall.Id = "main"; Put("wall", "main", Wall); }
            if (doc.TryGetProperty("walls", out var ws))
            { foreach (var x in ExtraWalls) Del("wall", x.Id); ExtraWalls = ws.Deserialize<List<Wall>>(Json.Opts)!; foreach (var x in ExtraWalls) Put("wall", x.Id, x); }
            if (doc.TryGetProperty("sources", out var s))
            { foreach (var x in Sources) Del("source", x.Id); Sources = s.Deserialize<List<Source>>(Json.Opts)!; foreach (var x in Sources) Put("source", x.Id, x); }
            if (doc.TryGetProperty("layouts", out var l))
            { foreach (var x in Layouts) Del("layout", x.Id); Layouts = l.Deserialize<List<Layout>>(Json.Opts)!; foreach (var x in Layouts) Put("layout", x.Id, x); }
            if (doc.TryGetProperty("schedules", out var sc))
            { foreach (var x in Schedules) Del("schedule", x.Id); Schedules = sc.Deserialize<List<Schedule>>(Json.Opts)!; foreach (var x in Schedules) Put("schedule", x.Id, x); }
            if (doc.TryGetProperty("screens", out var scr))
            { foreach (var x in Screens) Del("screen", x.Id); Screens = scr.Deserialize<List<Screen>>(Json.Opts)!; foreach (var x in Screens) Put("screen", x.Id, x); }
            if (doc.TryGetProperty("alarms", out var al))
            { foreach (var x in AlarmRules) Del("alarm", x.Id); AlarmRules = al.Deserialize<List<AlarmRule>>(Json.Opts)!; foreach (var x in AlarmRules) Put("alarm", x.Id, x); }
            if (doc.TryGetProperty("users", out var us) && us.ValueKind == JsonValueKind.Array)
            {
                // Merge by id: people in the backup come back as they were; anyone added here since stays.
                foreach (var u in us.Deserialize<List<User>>(Json.Opts)!)
                {
                    if (string.IsNullOrEmpty(u.Id) || string.IsNullOrEmpty(u.Username)) continue;
                    // Two-step secrets are sealed to the PC they were made on: on another PC that person sets it up again.
                    if (u.TotpOn && Secrets.Unprotect(u.Totp) == null) { u.TotpOn = false; u.Totp = null; }
                    foreach (var gone in Users.Where(x => x.Id == u.Id || string.Equals(x.Username, u.Username, StringComparison.OrdinalIgnoreCase)).ToList()) { Users.Remove(gone); Del("user", gone.Id); }
                    Users.Add(u); Put("user", u.Id, u);
                }
            }
            if (doc.TryGetProperty("groups", out var gr))
            { foreach (var x in Groups) Del("group", x.Id); Groups = gr.Deserialize<List<AccessGroup>>(Json.Opts)!; foreach (var x in Groups) Put("group", x.Id, x); }
            if (doc.TryGetProperty("settings", out var st))
            {
                // The licence and the trial belong to this PC, not to the backup.
                var keepKey = Settings.ApiKey; var lic = Settings.LicenceKey; var trial = Settings.TrialStart;
                // QA: so is this PC's place in central management, its own HTTPS certificate, its display outputs and the
                // room token its engine pages use: a backup restored on another controller must not clone them.
                var old = Settings;
                Settings = st.Deserialize<Settings>(Json.Opts)!;
                if (string.IsNullOrEmpty(Settings.ApiKey)) Settings.ApiKey = keepKey;
                Settings.LicenceKey = lic; Settings.TrialStart = trial;
                Settings.CentralUrl = old.CentralUrl; Settings.CentralToken = old.CentralToken; Settings.CentralPin = old.CentralPin;
                Settings.CentralDevice = old.CentralDevice; Settings.CentralName = old.CentralName; Settings.CentralSite = old.CentralSite;
                Settings.CertPassword = old.CertPassword; Settings.KnownOutputs = old.KnownOutputs; Settings.RoomToken = old.RoomToken;
                Settings.MaintUntil = old.MaintUntil; Settings.MaintBy = old.MaintBy;
                Settings.Pair = old.Pair;   // 28 Dec 2026: this controller's own place in a redundant pair
                Put("settings", "main", Settings);
            }
        }
        Done("all");
    }

    // ---------- first run ----------
    void Seed()
    {
        Wall = new Wall(); Put("wall", "main", Wall);
        var pats = new[] { ("p-bars", "Colour bars", "bars"), ("p-grid", "Alignment grid", "grid"), ("p-motion", "Motion test", "motion"), ("p-id", "Display numbers", "ident") };
        foreach (var (id, name, addr) in pats)
            SaveSourceRaw(new Source { Id = id, Name = name, Type = SourceTypes.Pattern, Addr = addr, Fmt = "Generated by the engine" });
        int z = 0;
        Win W(string src, double x, double y, double w, double h) => new() { Id = NewId("w"), Src = src, X = x, Y = y, W = w, H = h, Z = ++z };
        var test = new Layout
        {
            Id = "L-test", Name = "Test pattern", Desc = "One pattern per display, to check wiring and alignment",
            Wins = { W("p-bars", 0, 0, 1920, 1080), W("p-grid", 1920, 0, 1920, 1080), W("p-motion", 0, 1080, 1920, 1080), W("p-id", 1920, 1080, 1920, 1080) }
        };
        z = 0;
        var full = new Layout { Id = "L-ident", Name = "Display numbers", Desc = "Full-wall identification", Wins = { W("p-id", 0, 0, 3840, 2160) } };
        Layouts.Add(test); Put("layout", test.Id, test);
        Layouts.Add(full); Put("layout", full.Id, full);
        Settings = new Settings { OnWall = test.Id, ApiKey = NewKey() }; Put("settings", "main", Settings);
        var admin = new User { Id = "u-admin", Name = "Administrator", Username = "admin", Role = Roles.Admin, Group = "All access", Hash = Auth.Hash("admin"), MustChange = true };
        Users.Add(admin); Put("user", admin.Id, admin);
        Log(Actor.System, "System", "First start: created test layouts and the admin account");
    }
    void SaveSourceRaw(Source s) { Sources.Add(s); Put("source", s.Id, s); }
}
