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
    /// <summary>Stopped recordings whose last file the engine is still closing (from rec-stop until rec-end).</summary>
    readonly ConcurrentDictionary<string, DateTime> _closing = new();
    /// <summary>1.4: a recording, a file being saved or an export is in progress (an update would cut it).</summary>
    public bool Busy => _store.Recordings.Any(r => r.State == "recording" || Closing(r.Id) || r.Exports.Any(x => x.State == "working"));
    public bool Closing(string id) => _closing.TryGetValue(id, out var t) && DateTime.UtcNow - t < TimeSpan.FromMinutes(2);

    public const long MinFreeBytes = 2L * 1024 * 1024 * 1024;

    public Recorder(Store store, EngineLink link)
    {
        _store = store; _link = link;
        _link.RecordingMessage += OnMessage;
        _link.RecordingStatus += OnStatus;
        _link.HelloReceived += () => { _connectedSince = DateTime.UtcNow; FailWorkingExports("the wall engine restarted while it was being made", TimeSpan.Zero); };
        _link.StatusChanged += () => { if (!_link.Connected) { _connectedSince = DateTime.MaxValue; _live.Clear(); } };
        _timer = new Timer(_ => { try { Tick(); } catch { } }, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(15));
    }
    readonly Timer _timer;
    DateTime _lastClean = DateTime.MinValue;
    int _ticking;

    /// <summary>Every 15 s: stop recordings whose time is up, and keep the recordings drive from filling up.</summary>
    public void Tick(bool cleanNow = false)
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
        try
        {
            var now = DateTime.UtcNow;
            foreach (var r in _store.Recordings.Where(r => r.State == "recording" && r.StopAt is DateTime t && t <= now).ToList())
                Stop(Actor.System, r, r.Trigger == "manual" ? " (time is up)" : $" ({r.Trigger} time is up)");
            if (cleanNow || now - _lastClean > TimeSpan.FromMinutes(10)) { _lastClean = now; Clean(); }
            FailWorkingExports("it took more than an hour", TimeSpan.FromMinutes(65));
            CheckSpace();
        }
        finally { Interlocked.Exchange(ref _ticking, 0); }
    }

    /// <summary>Clean-up rules for finished recordings that are not marked Keep: older than RecordKeepDays, then the
    /// oldest while the folder is over RecordMaxGB.</summary>
    public int Clean()
    {
        var st = _store.Settings; int n = 0;
        var done = _store.Recordings.Where(r => r.State != "recording" && !r.Keep).OrderBy(r => r.Started).ToList();
        if (st.RecordKeepDays > 0)
            foreach (var r in done.Where(r => (r.Ended ?? r.Started) < DateTime.UtcNow.AddDays(-st.RecordKeepDays)).ToList())
            { Remove(r, $"older than {st.RecordKeepDays} days"); done.Remove(r); n++; }
        if (st.RecordMaxGB > 0)
        {
            long limit = st.RecordMaxGB * 1024L * 1024 * 1024;
            long used = _store.Recordings.Sum(r => Files(r).Sum(f => f.Length));
            foreach (var r in done.ToList())
            {
                if (used <= limit) break;
                used -= Files(r).Sum(f => f.Length);
                Remove(r, $"the recordings folder was over {st.RecordMaxGB} GB"); n++;
            }
        }
        return n;
    }

    /// <summary>Low space on the recordings drive while recording: make room (oldest first) if allowed; below 500 MB
    /// stop the recordings so the drive does not fill up; tell the alerts either way.</summary>
    void CheckSpace()
    {
        var running = _store.Recordings.Where(r => r.State == "recording").ToList();
        if (running.Count == 0) { _store.RecordProblem = null; return; }
        var dir = _store.RecordDir;
        var free = FreeBytes(dir);
        if (free < 0 || free >= 1L * 1024 * 1024 * 1024) { _store.RecordProblem = null; return; }
        if (_store.Settings.RecordMakeRoom)
            foreach (var r in _store.Recordings.Where(r => r.State != "recording" && !r.Keep).OrderBy(r => r.Started).ToList())
            {
                Remove(r, "the recordings drive was nearly full");
                free = FreeBytes(dir);
                if (free >= 4L * 1024 * 1024 * 1024) break;
            }
        if (free >= 1L * 1024 * 1024 * 1024) { _store.RecordProblem = null; return; }
        if (free < 500L * 1024 * 1024)
        {
            foreach (var r in running) { _closing[r.Id] = DateTime.UtcNow; _link.Send(new { type = "rec-stop", id = r.Id }); Finish(r, "The recordings drive is full."); }
            _store.RecordProblem = $"Recording stopped: the drive of {dir} is full";
            _store.Log(Actor.System, "Recording", $"Stopped {running.Count} recording(s): the drive of {dir} is full", "Warning");
        }
        else _store.RecordProblem = $"Less than 1 GB free on the drive of {dir}; recordings will stop at 500 MB";
    }

    void Remove(Recording r, string why)
    {
        if (Closing(r.Id) || r.Exports.Any(x => x.State == "working")) return;
        foreach (var f in Files(r)) { try { f.Delete(); } catch { } }
        foreach (var x in r.Exports.Where(x => !x.ForWall)) { try { File.Delete(ExportPath(r, x)); } catch { } }
        _store.DeleteRecording(r.Id);
        _store.Log(Actor.System, "Recording", $"Deleted recording \"{r.Name}\": {why}");
    }

    /// <summary>An alarm cleared: stop the recordings it started that run "until cleared".</summary>
    public void AlarmCleared(AlarmRule rule)
    {
        if (rule.RecordMin > 0) return;   // a fixed time runs to its end
        foreach (var r in _store.Recordings.Where(r => r.State == "recording" && r.Alarm == rule.Id).ToList())
            Stop(Actor.System, r, " (alarm cleared)");
    }

    /// <summary>Scheduled recordings: one whose window (start time to start + RecMin) is open now and that has no
    /// recording from this window yet is started for the time left, so a controller that was off at the start time
    /// catches up when it comes back. Called by the scheduler every 15 s.</summary>
    public async Task RunSchedules(DateTime nowLocal)
    {
        if (!_link.Connected || DateTime.UtcNow - _connectedSince < TimeSpan.FromSeconds(10)) return;
        foreach (var s in _store.Schedules.Where(s => s.On && s.Action == "record" && s.Rec != null).ToList())
        {
            if (!TimeSpan.TryParse(s.Time, out var at)) continue;
            var mins = Math.Clamp(s.RecMin, 1, 24 * 60);
            foreach (var day in new[] { nowLocal.Date, nowLocal.Date.AddDays(-1) })
            {
                if (!Scheduler.DayMatches(s.Days, day)) continue;
                var start = day + at; var end = start.AddMinutes(mins);
                if (nowLocal < start || nowLocal >= end) continue;
                var startUtc = start.ToUniversalTime();
                if (_store.Recordings.Any(r => r.Sched == s.Id && r.Started >= startUtc.AddMinutes(-1))) break;   // this window has one
                var left = (int)Math.Ceiling((end - nowLocal).TotalMinutes);
                var who = new Actor("schedule", "Schedule", Roles.Admin);
                var (rec, err) = await Start(who, From(s.Rec!, left), "schedule", null, s.Id);
                if (rec != null) { _store.Log(who, "Schedule", $"Started recording \"{rec.Name}\" for {left} min ({s.Days} {s.Time})"); }
                else
                {
                    _store.Log(who, "Schedule", $"Could not start the scheduled recording ({s.Days} {s.Time}): {err}", "Warning");
                    // Do not retry every 15 s: mark this window as tried with a failed entry.
                    _store.SaveRecording(new Recording { Id = Store.NewId("r"), Name = s.Rec!.Name ?? "Scheduled recording", Kind = s.Rec.Kind, Src = s.Rec.Source, Wall = s.Rec.Wall ?? "main",
                        Started = DateTime.UtcNow, Ended = DateTime.UtcNow, By = "Schedule", State = "failed", Error = err, Trigger = "schedule", Sched = s.Id, Dir = _store.RecordDir });
                }
                break;
            }
        }
    }

    /// <summary>An alarm went on: record what the rule asks for. "Until cleared" stops at the latest after 2 hours.</summary>
    public async Task AlarmRaised(AlarmRule rule, string? sourceId, string? wallId)
    {
        if (string.IsNullOrEmpty(rule.Record)) return;
        if (_store.Recordings.Any(r => r.State == "recording" && r.Alarm == rule.Id)) return;   // already recording this alarm
        var src = rule.Record == "source" ? (sourceId ?? rule.Source) : null;
        var kind = src != null ? "source" : "wall";
        var q = new StartRequest(kind, src, wallId, null, null, null, null, "Alarm: " + rule.Name, null, null, rule.RecordMin > 0 ? rule.RecordMin : 120);
        var (rec, err) = await Start(Actor.System, q, "alarm", rule.Id);
        if (rec == null) _store.Log(Actor.System, "Recording", $"Alarm \"{rule.Name}\" could not start recording: {err}", "Warning");
    }

    /// <summary>Minutes: stop by itself after this long (null or 0 = until someone stops it).</summary>
    public record StartRequest(string? Kind, string? Source, string? Wall, double? X, double? Y, double? W, double? H, string? Name, int? Fps, string? Quality, int? Minutes = null, bool? Sound = null);

    public static StartRequest From(RecordWhat w, int minutes) => new(w.Kind, w.Source, w.Wall, w.X, w.Y, w.W, w.H, w.Name, null, null, minutes);

    /// <summary>Starts a recording. Returns it, or an error for the person who asked.</summary>
    public async Task<(Recording? rec, string? error)> Start(Actor who, StartRequest q, string trigger = "manual", string? alarm = null, string? sched = null)
    {
        if (Redundancy.Standby) return (null, "This is the standby controller of a redundant pair: the active controller records.");   // 28 Dec 2026
        if (Licence.Instance?.Block("recording") is string pro) return (null, pro);
        if (!who.CanRecord) return (null, "You may not start recordings.");
        if (!_link.Connected) return (null, "The wall engine is not running.");
        var kind = (q.Kind ?? "wall").ToLowerInvariant();
        if (kind is not ("wall" or "region" or "source")) return (null, "Record a wall, a region of a wall or a source.");
        var st = _store.Settings;
        var r = new Recording
        {
            Id = Store.NewId("r"), Kind = kind, Started = DateTime.UtcNow, By = who.Name, Trigger = trigger,
            Fps = Math.Clamp(q.Fps ?? st.RecordFps, 1, 60), Alarm = alarm, Sched = sched, Sound = q.Sound ?? st.RecordSound,
            StopAt = q.Minutes is int mins && mins > 0 ? DateTime.UtcNow.AddMinutes(Math.Min(mins, 7 * 24 * 60)) : null,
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
        try
        {
        if (reply == null) return (null, "The wall engine did not answer.");
        if ((bool?)reply["ok"] != true)
        {
            foreach (var f in Files(r)) { try { f.Delete(); } catch { } }   // nothing usable was written
            return (null, "The recording could not start: " + ((string?)reply["error"] ?? "unknown error"));
        }
        r.Encoder = (string?)reply["encoder"];
        r.HasSound = (bool?)reply["sound"] == true;
        _store.SaveRecording(r);
        _store.Log(who, "Recording", $"Started recording \"{r.Name}\" ({r.Kind}, {r.Width}×{r.Height}, {r.Encoder})");
        return (r, null);
        }
        finally { _starting.TryRemove(r.Id, out _); }
    }

    public void Stop(Actor who, Recording r, string why = "")
    {
        if (r.State != "recording") return;
        _closing[r.Id] = DateTime.UtcNow;
        _link.Send(new { type = "rec-stop", id = r.Id });
        Finish(r, null);
        _store.Log(who, "Recording", $"Stopped recording \"{r.Name}\"{why}");
    }

    /// <summary>Deletes a finished recording and its files; null, or why it cannot be deleted yet.</summary>
    public string? Delete(Actor who, Recording r)
    {
        if (r.State == "recording") return "Stop the recording first.";
        if (Closing(r.Id)) return "The recording is still being saved. Try again in a few seconds.";
        if (r.Exports.Any(x => x.State == "working")) return "An export of this recording is still being made. Try again when it is done.";
        var locked = new List<string>();
        foreach (var f in Files(r)) { try { File.Delete(f.FullName); } catch { locked.Add(f.Name); } }
        foreach (var x in r.Exports.Where(x => !x.ForWall)) { try { File.Delete(ExportPath(r, x)); } catch { } }   // copies made for the wall belong to their sources
        if (locked.Count > 0) return $"{locked.Count} file(s) are in use (open in a player?): {string.Join(", ", locked)}";
        _store.DeleteRecording(r.Id);
        _store.Log(who, "Recording", $"Deleted recording \"{r.Name}\"");
        return null;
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
            r.Encoder, r.Trigger, frames, r.StopAt, r.Keep, r.Alarm, r.Sched, saving = Closing(r.Id), r.Sound, r.HasSound,
            exports = r.Exports.Select(x => new { x.Id, x.Name, x.Start, x.End, x.ForWall, x.SourceId, x.State, x.Error, x.Bytes, x.Created, x.By }),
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
        // Two-digit part numbers keep the pieces in order when they are read back as one stream (export).
        var pattern = Path.Combine(r.Dir ?? _store.RecordDir, $"{r.Id}_{r.Part:D2}_%03d.mp4");
        // Sound: what plays on the recorded source's speakers, or on the default speakers for a wall.
        var soundDevice = r.Src != null ? _link.SoundDeviceOf(r.Src) : null;
        object? src = null;
        if (r.Src != null && _store.Sources.FirstOrDefault(s => s.Id == r.Src) is Source s) src = _link.SrcDef(s, true);
        var ok = _link.Send(new
        {
            type = "rec-start", id = r.Id, kind = r.Kind, wall = r.Wall == "main" ? "" : r.Wall, src,
            x = r.X, y = r.Y, w = r.W, h = r.H, width = r.Width, height = r.Height, fps = r.Fps, kbps = r.Kbps,
            seg = Math.Clamp(_store.Settings.RecordPieceMin, 1, 120) * 60, pattern, sound = r.Sound, soundDevice = soundDevice ?? "",
        });
        if (!ok) return null;
        // The first recording tries the encoders once (a few seconds); later ones answer at once.
        var done = await Task.WhenAny(tcs.Task, Task.Delay(20000));
        // The caller removes the id from _starting once the recording is saved: until then a status from the engine
        // that lists it must not look like an unwanted recording.
        return done == tcs.Task ? tcs.Task.Result : null;
    }

    void OnMessage(JsonNode m)
    {
        if ((string?)m["type"] == "rec-exported") { Exported(m); return; }
        var id = (string?)m["id"] ?? "";
        if ((string?)m["type"] == "rec") { if (_starting.TryGetValue(id, out var t)) t.TrySetResult(m); return; }
        // rec-end: the engine stopped it (asked to, or the encoder failed) and closed its last file.
        _closing.TryRemove(id, out _);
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
        if (_link.Status?["closing"] is JsonArray cl)
        {
            var still = cl.Select(x => (string?)x ?? "").ToHashSet();
            foreach (var k in _closing.Keys.Where(k => !still.Contains(k) && DateTime.UtcNow - _closing[k] > TimeSpan.FromSeconds(5)).ToList()) _closing.TryRemove(k, out _);
            foreach (var k in still) _closing.TryAdd(k, DateTime.UtcNow);
        }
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
        _starting.TryRemove(r.Id, out _);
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

    // ---------- 1.3 step 3: export to one MP4, and play on the wall ----------

    public string ExportPath(Recording r, RecExport x) => x.ForWall ? Path.Combine(_store.MediaDir, x.File) : Path.Combine(r.Dir ?? _store.RecordDir, x.File);

    /// <summary>Starts joining the recording's pieces (from `start` to `end` seconds, 0 = whole) into one MP4. forWall puts
    /// it in the media folder and adds a video source for it when it is done.</summary>
    public (RecExport? x, string? error) Export(Actor who, Recording r, double start, double end, bool forWall, string? name)
    {
        if (r.State == "recording") return (null, "Stop the recording first.");
        if (Closing(r.Id)) return (null, "The recording is still being saved. Try again in a few seconds.");
        if (Files(r).Count == 0) return (null, "This recording has no video.");
        if (r.Exports.Count(x => x.State == "working") >= 2) return (null, "Two exports of this recording are already being made.");
        var len = Math.Max(0, ((r.Ended ?? DateTime.UtcNow) - r.Started).TotalSeconds);
        start = Math.Max(0, start); end = Math.Max(0, end);
        if (end > 0 && end <= start) return (null, "The end must be after the start.");
        if (start >= len && len > 0) return (null, $"The recording is only {Hms(len)} long.");
        if (end >= len) end = 0;
        var x = new RecExport
        {
            Id = Store.NewId("x"), Start = start, End = end, ForWall = forWall, Created = DateTime.UtcNow, By = who.Name,
            Name = string.IsNullOrWhiteSpace(name) ? r.Name + (start > 0 || end > 0 ? $" {Hms(start)}–{(end > 0 ? Hms(end) : "end")}" : "") : name.Trim(),
        };
        x.File = forWall ? $"rec-{r.Id}-{x.Id}.mp4" : $"{r.Id}.export-{x.Id}.mp4";
        var glob = Path.Combine(r.Dir ?? _store.RecordDir, r.Id + "_*.mp4");
        if (!_link.Send(new { type = "rec-export", job = r.Id + "/" + x.Id, glob, @out = ExportPath(r, x), start, end, sound = r.HasSound }))
            return (null, "The wall engine is not running.");
        r.Exports.Add(x);
        _store.SaveRecording(r);
        _store.Log(who, "Recording", $"Exporting \"{x.Name}\"{(forWall ? " to show on the wall" : "")}");
        return (x, null);
    }

    void Exported(JsonNode m)
    {
        var job = ((string?)m["job"] ?? "").Split('/');
        if (job.Length != 2) return;
        var r = _store.Recordings.FirstOrDefault(y => y.Id == job[0]);
        var x = r?.Exports.FirstOrDefault(y => y.Id == job[1]);
        if (r == null || x == null) return;
        if ((bool?)m["ok"] != true)
        {
            x.State = "failed"; x.Error = (string?)m["error"] ?? "unknown error";
            _store.SaveRecording(r);
            _store.Log(Actor.System, "Recording", $"Export \"{x.Name}\" failed: {x.Error}", "Warning");
            return;
        }
        x.State = "done"; x.Bytes = (long?)m["bytes"] ?? 0;
        if (x.ForWall)
        {
            var s = new Source { Id = Store.NewId("s"), Name = "Recording: " + x.Name, Type = SourceTypes.Media, Addr = x.File, Loop = false,
                                 Fmt = $"Video · {x.Bytes / 1048576.0:0.0} MB · recorded {r.Started.ToLocalTime():yyyy-MM-dd HH:mm}" };
            _store.SaveSource(s);
            x.SourceId = s.Id;
            _store.Log(Actor.System, "Source", $"Added {s.Name} from a recording");
        }
        _store.SaveRecording(r);
    }

    /// <summary>Exports the engine will not finish any more (it restarted, or its one-hour limit passed) are marked failed,
    /// so they do not block deleting their recording.</summary>
    void FailWorkingExports(string why, TimeSpan olderThan)
    {
        foreach (var r in _store.Recordings.Where(r => r.Exports.Any(x => x.State == "working" && DateTime.UtcNow - x.Created >= olderThan)).ToList())
        {
            foreach (var x in r.Exports.Where(x => x.State == "working" && DateTime.UtcNow - x.Created >= olderThan)) { x.State = "failed"; x.Error = "Not finished: " + why + "."; }
            _store.SaveRecording(r);
        }
    }

    public string? DeleteExport(Recording r, RecExport x)
    {
        if (x.State == "working") return "It is still being made.";
        if (!x.ForWall || x.SourceId == null || _store.Sources.All(s => s.Id != x.SourceId)) { try { File.Delete(ExportPath(r, x)); } catch { } }
        r.Exports.Remove(x);
        _store.SaveRecording(r);
        return null;
    }

    // ---------- helpers ----------

    Wall? WallOf(string? id)
    {
        if (string.IsNullOrEmpty(id) || id == "main") return _store.Wall;
        return _store.ExtraWalls.FirstOrDefault(w => w.Id == id || string.Equals(w.Name, id, StringComparison.OrdinalIgnoreCase));
    }

    static string Hms(double sec) => TimeSpan.FromSeconds(sec).ToString(@"h\:mm\:ss");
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
