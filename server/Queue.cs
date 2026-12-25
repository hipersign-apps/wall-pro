using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace WallPro;

// 25 Dec 2026: Hipersign Queue Pro, the fifth product of the suite: tickets from a kiosk, phone or the reception desk,
// counters that call them, waiting-room TVs, appointments, journeys through several services and reports.
// Every time ("t") is minutes since 1970 (UTC, with decimals); names are [English, Arabic, Chinese].

public class QSvc
{
    public int Id { get; set; }
    public string P { get; set; } = "A";
    public string[] N { get; set; } = { "", "", "" };
    public double Avg { get; set; } = 6;
    /// <summary>Words visitors may type to find it.</summary>
    public string Kw { get; set; } = "";
    public bool On { get; set; } = true;
    /// <summary>May be booked, and how many bookings one time takes.</summary>
    public bool Book { get; set; } = true;
    public int Cap { get; set; } = 1;
    /// <summary>May also be given by video call, or by calling the visitor back.</summary>
    public bool Video { get; set; }
    public bool Callback { get; set; }
    /// <summary>Asked before the visit; the answers are shown at the counter.</summary>
    public List<QAsk> Ask { get; set; } = new();
}
/// <summary>A question: with choices it is picked from a list, without it is typed (on a phone only).</summary>
public class QAsk { public string[] N { get; set; } = { "", "", "" }; public List<string[]> Opts { get; set; } = new(); public bool Req { get; set; } }
public class QAns { public string[] Q { get; set; } = { "", "", "" }; public string[] A { get; set; } = { "", "", "" }; }
public class QCounter
{
    public int Id { get; set; }
    public int No { get; set; }
    public string[]? Label { get; set; }
    /// <summary>The video meeting room of this counter (Teams, Zoom, Meet…): the visitor's page opens it when called.</summary>
    public string Meet { get; set; } = "";
    public List<int> Sk { get; set; } = new();
    public bool Open { get; set; }
    public bool Pause { get; set; }
    public string? Uid { get; set; }
    public string Who { get; set; } = "";
    public long? Cur { get; set; }
}
public class QJourney { public int Id { get; set; } public string[] N { get; set; } = { "", "", "" }; public List<int> St { get; set; } = new(); }
public class QRules
{
    public double Senior { get; set; } = 12; public double Access { get; set; } = 15; public double Vip { get; set; } = 10; public double Urgent { get; set; } = 500;
    public double Booked { get; set; } = 20; public double Journey { get; set; } = 8; public double Sla { get; set; } = 15; public double Esc { get; set; } = 2;
    public int Fair { get; set; } = 3; public double Late { get; set; } = 2;
}
public class QCard { public string[] T { get; set; } = { "", "", "" }; public string[] X { get; set; } = { "", "", "" }; public string Bg { get; set; } = "#7a3be0"; }
public class QSet
{
    public bool Smart { get; set; } = true;
    public List<string> Voice { get; set; } = new() { "en" };
    public bool Names { get; set; }
    public bool PhoneJoin { get; set; } = true;
    public bool OnlineBook { get; set; }
    public bool Quiet { get; set; } = true;
    public bool Vip { get; set; }
    public int Cap { get; set; } = 120;
    public int KeepDays { get; set; } = 30;
    public int NewDay { get; set; } = 4;
    public int Slot { get; set; } = 30;
    /// <summary>Own message texts by kind (join, soon, call), each [English, Arabic, Chinese]; an empty one uses the standard text.</summary>
    public Dictionary<string, string[]> Tpl { get; set; } = new();
    public List<QCard> Cards { get; set; } = new();
    public string[] Ticker { get; set; } = { "", "", "" };
    /// <summary>What a visit ended with (sold, form given…), chosen at the counter.</summary>
    public List<string[]> Outcomes { get; set; } = new();
    /// <summary>Hours before an appointment that a reminder goes out; 0 is off.</summary>
    public int Remind { get; set; } = 24;
    // Warnings to managers and the report by email.
    public int WarnWait { get; set; }
    public bool WarnEmpty { get; set; }
    public bool WarnRate { get; set; }
    public string WarnTo { get; set; } = "";
    public string Report { get; set; } = "off";
    public string ReportLang { get; set; } = "en";
    // Joining by phone only near the branch.
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public int Near { get; set; }
    // Own look on kiosks, TVs and phones.
    public string Color { get; set; } = "";
    public string Logo { get; set; } = "";
}
public class QCall { public long Ev { get; set; } public long Id { get; set; } public string No { get; set; } = ""; public int C { get; set; } public int S { get; set; } public double T { get; set; } public string Lang { get; set; } = "en"; }
public class QLog { public double T { get; set; } public string Who { get; set; } = ""; public string What { get; set; } = ""; public string No { get; set; } = ""; }
public class QBranch
{
    public string Id { get; set; } = "";
    /// <summary>In the address visitors open: /q/CODE.</summary>
    public string Code { get; set; } = "";
    public string Venue { get; set; } = "";
    public string[] N { get; set; } = { "", "", "" };
    public string[] Pt { get; set; } = { "Counter", "شباك", "窗口" };
    public string Tz { get; set; } = "";
    /// <summary>Sunday first: "08:00-18:00", or empty for closed.</summary>
    public string[] Hours { get; set; } = Enumerable.Repeat("08:00-18:00", 7).ToArray();
    public List<QSvc> Svc { get; set; } = new();
    public List<QCounter> Cn { get; set; } = new();
    public List<QJourney> Jr { get; set; } = new();
    public QRules Rules { get; set; } = new();
    public QSet Set { get; set; } = new();
    /// <summary>User ids who may work here (empty: everyone; administrators always).</summary>
    public List<string> Staff { get; set; } = new();
    public string[]? Alert { get; set; }
    // The running day.
    public string Day { get; set; } = "";
    public Dictionary<string, int> Seq { get; set; } = new();
    public int Prio { get; set; }
    public long Ev { get; set; }
    public int NextId { get; set; } = 1;
    public int Occ { get; set; }
    public List<QCall> Calls { get; set; } = new();
    public List<QLog> Log { get; set; } = new();
}
public class QHist { public int? Out { get; set; } public int S { get; set; } public int C { get; set; } public string Who { get; set; } = ""; public double Tq { get; set; } public double Tc { get; set; } public double Ts { get; set; } public double Te { get; set; } }
public class QMsg { public string F { get; set; } = "us"; public string X { get; set; } = ""; public double T { get; set; } public string? K { get; set; } }
public class QTicket
{
    public long Id { get; set; }
    /// <summary>The visitor's own secret: whoever has it can follow and leave with this ticket.</summary>
    public string Key { get; set; } = "";
    public string Day { get; set; } = "";
    public string No { get; set; } = "";
    public int S { get; set; }
    public string Cls { get; set; } = "std";
    public string Ch { get; set; } = "kiosk";
    public double T0 { get; set; }
    public double Tq { get; set; }
    /// <summary>wait, called, serving, hold, done, left, noshow.</summary>
    public string St { get; set; } = "wait";
    public int? C { get; set; }
    public int? Only { get; set; }
    public int? Hc { get; set; }
    public int? Jr { get; set; }
    public int Step { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public int Grp { get; set; } = 1;
    public string Mode { get; set; } = "here";
    public string Lang { get; set; } = "en";
    public double Ap { get; set; }
    public double Back { get; set; }
    public bool Top { get; set; }
    public string Note { get; set; } = "";
    public int Rec { get; set; }
    public double? W1 { get; set; }
    public double Tc { get; set; }
    public double Ts { get; set; }
    public double? Te { get; set; }
    public double? Eta0 { get; set; }
    public int Rate { get; set; }
    public string Comment { get; set; } = "";
    public bool Soon { get; set; }
    public List<QAns> Ans { get; set; } = new();
    /// <summary>Earlier visits with the same phone number, as far as numbers are still kept.</summary>
    public int Past { get; set; }
    public List<QHist> Hist { get; set; } = new();
    public List<QMsg> Msg { get; set; } = new();
}
public class QAppt
{
    public long Id { get; set; } public string Branch { get; set; } = ""; public int S { get; set; } public double T { get; set; }
    public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public string Code { get; set; } = ""; public string Mode { get; set; } = "here"; public string Lang { get; set; } = "en";
    /// <summary>booked, here, missed, cancel.</summary>
    public string St { get; set; } = "booked";
    public string By { get; set; } = "";
    /// <summary>The visitor's own secret for looking at, moving or cancelling the appointment.</summary>
    public string Key { get; set; } = "";
    public bool Told { get; set; }
}
public class QDevice
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Branch { get; set; } = "";
    /// <summary>kiosk, tv, counter (a small display above one counter) or rate (a tablet that asks for a rating).</summary>
    public string Kind { get; set; } = "kiosk";
    public string KeyHash { get; set; } = "";
    public int? Counter { get; set; }
    public string Lang { get; set; } = "en";
    public string Layout { get; set; } = "board";
    public string Media { get; set; } = "cards";
    public bool Voice { get; set; } = true;
    /// <summary>none, browser (the device's own printer) or network (a receipt printer with an address).</summary>
    public string Print { get; set; } = "browser";
    public string Printer { get; set; } = "";
    public int PrintW { get; set; } = 576;
    public DateTime? Seen { get; set; }
}
public class QGlobal
{
    /// <summary>The address visitors' phones use for this server (empty: worked out from the network).</summary>
    public string PublicUrl { get; set; } = "";
    public bool SmsOn { get; set; }
    public string SmsUrl { get; set; } = "";
    public string SmsBody { get; set; } = "";
    /// <summary>"Name: value", protected on disk.</summary>
    public string? SmsHeader { get; set; }
    /// <summary>Joining by chat: the gateway posts incoming messages to /api/q/chat/SECRET.</summary>
    public bool ChatOn { get; set; }
    public string ChatKey { get; set; } = "";
}

/// <summary>A refused step, with words for the person.</summary>
public class QStop : Exception { public QStop(string m) : base(m) { } }

/// <summary>One branch with its running day. All changes go through here, one at a time.</summary>
public class QRoom
{
    public readonly object Lock = new();
    public QBranch B; public List<QTicket> Tk = new(); public List<QAppt> Ap = new();
    public long Rev = DateTime.UtcNow.Ticks / 10000;
    public List<object> Past = new();
    readonly Queue _q;
    public QRoom(Queue q, QBranch b) { _q = q; B = b; }

    public static double Now => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMinutes + Queue.Shift;
    public static readonly string[] Classes = { "std", "senior", "access", "vip", "urgent" };
    public TimeZoneInfo Zone => DigitalSignage.FindZone(B.Tz) ?? TimeZoneInfo.Local;
    public DateTime Local(double t) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UnixEpoch.AddMinutes(t), Zone);
    public double Utc(DateTime local)
    {
        var z = Zone; local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (z.IsInvalidTime(local)) local = local.AddHours(1);
        return (TimeZoneInfo.ConvertTimeToUtc(local, z) - DateTime.UnixEpoch).TotalMinutes;
    }
    public string DayOf(double t) => Local(t).AddHours(-B.Set.NewDay).ToString("yyyy-MM-dd");
    public static (int from, int to)? ParseHours(string? s)
    {
        var p = (s ?? "").Split('-'); if (p.Length != 2) return null;
        static int M(string x) { var a = x.Trim().Split(':'); return a.Length == 2 && int.TryParse(a[0], out var h) && int.TryParse(a[1], out var m) && h is >= 0 and <= 24 && m is >= 0 and < 60 && h * 60 + m <= 1440 ? h * 60 + m : -1; }
        int f = M(p[0]), t = M(p[1]); return f < 0 || t < 0 || t <= f ? null : (f, t);
    }
    public bool OpenNow(double now)
    {
        var l = Local(now); var h = ParseHours(B.Hours[(int)l.DayOfWeek]); var m = l.Hour * 60 + l.Minute;
        return h is { } x && m >= x.from && m < x.to || B.Cn.Any(c => c.Open);
    }

    public QSvc Svc(int id) => B.Svc.FirstOrDefault(s => s.Id == id) ?? throw new QStop("That service is no longer here.");
    public QCounter Cn(int id) => B.Cn.FirstOrDefault(c => c.Id == id) ?? throw new QStop("That counter is no longer here.");
    public QTicket T(long id) => Tk.FirstOrDefault(t => t.Id == id) ?? throw new QStop("That ticket is not in today's list.");
    QTicket? CurOf(QCounter c) => c.Cur is { } id ? Tk.FirstOrDefault(t => t.Id == id) : null;
    static bool Active(QTicket t) => t.St is "wait" or "called" or "serving" or "hold";
    void Log(string who, string what, string no = "") { B.Log.Insert(0, new QLog { T = Now, Who = who, What = what, No = no }); if (B.Log.Count > 60) B.Log.RemoveRange(60, B.Log.Count - 60); }
    void Save(params QTicket[] ts) { foreach (var t in ts) _q.PutTicket(B.Id, t); _q.PutBranch(B); Rev++; }

    // ---------- order: every point has a reason (the console shows the same sum) ----------
    public double Score(QTicket t, double now)
    {
        var w = Math.Max(0, now - t.Tq);
        if (!B.Set.Smart) return w + (t.Top ? 300 : 0);
        var r = B.Rules; var s = w;
        s += t.Cls switch { "senior" => r.Senior, "access" => r.Access, "vip" => r.Vip, "urgent" => r.Urgent, _ => 0 };
        if (t.Ap > 0 && now >= t.Ap - 5) s += r.Booked;
        if (t.Hist.Count > 0) s += r.Journey;
        if (w > r.Sla) s += (w - r.Sla) * r.Esc;
        return s - t.Back + (t.Top ? 300 : 0);
    }
    static bool Can(QCounter c, QTicket t) => t.Only is { } o ? o == c.Id : c.Sk.Contains(t.S);
    public List<QTicket> Order(double now, QCounter? c = null)
    {
        var q = Tk.Where(t => t.St == "wait" && (c == null || Can(c, t))).Select(t => (t, s: Score(t, now))).OrderByDescending(x => x.s).ThenBy(x => x.t.Id).Select(x => x.t).ToList();
        if (c != null && B.Set.Smart && B.Rules.Fair > 0 && B.Prio >= B.Rules.Fair && q.Count > 1 && q[0].Cls != "urgent"
            && q.Where(t => t.Cls != "urgent").OrderBy(t => t.Tq).ThenBy(t => t.Id).FirstOrDefault() is { } old) { q.Remove(old); q.Insert(0, old); }
        return q;
    }
    /// <summary>Plays the queue forward over the open counters: minutes to wait per ticket, and for a new visitor per service.</summary>
    public (Dictionary<long, double?> Eta, Dictionary<int, double?> New, Dictionary<long, int> Ahead) Forecast(double now)
    {
        var q = Order(now); var avg = B.Svc.ToDictionary(s => s.Id, s => s.Avg);
        var open = B.Cn.Where(c => c.Open).ToList();
        var f = open.ToDictionary(c => c.Id, c =>
        {
            var x = now + (c.Pause ? 5 : 0);
            if (CurOf(c) is { } k) { var a = avg.GetValueOrDefault(k.S, 5); x = now + (k.St == "serving" ? Math.Max(a * .25, a - (now - k.Ts)) : a); }
            return x;
        });
        var eta = new Dictionary<long, double?>(); var ahead = new Dictionary<long, int>(); var n = new Dictionary<int, int>();
        foreach (var t in q)
        {
            ahead[t.Id] = n.GetValueOrDefault(t.S); n[t.S] = ahead[t.Id] + 1;
            QCounter? b = null; foreach (var c in open) if (Can(c, t) && (b == null || f[c.Id] < f[b.Id])) b = c;
            eta[t.Id] = b == null ? null : Math.Max(0, f[b.Id] - now);
            if (b != null) f[b.Id] += avg.GetValueOrDefault(t.S, 5) + .5;
        }
        var nw = B.Svc.ToDictionary(s => s.Id, s => { var z = open.Where(c => c.Sk.Contains(s.Id)).Select(c => (double?)Math.Max(0, f[c.Id] - now)).ToList(); return z.Count == 0 ? null : z.Min(); });
        return (eta, nw, ahead);
    }

    // ---------- joining ----------
    public QTicket Join(int s, string ch, string cls = "std", int? jr = null, string name = "", string phone = "", int grp = 1, string mode = "here", string lang = "en", double ap = 0, string by = "", List<QAns>? ans = null, bool quiet = false)
    {
        var now = Now; Roll(now);
        if (jr is { } j) { var jj = B.Jr.FirstOrDefault(x => x.Id == j) ?? throw new QStop("That visit is no longer offered."); s = jj.St[0]; }
        var v = Svc(s); if (!v.On) throw new QStop("That service is closed.");
        if (Tk.Count(Active) >= 3000) throw new QStop("The queue is full.");
        B.Seq[v.P] = B.Seq.GetValueOrDefault(v.P) + 1;
        var t = new QTicket { Id = _q.NextTicket(), Key = Queue.Rand(16), Day = B.Day, No = v.P + B.Seq[v.P].ToString("000"), S = s, Cls = Classes.Contains(cls) ? cls : "std", Ch = ch, T0 = now, Tq = now, Jr = jr,
            Name = name, Phone = phone, Grp = Math.Clamp(grp, 1, 50), Mode = mode == "video" && (v.Video || ap > 0) || mode == "back" && (v.Callback || ap > 0) ? mode : "here", Ans = ans ?? new(), Past = phone.Length > 0 ? _q.Visits(B.Id, phone, B.Day) : 0, Lang = lang is "ar" or "zh" ? lang : "en", Ap = ap };
        Tk.Add(t); var fc = Forecast(now); t.Eta0 = fc.Eta.GetValueOrDefault(t.Id);
        Log(by.Length > 0 ? by : ch, "Joined the queue", t.No);
        if (!quiet) Tell(t, "join", fc.Eta.GetValueOrDefault(t.Id), fc.Ahead.GetValueOrDefault(t.Id)); Save(t);
        _q.Fire("queue.joined", this, t); return t;
    }
    public QTicket CheckIn(QAppt a, string by)
    {
        if (a.St != "booked") throw new QStop(a.St == "here" ? "That appointment has already checked in." : "That appointment is not open any more.");
        var t = Join(a.S, "booked", name: a.Name, phone: a.Phone, mode: a.Mode, lang: a.Lang, ap: a.T, by: by);
        a.St = "here"; _q.PutAppt(a); return t;
    }

    // ---------- counters ----------
    public void Take(QCounter c, string? uid, string who, bool boss)
    {
        if (c.Open && c.Uid != null && c.Uid != uid && !boss) throw new QStop($"{c.Who} is working at this counter.");
        foreach (var o in B.Cn.Where(x => x != c && x.Open && x.Uid == uid && uid != null)) { if (o.Cur != null) throw new QStop("Finish the visitor at your other counter first."); o.Open = false; o.Pause = false; }
        c.Open = true; c.Pause = false; c.Uid = uid; c.Who = who; Log(who, "Counter opened", "#" + c.No); Save();
    }
    public void Close(QCounter c, string who) { if (c.Cur != null) throw new QStop("Finish the current visitor first."); c.Open = false; c.Pause = false; c.Uid = null; Log(who, "Counter closed", "#" + c.No); Save(); }
    public void Pause(QCounter c) { c.Pause = !c.Pause; Log(c.Who, c.Pause ? "Break started" : "Break ended", "#" + c.No); Save(); }
    public QTicket Call(QCounter c, QTicket? t = null)
    {
        var now = Now; if (!c.Open) throw new QStop("Open this counter first."); if (c.Cur != null) throw new QStop("Finish the current visitor first.");
        if (t == null)
        {
            var q = Order(now, c); t = q.FirstOrDefault() ?? throw new QStop("Nobody is waiting for your services.");
            B.Prio = t.Tq > q.Min(x => x.Tq) + .01 ? B.Prio + 1 : 0;
        }
        else if (t.St != "wait") throw new QStop("Somebody else has just called that visitor.");
        t.St = "called"; t.C = c.Id; t.Tc = now; t.Rec = 0; t.Only = null; t.Top = false; t.Hc = null; c.Cur = t.Id; c.Pause = false; t.W1 ??= now - t.T0;
        Announce(t); Log(c.Who, "Called", t.No); Tell(t, "call"); Save(t); _q.Fire("queue.called", this, t); return t;
    }
    void Announce(QTicket t)
    {
        B.Ev++; B.Calls.RemoveAll(x => x.Id == t.Id); B.Calls.Insert(0, new QCall { Ev = B.Ev, Id = t.Id, No = t.No, C = t.C!.Value, S = t.S, T = Now, Lang = t.Lang });
        if (B.Calls.Count > 12) B.Calls.RemoveRange(12, B.Calls.Count - 12);
    }
    public QTicket Cur(QCounter c) => CurOf(c) ?? throw new QStop("No visitor is at this counter.");
    public void Recall(QCounter c) { var t = Cur(c); if (t.St != "called") throw new QStop("The visitor is already being served."); t.Rec++; Announce(t); Log(c.Who, "Called again", t.No); Tell(t, "call"); Save(t); }
    public void Start(QCounter c) { var t = Cur(c); if (t.St == "called") { t.St = "serving"; t.Ts = Now; Save(t); } }
    static void Part(QTicket t, QCounter c, int? o = null) => t.Hist.Add(new QHist { Out = o, S = t.S, C = c.Id, Who = c.Who, Tq = t.Tq, Tc = t.Tc, Ts = t.Ts, Te = Now });
    public void Finish(QCounter c, int? outcome = null)
    {
        var t = Cur(c); if (t.St == "called") { t.St = "serving"; t.Ts = Now; }
        Part(t, c, outcome is { } oi && oi >= 0 && oi < B.Set.Outcomes.Count ? oi : null); c.Cur = null; t.C = null;
        var j = t.Jr is { } id ? B.Jr.FirstOrDefault(x => x.Id == id) : null;
        // The next step that is still open; a step that was switched off is passed over.
        var next = j == null ? -1 : Enumerable.Range(t.Step + 1, Math.Max(0, j.St.Count - t.Step - 1)).Where(i => B.Svc.Any(s => s.Id == j.St[i] && s.On)).DefaultIfEmpty(-1).First();
        if (next > 0) { t.Step = next; t.S = j!.St[next]; t.St = "wait"; t.Tq = Now; t.Back = 0; t.Soon = false; Log(c.Who, "Sent to the next step", t.No); Save(t); }
        else { t.St = "done"; t.Te = Now; Log(c.Who, "Finished", t.No); Save(t); _q.Fire("queue.finished", this, t); _q.AfterVisit?.Invoke(t); }
    }
    public void NoShow(QCounter c) { var t = Cur(c); c.Cur = null; t.C = null; t.St = "noshow"; t.Te = Now; Log(c.Who, "No-show", t.No); Save(t); _q.Fire("queue.left", this, t); }
    public void Hold(QCounter c) { var t = Cur(c); if (t.St == "serving") Part(t, c); c.Cur = null; t.C = null; t.St = "hold"; t.Hc = c.Id; Log(c.Who, "Put on hold", t.No); Save(t); }
    public void Unhold(QTicket t, QCounter c) { if (t.St != "hold") throw new QStop("That visitor is not on hold."); if (!c.Open || c.Cur != null) throw new QStop("Finish the current visitor first."); t.St = "wait"; t.Tq = Now; Call(c, t); }
    public void Transfer(QCounter c, int? s, int? to)
    {
        var t = Cur(c); if (s is { } si && !Svc(si).On) throw new QStop("That service is closed."); if (to is { } ti && ti != c.Id) Cn(ti); else if (to != null) throw new QStop("Choose another counter.");
        if (t.St == "called") t.Ts = Now;
        Part(t, c); c.Cur = null; t.C = null; t.St = "wait"; t.Tq = Now; t.Jr = null; t.Soon = false;
        if (to != null) t.Only = to; else { t.S = s ?? throw new QStop("Choose where to send the visitor."); t.Only = null; }
        Log(c.Who, "Transferred", t.No); Save(t);
    }
    // ---------- visitor and reception ----------
    public void Late(QTicket t) { Waiting(t); t.Back += Math.Max(1, B.Rules.Late) * 3; Log("phone", "Asked for more time", t.No); Save(t); }
    static void Waiting(QTicket t) { if (t.St != "wait") throw new QStop("That ticket is not waiting any more."); }
    public void Leave(QTicket t, string who) { if (t.St is not ("wait" or "hold")) throw new QStop("That ticket is not waiting any more."); t.St = "left"; t.Te = Now; Log(who, "Left the queue", t.No); Save(t); _q.Fire("queue.left", this, t); }
    public void Top(QTicket t, string who) { Waiting(t); t.Top = true; Log(who, "Moved up", t.No); Save(t); }
    public void Change(QTicket t, string? cls, int? s, string who) { Waiting(t); if (cls != null && Classes.Contains(cls)) t.Cls = cls; if (s is { } x && x != t.S) { Svc(x); t.S = x; t.Jr = null; t.Only = null; } Log(who, "Changed", t.No); Save(t); }
    public void Back(QTicket t, string who) { if (t.St is not ("left" or "noshow")) throw new QStop("That ticket is still open."); t.St = "wait"; t.Tq = Now; t.Te = null; t.Soon = false; Log(who, "Put back in the queue", t.No); Save(t); }
    public void Note(QTicket t, string note, string msg) { t.Note = note; if (msg.Length > 0) { Push(t, msg, null); } Save(t); }
    public void Say(QTicket t, string x) { t.Msg.Add(new QMsg { F = "me", X = x, T = Now }); if (t.Msg.Count > 40) t.Msg.RemoveAt(0); Log("phone", "Sent a message", t.No); Save(t); }
    public void Rate(QTicket t, int n, string comment) { if (t.St != "done") throw new QStop("You can rate after your visit."); t.Rate = Math.Clamp(n, 1, 5); t.Comment = comment; Save(t); if (n <= 2) { _q.Fire("queue.low_rating", this, t); WarnLow(t); } }
    public int Broadcast(string x, string who) { var l = Tk.Where(t => t.St is "wait" or "hold").ToList(); foreach (var t in l) { Push(t, x, null); _q.PutTicket(B.Id, t); } Log(who, "Message to everybody waiting"); Save(); return l.Count; }
    /// <summary>Metres between the visitor and the branch.</summary>
    public double Distance(double lat, double lon) { double R = Math.PI / 180, a = Math.Pow(Math.Sin((lat - B.Set.Lat!.Value) * R / 2), 2) + Math.Cos(lat * R) * Math.Cos(B.Set.Lat.Value * R) * Math.Pow(Math.Sin((lon - B.Set.Lon!.Value) * R / 2), 2); return 12742000 * Math.Asin(Math.Sqrt(Math.Min(1, a))); }
    public void Occ(int d) { B.Occ = Math.Clamp(B.Occ + d, -5000, 5000); Save(); }
    public void SetAlert(string[]? a, string who) { B.Alert = a; Log(who, a == null ? "Alert ended" : "Alert shown on the TVs"); Save(); }
    public void Touch() => Save();

    // ---------- messages to visitors ----------
    public static readonly Dictionary<string, string[]> Std = new()
    {
        ["join"] = new[] { "{no}: {ahead} ahead, about {eta} min. {link}", "{no}: أمامك {ahead}، نحو {eta} دقيقة. {link}", "{no}：前面 {ahead} 位，约 {eta} 分钟。{link}" },
        ["soon"] = new[] { "{no}: almost your turn.", "{no}: اقترب دورك.", "{no}：快到您了。" },
        ["call"] = new[] { "{no}: please go to {point}.", "{no}: تفضل إلى {point}.", "{no}：请前往{point}。" },
    };
    public static int L(string lang) => lang == "ar" ? 1 : lang == "zh" ? 2 : 0;
    public static string Pick(string[] n, int l) => n.Length > l && n[l].Length > 0 ? n[l] : n[0];
    public string Point(int cid, int l) { var c = B.Cn.FirstOrDefault(x => x.Id == cid); return c == null ? "" : c.Label is { } lb && lb[0].Length > 0 ? Pick(lb, l) : Pick(B.Pt, l) + " " + c.No; }
    void Tell(QTicket t, string k, double? eta = null, int ahead = 0)
    {
        int l = L(t.Lang); var own = B.Set.Tpl.GetValueOrDefault(k); var x = own != null && own.Length > l && own[l].Length > 0 ? own[l] : Std[k][l];
        x = x.Replace("{no}", t.No).Replace("{ahead}", ahead.ToString()).Replace("{eta}", eta is { } e ? Math.Max(1, Math.Round(e)).ToString("0") : "–").Replace("{point}", t.C is { } c ? Point(c, l) : "")
             .Replace("{branch}", Pick(B.N, l)).Replace("{link}", t.Phone.Length > 0 ? _q.LinkOf(this, t) : "").Trim();
        Push(t, x, k);
    }
    void Push(QTicket t, string x, string? k)
    {
        t.Msg.Add(new QMsg { X = x.Replace(_q.LinkOf(this, t), "").Trim(), T = Now, K = k }); if (t.Msg.Count > 40) t.Msg.RemoveAt(0);
        if (t.Phone.Length > 0) _q.Send(t.Phone, x);
    }

    // ---------- the clock ----------
    /// <summary>Starts a new day at the hour set for it: yesterday's open tickets are closed and numbers start again.</summary>
    public bool Roll(double now)
    {
        var d = DayOf(now); if (d == B.Day) return false;
        if (B.Day.Length > 0)
        {
            foreach (var t in Tk.Where(Active).ToList()) { t.St = t.St == "wait" || t.St == "hold" ? "left" : "done"; t.Te = now; t.C = null; _q.PutTicket(B.Id, t); }
            foreach (var c in B.Cn) { c.Cur = null; c.Open = false; c.Pause = false; c.Uid = null; }
            Log("sys", "Day opened");
        }
        if (B.Day.Length > 0 && B.Set.WarnTo.Length > 0 && (B.Set.Report == "daily" || B.Set.Report == "weekly" && DateOnly.Parse(d).DayOfWeek == DayOfWeek.Monday) && string.CompareOrdinal(d, B.Day) > 0)
            _q.MailReport(this, B.Set.Report == "weekly" ? DateOnly.Parse(d).AddDays(-7).ToString("yyyy-MM-dd") : B.Day, DateOnly.Parse(d).AddDays(-1).ToString("yyyy-MM-dd"));
        B.Day = d; B.Prio = 0; B.Occ = 0; B.Calls.Clear(); Tk = _q.Tickets(B.Id, d, d);
        // Normally empty; after the PC's clock was put back, numbers of that day go on where they were.
        B.Seq = Tk.Where(t => t.No.Length > 3 && int.TryParse(t.No.TrimStart("ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray()), out _)).GroupBy(t => B.Svc.Where(v => t.No.StartsWith(v.P)).OrderByDescending(v => v.P.Length).FirstOrDefault()?.P ?? "").Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.Max(t => int.TryParse(t.No[g.Key.Length..], out var n) ? n : 0));
        Ap = _q.Appts(B.Id, now - 1440, now + 400 * 1440); Past = _q.PastDays(this);
        Save(); _q.Purge(this); return true;
    }
    public void Tick(double now)
    {
        if (Roll(now)) return;
        foreach (var a in Ap.Where(a => a.St == "booked" && now > a.T + 20).ToList()) { a.St = "missed"; _q.PutAppt(a); Rev++; }
        if (B.Set.Remind > 0) foreach (var a in Ap.Where(a => a.St == "booked" && !a.Told && a.T > now + 10 && a.T - now <= B.Set.Remind * 60).ToList()) { a.Told = true; _q.PutAppt(a); if (a.T - now > B.Set.Remind * 60 - 90) TellAp(a, 1); }
        Warn(now);
        var w = Tk.Where(t => t.St == "wait" && !t.Soon && now - t.T0 > 1).ToList(); if (w.Count == 0) return;
        var f = Forecast(now);
        foreach (var t in w) if (f.Ahead.GetValueOrDefault(t.Id) < 2 && f.Eta.GetValueOrDefault(t.Id) is < 4) { t.Soon = true; Tell(t, "soon"); Save(t); }
    }

    // ---------- warnings to managers ----------
    readonly Dictionary<string, double> _warned = new();
    void Once(string k, double now, string text) { if (_warned.TryGetValue(k, out var t) && now - t < 30) return; _warned[k] = now; Log("sys", "Managers warned"); _q.PutBranch(B); Rev++; _q.WarnManagers(this, k, text); }
    void Warn(double now)
    {
        var s = B.Set; if (s.WarnTo.Length == 0) return; var w = Tk.Where(t => t.St == "wait").ToList(); if (w.Count == 0) return;
        if (s.WarnWait > 0 && w.OrderBy(t => t.Tq).First() is var o && now - o.Tq >= s.WarnWait) Once("wait", now, new[] { $"{o.No} has waited {now - o.Tq:0} minutes. {w.Count} are waiting.", $"انتظرت التذكرة {o.No} مدة {now - o.Tq:0} دقيقة. عدد المنتظرين {w.Count}.", $"{o.No} 已等待 {now - o.Tq:0} 分钟，共 {w.Count} 人等待。" }[L(s.ReportLang)]);
        if (s.WarnEmpty && w.Where(t => now - t.Tq > 5).FirstOrDefault(t => !B.Cn.Any(c => c.Open && Can(c, t))) is { } n && B.Svc.FirstOrDefault(v => v.Id == n.S) is { } sv) Once("empty" + n.S, now, new[] { $"No open counter for {sv.N[0]}, and visitors are waiting.", $"لا يوجد شباك مفتوح لخدمة {Pick(sv.N, 1)} وهناك زوار ينتظرون.", $"{Pick(sv.N, 2)} 没有开放的窗口，但有访客在等待。" }[L(s.ReportLang)]);
    }
    void WarnLow(QTicket t) { var s = B.Set; if (s.WarnRate && s.WarnTo.Length > 0) _q.WarnManagers(this, "rating", new[] { $"{t.No} gave {t.Rate} out of 5. {t.Comment}", $"قيّمت التذكرة {t.No} الزيارة بـ {t.Rate} من 5. {t.Comment}", $"{t.No} 评分 {t.Rate}/5。{t.Comment}" }[L(s.ReportLang)]); }

    // ---------- booking ----------
    /// <summary>The times of a day for a service: minutes, how many places are left.</summary>
    public List<(double T, int Free)> Slots(int s, DateOnly d, double now)
    {
        var v = Svc(s); var l = new List<(double, int)>(); if (ParseHours(B.Hours[(int)d.DayOfWeek]) is not { } h) return l;
        for (int m = h.from; m + Math.Min(B.Set.Slot, 15) <= h.to; m += B.Set.Slot)
        { var t = Utc(d.ToDateTime(TimeOnly.MinValue).AddMinutes(m)); var n = Ap.Count(a => a.S == s && Math.Abs(a.T - t) < .5 && a.St is ("booked" or "here")); l.Add((t, t < now ? 0 : Math.Max(0, v.Cap - n))); }
        return l;
    }
    public QAppt Book(int s, double t, string name, string phone, string mode, string lang, string by)
    {
        var now = Now; Roll(now); if (name.Length == 0) throw new QStop("Type a name."); var v = Svc(s); if (!v.On) throw new QStop("That service is closed.");
        if (t > now + 370 * 1440) throw new QStop("Choose a day within a year.");
        var day = DateOnly.FromDateTime(Local(t)); var sl = Slots(s, day, now).FirstOrDefault(x => Math.Abs(x.T - t) < .5);
        if (sl.T == 0 || sl.Free <= 0) throw new QStop("That time is no longer free.");
        string code; do code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); while (Ap.Any(a => a.Code == code && a.St == "booked"));
        var ap = new QAppt { Id = _q.NextTicket(), Branch = B.Id, S = s, T = sl.T, Name = name, Phone = phone, Mode = mode is "video" or "back" ? mode : "here", Lang = lang is "ar" or "zh" ? lang : "en", Code = code, By = by, Key = Queue.Rand(16) };
        Ap.Add(ap); _q.PutAppt(ap); Rev++; TellAp(ap, 0); return ap;
    }
    static readonly string[][] ApText = {
        new[] { "{branch}: booked for {when}. Check-in code {code}. Change it: {link}", "{branch}: تم الحجز {when}. رمز الوصول {code}. للتغيير: {link}", "{branch}：已预约 {when}，签到码 {code}。更改：{link}" },
        new[] { "{branch}: reminder of your appointment on {when}. Code {code}. Change it: {link}", "{branch}: تذكير بموعدك في {when}. الرمز {code}. للتغيير: {link}", "{branch}：提醒您的预约 {when}，签到码 {code}。更改：{link}" },
        new[] { "{branch}: your appointment on {when} is cancelled.", "{branch}: أُلغي موعدك في {when}.", "{branch}：您 {when} 的预约已取消。" } };
    void TellAp(QAppt a, int k)
    {
        if (a.Phone.Length == 0) return; int l = L(a.Lang);
        _q.Send(a.Phone, ApText[k][l].Replace("{branch}", Pick(B.N, l)).Replace("{when}", Local(a.T).ToString("yyyy-MM-dd HH:mm")).Replace("{code}", a.Code).Replace("{link}", $"{_q.Public}/q/{B.Code}/a/{a.Key}"));
    }
    public void Unbook(QAppt a, bool tell) { if (a.St is not ("booked" or "missed")) throw new QStop("That appointment is not open any more."); a.St = "cancel"; _q.PutAppt(a); Rev++; if (tell && a.T > Now) TellAp(a, 2); }
    public void Move(QAppt a, double t)
    {
        var now = Now; if (a.St is not ("booked" or "missed")) throw new QStop("That appointment is not open any more.");
        var sl = Slots(a.S, DateOnly.FromDateTime(Local(t)), now).FirstOrDefault(x => Math.Abs(x.T - t) < .5); if (sl.T == 0 || sl.Free <= 0) throw new QStop("That time is no longer free.");
        a.T = sl.T; a.St = "booked"; a.Told = false; _q.PutAppt(a); Rev++; TellAp(a, 0);
    }
    // ---------- numbers ----------
    public static object StatsOf(IEnumerable<QTicket> tk, double now, double sla)
    {
        var all = tk.ToList(); var d = all.Where(t => t.W1 != null).ToList(); var w = all.Where(t => t.St == "wait").ToList();
        var sv = all.SelectMany(t => t.Hist).Where(h => h.Te > h.Ts && h.Ts > 0).ToList(); var r = all.Where(t => t.Rate > 0).ToList(); var e = d.Where(t => t.Eta0 != null && t.Back == 0).ToList();
        static double A(IEnumerable<double> x) { var l = x.ToList(); return l.Count == 0 ? 0 : l.Average(); }
        return new { all = all.Count, wait = w.Count, @long = w.Count == 0 ? 0 : w.Max(t => now - t.Tq), avgW = A(d.Select(t => t.W1!.Value)), avgS = A(sv.Select(h => h.Te - h.Ts)), sla = d.Count == 0 ? 100 : 100.0 * d.Count(t => t.W1 <= sla) / d.Count,
            called = d.Count, done = all.Count(t => t.St == "done"), left = all.Count(t => t.St == "left"), nos = all.Count(t => t.St == "noshow"), csat = A(r.Select(t => (double)t.Rate)), rn = r.Count, err = A(e.Select(t => Math.Abs(t.Eta0!.Value - t.W1!.Value))), en = e.Count,
            inside = all.Where(t => Active(t) && t.Mode == "here").Sum(t => t.Grp) };
    }
    public int[] Bins(IEnumerable<QTicket> tk) { var a = new int[48]; foreach (var t in tk) { var l = Local(t.T0); a[(l.Hour * 60 + l.Minute) / 30]++; } return a; }
    public object Report(string from, string to)
    {
        var now = Now; var tk = _q.Tickets(B.Id, from, to); var sla = B.Rules.Sla;
        static double? A(IEnumerable<double> x) { var l = x.ToList(); return l.Count == 0 ? null : Math.Round(l.Average(), 1); }
        var hist = tk.SelectMany(t => t.Hist.Select(h => (t, h))).Where(x => x.h.Ts > 0 && x.h.Te > x.h.Ts).ToList();
        var wait = Enumerable.Range(0, 48).Select(i => A(tk.Where(t => t.W1 != null && Bin(t) == i).Select(t => t.W1!.Value))).ToArray();
        int Bin(QTicket t) { var l = Local(t.T0); return (l.Hour * 60 + l.Minute) / 30; }
        return new
        {
            from, to, sla, stats = StatsOf(tk, now, sla), wait, bins = Bins(tk),
            days = tk.GroupBy(t => t.Day).OrderBy(g => g.Key).Select(g => new { d = g.Key, n = g.Count(), a = Bins(g), w = A(g.Where(t => t.W1 != null).Select(t => t.W1!.Value)) }),
            services = B.Svc.Select(s => { var h = hist.Where(x => x.h.S == s.Id).Select(x => x.h).ToList(); return new { s = s.Id, n = h.Count, w = A(h.Select(x => x.Tc - x.Tq)), t = A(h.Select(x => x.Te - x.Ts)), ok = h.Count == 0 ? (double?)null : 100.0 * h.Count(x => x.Tc - x.Tq <= sla) / h.Count }; }),
            staff = hist.GroupBy(x => x.h.Who).OrderByDescending(g => g.Count()).Select(g => new { who = g.Key, n = g.Count(), t = A(g.Select(x => x.h.Te - x.h.Ts)), busy = Math.Round(g.Sum(x => x.h.Te - x.h.Ts)), r = A(g.Where(x => x.t.Rate > 0).Select(x => (double)x.t.Rate)) }),
            channels = tk.GroupBy(t => t.Ch).ToDictionary(g => g.Key, g => g.Count()), rates = Enumerable.Range(1, 5).Select(i => tk.Count(t => t.Rate == i)),
            outcomes = B.Set.Outcomes.Select((n, i) => new { n, k = hist.Count(x => x.h.Out == i) }), again = tk.Count(t => t.Past > 0), withPhone = tk.Count(t => t.Past > 0 || t.Phone.Length > 0),
            comments = tk.Where(t => t.Comment.Length > 0).OrderByDescending(t => t.T0).Take(50).Select(t => new { t.No, t.Day, t.Rate, x = t.Comment }),
        };
    }
    static string Csv(string s) => (s.Length > 0 && "=+-@\t".Contains(s[0]) ? "'" + s : s) is var x && x.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x;
    public string CsvOf(string from, string to)
    {
        var sb = new StringBuilder("\ufeffday,ticket,service,channel,priority,joined,first_called,wait_min,service_min,finished,status,staff,rating,comment\r\n"); string H(double t) => Local(t).ToString("HH:mm");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var t in _q.Tickets(B.Id, from, to))
            sb.Append(string.Join(",", new[] { t.Day, t.No, B.Svc.FirstOrDefault(s => s.Id == t.S)?.N[0] ?? "", t.Ch, t.Cls, H(t.T0), t.W1 is { } w ? H(t.T0 + w) : "", t.W1?.ToString("0.0", inv) ?? "", t.Hist.Count == 0 ? "" : t.Hist.Sum(h => Math.Max(0, h.Te - h.Ts)).ToString("0.0", inv), t.Te is { } e ? H(e) : "", t.St,
                string.Join("; ", t.Hist.Select(h => h.Who).Distinct()), t.Rate > 0 ? t.Rate.ToString() : "", t.Comment }.Select(Csv))).Append("\r\n");
        return sb.ToString();
    }
}

/// <summary>All branches, their storage (queue.db beside the suite's own file) and the clock that keeps them going.</summary>
public class Queue : BackgroundService
{
    /// <summary>For the automated tests only (WALLPRO_QUEUE_TEST=1): minutes added to the clock.</summary>
    public static double Shift = Environment.GetEnvironmentVariable("WALLPRO_QUEUE_SHIFT") is { } sh && double.TryParse(sh, out var sv) ? sv : 0;
    public static bool Testing => Environment.GetEnvironmentVariable("WALLPRO_QUEUE_TEST") == "1";
    readonly string _cs; readonly ILogger<Queue> _log; readonly Webhooks _hooks; readonly Alerts _mail; readonly object _db = new();
    public readonly ConcurrentDictionary<string, QRoom> Rooms = new();
    public readonly ConcurrentDictionary<string, QDevice> Devices = new();
    public QGlobal G = new();
    long _last;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    readonly System.Threading.Channels.Channel<(string to, string text)> _out = System.Threading.Channels.Channel.CreateBounded<(string, string)>(new System.Threading.Channels.BoundedChannelOptions(2000) { FullMode = System.Threading.Channels.BoundedChannelFullMode.DropOldest });
    public readonly ConcurrentQueue<object> Sent = new();
    public string LanUrl = "";
    public Action<QTicket>? AfterVisit;

    public Queue(Store store, Webhooks hooks, Alerts mail, ILogger<Queue> log)
    {
        _log = log; _mail = mail; _hooks = hooks; _cs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(store.DataDir, "queue.db") }.ToString();
        using var c = Open();
        Exec(c, "PRAGMA journal_mode=WAL;");
        Exec(c, "CREATE TABLE IF NOT EXISTS docs(kind TEXT NOT NULL,id TEXT NOT NULL,json TEXT NOT NULL,PRIMARY KEY(kind,id));");
        Exec(c, "CREATE TABLE IF NOT EXISTS tickets(branch TEXT NOT NULL,id INTEGER NOT NULL,day TEXT NOT NULL,json TEXT NOT NULL,PRIMARY KEY(branch,id)); CREATE INDEX IF NOT EXISTS ix_tk ON tickets(branch,day);");
        Exec(c, "CREATE TABLE IF NOT EXISTS appts(branch TEXT NOT NULL,id INTEGER NOT NULL,t REAL NOT NULL,json TEXT NOT NULL,PRIMARY KEY(branch,id)); CREATE INDEX IF NOT EXISTS ix_ap ON appts(branch,t);");
        using (var cmd = c.CreateCommand()) { cmd.CommandText = "SELECT max(coalesce((SELECT max(id) FROM tickets),0),coalesce((SELECT max(id) FROM appts),0))"; _last = Convert.ToInt64(cmd.ExecuteScalar()); }
        foreach (var (kind, json) in Docs(c))
            switch (kind)
            {
                case "branch": var b = De<QBranch>(json); Rooms[b.Id] = new QRoom(this, b); break;
                case "device": var d = De<QDevice>(json); Devices[d.Id] = d; break;
                case "global": G = De<QGlobal>(json); break;
            }
        foreach (var r in Rooms.Values) { var now = QRoom.Now; r.Tk = Tickets(r.B.Id, r.B.Day, r.B.Day); r.Ap = Appts(r.B.Id, now - 1440, now + 400 * 1440); r.Past = PastDays(r); }
        try { LanUrl = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a.Address))?.Address.ToString() ?? ""; } catch { }
    }
    static T De<T>(string j) => JsonSerializer.Deserialize<T>(j, Json.Opts)!;
    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }
    static void Exec(SqliteConnection c, string s) { using var m = c.CreateCommand(); m.CommandText = s; m.ExecuteNonQuery(); }
    static List<(string, string)> Docs(SqliteConnection c) { var l = new List<(string, string)>(); using var m = c.CreateCommand(); m.CommandText = "SELECT kind,json FROM docs"; using var r = m.ExecuteReader(); while (r.Read()) l.Add((r.GetString(0), r.GetString(1))); return l; }
    void Run(string sql, params (string, object)[] ps) { lock (_db) { using var c = Open(); using var m = c.CreateCommand(); m.CommandText = "PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000; " + sql; foreach (var (k, v) in ps) m.Parameters.AddWithValue(k, v); m.ExecuteNonQuery(); } }
    void PutDoc(string kind, string id, object o) => Run("INSERT INTO docs VALUES($k,$i,$j) ON CONFLICT(kind,id) DO UPDATE SET json=excluded.json", ("$k", kind), ("$i", id), ("$j", JsonSerializer.Serialize(o, Json.Opts)));
    public void PutBranch(QBranch b) => PutDoc("branch", b.Id, b);
    public void PutDevice(QDevice d) { Devices[d.Id] = d; PutDoc("device", d.Id, d); }
    public void PutGlobal() => PutDoc("global", "main", G);
    public void DropDevice(string id) { Devices.TryRemove(id, out _); Run("DELETE FROM docs WHERE kind='device' AND id=$i", ("$i", id)); }
    public void DropBranch(string id)
    {
        Rooms.TryRemove(id, out _); foreach (var d in Devices.Values.Where(d => d.Branch == id).ToList()) DropDevice(d.Id);
        Run("DELETE FROM docs WHERE kind='branch' AND id=$i; DELETE FROM tickets WHERE branch=$i; DELETE FROM appts WHERE branch=$i", ("$i", id));
    }
    public void PutTicket(string b, QTicket t) => Run("INSERT INTO tickets VALUES($b,$i,$d,$j) ON CONFLICT(branch,id) DO UPDATE SET json=excluded.json,day=excluded.day", ("$b", b), ("$i", t.Id), ("$d", t.Day), ("$j", JsonSerializer.Serialize(t, Json.Opts)));
    public void PutAppt(QAppt a) => Run("INSERT INTO appts VALUES($b,$i,$t,$j) ON CONFLICT(branch,id) DO UPDATE SET json=excluded.json,t=excluded.t", ("$b", a.Branch), ("$i", a.Id), ("$t", a.T), ("$j", JsonSerializer.Serialize(a, Json.Opts)));
    public long NextTicket() => Interlocked.Increment(ref _last);
    List<T> Read<T>(string sql, params (string, object)[] ps) { var l = new List<T>(); using var c = Open(); using var m = c.CreateCommand(); m.CommandText = sql; foreach (var (k, v) in ps) m.Parameters.AddWithValue(k, v); using var r = m.ExecuteReader(); while (r.Read()) l.Add(De<T>(r.GetString(0))); return l; }
    public List<QTicket> Tickets(string b, string from, string to) => Read<QTicket>("SELECT json FROM tickets WHERE branch=$b AND day>=$f AND day<=$t ORDER BY id", ("$b", b), ("$f", from), ("$t", to));
    public List<QAppt> Appts(string b, double from, double to) => Read<QAppt>("SELECT json FROM appts WHERE branch=$b AND t>=$f AND t<=$t ORDER BY t", ("$b", b), ("$f", from), ("$t", to));
    /// <summary>Visitors per half hour of the last four weeks, for the staff planner.</summary>
    public List<object> PastDays(QRoom r)
    {
        if (r.B.Day.Length == 0) return new(); var d = DateOnly.Parse(r.B.Day);
        return Tickets(r.B.Id, d.AddDays(-28).ToString("yyyy-MM-dd"), d.AddDays(-1).ToString("yyyy-MM-dd")).GroupBy(t => t.Day).OrderBy(g => g.Key).Select(g => (object)new { d = g.Key, wd = (int)DateOnly.Parse(g.Key).DayOfWeek, a = r.Bins(g) }).ToList();
    }
    /// <summary>Takes names, numbers, notes and messages off tickets and bookings older than the days set for the branch.</summary>
    public void Purge(QRoom r)
    {
        var day = DateOnly.Parse(r.B.Day).AddDays(-Math.Max(1, r.B.Set.KeepDays)); var n = 0;
        foreach (var t in Read<QTicket>("SELECT json FROM tickets WHERE branch=$b AND day<$d AND (json NOT LIKE '%\"name\":\"\",\"phone\":\"\"%' OR json NOT LIKE '%\"msg\":[]%' OR json NOT LIKE '%\"note\":\"\"%' OR json NOT LIKE '%\"ans\":[]%')", ("$b", r.B.Id), ("$d", day.ToString("yyyy-MM-dd"))))
        { t.Name = t.Phone = t.Note = ""; t.Msg.Clear(); t.Ans.Clear(); PutTicket(r.B.Id, t); n++; }
        foreach (var a in Appts(r.B.Id, 0, r.Utc(day.ToDateTime(TimeOnly.MinValue))).Where(a => a.Name.Length > 0 || a.Phone.Length > 0)) { a.Name = a.Phone = ""; PutAppt(a); n++; }
        if (n > 0) _log.LogInformation("Queue Pro: personal details removed from {n} old records of {b}", n, r.B.N[0]);
    }
    /// <summary>Earlier days with a ticket for this phone number.</summary>
    public int Visits(string b, string phone, string day)
    {
        using var c = Open(); using var m = c.CreateCommand(); m.CommandText = "SELECT count(DISTINCT day) FROM tickets WHERE branch=$b AND day<$d AND day>=$f AND instr(json,$p)>0";
        m.Parameters.AddWithValue("$b", b); m.Parameters.AddWithValue("$d", day); m.Parameters.AddWithValue("$f", DateOnly.Parse(day).AddDays(-120).ToString("yyyy-MM-dd")); m.Parameters.AddWithValue("$p", "\"phone\":" + JsonSerializer.Serialize(phone, Json.Opts)); return Convert.ToInt32(m.ExecuteScalar());
    }
    static (List<string> mails, List<string> phones) To(string s) { var l = s.Split(new[] { ',', ';', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); return (l.Where(x => x.Contains('@')).Take(20).ToList(), l.Where(x => !x.Contains('@') && x.Count(char.IsAsciiDigit) >= 6).Take(20).ToList()); }
    public readonly ConcurrentQueue<object> Warned = new();
    public void WarnManagers(QRoom r, string kind, string text)
    {
        var (mails, phones) = To(r.B.Set.WarnTo); var name = r.B.N[0]; Warned.Enqueue(new { at = DateTime.UtcNow, branch = r.B.Id, kind, text }); while (Warned.Count > 50) Warned.TryDequeue(out _);
        foreach (var p in phones) Send(p, name + ": " + text);
        if (mails.Count > 0) _ = Task.Run(async () => { try { await _mail.Mail(mails, "Queue Pro, " + name, text, sender: "Hipersign Queue Pro"); } catch (Exception e) { _log.LogWarning(e, "Queue Pro warning mail"); } });
        try { _hooks.Fire("queue.warning", new { branch = name, branchId = r.B.Id, kind, text }); } catch { }
    }
    public void MailReport(QRoom r, string from, string to)
    {
        var (mails, _) = To(r.B.Set.WarnTo); if (mails.Count == 0) return; var l = QRoom.L(r.B.Set.ReportLang);
        var j = JsonSerializer.SerializeToElement(QRoom.StatsOf(Tickets(r.B.Id, from, to), QRoom.Now, r.B.Rules.Sla), Json.Opts); double D(string k) => j.GetProperty(k).GetDouble(); var span = from == to ? from : from + " – " + to; var csv = Encoding.UTF8.GetBytes(r.CsvOf(from, to));
        var txt = new[] { $"{QRoom.Pick(r.B.N, l)}, {span}\n\nVisitors: {D("all"):0}\nServed: {D("done"):0}\nAverage wait: {D("avgW"):0.0} min\nAverage service: {D("avgS"):0.0} min\nCalled within {r.B.Rules.Sla:0} min: {D("sla"):0}%\nLeft or did not come: {D("left") + D("nos"):0}\nRating: {(D("rn") > 0 ? D("csat").ToString("0.0") : "–")}",
            $"{QRoom.Pick(r.B.N, l)}، {span}\n\nالزوار: {D("all"):0}\nتمت خدمتهم: {D("done"):0}\nمتوسط الانتظار: {D("avgW"):0.0} دقيقة\nمتوسط الخدمة: {D("avgS"):0.0} دقيقة\nنودي خلال {r.B.Rules.Sla:0} دقيقة: {D("sla"):0}%\nغادروا أو لم يحضروا: {D("left") + D("nos"):0}\nالتقييم: {(D("rn") > 0 ? D("csat").ToString("0.0") : "–")}",
            $"{QRoom.Pick(r.B.N, l)}，{span}\n\n访客：{D("all"):0}\n已办理：{D("done"):0}\n平均等待：{D("avgW"):0.0} 分钟\n平均办理：{D("avgS"):0.0} 分钟\n{r.B.Rules.Sla:0} 分钟内叫号：{D("sla"):0}%\n离开或未到：{D("left") + D("nos"):0}\n评分：{(D("rn") > 0 ? D("csat").ToString("0.0") : "–")}" }[l];
        var name = r.B.N[0]; var code = r.B.Code; _ = Task.Run(async () => { try { await _mail.Mail(mails, $"Queue Pro, {name}: {span}", txt, new[] { ($"queue-{code}-{to}.csv", csv, "text/csv") }, "Hipersign Queue Pro"); } catch (Exception e) { _log.LogWarning(e, "Queue Pro report mail"); } });
    }
    public static string Rand(int n) { const string A = "abcdefghjkmnpqrstuvwxyz23456789"; return string.Concat(Enumerable.Range(0, n).Select(_ => A[RandomNumberGenerator.GetInt32(A.Length)])); }
    public static string Hash(string k) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(k)));
    public QRoom? ByCode(string code) => Rooms.Values.FirstOrDefault(r => string.Equals(r.B.Code, code, StringComparison.OrdinalIgnoreCase));
    public QDevice? DeviceOf(string? key) { if (string.IsNullOrEmpty(key)) return null; var h = Hash(key); return Devices.Values.FirstOrDefault(d => d.KeyHash == h); }
    /// <summary>The start of the address visitors' phones open.</summary>
    public string Base = "";
    public string Public => G.PublicUrl.Length > 0 ? G.PublicUrl.TrimEnd('/') : Base;
    public string LinkOf(QRoom r, QTicket t) => $"{Public}/q/{r.B.Code}/{t.Key}";
    public void Fire(string ev, QRoom r, QTicket t)
    {
        try { _hooks.Fire(ev, new { branch = r.B.N[0], branchId = r.B.Id, ticket = t.No, id = t.Id, service = r.B.Svc.FirstOrDefault(s => s.Id == t.S)?.N[0], counter = t.C is { } c ? r.Point(c, 0) : null, status = t.St, waitMin = t.W1 is { } w ? Math.Round(w, 1) : (double?)null, rating = t.Rate > 0 ? t.Rate : (int?)null }); } catch { }
    }
    // ---------- text messages through any gateway with a web address ----------
    public void Send(string to, string text) { if (G.SmsOn && G.SmsUrl.Length > 0) _out.Writer.TryWrite((to, text)); }
    public async Task<string> SendNow(string to, string text)
    {
        string res;
        try
        {
            string U(string s) => s.Replace("{to}", Uri.EscapeDataString(to)).Replace("{text}", Uri.EscapeDataString(text));
            static string J(string s) => JsonSerializer.Serialize(s)[1..^1];
            var json = G.SmsBody.TrimStart().StartsWith("{");
            using var q = new HttpRequestMessage(G.SmsBody.Length > 0 ? HttpMethod.Post : HttpMethod.Get, U(G.SmsUrl));
            if (G.SmsBody.Length > 0) q.Content = new StringContent(json ? G.SmsBody.Replace("{to}", J(to)).Replace("{text}", J(text)) : U(G.SmsBody), Encoding.UTF8, json ? "application/json" : "application/x-www-form-urlencoded");
            if (Secrets.Unprotect(G.SmsHeader) is { Length: > 0 } h && h.IndexOf(':') is > 0 and var i) q.Headers.TryAddWithoutValidation(h[..i].Trim(), h[(i + 1)..].Trim());
            using var r = await Http.SendAsync(q); res = r.IsSuccessStatusCode ? "ok" : $"The gateway answered {(int)r.StatusCode}.";
        }
        catch (Exception e) { res = "Could not reach the gateway: " + (e is TaskCanceledException ? "no answer." : e.Message); }
        Sent.Enqueue(new { at = DateTime.UtcNow, to = to.Length > 4 ? "…" + to[^4..] : to, res }); while (Sent.Count > 30) Sent.TryDequeue(out _);
        return res;
    }
    // ---------- receipt printer (ESC/POS over the network): the kiosk draws the ticket, so every language prints ----------
    public static (string host, int port)? PrinterAddr(string s)
    {
        s = s.Trim(); int port = 9100; var i = s.LastIndexOf(':'); if (i > 0) { if (!int.TryParse(s[(i + 1)..], out port) || port is < 1 or > 65535) return null; s = s[..i]; }
        return Uri.CheckHostName(s) is UriHostNameType.Dns or UriHostNameType.IPv4 ? (s, port) : null;
    }
    public static async Task<string?> Print(string addr, int wBytes, byte[] bits)
    {
        if (PrinterAddr(addr) is not { } a) return "Type the printer's address, for example 192.168.1.50.";
        int h = bits.Length / wBytes; using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x1B, 0x40, 0x1B, 0x61, 1 });
        for (int y = 0; y < h; y += 200) { int n = Math.Min(200, h - y); ms.Write(new byte[] { 0x1D, 0x76, 0x30, 0, (byte)(wBytes & 255), (byte)(wBytes >> 8), (byte)(n & 255), (byte)(n >> 8) }); ms.Write(bits, y * wBytes, n * wBytes); }
        ms.Write(new byte[] { 0x1B, 0x64, 4, 0x1D, 0x56, 66, 0 });
        try
        {
            using var c = new TcpClient(); using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6)); await c.ConnectAsync(a.host, a.port, cts.Token);
            var s = c.GetStream(); await s.WriteAsync(ms.ToArray(), cts.Token); await s.FlushAsync(cts.Token); c.Client.Shutdown(SocketShutdown.Send); return null;
        }
        catch { return "The printer did not answer. Check its power, paper and address."; }
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var sender = Task.Run(async () => { try { await foreach (var (to, text) in _out.Reader.ReadAllAsync(stop)) await SendNow(to, text); } catch (OperationCanceledException) { } }, stop);
        while (!stop.IsCancellationRequested)
        {
            foreach (var r in Rooms.Values) try { lock (r.Lock) r.Tick(QRoom.Now); } catch (Exception e) { _log.LogError(e, "Queue Pro clock, {b}", r.B.Id); }
            try { await Task.Delay(Testing ? 500 : 4000, stop); } catch (OperationCanceledException) { }
        }
        try { await sender; } catch { }
    }
}
