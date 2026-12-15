// Hipersign Sign Pro player for Windows (14 Dec 2026).
// A full-screen window showing this controller's player page (/signage) in WebView2, the Windows twin of the Android
// player app. It keeps the PC and the screen awake, hides the mouse pointer, lets the page use a USB camera for the
// audience counter (only for the controller's own address) and tries again by itself when the controller cannot be
// reached. Starting with Windows is the installer's job (a shortcut in the Startup folder), not this program's.
// Keys: Ctrl+Shift+S change the controller address, Ctrl+Shift+D diagnose file on the Desktop, Ctrl+Shift+Q quit.
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace Hipersign.SignPlayer;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var one = new Mutex(true, "Hipersign.SignPlayer.One", out var first);
        // One player per PC. "--restart" (after the browser part stopped) waits for the old copy to close.
        if (!first)
        {
            var got = false;
            if (args.Contains("--restart")) { try { got = one.WaitOne(15000); } catch (AbandonedMutexException) { got = true; } }
            if (!got) return;
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string? server = null;
        for (var i = 0; i < args.Length - 1; i++) if (args[i] is "--server" or "/server") server = args[i + 1];
        Application.Run(new PlayerForm(server));
    }
}

sealed class Settings
{
    public string Server { get; set; } = "";
    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hipersign", "SignPlayer");
    static string File => Path.Combine(Dir, "settings.json");
    public static string DataDir => Dir;
    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File)) ?? new(); } catch { return new(); }
    }
    public void Save() { try { Directory.CreateDirectory(Dir); System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this)); } catch { } }
    /// <summary>The address the installer was given (from the setup file's name, or typed on its page).</summary>
    public static string? FromInstaller()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Hipersign\SignPlayer"); return k?.GetValue("Server") as string; } catch { return null; }
    }
    /// <summary>"192.168.20.8:8080", "http://192.168.20.8:8080/signage", "player.local" → "http://host:port";
    /// "customer.signpro.hipersign.cloud:443" or "https://…" → "https://host:443".</summary>
    public static string? Normalise(string? s)
    {
        s = (s ?? "").Trim(); if (s.Length == 0) return null;
        // 15 Dec 2026: "name:443" without a scheme is Sign Pro Cloud (or any https server on the standard port).
        if (!s.Contains("://")) s = (System.Text.RegularExpressions.Regex.IsMatch(s, @":443(/|$)") ? "https://" : "http://") + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || u.Host.Length == 0) return null;
        // No port typed: the controller's own (8080, or 8446 for https).
        var auth = s[(s.IndexOf("://") + 3)..]; var slash = auth.IndexOf('/'); if (slash >= 0) auth = auth[..slash];
        var typed = auth.LastIndexOf(':') > auth.LastIndexOf(']');
        // https with a DNS name and no port is Sign Pro Cloud (443); an IP address is a controller (8446).
        var port = typed ? u.Port : u.Scheme == "https" ? (u.HostNameType == UriHostNameType.Dns && u.Host.Contains('.') && !u.Host.EndsWith(".local") ? 443 : 8446) : 8080;
        return $"{u.Scheme}://{u.Host}:{port}";
    }
}

sealed class PlayerForm : Form
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

    readonly Settings _set = Settings.Load();
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
    readonly Panel _ask = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 20, 32), Visible = false };
    readonly TextBox _addr = new() { Width = 360, Font = new Font("Segoe UI", 16f) };
    readonly Label _askMsg = new() { AutoSize = true, ForeColor = Color.FromArgb(255, 180, 120), Font = new Font("Segoe UI", 11f) };
    readonly Label _wait = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(200, 208, 222), BackColor = Color.Black, Font = new Font("Segoe UI", 18f), Visible = false };
    readonly System.Windows.Forms.Timer _retry = new() { Interval = 10000 }, _mouse = new() { Interval = 1000 };
    Point _lastMouse; DateTime _moved = DateTime.UtcNow; bool _hidden, _ready;
    string? _base;

    public PlayerForm(string? server)
    {
        Text = "Hipersign Sign Pro Player";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; BackColor = Color.Black; KeyPreview = true; ShowInTaskbar = true;
        _base = Settings.Normalise(server) ?? Settings.Normalise(_set.Server) ?? Settings.Normalise(Settings.FromInstaller());
        BuildAsk();
        Controls.Add(_web); Controls.Add(_wait); Controls.Add(_ask);
        KeyDown += OnKey;
        _retry.Tick += (_, _) => { _retry.Stop(); Go(); };
        _mouse.Tick += (_, _) => MouseTick();
        Load += async (_, _) => await Init();
        // The screen and the PC stay awake while the player runs (no change to Windows' power settings).
        SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);
        FormClosed += (_, _) => { SetThreadExecutionState(ES_CONTINUOUS); if (_hidden) Cursor.Show(); };
    }

    void BuildAsk()
    {
        var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
        var title = new Label { Text = "Hipersign Sign Pro player", AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 26f) };
        var help = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = Color.FromArgb(200, 208, 222), Font = new Font("Segoe UI", 12f),
            Text = "Type the address of the Hipersign controller (it is shown in the console under Sign Pro → Screens → Add screen), for example 192.168.20.8:8080." };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 16, 0, 6) };
        var start = new Button { Text = "Start", AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(61, 99, 241), ForeColor = Color.White, Padding = new Padding(14, 2, 14, 2), Margin = new Padding(10, 0, 0, 0) };
        start.FlatAppearance.BorderSize = 0;
        start.Click += (_, _) => UseTyped();
        _addr.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseTyped(); } };
        row.Controls.AddRange(new Control[] { _addr, start });
        var keys = new Label { AutoSize = true, ForeColor = Color.FromArgb(140, 150, 170), Font = new Font("Segoe UI", 10f), Margin = new Padding(0, 18, 0, 0),
            Text = "While playing: Ctrl+Shift+S changes this address, Ctrl+Shift+D saves a diagnose file on the Desktop, Ctrl+Shift+Q closes the player." };
        box.Controls.AddRange(new Control[] { title, help, row, _askMsg, keys });
        _ask.Controls.Add(box);
        _ask.Resize += (_, _) => box.Location = new Point(Math.Max(20, (_ask.Width - box.Width) / 2), Math.Max(20, (_ask.Height - box.Height) / 2 - 40));
    }

    void UseTyped()
    {
        var b = Settings.Normalise(_addr.Text);
        if (b == null) { _askMsg.Text = "That is not an address. Example: 192.168.20.8:8080"; return; }
        _base = b; _set.Server = b; _set.Save(); _ask.Visible = false; Go();
    }

    void Ask(string? msg = null)
    {
        _retry.Stop(); _addr.Text = _base?.Replace("http://", "") ?? ""; _askMsg.Text = msg ?? "";
        _ask.Visible = true; _ask.BringToFront(); ShowMouse(); _addr.Focus(); _addr.SelectAll();
    }

    async Task Init()
    {
        try
        {
            var opts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.DataDir, "WebView2"), opts);
            await _web.EnsureCoreWebView2Async(env);
        }
        catch (Exception e)
        {
            MessageBox.Show(this, "The Microsoft WebView2 Runtime is needed (it comes with Windows 11 and Microsoft Edge). Install it from Microsoft, then start the player again.\n\n" + e.Message,
                "Hipersign Sign Pro Player", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close(); return;
        }
        var cw = _web.CoreWebView2;
        cw.Settings.AreDevToolsEnabled = false; cw.Settings.AreDefaultContextMenusEnabled = false; cw.Settings.IsStatusBarEnabled = false;
        cw.Settings.IsZoomControlEnabled = false; cw.Settings.AreBrowserAcceleratorKeysEnabled = false; cw.Settings.IsPasswordAutosaveEnabled = false; cw.Settings.IsGeneralAutofillEnabled = false;
        // The audience counter may use a USB camera, for the controller's own page only.
        cw.PermissionRequested += (_, e) =>
        {
            var mine = _base != null && Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && string.Equals(u.Host, new Uri(_base).Host, StringComparison.OrdinalIgnoreCase);
            if (mine && e.PermissionKind is CoreWebView2PermissionKind.Camera or CoreWebView2PermissionKind.Microphone)
                e.State = CoreWebView2PermissionState.Allow;
            else if (!mine) e.State = CoreWebView2PermissionState.Deny;
        };
        // 15 Dec 2026: "update" from the console (sent by the page): download the new setup from the controller, install it
        // silently (per user, no administrator rights) and start again. Only from the controller's own address.
        cw.WebMessageReceived += (_, e) =>
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(e.WebMessageAsJson);
                if (doc.RootElement.TryGetProperty("cmd", out var c) && c.GetString() == "update" && doc.RootElement.TryGetProperty("url", out var u)
                    && _base != null && (u.GetString() ?? "").StartsWith(_base + "/app/", StringComparison.OrdinalIgnoreCase))
                    _ = SelfUpdate(u.GetString()!);
            }
            catch { }
        };
        // Links to other sites never open new windows on the screen.
        cw.NewWindowRequested += (_, e) => e.Handled = true;
        cw.NavigationCompleted += (_, e) =>
        {
            if (e.IsSuccess) { _ready = true; _wait.Visible = false; return; }
            Waiting($"Cannot reach the Hipersign controller at {_base?.Replace("http://", "")}.\nTrying again in a few seconds…\n\nCtrl+Shift+S to change the address");
        };
        cw.ProcessFailed += (_, e) =>
        {
            _ready = false;
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                // The browser part itself stopped: start the player again as a new copy.
                try { System.Diagnostics.Process.Start(Application.ExecutablePath, "--restart"); } catch { }
                Close(); return;
            }
            Waiting("The player page stopped. Starting it again…");
        };
        _mouse.Start();
        if (_base == null) Ask(); else Go();
    }

    bool _updating;
    async Task SelfUpdate(string url)
    {
        if (_updating) return; _updating = true;
        try
        {
            var file = Path.Combine(Path.GetTempPath(), "HipersignSignPlayer-Setup-update.exe");
            using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            using (var resp = await http.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using var fs = File.Create(file); await resp.Content.CopyToAsync(fs);
            }
            await Log("App update: installing the new player…");
            var exe = Application.ExecutablePath;
            // Setup closes this player, installs over it, then the player starts again (also if setup fails).
            var cmd = $"/c \"\"{file}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS & start \"\" \"{exe}\"\"";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden });
            await Task.Delay(500); Close();
        }
        catch (Exception ex) { _updating = false; await Log("App update failed: " + ex.Message); }
    }
    async Task Log(string text)
    {
        try { if (_web.CoreWebView2 != null) await _web.CoreWebView2.ExecuteScriptAsync("window.plog && plog(" + System.Text.Json.JsonSerializer.Serialize(text) + ")"); } catch { }
    }

    void Waiting(string text) { _wait.Text = text; _wait.Visible = true; _wait.BringToFront(); _retry.Stop(); _retry.Start(); }

    void Go()
    {
        if (_base == null || _web.CoreWebView2 == null) { Ask(); return; }
        // 15 Dec 2026: the version goes with the page address, so the console can show it and offer updates.
        var ver = (Application.ProductVersion ?? "").Split('+')[0];
        try { _web.CoreWebView2.Navigate(_base + "/signage?platform=Windows-PC&app=win&ver=" + Uri.EscapeDataString(ver)); } catch { Waiting("Starting…"); }
    }

    void OnKey(object? s, KeyEventArgs e)
    {
        if (!(e.Control && e.Shift)) { if (e.KeyCode == Keys.Escape && _ask.Visible && _base != null) { _ask.Visible = false; Go(); } return; }
        if (e.KeyCode == Keys.S) { e.Handled = true; Ask(); }
        else if (e.KeyCode == Keys.Q) { e.Handled = true; ShowMouse(); if (MessageBox.Show(this, "Close the Sign Pro player? The screen stops playing until it starts again.", "Hipersign Sign Pro Player", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Close(); }
        else if (e.KeyCode == Keys.D) { e.Handled = true; _ = Diagnose(); }
    }

    async Task Diagnose()
    {
        string page = "";
        try { if (_web.CoreWebView2 != null) page = await _web.CoreWebView2.ExecuteScriptAsync("JSON.stringify({url: location.href, title: document.title, online: navigator.onLine, w: innerWidth, h: innerHeight})"); } catch (Exception ex) { page = ex.Message; }
        var lines = new[]
        {
            "Hipersign Sign Pro Player for Windows: diagnose", "Made " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
            "Player version: " + Application.ProductVersion, "Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64-bit" : ""),
            "PC name: " + Environment.MachineName, "Controller address: " + (_base ?? "(not set)"), "Page loaded: " + _ready,
            "WebView2 runtime: " + (TryVer() ?? "not found"), "Screens: " + string.Join("; ", Screen.AllScreens.Select(x => $"{x.DeviceName} {x.Bounds.Width}x{x.Bounds.Height}{(x.Primary ? " primary" : "")}")),
            "Page: " + page,
        };
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"Hipersign-SignPlayer-diagnose-{DateTime.Now:yyyyMMdd-HHmm}.txt");
        try { File.WriteAllLines(file, lines); ShowMouse(); MessageBox.Show(this, "Saved on the Desktop:\n" + file + "\n\nSend it to Hipersign support with the console's diagnose file.", "Hipersign Sign Pro Player"); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Hipersign Sign Pro Player"); }
        static string? TryVer() { try { return CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { return null; } }
    }

    // The mouse pointer hides after 3 seconds without moving (and comes back when it moves).
    void MouseTick()
    {
        var p = Cursor.Position;
        if (p != _lastMouse) { _lastMouse = p; _moved = DateTime.UtcNow; ShowMouse(); return; }
        if (!_hidden && !_ask.Visible && DateTime.UtcNow - _moved > TimeSpan.FromSeconds(3) && ContainsFocus) { Cursor.Hide(); _hidden = true; }
    }
    void ShowMouse() { if (_hidden) { Cursor.Show(); _hidden = false; } }
}
