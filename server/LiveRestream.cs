using System.Collections.Concurrent;
using System.Diagnostics;

namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R3, live input): browsers cannot play an IP camera's RTSP stream, so the controller turns it
/// into HLS with ffmpeg (the copy that ships with Wall Pro's operator app on Windows, or the system's ffmpeg on Linux)
/// while screens are watching it: the video is copied as it comes (no re-encoding, little CPU), sound becomes AAC.
/// A stream stops 60 seconds after the last screen asked for it. Only addresses that are in a live item are opened.
/// </summary>
public class LiveRestream : IDisposable
{
    record Job(Process P, string Dir, string Url) { public DateTime Asked = DateTime.UtcNow; }
    readonly ConcurrentDictionary<string, Job> _jobs = new();
    readonly Timer _reaper;
    readonly string _root = Path.Combine(Path.GetTempPath(), "hipersign-live");
    public LiveRestream() { _reaper = new Timer(_ => Reap(), null, 15000, 15000); try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch { } }

    public static string? Ffmpeg()
    {
        var env = Environment.GetEnvironmentVariable("WALLPRO_FFMPEG"); if (!string.IsNullOrEmpty(env) && System.IO.File.Exists(env)) return env;
        var win = Path.Combine(Updates.AppDir, "operator", "ffmpeg.exe"); if (OperatingSystem.IsWindows() && System.IO.File.Exists(win)) return win;
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        { var f = Path.Combine(d, OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg"); if (System.IO.File.Exists(f)) return f; }
        return null;
    }

    /// <summary>The path of a file of item <paramref name="id"/>'s stream (index.m3u8 or a segment); starts ffmpeg if needed.
    /// Null with a reason when it cannot.</summary>
    public async Task<(string? path, string? err)> File(string id, string url, string file)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(file, @"^(index\.m3u8|seg\d{1,8}\.ts)$")) return (null, "bad file");
        var job = _jobs.TryGetValue(id, out var j) && !j.P.HasExited && j.Url == url ? j : null;
        if (job == null)
        {
            var ff = Ffmpeg(); if (ff == null) return (null, "This controller has no ffmpeg to turn the camera's RTSP stream into one the screens can play.");
            if (j != null) Stop(id);
            var dir = Path.Combine(_root, id); Directory.CreateDirectory(dir);
            var psi = new ProcessStartInfo(ff) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in new[] { "-hide_banner", "-loglevel", "error", "-rtsp_transport", "tcp", "-timeout", "10000000", "-i", url,
                "-map", "0:v:0", "-map", "0:a:0?", "-c:v", "copy", "-c:a", "aac", "-b:a", "96k",
                "-f", "hls", "-hls_time", "2", "-hls_list_size", "6", "-hls_flags", "delete_segments+omit_endlist+independent_segments",
                "-hls_segment_filename", Path.Combine(dir, "seg%d.ts"), Path.Combine(dir, "index.m3u8") }) psi.ArgumentList.Add(a);
            Process p; try { p = Process.Start(psi)!; } catch (Exception e) { return (null, "ffmpeg did not start: " + e.Message); }
            _ = p.StandardError.ReadToEndAsync(); _ = p.StandardOutput.ReadToEndAsync();
            job = new Job(p, dir, url); _jobs[id] = job;
        }
        job.Asked = DateTime.UtcNow;
        var path = Path.Combine(job.Dir, file);
        // The first playlist takes a few seconds (the camera connects, the first 2-second segment is written).
        for (var k = 0; k < 40 && !System.IO.File.Exists(path); k++) { if (job.P.HasExited) return (null, "The camera's stream could not be opened (check its address, user and password)."); await Task.Delay(250); }
        return System.IO.File.Exists(path) ? (path, null) : (null, "The camera has not sent a picture yet.");
    }
    void Stop(string id)
    {
        if (!_jobs.TryRemove(id, out var j)) return;
        try { if (!j.P.HasExited) j.P.Kill(true); } catch { }
        try { Directory.Delete(j.Dir, true); } catch { }
    }
    void Reap() { foreach (var (id, j) in _jobs) if (j.P.HasExited || DateTime.UtcNow - j.Asked > TimeSpan.FromSeconds(60)) Stop(id); }
    public void Dispose() { _reaper.Dispose(); foreach (var id in _jobs.Keys) Stop(id); }
}
