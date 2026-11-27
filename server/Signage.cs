namespace WallPro;

/// <summary>
/// 1.0 idle screen: while the room is idle (nobody sharing or waiting, no cable, no laptop on the room camera, nothing
/// drawn, no meeting now or within 15 minutes) for SignageAfterMin minutes, within the hours and days, the welcome
/// screen plays the playlist (uploaded images and videos, web pages, text slides and the sharing screen). Anything that
/// uses the room stops it at once: the welcome page stops within 3 seconds and a share replaces the welcome screen.
/// </summary>
public class Signage
{
    readonly Store _store; readonly IServiceProvider _sp;
    DateTime _idleSince = DateTime.UtcNow; bool _playing;
    public Signage(Store store, IServiceProvider sp) { _store = store; _sp = sp; }
    Settings S => _store.Settings;

    public bool InHours(DateTime local)
    {
        if (!S.SignageDays.Contains((int)local.DayOfWeek)) return false;
        if (!TimeSpan.TryParse(S.SignageFrom, out var f) || !TimeSpan.TryParse(S.SignageTo, out var t)) return true;
        var now = local.TimeOfDay;
        return f <= t ? now >= f && now < t : now >= f || now < t;   // "22:00–06:00" crosses midnight
    }

    /// <summary>Why the playlist is or is not playing, for the console.</summary>
    public string Reason { get; private set; } = "";
    public bool Playing => _playing;

    /// <summary>Called every second by the room ticker.</summary>
    public void Tick()
    {
        var room = _sp.GetRequiredService<Room>(); var byom = _sp.GetRequiredService<Byom>(); var ink = _sp.GetRequiredService<Ink>(); var bk = _sp.GetRequiredService<Booking>();
        var now = DateTime.UtcNow;
        string? why = null;
        if (!S.SignageOn) why = "Switched off";
        else if (S.SignageItems.Count == 0) why = "The playlist is empty";
        else if (!InHours(DateTime.Now)) why = $"Outside the hours ({S.SignageFrom}–{S.SignageTo})";
        var busy = room.InUse || byom.LaptopName != null || ink.Active;
        Meeting? m = bk.On ? bk.Current(now) ?? (bk.Next(now) is Meeting n && n.Start - now < TimeSpan.FromMinutes(15) ? n : null) : null;
        if (busy) { _idleSince = now; why ??= "The room is in use"; }
        else if (m != null) { _idleSince = now; why ??= m.Start <= now ? $"Meeting \"{m.Title}\" now" : $"Meeting \"{m.Title}\" soon"; }
        if (why == null && now - _idleSince < TimeSpan.FromMinutes(S.SignageAfterMin)) why = $"Starts after {S.SignageAfterMin} idle minutes";
        var play = why == null;
        Reason = why ?? "Playing";
        if (play != _playing)
        {
            _playing = play;
            _store.Log(Actor.System, "Room", play ? "Idle screen started" : $"Idle screen stopped: {why}");
            _store.Touch("room");
        }
    }

    /// <summary>A share, meeting or setting change: count idle time from now.</summary>
    public void Poke() => _idleSince = DateTime.UtcNow;

    /// <summary>What the welcome page needs.</summary>
    public object? View(string token, bool force = false) => !_playing && !force ? null : new
    {
        corner = S.SignageCorner,
        items = S.SignageItems.Select(i =>
        {
            var src = i.Kind == "source" ? _store.Sources.FirstOrDefault(x => x.Id == i.Src) : null;
            if (i.Kind == "source" && (src == null || src.Type is not (SourceTypes.Image or SourceTypes.Media))) return null;
            return new
            {
                i.Id, i.Kind, i.Secs, i.Title, i.Text, i.Url,
                media = src == null ? null : $"/room/media/{src.Id}?t={Uri.EscapeDataString(token)}",
                video = src?.Type == SourceTypes.Media,
            };
        }).Where(x => x != null),
        sig = string.Join("|", S.SignageItems.Select(i => $"{i.Id}:{i.Kind}:{i.Src}:{i.Url}:{i.Secs}:{i.Title}:{i.Text}")) + S.SignageCorner,
    };

    public static readonly string[] Playable = { ".mp4", ".webm", ".m4v", ".mov", ".png", ".jpg", ".jpeg", ".gif", ".bmp" };
}
