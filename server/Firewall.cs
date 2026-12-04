using System.Diagnostics;
using System.Text;

namespace WallPro;

/// <summary>
/// Firewall repair, run by the helper service (LocalSystem) each time it starts: after installing, after every update and
/// at every boot. The installer's port rules (8080, 8443, 8090, 23, UDP 161) apply to every network type, but Windows adds
/// its own inbound BLOCK rules for a program when its "Windows Security Alert" is cancelled or answered for one network
/// type only, and a block rule beats any allow rule. Then other PCs cannot open the console or the share page although
/// the controller itself can (seen on 1 Dec 2026). So the helper removes inbound block rules that point at a program in
/// the Wall Pro folder, and makes sure the allow rules exist, are switched on and cover every profile.
/// </summary>
public static class Firewall
{
    static readonly (string Name, string Proto, string Port)[] PortRules =
    {
        ("Hipersign Wall Pro console", "TCP", "8080"),
        ("Hipersign Wall Pro sharing", "TCP", "8443"),
        ("Hipersign Wall Pro remote consoles", "TCP", "8090"),
        ("Hipersign Wall Pro Telnet", "TCP", "23"),
        ("Hipersign Wall Pro SNMP", "UDP", "161"),
        // 1.5 operator node: operator PCs send their screens to these ports (SRT over UDP, one port per sender source).
        ("Hipersign Wall Pro operator screens", "UDP", $"{Operators.SenderPortBase}-{Operators.SenderPortBase + Operators.SenderPorts - 1}"),
        ("Hipersign Wall Pro display nodes", "UDP", $"{Nodes.PortBase}-{Nodes.PortBase + Nodes.Ports - 1}"),
    };

    static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    /// <summary>The PowerShell script (also used by tests to check it is well formed).</summary>
    public static string Script(string appDir)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
        sb.AppendLine($"$app = {Q(appDir.TrimEnd('\\', '/'))}");
        sb.AppendLine("$removed = 0");
        sb.AppendLine("foreach ($r in Get-NetFirewallRule -Direction Inbound -Action Block) {");
        sb.AppendLine("  $p = ($r | Get-NetFirewallApplicationFilter).Program");
        sb.AppendLine("  if (-not $p -or $p -eq 'Any') { continue }");
        sb.AppendLine("  $p = [Environment]::ExpandEnvironmentVariables($p)");
        sb.AppendLine("  if ($p.StartsWith($app + '\\', [StringComparison]::OrdinalIgnoreCase)) { Remove-NetFirewallRule -Name $r.Name; $removed++; \"removed block rule '$($r.DisplayName)' for $p\" }");
        sb.AppendLine("}");
        foreach (var (name, proto, port) in PortRules)
        {
            sb.AppendLine($"$x = Get-NetFirewallRule -DisplayName {Q(name)}");
            sb.AppendLine($"if ($x) {{ $x | Set-NetFirewallRule -Enabled True -Profile Any -Action Allow }} else {{ New-NetFirewallRule -DisplayName {Q(name)} -Direction Inbound -Action Allow -Protocol {proto} -LocalPort {port} -Profile Any | Out-Null; \"added {name}\" }}");
        }
        var server = Path.Combine(appDir, "server", "WallPro.Server.exe");
        sb.AppendLine($"$n = 'Hipersign Wall Pro control server'; $x = Get-NetFirewallRule -DisplayName $n");
        sb.AppendLine($"if ($x) {{ $x | Set-NetFirewallRule -Enabled True -Profile Any -Action Allow }} else {{ New-NetFirewallRule -DisplayName $n -Direction Inbound -Action Allow -Program {Q(server)} -Profile Any | Out-Null; \"added $n\" }}");
        sb.AppendLine("\"firewall checked, $removed block rule(s) removed\"");
        return sb.ToString();
    }

    /// <summary>Runs the repair in the background (Windows only); writes what it did to the helper log.</summary>
    public static void RepairInBackground(Action<string> log)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("WALLPRO_NO_FIREWALL") == "1") return;
        _ = Task.Run(() =>
        {
            try
            {
                var ps1 = Path.Combine(Path.GetTempPath(), "wallpro-firewall.ps1");
                File.WriteAllText(ps1, Script(Updates.AppDir), new UTF8Encoding(true));
                var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{ps1}\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using var p = Process.Start(psi)!;
                var outTask = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(120_000)) { try { p.Kill(true); } catch { } log("Firewall check took too long and was stopped"); return; }
                foreach (var line in outTask.Result.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) log("Firewall: " + line);
                try { File.Delete(ps1); } catch { }
            }
            catch (Exception e) { log("Firewall check failed: " + e.Message); }
        });
    }
}
