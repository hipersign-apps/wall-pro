using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>A place that is told when something happens (18 Dec 2026, Sign Pro R3: webhooks).</summary>
public class WebhookSub
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool On { get; set; } = true;
    /// <summary>Event names, or "*" for all.</summary>
    public List<string> Events { get; set; } = new();
    /// <summary>The signing secret (protected); shown once when made.</summary>
    public string? Secret { get; set; }
}

/// <summary>
/// 18 Dec 2026 (Sign Pro R3, competitor plan "API"): webhooks. Other systems (an ERP, a helpdesk, Slack or Teams through
/// Zapier or Power Automate, a monitoring tool) are told when a screen goes offline or comes back, when an alert starts
/// or ends on the screens, and each morning when yesterday's proof-of-play is ready. Each call is a JSON POST signed
/// with the subscription's secret (HMAC-SHA256, like Stripe): header X-Hipersign-Signature: t=unix,v1=hex(hmac(t + "." + body)).
/// A call that fails is tried again after 10 s and 60 s. The last 100 calls are kept for the API page.
/// </summary>
public class Webhooks : BackgroundService
{
    public static readonly string[] EventNames = { "screen.offline", "screen.online", "alert.started", "alert.ended", "proof_of_play.ready", "content.published", "campaign.pending",
        "queue.joined", "queue.called", "queue.finished", "queue.left", "queue.low_rating", "queue.warning" };
    readonly Store _store; readonly DigitalSignage _ds; readonly ILogger<Webhooks> _log;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public record Delivery(string Id, string Sub, string Event, DateTime At, int Status, string Result, int Tries);
    public readonly ConcurrentQueue<Delivery> Recent = new();
    readonly System.Threading.Channels.Channel<(WebhookSub sub, string ev, string body, string id)> _q = System.Threading.Channels.Channel.CreateUnbounded<(WebhookSub, string, string, string)>();
    readonly Dictionary<string, bool> _online = new(); HashSet<string>? _alerts; string _potDay = "";
    static bool Fast => Environment.GetEnvironmentVariable("WALLPRO_DSWATCH_FAST") == "1";
    public Webhooks(Store store, DigitalSignage ds, ILogger<Webhooks> log) { _store = store; _ds = ds; _log = log; _potDay = DateTime.Now.ToString("yyyy-MM-dd"); }

    List<WebhookSub> Subs => _store.Settings.Webhooks;
    bool Wants(string ev) => Subs.Any(s => s.On && (s.Events.Contains("*") || s.Events.Contains(ev)));

    /// <summary>Queue an event for every subscription that wants it (or only one, for "Send a test").</summary>
    public int Fire(string ev, object data, WebhookSub? only = null)
    {
        var n = 0;
        foreach (var s in only != null ? new List<WebhookSub> { only } : Subs.Where(s => s.On && (s.Events.Contains("*") || s.Events.Contains(ev))).ToList())
        {
            var id = "wh_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
            var body = JsonSerializer.Serialize(new { id, @event = ev, at = DateTime.UtcNow.ToString("o"), site = Site(), data }, Json.Opts);
            _q.Writer.TryWrite((s, ev, body, id)); n++;
        }
        return n;
    }
    static string Site() => Environment.GetEnvironmentVariable("SIGNPRO_SITE") is { Length: > 0 } s ? s : Environment.MachineName;
    public static string Sign(string secret, long t, string body) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(t + "." + body))).ToLowerInvariant();

    async Task Send(WebhookSub s, string ev, string body, string id, CancellationToken stop)
    {
        var secret = Secrets.Unprotect(s.Secret) ?? "";
        int status = 0; string result = ""; int tries = 0;
        foreach (var wait in Fast ? new[] { 0, 1, 2 } : new[] { 0, 10, 60 })
        {
            if (wait > 0) await Task.Delay(TimeSpan.FromSeconds(wait), stop);
            tries++;
            try
            {
                var t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                using var req = new HttpRequestMessage(HttpMethod.Post, s.Url) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                req.Headers.Add("X-Hipersign-Event", ev); req.Headers.Add("X-Hipersign-Delivery", id);
                req.Headers.Add("X-Hipersign-Signature", $"t={t},v1={Sign(secret, t, body)}");
                req.Headers.UserAgent.ParseAdd("Hipersign-Webhooks/1.0");
                using var r = await Http.SendAsync(req, stop);
                status = (int)r.StatusCode; result = r.IsSuccessStatusCode ? "delivered" : $"answered {status}";
                if (r.IsSuccessStatusCode || status is >= 400 and < 500 and not 408 and not 429) break;   // a 4xx other than 408/429 will not get better
            }
            catch (Exception e) when (!stop.IsCancellationRequested) { status = 0; result = "failed: " + e.Message; }
        }
        Recent.Enqueue(new Delivery(id, s.Id, ev, DateTime.UtcNow, status, result, tries));
        while (Recent.Count > 100) Recent.TryDequeue(out _);
        if (status is < 200 or >= 300) _log.LogWarning("Webhook {Event} to {Name} {Result}", ev, s.Name, result);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        _ = Task.Run(async () =>
        {
            await foreach (var (s, ev, body, id) in _q.Reader.ReadAllAsync(stop))
                _ = Send(s, ev, body, id, stop);   // calls run side by side; one slow receiver does not hold the others
        }, stop);
        while (!stop.IsCancellationRequested)
        {
            try { Watch(); } catch (Exception e) { _log.LogDebug(e, "webhook watch"); }
            try { await Task.Delay(TimeSpan.FromSeconds(Fast ? 1 : 15), stop); } catch { break; }
        }
    }

    /// <summary>Screens going offline and back, alerts starting and ending, yesterday's proof of play.</summary>
    void Watch()
    {
        var now = DateTime.UtcNow;
        // The alerts on the screens are followed even with no webhook, so one made right after a webhook is added is
        // still seen as new (18 Dec 2026: CI found that race).
        var active0 = _store.DsAlerts.Where(a => a.Until == null || a.Until > now).ToList();
        if (Subs.Count == 0) { _alerts = active0.Select(a => a.Id).ToHashSet(); return; }
        if (Wants("screen.offline") || Wants("screen.online"))
        {
            var mins = Math.Clamp(_store.Settings.DsNotify.OfflineMin, 2, 1440); var limit = Fast ? TimeSpan.FromSeconds(mins) : TimeSpan.FromMinutes(mins);
            foreach (var p in _store.DsPlayers.ToList())
            {
                var l = _ds.LiveOf(p.Id); var seen = l?.Seen > p.LastSeen ? l.Seen : p.LastSeen; if (seen == null) continue;
                var on = now - seen.Value <= limit;
                if (_online.TryGetValue(p.Id, out var was) && was != on)
                    Fire(on ? "screen.online" : "screen.offline", new { screen = new { p.Id, p.Name, p.Groups }, lastSeen = seen.Value.ToString("o"), showing = l?.Showing });
                _online[p.Id] = on;
            }
        }
        var active = _store.DsAlerts.Where(a => a.Until == null || a.Until > now).ToList();
        var ids = active.Select(a => a.Id).ToHashSet();
        if (_alerts != null)
        {
            foreach (var a in active.Where(a => !_alerts.Contains(a.Id))) Fire("alert.started", new { alert = new { a.Id, a.Text, a.Style, a.Pos, a.Groups, a.Players, a.By, since = a.Since.ToString("o"), until = a.Until?.ToString("o") } });
            foreach (var id in _alerts.Where(i => !ids.Contains(i))) Fire("alert.ended", new { alert = new { id } });
        }
        _alerts = ids;
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        if (today != _potDay && DateTime.Now.TimeOfDay > TimeSpan.FromMinutes(5))
        {
            _potDay = today;
            if (Wants("proof_of_play.ready")) PotReady(DateTime.Now.Date.AddDays(-1));
        }
    }
    public int PotReady(DateTime day) => Fire("proof_of_play.ready", new { day = day.ToString("yyyy-MM-dd"), report = _ds.PlayReport(day, day), link = $"/api/ds/reports?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}" });

    public static string NewSecret() => "whsec_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
}
