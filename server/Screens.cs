using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace WallPro;

/// <summary>
/// Switches physical screens on and off and reads their power state (0.4).
///   PJLink class 1 (TCP 4352): projectors and many professional displays, optional MD5 password.
///   Samsung MDC (TCP 1515 or RS232): Samsung signage displays and video wall panels.
///   LG (TCP 9761 or RS232): LG signage displays, "ka" power command.
///   Wake-on-LAN: a magic packet before "on", for displays that switch their network off in standby.
/// </summary>
public class ScreenControl
{
    readonly Store _store;
    public ScreenControl(Store store) => _store = store;

    public static int DefaultPort(string protocol) => protocol switch { "pjlink" => 4352, "samsung" => 1515, "lg" => 9761, _ => 0 };

    // ---------- 28 Dec 2026 (redundant pair, step 1): which input a screen shows ----------
    /// <summary>The inputs a person can choose. Codes: Samsung MDC "input source" (0x14), LG "xb", PJLink INPT.</summary>
    public static readonly string[] InputNames = { "hdmi1", "hdmi2", "hdmi3", "hdmi4", "dp1", "dp2", "dvi" };
    static readonly Dictionary<string, (int samsung, int lg, string pjlink)> InputCodes = new()
    {
        ["hdmi1"] = (0x21, 0x90, "31"), ["hdmi2"] = (0x23, 0x91, "32"), ["hdmi3"] = (0x31, 0x92, "33"), ["hdmi4"] = (0x33, 0x93, "34"),
        ["dp1"] = (0x25, 0xC0, "35"), ["dp2"] = (0x26, 0xC1, "36"), ["dvi"] = (0x18, 0x70, "21"),
    };
    // Samsung and LG also answer with their "PC" variants of the same connectors; they count as the same input.
    static readonly Dictionary<int, string> SamsungBack = new() { [0x21] = "hdmi1", [0x22] = "hdmi1", [0x23] = "hdmi2", [0x24] = "hdmi2", [0x31] = "hdmi3", [0x32] = "hdmi3", [0x33] = "hdmi4", [0x34] = "hdmi4", [0x25] = "dp1", [0x26] = "dp2", [0x18] = "dvi", [0x1F] = "dvi" };
    static readonly Dictionary<int, string> LgBack = new() { [0x90] = "hdmi1", [0xA0] = "hdmi1", [0x91] = "hdmi2", [0xA1] = "hdmi2", [0x92] = "hdmi3", [0xA2] = "hdmi3", [0x93] = "hdmi4", [0xA3] = "hdmi4", [0xC0] = "dp1", [0xD0] = "dp1", [0xC1] = "dp2", [0xD1] = "dp2", [0x70] = "dvi", [0x80] = "dvi" };

    public static bool ValidInput(string? name) => string.IsNullOrEmpty(name) || InputCodes.ContainsKey(name) || System.Text.RegularExpressions.Regex.IsMatch(name, "^raw:[0-9A-Fa-f]{1,2}$");
    static int Raw(string name) => Convert.ToInt32(name[4..], 16);

    /// <summary>Switches a screen to an input and reads back what it shows. Returns (ok, the input it shows, message).</summary>
    public async Task<(bool ok, string? now, string line)> SetInput(Screen x, string input)
    {
        try
        {
            if (!ValidInput(input) || string.IsNullOrEmpty(input)) throw new Exception("Unknown input " + input);
            bool raw = input.StartsWith("raw:");
            switch (x.Protocol)
            {
                case "samsung": await Mdc(x, 0x14, new[] { (byte)(raw ? Raw(input) : InputCodes[input].samsung) }); break;
                case "lg": await Lg(x, $"xb {x.SetId:X2} {(raw ? Raw(input) : InputCodes[input].lg):X2}\r"); break;
                case "pjlink": await PjLink(x, $"%1INPT {(raw ? input[4..] : InputCodes[input].pjlink)}\r"); break;
                default: throw new Exception("This screen's protocol cannot change the input");
            }
            string? now = null;
            try { now = await ReadInput(x); } catch { }   // some screens answer only after they have switched
            x.InputNow = now ?? input; _store.SaveScreen(x);
            return (now == null || now == input, now, $"OK {x.Name} input {input}" + (now != null && now != input ? $" (shows {now})" : ""));
        }
        catch (Exception e) { return (false, null, $"ERR {x.Name}: {e.Message}"); }
    }

    /// <summary>Asks the screen which input it shows (null if it does not say).</summary>
    public async Task<string?> ReadInput(Screen x)
    {
        string? r = x.Protocol switch
        {
            "samsung" => (await Mdc(x, 0x14, Array.Empty<byte>())) is { Length: > 0 } d ? (SamsungBack.TryGetValue(d[0], out var n) ? n : $"raw:{d[0]:X2}") : null,
            "lg" => LgInput(await Lg(x, $"xb {x.SetId:X2} FF\r")),
            "pjlink" => (await PjLink(x, "%1INPT ?\r")) is var p && p.Contains('=') ? PjInput(p[(p.IndexOf('=') + 1)..].Trim()) : null,
            _ => null,
        };
        return r;
    }
    static string? LgInput(string reply)
    {
        var i = reply.IndexOf("OK", StringComparison.Ordinal);
        if (i < 0 || reply.Length < i + 4) return null;
        var hex = reply.Substring(i + 2, 2);
        return int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v) ? (LgBack.TryGetValue(v, out var n) ? n : $"raw:{v:X2}") : null;
    }
    static string? PjInput(string code) => InputCodes.FirstOrDefault(kv => kv.Value.pjlink == code).Key ?? (code.Length is 1 or 2 ? "raw:" + code : null);

    /// <summary>Switches every screen that has the given controller's input set (main or backup), or only the ones listed.
    /// Runs on all screens at once; returns one line per screen.</summary>
    public async Task<List<string>> SwitchTo(bool backup, Actor who, IEnumerable<string>? onlyIds = null, string why = "")
    {
        var only = onlyIds?.ToHashSet();
        var list = _store.Screens.Where(x => !string.IsNullOrEmpty(backup ? x.InputBackup : x.Input) && (only == null || only.Contains(x.Id))).ToList();
        var res = await Task.WhenAll(list.Select(x => SetInput(x, (backup ? x.InputBackup : x.Input)!)));
        if (list.Count > 0)
            _store.Log(who, "Screens", $"Switched {list.Count} screen{(list.Count == 1 ? "" : "s")} to the {(backup ? "backup" : "main")} controller's input" + (why.Length > 0 ? $" ({why})" : "") +
                (res.Any(r => !r.ok) ? $": {res.Count(r => !r.ok)} did not confirm" : ""), res.Any(r => !r.ok) ? "Warning" : "OK");
        return res.Select(r => r.line).ToList();
    }

    /// <summary>Turns screens on or off: all of them, or the ones whose id or name is given. Returns one line per screen.</summary>
    public async Task<List<string>> Power(bool on, Actor who, IEnumerable<string>? which = null)
    {
        var list = Pick(which);
        var results = await Task.WhenAll(list.Select(x => One(x, on)));
        if (list.Count > 0)
            _store.Log(who, "Screens", $"Turned {(on ? "on" : "off")} {list.Count} screen{(list.Count == 1 ? "" : "s")}" +
                (results.Any(r => !r.ok) ? $" ({results.Count(r => !r.ok)} did not answer)" : ""), results.Any(r => !r.ok) ? "Warning" : "OK");
        return results.Select(r => r.line).ToList();
    }

    public async Task<List<string>> Refresh(IEnumerable<string>? which = null)
    {
        var list = Pick(which);
        var results = await Task.WhenAll(list.Select(Query));
        return results.ToList();
    }

    List<Screen> Pick(IEnumerable<string>? which)
    {
        var all = _store.Screens.ToList();
        if (which == null) return all;
        var w = which.Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        if (w.Count == 0 || w.Any(x => x.Equals("ALL", StringComparison.OrdinalIgnoreCase))) return all;
        return all.Where(x => w.Any(k => k.Equals(x.Id, StringComparison.OrdinalIgnoreCase) || k.Equals(x.Name, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    async Task<(bool ok, string line)> One(Screen x, bool on)
    {
        try
        {
            if (on && !string.IsNullOrWhiteSpace(x.Mac)) { await WakeOnLan(x.Mac!); if (x.Protocol != "wol") await Task.Delay(1500); }
            switch (x.Protocol)
            {
                case "wol":
                    if (!on) throw new Exception("Wake-on-LAN can only switch screens on");
                    break;
                case "pjlink": await PjLink(x, on ? "%1POWR 1\r" : "%1POWR 0\r"); break;
                case "samsung": await Mdc(x, 0x11, new[] { (byte)(on ? 1 : 0) }); break;
                case "lg": await Lg(x, $"ka {x.SetId:X2} {(on ? "01" : "00")}\r"); break;
                default: throw new Exception("Unknown protocol");
            }
            Set(x, on ? "on" : "off", "");
            return (true, $"OK {x.Name} {(on ? "on" : "off")}");
        }
        catch (Exception e)
        {
            Set(x, "error", e.Message);
            return (false, $"ERR {x.Name}: {e.Message}");
        }
    }

    async Task<string> Query(Screen x)
    {
        try
        {
            string st = x.Protocol switch
            {
                "pjlink" => (await PjLink(x, "%1POWR ?\r")) switch { var r when r.EndsWith("=1") || r.EndsWith("=3") => "on", var r when r.EndsWith("=0") || r.EndsWith("=2") => "off", var r => "unknown" },
                "samsung" => (await Mdc(x, 0x11, Array.Empty<byte>())) is { Length: > 0 } d ? (d[0] == 1 ? "on" : "off") : "unknown",
                "lg" => (await Lg(x, $"ka {x.SetId:X2} FF\r")).Contains("OK01") ? "on" : "off",
                _ => x.State
            };
            Set(x, st, "");
            if (st == "on" && (!string.IsNullOrEmpty(x.Input) || !string.IsNullOrEmpty(x.InputBackup)))   // 28 Dec 2026: and its input
                try { if (await ReadInput(x) is string inp && inp != x.InputNow) { x.InputNow = inp; _store.SaveScreen(x); } } catch { }
            return $"OK {x.Name} {st}";
        }
        catch (Exception e) { Set(x, "error", e.Message); return $"ERR {x.Name}: {e.Message}"; }
    }

    void Set(Screen x, string state, string detail)
    {
        if (x.State == state && x.Detail == detail) return;
        x.State = state; x.Detail = detail; _store.SaveScreen(x);
    }

    // ---------- PJLink ----------
    async Task<string> PjLink(Screen x, string cmd)
    {
        using var c = new TcpClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await c.ConnectAsync(x.Host, x.Port > 0 ? x.Port : 4352, cts.Token);
        var s = c.GetStream();
        var greet = await ReadLine(s, cts.Token);  // "PJLINK 0" or "PJLINK 1 <random>"
        if (greet.StartsWith("PJLINK ERRA")) throw new Exception("PJLink password refused");
        var prefix = "";
        if (greet.StartsWith("PJLINK 1 "))
        {
            var pw = Secrets.Unprotect(x.Secret) ?? "";
            prefix = Convert.ToHexString(MD5.HashData(Encoding.ASCII.GetBytes(greet[9..].Trim() + pw))).ToLowerInvariant();
        }
        else if (!greet.StartsWith("PJLINK 0")) throw new Exception("Not a PJLink device");
        var b = Encoding.ASCII.GetBytes(prefix + cmd);
        await s.WriteAsync(b, cts.Token);
        var reply = await ReadLine(s, cts.Token);
        if (reply.StartsWith("PJLINK ERRA")) throw new Exception("PJLink password refused");
        if (reply.Contains("=ERR")) throw new Exception("The display refused the command (" + reply.Trim() + ")");
        return reply.Trim();
    }

    static async Task<string> ReadLine(Stream s, CancellationToken ct)
    {
        var sb = new StringBuilder(); var one = new byte[1];
        while (sb.Length < 512)
        {
            if (await s.ReadAsync(one, ct) <= 0) break;
            if (one[0] == '\r') break;
            sb.Append((char)one[0]);
        }
        return sb.ToString();
    }

    // ---------- Samsung MDC ----------
    /// <summary>Sends 0xAA cmd id len data checksum; returns the data of the acknowledgement after the command byte.</summary>
    async Task<byte[]> Mdc(Screen x, byte cmd, byte[] data)
    {
        var id = (byte)Math.Clamp(x.SetId, 0, 0xFE);
        var pkt = new List<byte> { 0xAA, cmd, id, (byte)data.Length }; pkt.AddRange(data);
        pkt.Add((byte)(pkt.Skip(1).Sum(v => v) & 0xFF));
        var reply = await Exchange(x, pkt.ToArray(), x.Port > 0 ? x.Port : 1515, r =>
        {
            // AA FF id len 'A'|'N' cmd value... checksum
            var i = Array.IndexOf(r, (byte)0xAA);
            if (i < 0 || r.Length < i + 4) return false;
            return r.Length >= i + 4 + r[i + 3] + 1;
        });
        var at = Array.IndexOf(reply, (byte)0xAA);
        if (at < 0 || reply.Length < at + 6 || reply[at + 1] != 0xFF) throw new Exception("No valid answer from the display");
        if (reply[at + 4] == (byte)'N') throw new Exception("The display refused the command (MDC NAK)");
        int len = reply[at + 3];
        return reply.Skip(at + 6).Take(Math.Max(0, len - 2)).ToArray();
    }

    // ---------- LG ----------
    async Task<string> Lg(Screen x, string cmd)
    {
        var r = await Exchange(x, Encoding.ASCII.GetBytes(cmd), x.Port > 0 ? x.Port : 9761, b => b.Contains((byte)'x'));
        var s = Encoding.ASCII.GetString(r);
        if (s.Contains("NG")) throw new Exception("The display refused the command (" + s.Trim() + ")");
        if (!s.Contains("OK")) throw new Exception("No valid answer from the display");
        return s;
    }

    // ---------- transport ----------
    async Task<byte[]> Exchange(Screen x, byte[] send, int port, Func<byte[], bool> complete)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        if (x.Transport == "serial")
        {
            if (string.IsNullOrWhiteSpace(x.SerialPort)) throw new Exception("Choose the COM port");
            return await Task.Run(() =>
            {
                using var sp = new SerialPort(x.SerialPort!, x.Baud > 0 ? x.Baud : 9600) { ReadTimeout = 2000, WriteTimeout = 2000 };
                sp.Open();
                sp.Write(send, 0, send.Length);
                var got = new List<byte>(); var until = DateTime.UtcNow.AddSeconds(2);
                while (DateTime.UtcNow < until && !complete(got.ToArray()))
                {
                    if (sp.BytesToRead > 0) { var buf = new byte[sp.BytesToRead]; sp.Read(buf, 0, buf.Length); got.AddRange(buf); }
                    else Thread.Sleep(20);
                }
                if (got.Count == 0) throw new Exception("No answer on " + x.SerialPort);
                return got.ToArray();
            }, cts.Token);
        }
        using var c = new TcpClient();
        await c.ConnectAsync(x.Host, port, cts.Token);
        var s = c.GetStream();
        await s.WriteAsync(send, cts.Token);
        var acc = new List<byte>(); var b = new byte[256];
        while (!complete(acc.ToArray()))
        {
            int n = await s.ReadAsync(b, cts.Token);
            if (n <= 0) break;
            acc.AddRange(b.Take(n));
        }
        if (acc.Count == 0) throw new Exception("No answer from " + x.Host);
        return acc.ToArray();
    }

    public static async Task WakeOnLan(string mac)
    {
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray());
        if (hex.Length != 12) throw new Exception("The MAC address must have 12 hex digits");
        var m = Convert.FromHexString(hex);
        var pkt = new byte[102];
        for (int i = 0; i < 6; i++) pkt[i] = 0xFF;
        for (int i = 1; i <= 16; i++) Buffer.BlockCopy(m, 0, pkt, i * 6, 6);
        using var u = new UdpClient { EnableBroadcast = true };
        await u.SendAsync(pkt, pkt.Length, new IPEndPoint(IPAddress.Broadcast, 9));
    }
}
