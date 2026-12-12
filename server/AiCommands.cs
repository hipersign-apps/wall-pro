using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 1.7b voice commands. With "Voice commands" on, the room microphone is listened to (by the captions' listener) even
/// outside meetings; a phrase that starts with the room's wake word ("Wall Pro, start the meeting") is a command.
/// English commands are recognised directly; other languages (and other wordings) go to the text model, which answers
/// with one command from the list. Nothing said outside a meeting is kept or shown.
/// The room says what it did in the caption band for a few seconds.
/// </summary>
public class AiCommands
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Room _room;
    readonly Byom _byom;
    readonly ScreenControl _screens;
    readonly EngineLink _link;
    readonly ILogger<AiCommands> _log;
    public static AiCommands? Instance;
    static readonly Actor Voice = new("voice", "Voice command", Roles.Operator);

    public AiCommands(Store store, Ai ai, Room room, Byom byom, ScreenControl screens, EngineLink link, ILogger<AiCommands> log)
    { _store = store; _ai = ai; _room = room; _byom = byom; _screens = screens; _link = link; _log = log; Instance = this; }

    public bool On => _store.Settings is { AiOn: true, AiVoiceCommands: true };

    public record Heard(DateTime At, string Text, string? Command, string Result);
    readonly LinkedList<Heard> _last = new();
    public IEnumerable<Heard> Last { get { lock (_last) return _last.ToList(); } }

    // ---------- the wake word ----------

    static string Letters(string t) => new(t.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(char.IsLetterOrDigit).ToArray());

    /// <summary>The words after the wake word, or null. Speech recognition writes "Wall Pro" many ways ("Walpro",
    /// "wall pro,", "Hey Wallpro"): the first words are compared letter by letter, allowing a small difference.</summary>
    public string? AfterWake(string text)
    {
        var wake = Letters(string.IsNullOrWhiteSpace(_store.Settings.AiWakeWord) ? "Wall Pro" : _store.Settings.AiWakeWord);
        if (wake.Length < 3) return null;
        var words = Regex.Split(text.Trim(), @"[\s,.!?:;।،。，！？]+").Where(w => w.Length > 0).ToList();
        for (int skip = 0; skip <= 1 && skip < words.Count; skip++)   // "Hey Wall Pro…", "OK Wall Pro…"
        {
            if (skip == 1 && Letters(words[0]) is not ("hey" or "hi" or "ok" or "okay" or "hello")) break;
            var acc = "";
            for (int n = skip; n < Math.Min(words.Count, skip + 3); n++)
            {
                acc += Letters(words[n]);
                if (Near(acc, wake)) return string.Join(' ', words.Skip(n + 1));
                if (acc.Length > wake.Length + 2) break;
            }
        }
        return null;
    }
    static bool Near(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length] <= (b.Length >= 6 ? 2 : 1);
    }

    static readonly Regex WallWords = new(@" (wall|layout|recall|displays?|monitors?|left|right|top|bottom|half|quarter|clear|tour|cameras? \d|confirm|cancel|go back|undo|scada)\b|[\u0600-\u06FF]", RegexOptions.Compiled);

    // ---------- the commands ----------

    public static readonly (string Id, string Says)[] List =
    {
        ("start", "start the meeting"), ("end", "end the meeting"),
        ("captions-on", "captions on"), ("captions-off", "captions off"),
        ("camera-on", "camera on"), ("camera-off", "camera off"),
        ("screens-on", "screens on"), ("screens-off", "screens off"),
        ("layout-full", "one screen big / full screen"), ("layout-side", "side by side"), ("layout-quad", "show all four"), ("layout-auto", "automatic layout"),
    };

    static string? English(string t)
    {
        t = " " + Regex.Replace(t.ToLowerInvariant(), @"[^a-z ]", " ") + " ";
        // Whole words ("on" is not "only"); stems end in * ("caption*" is also "captions").
        bool Has(params string[] w) => w.All(x => x.EndsWith('*') ? t.Contains(" " + x.TrimEnd('*')) : t.Contains(" " + x + " "));
        bool Off = Has("off") || Has("stop") || Has("hide") || Has("disable"), On = Has("on") || Has("show") || Has("start") || Has("enable");
        if (Has("caption*") || Has("subtitle*")) return Off ? "captions-off" : On ? "captions-on" : null;
        if (Has("camera*") || Has("webcam*")) return Off ? "camera-off" : On ? "camera-on" : null;
        if (Has("screen*") && (Has("turn") || Has("switch") || Has("wake") || Has("sleep") || Has("power")) && !Has("full"))
            return Off || Has("sleep") ? "screens-off" : "screens-on";
        if (Has("meeting*")) return Has("end") || Has("finish") || Has("stop") || Has("close") ? "end" : Has("start") || Has("begin") ? "start" : null;
        if (Has("side by side") || Has("side")) return "layout-side";
        if (Has("four") || Has("all") && Has("screens") || Has("quad") || Has("grid")) return "layout-quad";
        if (Has("full") || Has("big") || Has("only")) return "layout-full";
        if (Has("automatic*") || Has("auto")) return "layout-auto";
        return null;
    }

    /// <summary>Other languages and wordings: the text model picks a command (or none).</summary>
    async Task<string?> Model(string said)
    {
        if (!_ai.TextReady) return null;
        var ids = string.Join(", ", List.Select(c => c.Id));
        var answer = await _ai.Chat(
            "You control a meeting room. Someone spoke a command, in any language. Answer with exactly one id from this list, or \"none\" if it is not one of them: " + ids + ".",
            $"They said: \"{said}\"", 12);
        var id = Regex.Match(answer.ToLowerInvariant(), @"[a-z]+(-[a-z]+)?").Value;
        return List.Any(c => c.Id == id) ? id : null;
    }

    /// <summary>A final phrase from the listener. True when it was a command (so it is not kept as meeting speech).</summary>
    public async Task<bool> Handle(string text)
    {
        if (!On) return false;
        var rest = AfterWake(text);
        if (rest == null) return false;
        string? cmd = null, result;
        try
        {
            // 12 Dec 2026: video wall commands (control-room AI). They go first when the words are about the wall, a
            // wall suggestion is waiting for "confirm", or this controller has no meeting room.
            string? wallSays = null;
            if (AiWall.Instance is { } aw && (aw.VoicePending != null || WallWords.IsMatch(" " + rest.ToLowerInvariant() + " ") || Licence.Instance?.Locked("rooms") != false))
                wallSays = await aw.Voice(rest, Voice);
            if (wallSays != null) { cmd = "wall"; result = wallSays; }
            else
            {
                cmd = English(rest) ?? await Model(rest);
                result = cmd == null ? "Sorry, I did not understand." : await Run(cmd);
            }
        }
        catch (Exception e) { result = "That did not work: " + e.Message; }
        lock (_last) { _last.AddFirst(new Heard(DateTime.UtcNow, text, cmd, result)); while (_last.Count > 10) _last.RemoveLast(); }
        _store.Log(Voice, "Room", $"Voice: \"{text}\" → {result}");
        Say(result);
        return true;
    }

    async Task<string> Run(string cmd)
    {
        var s = _store.Settings;
        switch (cmd)
        {
            case "start": _room.StartMeeting(Voice); return "Meeting started";
            case "end": await _room.EndMeeting(Voice); return "Meeting ended";
            case "captions-on":
            case "captions-off":
                if (AiCaptions.Instance is not { } cap) return "Captions are not available";
                cap.Switch(cmd == "captions-on"); return cmd == "captions-on" ? "Captions on" : "Captions off";
            case "camera-on":
                if (s.RoomCamera == null && _byom.LaptopName == null) return "There is no room camera";
                if (s.RoomCamera != null) { s.RoomLayout = "camera"; _store.SaveSettings(s); _room.ApplyLayout(force: true); }
                await _byom.SetCamera(true, Voice); return "Camera on";
            case "camera-off":
                if (s.RoomLayout == "camera") { s.RoomLayout = "auto"; _store.SaveSettings(s); _room.ApplyLayout(force: true); }
                await _byom.SetCamera(false, Voice); return "Camera off";
            case "screens-on":
            case "screens-off":
                if (_store.Screens.Count == 0) return "No screens are set up to switch";
                await _screens.Power(cmd == "screens-on", Voice); return cmd == "screens-on" ? "Screens on" : "Screens off";
            default:
                if (!cmd.StartsWith("layout-")) return "Sorry, I did not understand.";
                s.RoomLayout = cmd[7..]; _store.SaveSettings(s); _room.ApplyLayout(force: true);
                return cmd switch { "layout-full" => "One screen, full size", "layout-side" => "Side by side", "layout-quad" => "Four screens", _ => "Automatic layout" };
        }
    }

    /// <summary>What the room did, in the caption band for 4 seconds.</summary>
    void Say(string what)
    {
        var s = _store.Settings;
        _link.Send(new { type = "captions", wall = string.IsNullOrEmpty(s.AiCaptionWall) ? "main" : s.AiCaptionWall, lines = new[] { "✓ " + what }, size = Math.Clamp(s.AiCaptionSize, 2, 12), pos = s.AiCaptionTop ? "top" : "bottom" });
        _ = Task.Delay(4000).ContinueWith(_ => { if (AiCaptions.Instance?.State != "listening" || AiCaptions.Instance?.ShowsCaptions != true) _link.Send(new { type = "captions", hide = true }); });
    }
}
