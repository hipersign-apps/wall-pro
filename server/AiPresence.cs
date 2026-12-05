using System.Text;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.7 smart room. With "Count people with the room camera" on, the room camera stays on (the engine keeps it running
/// off the wall, or the room's video-call page sends a frame while a laptop holds it) and every 5 seconds the face
/// detector counts the faces it sees. Only the number is used: no picture or face print is kept.
///   - Someone walks into a sleeping room: screens on, welcome screen.
///   - Nobody seen for the set minutes: screens off, and a meeting nobody booked is ended.
///   - Someone seen during a booked meeting: checked in, so the booking is kept; with check-in set, a booking nobody
///     turned up for is released as before (Booking.Tick).
///   - People count on the panel and the console, the peak in each meeting's notes, and a day-by-day use of the room.
/// </summary>
public class AiPresence : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Licence _licence;
    readonly Room _room;
    readonly Booking _booking;
    readonly Byom _byom;
    readonly EngineLink _link;
    readonly ILogger<AiPresence> _log;
    readonly object _lock = new();
    public static AiPresence? Instance;

    public AiPresence(Store store, Ai ai, Licence licence, Room room, Booking booking, Byom byom, EngineLink link, ILogger<AiPresence> log)
    {
        _store = store; _ai = ai; _licence = licence; _room = room; _booking = booking; _byom = byom; _link = link; _log = log; Instance = this;
        room.Occupied = () => Occupied;
    }

    public bool On => _store.Settings is { AiOn: true, AiPresence: true } && _licence.Ai().Allowed;
    Source? Camera => _store.Settings.RoomCamera is string id ? _store.Sources.FirstOrDefault(x => x.Id == id) : null;
    /// <summary>The engine keeps the room camera running off the wall, unless a laptop's call holds it.</summary>
    public bool WantsEngineCamera => On && Camera != null && !_byom.LaptopConnected;

    int? _people;                 // what the camera sees now (largest count in the last 15 s)
    readonly Queue<(DateTime at, int n)> _recent = new();
    DateTime _lastSeen = DateTime.MinValue, _since = DateTime.UtcNow;
    bool _occupied, _engineCam;
    string _state = "off", _detail = "";
    int _meetingPeak;

    /// <summary>Someone was seen in the last few minutes (or the room is in use).</summary>
    public bool Occupied => On && (_occupied || _room.InUse);
    public int? People { get { lock (_lock) return On ? _people : null; } }

    public object Status()
    {
        lock (_lock) return new { state = _state, detail = _detail, people = On ? _people : null, occupied = On ? (bool?)Occupied : null, lastSeen = _lastSeen == DateTime.MinValue ? (DateTime?)null : _lastSeen };
    }
    void Set(string s, string d) { lock (_lock) { _state = s; _detail = d; } }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var cleaned = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(5000, ct).ContinueWith(_ => { });
            if (DateTime.UtcNow - cleaned > TimeSpan.FromDays(1)) { Clean(); cleaned = DateTime.UtcNow; }
            // Tell the engine to start or stop keeping the camera running.
            var want = WantsEngineCamera;
            if (want != _engineCam) { _engineCam = want; _link.SendScene(); }
            if (!On) { lock (_lock) { _people = null; _occupied = false; } Set("off", "Counting people is off."); continue; }
            try { await Look(); } catch (Exception e) { Set("error", e.Message); _log.LogDebug("Presence: {Error}", e.Message); }
            try { Act(); } catch (Exception e) { _log.LogWarning("Presence: {Error}", e.Message); }
        }
    }

    async Task Look()
    {
        if (Camera is not Source cam) { Set("error", "Choose the room camera first (Meeting room → Room settings → Camera)."); return; }
        if (AiFaces.Instance is not { Available: true } faces) { Set("error", "The AI pack has no face models (install AI pack 1.6.2 or later)."); return; }
        byte[]? jpeg = _byom.LaptopConnected ? null : (await _link.SourceSnapshot(cam, 1280))?.Jpeg;
        jpeg ??= faces.Posted(TimeSpan.FromSeconds(10));   // the video-call page's frame (or the AI test's)
        if (jpeg == null)
        {
            // No picture: the count goes stale after 15 s (nobody is counted, nobody is assumed).
            lock (_lock) { while (_recent.Count > 0 && DateTime.UtcNow - _recent.Peek().at > TimeSpan.FromSeconds(15)) _recent.Dequeue(); _people = _recent.Count > 0 ? _recent.Max(x => x.n) : null; }
            Set("waiting", _byom.LaptopConnected ? "Waiting for a picture from the video call's camera." : "Waiting for the room camera."); return;
        }
        var n = await faces.Count(jpeg);
        if (n == null) { Set("error", "The camera picture could not be read."); return; }
        var now = DateTime.UtcNow;
        lock (_lock)
        {
            _recent.Enqueue((now, n.Value));
            while (_recent.Count > 0 && now - _recent.Peek().at > TimeSpan.FromSeconds(15)) _recent.Dequeue();
            // People look away or walk about: the largest count of the last 15 s.
            _people = _recent.Max(x => x.n);
            if (n > 0) _lastSeen = now;
            if (_room.MeetingSince != null) _meetingPeak = Math.Max(_meetingPeak, _people.Value); else _meetingPeak = 0;
        }
        Set("watching", _people == 0 ? $"Nobody in view.{(_lastSeen != DateTime.MinValue ? $" Last seen {(now - _lastSeen).TotalMinutes:0} min ago." : "")}" : $"{_people} {(_people == 1 ? "person" : "people")} in the room.");
        Record(now, _people ?? 0);
    }

    void Act()
    {
        var s = _store.Settings; var now = DateTime.UtcNow;
        var hold = TimeSpan.FromMinutes(Math.Max(1, s.AiEmptyMin > 0 ? Math.Min(s.AiEmptyMin, 3) : 3));
        var was = _occupied;
        _occupied = now - _lastSeen < hold;
        if (_occupied && !was)
        {
            _since = now;
            _store.Log(Actor.System, "Room", "Someone is in the room");
            if (s.AiWakeOnEntry && _room.Asleep) _room.WakeForPeople();
            _store.Touch("room");
        }
        else if (!_occupied && was) { _since = now; _store.Touch("room"); }
        // A booked meeting with people in the room is checked in.
        if (_occupied && _booking.Current(now) is { } m && !_booking.CheckedIn(m.Id))
        {
            try { _booking.CheckIn(Actor.System); _store.Log(Actor.System, "Room", "People seen in the room: meeting checked in"); } catch { }
        }
        // Empty for the set minutes.
        if (s.AiEmptyMin > 0 && !_occupied && !_room.InUse && now - _lastSeen > TimeSpan.FromMinutes(s.AiEmptyMin) && now - _since > TimeSpan.FromMinutes(s.AiEmptyMin))
        {
            if (_room.MeetingSince != null && _booking.Current(now) == null)
            {
                _store.Log(Actor.System, "Room", $"Nobody seen for {s.AiEmptyMin} minute{(s.AiEmptyMin == 1 ? "" : "s")}: meeting ended");
                _ = _room.EndMeeting(Actor.System);
                _since = now;
            }
            _room.SleepEmpty(s.AiEmptyMin);
        }
    }

    /// <summary>The most people seen in the meeting now running (for its notes).</summary>
    public int MeetingPeak { get { lock (_lock) return _meetingPeak; } }

    // ---------- room use, minute by minute (counts only) ----------

    string Dir => Path.Combine(_ai.Root, "occupancy");
    DateTime _lastMinute;
    int _minuteMax;
    void Record(DateTime now, int n)
    {
        var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        if (minute != _lastMinute)
        {
            if (_lastMinute != default)
                try
                {
                    Directory.CreateDirectory(Dir);
                    File.AppendAllText(Path.Combine(Dir, $"{_lastMinute.ToLocalTime():yyyy-MM}.csv"), $"{_lastMinute:o},{_minuteMax}\n", new UTF8Encoding(false));
                }
                catch { }
            _lastMinute = minute; _minuteMax = 0;
        }
        _minuteMax = Math.Max(_minuteMax, n);
    }

    /// <summary>Day by day: minutes with people in the room, the most people at once, and the busiest hour.</summary>
    public object Report(int days)
    {
        var from = DateTime.Now.Date.AddDays(-(days - 1));
        var rows = new List<(DateTime t, int n)>();
        try
        {
            if (Directory.Exists(Dir))
                foreach (var f in Directory.GetFiles(Dir, "*.csv"))
                    foreach (var line in File.ReadLines(f))
                    {
                        var p = line.Split(','); if (p.Length != 2 || !DateTime.TryParse(p[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) || !int.TryParse(p[1], out var n)) continue;
                        t = t.ToLocalTime(); if (t >= from) rows.Add((t, n));
                    }
        }
        catch { }
        return Enumerable.Range(0, days).Select(i => from.AddDays(i)).Select(d =>
        {
            var day = rows.Where(r => r.t.Date == d).ToList();
            var used = day.Where(r => r.n > 0).ToList();
            return new
            {
                date = d.ToString("yyyy-MM-dd"), watched = day.Count, occupiedMin = used.Count, peak = day.Count == 0 ? 0 : day.Max(r => r.n),
                avgPeople = used.Count == 0 ? 0 : Math.Round(used.Average(r => r.n), 1),
                busiestHour = used.Count == 0 ? null : (int?)used.GroupBy(r => r.t.Hour).OrderByDescending(g => g.Count()).First().Key,
            };
        }).Reverse().ToList();
    }

    /// <summary>Months older than a year are deleted.</summary>
    public void Clean() { try { foreach (var f in Directory.GetFiles(Dir, "*.csv")) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-400)) File.Delete(f); } catch { } }
}
