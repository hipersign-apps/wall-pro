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
