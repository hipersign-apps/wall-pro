using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace WallPro;

/// <summary>25 Dec 2026: Queue Pro's addresses. Staff sign in as in the rest of the suite; a kiosk, TV or counter display
/// has its own key after pairing with a 6-digit code; a visitor's phone knows only its own ticket's secret.</summary>
public static class QueueApi
{
    record Pend(string Code, string Key, DateTime At, string Ip);
    static readonly ConcurrentDictionary<string, Pend> Pending = new();
    static readonly ConcurrentDictionary<string, (int n, DateTime from)> Rate = new();
    static bool Braked(string key, int max, int minutes = 10)
    {
        var now = DateTime.UtcNow; if (Rate.Count > 20000) foreach (var k in Rate.Where(x => now - x.Value.from > TimeSpan.FromMinutes(10)).Select(x => x.Key).ToList()) Rate.TryRemove(k, out _);
        return Rate.AddOrUpdate(key, (1, now), (_, v) => now - v.from > TimeSpan.FromMinutes(minutes) ? (1, now) : (v.n + 1, v.from)).n > max;
    }
    static string? S(JsonElement b, string n) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double? D(JsonElement b, string n) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    static int? I(JsonElement b, string n) => D(b, n) is { } d && Math.Abs(d) < 1e9 ? (int)d : null;
    static long? Lg(JsonElement b, string n) => D(b, n) is { } d && Math.Abs(d) < 9e15 ? (long)d : null;
    static bool? Bo(JsonElement b, string n) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    static string C(string? s, int max) { s = new string((s ?? "").Where(ch => !char.IsControl(ch) || ch == '\n').ToArray()).Trim(); return s.Length > max ? s[..max] : s; }
    static string[] C3(string[]? a, int max) => Enumerable.Range(0, 3).Select(i => C(a != null && a.Length > i ? a[i] : "", max)).ToArray();
    static string Phone(string? s) { var p = new string((s ?? "").Where(ch => char.IsAsciiDigit(ch) || ch == '+').ToArray()); return p.TrimStart('+').Length is >= 6 and <= 16 ? (p.StartsWith('+') ? "+" : "") + p.Replace("+", "") : ""; }
    static string Lang(string? l) => l is "ar" or "zh" ? l : "en";

    /// <summary>The bytes and type of a logo sent as a data address; null when it is not really a PNG or JPEG.</summary>
    static (byte[] b, string type)? LogoOf(string s)
    {
        var i = s.IndexOf(";base64,"); if (i < 0) return null; byte[] b; try { b = Convert.FromBase64String(s[(i + 8)..]); } catch { return null; }
        return b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 ? (b, "image/png") : b.Length > 8 && b[0] == 0xFF && b[1] == 0xD8 ? (b, "image/jpeg") : null;
    }
    /// <summary>Answers to a service's questions, by place: a choice number or a text. Missing required ones are refused.</summary>
    static List<QAns> Answers(QSvc s, JsonElement j, bool must)
    {
        var l = new List<QAns>(); var a = j.TryGetProperty("ans", out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : new();
        for (int i = 0; i < s.Ask.Count; i++)
        {
            var q = s.Ask[i]; var x = i < a.Count ? a[i] : default; string[]? r = null;
            if (q.Opts.Count > 0) { if (x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var k) && k >= 0 && k < q.Opts.Count) r = q.Opts[k]; } else if (x.ValueKind == JsonValueKind.String && C(x.GetString(), 300) is { Length: > 0 } t) r = new[] { t, "", "" };
            if (r != null) l.Add(new QAns { Q = q.N, A = r }); else if (q.Req && must) throw new QStop("Please answer the questions marked with a star.");
        }
        return l;
    }
    /// <summary>Makes a branch's setup safe: lengths, limits, and no reference to a service or counter that is gone.</summary>
    public static void Clean(QBranch b)
    {
        static string[] Fill(string[] a) { if (a[0].Length == 0) a[0] = a.FirstOrDefault(x => x.Length > 0) ?? ""; return a; }
        static double Cl(double v, double a, double z) => double.IsFinite(v) ? Math.Clamp(v, a, z) : a;
        b.N = C3(b.N, 80); if (b.N[0].Length == 0) b.N[0] = b.N.FirstOrDefault(x => x.Length > 0) ?? ""; if (b.N[0].Length == 0) throw new QStop("Name the branch.");
        b.Pt = C3(b.Pt, 30); if (b.Pt[0].Length == 0) b.Pt = new[] { "Counter", "شباك", "窗口" };
        b.Venue = C(b.Venue, 30); b.Tz = C(b.Tz, 60); if (b.Tz.Length > 0 && DigitalSignage.FindZone(b.Tz) == null) throw new QStop("That time zone is not known.");
        b.Hours = Enumerable.Range(0, 7).Select(i => { var h = b.Hours != null && b.Hours.Length > i ? C(b.Hours[i], 11) : ""; if (h.Length > 0 && QRoom.ParseHours(h) == null) throw new QStop("Type opening hours like 08:00-18:00, or leave the day empty."); return h; }).ToArray();
        if (b.Svc.Count == 0) throw new QStop("Keep at least one service."); if (b.Svc.Count > 40) throw new QStop("At most 40 services.");
        int next = Math.Max(b.NextId, 1 + b.Svc.Select(x => x.Id).Concat(b.Cn.Select(x => x.Id)).Concat(b.Jr.Select(x => x.Id)).DefaultIfEmpty(0).Max());
        foreach (var s in b.Svc)
        {
            if (s.Id <= 0) s.Id = next++; s.P = new string(C(s.P, 2).ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray()); s.N = C3(s.N, 60); s.Kw = C(s.Kw, 300); s.Avg = Cl(s.Avg, .5, 480); s.Cap = Math.Clamp(s.Cap, 1, 100);
            s.Ask = (s.Ask ?? new()).Take(8).Select(q => new QAsk { N = Fill(C3(q.N, 120)), Req = q.Req, Opts = (q.Opts ?? new()).Take(12).Select(o => Fill(C3(o, 60))).Where(o => o[0].Length > 0).ToList() }).Where(q => q.N[0].Length > 0).ToList();
            if (s.P.Length == 0) throw new QStop("Give every service a letter."); if (s.N[0].Length == 0) s.N[0] = s.N.FirstOrDefault(x => x.Length > 0) ?? throw new QStop("Name every service.");
        }
        if (b.Svc.GroupBy(s => s.Id).Any(g => g.Count() > 1) || b.Svc.GroupBy(s => s.P).Any(g => g.Count() > 1)) throw new QStop("Two services have the same letter.");
        var sv = b.Svc.Select(s => s.Id).ToHashSet();
        if (b.Cn.Count > 200) throw new QStop("At most 200 counters in a branch.");
        foreach (var c in b.Cn) { if (c.Id <= 0) c.Id = next++; c.No = Math.Clamp(c.No, 0, 9999); c.Meet = C(c.Meet, 500); if (c.Meet.Length > 0 && !(Uri.TryCreate(c.Meet, UriKind.Absolute, out var mu) && mu.Scheme == "https")) throw new QStop("The video link must start with https://"); c.Label = c.Label is { } l && l.Any(x => !string.IsNullOrWhiteSpace(x)) ? C3(l, 40) : null; if (c.Label is { } q && q[0].Length == 0) q[0] = q.First(x => x.Length > 0); c.Sk = (c.Sk ?? new()).Where(sv.Contains).Distinct().ToList(); }
        for (int i = 0; i < b.Cn.Count; i++) if (b.Cn[i].No == 0) b.Cn[i].No = 1 + b.Cn.Max(c => c.No);
        if (b.Cn.GroupBy(c => c.Id).Any(g => g.Count() > 1) || b.Cn.GroupBy(c => c.No).Any(g => g.Count() > 1)) throw new QStop("Two counters have the same number.");
        foreach (var j in b.Jr) { if (j.Id <= 0) j.Id = next++; j.N = C3(j.N, 60); if (j.N[0].Length == 0) j.N[0] = j.N.FirstOrDefault(x => x.Length > 0) ?? "?"; j.St = (j.St ?? new()).Where(sv.Contains).Take(20).ToList(); }
        b.Jr = b.Jr.Where(j => j.St.Count > 0).Take(40).ToList(); b.NextId = next;
        var r = b.Rules; r.Senior = Cl(r.Senior, 0, 200); r.Access = Cl(r.Access, 0, 200); r.Vip = Cl(r.Vip, 0, 200); r.Urgent = Cl(r.Urgent, 0, 5000); r.Booked = Cl(r.Booked, 0, 200); r.Journey = Cl(r.Journey, 0, 200); r.Sla = Cl(r.Sla, 1, 480); r.Esc = Cl(r.Esc, 0, 50); r.Fair = Math.Clamp(r.Fair, 0, 50); r.Late = Cl(r.Late, 1, 60);
        var t = b.Set; t.Voice = (t.Voice ?? new()).Where(x => x is "en" or "ar" or "zh").Distinct().ToList(); t.Cap = Math.Clamp(t.Cap, 1, 100000); t.KeepDays = Math.Clamp(t.KeepDays, 1, 730); t.NewDay = Math.Clamp(t.NewDay, 0, 12); t.Slot = t.Slot is 10 or 15 or 20 or 30 or 45 or 60 ? t.Slot : 30;
        t.Tpl = (t.Tpl ?? new()).Where(x => QRoom.Std.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => C3(x.Value, 300)); t.Ticker = C3(t.Ticker, 300);
        t.Cards = (t.Cards ?? new()).Take(12).Select(c => new QCard { T = C3(c.T, 80), X = C3(c.X, 200), Bg = System.Text.RegularExpressions.Regex.IsMatch(c.Bg ?? "", "^#[0-9a-fA-F]{6}$") ? c.Bg! : "#7a3be0" }).ToList();
        t.Outcomes = (t.Outcomes ?? new()).Take(30).Select(x => Fill(C3(x, 60))).Where(x => x[0].Length > 0).ToList(); t.Remind = Math.Clamp(t.Remind, 0, 168); t.WarnWait = Math.Clamp(t.WarnWait, 0, 600); t.WarnTo = C(t.WarnTo, 1000);
        t.Report = t.Report is "daily" or "weekly" ? t.Report : "off"; t.ReportLang = Lang(t.ReportLang); t.Near = Math.Clamp(t.Near, 0, 100000); if (t.Lat is not (>= -90 and <= 90) || t.Lon is not (>= -180 and <= 180)) { t.Lat = t.Lon = null; t.Near = 0; }
        t.Color = System.Text.RegularExpressions.Regex.IsMatch(t.Color ?? "", "^#[0-9a-fA-F]{6}$") ? t.Color! : ""; if (t.Logo is { Length: > 0 } lg && (lg.Length > 400_000 || LogoOf(lg) == null)) throw new QStop("Choose a PNG or JPEG picture under 300 KB."); t.Logo ??= "";
        b.Staff = (b.Staff ?? new()).Distinct().Take(2000).ToList();
    }

    public static void Map(WebApplication app, Queue q, Store store, Licence lic, string consoleDir, Func<HttpContext, Actor?> who, Func<Actor?, IResult> deny)
    {
        IResult Ok(object? o = null) => Results.Json(o ?? new { ok = true }, Json.Opts);
        IResult Bad(string m, int code = 400) => Results.Json(new { error = m }, statusCode: code);
        IResult Try(QRoom r, Func<object?> f) { try { lock (r.Lock) return Ok(f()); } catch (QStop e) { return Bad(e.Message, 409); } }
        bool In(Actor a, QBranch b) => a.Level >= 3 || a.Role == Roles.Api || b.Staff.Count == 0 || b.Staff.Contains(a.Id);
        static string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "";
        (int Allowed, int Used) Seats() { var p = lic.ProductState("queue"); return (p.State == "licensed" && p.Qty > 0 ? p.Qty : int.MaxValue, q.Rooms.Values.Sum(r => r.B.Cn.Count)); }
        void Fit(QBranch b, int before) { var (al, used) = Seats(); if (b.Cn.Count > before && used - before + b.Cn.Count > al) throw new QStop($"This licence is for {al} counters, in all branches together. Ask your supplier for more."); }

        app.Use(async (c, next) =>
        {   // The address visitors' phones use, learned from the console's own requests (or typed under Setup): a name or
            // address other PCs use too, on plain http inside a company, so phones show no certificate warning.
            if (c.Request.Path.StartsWithSegments("/api/q"))
            {
                var h = c.Request.Host; var isIp = System.Net.IPAddress.TryParse(h.Host, out var ip); var only = store.Settings.HttpsOnly;
                string Http(string host) => only && WallPro.Room.HttpsPort > 0 ? $"https://{host}:{WallPro.Room.HttpsPort}" : $"http://{host}" + (EngineLink.HttpPort == 80 ? "" : ":" + EngineLink.HttpPort);
                bool loop = h.Host == "localhost" || isIp && System.Net.IPAddress.IsLoopback(ip!);
                if (!loop && who(c) != null) q.Base = ServerRole.Cloud || c.Request.IsHttps && !isIp && h.Host.Contains('.') ? $"https://{h.Value}" : Http(h.Host);
                else if (q.Base.Length == 0) q.Base = Http(q.LanUrl.Length > 0 ? q.LanUrl : h.Host);
            }
            await next();
        });
        foreach (var p in new[] { "/queue", "/queue/screen", "/q/{code}", "/q/{code}/{key}", "/q/{code}/a/{key}" })
            app.MapGet(p, (HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; c.Response.Headers["Referrer-Policy"] = "no-referrer"; return Results.File(Path.Combine(consoleDir, "queue", "app.html"), "text/html"); });

        // ---------- staff ----------
        object Summary(QRoom r, double now)
        {
            var f = r.Forecast(now).New.Where(x => x.Value != null && r.B.Svc.Any(s => s.Id == x.Key && s.On)).Select(x => x.Value!.Value).ToList();
            return new { r.B.Id, r.B.Code, r.B.N, r.B.Venue, eta = f.Count == 0 ? (double?)null : f.Average(), wait = r.Tk.Count(t => t.St == "wait"), open = r.B.Cn.Count(c => c.Open), counters = r.B.Cn.Count, done = r.Tk.Count(t => t.St == "done"), sla = r.B.Rules.Sla, stats = QRoom.StatsOf(r.Tk, now, r.B.Rules.Sla) };
        }
        app.MapGet("/api/q", (HttpContext c) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); var now = QRoom.Now; var (al, used) = Seats(); var st = lic.ProductState("queue");
            return Ok(new
            {
                me = new { a.Id, a.Name, a.Role, a.Level }, now, @public = q.Public, licence = new { st.State, st.Note, allowed = al == int.MaxValue ? -1 : al, used, locked = lic.Locked("queue") },
                branches = q.Rooms.Values.OrderBy(r => r.B.N[0]).Where(r => In(a, r.B)).Select(r => { lock (r.Lock) return Summary(r, now); }).ToList(),
                devices = a.Level >= 2 ? q.Devices.Values.OrderBy(d => d.Name).Select(Dev).ToList() : null,
                users = a.Level >= 2 ? store.Users.Where(u => u.On && u.Role != Roles.Api).Select(u => new { u.Id, u.Name, u.Role }).ToList() : null,
                sms = a.Level >= 3 ? new { q.G.PublicUrl, q.G.SmsOn, q.G.SmsUrl, q.G.SmsBody, header = q.G.SmsHeader != null, sent = q.Sent.Reverse(), q.G.ChatOn, chat = q.G.ChatKey.Length > 0 ? $"{q.Public}/api/q/chat/{q.G.ChatKey}" : null } : null, test = Queue.Testing ? true : (bool?)null,
            });
        });
        object Dev(QDevice d) => new { d.Id, d.Name, d.Branch, d.Kind, d.Counter, d.Lang, d.Layout, d.Media, d.Voice, d.Print, d.Printer, d.PrintW, seen = d.Seen, online = d.Seen is { } s && DateTime.UtcNow - s < TimeSpan.FromSeconds(20) };
        QRoom? Room(string id, Actor a) => q.Rooms.TryGetValue(id, out var r) && In(a, r.B) ? r : null;
        object State(QRoom r, bool full, Actor a)
        {
            var now = QRoom.Now; var f = r.Forecast(now);
            return new
            {
                r.Rev, now, off = r.Zone.GetUtcOffset(DateTime.UtcNow).TotalMinutes, b = r.B, stats = QRoom.StatsOf(r.Tk, now, r.B.Rules.Sla), today = r.Bins(r.Tk),
                tk = r.Tk.Where(t => t.St is "wait" or "called" or "serving" or "hold").Select(t => new { t.Id, t.No, t.S, t.Cls, t.Ch, t.T0, t.Tq, t.St, t.C, t.Only, t.Hc, t.Jr, t.Step, t.Name, phone = t.Phone.Length > 4 ? "…" + t.Phone[^4..] : "", t.Grp, t.Mode, t.Lang, t.Ap, t.Back, t.Top, t.Note, t.Rec, t.W1, t.Tc, t.Ts, t.Ans, visits = t.Past, hist = t.Hist.Count, say = t.Msg.LastOrDefault(m => m.F == "me")?.X, eta = f.Eta.GetValueOrDefault(t.Id) }),
                etaNew = f.New, ap = r.Ap.Where(x => r.DayOf(x.T) == r.B.Day).OrderBy(x => x.T), past = full ? r.Past : null, std = full ? QRoom.Std : null,
            };
        }
        app.MapGet("/api/q/b/{id}", (HttpContext c, string id, long? rev, bool? full) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound();
            lock (r.Lock) { r.Roll(QRoom.Now); return rev == r.Rev ? Ok(new { r.Rev, now = QRoom.Now, same = true }) : Ok(State(r, full == true, a)); }
        });
        app.MapPost("/api/q/b", (HttpContext c, JsonElement j) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return deny(a); if (q.Rooms.Count >= 500) return Bad("At most 500 branches per server.");
            try
            {
                var b = JsonSerializer.Deserialize<QBranch>(j, Json.Opts)!; b.Id = Store.NewId("qb"); do b.Code = Queue.Rand(6); while (q.ByCode(b.Code) != null);
                Clean(b); b.Day = ""; b.Seq = new(); b.Calls = new(); b.Log = new(); b.Alert = null; b.Ev = 0; b.Occ = 0; b.Prio = 0; foreach (var x in b.Cn) { x.Cur = null; x.Open = x.Pause = false; x.Uid = null; x.Who = ""; }
                Fit(b, 0); var r = new QRoom(q, b); lock (r.Lock) r.Roll(QRoom.Now); q.Rooms[b.Id] = r; store.Log(a, "Queue", $"Added branch {b.N[0]}"); return Ok(new { b.Id, b.Code });
            }
            catch (QStop e) { return Bad(e.Message); }
        });
        app.MapPut("/api/q/b/{id}", (HttpContext c, string id, JsonElement j) =>
        {   // Any of: n, pt, tz, hours, svc, cn, jr, rules, set, staff. The running day is never taken from the console.
            var a = who(c); if (a is not { Level: >= 2 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound();
            try
            {
                lock (r.Lock)
                {
                    var o = r.B; var b = JsonSerializer.Deserialize<QBranch>(JsonSerializer.Serialize(o, Json.Opts), Json.Opts)!; var n = JsonSerializer.Deserialize<QBranch>(j, Json.Opts)!;
                    bool H(string k) => j.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null;
                    if (H("n")) b.N = n.N; if (H("pt")) b.Pt = n.Pt; if (H("tz")) b.Tz = n.Tz; if (H("hours")) b.Hours = n.Hours; if (H("svc")) b.Svc = n.Svc; if (H("jr")) b.Jr = n.Jr; if (H("rules")) b.Rules = n.Rules; if (H("set")) b.Set = n.Set; if (H("staff") && a.Level >= 3) b.Staff = n.Staff;
                    if (H("cn"))
                    {
                        foreach (var x in n.Cn) { var y = o.Cn.FirstOrDefault(z => z.Id == x.Id && x.Id > 0); x.Open = y?.Open ?? false; x.Pause = y?.Pause ?? false; x.Uid = y?.Uid; x.Who = y?.Who ?? ""; x.Cur = y?.Cur; }
                        if (o.Cn.FirstOrDefault(z => z.Cur != null && n.Cn.All(x => x.Id != z.Id)) is { } busy) throw new QStop($"Counter {busy.No} is serving a visitor. Finish first, then remove it.");
                        b.Cn = n.Cn;
                    }
                    Clean(b); Fit(b, o.Cn.Count);
                    var gone = o.Svc.Where(s => b.Svc.All(x => x.Id != s.Id)).Select(s => s.Id).ToHashSet();
                    if (r.Tk.Any(t => gone.Contains(t.S) && t.St is "wait" or "called" or "serving" or "hold")) throw new QStop("Visitors are waiting for that service. Switch it off instead, and remove it when they are served.");
                    foreach (var t in r.Tk.Where(t => t.St is "wait" or "called" or "serving" or "hold"))
                    {   // open tickets keep a valid journey step and counter
                        if (t.Jr is { } ji) { var nj = b.Jr.FirstOrDefault(x => x.Id == ji); if (nj == null) t.Jr = null; else if (nj.St.IndexOf(t.S) is var k && k >= 0) t.Step = k; else t.Jr = null; }
                        if (t.Only is { } oc && b.Cn.All(x => x.Id != oc)) t.Only = null; q.PutTicket(b.Id, t);
                    }
                    r.B = b; r.Touch(); store.Log(a, "Queue", $"Changed the setup of {b.N[0]}"); return Ok(State(r, true, a));
                }
            }
            catch (QStop e) { return Bad(e.Message); }
        });
        app.MapDelete("/api/q/b/{id}", (HttpContext c, string id) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound();
            lock (r.Lock) { q.DropBranch(id); store.Log(a, "Queue", $"Removed branch {r.B.N[0]} with its tickets and screens"); } return Ok();
        });
        // One address for everything staff do; the answer is the new state.
        app.MapPost("/api/q/b/{id}/do", (HttpContext c, string id, JsonElement j) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound();
            return Try(r, () =>
            {
                r.Roll(QRoom.Now); var act = S(j, "a") ?? ""; object? extra = null;
                QCounter Cn() { var k = r.Cn(I(j, "c") ?? 0); if (k.Open && k.Uid != a.Id && a.Level < 2 && a.Role != Roles.Api) throw new QStop($"{k.Who} is working at this counter."); return k; }
                QTicket Tk() => r.T(Lg(j, "id") ?? 0);
                switch (act)
                {
                    case "take": { var k = r.Cn(I(j, "c") ?? 0); r.Take(k, a.Id, a.Name, a.Level >= 2); break; }
                    case "open": { if (a.Level < 2) throw new QStop("Your role cannot do that."); var k = r.Cn(I(j, "c") ?? 0); if (k.Open) r.Close(k, a.Name); else { k.Open = true; k.Pause = false; k.Uid = null; k.Who = C(S(j, "who"), 40) is { Length: > 0 } w ? w : a.Name; r.Touch(); } break; }
                    case "close": r.Close(Cn(), a.Name); break;
                    case "pause": r.Pause(Cn()); break;
                    case "next": r.Call(Cn()); break;
                    case "pick": r.Call(Cn(), Tk()); break;
                    case "recall": r.Recall(Cn()); break;
                    case "start": r.Start(Cn()); break;
                    case "finish": r.Finish(Cn(), I(j, "out")); break;
                    case "fnext": { var k = Cn(); r.Finish(k, I(j, "out")); if (!k.Pause && r.Order(QRoom.Now, k).Count > 0) r.Call(k); break; }
                    case "noshow": r.NoShow(Cn()); break;
                    case "hold": r.Hold(Cn()); break;
                    case "unhold": r.Unhold(Tk(), Cn()); break;
                    case "transfer": r.Transfer(Cn(), I(j, "s"), I(j, "to")); break;
                    case "note": r.Note(Tk(), C(S(j, "note"), 500), C(S(j, "msg"), 300)); break;
                    case "join": extra = Pub(r, r.Join(I(j, "s") ?? 0, "desk", S(j, "cls") ?? "std", I(j, "jr"), C(S(j, "name"), 60), Phone(S(j, "phone")), I(j, "grp") ?? 1, "here", Lang(S(j, "lang")), by: a.Name)); break;
                    case "broadcast": { if (C(S(j, "x"), 300) is not { Length: > 0 } x) throw new QStop("Type the message."); extra = new { n = r.Broadcast(x, a.Name) }; store.Log(a, "Queue", $"Message to everybody waiting at {r.B.N[0]}"); break; }
                    case "checkin": extra = Pub(r, r.CheckIn(r.Ap.FirstOrDefault(x => x.Id == Lg(j, "id")) ?? throw new QStop("That appointment was not found."), a.Name)); break;
                    case "top": r.Top(Tk(), a.Name); break;
                    case "set": r.Change(Tk(), S(j, "cls"), I(j, "s"), a.Name); break;
                    case "remove": r.Leave(Tk(), a.Name); break;
                    case "back": r.Back(Tk(), a.Name); break;
                    case "occ": r.Occ(I(j, "d") ?? 0); break;
                    case "skill": { if (a.Level < 2) throw new QStop("Your role cannot do that."); var k = r.Cn(I(j, "c") ?? 0); var s = r.Svc(I(j, "s") ?? 0).Id; if (!k.Sk.Remove(s)) k.Sk.Add(s); r.Touch(); break; }
                    case "alert": { var x = j.TryGetProperty("x", out var v) && v.ValueKind == JsonValueKind.Array ? C3(v.Deserialize<string[]>(), 300) : null; if (x != null && x[0].Length == 0) x[0] = x.FirstOrDefault(z => z.Length > 0) ?? throw new QStop("Type the message."); r.SetAlert(x, a.Name); store.Log(a, "Queue", (x == null ? "Ended the alert at " : "Alert on the screens of ") + r.B.N[0] + (x == null ? "" : ": " + x[0])); break; }
                    case "book": { var ap = r.Book(I(j, "s") ?? 0, D(j, "t") ?? 0, C(S(j, "name"), 60), Phone(S(j, "phone")), S(j, "mode") ?? "here", Lang(S(j, "lang")), a.Name); extra = new { ap.Code, ap.T }; break; }
                    case "unbook": { var ap = r.Ap.FirstOrDefault(x => x.Id == Lg(j, "id")) ?? throw new QStop("That appointment was not found."); r.Unbook(ap, true); break; }
                    case "move": { var ap = r.Ap.FirstOrDefault(x => x.Id == Lg(j, "id")) ?? throw new QStop("That appointment was not found."); r.Move(ap, D(j, "t") ?? 0); break; }
                    default: throw new QStop("Unknown action.");
                }
                return new { extra, state = State(r, false, a) };
            });
        });
        app.MapGet("/api/q/b/{id}/closed", (HttpContext c, string id, string? find) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound(); var f = (find ?? "").Trim().ToLowerInvariant();
            lock (r.Lock) return Ok(r.Tk.Where(t => t.St is "done" or "left" or "noshow" && (f.Length == 0 || (t.No + " " + t.Name).ToLowerInvariant().Contains(f))).Reverse().Take(80).Select(t => new { t.Id, t.No, t.S, t.Cls, t.Ch, t.T0, t.St, t.Name, t.W1, t.Te, t.Rate }).ToList());
        });
        // The whole number, only for calling somebody back; it is written to the event log.
        app.MapGet("/api/q/b/{id}/phone/{tid:long}", (HttpContext c, string id, long tid) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound();
            lock (r.Lock) { if (r.Tk.FirstOrDefault(t => t.Id == tid && t.Mode == "back") is not { } t) return Results.NotFound(); store.Log(a, "Queue", $"Opened the phone number of {t.No} at {r.B.N[0]}"); return Ok(new { t.Phone }); }
        });
        app.MapGet("/api/q/b/{id}/slots", (HttpContext c, string id, int s, string d) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound(); if (!DateOnly.TryParse(d, out var day)) return Bad("Choose a day.");
            return Try(r, () => { var f = r.Utc(day.ToDateTime(TimeOnly.MinValue)); var z = r.Utc(day.AddDays(1).ToDateTime(TimeOnly.MinValue)); return new { slots = r.Slots(s, day, QRoom.Now).Select(x => new { t = x.T, free = x.Free }), ap = r.Ap.Where(x => x.S == s && x.T >= f && x.T < z).OrderBy(x => x.T) }; });
        });
        bool Span(string? f, string? t, out string from, out string to) { from = to = ""; if (!DateOnly.TryParse(f, out var a) || !DateOnly.TryParse(t, out var b) || b < a || b.DayNumber - a.DayNumber > 366) return false; from = a.ToString("yyyy-MM-dd"); to = b.ToString("yyyy-MM-dd"); return true; }
        app.MapGet("/api/q/b/{id}/report", (HttpContext c, string id, string? from, string? to, string? csv) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return deny(a); if (Room(id, a) is not { } r) return Results.NotFound(); if (!Span(from, to, out var f, out var t)) return Bad("Choose up to one year.");
            if (csv == null) return Ok(r.Report(f, t));
            store.Log(a, "Queue", $"Exported {r.B.N[0]}, {f} to {t}"); return Results.File(System.Text.Encoding.UTF8.GetBytes(r.CsvOf(f, t)), "text/csv; charset=utf-8", $"queue-{r.B.Code}-{f}-{t}.csv");
        });
        // ---------- screens: pairing and setup ----------
        app.MapPost("/api/q/devices", (HttpContext c, JsonElement j) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return deny(a); if (Room(S(j, "branch") ?? "", a) is not { } r) return Bad("Choose a branch.");
            if (Braked("pc" + a.Id, 40)) return Bad("Too many tries. Wait a few minutes.", 429);
            var code = new string((S(j, "code") ?? "").Where(char.IsAsciiDigit).ToArray()); if (Pending.Values.FirstOrDefault(p => p.Code == code && DateTime.UtcNow - p.At < TimeSpan.FromMinutes(20)) is not { } pe) return Bad("That code is not shown on any screen. Codes change after 20 minutes.");
            var d = new QDevice { Id = Store.NewId("qd"), KeyHash = Queue.Hash(pe.Key), Branch = r.B.Id }; if (ReadDev(j, d, r) is { } e) return Bad(e);
            Pending.TryRemove(pe.Key, out _); q.PutDevice(d); store.Log(a, "Queue", $"Paired {d.Name} ({d.Kind}) at {r.B.N[0]}"); return Ok(Dev(d));
        });
        string? ReadDev(JsonElement j, QDevice d, QRoom r)
        {
            if (S(j, "kind") is { } k) { if (k is not ("kiosk" or "tv" or "counter" or "rate")) return "Choose what this screen is."; d.Kind = k; }
            if (S(j, "name") is { } n) d.Name = C(n, 60); if (d.Name.Length == 0) return "Name the screen.";
            if (S(j, "lang") is { } l) d.Lang = Lang(l); if (S(j, "layout") is { } y) d.Layout = y is "rooms" or "big" ? y : "board"; if (S(j, "media") is { } m) d.Media = m is "signage" ? m : "cards"; if (Bo(j, "voice") is { } v) d.Voice = v;
            if (I(j, "counter") is { } ci) { if (r.B.Cn.All(x => x.Id != ci)) return "Choose a counter."; d.Counter = ci; } if (d.Kind is "counter" or "rate" && d.Counter == null) return "Choose a counter.";
            if (S(j, "print") is { } p) d.Print = p is "none" or "network" ? p : "browser"; if (S(j, "printer") is { } pr) d.Printer = C(pr, 100); if (I(j, "printW") is { } pw) d.PrintW = pw == 384 ? 384 : 576;
            if (d.Print == "network" && Queue.PrinterAddr(d.Printer) == null) return "Type the printer's address, for example 192.168.1.50.";
            return null;
        }
        app.MapPut("/api/q/devices/{id}", (HttpContext c, string id, JsonElement j) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return deny(a); if (!q.Devices.TryGetValue(id, out var o) || Room(o.Branch, a) == null) return Results.NotFound();
            var d = JsonSerializer.Deserialize<QDevice>(JsonSerializer.Serialize(o, Json.Opts), Json.Opts)!; if (S(j, "branch") is { } nb) { if (Room(nb, a) == null) return Bad("Choose a branch."); if (nb != d.Branch) d.Counter = null; d.Branch = nb; }
            if (ReadDev(j, d, q.Rooms[d.Branch]) is { } e) return Bad(e); q.PutDevice(d); return Ok(Dev(d));
        });
        app.MapDelete("/api/q/devices/{id}", (HttpContext c, string id) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return deny(a); if (!q.Devices.TryGetValue(id, out var o) || Room(o.Branch, a) == null) return Results.NotFound(); q.DropDevice(id); store.Log(a, "Queue", $"Removed the screen {o.Name}"); return Ok();
        });
        app.MapPut("/api/q/global", async (HttpContext c, JsonElement j) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return deny(a); var g = q.G;
            bool Url(string u) => u.Length == 0 || Uri.TryCreate(u.Replace("{to}", "1").Replace("{text}", "x"), UriKind.Absolute, out var x) && x.Scheme is "http" or "https" && !(ServerRole.Cloud && (x.Scheme != "https" || x.IsLoopback || System.Net.IPAddress.TryParse(x.Host, out _)));
            var pu = C(S(j, "publicUrl") ?? g.PublicUrl, 200); var su = C(S(j, "smsUrl") ?? g.SmsUrl, 1000); if (!Url(pu) || !Url(su)) return Bad("Type an address that starts with https:// or http://.");
            var sb = C(S(j, "smsBody") ?? g.SmsBody, 2000); var on = Bo(j, "smsOn") ?? g.SmsOn; if (on && su.Length == 0) return Bad("Type the gateway's address first."); if (on && !(su + sb).Contains("{to}")) return Bad("Put {to} and {text} where the number and the message go.");
            // A new gateway address never gets the old secret.
            if (!string.Equals(su, g.SmsUrl) && S(j, "smsHeader") == null) g.SmsHeader = null; if (S(j, "smsHeader") is { } h) g.SmsHeader = h.Trim().Length == 0 ? null : Secrets.Protect(C(h, 1000));
            if (Bo(j, "chatOn") is { } co) { if (co && !on) return Bad("Joining by chat needs the gateway for the answers. Set it up first."); g.ChatOn = co; if (co && g.ChatKey.Length == 0 || Bo(j, "newChatKey") == true) g.ChatKey = Queue.Rand(32); }
            if (!on) g.ChatOn = false;
            g.PublicUrl = pu; g.SmsUrl = su; g.SmsBody = sb; g.SmsOn = on; q.PutGlobal(); store.Log(a, "Queue", "Changed the messages and address settings");
            if (Phone(S(j, "test")) is { Length: > 0 } to) return Ok(new { ok = true, test = await q.SendNow(to, "Hipersign Queue Pro: test message") });
            return Ok();
        });
        if (Queue.Testing) app.MapPost("/api/q/test/clock", (JsonElement j) => { Queue.Shift += D(j, "add") ?? 0; foreach (var r in q.Rooms.Values) lock (r.Lock) r.Tick(QRoom.Now); return Ok(new { Queue.Shift }); });

        // ---------- what a screen or phone may see: numbers and waiting times, never names ----------
        object Face(QRoom r, bool counters)
        {
            var now = QRoom.Now; var f = r.Forecast(now); var b = r.B; var locked = lic.Locked("queue");
            return new
            {
                r.Rev, now, off = r.Zone.GetUtcOffset(DateTime.UtcNow).TotalMinutes, b.Code, b.N, b.Pt, color = b.Set.Color, logo = b.Set.Logo.Length > 0 ? $"/api/q/p/{b.Code}/logo?v={b.Set.Logo.Length}{b.Set.Logo.GetHashCode() & 0xffff}" : null, near = b.Set.Near, open = r.OpenNow(now) && !locked, locked, alert = b.Alert, voice = b.Set.Voice, cards = b.Set.Cards, ticker = b.Set.Ticker, vip = b.Set.Vip, phoneJoin = b.Set.PhoneJoin && !locked, onlineBook = b.Set.OnlineBook && !locked, sla = b.Rules.Sla,
                svc = b.Svc.Where(s => s.On).Select(s => new { s.Id, s.P, s.N, s.Kw, s.Book, s.Video, s.Callback, s.Ask, wait = r.Tk.Count(t => t.St == "wait" && t.S == s.Id), eta = f.New.GetValueOrDefault(s.Id) }), all = b.Svc.Select(s => new { s.Id, s.N }),
                jr = b.Jr.Where(x => b.Svc.Any(s => s.Id == x.St[0] && s.On)).Select(x => new { x.Id, x.N, x.St }), calls = b.Calls.Take(8), ev = b.Ev, @public = q.Public,
                cn = b.Cn.OrderBy(x => x.No).Select(x => { var t = counters && x.Cur is { } id ? r.Tk.FirstOrDefault(z => z.Id == id) : null; return new { x.Id, x.No, x.Label, x.Open, x.Pause, t = t?.No, st = t?.St, s = t?.S, sk = counters ? x.Sk : null }; }),
            };
        }
        object Pub(QRoom r, QTicket t)
        {
            var now = QRoom.Now; var f = t.St == "wait" ? r.Forecast(now) : default;
            return new { t.Id, t.Key, t.No, t.S, t.St, t.C, t.Cls, t.T0, t.Mode, t.Lang, t.Jr, t.Step, t.Rate, t.Grp, meet = t.Mode == "video" && t.St is ("called" or "serving") && r.B.Cn.FirstOrDefault(x => x.Id == t.C)?.Meet is { Length: > 0 } mt ? mt : null, jst = t.Jr is { } ji ? r.B.Jr.FirstOrDefault(x => x.Id == ji)?.St : null, eta = t.St == "wait" ? f.Eta.GetValueOrDefault(t.Id) : null, ahead = t.St == "wait" ? f.Ahead.GetValueOrDefault(t.Id) : 0, msg = t.Msg.TakeLast(8), link = q.LinkOf(r, t) };
        }
        void CanJoin(QRoom r, bool phone) { if (lic.Locked("queue")) throw new QStop("Tickets are not available right now. Please ask our staff."); if (!r.OpenNow(QRoom.Now)) throw new QStop("We are closed now."); if (phone && !r.B.Set.PhoneJoin) throw new QStop("Please take a ticket at the entrance."); }
        QTicket JoinFrom(QRoom r, JsonElement j, string ch)
        {
            var sv = I(j, "jr") is { } ji && r.B.Jr.FirstOrDefault(x => x.Id == ji) is { } jj ? r.Svc(jj.St[0]) : r.Svc(I(j, "s") ?? 0); var ans = Answers(sv, j, ch == "phone");
            if (ch == "phone" && r.B.Set.Near > 0) { if (D(j, "lat") is not { } la || D(j, "lon") is not { } lo) throw new QStop("Please allow your location: this queue can only be joined near the branch."); if (r.Distance(la, lo) > r.B.Set.Near) throw new QStop("You are too far away. Please join when you are near the branch."); }
            var cls = S(j, "cls") ?? "std"; if (cls is "urgent" || cls == "vip" && !r.B.Set.Vip) cls = "std";
            return r.Join(I(j, "s") ?? 0, ch, cls, I(j, "jr"), ch == "phone" ? C(S(j, "name"), 60) : "", Phone(S(j, "phone")), I(j, "grp") ?? 1, S(j, "mode") ?? "here", Lang(S(j, "lang")), ans: ans);
        }
        QTicket Arrive(QRoom r, string? code, string by) { var now = QRoom.Now; var ap = r.Ap.FirstOrDefault(x => (x.Code == (code ?? "").Trim() || x.Key.Length > 0 && x.Key == (code ?? "").Trim()) && r.DayOf(x.T) == r.B.Day && x.St is not "cancel") ?? throw new QStop("That code was not found for today."); if (ap.St == "missed") ap.St = "booked"; return r.CheckIn(ap, by); }

        // ---------- kiosk, TV, counter display ----------
        app.MapPost("/api/q/screen/pair", (HttpContext c) =>
        {
            if (Braked("pair" + Ip(c), 30)) return Bad("Too many tries. Wait a few minutes.", 429);
            foreach (var k in Pending.Values.Where(p => DateTime.UtcNow - p.At > TimeSpan.FromMinutes(20)).ToList()) Pending.TryRemove(k.Key, out _); if (Pending.Count > 500) return Bad("Too many screens are waiting.", 429);
            string code; do code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); while (Pending.Values.Any(p => p.Code == code)); var pe = new Pend(code, Queue.Rand(32), DateTime.UtcNow, Ip(c)); Pending[pe.Key] = pe; return Ok(new { pe.Code, pe.Key });
        });
        (QDevice d, QRoom r)? Screen(HttpContext c) => q.DeviceOf(c.Request.Headers["X-Queue-Key"].FirstOrDefault()) is { } d && q.Rooms.TryGetValue(d.Branch, out var r) ? (d, r) : null;
        app.MapGet("/api/q/screen", (HttpContext c, long? rev) =>
        {
            var key = c.Request.Headers["X-Queue-Key"].FirstOrDefault() ?? ""; if (Pending.TryGetValue(key, out var pe)) return DateTime.UtcNow - pe.At < TimeSpan.FromMinutes(20) ? Ok(new { pending = true }) : Bad("The code has expired.", 410);
            if (Screen(c) is not { } x) return Bad("This screen is not paired any more.", 410); x.d.Seen = DateTime.UtcNow;
            lock (x.r.Lock) return Ok(new { device = Dev(x.d), b = Face(x.r, true), rate = x.d.Kind == "rate" ? Last(x.r, x.d.Counter)?.No : null });
        });
        app.MapPost("/api/q/screen/join", (HttpContext c, JsonElement j) => Screen(c) is not { } x || x.d.Kind != "kiosk" ? Bad("This screen is not paired any more.", 410) : Braked("k" + x.d.Id, 60, 1) ? Bad("Too many tickets at once. Wait a minute.", 429) : Try(x.r, () => { CanJoin(x.r, false); return Pub(x.r, JoinFrom(x.r, j, "kiosk")); }));
        app.MapPost("/api/q/screen/arrive", (HttpContext c, JsonElement j) => Screen(c) is not { } x || x.d.Kind != "kiosk" ? Bad("This screen is not paired any more.", 410) : Braked("a" + x.d.Id, 30, 1) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(x.r, () => { if (lic.Locked("queue")) throw new QStop("Tickets are not available right now. Please ask our staff."); return Pub(x.r, Arrive(x.r, S(j, "code"), "kiosk")); }));
        // A rating tablet: the last visitor of its counter, for five minutes after the visit.
        QTicket? Last(QRoom r, int? c) => r.Tk.Where(t => t.Hist.Count > 0 && t.Hist[^1].C == c && t.St == "done" && t.Rate == 0 && QRoom.Now - t.Te < 5).OrderByDescending(t => t.Te).FirstOrDefault();
        app.MapPost("/api/q/screen/rate", (HttpContext c, JsonElement j) => Screen(c) is not { } x || x.d.Kind != "rate" ? Bad("This screen is not paired any more.", 410) : Try(x.r, () => { var t = Last(x.r, x.d.Counter) ?? throw new QStop("That ticket has ended."); if (I(j, "n") is not (>= 1 and <= 5)) throw new QStop("Unknown action."); x.r.Rate(t, I(j, "n")!.Value, C(S(j, "x"), 500)); return null; }));
        app.MapPost("/api/q/screen/print", async (HttpContext c, JsonElement j) =>
        {
            if (Screen(c) is not { } x || x.d.Kind != "kiosk" || x.d.Print != "network") return Bad("This kiosk has no network printer.", 410); if (Braked("p" + x.d.Id, 60, 1)) return Bad("Too many tickets at once. Wait a minute.", 429);
            byte[] bits; int w = x.d.PrintW / 8; try { bits = Convert.FromBase64String(S(j, "bits") ?? ""); } catch { return Bad("The ticket picture could not be read."); }
            if (bits.Length == 0 || bits.Length % w != 0 || bits.Length > w * 2400) return Bad("The ticket picture has the wrong size.");
            return await Queue.Print(x.d.Printer, w, bits) is { } e ? Bad(e, 502) : Ok();
        });

        // ---------- a visitor's own phone ----------
        app.MapGet("/api/q/p/{code}/logo", (HttpContext c, string code) => { if (q.ByCode(code) is not { } r || r.B.Set.Logo.Length == 0 || LogoOf(r.B.Set.Logo) is not { } l) return Results.NotFound(); c.Response.Headers.CacheControl = "public, max-age=86400"; return Results.File(l.b, l.type); });
        QAppt MyAp(QRoom r, string key) => r.Ap.FirstOrDefault(a => a.Key.Length > 0 && a.Key == key) ?? throw new QStop("That appointment was not found.");
        object PubAp(QRoom r, QAppt a) => new { a.S, a.T, a.Code, a.St, a.Name, a.Mode, today = r.DayOf(a.T) == r.B.Day, ticket = a.St == "here" ? r.Tk.LastOrDefault(t => t.Ap > 0 && Math.Abs(t.Ap - a.T) < .5 && t.S == a.S && t.Phone == a.Phone && t.Name == a.Name)?.Key : null };
        app.MapGet("/api/q/p/{code}/a/{key}", (HttpContext c, string code, string key) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("g" + Ip(c), 6000) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(r, () => new { a = PubAp(r, MyAp(r, key)), b = Face(r, false) }));
        app.MapPost("/api/q/p/{code}/a/{key}", (HttpContext c, string code, string key, JsonElement j) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("m" + key, 30) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(r, () =>
        {
            var a = MyAp(r, key); if (S(j, "a") == "cancel") r.Unbook(a, false); else if (S(j, "a") == "move") r.Move(a, D(j, "t") ?? 0); else throw new QStop("Unknown action."); return PubAp(r, a);
        }));
        app.MapGet("/api/q/p/{code}/a/{key}/slots", (HttpContext c, string code, string key, string d) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : !DateOnly.TryParse(d, out var day) ? Bad("Choose a day.") : Try(r, () => r.Slots(MyAp(r, key).S, day, QRoom.Now).Where(x => x.Free > 0).Select(x => x.T).ToList()));
        // ---------- chat through a gateway (WhatsApp, SMS): the secret in the address is the key ----------
        var chat = new QueueChat(q, lic); q.AfterVisit = t => { if (q.G.ChatOn && chat.AfterVisit(t) is { } x) q.Send(t.Phone, x); };
        bool ChatOk(string k) => q.G.ChatOn && q.G.ChatKey.Length > 0 && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(k), System.Text.Encoding.UTF8.GetBytes(q.G.ChatKey));
        app.MapGet("/api/q/chat/{key}", (HttpContext c, string key) => !ChatOk(key) ? Results.NotFound() : c.Request.Query["hub.verify_token"].ToString() is var v && v.Length > 0 && v != key ? Results.StatusCode(403) : Results.Text(c.Request.Query["hub.challenge"].ToString(), "text/plain"));
        app.MapPost("/api/q/chat/{key}", async (HttpContext c, string key) =>
        {
            if (!ChatOk(key)) return Results.NotFound(); if (c.Request.ContentLength > 200_000) return Bad("Too long.", 413);
            using var rd = new StreamReader(c.Request.Body); var body = await rd.ReadToEndAsync(); List<(string, string)> l; try { l = QueueChat.Read(body, c.Request.ContentType ?? ""); } catch (JsonException) { return Bad("The message could not be read."); }
            foreach (var (from, text) in l.Take(20)) if (!Braked("chat" + from, 60) && chat.Answer(from, text) is { } a) q.Send(from, a);
            return c.Request.ContentType?.Contains("form") == true ? Results.Text("<Response/>", "text/xml") : Ok();   // Twilio expects XML
        });
        app.MapGet("/api/q/p/{code}", (HttpContext c, string code) =>
        {
            if (Braked("g" + Ip(c), 6000)) return Bad("Too many tries. Wait a few minutes.", 429); if (q.ByCode(code) is not { } r) return Bad("This address is not in use.", 404); object f, qt;
            lock (r.Lock) f = Face(r, false); double E(QRoom o) { var n = o.Forecast(QRoom.Now).New.Where(z => z.Value != null).Select(z => z.Value!.Value).ToList(); return n.Count == 0 ? 1e9 : n.Average(); }
            qt = (r.B.Set.Quiet ? q.Rooms.Values.Where(o => o != r && o.B.Venue == r.B.Venue && o.B.Set.PhoneJoin).Select(o => { lock (o.Lock) return (o, w: o.OpenNow(QRoom.Now) ? E(o) : 1e9); }).Where(z => z.w < 1e8).OrderBy(z => z.w).Take(1).Select(z => (object)new { z.o.B.Code, z.o.B.N, z.w }).FirstOrDefault() : null)!;
            return Ok(new { b = f, quiet = qt });
        });
        app.MapPost("/api/q/p/{code}/join", (HttpContext c, string code, JsonElement j) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("j" + Ip(c), 60) || Braked("jb" + r.B.Id, 120, 1) ? Bad("Too many tickets at once. Wait a minute.", 429) : Try(r, () => { CanJoin(r, true); return Pub(r, JoinFrom(r, j, "phone")); }));
        QTicket Mine(QRoom r, string key) => r.Tk.FirstOrDefault(t => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(t.Key), System.Text.Encoding.UTF8.GetBytes(key))) ?? throw new QStop("That ticket has ended.");
        app.MapGet("/api/q/p/{code}/t/{key}", (HttpContext c, string code, string key) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("g" + Ip(c), 6000) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(r, () => new { t = Pub(r, Mine(r, key)), b = Face(r, false) }));
        app.MapPost("/api/q/p/{code}/t/{key}", (HttpContext c, string code, string key, JsonElement j) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("m" + key, 60) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(r, () =>
        {
            var t = Mine(r, key); switch (S(j, "a")) { case "late": r.Late(t); break; case "leave": r.Leave(t, "phone"); break; case "rate": r.Rate(t, I(j, "n") ?? 0, C(S(j, "x"), 500)); break; case "say": if (C(S(j, "x"), 200) is { Length: > 0 } x) r.Say(t, x); break; default: throw new QStop("Unknown action."); } return Pub(r, t);
        }));
        app.MapGet("/api/q/p/{code}/slots", (HttpContext c, string code, int s, string d) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : !DateOnly.TryParse(d, out var day) ? Bad("Choose a day.") : Try(r, () => { if (!r.B.Set.OnlineBook || !r.Svc(s).Book) throw new QStop("Booking is not open here."); return r.Slots(s, day, QRoom.Now).Where(x => x.Free > 0).Select(x => x.T).ToList(); }));
        app.MapPost("/api/q/p/{code}/book", (HttpContext c, string code, JsonElement j) => q.ByCode(code) is not { } r ? Bad("This address is not in use.", 404) : Braked("b" + Ip(c), 12) ? Bad("Too many tries. Wait a few minutes.", 429) : Try(r, () =>
        {
            if (lic.Locked("queue") || !r.B.Set.OnlineBook || !r.Svc(I(j, "s") ?? 0).Book) throw new QStop("Booking is not open here."); if (Phone(S(j, "phone")).Length == 0) throw new QStop("Type your phone number.");
            var a = r.Book(I(j, "s") ?? 0, D(j, "t") ?? 0, C(S(j, "name"), 60), Phone(S(j, "phone")), S(j, "mode") ?? "here", Lang(S(j, "lang")), "phone"); return new { a.Code, a.T };
        }));
    }
}
