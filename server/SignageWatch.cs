using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// 13 Dec 2026 (Sign Pro phase 2c): tells the people in charge when a screen goes offline (and when it is back), when its
/// storage is nearly full or when it runs hot, by email and WhatsApp. A screen outside its screen hours is not reported
/// as offline (it may be switched off at night). Each person gets only the screens of their groups.
/// </summary>
public class SignageWatch : BackgroundService
{
    readonly Store _store; readonly DigitalSignage _ds; readonly Alerts _alerts; readonly ILogger<SignageWatch> _log;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    public SignageWatch(Store store, DigitalSignage ds, Alerts alerts, ILogger<SignageWatch> log) { _store = store; _ds = ds; _alerts = alerts; _log = log; }
    class St { public bool Off; public DateTime OffSince; public DateTime LowAt; public DateTime HotAt; }
    readonly ConcurrentDictionary<string, St> _st = new();
    /// <summary>The last messages, newest first (for the console).</summary>
    public static readonly List<(DateTime at, string text, string result)> Recent = new();
    // Tests set WALLPRO_DSWATCH_FAST=1: checks every 2 s, and "minutes" of the offline delay count as seconds.
    static readonly bool Fast = Environment.GetEnvironmentVariable("WALLPRO_DSWATCH_FAST") == "1";
    public static TimeSpan Every = TimeSpan.FromSeconds(Fast ? 2 : 60);
    static TimeSpan Minutes(int m) => Fast ? TimeSpan.FromSeconds(m) : TimeSpan.FromMinutes(m);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(Every.TotalSeconds < 60 ? 3 : 90), ct); } catch { return; }   // screens report again after a restart
        while (!ct.IsCancellationRequested)
        {
            try { await Check(); } catch (Exception e) { _log.LogWarning("Sign Pro alerts: {e}", e.Message); }
            try { await Task.Delay(Every, ct); } catch { }
        }
    }

    public static bool InHours(DsPlayer p, DateTime local)
    {
        if (p.Hours.Count == 0) return true;
        int day = (int)local.DayOfWeek, min = local.Hour * 60 + local.Minute;
        return p.Hours.Any(h =>
        {
            if (!TimeSpan.TryParse(h.On, out var on) || !TimeSpan.TryParse(h.Off, out var off)) return true;
            int a = (int)on.TotalMinutes, z = (int)off.TotalMinutes; bool Ok(int d) => h.Days.Count == 0 || h.Days.Contains(d);
            return a < z ? Ok(day) && min >= a && min < z : (Ok(day) && min >= a) || (Ok((day + 6) % 7) && min < z);
        });
    }

    async Task Check()
    {
        var n = _store.Settings.DsNotify; if (!n.On) return;
        var now = DateTime.UtcNow; var local = DateTime.Now;
        foreach (var p in _store.DsPlayers.ToList())
        {
            var st = _st.GetOrAdd(p.Id, _ => new St());
            var l = _ds.LiveOf(p.Id); var seen = l?.Seen > p.LastSeen ? l.Seen : p.LastSeen;
            if (seen == null) continue;   // never connected yet
            var gone = now - seen.Value;
            if (!st.Off && gone > Minutes(Math.Clamp(n.OfflineMin, 2, 1440)) && InHours(p, local))
            {
                st.Off = true; st.OffSince = seen.Value;
                await Send(p, $"⚠ Sign Pro: screen \"{p.Name}\"{Where(p)} is offline since {seen.Value.ToLocalTime():HH:mm} ({Mins(gone)}).{(l?.Showing is { Length: > 0 } sh ? " It was showing " + sh + "." : "")}");
            }
            else if (st.Off && seen > st.OffSince)
            {
                st.Off = false;
                if (n.Back) await Send(p, $"✅ Sign Pro: screen \"{p.Name}\"{Where(p)} is back online after {Mins(now - st.OffSince)}.");
            }
            var d = l?.Dev;
            if (d != null && l!.Online)
            {
                long free = -1; try { free = (long?)d["freeMb"] ?? -1; } catch { }
                double temp = -1; try { temp = (double?)d["tempC"] ?? -1; } catch { }
                if (free >= 0 && free < n.StorageMb && now - st.LowAt > TimeSpan.FromHours(12)) { st.LowAt = now; await Send(p, $"⚠ Sign Pro: screen \"{p.Name}\"{Where(p)} has only {free} MB of storage left. Remove unused videos or use smaller files."); }
                if (temp >= n.TempC && n.TempC > 0 && now - st.HotAt > TimeSpan.FromHours(12)) { st.HotAt = now; await Send(p, $"⚠ Sign Pro: screen \"{p.Name}\"{Where(p)} is running hot ({temp:0} °C). Check that the box has air around it."); }
            }
        }
    }
    static string Where(DsPlayer p) => p.Groups.Count > 0 ? $" ({string.Join(", ", p.Groups)})" : "";
    static string Mins(TimeSpan t) => t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes} min" : t.TotalHours < 48 ? $"{(int)t.TotalHours} h {t.Minutes} min" : $"{(int)t.TotalDays} days";

    /// <summary>To everyone in charge of this screen; also into the event log and the general alert channels (webhook, SNMP).</summary>
    async Task Send(DsPlayer p, string text)
    {
        var n = _store.Settings.DsNotify;
        var who = n.Contacts.Where(c => c.Groups.Count == 0 || c.Groups.Any(g => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase))).ToList();
        var res = await Deliver(who, text);
        lock (Recent) { Recent.Insert(0, (DateTime.UtcNow, text, res)); if (Recent.Count > 50) Recent.RemoveAt(50); }
        _store.Log(Actor.System, "Signage alert", text + (res.Length > 0 ? $" ({res})" : ""), text.StartsWith("✅") ? "OK" : "Warning");
        _store.Touch("signage");
    }

    public async Task<string> Deliver(List<DsContact> who, string text)
    {
        var r = new List<string>();
        var mail = await _alerts.Mail(who.Select(c => c.Email), text.Length > 90 ? text[..90] + "…" : text, text + "\n\nOpen the console (Sign Pro → Screens) to see the screen.");
        if (mail.Length > 0) r.Add(mail);
        foreach (var c in who.Where(c => c.WhatsApp.Length > 0)) r.Add(await WhatsApp(c.WhatsApp, text));
        return string.Join("; ", r.Where(x => x.Length > 0));
    }

    public static string Number(string raw, string country)
    {
        var d = new string(raw.Where(char.IsDigit).ToArray());
        if (raw.TrimStart().StartsWith("+") || d.StartsWith("00")) return d.TrimStart('0');
        if (d.Length == 10 && country.Length > 0) return country + d;   // a local mobile number
        if (d.Length == 11 && d.StartsWith("0") && country.Length > 0) return country + d[1..];
        return d;
    }

    /// <summary>Through the WhatsApp gateway the customer uses (most Indian providers and the Meta Cloud API take an
    /// address or a JSON body with the number and the text).</summary>
    public async Task<string> WhatsApp(string to, string text)
    {
        var n = _store.Settings.DsNotify; var url = Secrets.Unprotect(n.WaUrl);
        if (string.IsNullOrWhiteSpace(url)) return "WhatsApp not sent: no WhatsApp gateway is set";
        var num = Number(to, n.Country);
        try
        {
            HttpResponseMessage resp;
            var u = url.Replace("{to}", Uri.EscapeDataString(num)).Replace("{text}", Uri.EscapeDataString(text));
            if (n.WaMethod == "POST")
            {
                var body = (n.WaBody.Length > 0 ? n.WaBody : "{\"to\":\"{to}\",\"text\":\"{text}\"}").Replace("{to}", JsonEncodedText.Encode(num).ToString()).Replace("{text}", JsonEncodedText.Encode(text).ToString());
                resp = await Http.PostAsync(u, new StringContent(body, Encoding.UTF8, "application/json"));
            }
            else resp = await Http.GetAsync(u);
            return resp.IsSuccessStatusCode ? $"WhatsApp sent to {num}" : $"WhatsApp to {num} failed: the gateway answered {(int)resp.StatusCode}";
        }
        catch (Exception e) { return $"WhatsApp to {num} failed: {e.Message}"; }
    }
}
