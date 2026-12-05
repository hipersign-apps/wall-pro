using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.6c meeting notes. When a meeting ends, its transcript (written by the live captions) goes to the text model,
/// which writes a summary, the decisions, the action items and the open questions. The notes are kept next to the
/// transcript (ai/meetings/, deleted after the set number of days) and emailed with the alert email settings to the
/// people set on the Meeting room page and, if the room was booked, to the organiser.
/// Long meetings are summarised in parts first, then the parts together.
/// </summary>
public class AiNotes : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly AiCaptions _captions;
    readonly Booking _booking;
    readonly ILogger<AiNotes> _log;
    readonly Queue<string> _queue = new();
    readonly object _lock = new();
    string? _working;

    public AiNotes(Store store, Ai ai, AiCaptions captions, Room room, Booking booking, ILogger<AiNotes> log)
    {
        _store = store; _ai = ai; _captions = captions; _booking = booking; _log = log;
        room.Ended += OnEnded;
    }

    string Dir => Path.Combine(_ai.Root, "meetings");
    static string IdOf(string path) => Path.GetFileName(path).Split('.')[0];
    string Transcript(string id) => Path.Combine(Dir, id + ".jsonl");
    string NotesPath(string id) => Path.Combine(Dir, id + ".notes.md");
    string MetaPath(string id) => Path.Combine(Dir, id + ".meta.json");
    public static bool ValidId(string id) => System.Text.RegularExpressions.Regex.IsMatch(id, @"^\d{4}-\d{2}-\d{2}(_\d{4})?$");

    public class Meta
    {
        public string? Title { get; set; }
        public string? Organizer { get; set; }
        public string? OrganizerEmail { get; set; }
        public DateTime? Ended { get; set; }
        /// <summary>none, waiting, writing, done, failed, short.</summary>
        public string Notes { get; set; } = "none";
        public string? Error { get; set; }
        public string? SentTo { get; set; }
        public DateTime? SentAt { get; set; }
        /// <summary>1.6d: names given to the meeting's speakers ("2" → "Priya").</summary>
        public Dictionary<string, string> Speakers { get; set; } = new();
        /// <summary>1.6e: names given to the people seen ("3" → "Priya").</summary>
        public Dictionary<string, string> Faces { get; set; } = new();
        /// <summary>1.7: the most people the room camera counted at once during the meeting.</summary>
        public int? Peak { get; set; }
        /// <summary>1.8: the action items sent to Hipersign ERP.</summary>
        public List<string>? ErpSent { get; set; }
        public DateTime? ErpAt { get; set; }
    }
    static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    Meta ReadMeta(string id) { try { return File.Exists(MetaPath(id)) ? JsonSerializer.Deserialize<Meta>(File.ReadAllText(MetaPath(id)), Opts) ?? new() : new(); } catch { return new(); } }
    void SaveMeta(string id, Meta m) { try { File.WriteAllText(MetaPath(id), JsonSerializer.Serialize(m, Opts)); } catch { } }

    Task OnEnded()
    {
        var file = _captions.TakeMeeting();
        if (file == null || !File.Exists(file)) return Task.CompletedTask;
        var id = IdOf(file);
        var m = ReadMeta(id);
        var b = _booking.Current(DateTime.UtcNow) ?? _booking.Current(DateTime.UtcNow.AddMinutes(-5));
        if (b != null) { m.Title = _booking.Title(b); m.Organizer = b.Organizer; m.OrganizerEmail = b.OrganizerEmail; }
        m.Ended = DateTime.UtcNow;
        if (AiPresence.Instance?.MeetingPeak is int peak and > 0) m.Peak = peak;
        if (_store.Settings.AiNotes) { m.Notes = "waiting"; Queue(id); }
        SaveMeta(id, m);
        return Task.CompletedTask;
    }

    public void Queue(string id) { lock (_lock) if (!_queue.Contains(id)) _queue.Enqueue(id); }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            string? id; lock (_lock) _queue.TryDequeue(out id);
            if (id == null) { await Task.Delay(1000, ct).ContinueWith(_ => { }); continue; }
            _working = id;
            try { await Write(id, ct); if (ReadMeta(id) is { Notes: "done" } && _store.Settings.AiNotesEmail) await Send(id, null); }
            catch (Exception e) when (!ct.IsCancellationRequested) { var m = ReadMeta(id); m.Notes = "failed"; m.Error = e.Message; SaveMeta(id, m); _log.LogWarning("Meeting notes {Id}: {Error}", id, e.Message); }
            finally { _working = null; }
        }
    }

    record Line(DateTime At, string Text, int? Spk = null, string? Known = null);
    List<Line> Lines(string id)
    {
        var list = new List<Line>();
        if (!File.Exists(Transcript(id))) return list;
        foreach (var l in File.ReadAllLines(Transcript(id)))
        {
            try { var j = JsonNode.Parse(l.TrimStart('\uFEFF')); if ((string?)j?["text"] is { Length: > 0 } t) list.Add(new Line(DateTime.Parse((string)j!["at"]!).ToLocalTime(), t, (int?)j["spk"], (string?)j["name"])); } catch { }
        }
        return list;
    }

    /// <summary>Each line with its speaker's name: the name given for the meeting, else a remembered voice, else
    /// "Speaker n". A phrase too short to tell goes to whoever spoke before it.</summary>
    List<(Line l, string? who)> Labelled(string id, Meta m)
    {
        var res = new List<(Line, string?)>(); int? last = null; string? lastKnown = null;
        foreach (var l in Lines(id))
        {
            var n = l.Spk ?? last; var known = l.Spk != null ? l.Known : lastKnown;
            last = n; lastKnown = known;
            res.Add((l, n == null ? null : m.Speakers.TryGetValue(n.Value.ToString(), out var nm) && nm.Length > 0 ? nm : known ?? $"Speaker {n}"));
        }
        return res;
    }

    public object Speakers(string id)
    {
        var m = ReadMeta(id); var lines = Lines(id);
        return lines.Where(l => l.Spk != null).GroupBy(l => l.Spk!.Value).OrderBy(g => g.Key).Select(g => new
        {
            n = g.Key, name = m.Speakers.TryGetValue(g.Key.ToString(), out var nm) ? nm : null, known = g.Select(l => l.Known).FirstOrDefault(k => k != null),
            phrases = g.Count(), words = g.Sum(l => Words(l.Text)), said = g.OrderByDescending(l => l.Text.Length).Take(2).Select(l => l.Text).ToList(),
            canRemember = File.Exists(VoicesFile(id)),
        }).ToList();
    }
    /// <summary>Words, counting two Chinese characters as one.</summary>
    static int Words(string t) { var cjk = t.Count(c => c >= 0x3000 && c <= 0x9FFF); return t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length - (cjk > 0 ? 1 : 0) + (cjk + 1) / 2; }
    string VoicesFile(string id) => Path.Combine(Dir, id + ".voices.json");

    /// <summary>Names the meeting's speakers; with "Remember voices" on, the named voices are known from now on.</summary>
    public string? Name(string id, Dictionary<string, string> names, IEnumerable<int> remember)
    {
        var m = ReadMeta(id);
        foreach (var (k, v) in names)
        {
            var name = v.Trim(); if (name.Length > 60) name = name[..60];
            if (name.Length == 0) m.Speakers.Remove(k); else m.Speakers[k] = name;
        }
        SaveMeta(id, m);
        var want = remember.ToList();
        if (want.Count == 0) return null;
        if (!_store.Settings.AiVoices) return "Switch on \"Remember voices\" first.";
        if (!File.Exists(VoicesFile(id))) return "This meeting's voices were not kept (\"Remember voices\" was off then).";
        try
        {
            var people = JsonNode.Parse(File.ReadAllText(VoicesFile(id)))!.AsArray();
            foreach (var n in want)
            {
                if (!m.Speakers.TryGetValue(n.ToString(), out var name)) continue;
                var p = people.FirstOrDefault(x => (int?)x?["n"] == n);
                if (p?["print"] is JsonArray pr) _captions.Speakers.Remember(name, pr.Select(x => (float)x!).ToArray());
            }
            _store.Log(Actor.System, "AI", $"Remembered voices from meeting {id}: {string.Join(", ", want.Select(n => m.Speakers.GetValueOrDefault(n.ToString())))}");
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    // ---------- 1.6e people seen ----------

    /// <summary>The people seen in a meeting (in two frames or more: one frame can be a poster or a passer-by).</summary>
    public List<(int n, int count, string? name, string? known)> Seen(string id)
    {
        var m = ReadMeta(id); var list = new List<(int, int, string?, string?)>();
        if (AiFaces.Instance?.Meeting(id) is not JsonArray a) return list;
        foreach (var p in a)
        {
            int n = (int?)p?["n"] ?? 0, count = (int?)p?["count"] ?? 0;
            if (n == 0 || count < 2) continue;
            list.Add((n, count, m.Faces.TryGetValue(n.ToString(), out var nm) && nm.Length > 0 ? nm : null, (string?)p!["known"]));
        }
        return list;
    }
    public object Faces(string id) => Seen(id).Select(x => new { x.n, x.count, x.name, x.known, picture = File.Exists(AiFaces.Instance?.Picture(id, x.n) ?? "") }).ToList();

    public string? NameFaces(string id, Dictionary<string, string> names, IEnumerable<int> remember)
    {
        var m = ReadMeta(id);
        foreach (var (k, v) in names) { var name = v.Trim(); if (name.Length > 60) name = name[..60]; if (name.Length == 0) m.Faces.Remove(k); else m.Faces[k] = name; }
        SaveMeta(id, m);
        var want = remember.ToList(); if (want.Count == 0) return null;
        if (!_store.Settings.AiFaces) return "Switch on face recognition first.";
        if (AiFaces.Instance?.Meeting(id) is not JsonArray a) return "This meeting's faces were not kept.";
        foreach (var n in want)
        {
            if (!m.Faces.TryGetValue(n.ToString(), out var name)) continue;
            if (a.FirstOrDefault(x => (int?)x?["n"] == n)?["print"] is JsonArray pr) AiFaces.Instance.Remember(name, pr.Select(x => (float)x!).ToArray());
        }
        _store.Log(Actor.System, "AI", $"Remembered faces from meeting {id}: {string.Join(", ", want.Select(n => m.Faces.GetValueOrDefault(n.ToString())))}");
        return null;
    }

    /// <summary>"Present: Priya, Ravi and 3 others", for the notes.</summary>
    string? Present(string id)
    {
        var seen = Seen(id);
        if (seen.Count == 0) { var pk = ReadMeta(id).Peak; return pk > 0 ? $"People in the room: up to {pk}" : null; }
        var names = seen.Select(x => x.name ?? x.known).Where(x => x != null).Distinct().ToList();
        var others = seen.Count(x => x.name == null && x.known == null);
        var parts = names.ToList(); if (others > 0) parts.Add(names.Count > 0 ? $"{others} {(others == 1 ? "other" : "others")}" : $"{others} {(others == 1 ? "person" : "people")}");
        return parts.Count == 0 ? null : "Present: " + (parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]);
    }

    async Task Write(string id, CancellationToken ct)
    {
        var m = ReadMeta(id);
        var labelled = Labelled(id, m);
        var lines = labelled.Select(x => x.l).ToList();
        var named = labelled.Any(x => x.who != null);
        var words = lines.Sum(l => Words(l.Text));
        if (words < 40) { m.Notes = "short"; m.Error = "The meeting was too short for notes."; SaveMeta(id, m); return; }
        m.Notes = "writing"; m.Error = null; SaveMeta(id, m);
        // The text model may still be loading (or off): wait up to ten minutes.
        for (int i = 0; i < 600 && !_ai.TextReady; i++) await Task.Delay(1000, ct);
        if (!_ai.TextReady) throw new Exception("The text model is not running (Meeting room → Meeting-room AI).");

        var lang = _store.Settings.AiNotesEnglish ? "English" : "the main language of the meeting";
        var system = $"You write meeting notes for a company meeting room. The transcript comes from automatic speech recognition: it may contain mistakes and {(named ? "starts each line with who spoke (\"Speaker 2\" is a person not yet named)" : "does not say who is speaking")}. Never invent facts, names, numbers or dates. Write in {lang}.";
        var budget = _store.Settings.AiTextModel == "text-small" ? 5000 : 9000;   // words per request, inside the model's context
        var parts = new List<string>(); var cur = new StringBuilder(); int cw = 0;
        foreach (var (l, who) in labelled)
        {
            var w = l.Text.Split(' ').Length;
            if (cw + w > budget && cur.Length > 0) { parts.Add(cur.ToString()); cur.Clear(); cw = 0; }
            cur.Append('[').Append(l.At.ToString("HH:mm")).Append("] ");
            if (who != null) cur.Append(who).Append(": ");
            cur.AppendLine(l.Text); cw += w;
        }
        if (cur.Length > 0) parts.Add(cur.ToString());
        string material;
        if (parts.Count == 1) material = "Transcript:\n" + parts[0];
        else
        {
            var sums = new List<string>();
            for (int i = 0; i < parts.Count; i++)
                sums.Add($"Part {i + 1} of {parts.Count}:\n" + await _ai.Chat(system, "Write short notes on this part of a meeting: the points discussed, decisions, tasks with who and when if said, and questions left open. Bullet points only.\n\n" + parts[i], 900, ct));
            material = "Notes on each part of the meeting, in order:\n" + string.Join("\n\n", sums);
        }
        var notes = await _ai.Chat(system,
            "Write the meeting notes with exactly these Markdown headings:\n## Summary\n(3 to 6 sentences)\n## Decisions\n(bullet points; \"None recorded\" if there were none)\n## Action items\n(bullet points: who, what, and by when if it was said; \"None recorded\" if none)\n## Who spoke\n(one bullet per person: their name or label and what they mainly said; leave this heading out if the transcript does not say who spoke)\n## Open questions\n(bullet points; \"None\" if none)\n\n" + material,
            1500, ct);
        var head = new StringBuilder();
        head.AppendLine($"# {(string.IsNullOrEmpty(m.Title) ? "Meeting" : m.Title)}");
        head.AppendLine($"{_store.Settings.RoomName} · {lines[0].At:dddd d MMMM yyyy, HH:mm}–{lines[^1].At:HH:mm}");
        if (Present(id) is string present) { head.AppendLine(); head.AppendLine(present); }
        head.AppendLine();
        head.AppendLine(notes.Trim());
        head.AppendLine();
        head.AppendLine("_Written by the meeting-room AI from automatic captions: check names, numbers and dates._");
        await File.WriteAllTextAsync(NotesPath(id), head.ToString(), new UTF8Encoding(false), ct);
        m.Notes = "done"; SaveMeta(id, m);
        try { Written?.Invoke(id); } catch { }
        _store.Log(Actor.System, "AI", $"Meeting notes written ({id}, {words} words heard)");
    }

    /// <summary>Emails the notes; null to = the people set on the Meeting room page and the booking's organiser.</summary>
    public async Task<string?> Send(string id, string? to)
    {
        var st = _store.Settings; var m = ReadMeta(id);
        if (!File.Exists(NotesPath(id))) return "There are no notes for this meeting yet.";
        if (string.IsNullOrWhiteSpace(st.SmtpHost)) return "Set up email first (System → Alerts: mail server).";
        var list = (to ?? st.AiNotesTo).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (to == null && st.AiNotesToOrganizer && m.OrganizerEmail is { Length: > 0 } oe && !list.Contains(oe, StringComparer.OrdinalIgnoreCase)) list.Add(oe);
        if (list.Count == 0) return "No one to send the notes to: add email addresses on the Meeting room page.";
        try
        {
            using var msg = new MailMessage
            {
                From = new MailAddress(string.IsNullOrWhiteSpace(st.AlertFrom) ? (string.IsNullOrWhiteSpace(st.SmtpUser) ? "wallpro@localhost" : st.SmtpUser) : st.AlertFrom, st.RoomName is { Length: > 0 } rn ? rn : "Hipersign Wall Pro"),
                Subject = $"Meeting notes: {(string.IsNullOrEmpty(m.Title) ? st.RoomName : m.Title)} ({File.GetCreationTime(Transcript(id)):d MMM, HH:mm})",
                Body = await File.ReadAllTextAsync(NotesPath(id)), BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8,
            };
            foreach (var a in list) msg.To.Add(a);
#pragma warning disable SYSLIB0014
            using var smtp = new SmtpClient(st.SmtpHost, st.SmtpPort > 0 ? st.SmtpPort : 587) { EnableSsl = st.SmtpTls, Timeout = 20000 };
#pragma warning restore SYSLIB0014
            if (!string.IsNullOrWhiteSpace(st.SmtpUser)) smtp.Credentials = new NetworkCredential(st.SmtpUser, Secrets.Unprotect(st.SmtpSecret) ?? "");
            await smtp.SendMailAsync(msg);
            m.SentTo = string.Join(", ", list); m.SentAt = DateTime.UtcNow; SaveMeta(id, m);
            _store.Log(Actor.System, "AI", $"Meeting notes {id} emailed to {m.SentTo}");
            return null;
        }
        catch (Exception e) { var err = "The email could not be sent: " + (e.InnerException?.Message ?? e.Message); _store.Log(Actor.System, "AI", $"Meeting notes {id}: {err}", "Warning"); return err; }
    }

    /// <summary>1.8: new notes were written (action items go on to the ERP from here).</summary>
    public event Action<string>? Written;
    public Meta MetaOf(string id) => ReadMeta(id);
    public void SaveMetaOf(string id, Meta m) => SaveMeta(id, m);

    /// <summary>An email with the alert mail settings (shift reports).</summary>
    public async Task Mail(string to, string subject, string body)
    {
        var st = _store.Settings;
        if (string.IsNullOrWhiteSpace(st.SmtpHost)) throw new Exception("Set up email first (System → Alerts: mail server).");
        using var msg = new MailMessage
        {
            From = new MailAddress(string.IsNullOrWhiteSpace(st.AlertFrom) ? (string.IsNullOrWhiteSpace(st.SmtpUser) ? "wallpro@localhost" : st.SmtpUser) : st.AlertFrom, st.RoomName is { Length: > 0 } rn ? rn : "Hipersign Wall Pro"),
            Subject = subject, Body = body, BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8,
        };
        foreach (var a in to.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) msg.To.Add(a);
#pragma warning disable SYSLIB0014
        using var smtp = new SmtpClient(st.SmtpHost, st.SmtpPort > 0 ? st.SmtpPort : 587) { EnableSsl = st.SmtpTls, Timeout = 20000 };
#pragma warning restore SYSLIB0014
        if (!string.IsNullOrWhiteSpace(st.SmtpUser)) smtp.Credentials = new NetworkCredential(st.SmtpUser, Secrets.Unprotect(st.SmtpSecret) ?? "");
        await smtp.SendMailAsync(msg);
    }

    // ---------- the console ----------

    public object List()
    {
        if (!Directory.Exists(Dir)) return Array.Empty<object>();
        // A meeting is listed when something was heard (transcript) or seen (faces).
        return Directory.GetFiles(Dir, "*.jsonl").Concat(Directory.GetFiles(Dir, "*.faces.json")).Select(IdOf).Distinct().OrderByDescending(x => x).Take(60).Select(id =>
        {
            var m = ReadMeta(id); var lines = Lines(id);
            return new
            {
                id, title = m.Title, organizer = m.Organizer, start = lines.FirstOrDefault()?.At, end = lines.LastOrDefault()?.At,
                words = lines.Sum(l => Words(l.Text)), speakers = lines.Where(l => l.Spk != null).Select(l => l.Spk).Distinct().Count(), notes = _working == id ? "writing" : m.Notes, erp = m.ErpSent?.Count, people = Seen(id).Count, heard = File.Exists(Transcript(id)), m.Error, m.SentTo, m.SentAt,
            };
        }).ToList();
    }
    public string? NotesText(string id) => File.Exists(NotesPath(id)) ? File.ReadAllText(NotesPath(id)) : null;
    public string? TranscriptText(string id)
    {
        var lab = Labelled(id, ReadMeta(id)); if (lab.Count == 0) return null;
        return string.Join("\n", lab.Select(x => $"[{x.l.At:HH:mm:ss}] {(x.who != null ? x.who + ": " : "")}{x.l.Text}"));
    }
    public bool Exists(string id) => File.Exists(Transcript(id));
    public void Delete(string id) { foreach (var p in new[] { Transcript(id), NotesPath(id), MetaPath(id), VoicesFile(id), Path.Combine(Dir, id + ".faces.json") }.Concat(Directory.Exists(Dir) ? Directory.GetFiles(Dir, id + ".face-*.bmp") : Array.Empty<string>())) try { File.Delete(p); } catch { } }
    public void Redo(string id) { var m = ReadMeta(id); m.Notes = "waiting"; m.Error = null; SaveMeta(id, m); Queue(id); }
}
