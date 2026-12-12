using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 12 Dec 2026, control-room AI phase 1, step 2: "Ask the control room". Plain questions, in English or Arabic, over
/// what the controller has recorded: source problems and their recoveries (alerts), alarms, layout changes and what each
/// operator did. "How often did camera 7 lose signal this week?", "which cameras failed most today?", "what did Ahmed do
/// yesterday?", "what is down now?".
/// The usual questions are answered by counting the event log itself, so the numbers are exact and work without the AI
/// model; other questions go to the private text model with a digest of the events of that period. Every answer lists
/// the events it rests on, so the operator can check it.
/// </summary>
public class AiAsk
{
    readonly Store _store;
    readonly Ai _ai;
    readonly AiWall _wall;
    readonly Alarms _alarms;
    public AiAsk(Store store, Ai ai, AiWall wall, Alarms alarms) { _store = store; _ai = ai; _wall = wall; _alarms = alarms; }

    public record Ev(DateTime At, string Cat, string User, string Text, string Res);
    public record Reply(string Answer, string Period, List<Ev> Events, bool Model);

    // ---------- the period ----------

    /// <summary>The period the question is about, in local time; the last 7 days when it names none.</summary>
    public static (DateTime from, DateTime to, string label) Period(string q, DateTime now)
    {
        var t = AiWall.Low(AiWall.IsArabic(q) ? q + " " + ArPeriod(q) : q);
        bool Has(string w) => t.Contains(" " + w + " ");
        var today = now.Date;
        var m = Regex.Match(t, @" (?:last|past) (\d{1,3}) (hour|day|week)s? ");
        if (m.Success)
        {
            var n = int.Parse(m.Groups[1].Value);
            return m.Groups[2].Value switch
            {
                "hour" => (now.AddHours(-n), now, $"the last {n} hour{(n == 1 ? "" : "s")}"),
                "week" => (now.AddDays(-7 * n), now, $"the last {n} week{(n == 1 ? "" : "s")}"),
                _ => (now.AddDays(-n), now, $"the last {n} day{(n == 1 ? "" : "s")}"),
            };
        }
        if (Has("today") || Has("tonight") || Has("this shift")) return (today, now, "today");
        if (Has("yesterday")) return (today.AddDays(-1), today, "yesterday");
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        if (Has("last week") || t.Contains(" last week ")) return (monday.AddDays(-7), monday, "last week");
        if (Has("this week") || t.Contains(" this week ")) return (monday, now, "this week");
        var first = new DateTime(today.Year, today.Month, 1);
        if (t.Contains(" last month ")) return (first.AddMonths(-1), first, "last month");
        if (t.Contains(" this month ") || Has("month")) return (first, now, "this month");
        if (Has("hour")) return (now.AddHours(-1), now, "the last hour");
        return (now.AddDays(-7), now, "the last 7 days");
    }
    static string ArPeriod(string q)
    {
        var s = new StringBuilder();
        if (q.Contains("اليوم")) s.Append(" today ");
        if (q.Contains("أمس") || q.Contains("امس") || q.Contains("البارحة")) s.Append(" yesterday ");
        if (q.Contains("الأسبوع الماضي") || q.Contains("الاسبوع الماضي")) s.Append(" last week ");
        else if (q.Contains("هذا الأسبوع") || q.Contains("هذا الاسبوع") || q.Contains("الأسبوع") || q.Contains("الاسبوع")) s.Append(" this week ");
        if (q.Contains("الشهر الماضي")) s.Append(" last month "); else if (q.Contains("هذا الشهر") || q.Contains("الشهر")) s.Append(" this month ");
        if (q.Contains("الساعة الأخيرة") || q.Contains("آخر ساعة")) s.Append(" hour ");
        return s.ToString();
    }

    // ---------- the events ----------

    List<Ev> Events(DateTime from, DateTime to)
    {
        var fu = from.ToUniversalTime(); var tu = to.ToUniversalTime();
        var res = new List<Ev>();
        foreach (var e in _store.Logs(null, null, 5000))
        {
            if (!DateTime.TryParse(e.T, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)) continue;
            at = at.ToUniversalTime();
            if (at < fu || at > tu) continue;
            res.Add(new Ev(at.ToLocalTime(), e.Cat, e.User, e.Ev, e.Res));
        }
        return res.OrderBy(e => e.At).ToList();
    }

    /// <summary>A source problem from the alert log: "Camera 7: No signal…" (Warning) and "Camera 7: Working again" (OK).</summary>
    static (string name, bool down, string detail)? Problem(Ev e)
    {
        if (e.Cat != "Alert" || e.Text.StartsWith("AI load guard:")) return null;
        var i = e.Text.IndexOf(": ", StringComparison.Ordinal); if (i <= 0) return null;
        return (e.Text[..i], e.Res != "OK", e.Text[(i + 2)..]);
    }

    // ---------- answering ----------

    public async Task<Reply> Ask(string question, CancellationToken ct = default)
    {
        if (_wall.Blocker() is { } b) throw new Exception(b);
        question = AiWall.Normal(question).Trim();
        if (question.Length == 0) throw new Exception("Type a question.");
        if (question.Length > 500) question = question[..500];
        var ar = AiWall.IsArabic(question);
        var (from, to, label) = Period(question, DateTime.Now);
        var evs = Events(from, to);
        var en = AiWall.Low(ar ? AiWall.ArabicToEnglish(question) + " " + ArWords(question) : question);
        bool Has(params string[] w) => w.Any(x => en.Contains(" " + x));

        var srcIds = _wall.MatchSources(en);
        var names = srcIds.Select(id => _store.Sources.First(s => s.Id == id).Name).ToList();
        var alarmNames = _store.AlarmRules.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var problems = evs.Select(e => (e, p: Problem(e))).Where(x => x.p != null && !alarmNames.Contains(x.p.Value.name)).Select(x => (x.e, p: x.p!.Value)).ToList();

        // 1. Now: what is down at this moment.
        if (Has("now", "right now", "currently", "at the moment") && Has("down", "fail", "problem", "signal", "offline", "not working", "wrong", "alarm"))
        {
            var bad = _store.Sources.Where(s => s.State is "nosignal" or "error" && !SourceTypes.Generated(s.Type) && !SourceTypes.Room(s.Type)).Select(s => s.Name).ToList();
            var alarms = _alarms.Now.Select(a => a.Name).ToList();
            var txt = bad.Count == 0 && alarms.Count == 0 ? (ar ? "لا توجد مشاكل الآن: كل المصادر تعمل ولا توجد إنذارات." : "Nothing is down now: every source is working and no alarm is on.")
                : (ar ? $"الآن: {(bad.Count > 0 ? "بدون إشارة: " + string.Join("، ", bad) : "كل المصادر تعمل")}. {(alarms.Count > 0 ? "إنذارات: " + string.Join("، ", alarms) : "لا إنذارات")}."
                      : $"Now: {(bad.Count > 0 ? $"{bad.Count} source{(bad.Count == 1 ? " has" : "s have")} a problem: {string.Join(", ", bad)}" : "every source is working")}. {(alarms.Count > 0 ? $"Alarms on: {string.Join(", ", alarms)}." : "No alarm is on.")}");
            return new Reply(txt, "now", new(), false);
        }

        // 2. Problems of named sources: how often, how long, when last.
        if (names.Count > 0 && (Has("lose", "lost", "loss", "signal", "fail", "down", "offline", "froze", "frozen", "black", "problem", "drop", "disconnect", "outage", "how often", "how many", "when")))
        {
            var lines = new List<string>(); var cited = new List<Ev>();
            foreach (var n in names)
            {
                var mine = problems.Where(x => x.p.name.Equals(n, StringComparison.OrdinalIgnoreCase)).ToList();
                var downs = mine.Where(x => x.p.down).ToList();
                cited.AddRange(mine.Select(x => x.e));
                var dur = Downtime(mine.Select(x => (x.e.At, x.p.down)).ToList(), to);
                if (downs.Count == 0) lines.Add(ar ? $"{n}: لم تحدث أي مشكلة خلال {ArLabel(label)}." : $"{n} had no problem {In(label)}.");
                else
                    lines.Add(ar ? $"{n}: {downs.Count} مرة خلال {ArLabel(label)}، مجموع التوقف {ArDur(dur)}، آخرها {downs[^1].e.At:d MMM HH:mm} ({downs[^1].p.detail})."
                                 : $"{n} had a problem {Times(downs.Count)} {In(label)}, down {Dur(dur)} in all; the last was {downs[^1].e.At:ddd d MMM HH:mm} ({downs[^1].p.detail}).");
            }
            return new Reply(string.Join("\n", lines), label, cited.TakeLast(40).ToList(), false);
        }

        // 3. Which sources failed most.
        if (Has("which", "most", "worst", "top", "list") && Has("camera", "source", "input", "stream", "fail", "signal", "problem", "down", "offline"))
        {
            var top = problems.Where(x => x.p.down).GroupBy(x => x.p.name).Select(g => (name: g.Key, n: g.Count(), dur: Downtime(problems.Where(y => y.p.name == g.Key).Select(y => (y.e.At, y.p.down)).ToList(), to)))
                              .OrderByDescending(x => x.n).ThenByDescending(x => x.dur).Take(10).ToList();
            var txt = top.Count == 0 ? (ar ? $"لم يفقد أي مصدر الإشارة خلال {ArLabel(label)}." : $"No source had a problem {In(label)}.")
                : (ar ? $"الأكثر مشاكل خلال {ArLabel(label)}: " + string.Join("، ", top.Select(x => $"{x.name} ({x.n} مرة، {ArDur(x.dur)})"))
                      : $"Most problems {In(label)}: " + string.Join("; ", top.Select(x => $"{x.name}, {Times(x.n)} ({Dur(x.dur)} down)")) + ".");
            return new Reply(txt, label, problems.Where(x => top.Any(t => t.name == x.p.name)).Select(x => x.e).TakeLast(40).ToList(), false);
        }

        // 4. Alarms.
        if (Has("alarm"))
        {
            var al = evs.Where(e => e.Cat == "Alarm" && e.Res == "Warning").ToList();
            var groups = al.GroupBy(e => Regex.Match(e.Text, @"^Alarm (.+?):").Groups[1].Value).Where(g => g.Key.Length > 0).OrderByDescending(g => g.Count()).ToList();
            var txt = al.Count == 0 ? (ar ? $"لم تحدث أي إنذارات خلال {ArLabel(label)}." : $"No alarm went off {In(label)}.")
                : (ar ? $"{al.Count} إنذار خلال {ArLabel(label)}: " + string.Join("، ", groups.Select(g => $"{g.Key} ({g.Count()})"))
                      : $"{al.Count} alarm{(al.Count == 1 ? "" : "s")} {In(label)}: " + string.Join("; ", groups.Select(g => $"{g.Key} {Times(g.Count())}")) + $". The last was {al[^1].At:ddd d MMM HH:mm}.");
            return new Reply(txt, label, evs.Where(e => e.Cat == "Alarm").TakeLast(40).ToList(), false);
        }

        // 5. What a person did.
        var user = _store.Users.Select(u => u.Name).Concat(_store.Users.Select(u => u.Username)).Where(n => !string.IsNullOrWhiteSpace(n) && n.Length >= 3)
                         .FirstOrDefault(n => en.Contains(" " + AiWall.Low(n).Trim() + " "));
        if (user != null && Has("do", "did", "done", "change", "changed", "action", "work", "recall", "who"))
        {
            var u = _store.Users.First(x => x.Name == user || x.Username == user);
            var mine = evs.Where(e => e.User == u.Name || e.User == u.Username).ToList();
            var byCat = mine.GroupBy(e => e.Cat).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
            var txt = mine.Count == 0 ? (ar ? $"لم يقم {u.Name} بأي إجراء خلال {ArLabel(label)}." : $"{u.Name} did nothing recorded {In(label)}.")
                : (ar ? $"قام {u.Name} بـ {mine.Count} إجراء خلال {ArLabel(label)}." : $"{u.Name} did {mine.Count} thing{(mine.Count == 1 ? "" : "s")} {In(label)} ({string.Join(", ", byCat)}); the last was {mine[^1].At:ddd d MMM HH:mm}: {mine[^1].Text}.");
            return new Reply(txt, label, mine.TakeLast(40).ToList(), false);
        }

        // 6. Layout changes.
        if (Has("layout") && Has("who", "when", "how many", "change", "recall", "which"))
        {
            var ls = evs.Where(e => e.Cat == "Layout" && e.Text.StartsWith("Recalled")).ToList();
            var txt = ls.Count == 0 ? (ar ? $"لم يتم استدعاء أي تخطيط خلال {ArLabel(label)}." : $"No layout was recalled {In(label)}.")
                : (ar ? $"تم استدعاء التخطيطات {ls.Count} مرة خلال {ArLabel(label)}." : $"Layouts were recalled {Times(ls.Count)} {In(label)}; most often {string.Join(", ", ls.GroupBy(e => e.Text[9..]).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key} ({g.Count()})"))}. The last: {ls[^1].Text[9..]} by {ls[^1].User} at {ls[^1].At:ddd d MMM HH:mm}.");
            return new Reply(txt, label, ls.TakeLast(40).ToList(), false);
        }

        // 7. Anything else: the private text model, over a digest of the period.
        if (!_ai.TextReady)
            throw new Exception(ar ? "هذا السؤال يحتاج إلى نموذج الذكاء الاصطناعي النصي. جرّب: كم مرة فقدت الكاميرا ٧ الإشارة هذا الأسبوع؟"
                                   : "That question needs the AI text model (AI settings). Without it, ask for example \"how often did camera 7 lose signal this week?\", \"which cameras failed most today?\", \"what alarms went off yesterday?\" or \"what is down now?\".");
        var digest = new StringBuilder();
        var stats = problems.Where(x => x.p.down).GroupBy(x => x.p.name).OrderByDescending(g => g.Count()).Take(30).Select(g => $"{g.Key}: {g.Count()} problems");
        digest.AppendLine($"Period: {label} ({from:yyyy-MM-dd HH:mm} to {to:yyyy-MM-dd HH:mm}). {evs.Count} events.");
        digest.AppendLine("Source problems per source: " + string.Join("; ", stats));
        digest.AppendLine("Events (time | kind | who | what | result):");
        var pick = evs.Where(e => e.Cat is not ("Settings" or "Login")).ToList();
        foreach (var e in pick.Count > 250 ? pick.TakeLast(250) : pick) digest.AppendLine($"{e.At:MM-dd HH:mm} | {e.Cat} | {e.User} | {e.Text} | {e.Res}");
        var answer = await _ai.Chat(
            "You answer a control-room operator's question about their video wall, using only the event log given. Give exact counts and times from the log; say so when the log does not answer it. " +
            (ar ? "Answer in Arabic." : "Answer in English.") + " Be brief: two or three sentences.",
            $"Question: {question}\n\n{digest}", 400, ct);
        return new Reply(answer.Trim(), label, pick.TakeLast(30).ToList(), true);
    }

    /// <summary>Step 4: the counted facts of a period in Markdown, for shift handover and incident reports (no AI model
    /// needed): alarms and who dealt with them, source problems with their downtime, layouts recalled, AI suggestions
    /// applied, and who was working.</summary>
    public string Facts(DateTime from, DateTime to)
    {
        var evs = Events(from, to);
        var sb = new StringBuilder();
        var al = evs.Where(e => e.Cat == "Alarm" && e.Res == "Warning" && e.Text.StartsWith("Alarm ")).ToList();
        sb.AppendLine("## Alarms");
        if (al.Count == 0) sb.AppendLine("No alarm went off.");
        foreach (var a in al)
        {
            var name = Regex.Match(a.Text, @"^Alarm (.+?):").Groups[1].Value;
            var after = evs.Where(e => e.At >= a.At && e.Cat == "Alarm" && e.Text.Contains(name) && e != a).ToList();
            var ack = after.FirstOrDefault(e => e.Text.StartsWith("Acknowledged")); var clr = after.FirstOrDefault(e => e.Text.StartsWith("Alarm " + name + " ") && e.Res == "OK");
            sb.AppendLine($"- {a.At:HH:mm} **{name}**: {a.Text[(a.Text.IndexOf(':') + 1)..].Trim()}." +
                          (ack != null ? $" Acknowledged by {ack.User} at {ack.At:HH:mm}." : "") + (clr != null ? $" {Cap(clr.Text[(6 + name.Length)..].Trim().TrimEnd('.'))} at {clr.At:HH:mm}." : " Still open at the end of the period."));
        }
        var alarmNames = _store.AlarmRules.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);   // an alarm's own alert is not a fault
        var probs = evs.Select(e => (e, p: Problem(e))).Where(x => x.p != null && !alarmNames.Contains(x.p.Value.name)).Select(x => (x.e, p: x.p!.Value)).ToList();
        sb.AppendLine().AppendLine("## Faults");
        var byName = probs.GroupBy(x => x.p.name).Select(g => (name: g.Key, n: g.Count(x => x.p.down), dur: Downtime(g.Select(x => (x.e.At, x.p.down)).ToList(), to), open: g.Last().p.down, last: g.Last(x => x.p.down || true)))
                          .Where(x => x.n > 0).OrderByDescending(x => x.dur).ToList();
        if (byName.Count == 0) sb.AppendLine("No source, display or hardware problem.");
        foreach (var x in byName.Take(20)) sb.AppendLine($"- **{x.name}**: {Times(x.n)}, {Dur(x.dur)} down{(x.open ? " — still not working at the end of the period" : "")}.");
        if (byName.Count > 20) sb.AppendLine($"- and {byName.Count - 20} more.");
        var lays = evs.Where(e => e.Cat == "Layout" && e.Text.StartsWith("Recalled")).ToList();
        sb.AppendLine().AppendLine("## Wall");
        sb.AppendLine(lays.Count == 0 ? "No layout was recalled." : $"Layouts recalled {Times(lays.Count)}: " + string.Join(", ", lays.GroupBy(e => e.Text[9..]).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} ({g.Count()})")) + $". Last: {lays[^1].Text[9..]} by {lays[^1].User} at {lays[^1].At:HH:mm}.");
        var ai = evs.Where(e => e.Cat == "AI" && e.Text.StartsWith("Control-room AI")).ToList();
        if (ai.Count > 0) sb.AppendLine($"Control-room AI suggestions applied: {ai.Count}.");
        var people = evs.Where(e => e.User is not ("System" or "Voice command" or "API client" or "")).GroupBy(e => e.User).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} ({g.Count()} actions)").ToList();
        sb.AppendLine().AppendLine("## Operators");
        sb.AppendLine(people.Count == 0 ? "Nobody made changes." : string.Join(", ", people) + ".");
        var open = _alarms.Now; var down = _store.Sources.Where(s2 => s2.State is "nosignal" or "error" && !SourceTypes.Generated(s2.Type) && !SourceTypes.Room(s2.Type)).Select(s2 => s2.Name).ToList();
        if (to >= DateTime.Now.AddMinutes(-2))
        {
            sb.AppendLine().AppendLine("## Open now");
            sb.AppendLine(open.Count == 0 && down.Count == 0 ? "Nothing is open: no alarm is on and every source works." :
                string.Join(" ", new[] { open.Count > 0 ? "Alarms on: " + string.Join(", ", open.Select(a => $"{a.Name} since {a.Since.ToLocalTime():HH:mm}{(a.Acked ? $" (acknowledged by {a.AckedBy})" : " (not acknowledged)")}")) + "." : null,
                                         down.Count > 0 ? "Not working: " + string.Join(", ", down) + "." : null }.Where(x => x != null)));
        }
        return sb.ToString();
    }

    static string ArWords(string q)
    {
        var s = new StringBuilder();
        void If(string ar, string en) { if (q.Contains(ar)) s.Append(' ').Append(en).Append(' '); }
        If("فقد", "lost signal"); If("الإشارة", "signal"); If("الاشارة", "signal"); If("تعطل", "fail"); If("توقف", "down"); If("مشكل", "problem");
        If("كم مرة", "how often"); If("كم", "how many"); If("متى", "when"); If("أي", "which"); If("اي ", "which"); If("الأكثر", "most"); If("اكثر", "most");
        If("إنذار", "alarm"); If("انذار", "alarm"); If("الآن", "now"); If("الان", "now"); If("حاليا", "now"); If("ماذا فعل", "did"); If("فعل", "did");
        If("تخطيط", "layout"); If("التخطيطات", "layout"); If("من ", "who"); If("الكاميرات", "camera"); If("المصادر", "source");
        return s.ToString();
    }
    static string ArLabel(string l) => l switch
    {
        "today" => "اليوم", "yesterday" => "أمس", "this week" => "هذا الأسبوع", "last week" => "الأسبوع الماضي",
        "this month" => "هذا الشهر", "last month" => "الشهر الماضي", "the last hour" => "الساعة الأخيرة", "the last 7 days" => "آخر ٧ أيام", _ => l,
    };
    static string Cap(string t) => t.Length == 0 ? t : char.ToUpper(t[0]) + t[1..];
    static string In(string label) => label is "today" or "yesterday" or "this week" or "last week" or "this month" or "last month" ? label : "in " + label;
    static string Times(int n) => n == 1 ? "once" : n == 2 ? "twice" : $"{n} times";
    static string Dur(TimeSpan d) => d.TotalMinutes < 1 ? "under a minute" : d.TotalHours < 1 ? $"{(int)d.TotalMinutes} min" : d.TotalDays < 1 ? $"{(int)d.TotalHours} h {d.Minutes} min" : $"{(int)d.TotalDays} d {d.Hours} h";
    static string ArDur(TimeSpan d) => d.TotalMinutes < 1 ? "أقل من دقيقة" : d.TotalHours < 1 ? $"{(int)d.TotalMinutes} دقيقة" : $"{(int)d.TotalHours} ساعة و{d.Minutes} دقيقة";

    /// <summary>Time down: from each problem to the next recovery (or the end of the period while still down).</summary>
    static TimeSpan Downtime(List<(DateTime at, bool down)> evs, DateTime end)
    {
        var total = TimeSpan.Zero; DateTime? since = null;
        foreach (var (at, down) in evs.OrderBy(e => e.at))
        {
            if (down) since ??= at;
            else if (since != null) { total += at - since.Value; since = null; }
        }
        if (since != null) total += end - since.Value;
        return total;
    }
}
