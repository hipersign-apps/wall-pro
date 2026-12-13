using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 13 Dec 2026, Sign Pro phase 2d part 4: the audience counter (Private AI add-on). A screen with "Count people
/// watching" on sends a small camera picture (from a USB camera at the screen) every few seconds with what it is
/// showing. The faces looking towards the screen are counted on this controller (YuNet, the face detector of the AI
/// pack; or, without it, the vision model / Hipersign AI box, asked less often) and the picture is dropped at once:
/// no picture, face or face print is ever kept, only numbers.
///   - now: people watching each screen (for "when people watch" rules and the screen card);
///   - per day, screen and item: views (people who started looking while it showed), seconds looked, peak.
/// Kept as small JSON files per day (signage/aud-yyyy-MM-dd.json) for 400 days, like proof of play.
/// </summary>
public class SignageAudience
{
    readonly Store _store; readonly DigitalSignage _ds; readonly Ai _ai; readonly AiFaces _faces; readonly Licence _lic;
    public SignageAudience(Store store, DigitalSignage ds, Ai ai, AiFaces faces, Licence lic) { _store = store; _ds = ds; _ai = ai; _faces = faces; _lic = lic; }

    public class Agg { public int Views { get; set; } public double LookSecs { get; set; } public int Peak { get; set; } public int Samples { get; set; } }
    readonly object _lock = new();
    string _day = ""; Dictionary<string, Agg> _today = new(); DateTime _saved = DateTime.MinValue; bool _dirty;
    readonly ConcurrentDictionary<string, (int n, DateTime at)> _last = new();
    readonly ConcurrentDictionary<string, DateTime> _asked = new();
    string Dir => _ds.Dir;

    /// <summary>What counts the faces here: the face detector, the vision model, or nothing.</summary>
    public string Counter => _faces.Available ? "faces" : _ai.VisionReady ? "vision" : "";
    public string? Blocked(DsPlayer p) =>
        !_lic.Ai().Allowed ? "The audience counter is part of the Private AI add-on." :
        !p.Audience ? "Counting people is switched off for this screen." :
        Counter == "" ? "The audience counter needs the AI pack's face detector (AI page → install the AI pack), or the vision AI." : null;

    /// <summary>One camera picture from a screen and the items it shows (their report keys). The number of people
    /// looking; the picture is not kept.</summary>
    public async Task<int?> Look(DsPlayer p, byte[] jpeg, IEnumerable<string> items, CancellationToken ct = default)
    {
        int? n;
        if (_faces.Available) n = await _faces.Count(jpeg);
        else
        {
            // The vision model is slower: at most every 10 s per screen; in between, the last number stands.
            if (_asked.TryGetValue(p.Id, out var t) && DateTime.UtcNow - t < TimeSpan.FromSeconds(10)) return _last.TryGetValue(p.Id, out var l) ? l.n : null;
            _asked[p.Id] = DateTime.UtcNow;
            try
            {
                var ans = await _ai.Look(jpeg, "You count people for a digital signage audience counter. Answer with one number only.",
                    "How many people are looking towards the camera (faces turned to it)? Answer with a number only.", 10, ct);
                var m = Regex.Match(ans, @"\d+"); n = m.Success ? Math.Min(50, int.Parse(m.Value)) : null;
            }
            catch (Exception) { n = null; }
        }
        if (n == null) return null;
        Add(p.Id, n.Value, items.Where(x => x.Length > 0).Distinct().Take(8).ToList());
        return n;
    }

    void Add(string pid, int n, List<string> items)
    {
        var now = DateTime.UtcNow; var local = DateTime.Now;
        var prev = _last.TryGetValue(pid, out var l) ? l : (0, DateTime.MinValue);
        // Seconds since the screen's last picture (at most 15: a gap means the camera or the network was away).
        var secs = prev.Item2 == DateTime.MinValue ? 3 : Math.Clamp((now - prev.Item2).TotalSeconds, 0, 15);
        var arrived = Math.Max(0, n - prev.Item1);
        _last[pid] = (n, now); _ds.SetAudience(pid, n);
        lock (_lock)
        {
            Roll(local);
            foreach (var key in items.Count > 0 ? items.Select(i => pid + "|" + i) : new[] { pid + "|" })
            {
                if (!_today.TryGetValue(key, out var a)) _today[key] = a = new Agg();
                a.Views += arrived; a.LookSecs += n * secs; a.Peak = Math.Max(a.Peak, n); a.Samples++;
            }
            _dirty = true;
            if (DateTime.UtcNow - _saved > TimeSpan.FromSeconds(60)) Save();
        }
    }
    void Roll(DateTime local)
    {
        var d = local.ToString("yyyy-MM-dd");
        if (d == _day) return;
        if (_day.Length > 0 && _dirty) Save();
        _day = d; _today = Load(d) ?? new();
    }
    string File(string day) => Path.Combine(Dir, $"aud-{day}.json");
    Dictionary<string, Agg>? Load(string day)
    {
        try { return System.IO.File.Exists(File(day)) ? JsonSerializer.Deserialize<Dictionary<string, Agg>>(System.IO.File.ReadAllText(File(day))) : null; } catch { return null; }
    }
    void Save()
    {
        try { var tmp = File(_day) + ".tmp"; System.IO.File.WriteAllText(tmp, JsonSerializer.Serialize(_today)); System.IO.File.Move(tmp, File(_day), true); _saved = DateTime.UtcNow; _dirty = false; } catch { }
    }

    /// <summary>The audience between two local days: per item (views, seconds looked, peak) and per screen.</summary>
    public object Report(DateTime fromLocal, DateTime toLocal, HashSet<string>? only)
    {
        var items = new Dictionary<string, Agg>(); var players = new Dictionary<string, Agg>();
        lock (_lock)
        {
            Roll(DateTime.Now);
            for (var d = fromLocal.Date; d <= toLocal.Date; d = d.AddDays(1))
            {
                var day = d.ToString("yyyy-MM-dd");
                var data = day == _day ? _today : Load(day); if (data == null) continue;
                foreach (var (key, a) in data)
                {
                    var bar = key.IndexOf('|'); var pid = key[..bar]; var item = key[(bar + 1)..];
                    if (only != null && !only.Contains(pid)) continue;
                    void Into(Dictionary<string, Agg> to, string k) { if (!to.TryGetValue(k, out var x)) to[k] = x = new Agg(); x.Views += a.Views; x.LookSecs += a.LookSecs; x.Peak = Math.Max(x.Peak, a.Peak); x.Samples += a.Samples; }
                    if (item.Length > 0) Into(items, item);
                    // A screen's own totals count each sample once, not once per zone item.
                    if (!players.ContainsKey(pid)) players[pid] = new Agg();
                }
                foreach (var g in data.GroupBy(kv => kv.Key[..kv.Key.IndexOf('|')]))
                {
                    if (only != null && !only.Contains(g.Key)) continue;
                    var best = g.OrderByDescending(x => x.Value.Samples).First().Value;   // the zone seen in most pictures
                    var x = players[g.Key]; x.Views += best.Views; x.LookSecs += best.LookSecs; x.Peak = Math.Max(x.Peak, g.Max(y => y.Value.Peak)); x.Samples += best.Samples;
                }
            }
        }
        return new
        {
            items = items.Select(kv => new { item = kv.Key, views = kv.Value.Views, lookSecs = Math.Round(kv.Value.LookSecs), peak = kv.Value.Peak }).OrderByDescending(x => x.views),
            players = players.Select(kv => new { id = kv.Key, views = kv.Value.Views, lookSecs = Math.Round(kv.Value.LookSecs), peak = kv.Value.Peak }),
            views = players.Sum(x => x.Value.Views), lookSecs = Math.Round(players.Sum(x => x.Value.LookSecs)),
        };
    }
    // Old days are deleted with proof of play (DigitalSignage.Clean: aud-*.json matches its pattern).
}
