using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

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
    readonly SignageAudience _aud;
    public SignageWatch(Store store, DigitalSignage ds, Alerts alerts, SignageAudience aud, ILogger<SignageWatch> log) { _store = store; _ds = ds; _alerts = alerts; _aud = aud; _log = log; }
    class St { public bool Off; public DateTime OffSince; public DateTime LowAt; public DateTime HotAt; }
    readonly ConcurrentDictionary<string, St> _st = new();
    // 19 Dec 2026 (Adipoly: Android screens offline for hours): every time a screen was out of touch for over 3 minutes
    // goes in the activity log when it comes back (with or without the e-mail alerts), so there is a record of when.
    readonly ConcurrentDictionary<string, DateTime> _gone = new();
    readonly DateTime _up = DateTime.UtcNow;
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

    /// <summary>18 Dec 2026 (R4): each running campaign's proof-of-play report to its advertiser, Monday mornings and
    /// once on the day after it ends (when the campaign asks for it and the advertiser has an e-mail address).</summary>
    async Task AdReports()
    {
        if (_store.Settings.SmtpHost.Length == 0) return;
        var now = DateTime.Now; if (now.Hour < 8) return;
        foreach (var c in _store.Settings.DsCampaigns.Where(c => c.Status == "approved" && c.Report).ToList())
        {
            var adv = _store.Settings.DsAdvertisers.FirstOrDefault(a => a.Id == c.Advertiser); if (adv == null || adv.Email.Length == 0) continue;
            var from = DsAds.Day(c.From); var until = DsAds.Day(c.Until); if (from == null || until == null || from > now.Date) continue;
            var sent = DsAds.Day(c.ReportSent.Length >= 10 ? c.ReportSent[..10] : "");
            var final = until < now.Date && (sent == null || sent <= until);
            var weekly = until >= now.Date && now.DayOfWeek == DayOfWeek.Monday && from < now.Date && sent != now.Date;
            if (!final && !weekly) continue;
            var (n, _, _, _) = DsAds.Plays(_ds.Dir, c);
            var r = await _alerts.Mail(adv.Email.Split(',', ';').Select(e => e.Trim()), $"Proof of play: {c.Name}{(final ? " (final)" : "")}",
                $"Dear {(adv.Contact.Length > 0 ? adv.Contact : adv.Name)},\n\nYour campaign \"{c.Name}\" ({c.From} to {c.Until}) has played {n:N0} times{(final ? " in all" : " so far")}. The report is attached.\n\n{_store.Settings.DsAds.Seller}",
                new[] { ($"proof-of-play-{c.Id}.html", Encoding.UTF8.GetBytes(DsAds.ReportHtml(_store, _ds.Dir, c)), "text/html") });
            c.ReportSent = now.ToString("yyyy-MM-dd HH:mm"); _store.SaveSettings(_store.Settings);
            _store.Log(new Actor("", "system", ""), "Signage", $"Sent the {(final ? "final" : "weekly")} proof-of-play report of {c.Name} to {adv.Email}: {r}");
        }
    }

    DateTime _cleaned = DateTime.MinValue;
    async Task Check()
    {
        await WeeklyReport();
        try { await AdReports(); } catch (Exception e) { _log.LogDebug(e, "ad reports"); }
        // Once a day: proof of play, audience and proof photos past their keeping time.
        if (DateTime.UtcNow - _cleaned > TimeSpan.FromDays(1)) { _cleaned = DateTime.UtcNow; try { _ds.Clean(); } catch { } }
        if (DateTime.UtcNow - _up > TimeSpan.FromMinutes(5)) foreach (var p in _store.DsPlayers.ToList())
        {
            var l = _ds.LiveOf(p.Id); if (l == null) continue;
            var quiet = DateTime.UtcNow - l.Seen;
            if (quiet > TimeSpan.FromMinutes(3)) _gone.TryAdd(p.Id, l.Seen);
            else if (_gone.TryRemove(p.Id, out var from) && l.Seen - from > TimeSpan.FromMinutes(3))
                _store.Log(new Actor("", "system", ""), "Signage", $"Screen {p.Name} was out of touch from {DigitalSignage.ToZone(p, from):HH:mm} to {DigitalSignage.ToZone(p, l.Seen):HH:mm} ({Mins(l.Seen - from)})");
        }
        var n = _store.Settings.DsNotify; if (!n.On) return;
        var now = DateTime.UtcNow; var local = DateTime.Now;
        foreach (var p in _store.DsPlayers.Where(x => !x.Sim).ToList())   // 24 Dec 2026: virtual screens send no alerts
        {
            var st = _st.GetOrAdd(p.Id, _ => new St());
            var l = _ds.LiveOf(p.Id); var seen = l?.Seen > p.LastSeen ? l.Seen : p.LastSeen;
            if (seen == null) continue;   // never connected yet
            var gone = now - seen.Value;
            if (!st.Off && gone > Minutes(Math.Clamp(n.OfflineMin, 2, 1440)) && InHours(p, DigitalSignage.LocalNow(p)))
            {
                st.Off = true; st.OffSince = seen.Value;
                await Send(p, $"⚠ Sign Pro: screen \"{p.Name}\"{Where(p)} is offline since {DigitalSignage.ToZone(p, seen.Value):HH:mm} ({Mins(gone)}).{(l?.Showing is { Length: > 0 } sh ? " It was showing " + sh + "." : "")}");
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
    /// <summary>13 Dec 2026: the proof-of-play report by email, once a week (that morning, for the seven days before).</summary>
    async Task WeeklyReport(bool force = false)
    {
        var m = _store.Settings.DsReportMail; var local = DateTime.Now;
        if (!force && (!m.On || (int)local.DayOfWeek != m.Day || local.Hour < 7 || m.LastSent == local.ToString("yyyy-MM-dd"))) return;
        var r = await SendReport(m);
        if (!force) { m.LastSent = local.ToString("yyyy-MM-dd"); _store.SaveSettings(_store.Settings); }
        _store.Log(Actor.System, "Signage", "Weekly proof-of-play report: " + r);
    }
    public async Task<string> SendReport(DsReportMail m)
    {
        var to = DateTime.Now.Date.AddDays(-1); var from = to.AddDays(-6);
        HashSet<string>? only = m.Groups.Count > 0 ? _store.DsPlayers.Where(p => p.Groups.Any(g => m.Groups.Contains(g, StringComparer.OrdinalIgnoreCase))).Select(p => p.Id).ToHashSet() : null;
        var rep = JsonSerializer.SerializeToNode(_ds.PlayReport(from, to, only, m.Q, m.Tag), Json.Opts)!;
        var items = rep["items"]!.AsArray(); var players = rep["players"]!.AsArray(); var cells = rep["cells"]!.AsArray();
        string Nm(string id) => _store.DsPlayers.FirstOrDefault(p => p.Id == id)?.Name ?? id;
        // 13 Dec 2026: the audience counter's views and seconds looked per item (0 where screens do not count viewers).
        var au = JsonSerializer.SerializeToNode(_aud.Report(from, to, only), Json.Opts)!;
        var auItems = (au["items"] as JsonArray ?? new()).ToDictionary(x => (string)x!["item"]!, x => x!);
        var csv = new StringBuilder("Content,Kind,Plays,Seconds on screen,Views,Seconds looked\r\n");
        foreach (var i in items) { var a = auItems.GetValueOrDefault((string)i!["item"]!); csv.Append($"\"{((string?)i!["name"] ?? "").Replace("\"", "\"\"")}\",{i["kind"]},{i["plays"]},{i["secs"]},{a?["views"] ?? 0},{a?["lookSecs"] ?? 0}\r\n"); }
        csv.Append("\r\nContent,Screen,Plays,Seconds on screen\r\n");
        var names = items.ToDictionary(i => (string)i!["item"]!, i => (string?)i!["name"] ?? "");
        foreach (var c in cells) csv.Append($"\"{names.GetValueOrDefault((string)c!["item"]!, "").Replace("\"", "\"\"")}\",\"{Nm((string)c["player"]!)}\",{c["plays"]},{c["secs"]}\r\n");
        csv.Append("\r\nScreen,Plays,Online minutes,Online %\r\n");
        foreach (var p in players) csv.Append($"\"{p!["name"]}\",{p["plays"]},{p["onlineMin"]},{p["uptimePct"]}\r\n");
        var total = items.Sum(i => (int)i!["plays"]!); var secs = items.Sum(i => (long)i!["secs"]!);
        var body = new StringBuilder();
        body.AppendLine($"Proof of play, {from:d MMM} to {to:d MMM yyyy}{(m.Tag.Length > 0 ? ", campaign " + m.Tag : m.Q.Length > 0 ? ", content \"" + m.Q + "\"" : "")}{(m.Groups.Count > 0 ? ", screens in " + string.Join(", ", m.Groups) : "")}.");
        body.AppendLine(); body.AppendLine($"{total} plays, {secs / 3600.0:0.0} hours on screen, on {players.Count(p => (int)p!["plays"]! > 0)} screens.");
        if ((int?)au["views"] is > 0) body.AppendLine($"{au["views"]} people looked at the screens ({(double)au["lookSecs"]! / 60:0} minutes in all).");
        body.AppendLine(); foreach (var i in items.Take(15)) body.AppendLine($"  {i!["name"]}: {i["plays"]} plays, {(long)i["secs"]! / 60} min");
        body.AppendLine(); body.AppendLine("The attached CSV has every item, every screen and how long each screen was online.");
        return await _alerts.Mail(m.To.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries), $"Proof of play {from:d MMM}–{to:d MMM yyyy}", body.ToString(),
            new[] { ($"proof-of-play-{from:yyyy-MM-dd}-to-{to:yyyy-MM-dd}.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv") });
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
