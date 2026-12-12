using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 1.8 the room acts and connects.
///   Action items to Hipersign ERP: a meeting's notes are turned into a list (who, what, by when) by the text model and
///   each becomes a ToDo (or a Task) in Hipersign ERP (Frappe/ERPNext REST API with an API key and secret), assigned to
///   the ERP user whose name matches; also sent by itself after each meeting when set.
///   Ask the room: a question about past meetings is answered from the kept notes and transcripts, naming the meetings.
///   Control rooms: a shift report written from the log (alarms, operators' actions, faults) at the set shift changes
///   or on request, kept, emailed and shown on the wall on request.
/// All of it runs on the room PC; only the ERP gets the action items.
/// </summary>
public class AiAgent : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly AiNotes _notes;
    readonly Alarms _alarms;
    readonly ILogger<AiAgent> _log;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    public static AiAgent? Instance;

    public AiAgent(Store store, Ai ai, AiNotes notes, Alarms alarms, ILogger<AiAgent> log)
    { _store = store; _ai = ai; _notes = notes; _alarms = alarms; _log = log; Instance = this; notes.Written += OnNotes; }

    Settings S => _store.Settings;
    string Meetings => Path.Combine(_ai.Root, "meetings");
    string Shifts => Path.Combine(_ai.Root, "shifts");

    // ---------- action items ----------

    public record Item(string What, string? Who, string? Due);

    /// <summary>The action items of a meeting's notes, as a list.</summary>
    public async Task<List<Item>> Items(string id)
    {
        var notes = _notes.NotesText(id) ?? throw new Exception("This meeting has no notes yet.");
        var m = Regex.Match(notes, @"## Action items\s*(.*?)(\n## |\z)", RegexOptions.Singleline);
        var section = m.Success ? m.Groups[1].Value.Trim() : "";
        if (section.Length == 0 || Regex.IsMatch(section, @"^\W*none", RegexOptions.IgnoreCase)) return new();
        var meetingDay = DateTime.TryParse(id[..10], out var md) ? md : DateTime.Now.Date;
        // Small models get weekdays wrong: they are given the next two weeks' dates to read from.
        var days = string.Join(", ", Enumerable.Range(0, 15).Select(i => meetingDay.AddDays(i)).Select(d => $"{d:dddd} {d:yyyy-MM-dd}{(d == meetingDay ? " (the meeting)" : "")}"));
        var json = await _ai.Chat("You turn meeting action items into JSON. Answer with a JSON array only, no other text.",
            $"The meeting was on {meetingDay:dddd yyyy-MM-dd}. The next days are: {days}. \"Friday\" means the first Friday after the meeting, \"next Monday\" the first Monday after it.\nFor each action item give {{\"what\": short task, \"who\": the person's name or null, \"due\": \"yyyy-mm-dd\" (from the list above) or null}}.\n\n{section}", 900);
        var a = Regex.Match(json, @"\[.*\]", RegexOptions.Singleline);
        if (!a.Success) throw new Exception("The text model did not give a list of action items.");
        var list = JsonNode.Parse(a.Value)!.AsArray().Select(x => new Item(((string?)x?["what"] ?? "").Trim(), NullIf((string?)x?["who"]), NullIf((string?)x?["due"])))
            .Where(i => i.What.Length > 0).Take(30).ToList();
        return list.Select(i => i with { Due = i.Due != null && DateTime.TryParse(i.Due, out var d) ? d.ToString("yyyy-MM-dd") : null }).ToList();
    }
    static string? NullIf(string? s) => string.IsNullOrWhiteSpace(s) || s.Equals("null", StringComparison.OrdinalIgnoreCase) ? null : s.Trim();

    HttpRequestMessage Erp(HttpMethod m, string path, object? body = null)
    {
        var url = S.AiErpUrl.TrimEnd('/') + path;
        var r = new HttpRequestMessage(m, url);
        r.Headers.Authorization = new AuthenticationHeaderValue("token", $"{S.AiErpKey}:{Secrets.Unprotect(S.AiErpSecret)}");
        r.Headers.Accept.ParseAdd("application/json");
        if (body != null) r.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return r;
    }

    public async Task<string> TestErp()
    {
        if (string.IsNullOrWhiteSpace(S.AiErpUrl) || string.IsNullOrWhiteSpace(S.AiErpKey)) throw new Exception("Fill in the ERP address, API key and secret.");
        using var r = await Http.SendAsync(Erp(HttpMethod.Get, "/api/method/frappe.auth.get_logged_user"));
        var t = await r.Content.ReadAsStringAsync();
        if (!r.IsSuccessStatusCode) throw new Exception($"The ERP answered {(int)r.StatusCode}: {Short(t)}");
        return (string?)JsonNode.Parse(t)?["message"] ?? "connected";
    }

    async Task<string?> ErpUser(string name)
    {
        try
        {
            var f = Uri.EscapeDataString(JsonSerializer.Serialize(new object[] { new object[] { "full_name", "like", $"%{name}%" }, new object[] { "enabled", "=", 1 } }));
            using var r = await Http.SendAsync(Erp(HttpMethod.Get, $"/api/resource/User?filters={f}&fields=%5B%22name%22%5D&limit_page_length=2"));
            if (!r.IsSuccessStatusCode) return null;
            var d = JsonNode.Parse(await r.Content.ReadAsStringAsync())?["data"]?.AsArray();
            return d?.Count == 1 ? (string?)d[0]?["name"] : null;   // only a clear match
        }
        catch { return null; }
    }

    /// <summary>Creates the action items in the ERP; returns what was made.</summary>
    public async Task<List<string>> SendToErp(string id, Actor who)
    {
        await TestErp();
        var items = await Items(id);
        if (items.Count == 0) throw new Exception("The notes have no action items.");
        var meta = _notes.MetaOf(id);
        var title = meta.Title ?? "Meeting";
        var made = new List<string>();
        foreach (var i in items)
        {
            var user = i.Who != null ? await ErpUser(i.Who) : null;
            var desc = $"{i.What}{(i.Who != null && user == null ? $" (for {i.Who})" : "")}<br><small>From \"{System.Net.WebUtility.HtmlEncode(title)}\" in {System.Net.WebUtility.HtmlEncode(S.RoomName)}, {id.Replace('_', ' ')} (Hipersign Wall Pro)</small>";
            object body = S.AiErpDoctype == "Task"
                ? new Dictionary<string, object?> { ["subject"] = i.What.Length > 140 ? i.What[..140] : i.What, ["description"] = desc, ["exp_end_date"] = i.Due, ["status"] = "Open" }
                : new Dictionary<string, object?> { ["description"] = desc, ["date"] = i.Due, ["allocated_to"] = user, ["status"] = "Open", ["priority"] = "Medium" };
            using var r = await Http.SendAsync(Erp(HttpMethod.Post, $"/api/resource/{(S.AiErpDoctype == "Task" ? "Task" : "ToDo")}", body));
            var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new Exception($"The ERP refused \"{i.What}\": {(int)r.StatusCode} {Short(t)}");
            var name = (string?)JsonNode.Parse(t)?["data"]?["name"] ?? "?";
            // A Task is assigned like a ToDo, through the assignment API.
            if (S.AiErpDoctype == "Task" && user != null)
                try { using var _ = await Http.SendAsync(Erp(HttpMethod.Post, "/api/method/frappe.desk.form.assign_to.add", new { doctype = "Task", name, assign_to = new[] { user } })); } catch { }
            made.Add($"{name}: {i.What}{(user != null ? $" → {user}" : i.Who != null ? $" (for {i.Who})" : "")}{(i.Due != null ? $", by {i.Due}" : "")}");
        }
        meta.ErpSent = made; meta.ErpAt = DateTime.UtcNow; _notes.SaveMetaOf(id, meta);
        _store.Log(who, "AI", $"Sent {made.Count} action item{(made.Count == 1 ? "" : "s")} of meeting {id} to Hipersign ERP");
        return made;
    }

    void OnNotes(string id)
    {
        if (!S.AiErpAuto || string.IsNullOrWhiteSpace(S.AiErpUrl)) return;
        _ = Task.Run(async () =>
        {
            try { await SendToErp(id, Actor.System); }
            catch (Exception e) { _store.Log(Actor.System, "AI", $"Action items of meeting {id} not sent to the ERP: {e.Message}", "Warning"); }
        });
    }
    static string Short(string t) { t = Regex.Replace(t, "<[^>]+>", " "); t = Regex.Replace(t, @"\s+", " ").Trim(); return t.Length > 200 ? t[..200] + "…" : t; }

    // ---------- ask the room ----------

    public record Answer(string Text, List<string> Meetings);

    /// <summary>Answers from the meetings kept: the notes of the meetings that share the most words with the question,
    /// and lines of their transcripts around those words.</summary>
    public async Task<Answer> Ask(string question)
    {
        if (!_ai.TextReady) throw new Exception("The text model is not running (Meeting room → Meeting-room AI).");
        var words = Regex.Matches(question.ToLowerInvariant(), @"\p{L}{3,}").Select(m => m.Value).Where(w => !Stop.Contains(w)).Distinct().ToList();
        var docs = new List<(string id, string title, string notes, string lines, double score)>();
        if (Directory.Exists(Meetings))
            foreach (var f in Directory.GetFiles(Meetings, "*.jsonl").OrderByDescending(x => x).Take(200))
            {
                var id = Path.GetFileName(f).Split('.')[0];
                var notes = _notes.NotesText(id) ?? "";
                var tr = _notes.TranscriptText(id) ?? "";
                var lower = (notes + "\n" + tr).ToLowerInvariant();
                double sc = words.Sum(w => Math.Min(5, Regex.Matches(lower, Regex.Escape(w)).Count));
                if (words.Count == 0) sc = 1;
                if (sc <= 0) continue;
                var hits = tr.Split('\n').Where(l => words.Any(w => l.ToLowerInvariant().Contains(w))).Take(12);
                docs.Add((id, _notes.MetaOf(id).Title ?? "Meeting", notes, string.Join("\n", hits), sc + (notes.Length > 0 ? 1 : 0)));
            }
        var top = docs.OrderByDescending(d => d.score).ThenByDescending(d => d.id).Take(5).ToList();
        if (top.Count == 0) return new Answer("No meeting kept on this PC talks about that. (Meetings are kept for " + S.AiNotesDays + " days.)", new());
        var sb = new StringBuilder();
        foreach (var d in top)
        {
            sb.AppendLine($"=== Meeting {d.id.Replace('_', ' ')}: {d.title} ===");
            if (d.notes.Length > 0) sb.AppendLine(d.notes.Length > 3000 ? d.notes[..3000] : d.notes);
            if (d.lines.Length > 0) { sb.AppendLine("Lines said:"); sb.AppendLine(d.lines.Length > 2500 ? d.lines[..2500] : d.lines); }
        }
        var text = await _ai.Chat(
            "You answer questions about this meeting room's past meetings, using only the meeting notes and lines given. Say which meeting (date and title) each fact comes from. If they do not answer the question, say so. Be brief.",
            $"Question: {question}\n\n{sb}", 700);
        return new Answer(text, top.Select(d => $"{d.id.Replace('_', ' ')} · {d.title}").ToList());
    }
    static readonly HashSet<string> Stop = new() { "the", "what", "when", "who", "did", "was", "were", "about", "which", "that", "this", "with", "from", "have", "has", "for", "and", "our", "last", "week", "meeting", "meetings", "say", "said", "tell", "there", "they", "how", "why", "are", "any" };

    // ---------- control rooms: shift reports ----------

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        string? done = null;
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(30000, ct).ContinueWith(_ => { });
            try
            {
                if (!S.AiOn || string.IsNullOrWhiteSpace(S.AiShiftTimes) || !_ai.TextReady) continue;
                var now = DateTime.Now; var key = now.ToString("yyyy-MM-dd HH:mm");
                foreach (var t in S.AiShiftTimes.Split(',', ' ', ';').Where(x => TimeSpan.TryParse(x, out _)))
                {
                    var at = now.Date + TimeSpan.Parse(t);
                    if (now >= at && now < at.AddMinutes(2) && done != at.ToString("o"))
                    {
                        done = at.ToString("o");
                        var r = await Shift(null, Actor.System);
                        if (S.AiShiftEmail && !string.IsNullOrWhiteSpace(S.AiNotesTo)) await _notes.Mail(S.AiNotesTo, $"Shift report: {S.RoomName} {r.From:HH:mm}–{r.To:HH:mm}", r.Text);
                    }
                }
            }
            catch (Exception e) { _log.LogWarning("Shift report: {Error}", e.Message); }
        }
    }

    /// <summary>12 Dec 2026: the counted facts of a period (AiAsk.Facts), set at start-up.</summary>
    public static Func<DateTime, DateTime, string>? AiAskFacts;
    public record ShiftReport(string Id, DateTime From, DateTime To, string Text);

    /// <summary>A report of the hours since the last shift change (or the last 8 hours): what happened on the walls,
    /// the alarms and who dealt with them, and faults.</summary>
    public async Task<ShiftReport> Shift(int? hours, Actor who)
    {
        // 12 Dec 2026 (control-room AI step 4): the counted facts come from the log itself, so a shift report is written
        // even without the AI model; with it, the model adds the summary and what to hand over.
        var to = DateTime.Now;
        var from = to.AddHours(-(hours ?? LastShiftHours(to)));
        var logs = _store.Logs(null, null, 3000).Where(l => DateTime.TryParse(l.T, out var t) && t.ToLocalTime() >= from && l.Cat is not ("Auth" or "Session")).OrderBy(l => l.Id).ToList();
        var active = _alarms.Now;
        var sb = new StringBuilder();
        foreach (var l in logs.TakeLast(600)) sb.AppendLine($"{DateTime.Parse(l.T).ToLocalTime():HH:mm} [{l.Cat}] {l.User}: {l.Ev}{(l.Res != "OK" ? $" ({l.Res})" : "")}");
        var still = active.Count == 0 ? "No alarms are active now." : "Alarms active now: " + string.Join("; ", active.Select(a => $"{a.Name} since {a.Since.ToLocalTime():HH:mm}{(a.Acked ? $", acknowledged by {a.AckedBy}" : ", not acknowledged")}"));
        var facts = AiAskFacts?.Invoke(from, to) ?? "";
        var text = logs.Count == 0 ? "Nothing was logged in this shift." : !_ai.TextReady ? "" : await _ai.Chat(
            "You write the shift handover report of a control room (video wall). Use only the log given. Plain English, short.",
            $"Shift from {from:dddd d MMM HH:mm} to {to:HH:mm}. {still}\n\nWrite with these Markdown headings: ## Summary (3 sentences), ## Alarms and incidents (each: what, when, who dealt with it, whether it is still open), ## Faults (sources or screens that failed or recovered), ## For the next shift (open items).\n\nLog:\n{sb}", 1400);
        var id = to.ToString("yyyy-MM-dd_HHmm");
        var doc = $"# Shift report: {(Licence.Instance?.Locked("rooms") == false && Licence.Instance?.Locked("videowall") != false ? S.RoomName : "control room")}\n{from:dddd d MMMM yyyy, HH:mm}–{to:HH:mm}\n\n" +
                  (text.Trim().Length > 0 ? $"{text.Trim()}\n\n_Written by the AI from the log: check before relying on it._\n\n# Counted from the log\n\n" : "") + facts;
        try { Directory.CreateDirectory(Shifts); File.WriteAllText(Path.Combine(Shifts, id + ".md"), doc, new UTF8Encoding(false)); } catch { }
        _store.Log(who, "AI", $"Shift report written ({from:HH:mm}–{to:HH:mm}, {logs.Count} log lines)");
        return new ShiftReport(id, from, to, doc);
    }

    double LastShiftHours(DateTime now)
    {
        var times = S.AiShiftTimes.Split(',', ' ', ';').Where(x => TimeSpan.TryParse(x, out _)).Select(TimeSpan.Parse).ToList();
        if (times.Count == 0) return 8;
        var starts = times.SelectMany(t => new[] { now.Date + t, now.Date.AddDays(-1) + t }).Where(t => t < now.AddMinutes(-5)).ToList();
        return starts.Count == 0 ? 8 : Math.Clamp((now - starts.Max()).TotalHours, 1, 24);
    }

    public List<object> ShiftList() => !Directory.Exists(Shifts) ? new() :
        Directory.GetFiles(Shifts, "*.md").OrderByDescending(x => x).Take(30).Select(f => (object)new { id = Path.GetFileNameWithoutExtension(f), first = File.ReadLines(f).Skip(1).FirstOrDefault() }).ToList();
    public string? ShiftText(string id) => Regex.IsMatch(id, @"^\d{4}-\d{2}-\d{2}_\d{4}$") && File.Exists(Path.Combine(Shifts, id + ".md")) ? File.ReadAllText(Path.Combine(Shifts, id + ".md")) : null;

    /// <summary>The summary of a shift report on the wall, as an information message for a minute.</summary>
    public string? ShowOnWall(string id, Actor who)
    {
        var t = ShiftText(id); if (t == null) return "No such report.";
        var m = Regex.Match(t, @"## Summary\s*(.*?)(\n## |\z)", RegexOptions.Singleline);
        var line = Regex.Replace(m.Success ? m.Groups[1].Value : t, @"\s+", " ").Trim();
        if (line.Length > 380) line = line[..377] + "…";
        return WallMessages.Set(_store, who, "main", "Shift report: " + line, "info", "bottom", false, 1);
    }
}
