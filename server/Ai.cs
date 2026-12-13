using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.6 meeting-room AI: runs on the room PC itself, nothing leaves it. Two open-source programs do the work, each as
/// its own process that only listens on 127.0.0.1:
///   whisper-server (whisper.cpp, MIT): speech to text, for live captions and the meeting transcript;
///   llama-server (llama.cpp, MIT): a language model, for meeting notes (summary, decisions, action items).
/// Both are Vulkan builds, so they use AMD, Intel or NVIDIA graphics, including the built-in graphics of a mini PC,
/// and fall back to the processor when there is no usable graphics.
///
/// The programs come in the "AI pack" (a .wpa file signed with Hipersign's update key), kept in the data folder so
/// Wall Pro updates leave them alone and the installer stays small. Models are downloaded from Hugging Face or copied
/// from a folder (a USB stick for sites without internet); only the models in the catalogue below are accepted, each
/// checked against its SHA-256. The AI is off until an administrator switches it on, and needs the AI add-on.
/// </summary>
public class Ai : BackgroundService
{
    public record ModelDef(string Id, string Kind, string Name, string File, string Url, long Size, string Sha256, string Licence, string Note);

    /// <summary>Speech: Whisper (MIT). Text: Qwen (Apache 2.0), which handles English, Hindi, Arabic, Chinese, Spanish,
    /// German, Italian and French. Sizes and SHA-256 are Hugging Face's own (the file's LFS id).</summary>
    public static readonly ModelDef[] Catalog =
    {
        new("speech-turbo", "speech", "Whisper large-v3 turbo", "ggml-large-v3-turbo-q5_0.bin",
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin", 574041195,
            "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2", "MIT", "Best captions in all eight languages, including Cantonese"),
        new("speech-small", "speech", "Whisper small", "ggml-small-q5_1.bin",
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin", 190085487,
            "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb", "MIT", "For PCs without strong graphics; less accurate"),
        new("speech-base", "speech", "Whisper base", "ggml-base-q5_1.bin",
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base-q5_1.bin", 59707625,
            "422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898", "MIT", "Smallest; for trying the AI out only"),
        new("text-large", "text", "Qwen3.6 35B-A3B", "Qwen3.6-35B-A3B-UD-Q4_K_M.gguf",
            "https://huggingface.co/unsloth/Qwen3.6-35B-A3B-GGUF/resolve/main/Qwen3.6-35B-A3B-UD-Q4_K_M.gguf", 22134528992,
            "ac0e2c1189e055faa36eff361580e79c5bd6f8e76bffb4ce547f167d53e31a61", "Apache 2.0", "Best notes; needs 64 GB of shared memory or a 24 GB card"),
        new("text-standard", "text", "Qwen3.5 9B", "Qwen3.5-9B-Q4_K_M.gguf",
            "https://huggingface.co/unsloth/Qwen3.5-9B-GGUF/resolve/main/Qwen3.5-9B-Q4_K_M.gguf", 5680522464,
            "03b74727a860a56338e042c4420bb3f04b2fec5734175f4cb9fa853daf52b7e8", "Apache 2.0", "Good notes; 32 GB of memory or an 8 GB card"),
        new("text-small", "text", "Qwen3.5 4B", "Qwen3.5-4B-Q4_K_M.gguf",
            "https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/main/Qwen3.5-4B-Q4_K_M.gguf", 2740937888,
            "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4", "Apache 2.0", "Shorter, simpler notes; 16 GB of memory"),
        // 12 Dec 2026, control-room AI phase 2: vision models (Qwen2.5-VL, Apache 2.0) with their image encoders ("-proj").
        new("vision-standard", "vision", "Qwen2.5-VL 7B (vision)", "Qwen2.5-VL-7B-Instruct-Q4_K_M.gguf",
            "https://huggingface.co/ggml-org/Qwen2.5-VL-7B-Instruct-GGUF/resolve/main/Qwen2.5-VL-7B-Instruct-Q4_K_M.gguf", 4683072032,
            "9258bf05b12686d097ff3b6b18d968ab393649780aa2b3cd67fec43d50554392", "Apache 2.0", "Watching cameras and searching recordings; a 12 GB card or a separate AI box"),
        new("vision-standard-proj", "vision-proj", "Qwen2.5-VL 7B image encoder", "mmproj-Qwen2.5-VL-7B-Instruct-Q8_0.gguf",
            "https://huggingface.co/ggml-org/Qwen2.5-VL-7B-Instruct-GGUF/resolve/main/mmproj-Qwen2.5-VL-7B-Instruct-Q8_0.gguf", 853119712,
            "2ddb555391bae966e412deab9e07b58afa18bcc06930ba0f1c78a3695ab9e506", "Apache 2.0", "Needed with Qwen2.5-VL 7B"),
        new("vision-small", "vision", "Qwen2.5-VL 3B (vision)", "Qwen2.5-VL-3B-Instruct-Q4_K_M.gguf",
            "https://huggingface.co/ggml-org/Qwen2.5-VL-3B-Instruct-GGUF/resolve/main/Qwen2.5-VL-3B-Instruct-Q4_K_M.gguf", 1929901056,
            "d02fe9b69ad8cadbbd228e387667af66612c44bed29ffc8eb1e7caf9ac486c12", "Apache 2.0", "Fewer cameras, simpler descriptions; an 8 GB card"),
        new("vision-small-proj", "vision-proj", "Qwen2.5-VL 3B image encoder", "mmproj-Qwen2.5-VL-3B-Instruct-Q8_0.gguf",
            "https://huggingface.co/ggml-org/Qwen2.5-VL-3B-Instruct-GGUF/resolve/main/mmproj-Qwen2.5-VL-3B-Instruct-Q8_0.gguf", 844757728,
            "980c9b2f78c04e6cff93d277ada09e768394f112d75db3b4e9dea8a69f9fb904", "Apache 2.0", "Needed with Qwen2.5-VL 3B"),
    };

    /// <summary>12 Dec 2026, phase 2: what the vision AI needs, shown at installation, activation and on the AI page.</summary>
    public const string VisionNeeds = "Vision AI (watching cameras, searching recordings) needs, on this controller: an NVIDIA graphics card with 12 GB or more " +
        "of its own memory (RTX 4070, RTX A4000 or better) and 32 GB of memory, besides the graphics that drive the wall; about 30 cameras checked once a minute. " +
        "Or a separate Hipersign AI computer on the same network: NVIDIA RTX 4060 Ti 16 GB or better (RTX 4070 Ti Super, RTX A4000), an 8-core processor, " +
        "32 GB of memory, a 1 TB NVMe disk and gigabit Ethernet; recommended for more than 30 cameras or when the controller's card already drives a large wall.";

    readonly Store _store;
    Store store => _store;
    readonly Licence _licence;
    readonly EngineLink _link;
    readonly Health _health;
    readonly ILogger<Ai> _log;
    static readonly HttpClient Dl = new() { Timeout = Timeout.InfiniteTimeSpan };
    static readonly HttpClient Local = new() { Timeout = TimeSpan.FromMinutes(5) };

    public Ai(Store store, Licence licence, EngineLink link, Health health, ILogger<Ai> log)
    { _store = store; _licence = licence; _link = link; _health = health; _log = log; Directory.CreateDirectory(ModelsDir); }

    public string Root => Path.Combine(_store.DataDir, "ai");
    public string ModelsDir => Path.Combine(Root, "models");
    /// <summary>The AI pack's files. WALLPRO_AI_RUNTIME points elsewhere for tests (Linux builds).</summary>
    public string RuntimeDir => Environment.GetEnvironmentVariable("WALLPRO_AI_RUNTIME") is { Length: > 0 } d ? d : Path.Combine(Root, "runtime");
    static string Exe(string n) => OperatingSystem.IsWindows() ? n + ".exe" : n;
    string WhisperExe => Path.Combine(RuntimeDir, "whisper", Exe("whisper-server"));
    string LlamaExe => Path.Combine(RuntimeDir, "llama", Exe("llama-server"));
    public bool RuntimeInstalled => File.Exists(WhisperExe) && File.Exists(LlamaExe);
    public string? RuntimeVersion
    {
        get { try { var p = Path.Combine(RuntimeDir, "manifest.json"); return File.Exists(p) ? (string?)JsonNode.Parse(File.ReadAllText(p))?["version"] : RuntimeInstalled ? "local" : null; } catch { return null; } }
    }
    string ModelPath(ModelDef m) => Path.Combine(ModelsDir, m.File);
    public bool HasModel(ModelDef m) => File.Exists(ModelPath(m)) && new FileInfo(ModelPath(m)).Length == m.Size;
    public static ModelDef? Find(string? id) => Catalog.FirstOrDefault(m => m.Id == id);

    // ---------- hardware ----------

    public record Hw(string Graphics, string Kind, double MemGb, double GpuMemGb, string Tier, string Advice);

    /// <summary>What this PC can run. Built-in graphics (AMD Radeon 8060S, Intel Arc B390...) share the PC's memory,
    /// so for them the memory decides; a graphics card brings its own.</summary>
    public Hw Hardware()
    {
        var mem = _health.Now.MemTotalGb;
        string name = "", kind = "none"; double vram = 0;
        if (_link.Adapters is JsonArray ads)
            foreach (var a in ads)
            {
                if (a == null || ((bool?)a["software"] ?? false)) continue;
                var vendor = (int?)a["vendor"] ?? 0; var n = (string?)a["name"] ?? ""; var v = ((int?)a["vramMb"] ?? 0) / 1024.0;
                if (vendor == 0x1414) continue;
                // A card with its own memory beats built-in graphics.
                var k = vendor == 0x10DE || v >= 3 ? "card" : "built-in";
                if (kind == "none" || (k == "card" && kind != "card") || (k == kind && v > vram)) { name = n; kind = k; vram = v; }
            }
        var strongIgpu = kind == "built-in" && System.Text.RegularExpressions.Regex.IsMatch(name, @"8060S|8050S|8040S|Arc.*B3[0-9]0|Radeon 890M|Radeon 880M|Arc.*140V|Arc.*140T|Arc.*130V", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        string tier, advice;
        if ((kind == "card" && vram >= 20) || (strongIgpu && mem >= 60))
        { tier = "large"; advice = "This PC runs the best models: captions in every language and detailed meeting notes."; }
        else if ((kind == "card" && vram >= 7.5 && mem >= 15) || (strongIgpu && mem >= 28))
        { tier = "standard"; advice = "This PC runs good captions and meeting notes."; }
        else if (mem >= 15)
        { tier = "small"; advice = kind == "none" ? "No graphics found for the AI: it will run on the processor, slowly. Captions may lag." : "This PC runs the smaller models: captions and short notes. A mini PC with AMD Ryzen AI Max or Intel Core Ultra X7/X9 graphics does much better."; }
        else
        { tier = "none"; advice = "This PC has too little memory for the AI (16 GB is the least; 32 GB or more recommended)."; }
        return new Hw(name == "" ? "none found" : name, kind, Math.Round(mem, 1), Math.Round(vram, 1), tier, advice);
    }

    public (string speech, string text) Recommended(string tier) => tier switch
    {
        "large" => ("speech-turbo", "text-large"),
        "standard" => ("speech-turbo", "text-standard"),
        _ => ("speech-small", "text-small"),
    };

    // ---------- the two programs ----------

    class Proc
    {
        public readonly string Name;
        public Process? P; public int Port; public string Sig = ""; public string State = "stopped"; public string Detail = "";
        public DateTime Started; public bool Cpu; public int Failures; public DateTime RetryAt; public bool Ready; public string? Device;
        public readonly Queue<string> Recent = new();
        public Proc(string name) { Name = name; }
    }
    readonly Proc _speech = new("speech"), _text = new("text"), _vision = new("vision");
    readonly object _lock = new();
    readonly string _apiKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    volatile bool _kick;

    public void Kick() => _kick = true;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        CleanParts();
        while (!ct.IsCancellationRequested)
        {
            try { Tick(); } catch (Exception e) { _log.LogWarning(e, "AI"); }
            for (int i = 0; i < 20 && !_kick && !ct.IsCancellationRequested; i++) await Task.Delay(100, ct).ContinueWith(_ => { });
            _kick = false;
        }
        Stop(_speech, "Wall Pro is stopping"); Stop(_text, "Wall Pro is stopping"); Stop(_vision, "Wall Pro is stopping");
    }

    /// <summary>Why the AI cannot run now, or null.</summary>
    public string? Blocker()
    {
        var s = _store.Settings;
        if (!s.AiOn) return "The AI is switched off.";
        var lic = _licence.Ai(); if (!lic.Allowed) return lic.Message;
        if (!RuntimeInstalled) return "The AI pack is not installed: add it below (a .wpa file from Hipersign).";
        return null;
    }

    void Tick()
    {
        var s = _store.Settings;
        var block = Blocker();
        // 12 Dec 2026: each model can be switched off on its own (AI features panel, load guard).
        Keep(_speech, block ?? (s.AiSpeechOn ? null : "Speech AI is switched off (AI features)."), Find(s.AiSpeechModel) is { Kind: "speech" } sm ? sm : null, "speech");
        Keep(_text, block ?? (s.AiTextOn ? null : "Text AI is switched off (AI features)."), Find(s.AiTextModel) is { Kind: "text" } tm ? tm : null, "text");
        // Phase 2: the vision model runs here only when no separate AI box is set.
        if (s.AiVisionOn && (s.AiWatchOn || s.AiIndexRecordings) && string.IsNullOrWhiteSpace(s.AiVisionUrl)) Keep(_vision, block, Find(s.AiVisionModel) is { Kind: "vision" } vm ? vm : null, "vision");
        else if (_vision.P != null) Stop(_vision, !s.AiVisionOn || !(s.AiWatchOn || s.AiIndexRecordings) ? "Vision is switched off" : "Using the AI box");
        else { _vision.State = "stopped"; _vision.Detail = s.AiVisionOn ? "Using the AI box at " + s.AiVisionUrl : "Vision is switched off."; }
    }

    void Keep(Proc pr, string? block, ModelDef? model, string kind)
    {
        string? why = block ?? (model == null ? $"Choose a {kind} model." : !HasModel(model) ? $"Download the {model.Name} model first."
                      : model.Kind == "vision" && Find(model.Id + "-proj") is { } pj && !HasModel(pj) ? $"Download the {pj.Name} first." : null);
        if (why != null) { if (pr.P != null) Stop(pr, why); else { pr.State = "stopped"; pr.Detail = why; } return; }
        var gpu = _store.Settings.AiGpu;
        var sig = $"{model!.Id}|{gpu}";
        lock (_lock)
        {
            if (pr.P != null && !pr.P.HasExited)
            {
                if (pr.Sig == sig) { if (!pr.Ready) CheckReady(pr); return; }
                Stop(pr, "Changing model");
            }
        }
        if (DateTime.UtcNow < pr.RetryAt) return;
        // A Vulkan driver that crashes or cannot hold the model: try once more on the processor.
        var cpu = !gpu || (pr.Sig == sig && pr.Cpu) || (pr.Sig == sig && pr.Failures >= 2);
        Start(pr, model, sig, cpu);
    }

    void Start(Proc pr, ModelDef m, string sig, bool cpu)
    {
        var port = FreePort();
        var threads = Math.Max(2, Math.Min(16, Environment.ProcessorCount / 2));
        string exe, args;
        if (pr == _speech)
        {
            exe = WhisperExe;
            args = $"-m \"{ModelPath(m)}\" --host 127.0.0.1 --port {port} -t {threads}" + (cpu ? " -ng" : "");
        }
        else
        {
            exe = LlamaExe;
            var ctx = m.Kind == "vision" ? 8192 : m.Id == "text-small" ? 16384 : 32768;   // an hour of meeting is about 12,000 words
            args = $"-m \"{ModelPath(m)}\" --host 127.0.0.1 --port {port} -t {threads} -c {ctx} -ngl {(cpu ? 0 : 999)} --jinja --no-webui --api-key {_apiKey}";
            if (m.Kind == "vision" && Find(m.Id + "-proj") is { } proj) args += $" --mmproj \"{ModelPath(proj)}\"";
        }
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)!,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        if (!OperatingSystem.IsWindows()) psi.Environment["LD_LIBRARY_PATH"] = psi.WorkingDirectory;
        Process p;
        try { p = Process.Start(psi) ?? throw new Exception("did not start"); }
        catch (Exception e) { pr.State = "error"; pr.Detail = $"Could not start the {pr.Name} program: {e.Message}"; pr.RetryAt = DateTime.UtcNow.AddSeconds(30); return; }
        try { if (OperatingSystem.IsWindows()) p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }   // the wall's video comes first
        Job.Add(p);
        lock (_lock)
        {
            if (pr.Sig != sig) pr.Failures = 0;
            pr.P = p; pr.Port = port; pr.Sig = sig; pr.Cpu = cpu; pr.Started = DateTime.UtcNow; pr.Ready = false; pr.Device = null; pr.Recent.Clear();
            pr.State = "starting"; pr.Detail = $"Loading {m.Name}{(cpu ? " on the processor" : "")}…";
        }
        _log.LogInformation("AI {Name} started: {Exe} {Args}", pr.Name, exe, args.Replace(_apiKey, "***"));
        _ = Task.Run(() => Read(pr, p, p.StandardOutput));
        _ = Task.Run(() => Read(pr, p, p.StandardError));
    }

    async Task Read(Proc pr, Process p, StreamReader r)
    {
        try
        {
            while (await r.ReadLineAsync() is string line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                // "ggml_vulkan: 0 = AMD Radeon 8060S Graphics (...)" names the graphics the program found.
                var gm = System.Text.RegularExpressions.Regex.Match(line, @"ggml_(vulkan|cuda): (?:Device )?0[:=] ?(.+?)(?: \(|,|$)");
                if (gm.Success) lock (_lock) pr.Device ??= gm.Groups[2].Value.Trim();
                lock (_lock) { pr.Recent.Enqueue(line.Length > 300 ? line[..300] : line); while (pr.Recent.Count > 60) pr.Recent.Dequeue(); }
            }
        }
        catch { }
        if (r != p.StandardOutput) return;
        try { p.WaitForExit(3000); } catch { }
        lock (_lock)
        {
            if (pr.P != p || !p.HasExited) return;
            var code = (uint)p.ExitCode;
            var last = pr.Recent.LastOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase) || l.Contains("failed", StringComparison.OrdinalIgnoreCase)) ?? pr.Recent.LastOrDefault() ?? "";
            pr.P = null; pr.Ready = false; pr.Failures++;
            pr.State = "error";
            pr.Detail = $"The {pr.Name} program stopped{(last.Length > 0 ? ": " + last : code == 0xC0000135 ? ": a file it needs is missing (install the AI pack again)" : $" (exit code 0x{code:X8})")}. Starting it again.";
            if (!pr.Cpu && pr.Failures >= 2) pr.Detail += " Trying the processor instead of the graphics.";
            pr.RetryAt = DateTime.UtcNow.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(6, pr.Failures - 1))));
            _log.LogWarning("AI {Name} exited 0x{Code:X8}: {Last}", pr.Name, code, last);
        }
        Kick();
    }

    void CheckReady(Proc pr)
    {
        if (DateTime.UtcNow - pr.Started < TimeSpan.FromSeconds(1)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{pr.Port}/{(pr != _speech ? "health" : "")}");
                if (pr != _speech) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
                using var cts = new CancellationTokenSource(2000);
                using var r = await Local.SendAsync(req, cts.Token);
                if (!r.IsSuccessStatusCode) return;
                lock (_lock)
                {
                    if (pr.Ready || pr.P == null) return;
                    pr.Ready = true; pr.State = "running"; pr.Failures = 0;
                    var m = Find(pr.Sig.Split('|')[0]);
                    pr.Detail = $"{m?.Name} ready on {(pr.Cpu ? "the processor" : pr.Device != null ? pr.Device : "the processor (no usable graphics found)")} ({(DateTime.UtcNow - pr.Started).TotalSeconds:0} s to load).";
                }
                _log.LogInformation("AI {Name} ready", pr.Name);
            }
            catch { }
        });
    }

    void Stop(Proc pr, string why)
    {
        Process? p;
        lock (_lock) { p = pr.P; pr.P = null; pr.Ready = false; pr.State = "stopped"; pr.Detail = why; }
        if (p == null) return;
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(5000); } } catch { }
        _log.LogInformation("AI {Name} stopped: {Why}", pr.Name, why);
    }

    static int FreePort()
    {
        var l = new TcpListener(System.Net.IPAddress.Loopback, 0); l.Start();
        var port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return port;
    }

    object ProcView(Proc pr)
    {
        lock (_lock) return new { state = pr.State, detail = pr.Detail, processor = pr.Cpu || (pr.Ready && pr.Device == null), device = pr.Device, model = pr.Sig.Split('|')[0], recent = pr.Recent.TakeLast(12).ToArray() };
    }

    // ---------- using them (for captions and notes) ----------

    public bool SpeechReady { get { lock (_lock) return _speech.Ready && _speech.P != null; } }
    public bool TextReady { get { lock (_lock) return _text.Ready && _text.P != null; } }

    /// <summary>Speech to text. wav: 16 kHz mono PCM WAV. language: "auto" or a Whisper code (en, hi, ar, zh, yue, es, de, it, fr).</summary>
    public async Task<JsonNode?> Transcribe(byte[] wav, string language = "auto", bool translate = false, string prompt = "", CancellationToken ct = default)
    {
        int port; lock (_lock) { if (!_speech.Ready) throw new InvalidOperationException("The speech model is not ready."); port = _speech.Port; }
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(wav); file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "audio.wav");
        form.Add(new StringContent("verbose_json"), "response_format");
        form.Add(new StringContent(language), "language");
        form.Add(new StringContent("0"), "temperature");
        if (translate) form.Add(new StringContent("true"), "translate");          // captions in English, whatever is spoken
        if (prompt.Length > 0) form.Add(new StringContent(prompt.Length > 220 ? prompt[^220..] : prompt), "prompt");   // the last words, for continuity
        using var r = await Local.PostAsync($"http://127.0.0.1:{port}/inference", form, ct);
        var txt = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new Exception($"The speech model answered {(int)r.StatusCode}: {txt}");
        return JsonNode.Parse(txt);
    }

    /// <summary>One question to the language model; the answer's text.</summary>
    public async Task<string> Chat(string system, string user, int maxTokens = 1500, CancellationToken ct = default)
    {
        int port; lock (_lock) { if (!_text.Ready) throw new InvalidOperationException("The text model is not ready."); port = _text.Port; }
        using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/v1/chat/completions")
        {
            Content = JsonContent.Create(new
            {
                messages = new object[] { new { role = "system", content = system }, new { role = "user", content = user } },
                max_tokens = maxTokens, temperature = 0.3,
                chat_template_kwargs = new { enable_thinking = false },   // Qwen: answer directly, no long reasoning
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        using var r = await Local.SendAsync(req, ct);
        var txt = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new Exception($"The text model answered {(int)r.StatusCode}: {txt}");
        var content = (string?)JsonNode.Parse(txt)?["choices"]?[0]?["message"]?["content"] ?? "";
        // Some models still write their reasoning in <think> tags.
        var end = content.LastIndexOf("</think>", StringComparison.Ordinal);
        return (end >= 0 ? content[(end + 8)..] : content).Trim();
    }

    // ---------- phase 2: vision ----------

    DateTime _boxOk = DateTime.MinValue;
    /// <summary>The vision model can be asked: on this PC, or the AI box answered within the last 2 minutes.</summary>
    public bool VisionReady
    {
        get
        {
            var s = _store.Settings; if (!s.AiVisionOn) return false;
            if (!string.IsNullOrWhiteSpace(s.AiVisionUrl)) return DateTime.UtcNow - _boxOk < TimeSpan.FromMinutes(2) || BoxProbe();
            lock (_lock) return _vision.Ready && _vision.P != null;
        }
    }
    DateTime _boxTried = DateTime.MinValue;
    bool BoxProbe()
    {
        if (DateTime.UtcNow - _boxTried < TimeSpan.FromSeconds(20)) return false;
        _boxTried = DateTime.UtcNow;
        _ = Task.Run(async () =>
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, _store.Settings.AiVisionUrl.TrimEnd('/') + "/health");
                if (_store.Settings.AiVisionKey.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _store.Settings.AiVisionKey);
                using var cts = new CancellationTokenSource(4000);
                using var r = await Local.SendAsync(req, cts.Token);
                if (r.IsSuccessStatusCode) _boxOk = DateTime.UtcNow;
            }
            catch { }
        });
        return false;
    }

    /// <summary>13 Dec 2026 (Sign Pro AI): text can be written by the text model on this PC or, without it, by the vision
    /// model (this PC or the AI box), which writes text as well.</summary>
    public bool WriterReady => TextReady || VisionReady;
    public async Task<string> Write(string system, string user, int maxTokens = 900, CancellationToken ct = default)
    {
        if (TextReady) return await Chat(system, user, maxTokens, ct);
        var s = _store.Settings; string url; string key;
        if (!string.IsNullOrWhiteSpace(s.AiVisionUrl)) { url = s.AiVisionUrl.TrimEnd('/'); key = s.AiVisionKey; }
        else { int port; lock (_lock) { if (!_vision.Ready) throw new InvalidOperationException("No AI model is running."); port = _vision.Port; } url = $"http://127.0.0.1:{port}"; key = _apiKey; }
        using var req = new HttpRequestMessage(HttpMethod.Post, url + "/v1/chat/completions")
        {
            // Sent with its length (not chunked), which every llama-server version and proxy in front of an AI box accepts.
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                messages = new object[] { new { role = "system", content = system }, new { role = "user", content = user } },
                max_tokens = maxTokens, temperature = 0.4,
            }), Encoding.UTF8, "application/json")
        };
        if (key.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var r = await Local.SendAsync(req, ct);
        var txt = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new Exception($"The AI model answered {(int)r.StatusCode}: {(txt.Length > 300 ? txt[..300] : txt)}");
        if (!string.IsNullOrWhiteSpace(s.AiVisionUrl)) _boxOk = DateTime.UtcNow;
        var content = (string?)JsonNode.Parse(txt)?["choices"]?[0]?["message"]?["content"] ?? "";
        var end = content.LastIndexOf("</think>", StringComparison.Ordinal);
        return (end >= 0 ? content[(end + 8)..] : content).Trim();
    }

    /// <summary>One picture and a question to the vision model (this PC or the AI box); the answer's text.</summary>
    public async Task<string> Look(byte[] jpeg, string system, string question, int maxTokens = 300, CancellationToken ct = default, string mime = "image/jpeg")
    {
        var s = _store.Settings; string url; string key;
        if (!string.IsNullOrWhiteSpace(s.AiVisionUrl)) { url = s.AiVisionUrl.TrimEnd('/'); key = s.AiVisionKey; }
        else { int port; lock (_lock) { if (!_vision.Ready) throw new InvalidOperationException("The vision model is not ready."); port = _vision.Port; } url = $"http://127.0.0.1:{port}"; key = _apiKey; }
        using var req = new HttpRequestMessage(HttpMethod.Post, url + "/v1/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                messages = new object[]
                {
                    new { role = "system", content = system },
                    new { role = "user", content = new object[] { new { type = "image_url", image_url = new { url = $"data:{mime};base64," + Convert.ToBase64String(jpeg) } }, new { type = "text", text = question } } },
                },
                max_tokens = maxTokens, temperature = 0.1,
            }), Encoding.UTF8, "application/json")   // with its length, not chunked (as Write)
        };
        if (key.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var r = await Local.SendAsync(req, ct);
        var txt = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new Exception($"The vision model answered {(int)r.StatusCode}: {(txt.Length > 300 ? txt[..300] : txt)}");
        if (!string.IsNullOrWhiteSpace(s.AiVisionUrl)) _boxOk = DateTime.UtcNow;
        var content = (string?)JsonNode.Parse(txt)?["choices"]?[0]?["message"]?["content"] ?? "";
        var end = content.LastIndexOf("</think>", StringComparison.Ordinal);
        return (end >= 0 ? content[(end + 8)..] : content).Trim();
    }

    /// <summary>The AI test on the console: the speech model hears a sample, the text model answers a short question.</summary>
    public async Task<object> Test()
    {
        string speech, text;
        var sample = Path.Combine(RuntimeDir, "samples", "jfk.wav");
        var sw = Stopwatch.StartNew();
        try
        {
            if (!SpeechReady) speech = "not ready";
            else if (!File.Exists(sample)) speech = "ready (no sample in the AI pack to test with)";
            else
            {
                var j = await Transcribe(await File.ReadAllBytesAsync(sample), "en");
                speech = $"heard \"{System.Text.RegularExpressions.Regex.Replace((string?)j?["text"] ?? "", @"\s+", " ").Trim()}\" in {sw.Elapsed.TotalSeconds:0.0} s ({(string?)j?["language"] ?? "?"})";
            }
        }
        catch (Exception e) { speech = "failed: " + e.Message; }
        sw.Restart();
        try
        {
            text = !TextReady ? "not ready"
                : $"answered \"{await Chat("You are the meeting assistant of a meeting room. Answer in one short sentence.", "Say hello to the people in the meeting room, in English and in Hindi.", 80)}\" in {sw.Elapsed.TotalSeconds:0.0} s";
        }
        catch (Exception e) { text = "failed: " + e.Message; }
        return new { speech, text };
    }

    // ---------- models: download and copy ----------

    public class Download { public string Id = ""; public long Done; public long Total; public string State = "downloading"; public string? Error; public CancellationTokenSource Cts = new(); public DateTime Started = DateTime.UtcNow; }
    readonly ConcurrentDictionary<string, Download> _dl = new();

    void CleanParts() { try { foreach (var f in Directory.GetFiles(ModelsDir, "*.tmp")) File.Delete(f); } catch { } }

    public string? StartDownload(string id)
    {
        var m = Find(id); if (m == null) return "No such model.";
        if (HasModel(m)) return "This model is already on this PC.";
        if (_dl.TryGetValue(id, out var cur) && cur.State is "downloading" or "checking") return null;
        var free = FreeGb();
        long have = 0; try { var pp = ModelPath(m) + ".part"; if (File.Exists(pp)) have = new FileInfo(pp).Length; } catch { }
        if (free != null && free < (m.Size - have) / 1e9 + 1) return $"Not enough disk space: {m.Name} needs {(m.Size - have) / 1e9:0.#} GB more, the data drive has {free:0.#} GB free (keep 1 GB spare).";
        var d = new Download { Id = id, Total = m.Size };
        _dl[id] = d;
        _ = Task.Run(() => Fetch(m, d));
        return null;
    }

    public void CancelDownload(string id) { if (_dl.TryGetValue(id, out var d)) { d.Cts.Cancel(); } }

    double? FreeGb() { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(ModelsDir))!).AvailableFreeSpace / 1e9; } catch { return null; } }

    /// <summary>Downloads to a .part file that survives a restart (so a 22 GB model resumes), then checks the SHA-256.</summary>
    async Task Fetch(ModelDef m, Download d)
    {
        var part = ModelPath(m) + ".part";
        try
        {
            for (int attempt = 1; ; attempt++)
            {
                long have = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (have > m.Size) { File.Delete(part); have = 0; }
                d.Done = have;
                if (have < m.Size)
                {
                    try
                    {
                        using var req = new HttpRequestMessage(HttpMethod.Get, m.Url);
                        req.Headers.UserAgent.ParseAdd("HipersignWallPro/1.6");
                        if (have > 0) req.Headers.Range = new RangeHeaderValue(have, null);
                        using var r = await Dl.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, d.Cts.Token);
                        if (have > 0 && r.StatusCode != System.Net.HttpStatusCode.PartialContent) { have = 0; d.Done = 0; }
                        if (!r.IsSuccessStatusCode) throw new HttpRequestException($"{(int)r.StatusCode} {r.ReasonPhrase}");
                        await using var src = await r.Content.ReadAsStreamAsync(d.Cts.Token);
                        await using var dst = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
                        var buf = new byte[1 << 20]; int n;
                        while ((n = await src.ReadAsync(buf, d.Cts.Token)) > 0) { await dst.WriteAsync(buf.AsMemory(0, n), d.Cts.Token); d.Done += n; }
                    }
                    catch (Exception e) when (e is HttpRequestException or IOException && !d.Cts.IsCancellationRequested && attempt < 6)
                    {
                        d.Error = $"Connection dropped ({e.Message}); trying again…";
                        await Task.Delay(TimeSpan.FromSeconds(5 * attempt), d.Cts.Token);
                        continue;
                    }
                }
                break;
            }
            d.Error = null; d.State = "checking";
            if (await Sha(part, d.Cts.Token) != m.Sha256)
            { File.Delete(part); throw new Exception("The downloaded file is damaged (its SHA-256 does not match). Try again."); }
            File.Move(part, ModelPath(m), true);
            d.State = "done"; _log.LogInformation("AI model {Model} downloaded", m.Id);
            _store.Log(Actor.System, "AI", $"Downloaded the {m.Name} model");
            Kick();
        }
        catch (OperationCanceledException) { d.State = "cancelled"; d.Error = "Download stopped. Start it again to carry on where it stopped."; }
        catch (Exception e) { d.State = "error"; d.Error = e.Message; _log.LogWarning(e, "AI model download {Model}", m.Id); }
    }

    static async Task<string> Sha(string path, CancellationToken ct)
    {
        await using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        return Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).ToLowerInvariant();
    }

    /// <summary>Copies catalogue models found in a folder (a USB stick or a network share), checking each.</summary>
    public async Task<(List<string> copied, List<string> problems)> Import(string folder)
    {
        var copied = new List<string>(); var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) { problems.Add($"The folder {folder} was not found on this PC."); return (copied, problems); }
        foreach (var m in Catalog)
        {
            var src = Directory.EnumerateFiles(folder, m.File, SearchOption.AllDirectories).FirstOrDefault();
            if (src == null || HasModel(m)) continue;
            if (new FileInfo(src).Length != m.Size) { problems.Add($"{m.File} is not the expected size; skipped."); continue; }
            var tmp = ModelPath(m) + ".tmp";
            try
            {
                await using (var i = File.OpenRead(src)) await using (var o = File.Create(tmp)) await i.CopyToAsync(o);
                if (await Sha(tmp, default) != m.Sha256) { File.Delete(tmp); problems.Add($"{m.File} is damaged or a different file (SHA-256 does not match); skipped."); continue; }
                File.Move(tmp, ModelPath(m), true); copied.Add(m.Name);
            }
            catch (Exception e) { try { File.Delete(tmp); } catch { } problems.Add($"{m.File}: {e.Message}"); }
        }
        if (copied.Count == 0 && problems.Count == 0) problems.Add("No Wall Pro AI models were found in that folder (it looks for the file names listed here).");
        if (copied.Count > 0) { _store.Log(Actor.System, "AI", "Copied AI models: " + string.Join(", ", copied)); Kick(); }
        return (copied, problems);
    }

    public string? DeleteModel(string id)
    {
        var m = Find(id); if (m == null) return "No such model.";
        var s = _store.Settings;
        if (s.AiOn && (s.AiSpeechModel == id || s.AiTextModel == id)) { if (m.Kind == "speech") Stop(_speech, "Model removed"); else Stop(_text, "Model removed"); }
        try { File.Delete(ModelPath(m)); File.Delete(ModelPath(m) + ".part"); } catch (Exception e) { return e.Message; }
        _dl.TryRemove(id, out _);
        return null;
    }

    // ---------- the AI pack ----------

    /// <summary>Installs an AI pack: a zip with manifest.json (product "Hipersign Wall Pro AI", version, files with
    /// SHA-256), manifest.sig (Hipersign's update key) and the files under files/.</summary>
    public string? InstallPack(string zipPath, out string? version)
    {
        version = null;
        try
        {
            using var z = ZipFile.OpenRead(zipPath);
            var me = z.GetEntry("manifest.json"); var se = z.GetEntry("manifest.sig");
            if (me == null) return "This is not a Wall Pro AI pack (no manifest).";
            byte[] mb; using (var ms = new MemoryStream()) { using var s = me.Open(); s.CopyTo(ms); mb = ms.ToArray(); }
            string? sig = null; if (se != null) { using var r = new StreamReader(se.Open()); sig = r.ReadToEnd(); }
            if (!Updates.Verify(mb, sig)) return se == null ? "The AI pack is not signed by Hipersign." : "The AI pack's signature is not valid: it was changed or was not made by Hipersign.";
            var man = JsonSerializer.Deserialize<Updates.Manifest>(mb, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (man == null || man.Product != "Hipersign Wall Pro AI" || man.Files.Count == 0) return "The AI pack's manifest is not complete.";
            if (man.Files.Any(f => string.IsNullOrWhiteSpace(f.Path) || f.Path.Contains('\\') || f.Path.Contains(':') || f.Path.StartsWith('/') || f.Path.Split('/').Any(x => x is "" or "." or "..")))
                return "The AI pack names a file outside its folder.";
            var root = Path.Combine(Root, "runtime");
            var stage = root + ".new";
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            Directory.CreateDirectory(stage);
            foreach (var f in man.Files)
            {
                var e = z.GetEntry("files/" + f.Path) ?? throw new Exception($"The AI pack is missing {f.Path}.");
                var dst = Path.Combine(stage, f.Path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                using (var i = e.Open()) using (var o = File.Create(dst)) i.CopyTo(o);
                if (!OperatingSystem.IsWindows() && (f.Path.StartsWith("whisper/") || f.Path.StartsWith("llama/")))
                    File.SetUnixFileMode(dst, (UnixFileMode)0b111_101_101);   // zip files keep no execute bit (tests on Linux)
                using (var h = File.OpenRead(dst)) if (Convert.ToHexString(SHA256.HashData(h)).ToLowerInvariant() != f.Sha256.ToLowerInvariant()) throw new Exception($"{f.Path} in the AI pack is damaged.");
            }
            File.WriteAllBytes(Path.Combine(stage, "manifest.json"), mb);
            // Swap: the running programs hold their files open.
            Stop(_speech, "Installing the AI pack"); Stop(_text, "Installing the AI pack");
            var old = root + ".old";
            if (Directory.Exists(old)) Directory.Delete(old, true);
            if (Directory.Exists(root)) Directory.Move(root, old);
            Directory.Move(stage, root);
            try { Directory.Delete(old, true); } catch { }
            version = man.Version;
            _speech.Failures = _text.Failures = 0; _speech.RetryAt = _text.RetryAt = default;
            Kick();
            return null;
        }
        catch (InvalidDataException) { return "The file is not a Wall Pro AI pack (not a zip)."; }
        catch (Exception e) { try { var st = Path.Combine(Root, "runtime.new"); if (Directory.Exists(st)) Directory.Delete(st, true); } catch { } return "The AI pack could not be installed: " + e.Message; }
    }

    // ---------- the console ----------

    public object View()
    {
        var s = _store.Settings; var hw = Hardware(); var (rs, rt) = Recommended(hw.Tier);
        return new
        {
            on = s.AiOn, speechModel = s.AiSpeechModel, textModel = s.AiTextModel, gpu = s.AiGpu, notesDays = s.AiNotesDays, faces = s.AiFaces,
            captionsAuto = s.AiCaptionsAuto, language = s.AiLanguage, captionsEnglish = s.AiCaptionsEnglish, mic = s.AiMic, captionsOnWall = s.AiCaptionsOnWall,
            captionWall = s.AiCaptionWall, captionSize = s.AiCaptionSize, captionTop = s.AiCaptionTop, captionLines = s.AiCaptionLines,
            captions = AiCaptions.Instance?.View(),
            notes = s.AiNotes, notesEmail = s.AiNotesEmail, notesTo = s.AiNotesTo, notesToOrganizer = s.AiNotesToOrganizer, notesEnglish = s.AiNotesEnglish,
            mailReady = !string.IsNullOrWhiteSpace(s.SmtpHost),
            speakers = s.AiSpeakers, voices = s.AiVoices, captionNames = s.AiCaptionNames,
            faceModel = AiFaces.Instance?.Status(),
            presence = s.AiPresence, wakeOnEntry = s.AiWakeOnEntry, emptyMin = s.AiEmptyMin, checkInMin = s.CalCheckInMin, calendar = s.CalSource, camera = s.RoomCamera != null,
            presenceStatus = AiPresence.Instance?.Status(),
            voiceCommands = s.AiVoiceCommands, wakeWord = s.AiWakeWord,
            erpUrl = s.AiErpUrl, erpKey = s.AiErpKey, erpSecretSet = !string.IsNullOrEmpty(s.AiErpSecret), erpDoctype = s.AiErpDoctype, erpAuto = s.AiErpAuto,
            shiftTimes = s.AiShiftTimes, shiftEmail = s.AiShiftEmail, mcp = s.AiMcp, mcpNotes = s.AiMcpNotes,
            framing = s.AiFraming, ptzTrack = s.AiPtzTrack, framingStatus = AiFraming.Instance?.Status(),
            cameraPtz = s.RoomCamera is string rcid && store.Sources.FirstOrDefault(x => x.Id == rcid) is Source rcs && (!string.IsNullOrWhiteSpace(rcs.Visca) || rcs.Ptz && rcs.Onvif != null),
            commands = AiCommands.List.Select(c => c.Says), heard = AiCommands.Instance?.Last,
            speakerModel = AiCaptions.Instance?.Speakers is { } sp ? new { available = sp.Available, error = sp.Error, remembered = sp.Voices().Select(v => new { v.Name, v.Updated }) } : null,
            licence = _licence.Ai(), hardware = hw, recommended = new { speech = rs, text = rt },
            runtime = new { installed = RuntimeInstalled, version = RuntimeVersion },
            blocker = Blocker(), freeGb = FreeGb() is double f ? Math.Round(f, 1) : (double?)null,
            speech = ProcView(_speech), text = ProcView(_text), vision = ProcView(_vision), visionNeeds = VisionNeeds,
            visionOn = s.AiVisionOn, visionModel = s.AiVisionModel, visionUrl = s.AiVisionUrl, visionKeySet = s.AiVisionKey.Length > 0, visionReady = VisionReady,
            watchOn = s.AiWatchOn, watchSec = s.AiWatchSec, watchSources = s.AiWatchSources, indexRecordings = s.AiIndexRecordings, indexEverySec = s.AiIndexEverySec,
            models = Catalog.Select(m =>
            {
                _dl.TryGetValue(m.Id, out var d);
                long partial = 0; try { var p = ModelPath(m) + ".part"; if (File.Exists(p)) partial = new FileInfo(p).Length; } catch { }
                return new
                {
                    m.Id, m.Kind, m.Name, m.File, m.Size, m.Licence, m.Note, installed = HasModel(m),
                    download = d == null ? null : new { d.State, d.Done, d.Total, d.Error },
                    partial = partial > 0 && d?.State is not ("downloading" or "checking") ? partial : 0,
                };
            }),
        };
    }

    public static Ai? Instance;
}
