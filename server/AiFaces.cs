using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace WallPro;

/// <summary>
/// 1.6e who was in the room (face recognition). Off unless an administrator switches it on, and only while a meeting
/// runs with the room camera on (its light shows it). Every 3 seconds a frame of the room camera (from the wall
/// engine, or from the room's video-call page when the camera is sent to a laptop) is searched for faces (YuNet, MIT)
/// and each face gets a face print (SFace, Apache 2.0), both small ONNX models in the AI pack's faces/ folder, run on
/// the processor by ONNX Runtime. Faces whose prints are close are one person: Person 1, Person 2... for the meeting,
/// with a small picture so an administrator can name them. A named face can be remembered for later meetings.
/// Notes then list who was present, and the names are offered when naming the voices.
/// Face prints and pictures are kept with the meeting and deleted with it; switching the setting off deletes them all.
/// </summary>
public class AiFaces : BackgroundService
{
    readonly Store _store;
    readonly Ai _ai;
    readonly Licence _licence;
    readonly Room _room;
    readonly EngineLink _link;
    readonly ILogger<AiFaces> _log;
    readonly object _lock = new();
    public static AiFaces? Instance;

    public AiFaces(Store store, Ai ai, Licence licence, Room room, EngineLink link, ILogger<AiFaces> log)
    { _store = store; _ai = ai; _licence = licence; _room = room; _link = link; _log = log; Instance = this; }

    string Dir => Path.Combine(_ai.RuntimeDir, "faces");
    public bool Available => File.Exists(Path.Combine(Dir, "yunet.onnx")) && File.Exists(Path.Combine(Dir, "sface.onnx"));
    string MeetingsDir => Path.Combine(_ai.Root, "meetings");
    string KnownPath => Path.Combine(_ai.Root, "faces.json");

    string _state = "off", _detail = "";
    public object Status() { lock (_lock) return new { state = _state, detail = _detail, available = Available, error = _error, remembered = Known().Select(k => new { k.Name, k.Updated }) }; }
    void Set(string s, string d) { lock (_lock) { _state = s; _detail = d; } }
    string? _error;

    /// <summary>Faces are looked for during a meeting, with the setting on and the camera on.</summary>
    public bool Wanted => _store.Settings is { AiOn: true, AiFaces: true } && _licence.Ai().Allowed && _room.MeetingSince != null;
    bool EngineCamera => _store.Settings is { RoomLayout: "camera", RoomCamera: not null, OnWall: "L-room" };

    // ---------- frames ----------

    byte[]? _posted; DateTime _postedAt;
    /// <summary>A frame from the room's video-call page (byom-room.html), which holds the camera while it is sent to a laptop.</summary>
    public void Post(byte[] jpeg) { if (Wanted || _store.Settings.AiOn && (_store.Settings.AiPresence || _store.Settings.AiFraming || _store.Settings.AiPtzTrack)) lock (_lock) { _posted = jpeg; _postedAt = DateTime.UtcNow; } }
    public byte[]? Posted(TimeSpan maxAge) { lock (_lock) return _posted != null && DateTime.UtcNow - _postedAt < maxAge ? _posted : null; }

    /// <summary>1.7: how many faces a camera picture shows (nothing is kept). Null when the models or the picture fail.</summary>
    public async Task<int?> Count(byte[] jpeg)
    {
        if (!Ensure()) return null;
        var bgr = await Decode(jpeg); if (bgr == null) return null;
        lock (_detLock) return Detect(bgr, 24).Count;
    }
    readonly object _detLock = new();

    /// <summary>1.7 framing and tracking: the faces in a camera picture, as fractions of the picture (0..1).</summary>
    public record Box(double X, double Y, double W, double H, double Score);
    public async Task<List<Box>?> Find(byte[] jpeg)
    {
        if (!Ensure()) return null;
        var (jw, jh) = JpegSize(jpeg);
        var bgr = await Decode(jpeg); if (bgr == null) return null;
        // The picture was fitted into 1280×720 from the top left; faces are measured against the part it fills.
        double k = jw > 0 && jh > 0 ? Math.Min((double)W / jw, (double)H / jh) : 1, cw = jw > 0 ? jw * k : W, ch = jh > 0 ? jh * k : H;
        List<Face> faces; lock (_detLock) faces = Detect(bgr, 20);
        return faces.Select(f => new Box(f.X / cw, f.Y / ch, f.Wd / cw, f.Ht / ch, f.Score)).Where(b => b.X < 1 && b.Y < 1).ToList();
    }

    /// <summary>Width and height from a JPEG's frame header (0, 0 if not found).</summary>
    public static (int w, int h) JpegSize(byte[] j)
    {
        for (int i = 2; i + 9 < j.Length;)
        {
            if (j[i] != 0xFF) { i++; continue; }
            var m = j[i + 1];
            if (m is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC) return ((j[i + 7] << 8) | j[i + 8], (j[i + 5] << 8) | j[i + 6]);
            if (m == 0xD8 || m == 0x01 || m is >= 0xD0 and <= 0xD7) { i += 2; continue; }
            i += 2 + ((j[i + 2] << 8) | j[i + 3]);
        }
        return (0, 0);
    }

    async Task<byte[]?> Frame()
    {
        if (EngineCamera && _store.Sources.FirstOrDefault(x => x.Id == _store.Settings.RoomCamera) is { } cam)
            return (await _link.SourceSnapshot(cam, 1280))?.Jpeg;
        lock (_lock) return _posted != null && DateTime.UtcNow - _postedAt < TimeSpan.FromSeconds(8) ? _posted : null;
    }

    const int W = 1280, H = 720;
    /// <summary>JPEG to 1280×720 BGR (letterboxed), with the ffmpeg that ships with Wall Pro.</summary>
    static async Task<byte[]?> Decode(byte[] jpeg)
    {
        var psi = new ProcessStartInfo(AiCaptions.FfmpegPath, $"-hide_banner -loglevel error -f image2pipe -i - -vf scale={W}:{H}:force_original_aspect_ratio=decrease,pad={W}:{H}:0:0:black -frames:v 1 -f rawvideo -pix_fmt bgr24 -")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(psi);
        if (p == null) return null;
        var read = Task.Run(async () => { using var ms = new MemoryStream(); await p.StandardOutput.BaseStream.CopyToAsync(ms); return ms.ToArray(); });
        _ = p.StandardError.ReadToEndAsync();
        try { await p.StandardInput.BaseStream.WriteAsync(jpeg); p.StandardInput.Close(); } catch { }
        var done = await Task.WhenAny(read, Task.Delay(5000));
        if (done != read) { try { p.Kill(true); } catch { } return null; }
        var bgr = await read;
        return bgr.Length == W * H * 3 ? bgr : null;
    }

    // ---------- the models ----------

    InferenceSession? _det, _rec;
    static bool _resolver;

    bool Ensure()
    {
        if (_det != null && _rec != null) return true;
        if (!Available) { _error = "The AI pack has no face models (install AI pack 1.6.2 or later)."; return false; }
        try
        {
            // ONNX Runtime comes with the AI pack (speakers/), not with the server.
            var win = OperatingSystem.IsWindows();
            var ort = Path.Combine(_ai.RuntimeDir, "speakers", win ? "onnxruntime.dll" : "libonnxruntime.so");
            if (!_resolver)
            {
                _resolver = true;
                try { NativeLibrary.SetDllImportResolver(typeof(InferenceSession).Assembly, (name, asm, path) => name == "onnxruntime" && File.Exists(ort) ? NativeLibrary.Load(ort) : IntPtr.Zero); }
                catch (InvalidOperationException) { if (File.Exists(ort)) NativeLibrary.TryLoad(ort, out _); }
            }
            var o = new Microsoft.ML.OnnxRuntime.SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
            _det = new InferenceSession(Path.Combine(Dir, "yunet.onnx"), o);
            _rec = new InferenceSession(Path.Combine(Dir, "sface.onnx"), o);
            _error = null;
            _log.LogInformation("Face models loaded");
            return true;
        }
        catch (Exception e) { _error = "The face models could not be loaded: " + e.Message; _det?.Dispose(); _det = null; _log.LogWarning("Faces: {Error}", e.Message); return false; }
    }

    public record Face(float X, float Y, float Wd, float Ht, float Score, float[] Kps);

    /// <summary>YuNet on a 640×640 input: the frame halved (640×360) at the top, black below.</summary>
    List<Face> Detect(byte[] bgr, float minWidth = 36)
    {
        const int S = 640;
        var t = new DenseTensor<float>(new[] { 1, 3, S, S });
        for (int y = 0; y < H / 2; y++)
            for (int x = 0; x < S; x++)
            {
                int i0 = ((y * 2) * W + x * 2) * 3;
                for (int ch = 0; ch < 3; ch++)
                {
                    // average of the 2×2 block
                    float v = bgr[i0 + ch] + bgr[i0 + 3 + ch] + bgr[i0 + W * 3 + ch] + bgr[i0 + W * 3 + 3 + ch];
                    t[0, ch, y, x] = v / 4f;
                }
            }
        using var res = _det!.Run(new[] { NamedOnnxValue.CreateFromTensor("input", t) });
        var r = res.ToDictionary(x => x.Name, x => x.AsTensor<float>().ToArray());
        var faces = new List<Face>();
        foreach (var st in new[] { 8, 16, 32 })
        {
            int cols = S / st, rows = S / st;
            var cls = r[$"cls_{st}"]; var obj = r[$"obj_{st}"]; var bb = r[$"bbox_{st}"]; var kp = r[$"kps_{st}"];
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    int idx = row * cols + col;
                    var score = MathF.Sqrt(Math.Clamp(cls[idx], 0, 1) * Math.Clamp(obj[idx], 0, 1));
                    if (score < 0.8f) continue;
                    float cx = (col + bb[idx * 4]) * st, cy = (row + bb[idx * 4 + 1]) * st;
                    float w = MathF.Exp(bb[idx * 4 + 2]) * st, h = MathF.Exp(bb[idx * 4 + 3]) * st;
                    var k = new float[10];
                    for (int n = 0; n < 5; n++) { k[2 * n] = (kp[idx * 10 + 2 * n] + col) * st * 2; k[2 * n + 1] = (kp[idx * 10 + 2 * n + 1] + row) * st * 2; }
                    faces.Add(new Face((cx - w / 2) * 2, (cy - h / 2) * 2, w * 2, h * 2, score, k));
                }
        }
        // Keep the best of overlapping boxes.
        var keep = new List<Face>();
        foreach (var f in faces.OrderByDescending(f => f.Score))
            if (keep.All(k => Iou(k, f) < 0.3f)) keep.Add(f);
        return keep.Where(f => f.Wd >= minWidth && f.Y < H).ToList();   // too small to recognise
    }
    static float Iou(Face a, Face b)
    {
        float x1 = Math.Max(a.X, b.X), y1 = Math.Max(a.Y, b.Y), x2 = Math.Min(a.X + a.Wd, b.X + b.Wd), y2 = Math.Min(a.Y + a.Ht, b.Y + b.Ht);
        float i = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1); return i / (a.Wd * a.Ht + b.Wd * b.Ht - i + 1e-6f);
    }

    /// <summary>The face turned upright to 112×112 (the standard five-point positions), as BGR.</summary>
    static readonly float[] Ref = { 38.2946f, 51.6963f, 73.5318f, 51.5014f, 56.0252f, 71.7366f, 41.5493f, 92.3655f, 70.7299f, 92.2041f };
    static byte[] Align(byte[] bgr, float[] k)
    {
        // Similarity transform (scale, rotation, shift) from the face's points to the standard ones, least squares.
        float smx = 0, smy = 0, dmx = 0, dmy = 0;
        for (int i = 0; i < 5; i++) { smx += k[2 * i]; smy += k[2 * i + 1]; dmx += Ref[2 * i]; dmy += Ref[2 * i + 1]; }
        smx /= 5; smy /= 5; dmx /= 5; dmy /= 5;
        double num_a = 0, num_b = 0, den = 0;
        for (int i = 0; i < 5; i++)
        {
            double sx = k[2 * i] - smx, sy = k[2 * i + 1] - smy, dx = Ref[2 * i] - dmx, dy = Ref[2 * i + 1] - dmy;
            num_a += sx * dx + sy * dy; num_b += sx * dy - sy * dx; den += sx * sx + sy * sy;
        }
        double a = num_a / den, b = num_b / den, tx = dmx - (a * smx - b * smy), ty = dmy - (b * smx + a * smy), d2 = a * a + b * b;
        var o = new byte[112 * 112 * 3];
        for (int v = 0; v < 112; v++)
            for (int u = 0; u < 112; u++)
            {
                // back from the 112×112 face to the frame
                double px = u - tx, py = v - ty;
                double x = (a * px + b * py) / d2, y = (-b * px + a * py) / d2;
                int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); double fx = x - x0, fy = y - y0;
                for (int ch = 0; ch < 3; ch++)
                {
                    double P(int xx, int yy) => xx < 0 || yy < 0 || xx >= W || yy >= H ? 0 : bgr[(yy * W + xx) * 3 + ch];
                    var val = P(x0, y0) * (1 - fx) * (1 - fy) + P(x0 + 1, y0) * fx * (1 - fy) + P(x0, y0 + 1) * (1 - fx) * fy + P(x0 + 1, y0 + 1) * fx * fy;
                    o[(v * 112 + u) * 3 + ch] = (byte)Math.Clamp(Math.Round(val), 0, 255);
                }
            }
        return o;
    }

    float[] Embed(byte[] face)
    {
        var t = new DenseTensor<float>(new[] { 1, 3, 112, 112 });
        for (int y = 0; y < 112; y++)
            for (int x = 0; x < 112; x++)
                for (int ch = 0; ch < 3; ch++) t[0, ch, y, x] = face[(y * 112 + x) * 3 + (2 - ch)];   // RGB
        using var res = _rec!.Run(new[] { NamedOnnxValue.CreateFromTensor("data", t) });
        return Norm(res.First().AsTensor<float>().ToArray());
    }

    static float[] Norm(float[] e) { double n = Math.Sqrt(e.Sum(x => (double)x * x)); if (n > 0) for (int i = 0; i < e.Length; i++) e[i] = (float)(e[i] / n); return e; }
    static double Cos(float[] a, float[] b) { double d = 0; for (int i = 0; i < Math.Min(a.Length, b.Length); i++) d += a[i] * b[i]; return d; }

    /// <summary>A 112×112 BGR picture as a BMP file (no image library needed; browsers show BMP).</summary>
    static byte[] Bmp(byte[] bgr)
    {
        const int n = 112, size = 54 + n * n * 3;
        var b = new byte[size];
        void I32(int at, int v) => BitConverter.GetBytes(v).CopyTo(b, at);
        b[0] = (byte)'B'; b[1] = (byte)'M'; I32(2, size); I32(10, 54); I32(14, 40); I32(18, n); I32(22, n);
        b[26] = 1; b[28] = 24; I32(34, n * n * 3);
        for (int y = 0; y < n; y++) Buffer.BlockCopy(bgr, (n - 1 - y) * n * 3, b, 54 + y * n * 3, n * 3);
        return b;
    }

    // ---------- people in this meeting ----------

    public class Person { public int N { get; set; } public float[] Sum { get; set; } = Array.Empty<float>(); public int Count { get; set; } public string? Known { get; set; } public float Best { get; set; } }
    List<Person> _people = new();
    string? _meeting;
    const double Same = 0.40, KnownSame = 0.45;

    string MeetingId() => $"{(_room.MeetingSince ?? DateTime.UtcNow.Date).ToLocalTime():yyyy-MM-dd_HHmm}";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(3000, ct).ContinueWith(_ => { });
            if (!Wanted) { Set("off", !_store.Settings.AiFaces ? "Face recognition is off." : "Waiting for a meeting."); continue; }
            try { await Look(); }
            catch (Exception e) { Set("error", e.Message); _log.LogDebug("Faces: {Error}", e.Message); }
        }
    }

    async Task Look()
    {
        var id = MeetingId();
        if (id != _meeting) { lock (_lock) { _people = new(); _meeting = id; } }
        if (!Ensure()) { Set("error", _error ?? ""); return; }
        var jpeg = await Frame();
        if (jpeg == null) { Set("waiting", "Waiting for the room camera: faces are only looked for while the camera is on."); return; }
        var bgr = await Decode(jpeg);
        if (bgr == null) { Set("error", "The camera picture could not be read."); return; }
        List<Face> faces; lock (_detLock) faces = Detect(bgr);
        var known = Known();
        var used = new HashSet<int>();
        bool changed = false;
        foreach (var f in faces.OrderByDescending(f => f.Score))
        {
            var face = Align(bgr, f.Kps);
            var e = Embed(face);
            Person? p;
            lock (_lock)
            {
                p = _people.Where(x => !used.Contains(x.N)).Select(x => (x, s: Cos(Norm(x.Sum.ToArray()), e))).Where(x => x.s >= Same).OrderByDescending(x => x.s).Select(x => x.x).FirstOrDefault();
                if (p == null)
                {
                    if (_people.Count >= 40) continue;
                    p = new Person { N = _people.Count + 1, Sum = new float[e.Length] };
                    _people.Add(p);
                }
                used.Add(p.N);
                for (int i = 0; i < e.Length; i++) p.Sum[i] += e[i];
                p.Count++;
                if (p.Known == null && (p.Count is 1 or 5 or 20))
                {
                    var c = Norm(p.Sum.ToArray());
                    var best = known.Select(k => (k.Name, s: Cos(k.Print, c))).OrderByDescending(x => x.s).FirstOrDefault();
                    if (best.Name != null && best.s >= KnownSame) p.Known = best.Name;
                }
            }
            // The clearest picture of each person, for naming them.
            var quality = f.Score * Math.Min(1f, f.Wd / 120f);
            if (quality > p.Best + 0.02f) { p.Best = quality; try { Directory.CreateDirectory(MeetingsDir); File.WriteAllBytes(Path.Combine(MeetingsDir, $"{id}.face-{p.N}.bmp"), Bmp(face)); } catch { } }
            changed = true;
        }
        if (changed) Save(id);
        int n; int named; lock (_lock) { n = _people.Count; named = _people.Count(x => x.Known != null); }
        Set("watching", $"{faces.Count} {(faces.Count == 1 ? "face" : "faces")} in view; {n} {(n == 1 ? "person" : "people")} seen in this meeting{(named > 0 ? $", {named} known" : "")}.");
    }

    void Save(string id)
    {
        List<object> list; lock (_lock) list = _people.Select(p => (object)new { n = p.N, count = p.Count, known = p.Known, print = p.Sum }).ToList();
        try { Directory.CreateDirectory(MeetingsDir); File.WriteAllText(Path.Combine(MeetingsDir, $"{id}.faces.json"), JsonSerializer.Serialize(list)); } catch { }
    }

    // ---------- remembered faces ----------

    public record KnownFace(string Name, float[] Print, DateTime Updated);
    static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public List<KnownFace> Known() { try { return File.Exists(KnownPath) ? JsonSerializer.Deserialize<List<KnownFace>>(File.ReadAllText(KnownPath), Opts) ?? new() : new(); } catch { return new(); } }

    public void Remember(string name, float[] print)
    {
        lock (_lock)
        {
            var list = Known();
            var old = list.FirstOrDefault(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            var p = Norm(old == null ? print.ToArray() : old.Print.Zip(Norm(print.ToArray()), (a, b) => a + b).ToArray());
            list.RemoveAll(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            list.Add(new KnownFace(name, p, DateTime.UtcNow));
            File.WriteAllText(KnownPath, JsonSerializer.Serialize(list, Opts));
        }
    }

    public void Forget(string? name)
    {
        lock (_lock)
        {
            if (name == null) { try { File.Delete(KnownPath); } catch { } return; }
            var list = Known(); list.RemoveAll(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            File.WriteAllText(KnownPath, JsonSerializer.Serialize(list, Opts));
        }
    }

    /// <summary>Switching face recognition off: every face print and picture goes.</summary>
    public void DeleteAll()
    {
        Forget(null);
        lock (_lock) _people = new();
        try { foreach (var f in Directory.GetFiles(MeetingsDir).Where(f => f.EndsWith(".faces.json") || f.Contains(".face-"))) File.Delete(f); } catch { }
    }

    // ---------- a meeting's faces, for the console and the notes ----------

    public static bool ValidN(int n) => n is > 0 and <= 40;
    public JsonArray? Meeting(string id) { try { var p = Path.Combine(MeetingsDir, id + ".faces.json"); return File.Exists(p) ? JsonNode.Parse(File.ReadAllText(p))?.AsArray() : null; } catch { return null; } }
    public string Picture(string id, int n) => Path.Combine(MeetingsDir, $"{id}.face-{n}.bmp");

    public override void Dispose() { _det?.Dispose(); _rec?.Dispose(); base.Dispose(); }
}
