using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// 1.6d who spoke when. Each finished phrase of the captions gets a "voice print" (a speaker embedding from the
/// 3D-Speaker CAM++ model, run by sherpa-onnx, both Apache 2.0, in the AI pack's speakers/ folder). Phrases whose
/// voice prints are close belong to the same person: Speaker 1, Speaker 2... for the meeting. An administrator can
/// name them afterwards; with "Remember voices" switched on (off by default) a named voice is known in later meetings.
/// Voice prints identify people, so they are only kept when that setting is on, and are deleted with the meeting.
/// </summary>
public sealed class AiSpeakers : IDisposable
{
    readonly Ai _ai;
    readonly Store _store;
    readonly ILogger _log;
    IntPtr _ex;
    int _dim;
    string? _loadedFrom;
    readonly object _lock = new();

    public AiSpeakers(Ai ai, Store store, ILogger log) { _ai = ai; _store = store; _log = log; }

    string Dir => Path.Combine(_ai.RuntimeDir, "speakers");
    string Model => Path.Combine(Dir, "speaker.onnx");
    public bool Available => File.Exists(Model) && File.Exists(Path.Combine(Dir, OperatingSystem.IsWindows() ? "sherpa-onnx-c-api.dll" : "libsherpa-onnx-c-api.so"));
    public string? Error { get; private set; }

    // ---------- sherpa-onnx (C API) ----------

    static string? _nativeDir;
    static bool _resolver;
    const string Lib = "sherpa-onnx-c-api";

    [StructLayout(LayoutKind.Sequential)]
    struct Config
    {
        [MarshalAs(UnmanagedType.LPUTF8Str)] public string model;
        public int num_threads;
        public int debug;
        [MarshalAs(UnmanagedType.LPUTF8Str)] public string provider;
    }
    [DllImport(Lib)] static extern IntPtr SherpaOnnxCreateSpeakerEmbeddingExtractor(ref Config c);
    [DllImport(Lib)] static extern void SherpaOnnxDestroySpeakerEmbeddingExtractor(IntPtr p);
    [DllImport(Lib)] static extern int SherpaOnnxSpeakerEmbeddingExtractorDim(IntPtr p);
    [DllImport(Lib)] static extern IntPtr SherpaOnnxSpeakerEmbeddingExtractorCreateStream(IntPtr p);
    [DllImport(Lib)] static extern int SherpaOnnxSpeakerEmbeddingExtractorIsReady(IntPtr p, IntPtr s);
    [DllImport(Lib)] static extern IntPtr SherpaOnnxSpeakerEmbeddingExtractorComputeEmbedding(IntPtr p, IntPtr s);
    [DllImport(Lib)] static extern void SherpaOnnxSpeakerEmbeddingExtractorDestroyEmbedding(IntPtr v);
    [DllImport(Lib)] static extern void SherpaOnnxOnlineStreamAcceptWaveform(IntPtr s, int rate, float[] samples, int n);
    [DllImport(Lib)] static extern void SherpaOnnxOnlineStreamInputFinished(IntPtr s);
    [DllImport(Lib)] static extern void SherpaOnnxDestroyOnlineStream(IntPtr s);

    /// <summary>The library lives in the AI pack, not next to the server: load it (and onnxruntime first) from there.</summary>
    static void Resolver(string dir)
    {
        _nativeDir = dir;
        if (_resolver) return;
        _resolver = true;
        NativeLibrary.SetDllImportResolver(typeof(AiSpeakers).Assembly, (name, asm, path) =>
        {
            if (name != Lib || _nativeDir == null) return IntPtr.Zero;
            var win = OperatingSystem.IsWindows();
            var ort = Path.Combine(_nativeDir, win ? "onnxruntime.dll" : "libonnxruntime.so");
            if (File.Exists(ort)) NativeLibrary.TryLoad(ort, out _);
            return NativeLibrary.Load(Path.Combine(_nativeDir, win ? "sherpa-onnx-c-api.dll" : "libsherpa-onnx-c-api.so"));
        });
    }

    bool Ensure()
    {
        if (_ex != IntPtr.Zero && _loadedFrom == _ai.RuntimeDir) return true;
        if (!Available) { Error = "The AI pack has no speaker model (install AI pack 1.6.1 or later)."; return false; }
        if (_ex != IntPtr.Zero) return true;   // the pack changed under a loaded library: keep using it until restart
        try
        {
            Resolver(Dir);
            var c = new Config { model = Model, num_threads = 2, debug = 0, provider = "cpu" };
            _ex = SherpaOnnxCreateSpeakerEmbeddingExtractor(ref c);
            if (_ex == IntPtr.Zero) { Error = "The speaker model could not be loaded."; return false; }
            _dim = SherpaOnnxSpeakerEmbeddingExtractorDim(_ex);
            _loadedFrom = _ai.RuntimeDir; Error = null;
            _log.LogInformation("Speaker model loaded ({Dim} values)", _dim);
            return true;
        }
        catch (Exception e) { Error = "The speaker model could not be loaded: " + e.Message; _log.LogWarning("Speakers: {Error}", e.Message); return false; }
    }

    /// <summary>A voice print of 16 kHz audio (unit length), or null.</summary>
    public float[]? Embed(short[] pcm)
    {
        lock (_lock)
        {
            if (!Ensure()) return null;
            var f = new float[pcm.Length];
            for (int i = 0; i < pcm.Length; i++) f[i] = pcm[i] / 32768f;
            var s = SherpaOnnxSpeakerEmbeddingExtractorCreateStream(_ex);
            try
            {
                SherpaOnnxOnlineStreamAcceptWaveform(s, 16000, f, f.Length);
                SherpaOnnxOnlineStreamInputFinished(s);
                if (SherpaOnnxSpeakerEmbeddingExtractorIsReady(_ex, s) == 0) return null;
                var v = SherpaOnnxSpeakerEmbeddingExtractorComputeEmbedding(_ex, s);
                var e = new float[_dim]; Marshal.Copy(v, e, 0, _dim);
                SherpaOnnxSpeakerEmbeddingExtractorDestroyEmbedding(v);
                return Norm(e);
            }
            finally { SherpaOnnxDestroyOnlineStream(s); }
        }
    }

    static float[] Norm(float[] e) { double n = Math.Sqrt(e.Sum(x => (double)x * x)); if (n > 0) for (int i = 0; i < e.Length; i++) e[i] = (float)(e[i] / n); return e; }
    static double Cos(float[] a, float[] b) { double d = 0; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) d += a[i] * b[i]; return d; }

    // ---------- people in this meeting ----------

    public class Person { public int N { get; set; } public float[] Sum { get; set; } = Array.Empty<float>(); public int Count { get; set; } public string? Known { get; set; } }
    List<Person> _people = new();
    /// <summary>Same person at or above this likeness (cosine of the CAM++ voice prints).</summary>
    public const double Same = 0.45, KnownSame = 0.55;

    public void NewMeeting() { lock (_lock) _people = new(); }
    public List<Person> People { get { lock (_lock) return _people.ToList(); } }

    /// <summary>Who said this phrase: the person's number in the meeting (1, 2...), and their name if their voice is
    /// remembered. Phrases shorter than a second are too short to tell: null.</summary>
    public (int n, string? known)? Who(short[] pcm)
    {
        if (!_store.Settings.AiSpeakers || pcm.Length < 16000) return null;
        var e = Embed(pcm); if (e == null) return null;
        lock (_lock)
        {
            Person? best = null; double bs = -1;
            foreach (var p in _people) { var c = Cos(Norm(p.Sum.ToArray()), e); if (c > bs) { bs = c; best = p; } }
            if (best == null || bs < Same)
            {
                if (_people.Count >= 16) { if (best == null) return null; }   // a crowd: give it to the nearest
                else
                {
                    best = new Person { N = _people.Count + 1, Sum = new float[e.Length] };
                    if (_store.Settings.AiVoices) best.Known = Known(e);
                    _people.Add(best);
                }
            }
            for (int i = 0; i < e.Length; i++) best.Sum[i] += e[i];
            best.Count++;
            if (best.Known == null && _store.Settings.AiVoices && best.Count is 3 or 8) best.Known = Known(Norm(best.Sum.ToArray()));
            return (best.N, best.Known);
        }
    }

    // ---------- remembered voices (only with "Remember voices" on) ----------

    public record Voice(string Name, float[] Print, DateTime Updated);
    string VoicesPath => Path.Combine(_ai.Root, "voices.json");
    static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public List<Voice> Voices()
    {
        try { return File.Exists(VoicesPath) ? JsonSerializer.Deserialize<List<Voice>>(File.ReadAllText(VoicesPath), Opts) ?? new() : new(); } catch { return new(); }
    }
    void SaveVoices(List<Voice> v) => File.WriteAllText(VoicesPath, JsonSerializer.Serialize(v, Opts));

    string? Known(float[] e)
    {
        var best = Voices().Select(v => (v.Name, s: Cos(v.Print, e))).OrderByDescending(x => x.s).FirstOrDefault();
        return best.Name != null && best.s >= KnownSame ? best.Name : null;
    }

    public void Remember(string name, float[] print)
    {
        lock (_lock)
        {
            var list = Voices();
            var old = list.FirstOrDefault(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            // Someone named again: the prints are averaged, so the voice gets better known with each meeting.
            var p = old == null ? Norm(print.ToArray()) : Norm(old.Print.Zip(print, (a, b) => a + b).ToArray());
            list.RemoveAll(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            list.Add(new Voice(name, p, DateTime.UtcNow));
            SaveVoices(list);
        }
    }
    public bool Forget(string? name)
    {
        lock (_lock)
        {
            if (name == null) { try { File.Delete(VoicesPath); } catch { } return true; }
            var list = Voices(); var n = list.RemoveAll(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            SaveVoices(list); return n > 0;
        }
    }

    public void Dispose() { if (_ex != IntPtr.Zero) { try { SherpaOnnxDestroySpeakerEmbeddingExtractor(_ex); } catch { } _ex = IntPtr.Zero; } }
}
