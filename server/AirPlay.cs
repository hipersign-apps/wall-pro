using System.Diagnostics;
using System.Text;

namespace WallPro;

/// <summary>
/// Runs the AirPlay receiver helper (airplay\uxplay.exe, built from the open-source UxPlay project, GPLv3)
/// so iPhones, iPads and Macs can mirror to the room with Screen Mirroring. The helper is a separate program:
/// it advertises the room on the network, decrypts the video and sends it as H.264 RTP to the engine on
/// 127.0.0.1:5300, where the built-in "AirPlay" source (r-airplay) shows it. Sound plays from the helper.
/// Wall Pro and the helper talk over stdin/stdout ("@@WALLPRO ..." lines, see airplay/uxplay-wallpro.patch).
/// </summary>
public class AirPlay : BackgroundService
{
    readonly Store _store;
    readonly Room _room;
    readonly ILogger<AirPlay> _log;
    readonly object _lock = new();
    Process? _proc;
    string _runningSig = "";
    readonly Queue<string> _recent = new();   // last lines from the helper, for the System page and errors
    string _state = "off", _detail = "";
    DateTime _startedAt;
    bool _kick;

    public string ExePath { get; }
    public string Dir => Path.GetDirectoryName(ExePath)!;
    readonly bool _anyOs;   // AirPlayPath set by hand (tests on Linux)
    public bool Installed => (OperatingSystem.IsWindows() || _anyOs) && File.Exists(ExePath);
    string RegisterFile => Path.Combine(_store.DataDir, "airplay-paired.txt");
    string KeyFile => Path.Combine(_store.DataDir, "airplay-key.pem");

    public AirPlay(Store store, Room room, IConfiguration cfg, ILogger<AirPlay> log)
    {
        _store = store; _room = room; _log = log;
        _anyOs = cfg["AirPlayPath"] != null;
        ExePath = cfg["AirPlayPath"] ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "airplay", "uxplay.exe"));
        room.KickAirPlay = () => { lock (_lock) _kick = true; };
    }

    public object Status()
    {
        lock (_lock) return new { state = _state, detail = _detail, log = _recent.ToArray() };
    }

    /// <summary>Command line for the current settings. The signature changes when the helper must restart.</summary>
    (string args, string sig) Command()
    {
        var s = _store.Settings;
        var a = new List<string>
        {
            // 12 Dec 2026: "(Trial)" after the name while sharing rests on the Meeting Rooms trial.
            "-n", (s.RoomName.Trim().Length > 0 ? s.RoomName.Trim() : "Wall Pro") + (Licence.Instance?.ShareTrialDays() != null ? " (Trial)" : ""), "-nh",
            "-p",                                     // fixed ports: TCP 7000 7001 7100, UDP 6000 6001 7011
            "-s", "1920x1080@60", "-fps", "60",
            "-key", KeyFile,                          // the room keeps its identity when the network card changes
            "-reset", "15",
            "-vrtp", $"config-interval=1 ! udpsink host=127.0.0.1 port={Store.AirPlayVideoPort} sync=false"
        };
        if (s.RoomAirplayCode) { a.Add("-pin"); a.Add(s.RoomCode); a.Add("-reg"); a.Add(RegisterFile); }
        var sig = string.Join("\u0001", a);
        return (string.Join(" ", a.Select(Quote)), sig);
    }

    static string Quote(string v) => v.Length > 0 && v.IndexOfAny(new[] { ' ', '"', '!', '\t' }) < 0 ? v : "\"" + v.Replace("\"", "\\\"") + "\"";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!Installed) { Set("missing", "The AirPlay receiver is not installed with this copy of Wall Pro."); _log.LogInformation("AirPlay helper not found at {Path}", ExePath); return; }
        KillStrays();
        string lastCode = _store.Settings.RoomCode;
        int failures = 0;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var s = _store.Settings;
                // A new sharing code (end of meeting): devices paired with the old code must enter the new one.
                if (s.RoomCode != lastCode) { lastCode = s.RoomCode; TryDelete(RegisterFile); }
                var licensed = Licence.Instance?.ShareOn() != false;
                var want = s.RoomAirplay && licensed;
                var (args, sig) = Command();
                bool running; lock (_lock) running = _proc is { HasExited: false };
                bool kick; lock (_lock) { kick = _kick; _kick = false; }
                if (running && (!want || sig != _runningSig || kick)) { Stop(kick ? "stopped by the host" : "settings changed"); running = false; }
                if (!want) { Set("off", licensed ? "AirPlay is switched off for this room." : (Licence.Instance?.ShareOffText() ?? Licence.ShareOffMessage)); }
                else if (!running)
                {
                    if (_proc != null) { failures++; _proc = null; _room.AirPlayReset(); }
                    if (failures > 0 && DateTime.UtcNow - _startedAt < TimeSpan.FromSeconds(Math.Min(60, 5 * failures))) { await Task.Delay(1000, ct); continue; }
                    Start(args, sig);
                }
                else if (DateTime.UtcNow - _startedAt > TimeSpan.FromMinutes(2)) failures = 0;
            }
            catch (Exception e) { Set("error", e.Message); _log.LogWarning(e, "AirPlay helper"); }
            await Task.Delay(1000, ct).ContinueWith(_ => { });
        }
        Stop("Wall Pro is stopping");
    }

    void Start(string args, string sig)
    {
        var psi = new ProcessStartInfo(ExePath, args)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Dir,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        psi.Environment["UXPLAY_WALLPRO"] = "1";
        // The helper brings its own GStreamer. Keep it away from the engine's GStreamer install and plugin cache.
        if (OperatingSystem.IsWindows())
        {
            psi.Environment["PATH"] = Dir + ";" + Environment.GetEnvironmentVariable("PATH");
            psi.Environment["GST_PLUGIN_SYSTEM_PATH_1_0"] = Path.Combine(Dir, "lib", "gstreamer-1.0");
            psi.Environment["GST_PLUGIN_PATH_1_0"] = "";
            psi.Environment["GST_PLUGIN_SCANNER_1_0"] = Path.Combine(Dir, "gst-plugin-scanner.exe");
        }
        psi.Environment["GST_REGISTRY_1_0"] = Path.Combine(_store.DataDir, "airplay-gst-registry.bin");
        psi.Environment["HOME"] = _store.DataDir;   // UxPlay looks for ~/.uxplayrc; there is none
        var p = Process.Start(psi) ?? throw new Exception("could not start the AirPlay receiver");
        lock (_lock) { _proc = p; _runningSig = sig; _startedAt = DateTime.UtcNow; _recent.Clear(); }
        Set("running", $"Ready: iPhones and iPads can mirror to \"{_store.Settings.RoomName}\".");
        _log.LogInformation("AirPlay helper started ({Args})", args);
        _ = Task.Run(() => Read(p, p.StandardOutput));
        _ = Task.Run(() => Read(p, p.StandardError));
    }

    async Task Read(Process p, StreamReader r)
    {
        try
        {
            while (await r.ReadLineAsync() is string line)
            {
                if (line.StartsWith("@@WALLPRO ")) { Handle(p, line[10..]); continue; }
                if (string.IsNullOrWhiteSpace(line)) continue;
                lock (_lock) { _recent.Enqueue(line.Length > 300 ? line[..300] : line); while (_recent.Count > 40) _recent.Dequeue(); }
            }
        }
        catch { }
        if (r != p.StandardOutput) return;   // stdout's reader reports the exit
        try { p.WaitForExit(3000); } catch { }
        bool mine; lock (_lock) mine = _proc == p;
        if (mine && p.HasExited)
        {
            string last; lock (_lock) last = _recent.LastOrDefault(l => l.Contains("ERROR")) ?? _recent.LastOrDefault() ?? "";
            var code = (uint)p.ExitCode;
            // 0xC0000135: a DLL is missing; 0xC0000005: crash.
            var why = last.Length > 0 ? ": " + last : code == 0xC0000135 ? ": a file it needs is missing (reinstall Wall Pro)" : $" (exit code 0x{code:X8})";
            Set("error", "The AirPlay receiver stopped" + why + ". Restarting.");
            lock (_lock) { _recent.Enqueue($"exited with code 0x{code:X8}"); while (_recent.Count > 40) _recent.Dequeue(); }
            _log.LogWarning("AirPlay helper exited with code 0x{Code:X8}", code);
            _room.AirPlayReset();
        }
    }

    void Handle(Process p, string msg)
    {
        if (msg.StartsWith("connections ") && int.TryParse(msg[12..], out var n)) { _room.AirPlayConnections(n); return; }
        if (msg.StartsWith("pin ")) { _log.LogInformation("AirPlay pairing (code shown on the welcome screen)"); return; }
        if (msg.StartsWith("request "))
        {
            var parts = msg[8..].Split('\t');
            var id = parts[0]; var name = parts.Length > 1 ? parts[1] : ""; var model = parts.Length > 2 ? parts[2] : "";
            _ = Task.Run(async () =>
            {
                bool ok;
                try { ok = await _room.AirPlayRequest(name, model); } catch { ok = false; }
                try { lock (_lock) { if (_proc == p && !p.HasExited) { p.StandardInput.WriteLine($"@@ {(ok ? "admit" : "deny")} {id}"); p.StandardInput.Flush(); } } }
                catch { }
            });
        }
    }

    void Stop(string why)
    {
        Process? p; lock (_lock) { p = _proc; _proc = null; }
        if (p == null) return;
        _log.LogInformation("AirPlay helper stopping: {Why}", why);
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(3000); } } catch { }
        _room.AirPlayReset();
    }

    void KillStrays()
    {
        foreach (var p in Process.GetProcessesByName("uxplay"))
        {
            try { if (string.Equals(p.MainModule?.FileName, ExePath, StringComparison.OrdinalIgnoreCase)) p.Kill(true); } catch { }
        }
    }

    void Set(string state, string detail)
    {
        bool changed;
        lock (_lock) { changed = _state != state || _detail != detail; _state = state; _detail = detail; }
        if (changed) _store.Touch("room");
    }

    static void TryDelete(string f) { try { File.Delete(f); } catch { } }
}
