using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 1, step 5: the SOP assistant. The customer loads its standard operating
/// procedures (a name, the words that start it, the steps). When an incident is on, the matching procedure shows on its
/// card as a checklist; each step the operator ticks is logged, so it is in the incident report. The steps can also be put
/// on the wall beside the video as a message. A procedure is matched by its words in the alarm's or problem's name and
/// detail, or by the alarm rules it is linked to; the AI never invents steps.
/// </summary>
public class AiSops
{
    readonly Store _store;
    readonly Ai _ai;
    public AiSops(Store store, Ai ai) { _store = store; _ai = ai; }

    public class Sop
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        /// <summary>Words or phrases, comma-separated; any of them in an alarm or problem starts this procedure ("fire, smoke", "no signal").</summary>
        public string Match { get; set; } = "";
        /// <summary>Alarm rules that always start this procedure.</summary>
        public List<string> Alarms { get; set; } = new();
        public List<string> Steps { get; set; } = new();
    }

    string File => Path.Combine(_ai.Root, "sops.json");
    List<Sop>? _list;
    readonly object _lock = new();
    public List<Sop> List()
    {
        lock (_lock)
        {
            if (_list == null)
                try { _list = System.IO.File.Exists(File) ? JsonSerializer.Deserialize<List<Sop>>(System.IO.File.ReadAllText(File), Json.Opts) ?? new() : new(); }
                catch { _list = new(); }
            return _list.ToList();
        }
    }
    public string? Save(List<Sop> list, Actor who)
    {
        if (list.Count > 200) return "At most 200 procedures.";
        foreach (var s in list)
        {
            s.Name = (s.Name ?? "").Trim(); if (s.Name.Length == 0) return "Name every procedure.";
            if (s.Name.Length > 100) s.Name = s.Name[..100];
            s.Match = (s.Match ?? "").Trim(); if (s.Match.Length > 300) s.Match = s.Match[..300];
            s.Steps = (s.Steps ?? new()).Select(x => Regex.Replace(x ?? "", @"^\s*(\d+[.)]|[-•*])\s*", "").Trim()).Where(x => x.Length > 0).Take(40).Select(x => x.Length > 300 ? x[..300] : x).ToList();
            if (s.Steps.Count == 0) return $"\"{s.Name}\" has no steps.";
            s.Alarms = (s.Alarms ?? new()).Where(a => _store.AlarmRules.Any(r => r.Id == a)).Distinct().ToList();
            if (string.IsNullOrEmpty(s.Id)) s.Id = Store.NewId("sop");
        }
        lock (_lock)
        {
            Directory.CreateDirectory(_ai.Root);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(list, Json.Opts));
            _list = list;
        }
        _store.Log(who, "AI", $"Saved {list.Count} procedure{(list.Count == 1 ? "" : "s")} (SOP)");
        return null;
    }

    /// <summary>The procedures for an incident: linked to one of its alarm rules, or whose words are in its names and details.</summary>
    public List<Sop> For(AiTriage.Incident inc)
    {
        var text = AiWall.Low(string.Join(" ", inc.Items.Select(i => i.Name + " " + i.Detail + " " + i.Kind)));
        var rules = inc.Items.Where(i => i.Kind == "Alarm").Select(i => _store.AlarmRules.FirstOrDefault(r => r.Name == i.Name)?.Id).Where(x => x != null).ToHashSet();
        return List().Where(s => s.Alarms.Any(rules.Contains) ||
                                 s.Match.Split(',', ';').Select(w => AiWall.Low(w).Trim()).Where(w => w.Length >= 3).Any(w => text.Contains(" " + w + " ")))
                     .Take(3).ToList();
    }

    // Ticked steps, per incident and procedure (kept while the server runs; each tick is also in the event log).
    readonly Dictionary<string, HashSet<int>> _done = new();
    public List<int> Done(string inc, string sop) { lock (_done) return _done.TryGetValue(inc + "|" + sop, out var d) ? d.OrderBy(x => x).ToList() : new(); }
    public string? Tick(AiTriage.Incident inc, string sopId, int step, bool done, Actor who)
    {
        var sop = For(inc).FirstOrDefault(s => s.Id == sopId); if (sop == null) return "That procedure is not for this incident.";
        if (step < 0 || step >= sop.Steps.Count) return "No such step.";
        lock (_done)
        {
            if (!_done.TryGetValue(inc.Id + "|" + sopId, out var d)) _done[inc.Id + "|" + sopId] = d = new();
            if (done) d.Add(step); else d.Remove(step);
        }
        _store.Log(who, "AI", $"{sop.Name}, step {step + 1} {(done ? "done" : "not done")}: {sop.Steps[step]} ({inc.Headline})");
        return null;
    }

    /// <summary>The steps on the wall, as a message beside the video, for 10 minutes.</summary>
    public string? ToWall(AiTriage.Incident inc, string sopId, Actor who)
    {
        var sop = For(inc).FirstOrDefault(s => s.Id == sopId); if (sop == null) return "That procedure is not for this incident.";
        var done = Done(inc.Id, sopId);
        var text = $"{sop.Name}: " + string.Join("  ", sop.Steps.Select((s, i) => $"{(done.Contains(i) ? "✓" : (i + 1) + ".")} {s}"));
        if (text.Length > 300) text = text[..297] + "…";
        return WallMessages.Set(_store, who, "main", text, "warning", "top", false, 10);
    }
}
