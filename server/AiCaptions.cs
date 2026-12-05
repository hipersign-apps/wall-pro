using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 1.6b live captions. The room microphone is read with ffmpeg (16 kHz mono), split into phrases where people pause
/// (an energy-based voice detector that follows the room's noise level), and each phrase goes to the speech model:
/// every 1.2 s while someone speaks (the caption grows as they talk) and once more when they pause (the final text).
/// Captions show in a band on the wall (engine "captions" message); final lines also go to the meeting transcript
/// (ai/meetings/*.jsonl, kept for the set number of days) that 1.6c turns into meeting notes.
/// Captions run during meetings when "Captions during meetings" is set, or when someone switches them on.
/// </summary>
public class AiCaptions : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Room _room;
    readonly EngineLink _link;
    readonly ILogger<AiCaptions> _log;
    readonly object _lock = new();

    public AiCaptions(Store store, Ai ai, Room room, EngineLink link, ILogger<AiCaptions> log) { _store = store; _ai = ai; _room = room; _link = link; _log = log; Instance = this; Speakers = new AiSpeakers(ai, store, log); }
    /// <summary>1.6d: who said each final phrase.</summary>
    public readonly AiSpeakers Speakers;
    public static AiCaptions? Instance;

    /// <summary>Someone's choice for this meeting (panel or console): null = follow the setting.</summary>
    bool? _manual;
    DateTime? _manualMeeting;
    public void Switch(bool on) { lock (_lock) { _manual = on; _manualMeeting = _room.MeetingSince; } _kick = true; }
    volatile bool _kick;

    public bool Wanted
    {
        get
        {
            var s = _store.Settings;
            lock (_lock)
            {
                // A choice made in one meeting does not carry over to the next.
                if (_manual != null && _manualMeeting != _room.MeetingSince) _manual = null;
                return _manual ?? (s.AiCaptionsAuto && _room.MeetingSince != null);
            }
        }
    }

    string _state = "off", _detail = "";
    readonly List<string> _finals = new();      // display lines already final
    string _partial = "";
    DateTime _lastShown;
    string? _meetingFile;
    public string? Language { get; private set; }
    public string State { get { lock (_lock) return _state; } }
    /// <summary>1.7b: captions are shown (and kept); otherwise the listener only runs for voice commands.</summary>
    public bool ShowsCaptions => Wanted;
    bool Listen => Wanted || AiCommands.Instance?.On == true;

    public object View()
    {
        lock (_lock) return new { state = _state, detail = _detail, on = Wanted, manual = _manual, lines = Lines(), language = Language };
    }

    List<string> Lines()
    {
        var all = _finals.TakeLast(3).ToList();
        if (_partial.Length > 0) all.AddRange(Wrap(_partial));
        return all.TakeLast(Math.Clamp(_store.Settings.AiCaptionLines, 1, 3)).ToList();
    }

    // ---------- the microphone ----------

    public static string FfmpegPath => Environment.GetEnvironmentVariable("WALLPRO_FFMPEG") is { Length: > 0 } f ? f
        : Path.Combine(Updates.AppDir, "operator", OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");

    /// <summary>The microphones Windows offers (DirectShow names), for the console.</summary>
    public static async Task<List<string>> Microphones()
    {
        var list = new List<string>();
        if (!OperatingSystem.IsWindows() || !File.Exists(FfmpegPath)) return list;
        try
        {
            var p = Process.Start(new ProcessStartInfo(FfmpegPath, "-hide_banner -list_devices true -f dshow -i dummy")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, StandardErrorEncoding = Encoding.UTF8 })!;
            var txt = await p.StandardError.ReadToEndAsync(); await p.WaitForExitAsync();
            foreach (Match m in Regex.Matches(txt, "\"([^\"]+)\" \\(audio\\)")) if (!list.Contains(m.Groups[1].Value)) list.Add(m.Groups[1].Value);
        }
        catch { }
        return list;
    }

    async Task<string> InputArgs()
    {
        // Tests: a file played in real time.
        if (Environment.GetEnvironmentVariable("WALLPRO_AI_AUDIO") is { Length: > 0 } t) return t;
        var mic = _store.Settings.AiMic;
        if (string.IsNullOrWhiteSpace(mic)) mic = (await Microphones()).FirstOrDefault() ?? throw new Exception("No microphone found. Connect the room microphone (or a webcam with one).");
        return $"-f dshow -audio_buffer_size 50 -i audio=\"{mic.Replace("\"", "")}\"";
    }

    // ---------- the loop ----------

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var lastClean = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            if (DateTime.UtcNow - lastClean > TimeSpan.FromHours(6)) { CleanOld(); lastClean = DateTime.UtcNow; }
            if (Listen && _ai.SpeechReady)
            {
                try { await Run(ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception e) { Set("error", e.Message); _log.LogWarning("Captions: {Error}", e.Message); Hide(); await Delay(10000, ct); }
            }
            else
            {
                Set(Listen ? "waiting" : "off", Listen ? "Waiting for the speech model (Meeting room → Meeting-room AI)." : _store.Settings.AiOn ? "Captions are off." : "The meeting-room AI is off.");
                await Delay(1000, ct);
            }
        }
        Hide();
    }

    async Task Delay(int ms, CancellationToken ct) { for (int i = 0; i < ms / 100 && !_kick && !ct.IsCancellationRequested; i++) await Task.Delay(100, ct).ContinueWith(_ => { }); _kick = false; }

    void Set(string state, string detail) { lock (_lock) { _state = state; _detail = detail; } }

    const int Rate = 16000, Frame = 320;   // 20 ms

    async Task Run(CancellationToken outer)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(outer);
        var args = $"-hide_banner -loglevel error -nostdin {await InputArgs()} -vn -ac 1 -ar {Rate} -f s16le -";
        var psi = new ProcessStartInfo(FfmpegPath, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (!File.Exists(FfmpegPath)) throw new Exception("ffmpeg is missing (reinstall Wall Pro).");
        using var p = Process.Start(psi) ?? throw new Exception("Could not start the microphone reader.");
        Job.Add(p);
        var err = new StringBuilder();
        _ = Task.Run(async () => { try { while (await p.StandardError.ReadLineAsync() is string l) lock (err) { if (err.Length < 2000) err.AppendLine(l); } } catch { } });
        Set("listening", Wanted ? "Listening to the room microphone." : "Listening for voice commands only (no captions, nothing kept).");
        _log.LogInformation("Captions started ({Args})", args);
        lock (_lock) { _finals.Clear(); _partial = ""; }
        var stream = p.StandardOutput.BaseStream;
        var buf = new byte[Frame * 2];
        var seg = new List<short>(Rate * 16);
        var preroll = new Queue<short[]>();
        double noise = 0.003;                    // RMS, follows the room's quiet level
        bool speaking = false; int silentFrames = 0, voicedFrames = 0;
        Task? pending = null; DateTime lastPartial = DateTime.MinValue;
        using var reg = cts.Token.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch { } });
        _ = Task.Run(async () => { try { while (!cts.IsCancellationRequested) { await Task.Delay(500); if (!Listen || !_ai.SpeechReady || _kick) { _kick = false; cts.Cancel(); } } } catch { } });
        try
        {
            while (!cts.IsCancellationRequested)
            {
                int got = 0;
                while (got < buf.Length) { var n = await stream.ReadAsync(buf.AsMemory(got), cts.Token); if (n == 0) break; got += n; }
                if (got < buf.Length) { if (cts.IsCancellationRequested) break; string e; lock (err) e = err.ToString().Trim(); throw new Exception("The microphone stopped" + (e.Length > 0 ? ": " + e.Split('\n').Last() : ".")); }
                var f = new short[Frame];
                Buffer.BlockCopy(buf, 0, f, 0, buf.Length);
                double sum = 0; foreach (var v in f) sum += (double)v * v;
                var rms = Math.Sqrt(sum / Frame) / 32768.0;
                var voiced = rms > Math.Max(0.004, noise * 3.2);
                if (!voiced) noise = noise * 0.995 + rms * 0.005; else noise = Math.Min(noise * 1.0005, 0.05);   // slow drift up during long speech
                if (!speaking)
                {
                    preroll.Enqueue(f); while (preroll.Count > 15) preroll.Dequeue();   // 300 ms before the voice starts
                    if (voiced && ++voicedFrames >= 3) { speaking = true; silentFrames = 0; seg.Clear(); foreach (var q in preroll) seg.AddRange(q); preroll.Clear(); }
                    else if (!voiced) voicedFrames = 0;
                    if (!speaking && _partial.Length == 0 && DateTime.UtcNow - _lastShown > TimeSpan.FromSeconds(8)) FadeOut();
                    continue;
                }
                seg.AddRange(f);
                silentFrames = voiced ? 0 : silentFrames + 1;
                var segSec = seg.Count / (double)Rate;
                var end = silentFrames >= 35 || segSec >= 14;   // a 0.7 s pause, or a long run without one
                if (end)
                {
                    if (pending != null) await pending;
                    var audio = seg.ToArray(); seg.Clear(); speaking = false; voicedFrames = 0;
                    if (audio.Length > Rate * 0.5) await Transcribe(audio, true, cts.Token);
                    else { lock (_lock) _partial = ""; Show(); }
                    pending = null;
                }
                else if (Wanted && (pending == null || pending.IsCompleted) && segSec > 1.0 && DateTime.UtcNow - lastPartial > TimeSpan.FromSeconds(1.2))
                {
                    lastPartial = DateTime.UtcNow;
                    var audio = seg.ToArray();
                    pending = Transcribe(audio, false, cts.Token);
                }
            }
        }
        finally
        {
            try { cts.Cancel(); } catch { }
            try { if (!p.HasExited) p.Kill(true); } catch { }
            lock (_lock) { _finals.Clear(); _partial = ""; }
            Hide();
            Set(Wanted ? "stopped" : "off", Wanted ? "Captions stopped." : "Captions are off.");
            _log.LogInformation("Captions stopped");
        }
    }

    async Task Transcribe(short[] pcm, bool final, CancellationToken ct)
    {
        try
        {
            var s = _store.Settings;
            string prompt; lock (_lock) prompt = string.Join(" ", _finals.TakeLast(2));
            var j = await _ai.Transcribe(Wav(pcm), s.AiLanguage is { Length: > 0 } l ? l : "auto", s.AiCaptionsEnglish, prompt, ct);
            var text = Clean((string?)j?["text"] ?? "");
            Language = (string?)j?["language"] ?? Language;
            // 1.7b: "Wall Pro, …" is a command for the room, not meeting speech.
            if (final && text.Length > 0 && AiCommands.Instance is { On: true } cmds && await cmds.Handle(text)) { lock (_lock) _partial = ""; Show(); return; }
            if (!Wanted) return;
            (int n, string? known)? who = null;
            if (final && text.Length > 0)
            {
                PrepareMeeting();
                try { who = await Task.Run(() => Speakers.Who(pcm), ct); } catch (Exception e) when (e is not OperationCanceledException) { _log.LogDebug("Speakers: {Error}", e.Message); }
            }
            lock (_lock)
            {
                if (final)
                {
                    _partial = "";
                    var shown = who is { } w && s.AiCaptionNames ? $"{w.known ?? $"Speaker {w.n}"}: {text}" : text;
                    if (text.Length > 0) { _finals.AddRange(Wrap(shown)); while (_finals.Count > 6) _finals.RemoveAt(0); }
                }
                else _partial = text;
            }
            if (final && text.Length > 0) Record(text, who);
            Show();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) { _log.LogDebug("Captions transcribe: {Error}", e.Message); }
    }

    /// <summary>Whisper's notes about sound ("[MUSIC]", "(applause)") and its usual inventions on near-silence go.</summary>
    static readonly string[] Ghosts = { "thank you.", "thanks for watching!", "thank you for watching.", "you", ".", "bye.", "subtitles by the amara.org community" };
    static string Clean(string t)
    {
        t = Regex.Replace(t, @"\[[^\]]*\]|\([^)]*\)|♪+|\*[^*]*\*", " ");
        t = Regex.Replace(t, @"\s+", " ").Trim();
        return Ghosts.Contains(t.ToLowerInvariant()) ? "" : t;
    }

    /// <summary>Splits text into lines that fit the band: about 60 characters, or 28 for Chinese (no spaces).</summary>
    static IEnumerable<string> Wrap(string text)
    {
        var cjk = text.Count(c => c >= 0x3000 && c <= 0x9FFF) > text.Length / 3;
        var max = cjk ? 28 : 62;
        if (cjk) { for (int i = 0; i < text.Length; i += max) yield return text.Substring(i, Math.Min(max, text.Length - i)); yield break; }
        var line = new StringBuilder();
        foreach (var w in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + w.Length > max) { yield return line.ToString(); line.Clear(); }
            if (line.Length > 0) line.Append(' ');
            line.Append(w);
        }
        if (line.Length > 0) yield return line.ToString();
    }

    static byte[] Wav(short[] pcm)
    {
        using var ms = new MemoryStream(44 + pcm.Length * 2);
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + pcm.Length * 2); w.Write("WAVE"u8); w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(pcm.Length * 2);
        foreach (var v in pcm) w.Write(v);
        return ms.ToArray();
    }

    // ---------- the wall ----------

    void Show()
    {
        var s = _store.Settings;
        List<string> lines; lock (_lock) lines = Lines();
        _lastShown = DateTime.UtcNow;
        if (!s.AiCaptionsOnWall || !Wanted) return;
        _link.Send(new { type = "captions", wall = string.IsNullOrEmpty(s.AiCaptionWall) ? "main" : s.AiCaptionWall, lines, size = Math.Clamp(s.AiCaptionSize, 2, 12), pos = s.AiCaptionTop ? "top" : "bottom" });
    }
    /// <summary>Sample captions for 8 seconds, to check their size and place on the wall.</summary>
    public void Preview()
    {
        var s = _store.Settings;
        var lines = new List<string> { "Good morning everyone, let's start with the sales figures.", "सुप्रभात सभी को · صباح الخير جميعاً · 大家早上好" }.TakeLast(Math.Clamp(s.AiCaptionLines, 1, 3)).ToList();
        _link.Send(new { type = "captions", wall = string.IsNullOrEmpty(s.AiCaptionWall) ? "main" : s.AiCaptionWall, lines, size = Math.Clamp(s.AiCaptionSize, 2, 12), pos = s.AiCaptionTop ? "top" : "bottom" });
        _ = Task.Delay(8000).ContinueWith(_ => { if (_state != "listening") Hide(); });
    }
    void FadeOut() { lock (_lock) { if (_finals.Count == 0) return; _finals.Clear(); } Hide(); }
    void Hide() => _link.Send(new { type = "captions", hide = true });

    // ---------- the transcript ----------

    string MeetingsDir => Path.Combine(_ai.Root, "meetings");
    public string? CurrentTranscript => _meetingFile;
    /// <summary>At End meeting: this meeting's transcript, and the next words start a new one.</summary>
    public string? TakeMeeting() { var f = _meetingFile; _meetingFile = null; if (f != null) SaveVoices(f); Speakers.NewMeeting(); return f; }

    /// <summary>With "Remember voices" on, each person's voice print of the meeting is kept with it (so a name given
    /// later can be remembered), and deleted with it.</summary>
    void SaveVoices(string transcript)
    {
        if (!_store.Settings.AiVoices) return;
        try
        {
            var people = Speakers.People.Select(p => new { n = p.N, count = p.Count, print = p.Sum }).ToList();
            if (people.Count > 0) File.WriteAllText(Path.ChangeExtension(transcript, ".voices.json"), System.Text.Json.JsonSerializer.Serialize(people));
        }
        catch { }
    }

    string FileFor() => Path.Combine(MeetingsDir, $"{(_room.MeetingSince ?? DateTime.UtcNow.Date).ToLocalTime():yyyy-MM-dd_HHmm}.jsonl");

    /// <summary>A new meeting's first words: the people heard so far belong to the last one.</summary>
    void PrepareMeeting() { if (_meetingFile != FileFor()) { if (_meetingFile != null) SaveVoices(_meetingFile); Speakers.NewMeeting(); } }

    void Record(string text, (int n, string? known)? who)
    {
        try
        {
            var file = FileFor();
            Directory.CreateDirectory(MeetingsDir);
            var o = new JsonObject { ["at"] = DateTime.UtcNow.ToString("o"), ["text"] = text, ["lang"] = Language };
            if (who is { } w) { o["spk"] = w.n; if (w.known != null) o["name"] = w.known; }
            var line = o.ToJsonString();
            File.AppendAllText(file, line + "\n", new UTF8Encoding(false));
            _meetingFile = file;
        }
        catch (Exception e) { _log.LogWarning("Transcript: {Error}", e.Message); }
    }

    /// <summary>Transcripts and notes older than the set number of days are deleted.</summary>
    void CleanOld()
    {
        try
        {
            if (!Directory.Exists(MeetingsDir)) return;
            var cut = DateTime.UtcNow.AddDays(-Math.Clamp(_store.Settings.AiNotesDays, 1, 365));
            foreach (var f in Directory.GetFiles(MeetingsDir)) if (File.GetLastWriteTimeUtc(f) < cut) File.Delete(f);
        }
        catch { }
    }
}
