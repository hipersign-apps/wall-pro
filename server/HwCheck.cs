using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 0.8 hardware check: in two minutes tells a customer whether their PC, or the controller they already own,
/// runs Wall Pro well, and what to change if not. Every line is ok / warn / fail with a plain-language fix.
/// </summary>
public static class HwCheck
{
    public record Item(string Area, string Result, string Detail, string? Fix = null);

    public static object Run(EngineLink link, Health health, Store store)
    {
        var items = new List<Item>();
        var h = health.Now;
        void Add(string area, string res, string detail, string? fix = null) => items.Add(new Item(area, res, detail, fix));

        // Processor and memory
        Add("Processor", h.Cores >= 8 ? "ok" : h.Cores >= 4 ? "warn" : "fail", $"{h.Cpu} ({h.Cores} threads)",
            h.Cores >= 8 ? null : "8 or more threads recommended for 8+ live sources; fewer works for slideshows and web pages.");
        Add("Memory", h.MemTotalGb >= 15.5 ? "ok" : h.MemTotalGb >= 7.5 ? "warn" : "fail", $"{h.MemTotalGb:0.#} GB",
            h.MemTotalGb >= 15.5 ? null : "16 GB recommended; each 4K stream uses about 300 MB.");
        var sys = h.Disks?.FirstOrDefault();
        if (sys != null) Add("Disk", sys.FreeGb >= 20 ? "ok" : "warn", $"{sys.Name} {sys.FreeGb:0} GB free",
            sys.FreeGb >= 20 ? null : "Keep 20 GB free for media, recordings and updates.");

        // Engine
        if (!link.Connected) { Add("Wall engine", "fail", "Not running", "Start the Hipersign Wall Pro service, or check the log in the data folder."); }
        else Add("Wall engine", "ok", $"Version {link.Version}, {link.Status?["fps"]} frames/s");

        // Graphics cards
        var outputs = 0; var hardwareGpus = 0;
        if (link.Adapters is JsonArray ads)
            foreach (var a in ads)
            {
                if (a == null) continue;
                var soft = (bool?)a["software"] ?? false; var vram = (int?)a["vramMb"] ?? 0; var outs = (int?)a["outputs"] ?? 0;
                var vendor = (int?)a["vendor"] ?? 0; var vname = vendor switch { 0x10DE => "NVIDIA", 0x1002 => "AMD", 0x8086 => "Intel", 0x1414 => "Microsoft", _ => $"vendor {vendor:X4}" };
                if (soft) continue;
                hardwareGpus++; outputs += outs;
                if (outs == 0 && ads.Any(x => x != null && ((int?)x["outputs"] ?? 0) > 0))
                { Add("Graphics card", "ok", $"{a["name"]} ({vname}), no displays connected: available for video decoding"); continue; }
                if (vendor == 0x1414) { Add("Graphics card", "fail", $"{a["name"]}: no graphics driver", "Install the graphics card's own driver (NVIDIA, AMD or Intel); Windows' basic driver cannot play video smoothly."); continue; }
                var res = vram >= 2000 ? "ok" : vram >= 900 || vendor == 0x8086 ? "warn" : "fail";
                Add("Graphics card", res, $"{a["name"]} ({vname}), {vram} MB, {outs} display(s), driver {a["driver"]}",
                    res == "ok" ? null : "A card with 2 GB or more of its own memory is recommended for 4K or many live windows.");
            }
        if (link.Connected && hardwareGpus == 0) Add("Graphics card", "fail", "No hardware graphics card found", "Install the graphics driver; the basic display driver cannot drive a wall.");
        if (link.Connected)
        {
            var need = store.Walls.Sum(w => w.Cols * w.Rows);
            Add("Displays", outputs >= need ? "ok" : "warn", $"{outputs} display output(s) connected, walls need {need}",
                outputs >= need ? null : "Connect every wall display, or set the wall size on the Displays page to what is connected.");
        }

        // Video decoding and capture
        var el = link.Elements as JsonObject;
        bool Has(string n) => el != null && ((bool?)el[n] ?? false);
        if (link.GStreamer != null && link.GStreamer != "ok" && el == null)
            Add("Video playback", "fail", link.GStreamer, "Run the installer again to repair the video components.");
        else if (el != null)
        {
            var hw = new[] { "nvh264dec", "d3d11h264dec", "qsvh264dec" }.Where(Has).ToList();
            Add("Video decoding", hw.Count > 0 ? "ok" : "warn", hw.Count > 0 ? "Hardware decoding: " + string.Join(", ", hw) : "Software decoding only",
                hw.Count > 0 ? null : "Update the graphics driver; without hardware decoding each camera stream costs much more processor time.");
            Add("H.265 cameras", Has("nvh265dec") || Has("d3d11h265dec") ? "ok" : "warn", Has("nvh265dec") || Has("d3d11h265dec") ? "Supported in hardware" : "Not in hardware",
                Has("nvh265dec") || Has("d3d11h265dec") ? null : "Set cameras to H.264, or use a card that decodes H.265.");
            Add("Network streams", Has("rtspsrc") ? "ok" : "fail", Has("rtspsrc") ? "RTSP" + (Has("srtsrc") ? ", SRT" : "") : "Missing", Has("rtspsrc") ? null : "Run the installer again to repair the video components.");
        }
        var devs = (link.Devices as JsonArray)?.Select(d => (string?)d?["name"]).Where(n => n != null).ToList() ?? new();
        if (devs.Count > 0)
        {
            var deck = devs.Count(n => n!.StartsWith("decklink:"));
            Add("Capture inputs", "ok", $"{devs.Count} input(s)" + (deck > 0 ? $", {deck} Blackmagic SDI" : "") + ": " + string.Join(", ", devs.Take(6)) + (devs.Count > 6 ? " …" : ""));
        }
        else if (link.Connected) Add("Capture inputs", "warn", "None found", "Fine without HDMI/SDI inputs. Otherwise install the capture card's driver (Magewell, Blackmagic Desktop Video, Datapath, Yuan, Epiphan, AVerMedia) and restart.");

        // 22 Dec 2026 (V-Server crash): one entry per capture channel, the Magewell driver, and the last engine crash.
        var dupes = store.Sources.Where(x => x.Type == SourceTypes.Hdmi && !string.IsNullOrWhiteSpace(x.Addr))
            .GroupBy(x => x.Addr!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList();
        if (dupes.Count > 0)
            Add("Capture input entries", "warn", $"{dupes.Sum(g => g.Count() - 1)} duplicate(s): " + string.Join("; ", dupes.Select(g => string.Join(", ", g.Select(x => x.Name)) + " on " + g.Key)),
                "Restart the control server to merge them, or delete the extra entries on the Sources page.");
        if (devs.Any(n => n!.Contains("Pro Capture", StringComparison.OrdinalIgnoreCase) || n!.Contains("Magewell", StringComparison.OrdinalIgnoreCase)))
        {
            var drv = MagewellDriver.Version;
            // 2 Jan 2027: not a warning while the version is still being read (it is read when the server starts now; it used
            // to be read only when this check was first opened, which then showed a warning for nothing).
            Add("Magewell driver", "ok", drv == null ? "Version not read yet" : "Pro Capture driver " + drv,
                "Use Magewell's newest Pro Capture driver and firmware (magewell.com → Download Center → Pro Capture). Recent drivers fix crashes, device loss and high processor use when cables are plugged in or out during capture.");
        }
        // 22 Dec 2026 (V-Server crash): GStreamer's plugins need the Microsoft C++ runtime 14.40 or newer. The engine loads its
        // own copy (engine\crt) when Windows' is older, but other programs on the PC still use the old one.
        if (OperatingSystem.IsWindows())
        {
            var rt = CppRuntime.System; var own = CppRuntime.Own;
            if (rt != null || own != null)
            {
                var old = rt == null || CppRuntime.Key(rt) < 14040;
                Add("Microsoft C++ runtime", old ? (own != null ? "warn" : "fail") : "ok",
                    $"Windows {rt ?? "none"}" + (own != null ? $"; the wall engine's own copy {own}" : ""),
                    old ? "Install the newest Microsoft Visual C++ Redistributable (x64): https://aka.ms/vc14/vc_redist.x64.exe" + (own != null ? " (the wall engine already uses its own copy, so the wall is safe)." : ". Until then the video and capture plugins crash the wall engine (0xC0000005 in MSVCP140.dll).") : null);
            }
        }
        if (Supervisor.LastCrash is JsonNode lc)
        {
            var what = (string?)lc["what"]; var mod = (string?)lc["module"];
            Add("Last wall engine stop", "warn", $"{lc["time"]}: {lc["code"]}" + (!string.IsNullOrEmpty(what) ? $", {what}" : !string.IsNullOrEmpty(mod) ? $" in {mod} at {lc["offset"]}" : ""),
                "The details and a memory dump are in the controller's data folder, crash\\engine-crash.json and engine-*.dmp: send them to Hipersign support.");
        }

        // Temperatures
        if (h.CpuTemp is double ct) Add("Processor temperature", ct < 85 ? "ok" : "warn", $"{ct:0} °C", ct < 85 ? null : "Check the fans and airflow.");
        foreach (var g in h.Gpus ?? new()) if (g.Temp is double gt) Add("Graphics temperature", gt < 85 ? "ok" : "warn", $"{g.Name} {gt:0} °C", gt < 85 ? null : "Check the fans and airflow.");

        var verdict = items.Any(i => i.Result == "fail") ? "fail" : items.Any(i => i.Result == "warn") ? "warn" : "ok";
        return new
        {
            verdict,
            summary = verdict switch
            {
                "ok" => "This PC runs Hipersign Pro Suite well.",
                "warn" => "This PC runs Hipersign Pro Suite; see the notes below for the best results.",
                _ => "Something needs fixing before this PC can drive a wall."
            },
            machine = h.Machine, os = h.Os, at = DateTime.UtcNow.ToString("o"), items
        };
    }
}

/// <summary>22 Dec 2026: the installed Magewell Pro Capture driver version (Windows), read in the background and cached.</summary>
public static class MagewellDriver
{
    static string? _v; static DateTime _at;
    public static string? Version
    {
        get
        {
            if (OperatingSystem.IsWindows() && DateTime.UtcNow - _at > TimeSpan.FromMinutes(10))
            {
                _at = DateTime.UtcNow;
                _ = Task.Run(() =>
                {
                    try
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                            "-NoProfile -NonInteractive -Command \"Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceName -like '*Pro Capture*' } | Select-Object -First 1 | ForEach-Object { $_.DriverVersion + ' (' + ([datetime]$_.DriverDate).ToString('yyyy-MM-dd') + ')' }\"")
                        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                        using var p = System.Diagnostics.Process.Start(psi);
                        if (p == null) return;
                        var o = p.StandardOutput.ReadToEnd().Trim();
                        if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return; }
                        if (o.Length > 0) _v = o.Split('\n')[0].Trim();
                    }
                    catch { }
                });
            }
            return _v;
        }
    }
}


/// <summary>22 Dec 2026: the Microsoft C++ runtime in Windows (System32\msvcp140.dll) and the wall engine's own copy.</summary>
public static class CppRuntime
{
    static string? Ver(string p) { try { return File.Exists(p) ? global::System.Diagnostics.FileVersionInfo.GetVersionInfo(p).FileVersion?.Split(' ')[0] : null; } catch { return null; } }
    public static string? System => OperatingSystem.IsWindows() ? Ver(Path.Combine(Environment.SystemDirectory, "msvcp140.dll")) : null;
    public static string? Own => Ver(Path.Combine(AppContext.BaseDirectory, "..", "engine", "crt", "msvcp140.dll"));
    public static int Key(string v) { var p = v.Split('.'); return (int.TryParse(p[0], out var a) ? a : 0) * 1000 + (p.Length > 1 && int.TryParse(p[1], out var b) ? b : 0); }
}
