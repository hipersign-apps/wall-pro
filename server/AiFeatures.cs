using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026: the AI features panel and the load guard.
/// Each AI feature has a switch and a rating for this PC: "good" (runs well), "slow" (runs, slowly) or "needs" (needs more
/// hardware), from the hardware check and, once run, the speed test. "Set up for this PC" (pressed by someone, never by
/// itself) switches on what runs well and off the rest. An administrator can still switch on a slow or needs feature,
/// with a warning: it then runs for a chosen number of hours and switches itself off.
/// The load guard watches the controller while AI runs: when the wall's frame rate drops, or the processor, memory or
/// graphics memory stays nearly full, it switches the heaviest AI feature off, one at a time, with a warning (event log,
/// alerts, the Control room AI page). The wall always comes first.
/// </summary>
public class AiFeatures : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Health _health;
    readonly EngineLink _link;
    readonly Alerts _alerts;
    readonly ILogger<AiFeatures> _log;
    public AiFeatures(Store store, Ai ai, Health health, EngineLink link, Alerts alerts, ILogger<AiFeatures> log)
    { _store = store; _ai = ai; _health = health; _link = link; _alerts = alerts; _log = log; }

    Settings S => _store.Settings;
    public record Feature(string Id, string Name, string What, string Needs, string Rating, string Reason, bool On, DateTime? Until, bool Basic);
    public record Warning(DateTime At, string Text);
    public Warning? Last { get; private set; }

    // ---------- ratings ----------

    (string rating, string reason) Rate(string id)
    {
        var hw = _ai.Hardware(); var b = S.AiBench; var box = !string.IsNullOrWhiteSpace(S.AiVisionUrl);
        bool card(double gb) => hw.Kind == "card" && hw.GpuMemGb >= gb;
        switch (id)
        {
            case "text":
                if (b?.TextWps is double w) return w >= 12 ? ("good", $"Speed test: about {w:0} words a second.") : w >= 4 ? ("slow", $"Speed test: about {w:0} words a second; answers take a while.") : ("needs", $"Speed test: about {w:0.#} words a second; too slow to be useful.");
                return hw.Tier is "large" or "standard" ? ("good", $"{hw.Graphics}, {hw.MemGb} GB memory.") : hw.Tier == "small" ? ("slow", "Runs the small text model; an NVIDIA card with 8 GB or more is recommended.") : ("needs", "Needs 16 GB of memory or more (32 GB and an 8 GB card recommended).");
            case "speech":
                if (b?.SpeechSec is double sp) return sp <= 4 ? ("good", $"Speed test: 11 s of speech heard in {sp:0.0} s.") : sp <= 11 ? ("slow", $"Speed test: 11 s of speech heard in {sp:0.0} s; captions may lag.") : ("needs", $"Speed test: 11 s of speech took {sp:0} s; slower than people speak.");
                return card(4) || hw.Tier is "large" or "standard" ? ("good", $"{hw.Graphics}.") : hw.MemGb >= 15 ? ("slow", "Runs on the processor; captions may lag. A graphics card is recommended.") : ("needs", "Needs 16 GB of memory or more.");
            case "vision-watch":
            case "vision-search":
            {
                var cams = _store.Sources.Count(x => S.AiWatchSources.Count > 0 ? S.AiWatchSources.Contains(x.Id) : x.Type is SourceTypes.Stream or SourceTypes.Hdmi);
                var perMin = id == "vision-watch" ? 60.0 / Math.Max(10, S.AiWatchSec) * cams : 0;
                if (b?.VisionSec is double vs)
                {
                    var cap = 60 / vs * 0.7;   // keep 30% of the card for the wall and the other AI
                    return vs > 20 ? ("needs", $"Speed test: {vs:0} s per picture; too slow. Use a Hipersign AI computer.")
                        : perMin > cap ? ("slow", $"Speed test: about {cap:0} camera looks a minute; watching {cams} cameras every {S.AiWatchSec} s needs {perMin:0}. Watch fewer or less often, or add an AI computer.")
                        : ("good", $"Speed test: about {cap:0} camera looks a minute{(id == "vision-watch" ? $"; {perMin:0} needed now" : "")}.");
                }
                if (box) return ("good", $"Runs on the Hipersign AI computer at {S.AiVisionUrl}.");
                return card(11.5) && hw.MemGb >= 31 ? ("good", $"{hw.Graphics}, {hw.GpuMemGb} GB.")
                     : card(7.5) ? ("slow", $"{hw.Graphics} has {hw.GpuMemGb} GB: the small vision model only, about 15 cameras a minute. 12 GB or a Hipersign AI computer recommended.")
                     : ("needs", "Needs an NVIDIA card with 12 GB or more besides the wall's graphics, or a Hipersign AI computer.");
            }
        }
        return ("good", "");
    }

    bool IsOn(string id) => id switch
    {
        "text" => S.AiTextOn, "speech" => S.AiSpeechOn,
        "vision-watch" => S.AiVisionOn && S.AiWatchOn, "vision-search" => S.AiVisionOn && S.AiIndexRecordings, _ => S.AiOn,
    };
    void SetOn(Settings s, string id, bool on)
    {
        switch (id)
        {
            case "text": s.AiTextOn = on; break;
            case "speech": s.AiSpeechOn = on; break;
            case "vision-watch": s.AiWatchOn = on; if (on) s.AiVisionOn = true; else if (!s.AiIndexRecordings) s.AiVisionOn = false; break;
            case "vision-search": s.AiIndexRecordings = on; if (on) s.AiVisionOn = true; else if (!s.AiWatchOn) s.AiVisionOn = false; break;
        }
    }

    static readonly (string id, string name, string what, string needs)[] List =
    {
        ("basic", "Basic control-room AI", "Usual English and Arabic wall commands, counted answers, incident grouping, counted reports, procedures", "Any controller"),
        ("text", "Text AI", "Free wording, Explain, AI summaries in reports, meeting notes", "16 GB memory; an 8 GB NVIDIA card and 32 GB recommended"),
        ("speech", "Speech AI", "Voice commands, live captions, meeting transcripts", "16 GB memory; a graphics card recommended"),
        ("vision-watch", "Vision: watching the cameras", "Looks at every camera about every " + "N" + " seconds for what you list", "An NVIDIA card with 12 GB or more besides the wall's graphics, or a Hipersign AI computer"),
        ("vision-search", "Vision: searching recordings", "Describes recordings so they can be searched in plain words", "As above"),
    };
    // The order the load guard switches features off in: heaviest first.
    static readonly string[] Heaviest = { "vision-watch", "vision-search", "text", "speech" };

    public List<Feature> Features() => List.Select(f =>
    {
        if (f.id == "basic") return new Feature(f.id, f.name, f.what, f.needs, "good", "Works without any AI model.", S.AiOn, null, true);
        var (r, why) = Rate(f.id);
        var what = f.id == "vision-watch" ? f.what.Replace(" N ", $" {S.AiWatchSec} ") : f.what;
        return new Feature(f.id, f.name, what, f.needs, r, why, IsOn(f.id), S.AiFeatureUntil.TryGetValue(f.id, out var u) ? u : null, false);
    }).ToList();

    /// <summary>Switch one feature. A feature rated slow or needs runs only with confirm and for a number of hours.</summary>
    public string? Set(string id, bool on, bool confirm, int hours, Actor who)
    {
        if (List.All(f => f.id != id) || id == "basic") return "Unknown AI feature.";
        var (r, why) = Rate(id); var s = S;
        if (on && r != "good" && !confirm) return "confirm";
        SetOn(s, id, on);
        if (on && r != "good") s.AiFeatureUntil[id] = DateTime.UtcNow.AddHours(Math.Clamp(hours, 1, 24)); else s.AiFeatureUntil.Remove(id);
        _store.SaveSettings(s); _ai.Kick();
        var name = List.First(f => f.id == id).name;
        _store.Log(who, "AI", on ? r == "good" ? $"{name} switched on" : $"{name} switched on beyond what this PC handles well ({why}); it switches off by itself in {Math.Clamp(hours, 1, 24)} h" : $"{name} switched off", on && r != "good" ? "Warning" : "OK");
        return null;
    }

    /// <summary>"Set up for this PC": on what runs well, off the rest.</summary>
    public List<string> SetUp(Actor who)
    {
        var s = S; var on = new List<string>();
        foreach (var f in List.Where(f => f.id != "basic"))
        {
            var good = Rate(f.id).rating == "good";
            // Vision is switched on only where it has been set up (a model chosen or an AI computer).
            if (f.id.StartsWith("vision") && string.IsNullOrWhiteSpace(s.AiVisionModel) && string.IsNullOrWhiteSpace(s.AiVisionUrl)) good = false;
            SetOn(s, f.id, good); s.AiFeatureUntil.Remove(f.id);
            if (good) on.Add(f.name);
        }
        s.AiOn = true; _store.SaveSettings(s); _ai.Kick();
        _store.Log(who, "AI", "AI features set up for this PC: " + (on.Count == 0 ? "basic control-room AI only" : "basic, " + string.Join(", ", on)));
        return on;
    }

    // ---------- speed test ----------

    public async Task<AiBenchResult> Test(CancellationToken ct)
    {
        var r = new AiBenchResult { At = DateTime.UtcNow }; var notes = new List<string>();
        if (_ai.TextReady)
        {
            var sw = Stopwatch.StartNew();
            var t = await _ai.Chat("Answer in plain English.", "Write about 60 words on why a control room needs a clear video wall.", 160, ct);
            var words = Regex.Matches(t, @"\S+").Count; r.TextWps = Math.Round(words / Math.Max(0.1, sw.Elapsed.TotalSeconds), 1);
        }
        else notes.Add("Text AI not running: switch it on to test it.");
        var sample = Path.Combine(_ai.RuntimeDir, "samples", "jfk.wav");
        if (_ai.SpeechReady && File.Exists(sample))
        {
            var sw = Stopwatch.StartNew(); await _ai.Transcribe(await File.ReadAllBytesAsync(sample, ct), "en", ct: ct); r.SpeechSec = Math.Round(sw.Elapsed.TotalSeconds, 1);
        }
        else notes.Add("Speech AI not running: switch it on to test it.");
        if (_ai.VisionReady)
        {
            var pic = Path.Combine(Updates.AppDir, "console", "brand", "hipersign-mark-192.png");
            byte[]? img = File.Exists(pic) ? await File.ReadAllBytesAsync(pic, ct) : null; var mime = "image/png";
            var cam = _store.Sources.FirstOrDefault(x => x.Type is SourceTypes.Stream or SourceTypes.Hdmi);
            if (cam != null && await _link.SourceSnapshot(cam, 768) is { Jpeg: { Length: > 1000 } j }) { img = j; mime = "image/jpeg"; }
            if (img != null)
            {
                var sw = Stopwatch.StartNew(); await _ai.Look(img, "Describe the picture.", "One sentence.", 60, ct, mime); r.VisionSec = Math.Round(sw.Elapsed.TotalSeconds, 1);
            }
        }
        else notes.Add("Vision AI not running: set it up to test it.");
        r.Notes = string.Join(" ", notes);
        var s = S; s.AiBench = r; _store.SaveSettings(s);
        _store.Log(Actor.System, "AI", $"AI speed test: text {r.TextWps?.ToString() ?? "–"} words/s, speech {r.SpeechSec?.ToString() ?? "–"} s, vision {r.VisionSec?.ToString() ?? "–"} s per picture");
        return r;
    }

    // ---------- time limits and the load guard ----------

    readonly Dictionary<string, DateTime> _since = new();
    double _bestFps;
    DateTime _lastAction = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(15000, ct).ContinueWith(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try { Tick(); } catch (Exception e) { _log.LogWarning("AI features: {Error}", e.Message); }
            await Task.Delay(10000, ct).ContinueWith(_ => { });
        }
    }

    void Tick()
    {
        var s = S; var now = DateTime.UtcNow;
        // 1. Features switched on beyond what this PC handles: off at their time.
        foreach (var (id, until) in s.AiFeatureUntil.ToList())
            if (now >= until && IsOn(id))
            {
                SetOn(s, id, false); s.AiFeatureUntil.Remove(id); _store.SaveSettings(s); _ai.Kick();
                Warn($"{List.First(f => f.id == id).name} switched off: its time on this PC was up (it runs beyond what this hardware handles well).");
            }
            else if (!IsOn(id)) { s.AiFeatureUntil.Remove(id); _store.SaveSettings(s); }

        // 2. The load guard.
        if (!s.AiGuardOn || !s.AiOn) { _since.Clear(); return; }
        var running = Heaviest.Where(IsOn).ToList();
        if (running.Count == 0) { _since.Clear(); return; }
        var h = _health.Now;
        var fps = (double?)_link.Status?["fps"];
        if (fps is double f && f > _bestFps) _bestFps = f;
        var gpuFull = h.Gpus.Any(g => g.MemTotalMb > 0 && g.MemUsedMb / g.MemTotalMb >= 0.97);
        var checks = new (string key, bool bad, int secs, string text)[]
        {
            ("fps", _link.Connected && fps is double fp && _bestFps >= 20 && fp < _bestFps * 0.8, 30, $"the wall dropped to {fps:0} frames a second (normally {_bestFps:0})"),
            ("cpu", h.CpuLoad >= 92, 60, $"the processor stayed {h.CpuLoad:0}% busy"),
            ("mem", h.MemUsedPct >= 93, 60, $"the memory stayed {h.MemUsedPct:0}% full"),
            ("gpu", gpuFull, 60, "the graphics memory stayed full"),
        };
        string? why = null;
        foreach (var (key, bad, secs, text) in checks)
        {
            if (!bad) { _since.Remove(key); continue; }
            _since.TryAdd(key, now);
            if (now - _since[key] >= TimeSpan.FromSeconds(secs)) why ??= text;
        }
        if (why == null || now - _lastAction < TimeSpan.FromSeconds(90)) return;   // one step at a time, then see
        var off = running[0];
        SetOn(s, off, false); s.AiFeatureUntil.Remove(off); _store.SaveSettings(s); _ai.Kick();
        _lastAction = now; _since.Clear();
        Warn($"{List.First(x => x.id == off).name} switched off to protect the wall: {why}. Switch it on again under Control room AI → AI features when the load allows.");
    }

    void Warn(string text)
    {
        Last = new Warning(DateTime.UtcNow, text);
        _store.Log(Actor.System, "AI", text, "Warning");
        try { _alerts.Notify(new Alerts.AlertEvent("AI", "AI load guard", false, text, DateTime.UtcNow)); } catch { }
        _log.LogWarning("{Text}", text);
    }

    public object View() => new { features = Features(), bench = S.AiBench, guard = S.AiGuardOn, warning = Last != null && DateTime.UtcNow - Last.At < TimeSpan.FromHours(12) ? Last : null, hardware = _ai.Hardware() };
    public void Guard(bool on, Actor who) { var s = S; s.AiGuardOn = on; _store.SaveSettings(s); _store.Log(who, "AI", on ? "AI load guard on" : "AI load guard off", on ? "OK" : "Warning"); }
}
