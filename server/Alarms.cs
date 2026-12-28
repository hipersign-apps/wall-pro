using System.Collections.Concurrent;

namespace WallPro;

/// <summary>
/// 0.8 alarm triggers. A rule says what starts it (an HTTP call from a fire panel, access control, a VMS or
/// SCADA system; a Telnet/RS232 command; a camera or input losing its signal; any health alert) and what happens:
/// put a layout on the wall, highlight sources with a blinking red border, switch the screens on, run control
/// commands (PTZ presets, audio...) and send the usual email/webhook alert. An active alarm stays until it is
/// cleared (by hand, by the system that raised it, when the signal comes back, or after a set time); then the
/// layout that was on the wall before comes back. Operators acknowledge alarms to stop the blinking.
/// </summary>
public class Alarms : BackgroundService
{
    readonly Store _store;
    readonly IServiceProvider _sp;
    readonly ILogger<Alarms> _log;
    readonly ConcurrentDictionary<string, string> _lastState = new();
    readonly ConcurrentDictionary<string, bool> _cond = new();
    readonly object _gate = new();
    public List<Active> Now { get; private set; } = new();

    public record Active(string Id, string RuleId, string Name, string Reason, DateTime Since, string? PrevLayout, bool Acked, string? AckedBy, int Priority);

    public Alarms(Store store, IServiceProvider sp, ILogger<Alarms> log)
    {
        _store = store; _sp = sp; _log = log;
        Alerts.Raised += e =>
        {
            if (e.Ok || e.Kind is "Test" or "Alarm") return;
            foreach (var r in _store.AlarmRules.Where(r => r.On && r.Trigger == "alert")) Raise(r, $"{e.Name}: {e.Detail}", Actor.System);
        };
        EngineLink.Highlight = Highlighted;
    }

    /// <summary>Sources to outline for the wall: source id → blink (not yet acknowledged).</summary>
    public Dictionary<string, bool> Highlighted()
    {
        var d = new Dictionary<string, bool>();
        foreach (var a in Now)
        {
            var rule = _store.AlarmRules.FirstOrDefault(r => r.Id == a.RuleId); if (rule == null) continue;
            foreach (var s in rule.Highlight) d[s] = d.GetValueOrDefault(s) || !a.Acked;
        }
        return d;
    }

    public AlarmRule? Find(string nameOrId) => _store.AlarmRules.FirstOrDefault(r => r.Id == nameOrId)
        ?? _store.AlarmRules.FirstOrDefault(r => string.Equals(r.Name, nameOrId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Starts the rule's alarm (or refreshes it if it is already active). Returns the active alarm.</summary>
    public Active Raise(AlarmRule rule, string reason, Actor who)
    {
        Active a;
        lock (_gate)
        {
            var cur = Now.FirstOrDefault(x => x.RuleId == rule.Id);
            if (cur != null) return cur;   // already on: one alarm per rule
            var ruleWall = _store.Layouts.FirstOrDefault(l => l.Id == rule.Layout)?.WallId;
            a = new Active(Store.NewId("al"), rule.Id, rule.Name, reason, DateTime.UtcNow, _store.OnWallOf(ruleWall), false, null, rule.Priority);
            Now = Now.Append(a).OrderByDescending(x => x.Priority).ThenBy(x => x.Since).ToList();
        }
        _store.Log(who, "Alarm", $"Alarm {rule.Name}: {reason}", "Warning");
        // The highest-priority alarm with a layout decides what is on the wall.
        if (rule.Layout is { Length: > 0 } lid && _store.Layouts.FirstOrDefault(l => l.Id == lid) is Layout rlay
            && Now.Where(x => x.Id != a.Id).All(x => x.Priority < rule.Priority || Rule(x)?.Layout is not string ol || ol.Length == 0
                || !Store.SameWall(_store.Layouts.FirstOrDefault(l => l.Id == ol)?.WallId, rlay.WallId)))
        {
            if (Store.SameWall(rlay.WallId, "main")) _store.StopTour(Actor.System);
            _store.SetOnWall(lid);
        }
        var cmds = _sp.GetRequiredService<Commands>();
        if (rule.ScreensOn) Task.Run(() => { try { cmds.Run("SCREENS ON ALL", Actor.System); } catch { } });
        foreach (var c in rule.Commands.Where(c => !string.IsNullOrWhiteSpace(c)))
            Task.Run(() => { try { var r = cmds.Run(c, Actor.System); _log.LogInformation("Alarm {Name} ran {Cmd}: {Reply}", rule.Name, c, r); } catch (Exception e) { _log.LogWarning("Alarm command {Cmd}: {Msg}", c, e.Message); } });
        if (rule.Notify) _sp.GetRequiredService<Alerts>().Notify(new Alerts.AlertEvent("Alarm", rule.Name, false, reason, DateTime.UtcNow));
        if (rule.Message is { Length: > 0 } m) WallMessages.Set(_store, Actor.System, _store.Layouts.FirstOrDefault(l => l.Id == rule.Layout)?.WallId, m, "emergency", "middle", true, 0);
        // 1.3: record while the alarm is on.
        if (!string.IsNullOrEmpty(rule.Record))
        {
            var rec = _sp.GetRequiredService<Recorder>();
            var wall = _store.Layouts.FirstOrDefault(l => l.Id == rule.Layout)?.WallId;
            _ = Task.Run(async () => { try { await rec.AlarmRaised(rule, rule.Source, wall); } catch (Exception e) { _log.LogWarning("Alarm recording: {Msg}", e.Message); } });
        }
        _store.Touch("alarms");
        return a;
    }

    AlarmRule? Rule(Active a) => _store.AlarmRules.FirstOrDefault(r => r.Id == a.RuleId);

    public bool Ack(string id, Actor who)
    {
        lock (_gate)
        {
            var a = Now.FirstOrDefault(x => x.Id == id || x.RuleId == id); if (a == null || a.Acked) return a != null;
            Now = Now.Select(x => x.Id == a.Id ? x with { Acked = true, AckedBy = who.Name } : x).ToList();
        }
        _store.Log(who, "Alarm", "Acknowledged alarm " + Now.First(x => x.Id == id || x.RuleId == id).Name);
        _store.Touch("alarms");
        return true;
    }

    /// <summary>Ends an alarm. The wall goes back to what was on it before, unless another alarm with a layout is still on.</summary>
    public bool Clear(string id, Actor who, string how = "cleared")
    {
        Active? a;
        lock (_gate)
        {
            a = Now.FirstOrDefault(x => x.Id == id || x.RuleId == id); if (a == null) return false;
            Now = Now.Where(x => x.Id != a.Id).ToList();
        }
        _store.Log(who, "Alarm", $"Alarm {a.Name} {how}", "OK");
        var rule = Rule(a);
        var ruleWall = _store.Layouts.FirstOrDefault(l => l.Id == rule?.Layout)?.WallId;
        if (rule?.Layout is { Length: > 0 } && _store.OnWallOf(ruleWall) == rule.Layout)
        {
            var next = Now.FirstOrDefault(x => Rule(x)?.Layout is { Length: > 0 } rl && Store.SameWall(_store.Layouts.FirstOrDefault(l => l.Id == rl)?.WallId, ruleWall));
            var back = next != null ? Rule(next)!.Layout! : a.PrevLayout;
            if (back != null && _store.Layouts.Any(l => l.Id == back)) _store.SetOnWall(back);
        }
        if (rule is { Notify: true }) _sp.GetRequiredService<Alerts>().Notify(new Alerts.AlertEvent("Alarm", a.Name, true, how, DateTime.UtcNow));
        // 1.2: take the alarm's message down, unless someone has put up another one since.
        if (rule?.Message is { Length: > 0 } m && _store.Settings.Messages.Any(x => Store.SameWall(x.Wall, ruleWall) && x.Text == m)) WallMessages.Clear(_store, Actor.System, ruleWall);
        if (rule != null && !string.IsNullOrEmpty(rule.Record)) _sp.GetRequiredService<Recorder>().AlarmCleared(rule);
        _store.Touch("alarms");
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        foreach (var s in _store.Sources) _lastState[s.Id] = s.State ?? "idle";
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(1000, ct).ContinueWith(_ => { });
            try
            {
                // Signal triggers: a source goes from playing to no signal / error, or back.
                foreach (var s in _store.Sources)
                {
                    var now = s.State ?? "idle"; var before = _lastState.GetValueOrDefault(s.Id, now); _lastState[s.Id] = now;
                    if (now == before) continue;
                    if (Redundancy.Standby) continue;   // 28 Dec 2026: the active controller of the pair raises alarms
                    if (Scheduler.MaintenanceNow(_store) != null) continue;   // 1.1: no signal alarms during maintenance
                    var lost = before == "playing" && now is "nosignal" or "error";
                    var back = now == "playing" && before is "nosignal" or "error" or "connecting";
                    foreach (var r in _store.AlarmRules.Where(r => r.On && r.Source == s.Id))
                    {
                        if (r.Trigger == "signal-lost" && lost) Raise(r, $"{s.Name} lost its signal", Actor.System);
                        if (r.Trigger == "signal-lost" && back && r.ClearOnBack) Clear(r.Id, Actor.System, $"cleared: {s.Name} is back");
                        if (r.Trigger == "signal-back" && back) Raise(r, $"{s.Name} has a picture again", Actor.System);
                    }
                }
                // 1.2 picture and display triggers: start when the condition begins, end when it stops (if set to).
                if (Scheduler.MaintenanceNow(_store) == null)
                    foreach (var r in _store.AlarmRules.Where(r => r.On && r.Trigger is "frozen" or "black" or "display-lost"))
                    {
                        bool cond; string why;
                        if (r.Trigger == "display-lost") { cond = _store.MissingOutputs.Count > 0; why = "Display not connected: " + string.Join(", ", _store.MissingOutputs); }
                        else
                        {
                            var src = _store.Sources.FirstOrDefault(s => s.Id == r.Source);
                            var has = src != null && _store.Picture.TryGetValue(src.Id, out var pic) ? pic : (still: 0, black: 0);
                            cond = src != null && (r.Trigger == "frozen" ? has.still : has.black) >= Math.Max(3, r.Secs);
                            why = $"{src?.Name}: picture {(r.Trigger == "frozen" ? "frozen" : "black")} for {(r.Trigger == "frozen" ? has.still : has.black)} s";
                        }
                        var was = _cond.GetValueOrDefault(r.Id); _cond[r.Id] = cond;
                        if (cond && !was) Raise(r, why, Actor.System);
                        else if (!cond && was && r.ClearOnBack && Now.Any(x => x.RuleId == r.Id)) Clear(r.Id, Actor.System, r.Trigger == "display-lost" ? "cleared: the display is back" : "cleared: the picture is back");
                    }
                // Timed alarms clear themselves.
                foreach (var a in Now.ToList())
                    if (Rule(a) is { ClearAfterSec: > 0 } r && DateTime.UtcNow - a.Since > TimeSpan.FromSeconds(r.ClearAfterSec))
                        Clear(a.Id, Actor.System, $"cleared after {r.ClearAfterSec} s");
            }
            catch (Exception e) { _log.LogDebug("Alarms: {Msg}", e.Message); }
        }
    }
}
