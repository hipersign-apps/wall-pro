using System.Diagnostics;
using System.Net.Sockets;

namespace WallPro;

/// <summary>19 Dec 2026: keeps the controller's own clock right, because every Sign Pro screen now follows it.
/// It asks the time server (Settings.Ntp, default pool.ntp.org; a router or domain controller for sites without
/// internet) how far off this computer's clock is, every 6 hours and on "Sync now". On Windows it also sets Windows
/// time to that server and resyncs (w32tm, which needs the service's admin rights). Linux and the cloud keep their
/// time with the system's own NTP; there it only checks and reports.</summary>
public class Clock : BackgroundService
{
    readonly Store _store; readonly ILogger<Clock> _log;
    public Clock(Store store, ILogger<Clock> log) { _store = store; _log = log; }
    public record State(string Server, DateTime? CheckedAt, double? OffsetMs, double? DelayMs, string Result, bool Ok, DateTime? SetAt, string SetResult, bool CanSet);
    State _st = new("", null, null, null, "Not checked yet", false, null, "", OperatingSystem.IsWindows() && !ServerRole.Cloud);
    public State Now => _st with { Server = Server };
    string Server => string.IsNullOrWhiteSpace(_store.Settings.Ntp) ? "pool.ntp.org" : _store.Settings.Ntp.Trim();
    readonly SemaphoreSlim _busy = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("WALLPRO_TEST_CLOCK") == "1" ? 1 : 60), ct); } catch { return; }
        while (!ct.IsCancellationRequested)
        {
            try { await Sync(true, ct); } catch (Exception e) { _log.LogWarning("Clock check: {m}", e.Message); }
            try { await Task.Delay(TimeSpan.FromHours(6), ct); } catch { return; }
        }
    }

    /// <summary>Checks the clock against the time server and, on a Windows controller, sets Windows time from it.</summary>
    public async Task<State> Sync(bool set, CancellationToken ct = default)
    {
        await _busy.WaitAsync(ct);
        try
        {
            var srv = Server;
            if (set && _st.CanSet)
            {
                // 22 Dec 2026 (V-Server): w32tm failed with 0x80070426, "the service has not been started": the Windows Time
                // service was off. Set it to start by itself and start it before configuring it.
                await Run("sc", "config w32time start= auto", ct);
                await Run("net", "start w32time", ct);   // "already started" is fine
                var r1 = await Run("w32tm", $"/config /manualpeerlist:\"{srv.Replace("\"", "")},0x8\" /syncfromflags:manual /update", ct);
                var r2 = await Run("w32tm", "/resync /force", ct);
                var ok = r2.code == 0;
                _st = _st with { SetAt = DateTime.UtcNow, SetResult = ok ? "Windows time set from " + srv : "Windows time not set: " + Short(r2.output.Length > 0 ? r2.output : r1.output) };
                if (!ok) _log.LogWarning("w32tm: {o}", r2.output);
            }
            try
            {
                var (off, delay) = await Sntp(srv, ct);
                var okOff = Math.Abs(off) < 2000;
                _st = _st with { CheckedAt = DateTime.UtcNow, OffsetMs = Math.Round(off), DelayMs = Math.Round(delay), Ok = okOff,
                    Result = okOff ? $"Right to {Math.Max(1, Math.Round(Math.Abs(off)))} ms" : $"This computer's clock is {Fmt(off)} {(off > 0 ? "slow" : "fast")}" };
                if (!okOff) _log.LogWarning("Clock: {r} (time server {s})", _st.Result, srv);
            }
            catch (Exception e) { _st = _st with { CheckedAt = DateTime.UtcNow, OffsetMs = null, DelayMs = null, Ok = false, Result = $"Could not reach the time server {srv}: {Short(e.Message)}" }; }
            return Now;
        }
        finally { _busy.Release(); }
    }

    static string Fmt(double ms) { var a = Math.Abs(ms) / 1000; return a >= 3600 ? $"{a / 3600:0.#} h" : a >= 60 ? $"{Math.Round(a / 60)} min" : $"{a:0.#} s"; }
    static string Short(string s) { s = s.Replace("\r", " ").Replace("\n", " ").Trim(); return s.Length > 160 ? s[..160] + "…" : s; }

    /// <summary>One SNTP request (RFC 4330): the server's time against ours, corrected for the network delay.
    /// Returns (offset = server − this clock, round-trip delay), both in ms.</summary>
    public static async Task<(double offset, double delay)> Sntp(string server, CancellationToken ct)
    {
        var host = server; var port = 123; var ci = server.LastIndexOf(':');
        if (ci > 0 && !server.Contains(']') && int.TryParse(server[(ci + 1)..], out var p)) { host = server[..ci]; port = p; }
        using var udp = new UdpClient();
        udp.Connect(host, port);
        var req = new byte[48]; req[0] = 0x1B;   // version 3, client
        var t1 = DateTime.UtcNow; WriteTs(req, 40, t1);
        await udp.SendAsync(req, req.Length);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(4));
        var res = await udp.ReceiveAsync(cts.Token);
        var t4 = DateTime.UtcNow; var b = res.Buffer;
        if (b.Length < 48) throw new Exception("short answer");
        var t2 = ReadTs(b, 32); var t3 = ReadTs(b, 40);
        if (t3.Year < 2000) throw new Exception("the time server has no time yet");
        var offset = ((t2 - t1) + (t3 - t4)).TotalMilliseconds / 2;
        var delay = ((t4 - t1) - (t3 - t2)).TotalMilliseconds;
        return (offset, Math.Max(0, delay));
    }
    static readonly DateTime Epoch = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    static DateTime ReadTs(byte[] b, int o)
    {
        ulong sec = (ulong)b[o] << 24 | (ulong)b[o + 1] << 16 | (ulong)b[o + 2] << 8 | b[o + 3];
        ulong frac = (ulong)b[o + 4] << 24 | (ulong)b[o + 5] << 16 | (ulong)b[o + 6] << 8 | b[o + 7];
        return Epoch.AddMilliseconds(sec * 1000.0 + frac * 1000.0 / 0x100000000L);
    }
    static void WriteTs(byte[] b, int o, DateTime t)
    {
        var ms = (t - Epoch).TotalMilliseconds; ulong sec = (ulong)(ms / 1000); ulong frac = (ulong)((ms % 1000) * 0x100000000L / 1000);
        for (int i = 0; i < 4; i++) { b[o + i] = (byte)(sec >> (24 - 8 * i)); b[o + 4 + i] = (byte)(frac >> (24 - 8 * i)); }
    }
    static async Task<(int code, string output)> Run(string exe, string args, CancellationToken ct)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
            var o = await p.StandardOutput.ReadToEndAsync(ct) + await p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct); return (p.ExitCode, o.Trim());
        }
        catch (Exception e) { return (-1, e.Message); }
    }
}
