using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 30 Dec 2026 (Adipoly, after videos lagged on Android boxes at a customer): a lighter Full HD copy (H.264, 8-bit, at
/// most 30 pictures a second) of a video, for screens an editor set to "Lighter copy". The original file, 4K and 8K
/// included, is never changed and stays what every other screen plays; a screen also keeps the original until its copy
/// is ready. One video is converted at a time, at low priority. The copies are kept in {data}/medialight and can always
/// be made again, so they are not counted as the customer's content.
/// </summary>
public class LightVideos : IDisposable
{
    readonly Store _store;
    readonly ConcurrentDictionary<string, Item> _items = new();   // by the stored file's name
    readonly BlockingCollection<string> _queue = new();
    readonly CancellationTokenSource _stop = new();
    Process? _p;
    public class Item { public string State { get; set; } = ""; public string Why { get; set; } = ""; public long Bytes { get; set; } public int Pct { get; set; } }

    public LightVideos(Store store)
    {
        _store = store; Directory.CreateDirectory(Dir);
        try { foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, Item>>(File.ReadAllText(Index)) ?? new()) if (kv.Value.State is "ready" or "light" or "failed") _items[kv.Key] = kv.Value; } catch { }
        try { foreach (var f in Directory.EnumerateFiles(Dir, "*.part.mp4")) File.Delete(f); } catch { }
        new Thread(Work) { IsBackground = true, Name = "light videos", Priority = ThreadPriority.BelowNormal }.Start();
    }
    string Dir => Path.Combine(_store.DataDir, "medialight");
    string Index => Path.Combine(Dir, "index.json");
    string Out(string addr) => Path.Combine(Dir, Path.GetFileNameWithoutExtension(addr) + ".mp4");
    public static bool Able => LiveRestream.Ffmpeg() != null;

    /// <summary>The lighter copy of a video when it is ready; otherwise null, and it is put in the queue.</summary>
    public string? For(Source s)
    {
        if (s.Type != SourceTypes.Media) return null;
        var addr = Path.GetFileName(s.Addr);
        if (_items.TryGetValue(addr, out var it))
        {
            if (it.State != "ready") return null;
            if (File.Exists(Out(addr))) return Out(addr);
            _items.TryRemove(addr, out _);
        }
        if (Able && _items.TryAdd(addr, new Item { State = "queued" })) _queue.Add(addr);
        return null;
    }
    /// <summary>What the console shows on the file: queued, working (with %), ready, light (needs no copy) or failed.</summary>
    public object? View(Source s) => s.Type == SourceTypes.Media && _items.TryGetValue(Path.GetFileName(s.Addr), out var it) ? new { it.State, it.Why, it.Bytes, it.Pct } : null;
    /// <summary>Tries again after a failure (an editor chose the lighter copy again).</summary>
    public void Retry() { foreach (var kv in _items) if (kv.Value.State == "failed") _items.TryRemove(kv.Key, out _); }

    void Work()
    {
        while (!_stop.IsCancellationRequested)
        {
            string? addr = null;
            try { if (!_queue.TryTake(out addr, 60_000, _stop.Token)) { Sweep(); continue; } } catch { return; }
            var it = _items.GetOrAdd(addr, _ => new Item());
            try { Convert(addr, it); } catch (Exception e) { it.State = "failed"; it.Why = e.Message; }
            if (_stop.IsCancellationRequested) return;
            if (it.State == "failed") _store.Log(Actor.System, "Source", $"No lighter copy of {Name(addr)}: {it.Why}");
            Save(); _store.Touch("all"); _store.Touch("signage");
        }
    }
    string Name(string addr) => _store.Sources.FirstOrDefault(x => Path.GetFileName(x.Addr) == addr)?.Name ?? addr;
    void Save() { try { var t = Index + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(_items.Where(x => x.Value.State is "ready" or "light" or "failed").ToDictionary(x => x.Key, x => x.Value))); File.Move(t, Index, true); } catch { } }
    /// <summary>Copies of files deleted from the media library go too.</summary>
    void Sweep()
    {
        try
        {
            var have = _store.Sources.Where(x => x.Type == SourceTypes.Media).Select(x => Path.GetFileName(x.Addr)).ToHashSet(); var gone = false;
            foreach (var k in _items.Keys.Where(k => !have.Contains(k)).ToList()) if (_items.TryRemove(k, out _)) gone = true;
            var keep = have.Select(Out).ToHashSet();
            foreach (var f in Directory.EnumerateFiles(Dir, "*.mp4")) if (!keep.Contains(f)) File.Delete(f);
            if (gone) Save();
        }
        catch { }
    }

    public record Facts(string Codec, string Pix, int W, int H, double Fps, double Secs, long Kbps, bool Hdr, bool Interlaced);
    /// <summary>What ffmpeg says about a file (ffprobe does not ship with the controller).</summary>
    public static Facts? Parse(string text)
    {
        var v = Regex.Match(text, @"Stream #\d+:\d+[^\n]*?Video: (\w+)([^\n]*)"); if (!v.Success) return null;
        var rest = v.Groups[2].Value; var size = Regex.Match(rest, @"[ ,](\d{2,5})x(\d{2,5})"); if (!size.Success) return null;
        double D(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        var fps = Regex.Match(rest, @"([\d.]+)(k?) fps"); var dur = Regex.Match(text, @"Duration: (\d+):(\d+):([\d.]+)"); var br = Regex.Match(text, @"bitrate: (\d+) kb/s");
        return new(v.Groups[1].Value, Regex.Match(rest, @"\b(yuvj?\d{3}p\w*|gbr\w*|nv12|p010\w*)").Value, int.Parse(size.Groups[1].Value), int.Parse(size.Groups[2].Value),
            D(fps.Groups[1].Value) * (fps.Groups[2].Value == "k" ? 1000 : 1), dur.Success ? int.Parse(dur.Groups[1].Value) * 3600 + int.Parse(dur.Groups[2].Value) * 60 + D(dur.Groups[3].Value) : 0,
            br.Success ? long.Parse(br.Groups[1].Value) : 0, rest.Contains("smpte2084") || rest.Contains("arib-std-b67"), rest.Contains("top first") || rest.Contains("bottom first"));
    }
    /// <summary>A file that is light already gets no copy.</summary>
    public static bool IsLight(Facts f, string ext) => f.Codec == "h264" && f.Pix is "yuv420p" or "yuvj420p" && Math.Max(f.W, f.H) <= 1920 && Math.Min(f.W, f.H) <= 1080 && f.Fps <= 31 && f.Kbps <= 12000 && !f.Interlaced && ext is ".mp4" or ".m4v";
    public static string Filter(Facts f, bool zscale)
    {
        var l = new List<string>();
        if (f.Interlaced) l.Add("yadif");
        // 50 and 60 pictures a second are halved evenly, so movement stays smooth.
        if (f.Fps > 31) l.Add("fps=" + (f.Fps is > 47 and < 61 ? f.Fps / 2 : 30).ToString("0.###", CultureInfo.InvariantCulture));
        var land = f.W >= f.H; l.Add($"scale=w='min(iw,{(land ? 1920 : 1080)})':h='min(ih,{(land ? 1080 : 1920)})':force_original_aspect_ratio=decrease:force_divisible_by=2");
        if (f.Hdr && zscale) l.Add("zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable,zscale=t=bt709:m=bt709:r=tv");
        l.Add("format=yuv420p"); return string.Join(",", l);
    }

    void Convert(string addr, Item it)
    {
        var src = Path.Combine(_store.MediaDir, addr); if (!File.Exists(src)) { it.State = "failed"; it.Why = "the file is missing"; return; }
        var ff = LiveRestream.Ffmpeg() ?? throw new Exception("this server has no ffmpeg");
        var (_, info) = Run(ff, new[] { "-hide_banner", "-i", src }, null, 60);
        var f = Parse(info); if (f == null) { it.State = "failed"; it.Why = "the video could not be read"; return; }
        if (IsLight(f, Path.GetExtension(addr).ToLowerInvariant())) { it.State = "light"; return; }
        try { if (new DriveInfo(Path.GetFullPath(Dir)).AvailableFreeSpace < 2L << 30) { it.State = "failed"; it.Why = "the server has less than 2 GB free"; return; } } catch { }
        it.State = "working"; it.Pct = 0; _store.Touch("all");
        var tmp = Path.Combine(Dir, Path.GetFileNameWithoutExtension(addr) + ".part.mp4");
        var zs = f.Hdr && Run(ff, new[] { "-hide_banner", "-filters" }, null, 30, true).text.Contains(" zscale ");
        // libx264 where ffmpeg has it (the cloud); the Windows controller's ffmpeg uses the graphics card, Windows or OpenH264.
        var last = "";
        foreach (var enc in new[] { "libx264", "h264_nvenc", "h264_qsv", "h264_mf", "libopenh264" })
        {
            var a = new List<string> { "-hide_banner", "-nostdin", "-y", "-threads", "1", "-i", src, "-map", "0:v:0", "-map", "0:a:0?", "-sn", "-dn", "-map_metadata", "-1", "-vf", Filter(f, zs), "-c:v", enc };
            a.AddRange(enc == "libx264" ? new[] { "-preset", "veryfast", "-crf", "20", "-maxrate", "10M", "-bufsize", "15M", "-profile:v", "high", "-level", "4.1" } : new[] { "-b:v", "8M" });
            a.AddRange(new[] { "-g", "60", "-threads", "1", "-c:a", "aac", "-b:a", "160k", "-ac", "2", "-movflags", "+faststart", tmp });
            var (code, text) = Run(ff, a, sec => { var n = f.Secs > 0 ? (int)Math.Clamp(sec / f.Secs * 100, 0, 99) : 0; if (n >= it.Pct + 5) { it.Pct = n; _store.Touch("all"); } }, 6 * 3600);
            if (_stop.IsCancellationRequested) { try { File.Delete(tmp); } catch { } return; }
            if (code == 0 && File.Exists(tmp) && new FileInfo(tmp).Length > 1000)
            {
                File.Move(tmp, Out(addr), true); it.Bytes = new FileInfo(Out(addr)).Length; it.State = "ready"; it.Pct = 100; it.Why = "";
                _store.Log(Actor.System, "Source", $"Lighter copy of {Name(addr)} ready: {it.Bytes / 1048576.0:0.0} MB, Full HD (the original is kept)"); return;
            }
            try { File.Delete(tmp); } catch { }
            last = code == 137 ? "not enough memory on the server" : text.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Length > 0 && !x.StartsWith("frame=")) ?? "";
            if (code == 137 || !text.Contains("ncoder")) break;   // another encoder only when this one is missing or did not start
        }
        it.State = "failed"; it.Why = last.Length > 160 ? last[..160] : last;
    }
    (int code, string text) Run(string ff, IEnumerable<string> args, Action<double>? at, int secs, bool stdout = false)
    {
        var psi = new ProcessStartInfo(ff) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var x in args) psi.ArgumentList.Add(x);
        using var p = Process.Start(psi)!; _p = p; var sb = new System.Text.StringBuilder();
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        // On Linux: when memory runs out, the converter is ended, never the server.
        try { if (OperatingSystem.IsLinux()) File.WriteAllText($"/proc/{p.Id}/oom_score_adj", "1000"); } catch { }
        void Line(string? l)
        {
            if (l == null) return; lock (sb) { if (sb.Length < 200_000 || stdout) sb.AppendLine(l); }
            if (at != null && Regex.Match(l, @"time=(\d+):(\d+):([\d.]+)") is { Success: true } m) at(int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        }
        p.ErrorDataReceived += (_, e) => Line(e.Data); p.OutputDataReceived += (_, e) => Line(e.Data); p.BeginErrorReadLine(); p.BeginOutputReadLine();
        if (!p.WaitForExit(secs * 1000)) { try { p.Kill(true); } catch { } _p = null; return (-1, "it took too long"); }
        p.WaitForExit(); _p = null; lock (sb) return (p.ExitCode, sb.ToString());
    }
    public void Dispose() { _stop.Cancel(); try { _p?.Kill(true); } catch { } }
}
