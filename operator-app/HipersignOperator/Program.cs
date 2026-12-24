using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;

namespace Hipersign.Operator;

/// <summary>
/// Hipersign Operator: runs on an operator's PC in a control room. Push the mouse past the chosen edge of this PC's
/// screens and the pointer carries on across the video wall of a Hipersign Wall Pro controller; move it back over the
/// same edge of the wall to return. On the wall, clicks, scrolling and typing go to the computer window (VNC, RDP,
/// web page) under the pointer. Ctrl+Alt+Esc brings the mouse back at once.
/// </summary>
static class Program
{
    [STAThread]
    static void Main()
    {
        using var single = new Mutex(true, "Hipersign.Operator.Single", out var first);
        if (!first) { MessageBox.Show(Lx.T("Hipersign Operator is already running (see the notification area)."), "Hipersign Operator"); return; }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public class Settings
{
    public string Address { get; set; } = "";
    public string User { get; set; } = "";
    public string? Secret { get; set; }          // password, protected for this Windows user (DPAPI)
    public string Edge { get; set; } = "top";
    public string Wall { get; set; } = "main";
    public bool AutoStart { get; set; } = true;
    /// <summary>1.5: let people control this PC from the wall while its screen is sent there (off unless the operator ticks it).</summary>
    public bool AllowControl { get; set; }
    /// <summary>1.5: pictures a second for Lx.T("Send to wall") (30 or 60).</summary>
    public int SendFps { get; set; } = 30;
    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hipersign", "Operator");
    static string File => Path.Combine(Dir, "settings.json");
    public static Settings Load() { try { return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File)) ?? new(); } catch { return new(); } }
    public void Save() { try { Directory.CreateDirectory(Dir); System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this)); } catch { } }
    public string Password
    {
        get { try { return Secret == null ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Secret), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }
        set => Secret = string.IsNullOrEmpty(value) ? null : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    }
}

public class MainForm : Form
{
    readonly Settings _set = Settings.Load();
    readonly TextBox _addr = new() { Width = 220 }, _user = new() { Width = 220 }, _pass = new() { Width = 220, UseSystemPasswordChar = true };
    readonly ComboBox _edge = new() { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList }, _wall = new() { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly CheckBox _auto = new() { Text = Lx.T("Start with Windows"), AutoSize = true };
    readonly Button _go = new() { Text = Lx.T("Connect"), AutoSize = true };
    // 1.5 operator node
    readonly Button _send = new() { Text = Lx.T("Send to wall…"), AutoSize = true };
    readonly Button _test = new() { Text = Lx.T("Test connection"), AutoSize = true };
    readonly Button _diag = new() { Text = Lx.T("Diagnose…"), AutoSize = true };
    readonly CheckBox _ctl = new() { Text = Lx.T("Let others control this PC from the wall"), AutoSize = true };
    readonly CheckBox _fps60 = new() { Text = Lx.T("Smooth video (60 pictures a second; more network)"), AutoSize = true };
    readonly Label _sends = new() { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.FromArgb(180, 30, 40), Text = "" };
    readonly Label _state = new() { AutoSize = true, MaximumSize = new Size(420, 0), Text = Lx.T("Not connected.") };
    readonly NotifyIcon _tray = new() { Text = "Hipersign Operator", Visible = true };
    readonly Bridge _bridge;

    static readonly (string key, string label)[] Edges = { ("top", Lx.T("Top of my screens (the wall is above)")), ("bottom", Lx.T("Bottom of my screens")), ("left", Lx.T("Left of my screens")), ("right", Lx.T("Right of my screens")) };

    public MainForm()
    {
        Text = "Hipersign Operator"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(16); Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); _tray.Icon = Icon; } catch { _tray.Icon = SystemIcons.Application; }
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        void Row(string l, Control c) { t.Controls.Add(new Label { Text = l, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 10, 0) }); t.Controls.Add(c); }
        Row(Lx.T("Controller address"), _addr); Row(Lx.T("Sign-in name"), _user); Row(Lx.T("Password"), _pass); Row(Lx.T("The wall is past the"), _edge); Row(Lx.T("Wall"), _wall);
        t.Controls.Add(new Label()); t.Controls.Add(_auto);
        t.Controls.Add(new Label()); t.Controls.Add(_go);
        t.Controls.Add(new Label()); t.Controls.Add(_state);
        var help = new Label { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.DimGray, Margin = new Padding(0, 10, 0, 0),
            Text = Lx.T("Push the mouse past that edge of your screens to move onto the wall; move back over the same edge of the wall to return. Ctrl+Alt+Esc brings the mouse back at once.") };
        t.Controls.Add(new Label()); t.Controls.Add(help);
        t.Controls.Add(new Label { Text = Lx.T("Send to wall"), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(0, 16, 10, 0) });
        var sendRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0, 12, 0, 0) };
        var tools = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
        tools.Controls.Add(_send); tools.Controls.Add(_test); tools.Controls.Add(_diag);
        sendRow.Controls.Add(tools); sendRow.Controls.Add(_sends); sendRow.Controls.Add(_fps60); sendRow.Controls.Add(_ctl);
        sendRow.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.DimGray,
            Text = Lx.T("Shows this PC's screen, one monitor, a part of the screen or one window on the wall as a source. A red frame shows what is sent; it is not in the picture itself.") });
        t.Controls.Add(sendRow);
        Controls.Add(t);
        foreach (var (_, l) in Edges) _edge.Items.Add(l);
        _edge.SelectedIndex = Math.Max(0, Array.FindIndex(Edges, e => e.key == _set.Edge));
        _wall.Items.Add(Lx.T("Main wall")); _wall.SelectedIndex = 0;
        _addr.Text = _set.Address; _user.Text = _set.User; _pass.Text = _set.Password; _auto.Checked = _set.AutoStart;
        _bridge = new Bridge(this);
        _bridge.State += s => BeginInvoke(() => { _state.Text = s; _tray.Text = Lx.T("Hipersign Operator: {0}", s)[..Math.Min(63, Lx.T("Hipersign Operator: {0}", s).Length)]; });
        _bridge.Walls += ws => BeginInvoke(() =>
        {
            _wall.Items.Clear(); _wallIds.Clear();
            foreach (var (id, name) in ws) { _wall.Items.Add(name); _wallIds.Add(id); }
            var i = _wallIds.IndexOf(_set.Wall); _wall.SelectedIndex = i >= 0 ? i : 0;
        });
        _go.Click += (_, _) => Connect();
        _ctl.Checked = _set.AllowControl; _fps60.Checked = _set.SendFps >= 60;
        _ctl.CheckedChanged += (_, _) => { _set.AllowControl = _ctl.Checked; _set.Save(); _bridge.Reconfigure(_set); };
        _fps60.CheckedChanged += (_, _) => { _set.SendFps = _fps60.Checked ? 60 : 30; _set.Save(); };
        _send.Click += (_, _) => SendMenu().Show(_send, new Point(0, _send.Height));
        _test.Click += async (_, _) => { _test.Enabled = false; try { MessageBox.Show(this, await _bridge.Test(), Lx.T("Hipersign Operator: connection test")); } finally { _test.Enabled = true; } };
        // 14 Dec 2026: Diagnose: the connection test, this PC and the screen sender, in one zip on the Desktop for
        // Hipersign support (the password is never in it); the summary is also copied for an email or chat.
        _diag.Click += async (_, _) =>
        {
            _diag.Enabled = false;
            try
            {
                var test = await _bridge.Test(); var info = _bridge.Diagnostics();
                var sb = new StringBuilder(); sb.AppendLine(info); sb.AppendLine("Connection test:"); sb.AppendLine(test);
                sb.AppendLine($"Settings: controller {_set.Address}, user {_set.User}, edge {_set.Edge}, wall {_set.Wall}, start with Windows {_set.AutoStart}, control from the wall {_set.AllowControl}, {_set.SendFps} pictures/s");
                foreach (var sc in Screen.AllScreens) sb.AppendLine($"Screen {sc.DeviceName}: {sc.Bounds}{(sc.Primary ? " (main)" : "")}");
                try { foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback))
                    sb.AppendLine($"Network {ni.Name}: {string.Join(", ", ni.GetIPProperties().UnicastAddresses.Select(a => a.Address.ToString()))} ({ni.Speed / 1_000_000} Mbit/s)"); } catch { }
                var desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); if (desk.Length == 0) desk = Path.GetTempPath();
                var zipPath = Path.Combine(desk, $"hipersign-operator-diagnose-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}.zip");
                using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
                {
                    void Text(string n, string t) { var e = zip.CreateEntry(n); using var w = new StreamWriter(e.Open()); w.Write(t); }
                    Text("README.txt", $"Hipersign Operator diagnose, {DateTime.Now:yyyy-MM-dd HH:mm:ss}\r\n\r\n" + sb);
                    try { using var fs = new FileStream(ScreenCapture.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var rd = new StreamReader(fs); var all = rd.ReadToEnd(); Text("sender.log", all.Length > 3_000_000 ? all[^3_000_000..] : all); } catch { }
                }
                try { Clipboard.SetText(sb.ToString()); } catch { }
                _state.Text = Lx.T("Diagnose file saved on the Desktop and the summary copied: send them to Hipersign support.");
                if (MessageBox.Show(this, test + "\r\n\r\n" + Lx.T("The diagnose file is on the Desktop:") + "\r\n" + Path.GetFileName(zipPath) + "\r\n\r\n" + Lx.T("Open the folder?"), Lx.T("Hipersign Operator: diagnose"), MessageBoxButtons.YesNo) == DialogResult.Yes)
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + zipPath + "\"");
            }
            catch (Exception e) { _state.Text = Lx.T("Diagnose failed: {0}", e.Message); }
            finally { _diag.Enabled = true; }
        };
        _bridge.SendsChanged += () => BeginInvoke(() => _sends.Text = _bridge.SendsText());
        _wall.SelectedIndexChanged += (_, _) => { if (_wall.SelectedIndex >= 0 && _wall.SelectedIndex < _wallIds.Count && _set.Wall != _wallIds[_wall.SelectedIndex]) { _set.Wall = _wallIds[_wall.SelectedIndex]; _set.Save(); _bridge.Reconfigure(_set); } };
        _edge.SelectedIndexChanged += (_, _) => { _set.Edge = Edges[_edge.SelectedIndex].key; _set.Save(); _bridge.Reconfigure(_set); };
        _auto.CheckedChanged += (_, _) => { _set.AutoStart = _auto.Checked; _set.Save(); AutoStart(_auto.Checked); };
        var menu = new ContextMenuStrip();
        menu.Items.Add(Lx.T("Open"), null, (_, _) => { Show(); WindowState = FormWindowState.Normal; Activate(); });
        menu.Items.Add(Lx.T("Bring the mouse back to this PC"), null, (_, _) => _bridge.Leave());
        var sendItem = new ToolStripMenuItem(Lx.T("Send to wall"));
        sendItem.DropDownOpening += (_, _) => { sendItem.DropDownItems.Clear(); foreach (var i in SendMenu().Items.Cast<ToolStripItem>().ToList()) sendItem.DropDownItems.Add(i); };
        sendItem.DropDownItems.Add("…");
        menu.Items.Add(sendItem);
        menu.Items.Add(Lx.T("Diagnose…"), null, (_, _) => { Show(); WindowState = FormWindowState.Normal; Activate(); _diag.PerformClick(); });
        menu.Items.Add(Lx.T("Quit"), null, (_, _) => { _quit = true; Close(); });
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => { Show(); WindowState = FormWindowState.Normal; Activate(); };
        FormClosing += (_, e) => { if (!_quit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); _tray.ShowBalloonTip(3000, "Hipersign Operator", Lx.T("Still running. Right-click the icon to quit."), ToolTipIcon.Info); } };
        FormClosed += (_, _) => { _bridge.Dispose(); _tray.Visible = false; };
        Shown += (_, _) => { if (_set.Address.Length > 0 && _set.User.Length > 0 && _set.Secret != null) { Connect(); if (!IsController()) BeginInvoke(Hide); } };
        AutoStart(_set.AutoStart);
    }
    readonly List<string> _wallIds = new() { "main" };

    /// <summary>1.5: what can be sent: each monitor, a part of the screen, a window; and stopping what is sent.</summary>
    ContextMenuStrip SendMenu()
    {
        var m = new ContextMenuStrip();
        if (!_bridge.Connected) { m.Items.Add(new ToolStripMenuItem(Lx.T("Connect to the controller first")) { Enabled = false }); return m; }
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
        {
            var sc = screens[i]; var n = i + 1;
            m.Items.Add(Lx.T("Monitor {0} ({1} × {2}){3}", n, sc.Bounds.Width, sc.Bounds.Height, sc.Primary ? Lx.T(", main") : ""), null, (_, _) => _bridge.StartSend($"monitor:{n}", Lx.T("Monitor {0}", n), sc.Bounds, IntPtr.Zero, _set));
        }
        m.Items.Add(Lx.T("A part of the screen…"), null, (_, _) =>
        {
            using var p = new RegionPicker(); p.ShowDialog();
            if (p.Result is Rectangle r) _bridge.StartSend("region", Lx.T("Part of the screen"), r, IntPtr.Zero, _set);
        });
        var win = new ToolStripMenuItem(Lx.T("A window"));
        foreach (var (h, title) in ScreenCapture.Windows().Take(30))
        {
            var t = title.Length > 60 ? title[..60] + "…" : title;
            win.DropDownItems.Add(t, null, (_, _) => _bridge.StartSend("window:" + (title.Length > 80 ? title[..80] : title), t, ScreenCapture.WindowRect(h), h, _set));
        }
        if (win.DropDownItems.Count == 0) win.Enabled = false;
        m.Items.Add(win);
        var active = _bridge.ActiveSends();
        if (active.Count > 0)
        {
            m.Items.Add(new ToolStripSeparator());
            foreach (var (key, label) in active) m.Items.Add(Lx.T("Stop sending {0}", label), null, (_, _) => _bridge.StopSend(key));
            if (active.Count > 1) m.Items.Add(Lx.T("Stop sending everything"), null, (_, _) => _bridge.StopAllSends());
        }
        return m;
    }
    bool _quit;

    void Connect()
    {
        _set.Address = _addr.Text.Trim(); _set.User = _user.Text.Trim(); _set.Password = _pass.Text; _set.Edge = Edges[Math.Max(0, _edge.SelectedIndex)].key; _set.Save();
        if (_set.Address.Length == 0 || _set.User.Length == 0) { _state.Text = Lx.T("Type the controller's address and your sign-in."); return; }
        // On the controller itself the wall is this PC's own screens, so there is no edge to cross (seen 30 Nov 2026).
        if (IsController()) { _state.Text = Lx.T("This PC is the video wall controller itself. Run the Operator app on an operator's own PC in front of the wall; on the controller, use the console instead."); return; }
        _bridge.Start(_set);
    }

    /// <summary>True when Wall Pro's control server or wall engine runs on this PC.</summary>
    static bool IsController()
    {
        foreach (var n in new[] { "WallEngine", "WallPro.Server" })
        {
            try { var ps = System.Diagnostics.Process.GetProcessesByName(n); var any = ps.Length > 0; foreach (var p in ps) p.Dispose(); if (any) return true; } catch { }
        }
        return false;
    }

    static void AutoStart(bool on)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (on) k?.SetValue("HipersignOperator", "\"" + Application.ExecutablePath + "\""); else k?.DeleteValue("HipersignOperator", false);
        }
        catch { }
    }
}

/// <summary>The connection to the controller and the mouse and keyboard hooks.</summary>
public sealed class Bridge : IDisposable
{
    readonly Form _ui;
    public event Action<string>? State;
    public event Action<List<(string id, string name)>>? Walls;
    Settings _set = new();
    CancellationTokenSource? _cts;
    ClientWebSocket? _ws;
    readonly BlockingCollection<string> _out = new(new ConcurrentQueue<string>(), 2000);
    IntPtr _mouseHook, _keyHook;
    readonly Native.HookProc _mouseProc, _keyProc;   // kept alive while hooked
    volatile bool _onWall;
    Point _center; int _edgeHits; Overlay? _overlay;
    // 1.5 operator node
    readonly Dictionary<string, Sending> _sending = new();
    public event Action? SendsChanged;
    public bool Connected => _ws?.State == WebSocketState.Open;
    public string ControllerVersion = ""; public bool EngineOn = true;

    /// <summary>10 Dec 2026 (note 18): a step-by-step check of the way to the wall, in plain words.</summary>
    public async Task<string> Test()
    {
        var sb = new StringBuilder(); var b = Base(_set.Address);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
            var t0 = DateTime.UtcNow; using var r = await http.GetAsync(b + "/");
            sb.AppendLine(Lx.T("✓ The controller {0} answers ({1} ms).", b, (int)(DateTime.UtcNow - t0).TotalMilliseconds));
        }
        catch (Exception e) { sb.AppendLine(Lx.T("✗ The controller {0} does not answer: {1}. Check the address, the network and that Wall Pro is running there.", b, e.Message)); return sb.ToString(); }
        sb.AppendLine(Connected ? Lx.T("✓ Signed in as {0}.", _set.User) : Lx.T("✗ Not signed in to the controller (see the message above the Send to wall button)."));
        if (ControllerVersion.Length > 0)
        {
            var ok = Version.TryParse(ControllerVersion, out var v) && v >= new Version(0, 9, 117);
            sb.AppendLine(ok ? Lx.T("✓ Wall Pro {0} on the controller.", ControllerVersion) : Lx.T("✗ Wall Pro {0} on the controller: update it to 0.9.117 or later for Send to wall.", ControllerVersion));
        }
        sb.AppendLine(EngineOn ? Lx.T("✓ The wall engine is running.") : Lx.T("✗ The wall engine is not running on the controller: start it from the console (System → Engine)."));
        // 10 Dec 2026: the picture goes over UDP 9100–9163; the controller echoes on 9163 when UDP gets through.
        var host = new Uri(b).Host;
        if (await ScreenCapture.Echo(host)) sb.AppendLine(Lx.T("✓ UDP to the controller gets through (ports 9100–9163)."));
        else if (Version.TryParse(ControllerVersion, out var cv) && cv >= new Version(0, 9, 145)) sb.AppendLine(Lx.T("✗ UDP to {0} is blocked: the picture cannot get through. Allow UDP 9100–9163 in the controller's firewall or antivirus, and check that this PC and the controller are on the same network (no guest Wi-Fi or VLAN in between).", host));
        else sb.AppendLine(Lx.T("… The UDP check needs Wall Pro 0.9.145 or later on the controller."));
        sb.AppendLine(ScreenCapture.Ready ? Lx.T("✓ The screen sender is on this PC.") : Lx.T("… The screen sender has not been downloaded yet; it comes the first time you send."));
        lock (_sending)
            foreach (var x in _sending.Values)
                sb.AppendLine(x.State == "Sending" ? Lx.T("✓ {0}: on the wall (UDP port {1}).", x.Label, x.Port) : $"✗ {x.Label}: {Lx.T(x.State)}");
        if (_sending.Count == 0) sb.AppendLine(Lx.T("Send something to the wall to test the picture itself (UDP 9100–9163 to the controller)."));
        return sb.ToString();
    }

    public string Diagnostics()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Hipersign Operator {Application.ProductVersion} on {Environment.MachineName} ({Environment.OSVersion})");
        sb.AppendLine($"Controller {Base(_set.Address)}, Wall Pro {(ControllerVersion.Length > 0 ? ControllerVersion : "unknown")}, signed in: {Connected}, wall engine running: {EngineOn}");
        sb.AppendLine($"Screen sender: {(ScreenCapture.Ready ? ScreenCapture.FfmpegPath : "not downloaded")}");
        sb.AppendLine($"Log: {ScreenCapture.LogPath}");
        lock (_sending)
            foreach (var x in _sending.Values)
            {
                sb.AppendLine($"--- {x.Label}: {x.State} (UDP {x.Port}, {x.Encoder}, {x.Rect.Width}x{x.Rect.Height})");
                lock (x.Recent) foreach (var l in x.Recent) sb.AppendLine("  " + l);
            }
        return sb.ToString();
    }

    public Bridge(Form ui)
    {
        _ui = ui;
        _mouseProc = MouseProc; _keyProc = KeyProc;
        _ = Task.Run(SendLoop);
    }

    public void Start(Settings s)
    {
        _set = s;
        _cts?.Cancel(); _cts = new CancellationTokenSource();
        Hook();
        _ = Task.Run(() => Run(_cts.Token));
    }
    public void Reconfigure(Settings s) { _set = s; if (_ws?.State == WebSocketState.Open) Hello(); }

    // ---------- 1.5 operator node: send this PC's screen to the wall ----------
    public List<(string key, string label)> ActiveSends() { lock (_sending) return _sending.Values.Select(x => (x.Key, x.Label)).ToList(); }
    public string SendsText()
    {
        lock (_sending)
            return _sending.Count == 0 ? "" : string.Join("\n", _sending.Values.Select(x => $"● {x.Label}: {Lx.T(x.State)}{(x.State == "Sending" ? $" ({x.Encoder}, {x.Rect.Width & ~1} × {x.Rect.Height & ~1})" : "")}"));
    }
    public async void StartSend(string key, string label, Rectangle rect, IntPtr window, Settings s)
    {
        var b = Base(_set.Address);
        State?.Invoke(ScreenCapture.Ready ? Lx.T("Preparing to send to the wall…") : Lx.T("Getting the screen sender ready before sending…"));
        ScreenCapture.Log($"Send {label} requested");
        if (await ScreenCapture.EnsureFfmpeg(b, m => State?.Invoke(m)) is string err) { State?.Invoke(err); ScreenCapture.Log(err); return; }
        State?.Invoke(Lx.T("Connected to {0} as {1}.", b, _set.User));
        lock (_sending)
        {
            if (_sending.Remove(key, out var old)) old.Dispose();
            _sending[key] = new Sending { Key = key, Label = label, Rect = rect, Window = window, Host = new Uri(b).Host, Fps = s.SendFps };
        }
        Post(new { t = "send", key, label, w = rect.Width & ~1, h = rect.Height & ~1 });
        SendsChanged?.Invoke();
    }
    public void StopSend(string key)
    {
        lock (_sending) { if (_sending.Remove(key, out var x)) x.Dispose(); }
        Post(new { t = "sendstop", key }); SendsChanged?.Invoke();
    }
    public void StopAllSends() { foreach (var (k, _) in ActiveSends()) StopSend(k); }
    void OnSendGo(JsonNode m)
    {
        Sending? x; lock (_sending) _sending.TryGetValue((string?)m["key"] ?? "", out x);
        if (x == null) return;
        var restart = x.Port != 0;
        x.Port = (int?)m["port"] ?? 0; x.Pass = (string?)m["pass"] ?? ""; x.Latency = (int?)m["latency"] ?? 120;
        x.EngineOff = (bool?)m["engine"] == false; EngineOn = !x.EngineOff;
        ScreenCapture.Log($"Send {x.Label}: controller port UDP {x.Port}{(x.EngineOff ? ", wall engine NOT running" : "")}");
        if (restart) return;   // a reconnect to the controller: FFmpeg keeps sending to the same port
        x.Changed += () =>
        {
            SendsChanged?.Invoke();
            if (x.State == "Sending") Post(new { t = "sendinfo", key = x.Key, what = x.Label, w = x.Rect.Width & ~1, h = x.Rect.Height & ~1, encoder = x.Encoder });
        };
        _ui.BeginInvoke(x.Start);
    }

    void Hook()
    {
        if (_mouseHook != IntPtr.Zero) return;
        var mod = Native.GetModuleHandle(null);
        _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, mod, 0);
        _keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _keyProc, mod, 0);
    }

    static string Base(string a) { a = a.Trim().TrimEnd('/'); if (!a.Contains("://")) a = "http://" + a; var u = new Uri(a); return u.IsDefaultPort && u.Scheme == "http" ? $"http://{u.Host}:8080" : $"{u.Scheme}://{u.Host}:{u.Port}"; }

    async Task Run(CancellationToken ct)
    {
        var wait = 2;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var b = Base(_set.Address);
                State?.Invoke(Lx.T("Signing in to {0}…", b));
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                var r = await http.PostAsync(b + "/api/login", new StringContent(JsonSerializer.Serialize(new { username = _set.User, password = _set.Password }), Encoding.UTF8, "application/json"), ct);
                var j = JsonNode.Parse(await r.Content.ReadAsStringAsync(ct));
                if (!r.IsSuccessStatusCode) { State?.Invoke((string?)j?["error"] ?? $"Sign-in refused ({(int)r.StatusCode})."); return; }
                if ((string?)j?["ticket"] != null) { State?.Invoke("This account uses two-step sign-in, which the Operator app does not support yet. Use an account without it."); return; }
                var token = (string?)j?["token"] ?? throw new InvalidOperationException("No sign-in token.");
                var ws = new ClientWebSocket(); ws.Options.SetRequestHeader("Authorization", "Bearer " + token);
                await ws.ConnectAsync(new Uri(b.Replace("http://", "ws://").Replace("https://", "wss://") + "/ws/operator"), ct);
                _ws = ws; wait = 2;
                Hello();
                State?.Invoke(Lx.T("Connected to {0} as {1}. Push the mouse past the {2} edge to move onto the wall.", b, _set.User, Lx.T(_set.Edge)));
                var buf = new byte[64 * 1024];
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    using var ms = new MemoryStream(); WebSocketReceiveResult res;
                    do { res = await ws.ReceiveAsync(buf, ct); if (res.MessageType == WebSocketMessageType.Close) break; ms.Write(buf, 0, res.Count); } while (!res.EndOfMessage);
                    if (res.MessageType == WebSocketMessageType.Close) break;
                    OnServer(JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray())));
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { State?.Invoke(Lx.T("Cannot reach the controller ({0}). Trying again…", e.Message)); }
            _ws = null;
            if (_onWall) _ui.BeginInvoke(() => Back(0.5));
            try { await Task.Delay(TimeSpan.FromSeconds(wait), ct); } catch { return; }
            wait = Math.Min(30, wait * 2);
        }
    }

    void Hello()
    {
        var vs = SystemInformation.VirtualScreen;
        Post(new { t = "hello", machine = Environment.MachineName, version = Application.ProductVersion, edge = _set.Edge, wall = _set.Wall, screenW = vs.Width, screenH = vs.Height });
        Post(new { t = "control", on = _set.AllowControl });
        lock (_sending) foreach (var x in _sending.Values) Post(new { t = "send", key = x.Key, label = x.Label, w = x.Rect.Width & ~1, h = x.Rect.Height & ~1 });   // after a reconnect
    }

    void OnServer(JsonNode? m)
    {
        switch ((string?)m?["t"])
        {
            case "welcome":
                var list = (m!["walls"]?.AsArray() ?? new JsonArray()).Select(w => ((string?)w!["id"] ?? "main", (string?)w["name"] ?? Lx.T("Wall"))).ToList();
                Walls?.Invoke(list);
                ControllerVersion = (string?)m["version"] ?? ""; EngineOn = (bool?)m["engine"] ?? true;
                ScreenCapture.HasEcho = Version.TryParse(ControllerVersion, out var cv0) && cv0 >= new Version(0, 9, 145);
                ScreenCapture.Log($"Connected to {Base(_set.Address)}: Wall Pro {ControllerVersion}, wall engine {(EngineOn ? "running" : "not running")}");
                break;
            case "leave":
                var at = (double?)m!["at"] ?? 0.5; var why = (string?)m["why"];
                _ui.BeginInvoke(() => { Back(at); if (why != null) State?.Invoke(why); });
                break;
            case "denied":
                var txt = (string?)m!["text"] ?? "";
                _ui.BeginInvoke(() => { if (_overlay?.Visible == true) _overlay.Say(txt); else State?.Invoke(txt); });
                break;
            case "send":
                OnSendGo(m!); break;
            case "input":   // clicks and keys from the wall on what this PC sends (only if the operator allows it)
                if (!_set.AllowControl) break;
                Sending? sx; lock (_sending) _sending.TryGetValue((string?)m!["key"] ?? "", out sx);
                if (sx != null && m!["events"] is JsonArray evs) Inject.Apply(sx.Rect, evs);
                break;
        }
    }

    void Post(object o) { try { _out.TryAdd(JsonSerializer.Serialize(o)); } catch { } }
    async Task SendLoop()
    {
        foreach (var s in _out.GetConsumingEnumerable())
        {
            var ws = _ws; if (ws?.State != WebSocketState.Open) continue;
            try { await ws.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, CancellationToken.None); } catch { }
        }
    }

    // ---------- crossing onto the wall and back ----------
    void Enter(double at)
    {
        _onWall = true;
        var scr = Screen.PrimaryScreen!.Bounds;
        _center = new Point(scr.Left + scr.Width / 2, scr.Top + scr.Height / 2);
        _overlay ??= new Overlay();
        _overlay.ShowOver(SystemInformation.VirtualScreen, Lx.T("The mouse is on the wall ({0}). Move back over the {1} edge of the wall, or press Ctrl+Alt+Esc, to return.", WallName(), Lx.T(_set.Edge)));
        Native.SetCursorPos(_center.X, _center.Y);
        Post(new { t = "enter", at });
    }
    string WallName() => _set.Wall == "main" ? Lx.T("main wall") : _set.Wall;

    /// <summary>Back on this PC, at the matching place on the edge.</summary>
    void Back(double at)
    {
        if (!_onWall) return;
        _onWall = false; _edgeHits = 0;
        _overlay?.Hide();
        var vs = SystemInformation.VirtualScreen; const int inset = 30;
        var p = _set.Edge switch
        {
            "top" => new Point(vs.Left + (int)(at * vs.Width), vs.Top + inset),
            "bottom" => new Point(vs.Left + (int)(at * vs.Width), vs.Bottom - inset),
            "left" => new Point(vs.Left + inset, vs.Top + (int)(at * vs.Height)),
            _ => new Point(vs.Right - inset, vs.Top + (int)(at * vs.Height)),
        };
        Native.SetCursorPos(p.X, p.Y);
    }
    public void Leave() { if (_onWall) { Post(new { t = "leave" }); _ui.BeginInvoke(() => Back(0.5)); } }

    IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && _ws?.State == WebSocketState.Open)
        {
            var h = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
            if ((h.flags & Native.LLMHF_INJECTED) != 0 && _onWall) return (IntPtr)1;   // our own SetCursorPos and the like
            var msg = (int)wParam;
            if (!_onWall)
            {
                if (msg == Native.WM_MOUSEMOVE && (h.flags & Native.LLMHF_INJECTED) == 0)
                {
                    var vs = SystemInformation.VirtualScreen;
                    var atEdge = _set.Edge switch { "top" => h.pt.y <= vs.Top, "bottom" => h.pt.y >= vs.Bottom - 1, "left" => h.pt.x <= vs.Left, _ => h.pt.x >= vs.Right - 1 };
                    // Pushing against the edge (a few moves there) crosses over; just touching it does not.
                    _edgeHits = atEdge ? _edgeHits + 1 : 0;
                    if (_edgeHits >= 4)
                    {
                        var at = _set.Edge is "top" or "bottom" ? (h.pt.x - vs.Left) / (double)vs.Width : (h.pt.y - vs.Top) / (double)vs.Height;
                        _edgeHits = 0;
                        _ui.BeginInvoke(() => Enter(Math.Clamp(at, 0, 1)));
                    }
                }
            }
            else
            {
                switch (msg)
                {
                    case Native.WM_MOUSEMOVE:
                        int dx = h.pt.x - _center.X, dy = h.pt.y - _center.Y;
                        if (dx != 0 || dy != 0) Post(new { t = "move", dx, dy });
                        return (IntPtr)1;   // the cursor stays put (hidden) on this PC
                    case Native.WM_LBUTTONDOWN: Post(new { t = "btn", b = 0, down = true }); return (IntPtr)1;
                    case Native.WM_LBUTTONUP: Post(new { t = "btn", b = 0, down = false }); return (IntPtr)1;
                    case Native.WM_MBUTTONDOWN: Post(new { t = "btn", b = 1, down = true }); return (IntPtr)1;
                    case Native.WM_MBUTTONUP: Post(new { t = "btn", b = 1, down = false }); return (IntPtr)1;
                    case Native.WM_RBUTTONDOWN: Post(new { t = "btn", b = 2, down = true }); return (IntPtr)1;
                    case Native.WM_RBUTTONUP: Post(new { t = "btn", b = 2, down = false }); return (IntPtr)1;
                    case Native.WM_MOUSEWHEEL: Post(new { t = "wheel", dy = -(short)((h.mouseData >> 16) & 0xffff) }); return (IntPtr)1;
                    default: return (IntPtr)1;
                }
            }
        }
        return Native.CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    IntPtr KeyProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && _onWall)
        {
            var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            var msg = (int)wParam; var down = msg is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
            bool ctrl = (Native.GetAsyncKeyState(0x11) & 0x8000) != 0, alt = (Native.GetAsyncKeyState(0x12) & 0x8000) != 0, shift = (Native.GetAsyncKeyState(0x10) & 0x8000) != 0;
            bool win = (Native.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x5C) & 0x8000) != 0;
            if (down && k.vkCode == 0x1B && ctrl && alt) { Leave(); return (IntPtr)1; }   // Ctrl+Alt+Esc: back to this PC
            var (c, key) = KeyMap.Map((int)k.vkCode, shift, (k.flags & 1) != 0);
            if (c != null) Post(new { t = "key", code = c, key, down, mods = (alt ? 1 : 0) | (ctrl ? 2 : 0) | (win ? 4 : 0) | (shift ? 8 : 0) });
            return (IntPtr)1;
        }
        return Native.CallNextHookEx(_keyHook, code, wParam, lParam);
    }

    public void Dispose()
    {
        lock (_sending) { foreach (var x in _sending.Values) x.Dispose(); _sending.Clear(); }
        _cts?.Cancel();
        if (_mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_mouseHook);
        if (_keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_keyHook);
        _out.CompleteAdding();
    }
}

/// <summary>Covers this PC's screens while the mouse is on the wall: hides the cursor and says how to come back.</summary>
public class Overlay : Form
{
    readonly Label _l = new() { AutoSize = false, Dock = DockStyle.Bottom, Height = 60, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Color.FromArgb(20, 30, 60), Font = new Font("Segoe UI", 12f) };
    readonly System.Windows.Forms.Timer _t = new() { Interval = 4000 };
    string _normal = "";
    static readonly Cursor Blank = MakeBlank();
    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black; Opacity = 0.18; Cursor = Blank;
        Controls.Add(_l); _l.Cursor = Blank;
        _t.Tick += (_, _) => { _t.Stop(); _l.Text = _normal; _l.BackColor = Color.FromArgb(20, 30, 60); };
    }
    protected override bool ShowWithoutActivation => true;
    public void ShowOver(Rectangle r, string text) { Bounds = r; _normal = text; _l.Text = text; Show(); }
    public void Say(string text) { _l.Text = text; _l.BackColor = Color.FromArgb(160, 30, 35); _t.Stop(); _t.Start(); }
    static Cursor MakeBlank()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.Transparent);
        return new Cursor(bmp.GetHicon());
    }
}

/// <summary>Windows virtual-key codes to the browser's KeyboardEvent.code and .key, as the wall's computer windows expect.</summary>
static class KeyMap
{
    public static (string? code, string key) Map(int vk, bool shift, bool extended)
    {
        if (vk >= 0x41 && vk <= 0x5A) { var ch = (char)vk; return ("Key" + ch, shift ? ch.ToString() : char.ToLowerInvariant(ch).ToString()); }
        if (vk >= 0x30 && vk <= 0x39) { const string sh = ")!@#$%^&*("; var d = vk - 0x30; return ("Digit" + d, shift ? sh[d].ToString() : d.ToString()); }
        if (vk >= 0x60 && vk <= 0x69) return ("Numpad" + (vk - 0x60), (vk - 0x60).ToString());
        if (vk >= 0x70 && vk <= 0x7B) return ("F" + (vk - 0x6F), "F" + (vk - 0x6F));
        return vk switch
        {
            0x08 => ("Backspace", "Backspace"), 0x09 => ("Tab", "Tab"), 0x0D => (extended ? "NumpadEnter" : "Enter", "Enter"), 0x1B => ("Escape", "Escape"),
            0x20 => ("Space", " "), 0x21 => ("PageUp", "PageUp"), 0x22 => ("PageDown", "PageDown"), 0x23 => ("End", "End"), 0x24 => ("Home", "Home"),
            0x25 => ("ArrowLeft", "ArrowLeft"), 0x26 => ("ArrowUp", "ArrowUp"), 0x27 => ("ArrowRight", "ArrowRight"), 0x28 => ("ArrowDown", "ArrowDown"),
            0x2D => ("Insert", "Insert"), 0x2E => ("Delete", "Delete"), 0x14 => ("CapsLock", "CapsLock"), 0x2C => ("PrintScreen", "PrintScreen"),
            0xA0 => ("ShiftLeft", "Shift"), 0xA1 => ("ShiftRight", "Shift"), 0x10 => ("ShiftLeft", "Shift"),
            0xA2 => ("ControlLeft", "Control"), 0xA3 => ("ControlRight", "Control"), 0x11 => ("ControlLeft", "Control"),
            0xA4 => ("AltLeft", "Alt"), 0xA5 => ("AltRight", "Alt"), 0x12 => ("AltLeft", "Alt"),
            0x5B => ("MetaLeft", "Meta"), 0x5C => ("MetaRight", "Meta"), 0x5D => ("ContextMenu", "ContextMenu"),
            0x6A => ("NumpadMultiply", "*"), 0x6B => ("NumpadAdd", "+"), 0x6D => ("NumpadSubtract", "-"), 0x6E => ("NumpadDecimal", "."), 0x6F => ("NumpadDivide", "/"),
            0xBA => ("Semicolon", shift ? ":" : ";"), 0xBB => ("Equal", shift ? "+" : "="), 0xBC => ("Comma", shift ? "<" : ","), 0xBD => ("Minus", shift ? "_" : "-"),
            0xBE => ("Period", shift ? ">" : "."), 0xBF => ("Slash", shift ? "?" : "/"), 0xC0 => ("Backquote", shift ? "~" : "`"),
            0xDB => ("BracketLeft", shift ? "{" : "["), 0xDC => ("Backslash", shift ? "|" : "\\"), 0xDD => ("BracketRight", shift ? "}" : "]"), 0xDE => ("Quote", shift ? "\"" : "'"),
            _ => (null, ""),
        };
    }
}

static class Native
{
    public const int WH_MOUSE_LL = 14, WH_KEYBOARD_LL = 13;
    public const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205,
        WM_MBUTTONDOWN = 0x0207, WM_MBUTTONUP = 0x0208, WM_MOUSEWHEEL = 0x020A, WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
    public const uint LLMHF_INJECTED = 1;
    public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string? name);
}
