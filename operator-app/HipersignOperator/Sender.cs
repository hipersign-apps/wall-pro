using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hipersign.Operator;

/// <summary>
/// 1.5 operator node: sends this PC's screen, one monitor, a part of the screen or one window to the video wall. FFmpeg
/// (fetched once from the controller) captures with Windows' Desktop Duplication, encodes H.264 on the graphics chip
/// (NVIDIA, Intel or AMD; Windows' own encoder otherwise) and sends it encrypted over SRT to the port the controller
/// gave for this source. A red frame, left out of the picture itself, shows what is being sent.
/// </summary>
public sealed class Sending : IDisposable
{
    public string Key = "", Label = "";
    public Rectangle Rect;              // what is sent, in virtual-screen pixels
    public IntPtr Window;               // when following a window
    public string Host = ""; public int Port; public string Pass = ""; public int Latency = 120;
    public string Encoder = ""; public string State = "Starting…";
    /// <summary>10 Dec 2026 (note 18): the controller said its wall engine is not running (nothing listens then).</summary>
    public bool EngineOff;
    /// <summary>The last lines FFmpeg wrote, for "Copy diagnostics".</summary>
    public readonly Queue<string> Recent = new();
    public event Action? Changed;
    Process? _ff; bool _stop; int _encoderTry; readonly Frame _frame = new();
    System.Windows.Forms.Timer? _follow; DateTime _started;
    public int Fps = 30;

    static readonly string[] Encoders = { "h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264" };
    static string? _goodEncoder;   // the first one that worked on this PC

    public void Start()
    {
        _stop = false;
        _frame.ShowAround(Rect);
        if (Window != IntPtr.Zero && _follow == null)
        {   // a window: follow it when it moves or changes size
            _follow = new System.Windows.Forms.Timer { Interval = 1000 };
            _follow.Tick += (_, _) =>
            {
                if (!Native2.IsWindow(Window)) { State = "The window was closed"; Changed?.Invoke(); return; }
                if (Native2.IsIconic(Window)) return;
                var r = ScreenCapture.WindowRect(Window);
                if (r.Width < 64 || r.Height < 64) return;
                if (Math.Abs(r.X - Rect.X) > 3 || Math.Abs(r.Y - Rect.Y) > 3 || Math.Abs(r.Width - Rect.Width) > 3 || Math.Abs(r.Height - Rect.Height) > 3)
                { Rect = r; _frame.ShowAround(Rect); Restart(); }
            };
            _follow.Start();
        }
        Run();
    }

    void Restart() { try { if (_ff is { HasExited: false }) _ff.Kill(true); } catch { } }

    void Run()
    {
        _ = Task.Run(async () =>
        {
            var wait = 1;
            while (!_stop)
            {
                var enc = _goodEncoder ?? Encoders[Math.Min(_encoderTry, Encoders.Length - 1)];
                var args = Args(enc);
                var psi = new ProcessStartInfo(ScreenCapture.FfmpegPath, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardInput = true };
                _started = DateTime.UtcNow; var lastErr = ""; var all = new List<string>();
                try
                {
                    _ff = Process.Start(psi)!;
                    Job.Add(_ff);
                    Encoder = Pretty(enc); State = "Connecting…"; Changed?.Invoke();
                    string? line;
                    while ((line = await _ff.StandardError.ReadLineAsync()) != null)
                    {
                        if (line.StartsWith("frame=")) { if (State != "Sending") { State = "Sending"; _goodEncoder = enc; wait = 1; Changed?.Invoke(); } }
                        else if (line.Length > 0) { lastErr = line; all.Add(line); Note(line); }
                    }
                    _ff.WaitForExit();
                }
                catch (Exception e) { lastErr = e.Message; }
                if (_stop) break;
                // Ended within a few seconds without ever sending: probably this encoder is missing; try the next one.
                if (_goodEncoder == null && DateTime.UtcNow - _started < TimeSpan.FromSeconds(8) && _encoderTry < Encoders.Length - 1 && !lastErr.Contains("srt", StringComparison.OrdinalIgnoreCase))
                { _encoderTry++; continue; }
                // 10 Dec 2026: no answer on the SRT port: the controller's echo port tells a blocked network from a wall engine
                // that is not receiving.
                bool? echo = null;
                var low = string.Join("\n", all).ToLowerInvariant() + lastErr.ToLowerInvariant();
                if (!low.Contains("badsecret") && (low.Contains("i/o error") || low.Contains("input/output error") || low.Contains("timed out") || low.Contains("connection setup failure")))
                    echo = ScreenCapture.HasEcho ? await ScreenCapture.Echo(Host) : null;
                State = Why(all, lastErr, echo) + " Trying again…";
                Changed?.Invoke();
                await Task.Delay(TimeSpan.FromSeconds(wait)); wait = Math.Min(15, wait * 2);
            }
        });
    }

    static string Short(string s) => s.Length > 90 ? s[..90] + "…" : s;

    void Note(string line)
    {
        line = System.Text.RegularExpressions.Regex.Replace(line, "passphrase=[^&\\s]*", "passphrase=***");   // never in logs or diagnostics
        lock (Recent) { Recent.Enqueue(DateTime.Now.ToString("HH:mm:ss ") + line); while (Recent.Count > 40) Recent.Dequeue(); }
        ScreenCapture.Log($"[{Label}] {line}");
    }

    /// <summary>10 Dec 2026 (note 18): what went wrong in plain words, from everything FFmpeg wrote (its last line,
    /// "Error opening output files: I/O error", says nothing about why).</summary>
    string Why(List<string> lines, string last, bool? echo = null)
    {
        var t = (string.Join("\n", lines) + "\n" + last).ToLowerInvariant();
        if (EngineOff) return "The wall engine is not running on the controller, so nothing receives the picture. Start it from the console (System → Engine).";
        // Only SRT's own rejection counts (the address in FFmpeg's lines also holds the word "passphrase").
        if (t.Contains("badsecret") || t.Contains("incorrect passphrase") || t.Contains("rejecting per reception"))
            return "The controller refused the picture (the passphrase did not match). Stop sending and send again.";
        if (t.Contains("timed out") || t.Contains("timeout") || t.Contains("connection setup failure") || t.Contains("i/o error") || t.Contains("input/output error") || t.Contains("connection refused"))
            return echo switch
            {
                false => $"The picture cannot reach {Host}: UDP is blocked between this PC and the controller. Allow UDP 9100–9163 in the controller's firewall or antivirus (Wall Pro adds the Windows rule), and check that both are on the same network (no guest Wi-Fi or VLAN in between).",
                true => $"The controller answers, but its wall engine is not receiving on port {Port}. Restart the wall engine on the controller (System → Engine), or update the controller to the same version as this app.",
                _ => $"The controller does not answer on UDP port {Port}. Check that the controller's firewall allows UDP 9100–9163 and that this PC and {Host} are on the same network.",
            };
        if (t.Contains("no such file") || t.Contains("not found") && t.Contains("ffmpeg")) return "The screen sender is missing. Restart the Operator app to get it again.";
        if (t.Contains("ddagrab") || t.Contains("desktop duplication") || t.Contains("gdigrab")) return "Windows did not let the app capture the screen (" + Short(last) + ").";
        return "Stopped (" + Short(last) + ").";
    }
    static string Pretty(string enc) => enc switch { "h264_nvenc" => "NVIDIA encoder", "h264_qsv" => "Intel encoder", "h264_amf" => "AMD encoder", "libopenh264" => "software encoder", _ => "Windows encoder" };

    string Args(string enc)
    {
        // Encoders need even sizes.
        var r = new Rectangle(Rect.X, Rect.Y, Rect.Width & ~1, Rect.Height & ~1);
        // At most full HD goes to the wall: larger screens are scaled down here, so the controller decodes and converts
        // a quarter of a 4K picture and control from the wall stays quick.
        double k = Math.Min(1.0, Math.Min(1920.0 / r.Width, 1080.0 / r.Height));
        int ow = (int)(r.Width * k) & ~1, oh = (int)(r.Height * k) & ~1;
        var scale = k < 1 ? $",scale={ow}:{oh}:flags=fast_bilinear" : "";
        var kbps = (int)Math.Clamp(ow * (long)oh * Fps / 10000, 2000, 30000);
        string input;
        var pix = enc == "libopenh264" ? "yuv420p" : "nv12";
        var o = ScreenCapture.OutputOf(r);
        if (o is var (idx, bounds))
        {   // Desktop Duplication on the graphics chip: fast; the part of that monitor
            input = $"-f lavfi -i \"ddagrab=output_idx={idx}:framerate={Fps}:draw_mouse=1:offset_x={r.X - bounds.X}:offset_y={r.Y - bounds.Y}:video_size={r.Width}x{r.Height}\" -vf \"hwdownload,format=bgra{scale}{(enc == "h264_nvenc" && scale.Length == 0 ? "" : ",format=" + (enc == "h264_nvenc" ? "nv12" : pix))}\"";
        }
        else
        {   // spans monitors or another graphics chip: the slower GDI capture of the whole virtual screen part
            input = $"-f gdigrab -framerate {Fps} -draw_mouse 1 -offset_x {r.X} -offset_y {r.Y} -video_size {r.Width}x{r.Height} -i desktop -vf \"{(scale.Length > 0 ? scale[1..] + "," : "")}format={pix}\"";
        }
        var g = Fps * 2;
        var codec = enc switch
        {
            "h264_nvenc" => $"-c:v h264_nvenc -preset p2 -tune ull -zerolatency 1 -rc cbr -b:v {kbps}k -maxrate {kbps}k -bufsize {kbps / 2}k -g {g} -bf 0",
            "h264_qsv" => $"-c:v h264_qsv -preset veryfast -look_ahead 0 -b:v {kbps}k -maxrate {kbps}k -g {g} -bf 0",
            "h264_amf" => $"-c:v h264_amf -usage ultralowlatency -quality speed -rc cbr -b:v {kbps}k -g {g} -bf 0",
            "libopenh264" => $"-c:v libopenh264 -profile:v constrained_baseline -b:v {Math.Min(kbps, 12000)}k -maxrate {Math.Min(kbps, 12000)}k -g {g} -allow_skip_frames 1",
            _ => $"-c:v h264_mf -scenario display_remoting -rate_control cbr -b:v {kbps}k -g {g}",
        };
        var url = $"srt://{Host}:{Port}?mode=caller&latency={Latency * 1000}&pkt_size=1316&passphrase={Pass}&pbkeylen=16&connect_timeout=4000";
        // No mux delay (MPEG-TS adds 0.7 s by default) and no input buffering: what is on the screen goes out at once.
        return $"-hide_banner -nostats -loglevel warning -stats_period 2 -stats -fflags nobuffer -flags low_delay {input} {codec} -an -f mpegts -muxdelay 0 -muxpreload 0 -flush_packets 1 \"{url}\"";
    }

    public void Dispose()
    {
        _stop = true; _follow?.Stop(); _follow?.Dispose(); _follow = null;
        try { if (_ff is { HasExited: false }) { _ff.StandardInput.Write('q'); if (!_ff.WaitForExit(1500)) _ff.Kill(true); } } catch { }
        _frame.Hide();
    }
}

/// <summary>Screens, windows and FFmpeg for "Send to wall".</summary>
public static class ScreenCapture
{
    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hipersign", "Operator");
    public static string FfmpegPath => Path.Combine(Dir, "ffmpeg.exe");

    /// <summary>Gets FFmpeg from the controller the first time (and when the controller has a different one).</summary>
    static readonly SemaphoreSlim _getting = new(1, 1);
    /// <summary>True once the screen sender is on this PC and checked (sending waits until then).</summary>
    public static bool Ready => File.Exists(FfmpegPath);

    /// <summary>10 Dec 2026: the controller answers "HSWP-ECHO" on its last operator port (9163) when UDP gets through.
    /// null: the controller is older than this test.</summary>
    public const int EchoPort = 9163;
    /// <summary>Set from the controller's version (0.9.145 and later answer the echo).</summary>
    public static bool HasEcho;
    public static async Task<bool> Echo(string host)
    {
        try
        {
            using var u = new System.Net.Sockets.UdpClient();
            u.Connect(host, EchoPort);
            for (var i = 0; i < 3; i++)
            {
                await u.SendAsync(System.Text.Encoding.ASCII.GetBytes("HSWP-ECHO"));
                var r = u.ReceiveAsync(); if (await Task.WhenAny(r, Task.Delay(1000)) == r && System.Text.Encoding.ASCII.GetString(r.Result.Buffer).StartsWith("HSWP-ECHO-OK")) return true;
            }
        }
        catch { }
        return false;
    }

    public static string LogPath => Path.Combine(Dir, "operator.log");
    public static void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var f = new FileInfo(LogPath);
            if (f.Exists && f.Length > 2_000_000) File.Move(LogPath, LogPath + ".old", true);
            File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine);
        }
        catch { }
    }

    /// <summary>10 Dec 2026 (note 18): one download at a time (two sends started together used to fetch it twice into
    /// the same file), with its progress shown, and sending starts only once it has finished and been checked.</summary>
    public static async Task<string?> EnsureFfmpeg(string baseUrl, Action<string> say)
    {
        await _getting.WaitAsync();
        try { return await Get(baseUrl, say); } finally { _getting.Release(); }
    }

    static async Task<string?> Get(string baseUrl, Action<string> say)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            using var head = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, baseUrl + "/app/operator-ffmpeg.exe"));
            if (!head.IsSuccessStatusCode) return File.Exists(FfmpegPath) ? null : "The controller has no screen sender for operator PCs (update Wall Pro).";
            var want = head.Headers.TryGetValues("X-Sha256", out var v) ? v.First() : "";
            if (File.Exists(FfmpegPath) && want.Length > 0 && Hash(FfmpegPath) == want) return null;
            if (File.Exists(FfmpegPath) && want.Length == 0) return null;
            say("Getting the screen sender from the controller (about 100 MB, once)…");
            Directory.CreateDirectory(Dir);
            var tmp = FfmpegPath + ".part";
            using (var r = await http.GetAsync(baseUrl + "/app/operator-ffmpeg.exe", HttpCompletionOption.ResponseHeadersRead))
            {
                r.EnsureSuccessStatusCode();
                var total = r.Content.Headers.ContentLength ?? 0L;
                await using var f = File.Create(tmp); await using var src = await r.Content.ReadAsStreamAsync();
                var buf = new byte[256 * 1024]; long got = 0; int n, lastPct = -1;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    await f.WriteAsync(buf.AsMemory(0, n)); got += n;
                    var pct = total > 0 ? (int)(got * 100 / total) : -1;
                    if (pct != lastPct && (pct % 5 == 0 || pct < 0)) { lastPct = pct; say(total > 0 ? $"Getting the screen sender from the controller: {pct} % of {total / 1_000_000} MB (once)…" : $"Getting the screen sender from the controller: {got / 1_000_000} MB…"); }
                }
            }
            if (want.Length > 0 && Hash(tmp) != want) { File.Delete(tmp); return "The screen sender from the controller was damaged on the way. Try again."; }
            File.Move(tmp, FfmpegPath, true);
            Log("Screen sender downloaded from " + baseUrl);
            say("Screen sender ready.");
            return null;
        }
        catch (Exception e) { return File.Exists(FfmpegPath) ? null : "Could not get the screen sender from the controller: " + e.Message; }
    }
    static string Hash(string p) { using var f = File.OpenRead(p); return Convert.ToHexString(SHA256.HashData(f)); }

    /// <summary>The Desktop Duplication output (on the first graphics chip, the one FFmpeg's ddagrab uses) that holds the
    /// whole rectangle, with its desktop bounds; null if none does.</summary>
    public static (int idx, Rectangle bounds)? OutputOf(Rectangle r)
    {
        var outs = Dxgi.Outputs();
        for (int i = 0; i < outs.Count; i++) if (outs[i].Contains(r)) return (i, outs[i]);
        return null;
    }

    public static Rectangle WindowRect(IntPtr h)
    {
        // The visible frame (without the invisible resize borders Windows 10/11 add around windows).
        if (Native2.DwmGetWindowAttribute(h, 9, out Native2.RECT rc, Marshal.SizeOf<Native2.RECT>()) != 0) Native2.GetWindowRect(h, out rc);
        var r = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
        // Keep it on the screens.
        r.Intersect(SystemInformation.VirtualScreen);
        return r;
    }

    public static List<(IntPtr h, string title)> Windows()
    {
        var list = new List<(IntPtr, string)>();
        var self = Process.GetCurrentProcess().Id;
        Native2.EnumWindows((h, _) =>
        {
            if (!Native2.IsWindowVisible(h) || Native2.IsIconic(h)) return true;
            var len = Native2.GetWindowTextLength(h); if (len == 0) return true;
            Native2.GetWindowThreadProcessId(h, out var pid); if (pid == self) return true;
            if ((Native2.GetWindowLong(h, -20) & 0x80) != 0) return true;   // tool windows
            var sb = new System.Text.StringBuilder(len + 1); Native2.GetWindowText(h, sb, sb.Capacity);
            var r = WindowRect(h); if (r.Width < 100 || r.Height < 80) return true;
            list.Add((h, sb.ToString()));
            return true;
        }, IntPtr.Zero);
        return list;
    }
}

/// <summary>The monitors of the first graphics chip in DXGI order, as FFmpeg's ddagrab numbers them.</summary>
static class Dxgi
{
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDXGIFactory1
    {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
        [PreserveSig] int EnumAdapters(uint i, out IntPtr adapter); void MakeWindowAssociation(); void GetWindowAssociation(); void CreateSwapChain(); void CreateSoftwareAdapter();
        [PreserveSig] int EnumAdapters1(uint i, out IDXGIAdapter1 adapter);
    }
    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDXGIAdapter1
    {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
        [PreserveSig] int EnumOutputs(uint i, out IDXGIOutput output);
    }
    [ComImport, Guid("ae02eedb-c735-4690-8d52-5a8dc20213aa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDXGIOutput
    {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
        [PreserveSig] int GetDesc(out OUTPUT_DESC desc);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OUTPUT_DESC { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; public int Left, Top, Right, Bottom; public int Attached; public int Rotation; public IntPtr Monitor; }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 f);

    public static List<Rectangle> Outputs()
    {
        var list = new List<Rectangle>();
        try
        {
            var g = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref g, out var f) != 0) return list;
            if (f.EnumAdapters1(0, out var a) != 0) return list;
            for (uint i = 0; a.EnumOutputs(i, out var o) == 0; i++)
            {
                if (o.GetDesc(out var d) == 0) list.Add(Rectangle.FromLTRB(d.Left, d.Top, d.Right, d.Bottom));
                Marshal.ReleaseComObject(o);
            }
            Marshal.ReleaseComObject(a); Marshal.ReleaseComObject(f);
        }
        catch { }
        return list;
    }
}

/// <summary>Four thin red bars around what is sent. They are left out of every screen capture (Windows 10 2004 and
/// later), so they never appear on the wall themselves.</summary>
sealed class Frame
{
    readonly List<Form> _bars = new();
    public void ShowAround(Rectangle r)
    {
        Hide();
        const int t = 3;
        var rects = new[] { new Rectangle(r.X - t, r.Y - t, r.Width + 2 * t, t), new Rectangle(r.X - t, r.Bottom, r.Width + 2 * t, t),
                            new Rectangle(r.X - t, r.Y, t, r.Height), new Rectangle(r.Right, r.Y, t, r.Height) };
        foreach (var b in rects)
        {
            var f = new Bar { Bounds = b };
            f.Show(); Native2.SetWindowDisplayAffinity(f.Handle, 0x11);   // WDA_EXCLUDEFROMCAPTURE
            _bars.Add(f);
        }
    }
    public void Hide() { foreach (var f in _bars) { try { f.Close(); f.Dispose(); } catch { } } _bars.Clear(); }

    sealed class Bar : Form
    {
        public Bar() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(230, 40, 50); }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x20 | 0x08000000 | 0x80000; return p; } }   // toolwindow, transparent to clicks, no activate, layered
    }
}

/// <summary>Drag a rectangle on the screens to choose the part to send.</summary>
sealed class RegionPicker : Form
{
    Point _a; Rectangle _sel; bool _down;
    public Rectangle? Result;
    public RegionPicker()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen; BackColor = Color.Black; Opacity = 0.35; Cursor = Cursors.Cross; DoubleBuffered = true; KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += (_, e) => { _down = true; _a = e.Location; _sel = new Rectangle(_a, Size.Empty); };
        MouseMove += (_, e) => { if (_down) { _sel = Rectangle.FromLTRB(Math.Min(_a.X, e.X), Math.Min(_a.Y, e.Y), Math.Max(_a.X, e.X), Math.Max(_a.Y, e.Y)); Invalidate(); } };
        MouseUp += (_, _) => { _down = false; if (_sel.Width >= 64 && _sel.Height >= 64) { Result = new Rectangle(_sel.X + Left, _sel.Y + Top, _sel.Width, _sel.Height); Close(); } };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        using var f = new Font("Segoe UI", 16f);
        TextRenderer.DrawText(e.Graphics, "Drag over the part of the screen to send to the wall (Esc to cancel)", f, new Point(40, 40), Color.White);
        if (_sel.Width > 0) { using var p = new Pen(Color.FromArgb(255, 70, 80), 3); e.Graphics.DrawRectangle(p, _sel); TextRenderer.DrawText(e.Graphics, $"{_sel.Width} × {_sel.Height}", f, new Point(_sel.X + 6, _sel.Y + 6), Color.White); }
    }
}

/// <summary>Mouse and keyboard from the wall, put into this PC (only when the operator allows it).</summary>
static class Inject
{
    public static void Apply(Rectangle rect, JsonArray events)
    {
        var vs = SystemInformation.VirtualScreen;
        foreach (var ev in events)
        {
            if (ev is not JsonObject e) continue;
            var k = (string?)e["k"];
            if (k is "move" or "down" or "up" && e["x"] != null)
            {
                double x = rect.X + Math.Clamp((double?)e["x"] ?? 0, 0, 1) * (rect.Width - 1), y = rect.Y + Math.Clamp((double?)e["y"] ?? 0, 0, 1) * (rect.Height - 1);
                Mouse(Native2.MOUSEEVENTF_MOVE | Native2.MOUSEEVENTF_ABSOLUTE | Native2.MOUSEEVENTF_VIRTUALDESK,
                    (int)((x - vs.X) * 65535 / Math.Max(1, vs.Width - 1)), (int)((y - vs.Y) * 65535 / Math.Max(1, vs.Height - 1)), 0);
            }
            var b = (int?)e["b"] ?? 0;
            switch (k)
            {
                case "down": Mouse(b == 2 ? Native2.MOUSEEVENTF_RIGHTDOWN : b == 1 ? Native2.MOUSEEVENTF_MIDDLEDOWN : Native2.MOUSEEVENTF_LEFTDOWN, 0, 0, 0); break;
                case "up": Mouse(b == 2 ? Native2.MOUSEEVENTF_RIGHTUP : b == 1 ? Native2.MOUSEEVENTF_MIDDLEUP : Native2.MOUSEEVENTF_LEFTUP, 0, 0, 0); break;
                case "wheel": Mouse(Native2.MOUSEEVENTF_WHEEL, 0, 0, -(int)Math.Clamp((double?)e["dy"] ?? 0, -2000, 2000)); break;
                case "key":
                    var vk = VkOf((string?)e["code"] ?? "");
                    if (vk != 0) Key(vk, (bool?)e["down"] == true);
                    break;
            }
        }
    }
    static void Mouse(uint flags, int x, int y, int data)
    {
        var i = new Native2.INPUT { type = 0, mi = new Native2.MOUSEINPUT { dx = x, dy = y, mouseData = data, dwFlags = flags } };
        Native2.SendInput(1, new[] { i }, Marshal.SizeOf<Native2.INPUT>());
    }
    static void Key(ushort vk, bool down)
    {
        var ext = vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E or 0xA3 or 0xA5 or 0x5B or 0x5C or 0x6F;
        var i = new Native2.INPUT { type = 1, ki = new Native2.KEYBDINPUT { wVk = vk, dwFlags = (down ? 0u : 2u) | (ext ? 1u : 0u) } };
        Native2.SendInput(1, new[] { i }, Marshal.SizeOf<Native2.INPUT>());
    }
    static Dictionary<string, ushort>? _codes;
    /// <summary>The browser's KeyboardEvent.code back to a Windows virtual key (the reverse of KeyMap).</summary>
    static ushort VkOf(string code)
    {
        if (_codes == null)
        {
            var d = new Dictionary<string, ushort>();
            for (int vk = 1; vk < 0xFF; vk++)
            {
                var (c, _) = KeyMap.Map(vk, false, false);
                if (c != null && !d.ContainsKey(c)) d[c] = (ushort)vk;
            }
            d["NumpadEnter"] = 0x0D; d["ShiftRight"] = 0xA1; d["ControlRight"] = 0xA3; d["AltRight"] = 0xA5; d["MetaRight"] = 0x5C;
            _codes = d;
        }
        return _codes.TryGetValue(code, out var v) ? v : (ushort)0;
    }
}

/// <summary>Ends FFmpeg with the app, even if the app is killed.</summary>
static class Job
{
    static IntPtr _job;
    public static void Add(Process p)
    {
        try
        {
            if (_job == IntPtr.Zero)
            {
                _job = Native2.CreateJobObject(IntPtr.Zero, null);
                var info = new Native2.JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = new Native2.JOBOBJECT_BASIC_LIMIT_INFORMATION { LimitFlags = 0x2000 } };   // kill on close
                var len = Marshal.SizeOf(info); var ptr = Marshal.AllocHGlobal(len);
                Marshal.StructureToPtr(info, ptr, false); Native2.SetInformationJobObject(_job, 9, ptr, (uint)len); Marshal.FreeHGlobal(ptr);
            }
            Native2.AssignProcessToJobObject(_job, p.Handle);
        }
        catch { }
    }
}

static class Native2
{
    public const uint MOUSEEVENTF_MOVE = 0x1, MOUSEEVENTF_LEFTDOWN = 0x2, MOUSEEVENTF_LEFTUP = 0x4, MOUSEEVENTF_RIGHTDOWN = 0x8, MOUSEEVENTF_RIGHTUP = 0x10,
        MOUSEEVENTF_MIDDLEDOWN = 0x20, MOUSEEVENTF_MIDDLEUP = 0x40, MOUSEEVENTF_WHEEL = 0x800, MOUSEEVENTF_VIRTUALDESK = 0x4000, MOUSEEVENTF_ABSOLUTE = 0x8000;
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public int mouseData; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] public struct INPUT { [FieldOffset(0)] public int type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] public struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] public struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] public struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateJobObject(IntPtr a, string? n);
    [DllImport("kernel32.dll")] public static extern bool SetInformationJobObject(IntPtr j, int c, IntPtr info, uint len);
    [DllImport("kernel32.dll")] public static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
}
