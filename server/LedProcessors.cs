using System.Collections.Concurrent;
using System.Net.Sockets;

namespace WallPro;

/// <summary>An LED processor or sending box that Wall Pro controls over the network (12 Dec 2026).</summary>
public class LedProc
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>vxpro (VX400/600/1000/2000 Pro), vx (VX1000, VX600, VX16S, VX400, J6, NovaPro UHD Jr), vx4s (VX4S, NovaPro HD),
    /// mctrl (MCTRL300/500/600/660/700/4K over the network).</summary>
    public string Model { get; set; } = "vxpro";
    public string Host { get; set; } = "";
    /// <summary>0 = the model's usual port (15200 for VX Pro, 5200 for the others).</summary>
    public int Port { get; set; }
    /// <summary>The wall this LED shows (for the operator and the AI); empty = not tied to a wall.</summary>
    public string Wall { get; set; } = "";
    public bool ScheduleOn { get; set; }
    public List<LedStep> Schedule { get; set; } = new();
    public string Notes { get; set; } = "";
    /// <summary>13 Dec 2026: names for the processor's inputs and presets as people know them ("Laptop", "Camera",
    /// "Service layout"); empty = the port or number. Shown in Routing, on the operator tablet and in Telnet.</summary>
    public List<string> InputNames { get; set; } = new();
    public List<string> PresetNames { get; set; } = new();
}
/// <summary>A brightness step: at this time (on these days; none = every day) the LED goes to this brightness.</summary>
public class LedStep
{
    public string At { get; set; } = "08:00";
    public int Pct { get; set; } = 80;
    public List<int> Days { get; set; } = new();
}

/// <summary>
/// NovaStar control over TCP. Every message is a request frame answered by one response frame:
///   55 AA | ack 00 | serial | source FE | destination | device type | port | board (2, little-endian) | 01 write / 00 read |
///   00 | register address (4, little-endian) | data length (2, little-endian) | data | checksum (2, little-endian)
/// The checksum is the sum of every byte after the 55 AA header plus 0x5555. Responses start with AA 55 and carry the
/// same serial; a non-zero ack byte is an error. Registers below are the ones the open-source Bitfocus Companion
/// NovaStar module (MIT) uses on these models; each is marked "to be checked on a real unit" until tested.
/// </summary>
public static class Nova
{
    public record ModelInfo(string Id, string Name, int Port, string[] Inputs, int Presets, bool Layers);
    public static readonly ModelInfo[] Models =
    {
        new("vxpro", "NovaStar VX Pro (VX400 / VX600 / VX1000 / VX2000 Pro)", 15200, new[] { "HDMI 1", "HDMI 2", "DVI 1", "DVI 2", "SDI", "OPT 1", "OPT 2" }, 10, true),
        new("vx", "NovaStar VX (VX1000, VX600, VX400, VX16S, J6, NovaPro UHD Jr)", 5200, new[] { "HDMI 1", "HDMI 2", "DVI 1", "DVI 2", "SDI", "OPT 1", "OPT 2" }, 10, true),
        new("vx4s", "NovaStar VX4S / NovaPro HD", 5200, new[] { "DVI", "HDMI", "VGA 1", "VGA 2", "CVBS 1", "CVBS 2", "SDI", "DisplayPort" }, 10, false),
        new("mctrl", "NovaStar MCTRL sending box (MCTRL300 / 600 / 660 / 700 / 4K)", 5200, Array.Empty<string>(), 0, false),
    };
    public static ModelInfo Info(string id) => Models.FirstOrDefault(m => m.Id == id) ?? Models[0];
    static readonly byte[] Vx4sInputs = { 0x10, 0xA0, 0x01, 0x02, 0x71, 0x72, 0x40, 0x90 };

    /// <summary>The model a unit says it is (register 0x00000002 on the sending device).</summary>
    public static readonly Dictionary<string, string> ModelIds = new()
    {
        ["0661"] = "VX4S", ["0101"] = "MCTRL500", ["0001"] = "MCTRL300", ["0111"] = "MCTRL6xx", ["0311"] = "MCTRL4K", ["0475"] = "NovaPro UHD",
        ["0B62"] = "VX16S", ["0C62"] = "VX1000", ["0E62"] = "VX600", ["1162"] = "VX400",
    };

    public static byte[] Frame(byte serial, bool write, byte dest, byte devType, byte port, ushort board, uint addr, byte[] data, ushort readLen = 0)
    {
        var b = new List<byte>(20 + data.Length) { 0x55, 0xAA, 0x00, serial, 0xFE, dest, devType, port, (byte)board, (byte)(board >> 8), (byte)(write ? 1 : 0), 0x00,
            (byte)addr, (byte)(addr >> 8), (byte)(addr >> 16), (byte)(addr >> 24) };
        var len = write ? (ushort)data.Length : readLen;
        b.Add((byte)len); b.Add((byte)(len >> 8));
        if (write) b.AddRange(data);
        var sum = 0x5555; for (var i = 2; i < b.Count; i++) sum += b[i];
        b.Add((byte)sum); b.Add((byte)(sum >> 8));
        return b.ToArray();
    }

    // The commands, as frames (serial 0; the sender puts its own).
    public static byte[] Brightness(int pct) => Frame(0, true, 0xFF, 0x01, 0xFF, 0xFFFF, 0x02000001, new[] { (byte)Math.Round(Math.Clamp(pct, 0, 100) * 255 / 100.0) });
    public static byte[]? Display(string model, string mode)
    {
        int m = mode switch { "normal" => 0, "freeze" => 1, "black" => 2, _ => -1 }; if (m < 0) return null;
        return model is "vxpro" or "vx" ? Frame(0, true, 0, 0, 0, 0, 0x13000004, new[] { (byte)(3 + m), (byte)0 })
            : Frame(0, true, 0, 0, 0, 0, 0x02200050, new[] { (byte)m });
    }
    public static byte[]? Preset(string model, int n)
    {
        var info = Info(model); if (n < 1 || n > info.Presets) return null;
        return model is "vxpro" or "vx" ? Frame(0, true, 0, 0, 0, 0, 0x13510100, new[] { (byte)(n - 1) }) : Frame(0, true, 0, 0, 0, 0, 0x02200070, new[] { (byte)(n - 1) });
    }
    public static byte[]? Input(string model, int layer, int input)
    {
        var info = Info(model); if (input < 1 || input > info.Inputs.Length) return null;
        if (model is "vxpro" or "vx") { if (layer is < 1 or > 2) return null; return Frame(0, true, 0, 0, 0, 0, layer == 1 ? 0x13020012u : 0x13020042u, new[] { (byte)(input - 1), (byte)0, (byte)0 }); }
        if (model == "vx4s") return Frame(0, true, 0, 0, 0, 0, 0x0220002D, new[] { Vx4sInputs[input - 1] });
        return null;
    }
    public static byte[] ReadModel() => Frame(0, false, 0, 0, 0, 0, 0x00000002, Array.Empty<byte>(), 2);
    public static byte[] ReadBrightness() => Frame(0, false, 0, 0x01, 0, 0, 0x02000001, Array.Empty<byte>(), 1);

    /// <summary>Sends one frame and waits for its answer. Returns the answer's data, or throws with a reason.</summary>
    public static async Task<byte[]> Send(string host, int port, byte[] frame, byte serial, CancellationToken ct = default)
    {
        frame = (byte[])frame.Clone(); frame[3] = serial;
        var sum = 0x5555; for (var i = 2; i < frame.Length - 2; i++) sum += frame[i];
        frame[^2] = (byte)sum; frame[^1] = (byte)(sum >> 8);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(3));
        using var tcp = new TcpClient { NoDelay = true };
        try { await tcp.ConnectAsync(host, port, cts.Token); }
        catch (OperationCanceledException) { throw new Exception($"No answer from {host}:{port}"); }
        catch (SocketException e) { throw new Exception($"Cannot reach {host}:{port} ({e.SocketErrorCode})"); }
        var s = tcp.GetStream();
        await s.WriteAsync(frame, cts.Token);
        var buf = new List<byte>(); var tmp = new byte[512];
        try
        {
            while (true)
            {
                var n = await s.ReadAsync(tmp, cts.Token); if (n <= 0) throw new Exception("The processor closed the connection");
                buf.AddRange(tmp.AsSpan(0, n).ToArray());
                // Find a whole response frame with our serial.
                for (var i = 0; i + 20 <= buf.Count; i++)
                {
                    if (buf[i] != 0xAA || buf[i + 1] != 0x55) continue;
                    var len = buf[i + 16] | buf[i + 17] << 8; if (i + 20 + len > buf.Count) break;
                    if (buf[i + 3] != serial) continue;
                    if (buf[i + 2] != 0) throw new Exception($"The processor refused the command (code {buf[i + 2]:X2})");
                    return buf.GetRange(i + 18, len).ToArray();
                }
            }
        }
        catch (OperationCanceledException) { throw new Exception($"{host}:{port} did not answer in time"); }
    }
}

/// <summary>Keeps each processor's state (polled every 30 s), runs the brightness schedules and sends commands.</summary>
public class LedProcessors : BackgroundService
{
    readonly Store _store; readonly ILogger<LedProcessors> _log;
    public LedProcessors(Store store, ILogger<LedProcessors> log) { _store = store; _log = log; }
    /// <summary>LayerInputs and Preset: what Wall Pro last set (the registers used cannot be read back), 0 = not known.</summary>
    public class State { public bool Online; public string ModelSeen = ""; public int? Brightness; public string Display = ""; public string Error = ""; public DateTime? Seen; public string LastStep = ""; public int[] LayerInputs = new int[3]; public int Preset; }
    readonly ConcurrentDictionary<string, State> _state = new();
    readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();
    int _serial;
    public State Of(string id) => _state.GetOrAdd(id, _ => new State());
    static int PortOf(LedProc p) => p.Port > 0 ? p.Port : Nova.Info(p.Model).Port;

    async Task<byte[]> Do(LedProc p, byte[] frame)
    {
        var l = _locks.GetOrAdd(p.Id, _ => new SemaphoreSlim(1, 1));
        await l.WaitAsync();
        try { return await Nova.Send(p.Host, PortOf(p), frame, (byte)(Interlocked.Increment(ref _serial) & 0xFF)); }
        finally { l.Release(); }
    }

    /// <summary>Reads what the unit says it is and its brightness. Returns the state (also kept).</summary>
    public async Task<State> Check(LedProc p)
    {
        var st = Of(p.Id); var was = (st.Online, st.Brightness, st.ModelSeen, st.Error);
        try
        {
            var id = await Do(p, Nova.ReadModel()); var hex = Convert.ToHexString(id);
            st.ModelSeen = Nova.ModelIds.TryGetValue(hex, out var nm) ? nm : hex.Length > 0 ? "model " + hex : "";
            try { var b = await Do(p, Nova.ReadBrightness()); if (b.Length > 0) st.Brightness = (int)Math.Round(b[0] * 100 / 255.0); } catch { }
            st.Online = true; st.Error = ""; st.Seen = DateTime.UtcNow;
        }
        catch (Exception e) { st.Online = false; st.Error = e.Message; }
        if (was != (st.Online, st.Brightness, st.ModelSeen, st.Error)) _store.Touch("led");
        return st;
    }

    public async Task<string?> Command(Actor who, LedProc p, string what, byte[]? frame, Action<State>? after = null)
    {
        if (frame == null) return "That command is not available on this model.";
        try
        {
            await Do(p, frame);
            var st = Of(p.Id); st.Online = true; st.Error = ""; st.Seen = DateTime.UtcNow; after?.Invoke(st);
            _store.Log(who, "LED", $"{p.Name}: {what}"); _store.Touch("led");
            return null;
        }
        catch (Exception e)
        {
            var st = Of(p.Id); st.Error = e.Message; _store.Touch("led");
            _store.Log(who, "LED", $"{p.Name}: {what} failed: {e.Message}", "Error");
            return e.Message;
        }
    }

    public Task<string?> SetBrightness(Actor who, LedProc p, int pct) => Command(who, p, $"brightness {Math.Clamp(pct, 0, 100)}%", Nova.Brightness(pct), s => s.Brightness = Math.Clamp(pct, 0, 100));
    public Task<string?> SetDisplay(Actor who, LedProc p, string mode) => Command(who, p, mode switch { "black" => "blackout", "freeze" => "freeze", _ => "normal picture" }, Nova.Display(p.Model, mode), s => s.Display = mode);
    public Task<string?> LoadPreset(Actor who, LedProc p, int n) => Command(who, p, $"preset {PresetName(p, n)}", Nova.Preset(p.Model, n), s => { s.Preset = n; s.LayerInputs = new int[3]; });
    public Task<string?> SetInput(Actor who, LedProc p, int layer, int input) => Command(who, p,
        $"layer {layer} input {InputName(p, input)}", Nova.Input(p.Model, layer, input), s => { if (layer is >= 1 and <= 2) s.LayerInputs[layer] = input; });
    public static int Layers(LedProc p) => p.Model is "vxpro" or "vx" ? 2 : p.Model == "vx4s" ? 1 : 0;
    public static string InputName(LedProc p, int n)
    {
        var ports = Nova.Info(p.Model).Inputs; if (n < 1 || n > ports.Length) return n.ToString();
        return p.InputNames.ElementAtOrDefault(n - 1) is { Length: > 0 } nm ? $"{nm} ({ports[n - 1]})" : ports[n - 1];
    }
    public static string PresetName(LedProc p, int n) => p.PresetNames.ElementAtOrDefault(n - 1) is { Length: > 0 } nm ? $"{n} {nm}" : n.ToString();
    /// <summary>An input by number, port ("HDMI 1", "hdmi1") or the name given to it ("Laptop").</summary>
    public static int FindInput(LedProc p, string what)
    {
        if (int.TryParse(what, out var n)) return n;
        var ports = Nova.Info(p.Model).Inputs; string K(string x) => new string(x.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        for (var i = 0; i < ports.Length; i++) if (K(ports[i]) == K(what) || (p.InputNames.ElementAtOrDefault(i) is { Length: > 0 } nm && K(nm) == K(what))) return i + 1;
        return -1;
    }

    /// <summary>The step that applies now (the last one passed today or, before the first, yesterday's last).</summary>
    public static LedStep? StepNow(LedProc p, DateTime local)
    {
        LedStep? best = null; DateTime bestAt = DateTime.MinValue;
        for (var d = 0; d <= 7; d++)
        {
            var day = local.Date.AddDays(-d);
            foreach (var s in p.Schedule)
            {
                if (!TimeSpan.TryParse(s.At, out var t)) continue;
                if (s.Days.Count > 0 && !s.Days.Contains((int)day.DayOfWeek)) continue;
                var at = day + t; if (at <= local && at > bestAt) { best = s; bestAt = at; }
            }
            if (best != null) break;
        }
        return best;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var sys = new Actor("", "Brightness schedule", "system");
        var nextPoll = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var procs = _store.LedProcs.ToList();
                if (DateTime.UtcNow >= nextPoll) { nextPoll = DateTime.UtcNow.AddSeconds(30); await Task.WhenAll(procs.Select(Check)); }
                var now = DateTime.Now;
                foreach (var p in procs.Where(x => x.ScheduleOn && x.Schedule.Count > 0))
                {
                    var s = StepNow(p, now); if (s == null) continue;
                    var key = $"{now:yyyy-MM-dd}|{s.At}|{s.Pct}|{string.Join(",", s.Days)}";
                    var st = Of(p.Id); if (st.LastStep == key) continue;
                    // On start-up, or after a change, the step that applies now is sent once; then each step at its time.
                    if (await SetBrightness(sys, p, s.Pct) == null) st.LastStep = key;
                }
            }
            catch (Exception e) { _log.LogWarning("LED processors: {e}", e.Message); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), ct); } catch { }
        }
    }
}
