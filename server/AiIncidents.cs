using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 1, step 4: incident reports. While the control-room AI is on, every incident
/// (AiTriage) is followed from start to end: a picture of the wall when it starts, every 2 minutes while it lasts (up to
/// 6) and when it ends, and then a report: what happened, when, the timeline from the event log (alarms, faults,
/// acknowledgements, layouts, AI suggestions applied), how long it lasted and who dealt with it. With the AI model, a
/// short summary is added at the top, marked as written by the AI. Reports are kept in ai/incidents for 90 days.
/// </summary>
public class AiIncidents : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly AiWall _wall;
    readonly AiTriage _triage;
    readonly EngineLink _link;
    readonly ILogger<AiIncidents> _log;
    public AiIncidents(Store store, Ai ai, AiWall wall, AiTriage triage, EngineLink link, ILogger<AiIncidents> log)
    { _store = store; _ai = ai; _wall = wall; _triage = triage; _link = link; _log = log; }

    public string Dir => Path.Combine(_ai.Root, "incidents");
    class Open { public string Folder = ""; public DateTime Start; public DateTime LastShot; public int Shots; public string Headline = ""; public List<AiTriage.Item> Items = new(); public DateTime LastSeen; }
    readonly Dictionary<string, Open> _open = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(8000, ct).ContinueWith(_ => { });
        var cleaned = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try { await Tick(ct); } catch (Exception e) { _log.LogWarning("Incident reports: {Error}", e.Message); }
            if (DateTime.UtcNow - cleaned > TimeSpan.FromHours(6)) { cleaned = DateTime.UtcNow; Clean(); }
            await Task.Delay(10000, ct).ContinueWith(_ => { });
        }
    }

    async Task Tick(CancellationToken ct)
    {
        if (_wall.Blocker() != null) return;
        var now = DateTime.UtcNow;
        var incs = _triage.Incidents(Actor.System, suggest: false);
        foreach (var inc in incs)
        {
            if (!_open.TryGetValue(inc.Id, out var o))
            {
                var folder = Path.Combine(Dir, $"{inc.Since.ToLocalTime():yyyy-MM-dd_HHmmss}_{inc.Id[4..]}");
                Directory.CreateDirectory(folder);
                o = _open[inc.Id] = new Open { Folder = folder, Start = inc.Since };
                _store.Log(Actor.System, "AI", $"Incident started: {inc.Headline}", "Warning");
                await Shot(o, "start");
            }
            o.Headline = inc.Headline; o.Items = inc.Items; o.LastSeen = now;
            if (o.Shots < 6 && now - o.LastShot > TimeSpan.FromMinutes(2)) await Shot(o, $"during-{o.Shots}");
        }
        foreach (var (id, o) in _open.Where(kv => kv.Value.LastSeen < now).ToList())
        {
            _open.Remove(id);
            await Shot(o, "end");
            await Write(o, now, ct);
        }
    }

    async Task Shot(Open o, string name)
    {
        o.LastShot = DateTime.UtcNow; o.Shots++;
        try
        {
            var jpg = await _link.Snapshot(1280);
            if (jpg != null) await File.WriteAllBytesAsync(Path.Combine(o.Folder, $"{DateTime.Now:HHmmss}-{name}.jpg"), jpg);
        }
        catch (Exception e) { _log.LogDebug("Incident picture: {Error}", e.Message); }
    }

    async Task Write(Open o, DateTime end, CancellationToken ct)
    {
        var from = o.Start.ToLocalTime().AddMinutes(-1); var to = end.ToLocalTime();
        var lines = _store.Logs(null, null, 3000)
            .Select(l => (l, at: DateTime.TryParse(l.T, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : DateTime.MinValue))
            .Where(x => x.at >= from && x.at <= to.AddMinutes(1) && x.l.Cat is "Alarm" or "Alert" or "Layout" or "Window" or "AI" or "Screens" or "Source" or "Route")
            .OrderBy(x => x.at).ToList();
        var dur = to - o.Start.ToLocalTime();
        var people = lines.Where(x => x.l.User is not ("System" or "")).Select(x => x.l.User).Distinct().ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"# Incident: {o.Headline}");
        sb.AppendLine($"{o.Start.ToLocalTime():dddd d MMMM yyyy, HH:mm:ss} – {to:HH:mm:ss} ({(dur.TotalMinutes < 1 ? "under a minute" : dur.TotalHours < 1 ? $"{(int)dur.TotalMinutes} min" : $"{(int)dur.TotalHours} h {dur.Minutes} min")})");
        sb.AppendLine();
        var facts = new StringBuilder();
        facts.AppendLine("## What happened");
        foreach (var i in o.Items) facts.AppendLine($"- {i.Since.ToLocalTime():HH:mm:ss} {i.Kind}: **{i.Name}**, {i.Detail}");
        facts.AppendLine().AppendLine("## Who dealt with it");
        facts.AppendLine(people.Count == 0 ? "Nobody acted on it in Wall Pro; it ended by itself." : string.Join(", ", people) + ".");
        facts.AppendLine().AppendLine("## Timeline");
        foreach (var (l, at) in lines) facts.AppendLine($"- {at:HH:mm:ss} [{l.Cat}] {l.User}: {l.Ev}{(l.Res is "OK" ? "" : $" ({l.Res})")}");
        string summary = "";
        if (_ai.TextReady)
            try
            {
                summary = (await _ai.Chat("You write the summary of a control-room incident report from the facts given: three short sentences on what happened, how it was handled and whether anything is left to check. Use only the facts.",
                    facts.ToString(), 300, ct)).Trim();
            }
            catch (Exception e) { _log.LogDebug("Incident summary: {Error}", e.Message); }
        if (summary.Length > 0) sb.AppendLine("## Summary").AppendLine(summary).AppendLine().AppendLine("_Summary written by the AI from the facts below: check before relying on it._").AppendLine();
        sb.Append(facts);
        var pics = Directory.GetFiles(o.Folder, "*.jpg").Select(Path.GetFileName).OrderBy(x => x).ToList();
        if (pics.Count > 0) { sb.AppendLine().AppendLine("## The wall"); foreach (var p in pics) sb.AppendLine($"![{p}]({p})"); }
        await File.WriteAllTextAsync(Path.Combine(o.Folder, "report.md"), sb.ToString(), new UTF8Encoding(false), ct);
        await File.WriteAllTextAsync(Path.Combine(o.Folder, "meta.json"), JsonSerializer.Serialize(new { headline = o.Headline, start = o.Start, end, minutes = (int)Math.Ceiling(dur.TotalMinutes), items = o.Items.Count, people }), ct);
        _store.Log(Actor.System, "AI", $"Incident report written: {o.Headline} ({Math.Ceiling(dur.TotalMinutes)} min)");
    }

    void Clean()
    {
        if (!Directory.Exists(Dir)) return;
        foreach (var d in Directory.GetDirectories(Dir))
            if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddDays(-90)) try { Directory.Delete(d, true); } catch { }
    }

    // ---------- reading ----------

    static readonly Regex Ok = new(@"^\d{4}-\d{2}-\d{2}_\d{6}_[0-9a-f]{10}$");
    public List<object> List() => !Directory.Exists(Dir) ? new() : Directory.GetDirectories(Dir).Select(Path.GetFileName).Where(n => n != null && Ok.IsMatch(n)).OrderByDescending(n => n).Take(100)
        .Select(n => (object)new
        {
            id = n,
            open = !File.Exists(Path.Combine(Dir, n!, "report.md")),
            meta = File.Exists(Path.Combine(Dir, n!, "meta.json")) ? JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(Dir, n!, "meta.json"))) : (JsonElement?)null,
        }).ToList();
    public string? Report(string id) => Ok.IsMatch(id) && File.Exists(Path.Combine(Dir, id, "report.md")) ? File.ReadAllText(Path.Combine(Dir, id, "report.md")) : null;
    public string? Picture(string id, string name) => Ok.IsMatch(id) && Regex.IsMatch(name, @"^\d{6}-[a-z0-9\-]+\.jpg$") && File.Exists(Path.Combine(Dir, id, name)) ? Path.Combine(Dir, id, name) : null;
}
