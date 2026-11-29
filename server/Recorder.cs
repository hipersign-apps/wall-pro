using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.3 recording. The engine draws what is recorded (a wall, a region of a wall, or one source) off-screen at the
/// recording's frame rate and encodes it to H.264 MP4 on the graphics card where it can. Files are written in pieces
/// (RecordPieceMin minutes) so a power cut loses at most the piece being written.
///
/// The server keeps the list. Every engine status says which recordings are running there; a recording the server
/// thinks is running but the engine does not have (the engine restarted) is started again as a new part, and one the
/// engine runs but the server no longer wants is stopped.
/// </summary>
public class Recorder
{
    readonly Store _store;
    readonly EngineLink _link;
    readonly ConcurrentDictionary<string, TaskCompletionSource<JsonNode>> _starting = new();
    /// <summary>Running part per recording: frames so far and seconds, from the engine.</summary>
    readonly ConcurrentDictionary<string, (long frames, int secs, long skipped)> _live = new();
    DateTime _connectedSince = DateTime.MaxValue;
    /// <summary>When the engine's list first lacked a recording the server wants (a status written just before a start
    /// does not have it yet, so it must be missing for a while before it counts as lost).</summary>
    readonly ConcurrentDictionary<string, DateTime> _missingSince = new();

    public const long MinFreeBytes = 2L * 1024 * 1024 * 1024;

    public Recorder(Store store, EngineLink link)
    {
        _store = store; _link = link;
        _link.RecordingMessage += OnMessage;
        _link.RecordingStatus += OnStatus;
        _link.HelloReceived += () => _connectedSince = DateTime.UtcNow;
        _link.StatusChanged += () => { if (!_link.Connected) { _connectedSince = DateTime.MaxValue; _live.Clear(); } };
    }

    public record StartRequest(string? Kind, string? Source, string? Wall, double? X, double? Y, double? W, double? H, string? Name, int? Fps, string? Quality);

    /// <summary>Starts a recording. Returns it, or an error for the person who asked.</summary>
    public async Task<(Recording? rec, string? error)> Start(Actor who, StartRequest q, string trigger = "manual")
    {
        if (!_link.Connected) return (null, "The wall engine is not running.");
        var kind = (q.Kind ?? "wall").ToLowerInvariant();
        if (kind is not ("wall" or "region" or "source")) return (null, "Record a wall, a region of a wall or a source.");
        var st = _store.Settings;
        var r = new Recording
        {
            Id = Store.NewId("r"), Kind = kind, Started = DateTime.UtcNow, By = who.Name, Trigger = trigger,
            Fps = Math.Clamp(q.Fps ?? st.RecordFps, 1, 60),
        };
        Source? src = null;
        if (kind == "source")
        {
            src = _store.Sources.FirstOrDefault(s => s.Id == q.Source || string.Equals(s.Name, q.Source, StringComparison.OrdinalIgnoreCase));
            if (src == null) return (null, "There is no such source.");
            if (!who.CanSource(src.Id)) return (null, "You do not have access to this source.");
            r.Src = src.Id;
            (r.Width, r.Height) = (1920, 1080);
            r.Name = string.IsNullOrWhiteSpace(q.Name) ? src.Name : q.Name.Trim();
        }
        else
        {
            var wall = WallOf(q.Wall);
            if (wall == null) return (null, "There is no such wall.");
            if (!who.CanWall(wall.Id)) return (null, "You do not have access to this wall.");
            r.Wall = wall.Id;
            if (kind == "region")
            {
                r.W = Math.Clamp(q.W ?? 0.5, 0.02, 1); r.H = Math.Clamp(q.H ?? 0.5, 0.02, 1);
                r.X = Math.Clamp(q.X ?? 0, 0, 1 - r.W); r.Y = Math.Clamp(q.Y ?? 0, 0, 1 - r.H);
            }
            // Picture size: the wall's (or region's) own pixels, scaled down to fit 3840×2160 for a wall and 1920×1080
            // for a region; never larger than the original.
            double pw = wall.Cols * wall.Dw * r.W, ph = wall.Rows * wall.Dh * r.H;
            double box = kind == "wall" ? 3840 : 1920, boxH = kind == "wall" ? 2160 : 1080;
            var s = Math.Min(1, Math.Min(box / pw, boxH / ph));
            r.Width = Even(Math.Max(160, pw * s)); r.Height = Even(Math.Max(90, ph * s));
            r.Name = string.IsNullOrWhiteSpace(q.Name) ? (kind == "wall" ? wall.Name : wall.Name + " (part)") : q.Name.Trim();
        }
        r.Kbps = Kbps(r.Width, r.Height, r.Fps, q.Quality ?? st.RecordQuality);

        var dir = r.Dir = _store.RecordDir;
        try { Directory.CreateDirectory(dir); }
        catch (Exception e) { return (null, $"The recordings folder {dir} cannot be used: {e.Message}"); }
        var free = FreeBytes(dir);
        if (free >= 0 && free < MinFreeBytes) return (null, $"Less than 2 GB free on the drive of {dir}. Delete old recordings or choose another folder.");

        var reply = await SendStart(r);
        if (reply == null) return (null, "The wall engine did not answer.");
        if ((bool?)reply["ok"] != true)
        {
            foreach (var f in Files(r)) { try { f.Delete(); } catch { } }   // nothing usable was written
            return (null, "The recording could not start: " + ((string?)reply["error"] ?? "unknown error"));
        }
        r.Encoder = (string?)reply["encoder"];
        _store.SaveRecording(r);
        _store.Log(who, "Recording", $"Started recording \"{r.Name}\" ({r.Kind}, {r.Width}×{r.Height}, {r.Encoder})");
        return (r, null);
    }

    public void Stop(Actor who, Recording r, string why = "")
    {
        if (r.State != "recording") return;
        _link.Send(new { type = "rec-stop", id = r.Id });
        Finish(r, null);
        _store.Log(who, "Recording", $"Stopped recording \"{r.Name}\"{why}");
    }

    public void Delete(Actor who, Recording r)
    {
        if (r.State == "recording") { _link.Send(new { type = "rec-stop", id = r.Id }); Thread.Sleep(500); }
        foreach (var f in Files(r)) { try { File.Delete(f.FullName); } catch { } }
        _store.DeleteRecording(r.Id);
        _store.Log(who, "Recording", $"Deleted recording \"{r.Name}\"");
    }

    public List<FileInfo> Files(Recording r)
    {
        try
        {
            var d = new DirectoryInfo(r.Dir ?? _store.RecordDir);
            return d.Exists ? d.GetFiles(r.Id + "_*.mp4").OrderBy(f => f.Name, StringComparer.Ordinal).ToList() : new();
        }
        catch { return new(); }
    }

    public object View(Recording r)
    {
        var files = Files(r);
        var live = _live.GetValueOrDefault(r.Id);
        var frames = r.Frames + (r.State == "recording" ? live.frames : 0);
        var end = r.Ended ?? DateTime.UtcNow;
        return new
        {
            r.Id, r.Name, r.Kind, r.Src, r.Wall, r.X, r.Y, r.W, r.H, r.Width, r.Height, r.Fps, r.Started, r.Ended, r.By, r.State, r.Error,
            r.Encoder, r.Trigger, frames,
            // The frame rate actually reached by the running part (the controller may be too busy for the asked rate).
            liveFps = r.State == "recording" && live.secs >= 3 ? Math.Round(live.frames / (double)live.secs, 1) : (double?)null,
            seconds = (int)Math.Max(0, (end - r.Started).TotalSeconds),
            bytes = files.Sum(f => f.Length),
            files = files.Select(f => new { name = f.Name, bytes = f.Length, at = f.LastWriteTimeUtc }),
        };
    }

    public object Summary()
    {
        var dir = _store.RecordDir;
        long used = 0;
        try { if (Directory.Exists(dir)) used = new DirectoryInfo(dir).GetFiles("*.mp4").Sum(f => f.Length); } catch { }
        return new { dir, used, free = FreeBytes(dir), recording = _store.Recordings.Count(r => r.State == "recording") };
    }

    // ---------- engine ----------

    async Task<JsonNode?> SendStart(Recording r)
    {
        var tcs = _starting[r.Id] = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pattern = Path.Combine(r.Dir ?? _store.RecordDir, $"{r.Id}_{r.Part}_%03d.mp4");
        object? src = null;
        if (r.Src != null && _store.Sources.FirstOrDefault(s => s.Id == r.Src) is Source s) src = _link.SrcDef(s, true);
        var ok = _link.Send(new
        {
            type = "rec-start", id = r.Id, kind = r.Kind, wall = r.Wall == "main" ? "" : r.Wall, src,
            x = r.X, y = r.Y, w = r.W, h = r.H, width = r.Width, height = r.Height, fps = r.Fps, kbps = r.Kbps,
            seg = Math.Clamp(_store.Settings.RecordPieceMin, 1, 120) * 60, pattern,
        });
        if (!ok) { _starting.TryRemove(r.Id, out _); return null; }
        // The first recording tries the encoders once (a few seconds); later ones answer at once.
        var done = await Task.WhenAny(tcs.Task, Task.Delay(20000));
        _starting.TryRemove(r.Id, out _);
        return done == tcs.Task ? tcs.Task.Result : null;
    }

    void OnMessage(JsonNode m)
    {
        var id = (string?)m["id"] ?? "";
        if ((string?)m["type"] == "rec") { if (_starting.TryGetValue(id, out var t)) t.TrySetResult(m); return; }
        // rec-end: the engine stopped it (asked to, or the encoder failed).
        var r = _store.Recordings.FirstOrDefault(x => x.Id == id);
        var err = (string?)m["error"];
        if (r == null) return;
        if (r.State == "recording")
        {
            Finish(r, string.IsNullOrEmpty(err) ? null : err, (long?)m["frames"]);
            if (!string.IsNullOrEmpty(err)) _store.Log(Actor.System, "Recording", $"Recording \"{r.Name}\" stopped: {err}", "Warning");
        }
    }

    void OnStatus(JsonArray list)
    {
        var running = new HashSet<string>();
        foreach (var x in list)
        {
            var id = (string?)x?["id"] ?? ""; running.Add(id);
            _live[id] = ((long?)x?["frames"] ?? 0, (int?)x?["secs"] ?? 0, (long?)x?["skipped"] ?? 0);
        }
        foreach (var k in _live.Keys.Where(k => !running.Contains(k)).ToList()) _live.TryRemove(k, out _);
        // Not wanted any more (deleted, or stopped while the link was down): stop it.
        foreach (var id in running)
            if (!_store.Recordings.Any(r => r.Id == id && r.State == "recording") && !_starting.ContainsKey(id))
                _link.Send(new { type = "rec-stop", id });
        // Wanted but not running (the engine restarted): start the next part, once the engine has settled.
        var now = DateTime.UtcNow;
        foreach (var k in _missingSince.Keys.Where(running.Contains).ToList()) _missingSince.TryRemove(k, out _);
        if (now - _connectedSince < TimeSpan.FromSeconds(3)) return;
        foreach (var r in _store.Recordings.Where(r => r.State == "recording" && !running.Contains(r.Id) && !_starting.ContainsKey(r.Id)).ToList())
        {
            var since = _missingSince.GetOrAdd(r.Id, now);
            if (now - since < TimeSpan.FromSeconds(3)) continue;
            _missingSince.TryRemove(r.Id, out _);
            _ = Resume(r);
        }
    }

    async Task Resume(Recording r)
    {
        r.Part++;
        _store.SaveRecording(r);
        var reply = await SendStart(r);
        if (reply == null || (bool?)reply["ok"] != true)
        {
            Finish(r, "The recording could not continue after the engine restarted: " + ((string?)reply?["error"] ?? "no answer"));
            _store.Log(Actor.System, "Recording", $"Recording \"{r.Name}\" could not continue", "Warning");
        }
        else _store.Log(Actor.System, "Recording", $"Recording \"{r.Name}\" continues in part {r.Part + 1} after the engine restarted");
    }

    void Finish(Recording r, string? error, long? frames = null)
    {
        var live = _live.TryRemove(r.Id, out var l) ? l.frames : 0;
        r.Frames += frames ?? live;
        r.State = error == null ? "done" : "failed";
        r.Error = error;
        r.Ended = DateTime.UtcNow;
        _store.SaveRecording(r);
    }

    // ---------- helpers ----------

    Wall? WallOf(string? id)
    {
        if (string.IsNullOrEmpty(id) || id == "main") return _store.Wall;
        return _store.ExtraWalls.FirstOrDefault(w => w.Id == id || string.Equals(w.Name, id, StringComparison.OrdinalIgnoreCase));
    }

    static int Even(double v) => ((int)Math.Round(v)) & ~1;

    /// <summary>H.264 bit rate for a picture size: about 0.1 bit per pixel per frame for "standard".</summary>
    public static int Kbps(int w, int h, int fps, string quality)
    {
        var bpp = quality switch { "low" => 0.05, "high" => 0.16, _ => 0.1 };
        return (int)Math.Clamp(w * (double)h * fps * bpp / 1000, 1000, 60000);
    }

    public static long FreeBytes(string dir)
    {
        try { var root = Path.GetPathRoot(Path.GetFullPath(dir)); return string.IsNullOrEmpty(root) ? -1 : new DriveInfo(root).AvailableFreeSpace; }
        catch { return -1; }
    }
}
