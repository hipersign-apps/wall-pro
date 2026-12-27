using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>25 Dec 2026, Queue Pro: messages to visitors by SMS (any gateway with a web address), WhatsApp (Meta's Cloud
/// API) and e-mail (this server's mail settings), and the WhatsApp chat in which visitors join and ask for their place.</summary>
public class QueueSend
{
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    static string Meta => Environment.GetEnvironmentVariable("WALLPRO_WA_URL") ?? "https://graph.facebook.com/v21.0";   // tests use a mock
    readonly QueueDb _db; readonly Alerts _mail; readonly Store _store;
    public QSend Cfg; public readonly LinkedList<object> Recent = new();
    // people who wrote on WhatsApp: their number, language and branch, and when (Meta allows free text for 24 hours)
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string lang, string branch, DateTime at)> _chats = new();
    public QueueSend(QueueDb db, Alerts mail, Store store) { _db = db; _mail = mail; _store = store; Cfg = db.Docs<QSend>("send").FirstOrDefault() ?? new(); }
    public void Save() => _db.Put("send", "main", Cfg);

    /// <summary>The words visitors get, in their language: English, Arabic, Chinese.</summary>
    public static readonly Dictionary<string, string[]> W = new()
    {
        ["join"] = new[] { "{no}: {ahead} ahead of you, about {eta} min. {link}", "{no}: أمامك {ahead}، نحو {eta} دقيقة. {link}", "{no}：前面 {ahead} 位，约 {eta} 分钟。{link}" },
        ["join0"] = new[] { "{no}: {ahead} ahead of you. {link}", "{no}: أمامك {ahead}. {link}", "{no}：前面 {ahead} 位。{link}" }, ["status0"] = new[] { "{no}: {ahead} ahead of you.", "{no}: أمامك {ahead}.", "{no}：前面 {ahead} 位。" },
        ["soon"] = new[] { "{no}: almost your turn. Please come closer.", "{no}: اقترب دورك. يرجى الاقتراب.", "{no}：即将轮到您，请靠近等候区。" },
        ["call"] = new[] { "{no}: please go to {point}.", "{no}: يرجى التوجه إلى {point}.", "{no}：请前往{point}。" },
        ["book"] = new[] { "Booked: {service}, {day} {time}. Check-in code {code}. {link}", "تم الحجز: {service}، {day} {time}. رمز الوصول {code}. {link}", "已预约：{service}，{day} {time}。签到码 {code}。{link}" },
        ["remind"] = new[] { "Reminder: {service}, {day} {time}. Check-in code {code}. {link}", "تذكير: {service}، {day} {time}. رمز الوصول {code}. {link}", "提醒：{service}，{day} {time}。签到码 {code}。{link}" },
        ["hello"] = new[] { "Hello! What do you need today? Write it, or send a number:", "مرحبًا! ماذا تحتاج اليوم؟ اكتب طلبك أو أرسل رقمًا:", "您好！今天需要办理什么？请输入，或发送编号：" },
        ["menu"] = new[] { "Send \"status\" for your place, \"later\" for more time, or \"leave\" to leave the queue.", "أرسل \"دوري\" لمعرفة مكانك، أو \"لاحقًا\" لوقت إضافي، أو \"مغادرة\" لترك الطابور.", "发送“状态”查看排位，“稍后”申请延后，“离开”退出排队。" },
        ["sorry"] = new[] { "Sorry, I did not find that. Please choose:", "عذرًا، لم أجد ذلك. يرجى الاختيار:", "抱歉，未找到。请选择：" },
        ["left"] = new[] { "You left the queue.", "غادرت الطابور.", "您已离开队列。" },
        ["back"] = new[] { "You moved back a little. You keep your ticket {no}.", "تأخر دورك قليلًا. تذكرتك {no} محفوظة.", "您的位置稍微后移，号码 {no} 保留。" },
        ["status"] = new[] { "{no}: {ahead} ahead of you, about {eta} min.", "{no}: أمامك {ahead}، نحو {eta} دقيقة.", "{no}：前面 {ahead} 位，约 {eta} 分钟。" },
        ["closed"] = new[] { "We are closed now.", "نحن مغلقون الآن.", "我们现在已关闭。" },
    };
    static int Li(string l) => l == "ar" ? 1 : l == "zh" ? 2 : 0;
    public static string Text(QBranch b, string key, string lang, params (string, string)[] v)
    {
        if (v.Any(x => x is ("eta", "?")) && W.ContainsKey(key + "0") && !(b.Set.Tpl.TryGetValue(key, out var o0) && o0.Length > Li(lang) && o0[Li(lang)].Length > 0)) key += "0";   // no counter is open yet: say nothing about minutes
        var own = b.Set.Tpl.TryGetValue(key, out var o) && o.Length > Li(lang) && o[Li(lang)].Length > 0 ? o[Li(lang)] : W[key][Li(lang)];
        foreach (var (k, x) in v) own = own.Replace("{" + k + "}", x); return own.Trim();
    }
    public static (string, string)[] Vars(QueueRun r, QTicket t, string link)
    {
        var e = r.Eta(t); return new[] { ("no", t.No), ("ahead", r.Ahead(t).ToString()), ("eta", e == null ? "?" : Math.Max(1, Math.Round(e.Value)).ToString()), ("point", t.C is int c ? r.Point(c, t.Lang) : ""), ("link", link), ("service", QueueRun.L(r.B.Svc[t.S].N, t.Lang)) };
    }

    /// <summary>One message to one person, by the best way there is: the WhatsApp chat they opened, WhatsApp with an approved
    /// message, SMS, then e-mail. Runs in the background; what happened is listed under Setup → Messages.</summary>
    public void Send(string kind, string text, string lang, string phone, string email, string wa, string subject, string no, string[]? tplVars = null) => _ = Task.Run(async () =>
    {
        try
        {
            if (Cfg.WaOn && wa.Length > 0 && _chats.TryGetValue(wa, out var ch) && DateTime.UtcNow - ch.at < TimeSpan.FromHours(23.5)) { Done("WhatsApp", wa, no, await WaText(wa, text)); return; }
            var ph = Digits(phone.Length > 0 ? phone : wa); var tpl = kind switch { "join" => Cfg.WaTplJoin, "soon" => Cfg.WaTplSoon, "call" => Cfg.WaTplCall, _ => "" };
            if (Cfg.WaOn && ph.Length > 6 && tpl.Length > 0 && tplVars != null) { var r = await WaTemplate(ph, tpl, lang, tplVars); Done("WhatsApp", ph, no, r); if (r == null) return; }
            if (Cfg.SmsOn && ph.Length > 6) { string? r = null; for (var i = 0; i < 2; i++) { r = await Sms(phone.StartsWith("+") ? "+" + ph : ph, text); if (r == null) break; await Task.Delay(2000); } Done("SMS", ph, no, r); if (r == null) return; }
            if (Cfg.MailOn && email.Contains('@')) { var r = await _mail.Mail(new[] { email }, subject, text, null, subject); Done("E-mail", email, no, r.Contains("sent to") ? null : r); }
        }
        catch (Exception e) { Done("Message", phone + email, no, e.Message); }
    });
    public void Done(string way, string to, string no, string? error)
    {
        var hid = to.Length > 4 ? new string('•', Math.Min(6, to.Length - 3)) + to[^3..] : to;
        lock (Recent) { Recent.AddFirst(new { at = DateTime.UtcNow.ToString("o"), way, to = hid, no, ok = error == null, error }); while (Recent.Count > 60) Recent.RemoveLast(); }
    }
    static string Digits(string s) => new(s.Where(char.IsDigit).ToArray());
    static string Js(string s) => JsonSerializer.Serialize(s, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })[1..^1];

    public async Task<string?> Sms(string to, string text)
    {
        if (!Uri.TryCreate(Cfg.SmsUrl.Replace("{to}", Uri.EscapeDataString(to)).Replace("{text}", Uri.EscapeDataString(text)), UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) return "The gateway's web address is missing.";
        using var m = new HttpRequestMessage(Cfg.SmsMethod == "GET" ? HttpMethod.Get : HttpMethod.Post, u);
        if (Cfg.SmsMethod != "GET")
        {
            Func<string, string> f = Cfg.SmsType == "form" ? Uri.EscapeDataString : Js;
            m.Content = new StringContent(Cfg.SmsBody.Replace("{to}", f(to)).Replace("{text}", f(text)), Encoding.UTF8, Cfg.SmsType == "form" ? "application/x-www-form-urlencoded" : "application/json");
        }
        foreach (var line in (Secrets.Unprotect(Cfg.SmsHeaders) ?? "").Split('\n')) { var i = line.IndexOf(':'); if (i > 0) m.Headers.TryAddWithoutValidation(line[..i].Trim(), line[(i + 1)..].Trim()); }
        return await Go(m);
    }
    static async Task<string?> Go(HttpRequestMessage m)
    {
        try { using var r = await Http.SendAsync(m); if (r.IsSuccessStatusCode) return null; var b = await r.Content.ReadAsStringAsync(); return $"The service answered {(int)r.StatusCode}: {(b.Length > 160 ? b[..160] : b)}"; }
        catch (Exception e) { return e is TaskCanceledException ? "The service did not answer in time." : e.Message; }
    }
    HttpRequestMessage Wa(object body) => new(HttpMethod.Post, $"{Meta}/{Uri.EscapeDataString(Cfg.WaPhone)}/messages") { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", Secrets.Unprotect(Cfg.WaToken) ?? "") }, Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
    public Task<string?> WaText(string to, string text) => Go(Wa(new { messaging_product = "whatsapp", to, type = "text", text = new { body = text } }));
    Task<string?> WaTemplate(string to, string name, string lang, string[] v) => Go(Wa(new { messaging_product = "whatsapp", to, type = "template", template = new { name, language = new { code = lang == "zh" ? "zh_CN" : lang }, components = new[] { new { type = "body", parameters = v.Select(x => new { type = "text", text = x }) } } } }));

    /// <summary>Checks that Meta sent this (X-Hub-Signature-256 with the app secret).</summary>
    public bool Signed(byte[] body, string? sig)
    {
        var s = Secrets.Unprotect(Cfg.WaSecret); if (string.IsNullOrEmpty(s) || sig == null || !sig.StartsWith("sha256=")) return false;
        var want = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(s), body)).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(want), Encoding.ASCII.GetBytes(sig));
    }

    /// <summary>The service a person means, from their own words (same rules as core.js).</summary>
    public static int Match(QBranch b, string q)
    {
        q = q.ToLowerInvariant(); int best = -1, m = 0;
        for (var i = 0; i < b.Svc.Count; i++)
        {
            var s = b.Svc[i]; if (!s.On || s.Del) continue; var k = 0;
            foreach (var w in (string.Join(' ', s.N) + " " + s.Kw).ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                if (w.Length > 1 && w is not ("and" or "the" or "في" or "من") && (q.Contains(w) || (w.Length > 4 && q.Contains(w[..4])))) k += w.Length;
            if (k > m) { m = k; best = i; }
        }
        return best;
    }
    static string LangOf(string s, string was) => s.Any(c => c is >= '\u0600' and <= '\u06FF') ? "ar" : s.Any(c => c is >= '\u4E00' and <= '\u9FFF') ? "zh" : s.Any(char.IsAsciiLetter) ? "en" : was;

    /// <summary>One WhatsApp message from a visitor; returns the answer.</summary>
    public string Chat(string from, string name, string text, Func<string, QueueRun?> branch, Func<QTicket, string> link, Func<string?> locked, bool sms = false)
    {
        // 27 Dec 2026: sms = the visitor wrote a plain SMS (through the SMS company's incoming web address). The chat is kept
        // apart from WhatsApp chats; updates go out as for visitors who joined online (SMS, or an approved WhatsApp message).
        var key = sms ? "sms:" + from : from;
        _chats.TryGetValue(key, out var ch); var lang = LangOf(text, ch.lang ?? "en"); var r = branch(ch.branch ?? "") ?? branch(Cfg.WaBranch) ?? branch("");
        if (r == null) return Text(new QBranch(), "closed", lang);
        _chats[key] = (lang, r.B.Id, DateTime.UtcNow); var l = text.Trim().ToLowerInvariant(); bool Has(params string[] w) => w.Any(x => l.Contains(x));
        var list = r.B.Svc.Select((s, i) => (s, i)).Where(x => x.s.On && !x.s.Del).ToList(); string Menu(string k) => Text(r.B, k, lang) + "\n" + string.Join("\n", list.Select((x, n) => $"{n + 1}. {QueueRun.L(x.s.N, lang)}"));
        return r.Do(() =>
        {
            var t = r.Tk.LastOrDefault(t => (sms ? t.Ch == "sms" && t.Phone == "+" + from : t.Wa == from) && t.St is "wait" or "called" or "serving" or "hold" && (sms ? t.Phone == "+" + from : t.Wa == from));
            if (t != null)
            {
                if (Has("leave", "cancel", "مغادرة", "إلغاء", "离开", "取消")) { r.Leave(t); return Text(r.B, "left", lang); }
                if (Has("later", "more time", "late", "لاحق", "وقت", "稍后", "延后")) { try { r.Late(t); return Text(r.B, "back", lang, ("no", t.No)); } catch (QueueError) { } }
                t.Lang = lang; r.DirtyT(t); return t.C is int ? Text(r.B, "call", lang, Vars(r, t, "")) : Text(r.B, "status", lang, Vars(r, t, "")) + "\n" + Text(r.B, "menu", lang);
            }
            if (locked() != null || !r.JoinOpen || !r.B.Set.Remote) return Text(r.B, "closed", lang);
            var s = int.TryParse(l, out var n) && n > 0 && n <= list.Count ? list[n - 1].i : Match(r.B, l); if (s < 0) return Menu(ch.branch == null ? "hello" : "sorry");
            t = r.Join(sms ? new QTicket { S = s, Ch = "sms", Lang = lang, Phone = "+" + from, Name = name } : new QTicket { S = s, Ch = "chat", Lang = lang, Wa = from, Phone = "+" + from, Name = name });
            return Text(r.B, "join", lang, Vars(r, t, link(t))) + "\n" + Text(r.B, "menu", lang);
        });
    }
}
