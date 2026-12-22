using System.Collections.Concurrent;

namespace WallPro;

/// <summary>
/// 1.9 RoomBook: bookable rooms that have no Wall Pro PC of their own (huddle rooms, boardrooms, training rooms),
/// each with its own calendar (Microsoft 365 room mailbox, Google room calendar, a published ICS link or Wall Pro's own),
/// shown on door panels running RoomBook Panel on any Android device or in a browser. The same server can be a
/// controller, a central console or a booking-only server on Linux (on-premise or in Hipersign's cloud).
/// </summary>
public class Spaces
{
    readonly Store _store;
    readonly IServiceProvider _sp;
    readonly ConcurrentDictionary<string, Booking> _cals = new();
    public Spaces(Store store, IServiceProvider sp) { _store = store; _sp = sp; }

    /// <summary>The calendar engine of a space (made on first use, follows the space's settings as they change).</summary>
    public Booking? Of(string? id)
    {
        if (string.IsNullOrEmpty(id)) return _sp.GetRequiredService<Booking>();
        if (_store.Spaces.All(s => s.Id != id)) { _cals.TryRemove(id, out _); return null; }
        return _cals.GetOrAdd(id, k => new Booking(_store, _sp, k,
            () => _store.Spaces.FirstOrDefault(s => s.Id == k)?.Name ?? k,
            () => _store.Spaces.FirstOrDefault(s => s.Id == k) is Space sp ? CalConfig.Of(sp, _store.Settings) : new CalConfig()));
    }

    /// <summary>The space's calendar settings changed: forget its meetings and sign-in.</summary>
    public void Reset(string id) { if (_cals.TryGetValue(id, out var b)) b.Reset(); }
    public void Forget(string id) => _cals.TryRemove(id, out _);
    /// <summary>The shared accounts changed: every space signs in again.</summary>
    public void ResetAll() { foreach (var b in _cals.Values) b.Reset(); }

    public async Task Tick()
    {
        foreach (var s in _store.Spaces.ToList())
        {
            var b = Of(s.Id);
            if (b == null) continue;
            try { await b.Tick(); } catch { }
        }
        foreach (var id in _cals.Keys) if (_store.Spaces.All(s => s.Id != id)) _cals.TryRemove(id, out _);
    }

    /// <summary>Free, busy, starting soon or not set up: the colour a door panel and the lobby board show.</summary>
    public static string State(Booking b)
    {
        if (!b.On) return "off";
        var now = DateTime.UtcNow;
        var cur = b.Current(now);
        if (cur != null) return b.NeedsCheckIn(now) ? "checkin" : "busy";
        var nx = b.Next(now);
        if (nx != null && nx.Start - now <= TimeSpan.FromMinutes(10)) return "soon";
        return "free";
    }

    public object Card(Space s, bool full)
    {
        var b = Of(s.Id)!;
        var now = DateTime.UtcNow; var cur = b.Current(now); var nx = b.Next(now);
        var panels = _store.Panels.Where(p => p.Space == s.Id).ToList();
        return new
        {
            s.Id, s.Name, s.Site, s.Floor, s.Capacity, s.Equipment,
            source = s.Source, mailbox = full ? s.Mailbox : null, googleId = full ? s.GoogleId : null, icsSet = full ? !string.IsNullOrEmpty(s.IcsUrl) : (bool?)null,
            showTitles = s.ShowTitles, allowBook = s.AllowBook, checkInMin = s.CheckInMin,
            state = State(b), error = b.Error,
            now = cur == null ? null : new { title = b.Title(cur), start = cur.Start.ToString("o"), end = cur.End.ToString("o") },
            next = nx == null ? null : new { title = b.Title(nx), start = nx.Start.ToString("o"), end = nx.End.ToString("o") },
            // 22 Dec 2026: today's meetings (and the next 24 hours) for the console's day view; "moveable" when Wall Pro keeps the booking itself.
            today = full ? b.Meetings.Where(m => m.Start.ToLocalTime().Date == DateTime.Now.Date || (m.End > now.AddHours(-12) && m.Start < now.AddHours(24))).OrderBy(m => m.Start)
                .Select(m => new { id = m.Id, title = b.Title(m), start = m.Start.ToString("o"), end = m.End.ToString("o"), moveable = s.Source == "local" && _store.Bookings.Any(x => x.Id == m.Id) }) : null,
            panels = panels.Select(p => new { p.Id, p.Name, online = p.LastSeen != null && DateTime.UtcNow - p.LastSeen < TimeSpan.FromMinutes(3), lastSeen = p.LastSeen?.ToString("o"), p.App, p.Device, p.Os, p.Led })
        };
    }

    public IEnumerable<object> List(bool full) => _store.Spaces.OrderBy(s => s.Site).ThenBy(s => s.Floor).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Select(s => Card(s, full));
}

/// <summary>Runs every space's calendar checks (refresh, no-show release) every 15 seconds.</summary>
public class SpacesTicker : BackgroundService
{
    readonly Spaces _s;
    public SpacesTicker(Spaces s) => _s = s;
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(4000, ct).ContinueWith(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try { await _s.Tick(); } catch { }
            await Task.Delay(15000, ct).ContinueWith(_ => { });
        }
    }
}
