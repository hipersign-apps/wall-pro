using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 22 Dec 2026: the support log. One plain-text file a day in the data folder (logs\support-YYYY-MM-DD.log) that tells,
/// in order, everything support needs to find a problem on a V-Server that cannot be reached: each start with the
/// version and the hardware, engine starts, stops and crashes with their reason, inputs losing and getting their signal,
/// displays, driver and BIOS changes, a health line every 5 minutes (processor, memory, graphics, temperatures, frames),
/// Windows events that explain crashes (unexpected restarts, blue screens, display driver resets, hardware errors, disk
/// errors), updates, and every entry of the event log (who did what). Kept 90 days and at most 200 MB. The keeper writes
/// into the same file, so the lines go on even when the server is down.
/// Line: 2026-12-22 08:55:01 +04:00 WARN  ENGINE   Wall engine stopped (exit code 0xC0000005 access violation)
/// </summary>
public static class SupportLog
{
    static readonly object Mu = new();
    static string? _dir;
    static DateTime _pruned;
    public static string Dir
    {
        get
        {
            if (_dir != null) return _dir;
            var d = Environment.GetEnvironmentVariable("WALLPRO_DATA");
            if (string.IsNullOrWhiteSpace(d)) d = Keeper.DataDir;
            return _dir = Path.Combine(d, "logs");
        }
    }
    public static void Init(string dataDir) { _dir = Path.Combine(dataDir, "logs"); try { Directory.CreateDirectory(_dir); } catch { } }
    public static string FileFor(DateTime day) => Path.Combine(Dir, $"support-{day:yyyy-MM-dd}.log");

    public static void Write(string cat, string level, string text)
    {
        var now = DateTimeOffset.Now;
        var lvl = level.ToUpperInvariant() switch { "WARNING" or "WARN" => "WARN", "ERROR" or "FAIL" or "FAILED" => "ERROR", _ => "INFO" };
        var line = $"{now:yyyy-MM-dd HH:mm:ss} {now:zzz} {lvl,-5} {cat.ToUpperInvariant(),-8} {text.Replace("\r", " ").Replace("\n", " | ")}";
        lock (Mu)
        {
            try { Directory.CreateDirectory(Dir); File.AppendAllText(FileFor(now.Date), line + "\r\n", new UTF8Encoding(false)); } catch { }
            if (DateTime.UtcNow - _pruned > TimeSpan.FromHours(6)) { _pruned = DateTime.UtcNow; Prune(); }
        }
    }

    /// <summary>Keep 90 days and at most 200 MB (the oldest days go first).</summary>
    static void Prune()
    {
        try
        {
            var files = Directory.GetFiles(Dir, "support-*.log").Select(f => new FileInfo(f)).OrderByDescending(f => f.Name).ToList();
            long total = 0;
            foreach (var f in files)
            {
                total += f.Length;
                if (f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-90) || total > 200L * 1024 * 1024) try { f.Delete(); } catch { }
            }
        }
        catch { }
    }

    public static IEnumerable<string> Files(int days) =>
        Directory.Exists(Dir) ? Directory.GetFiles(Dir, "support-*.log").OrderByDescending(f => f).Take(days) : Enumerable.Empty<string>();

    /// <summary>The newest lines (for the console's Support page).</summary>
    public static List<string> Tail(int lines, string? filter = null)
    {
        var res = new List<string>();
        foreach (var f in Files(14))
        {
            string[] all; try { using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var r = new StreamReader(fs); all = r.ReadToEnd().Split('\n'); } catch { continue; }
            for (var i = all.Length - 1; i >= 0 && res.Count < lines; i--)
            {
                var l = all[i].TrimEnd('\r'); if (l.Length == 0) continue;
                if (filter != null && l.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                res.Add(l);
            }
            if (res.Count >= lines) break;
        }
        res.Reverse(); return res;
    }
}

/// <summary>
/// 22 Dec 2026: what this PC is made of (support\machine-info.ps1): the PC, motherboard, BIOS, processor and its
/// microcode, memory, graphics and capture cards with driver versions, network, disks and displays. Read at start and
/// once a day, kept in support\machine.json; a change of driver or BIOS goes into the support log. Compared with the
/// version list shipped in each update (support\versions.json) to say what is old and where the newer one is.
/// </summary>
public class MachineInfo : BackgroundService
{
    readonly Store _store;
    readonly ILogger<MachineInfo> _log;
    public JsonObject? Now { get; private set; }
    public DateTime? At { get; private set; }
    readonly SemaphoreSlim _busy = new(1, 1);
    public MachineInfo(Store store, ILogger<MachineInfo> log) { _store = store; _log = log; }

    string Folder => Path.Combine(_store.DataDir, "support");
    string SavedPath => Path.Combine(Folder, "machine.json");
    public static string ScriptDir => Path.Combine(AppContext.BaseDirectory, "support");

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try { if (File.Exists(SavedPath)) { Now = JsonNode.Parse(await File.ReadAllTextAsync(SavedPath, ct)) as JsonObject; At = File.GetLastWriteTimeUtc(SavedPath); } } catch { }
        try { await Task.Delay(TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("WALLPRO_MACHINE_FAKE") != null ? 1 : 45), ct); } catch { return; }
        if (OperatingSystem.IsWindows()) try { StartMenuShortcut(); } catch { }
        var first = true;
        while (!ct.IsCancellationRequested)
        {
            try { await Collect(false, first, ct); } catch (Exception e) { _log.LogWarning("Machine information: {Msg}", e.Message); }
            first = false;
            try { await Task.Delay(TimeSpan.FromHours(24), ct); } catch { return; }
        }
    }

    /// <summary>Runs the script (with Windows events if asked), saves the result and logs what changed.</summary>
    public async Task<JsonObject?> Collect(bool events, bool startLine, CancellationToken ct = default)
    {
        await _busy.WaitAsync(ct);
        try
        {
            var json = await RunScript(events, ct);
            if (json == null) return Now;
            var prev = Now;
            Directory.CreateDirectory(Folder);
            var keep = (JsonObject)json.DeepClone(); keep.Remove("events");
            await File.WriteAllTextAsync(SavedPath, keep.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), ct);
            Now = keep; At = DateTime.UtcNow;
            if (startLine) SupportLog.Write("MACHINE", "INFO", Summary(keep));
            foreach (var ch in Changes(prev, keep))
            { SupportLog.Write("HW", "WARN", ch); _store.Log(Actor.System, "System", ch, "Warning"); }
            foreach (var f in VersionCheck.Run(keep).Where(f => f.Status is "update" or "fail" or "warn"))
                if (startLine) SupportLog.Write("VERSION", f.Status == "fail" ? "ERROR" : "WARN", $"{f.Area} {f.Item}: {f.Current} — {f.Advice}");
            return json;
        }
        finally { _busy.Release(); }
    }

    /// <summary>PCs updated with a .wpu never ran the new installer: add "Hipersign Support Pack" to the Start menu.</summary>
    static void StartMenuShortcut()
    {
        var pack = Path.Combine(ScriptDir, "support-pack.ps1"); if (!File.Exists(pack)) return;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Hipersign");
        var lnk = Path.Combine(dir, "Hipersign Support Pack.lnk");
        if (File.Exists(lnk) || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Hipersign Wall Pro", "Hipersign Support Pack.lnk"))) return;
        Directory.CreateDirectory(dir);
        var ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        string Q(string x) => x.Replace("'", "''");
        var cmd = $"$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{Q(lnk)}'); $s.TargetPath='{Q(ps)}'; $s.Arguments='-NoProfile -ExecutionPolicy Bypass -File \"{Q(pack)}\"'; $s.WorkingDirectory='{Q(ScriptDir)}'; $s.IconLocation='shell32.dll,23'; $s.Save()";
        var enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(cmd));   // no quoting problems with paths
        using var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + enc) { UseShellExecute = false, CreateNoWindow = true });
        p?.WaitForExit(20000);
    }

    async Task<JsonObject?> RunScript(bool events, CancellationToken ct)
    {
        var fake = Environment.GetEnvironmentVariable("WALLPRO_MACHINE_FAKE");
        if (!string.IsNullOrEmpty(fake)) return File.Exists(fake) ? JsonNode.Parse(await File.ReadAllTextAsync(fake, ct)) as JsonObject : null;
        if (!OperatingSystem.IsWindows()) return null;
        var ps1 = Path.Combine(ScriptDir, "machine-info.ps1");
        if (!File.Exists(ps1)) return null;
        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{ps1}\"" + (events ? " -Events -Days 14" : ""))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        using var p = Process.Start(psi); if (p == null) return null;
        var outTask = p.StandardOutput.ReadToEndAsync(ct);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(events ? 180 : 90));
        try { await p.WaitForExitAsync(cts.Token); } catch { try { p.Kill(true); } catch { } return null; }
        var text = await outTask;
        var i = text.IndexOf('{'); if (i < 0) return null;
        return JsonNode.Parse(text[i..]) as JsonObject;
    }

    static string S(JsonNode? n) => n?.ToString() ?? "";
    public static string Summary(JsonObject m)
    {
        var gpu = (m["graphics"] as JsonArray)?.Select(g => $"{S(g?["name"])} {S(g?["driver"])}").Where(x => x.Trim().Length > 0) ?? Enumerable.Empty<string>();
        var cap = (m["capture"] as JsonArray)?.Select(g => $"{S(g?["name"])} {S(g?["driver"])}").Distinct().Take(6) ?? Enumerable.Empty<string>();
        var cpu = (m["processor"] as JsonArray)?.FirstOrDefault();
        return $"PC {S(m["computer"]?["maker"])} {S(m["computer"]?["model"])}; board {S(m["motherboard"]?["maker"])} {S(m["motherboard"]?["model"])}; " +
               $"BIOS {S(m["bios"]?["version"])} ({S(m["bios"]?["date"])}); CPU {S(cpu?["name"])} microcode {S(cpu?["microcode"])}; " +
               $"memory {S(m["computer"]?["memoryGb"])} GB; Windows {S(m["computer"]?["windows"])} {S(m["computer"]?["build"])}; " +
               $"graphics {string.Join(", ", gpu)}; capture {string.Join(", ", cap)}";
    }

    /// <summary>Driver, BIOS and hardware changes between two readings, in plain words.</summary>
    public static List<string> Changes(JsonObject? a, JsonObject b)
    {
        var res = new List<string>();
        if (a == null) return res;
        void One(string what, string? x, string? y) { if (!string.IsNullOrEmpty(x) && x != y) res.Add($"{what} changed from {x} to {(string.IsNullOrEmpty(y) ? "(none)" : y)}"); }
        One("BIOS version", S(a["bios"]?["version"]), S(b["bios"]?["version"]));
        One("Processor microcode", S((a["processor"] as JsonArray)?.FirstOrDefault()?["microcode"]), S((b["processor"] as JsonArray)?.FirstOrDefault()?["microcode"]));
        One("Motherboard", S(a["motherboard"]?["model"]), S(b["motherboard"]?["model"]));
        One("Windows build", S(a["computer"]?["build"]), S(b["computer"]?["build"]));
        void Devices(string key, string label)
        {
            var x = (a[key] as JsonArray)?.Where(d => d != null).GroupBy(d => S(d!["name"])).ToDictionary(g => g.Key, g => S(g.First()!["driver"])) ?? new();
            var y = (b[key] as JsonArray)?.Where(d => d != null).GroupBy(d => S(d!["name"])).ToDictionary(g => g.Key, g => S(g.First()!["driver"])) ?? new();
            foreach (var (n, v) in x) if (!y.ContainsKey(n)) res.Add($"{label} {n} is no longer found"); else if (y[n] != v) res.Add($"{label} driver for {n} changed from {v} to {y[n]}");
            foreach (var n in y.Keys.Where(n => !x.ContainsKey(n))) res.Add($"{label} {n} was added (driver {y[n]})");
        }
        Devices("graphics", "Graphics card"); Devices("capture", "Capture device");
        var ma = (a["memory"] as JsonArray)?.Sum(m => (double?)m?["gb"] ?? 0) ?? 0; var mb = (b["memory"] as JsonArray)?.Sum(m => (double?)m?["gb"] ?? 0) ?? 0;
        if (ma > 0 && Math.Abs(ma - mb) > 0.5) res.Add($"Installed memory changed from {ma:0.#} GB to {mb:0.#} GB");
        return res;
    }
}

/// <summary>22 Dec 2026: compares the machine information with support\versions.json.</summary>
public static class VersionCheck
{
    public record Finding(string Area, string Item, string Current, string? Latest, string Status, string Advice, string? Url);

    static JsonObject? _cat;
    public static JsonObject Catalogue
    {
        get
        {
            if (_cat != null) return _cat;
            var p = Path.Combine(MachineInfo.ScriptDir, "versions.json");
            try { _cat = JsonNode.Parse(File.ReadAllText(p)) as JsonObject; } catch { }
            return _cat ??= new JsonObject();
        }
    }

    static string S(JsonNode? n) => n?.ToString() ?? "";
    /// <summary>Windows driver version to the maker's number: NVIDIA 32.0.16.2147 is 621.47.</summary>
    public static string Friendly(string ver, string? format)
    {
        if (format != "nvidia") return ver;
        var digits = ver.Replace(".", "");
        if (digits.Length < 5 || !ver.Contains('.')) return ver;
        var last5 = digits[^5..];
        return $"{int.Parse(last5[..3])}.{last5[3..]}";
    }
    /// <summary>-1 if a &lt; b, 0, 1. Dotted numbers; hex like 0x12F.</summary>
    public static int Compare(string a, string b)
    {
        if (a.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && b.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(a[2..], NumberStyles.HexNumber, null, out var ha) && long.TryParse(b[2..], NumberStyles.HexNumber, null, out var hb)) return ha.CompareTo(hb);
        var x = Regex.Matches(a, @"\d+").Select(m => long.Parse(m.Value)).ToArray(); var y = Regex.Matches(b, @"\d+").Select(m => long.Parse(m.Value)).ToArray();
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++) { var c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0); if (c != 0) return c; }
        return 0;
    }
    static int? AgeMonths(string? date, DateTime now) =>
        DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? (now.Year - d.Year) * 12 + now.Month - d.Month : null;

    static JsonNode? BoardOf(JsonObject m, JsonObject cat)
    {
        var maker = S(m["motherboard"]?["maker"]); var model = S(m["motherboard"]?["model"]);
        return (cat["boards"] as JsonArray)?.FirstOrDefault(b => b != null && string.Equals(S(b["model"]), model, StringComparison.OrdinalIgnoreCase)
            && (S(b["maker"]).Length == 0 || maker.Contains(S(b["maker"]), StringComparison.OrdinalIgnoreCase)));
    }

    public static List<Finding> Run(JsonObject m, DateTime? today = null)
    {
        var now = today ?? DateTime.Now; var cat = Catalogue; var res = new List<Finding>();
        // Drivers: graphics and capture
        foreach (var kind in new[] { "graphics", "capture" })
        {
            var seen = new HashSet<string>();
            foreach (var d in (m[kind] as JsonArray ?? new JsonArray()).Where(d => d != null))
            {
                var name = S(d!["name"]); var ver = S(d["driver"]); var inf = S(d["inf"]); var date = S(d["driverDate"]);
                if (!seen.Add(name + "|" + ver)) continue;
                var rule = (cat["drivers"] as JsonArray)?.FirstOrDefault(r => r != null && S(r["match"]?["kind"]) == kind &&
                    (Regex.IsMatch(name, S(r["match"]?["name"]) is { Length: > 0 } rn ? rn : "^$", RegexOptions.IgnoreCase) ||
                     (S(r["match"]?["inf"]) is { Length: > 0 } ri && Regex.IsMatch(inf, ri, RegexOptions.IgnoreCase))));
                var area = kind == "graphics" ? "Graphics card" : "Capture card";
                if (rule == null) { if (kind == "graphics") res.Add(new(area, name, ver, null, "info", "Not in the Hipersign version list: check the maker's site for a newer driver.", null)); continue; }
                var fmt = S(rule["format"]); var cur = Friendly(ver, fmt); var latest = S(rule["latest"]); var url = S(rule["url"]);
                var why = S(rule["why"]); var also = S(rule["also"]);
                if (S(rule["status"]) == "fail") { res.Add(new(area, name, cur, null, "fail", $"{why} {also}".Trim(), url)); continue; }
                if (latest.Length > 0 && ver.Length > 0)
                {
                    var c = Compare(cur, latest);
                    res.Add(c < 0 ? new(area, name, cur, latest, "update", $"Driver {latest} ({S(rule["date"])}) is newer: download it from {url}. {why} {also}".Trim(), url)
                                  : new(area, name, cur, latest, "ok", c > 0 ? "Newer than the Hipersign version list." : "The newest known driver." + (also.Length > 0 ? " " + also : ""), url));
                }
                else if ((int?)rule["maxAgeMonths"] is int max && AgeMonths(date, now) is int age && age > max)
                    res.Add(new(area, name, cur, null, "update", $"The driver is from {date} ({age} months old). {why} Download the newest from {url}.".Trim(), url));
                else res.Add(new(area, name, cur, null, "ok", $"{why} {also}".Trim(), url));
            }
        }
        // Processor microcode (Intel 13th / 14th gen)
        var cpu = (m["processor"] as JsonArray)?.FirstOrDefault();
        if (cpu != null)
        {
            var cname = S(cpu["name"]); var mc = S(cpu["microcode"]); if (mc is "0x0" or "0x00") mc = "";
            foreach (var r in (cat["processors"] as JsonArray ?? new JsonArray()).Where(r => r != null && Regex.IsMatch(cname, S(r!["match"]), RegexOptions.IgnoreCase)))
            {
                var min = S(r!["minMicrocode"]);
                var bm = BoardOf(m, cat); var from = bm?["microcodeFrom"];
                var biosHas = from != null && S(m["bios"]?["version"]).Length > 0 && Compare(S(m["bios"]?["version"]), S(from["bios"])) >= 0 && Compare(S(from["microcode"]), min) >= 0;
                if (mc.Length == 0 && biosHas) res.Add(new("Processor", cname, $"BIOS {S(m["bios"]?["version"])}", min, "ok", $"BIOS {S(from!["bios"])} and newer for this board carry microcode {S(from["microcode"])}: Intel's fix for 13th/14th gen instability. Keep 'Intel Default Settings' in the BIOS.", S(r["url"])));
                else if (mc.Length == 0) res.Add(new("Processor", cname, "microcode unknown", min, "warn", $"{S(r["why"])} Could not read the microcode: check the BIOS has {min} or newer. {S(r["also"])}", S(r["url"])));
                else if (Compare(mc, min) < 0) res.Add(new("Processor", cname, "microcode " + mc, min, "fail", $"{S(r["why"])} This PC has {mc}. {S(r["also"])}", S(r["url"])));
                else res.Add(new("Processor", cname, "microcode " + mc, min, "ok", "Has Intel's fix for 13th/14th gen instability. Keep 'Intel Default Settings' in the BIOS.", S(r["url"])));
            }
        }
        // BIOS: a known board's newest version, otherwise its age
        var bmaker = S(m["motherboard"]?["maker"]); var bmodel = S(m["motherboard"]?["model"]); var bver = S(m["bios"]?["version"]); var bdate = S(m["bios"]?["date"]);
        if (bver.Length > 0)
        {
            var board = BoardOf(m, cat);
            var item = $"{bmaker} {bmodel}".Trim();
            if (board != null)
                res.Add(Compare(bver, S(board["latest"])) < 0
                    ? new("BIOS", item, $"{bver} ({bdate})", S(board["latest"]), "update", $"BIOS {S(board["latest"])} ({S(board["date"])}) is newer: download it from {S(board["url"])}. {S(board["note"])}".Trim(), S(board["url"]))
                    : new("BIOS", item, $"{bver} ({bdate})", S(board["latest"]), "ok", "The newest known BIOS.", S(board["url"])));
            else
            {
                var max = (int?)cat["bios"]?["maxAgeMonths"] ?? 24; var age = AgeMonths(bdate, now);
                res.Add(age is int a && a > max
                    ? new("BIOS", item, $"{bver} ({bdate})", null, "update", $"The BIOS is {a} months old. Look for a newer one on the motherboard maker's support page for {item}: new BIOS versions fix stability with PCIe capture cards and processors.", null)
                    : new("BIOS", item, $"{bver} ({bdate})", null, "info", $"Not in the Hipersign version list: check the support page for {item} for a newer BIOS.", null));
            }
        }
        // Windows, disks, devices with a problem, time service
        var build = S(m["computer"]?["build"]);
        if (build.Length > 0 && (int?)cat["windows"]?["minBuild"] is int mb && int.TryParse(build.Split('.')[0], out var b0) && b0 < mb)
            res.Add(new("Windows", S(m["computer"]?["windows"]), build, null, "update", "This Windows is no longer updated by Microsoft: install Windows 10 22H2 or Windows 11.", null));
        foreach (var d in (m["disks"] as JsonArray ?? new JsonArray()).Where(d => d != null))
        {
            var h = S(d!["health"]); var st = S(d["status"]);
            if ((h.Length > 0 && !h.Equals("Healthy", StringComparison.OrdinalIgnoreCase)) || (st.Length > 0 && !st.Equals("OK", StringComparison.OrdinalIgnoreCase)))
                res.Add(new("Disk", S(d["model"]), $"{h} {st}".Trim(), null, "fail", "Windows reports a problem with this disk: back up the data folder and replace the disk.", null));
        }
        foreach (var d in (m["problemDevices"] as JsonArray ?? new JsonArray()).Where(d => d != null).Take(10))
            res.Add(new("Device", S(d!["name"]), "Device Manager code " + S(d["code"]), null, "warn", "Windows lists this device with a problem: reinstall its driver (Device Manager, the device, Update driver).", null));
        // Microsoft C++ runtime (GStreamer's plugins need 14.40 or newer; 22 Dec 2026)
        var vc = S(m["software"]?["vcRuntime"]); var vcOwn = S(m["software"]?["vcRuntimeOwn"]);
        if (vc.Length > 0 && Compare(vc, "14.40") < 0)
            res.Add(new("Windows", "Microsoft C++ runtime", vc, "14.40", vcOwn.Length > 0 ? "update" : "fail",
                (vcOwn.Length > 0 ? $"The wall engine uses its own copy ({vcOwn}), but Windows' copy is old. " : "Too old for the video and capture plugins: the wall engine crashes with 0xC0000005 in MSVCP140.dll. ") +
                "Install the newest Microsoft Visual C++ Redistributable (x64).", "https://aka.ms/vc14/vc_redist.x64.exe"));
        // 2 Jan 2027 (first six-screen V-Server: 14 pictures a second on Windows' Power saver plan; it was in the machine
        // information all along and nobody was told): the power plan.
        var plan = S(m["computer"]?["powerPlan"]);
        if (Regex.IsMatch(plan, "saver", RegexOptions.IgnoreCase))
            res.Add(new("Windows", "Power plan", plan, "High performance", "warn",
                "On this plan Windows slows the processor down and the wall loses pictures. Choose High performance in Control Panel, Power Options (the \"Power mode\" in Windows Settings is a different setting).", null));
        // Network: a V-Server on Wi-Fi alone, and old network drivers (USB Wi-Fi drivers are a common cause of Windows crashes)
        var nets = (m["network"] as JsonArray ?? new JsonArray()).Where(n => n != null && (bool?)n["connected"] == true).ToList();
        bool Wifi(JsonNode n) => (bool?)n["wireless"] == true || Regex.IsMatch(S(n["name"]), "Wireless|Wi-?Fi|WLAN|802\\.11", RegexOptions.IgnoreCase);
        if (nets.Count > 0 && nets.All(n => Wifi(n!)))
            res.Add(new("Network", string.Join(", ", nets.Select(n => S(n!["name"]))), $"{S(nets[0]!["speedMbps"])} Mbit/s Wi-Fi", null, "warn",
                "The V-Server is connected only by Wi-Fi: IP cameras, streams and the console are slow and drop, and USB Wi-Fi drivers often crash Windows. Use the motherboard's wired Ethernet port and unplug the Wi-Fi adapter if it is not needed.", null));
        var maxNet = (int?)cat["network"]?["maxDriverAgeMonths"] ?? 36;
        foreach (var n in nets) if (AgeMonths(S(n!["driverDate"]), now) is int na && na > maxNet)
            res.Add(new("Network", S(n["name"]), $"driver {S(n["driver"])} ({S(n["driverDate"])})", null, "update", $"The network driver is {na} months old. Install the newest from the maker's site{(Wifi(n) ? ", or better, use wired Ethernet" : "")}.", null));
        if (S(m["computer"]?["timeServiceStart"]) == "Disabled")
            res.Add(new("Windows", "Windows Time", "disabled", null, "warn", "The clock cannot keep in time: System → Clock → Sync now turns it on.", null));
        return res;
    }
}

/// <summary>
/// 22 Dec 2026: the support log's regular lines: a health line every 5 minutes, input and display changes, and
/// Windows events (every 30 minutes, only the new ones).
/// </summary>
public class SupportWatch : BackgroundService
{
    readonly Store _store; readonly Health _health; readonly EngineLink _link; readonly MachineInfo _mi;
    public SupportWatch(Store store, Health health, EngineLink link, MachineInfo mi) { _store = store; _health = health; _link = link; _mi = mi; }
    readonly Dictionary<string, string> _srcState = new();
    int _outputs = -1;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();
        var ver = typeof(Store).Assembly.GetName().Version?.ToString(3);
        SupportLog.Write("START", "INFO", $"Hipersign Wall Pro {ver} (package {Updates.Installed()?.Version}) started on {Environment.MachineName}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}" +
            (Environment.GetCommandLineArgs().Contains("--recovery") ? " in RECOVERY MODE (after repeated crashes)" : ""));
        _store.Logged += e => { try { SupportLog.Write("EVENT", e.res, $"[{e.cat}] {e.ev} ({e.user})"); } catch { } };
        _link.StatusChanged += Watch;
        var lastHealth = DateTime.MinValue; var lastEvents = DateTime.UtcNow.AddMinutes(-25);
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("WALLPRO_SUPPORT_FAST") == "1" ? 2 : 30), ct); } catch { return; }
            var fast = Environment.GetEnvironmentVariable("WALLPRO_SUPPORT_FAST") == "1";
            if (DateTime.UtcNow - lastHealth >= TimeSpan.FromMinutes(fast ? 0.05 : 5)) { lastHealth = DateTime.UtcNow; try { HealthLine(); } catch { } }
            if (OperatingSystem.IsWindows() && DateTime.UtcNow - lastEvents >= TimeSpan.FromMinutes(30)) { lastEvents = DateTime.UtcNow; try { await WindowsEvents(ct); } catch { } }
        }
    }

    void HealthLine()
    {
        var h = _health.Now; var g = h.Gpus.FirstOrDefault(); var d = h.Disks.FirstOrDefault();
        var fps = _link.Status?["fps"]?.ToString() ?? "-";
        // 2 Jan 2027: the engine had grown to 10.7 GB in a night, and only Task Manager showed that it was the engine.
        long? engMb = null;
        foreach (var p in System.Diagnostics.Process.GetProcessesByName("WallEngine")) using (p) try { engMb = Math.Max(engMb ?? 0, p.PrivateMemorySize64 / 1048576); } catch { }
        var lvl = (h.CpuTemp >= 90 || g?.Temp >= 88 || h.MemUsedPct >= 92 || d?.FreeGb < 5 || engMb >= 4096) ? "WARN" : "INFO";
        SupportLog.Write("HEALTH", lvl, $"cpu {h.CpuLoad:0}%{(h.CpuTemp is double t ? $" {t:0}°C" : "")}, memory {h.MemUsedPct:0}% of {h.MemTotalGb:0.#} GB, " +
            $"gpu {(g == null ? "-" : $"{g.Load:0}% {g.Temp:0}°C {g.MemUsedMb:0}/{g.MemTotalMb:0} MB")}, engine {(_link.Connected ? $"{fps} fps" : "not running")}, " +
            $"disk {(d == null ? "-" : $"{d.Name} {d.FreeGb:0} GB free")}, server {h.ServerMemMb:0} MB, engine memory {(engMb is long em ? $"{em} MB" : "-")}, up {TimeSpan.FromSeconds(h.UptimeSec):d\\.hh\\:mm}" + EngineLoad(_link.Connected ? _link.Status as System.Text.Json.Nodes.JsonObject : null));
    }

    /// <summary>1 Jan 2027 (first six-screen controller: 6 to 60 pictures a second, and the log did not say why): what the
    /// engine itself was doing. Output mode, its share of the processor, its slowest loop, and the open sources with the
    /// pictures they make per second; "x240" on a capture input would mean the card sends far more than the wall shows.</summary>
    public static string EngineLoad(System.Text.Json.Nodes.JsonObject? st)
    {
        try
        {
            if ((bool?)st?["minimised"] == true) return "; engine: its preview window is minimised, nothing is drawn";
            if (st?["perf"] is not System.Text.Json.Nodes.JsonObject p) return "";
            static string N(System.Text.Json.Nodes.JsonNode? n) => n == null ? "-" : n.ToString();
            var open = (st["sources"] as System.Text.Json.Nodes.JsonArray)?.OfType<System.Text.Json.Nodes.JsonObject>().Where(x => (double?)x["made"] > 0 || (double?)x["pps"] > 0).ToList() ?? new();
            var made = open.Sum(x => (double?)x["made"] ?? 0); var top = open.Count == 0 ? 0 : open.Max(x => (double?)x["made"] ?? 0);
            return $"; engine: {N(st["mode"])}, cpu {N(p["cpu"])}%, slowest loop {N(p["loopMaxMs"])} ms (in the last minutes {N(p["loopWorstMs"])}), {open.Count} sources making {made:0} pictures/s (most {top:0}), {N(p["capOpen"])} capture inputs open making {N(p["capMade"])} pictures/s, {N(p["pics"])} drawn/s, {N(p["uploadMBs"])} MB/s to the graphics cards, per frame {N(p["loadMs"])} + {N(p["drawMs"])} ms work and {N(p["waitMs"])} ms wait (other cards {N(p["waitOtherMs"])})";
        }
        catch { return ""; }
    }

    /// <summary>Inputs losing or getting their signal, and display outputs connected or lost (from the engine's status).</summary>
    void Watch()
    {
        try
        {
            var st = _link.Status;
            if (st?["sources"] is JsonArray srcs)
                foreach (var v in srcs)
                {
                    var id = v?["id"]?.ToString() ?? ""; var s = v?["state"]?.ToString() ?? ""; if (id.Length == 0 || s.Length == 0) continue;
                    var name = _store.Sources.FirstOrDefault(x => x.Id == id)?.Name ?? id;
                    lock (_srcState)
                    {
                        _srcState.TryGetValue(id, out var was);
                        if (was == s) continue;
                        _srcState[id] = s;
                        if (was == null && s == "playing") continue;
                        // 31 Dec 2026: a page address can carry the room's key (?t=...); the support log is sent to others.
                        var detail = Regex.Replace(v?["fmt"]?.ToString() ?? "", @"(https?://[^\s?]+)\?\S*", "$1");
                        SupportLog.Write("INPUT", s is "playing" or "connecting" ? "INFO" : "WARN", $"{name}: {was ?? "new"} → {s}{(string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")")}");
                    }
                }
            if (_link.Adapters is JsonArray ads)
            {
                var outs = ads.Sum(a => (int?)a?["outputs"] ?? 0);
                if (_outputs >= 0 && outs != _outputs) SupportLog.Write("DISPLAY", outs < _outputs ? "WARN" : "INFO", $"Display outputs connected: {_outputs} → {outs}");
                _outputs = outs;
            }
        }
        catch { }
    }

    DateTime _lastEventSeen = DateTime.UtcNow.AddDays(-1);
    async Task WindowsEvents(CancellationToken ct)
    {
        var j = await _mi.Collect(true, false, ct);
        if (j?["events"] is not JsonArray evs) return;
        var newest = _lastEventSeen;
        foreach (var e in evs.Where(e => e != null).Reverse())
        {
            if (!DateTime.TryParse(e!["time"]?.ToString(), null, DateTimeStyles.RoundtripKind, out var t)) continue;
            t = t.ToUniversalTime(); if (t <= _lastEventSeen) continue;
            if (t > newest) newest = t;
            var msg = e["message"]?.ToString() ?? "";
            // Application crashes: only ours, the capture card's and the graphics driver's matter here
            if (e["id"]?.ToString() is "1000" or "1002" or "1026" && !Regex.IsMatch(msg, "WallEngine|WallPro|Hipersign|nv|Magewell|mw", RegexOptions.IgnoreCase)) continue;
            SupportLog.Write("WINDOWS", "WARN", $"{t.ToLocalTime():yyyy-MM-dd HH:mm:ss} {e["why"]} [{e["source"]} {e["id"]}] {(msg.Length > 300 ? msg[..300] : msg)}");
        }
        _lastEventSeen = newest;
    }
}

/// <summary>22 Dec 2026: "Run diagnose": every check, the machine information, the version check and the logs in one zip.</summary>
public static class SupportPack
{
    public static string Folder(Store s) => Path.Combine(s.DataDir, "support", "packs");

    /// <summary>The short summary for a phone (QR code): what support needs first, in under 1,000 characters.</summary>
    public static string Code(JsonObject? m, List<VersionCheck.Finding> f, EngineLink link)
    {
        string S(JsonNode? n) => n?.ToString() ?? "";
        var sb = new StringBuilder();
        sb.Append($"HIPERSIGN|{Environment.MachineName}|WP {typeof(Store).Assembly.GetName().Version?.ToString(3)}|engine {(link.Connected ? link.Version : "down")}");
        if (m != null)
        {
            var cpu = (m["processor"] as JsonArray)?.FirstOrDefault();
            sb.Append($"|{S(m["motherboard"]?["maker"])} {S(m["motherboard"]?["model"])}|BIOS {S(m["bios"]?["version"])} {S(m["bios"]?["date"])}|{S(cpu?["name"])} mc {S(cpu?["microcode"])}");
        }
        if (Supervisor.LastCrash is JsonNode c) sb.Append($"|last crash {S(c["code"])} {S(c["module"])} {S(c["time"])}");
        foreach (var x in f.Where(x => x.Status is "fail" or "update").Take(6)) sb.Append($"|{x.Status.ToUpperInvariant()} {x.Area} {x.Item} {x.Current}{(x.Latest != null ? " -> " + x.Latest : "")}");
        var s = sb.ToString(); return s.Length > 1000 ? s[..1000] : s;
    }

    /// <summary>Adds the support files to a diagnose zip.</summary>
    public static void AddTo(ZipArchive zip, Store store, JsonObject? machine, List<VersionCheck.Finding> findings, JsonArray? events)
    {
        void Text(string name, string text) { var e = zip.CreateEntry(name, CompressionLevel.Optimal); using var w = new StreamWriter(e.Open(), new UTF8Encoding(false)); w.Write(text); }
        void File1(string name, string path, long max)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length > max) fs.Seek(-max, SeekOrigin.End);
                var e = zip.CreateEntry(name, CompressionLevel.Optimal); using var o = e.Open(); fs.CopyTo(o);
            }
            catch { }
        }
        var opts = new JsonSerializerOptions(WallPro.Json.Opts) { WriteIndented = true };
        if (machine != null) Text("machine.json", machine.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Text("version-check.json", JsonSerializer.Serialize(findings, opts));
        if (events != null) Text("windows-events.json", events.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        foreach (var f in SupportLog.Files(14)) File1("logs/" + Path.GetFileName(f), f, 40_000_000);
        var crash = Path.Combine(store.DataDir, "crash");
        if (Directory.Exists(crash))
        {
            foreach (var f in Directory.GetFiles(crash, "*.json")) File1("crash/" + Path.GetFileName(f), f, 1_000_000);
            foreach (var f in Directory.GetFiles(crash, "*.dmp").OrderByDescending(f => f).Take(2)) File1("crash/" + Path.GetFileName(f), f, 60_000_000);
        }
        foreach (var n in new[] { "keeper.log" }) { var p = Path.Combine(store.DataDir, n); if (File.Exists(p)) File1("logs/" + n, p, 2_000_000); }
    }

    /// <summary>The readable part of README.txt: what to update, where to get it.</summary>
    public static string Report(JsonObject? m, List<VersionCheck.Finding> f)
    {
        var sb = new StringBuilder();
        sb.AppendLine(); sb.AppendLine("Machine:"); sb.AppendLine("  " + (m != null ? MachineInfo.Summary(m) : "not read (machine-info.ps1 did not run)"));
        sb.AppendLine(); sb.AppendLine("Drivers, BIOS and processor:");
        foreach (var x in f.OrderBy(x => x.Status switch { "fail" => 0, "update" => 1, "warn" => 2, "info" => 3, _ => 4 }))
            sb.AppendLine($"  [{x.Status.ToUpperInvariant()}] {x.Area} {x.Item}: {x.Current}{(x.Latest != null ? $" (newest {x.Latest})" : "")}. {x.Advice}");
        if (f.Count == 0) sb.AppendLine("  Nothing to compare.");
        return sb.ToString();
    }
}
