using System.Runtime.InteropServices;
using System.Text.Json;

namespace Hipersign.RoomConnect;

/// <summary>
/// Hipersign Room Connect: makes a Hipersign Wall Pro meeting room's camera, microphone and speakers part of this
/// laptop's Teams, Zoom, Meet or Webex call. It hosts the room's /connect page, which receives the room camera and
/// microphone over WebRTC; this app turns the camera into "Hipersign Room Camera" (a Windows 11 virtual camera,
/// HipersignRoomCamera.dll) and sends the laptop's meeting sound (WASAPI loopback) to the room speakers.
/// </summary>
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var single = new Mutex(true, "Hipersign.RoomConnect.Single", out var first);
        if (!first) { MessageBox.Show(Lx.T("Hipersign Room Connect is already running (see the notification area)."), "Hipersign Room Connect"); return; }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}

/// <summary>Remembered rooms and the certificate each one showed the first time (trust on first use).</summary>
public class AppSettings
{
    public List<string> Recent { get; set; } = new();
    public Dictionary<string, string> Pins { get; set; } = new();
    public bool MuteLaptop { get; set; } = true;
    public bool SendSound { get; set; } = true;

    static string PathName => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hipersign", "RoomConnect", "settings.json");
    public static AppSettings Load() { try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(PathName)) ?? new(); } catch { return new(); } }
    public void Save() { try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PathName)!); File.WriteAllText(PathName, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); } catch { } }
}

/// <summary>The virtual camera lives as long as the handle from HipersignRoomCamera.dll (Windows 11 or later).</summary>
static class VirtualCamera
{
    [DllImport("HipersignRoomCamera.dll", ExactSpelling = true)] static extern int HrcCreateCamera(out IntPtr handle);
    [DllImport("HipersignRoomCamera.dll", ExactSpelling = true)] static extern int HrcRemoveCamera(IntPtr handle);
    static IntPtr _h;
    public static string? Problem { get; private set; }

    public static bool Start()
    {
        if (_h != IntPtr.Zero) return true;
        if (Environment.OSVersion.Version.Build < 22000) { Problem = Lx.T("The room camera needs Windows 11 (virtual cameras are not available on Windows 10)."); return false; }
        try
        {
            var hr = HrcCreateCamera(out _h);
            if (hr < 0) { Problem = hr == unchecked((int)0x80040154) ? Lx.T("The room camera is not installed. Reinstall Hipersign Room Connect.") : Lx.T("Windows did not add the room camera ({0}).", $"0x{hr:X8}"); _h = IntPtr.Zero; return false; }
            Problem = null; return true;
        }
        catch (DllNotFoundException) { Problem = Lx.T("HipersignRoomCamera.dll is missing. Reinstall Hipersign Room Connect."); return false; }
        catch (EntryPointNotFoundException) { Problem = Lx.T("Windows does not support virtual cameras here."); return false; }
    }
    public static void Stop() { if (_h != IntPtr.Zero) { try { HrcRemoveCamera(_h); } catch { } _h = IntPtr.Zero; } }
}
