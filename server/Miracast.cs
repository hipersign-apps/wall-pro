using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// Miracast for meeting rooms: Android phones (Samsung Smart View, "Cast"/"Screen mirroring") and Windows laptops
/// (Win+K) project to the controller. Windows already contains a Miracast receiver, the "Wireless Display" app
/// (an optional Windows feature). Only packaged Store apps may play a Miracast stream themselves, so Wall Pro keeps
/// that app open behind the wall and the engine captures its window as the built-in "Miracast" source (r-miracast,
/// engine/src/miracast.cpp), which also reports who is connected. Miracast needs Wi-Fi Direct: a Wi-Fi card.
/// </summary>
public class Miracast : BackgroundService
{
    readonly Store _store;
    readonly Room _room;
    readonly ILogger<Miracast> _log;
    readonly object _lock = new();
    string _state = "off", _detail = "", _wifi = "", _appName = "", _appId = "";
    bool _kick;
    DateTime _lastLaunch = DateTime.MinValue, _lastProbe = DateTime.MinValue;

    public Miracast(Store store, Room room, ILogger<Miracast> log)
    {
        _store = store; _room = room; _log = log;
        room.KickMiracast = () => { lock (_lock) _kick = true; };
    }

    public static bool Supported => OperatingSystem.IsWindows();
    /// <summary>The name phones see: Windows' own device name.</summary>
    public static string DeviceName => Environment.MachineName;

    public object Status() { lock (_lock) return new { state = _state, detail = _detail, wifi = _wifi, app = _appName, device = DeviceName }; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!Supported) { Set("missing", "Miracast needs Windows."); return; }
        await Task.Delay(TimeSpan.FromSeconds(8), ct).ContinueWith(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try { await Tick(); } catch (Exception e) { _log.LogWarning(e, "Miracast"); Set("error", e.Message); }
            await Task.Delay(TimeSpan.FromSeconds(3), ct).ContinueWith(_ => { });
        }
    }

    async Task Tick()
    {
        var on = _store.Settings.RoomMiracast;
        // What this PC can do: looked up at start, then every 10 minutes (the feature may be installed meanwhile).
        if (DateTime.UtcNow - _lastProbe > TimeSpan.FromMinutes(10) || (on && _appId.Length == 0 && DateTime.UtcNow - _lastProbe > TimeSpan.FromSeconds(60)))
        {
            _lastProbe = DateTime.UtcNow;
            await Probe();
        }
        if (on && Licence.Instance?.ShareOn() == false) { Set("off", Licence.Instance?.ShareOffText() ?? Licence.ShareOffMessage); return; }   // 10 Dec 2026: an add-on to Video Wall
        if (!on) { Set("off", "Miracast is switched off for this room."); return; }
        if (_appId.Length == 0) { Set("missing", "The Windows \"Wireless Display\" feature is not installed. Run the Wall Pro installer again and tick Miracast, or add it in Settings → System → Optional features (needs internet)."); return; }

        var src = _store.Sources.FirstOrDefault(x => x.Id == "r-miracast");
        var title = _appName.Length > 0 ? _appName : "Wireless Display";
        if (src != null && src.Addr != title) { src.Addr = title; _store.SaveSource(src); }   // the engine looks for this window title

        bool kick; lock (_lock) { kick = _kick; _kick = false; }
        if (kick) { CloseApp(title); _lastLaunch = DateTime.MinValue; await Task.Delay(1500); }

        if (!AppWindowOpen(title))
        {
            if (DateTime.UtcNow - _lastLaunch > TimeSpan.FromSeconds(30))
            {
                _lastLaunch = DateTime.UtcNow;
                _log.LogInformation("Starting the Wireless Display app ({AppId})", _appId);
                Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{_appId}") { UseShellExecute = false });
            }
            Set("starting", "Starting the Wireless Display app…");
            return;
        }
        var wifiNote = _wifi.Length > 0 && _wifi.StartsWith("No") ? " Warning: " + _wifi : "";
        var engineSays = src?.Fmt ?? "";
        Set(src?.State == "unsupported" ? "error" : "running",
            (src?.State == "unsupported" ? engineSays : $"Ready: Android phones and Windows laptops can project to \"{DeviceName}\".") + wifiNote);
    }

    /// <summary>Finds the Wireless Display app (Start menu entry) and whether the Wi-Fi card can do Miracast.</summary>
    async Task Probe()
    {
        var apps = await Run("powershell.exe", "-NoProfile -NonInteractive -Command \"Get-StartApps | Where-Object { $_.AppID -like '*MiracastView*' -or $_.AppID -like '*PPIProjection*' -or $_.Name -in @('Wireless Display','Connect') } | Select-Object -First 1 Name,AppID | ConvertTo-Json -Compress\"");
        try
        {
            if (apps.Trim().StartsWith("{"))
            {
                using var d = JsonDocument.Parse(apps.Trim());
                _appName = d.RootElement.GetProperty("Name").GetString() ?? "";
                _appId = d.RootElement.GetProperty("AppID").GetString() ?? "";
            }
            else { _appName = ""; _appId = ""; }
        }
        catch { _appName = ""; _appId = ""; }
        // "Wireless Display Supported : Yes (Graphics Driver: Yes, Wi-Fi Driver: Yes)"
        var drivers = await Run("netsh.exe", "wlan show drivers");
        var line = drivers.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("Wireless Display Supported", StringComparison.OrdinalIgnoreCase));
        _wifi = line == null
            ? (drivers.Contains("no wireless interface", StringComparison.OrdinalIgnoreCase) || drivers.Contains("not running", StringComparison.OrdinalIgnoreCase)
                ? "No Wi-Fi card found: Miracast needs Wi-Fi (Wi-Fi Direct)." : "")
            : line[(line.IndexOf(':') + 1)..].Trim().StartsWith("Yes", StringComparison.OrdinalIgnoreCase) ? "Wi-Fi supports Miracast." : "No: this Wi-Fi card does not support Miracast (" + line + ").";
        _log.LogInformation("Miracast probe: app {App} ({Id}); {Wifi}", _appName, _appId, _wifi);
    }

    static async Task<string> Run(string exe, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 })!;
            var outTask = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(30000)) { try { p.Kill(true); } catch { } return ""; }
            return await outTask;
        }
        catch { return ""; }
    }

    // ---------- the app's window ----------
    delegate bool EnumProc(IntPtr h, IntPtr lp);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lp);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    static IntPtr FindApp(string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            var cls = new StringBuilder(64); GetClassName(h, cls, 64);
            if (cls.ToString() != "ApplicationFrameWindow") return true;
            var t = new StringBuilder(256); GetWindowText(h, t, 256);
            if (!string.Equals(t.ToString(), title, StringComparison.OrdinalIgnoreCase)) return true;
            found = h; return false;
        }, IntPtr.Zero);
        return found;
    }

    static bool AppWindowOpen(string title) => FindApp(title) != IntPtr.Zero;

    /// <summary>Ends the projection by closing the app's own process (not the frame host it is shown in).</summary>
    void CloseApp(string title)
    {
        var frame = FindApp(title);
        if (frame == IntPtr.Zero) return;
        var core = FindWindowEx(frame, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
        if (core == IntPtr.Zero) return;
        GetWindowThreadProcessId(core, out var pid);
        try { Process.GetProcessById((int)pid).Kill(); _log.LogInformation("Closed the Wireless Display app to end the projection"); } catch { }
    }

    void Set(string state, string detail)
    {
        bool changed;
        lock (_lock) { changed = _state != state || _detail != detail; _state = state; _detail = detail; }
        if (changed) _store.Touch("room");
    }
}
