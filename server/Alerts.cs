using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// Health alerts (0.4): email and/or a webhook when a source on the wall, the wall engine or a screen fails, and again
/// when it recovers. Problems must last AlertDelaySec; events found together go out in one message, at most one
/// message every two minutes.
/// </summary>
public class Alerts : BackgroundService
{
    readonly Store _store;
    readonly EngineLink _link;
    readonly ScreenControl _screens;
    readonly Health _health;
    readonly ILogger<Alerts> _log;
    /// <summary>Problems that have lasted long enough to be reported and have not cleared (for SNMP and the API).</summary>
    public static List<AlertEvent> Active { get; private set; } = new();
    /// <summary>Every alert as it is raised (SNMP traps listen here).</summary>
    public static event Action<AlertEvent>? Raised;
    readonly Dictionary<string, (DateTime since, bool alerted, string detail)> _bad = new();
    readonly List<AlertEvent> _queue = new();
    DateTime _lastSend = DateTime.MinValue, _lastScreenCheck = DateTime.UtcNow;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public record AlertEvent(string Kind, string Name, bool Ok, string Detail, DateTime At);

    public Alerts(Store store, EngineLink link, ScreenControl screens, Health health, Supervisor sup, ILogger<Alerts> log) { _store = store; _link = link; _screens = screens; _health = health; _sup = sup; _log = log; }
    readonly Supervisor _sup;

    public bool Configured => !string.IsNullOrWhiteSpace(_store.Settings.AlertWebhook) || (!string.IsNullOrWhiteSpace(_store.Settings.SmtpHost) && !string.IsNullOrWhiteSpace(_store.Settings.AlertTo));

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(20000, ct).ContinueWith(_ => { });  // let the engine start before judging anything
        while (!ct.IsCancellationRequested)
        {
            try { Check(); await Flush(false); } catch (Exception e) { _log.LogWarning("Alerts: {Msg}", e.Message); }
            await Task.Delay(5000, ct).ContinueWith(_ => { });
        }
    }

    void Check()
    {
        var st = _store.Settings;
        var delay = TimeSpan.FromSeconds(Math.Clamp(st.AlertDelaySec, 10, 3600));
        var now = DateTime.UtcNow;
        var problems = new Dictionary<string, (string kind, string name, string detail)>();
        // 14 Dec 2026: no wall alerts (engine, black or frozen picture, sources) during maintenance: the technician did it.
        var maint = st.Maintenance.On || _sup.Paused;
        if (st.AlertEngine && !_link.Connected && OperatingSystem.IsWindows() && !maint)
            problems["engine"] = ("Engine", "Wall engine", "The wall engine is not running or not answering");
        if (st.AlertSources && _link.Connected && !maint)
        {
            var lay = _store.OnWallLayout;
            foreach (var id in (lay?.Wins.Select(w => w.Src) ?? Enumerable.Empty<string>()).Distinct())
            {
                var s = _store.Sources.FirstOrDefault(x => x.Id == id);
                if (s == null || SourceTypes.Generated(s.Type) || SourceTypes.Room(s.Type) || s.Type is SourceTypes.Image or SourceTypes.Cycle) continue;
                if (s.State is "nosignal" or "error" or "connecting" or "unsupported")
                    problems["src:" + s.Id] = ("Source", s.Name, $"{(s.State == "nosignal" ? "No signal" : s.State == "connecting" ? "Not connecting" : "Error")}{(string.IsNullOrEmpty(s.Fmt) ? "" : ": " + s.Fmt)}");
            }
        }
        // 1.2 picture health of the sources on the wall: a camera or input whose picture stops changing, or goes black.
        if (_link.Connected && !maint && (st.AlertFrozenSec > 0 || st.AlertBlackSec > 0))
            foreach (var id in (_store.OnWallLayout?.Wins.Select(w => w.Src) ?? Enumerable.Empty<string>()).Distinct())
            {
                var s = _store.Sources.FirstOrDefault(x => x.Id == id);
                if (s == null || !_store.Picture.TryGetValue(id, out var pic)) continue;
                // Frozen: cameras and streams only (a computer on an HDMI input often shows a still picture on purpose).
                if (st.AlertFrozenSec > 0 && s.Type == SourceTypes.Stream && pic.still >= st.AlertFrozenSec)
                    problems["pic:" + s.Id] = ("Source", s.Name, $"Picture frozen for {pic.still} s");
                else if (st.AlertBlackSec > 0 && s.Type is SourceTypes.Stream or SourceTypes.Hdmi or SourceTypes.Media or SourceTypes.Desktop && pic.black >= st.AlertBlackSec)
                    problems["pic:" + s.Id] = ("Source", s.Name, $"Picture black for {pic.black} s");
            }
        // 1.2: a display output that was there before has gone (cable out, screen off at the mains, output failed).
        if (st.AlertDisplays && _link.Connected)
            foreach (var o in _store.MissingOutputs) problems["out:" + o] = ("Display", o, "This display output is not connected any more");
        if (st.AlertScreens && _store.Screens.Count > 0)
        {
            if (now - _lastScreenCheck > TimeSpan.FromMinutes(5)) { _lastScreenCheck = now; _ = _screens.Refresh(); }
            foreach (var x in _store.Screens.Where(x => x.State == "error"))
                problems["scr:" + x.Id] = ("Screen", x.Name, "Does not answer: " + x.Detail);
        }
        // 1.3: recordings stopped or about to stop because the recordings drive is full.
        if (_store.RecordProblem is string rp) problems["rec"] = ("Recording", "Recordings", rp);
        if (st.AlertHardware)
            foreach (var (key, hp) in _health.Problems()) problems[key] = ("Hardware", hp.name, hp.detail);
        foreach (var (key, p) in problems)
        {
            if (!_bad.TryGetValue(key, out var b)) { _bad[key] = (now, false, p.detail); continue; }
            if (!b.alerted && now - b.since >= delay)
            {
                _bad[key] = (b.since, true, p.detail);
                Raise(new AlertEvent(p.kind, p.name, false, p.detail, now));
            }
        }
        foreach (var key in _bad.Keys.Where(k => !problems.ContainsKey(k)).ToList())
        {
            var b = _bad[key]; _bad.Remove(key);
            if (!b.alerted) continue;
            var name = key == "engine" ? "Wall engine" : key.StartsWith("src:") || key.StartsWith("pic:") ? _store.Sources.FirstOrDefault(x => x.Id == key[4..])?.Name ?? "A source"
                : key.StartsWith("out:") ? key[4..] : _store.Screens.FirstOrDefault(x => x.Id == key[4..])?.Name ?? "A screen";
            if (key.StartsWith("hw:")) name = HwName(key);
            if (key == "rec") name = "Recordings";
            Raise(new AlertEvent(Kind(key), name, true, key.StartsWith("hw:") ? "Back within limits" : key.StartsWith("pic:") ? "Picture moving again" : key.StartsWith("out:") ? "Connected again" : key == "rec" ? "Enough space again" : "Working again", now));
        }
        Active = _bad.Where(kv => kv.Value.alerted).Select(kv => new AlertEvent(Kind(kv.Key), Name(kv.Key, problems), false, kv.Value.detail, kv.Value.since)).ToList();
    }

    static string Kind(string key) => key == "engine" ? "Engine" : key == "rec" ? "Recording" : key.StartsWith("src:") || key.StartsWith("pic:") ? "Source" : key.StartsWith("hw:") ? "Hardware" : key.StartsWith("out:") ? "Display" : "Screen";
    static string Name(string key, Dictionary<string, (string kind, string name, string detail)> p) => p.TryGetValue(key, out var x) ? x.name : key;
    string HwName(string key) => key.StartsWith("hw:disk:") ? "Disk " + key[8..] : key.StartsWith("hw:gputemp") ? (_health.Now.Gpus.FirstOrDefault()?.Name ?? "Graphics card") : key == "hw:mem" ? "Memory" : "Processor";

    /// <summary>Sends an event through the alert channels (email, webhook, SNMP trap) like a problem would.</summary>
    public void Notify(AlertEvent e) => Raise(e);

    void Raise(AlertEvent e)
    {
        // 28 Dec 2026: the standby controller of a pair sees the same cameras and screens; the active one reports them.
        if (Redundancy.Standby && e.Kind is "Source" or "Screen") { _store.Log(Actor.System, "Alert", $"{e.Name}: {e.Detail} (standby controller: not sent)", "Info"); return; }
        // 1.1: during maintenance, problems are only written to the event log (alarms raised by hand still go out).
        if (e.Kind != "Alarm" && Scheduler.MaintenanceNow(_store) is string m) { _store.Log(Actor.System, "Alert", $"{e.Name}: {e.Detail} (not sent: {m})", e.Ok ? "OK" : "Info"); return; }
        _store.Log(Actor.System, "Alert", $"{e.Name}: {e.Detail}", e.Ok ? "OK" : "Warning");
        lock (_queue) _queue.Add(e);
        try { Raised?.Invoke(e); } catch { }
    }

    /// <summary>13 Dec 2026: an email through the alert mail server to chosen people (Sign Pro alerts).</summary>
    public async Task<string> Mail(IEnumerable<string> to, string subject, string body, (string name, byte[] data, string type)[]? files = null, string? fromName = null)
    {
        var st = _store.Settings; var list = to.Where(x => x.Contains('@')).Distinct().ToList();
        if (list.Count == 0) return "";
        // 16 Dec 2026: Sign Pro Cloud customers use Hipersign's mailbox (SMTP_* from the host) unless they set their own.
        string E(string n) => Environment.GetEnvironmentVariable(n) ?? "";
        var useHost = string.IsNullOrWhiteSpace(st.SmtpHost) && E("SMTP_HOST").Length > 0;
        var host = useHost ? E("SMTP_HOST") : st.SmtpHost; var port = useHost ? (int.TryParse(E("SMTP_PORT"), out var hp) ? hp : 587) : st.SmtpPort;
        var tls = useHost ? E("SMTP_TLS") != "0" : st.SmtpTls; var user = useHost ? E("SMTP_USER") : st.SmtpUser;
        var pass = useHost ? E("SMTP_PASS") : Secrets.Unprotect(st.SmtpSecret) ?? ""; var from = useHost ? (E("SMTP_FROM") is { Length: > 0 } sf ? sf : user) : st.AlertFrom;
        if (string.IsNullOrWhiteSpace(host)) return "email not sent: no mail server is set (System → Alerts)";
        try
        {
            using var msg = new MailMessage { From = new MailAddress(string.IsNullOrWhiteSpace(from) ? (string.IsNullOrWhiteSpace(user) ? "signpro@localhost" : user) : from, fromName ?? "Hipersign Sign Pro"), Subject = subject, Body = body };
            foreach (var t in list) msg.To.Add(t);
            foreach (var f in files ?? Array.Empty<(string, byte[], string)>()) msg.Attachments.Add(new Attachment(new MemoryStream(f.data), f.name, f.type));
#pragma warning disable SYSLIB0014
            using var smtp = new SmtpClient(host, port > 0 ? port : 587) { EnableSsl = tls, Timeout = 30000 };
#pragma warning restore SYSLIB0014
            if (!string.IsNullOrWhiteSpace(user)) smtp.Credentials = new NetworkCredential(user, pass);
            await smtp.SendMailAsync(msg);
            return "email sent to " + string.Join(", ", list);
        }
        catch (Exception e) { return "email failed: " + (e.InnerException?.Message ?? e.Message); }
    }

    public async Task<string> Test(Actor who)
    {
        if (!Configured) return "Set an email address and mail server, or a webhook, first.";
        lock (_queue) _queue.Add(new AlertEvent("Test", "Test alert", true, $"Sent by {who.Name} from the Wall Pro console", DateTime.UtcNow));
        var r = await Flush(true);
        _lastSend = DateTime.MinValue;  // a test never holds back a real alert
        return r;
    }

    async Task<string> Flush(bool now)
    {
        List<AlertEvent> batch;
        lock (_queue)
        {
            if (_queue.Count == 0) return "Nothing to send";
            if (!now && DateTime.UtcNow - _lastSend < TimeSpan.FromMinutes(2)) return "Waiting";
            batch = _queue.ToList(); _queue.Clear();
        }
        if (!Configured) return "Alerts are not set up";
        _lastSend = DateTime.UtcNow;
        var st = _store.Settings; var results = new List<string>();
        var host = Environment.MachineName;
        var bad = batch.Count(e => !e.Ok);
        var subject = bad > 0 ? $"[Wall Pro {host}] {bad} problem{(bad == 1 ? "" : "s")}: {batch.First(e => !e.Ok).Name}" : $"[Wall Pro {host}] {batch[0].Name}: {batch[0].Detail}";
        if (!string.IsNullOrWhiteSpace(st.AlertWebhook))
        {
            try
            {
                var body = JsonSerializer.Serialize(new { controller = host, @event = "wallpro.alert", text = subject, events = batch.Select(e => new { e.Kind, e.Name, ok = e.Ok, e.Detail, at = e.At.ToString("o") }) }, Json.Opts);
                var r = await Http.PostAsync(st.AlertWebhook, new StringContent(body, Encoding.UTF8, "application/json"));
                results.Add(r.IsSuccessStatusCode ? "webhook sent" : $"webhook answered {(int)r.StatusCode}");
            }
            catch (Exception e) { results.Add("webhook failed: " + e.Message); }
        }
        if (!string.IsNullOrWhiteSpace(st.SmtpHost) && !string.IsNullOrWhiteSpace(st.AlertTo))
        {
            try
            {
                var text = new StringBuilder();
                text.AppendLine($"Hipersign Pro Suite on {host}:");
                text.AppendLine();
                foreach (var e in batch) text.AppendLine($"{e.At.ToLocalTime():yyyy-MM-dd HH:mm:ss}  {(e.Ok ? "OK     " : "PROBLEM")}  {e.Name}: {e.Detail}");
                text.AppendLine();
                text.AppendLine("Open the console to see the wall and the event log.");
                using var msg = new MailMessage { From = new MailAddress(string.IsNullOrWhiteSpace(st.AlertFrom) ? (string.IsNullOrWhiteSpace(st.SmtpUser) ? "wallpro@localhost" : st.SmtpUser) : st.AlertFrom, "Hipersign Wall Pro"), Subject = subject, Body = text.ToString() };
                foreach (var to in st.AlertTo.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) msg.To.Add(to);
#pragma warning disable SYSLIB0014
                using var smtp = new SmtpClient(st.SmtpHost, st.SmtpPort > 0 ? st.SmtpPort : 587) { EnableSsl = st.SmtpTls, Timeout = 15000 };
#pragma warning restore SYSLIB0014
                if (!string.IsNullOrWhiteSpace(st.SmtpUser)) smtp.Credentials = new NetworkCredential(st.SmtpUser, Secrets.Unprotect(st.SmtpSecret) ?? "");
                await smtp.SendMailAsync(msg);
                results.Add("email sent to " + st.AlertTo);
            }
            catch (Exception e) { results.Add("email failed: " + (e.InnerException?.Message ?? e.Message)); }
        }
        var summary = string.Join("; ", results);
        if (results.Any(r => r.Contains("failed") || r.Contains("answered"))) _store.Log(Actor.System, "Alert", "Could not deliver alerts: " + summary, "Warning");
        return summary;
    }
}
