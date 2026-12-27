using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>25 Dec 2026, Queue Pro: the running branches, the clock (day change, reminders, privacy, reports by e-mail) and
/// what follows a call (messages, webhooks, Sign Pro's Now serving counters).</summary>
public class QueueService : BackgroundService
{
    public readonly QueueDb Db; public readonly QueueSend Send; public readonly ConcurrentDictionary<string, QueueRun> Runs = new(); public readonly List<QDevice> Devices;
    readonly Webhooks _hooks; readonly DigitalSignage _ds; readonly Alerts _mail; readonly Store _store; readonly Licence _lic; readonly ILogger<QueueService> _log;
    public QueueService(Store store, Webhooks hooks, DigitalSignage ds, Alerts mail, Licence lic, ILogger<QueueService> log)
    {
        _store = store; _hooks = hooks; _ds = ds; _mail = mail; _lic = lic; _log = log; Db = new QueueDb(store.DataDir); Send = new QueueSend(Db, mail, store); Devices = Db.Docs<QDevice>("device");
        foreach (var b in Db.Docs<QBranch>("branch")) Add(b);
    }
    public QueueRun Add(QBranch b) { var r = new QueueRun(b, Db); r.Happened += On; Runs[b.Id] = r; return r; }
    /// <summary>Branches in the order they were made; practice branches last.</summary>
    public IEnumerable<QueueRun> List => Runs.Values.OrderBy(r => r.B.Demo).ThenBy(r => r.B.Id, StringComparer.Ordinal);
    public string? Locked => _lic.Locked("queue") ? "Queue Pro" : null;
    /// <summary>The licence counts counters that are open at the same time, in all branches (practice branches are free).</summary>
    public string? CounterLimit() { var p = _lic.ProductState("queue"); if (p.State != "licensed" || p.Qty <= 0) return null; var n = Runs.Values.Where(r => !r.B.Demo).Sum(r => r.B.Cn.Count(c => c.Open && !c.Del)); return n >= p.Qty ? $"The Queue Pro licence is for {p.Qty} open counters. Close one, or ask your supplier for more." : null; }

    public static string Base(QueueRun r, string? req = null) => r.B.Set.Base.Length > 0 ? r.B.Set.Base.TrimEnd('/') : req ?? LastBase; public static string LastBase = "";
    public string Link(QueueRun r, QTicket t) => Base(r) is { Length: > 0 } b ? $"{b}/q/t/{t.Tok}" : "";
    void On(QueueRun r, string ev, QTicket t)
    {
        var name = QueueRun.L(r.B.N, t.Lang);
        if (ev is "called" or "recalled" && r.B.Set.Sign && !r.B.Demo && t.C is int c) try { _ds.Counter($"{QueueRun.L(r.B.N, "en")} {r.Point(c)}", t.No, null); } catch { }
        if (!t.Sim && ev is "joined" && t.Ch != "chat") Tell(r, "join", t); if (!t.Sim && ev == "called") Tell(r, "call", t);
        if (r.B.Demo) return;
        var data = new { branch = r.B.Id, branchName = QueueRun.L(r.B.N, "en"), ticket = t.No, service = QueueRun.L(r.B.Svc[t.S].N, "en"), channel = t.Ch, priority = t.Cls, counter = t.C is int k ? r.Point(k) : null, waited = t.W1 is double w ? Math.Round(w, 1) : (double?)null, status = t.St, rating = t.Rate > 0 ? t.Rate : (int?)null, comment = t.Cmt.Length > 0 ? t.Cmt : null, day = r.B.Day };
        var n = ev switch { "joined" => "queue.joined", "called" => "queue.called", "finished" => "queue.finished", "noshow" => "queue.noshow", "low" => "queue.low_rating", _ => null }; if (n != null) _hooks.Fire(n, data);
        if (ev == "low" && r.B.Set.MailTo.Length > 0) _ = _mail.Mail(r.B.Set.MailTo.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries), $"{QueueRun.L(r.B.N, "en")}: {t.Rate}/5 – {t.No}", $"{t.No} · {QueueRun.L(r.B.Svc[t.S].N, "en")} · {t.Rate}/5\n{t.Cmt}", null, "Queue Pro");
    }
    public void Low(QueueRun r, QTicket t) => On(r, "low", t);
    public void Tell(QueueRun r, string kind, QTicket t)
    {
        string text = "", link = Link(r, t); string[] v = Array.Empty<string>();
        r.Do(() => { var vars = QueueSend.Vars(r, t, link); text = QueueSend.Text(r.B, kind, t.Lang, vars); t.Msg.Add(new QMsg { F = "us", X = QueueSend.Text(r.B, kind, t.Lang, vars.Select(x => x.Item1 == "link" ? ("link", "") : x).ToArray()), T = r.Now, K = kind }); r.DirtyT(t); v = kind == "call" ? new[] { t.No, vars[3].Item2 } : kind == "join" ? new[] { t.No, vars[1].Item2, vars[2].Item2, link } : new[] { t.No }; });
        if (t.Phone.Length + t.Email.Length + t.Wa.Length > 0) Send.Send(kind, text, t.Lang, t.Phone, t.Email, t.Wa, QueueRun.L(r.B.N, t.Lang), t.No, v);
    }
    public void TellAppt(QueueRun r, string kind, QAppt a)
    { if (r.B.Demo) return;
        var b = Base(r); var day = DateTime.Parse(a.Day, CultureInfo.InvariantCulture).ToString("d MMM yyyy", CultureInfo.InvariantCulture); if (a.Lang != "en") day = a.Day;
        var text = QueueSend.Text(r.B, kind, a.Lang, ("service", QueueRun.L(r.B.Svc[a.S].N, a.Lang)), ("day", day), ("time", Hm(a.T)), ("code", a.Code), ("link", b.Length > 0 ? $"{b}/q/a/{a.Tok}" : ""));
        if (a.Phone.Length + a.Email.Length > 0) Send.Send(kind, text, a.Lang, a.Phone, a.Email, "", QueueRun.L(r.B.N, a.Lang), a.Code);
    }
    public static string Hm(double t) => $"{(int)t / 60:00}:{(int)t % 60:00}";

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var last = DateTime.UtcNow; var slow = DateTime.MinValue; await Task.Yield();
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(1000, stop); } catch { return; }
            var now = DateTime.UtcNow; var d = Math.Min(5, (now - last).TotalSeconds); last = now; var minute = now - slow > TimeSpan.FromSeconds(20); if (minute) slow = now;
            foreach (var r in Runs.Values)
                try
                {
                    if (r.B.Demo) r.DemoTick(d);
                    else if (r.NewDay()) { var n = Db.Forget(r.B.Id, r.Local().AddDays(-r.B.Set.KeepDays).ToString("yyyy-MM-dd"), r.Local().AddDays(-800).ToString("yyyy-MM-dd")); _store.Log(Actor.System, "Queue", $"{QueueRun.L(r.B.N, "en")}: a new day{(n > 0 ? $"; personal details removed from {n} old tickets" : "")}"); }
                    // "almost your turn", once per ticket
                    foreach (var t in r.Read(() => r.Tk.Where(t => t.St == "wait" && !t.Sim && r.Now - t.T0 > 1 && !t.Msg.Any(m => m.K == "soon")).Where(t => r.Ahead(t) < 2 && (r.Eta(t) ?? 99) < 5).ToList())) Tell(r, "soon", t);
                    if (minute && !r.B.Demo) Minute(r);
                }
                catch (Exception e) { _log.LogError(e, "Queue branch {Id}", r.B.Id); }
        }
    }
    void Minute(QueueRun r)
    {
        var now = r.Local(); var s = r.B.Set;
        if (s.Remind > 0)
            foreach (var a in Db.Appts(r.B.Id, now.ToString("yyyy-MM-dd"), now.AddHours(s.Remind).ToString("yyyy-MM-dd")).Where(a => a.St == "booked" && !a.Told))
            {
                var at = DateTime.Parse(a.Day, CultureInfo.InvariantCulture).AddMinutes(a.T); if (at < now || at - now > TimeSpan.FromHours(s.Remind)) continue;
                a.Told = true; var live = r.Read(() => r.Ap.FirstOrDefault(x => x.Id == a.Id)); if (live != null) r.Do(() => { live.Told = true; r.DirtyAp(live); }); else Db.SaveAppt(r.B.Id, a); TellAppt(r, "remind", a);
            }
        r.Do(() => { foreach (var a in r.Ap.Where(a => a.St == "booked" && r.Now > a.T + 30)) { a.St = "missed"; r.DirtyAp(a); } });
        // the day's report by e-mail, half an hour after closing
        var h = r.Hour(now); if (s.MailEvery.Length > 0 && s.MailTo.Length > 0 && h.On && r.Now > Math.Min(h.C + 30, 1435) && r.B.MailDay != r.B.Day && (s.MailEvery == "day" || now.DayOfWeek == DayOfWeek.Friday))
        {
            r.Do(() => r.B.MailDay = r.B.Day); var from = s.MailEvery == "day" ? r.B.Day : now.AddDays(-6).ToString("yyyy-MM-dd"); var rp = Report(r, from, r.B.Day); var name = QueueRun.L(r.B.N, "en");
            var body = $"{name}, {from}{(from != r.B.Day ? " – " + r.B.Day : "")}\n\nVisitors: {rp.All}\nServed: {rp.Done}\nAverage wait: {rp.AvgW:0.0} min\nCalled within {r.B.Rules.Sla} min: {rp.Sla:0}%\nLeft or no-show: {rp.Left + rp.NoShow}\nRating: {(rp.RateN > 0 ? $"{rp.Rate:0.0} of 5 ({rp.RateN} answers)" : "no answers")}\n";
            _ = _mail.Mail(s.MailTo.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries), $"Queue report: {name}, {r.B.Day}", body, new[] { ("queue-" + r.B.Day + ".csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Csv(r, from, r.B.Day))).ToArray(), "text/csv") }, "Queue Pro");
        }
    }

    // ---------- reports ----------
    public class Rep
    {
        public int All { get; set; } public int Done { get; set; } public int Left { get; set; } public int NoShow { get; set; } public double AvgW { get; set; } public double AvgS { get; set; } public double Sla { get; set; } = 100; public double Rate { get; set; } public int RateN { get; set; } public double Err { get; set; } public int ErrN { get; set; }
        public double[] WaitBy { get; set; } = new double[48]; public List<object> Heat { get; set; } = new(); public List<object> Services { get; set; } = new(); public List<object> Staff { get; set; } = new(); public Dictionary<string, int> Channels { get; set; } = new(); public int[] Stars { get; set; } = new int[5]; public List<object> Comments { get; set; } = new(); public int Days { get; set; }
    }
    public List<(string day, QTicket t)> Rows(QueueRun r, string from, string to)
    {
        if (r.B.Demo) return r.Read(() => r.Tk.Select(t => (r.B.Day, t)).ToList());
        var l = Db.Range(r.B.Id, from, to).Where(x => x.day != r.B.Day).ToList(); if (string.CompareOrdinal(to, r.B.Day) >= 0 && string.CompareOrdinal(from, r.B.Day) <= 0) l.AddRange(r.Read(() => r.Tk.Select(t => (r.B.Day, t)).ToList())); return l;
    }
    public Rep Report(QueueRun r, string from, string to)
    {
        var rows = Rows(r, from, to); var tk = rows.Select(x => x.t).ToList(); var b = r.B; var w = tk.Where(t => t.W1 != null).ToList(); double Av(IEnumerable<double> x) { var l = x.ToList(); return l.Count > 0 ? l.Average() : 0; }
        var vis = tk.SelectMany(t => t.Hist.Where(h => h.Te > h.Ts).Select(h => (h, t))).ToList(); var rated = tk.Where(t => t.Rate > 0).ToList(); var er = w.Where(t => t.Eta0 != null && t.Top == 0 && t.Back == 0).ToList();
        var o = new Rep { All = tk.Count, Done = tk.Count(t => t.St == "done"), Left = tk.Count(t => t.St == "left"), NoShow = tk.Count(t => t.St == "noshow"), AvgW = Av(w.Select(t => t.W1!.Value)), AvgS = Av(vis.Select(x => x.h.Te - x.h.Ts)), Sla = w.Count > 0 ? 100.0 * w.Count(t => t.W1 <= b.Rules.Sla) / w.Count : 100, Rate = Av(rated.Select(t => (double)t.Rate)), RateN = rated.Count, Err = Av(er.Select(t => Math.Abs(t.Eta0!.Value - t.W1!.Value))), ErrN = er.Count };
        o.WaitBy = QueueRun.Row(tk, to).W; foreach (var g in tk.GroupBy(t => t.Ch)) o.Channels[g.Key] = g.Count(); foreach (var t in rated) o.Stars[Math.Clamp(t.Rate, 1, 5) - 1]++;
        for (var i = 0; i < b.Svc.Count; i++) { var h = vis.Where(x => x.h.S == i).Select(x => x.h).ToList(); if (b.Svc[i].Del && h.Count == 0) continue; o.Services.Add(new { s = i, n = b.Svc[i].N, visits = h.Count, wait = h.Count > 0 ? Av(h.Select(x => x.Tc - x.Tq)) : (double?)null, serve = h.Count > 0 ? Av(h.Select(x => x.Te - x.Ts)) : (double?)null, sla = h.Count > 0 ? 100.0 * h.Count(x => x.Tc - x.Tq <= b.Rules.Sla) / h.Count : (double?)null }); }
        foreach (var g in vis.GroupBy(x => x.h.W.Length > 0 ? x.h.W : r.B.Cn.Count > x.h.C ? r.Point(x.h.C) : "?").OrderByDescending(g => g.Count())) { var rt = g.Where(x => x.t.Rate > 0).Select(x => (double)x.t.Rate).ToList(); o.Staff.Add(new { name = g.Key, served = g.Count(), serve = g.Average(x => x.h.Te - x.h.Ts), minutes = g.Sum(x => x.h.Te - x.h.Ts), rate = rt.Count > 0 ? rt.Average() : (double?)null }); }
        foreach (var (day, t) in rows.Where(x => x.t.Cmt.Length > 0).Reverse().Take(30)) o.Comments.Add(new { day, no = t.No, rate = t.Rate, text = t.Cmt, s = t.S });
        var byDay = rows.GroupBy(x => x.day).Select(g => QueueRun.Row(g.Select(x => x.t), g.Key)).ToList(); o.Days = byDay.Count;
        if (from == to) byDay = r.Read(() => r.Days.OrderByDescending(d => d.Day).Take(6).ToList()).Concat(byDay).ToList();
        o.Heat = byDay.OrderBy(d => d.Day, StringComparer.Ordinal).TakeLast(14).Select(d => (object)new { day = d.Day, a = Enumerable.Range(0, 24).Select(h => d.A[h * 2] + d.A[h * 2 + 1]).ToArray() }).ToList(); return o;
    }
    public string Csv(QueueRun r, string from, string to)
    {
        static string Q(object? v) { var s = v is double d ? d.ToString("0.0", CultureInfo.InvariantCulture) : v?.ToString() ?? ""; if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s; return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
        var sb = new StringBuilder("day,ticket,service,channel,priority,joined,wait_min,finished,status,counter_visits,rating,comment\r\n");
        foreach (var (day, t) in Rows(r, from, to)) sb.Append(string.Join(',', new object?[] { day, t.No, QueueRun.L(r.B.Svc[t.S].N, "en"), t.Ch, t.Cls, Hm(t.T0), t.W1, t.Te > 0 ? Hm(t.Te) : "", t.St, t.Hist.Count(h => h.Te > h.Ts), t.Rate > 0 ? t.Rate : "", t.Cmt }.Select(Q))).Append("\r\n"); return sb.ToString();
    }

    // ---------- devices: kiosks, TVs, counter displays, keypads ----------
    readonly ConcurrentDictionary<string, (string code, string? key, DateTime at, string ip)> _pair = new();
    static string Hash(string k) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(k)));
    public (string id, string code)? StartPair(string ip)
    {
        foreach (var k in _pair.Where(p => DateTime.UtcNow - p.Value.at > TimeSpan.FromMinutes(20)).Select(p => p.Key).ToList()) _pair.TryRemove(k, out _); if (_pair.Count(p => p.Value.ip == ip) > 30 || _pair.Count > 500) return null;
        string code; do code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); while (_pair.Values.Any(p => p.code == code)); var id = Store.NewKey(); _pair[id] = (code, null, DateTime.UtcNow, ip); return (id, code);
    }
    public object? Poll(string id) { if (!_pair.TryGetValue(id, out var p)) return null; if (p.key == null) return new { state = "wait", code = p.code }; _pair.TryRemove(id, out _); return new { state = "paired", key = p.key }; }
    public QDevice? Approve(string code, QDevice d)
    {
        var p = _pair.FirstOrDefault(x => x.Value.code == code && x.Value.key == null); if (p.Key == null) return null; var key = NewKey(d); _pair[p.Key] = p.Value with { key = key }; d.Ip = p.Value.ip; SaveDevice(d); return d;
    }
    public static string NewKey(QDevice d) { var key = Store.NewKey(); d.KeyHash = Hash(key); if (d.Id == "") d.Id = Store.NewId("qd"); d.Made = DateTime.UtcNow.ToString("o"); return key; }
    public void SaveDevice(QDevice d) { lock (Devices) { Devices.RemoveAll(x => x.Id == d.Id); Devices.Add(d); } Db.Put("device", d.Id, d); }
    public void DropDevice(string id) { lock (Devices) Devices.RemoveAll(x => x.Id == id); Db.Del("device", id); }
    public QDevice? Device(string? key, string ip) { if (string.IsNullOrEmpty(key)) return null; var h = Hash(key); QDevice? d; lock (Devices) d = Devices.FirstOrDefault(x => x.KeyHash == h); if (d != null) { d.Last = DateTime.UtcNow.ToString("o"); d.Ip = ip; } return d; }

    // ---------- brakes on the public addresses (a whole guest Wi-Fi can share one address, so they are wide) ----------
    readonly ConcurrentDictionary<string, (int n, DateTime from)> _rate = new();
    public bool Slow(string what, string ip, int max, int minutes)
    {
        if (_rate.Count > 20000) _rate.Clear(); var k = what + "|" + ip; var v = _rate.AddOrUpdate(k, _ => (1, DateTime.UtcNow), (_, o) => DateTime.UtcNow - o.from > TimeSpan.FromMinutes(minutes) ? (1, DateTime.UtcNow) : (o.n + 1, o.from)); return v.n > max;
    }
}

public static class QueueApi
{
    static readonly JsonSerializerOptions J = Json.Opts;
    public static void MapQueue(this WebApplication app, string consoleDir, Func<HttpContext, Actor?> who, Store store, Licence lic)
    {
        var q = app.Services.GetRequiredService<QueueService>(); var dir = Path.Combine(consoleDir, "queue");
        var venues = JsonSerializer.Deserialize<List<JsonElement>>(File.Exists(Path.Combine(dir, "venues.json")) ? File.ReadAllText(Path.Combine(dir, "venues.json")) : "[]")!;
        IResult Bad(string m, int s = 400) => Results.Json(new { error = m }, statusCode: s); IResult Deny(Actor? a) => a == null ? Bad("Sign in first.", 401) : Bad("Your role cannot do that.", 403);
        string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "?"; IResult Page(HttpContext c, string f) { c.Response.Headers.CacheControl = "no-cache"; return Results.File(Path.Combine(dir, f), "text/html; charset=utf-8"); }
        IResult Lock() => Results.Json(new { error = Licence.LockedMessage("Queue Pro"), locked = "Queue Pro" }, statusCode: 403);
        static string Cl(string? s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }
        string S(JsonObject b, string n, int max = 200) => b[n] is JsonValue v && v.TryGetValue<string>(out var s) ? Cl(s, max) : ""; int? I(JsonObject b, string n) => b[n] is JsonValue v ? v.TryGetValue<int>(out var i) ? i : v.TryGetValue<double>(out var d) && !double.IsNaN(d) && Math.Abs(d) < 1e9 ? (int)d : v.TryGetValue<string>(out var s) && int.TryParse(s, out var p) ? p : null : null;
        bool On(JsonObject b, string n) => b[n] is JsonValue v && v.TryGetValue<bool>(out var x) && x;
        bool May(Actor a, string branch) => a.Level >= 3 || !q.Send.Cfg.Staff.TryGetValue(a.Id, out var l) || l.Count == 0 || l.Contains(branch);
        QueueRun? Run(string id) => q.Runs.TryGetValue(id, out var r) ? r : null; QueueRun? ByCode(string code) => q.Runs.Values.FirstOrDefault(r => string.Equals(r.B.Code, code, StringComparison.OrdinalIgnoreCase));
        IResult Try(Func<object?> f) { try { return Results.Ok(f() ?? new { ok = true }); } catch (QueueError e) { return Bad(e.Message); } }

        foreach (var p in new[] { "/queue/kiosk", "/queue/tv", "/queue/display" }) app.MapGet(p, (HttpContext c) => Page(c, "device.html"));
        app.MapGet("/queue", (HttpContext c) => c.Request.Path.Value!.EndsWith('/') ? Page(c, "index.html") : Results.Redirect("/queue/")); foreach (var p in new[] { "/q/{code}", "/q/t/{tok}", "/q/a/{tok}" }) app.MapGet(p, (HttpContext c) => { c.Response.Headers["Referrer-Policy"] = "no-referrer"; return Page(c, "phone.html"); });

        // ---------- staff ----------
        object View(QueueRun r) => r.Read(() => { var w = r.Tk.Where(t => t.St == "wait").ToList(); var d = r.Tk.Where(t => t.W1 != null).ToList(); var es = Enumerable.Range(0, r.B.Svc.Count).Where(i => r.B.Svc[i].On && !r.B.Svc[i].Del).Select(i => r.EtaFor(i)).Where(x => x != null).Select(x => x!.Value).ToList(); return (object)new { id = r.B.Id, code = r.B.Code, n = r.B.N, demo = r.B.Demo, kind = r.B.Kind, w = es.Count > 0 ? es.Average() : (double?)null, q = w.Count, open = r.B.Cn.Count(c => c.Open && !c.Del), all = r.B.Cn.Count(c => !c.Del), done = r.Tk.Count(t => t.St == "done"), sla = d.Count > 0 ? 100.0 * d.Count(t => t.W1 <= r.B.Rules.Sla) / d.Count : 100, hours = r.JoinOpen }; });
        app.MapGet("/api/queue", (HttpContext c) => { var a = who(c); if (a == null || a.IsPanel) return Deny(a); if (a.Level >= 1 && !(System.Net.IPAddress.TryParse(c.Request.Host.Host, out var hip) ? System.Net.IPAddress.IsLoopback(hip) : c.Request.Host.Host == "localhost")) QueueService.LastBase = $"{c.Request.Scheme}://{c.Request.Host}";   // links in messages: the address staff use, never a stranger's
            var p = lic.ProductState("queue"); return Results.Ok(new { me = new { a.Id, a.Name, level = a.Level }, branches = q.List.Where(r => May(a, r.B.Id)).Select(View), venues = venues.Select(v => new { id = v.GetProperty("id").GetString(), n = v.GetProperty("n") }), licence = new { p.State, p.Qty, p.DaysLeft, locked = q.Locked != null }, @base = QueueService.LastBase }); });
        app.MapPost("/api/queue/branches", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return Deny(a); if (q.Locked != null) return Lock(); var v = venues.FirstOrDefault(x => x.GetProperty("id").GetString() == S(b, "kind")); if (v.ValueKind != JsonValueKind.Object) return Bad("Choose a type."); if (q.Runs.Count >= 200) return Bad("At most 200 branches on one server.");
            string[] A(JsonElement e) => e.EnumerateArray().Select(x => x.GetString() ?? "").ToArray(); var demo = On(b, "demo"); var name = S(b, "name", 80); string code; do code = new string(RandomNumberGenerator.GetItems("abcdefghjkmnpqrstuvwxyz23456789".AsSpan(), 6)); while (ByCode(code) != null);
            var nb = new QBranch { Id = $"qb{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}", Code = code, Kind = S(b, "kind"), N = name.Length > 0 ? new[] { name, "", "" } : A(v.GetProperty("org")), Pt = A(v.GetProperty("pt")), Demo = demo, Ics = Store.NewKey(),
                Svc = v.GetProperty("svc").EnumerateArray().Select(x => new QSvc { P = x.GetProperty("p").GetString()!, N = A(x.GetProperty("n")), Avg = x.GetProperty("avg").GetDouble(), Sh = x.GetProperty("sh").GetDouble(), Kw = x.GetProperty("kw").GetString()! }).ToList(),
                Cn = v.GetProperty("cn").EnumerateArray().Select(x => new QCounter { Sk = x.EnumerateArray().Select(y => y.GetInt32()).ToList() }).ToList(), Jr = v.GetProperty("jr").EnumerateArray().Select(x => new QJourney { N = A(x.GetProperty("n")), St = x.GetProperty("st").EnumerateArray().Select(y => y.GetInt32()).ToList() }).ToList() };
            nb.Set.Voice = new() { "en", "ar" }; if (nb.Kind is "food" or "auto" or "salon") nb.Rules.Sla = 25; q.Db.Put("branch", nb.Id, nb); var r = q.Add(nb); store.Log(a, "Queue", $"Added the branch {QueueRun.L(nb.N, "en")}{(demo ? " (practice)" : "")}"); return Results.Ok(View(r));
        });
        app.MapDelete("/api/queue/b/{id}", (HttpContext c, string id) => { var a = who(c); if (a is not { Level: >= 3 }) return Deny(a); if (!q.Runs.TryRemove(id, out var r)) return Results.NotFound(); q.Db.Del("branch", id); foreach (var d in q.Devices.Where(d => d.Branch == id).ToList()) q.DropDevice(d.Id); store.Log(a, "Queue", $"Deleted the branch {QueueRun.L(r.B.N, "en")} with its tickets and reports"); return Results.Ok(); });

        object Live(QueueRun r, long since) => r.Read(() =>
        {
            var full = since <= 0 || since < r.CfgRev; var b = r.B;
            return (object)new { rev = r.Rev, full, now = r.Now, day = b.Day, calls = b.Calls, ev = b.Ev, prio = b.Prio, alert = b.Alert, occ = b.Occ, joinOpen = r.JoinOpen, cn = b.Cn, speed = b.Speed,
                cfg = full ? new { b.Id, b.Code, b.Kind, b.N, b.Pt, b.Svc, b.Jr, b.Rules, b.Set, b.Hours, b.Media, b.Offset, b.Demo, b.Ics } : null, days = full ? r.Days : null, ap = full || since < r.ApRev || b.Demo ? r.Ap : null, tk = r.Tk.Where(t => full || t.Rv > since) };
        });
        app.MapGet("/api/queue/b/{id}/live", async (HttpContext c, string id, long? since, int? wait) =>
        {
            var a = who(c); if (a == null || a.IsPanel) return Deny(a); var r = Run(id); if (r == null) return Results.NotFound(); if (!May(a, id)) return Deny(a); if (wait > 0 && since > 0) await r.Wait(since.Value, Math.Min(wait.Value, 25), c.RequestAborted); c.Response.Headers.CacheControl = "no-store"; return Results.Json(Live(r, since ?? 0), J);
        });
        string[] Names(JsonNode? n, string[] old, int max = 80) => n is JsonArray x ? Enumerable.Range(0, 3).Select(i => i < x.Count && x[i] is JsonValue v && v.TryGetValue<string>(out var s) ? Cl(s, max) : "").ToArray() is var y && y.Any(z => z.Length > 0) ? y : old : old;
        QTicket From(QueueRun r, JsonObject b, string ch)
        {
            var form = new Dictionary<string, string>(); var s = I(b, "s") ?? -1; var sv = r.S(s);
            for (var i = 0; i < sv.Fields.Count; i++) { var f = sv.Fields[i]; var val = (b["form"] as JsonObject)?[i.ToString()] is JsonValue fv && fv.TryGetValue<string>(out var fs) ? Cl(fs, 300) : ""; if (f.Req && val.Length == 0 && ch != "desk") throw new QueueError("Please fill in: " + QueueRun.L(f.N, S(b, "lang"))); if (val.Length > 0) form[QueueRun.L(f.N, "en")] = val; }
            var em = S(b, "email", 120); return new QTicket { S = s, Jr = I(b, "jr"), Cls = S(b, "cls", 10) is { Length: > 0 } cl ? cl : "std", Ch = ch, Name = S(b, "name", 80), Phone = new string(S(b, "phone", 24).Where(x => char.IsDigit(x) || x == '+').ToArray()), Email = em.Contains('@') ? em : "", Grp = I(b, "grp") ?? 1, Mode = S(b, "mode", 8), Lang = S(b, "lang", 2), Form = form.Count > 0 ? form : null };
        }
        QAppt Book(QueueRun r, JsonObject b, bool staff)
        {
            var s = I(b, "s") ?? -1; r.S(s); var day = S(b, "day", 10); var t = I(b, "t") ?? -1; var name = S(b, "name", 80); if (name.Length == 0) throw new QueueError("Please write a name."); if (r.B.Demo) { day = r.B.Day; }
            if (!Slots(r, s, day, staff).Any(x => x.t == t && x.free > 0)) throw new QueueError("That time is no longer free. Please choose another."); var em = S(b, "email", 120);
            var a = new QAppt { Id = r.B.Demo ? r.Read(() => r.B.NextId++) : q.Db.NextAppt(r.B.Id), Day = day, T = t, S = s, Name = name, Phone = new string(S(b, "phone", 24).Where(x => char.IsDigit(x) || x == '+').ToArray()), Email = em.Contains('@') ? em : "", Mode = S(b, "mode") is "video" or "back" ? S(b, "mode") : "here", Lang = S(b, "lang") is "ar" or "zh" ? S(b, "lang") : "en", Tok = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant() };
            var used = (r.B.Demo ? r.Ap : q.Db.Appts(r.B.Id, day, day)).Select(x => x.Code).ToHashSet(); do a.Code = RandomNumberGenerator.GetInt32(1000, 10000).ToString(); while (used.Contains(a.Code));
            if (day == r.B.Day) r.Do(() => { r.Ap.Add(a); r.DirtyAp(a); }); else q.Db.SaveAppt(r.B.Id, a); q.TellAppt(r, "book", a); return a;
        }
        object bookLock = new();
        List<(int t, int free)> Slots(QueueRun r, int s, string day, bool staff)
        {
            if (r.B.Demo) day = r.B.Day; var l = new List<(int, int)>(); var set = r.B.Set; QHours h; var today = day == r.B.Day;
            if (r.B.Demo) h = new QHours(); else { if (!DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) || d < r.Local().Date || d > r.Local().Date.AddDays(set.Ahead)) return l; h = r.Hour(d); } if (!h.On) return l;
            var taken = (today ? r.Read(() => r.Ap.ToList()) : q.Db.Appts(r.B.Id, day, day)).Where(a => a.S == s && a.St is "booked" or "here" && a.S == s).GroupBy(a => (int)a.T).ToDictionary(g => g.Key, g => g.Count());
            for (var t = h.O; t + set.Slot <= h.C; t += set.Slot) l.Add((t, today && t <= r.Now ? 0 : Math.Max(0, set.SlotCap - taken.GetValueOrDefault(t)))); return l;
        }
        QAppt Appt(QueueRun r, int id, string? day) => (day == null || day == r.B.Day ? r.Ap.FirstOrDefault(x => x.Id == id) : q.Db.Appts(r.B.Id, day, day).FirstOrDefault(x => x.Id == id)) ?? throw new QueueError("That appointment is no longer there.");
        void SaveAp(QueueRun r, QAppt a) { if (r.Ap.Contains(a)) r.Do(() => r.DirtyAp(a)); else q.Db.SaveAppt(r.B.Id, a); }

        // One address for everything staff do; "a" says what. Level 1 serves, level 2 sets up.
        var setup = new HashSet<string> { "svc", "svcadd", "svcdel", "cn", "cnadd", "cndel", "jr", "jradd", "jrdel", "rules", "set", "hours", "media", "names", "offset", "speed", "reset" };
        app.MapPost("/api/queue/b/{id}/do", (HttpContext c, string id, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 1 } || a.IsPanel) return Deny(a); var r = Run(id); if (r == null) return Results.NotFound(); if (!May(a, id)) return Deny(a); var act = S(b, "a", 20);
            if (setup.Contains(act) && a.Level < 2 && !(r.B.Demo && act is "speed" or "reset")) return Deny(a); if (q.Locked != null && act != "alert") return Lock(); var i = I(b, "c") ?? -1; var B = r.B; var tid = I(b, "t");
            void Log(string s) { if (!B.Demo) store.Log(a, "Queue", $"{QueueRun.L(B.N, "en")}: {s}"); } string P() => r.Point(i);
            void Own() { var cc = r.C(i); if (B.Demo) cc.Auto = false; else if (cc.Uid != a.Id) { if (cc.Uid.Length > 0 && cc.Open && !On(b, "take")) throw new QueueError($"{cc.Who} is working at this counter."); cc.Uid = a.Id; cc.Who = a.Name; } }
            return Try(() =>
            {
                object? res = null; if (act == "open" && On(b, "on") && !B.Demo && q.CounterLimit() is { } lim) throw new QueueError(lim);
                if (act == "book") lock (bookLock) return Book(r, b, true); if (act == "apcancel") { var ap = Appt(r, I(b, "id") ?? -1, b["day"]?.ToString()); ap.St = "cancel"; SaveAp(r, ap); return null; } if (act == "reset") { if (!B.Demo) throw new QueueError("Only a practice branch can be started again."); r.DemoReset(); return null; }
                r.Do(() =>
                {
                    switch (act)
                    {
                        case "join": var nt = r.Join(From(r, b, "desk")); res = nt; break;
                        case "checkin": res = r.CheckIn(r.Ap.FirstOrDefault(x => x.Id == I(b, "id")) ?? throw new QueueError("That appointment is no longer there.")); break;
                        case "next": Own(); res = r.Call(i) ?? throw new QueueError("Nobody is waiting for your services."); break;
                        case "pick": Own(); res = r.Call(i, r.T(tid)); break;
                        case "recall": Own(); r.Recall(i); break; case "start": Own(); r.Start(i); break; case "finish": Own(); r.Finish(i); break; case "fnext": Own(); r.Finish(i); r.Call(i); break; case "noshow": Own(); r.NoShow(i); break; case "hold": Own(); r.Hold(i); break; case "unhold": Own(); r.Unhold(tid ?? -1, i); break;
                        case "transfer": Own(); r.Transfer(i, I(b, "s"), I(b, "to")); break;
                        case "open": r.Open(i, On(b, "on")); if (On(b, "on") && On(b, "me")) Own(); Log($"{P()} {(On(b, "on") ? "opened" : "closed")}"); break;
                        case "sit": Own(); break; case "pause": Own(); r.C(i).Pause = !r.C(i).Pause; break; case "auto": if (B.Demo) r.C(i).Auto = !r.C(i).Auto; break;
                        case "top": { var t = r.T(tid); t.Top = 1; r.DirtyT(t); Log($"{t.No} moved to the front"); break; }
                        case "change": { var t = r.T(tid); if (t.St != "wait") throw new QueueError("This visitor is not waiting any more."); if (I(b, "s") is int ns && ns != t.S) { r.S(ns); t.S = ns; t.Jr = null; } if (S(b, "cls") is "std" or "senior" or "access" or "vip" or "urgent") t.Cls = S(b, "cls"); r.DirtyT(t); Log($"{t.No} changed"); break; }
                        case "leave": { var t = r.T(tid); r.Leave(t); Log($"{t.No} removed from the queue"); break; }
                        case "requeue": { var t = r.T(tid); r.Requeue(t); Log($"{t.No} put back in the queue"); break; }
                        case "note": { var t = r.T(tid); if (b["note"] != null) t.Note = S(b, "note", 1000); if (b["paid"] != null) t.Paid = On(b, "paid"); var m = S(b, "msg", 500); if (m.Length > 0) { t.Msg.Add(new QMsg { F = "us", X = m, T = r.Now }); if (!t.Sim) q.Send.Send("msg", m, t.Lang, t.Phone, t.Email, t.Wa, QueueRun.L(B.N, t.Lang), t.No); } r.DirtyT(t); break; }
                        case "occ": B.Occ = Math.Clamp(B.Occ + (I(b, "n") ?? 0), -9999, 9999); break;
                        case "alert": B.Alert = S(b, "text", 300) is { Length: > 0 } al ? al : null; store.Log(a, "Queue", $"{QueueRun.L(B.N, "en")}: {(B.Alert == null ? "alert ended" : "alert on the TVs: " + (B.Alert switch { "#0" => "Please leave the building calmly by the nearest exit.", "#1" => "The system is paused for a few minutes. Please keep your ticket.", "#2" => "We are closing in 15 minutes.", var x => x }))}", B.Alert == null ? "OK" : "Warning"); break;
                        case "speed": if (B.Demo) B.Speed = Math.Clamp(I(b, "n") ?? 15, 0, 120); break;
                        // set-up
                        case "names": B.N = Names(b["n"], B.N); B.Pt = Names(b["pt"], B.Pt, 30); r.Cfg(); break;
                        case "offset": B.Offset = I(b, "n") is int of ? Math.Clamp(of, -720, 840) : null; r.Cfg(); break;
                        case "svcadd": { if (B.Svc.Count(x => !x.Del) >= 24) throw new QueueError("At most 24 services in a branch."); var p = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(x => x.ToString()).First(x => B.Svc.All(y => y.Del || y.P != x)); B.Svc.Add(new QSvc { P = p, N = Names(b["n"], new[] { "New service", "خدمة جديدة", "新服务" }) }); r.Cfg(); break; }
                        case "svcdel": { var k = I(b, "s") ?? -1; r.S(k); if (r.Tk.Any(t => t.S == k && t.St is "wait" or "called" or "serving" or "hold" && t.S == k)) throw new QueueError("People are waiting for this service. Switch it off first, then delete it when the queue is empty."); if (B.Svc.Count(x => !x.Del) < 2) throw new QueueError("A branch needs at least one service."); B.Svc[k].Del = true; B.Svc[k].On = false; foreach (var x in B.Cn) x.Sk.Remove(k); foreach (var x in B.Jr) { x.St.RemoveAll(y => y == k); if (x.St.Count == 0) x.Del = true; } r.Cfg(); Log("service deleted: " + QueueRun.L(B.Svc[k].N, "en")); break; }
                        case "svc":
                        {
                            var x = r.S(I(b, "s") ?? -1); if (b["n"] != null) x.N = Names(b["n"], x.N); if (b["avg"] != null) x.Avg = Math.Clamp(I(b, "avg") ?? 5, 1, 480); if (b["on"] != null) x.On = On(b, "on"); if (b["kw"] != null) x.Kw = S(b, "kw", 300); if (b["fee"] != null) x.Fee = S(b, "fee", 40);
                            if (b["p"] != null) { var p = S(b, "p", 2).ToUpperInvariant(); if (p.Length == 0 || !p.All(char.IsLetter) || B.Svc.Any(y => y != x && !y.Del && y.P == p)) throw new QueueError("Use one or two letters that no other service has."); x.P = p; }
                            if (b["pay"] != null) { var u = S(b, "pay", 500); if (u.Length > 0 && !u.StartsWith("https://") && !u.StartsWith("upi:")) throw new QueueError("A payment link starts with https:// or upi:"); x.Pay = u; }
                            if (b["fields"] is JsonArray fa) x.Fields = fa.OfType<JsonObject>().Take(12).Select(f => new QField { N = Names(f["n"], new[] { "Question", "سؤال", "问题" }, 120), Type = S(f, "type") is "choice" or "number" ? S(f, "type") : "text", Req = On(f, "req"), Opts = (f["opts"] as JsonArray)?.Select(o => Cl(o?.ToString(), 60)).Where(o => o.Length > 0).Take(12).ToList() ?? new() }).ToList(); r.Cfg(); break;
                        }
                        case "cnadd": if (B.Cn.Count(x => !x.Del) >= 60) throw new QueueError("At most 60 counters in a branch."); B.Cn.Add(new QCounter { Sk = B.Svc.Select((x, n) => (x, n)).Where(x => !x.x.Del).Take(1).Select(x => x.n).ToList(), Who = B.Demo ? "Amal" : "" }); r.Cfg(); break;
                        case "cndel": { var x = r.C(i); if (x.Cur != null) throw new QueueError("Finish the current visitor first."); if (B.Cn.Count(y => !y.Del) < 2) throw new QueueError("A branch needs at least one counter."); x.Del = true; x.Open = false; foreach (var t in r.Tk.Where(t => t.Only == i)) { t.Only = null; r.DirtyT(t); } r.Cfg(); break; }
                        case "cn": { var x = r.C(i); if (I(b, "sk") is int sk) { r.S(sk); if (!x.Sk.Remove(sk)) x.Sk.Add(sk); } if (b["label"] != null) x.Label = S(b, "label", 40); foreach (var (n, set) in new (string, Action<string>)[] { ("video", v => x.Video = v), ("way", v => x.Way = v) }) if (b[n] != null) { var u = S(b, n, 500); if (u.Length > 0 && !u.StartsWith("https://") && !u.StartsWith("http://")) throw new QueueError("A web address starts with https://"); set(u); } r.Cfg(); break; }
                        case "jradd": B.Jr.Add(new QJourney { N = Names(b["n"], new[] { "New journey", "رحلة جديدة", "新流程" }), St = new() { I(b, "s") ?? 0 } }); r.S(B.Jr[^1].St[0]); r.Cfg(); break;
                        case "jrdel": { var k = I(b, "j") ?? -1; if (k < 0 || k >= B.Jr.Count) break; B.Jr[k].Del = true; r.Cfg(); break; }
                        case "jr": { var k = I(b, "j") ?? -1; if (k < 0 || k >= B.Jr.Count) break; var x = B.Jr[k]; if (b["n"] != null) x.N = Names(b["n"], x.N); if (b["st"] is JsonArray st) { var l = st.Select(y => (int)y!).ToList(); if (l.Count == 0) throw new QueueError("A journey needs at least one step."); foreach (var y in l) r.S(y); x.St = l.Take(12).ToList(); foreach (var t in r.Tk.Where(t => t.Jr == k && t.Step >= x.St.Count)) { t.Step = x.St.Count - 1; r.DirtyT(t); } } r.Cfg(); break; }
                        case "rules": { var o = JsonNode.Parse(JsonSerializer.Serialize(B.Rules, J))!.AsObject(); foreach (var (k, v) in (b["rules"] as JsonObject) ?? new()) if (o.ContainsKey(k) && v is JsonValue vv && vv.TryGetValue<double>(out var d) && d >= 0 && d <= 1000) o[k] = k == "fair" ? (int)d : d; if (On(b, "std")) o = JsonNode.Parse(JsonSerializer.Serialize(new QRules { Sla = B.Rules.Sla }, J))!.AsObject(); B.Rules = o.Deserialize<QRules>(J)!; r.Cfg(); break; }
                        case "hours": B.Hours = (b["hours"] as JsonArray)?.OfType<JsonObject>().Take(7).Select(h => { var o = Math.Clamp(I(h, "o") ?? 480, 0, 1439); return new QHours { On = On(h, "on"), O = o, C = Math.Clamp(I(h, "c") ?? 1080, Math.Min(o + 15, 1440), 1440) }; }).ToList() is { Count: 7 } hs ? hs : throw new QueueError("Give the hours of all seven days."); r.Cfg(); break;
                        case "media": B.Media = (b["media"] as JsonArray)?.Deserialize<List<QMedia>>(J)?.Take(40).Select(m => { m.Secs = Math.Clamp(m.Secs, 3, 600); m.N = Names(JsonSerializer.SerializeToNode(m.N), new[] { "", "", "" }, 120); m.T = Names(JsonSerializer.SerializeToNode(m.T), new[] { "", "", "" }, 300); if (!System.Text.RegularExpressions.Regex.IsMatch(m.Color, "^#[0-9a-fA-F]{6}$")) m.Color = "#5b2fc9"; if (m.Kind == "web" && !m.Url.StartsWith("https://") && !m.Url.StartsWith("http://")) throw new QueueError("A web address starts with https://"); return m; }).ToList() ?? new(); r.Cfg(); break;
                        case "set":
                        {
                            var o = JsonNode.Parse(JsonSerializer.Serialize(B.Set, J))!.AsObject(); foreach (var k in new[] { "lat", "lon" }) if (!o.ContainsKey(k)) o[k] = null; foreach (var (k, v) in (b["set"] as JsonObject) ?? new()) if (o.ContainsKey(k)) o[k] = v?.DeepClone(); var n = o.Deserialize<QSet>(J)!; n.Cap = Math.Clamp(n.Cap, 1, 99999); n.KeepDays = Math.Clamp(n.KeepDays, 1, 730); n.Slot = n.Slot is 5 or 10 or 15 or 20 or 30 or 45 or 60 ? n.Slot : 30; n.SlotCap = Math.Clamp(n.SlotCap, 1, 99); n.Ahead = Math.Clamp(n.Ahead, 1, 365); n.Remind = Math.Clamp(n.Remind, 0, 72); n.Radius = Math.Clamp(n.Radius, 0, 100000); n.LastJoin = Math.Clamp(n.LastJoin, 0, 600); n.Voice = n.Voice.Where(x => x is "en" or "ar" or "zh").Distinct().ToList();
                            n.Base = n.Base.Trim().TrimEnd('/'); if (n.Base.Length > 0 && !(Uri.TryCreate(n.Base, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.AbsolutePath == "/")) throw new QueueError("Write the address like https://queue.example.com"); n.MailEvery = n.MailEvery is "day" or "week" ? n.MailEvery : ""; n.Tpl = n.Tpl.Where(x => QueueSend.W.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => x.Value.Select(y => Cl(y, 400)).ToArray()); B.Set = n; r.Cfg(); break;
                        }
                        default: throw new QueueError("Unknown action.");
                    }
                });
                return res;
            });
        });
        app.MapGet("/api/queue/b/{id}/appts", (HttpContext c, string id, string day, int s) => { var a = who(c); if (a is not { Level: >= 1 }) return Deny(a); var r = Run(id); if (r == null || !May(a, id)) return Results.NotFound(); return Results.Ok(new { slots = Slots(r, s, day, true).Select(x => new { x.t, x.free }), list = (r.B.Demo || day == r.B.Day ? r.Read(() => r.Ap.ToList()) : q.Db.Appts(id, day, day)).Where(x => x.S == s).OrderBy(x => x.T) }); });
        bool Day(string? d) => d != null && System.Text.RegularExpressions.Regex.IsMatch(d, @"^\d{4}-\d\d-\d\d$");
        app.MapGet("/api/queue/b/{id}/report", (HttpContext c, string id, string? from, string? to) => { var a = who(c); if (a is not { Level: >= 1 }) return Deny(a); var r = Run(id); if (r == null || !May(a, id)) return Results.NotFound(); var f = Day(from) ? from! : r.B.Day; var t = Day(to) ? to! : r.B.Day; if (r.B.Demo) f = t = r.B.Day; return Results.Json(q.Report(r, f, t), J); });
        app.MapGet("/api/queue/b/{id}/report.csv", (HttpContext c, string id, string? from, string? to) => { var a = who(c); if (a is not { Level: >= 1 }) return Deny(a); var r = Run(id); if (r == null || !May(a, id)) return Results.NotFound(); var f = Day(from) ? from! : r.B.Day; var t = Day(to) ? to! : r.B.Day; return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(q.Csv(r, f, t))).ToArray(), "text/csv", $"queue-{f}-{t}.csv"); });

        // devices
        object Dv(QDevice d) => new { d.Id, d.Name, d.Type, d.Branch, d.Counter, d.Lay, d.Lang, d.Voice, d.Print, d.Host, d.Port, d.Last, d.Ip, on = DateTime.TryParse(d.Last, null, DateTimeStyles.RoundtripKind, out var l) && DateTime.UtcNow - l < TimeSpan.FromSeconds(70) };
        string? Fill(QDevice d, JsonObject b) { if (S(b, "name", 60) is { Length: > 0 } n) d.Name = n; if (S(b, "branch") is { Length: > 0 } br) { if (Run(br) == null) return "Choose a branch."; d.Branch = br; } if (Run(d.Branch) is not { } r) return "Choose a branch."; if (b.ContainsKey("counter")) d.Counter = I(b, "counter"); if (d.Type == "display" && (d.Counter is not int k || k < 0 || k >= r.B.Cn.Count)) return "Choose a counter."; if (S(b, "lay") is "board" or "rooms" or "big") d.Lay = S(b, "lay"); if (S(b, "lang") is "en" or "ar" or "zh") d.Lang = S(b, "lang"); if (b["voice"] != null) d.Voice = On(b, "voice"); if (S(b, "print") is "browser" or "net" or "none") d.Print = S(b, "print"); if (b["host"] != null) d.Host = S(b, "host", 100); if (I(b, "port") is int p && p is > 0 and < 65536) d.Port = p; if (d.Print == "net" && Uri.CheckHostName(d.Host) == UriHostNameType.Unknown) return "Write the printer's network address."; return null; }
        app.MapPost("/queue/pair", (HttpContext c) => q.StartPair(Ip(c)) is { } p ? Results.Ok(new { p.id, p.code }) : Results.StatusCode(429)); app.MapGet("/queue/pair/{id}", (HttpContext c, string id) => { c.Response.Headers.CacheControl = "no-store"; return q.Poll(id) is { } o ? Results.Ok(o) : Results.NotFound(); });
        app.MapGet("/api/queue/devices", (HttpContext c) => who(c) is { Level: >= 2 } a ? Results.Ok(q.Devices.ToList().Where(d => May(a, d.Branch)).Select(Dv)) : Deny(who(c)));
        app.MapPost("/api/queue/devices", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return Deny(a); if (q.Locked != null) return Lock(); var d = new QDevice { Type = S(b, "type") is "kiosk" or "tv" or "display" or "keypad" ? S(b, "type") : "tv" }; d.Name = d.Type; if (Fill(d, b) is { } e) return Bad(e); if (!May(a, d.Branch)) return Deny(a);
            if (d.Type == "keypad" || On(b, "link")) { var key = QueueService.NewKey(d); q.SaveDevice(d); store.Log(a, "Queue", $"Added {d.Name}"); return Results.Ok(new { device = Dv(d), key }); }   // a link: shown once, for keypads, sensors and a Wall Pro web source
            if (q.Approve(S(b, "code"), d) == null) return Bad("No screen is showing that code. Open the address on the device and type the six digits it shows."); store.Log(a, "Queue", $"Added {d.Name}"); return Results.Ok(new { device = Dv(d) });
        });
        app.MapPut("/api/queue/devices/{id}", (HttpContext c, string id, JsonObject b) => { var a = who(c); if (a is not { Level: >= 2 }) return Deny(a); var d = q.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound(); if (!May(a, d.Branch)) return Deny(a); var t = JsonSerializer.Deserialize<QDevice>(JsonSerializer.Serialize(d))!; if (Fill(t, b) is { } e) return Bad(e); if (!May(a, t.Branch)) return Deny(a); q.SaveDevice(t); foreach (var r in q.Runs.Values.Where(r => r.B.Id == t.Branch || r.B.Id == d.Branch)) r.Do(() => { }); return Results.Ok(Dv(t)); });
        app.MapDelete("/api/queue/devices/{id}", (HttpContext c, string id) => { var a = who(c); if (a is not { Level: >= 2 }) return Deny(a); var d = q.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound(); if (!May(a, d.Branch)) return Deny(a); q.DropDevice(id); store.Log(a, "Queue", $"Removed {d.Name}"); return Results.Ok(); });

        // sending settings and who works where
        app.MapGet("/api/queue/send", (HttpContext c) => { var a = who(c); if (a is not { Level: >= 3 }) return Deny(a); var s = q.Send.Cfg; lock (q.Send.Recent) return Results.Ok(new { s.SmsOn, s.SmsUrl, s.SmsMethod, s.SmsType, s.SmsBody, hasHeaders = !string.IsNullOrEmpty(s.SmsHeaders), s.SmsIn, s.WaOn, s.WaPhone, hasToken = !string.IsNullOrEmpty(s.WaToken), hasSecret = !string.IsNullOrEmpty(s.WaSecret), s.WaVerify, s.WaBranch, s.WaTplJoin, s.WaTplSoon, s.WaTplCall, s.MailOn, s.Staff, users = store.Users.Where(u => u.On && Roles.Level(u.Role) < 3).Select(u => new { u.Id, u.Name, u.Role }), recent = q.Send.Recent.ToList(), words = QueueSend.W }); });
        app.MapPut("/api/queue/send", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return Deny(a); var s = q.Send.Cfg; if (b["smsOn"] != null) s.SmsOn = On(b, "smsOn"); if (b["smsUrl"] != null) s.SmsUrl = S(b, "smsUrl", 600); if (b["smsMethod"] != null) s.SmsMethod = S(b, "smsMethod") == "GET" ? "GET" : "POST"; if (b["smsType"] != null) s.SmsType = S(b, "smsType") == "form" ? "form" : "json"; if (b["smsBody"] != null) s.SmsBody = S(b, "smsBody", 2000); if (S(b, "smsHeaders", 2000) is { Length: > 0 } h) s.SmsHeaders = Secrets.Protect(h) ?? "";
            if (b["waOn"] != null) s.WaOn = On(b, "waOn"); if (b["waPhone"] != null) s.WaPhone = new string(S(b, "waPhone").Where(char.IsDigit).ToArray()); if (S(b, "waToken", 1000) is { Length: > 0 } t) s.WaToken = Secrets.Protect(t); if (S(b, "waSecret", 200) is { Length: > 0 } w) s.WaSecret = Secrets.Protect(w); if (s.WaVerify.Length == 0) s.WaVerify = Store.NewKey(); if (s.SmsIn.Length == 0) s.SmsIn = Store.NewKey(); if (b["waBranch"] != null) s.WaBranch = S(b, "waBranch"); if (b["waTplJoin"] != null) s.WaTplJoin = S(b, "waTplJoin"); if (b["waTplSoon"] != null) s.WaTplSoon = S(b, "waTplSoon"); if (b["waTplCall"] != null) s.WaTplCall = S(b, "waTplCall"); if (b["mailOn"] != null) s.MailOn = On(b, "mailOn");
            if (b["staff"] is JsonObject st) s.Staff = st.ToDictionary(x => x.Key, x => (x.Value as JsonArray)?.Select(y => y!.ToString()).Where(y => Run(y) != null).ToList() ?? new()); q.Send.Save(); store.Log(a, "Queue", "Message and staff settings changed"); return Results.Ok();
        });
        app.MapPost("/api/queue/send/test", async (HttpContext c, JsonObject b) => { var a = who(c); if (a is not { Level: >= 3 }) return Deny(a); var to = S(b, "to", 30); if (to.Count(char.IsDigit) < 7) return Bad("Write a mobile number with its country code."); var e = await q.Send.Sms(to, "Queue Pro: test"); return e == null ? Results.Ok(new { ok = true }) : Bad(e); });

        // ---------- kiosks, TVs and counter displays (their own key; nothing about people) ----------
        QDevice? Dev(HttpContext c) => q.Device(c.Request.Headers["X-Queue-Key"].FirstOrDefault() ?? c.Request.Query["k"].FirstOrDefault(), Ip(c));
        object SvcView(QueueRun r) => r.B.Svc.Select((s, i) => (s, i)).Where(x => x.s.On && !x.s.Del).Select(x => new { i = x.i, x.s.P, x.s.N, x.s.Kw, x.s.Fee, x.s.Fields, waiting = r.Tk.Count(t => t.St == "wait" && t.S == x.i), e = r.EtaFor(x.i) }).ToList();
        object JrView(QueueRun r) => r.B.Jr.Select((j, i) => (j, i)).Where(x => !x.j.Del && x.j.St.Count > 0 && r.B.Svc[x.j.St[0]].On).Select(x => new { i = x.i, x.j.N, x.j.St }).ToList();
        string? MediaUrl(QMedia m, string key) => m.Kind is "image" or "video" ? $"/queue/media/{m.Id}?k={Uri.EscapeDataString(key)}" : m.Kind == "web" ? m.Url : null;
        string Mark() => q.Locked != null ? "Unlicensed" : "";
        app.MapGet("/queue/api/device", async (HttpContext c, long? since, int? wait) =>
        {
            var d = Dev(c); if (d == null) return Bad("This screen is not connected any more.", 401); var r = Run(d.Branch); if (r == null) return Bad("This screen's branch was deleted.", 401); if (since > 0 && wait > 0 && !r.B.Demo) await r.Wait(since.Value, Math.Min(wait.Value, 25), c.RequestAborted); else if (r.B.Demo && since > 0) await Task.Delay(900); c.Response.Headers.CacheControl = "no-store"; var key = c.Request.Headers["X-Queue-Key"].FirstOrDefault() ?? c.Request.Query["k"].ToString();
            return r.Read(() =>
            {
                var b = r.B; object Name(int i) => new[] { "en", "ar", "zh" }.Select(l => r.Point(i, l)).ToArray(); QTicket? Tk(int? id) => r.Tk.FirstOrDefault(t => t.Id == id);
                return Results.Json(new
                {
                    rev = r.Rev, d.Type, d.Name, d.Lay, d.Lang, d.Voice, d.Print, d.Counter, now = r.Now, n = b.N, alert = b.Alert, mark = Mark(), open = r.JoinOpen, ev = b.Ev, langs = b.Set.Voice, ticker = b.Set.Ticker, @base = b.Set.Base, code = b.Code,
                    svc = d.Type == "kiosk" ? SvcView(r) : null, jr = d.Type == "kiosk" ? JrView(r) : null, names = b.Svc.Select(s => s.N),
                    calls = d.Type != "kiosk" ? b.Calls.Select(x => new { x.Ev, x.No, x.T, x.Lang, c = Name(x.C), k = x.C, s = Tk(x.Id)?.S }) : null,
                    cn = d.Type != "kiosk" ? b.Cn.Select((x, i) => (x, i)).Where(x => !x.x.Del).Select(x => new { i = x.i, n = Name(x.i), x.x.Open, x.x.Pause, no = Tk(x.x.Cur)?.No, st = Tk(x.x.Cur)?.St, s = Tk(x.x.Cur)?.S }) : null,
                    media = d.Type == "tv" ? b.Media.Select(m => new { m.Kind, m.N, m.T, m.Color, m.Secs, url = MediaUrl(m, key) }) : null
                }, J);
            });
        });
        app.MapGet("/queue/media/{id}", (HttpContext c, string id) =>
        {
            var d = Dev(c); var a = d == null ? who(c) : null; if (d == null && a == null) return Results.NotFound(); if (d != null && !(Run(d.Branch)?.B.Media.Any(m => m.Id == id) ?? false)) return Results.NotFound(); var s = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Media or SourceTypes.Image && x.Id == id); if (s == null) return Results.NotFound(); var full = Path.GetFullPath(Path.Combine(store.MediaDir, s.Addr)); if (!full.StartsWith(Path.GetFullPath(store.MediaDir)) || !File.Exists(full)) return Results.NotFound();
            var types = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider(); c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox"; return Results.File(full, types.TryGetContentType(full, out var ct) ? ct : "application/octet-stream", enableRangeProcessing: true);
        });
        object TkOut(QueueRun r, QTicket t) => new { t.No, t.Tok, t.S, n = r.B.Svc[t.S].N, ahead = r.Ahead(t), eta = r.Eta(t), at = t.T0, t.Cls, org = r.B.N, link = QueueService.Base(r) is { Length: > 0 } b ? $"{b}/q/t/{t.Tok}" : "" };
        app.MapPost("/queue/api/kiosk/join", (HttpContext c, JsonObject b) => { var d = Dev(c); if (d is not { Type: "kiosk" }) return Bad("This screen is not connected any more.", 401); var r = Run(d.Branch); if (r == null) return Results.NotFound(); if (q.Locked != null || !r.JoinOpen) return Bad("We are closed now."); return Try(() => r.Do(() => { var t = From(r, b, "kiosk"); if (t.Cls == "urgent") t.Cls = "std"; return TkOut(r, r.Join(t)); })); });
        app.MapPost("/queue/api/kiosk/checkin", (HttpContext c, JsonObject b) => { var d = Dev(c); if (d is not { Type: "kiosk" }) return Bad("This screen is not connected any more.", 401); var r = Run(d.Branch); if (r == null) return Results.NotFound(); if (q.Locked != null) return Bad("We are closed now."); if (q.Slow("code", d.Id, 60, 5)) return Bad("Too many tries. Please ask at the reception."); var code = S(b, "code", 60); var tok = code.Contains("/q/a/") ? code[(code.IndexOf("/q/a/") + 5)..] : code; return Try(() => r.Do(() => { var a = r.Ap.FirstOrDefault(x => x.St is "booked" or "missed" && (x.Code == code || x.Tok == tok)) ?? throw new QueueError("That code was not found."); return TkOut(r, r.CheckIn(a, S(b, "lang"))); })); });
        // The kiosk draws the ticket (any language, logo, QR code) and the server prints it on a network receipt printer (ESC/POS, port 9100).
        app.MapPost("/queue/api/kiosk/print", async (HttpContext c, JsonObject b) =>
        {
            var d = Dev(c); if (d is not { Type: "kiosk", Print: "net" }) return Bad("No network printer is set for this kiosk."); var w = I(b, "w") ?? 0; var h = I(b, "h") ?? 0; byte[] bits; try { bits = Convert.FromBase64String(b["bits"]?.ToString() ?? ""); } catch { return Bad("The picture of the ticket is not right."); }
            if (w is < 64 or > 832 || w % 8 != 0 || h is < 16 or > 3000 || bits.Length != w / 8 * h) return Bad("The picture of the ticket is not right."); var e = await Print(d.Host, d.Port, w, h, bits); if (e != null) store.Log(Actor.System, "Queue", $"{d.Name}: the ticket was not printed: {e}", "Warning"); return e == null ? Results.Ok(new { ok = true }) : Bad(e);
        });

        // ---------- keypads, buttons and door sensors: GET or POST, one secret address ----------
        app.MapMethods("/queue/hook/{key}", new[] { "GET", "POST" }, (HttpContext c, string key, int? counter, string? @do, int? n) =>
        {
            if (q.Slow("hook", Ip(c), 600, 1)) return Results.StatusCode(429); var d = q.Device(key, Ip(c)); if (d is not { Type: "keypad" }) return Results.NotFound(); var r = Run(d.Branch); if (r == null) return Results.NotFound(); if (q.Locked != null) return Lock(); var i = (counter ?? 0) > 0 ? r.B.Cn.Select((x, k) => (x, k)).Where(x => !x.x.Del).Skip(counter!.Value - 1).Select(x => x.k).DefaultIfEmpty(-1).First() : d.Counter ?? -1;
            return Try(() => r.Do(() => { switch (@do ?? "next") { case "next": var cc = r.C(i); if (cc.Cur != null) r.Finish(i); r.Call(i); break; case "recall": r.Recall(i); break; case "start": r.Start(i); break; case "finish": r.Finish(i); break; case "noshow": r.NoShow(i); break; case "hold": r.Hold(i); break; case "pause": r.C(i).Pause = !r.C(i).Pause; break; case "in": r.B.Occ += Math.Clamp(n ?? 1, 0, 100); break; case "out": r.B.Occ -= Math.Clamp(n ?? 1, 0, 100); break; default: throw new QueueError("Unknown action."); } return (object)new { ok = true, now = i >= 0 && r.B.Cn[i].Cur is int id ? r.T(id).No : null, waiting = i >= 0 ? r.Order(i).Count : r.Order().Count, inside = r.B.Occ }; }));
        });

        // ---------- visitors' phones ----------
        double Km(double a1, double o1, double a2, double o2) { double R = 6371, d = Math.PI / 180, x = Math.Sin((a2 - a1) * d / 2), y = Math.Sin((o2 - o1) * d / 2); return 2 * R * Math.Asin(Math.Sqrt(x * x + Math.Cos(a1 * d) * Math.Cos(a2 * d) * y * y)); }
        app.MapGet("/queue/api/p/{code}", (HttpContext c, string code) =>
        {
            var r = ByCode(code); if (r == null) return Bad("This queue was not found.", 404); c.Response.Headers.CacheControl = "no-store"; var others = r.B.Set.Quiet ? q.List.Where(x => x != r && x.B.Demo == r.B.Demo && x.B.Kind == r.B.Kind && x.JoinOpen && x.B.Set.Remote).Select(x => (x, w: x.Read(() => Enumerable.Range(0, x.B.Svc.Count).Where(i => x.B.Svc[i].On).Select(i => x.EtaFor(i)).Where(e => e != null).Select(e => e!.Value).DefaultIfEmpty(-1).Average()))).Where(x => x.w >= 0).OrderBy(x => x.w).FirstOrDefault() : default;
            return r.Read(() => { var b = r.B; var wd = (int)r.Local().DayOfWeek; var ds = r.Days.Where(d => d.Wd == wd || d.Wd == -1).Take(8).ToList(); if (ds.Count == 0) ds = r.Days.Take(8).ToList(); var here = Enumerable.Range(0, b.Svc.Count).Where(i => b.Svc[i].On).Select(i => r.EtaFor(i)).Where(e => e != null).Select(e => e!.Value).DefaultIfEmpty(0).Average(); return Results.Json(new { n = b.N, code = b.Code, open = r.JoinOpen && q.Locked == null && b.Set.Remote, online = b.Set.Online && q.Locked == null, ahead = b.Demo ? 0 : b.Set.Ahead, geo = b.Set.Radius > 0 && b.Set.Lat != null, today = b.Demo ? DateTime.Now.ToString("yyyy-MM-dd") : b.Day, now = r.Now, svc = SvcView(r), jr = JrView(r), names = b.Svc.Select(s => s.N), busy = ds.Count > 0 ? Enumerable.Range(0, 48).Select(i => ds.Average(d => d.A[i])).ToArray() : null, quiet = others.x != null && others.w < here - 2 ? new { n = others.x.B.N, code = others.x.B.Code, w = others.w } : null }, J); });
        });
        app.MapPost("/queue/api/p/{code}/join", (HttpContext c, string code, JsonObject b) =>
        {
            var r = ByCode(code); if (r == null) return Bad("This queue was not found.", 404); if (q.Slow("join", Ip(c), 200, 10)) return Bad("Too many tickets from this network. Please take a ticket at the kiosk.", 429); if (q.Locked != null || !r.JoinOpen || !r.B.Set.Remote) return Bad("We are closed now."); var st = r.B.Set;
            if (st.Radius > 0 && st.Lat is double la && st.Lon is double lo) { double? G(string n) => b[n] is JsonValue v && v.TryGetValue<double>(out var x) ? x : null; if (G("lat") is not double a1 || G("lon") is not double o1) return Bad("Please allow your location, so we know you are nearby."); if (Km(la, lo, a1, o1) * 1000 > st.Radius + Math.Min(G("acc") ?? 0, 200)) return Bad("You are too far away to join now. Please try again when you are closer."); }
            var had = S(b, "had", 40); return Try(() => r.Do(() => { if (had.Length > 0 && r.Tk.FirstOrDefault(x => x.Tok == had && x.St is "wait" or "called" && x.Tok == had) is { } old) return TkOut(r, old); var t = From(r, b, "phone"); if (t.Cls is "urgent" or "vip") t.Cls = "std"; return TkOut(r, r.Join(t)); }));
        });
        (QueueRun r, QTicket t)? ByTok(string tok) { if (tok.Length < 16) return null; foreach (var r in q.Runs.Values) if (r.Read(() => r.Tk.FirstOrDefault(t => t.Tok == tok)) is { } t) return (r, t); return null; }
        app.MapGet("/queue/api/t/{tok}", (HttpContext c, string tok) =>
        {
            c.Response.Headers.CacheControl = "no-store"; if (ByTok(tok) is not { } x) return Bad("This ticket is from an earlier day.", 404); var (r, t) = x; return r.Read(() => { var b = r.B; var cn = t.C is int i ? b.Cn[i] : null; var sv = b.Svc[t.S]; return Results.Json(new { t.No, t.St, t.S, t.Cls, t.Mode, t.Lang, t.Rate, t.Paid, t.Step, steps = t.Jr is int j && j < b.Jr.Count ? b.Jr[j].St : null, n = b.N, code = b.Code, names = b.Svc.Select(s => s.N), ahead = r.Ahead(t), eta = r.Eta(t), now = r.Now, msg = t.Msg.TakeLast(12), point = t.C is int k ? new[] { "en", "ar", "zh" }.Select(l => r.Point(k, l)).ToArray() : null, video = cn != null && t.Mode == "video" ? cn.Video : null, way = cn?.Way, fee = sv.Fee, pay = t.Paid ? "" : sv.Pay, alert = b.Alert, rec = t.Rec }, J); });
        });
        app.MapPost("/queue/api/t/{tok}/{act}", (HttpContext c, string tok, string act, JsonObject b) =>
        {
            if (ByTok(tok) is not { } x) return Bad("This ticket is from an earlier day.", 404); if (q.Slow("t", tok, 60, 5)) return Bad("Please wait a moment.", 429); var (r, t) = x; var low = false;
            var res = Try(() => { r.Do(() => { switch (act) { case "late": r.Late(t); break; case "leave": r.Leave(t); break; case "msg": { var m = S(b, "x", 300); if (m.Length == 0 || t.St is "done" or "left" or "noshow" || t.Msg.Count > 60) break; t.Msg.Add(new QMsg { F = "me", X = m, T = r.Now }); r.DirtyT(t); break; } case "rate": { if (t.St != "done") throw new QueueError("You can rate the visit when it is finished."); var first = t.Rate == 0; t.Rate = Math.Clamp(I(b, "n") ?? 5, 1, 5); t.Cmt = S(b, "x", 500); low = t.Rate <= 2 && (first || t.Cmt.Length > 0); r.DirtyT(t); break; } default: throw new QueueError("Unknown action."); } }); return null; });
            if (low) q.Low(r, t); return res;
        });
        app.MapGet("/queue/api/p/{code}/slots", (HttpContext c, string code, int s, string day) => { var r = ByCode(code); if (r == null || !r.B.Set.Online) return Results.NotFound(); if (q.Slow("slots", Ip(c), 600, 5)) return Results.StatusCode(429); return Results.Ok(Slots(r, s, day, false).Where(x => x.free > 0).Select(x => x.t)); });
        app.MapPost("/queue/api/p/{code}/book", (HttpContext c, string code, JsonObject b) => { var r = ByCode(code); if (r == null || !r.B.Set.Online) return Results.NotFound(); if (q.Locked != null) return Bad("We are closed now."); if (q.Slow("book", Ip(c), 60, 10)) return Bad("Too many bookings from this network. Please try again later.", 429); return Try(() => { lock (bookLock) { var a = Book(r, b, false); return new { a.Tok, a.Code }; } }); });
        (QueueRun r, QAppt a)? ApTok(string tok) { if (tok.Length < 16) return null; foreach (var r in q.Runs.Values) if (r.Read(() => r.Ap.FirstOrDefault(a => a.Tok == tok)) is { } a) return (r, a); return q.Db.ApptByTok(tok) is { } x && Run(x.b) is { } r2 ? (r2, x.a) : null; }
        app.MapGet("/queue/api/a/{tok}", (string tok) => ApTok(tok) is { } x ? Results.Json(new { n = x.r.B.N, code = x.r.B.Code, x.a.Day, x.a.T, x.a.S, sn = x.r.B.Svc[x.a.S].N, x.a.Name, x.a.St, x.a.Mode, x.a.Lang, ap = x.a.Code, today = x.a.Day == x.r.B.Day, tk = x.a.Tk is int id ? x.r.Read(() => x.r.Tk.FirstOrDefault(t => t.Id == id)?.Tok) : null }, J) : Bad("This appointment was not found.", 404));
        app.MapPost("/queue/api/a/{tok}/{act}", (string tok, string act, JsonObject b) => ApTok(tok) is not { } x ? Bad("This appointment was not found.", 404) : q.Slow("a", tok, 30, 5) ? Bad("Please wait a moment.", 429) : Try(() =>
        {
            var (r, a) = x; if (a.St != "booked") throw new QueueError("This appointment can no longer be changed."); if (act == "cancel") { a.St = "cancel"; SaveAp(r, a); return null; }
            if (act == "move") lock (bookLock) { var d = S(b, "day", 10); var t = I(b, "t") ?? -1; if (!Slots(r, a.S, d, false).Any(s => s.t == t && s.free > 0)) throw new QueueError("That time is no longer free. Please choose another."); r.Do(() => r.Ap.Remove(a)); a.Day = r.B.Demo ? r.B.Day : d; a.T = t; a.Told = false; if (a.Day == r.B.Day) r.Do(() => { r.Ap.Add(a); r.DirtyAp(a); }); else { q.Db.SaveAppt(r.B.Id, a); r.Do(() => { r.ApRev = r.Rev; }); } q.TellAppt(r, "book", a); return null; }
            throw new QueueError("Unknown action.");
        }));
        // The bookings as a calendar (Google, Outlook and Apple calendars subscribe to it).
        app.MapGet("/queue/ics/{key}.ics", (string key) =>
        {
            var r = q.Runs.Values.FirstOrDefault(r => r.B.Ics.Length > 10 && r.B.Ics == key); if (r == null) return Results.NotFound(); static string E(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n"); var o = r.B.Offset ?? (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes; var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Hipersign//Queue Pro//EN\r\n").Append("X-WR-CALNAME:").Append(E(QueueRun.L(r.B.N, "en"))).Append("\r\n"); var all = r.B.Demo ? r.Read(() => r.Ap.ToList()) : q.Db.Appts(r.B.Id, r.Local().AddDays(-14).ToString("yyyy-MM-dd"), "9999");
            foreach (var a in all.Where(a => a.St != "cancel" && DateTime.TryParse(a.Day, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))) { var d = DateTime.Parse(a.Day, CultureInfo.InvariantCulture).AddMinutes(a.T - o); sb.Append($"BEGIN:VEVENT\r\nUID:{r.B.Id}-{a.Id}@queuepro\r\nDTSTAMP:{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}\r\nDTSTART:{d:yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{d.AddMinutes(r.B.Svc[a.S].Avg):yyyyMMdd'T'HHmmss'Z'}\r\nSUMMARY:{E(QueueRun.L(r.B.Svc[a.S].N, "en") + ": " + a.Name)}\r\nDESCRIPTION:{a.Code}\r\nEND:VEVENT\r\n"); }
            return Results.Text(sb.Append("END:VCALENDAR\r\n").ToString(), "text/calendar; charset=utf-8");
        });

        // ---------- 27 Dec 2026: plain SMS in. The SMS company sends each incoming message to /queue/sms/<secret>, as a form,
        // JSON or the query (from/From/msisdn/sender/phone and text/Body/message/content); the answer goes back by SMS. ----------
        app.MapMethods("/queue/sms/{key}", new[] { "GET", "POST" }, async (HttpContext c, string key) =>
        {
            var cfg = q.Send.Cfg; if (!cfg.SmsOn || cfg.SmsIn.Length < 16 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(cfg.SmsIn))) return Results.NotFound();
            if (c.Request.ContentLength > 20_000) return Results.StatusCode(413);
            var f = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in c.Request.Query) f[kv.Key] = kv.Value.ToString();
            if (c.Request.HasFormContentType) foreach (var kv in await c.Request.ReadFormAsync()) f[kv.Key] = kv.Value.ToString();
            else if (c.Request.Method == "POST") { try { var n = await JsonNode.ParseAsync(c.Request.Body); if (n is JsonObject o) foreach (var kv in o) if (kv.Value is JsonValue v) f[kv.Key] = v.ToString(); } catch { } }
            string Pick(params string[] ks) { foreach (var k in ks) if (f.TryGetValue(k, out var v) && v.Length > 0) return v; return ""; }
            var from = new string(Pick("from", "msisdn", "sender", "phone", "mobile").Where(char.IsDigit).ToArray()); var text = Pick("text", "body", "message", "content", "msg");
            if (from.Length < 7 || q.Slow("sms", from, 30, 5)) return Results.Ok();
            try { var a = q.Send.Chat(from, "", Cl(text, 500), id2 => id2.Length > 0 ? Run(id2) : q.List.FirstOrDefault(r => !r.B.Demo), t => { var r = q.Runs.Values.First(r => r.Tk.Contains(t)); return q.Link(r, t); }, () => q.Locked, sms: true); q.Send.Done("SMS", from, "", await q.Send.Sms("+" + from, a)); } catch (QueueError) { }
            return Results.Ok();
        });
        // ---------- WhatsApp (Meta Cloud API) ----------
        app.MapGet("/queue/whatsapp", (HttpContext c) => q.Send.Cfg.WaVerify.Length > 0 && c.Request.Query["hub.verify_token"] == q.Send.Cfg.WaVerify ? Results.Text(c.Request.Query["hub.challenge"].ToString()) : Results.StatusCode(403));
        app.MapPost("/queue/whatsapp", async (HttpContext c) =>
        {
            if (!q.Send.Cfg.WaOn) return Results.NotFound(); using var ms = new MemoryStream(); if (c.Request.ContentLength > 200_000) return Results.StatusCode(413); await c.Request.Body.CopyToAsync(ms); var raw = ms.ToArray(); if (!q.Send.Signed(raw, c.Request.Headers["X-Hub-Signature-256"].FirstOrDefault())) return Results.StatusCode(403); JsonNode? n; try { n = JsonNode.Parse(raw); } catch { return Results.Ok(); }
            foreach (var ch in (n?["entry"] as JsonArray ?? new()).SelectMany(e => e?["changes"] as JsonArray ?? new())) { var v = ch?["value"]; foreach (var m in v?["messages"] as JsonArray ?? new()) { var from = m?["from"]?.ToString() ?? ""; var id = m?["id"]?.ToString() ?? ""; var text = m?["text"]?["body"]?.ToString() ?? m?["button"]?["text"]?.ToString() ?? ""; if (from.Length == 0 || q.Slow("wa", from, 30, 5) || (id.Length > 0 && q.Slow("wamid", id, 1, 60))) continue; var name = v?["contacts"]?[0]?["profile"]?["name"]?.ToString() ?? ""; try { var a = q.Send.Chat(from, Cl(name, 80), Cl(text, 500), id2 => id2.Length > 0 ? Run(id2) : q.List.FirstOrDefault(r => !r.B.Demo), t => { var r = q.Runs.Values.First(r => r.Tk.Contains(t)); return q.Link(r, t); }, () => q.Locked); q.Send.Done("WhatsApp", from, "", await q.Send.WaText(from, a)); } catch (QueueError) { } } }
            return Results.Ok();
        });
    }

    static async Task<string?> Print(string host, int port, int w, int h, byte[] bits)
    {
        try
        {
            using var t = new TcpClient(); using var ct = new CancellationTokenSource(8000); await t.ConnectAsync(host, port, ct.Token); var s = t.GetStream(); var bw = w / 8; var o = new MemoryStream(); o.Write(new byte[] { 0x1B, 0x40, 0x1B, 0x61, 1 });   // reset, centre
            for (var y = 0; y < h; y += 256) { var n = Math.Min(256, h - y); o.Write(new byte[] { 0x1D, 0x76, 0x30, 0, (byte)(bw & 255), (byte)(bw >> 8), (byte)(n & 255), (byte)(n >> 8) }); o.Write(bits, y * bw, n * bw); }
            o.Write(new byte[] { 0x1B, 0x64, 4, 0x1D, 0x56, 66, 0 }); await s.WriteAsync(o.ToArray(), ct.Token); await s.FlushAsync(ct.Token); return null;   // feed and cut
        }
        catch (Exception e) { return e is OperationCanceledException ? "The printer does not answer." : e.Message; }
    }
}
