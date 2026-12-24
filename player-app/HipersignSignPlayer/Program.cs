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
        // 18 Dec 2026: "--watchdog" is run every minute by a Windows scheduled task (made by the installer). If the player
        // is running it ends at once; if not, it starts the player, unless the console turned the watchdog off, the player
        // was closed by hand less than 10 minutes ago, or it was never set up.
        if (args.Contains("--watchdog"))
        {
            if (!first) return;
            var st = Settings.Load();
            // 18 Dec 2026 (cloud test): a player set up by the installer keeps its address in the registry, not in settings.json,
            // so the watchdog also looks there (it did not start the player after "End task").
            if (st.WatchSec <= 0 || (st.Server.Length == 0 && st.Mode != "usb" && string.IsNullOrEmpty(Settings.FromInstaller()))) return;
            if (st.ClosedAt is DateTime ca && DateTime.UtcNow - ca < TimeSpan.FromMinutes(10)) return;
            if (st.ClosedAt != null) { st.ClosedAt = null; st.Save(); }
            Life.Log("Watchdog " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ": the player was not running, started again");
        }
        // One player per PC. "--restart" (after the browser part stopped) waits for the old copy to close.
        if (!first)
        {
            var got = false;
            if (args.Contains("--restart")) { try { got = one.WaitOne(15000); } catch (AbandonedMutexException) { got = true; } }
            if (!got) return;
        }
        // 18 Dec 2026: crashes are written down for the screen's log.
        Application.ThreadException += (_, e) => Life.Log("Player error " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ": " + e.Exception.GetType().Name + ": " + e.Exception.Message);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Life.Log("Player crashed " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ": " + (e.ExceptionObject as Exception)?.GetType().Name + ": " + (e.ExceptionObject as Exception)?.Message);
        Life.Start();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string? server = null;
        for (var i = 0; i < args.Length - 1; i++) if (args[i] is "--server" or "/server") server = args[i + 1];
        Application.Run(new PlayerForm(server));
    }
}

/// <summary>18 Dec 2026 (Adipoly's notes of 17 Dec, priority): when and why the player stopped. A heartbeat every 30 s
/// and a "closed properly" mark; on start, a missing mark means it ended without closing (crash, killed, power cut),
/// and the PC's start time tells a power cut or restart from a crash. Lines wait in log.json until the player page
/// shows them in the screen's log.</summary>
static class Life
{
    static string Dir => Settings.DataDir;
    static string LogFile => Path.Combine(Dir, "log.json");
    static string BeatFile => Path.Combine(Dir, "beat.json");
    static readonly object L = new();
    public static void Log(string line)
    {
        lock (L) try { Directory.CreateDirectory(Dir); var a = File.Exists(LogFile) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(LogFile)) ?? new() : new List<string>(); a.Add(line); if (a.Count > 50) a.RemoveRange(0, a.Count - 50); File.WriteAllText(LogFile, JsonSerializer.Serialize(a)); } catch { }
    }
    public static List<string> Take() { lock (L) try { if (!File.Exists(LogFile)) return new(); var a = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(LogFile)) ?? new(); File.Delete(LogFile); return a; } catch { return new(); } }
    public static void Beat(bool clean) { try { Directory.CreateDirectory(Dir); File.WriteAllText(BeatFile, JsonSerializer.Serialize(new Dictionary<string, object> { ["at"] = DateTime.Now.ToString("o"), ["clean"] = clean })); } catch { } }
    public static void Start()
    {
        try
        {
            if (File.Exists(BeatFile))
            {
                using var j = JsonDocument.Parse(File.ReadAllText(BeatFile));
                var at = DateTime.Parse(j.RootElement.GetProperty("at").GetString()!, null, System.Globalization.DateTimeStyles.RoundtripKind);
                var clean = j.RootElement.GetProperty("clean").GetBoolean();
                var boot = DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64);
                var dark = (int)(DateTime.Now - at).TotalMinutes;
                var inst = Path.Combine(Dir, "installing.txt");
                if (File.Exists(inst)) { Log($"The player was closed by its installer at {File.ReadAllText(inst).Trim()} (update or new install), last seen playing {at:yyyy-MM-dd HH:mm:ss}"); File.Delete(inst); }
                else if (boot > at) Log($"The PC was off or restarting: last seen playing {at:yyyy-MM-dd HH:mm:ss}, PC started {boot:yyyy-MM-dd HH:mm:ss} (power cut, shut down or restart)");
                else if (!clean) Log($"Player stopped without closing (crash, ended from Task Manager, or Windows closed it): last seen playing {at:yyyy-MM-dd HH:mm:ss}, screen without the player about {dark} min");
                else if (dark >= 1) Log($"The player had been closed for about {dark} min");
            }
        }
        catch { }
        Beat(false);
    }
}

sealed class Settings
{
    public string Server { get; set; } = "";
    /// <summary>16 Dec 2026 (R1): "usb" while content from a USB stick plays; the controller's USB signing key; the stick's version.</summary>
    public string Mode { get; set; } = "";
    public string UsbKey { get; set; } = "";
    public string UsbV { get; set; } = "";
    /// <summary>18 Dec 2026: seconds the player may be closed before the watchdog starts it again (0 = off), from the
    /// console; when someone closed it by hand (the watchdog then waits 10 minutes).</summary>
    public int WatchSec { get; set; } = 60;
    public DateTime? ClosedAt { get; set; }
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
        var title = new Label { Text = Lx.T("Hipersign Sign Pro player"), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 26f) };
        var help = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = Color.FromArgb(200, 208, 222), Font = new Font("Segoe UI", 12f),
            Text = Lx.T("Type the address of the Hipersign controller (it is shown in the console under Sign Pro → Screens → Add screen), for example 192.168.20.8:8080, or for Sign Pro Cloud yourname.signpro.hipersign.com.") };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 16, 0, 6) };
        var start = new Button { Text = Lx.T("Start"), AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(61, 99, 241), ForeColor = Color.White, Padding = new Padding(14, 2, 14, 2), Margin = new Padding(10, 0, 0, 0) };
        start.FlatAppearance.BorderSize = 0;
        start.Click += (_, _) => UseTyped();
        _addr.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UseTyped(); } };
        // 16 Dec 2026: the same choices as the Android player's settings page, for a mouse or a touch screen.
        Button Btn(string t, Action a) { var x = new Button { Text = t, AutoSize = true, Font = new Font("Segoe UI", 12f), FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(40, 48, 66), Padding = new Padding(10, 2, 10, 2), Margin = new Padding(0, 0, 10, 0) }; x.FlatAppearance.BorderColor = Color.FromArgb(90, 100, 120); x.Click += (_, _) => a(); return x; }
        var more = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 14, 0, 0) };
        _backBtn = Btn(Lx.T("◀ Back to the player"), () => { if (_base != null) { _ask.Visible = false; Go(); } });
        more.Controls.AddRange(new Control[] { _backBtn, Btn(Lx.T("🩺 Diagnose file"), () => { _ = Diagnose(); }), Btn(Lx.T("Close the player"), () => OnKey(this, new KeyEventArgs(Keys.Control | Keys.Shift | Keys.Q))) });
        _ver.Text = Lx.T("Player {0} · {1}", (Application.ProductVersion ?? "").Split('+')[0], Environment.MachineName);
        row.Controls.AddRange(new Control[] { _addr, start });
        var keys = new Label { AutoSize = true, ForeColor = Color.FromArgb(140, 150, 170), Font = new Font("Segoe UI", 10f), Margin = new Padding(0, 18, 0, 0),
            Text = Lx.T("While playing: five quick right-clicks (or five taps in the top-left corner) or Ctrl+Shift+S open this page, Ctrl+Shift+D saves a diagnose file on the Desktop, Ctrl+Shift+Q closes the player.") };
        box.Controls.AddRange(new Control[] { title, help, row, _askMsg, more, keys, _ver });
        _ask.Controls.Add(box);
        _ask.Resize += (_, _) => box.Location = new Point(Math.Max(20, (_ask.Width - box.Width) / 2), Math.Max(20, (_ask.Height - box.Height) / 2 - 40));
    }

    async void UseTyped()
    {
        var list = Settings.Candidates(_addr.Text);
        if (list.Count == 0) { _askMsg.Text = Lx.T("That is not an address. Examples: 192.168.20.8:8080, or yourname.signpro.hipersign.com"); return; }
        // 16 Dec 2026: try the likely address, then the other scheme; say which one answered (or which were tried).
        string? found = null;
        foreach (var c in list)
        {
            _askMsg.Text = Lx.T("Checking {0} …", c); Application.DoEvents();
            if (await Answers(c)) { found = c; break; }
        }
        if (found == null) { _askMsg.Text = Lx.T("Cannot reach {0}. Check the address and the network, then try again.", string.Join(Lx.T(" or "), list)); return; }
        _base = found; _set.Server = found; _set.Mode = ""; _set.Save(); _ask.Visible = false; Go();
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
            MessageBox.Show(this, Lx.T("The Microsoft WebView2 Runtime is needed (it comes with Windows 11 and Microsoft Edge). Install it from Microsoft, then start the player again.") + "\n\n" + e.Message,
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
                if (cmd == "watchdog" && doc.RootElement.TryGetProperty("sec", out var ws) && ws.TryGetInt32(out var wsv)) { var v = Math.Clamp(wsv, 0, 3600); if (v != _set.WatchSec) BeginInvoke(new Action(() => { _set.WatchSec = v; _set.Save(); })); return; }
                if (cmd == "quit") { BeginInvoke(new Action(() => OnKey(this, new KeyEventArgs(Keys.Control | Keys.Shift | Keys.Q)))); return; }
                // 16 Dec 2026 (R1): the controller's USB signing key, from its own page (never from USB content).
                if (cmd == "usbkey" && _set.Mode != "usb" && _base != null && Uri.TryCreate(e.Source, UriKind.Absolute, out var src) && Uri.TryCreate(_base, UriKind.Absolute, out var bu)
                    && src.Scheme == bu.Scheme && string.Equals(src.Host, bu.Host, StringComparison.OrdinalIgnoreCase) && src.Port == bu.Port
                    && doc.RootElement.TryGetProperty("key", out var uk) && uk.GetString() is { Length: >= 60 and <= 400 } k && k != _set.UsbKey)
                { BeginInvoke(new Action(() => { _set.UsbKey = k; _set.Save(); })); return; }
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
            if (e.IsSuccess)
            {
                _ready = true; _wait.Visible = false;
                // 18 Dec 2026: the lines written while the page was not running go into the screen's log.
                var lines = Life.Take();
                if (lines.Count > 0) _ = _web.CoreWebView2.ExecuteScriptAsync("(function(a){var t=setInterval(function(){if(window.plog){clearInterval(t);a.forEach(function(l){plog(l)})}},500)})(" + JsonSerializer.Serialize(lines) + ")");
                return;
            }
            Waiting(Lx.T("Cannot reach the Hipersign controller at {0}.\nTrying again in a few seconds…\n\nCtrl+Shift+S to change the address", _base?.Replace("http://", "")));
        };
        cw.ProcessFailed += (_, e) =>
        {
            _ready = false;
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                // The browser part itself stopped: start the player again as a new copy.
                Life.Log("Page engine (WebView2) stopped " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ": the player was started again");
                try { System.Diagnostics.Process.Start(Application.ExecutablePath, "--restart"); } catch { }
                Close(); return;
            }
            Waiting(Lx.T("The player page stopped. Starting it again…"));
        };
        _mouse.Start();
        // 18 Dec 2026: the heartbeat (how long the screen was without the player, after a crash or power cut).
        _beat.Tick += (_, _) => Life.Beat(false); _beat.Start();
        // 16 Dec 2026 (R1): content from a USB stick (sites without a network), as on the Android boxes.
        try { Directory.CreateDirectory(UsbDir); cw.SetVirtualHostNameToFolderMapping(UsbHost, UsbDir, CoreWebView2HostResourceAccessKind.Allow); } catch { }
        _usb.Tick += (_, _) => _ = ScanUsb(); _usb.Start(); _ = ScanUsb();
        if (_set.Mode == "usb" && File.Exists(Path.Combine(UsbDir, "bundle.json"))) PlayUsb();
        else if (_base == null) Ask(); else Go();
    }

    bool _updating;
    async Task SelfUpdate(string url)
    {
        if (_updating) return; _updating = true;
        try
        {
            await Log("App update: downloading the new player…");   // 18 Dec 2026: a slow download showed nothing for 12 minutes
            var file = Path.Combine(Path.GetTempPath(), "HipersignSignPlayer-Setup-update.exe");
            using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            using (var resp = await http.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                // 18 Dec 2026: the console shows how far the download is ("downloading 40 %").
                var total = resp.Content.Headers.ContentLength ?? 0; long got = 0; int shown = -1;
                await using var fs = File.Create(file); await using var rs = await resp.Content.ReadAsStreamAsync();
                var buf = new byte[81920]; int n;
                while ((n = await rs.ReadAsync(buf)) > 0)
                {
                    await fs.WriteAsync(buf.AsMemory(0, n)); got += n;
                    var pct = total > 0 ? (int)(got * 100 / total) : -1;
                    if (pct >= 0 && pct / 5 != shown / 5) { shown = pct; try { _web.CoreWebView2?.PostWebMessageAsJson("{\"updp\":" + pct + "}"); } catch { } }
                }
            }
            try { _web.CoreWebView2?.PostWebMessageAsJson("{\"updp\":100}"); } catch { }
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
        if (_set.Mode == "usb" && _web.CoreWebView2 != null && File.Exists(Path.Combine(UsbDir, "bundle.json"))) { PlayUsb(); return; }
        if (_base == null || _web.CoreWebView2 == null) { Ask(); return; }
        // 15 Dec 2026: the version goes with the page address, so the console can show it and offer updates.
        var ver = (Application.ProductVersion ?? "").Split('+')[0];
        try { _web.CoreWebView2.Navigate(_base + "/signage?platform=Windows-PC&app=win&ver=" + Uri.EscapeDataString(ver)); } catch { Waiting(Lx.T("Starting…")); }
    }

    readonly System.Windows.Forms.Timer _beat = new() { Interval = 30000 };
    protected override void OnFormClosed(FormClosedEventArgs e) { Life.Beat(true); base.OnFormClosed(e); }

    // ---------- 16 Dec 2026 (R1): USB sticks ----------
    // The console makes a folder hipersign-signage (player page, bundle.json, media) signed by the controller. A stick
    // with a newer one is copied to the PC, checked (signed by this player's controller, every file as made) and played;
    // the stick can then go. Typing a controller address (Ctrl+Shift+S) goes back to the controller.
    const string UsbHost = "usb.hipersign.local";
    static string UsbDir => Path.Combine(Settings.DataDir, "usb", "hipersign-signage");
    readonly System.Windows.Forms.Timer _usb = new() { Interval = 15000 };
    bool _scanning;
    async Task ScanUsb()
    {
        if (_scanning) return; _scanning = true;
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Removable))
            {
                if (!d.IsReady) continue;
                var dir = Path.Combine(d.RootDirectory.FullName, "hipersign-signage"); var b = Path.Combine(dir, "bundle.json");
                if (!File.Exists(b)) continue;
                string v; try { using var j = JsonDocument.Parse(await File.ReadAllTextAsync(b)); v = j.RootElement.TryGetProperty("v", out var vv) ? vv.GetString() ?? "" : ""; } catch { continue; }
                if (v.Length == 0 || (v == _set.UsbV && _set.Mode == "usb")) return;
                await Log(Lx.T("USB stick found: copying its content…"));
                var tmp = Path.Combine(Settings.DataDir, "usb", "incoming");
                var why = await Task.Run(() =>
                {
                    try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Copy(dir, tmp); return UsbCheck(tmp, _set.UsbKey); }
                    catch (Exception ex) { return Lx.T("The USB stick could not be read: {0}", ex.Message); }
                });
                if (why != null) { try { Directory.Delete(tmp, true); } catch { } await Log(why); Waiting(why + "\n\n" + Lx.T("The screen keeps its last content.")); return; }
                var key = ManifestKey(tmp);
                if (Directory.Exists(UsbDir)) Directory.Delete(UsbDir, true);
                Directory.Move(tmp, UsbDir);
                _set.Mode = "usb"; _set.UsbV = v; if (_set.UsbKey.Length == 0 && key != null) _set.UsbKey = key; _set.Save();
                PlayUsb(); return;
            }
        }
        catch { }
        finally { _scanning = false; }
        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.EnumerateFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.EnumerateDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }
    }
    static string? ManifestKey(string dir) { try { using var j = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "manifest.json"))); return j.RootElement.GetProperty("key").GetString(); } catch { return null; } }
    /// <summary>Signed by the controller this player knows (any signer when it knows none yet), every file as made,
    /// nothing added. Unsigned folders (older consoles) only while the player knows no key. Null when good.</summary>
    static string? UsbCheck(string dir, string pinned)
    {
        var mp = Path.Combine(dir, "manifest.json"); var sp = Path.Combine(dir, "manifest.sig");
        if (!File.Exists(mp) || !File.Exists(sp)) return pinned.Length == 0 ? null : Lx.T("This USB stick is not signed by your Sign Pro: not played. Make a new stick from your console.");
        var m = File.ReadAllBytes(mp);
        using var doc = JsonDocument.Parse(m);
        var key = doc.RootElement.GetProperty("key").GetString() ?? "";
        if (pinned.Length > 0 && key != pinned) return Lx.T("This USB stick was made by another Sign Pro: not played.");
        using var pub = System.Security.Cryptography.ECDsa.Create(); pub.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        if (!pub.VerifyData(m, Convert.FromBase64String(File.ReadAllText(sp).Trim()), System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.DSASignatureFormat.Rfc3279DerSequence))
            return Lx.T("This USB stick's signature is wrong: not played.");
        var files = doc.RootElement.GetProperty("files").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString());
        var have = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).Where(f => f is not ("manifest.json" or "manifest.sig")).ToList();
        if (have.Count != files.Count || have.Any(f => !files.ContainsKey(f))) return Lx.T("Files on this USB stick were added or removed after it was made: not played.");
        foreach (var f in have)
        {
            using var fs = File.OpenRead(Path.Combine(dir, f));
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fs)).ToLowerInvariant() != files[f]) return "A file on this USB stick was changed after it was made: not played.";
        }
        return null;
    }
    void PlayUsb()
    {
        if (_web.CoreWebView2 == null) return;
        _ask.Visible = false; _wait.Visible = false;
        try { _web.CoreWebView2.Navigate($"https://{UsbHost}/signage.html?usb=1&app=win&platform=" + Uri.EscapeDataString("Windows-PC (USB)")); } catch { }
    }

    void OnKey(object? s, KeyEventArgs e)
    {
        if (!(e.Control && e.Shift)) { if (e.KeyCode == Keys.Escape && _ask.Visible && _base != null) { _ask.Visible = false; Go(); } return; }
        if (e.KeyCode == Keys.S) { e.Handled = true; Ask(); }
        else if (e.KeyCode == Keys.Q) { e.Handled = true; ShowMouse(); if (MessageBox.Show(this, "Close the Sign Pro player? The screen stops playing. It starts again by itself in 10 minutes (the console can turn that off).", "Hipersign Sign Pro Player", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            { _set.ClosedAt = DateTime.UtcNow; _set.Save(); Life.Log("Player closed by hand " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")); Close(); } }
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
