// Hipersign Display Node: runs on a small PC at a display. It pairs with a Wall Pro controller, then plays that
// display's part of a wall full screen. The picture comes from the controller as H.264 over SRT (encrypted) and is
// played by the Wall Pro engine (bundled, hardware decoding); this app is the engine's local "server": it hands the
// engine a one-window scene and passes the engine's status on to the controller.
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hipersign.DisplayNode;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var single = new Mutex(true, @"Local\HipersignDisplayNode", out var first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        // A display must not just vanish: anything unexpected is written to node.log and the app carries on.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("UI error: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Fatal error: " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("Background error: " + e.Exception); e.SetObserved(); };
        Log.Write($"Hipersign Display Node {Application.ProductVersion} starting on {Environment.MachineName}");
        var set = Settings.Load();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--controller" && args[i + 1].Trim().Length > 0) { set.Controller = args[i + 1].Trim(); set.Save(); }
        Application.Run(new NodeForm(set));
    }
}

static class Log
{
    static readonly object L = new();
    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hipersign", "DisplayNode", "node.log");
    public static void Write(string s)
    {
        try
        {
            lock (L)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var fi = new FileInfo(FilePath); if (fi.Exists && fi.Length > 2_000_000) fi.Delete();
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}\r\n");
            }
        }
        catch { }
    }
}

/// <summary>Kept in %LOCALAPPDATA%\Hipersign\DisplayNode\node.json. Id and key are made on first start and prove
/// to the controller that this is the display it approved.</summary>
class Settings
{
    public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Controller { get; set; } = "";
    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hipersign", "DisplayNode");
    static string FilePath => Path.Combine(Dir, "node.json");
    public static Settings Load()
    {
        Settings s;
        try { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); } catch { s = new(); }
        if (s.Controller.Length == 0)   // the address typed in the installer
            try { s.Controller = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hipersign", "DisplayNode", "controller.txt")).Trim(); if (s.Controller.Length > 0) s.Save(); } catch { }
        if (s.Id.Length < 8 || s.Key.Length < 16)
        {
            s.Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
            s.Key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            s.Save();
        }
        return s;
    }
    public void Save() { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); }
}

class NodeForm : Form
{
    readonly Settings _set;
    readonly Label _title = new() { AutoSize = false, Dock = DockStyle.Top, Height = 110, TextAlign = ContentAlignment.BottomCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 30f, FontStyle.Bold), Text = "Hipersign Display Node" };
    readonly Label _code = new() { AutoSize = false, Dock = DockStyle.Top, Height = 220, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(255, 200, 60), Font = new Font("Segoe UI", 96f, FontStyle.Bold), Text = "" };
    readonly Label _text = new() { AutoSize = false, Dock = DockStyle.Top, Height = 160, TextAlign = ContentAlignment.TopCenter, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 20f), Text = "" };
    readonly Label _foot = new() { AutoSize = false, Dock = DockStyle.Bottom, Height = 60, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray, Font = new Font("Segoe UI", 12f), Text = "" };
    readonly CancellationTokenSource _cts = new();
    readonly EngineHost _engine;
    ClientWebSocket? _ws;
    readonly SemaphoreSlim _sendLock = new(1, 1);

    public NodeForm(Settings set)
    {
        _set = set;
        Text = "Hipersign Display Node";
        BackColor = Color.Black; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; ShowInTaskbar = true;
        KeyPreview = true;
        var pad = new Panel { Dock = DockStyle.Top, Height = 140 };
        Controls.Add(_text); Controls.Add(_code); Controls.Add(_title); Controls.Add(pad); Controls.Add(_foot);
        _foot.Text = $"{Environment.MachineName}  ·  {Lx.T("F2: controller address")}  ·  {Lx.T("F3: diagnose")}  ·  {Lx.T("Ctrl+Shift+Q: quit")}";
        _engine = new EngineHost(Path.Combine(AppContext.BaseDirectory, "engine", "WallEngine.exe"));
        _engine.Status += st => _ = Send(st);
        // This page stays up until the player really shows the picture (its first start on a new PC can take a minute
        // while the video runtime looks at its plug-ins); it comes back when the picture stops.
        _engine.Picture += on => { if (IsHandleCreated && !IsDisposed) BeginInvoke(() => { if (on) { if (Visible) Hide(); } else if (!Visible) { Show(); Activate(); } }); };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2) AskController();
            if (e.KeyCode == Keys.F3) _ = Diagnose();
            if (e.KeyCode == Keys.Q && e.Control && e.Shift) Close();
        };
        Shown += (_, _) =>
        {
            Cursor.Hide();
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS | Native.ES_DISPLAY_REQUIRED | Native.ES_SYSTEM_REQUIRED);   // no sleep, no screen saver
            if (_set.Controller.Length == 0) AskController();
            _ = Run();
        };
        FormClosing += (_, _) => { _cts.Cancel(); _engine.Stop(); };
    }

    // 14 Dec 2026: F3 = Diagnose. Tests the way to the controller and makes one zip on the Desktop for Hipersign
    // support (this PC, its screens and network, the node's log and settings without its key, the test results).
    string _lastState = "";
    async Task Diagnose()
    {
        var sb = new StringBuilder(); var fixes = new List<string>();
        sb.AppendLine($"Hipersign Display Node {Application.ProductVersion} on {Environment.MachineName}, {RuntimeInformation.OSDescription}, {Environment.ProcessorCount} threads");
        sb.AppendLine($"Made {DateTime.Now:yyyy-MM-dd HH:mm:ss}. Controller: {(_set.Controller.Length > 0 ? _set.Controller : "(not set)")}. Paired: {(_set.Key.Length > 0 ? "yes" : "no")}. Connected: {(_ws?.State == WebSocketState.Open ? "yes" : "no")}. Showing the picture: {(_engine.Playing ? "yes" : "no")}.");
        sb.AppendLine($"Engine: {(File.Exists(Path.Combine(AppContext.BaseDirectory, "engine", "WallEngine.exe")) ? "installed" : "MISSING (reinstall the Display Node)")}. Last state on screen: {_lastState}");
        foreach (var sc in Screen.AllScreens) sb.AppendLine($"Screen {sc.DeviceName}: {sc.Bounds.Width}x{sc.Bounds.Height}{(sc.Primary ? " (main)" : "")}");
        try { foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback))
            sb.AppendLine($"Network {ni.Name}: {string.Join(", ", ni.GetIPProperties().UnicastAddresses.Select(a => a.Address.ToString()))} ({ni.Speed / 1_000_000} Mbit/s)"); } catch { }
        sb.AppendLine(); sb.AppendLine("Tests:");
        if (_set.Controller.Length == 0) { sb.AppendLine("  The controller's address is not set."); fixes.Add("Press F2 and type the controller's address."); }
        else
        {
            Uri? u = null; try { u = WsUri(_set.Controller); } catch { sb.AppendLine($"  \"{_set.Controller}\" is not an address."); fixes.Add("Press F2 and correct the address."); }
            if (u != null)
            {
                try { var ips = await Dns.GetHostAddressesAsync(u.Host); sb.AppendLine($"  Name {u.Host}: {string.Join(", ", ips.Select(i => i.ToString()))}"); }
                catch (Exception e) { sb.AppendLine($"  Name {u.Host} not found: {e.Message}"); fixes.Add("Use the controller's IP address instead of its name (F2)."); }
                try { using var tc = new TcpClient(); var t = tc.ConnectAsync(u.Host, u.Port); if (await Task.WhenAny(t, Task.Delay(4000)) == t && tc.Connected) sb.AppendLine($"  Port {u.Port}: open"); else { sb.AppendLine($"  Port {u.Port}: no answer in 4 s"); fixes.Add($"Check the network cable, and that port {u.Port} is allowed in the firewall on the controller."); } }
                catch (Exception e) { sb.AppendLine($"  Port {u.Port}: {e.Message}"); fixes.Add("Check that the controller is on and on the same network."); }
                try { using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(5) }; var r = await h.GetAsync($"http://{u.Host}:{u.Port}/signage"); sb.AppendLine($"  The controller answers: {(int)r.StatusCode}"); } catch (Exception e) { sb.AppendLine($"  The controller does not answer: {e.Message}"); }
            }
        }
        if (_set.Key.Length == 0) fixes.Add("Approve this display on the controller: Displays → Network displays, type the code shown here.");
        sb.AppendLine(); sb.AppendLine(fixes.Count == 0 ? "Nothing wrong found here." : "What to do:"); foreach (var f in fixes) sb.AppendLine("  - " + f);
        var desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); if (desk.Length == 0) desk = Path.GetTempPath();
        var zipPath = Path.Combine(desk, $"hipersign-display-node-diagnose-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}.zip");
        try
        {
            using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
            {
                void Text(string n, string t) { var e = zip.CreateEntry(n); using var w = new StreamWriter(e.Open()); w.Write(t); }
                Text("README.txt", sb.ToString());
                Text("settings.json", JsonSerializer.Serialize(new { _set.Id, key = _set.Key.Length > 0 ? "(hidden)" : "", _set.Controller }, new JsonSerializerOptions { WriteIndented = true }));
                try { using var fs = new FileStream(Log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var rd = new StreamReader(fs); Text("node.log", rd.ReadToEnd()); } catch { }
                foreach (var f in new[] { "engine.log" }) { var p = Path.Combine(Path.GetDirectoryName(Log.FilePath)!, f); if (File.Exists(p)) try { using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var rd = new StreamReader(fs); Text(f, rd.ReadToEnd()); } catch { } }
            }
            Log.Write("Diagnose file made: " + zipPath);
        }
        catch (Exception e) { zipPath = "(could not save: " + e.Message + ")"; }
        Say(Lx.T("Diagnose"), "", (fixes.Count == 0 ? Lx.T("Nothing wrong found here.") : string.Join("\n", fixes.Take(3).Select(x => Lx.T(x)))) + $"\n\n{Lx.T("The diagnose file is on the Desktop:")}\n{Path.GetFileName(zipPath)}\n{Lx.T("Send it to Hipersign support.")}");
        if (!Visible) BeginInvoke(() => { Show(); Activate(); });
    }

    void Say(string title, string code, string text) => BeginInvoke(() => { _lastState = (title + " · " + code + " · " + text).Replace("\n", " "); _title.Text = title; _code.Text = code; _text.Text = text; });

    void AskController()
    {
        Cursor.Show();
        using var f = new Form { Text = Lx.T("Controller"), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, Width = 520, Height = 200, TopMost = true, MinimizeBox = false, MaximizeBox = false };
        var l = new Label { Text = Lx.T("Address of the Wall Pro controller (for example 192.168.1.20 or 192.168.1.20:8080):"), AutoSize = false, Left = 16, Top = 14, Width = 470, Height = 40 };
        var t = new TextBox { Left = 16, Top = 58, Width = 470, Text = _set.Controller };
        var ok = new Button { Text = Lx.T("Save"), Left = 330, Top = 100, Width = 75, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = Lx.T("Cancel"), Left = 411, Top = 100, Width = 75, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { l, t, ok, cancel }); f.AcceptButton = ok; f.CancelButton = cancel;
        if (f.ShowDialog(this) == DialogResult.OK && t.Text.Trim().Length > 0)
        {
            _set.Controller = t.Text.Trim(); _set.Save();
            try { _ws?.Abort(); } catch { }   // reconnect to the new address
        }
        Cursor.Hide();
    }

    static Uri WsUri(string c)
    {
        c = c.Trim().TrimEnd('/');
        if (!c.Contains("://")) c = "http://" + c;
        var u = new Uri(c);
        var port = u.IsDefaultPort && !c[(c.IndexOf("://") + 3)..].Contains(':') ? (u.Scheme == "https" ? 443 : 8080) : u.Port;
        return new Uri($"{(u.Scheme == "https" ? "wss" : "ws")}://{u.Host}:{port}/ws/node");
    }

    async Task Run()
    {
        var wait = 2;
        while (!_cts.IsCancellationRequested)
        {
            if (_set.Controller.Length == 0) { Say("Hipersign Display Node", "", Lx.T("Press F2 and type the address of the Wall Pro controller.")); await Task.Delay(2000); continue; }
            Uri uri;
            try { uri = WsUri(_set.Controller); } catch { Say("Hipersign Display Node", "", Lx.T("\"{0}\" is not an address. Press F2 to correct it.", _set.Controller)); await Task.Delay(3000); continue; }
            if (!_engine.Playing) Say("Hipersign Display Node", "", Lx.T("Connecting to {0}…", uri.Host));
            var ws = new ClientWebSocket(); ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
            _ws = ws;
            try
            {
                using var to = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token); to.CancelAfter(8000);
                await ws.ConnectAsync(uri, to.Token);
                wait = 2;
                var scr = Screen.PrimaryScreen!.Bounds;
                await Send(new { t = "hello", id = _set.Id, key = _set.Key, machine = Environment.MachineName, kind = "windows", version = Application.ProductVersion, screenW = scr.Width, screenH = scr.Height });
                var buf = new byte[64 * 1024];
                while (ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
                {
                    var sb = new StringBuilder(); WebSocketReceiveResult r;
                    do { r = await ws.ReceiveAsync(buf, _cts.Token); if (r.MessageType == WebSocketMessageType.Close) break; sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count)); } while (!r.EndOfMessage);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    JsonNode? m; try { m = JsonNode.Parse(sb.ToString()); } catch { continue; }
                    if (m != null) OnMessage(m, uri.Host);
                }
            }
            catch (Exception e) when (!_cts.IsCancellationRequested)
            {
                if (!_engine.Playing) Say("Hipersign Display Node", "", Lx.T("Cannot reach the controller at {0} ({1}). Trying again…", uri.Host, Short(e)));
            }
            finally { try { ws.Dispose(); } catch { } }
            if (_cts.IsCancellationRequested) break;
            await Task.Delay(TimeSpan.FromSeconds(wait)); wait = Math.Min(wait * 2, 15);
        }
    }

    static string Short(Exception e) => (e.InnerException?.Message ?? e.Message).Split('\n')[0].TrimEnd('.');

    void OnMessage(JsonNode m, string host)
    {
        switch ((string?)m["t"])
        {
            case "pair":
                _engine.Stop();
                var code = (string?)m["code"] ?? "";
                Say(Lx.T("Approve this display"), code.Length == 6 ? code[..3] + " " + code[3..] : code,
                    Lx.T("In the Wall Pro console on {0}, open Display nodes, check this code and approve {1}.", (string?)m["controller"] ?? host, Environment.MachineName));
                break;
            case "idle":
                _engine.Stop();
                Say((string?)m["name"] ?? Lx.T("Display"), "", Lx.T((string?)m["text"] ?? ""));
                break;
            case "denied":
                _engine.Stop();
                Say(Lx.T("Not connected"), "", Lx.T((string?)m["text"] ?? "The controller refused this display."));
                break;
            case "play":
                Say((string?)m["name"] ?? Lx.T("Display"), "", Lx.T("Starting the picture…"));
                _engine.Play(new Play(host, (int?)m["port"] ?? 0, (string?)m["pass"] ?? "", (int?)m["latency"] ?? 120, (int?)m["w"] ?? 1920, (int?)m["h"] ?? 1080, (string?)m["label"] ?? ""));
                break;
            case "identify":
                _engine.Identify((string?)m["name"] ?? Environment.MachineName);
                if (!_engine.Playing) { var keep = _code.Text; Say(_title.Text, (string?)m["name"] ?? "", _text.Text); _ = Task.Delay(10000).ContinueWith(_ => Say(_title.Text, keep, _text.Text)); }
                break;
        }
    }

    async Task Send(object msg)
    {
        var ws = _ws; if (ws?.State != WebSocketState.Open) return;
        await _sendLock.WaitAsync();
        try { await ws.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(msg)), WebSocketMessageType.Text, true, _cts.Token); } catch { } finally { _sendLock.Release(); }
    }
}

record Play(string Host, int Port, string Pass, int Latency, int W, int H, string Label);

/// <summary>Runs the Wall Pro engine as this display's player and acts as its server on 127.0.0.1 (one JSON message
/// per line): sends it a scene of one full-screen window playing the SRT stream, and reads its status.</summary>
class EngineHost
{
    readonly string _exe;
    readonly TcpListener _listen = new(IPAddress.Loopback, 0);
    readonly object _lock = new();
    Process? _proc; StreamWriter? _w; Play? _play; string? _msg; DateTime _msgUntil;
    public event Action<object>? Status;
    public event Action<bool>? Picture;   // true once the engine shows the picture, false when it stops
    bool _shown;
    public bool Playing { get { lock (_lock) return _play != null; } }

    public EngineHost(string exe)
    {
        _exe = exe;
        _listen.Start();
        _ = Accept();
        _ = Watch();
    }

    public void Play(Play p)
    {
        lock (_lock)
        {
            if (_play == p && _proc is { HasExited: false }) return;   // the same picture: nothing to do
            _play = p;
        }
        Log.Write($"Play {p.Label} from {p.Host}:{p.Port} ({p.W}x{p.H})");
        Push();
        Ensure();
    }

    public void Stop()
    {
        Process? p;
        lock (_lock) { if (_play == null && _proc == null) return; _play = null; p = _proc; _proc = null; _w = null; }
        try { if (p is { HasExited: false }) { p.Kill(); p.WaitForExit(3000); } } catch { }
        Shown(false);
    }

    public void Identify(string name) { lock (_lock) { _msg = name; _msgUntil = DateTime.UtcNow.AddSeconds(10); } Push(); _ = Task.Delay(10500).ContinueWith(_ => Push()); }

    void Ensure()
    {
        lock (_lock)
        {
            if (_play == null || _proc is { HasExited: false }) return;
            if (!File.Exists(_exe)) { Status?.Invoke(new { t = "state", playing = false, error = "The player (engine) is missing; reinstall the Display Node app." }); return; }
            var port = ((IPEndPoint)_listen.LocalEndpoint).Port;
            var psi = new ProcessStartInfo(_exe, $"--server 127.0.0.1:{port} --mode span --node") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(_exe)! };
            _proc = Process.Start(psi);
            Log.Write($"Started the player: {_exe}");
            if (_proc != null) Job.Add(_proc);
        }
    }

    void Shown(bool on) { if (_shown == on) return; _shown = on; Picture?.Invoke(on); }

    /// <summary>Restarts the engine if it stops while a picture should be shown.</summary>
    async Task Watch()
    {
        while (true)
        {
            await Task.Delay(3000);
            bool need; int code = 0;
            lock (_lock) { need = _play != null && (_proc == null || _proc.HasExited); if (need && _proc != null) try { code = _proc.ExitCode; } catch { } }
            if (need) { Shown(false); if (code != 0) Log.Write($"The player stopped (exit {code}); starting it again"); Ensure(); }
        }
    }

    async Task Accept()
    {
        while (true)
        {
            TcpClient c;
            try { c = await _listen.AcceptTcpClientAsync(); } catch { await Task.Delay(500); continue; }
            _ = Serve(c);
        }
    }

    async Task Serve(TcpClient c)
    {
        using var _ = c;
        var s = c.GetStream();
        var w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        lock (_lock) _w = w;
        Push();
        using var r = new StreamReader(s, Encoding.UTF8);
        var last = DateTime.MinValue;
        try
        {
            while (await r.ReadLineAsync() is string line)
            {
                if (DateTime.UtcNow - last < TimeSpan.FromSeconds(3)) continue;
                JsonNode? m; try { m = JsonNode.Parse(line); } catch { continue; }
                if ((string?)m?["type"] != "status") continue;
                last = DateTime.UtcNow;
                var src = (m!["sources"] as JsonArray)?.FirstOrDefault(x => (string?)x?["id"] == "node");
                var state = (string?)src?["state"] ?? "";
                Shown(state == "playing");
                Status?.Invoke(new { t = "state", playing = state == "playing", fmt = (string?)src?["fmt"] ?? "", fps = (double?)m["fps"] ?? 0, error = state == "playing" ? "" : $"{state} {(string?)src?["fmt"]}".Trim() });
            }
        }
        catch { }
        lock (_lock) if (_w == w) _w = null;
    }

    void Push()
    {
        string line;
        lock (_lock)
        {
            if (_w == null || _play == null) return;
            var p = _play;
            var msg = _msg != null && DateTime.UtcNow < _msgUntil ? new { text = _msg, style = "info", pos = "full", blink = false } : null;
            line = JsonSerializer.Serialize(new
            {
                type = "scene", layout = "node", mode = "span",
                wall = new { name = p.Label, cols = 1, rows = 1, dw = p.W, dh = p.H, bg = "#000000" },
                message = msg,
                windows = new[] { new {
                    id = "node", x = 0, y = 0, w = p.W, h = p.H, z = 1, fit = "fill", caption = "",
                    src = new { id = "node", type = "stream", name = p.Label, uri = $"srt://{p.Host}:{p.Port}?mode=caller", secret = p.Pass, lowLatency = true, reconnectSec = 1 } } },
            });
        }
        try { lock (_lock) _w?.WriteLine(line); } catch { }
    }
}

static class Job
{
    static IntPtr _job;
    public static void Add(Process p)
    {
        try
        {
            if (_job == IntPtr.Zero)
            {
                _job = Native.CreateJobObject(IntPtr.Zero, null);
                var info = new Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = new Native.JOBOBJECT_BASIC_LIMIT_INFORMATION { LimitFlags = 0x2000 } };   // kill on close
                var len = Marshal.SizeOf(info); var ptr = Marshal.AllocHGlobal(len);
                Marshal.StructureToPtr(info, ptr, false); Native.SetInformationJobObject(_job, 9, ptr, (uint)len); Marshal.FreeHGlobal(ptr);
            }
            Native.AssignProcessToJobObject(_job, p.Handle);
        }
        catch { }
    }
}

static class Native
{
    public const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);
    [StructLayout(LayoutKind.Sequential)] public struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] public struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] public struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateJobObject(IntPtr a, string? name);
    [DllImport("kernel32.dll")] public static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
    [DllImport("kernel32.dll")] public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
}
