using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace WallPro;

/// <summary>
/// 0.8 hardware health: processor load and temperature, memory, disks, the NVIDIA card (load, temperature, memory,
/// fan, power) and uptime, sampled every 10 seconds. Shown on the System page, sent to alerts when a limit is passed,
/// and published over SNMP and the API.
/// </summary>
public class Health : BackgroundService
{
    readonly Store _store;
    readonly ILogger<Health> _log;
    public Snapshot Now { get; private set; } = new();
    readonly DateTime _started = DateTime.UtcNow;
    ulong _idle0, _total0;
    DateTime _lastGpu = DateTime.MinValue, _lastTemp = DateTime.MinValue;
    bool _noNvidia, _noTemp;

    public record Disk(string Name, double TotalGb, double FreeGb, double FreePct);
    public record Gpu(string Name, double? Load, double? Temp, double? MemUsedMb, double? MemTotalMb, double? Fan, double? Power);
    public record Snapshot
    {
        public string At { get; init; } = DateTime.UtcNow.ToString("o");
        public string Machine { get; init; } = Environment.MachineName;
        public string Os { get; init; } = RuntimeInformation.OSDescription;
        public string Cpu { get; init; } = "";
        public int Cores { get; init; } = Environment.ProcessorCount;
        public double? CpuLoad { get; init; }
        public double? CpuTemp { get; init; }
        public double MemTotalGb { get; init; }
        public double MemUsedPct { get; init; }
        public List<Disk> Disks { get; init; } = new();
        public List<Gpu> Gpus { get; init; } = new();
        public long UptimeSec { get; init; }
        public long ServerUptimeSec { get; init; }
        public double ServerMemMb { get; init; }
    }

    public Health(Store store, ILogger<Health> log) { _store = store; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var cpuName = CpuName();
        List<Gpu> gpus = new(); double? temp = null;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!_noNvidia && DateTime.UtcNow - _lastGpu > TimeSpan.FromSeconds(20)) { _lastGpu = DateTime.UtcNow; gpus = await Nvidia(ct); }
                if (!_noTemp && DateTime.UtcNow - _lastTemp > TimeSpan.FromMinutes(1)) { _lastTemp = DateTime.UtcNow; temp = await CpuTemperature(ct); }
                var (memTotal, memPct) = Memory();
                Now = new Snapshot
                {
                    Cpu = cpuName, CpuLoad = CpuLoad(), CpuTemp = temp, MemTotalGb = Math.Round(memTotal, 1), MemUsedPct = Math.Round(memPct, 1),
                    Disks = Disks(), Gpus = gpus, UptimeSec = Environment.TickCount64 / 1000,
                    ServerUptimeSec = (long)(DateTime.UtcNow - _started).TotalSeconds, ServerMemMb = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0)
                };
            }
            catch (Exception e) { _log.LogDebug("Health: {Msg}", e.Message); }
            await Task.Delay(10000, ct).ContinueWith(_ => { });
        }
    }

    /// <summary>Limits passed right now, for alerts: key → (name, detail).</summary>
    public Dictionary<string, (string name, string detail)> Problems()
    {
        var st = _store.Settings; var n = Now; var p = new Dictionary<string, (string, string)>();
        if (n.CpuTemp is double ct && st.HealthCpuTemp > 0 && ct >= st.HealthCpuTemp) p["hw:cputemp"] = ("Processor", $"Temperature {ct:0} °C (limit {st.HealthCpuTemp} °C)");
        if (n.CpuLoad is double cl && st.HealthCpuLoad > 0 && cl >= st.HealthCpuLoad) p["hw:cpuload"] = ("Processor", $"Load {cl:0} % (limit {st.HealthCpuLoad} %)");
        if (st.HealthMemory > 0 && n.MemUsedPct >= st.HealthMemory) p["hw:mem"] = ("Memory", $"{n.MemUsedPct:0} % in use (limit {st.HealthMemory} %)");
        foreach (var d in n.Disks.Where(d => st.HealthDiskFree > 0 && d.FreePct < st.HealthDiskFree))
            p["hw:disk:" + d.Name] = ("Disk " + d.Name, $"Only {d.FreeGb:0.#} GB free ({d.FreePct:0} %, limit {st.HealthDiskFree} %)");
        for (int i = 0; i < n.Gpus.Count; i++)
            if (n.Gpus[i].Temp is double gt && st.HealthGpuTemp > 0 && gt >= st.HealthGpuTemp) p["hw:gputemp:" + i] = (n.Gpus[i].Name, $"Temperature {gt:0} °C (limit {st.HealthGpuTemp} °C)");
        return p;
    }

    // ---------- processor ----------
    [StructLayout(LayoutKind.Sequential)] struct FileTime { public uint Low, High; public ulong V => ((ulong)High << 32) | Low; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    double? CpuLoad()
    {
        ulong idle, total;
        if (OperatingSystem.IsWindows())
        {
            if (!GetSystemTimes(out var i, out var k, out var u)) return null;
            idle = i.V; total = k.V + u.V;   // kernel time includes idle time
        }
        else if (File.Exists("/proc/stat"))
        {
            var f = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(ulong.Parse).ToArray();
            idle = f[3] + (f.Length > 4 ? f[4] : 0); total = f.Aggregate(0UL, (a, b) => a + b);
        }
        else return null;
        var di = idle - _idle0; var dt = total - _total0;
        var first = _total0 == 0; _idle0 = idle; _total0 = total;
        if (first || dt == 0) return null;
        return Math.Round(Math.Clamp(100.0 * (dt - di) / dt, 0, 100), 1);
    }

    static string CpuName()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Trim();
            if (File.Exists("/proc/cpuinfo"))
                return File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"))?.Split(':', 2)[1].Trim() ?? "";
        }
        catch { }
        return "";
    }

    /// <summary>Processor temperature from the ACPI thermal zone (needs the service account; many boards report it, some do not).</summary>
    async Task<double?> CpuTemperature(CancellationToken ct)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var o = await Run("powershell.exe", "-NoProfile -NonInteractive -Command \"(Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature -ErrorAction Stop | Measure-Object CurrentTemperature -Maximum).Maximum\"", ct);
                if (double.TryParse(o.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var k) && k > 2732) return Math.Round(k / 10 - 273.15, 1);
                _noTemp = true; return null;
            }
            var zones = System.IO.Directory.Exists("/sys/class/thermal") ? System.IO.Directory.GetDirectories("/sys/class/thermal", "thermal_zone*") : Array.Empty<string>();
            var t = zones.Select(z => File.Exists(z + "/temp") && double.TryParse(File.ReadAllText(z + "/temp").Trim(), out var v) ? v / 1000 : (double?)null).Where(v => v is > 0 and < 150).ToList();
            if (t.Count == 0) { _noTemp = true; return null; }
            return Math.Round(t.Max()!.Value, 1);
        }
        catch { _noTemp = true; return null; }
    }

    // ---------- memory and disks ----------
    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MemStatus m);

    static (double totalGb, double usedPct) Memory()
    {
        if (OperatingSystem.IsWindows())
        {
            var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
            if (GlobalMemoryStatusEx(ref m)) return (m.TotalPhys / 1073741824.0, 100.0 * (m.TotalPhys - m.AvailPhys) / m.TotalPhys);
        }
        else if (File.Exists("/proc/meminfo"))
        {
            var d = File.ReadLines("/proc/meminfo").Select(l => l.Split(':')).Where(p => p.Length == 2)
                .ToDictionary(p => p[0], p => double.TryParse(p[1].Trim().Split(' ')[0], out var v) ? v : 0);
            var tot = d.GetValueOrDefault("MemTotal"); var av = d.GetValueOrDefault("MemAvailable");
            if (tot > 0) return (tot / 1048576.0, 100.0 * (tot - av) / tot);
        }
        return (0, 0);
    }

    static List<Disk> Disks() => DriveInfo.GetDrives()
        .Where(d => d.DriveType == DriveType.Fixed && d.IsReady && d.TotalSize > 2L << 30 && (OperatingSystem.IsWindows() || d.Name == "/"))
        .Select(d => new Disk(d.Name.TrimEnd('\\'), Math.Round(d.TotalSize / 1073741824.0, 1), Math.Round(d.AvailableFreeSpace / 1073741824.0, 1), Math.Round(100.0 * d.AvailableFreeSpace / d.TotalSize, 1)))
        .Take(8).ToList();

    // ---------- NVIDIA ----------
    async Task<List<Gpu>> Nvidia(CancellationToken ct)
    {
        var exe = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe") : "nvidia-smi";
        if (OperatingSystem.IsWindows() && !File.Exists(exe))
        {
            var alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe");
            if (File.Exists(alt)) exe = alt; else { _noNvidia = true; return new(); }
        }
        try
        {
            var o = await Run(exe, "--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total,fan.speed,power.draw --format=csv,noheader,nounits", ct);
            static double? N(string s) => double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
            return o.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(',')).Where(p => p.Length >= 7)
                .Select(p => new Gpu(p[0].Trim(), N(p[1]), N(p[2]), N(p[3]), N(p[4]), N(p[5]), N(p[6]))).ToList();
        }
        catch { _noNvidia = true; return new(); }
    }

    static async Task<string> Run(string exe, string args, CancellationToken ct)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(15000);
        var o = await p.StandardOutput.ReadToEndAsync(cts.Token);
        await p.WaitForExitAsync(cts.Token);
        if (p.ExitCode != 0) throw new Exception("exit " + p.ExitCode);
        return o;
    }
}
