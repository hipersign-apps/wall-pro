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
    /// <summary>16 Dec 2026, one rule for every Hipersign app that takes a server address:
    /// a typed scheme or port is kept; an IP address, "localhost", "name.local" or a one-word PC name is a controller on
    /// the LAN (http, port 8080); a DNS name with a dot ("adipoly.signpro.hipersign.com", "signage.company.com") is
    /// Sign Pro Cloud or a company domain (https, port 443). "192.168.20.8:8080" → "http://192.168.20.8:8080".</summary>
    public static string? Normalise(string? s) => Candidates(s).FirstOrDefault();
    /// <summary>The address to try first, then the other scheme when nothing was typed (tried if the first does not answer).</summary>
    public static List<string> Candidates(string? s)
    {
        var list = new List<string>();
        s = (s ?? "").Trim().TrimEnd('/'); if (s.Length == 0) return list;
        var schemeTyped = s.Contains("://");
        var probe = schemeTyped ? s : "http://" + s;
        if (!Uri.TryCreate(probe, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || u.Host.Length == 0) return list;
        var auth = probe[(probe.IndexOf("://") + 3)..]; var slash = auth.IndexOf('/'); if (slash >= 0) auth = auth[..slash];
        var portTyped = auth.LastIndexOf(':') > auth.LastIndexOf(']');
        var host = u.Host;
        var lan = u.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 || host == "localhost" || host.EndsWith(".local") || !host.Contains('.');
        string H(string scheme, int port) => $"{scheme}://{(u.HostNameType == UriHostNameType.IPv6 ? "[" + host.Trim('[', ']') + "]" : host)}:{port}";
        if (schemeTyped) { list.Add(H(u.Scheme, portTyped ? u.Port : u.Scheme == "https" ? (lan ? 8446 : 443) : (lan ? 8080 : 80))); if (!portTyped && !lan && u.Scheme == "http") list.Add(H("http", 8080)); return list; }
        if (portTyped)
        {
            if (u.Port == 443) list.Add(H("https", 443));
            else { list.Add(H("http", u.Port)); list.Add(H("https", u.Port)); }
            return list;
        }
        if (lan) { list.Add(H("http", 8080)); list.Add(H("https", 8446)); }
        else { list.Add(H("https", 443)); list.Add(H("http", 8080)); }
        return list;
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
    Button _backBtn = null!;
    readonly Label _ver = new() { AutoSize = true, ForeColor = Color.FromArgb(120, 130, 150), Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 10, 0, 0) };

    public PlayerForm(string? server)
    {
        Text = "Hipersign Sign Pro Player";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; BackColor = Color.Black; KeyPreview = true; ShowInTaskbar = true;
        _base = Settings.Normalise(server) ?? Settings.Normalise(_set.Server) ?? Settings.Normalise(Settings.FromInstaller());
        BuildAsk();
        Controls.Add(_web); Controls.Add(_wait); Controls.Add(_ask);
        KeyDown += OnKey; _web.KeyDown += OnKey;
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
            Text = "Type the address of the Hipersign controller (it is shown in the console under Sign Pro → Screens → Add screen), for example 192.168.20.8:8080, or for Sign Pro Cloud yourname.signpro.hipersign.com." };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 16, 0, 6) };
        var start = new Button { Text = "Start", AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(61, 99, 241), ForeColor = Color.White, Padding = new Padding(14, 2, 14, 2), Margin = new Padding(10, 0, 0, 0) };
        start.FlatAppearance.BorderSize = 0;
        start.Click += (_, _) => UseTyped();
        _addr.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseTyped(); } };
        // 16 Dec 2026: the same choices as the Android player's settings page, for a mouse or a touch screen.
        Button Btn(string t, Action a) { var x = new Button { Text = t, AutoSize = true, Font = new Font("Segoe UI", 12f), FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(40, 48, 66), Padding = new Padding(10, 2, 10, 2), Margin = new Padding(0, 0, 10, 0) }; x.FlatAppearance.BorderColor = Color.FromArgb(90, 100, 120); x.Click += (_, _) => a(); return x; }
        var more = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 14, 0, 0) };
        _backBtn = Btn("◀ Back to the player", () => { if (_base != null) { _ask.Visible = false; Go(); } });
        more.Controls.AddRange(new Control[] { _backBtn, Btn("🩺 Diagnose file", () => { _ = Diagnose(); }), Btn("Close the player", () => OnKey(this, new KeyEventArgs(Keys.Control | Keys.Shift | Keys.Q))) });
        _ver.Text = $"Player {(Application.ProductVersion ?? "").Split('+')[0]} · {Environment.MachineName}";
        row.Controls.AddRange(new Control[] { _addr, start });
        var keys = new Label { AutoSize = true, ForeColor = Color.FromArgb(140, 150, 170), Font = new Font("Segoe UI", 10f), Margin = new Padding(0, 18, 0, 0),
            Text = "While playing: five quick right-clicks (or five taps in the top-left corner) or Ctrl+Shift+S open this page, Ctrl+Shift+D saves a diagnose file on the Desktop, Ctrl+Shift+Q closes the player." };
        box.Controls.AddRange(new Control[] { title, help, row, _askMsg, more, keys, _ver });
        _ask.Controls.Add(box);
        _ask.Resize += (_, _) => box.Location = new Point(Math.Max(20, (_ask.Width - box.Width) / 2), Math.Max(20, (_ask.Height - box.Height) / 2 - 40));
    }

    async void UseTyped()
    {
        var list = Settings.Candidates(_addr.Text);
        if (list.Count == 0) { _askMsg.Text = "That is not an address. Examples: 192.168.20.8:8080, or yourname.signpro.hipersign.com"; return; }
        // 16 Dec 2026: try the likely address, then the other scheme; say which one answered (or which were tried).
        string? found = null;
        foreach (var c in list)
        {
            _askMsg.Text = "Checking " + c + " …"; Application.DoEvents();
            if (await Answers(c)) { found = c; break; }
        }
        if (found == null) { _askMsg.Text = "Cannot reach " + string.Join(" or ", list) + ". Check the address and the network, then try again."; return; }
        _base = found; _set.Server = found; _set.Save(); _ask.Visible = false; Go();
    }

    /// <summary>16 Dec 2026: an update link must come from this player's own server ("https://x" and "https://x:443"
    /// are the same server) and from its /app/ folder.</summary>
    bool SameServer(string url) =>
        _base != null && Uri.TryCreate(url, UriKind.Absolute, out var a) && Uri.TryCreate(_base, UriKind.Absolute, out var b)
        && a.Scheme == b.Scheme && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port && a.AbsolutePath.StartsWith("/app/", StringComparison.OrdinalIgnoreCase);

    /// <summary>16 Dec 2026: a real picture of what the screen shows, for the console (as the Android app does), about
    /// 960 px wide JPEG, sent back to the page.</summary>
    async Task Shot()
    {
        try
        {
            var cw = _web.CoreWebView2; if (cw == null) return;
            using var ms = new MemoryStream();
            await cw.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
            ms.Position = 0;
            using var full = new Bitmap(ms);
            var w = Math.Min(960, full.Width); var h = Math.Max(1, full.Height * w / Math.Max(1, full.Width));
            using var small = new Bitmap(w, h);
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, w, h); }
            using var outMs = new MemoryStream();
            var enc = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
            using var ep = new System.Drawing.Imaging.EncoderParameters(1); ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 70L);
            small.Save(outMs, enc, ep);
            cw.PostWebMessageAsJson(JsonSerializer.Serialize(new { shot = "data:image/jpeg;base64," + Convert.ToBase64String(outMs.ToArray()) }));
        }
        catch { }
    }

    static async Task<bool> Answers(string b)
    {
        try
        {
            using var h = new System.Net.Http.HttpClientHandler();
            if (b.EndsWith(":8446")) h.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;   // a controller's own certificate on the LAN
            using var http = new System.Net.Http.HttpClient(h) { Timeout = TimeSpan.FromSeconds(6) };
            using var r = await http.GetAsync(b + "/signage");
            return (int)r.StatusCode < 500;
        }
        catch { return false; }
    }

    void Ask(string? msg = null)
    {
        _retry.Stop(); _addr.Text = _base == null ? "" : _base.EndsWith(":443") ? _base.Replace("https://", "").Replace(":443", "") : _base.Replace("http://", ""); _askMsg.Text = msg ?? "";
        _backBtn.Visible = _base != null; _ask.Visible = true; _ask.BringToFront(); ShowMouse(); _addr.Focus(); _addr.SelectAll();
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
                var cmd = doc.RootElement.TryGetProperty("cmd", out var cc) ? cc.GetString() : null;
                // 16 Dec 2026: the keyboard is inside the browser while the signage plays, so the page passes the
                // shortcuts (Ctrl+Shift+S/Q/D) and the five right-clicks / corner taps on to the player.
                if (cmd == "settings") { BeginInvoke(new Action(() => Ask())); return; }
                if (cmd == "shot") { BeginInvoke(new Action(async () => await Shot())); return; }
                if (cmd == "diagnose") { BeginInvoke(new Action(() => { _ = Diagnose(); })); return; }
                if (cmd == "quit") { BeginInvoke(new Action(() => OnKey(this, new KeyEventArgs(Keys.Control | Keys.Shift | Keys.Q)))); return; }
                if (doc.RootElement.TryGetProperty("cmd", out var c) && c.GetString() == "update" && doc.RootElement.TryGetProperty("url", out var u)
                    && _base != null && SameServer(u.GetString() ?? ""))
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
