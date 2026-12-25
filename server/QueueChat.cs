using System.Collections.Concurrent;
using System.Text.Json;

namespace WallPro;

/// <summary>25 Dec 2026: joining the queue by chat (WhatsApp or SMS through any gateway that posts incoming messages to a web
/// address: the Meta Cloud API, Twilio and most local providers). Fixed rules, no outside AI: a number or plain words choose.</summary>
public class QueueChat
{
    readonly Queue _q; readonly Licence _lic;
    class Talk { public string Branch = ""; public long Ticket; public DateTime At = DateTime.UtcNow; public string Lang = "en"; public List<string> Choices = new(); }
    readonly ConcurrentDictionary<string, Talk> _talks = new();
    public QueueChat(Queue q, Licence lic) { _q = q; _lic = lic; }

    static readonly Dictionary<string, string[]> W = new()
    {
        ["branch"] = new[] { "Hello! Which branch? Reply with its number.", "مرحبًا! أي فرع؟ أجب برقمه.", "您好！请选择网点，回复编号。" },
        ["svc"] = new[] { "What do you need at {b}? Reply with a number, or just write it.", "ماذا تحتاج في {b}؟ أجب برقم أو اكتب طلبك.", "您要在{b}办理什么？回复编号或直接输入。" },
        ["wait"] = new[] { "{n} waiting", "{n} في الانتظار", "{n} 人等待" }, ["min"] = new[] { "about {n} min", "نحو {n} دقيقة", "约 {n} 分钟" },
        ["st"] = new[] { "{no}: {a} ahead of you, about {e} min.", "{no}: أمامك {a}، نحو {e} دقيقة.", "{no}：前面 {a} 位，约 {e} 分钟。" }, ["stno"] = new[] { "{no}: {a} ahead of you.", "{no}: أمامك {a}.", "{no}：前面 {a} 位。" },
        ["go"] = new[] { "{no}: please go to {p}.", "{no}: تفضل إلى {p}.", "{no}：请前往{p}。" }, ["hold"] = new[] { "{no}: please wait nearby.", "{no}: يرجى الانتظار بالقرب.", "{no}：请在附近等候。" },
        ["menu"] = new[] { "Reply 1 for your place in the queue, 2 for more time, 3 to leave the queue.", "أجب 1 لمعرفة دورك، 2 لوقت إضافي، 3 لمغادرة الطابور.", "回复 1 查看排队进度，2 需要更多时间，3 离开排队。" },
        ["left"] = new[] { "You left the queue. Write again any time.", "غادرت الطابور. راسلنا في أي وقت.", "您已离开排队，可随时再发消息。" }, ["late"] = new[] { "You moved back a little. You keep your ticket.", "تراجع دورك قليلًا وتحتفظ بتذكرتك.", "您的位置稍微后移，票号保留。" },
        ["closed"] = new[] { "{b} is closed now.", "{b} مغلق الآن.", "{b}目前已停止营业。" }, ["none"] = new[] { "Joining by message is not available right now.", "الانضمام بالرسائل غير متاح الآن.", "目前无法通过消息取号。" }, ["rate"] = new[] { "Thank you for your visit. How was it? Reply 1 (bad) to 5 (very good).", "شكرًا لزيارتك. كيف كانت؟ أجب من 1 (سيئة) إلى 5 (ممتازة).", "感谢光临。请回复 1（差）至 5（很好）评分。" }, ["thanks"] = new[] { "Thank you for telling us.", "شكرًا لإخبارنا.", "感谢您的反馈。" },
    };
    static readonly string[][] Late = { new[] { "2", "more time", "late", "وقت", "时间", "晚" }, new[] { "3", "leave", "cancel", "stop", "مغادرة", "إلغاء", "离开", "取消" } };
    static string LangOf(string s, string old) => s.Any(c => c is >= '\u0600' and <= '\u06FF') ? "ar" : s.Any(c => c is >= '\u4E00' and <= '\u9FFF') ? "zh" : s.Any(char.IsAsciiLetter) ? "en" : old;
    static QSvc? Match(IEnumerable<QSvc> l, string text)
    {
        text = text.ToLowerInvariant(); QSvc? best = null; int m = 0;
        foreach (var s in l) { int k = 0; foreach (var w in (string.Join(' ', s.N) + " " + s.Kw).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)) if (w.Length > 1 && w is not ("and" or "the" or "في" or "من") && (text.Contains(w) || w.Length > 4 && text.Contains(w[..4]))) k += w.Length; if (k > m) { m = k; best = s; } }
        return best;
    }

    /// <summary>One incoming message and the answer to it (null: nothing to say).</summary>
    public string? Answer(string from, string text)
    {
        text = text.Trim(); if (text.Length > 300) text = text[..300]; if (text.Length == 0) return null;
        if (_talks.Count > 5000) foreach (var k in _talks.Where(x => DateTime.UtcNow - x.Value.At > TimeSpan.FromHours(16)).Select(x => x.Key).ToList()) _talks.TryRemove(k, out _);
        var t = _talks.GetOrAdd(from, _ => new Talk()); lock (t)
        {
            t.At = DateTime.UtcNow; t.Lang = LangOf(text, t.Lang); int l = QRoom.L(t.Lang); string X(string k, params (string, string)[] v) => v.Aggregate(W[k][l], (s, x) => s.Replace("{" + x.Item1 + "}", x.Item2));
            var open = _q.Rooms.Values.Where(r => r.B.Set.PhoneJoin && r.B.Set.Near == 0).OrderBy(r => r.B.N[0]).ToList(); if (_lic.Locked("queue") || open.Count == 0) return X("none");
            int.TryParse(text, out var n);
            if (t.Branch.Length > 0 && !_q.Rooms.ContainsKey(t.Branch)) { t.Branch = ""; t.Ticket = 0; }
            if (t.Ticket != 0 && _q.Rooms.TryGetValue(t.Branch, out var cur)) lock (cur.Lock)
                {
                    var k = cur.Tk.FirstOrDefault(z => z.Id == t.Ticket); if (k == null) t.Ticket = 0;
                    else if (k.St == "done" && k.Rate == 0 && n is >= 1 and <= 5) { cur.Rate(k, n, ""); t.Ticket = 0; return X("thanks"); }
                    else if (k.St is "done" or "left" or "noshow") t.Ticket = 0;
                    else
                    {
                        var low = text.ToLowerInvariant(); bool Is(int i) => n == i + 2 || Late[i].Skip(1).Any(low.Contains);
                        try { if (k.St == "wait" && Is(1)) { cur.Leave(k, "chat"); t.Ticket = 0; return X("left"); } if (k.St == "wait" && Is(0)) { cur.Late(k); return X("late") + "\n" + Status(cur, k, X, l); } } catch (QStop) { }
                        return Status(cur, k, X, l) + "\n" + X("menu");
                    }
                }
            if (t.Branch.Length == 0)
            {
                if (open.Count == 1) t.Branch = open[0].B.Id;
                else if (n >= 1 && n <= t.Choices.Count && open.Any(r => r.B.Id == t.Choices[n - 1])) { t.Branch = t.Choices[n - 1]; text = ""; n = 0; }
                else if (open.FirstOrDefault(r => r.B.N.Any(x => x.Length > 2 && text.Contains(x, StringComparison.OrdinalIgnoreCase))) is { } nm) { t.Branch = nm.B.Id; }
                else { open = open.Take(20).ToList(); t.Choices = open.Select(r => r.B.Id).ToList(); return X("branch") + "\n" + string.Join("\n", open.Select((r, i) => $"{i + 1}. {QRoom.Pick(r.B.N, l)}")); }
                t.Choices = new();
            }
            var r = _q.Rooms[t.Branch]; lock (r.Lock)
            {
                var name = QRoom.Pick(r.B.N, l); if (!r.OpenNow(QRoom.Now)) { t.Branch = ""; return X("closed", ("b", name)); }
                var svc = r.B.Svc.Where(s => s.On).ToList(); var pick = n >= 1 && n <= t.Choices.Count ? svc.FirstOrDefault(s => s.Id.ToString() == t.Choices[n - 1]) : text.Length > 0 ? Match(svc, text) : null;
                if (pick == null)
                {
                    t.Choices = svc.Select(s => s.Id.ToString()).ToList(); var f = r.Forecast(QRoom.Now).New;
                    return X("svc", ("b", name)) + "\n" + string.Join("\n", svc.Select((s, i) => $"{i + 1}. {QRoom.Pick(s.N, l)} ({X("wait", ("n", r.Tk.Count(z => z.St == "wait" && z.S == s.Id).ToString()))}{(f.GetValueOrDefault(s.Id) is { } e ? ", " + X("min", ("n", Math.Max(1, Math.Round(e)).ToString("0"))) : "")})"));
                }
                try { var k = r.Join(pick.Id, "chat", phone: from, lang: t.Lang, quiet: true); t.Ticket = k.Id; t.Choices = new(); return Status(r, k, X, l) + "\n" + _q.LinkOf(r, k) + "\n" + X("menu"); }
                catch (QStop) { return X("none"); }
            }
        }
    }
    /// <summary>After the visit: asks a chat visitor for a rating.</summary>
    public string? AfterVisit(QTicket k) => k.Ch == "chat" && k.Rate == 0 && k.Phone.Length > 0 ? W["rate"][QRoom.L(k.Lang)] : null;
    static string Status(QRoom r, QTicket k, Func<string, (string, string)[], string> X, int l)
    {
        if (k.St is "called" or "serving") return X("go", new[] { ("no", k.No), ("p", r.Point(k.C ?? 0, l)) }); if (k.St == "hold") return X("hold", new[] { ("no", k.No) });
        var f = r.Forecast(QRoom.Now); var a = f.Ahead.GetValueOrDefault(k.Id).ToString(); return f.Eta.GetValueOrDefault(k.Id) is { } e ? X("st", new[] { ("no", k.No), ("a", a), ("e", Math.Max(1, Math.Round(e)).ToString("0")) }) : X("stno", new[] { ("no", k.No), ("a", a) });
    }

    /// <summary>The sender and text of an incoming message, from the shapes gateways use.</summary>
    public static List<(string from, string text)> Read(string body, string type)
    {
        var l = new List<(string, string)>(); static string P(string s) { s = new string(s.Where(c => char.IsAsciiDigit(c) || c == '+').ToArray()); return s.StartsWith('+') ? s : "+" + s; }
        if (type.Contains("form")) { var f = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(body); string G(params string[] k) => k.Select(x => f.TryGetValue(x, out var v) ? v.ToString() : "").FirstOrDefault(x => x.Length > 0) ?? ""; var fr = G("From", "from", "mobile", "sender"); if (fr.Length > 5) l.Add((P(fr), G("Body", "body", "text", "message"))); return l; }
        using var d = JsonDocument.Parse(body); var r = d.RootElement; static string S(JsonElement e, params string[] k) { foreach (var x in k) if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(x, out var v)) { if (v.ValueKind == JsonValueKind.String) return v.GetString()!; if (v.ValueKind == JsonValueKind.Number) return v.ToString(); if (v.ValueKind == JsonValueKind.Object && v.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String) return b.GetString()!; } return ""; }
        if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("entry", out var en) && en.ValueKind == JsonValueKind.Array)
        {   // Meta Cloud API
            foreach (var e in en.EnumerateArray()) if (e.TryGetProperty("changes", out var ch)) foreach (var c in ch.EnumerateArray()) if (c.TryGetProperty("value", out var v) && v.TryGetProperty("messages", out var ms)) foreach (var m in ms.EnumerateArray()) { var fr = S(m, "from"); if (fr.Length > 5) l.Add((P(fr), S(m, "text"))); }
            return l;
        }
        var f2 = S(r, "from", "From", "sender", "mobile"); if (f2.Length > 5) l.Add((P(f2), S(r, "text", "body", "Body", "message"))); return l;
    }
}
