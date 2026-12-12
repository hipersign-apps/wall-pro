using System.Diagnostics;

namespace WallPro;

/// <summary>
/// 12 Dec 2026 (Sign Pro phase 2b): PowerPoint (and Word, LibreOffice Impress) files become PDFs on upload, which every
/// player already shows page by page. Uses LibreOffice when it is installed on the controller (free; works in a service),
/// otherwise Microsoft PowerPoint if it is installed (through PowerShell). Without either, the upload says how to help.
/// </summary>
public static class Office
{
    public static readonly string[] Exts = { ".pptx", ".ppt", ".ppsx", ".pps", ".odp", ".key", ".docx", ".doc", ".odt" };
    static readonly SemaphoreSlim One = new(1, 1);   // LibreOffice runs one conversion at a time per profile

    public static string? LibreOffice()
    {
        var env = Environment.GetEnvironmentVariable("WALLPRO_SOFFICE"); if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
        var c = OperatingSystem.IsWindows()
            ? new[] { Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\LibreOffice\program\soffice.exe"), Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\LibreOffice\program\soffice.exe") }
            : new[] { "/usr/bin/soffice", "/usr/lib/libreoffice/program/soffice", "/opt/libreoffice/program/soffice", "/Applications/LibreOffice.app/Contents/MacOS/soffice" };
        return c.FirstOrDefault(File.Exists);
    }
    static bool PowerPointThere() => OperatingSystem.IsWindows() && Type.GetTypeFromProgID("PowerPoint.Application") != null;
    public static string Available() => LibreOffice() != null ? "LibreOffice" : PowerPointThere() ? "PowerPoint" : "";

    /// <summary>Converts the file to a PDF next to it; returns the PDF's path, or throws with a reason a person can act on.</summary>
    public static async Task<string> ToPdf(string file, CancellationToken ct = default)
    {
        var dir = Path.Combine(Path.GetTempPath(), "hs-office-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var lo = LibreOffice();
            if (lo != null)
            {
                await One.WaitAsync(ct);
                try
                {
                    var profile = new Uri(Path.Combine(Path.GetTempPath(), "hs-lo-profile")).AbsoluteUri;
                    var psi = new ProcessStartInfo(lo) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
                    foreach (var a in new[] { "-env:UserInstallation=" + profile, "--headless", "--norestore", "--convert-to", "pdf", "--outdir", dir, file }) psi.ArgumentList.Add(a);
                    using var p = Process.Start(psi)!;
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromMinutes(3));
                    try { await p.WaitForExitAsync(cts.Token); } catch (OperationCanceledException) { try { p.Kill(true); } catch { } throw new Exception("The presentation took too long to convert (over 3 minutes)."); }
                }
                finally { One.Release(); }
            }
            else if (PowerPointThere())
            {
                var pdf0 = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + ".pdf");
                var ps = "$ErrorActionPreference='Stop'; $a = New-Object -ComObject PowerPoint.Application; " +
                         $"$p = $a.Presentations.Open('{file.Replace("'", "''")}', $true, $false, $false); $p.SaveAs('{pdf0.Replace("'", "''")}', 32); $p.Close(); $a.Quit()";
                var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command", ps }) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi)!;
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromMinutes(3));
                try { await p.WaitForExitAsync(cts.Token); } catch (OperationCanceledException) { try { p.Kill(true); } catch { } throw new Exception("PowerPoint took too long to save the presentation as PDF."); }
            }
            else throw new Exception("To upload PowerPoint files, install LibreOffice (free, libreoffice.org) on this controller, or save the presentation as PDF in PowerPoint (File → Export → PDF) and upload that.");
            var pdf = Directory.GetFiles(dir, "*.pdf").FirstOrDefault();
            if (pdf == null || new FileInfo(pdf).Length == 0) throw new Exception("The presentation could not be converted. Save it as PDF in PowerPoint (File → Export → PDF) and upload that.");
            var keep = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"); File.Move(pdf, keep);
            return keep;
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
