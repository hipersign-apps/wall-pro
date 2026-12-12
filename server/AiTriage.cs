using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 1, step 3: alarm triage. An alarm flood (alarms from other systems plus sources
/// losing their picture, displays and hardware problems) is grouped into incidents: everything that started within a few
/// minutes of the one before. Each incident gets a short summary, the sources that belong to it (the alarm rule's own
/// camera and highlighted sources, the sources with problems, and sources named like the alarm, "Fire zone 3" →
/// "Zone 3 camera") and a suggested wall: the alarm's own layout, or those sources on the wall. The operator applies it;
/// the AI acts on nothing by itself. On request, the private text model explains the incident in two or three sentences.
/// </summary>
public class AiTriage
{
    readonly Store _store;
    readonly Ai _ai;
    readonly AiWall _wall;
    readonly Alarms _alarms;
    public AiTriage(Store store, Ai ai, AiWall wall, Alarms alarms) { _store = store; _ai = ai; _wall = wall; _alarms = alarms; }

    public record Item(string Kind, string Name, string Detail, DateTime Since, List<string> Sources, string? Layout, int Priority, bool Acked);
    public record Incident(string Id, DateTime Since, string Headline, string Summary, List<Item> Items, List<string> Sources, AiWall.Plan? Suggestion);

    static readonly TimeSpan Gap = TimeSpan.FromMinutes(10);
    readonly Dictionary<string, string> _sug = new();   // incident + operator → its suggestion, kept while it waits

    List<Item> Items()
    {
        var res = new List<Item>();
        foreach (var a in _alarms.Now)
        {
            var rule = _store.AlarmRules.FirstOrDefault(r => r.Id == a.RuleId);
            var srcs = new List<string>();
            if (rule?.Source is { } rs) srcs.Add(rs);
            if (rule != null) srcs.AddRange(rule.Highlight);
            srcs.AddRange(NamedLike(a.Name));
            res.Add(new Item("Alarm", a.Name, a.Reason, a.Since, srcs.Distinct().Where(id => _store.Sources.Any(s => s.Id == id)).ToList(), rule?.Layout, a.Priority, a.Acked));
        }
        foreach (var e in Alerts.Active)
        {
            var src = e.Kind == "Source" ? _store.Sources.FirstOrDefault(s => s.Name == e.Name)?.Id : null;
            res.Add(new Item(e.Kind, e.Name, e.Detail, e.At, src != null ? new() { src } : new(), null, e.Kind is "Engine" or "Display" ? 2 : 1, false));
        }
        // Phase 2: what the vision AI noticed in the last 10 minutes.
        foreach (var f in AiVision.Instance?.Active() ?? new())
            res.Add(new Item("Vision", f.Name, f.What + (f.What.Contains(f.RuleText, StringComparison.OrdinalIgnoreCase) ? "" : $" (looking for: {f.RuleText})"), f.At, new() { f.Src }, null, f.Priority, false));
        return res.OrderBy(i => i.Since).ToList();
    }

    /// <summary>Sources whose names share a "word number" pair with the alarm's name ("Fire zone 3" → "Zone 3 entrance").</summary>
    List<string> NamedLike(string alarm)
    {
        var pairs = Regex.Matches(AiWall.Low(alarm), @"([\p{L}]{3,}) (\d{1,4})").Select(m => m.Value).ToList();
        if (pairs.Count == 0) return new();
        return _store.Sources.Where(s => !s.Id.StartsWith("r-") && !s.Id.StartsWith("p-") && pairs.Any(p => AiWall.Low(s.Name).Contains(" " + p + " "))).Select(s => s.Id).ToList();
    }

    /// <summary>The incidents now, with a suggested wall for each (made for this operator, applied only by them).</summary>
    public List<Incident> Incidents(Actor who, bool suggest = true)
    {
        var items = Items(); var res = new List<Incident>();
        var groups = new List<List<Item>>();
        foreach (var i in items)
        {
            if (groups.Count == 0 || i.Since - groups[^1].Max(x => x.Since) > Gap) groups.Add(new());
            groups[^1].Add(i);
        }
        foreach (var g in groups)
        {
            var id = "inc-" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(g[0].Kind + g[0].Name + g[0].Since.ToString("o"))))[..10].ToLowerInvariant();
            var srcs = g.SelectMany(i => i.Sources).Distinct().Where(who.CanSource).Take(16).ToList();
            var alarms = g.Count(i => i.Kind == "Alarm"); var others = g.Count - alarms;
            var span = g.Max(i => i.Since) - g.Min(i => i.Since);
            var headline = g.Count == 1 ? $"{g[0].Name}: {g[0].Detail}"
                : $"{(alarms > 0 ? $"{alarms} alarm{(alarms == 1 ? "" : "s")}" : "")}{(alarms > 0 && others > 0 ? " and " : "")}{(others > 0 ? $"{others} problem{(others == 1 ? "" : "s")}" : "")} within {(span.TotalMinutes < 1 ? "a minute" : $"{Math.Ceiling(span.TotalMinutes)} minutes")}";
            var parts = g.OrderByDescending(i => i.Priority).ThenBy(i => i.Since).Select(i => $"{i.Name} ({i.Detail}, {i.Since.ToLocalTime():HH:mm}{(i.Acked ? ", acknowledged" : "")})").ToList();
            var summary = (g.Count > 1 && span <= TimeSpan.FromMinutes(3) ? "They started together, so they are probably one event. " : "") +
                          string.Join("; ", parts.Take(8)) + (parts.Count > 8 ? $"; and {parts.Count - 8} more" : "") + ".";
            AiWall.Plan? plan = null;
            lock (_sug) if (_sug.TryGetValue(id + "|" + who.Id, out var pid) && _wall.Get(pid) is { } kept) plan = kept;
            var lay = g.Where(i => i.Layout != null).OrderByDescending(i => i.Priority).Select(i => i.Layout).FirstOrDefault();
            if (suggest && plan == null && _wall.Blocker() == null)
            {
                if (lay != null && srcs.Count <= g.Where(i => i.Layout == lay).SelectMany(i => i.Sources).Distinct().Count() && who.CanLayout(lay) && _store.Layouts.Any(l => l.Id == lay))
                    plan = _wall.Suggest($"Incident: {headline}", "recall", new(), lay, "Control-room AI");
                else if (srcs.Count > 0)
                    plan = _wall.Suggest($"Incident: {headline}", "place", srcs, null, "Control-room AI");
            }
            if (plan != null) lock (_sug) _sug[id + "|" + who.Id] = plan.Id;
            res.Add(new Incident(id, g[0].Since, headline, summary, g, srcs, plan));
        }
        return res.OrderByDescending(i => i.Items.Max(x => x.Priority)).ThenByDescending(i => i.Since).ToList();
    }

    /// <summary>The private text model's reading of an incident: what probably happened and what to check first.</summary>
    public async Task<string> Explain(string id, Actor who, bool arabic, CancellationToken ct)
    {
        if (_wall.Blocker() is { } b) throw new Exception(b);
        if (!_ai.TextReady) throw new Exception("Explaining an incident needs the AI text model (AI settings).");
        var inc = Incidents(who).FirstOrDefault(i => i.Id == id) ?? throw new Exception("That incident is over.");
        var sb = new StringBuilder();
        foreach (var i in inc.Items) sb.AppendLine($"{i.Since.ToLocalTime():HH:mm:ss} | {i.Kind} | {i.Name} | {i.Detail}{(i.Acked ? " | acknowledged" : "")}");
        var recent = _store.Logs(null, null, 60).Where(l => l.Cat is "Alert" or "Alarm" or "Source" or "Layout").Take(40).Select(l => $"{l.T[11..19]} | {l.Cat} | {l.Ev}");
        var answer = await _ai.Chat(
            "You help a control-room operator read an incident on their video wall. From the events given, say in two or three short sentences what most likely happened " +
            "(for example one power or network failure behind many cameras) and what to check first. Say it is a suggestion to verify. Do not invent facts. " +
            (arabic ? "Answer in Arabic." : "Answer in English."),
            $"Incident items:\n{sb}\nRecent log:\n{string.Join("\n", recent)}", 300, ct);
        return answer.Trim();
    }
}
