using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 1, step 1: typed and spoken commands for the video wall, in English and Arabic.
/// "Show cameras 12 to 16 on the left half", "SCADA full wall", "recall night shift", "clear the right side", "go back".
/// Decision support only: every command becomes a plan that the operator applies (Apply in the console, or "Wall Pro,
/// confirm" by voice); nothing changes the wall by itself. English is understood directly; Arabic and other wordings go
/// to the private text model with the controller's own layout and source names.
/// A placed command never changes a saved layout: it works on "AI view (wall)", a copy of what is on the wall, and
/// "go back" recalls the layout that was there before.
/// </summary>
public class AiWall
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Licence _licence;
    readonly WallOwners _owners;
    readonly ScreenControl _screens;
    readonly ILogger<AiWall> _log;
    public static AiWall? Instance;

    public AiWall(Store store, Ai ai, Licence licence, WallOwners owners, ScreenControl screens, ILogger<AiWall> log)
    { _store = store; _ai = ai; _licence = licence; _owners = owners; _screens = screens; _log = log; Instance = this; }

    /// <summary>What the command means, before it is checked against this controller.</summary>
    public record Intent(string Action, string? Layout = null, List<string>? Sources = null, string? Region = null, string? Wall = null, bool On = true);
    /// <summary>A checked plan, waiting for the operator.</summary>
    public record Plan(string Id, string Said, string Action, string Summary, string WallId, string? LayoutId, List<string> SourceIds, double[]? Rect, bool On, string Lang, DateTime At, string By);
    public record Done(DateTime At, string Said, string Summary, string Result, string By);

    readonly Dictionary<string, Plan> _pending = new();
    readonly LinkedList<Done> _recent = new();
    readonly Dictionary<string, string> _before = new();   // wall → the layout before the AI view
    string? _voicePlan;

    public IEnumerable<Done> Recent { get { lock (_recent) return _recent.ToList(); } }
    public Plan? VoicePending { get { lock (_pending) return _voicePlan != null && _pending.TryGetValue(_voicePlan, out var p) ? p : null; } }

    /// <summary>Why commands cannot be used now, or null. English works without the AI pack; Arabic and other wordings need the text model.</summary>
    public string? Blocker()
    {
        if (!_store.Settings.AiOn) return "The private AI is switched off (Settings, at the bottom of this page).";
        var lic = _licence.Ai(); return lic.Allowed ? null : lic.Message;
    }

    // ---------- understanding ----------

    static readonly string ArabicDigits = "٠١٢٣٤٥٦٧٨٩", PersianDigits = "۰۱۲۳۴۵۶۷۸۹";
    public static string Normal(string t)
    {
        var sb = new StringBuilder(t.Length);
        foreach (var ch in t)
        {
            var i = ArabicDigits.IndexOf(ch); if (i < 0) i = PersianDigits.IndexOf(ch);
            sb.Append(i >= 0 ? (char)('0' + i) : ch);
        }
        return sb.ToString().Trim();
    }
    public static bool IsArabic(string t) => t.Any(c => c >= '؀' && c <= 'ۿ');
    public static string Low(string t) => " " + Regex.Replace(t.ToLowerInvariant(), @"[^\p{L}\p{N}\-]+", " ").Trim() + " ";

    /// <summary>English: the usual control-room wordings. Null when it is not clearly one of them.</summary>
    public Intent? English(string text)
    {
        var t = Low(text);
        bool Has(string w) => t.Contains(" " + w + " ");
        if (Regex.IsMatch(t, @" (go back|undo|previous layout|back to (the )?previous) ")) return new Intent("back");
        if (Has("tour")) return Has("stop") || Has("end") || Has("off") ? new Intent("tour", On: false) : Has("start") || Has("run") || Has("on") ? new Intent("tour") : null;
        if ((Has("screens") || Has("displays") || Has("monitors")) && (Has("on") || Has("off")) && (Has("turn") || Has("switch") || Has("power") || t.Trim().Split(' ').Length <= 3))
            return new Intent("screens", On: !Has("off"));
        var region = Region(t);
        if (Has("clear") || Has("empty")) return new Intent("clear", Region: region ?? "full");
        // A layout named in so many words ("recall layout night shift", "load night shift").
        var lay = MatchLayout(t);
        var srcs = MatchSources(t);
        if (lay != null && (srcs.Count == 0 || Has("layout") || Has("recall") || Has("load"))) return new Intent("recall", Layout: lay);
        if (srcs.Count > 0) return new Intent("place", Sources: srcs, Region: region ?? "full");
        return null;
    }

    static string? Region(string t)
    {
        bool Has(string w) => t.Contains(" " + w + " ");
        var d = Regex.Match(t, @" (?:display|screen|monitor|panel|cube)s? (?:number )?(\d{1,2})(?: (?:to|-|through|and) (\d{1,2}))? ");
        if (d.Success) return d.Groups[2].Success ? $"display:{d.Groups[1].Value}-{d.Groups[2].Value}" : $"display:{d.Groups[1].Value}";
        if (Has("full") || Has("whole") || Has("entire") || Has("everywhere")) return "full";
        var top = Has("top") || Has("upper"); var bottom = Has("bottom") || Has("lower"); var left = Has("left"); var right = Has("right");
        if (top && left) return "top-left"; if (top && right) return "top-right"; if (bottom && left) return "bottom-left"; if (bottom && right) return "bottom-right";
        if (left) return "left"; if (right) return "right"; if (top) return "top"; if (bottom) return "bottom";
        if (Has("centre") || Has("center") || Has("middle")) return "centre";
        return null;
    }

    string? MatchLayout(string t)
    {
        foreach (var l in _store.Layouts.Where(l => !l.Id.StartsWith("L-ai-")).OrderByDescending(l => l.Name.Length))
        {
            var n = Low(l.Name).Trim(); if (n.Length >= 3 && t.Contains(" " + n + " ")) return l.Id;
        }
        return null;
    }

    static readonly Regex Kind = new(@" (cameras?|cams?|cctv|inputs?|hdmi|pcs?|computers?|streams?|sources?|webs?|pages?|channels?) ((?:\d{1,4}(?: ?(?:-|to|through|and|,) ?)?)+)", RegexOptions.Compiled);

    /// <summary>Sources named in the text: whole names ("SCADA", "Main entrance"), or a kind with numbers ("cameras 12 to 16", "camera 3 and 5").</summary>
    public List<string> MatchSources(string t)
    {
        var found = new List<string>();
        var srcs = _store.Sources.Where(s => !s.Id.StartsWith("r-") && !s.Id.StartsWith("p-")).ToList();
        foreach (Match m in Kind.Matches(t))
        {
            var kind = m.Groups[1].Value.TrimEnd('s'); var nums = Numbers(m.Groups[2].Value);
            if (nums.Count == 0) continue;
            var stem = kind is "cam" or "cctv" ? "camera" : kind is "computer" ? "pc" : kind is "page" ? "web" : kind;
            foreach (var n in nums)
            {
                var hit = srcs.FirstOrDefault(s => NameHas(s.Name, stem) && LastNumber(s.Name) == n)
                          ?? (stem == "camera" ? srcs.FirstOrDefault(s => (s.Type is "stream" or "onvif") && LastNumber(s.Name) == n) : null)
                          ?? (stem is "source" or "channel" ? srcs.FirstOrDefault(s => LastNumber(s.Name) == n) : null);
                if (hit != null && !found.Contains(hit.Id)) found.Add(hit.Id);
            }
        }
        if (found.Count > 0) return found;
        foreach (var s in srcs.OrderByDescending(s => s.Name.Length))
        {
            var n = Low(s.Name).Trim(); if (n.Length < 3) continue;
            if (t.Contains(" " + n + " ") && !found.Any(f => Low(_store.Sources.First(x => x.Id == f).Name).Contains(" " + n + " "))) found.Add(s.Id);
        }
        return found;
    }
    static bool NameHas(string name, string stem) => Low(name).Contains(" " + stem);
    static int? LastNumber(string name) => Regex.Matches(Normal(name), @"\d+") is { Count: > 0 } ms && int.TryParse(ms[^1].Value, out var n) ? n : null;
    static List<int> Numbers(string s)
    {
        var res = new List<int>();
        foreach (Match m in Regex.Matches(s, @"(\d+)(?: ?(?:-|to|through) ?(\d+))?"))
        {
            var a = int.Parse(m.Groups[1].Value); var b = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : a;
            if (b < a || b - a > 63) b = a;
            for (var i = a; i <= b; i++) if (!res.Contains(i)) res.Add(i);
        }
        return res;
    }

    /// <summary>Common Arabic command words in English, so the usual Arabic commands work without the text model
    /// ("اعرض الكاميرات ١٢ إلى ١٦ على اليسار" → "show cameras 12 to 16 on left"). Names stay as they are.</summary>
    static readonly Dictionary<string, string> ArWords = new()
    {
        ["كاميرا"] = "camera", ["كاميرات"] = "cameras", ["كام"] = "camera", ["إلى"] = "to", ["الى"] = "to", ["حتى"] = "to", ["لغاية"] = "to",
        ["يسار"] = "left", ["اليسار"] = "left", ["يسرى"] = "left", ["اليسرى"] = "left", ["الأيسر"] = "left", ["ايسر"] = "left", ["الايسر"] = "left",
        ["يمين"] = "right", ["اليمين"] = "right", ["يمنى"] = "right", ["اليمنى"] = "right", ["الأيمن"] = "right", ["الايمن"] = "right",
        ["أعلى"] = "top", ["اعلى"] = "top", ["الأعلى"] = "top", ["العلوي"] = "top", ["العلوية"] = "top", ["فوق"] = "top",
        ["أسفل"] = "bottom", ["اسفل"] = "bottom", ["الأسفل"] = "bottom", ["السفلي"] = "bottom", ["السفلية"] = "bottom", ["تحت"] = "bottom",
        ["كامل"] = "full", ["كاملة"] = "full", ["بالكامل"] = "full", ["كل"] = "whole", ["الوسط"] = "middle", ["وسط"] = "middle",
        ["شاشة"] = "display", ["الشاشة"] = "display", ["شاشات"] = "displays", ["الشاشات"] = "screens", ["الجدار"] = "wall", ["جدار"] = "wall",
        ["امسح"] = "clear", ["مسح"] = "clear", ["أفرغ"] = "clear", ["افرغ"] = "clear", ["فرغ"] = "clear",
        ["استدع"] = "recall", ["استدعي"] = "recall", ["استدعاء"] = "recall", ["حمل"] = "load", ["تخطيط"] = "layout", ["التخطيط"] = "layout",
        ["ارجع"] = "go back", ["رجوع"] = "go back", ["تراجع"] = "undo", ["السابق"] = "previous",
        ["جولة"] = "tour", ["الجولة"] = "tour", ["ابدأ"] = "start", ["ابدا"] = "start", ["أوقف"] = "stop", ["اوقف"] = "stop", ["أوقف"] = "stop",
        ["شغل"] = "turn on", ["تشغيل"] = "turn on", ["أطفئ"] = "turn off", ["اطفئ"] = "turn off", ["إطفاء"] = "turn off", ["اطفاء"] = "turn off",
        ["اعرض"] = "show", ["أعرض"] = "show", ["عرض"] = "show", ["أظهر"] = "show", ["اظهر"] = "show", ["ضع"] = "show",
        ["و"] = "and", ["على"] = "on", ["في"] = "on",
    };
    public static string ArabicToEnglish(string t) => string.Join(' ', Regex.Split(t, @"\s+").Select(w =>
    {
        var x = w.Trim('،', ',', '.', '؟', '?', '!');
        if (ArWords.TryGetValue(x, out var e)) return e;
        if (x.Length > 2 && x.StartsWith("و") && ArWords.TryGetValue(x[1..], out e)) return "and " + e;   // "واليسار"
        if (x.Length > 3 && x.StartsWith("ال") && ArWords.TryGetValue(x[2..], out e)) return e;
        return x;
    }));

    /// <summary>Arabic and other wordings: the private text model, given this controller's layout and source names.</summary>
    async Task<Intent?> Model(string text, CancellationToken ct)
    {
        if (!_ai.TextReady) return null;
        var lays = string.Join("; ", _store.Layouts.Where(l => !l.Id.StartsWith("L-ai-")).Select(l => l.Name).Take(80));
        var srcs = string.Join("; ", _store.Sources.Where(s => !s.Id.StartsWith("r-") && !s.Id.StartsWith("p-")).Select(s => s.Name).Take(200));
        var walls = string.Join("; ", _store.Walls.Select(w => w.Name));
        var sys = "You turn a control-room operator's command (English or Arabic) about a video wall into JSON. Answer with JSON only:\n" +
                  "{\"action\":\"recall|place|clear|screens|tour|back|none\",\"layout\":\"<exact layout name>\",\"sources\":[\"<exact source name>\"],\"region\":\"full|left|right|top|bottom|top-left|top-right|bottom-left|bottom-right|centre|display:N|display:N-M\",\"wall\":\"<wall name or empty>\",\"on\":true}\n" +
                  "recall = put a saved layout on the wall. place = show sources in a part of the wall. clear = empty a part. screens = switch screens on/off. tour = start/stop the layout tour. back = go back to the previous layout.\n" +
                  "Use only names from these lists, copied exactly. Arabic words: يسار left, يمين right, أعلى top, أسفل bottom, الشاشة كاملة or كامل الجدار full, كاميرا camera, اعرض show, استدع recall, امسح clear, شغل on, أطفئ off, ارجع back.\n" +
                  $"Layouts: {lays}\nSources: {srcs}\nWalls: {walls}";
        string answer;
        try { answer = await _ai.Chat(sys, text, 200, ct); } catch (Exception e) { _log.LogWarning(e, "AI wall model"); return null; }
        var j = Regex.Match(answer, @"\{[\s\S]*\}").Value;
        try
        {
            using var doc = JsonDocument.Parse(j); var r = doc.RootElement;
            string? S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()!.Length > 0 ? v.GetString() : null;
            var act = S("action") ?? "none"; if (act == "none") return null;
            var names = r.TryGetProperty("sources", out var sv) && sv.ValueKind == JsonValueKind.Array ? sv.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new();
            var ids = names.Select(n => _store.Sources.FirstOrDefault(s => s.Name.Equals(n, StringComparison.OrdinalIgnoreCase))?.Id).Where(x => x != null).Select(x => x!).Distinct().ToList();
            var lay = S("layout") is { } ln ? _store.Layouts.FirstOrDefault(l => l.Name.Equals(ln, StringComparison.OrdinalIgnoreCase))?.Id : null;
            return new Intent(act, lay, ids, S("region"), S("wall"), !r.TryGetProperty("on", out var on) || on.ValueKind != JsonValueKind.False);
        }
        catch { return null; }
    }

    // ---------- planning ----------

    /// <summary>A typed or spoken command → a plan for the operator to apply, or the reason it cannot be one.</summary>
    public async Task<(Plan? plan, string? error)> Ask(string said, Actor who, string? wallId = null, CancellationToken ct = default)
    {
        if (Blocker() is { } b) return (null, b);
        said = Normal(said);
        if (said.Length == 0) return (null, "Type or say a command.");
        if (said.Length > 400) said = said[..400];
        var arabic = IsArabic(said);
        var intent = English(arabic ? ArabicToEnglish(said) : said) ?? await Model(said, ct);
        if (intent == null)
            return (null, _ai.TextReady ? "Sorry, that is not a wall command I know. Try \"show cameras 1 to 4 on the left half\" or \"recall <layout>\"."
                                        : arabic ? "Arabic commands need the AI text model: start it under Settings on this page." : "Sorry, I did not understand. Try \"show cameras 1 to 4 on the left half\" or \"recall <layout>\".");
        var wall = (intent.Wall is { } wn ? _store.Walls.FirstOrDefault(w => w.Name.Equals(wn, StringComparison.OrdinalIgnoreCase)) : null) ?? _store.WallById(wallId);
        if (!who.CanWall(wall.Id)) return (null, "You may not use this wall.");
        string summary; string? layId = null; var srcIds = new List<string>(); double[]? rect = null;
        switch (intent.Action)
        {
            case "recall":
                var lay = _store.Layouts.FirstOrDefault(l => l.Id == intent.Layout);
                if (lay == null) return (null, "No layout by that name.");
                if (!who.CanLayout(lay.Id)) return (null, $"You may not use the layout {lay.Name}.");
                wall = _store.WallById(lay.WallId); layId = lay.Id;
                summary = $"Recall the layout \"{lay.Name}\" on {wall.Name}"; break;
            case "place":
                srcIds = (intent.Sources ?? new()).Where(id => _store.Sources.Any(s => s.Id == id)).Take(64).ToList();
                if (srcIds.Count == 0) return (null, "No sources by those names or numbers.");
                if (srcIds.FirstOrDefault(id => !who.CanSource(id)) is { } no) return (null, $"You may not use {_store.Sources.First(s => s.Id == no).Name}.");
                rect = Rect(wall, intent.Region ?? "full"); if (rect == null) return (null, "That part of the wall does not exist.");
                summary = $"Show {Names(srcIds)} on {Where(wall, intent.Region ?? "full")} of {wall.Name}"; break;
            case "clear":
                rect = Rect(wall, intent.Region ?? "full"); if (rect == null) return (null, "That part of the wall does not exist.");
                summary = $"Clear {Where(wall, intent.Region ?? "full")} of {wall.Name}"; break;
            case "screens":
                if (_store.Screens.Count == 0) return (null, "No screens are set up to switch (Displays → Screen power).");
                summary = intent.On ? "Switch the screens on" : "Switch the screens off"; break;
            case "tour":
                summary = intent.On ? "Start the layout tour" : "Stop the layout tour"; break;
            case "back":
                if (!_before.TryGetValue(wall.Id, out var prev) || _store.Layouts.FirstOrDefault(l => l.Id == prev) is not { } pl) return (null, "There is no earlier layout to go back to.");
                layId = pl.Id; summary = $"Go back to \"{pl.Name}\" on {wall.Name}"; break;
            default: return (null, "Sorry, I did not understand.");
        }
        var plan = new Plan(Store.NewId("aiw"), said, intent.Action, summary, wall.Id, layId, srcIds, rect, intent.On, arabic ? "ar" : "en", DateTime.UtcNow, who.Name);
        lock (_pending)
        {
            foreach (var old in _pending.Where(kv => DateTime.UtcNow - kv.Value.At > TimeSpan.FromMinutes(5)).Select(kv => kv.Key).ToList()) _pending.Remove(old);
            _pending[plan.Id] = plan;
        }
        return (plan, null);
    }

    /// <summary>Step 3 (alarm triage): a suggestion made by the AI itself, waiting for the operator like a typed one.</summary>
    public Plan Suggest(string said, string action, List<string> srcIds, string? layoutId, string by, string? wallId = null)
    {
        var wall = _store.WallById(layoutId != null ? _store.Layouts.FirstOrDefault(l => l.Id == layoutId)?.WallId : wallId);
        var summary = action == "recall" ? $"Recall the layout \"{_store.Layouts.First(l => l.Id == layoutId).Name}\" on {wall.Name}" : $"Show {Names(srcIds)} on the whole of {wall.Name}";
        var plan = new Plan(Store.NewId("aiw"), said, action, summary, wall.Id, layoutId, srcIds, action == "place" ? Rect(wall, "full") : null, true, "en", DateTime.UtcNow, by);
        lock (_pending) _pending[plan.Id] = plan;
        return plan;
    }

    string Names(List<string> ids)
    {
        var n = ids.Select(id => _store.Sources.First(s => s.Id == id).Name).ToList();
        return n.Count <= 4 ? string.Join(", ", n) : $"{string.Join(", ", n.Take(3))} and {n.Count - 3} more";
    }
    static string Where(Wall w, string region) => region switch
    {
        "full" => "the whole wall", "centre" => "the middle",
        _ when region.StartsWith("display:") => region[8..].Contains('-') ? $"displays {region[8..].Replace("-", " to ")}" : $"display {region[8..]}",
        _ => $"the {region.Replace("-", " ")} {(region.Contains('-') ? "quarter" : "half")}",
    };

    /// <summary>The part of the wall, in wall pixels [x, y, w, h].</summary>
    static double[]? Rect(Wall w, string region)
    {
        double W = w.Width, H = w.Height;
        if (region.StartsWith("display:"))
        {
            var p = region[8..].Split('-'); if (!int.TryParse(p[0], out var a)) return null;
            var b = p.Length > 1 && int.TryParse(p[1], out var bb) ? bb : a; var cells = w.Cols * w.Rows;
            if (a < 1 || b > cells || b < a) return null;
            int c0 = int.MaxValue, r0 = int.MaxValue, c1 = -1, r1 = -1;
            for (var i = a - 1; i < b; i++) { var c = i % w.Cols; var r = i / w.Cols; c0 = Math.Min(c0, c); r0 = Math.Min(r0, r); c1 = Math.Max(c1, c); r1 = Math.Max(r1, r); }
            return new double[] { c0 * w.Dw, r0 * w.Dh, (c1 - c0 + 1) * w.Dw, (r1 - r0 + 1) * w.Dh };
        }
        // Halves follow the display grid when it divides evenly, so windows do not cut across a bezel.
        double hx = w.Cols % 2 == 0 || w.Cols == 1 ? W / 2 : Math.Ceiling(w.Cols / 2.0) * w.Dw;
        double hy = w.Rows % 2 == 0 || w.Rows == 1 ? H / 2 : Math.Ceiling(w.Rows / 2.0) * w.Dh;
        return region switch
        {
            "full" => new[] { 0, 0, W, H },
            "left" => new[] { 0, 0, hx, H }, "right" => new[] { hx, 0, W - hx, H },
            "top" => new[] { 0, 0, W, hy }, "bottom" => new[] { 0, hy, W, H - hy },
            "top-left" => new[] { 0, 0, hx, hy }, "top-right" => new[] { hx, 0, W - hx, hy },
            "bottom-left" => new[] { 0, hy, hx, H - hy }, "bottom-right" => new[] { hx, hy, W - hx, H - hy },
            "centre" => new[] { W / 4, H / 4, W / 2, H / 2 },
            _ => null,
        };
    }

    /// <summary>n windows in a part of the wall, in the grid whose cells come nearest to 16:9.</summary>
    public static List<double[]> Tile(double[] r, int n)
    {
        int best = 1; double score = double.MaxValue;
        for (var c = 1; c <= n; c++)
        {
            var rows = (int)Math.Ceiling(n / (double)c); var cw = r[2] / c; var ch = r[3] / rows;
            var s = Math.Abs(Math.Log(cw / ch / (16.0 / 9))) + (c * rows - n) * 0.15;
            if (s < score) { score = s; best = c; }
        }
        var cols = best; var rowsN = (int)Math.Ceiling(n / (double)cols);
        var res = new List<double[]>();
        for (var i = 0; i < n; i++)
        {
            int col = i % cols, row = i / cols;
            double x0 = Math.Round(r[0] + r[2] * col / cols), x1 = Math.Round(r[0] + r[2] * (col + 1) / cols);
            double y0 = Math.Round(r[1] + r[3] * row / rowsN), y1 = Math.Round(r[1] + r[3] * (row + 1) / rowsN);
            res.Add(new[] { x0, y0, x1 - x0, y1 - y0 });
        }
        return res;
    }

    // ---------- applying ----------

    public Plan? Get(string id) { lock (_pending) return _pending.TryGetValue(id, out var p) ? p : null; }
    public void Cancel(string id) { lock (_pending) { _pending.Remove(id); if (_voicePlan == id) _voicePlan = null; } }

    /// <summary>The operator applies a plan. Returns what happened, or an error starting with "!".</summary>
    public async Task<string> Apply(string id, Actor who)
    {
        Plan? p; lock (_pending) { _pending.Remove(id, out p); if (_voicePlan == id) _voicePlan = null; }
        if (p == null) return "!That suggestion has expired. Ask again.";
        if (Blocker() is { } b) return "!" + b;
        if (_owners.Guard(who, p.WallId) is { } taken) return "!" + taken;
        var wall = _store.WallById(p.WallId);
        string result;
        switch (p.Action)
        {
            case "recall":
            case "back":
                if (p.LayoutId == null || _store.Layouts.FirstOrDefault(l => l.Id == p.LayoutId) is not { } lay) return "!The layout was removed.";
                if (!who.CanLayout(lay.Id)) return $"!You may not use the layout {lay.Name}.";
                Remember(wall.Id);
                if (Store.SameWall(lay.WallId, "main")) _store.StopTour(who);
                _store.SetOnWall(lay.Id); result = $"Recalled \"{lay.Name}\""; break;
            case "place":
            case "clear":
            {
                if (p.SourceIds.FirstOrDefault(s => !who.CanSource(s)) is { } no) return "!You may not use one of those sources.";
                Remember(wall.Id);
                var cur = _store.OnWallLayoutOf(wall.Id);
                var aiId = "L-ai-" + (Store.SameWall(wall.Id, "main") ? "main" : wall.Id);
                var ai = new Layout { Id = aiId, Name = $"AI view ({wall.Name})", Desc = "Made by the control-room AI; the saved layouts are not changed", WallId = Store.SameWall(wall.Id, "main") ? null : wall.Id };
                if (cur != null) { ai.Bg = cur.Bg; ai.BgImage = cur.BgImage; ai.Wins = cur.Wins.Select(Copy).ToList(); }
                var r = p.Rect!;
                ai.Wins.RemoveAll(w2 => w2.X + w2.W / 2 >= r[0] && w2.X + w2.W / 2 < r[0] + r[2] && w2.Y + w2.H / 2 >= r[1] && w2.Y + w2.H / 2 < r[1] + r[3]);
                var z = ai.Wins.Count == 0 ? 0 : ai.Wins.Max(w2 => w2.Z);
                var cells = Tile(r, p.SourceIds.Count);
                for (var i = 0; i < p.SourceIds.Count; i++)
                {
                    var src = _store.Sources.First(s => s.Id == p.SourceIds[i]);
                    ai.Wins.Add(new Win { Id = Store.NewId("w"), Src = src.Id, X = cells[i][0], Y = cells[i][1], W = cells[i][2], H = cells[i][3], Z = ++z, Fit = "fit", Crop = src.DefaultCrop?.ToArray() ?? new double[4] });
                }
                _store.SaveLayout(ai);
                if (Store.SameWall(wall.Id, "main")) _store.StopTour(who);
                _store.SetOnWall(ai.Id);
                result = p.Action == "clear" ? "Cleared" : $"Showing {Names(p.SourceIds)}"; break;
            }
            case "screens":
                await _screens.Power(p.On, who); result = p.On ? "Screens on" : "Screens off"; break;
            case "tour":
                var s = _store.Settings; s.TourOn = p.On; _store.SaveSettings(s); result = p.On ? "Tour started" : "Tour stopped"; break;
            default: return "!Unknown action.";
        }
        _store.Log(who, "AI", $"Control-room AI: \"{p.Said}\" → {p.Summary}");
        lock (_recent) { _recent.AddFirst(new Done(DateTime.UtcNow, p.Said, p.Summary, result, who.Name)); while (_recent.Count > 30) _recent.RemoveLast(); }
        return result;
    }

    void Remember(string wallId)
    {
        var cur = _store.OnWallOf(wallId);
        if (cur != null && !cur.StartsWith("L-ai-")) _before[wallId] = cur;
    }
    static Win Copy(Win w) => JsonSerializer.Deserialize<Win>(JsonSerializer.Serialize(w))!;

    // ---------- voice ----------

    static readonly string[] Yes = { "confirm", "yes", "apply", "do it", "go ahead", "ok", "okay", "نعم", "تأكيد", "أكد", "طبق", "موافق", "نفذ" };
    static readonly string[] No = { "cancel", "no", "never mind", "لا", "إلغاء", "الغاء", "ألغ" };

    /// <summary>The words after the wake word, from the room microphone. Null when it is not a wall command (so the
    /// meeting-room commands get their turn).</summary>
    public async Task<string?> Voice(string rest, Actor voice)
    {
        if (Blocker() != null) return null;
        var t = Normal(rest).ToLowerInvariant().Trim(' ', '.', '!', '؟', '?', '،', ',');
        if (VoicePending is { } vp)
        {
            if (Yes.Any(y => t == y || t.StartsWith(y + " "))) { var r = await Apply(vp.Id, voice); return r.StartsWith('!') ? r[1..] : r; }
            if (No.Any(n => t == n || t.StartsWith(n + " "))) { Cancel(vp.Id); return "Cancelled"; }
        }
        var (plan, err) = await Ask(rest, voice);
        // Not understood as a wall command: the meeting-room commands get their turn.
        if (plan == null) return err == null || err.StartsWith("Sorry") || err.StartsWith("Arabic commands need") ? null : err;
        lock (_pending) _voicePlan = plan.Id;
        return plan.Summary + (plan.Lang == "ar" ? " — قل: وول برو، تأكيد" : " — say \"Wall Pro, confirm\"");
    }

    public object View()
    {
        var hw = _ai.Hardware();
        return new
        {
            blocker = Blocker(), textReady = _ai.TextReady, voice = _store.Settings.AiVoiceCommands,
            hardware = new { hw.Graphics, hw.Tier, warn = hw.Tier is "none" or "small" ? "This PC is below the recommended hardware for the Control Room Private AI (an NVIDIA card with 8 GB or more, 32 GB memory). English commands work; Arabic and free wording will be slow." : null },
            pending = VoicePending, recent = Recent,
        };
    }
}
