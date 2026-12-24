using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Hipersign.RoomConnect;

public sealed class MainForm : Form
{
    readonly AppSettings _set = AppSettings.Load();
    readonly ComboBox _addr = new() { Width = 230, Font = new Font("Segoe UI", 11f) };
    readonly Button _open = new() { Text = Lx.T("Open room"), AutoSize = true, Font = new Font("Segoe UI Semibold", 10f), Padding = new Padding(10, 3, 10, 3),
        FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(61, 99, 241), ForeColor = Color.White, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
    readonly CheckBox _mute = new() { Text = Lx.T("Play the meeting only in the room (mute this laptop)"), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
    readonly Label _cam = new() { AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
    readonly Label _mic = new() { AutoSize = true, Font = new Font("Segoe UI", 9.5f), Text = Lx.T("Room microphone: arrives with the Hipersign audio driver (next update). Until then, your meeting app uses this laptop's microphone.") };
    readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    CoreWebView2Environment? _env;
    Form? _draw; WebView2? _drawWeb;
    readonly NotifyIcon _tray = new() { Text = "Hipersign Room Connect", Visible = true };
    readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    readonly FrameBridge _frames = new();
    readonly SoundBridge _sound;
    CoreWebView2SharedBuffer? _fbuf;
    string? _host;
    bool _joined, _camWanted, _quitting;

    public MainForm(string? startAddress)
    {
        Text = "Hipersign Room Connect";
        Width = 1180; Height = 820; MinimumSize = new Size(760, 560);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); _tray.Icon = Icon; } catch { }
        _sound = new SoundBridge(OnSound);
        _mute.Checked = _set.MuteLaptop;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(14, 10, 14, 6), BackColor = Color.FromArgb(15, 20, 32), WrapContents = false };
        var lbl = new Label { Text = Lx.T("Room address"), ForeColor = Color.FromArgb(200, 208, 222), AutoSize = true, Font = new Font("Segoe UI", 10f), Padding = new Padding(0, 6, 4, 0) };
        _mute.ForeColor = Color.FromArgb(200, 208, 222); _mute.Padding = new Padding(16, 6, 0, 0);
        bar.Controls.AddRange(new Control[] { lbl, _addr, _open, _mute });
        var foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12, 6, 12, 6), BackColor = Color.FromArgb(240, 243, 248), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        foot.Controls.AddRange(new Control[] { _cam, _mic });
        void fit() { foreach (var l in new[] { _cam, _mic }) l.MaximumSize = new Size(Math.Max(300, ClientSize.Width - 30), 0); }
        Resize += (_, _) => fit(); fit();
        Controls.Add(_web); Controls.Add(foot); Controls.Add(bar);

        foreach (var r in _set.Recent) _addr.Items.Add(r);
        _addr.Text = startAddress ?? _set.Recent.FirstOrDefault() ?? "";
        _open.Click += (_, _) => OpenRoom();
        _addr.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenRoom(); } };
        _mute.CheckedChanged += (_, _) => { _set.MuteLaptop = _mute.Checked; _set.Save(); if (_joined) _sound.Start(_mute.Checked); };

        var menu = new ContextMenuStrip();
        menu.Items.Add(Lx.T("Show"), null, (_, _) => { Show(); WindowState = FormWindowState.Normal; Activate(); });
        menu.Items.Add(Lx.T("Quit"), null, (_, _) => { _quitting = true; Close(); });
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => { Show(); WindowState = FormWindowState.Normal; Activate(); };

        _tick.Tick += (_, _) => Tick();
        Load += async (_, _) => await Init();
    }

    async Task Init()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hipersign", "RoomConnect", "WebView2");
        var env = _env = await CoreWebView2Environment.CreateAsync(null, data);
        await _web.EnsureCoreWebView2Async(env);
        var cw = _web.CoreWebView2;
        cw.Settings.AreDevToolsEnabled = false;
        cw.Settings.IsStatusBarEnabled = false;
        cw.Settings.AreDefaultContextMenusEnabled = false;
        // The room's certificate is its own (self-signed): trust it for the address typed here, remember it, and
        // warn if that address later shows a different one.
        cw.ServerCertificateErrorDetected += (_, e) =>
        {
            var uri = new Uri(e.RequestUri);
            if (!string.Equals(uri.Host, _host, StringComparison.OrdinalIgnoreCase)) { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; return; }
            var thumb = e.ServerCertificate.ToX509Certificate2().Thumbprint;
            if (_set.Pins.TryGetValue(uri.Host, out var pinned) && pinned != thumb &&
                MessageBox.Show(this, Lx.T("The room at {0} shows a different security certificate than last time.\n\nThis is expected after Wall Pro was reinstalled. Otherwise, another device may be pretending to be the room.\n\nConnect anyway?", uri.Host),
                    "Hipersign Room Connect", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; return; }
            _set.Pins[uri.Host] = thumb; _set.Save();
            e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
        };
        cw.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess) { ShowStart(Lx.T("Could not open the room at {0} ({1}). Check the address and that this laptop is on the room's network.", _host, e.WebErrorStatus)); return; }
            // Room camera frames come back through this buffer (up to 1920x1080 in 32-bit colour).
            _fbuf?.Dispose();
            _fbuf = env.CreateSharedBuffer((ulong)(1920 * 1080 * 4));
            cw.PostSharedBufferToScript(_fbuf, CoreWebView2SharedBufferAccess.ReadWrite, "{\"type\":\"framebuffer\"}");
        };
        cw.WebMessageReceived += (_, e) => OnPage(e.WebMessageAsJson);
        // "Draw on the room screen" (and any other link meant for a new window): the room's drawing page opens in a
        // window of this app, which trusts the room's certificate as this one does; other addresses open in the browser.
        cw.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")) return;
            if (string.Equals(u.Host, _host, StringComparison.OrdinalIgnoreCase) && u.AbsolutePath.StartsWith("/draw", StringComparison.OrdinalIgnoreCase)) { _ = OpenDraw(u); return; }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.ToString()) { UseShellExecute = true }); } catch { }
        };

        _cam.Text = VirtualCamera.Start() ? Lx.T("Room camera: \"Hipersign Room Camera\" is ready to choose in your meeting app") : Lx.T("Room camera: {0}", Lx.T(VirtualCamera.Problem ?? ""));
        _tick.Start();
        if (!string.IsNullOrWhiteSpace(_addr.Text)) OpenRoom(); else ShowStart(null);
    }

    /// <summary>The room's drawing page in its own window (full screen size, for a pen or touch screen).</summary>
    async Task OpenDraw(Uri u)
    {
        if (_draw != null && !_draw.IsDisposed && _drawWeb?.CoreWebView2 != null)
        {
            _drawWeb.CoreWebView2.Navigate(u.ToString());
            if (_draw.WindowState == FormWindowState.Minimized) _draw.WindowState = FormWindowState.Maximized;
            _draw.Activate(); return;
        }
        _draw = new Form { Text = Lx.T("Draw on the room screen - Hipersign Room Connect"), Icon = Icon, WindowState = FormWindowState.Maximized, MinimumSize = new Size(640, 480) };
        _drawWeb = new WebView2 { Dock = DockStyle.Fill };
        _draw.Controls.Add(_drawWeb);
        _draw.FormClosed += (_, _) => { _drawWeb?.Dispose(); _drawWeb = null; _draw = null; };
        _draw.Show();
        try
        {
            await _drawWeb.EnsureCoreWebView2Async(_env);
            var dw = _drawWeb.CoreWebView2;
            dw.Settings.AreDevToolsEnabled = false; dw.Settings.IsStatusBarEnabled = false; dw.Settings.AreDefaultContextMenusEnabled = false;
            // Only the room this app is connected to, with the certificate it already trusts.
            dw.ServerCertificateErrorDetected += (_, e) =>
            {
                var h = new Uri(e.RequestUri).Host;
                e.Action = string.Equals(h, _host, StringComparison.OrdinalIgnoreCase) && _set.Pins.TryGetValue(h, out var pin) && pin == e.ServerCertificate.ToX509Certificate2().Thumbprint
                    ? CoreWebView2ServerCertificateErrorAction.AlwaysAllow : CoreWebView2ServerCertificateErrorAction.Cancel;
            };
            dw.NewWindowRequested += (_, e) => e.Handled = true;
            dw.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) _drawWeb?.NavigateToString($"<!doctype html><body style=\"font:16px 'Segoe UI';margin:15vh auto;max-width:480px\"><h2>The drawing page did not open</h2><p>Check that this laptop is still connected to the room ({e.WebErrorStatus}), then press Draw again.</p>");
            };
            dw.Navigate(u.ToString());
        }
        catch (Exception ex) { MessageBox.Show(_draw, Lx.T("The drawing page cannot be opened: {0}", ex.Message), "Hipersign Room Connect"); _draw?.Close(); }
    }

    void ShowStart(string? problem)
    {
        var p = problem == null ? "" : $"<p class=e>{System.Net.WebUtility.HtmlEncode(problem)}</p>";
        _web.NavigateToString($@"<!doctype html><meta charset=utf-8><style>body{{margin:0;font:16px 'Segoe UI',sans-serif;background:#f4f6fa;color:#141a26;display:grid;place-items:center;height:100vh}}
            .c{{max-width:560px;background:#fff;border:1px solid #e3e7ee;border-radius:14px;padding:28px}}h1{{margin:0 0 10px;font-size:22px}}p{{color:#667085;line-height:1.5}}.e{{color:#dc2626}}</style>
            <div class=c dir={(Lx.Rtl ? "rtl" : "ltr")}><h1>{Lx.T("Use a meeting room's camera and speakers")}</h1><p>{Lx.T("Type the room's address above, as shown on the room screen (for example <b>192.168.1.50</b>), then press <b>Open room</b> and type the room code.")}</p>
            <p>{Lx.T("In Teams, Zoom, Meet or Webex choose the camera <b>Hipersign Room Camera</b>. Your meeting sound plays in the room.")}</p>{p}</div>");
    }

    void OpenRoom()
    {
        var a = _addr.Text.Trim();
        if (a.Length == 0) { ShowStart(Lx.T("Type the room's address first.")); return; }
        if (Uri.TryCreate(a.Contains("://") ? a : "https://" + a, UriKind.Absolute, out var u)) a = u.Host;
        _host = a;
        _set.Recent.Remove(a); _set.Recent.Insert(0, a); if (_set.Recent.Count > 8) _set.Recent.RemoveAt(8); _set.Save();
        _addr.Items.Clear(); foreach (var r in _set.Recent) _addr.Items.Add(r); _addr.Text = a;
        _web.CoreWebView2?.Navigate($"https://{a}:8443/connect?app=1");
    }

    void OnPage(string json)
    {
        JsonNode? m; try { m = JsonNode.Parse(json); } catch { return; }
        switch ((string?)m?["type"])
        {
            case "joined":
                _joined = true; Text = $"Hipersign Room Connect · {(string?)m!["room"]}";
                _tray.ShowBalloonTip(3000, Lx.T("Connected to {0}", (string?)m["room"]), Lx.T("Choose \"Hipersign Room Camera\" in your meeting app. Your meeting sound plays in the room."), ToolTipIcon.Info);
                _sound.Start(_mute.Checked);
                break;
            case "join":
                // 1.8 one-touch join: only meeting links (Teams, Zoom, Meet, Webex) are opened, in the app that handles them.
                var url = (string?)m!["url"] ?? "";
                if (Uri.TryCreate(url, UriKind.Absolute, out var ju) && ju.Scheme == "https" &&
                    (ju.Host is "teams.microsoft.com" or "teams.live.com" or "meet.google.com" || ju.Host.EndsWith(".zoom.us") || ju.Host == "zoom.us" || ju.Host.EndsWith(".webex.com")))
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ju.AbsoluteUri) { UseShellExecute = true }); } catch { }
                    _tray.ShowBalloonTip(4000, Lx.T("Joining {0}", (string?)m["title"] ?? Lx.T("the meeting")), Lx.T("In the meeting app choose the camera \"Hipersign Room Camera\"; the sound plays in the room."), ToolTipIcon.Info);
                }
                break;
            case "ended":
                _joined = false; Text = "Hipersign Room Connect"; _sound.Stop();
                break;
            case "frame":
                unsafe
                {
                    if (_fbuf == null) break;
                    int w = (int?)m!["w"] ?? 0, h = (int?)m["h"] ?? 0, len = (int?)m["len"] ?? 0;
                    if (len > 0 && (ulong)len <= _fbuf.Size) _frames.Write((byte*)_fbuf.Buffer, len, w, h, (string?)m["fmt"] ?? "");
                }
                _web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"ack\"}");
                break;
        }
    }

    // 20 ms chunks of the laptop's sound, to the page (which sends them to the room).
    void OnSound(float[] data, int channels, int rate)
    {
        var bytes = new byte[data.Length * 4]; Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        var msg = $"{{\"type\":\"pcm\",\"sr\":{rate},\"ch\":{channels},\"d\":\"{Convert.ToBase64String(bytes)}\"}}";
        try { BeginInvoke(() => { if (_joined) _web.CoreWebView2?.PostWebMessageAsJson(msg); }); } catch { }
    }

    void Tick()
    {
        // Frames only flow while a meeting app has the room camera open.
        var want = _joined && _frames.InUse;
        if (want != _camWanted) { _camWanted = want; _web.CoreWebView2?.PostWebMessageAsJson($"{{\"type\":\"camera\",\"on\":{(want ? "true" : "false")}}}"); }
        if (VirtualCamera.Problem == null) _cam.Text = want ? Lx.T("Room camera: in use by your meeting app") : Lx.T("Room camera: \"Hipersign Room Camera\" is ready to choose in your meeting app");
        if (_sound.Problem != null) _mic.Text = _sound.Problem;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_quitting && e.CloseReason == CloseReason.UserClosing && _joined)
        {
            var r = MessageBox.Show(this, Lx.T("Disconnect from the room and quit?\n\nChoose No to keep the room connected in the background."), "Hipersign Room Connect", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.No) { e.Cancel = true; Hide(); return; }
            if (r == DialogResult.Cancel) { e.Cancel = true; return; }
        }
        _tick.Stop(); _sound.Dispose(); _frames.Dispose(); VirtualCamera.Stop(); _tray.Visible = false;
        base.OnFormClosing(e);
    }
}
