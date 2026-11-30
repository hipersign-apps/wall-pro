using System.Collections.Concurrent;

namespace WallPro;

/// <summary>
/// 1.4 control room: one person at a time controls a wall. Taking a wall stops others from changing what is on it
/// (recalling layouts, moving or switching windows, messages, tours) until it is released, handed over, taken over or
/// left unused for the idle time. Schedules, alarms and the central console are not stopped by it; Telnet, RS232 and
/// the API key only when the setting says so. Also: one person at a time on a computer window (KVM) source.
/// </summary>
public class WallOwners
{
    public record Owner(string Key, string Name, string Role, DateTime Since, DateTime LastUse, string? Note);
    readonly Store _store;
    readonly ConcurrentDictionary<string, Owner> _walls = new();      // wall id ("main" for the main wall) -> owner
    readonly ConcurrentDictionary<string, Owner> _kvm = new();        // source id -> person typing / clicking on it
    public WallOwners(Store store) { _store = store; }
    Settings S => _store.Settings;

    static string W(string? wall) => string.IsNullOrEmpty(wall) ? "main" : wall;
    /// <summary>Who someone is for ownership: a signed-in person (or one coming through the central console).</summary>
    public string? KeyOf(Actor a) => ReferenceEquals(a, FleetAgent.Central) ? null : a.Id == "central" ? "central:" + a.Name : _store.Users.Any(u => u.Id == a.Id) ? a.Id : null;
    bool ControlSystem(Actor a) => a.Id is "telnet" or "serial" or "api";

    public IReadOnlyDictionary<string, Owner> Walls { get { Expire(); return _walls; } }
    public Owner? Of(string? wall) { Expire(); return _walls.TryGetValue(W(wall), out var o) ? o : null; }

    /// <summary>Owners not used for the idle time are released (0 = never).</summary>
    void Expire()
    {
        var idle = Math.Clamp(S.OwnIdleMin, 0, 1440);
        if (idle == 0) return;
        foreach (var (w, o) in _walls.ToList())
            if (DateTime.UtcNow - o.LastUse > TimeSpan.FromMinutes(idle) && _walls.TryRemove(new KeyValuePair<string, Owner>(w, o)))
            { _store.Log(Actor.System, "Wall", $"{o.Name} released {WallName(w)}: not used for {idle} minutes"); _store.Touch("owners"); }
    }
    string WallName(string w) => _store.Walls.FirstOrDefault(x => W(x.Id) == w)?.Name ?? "the wall";

    /// <summary>Null when <paramref name="a"/> may change the wall now, otherwise the reason. Use counts as activity for the owner.</summary>
    public string? Guard(Actor a, string? wall)
    {
        var o = Of(wall); if (o == null) return null;
        var k = KeyOf(a);
        if (k == o.Key) { _walls[W(wall)] = o with { LastUse = DateTime.UtcNow }; return null; }
        if (k == null && !(ControlSystem(a) && S.OwnControlSystems)) return null;   // schedules, alarms, rooms, central console commands
        return $"{WallName(W(wall))} is being controlled by {o.Name} (since {o.Since.ToLocalTime():HH:mm}{(o.Note is { Length: > 0 } n ? ": " + n : "")}). Ask them to hand it over{(CanTakeOver(a, o) ? ", or take over" : "")}.";
    }

    public bool CanTakeOver(Actor a, Owner o) => KeyOf(a) != null && (a.Level >= 3 || S.OwnTakeover == "anyone" || (S.OwnTakeover != "admins" && a.Level > Roles.Level(o.Role)));

    public string? Act(Actor a, string? wall, string act, string? toUser, string? note)
    {
        var w = W(wall); var k = KeyOf(a);
        if (k == null) return "Only a person signed in to the console can take a wall.";
        if (!a.CanWall(wall) || _store.Walls.All(x => W(x.Id) != w)) return "No such wall.";
        var o = Of(w); var name = WallName(w); var now = DateTime.UtcNow;
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(80, note.Trim().Length)];
        switch (act)
        {
            case "take":
                if (o != null && o.Key != k) return $"{name} is being controlled by {o.Name}.";
                _walls[w] = new Owner(k, a.Name, a.Role, o?.Since ?? now, now, note ?? o?.Note);
                if (o == null) _store.Log(a, "Wall", $"Took control of {name}{(note != null ? ": " + note : "")}");
                break;
            case "takeover":
                if (o == null) goto case "take";
                if (o.Key == k) return null;
                if (!CanTakeOver(a, o)) return S.OwnTakeover == "admins" ? "Only an administrator can take over a wall." : $"Only an administrator or someone with a higher role than {o.Name} can take over.";
                _walls[w] = new Owner(k, a.Name, a.Role, now, now, note);
                _store.Log(a, "Wall", $"Took over {name} from {o.Name}{(note != null ? ": " + note : "")}", "Warning");
                break;
            case "release":
                if (o == null) return null;
                if (o.Key != k && a.Level < 3) return "Only the person controlling the wall, or an administrator, can release it.";
                _walls.TryRemove(w, out _);
                _store.Log(a, "Wall", o.Key == k ? $"Released {name}" : $"Released {name} (was controlled by {o.Name})");
                break;
            case "handover":
                if (o == null || o.Key != k) return "Take control of the wall first.";
                var u = _store.Users.FirstOrDefault(x => x.Id == toUser && x.On);
                if (u == null) return "Choose who to hand the wall to.";
                if (u.Id == k) return null;
                if (Roles.Level(u.Role) < 1) return $"{u.Name} cannot operate walls.";
                if (Roles.Level(u.Role) < 3 && u.Walls != null && !u.Walls.Contains(w)) return $"{u.Name} has no access to {name}.";
                _walls[w] = new Owner(u.Id, u.Name, u.Role, now, now, note ?? o.Note);
                _store.Log(a, "Wall", $"Handed {name} over to {u.Name}{(note != null ? ": " + note : "")}");
                break;
            default: return "Use take, takeover, release or handover.";
        }
        _store.Touch("owners");
        return null;
    }

    /// <summary>Everyone's own walls are released when they sign out.</summary>
    public void SignedOut(Actor a) { var k = KeyOf(a); foreach (var (w, o) in _walls.ToList()) if (o.Key == k) _walls.TryRemove(w, out _); _store.Touch("owners"); }

    // ---------- computer windows (KVM) ----------
    /// <summary>Null when <paramref name="a"/> may send mouse and keyboard to the source now; holds it for the lock time.</summary>
    public string? KvmGuard(Actor a, Source s)
    {
        var secs = Math.Clamp(S.KvmLockSec, 0, 3600); if (secs == 0) return null;
        var k = KeyOf(a) ?? a.Id;
        var now = DateTime.UtcNow;
        if (_kvm.TryGetValue(s.Id, out var o) && o.Key != k && now - o.LastUse < TimeSpan.FromSeconds(secs))
            return $"{o.Name} is using {s.Name} (mouse or keyboard {(int)(now - o.LastUse).TotalSeconds} s ago). It is free {secs} s after their last input.";
        if (o == null || o.Key != k) _store.Touch("owners");
        _kvm[s.Id] = new Owner(k, a.Name, a.Role, o?.Key == k ? o.Since : now, now, null);
        return null;
    }
    public void KvmRelease(Actor a, string src) { if (_kvm.TryGetValue(src, out var o) && (o.Key == (KeyOf(a) ?? a.Id) || a.Level >= 3)) { _kvm.TryRemove(src, out _); _store.Touch("owners"); } }
    public IEnumerable<object> KvmView()
    {
        var secs = Math.Clamp(S.KvmLockSec, 0, 3600);
        return _kvm.Where(kv => DateTime.UtcNow - kv.Value.LastUse < TimeSpan.FromSeconds(secs)).Select(kv => new { source = kv.Key, key = kv.Value.Key, name = kv.Value.Name, until = kv.Value.LastUse.AddSeconds(secs).ToString("o") });
    }
}
