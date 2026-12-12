using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 2: vision. A local vision-language model (Qwen2.5-VL on this controller, or on a
/// separate Hipersign AI computer) looks at the cameras.
/// 1. Watching: every camera, stream and capture input (or the ones chosen) is looked at about once a minute, including
///    those not on the wall. Each look gives a one-line description (kept for search) and checks the watch rules written
///    in plain words ("smoke or fire", "a person in the car park after 22:00"). A finding becomes part of an incident
///    (Control room AI), with the camera suggested for the wall; only rules marked "on the wall at once" act by themselves.
/// 2. Searching: recordings are described every few seconds after they are made; together with the live descriptions they
///    can be searched in plain words ("white truck at gate 2 after 10 pm") and summarised.
/// Descriptions are kept 30 days, small pictures 7 days, findings 90 days, all on this controller.
/// </summary>
public class AiVision : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly EngineLink _link;
    readonly AiWall _wall;
    readonly Recorder _rec;
    readonly ILogger<AiVision> _log;
    public static AiVision? Instance;
    public AiVision(Store store, Ai ai, EngineLink link, AiWall wall, Recorder rec, ILogger<AiVision> log)
    { _store = store; _ai = ai; _link = link; _wall = wall; _rec = rec; _log = log; Instance = this; }

    Settings S => _store.Settings;
    public string Dir => Path.Combine(_ai.Root, "vision");
    string Thumbs => Path.Combine(Dir, "pictures");

    public record Caption(DateTime At, string Src, string Name, string Text, string? Img, string? Rec = null, double Offset = 0);
    public record Finding(string Id, DateTime At, string Src, string Name, string Rule, string RuleText, string What, int Priority, string? Img, bool OnWall);

    readonly Dictionary<string, DateTime> _last = new();
    readonly Dictionary<string, int> _lastSize = new();
    readonly Dictionary<string, DateTime> _seen = new();      // src|rule → last finding (one per 10 minutes)
    readonly LinkedList<Finding> _findings = new();
    public string Status { get; private set; } = "off";
    public int LooksLastHour => _looks.Count(t => t > DateTime.UtcNow.AddHours(-1));
    readonly Queue<DateTime> _looks = new();

    public static readonly AiWatchRule[] Defaults =
    {
        new() { Id = "safety-fire", Text = "smoke or fire", Priority = 3 },
        new() { Id = "safety-person-down", Text = "a person lying on the ground", Priority = 3 },
        new() { Id = "safety-fight", Text = "people fighting", Priority = 3 },
        new() { Id = "safety-crash", Text = "a vehicle crash or a vehicle stopped where it should not be", Priority = 2 },
        new() { Id = "safety-water", Text = "flooding or water on the floor", Priority = 2 },
    };
    public IEnumerable<AiWatchRule> Rules => S.AiWatchRules.Count > 0 ? S.AiWatchRules : Defaults;

    public List<Finding> Findings(int max = 50) { lock (_findings) return _findings.Take(max).ToList(); }
    /// <summary>Findings of the last 10 minutes, for alarm triage.</summary>
    public List<Finding> Active() { lock (_findings) return _findings.Where(f => DateTime.UtcNow - f.At < TimeSpan.FromMinutes(10)).ToList(); }

    /// <summary>Why the vision cannot run now, or null.</summary>
    public string? Blocker()
    {
        if (_wall.Blocker() is { } b) return b;
        if (!S.AiVisionOn) return "Vision is switched off.";
        if (!_ai.VisionReady) return string.IsNullOrWhiteSpace(S.AiVisionUrl) ? "The vision model is not running yet (download it below, or set an AI box)." : $"The AI box at {S.AiVisionUrl} does not answer.";
        return null;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(10000, ct).ContinueWith(_ => { });
        LoadFindings();
        var cleaned = DateTime.MinValue; var indexed = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var block = Blocker();
                Status = block ?? "running";
                if (block == null && S.AiWatchOn) await WatchOne(ct);
                if (block == null && S.AiIndexRecordings && DateTime.UtcNow - indexed > TimeSpan.FromSeconds(30)) { indexed = DateTime.UtcNow; await IndexOne(ct); }
                if (DateTime.UtcNow - cleaned > TimeSpan.FromHours(6)) { cleaned = DateTime.UtcNow; Clean(); }
            }
            catch (Exception e) { _log.LogWarning("Vision: {Error}", e.Message); }
            await Task.Delay(Blocker() == null ? 1000 : 10000, ct).ContinueWith(_ => { });
        }
    }

    // ---------- watching ----------

    List<Source> Watched() => _store.Sources.Where(s => S.AiWatchSources.Count > 0 ? S.AiWatchSources.Contains(s.Id) : s.Type is SourceTypes.Stream or SourceTypes.Hdmi).ToList();

    async Task WatchOne(CancellationToken ct)
    {
        var due = Watched().Where(s => !_last.TryGetValue(s.Id, out var t) || DateTime.UtcNow - t > TimeSpan.FromSeconds(S.AiWatchSec))
                           .OrderBy(s => _last.TryGetValue(s.Id, out var t) ? t : DateTime.MinValue).FirstOrDefault();
        if (due == null) return;
        _last[due.Id] = DateTime.UtcNow;
        var pic = await _link.SourceSnapshot(due, 768);
        if (pic?.Jpeg is not { Length: > 1000 } jpg) return;
        // A picture of almost the same size as the last one, looked at less than five rounds ago, is most likely the same scene.
        if (_lastSize.TryGetValue(due.Id, out var ls) && Math.Abs(ls - jpg.Length) < ls * 0.004 && _seen.Keys.All(k => !k.StartsWith(due.Id + "|"))) { _lastSize[due.Id] = jpg.Length; return; }
        _lastSize[due.Id] = jpg.Length;
        var now = DateTime.Now;
        var rules = Rules.Where(r => r.On && (r.Sources.Count == 0 || r.Sources.Contains(due.Id)) && InHours(r, now)).ToList();
        var list = string.Join("\n", rules.Select((r, i) => $"[{i + 1}] {r.Text}"));
        var answer = await _ai.Look(jpg,
            "You look at one picture from a control-room camera. Report only what you can see. Answer with JSON only.",
            $"Camera: {due.Name}.\n1. Describe the picture in one sentence for search: people (how many), vehicles (type, colour), what is happening, any text you can read.\n" +
            (rules.Count > 0 ? $"2. Which of these can you clearly see now? Only list one if you are sure.\n{list}\n" : "") +
            "Answer: {\"caption\":\"...\",\"found\":[{\"n\":1,\"what\":\"short description\"}]}", 250, ct);
        lock (_looks) { _looks.Enqueue(DateTime.UtcNow); while (_looks.Count > 0 && _looks.Peek() < DateTime.UtcNow.AddHours(-1)) _looks.Dequeue(); }
        var (cap, found) = Parse(answer, rules.Count);
        string? img = null;
        // A small picture every five looks per camera (for search results), and always with a finding.
        if (found.Count > 0 || _looks.Count % 5 == 0) img = SaveThumb(jpg, due.Id, now);
        if (cap.Length > 0) Append(new Caption(now, due.Id, due.Name, cap, img));
        foreach (var (n, what) in found)
        {
            var rule = rules[n - 1]; var key = due.Id + "|" + rule.Id;
            if (_seen.TryGetValue(key, out var t) && DateTime.UtcNow - t < TimeSpan.FromMinutes(10)) continue;
            _seen[key] = DateTime.UtcNow;
            var f = new Finding(Store.NewId("vf"), DateTime.UtcNow, due.Id, due.Name, rule.Id, rule.Text, what, rule.Priority, img ?? SaveThumb(jpg, due.Id, now), rule.OnWall);
            lock (_findings) { _findings.AddFirst(f); while (_findings.Count > 500) _findings.RemoveLast(); }
            SaveFinding(f);
            _store.Log(Actor.System, "AI", $"AI vision on {due.Name}: {what} (looking for: {rule.Text})", rule.Priority >= 3 ? "Warning" : "Info");
            if (rule.OnWall)
            {
                var plan = _wall.Suggest($"AI vision: {what} on {due.Name}", "place", new() { due.Id }, null, "Control-room AI (vision)");
                await _wall.Apply(plan.Id, new Actor("ai-vision", "Control-room AI (vision)", Roles.Operator));
            }
        }
        foreach (var k in _seen.Where(kv => DateTime.UtcNow - kv.Value > TimeSpan.FromMinutes(30)).Select(kv => kv.Key).ToList()) _seen.Remove(k);
    }

    static bool InHours(AiWatchRule r, DateTime now)
    {
        if (!TimeSpan.TryParse(r.From, out var a) || !TimeSpan.TryParse(r.To, out var b)) return true;
        var t = now.TimeOfDay; return a <= b ? t >= a && t < b : t >= a || t < b;
    }

    static (string cap, List<(int n, string what)> found) Parse(string answer, int rules)
    {
        var j = Regex.Match(answer, @"\{[\s\S]*\}").Value; var found = new List<(int, string)>();
        try
        {
            using var d = JsonDocument.Parse(j); var r = d.RootElement;
            var cap = r.TryGetProperty("caption", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()!.Trim() : "";
            if (r.TryGetProperty("found", out var f) && f.ValueKind == JsonValueKind.Array)
                foreach (var x in f.EnumerateArray())
                    if (x.TryGetProperty("n", out var n) && n.TryGetInt32(out var ni) && ni >= 1 && ni <= rules)
                        found.Add((ni, x.TryGetProperty("what", out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()!.Trim() : "seen"));
            return (cap.Length > 300 ? cap[..300] : cap, found.DistinctBy(x => x.Item1).ToList());
        }
        catch { return (Regex.Replace(answer, @"\s+", " ").Trim() is var t && t.Length > 300 ? t[..300] : t, found); }
    }

    // ---------- recordings ----------

    string FootDir => Path.Combine(Dir, "recordings");

    /// <summary>Describes the next finished recording that has not been described yet (newest first), a frame every few seconds.</summary>
    async Task IndexOne(CancellationToken ct)
    {
        if (!File.Exists(AiCaptions.FfmpegPath)) return;
        Directory.CreateDirectory(FootDir);
        var r = _store.Recordings.Where(x => x.State == "done" && x.Ended != null && !File.Exists(Path.Combine(FootDir, x.Id + ".done"))).OrderByDescending(x => x.Started).FirstOrDefault();
        if (r == null) return;
        var name = r.Kind == "source" && r.Src != null ? _store.Sources.FirstOrDefault(s => s.Id == r.Src)?.Name ?? r.Name : r.Name;
        var tmp = Path.Combine(Path.GetTempPath(), "wallpro-ai-" + r.Id); Directory.CreateDirectory(tmp);
        double offset = 0; var every = Math.Clamp(S.AiIndexEverySec, 2, 120);
        try
        {
            foreach (var f in _rec.Files(r))
            {
                foreach (var old in Directory.GetFiles(tmp)) File.Delete(old);
                var psi = new ProcessStartInfo(AiCaptions.FfmpegPath, $"-hide_banner -nostdin -i \"{f.FullName}\" -vf fps=1/{every},scale=640:-2 -q:v 6 \"{Path.Combine(tmp, "%05d.jpg")}\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                using var p = Process.Start(psi)!;
                var err = await p.StandardError.ReadToEndAsync(ct); await p.WaitForExitAsync(ct);
                var dm = Regex.Match(err, @"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)");
                var dur = dm.Success ? int.Parse(dm.Groups[1].Value) * 3600 + int.Parse(dm.Groups[2].Value) * 60 + double.Parse(dm.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
                foreach (var (img, i) in Directory.GetFiles(tmp, "*.jpg").OrderBy(x => x).Select((x, i) => (x, i)))
                {
                    if (ct.IsCancellationRequested || Blocker() != null) return;   // carries on later from the start of this recording
                    var t = offset + i * every; var jpg = await File.ReadAllBytesAsync(img, ct);
                    var cap = await _ai.Look(jpg, "You describe one frame of a control-room recording for search. One sentence: people (how many), vehicles (type, colour), what is happening, any readable text.", $"Recording: {name}.", 120, ct);
                    cap = Regex.Replace(cap, @"\s+", " ").Trim(); if (cap.Length > 300) cap = cap[..300];
                    var at = r.Started.ToLocalTime().AddSeconds(t);
                    Append(new Caption(at, r.Src ?? r.Wall, name, cap, SaveThumb(jpg, "rec-" + r.Id, at), r.Id, t));
                }
                offset += dur > 0 ? dur : Directory.GetFiles(tmp, "*.jpg").Length * every;
            }
            File.WriteAllText(Path.Combine(FootDir, r.Id + ".done"), DateTime.UtcNow.ToString("o"));
            _store.Log(Actor.System, "AI", $"Recording described for search: {r.Name}");
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }

    // ---------- the descriptions kept ----------

    readonly object _io = new();
    void Append(Caption c)
    {
        lock (_io)
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, $"{c.At:yyyy-MM-dd}.jsonl"), JsonSerializer.Serialize(c, Json.Opts) + "\n");
        }
    }
    string SaveThumb(byte[] jpg, string src, DateTime at)
    {
        Directory.CreateDirectory(Thumbs);
        var n = $"{at:yyyyMMdd-HHmmss}-{Regex.Replace(src, "[^a-zA-Z0-9-]", "")}.jpg";
        try { File.WriteAllBytes(Path.Combine(Thumbs, n), jpg); } catch { }
        return n;
    }
    public string? Picture(string name) => Regex.IsMatch(name, @"^\d{8}-\d{6}-[a-zA-Z0-9-]+\.jpg$") && File.Exists(Path.Combine(Thumbs, name)) ? Path.Combine(Thumbs, name) : null;

    void SaveFinding(Finding f) { lock (_io) { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, "findings.jsonl"), JsonSerializer.Serialize(f, Json.Opts) + "\n"); } }
    void LoadFindings()
    {
        try
        {
            var p = Path.Combine(Dir, "findings.jsonl"); if (!File.Exists(p)) return;
            foreach (var l in File.ReadLines(p).TakeLast(500)) if (JsonSerializer.Deserialize<Finding>(l, Json.Opts) is { } f) lock (_findings) _findings.AddFirst(f);
        }
        catch { }
    }
    void Clean()
    {
        try
        {
            if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, "????-??-??.jsonl")) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-30)) File.Delete(f);
            if (Directory.Exists(Thumbs)) foreach (var f in Directory.GetFiles(Thumbs, "*.jpg"))
                    if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-7) && !Findings(500).Any(x => x.Img == Path.GetFileName(f))) File.Delete(f);
        }
        catch { }
    }

    IEnumerable<Caption> Captions(DateTime from, DateTime to)
    {
        if (!Directory.Exists(Dir)) yield break;
        for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
        {
            var p = Path.Combine(Dir, $"{d:yyyy-MM-dd}.jsonl"); if (!File.Exists(p)) continue;
            List<string> lines; lock (_io) lines = File.ReadAllLines(p).ToList();
            foreach (var l in lines)
            {
                Caption? c = null; try { c = JsonSerializer.Deserialize<Caption>(l, Json.Opts); } catch { }
                if (c != null && c.At >= from && c.At <= to) yield return c;
            }
        }
    }

    // ---------- search ----------

    public record Hit(DateTime At, string Src, string Name, string Text, string? Img, string? Rec, double Offset, double Score);
    public record SearchResult(string Period, List<Hit> Hits, string? Summary, bool Model);

    static readonly HashSet<string> Stop = new() { "the", "a", "an", "at", "on", "in", "of", "and", "or", "to", "with", "from", "show", "find", "me", "any", "was", "were", "is", "are", "there", "when", "did", "camera", "cameras", "after", "before", "between", "pm", "am", "today", "yesterday", "last", "this", "week", "night", "morning", "evening", "hour", "hours", "day", "days", "around", "near", "who", "what", "where", "all", "every", "summarise", "summarize", "summary" };
    static readonly Dictionary<string, string[]> Same = new()
    {
        ["truck"] = new[] { "lorry", "pickup", "van" }, ["car"] = new[] { "vehicle", "sedan", "suv" }, ["vehicle"] = new[] { "car", "truck", "van", "bus", "motorcycle" },
        ["person"] = new[] { "man", "woman", "people", "pedestrian", "someone" }, ["people"] = new[] { "person", "persons", "men", "women", "crowd", "group" },
        ["bike"] = new[] { "bicycle", "motorcycle", "motorbike" }, ["fire"] = new[] { "smoke", "flames" },
    };

    /// <summary>Plain-word search over what the cameras and recordings showed, with an optional summary.</summary>
    public async Task<SearchResult> Search(string q, bool summarise, CancellationToken ct)
    {
        if (_wall.Blocker() is { } b) throw new Exception(b);
        q = AiWall.Normal(q).Trim(); if (q.Length == 0) throw new Exception("Type what to look for.");
        var ar = AiWall.IsArabic(q); var en = ar ? ArObjects(AiWall.ArabicToEnglish(q)) : q;
        var (from, to, label) = AiAsk.Period(q, DateTime.Now);
        var (h0, h1) = Hours(en);
        var srcs = _wall.MatchSources(AiWall.Low(en)); var srcNames = srcs.Select(id => _store.Sources.First(s => s.Id == id).Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var words = Regex.Matches(en.ToLowerInvariant(), @"\p{L}{3,}").Select(m => m.Value).Where(w => !Stop.Contains(w) && !srcNames.Any(n => n.ToLowerInvariant().Contains(w))).Distinct().ToList();
        var pool = Captions(from, to).Where(c => (srcs.Count == 0 || srcs.Contains(c.Src) || srcNames.Contains(c.Name)) && InHourRange(c.At, h0, h1)).ToList();
        double Score(Caption c)
        {
            var t = " " + c.Text.ToLowerInvariant() + " "; double sc = 0;
            foreach (var w in words)
            {
                var stem = w.Length > 5 ? w[..5] : w;
                if (t.Contains(" " + w)) sc += 2; else if (t.Contains(stem)) sc += 1.2;
                else if (Same.TryGetValue(w, out var alt) && alt.Any(a => t.Contains(" " + a))) sc += 1;
            }
            return words.Count == 0 ? 1 : sc / words.Count;
        }
        var hits = pool.Select(c => (c, s: Score(c))).Where(x => x.s >= (words.Count == 0 ? 0 : 0.6)).OrderByDescending(x => x.s).ThenByDescending(x => x.c.At).Take(60)
                       .Select(x => new Hit(x.c.At, x.c.Src, x.c.Name, x.c.Text, x.c.Img, x.c.Rec, x.c.Offset, Math.Round(x.s, 2))).ToList();
        var model = false; string? summary = null;
        if (_ai.TextReady && hits.Count > 1 && words.Count > 0)
            try
            {
                var top = hits.Take(30).ToList();
                var ans = await _ai.Chat("You pick which camera descriptions match a control-room operator's search. Answer with the numbers of the matching lines only, comma-separated, best first, or \"none\".",
                    $"Search: {q}\n" + string.Join("\n", top.Select((h, i) => $"{i + 1}. {h.At:ddd HH:mm} {h.Name}: {h.Text}")), 120, ct);
                var picked = Regex.Matches(ans, @"\d+").Select(m => int.Parse(m.Value)).Where(n => n >= 1 && n <= top.Count).Distinct().ToList();
                if (picked.Count > 0 || ans.Contains("none", StringComparison.OrdinalIgnoreCase)) { hits = picked.Select(n => top[n - 1]).ToList(); model = true; }
            }
            catch (Exception e) { _log.LogDebug("Vision search ranking: {Error}", e.Message); }
        if (summarise && _ai.TextReady && pool.Count > 0)
        {
            var lines = (words.Count > 0 ? hits.Select(h => new Caption(h.At, h.Src, h.Name, h.Text, h.Img)) : pool).OrderBy(c => c.At).TakeLast(200);
            summary = (await _ai.Chat("You summarise what control-room cameras showed, from their descriptions. Three to five short sentences with times. Only what the descriptions say. " + (ar ? "Answer in Arabic." : "Answer in English."),
                $"Question: {q}\nPeriod: {label}\n" + string.Join("\n", lines.Select(c => $"{c.At:ddd HH:mm} {c.Name}: {c.Text}")), 400, ct)).Trim();
        }
        return new SearchResult(label + (h0 != null ? $", {h0:hh\\:mm}–{h1:hh\\:mm}" : ""), hits.Take(40).ToList(), summary, model);
    }

    /// <summary>The descriptions are in English: common Arabic words for what cameras show.</summary>
    static string ArObjects(string t)
    {
        var map = new Dictionary<string, string>
        {
            ["شاحنة"] = "truck", ["الشاحنة"] = "truck", ["سيارة"] = "car", ["السيارة"] = "car", ["سيارات"] = "cars", ["حافلة"] = "bus", ["باص"] = "bus", ["دراجة"] = "bike", ["فان"] = "van",
            ["شخص"] = "person", ["أشخاص"] = "people", ["اشخاص"] = "people", ["ناس"] = "people", ["رجل"] = "man", ["امرأة"] = "woman", ["طفل"] = "child",
            ["أبيض"] = "white", ["ابيض"] = "white", ["بيضاء"] = "white", ["أسود"] = "black", ["اسود"] = "black", ["سوداء"] = "black", ["أحمر"] = "red", ["احمر"] = "red", ["حمراء"] = "red",
            ["أزرق"] = "blue", ["زرقاء"] = "blue", ["أخضر"] = "green", ["رمادي"] = "grey", ["فضي"] = "silver",
            ["دخان"] = "smoke", ["نار"] = "fire", ["حريق"] = "fire", ["ماء"] = "water", ["بوابة"] = "gate", ["البوابة"] = "gate", ["موقف"] = "car park", ["المدخل"] = "entrance", ["مدخل"] = "entrance",
        };
        return string.Join(' ', t.Split(' ').Select(w => map.TryGetValue(w, out var e) ? e : w.StartsWith("ال") && map.TryGetValue(w[2..], out e) ? e : w));
    }

    /// <summary>"after 10 pm", "before 6 am", "between 8 and 10 pm", "بعد الساعة ١٠ مساء".</summary>
    static (TimeSpan? from, TimeSpan? to) Hours(string q)
    {
        var t = q.ToLowerInvariant();
        TimeSpan H(string h, string? m, string? ap) { var x = int.Parse(h) % 24; if (ap is "pm" or "مساء" && x < 12) x += 12; if (ap is "am" or "صباحا" && x == 12) x = 0; return new TimeSpan(x, m != null ? int.Parse(m) : 0, 0); }
        var b = Regex.Match(t, @"between (\d{1,2})(?::(\d\d))? ?(am|pm)? and (\d{1,2})(?::(\d\d))? ?(am|pm)?");
        if (b.Success) { var ap = b.Groups[6].Success ? b.Groups[6].Value : null; return (H(b.Groups[1].Value, b.Groups[2].Success ? b.Groups[2].Value : null, b.Groups[3].Success ? b.Groups[3].Value : ap), H(b.Groups[4].Value, b.Groups[5].Success ? b.Groups[5].Value : null, ap)); }
        var a = Regex.Match(t, @"(?:after|since|بعد(?: الساعة)?) (\d{1,2})(?::(\d\d))? ?(am|pm|مساء|صباحا)?");
        if (a.Success) return (H(a.Groups[1].Value, a.Groups[2].Success ? a.Groups[2].Value : null, a.Groups[3].Success ? a.Groups[3].Value : null), new TimeSpan(23, 59, 59));
        var c = Regex.Match(t, @"(?:before|until|قبل(?: الساعة)?) (\d{1,2})(?::(\d\d))? ?(am|pm|مساء|صباحا)?");
        if (c.Success) return (TimeSpan.Zero, H(c.Groups[1].Value, c.Groups[2].Success ? c.Groups[2].Value : null, c.Groups[3].Success ? c.Groups[3].Value : null));
        if (t.Contains("night") || t.Contains("الليل")) return (new TimeSpan(20, 0, 0), new TimeSpan(6, 0, 0));
        return (null, null);
    }
    static bool InHourRange(DateTime at, TimeSpan? a, TimeSpan? b)
    {
        if (a == null || b == null) return true;
        var t = at.TimeOfDay; return a <= b ? t >= a && t <= b : t >= a || t <= b;
    }

    public object View() => new
    {
        status = Blocker() ?? "running", on = S.AiVisionOn, watching = S.AiWatchOn, where = string.IsNullOrWhiteSpace(S.AiVisionUrl) ? "this controller" : "AI box " + S.AiVisionUrl,
        watched = Watched().Count, everySec = S.AiWatchSec, looksLastHour = LooksLastHour, rules = Rules, defaults = S.AiWatchRules.Count == 0,
        findings = Findings(30), needs = Ai.VisionNeeds,
        capacity = Capacity(),
        recordings = new { on = S.AiIndexRecordings, done = Directory.Exists(FootDir) ? Directory.GetFiles(FootDir, "*.done").Length : 0, waiting = _store.Recordings.Count(x => x.State == "done" && !File.Exists(Path.Combine(FootDir, x.Id + ".done"))) },
    };

    /// <summary>A rough check of the hardware for phase 2, shown with the requirements.</summary>
    object Capacity()
    {
        var hw = _ai.Hardware(); var box = !string.IsNullOrWhiteSpace(S.AiVisionUrl);
        var cams = Watched().Count; var perMin = 60.0 / Math.Max(10, S.AiWatchSec) * cams;
        string? warn = box ? null
            : hw.Kind != "card" || hw.GpuMemGb < 7.5 ? "This controller has no graphics card strong enough for vision AI. Use a separate Hipersign AI computer, or a card with 12 GB or more."
            : hw.GpuMemGb < 11.5 ? $"This controller's card has {hw.GpuMemGb} GB: use the smaller vision model (3B) and watch at most about 15 cameras a minute, or add a Hipersign AI computer."
            : hw.MemGb < 31 ? "This controller has less than 32 GB of memory: the vision AI may slow the wall down. 32 GB or more is needed."
            : perMin > 30 ? $"Watching {cams} cameras every {S.AiWatchSec} s is about {perMin:0} looks a minute, more than one card does well (about 30): watch less often, or add a Hipersign AI computer."
            : null;
        return new { graphics = hw.Graphics, gpuGb = hw.GpuMemGb, memGb = hw.MemGb, box, looksPerMinute = Math.Round(perMin, 1), warn };
    }
}
