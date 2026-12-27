using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

namespace WallPro;

// 25 Dec 2026: Hipersign Queue Pro (product id "queue"): tickets, counters, appointments and waiting-room screens.
// Its data is in its own file (queue.db), so a busy hall never slows the wall's database, and a backup is one more file.
// Times of a day are minutes since local midnight of the branch, the same numbers the pages use (console/queue/core.js).
// The order of the queue and the wait estimate exist twice, here and in core.js; tools/queue-test.py checks they agree.

public class QField { public string[] N { get; set; } = { "", "", "" }; public string Type { get; set; } = "text"; public bool Req { get; set; } public List<string> Opts { get; set; } = new(); }
/// <summary>A service. Its place in the list is its number in every ticket, so services are archived (Del), never removed.</summary>
public class QSvc
{
    public string P { get; set; } = "A"; public string[] N { get; set; } = { "", "", "" };
    public double Avg { get; set; } = 6; public double Sh { get; set; } = 10; public string Kw { get; set; } = "";
    public bool On { get; set; } = true; public bool Del { get; set; }
    public string Fee { get; set; } = ""; public string Pay { get; set; } = ""; public List<QField> Fields { get; set; } = new();
}
public class QCounter
{
    public List<int> Sk { get; set; } = new(); public bool Open { get; set; } public bool Pause { get; set; } public bool Auto { get; set; }
    public string Who { get; set; } = ""; public string Uid { get; set; } = ""; public int? Cur { get; set; } public bool Del { get; set; }
    public string Label { get; set; } = ""; public string Video { get; set; } = ""; public string Way { get; set; } = "";
}
public class QJourney { public string[] N { get; set; } = { "", "", "" }; public List<int> St { get; set; } = new(); public bool Del { get; set; } }
public class QRules
{
    public double Senior { get; set; } = 12; public double Access { get; set; } = 15; public double Vip { get; set; } = 10; public double Urgent { get; set; } = 500;
    public double Booked { get; set; } = 20; public double Journey { get; set; } = 8; public double Sla { get; set; } = 15; public double Esc { get; set; } = 2; public int Fair { get; set; } = 3; public double Late { get; set; } = 6;
    public double Of(string c) => c switch { "senior" => Senior, "access" => Access, "vip" => Vip, "urgent" => Urgent, _ => 0 };
}
public class QHours { public bool On { get; set; } = true; public int O { get; set; } = 480; public int C { get; set; } = 1080; }
public class QMedia { public string Kind { get; set; } = "text"; public string Id { get; set; } = ""; public string Url { get; set; } = ""; public string[] N { get; set; } = { "", "", "" }; public string[] T { get; set; } = { "", "", "" }; public string Color { get; set; } = "#5b2fc9"; public int Secs { get; set; } = 9; }
public class QSet
{
    public List<string> Voice { get; set; } = new() { "en" }; public bool Names { get; set; } = true; public bool Smart { get; set; } = true; public bool Quiet { get; set; } = true;
    public int Cap { get; set; } = 120; public int KeepDays { get; set; } = 30; public bool Remote { get; set; } = true; public int LastJoin { get; set; } = 0;
    public Dictionary<string, string[]> Tpl { get; set; } = new(); public string[] Ticker { get; set; } = { "", "", "" };
    public bool Online { get; set; } = true; public int Slot { get; set; } = 30; public int SlotCap { get; set; } = 1; public int Ahead { get; set; } = 30; public int Remind { get; set; } = 2;
    public double? Lat { get; set; } public double? Lon { get; set; } public int Radius { get; set; } = 0;
    public string Base { get; set; } = ""; public string MailTo { get; set; } = ""; public string MailEvery { get; set; } = ""; public bool Sign { get; set; }
}
public class QCall { public int Ev { get; set; } public string No { get; set; } = ""; public int C { get; set; } public double T { get; set; } public string Lang { get; set; } = "en"; public int Id { get; set; } }
public class QDay { public string Day { get; set; } = ""; public int Wd { get; set; } public int[] A { get; set; } = new int[48]; public double[] W { get; set; } = new double[48]; }
/// <summary>One branch: its set-up and what is happening in it now. Tickets and appointments are kept beside it.</summary>
public class QBranch
{
    public string Id { get; set; } = ""; public string Code { get; set; } = ""; public string Kind { get; set; } = ""; public string[] N { get; set; } = { "", "", "" }; public string[] Pt { get; set; } = { "Counter", "الشباك", "窗口" };
    public List<QSvc> Svc { get; set; } = new(); public List<QCounter> Cn { get; set; } = new(); public List<QJourney> Jr { get; set; } = new();
    public QRules Rules { get; set; } = new(); public QSet Set { get; set; } = new(); public List<QHours> Hours { get; set; } = Enumerable.Range(0, 7).Select(_ => new QHours()).ToList();
    public List<QMedia> Media { get; set; } = new(); public int? Offset { get; set; }   // minutes from UTC; null = the server's own time
    public string? Alert { get; set; } public string Ics { get; set; } = ""; public string MailDay { get; set; } = "";
    // today
    public string Day { get; set; } = ""; public Dictionary<string, int> Seq { get; set; } = new(); public int NextId { get; set; } = 1; public int Prio { get; set; } public int Ev { get; set; } public int Occ { get; set; }
    public List<QCall> Calls { get; set; } = new();
    // a practice branch: simulated visitors and staff, its own fast clock, nothing kept, not counted for the licence
    public bool Demo { get; set; } public double Speed { get; set; } = 15;
}
public class QHist { public int S { get; set; } public int C { get; set; } public double Tq { get; set; } public double Tc { get; set; } public double Ts { get; set; } public double Te { get; set; } public string W { get; set; } = ""; }
public class QMsg { public string F { get; set; } = "us"; public string X { get; set; } = ""; public double T { get; set; } public string? K { get; set; } }
public class QTicket
{
    public int Id { get; set; } public string No { get; set; } = ""; public int S { get; set; } public string Cls { get; set; } = "std"; public string Ch { get; set; } = "kiosk";
    public double T0 { get; set; } public double Tq { get; set; } public string St { get; set; } = "wait"; public int? C { get; set; } public int? Only { get; set; } public int? Jr { get; set; } public int Step { get; set; }
    public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public string Email { get; set; } = ""; public int Grp { get; set; } = 1; public string Mode { get; set; } = "here"; public string Lang { get; set; } = "en";
    public double Ap { get; set; } public double Back { get; set; } public int Top { get; set; } public int Rec { get; set; } public string Note { get; set; } = ""; public Dictionary<string, string>? Form { get; set; } public bool Paid { get; set; }
    public List<QMsg> Msg { get; set; } = new(); public List<QHist> Hist { get; set; } = new(); public bool Sim { get; set; }
    public double? Eta0 { get; set; } public double? W1 { get; set; } public double Tc { get; set; } public double Ts { get; set; } public double Te { get; set; } public double Dur { get; set; } public int Rate { get; set; } public string Cmt { get; set; } = "";
    public string Tok { get; set; } = ""; public string Wa { get; set; } = ""; public long Rv { get; set; }
}
public class QAppt
{
    public int Id { get; set; } public string Day { get; set; } = ""; public double T { get; set; } public int S { get; set; } public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public string Email { get; set; } = "";
    public string St { get; set; } = "booked"; public string Mode { get; set; } = "here"; public string Code { get; set; } = ""; public string Tok { get; set; } = ""; public string Lang { get; set; } = "en"; public int? Tk { get; set; } public bool Told { get; set; } public bool Own { get; set; } = true;
}
public class QDevice { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Type { get; set; } = "tv"; public string Branch { get; set; } = ""; public string KeyHash { get; set; } = ""; public int? Counter { get; set; } public string Lay { get; set; } = "board"; public string Lang { get; set; } = "en"; public bool Voice { get; set; } = true; public string Print { get; set; } = "browser"; public string Host { get; set; } = ""; public int Port { get; set; } = 9100; public string Last { get; set; } = ""; public string Ip { get; set; } = ""; public string Made { get; set; } = ""; }
public class QSend
{
    public bool SmsOn { get; set; } public string SmsUrl { get; set; } = ""; public string SmsMethod { get; set; } = "POST"; public string SmsType { get; set; } = "json"; public string SmsBody { get; set; } = "{\"to\":\"{to}\",\"text\":\"{text}\"}"; public string SmsHeaders { get; set; } = "";
    public string SmsIn { get; set; } = "";   // 27 Dec 2026: secret part of the address for incoming SMS
    public bool WaOn { get; set; } public string WaPhone { get; set; } = ""; public string? WaToken { get; set; } public string WaVerify { get; set; } = ""; public string? WaSecret { get; set; } public string WaBranch { get; set; } = ""; public string WaTplJoin { get; set; } = ""; public string WaTplSoon { get; set; } = ""; public string WaTplCall { get; set; } = "";
    public bool MailOn { get; set; } public Dictionary<string, List<string>> Staff { get; set; } = new();
}

public class QueueError : Exception { public QueueError(string m) : base(m) { } }

/// <summary>One branch while the server runs. Every change happens inside <see cref="Do"/>, which saves it and wakes the pages.</summary>
public class QueueRun
{
    public readonly QBranch B; public readonly List<QTicket> Tk = new(); public readonly List<QAppt> Ap = new(); public List<QDay> Days = new();
    public long Rev, CfgRev, ApRev; readonly object _gate = new(); readonly QueueDb _db; TaskCompletionSource _pulse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly HashSet<QTicket> _dirty = new(); readonly HashSet<QAppt> _dirtyAp = new();
    /// <summary>What happened, for messages, webhooks and Sign Pro (event, ticket). Raised after the change is saved.</summary>
    public event Action<QueueRun, string, QTicket>? Happened; readonly List<(string, QTicket)> _events = new();
    uint _seed; public double DemoNow = 480; double _rate; int _demoDay;

    public QueueRun(QBranch b, QueueDb db)
    {
        B = b; _db = db; Rev = CfgRev = ApRev = DateTimeOffset.UtcNow.ToUnixTimeSeconds() * 1000;
        if (b.Demo) { DemoBoot(); return; }
        if (b.Day == "") b.Day = Today();
        Tk.AddRange(db.Tickets(b.Id, b.Day)); foreach (var t in Tk) t.Rv = Rev;
        Ap.AddRange(db.Appts(b.Id, b.Day, b.Day)); Days = db.Days(b.Id, 60);
    }

    // ---------- time ----------
    public DateTime Local() => B.Offset is int o ? DateTime.UtcNow.AddMinutes(o) : DateTime.Now;
    public string Today() => Local().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public double Now => B.Demo ? DemoNow : Local().TimeOfDay.TotalMinutes;
    public QHours Hour(DateTime d) => B.Hours[(int)d.DayOfWeek];
    public bool JoinOpen { get { if (B.Demo) return true; var h = Hour(Local()); return h.On && Now >= h.O - 60 && Now < h.C - B.Set.LastJoin; } }

    // ---------- change, save, wake ----------
    public T Do<T>(Func<T> f)
    {
        List<(string, QTicket)> ev; T r;
        lock (_gate)
        {
            var before = Rev; Rev++;
            try { r = f(); }
            finally
            {
                foreach (var t in _dirty) t.Rv = Rev;
                if (!B.Demo) { _db.Save(B, _dirty, _dirtyAp); }
                if (_dirtyAp.Count > 0) ApRev = Rev;
                _dirty.Clear(); _dirtyAp.Clear(); ev = _events.ToList(); _events.Clear();
                var p = _pulse; _pulse = new(TaskCreationOptions.RunContinuationsAsynchronously); p.TrySetResult();
            }
        }
        foreach (var (k, t) in ev) try { Happened?.Invoke(this, k, t); } catch { }
        return r;
    }
    public void Do(Action f) => Do(() => { f(); return 0; });
    public T Read<T>(Func<T> f) { lock (_gate) return f(); }
    public void Cfg() => CfgRev = Rev;
    public async Task Wait(long since, int seconds, CancellationToken ct)
    {
        Task t; lock (_gate) { if (Rev > since) return; t = _pulse.Task; }
        try { await Task.WhenAny(t, Task.Delay(TimeSpan.FromSeconds(seconds), ct)); } catch (OperationCanceledException) { }
    }
    QTicket D(QTicket t) { _dirty.Add(t); return t; }
    public void DirtyAp(QAppt a) => _dirtyAp.Add(a);
    public void DirtyT(QTicket t) => _dirty.Add(t);
    void Ev(string k, QTicket t) { if (!B.Demo || !t.Sim) _events.Add((k, t)); }
    public QTicket T(int? id) => Tk.FirstOrDefault(t => t.Id == id) ?? throw new QueueError("That ticket is no longer in today's queue.");
    public QCounter C(int i) => i >= 0 && i < B.Cn.Count && !B.Cn[i].Del ? B.Cn[i] : throw new QueueError("There is no such counter.");
    public QSvc S(int i) => i >= 0 && i < B.Svc.Count && !B.Svc[i].Del ? B.Svc[i] : throw new QueueError("There is no such service.");
    public string Point(int c, string lang = "en") => C(c).Label is { Length: > 0 } l ? l : L(B.Pt, lang) + " " + (B.Cn.Take(c + 1).Count(x => !x.Del));
    public static string L(string[] n, string lang) { var i = lang == "ar" ? 1 : lang == "zh" ? 2 : 0; return n.Length > i && n[i].Length > 0 ? n[i] : n.FirstOrDefault(x => x.Length > 0) ?? ""; }
    static string Tok(int bytes = 12) => Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes)).ToLowerInvariant();

    // ---------- order: every point has a reason (the pages show it; same rules in core.js) ----------
    public double Score(QTicket t)
    {
        var r = B.Rules; var w = Math.Max(0, Now - t.Tq); if (!B.Set.Smart) return Now - t.Tq + (t.Top > 0 ? 300 : 0);
        var s = w + r.Of(t.Cls);
        if (t.Ap > 0 && Now >= t.Ap - 5) s += r.Booked;
        if (t.Hist.Count > 0) s += r.Journey;
        if (w > r.Sla) s += (w - r.Sla) * r.Esc;
        return s - t.Back + (t.Top > 0 ? 300 : 0);
    }
    static bool Can(QCounter c, QTicket t, int i) => t.Only is int o ? o == i : c.Sk.Contains(t.S);
    public List<QTicket> Order(int? i = null)
    {
        var q = Tk.Where(t => t.St == "wait" && (i is not int k || Can(B.Cn[k], t, k))).Select(t => (s: Score(t), t)).OrderByDescending(x => x.s).Select(x => x.t).ToList();
        if (i != null && B.Set.Smart && B.Rules.Fair > 0 && B.Prio >= B.Rules.Fair && q.Count > 1)
        {
            var old = q.Where(t => t.Cls != "urgent").OrderBy(t => t.Tq).FirstOrDefault();
            if (old != null && q[0].Cls != "urgent") { q.Remove(old); q.Insert(0, old); }
        }
        return q;
    }
    /// <summary>Wait in minutes: plays the queue forward over the open counters. Null when no open counter serves it.</summary>
    public double? Eta(QTicket me, List<QTicket>? q = null)
    {
        q ??= Order();
        var f = B.Cn.Select(c =>
        {
            if (!c.Open || c.Del) return 1e9; var x = Now + (c.Pause ? 5 : 0);
            if (c.Cur is int id && Tk.FirstOrDefault(t => t.Id == id) is { } k) { var a = B.Svc[k.S].Avg; x = Now + (k.St == "serving" ? Math.Max(a * .25, a - (Now - k.Ts)) : a); }
            return x;
        }).ToArray();
        foreach (var t in q)
        {
            var b = -1; for (var i = 0; i < f.Length; i++) if (B.Cn[i].Open && !B.Cn[i].Del && Can(B.Cn[i], t, i) && (b < 0 || f[i] < f[b])) b = i;
            if (ReferenceEquals(t, me)) return b < 0 ? null : Math.Max(0, f[b] - Now);
            if (b >= 0) f[b] += B.Svc[t.S].Avg + .5;
        }
        return null;
    }
    public double? EtaFor(int s) { var g = new QTicket { Id = -1, S = s, Tq = Now }; var q = Order(); q.Add(g); return Eta(g, q); }
    public int Ahead(QTicket t) => Math.Max(0, Order().Where(x => x.S == t.S).ToList().IndexOf(t));

    // ---------- joining ----------
    public QTicket Join(QTicket t)
    {
        var s = S(t.S); if (!s.On) throw new QueueError("This service is closed now.");
        if (t.Jr is int j && (j < 0 || j >= B.Jr.Count || B.Jr[j].Del || B.Jr[j].St.Count == 0 || B.Jr[j].St[0] != t.S)) t.Jr = null;
        B.Seq[s.P] = B.Seq.GetValueOrDefault(s.P) + 1; t.Id = B.NextId++; t.No = s.P + B.Seq[s.P].ToString("000"); t.T0 = t.Tq = Now; t.St = "wait"; t.Tok = Tok();
        t.Grp = Math.Clamp(t.Grp, 1, 99); if (!new[] { "std", "senior", "access", "vip", "urgent" }.Contains(t.Cls)) t.Cls = "std"; if (t.Mode is not ("video" or "back")) t.Mode = "here"; if (t.Lang is not ("ar" or "zh")) t.Lang = "en";
        Tk.Add(D(t)); t.Eta0 = t.Sim && Tk.Count % 3 != 0 ? null : Eta(t); Ev("joined", t); return t;
    }
    public QTicket CheckIn(QAppt a, string lang = "en", bool sim = false)
    {
        if (a.St is not ("booked" or "missed")) throw new QueueError("This appointment has already been checked in.");
        a.St = "here"; var t = Join(new QTicket { S = a.S, Ch = "booked", Name = a.Name, Phone = a.Phone, Email = a.Email, Ap = a.T, Mode = a.Mode, Lang = a.Lang is "ar" or "zh" ? a.Lang : lang, Sim = sim }); a.Tk = t.Id; DirtyAp(a); return t;
    }

    // ---------- counters ----------
    public QTicket? Call(int i, QTicket? t = null)
    {
        var c = C(i); if (!c.Open) throw new QueueError("This counter is closed."); if (c.Cur != null) throw new QueueError("Finish the current visitor first.");
        if (t == null) { var q = Order(i); t = q.FirstOrDefault(); if (t == null) return null; B.Prio = t.Tq > q.Min(x => x.Tq) + .01 ? B.Prio + 1 : 0; }
        else if (t.St != "wait") throw new QueueError("This visitor is not waiting any more.");
        t.St = "called"; t.C = i; t.Tc = Now; t.Rec = 0; c.Cur = t.Id; c.Pause = false; t.W1 ??= Now - t.T0; Announce(t); D(t); Ev("called", t); return t;
    }
    void Announce(QTicket t) { B.Ev++; B.Calls.RemoveAll(x => x.No == t.No); B.Calls.Insert(0, new QCall { Ev = B.Ev, No = t.No, C = t.C ?? 0, T = Now, Lang = t.Lang, Id = t.Id }); if (B.Calls.Count > 12) B.Calls.RemoveRange(12, B.Calls.Count - 12); }
    QTicket Cur(int i) => C(i).Cur is int id ? T(id) : throw new QueueError("There is no visitor at this counter.");
    public void Recall(int i) { var t = Cur(i); if (t.St != "called") throw new QueueError("This visitor is already being served."); t.Rec++; Announce(D(t)); Ev("recalled", t); }
    public void Start(int i) { var t = Cur(i); if (t.St != "called") return; t.St = "serving"; t.Ts = Now; t.Dur = Gam(B.Svc[t.S].Avg); D(t); Ev("started", t); }
    void Part(QTicket t, int i) => t.Hist.Add(new QHist { S = t.S, C = i, Tq = t.Tq, Tc = t.Tc, Ts = t.Ts, Te = Now, W = B.Cn[i].Who });
    public void Finish(int i, string outcome = "")
    {
        var c = C(i); var t = Cur(i); if (t.St == "called") Start(i); Part(t, i); c.Cur = null; t.C = null; D(t);
        if (t.Jr is int j && j < B.Jr.Count && !B.Jr[j].Del && t.Step < B.Jr[j].St.Count - 1) { t.Step++; t.S = B.Jr[j].St[t.Step]; t.St = "wait"; t.Tq = Now; t.Top = 0; t.Back = 0; t.Only = null; Ev("next", t); return; }
        t.St = "done"; t.Te = Now; if (t.Sim && Rnd() < .42) t.Rate = (int)Math.Clamp(Math.Round(5.2 - (t.W1 ?? 0) / 14 - Rnd() * 1.3), 1, 5); Ev("finished", t);
    }
    public void NoShow(int i) { var c = C(i); var t = Cur(i); c.Cur = null; t.St = "noshow"; t.Te = Now; t.C = null; D(t); Ev("noshow", t); }
    public void Hold(int i) { var c = C(i); var t = Cur(i); if (t.St == "serving") Part(t, i); c.Cur = null; t.C = null; t.St = "hold"; D(t); }
    public void Unhold(int id, int i) { var t = T(id); if (t.St != "hold") throw new QueueError("This visitor is not on hold."); t.St = "wait"; Call(i, t); }
    public void Transfer(int i, int? s, int? to)
    {
        var c = C(i); var t = Cur(i); if (to is int k) C(k); else S(s ?? -1);
        if (t.St == "serving") Part(t, i); c.Cur = null; t.St = "wait"; t.Tq = Now; t.C = null; t.Jr = null; if (to != null) t.Only = to; else { t.S = s!.Value; t.Only = null; }
        if (t.Hist.Count == 0) t.Hist.Add(new QHist { S = t.S, C = i, Tq = t.T0, Tc = t.Tc, Ts = Now, Te = Now, W = c.Who }); D(t); Ev("moved", t);
    }
    public void Late(QTicket t) { if (t.St != "wait") throw new QueueError("You have already been called."); if (t.Back >= B.Rules.Late * 5) throw new QueueError("You cannot move back any further. Please come now or take a new ticket."); t.Back += B.Rules.Late; D(t); }
    public void Leave(QTicket t) { if (t.St is not ("wait" or "hold" or "called")) throw new QueueError("This ticket is already finished."); if (t.C is int c && B.Cn[c].Cur == t.Id) B.Cn[c].Cur = null; t.St = "left"; t.Te = Now; t.C = null; D(t); Ev("left", t); }
    public void Requeue(QTicket t) { if (t.St is not ("left" or "noshow")) throw new QueueError("This ticket is still in the queue."); t.St = "wait"; t.Tq = Now; t.Te = 0; t.Top = 0; D(t); }
    public void Open(int i, bool on) { var c = C(i); if (!on && c.Cur != null) throw new QueueError("Finish the current visitor first."); c.Open = on; c.Pause = false; if (B.Demo && on) c.Auto = true; if (!on) { c.Uid = ""; if (!B.Demo) c.Who = ""; } }

    // ---------- day change ----------
    public bool NewDay()
    {
        if (B.Demo || Today() == B.Day) return false;
        Do(() =>
        {
            foreach (var t in Tk.Where(t => t.St is "wait" or "called" or "serving" or "hold")) { t.Note = (t.Note + " [day ended]").Trim(); t.St = t.St == "serving" ? "done" : "left"; t.Te = 1439; t.C = null; D(t); }
            _db.Save(B, _dirty, _dirtyAp); _db.SaveDay(B.Id, Row(Tk, B.Day)); _dirty.Clear();
            B.Day = Today(); B.Seq.Clear(); B.NextId = 1; B.Prio = 0; B.Calls.Clear(); B.Occ = 0; foreach (var c in B.Cn) { c.Cur = null; c.Open = false; c.Pause = false; c.Who = c.Uid = ""; }
            Tk.Clear(); Ap.Clear(); Ap.AddRange(_db.Appts(B.Id, B.Day, B.Day)); Days = _db.Days(B.Id, 60); CfgRev = ApRev = Rev;
        });
        return true;
    }
    public static QDay Row(IEnumerable<QTicket> tk, string day)
    {
        var d = new QDay { Day = day, Wd = DateTime.TryParse(day, CultureInfo.InvariantCulture, DateTimeStyles.None, out var x) ? (int)x.DayOfWeek : 0 }; var n = new int[48];
        foreach (var t in tk) { var b = Math.Clamp((int)(t.T0 / 30), 0, 47); d.A[b]++; if (t.W1 is double w) { d.W[b] += w; n[b]++; } }
        for (var i = 0; i < 48; i++) d.W[i] = n[i] > 0 ? Math.Round(d.W[i] / n[i], 1) : 0; return d;
    }

    // ---------- the practice day ----------
    double Rnd() { _seed = unchecked(_seed * 1664525 + 1013904223); return _seed / 4294967296.0; }
    double Expo(double m) => -Math.Log(1 - Rnd()) * m;
    double Gam(double m) => (Expo(m) + Expo(m) + Expo(m)) / 3;
    static double Prof(double t) { var h = t / 60; return .45 + .75 * Math.Exp(-Math.Pow(h - 10.8, 2) / 2.2) + .6 * Math.Exp(-Math.Pow(h - 15.6, 2) / 2.6); }
    static readonly string[] Staff = { "Amal", "Rahul", "Mei", "Sara", "Omar", "Elena", "David", "Priya", "Yusuf", "Lina" };
    static readonly string[] People = { "Fatima N.", "John P.", "Wei L.", "Anita R.", "Khalid S.", "Maria G.", "Ahmed T.", "Sophie B.", "Ravi M.", "Chen X.", "Noura A.", "Peter H.", "Layla K.", "Diego F.", "Hana Y.", "George W.", "Salma D.", "Arjun V.", "Emma C.", "Yousef H." };
    void DemoFresh(int day)
    {
        _seed = (uint)(101 + B.Id.Sum(c => c) * 17 + day * 7); DemoNow = 480; Tk.Clear(); Ap.Clear(); B.Seq.Clear(); B.NextId = 1; B.Calls.Clear(); B.Prio = 0; B.Alert = null; B.Day = "demo-" + day;
        for (var i = 0; i < B.Cn.Count; i++) { var c = B.Cn[i]; c.Open = !c.Del; c.Pause = false; c.Auto = true; c.Who = Staff[i % 10]; c.Cur = null; c.Uid = ""; }
        var sv = Enumerable.Range(0, B.Svc.Count).Where(i => !B.Svc[i].Del && B.Svc[i].On && B.Cn.Any(c => !c.Del && c.Sk.Contains(i))).ToList(); if (sv.Count == 0) { _rate = 0; return; }
        if (B.Cn.Count(c => !c.Del) > 5) for (var i = B.Cn.Count - 1; i > 0; i--) if (!B.Cn[i].Del && B.Cn[i].Sk.All(k => B.Cn.Where((c, j) => j != i && !c.Del && c.Sk.Contains(k)).Any())) { B.Cn[i].Open = false; break; }
        double sh = sv.Sum(i => B.Svc[i].Sh), u = 0; var l = sv.ToDictionary(i => i, i => B.Svc[i].Sh / sh * (B.Svc[i].Avg + .7) / 60);
        foreach (var j in B.Jr.Where(j => !j.Del && j.St.Count > 0 && l.ContainsKey(j.St[0]))) foreach (var k in j.St.Skip(1)) if (l.ContainsKey(k)) l[k] += B.Svc[j.St[0]].Sh / sh * .3 / B.Jr.Count * (B.Svc[k].Avg + .7) / 60;
        var m0 = Math.Min(sv.Count, 12);
        for (var m = 1; m < 1 << m0; m++) { var set = sv.Take(m0).Where((_, x) => (m >> x & 1) == 1).ToList(); var c = B.Cn.Count(c => c.Open && c.Sk.Any(set.Contains)); if (c > 0) u = Math.Max(u, set.Sum(i => l[i]) / c); }
        _rate = u > 0 ? .8 / u : 0;
        for (var t = 510; t < 1050; t += 30) foreach (var i in sv) if (Rnd() < Math.Min(.3, 3 / B.Svc[i].Avg)) Ap.Add(new QAppt { Id = B.NextId++, Day = B.Day, T = t, S = i, Name = People[B.NextId % 20], Mode = Rnd() < .12 ? "video" : "here", Code = (1000 + (int)(Rnd() * 9000)).ToString(), Tok = Tok(), Own = false });
    }
    void DemoBoot()
    {
        Days = new(); var keep = Days;
        for (var k = 0; k < 6; k++) { DemoFresh(k); _rate *= .8 + Rnd() * .3; while (DemoNow < 1080) Step(.5); var r = Row(Tk, B.Day); r.Wd = -1; keep.Add(r); }
        DemoFresh(6 + _demoDay++); Days = keep; while (DemoNow < 665) Step(.25); foreach (var t in Tk) t.Rv = Rev; _dirty.Clear(); _events.Clear(); CfgRev = ApRev = Rev;
    }
    public void DemoReset() => Do(() => { DemoBoot(); });
    public void DemoTick(double seconds)
    {
        if (B.Speed <= 0) return;
        Do(() => { var k = seconds * B.Speed / 60; while (k > 0) { var x = Math.Min(.25, k); Step(x); k -= x; } if (DemoNow > 1105) DemoBoot(); });
    }
    void Step(double dt)
    {
        DemoNow += dt; var n = DemoNow;
        if (n < 1070)
        {
            var k = _rate * Prof(n) / 60 * dt; var sv = Enumerable.Range(0, B.Svc.Count).Where(i => B.Svc[i].On && !B.Svc[i].Del).ToList();
            while (sv.Count > 0 && Rnd() < k)
            {
                k -= 1; var r = Rnd() * sv.Sum(i => B.Svc[i].Sh); var s = sv[^1]; foreach (var i in sv) { r -= B.Svc[i].Sh; if (r <= 0) { s = i; break; } }
                double x = Rnd(), g = Rnd(); var js = Enumerable.Range(0, B.Jr.Count).Where(j => !B.Jr[j].Del && B.Jr[j].St.Count > 0 && B.Jr[j].St[0] == s).ToList();
                Join(new QTicket { S = s, Sim = true, Ch = x < .46 ? "kiosk" : x < .7 ? "phone" : x < .86 ? "chat" : "desk", Cls = g < .8 ? "std" : g < .89 ? "senior" : g < .94 ? "access" : g < .99 ? "vip" : "urgent",
                    Jr = js.Count > 0 && Rnd() < .3 ? js[(int)(Rnd() * js.Count)] : null, Name = People[(int)(Rnd() * 20)], Lang = new[] { "en", "ar", "zh" }[(int)(Rnd() * 3)], Mode = x is > .6 and < .63 ? "video" : x is > .63 and < .65 ? "back" : "here" });
            }
        }
        foreach (var a in Ap) if (a.St == "booked" && !a.Own && n >= a.T - 4 && n < a.T + 15 && Rnd() < .5 * dt) CheckIn(a, sim: true); else if (a.St == "booked" && n > a.T + 20) a.St = "missed";
        for (var i = 0; i < B.Cn.Count; i++)
        {
            var c = B.Cn[i]; if (c.Del || !c.Open || !c.Auto) continue; var t = c.Cur is int id ? Tk.FirstOrDefault(x => x.Id == id) : null;
            if (t == null) { c.Cur = null; if (!c.Pause) Call(i); }
            else if (t.St == "called") { if (n - t.Tc > .7) { if (t.Sim && Rnd() < .035) NoShow(i); else if (t.Sim || n - t.Tc > 1.2) Start(i); } }
            else if (n - t.Ts >= t.Dur) Finish(i);
        }
        foreach (var t in Tk) if (t.St == "wait" && t.Sim && n - t.Tq > B.Rules.Sla * 2.2 && Rnd() < .012 * dt) { t.St = "left"; t.Te = n; D(t); }
    }
}

/// <summary>queue.db: branches, tickets by day, appointments, paired devices, day totals and the sending settings.</summary>
public class QueueDb
{
    readonly string _cs; static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    public QueueDb(string dir)
    {
        _cs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dir, "queue.db") }.ToString(); using var c = Open();
        X(c, "PRAGMA journal_mode=WAL;"); X(c, "CREATE TABLE IF NOT EXISTS docs(kind TEXT NOT NULL,id TEXT NOT NULL,json TEXT NOT NULL,PRIMARY KEY(kind,id));");
        X(c, "CREATE TABLE IF NOT EXISTS tickets(branch TEXT NOT NULL,day TEXT NOT NULL,id INTEGER NOT NULL,tok TEXT,json TEXT NOT NULL,PRIMARY KEY(branch,day,id));"); X(c, "CREATE INDEX IF NOT EXISTS tk_tok ON tickets(tok);");
        X(c, "CREATE TABLE IF NOT EXISTS appts(branch TEXT NOT NULL,id INTEGER NOT NULL,day TEXT NOT NULL,tok TEXT,json TEXT NOT NULL,PRIMARY KEY(branch,id));"); X(c, "CREATE INDEX IF NOT EXISTS ap_day ON appts(branch,day);");
        X(c, "CREATE TABLE IF NOT EXISTS days(branch TEXT NOT NULL,day TEXT NOT NULL,json TEXT NOT NULL,PRIMARY KEY(branch,day));");
    }
    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }
    static void X(SqliteConnection c, string sql, params (string, object)[] ps) { using var q = c.CreateCommand(); q.CommandText = sql; foreach (var (k, v) in ps) q.Parameters.AddWithValue(k, v); q.ExecuteNonQuery(); }
    List<T> Q<T>(string sql, params (string, object)[] ps) { using var c = Open(); using var q = c.CreateCommand(); q.CommandText = sql; foreach (var (k, v) in ps) q.Parameters.AddWithValue(k, v); using var r = q.ExecuteReader(); var l = new List<T>(); while (r.Read()) l.Add(JsonSerializer.Deserialize<T>(r.GetString(0), J)!); return l; }
    public List<T> Docs<T>(string kind) => Q<T>("SELECT json FROM docs WHERE kind=$k ORDER BY rowid", ("$k", kind));
    public void Put(string kind, string id, object d) { using var c = Open(); X(c, "INSERT INTO docs(kind,id,json) VALUES($k,$i,$j) ON CONFLICT(kind,id) DO UPDATE SET json=$j", ("$k", kind), ("$i", id), ("$j", JsonSerializer.Serialize(d, d.GetType(), J))); }
    public void Del(string kind, string id) { using var c = Open(); X(c, "DELETE FROM docs WHERE kind=$k AND id=$i", ("$k", kind), ("$i", id)); if (kind == "branch") foreach (var t in new[] { "tickets", "appts", "days" }) X(c, $"DELETE FROM {t} WHERE branch=$i", ("$i", id)); }
    public void Save(QBranch b, IEnumerable<QTicket> tk, IEnumerable<QAppt> ap)
    {
        using var c = Open(); using var x = c.BeginTransaction();
        void E(string sql, params (string, object)[] ps) { using var q = c.CreateCommand(); q.Transaction = x; q.CommandText = sql; foreach (var (k, v) in ps) q.Parameters.AddWithValue(k, v); q.ExecuteNonQuery(); }
        E("INSERT INTO docs(kind,id,json) VALUES('branch',$i,$j) ON CONFLICT(kind,id) DO UPDATE SET json=$j", ("$i", b.Id), ("$j", JsonSerializer.Serialize(b, J)));
        foreach (var t in tk) E("INSERT INTO tickets(branch,day,id,tok,json) VALUES($b,$d,$i,$t,$j) ON CONFLICT(branch,day,id) DO UPDATE SET json=$j", ("$b", b.Id), ("$d", b.Day), ("$i", t.Id), ("$t", t.Tok), ("$j", JsonSerializer.Serialize(t, J)));
        foreach (var a in ap) SaveAp(E, b.Id, a);
        x.Commit();
    }
    static void SaveAp(Action<string, (string, object)[]> e, string b, QAppt a) => e("INSERT INTO appts(branch,id,day,tok,json) VALUES($b,$i,$d,$t,$j) ON CONFLICT(branch,id) DO UPDATE SET json=$j,day=$d", new (string, object)[] { ("$b", b), ("$i", a.Id), ("$d", a.Day), ("$t", a.Tok), ("$j", JsonSerializer.Serialize(a, J)) });
    public void SaveAppt(string b, QAppt a) { using var c = Open(); SaveAp((s, p) => X(c, s, p), b, a); }
    public int NextAppt(string b) { using var c = Open(); using var q = c.CreateCommand(); q.CommandText = "SELECT COALESCE(MAX(id),0)+1 FROM appts WHERE branch=$b"; q.Parameters.AddWithValue("$b", b); return Convert.ToInt32(q.ExecuteScalar()); }
    public List<QTicket> Tickets(string b, string day) => Q<QTicket>("SELECT json FROM tickets WHERE branch=$b AND day=$d ORDER BY id", ("$b", b), ("$d", day));
    public List<(string day, QTicket t)> Range(string b, string from, string to) { using var c = Open(); using var q = c.CreateCommand(); q.CommandText = "SELECT day,json FROM tickets WHERE branch=$b AND day>=$f AND day<=$t ORDER BY day,id"; q.Parameters.AddWithValue("$b", b); q.Parameters.AddWithValue("$f", from); q.Parameters.AddWithValue("$t", to); using var r = q.ExecuteReader(); var l = new List<(string, QTicket)>(); while (r.Read()) l.Add((r.GetString(0), JsonSerializer.Deserialize<QTicket>(r.GetString(1), J)!)); return l; }
    public List<QAppt> Appts(string b, string from, string to) => Q<QAppt>("SELECT json FROM appts WHERE branch=$b AND day>=$f AND day<=$t ORDER BY day,id", ("$b", b), ("$f", from), ("$t", to));
    public (string b, QAppt a)? ApptByTok(string tok) { using var c = Open(); using var q = c.CreateCommand(); q.CommandText = "SELECT branch,json FROM appts WHERE tok=$t"; q.Parameters.AddWithValue("$t", tok); using var r = q.ExecuteReader(); return r.Read() ? (r.GetString(0), JsonSerializer.Deserialize<QAppt>(r.GetString(1), J)!) : null; }
    public List<QDay> Days(string b, int n) => Q<QDay>("SELECT json FROM days WHERE branch=$b ORDER BY day DESC LIMIT $n", ("$b", b), ("$n", n));
    public void SaveDay(string b, QDay d) { using var c = Open(); X(c, "INSERT INTO days(branch,day,json) VALUES($b,$d,$j) ON CONFLICT(branch,day) DO UPDATE SET json=$j", ("$b", b), ("$d", d.Day), ("$j", JsonSerializer.Serialize(d, J))); }
    /// <summary>Privacy: after the chosen days, everything that points to a person is removed; the times and counts stay for the reports.</summary>
    public int Forget(string b, string before, string dropBefore)
    {
        var l = Range(b, "", before).Where(x => string.CompareOrdinal(x.day, before) < 0 && (x.t.Name + x.t.Phone + x.t.Email + x.t.Wa + x.t.Note + x.t.Tok != "" || x.t.Msg.Count > 0 || x.t.Form != null)).ToList(); using var c = Open(); using var tx = c.BeginTransaction();
        foreach (var (day, t) in l) { t.Name = t.Phone = t.Email = t.Wa = t.Note = t.Tok = ""; t.Msg.Clear(); t.Form = null; using var q = c.CreateCommand(); q.Transaction = tx; q.CommandText = "UPDATE tickets SET json=$j,tok='' WHERE branch=$b AND day=$d AND id=$i"; q.Parameters.AddWithValue("$j", JsonSerializer.Serialize(t, J)); q.Parameters.AddWithValue("$b", b); q.Parameters.AddWithValue("$d", day); q.Parameters.AddWithValue("$i", t.Id); q.ExecuteNonQuery(); }
        tx.Commit(); X(c, "DELETE FROM appts WHERE branch=$b AND day<$d", ("$b", b), ("$d", before)); X(c, "DELETE FROM tickets WHERE branch=$b AND day<$d", ("$b", b), ("$d", dropBefore)); return l.Count;
    }
}
