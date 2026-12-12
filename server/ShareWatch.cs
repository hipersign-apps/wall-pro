namespace WallPro;

/// <summary>
/// 12 Dec 2026: wireless share that is on only because of the Meeting Rooms trial must not look like part of Video Wall.
/// Hourly, this gives a warning (event log and alerts) 7, 3 and 1 days before the Meeting Rooms trial ends while share
/// rests on it, and when share stops because the trial ended. Each notice is given once (Settings.ShareNotice).
/// </summary>
public class ShareWatch : BackgroundService
{
    readonly Store _store; readonly Licence _lic; readonly Alerts _alerts; readonly ILogger<ShareWatch> _log;
    public ShareWatch(Store store, Licence lic, Alerts alerts, ILogger<ShareWatch> log) { _store = store; _lic = lic; _alerts = alerts; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(20000, ct).ContinueWith(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try { Tick(); } catch (Exception e) { _log.LogWarning("Share watch: {Error}", e.Message); }
            await Task.Delay(TimeSpan.FromHours(1), ct).ContinueWith(_ => { });
        }
    }

    public void Tick()
    {
        var s = _lic.Share(); var st = _store.Settings;
        string? key = null, text = null;
        if (s.From == "rooms-trial" && s.DaysLeft is int d && d <= 7)
        {
            var step = d <= 1 ? 1 : d <= 3 ? 3 : 7;
            key = $"trial-{s.Until}-{step}";
            text = $"Wireless share stops in {d} day{(d == 1 ? "" : "s")}: it is on only because of the Meeting Rooms trial. It is not part of Video Wall; to keep it, buy Meeting Rooms or the Wireless share add-on.";
        }
        else if (s.From == "trial-ended") { key = $"ended-{s.Until}"; text = s.Note; }
        if (key == null || st.ShareNotice == key) return;
        st.ShareNotice = key; _store.SaveSettings(st);
        _store.Log(Actor.System, "Licence", text!, "Warning");
        try { _alerts.Notify(new Alerts.AlertEvent("Licence", "Wireless share", false, text!, DateTime.UtcNow)); } catch { }
    }
}
