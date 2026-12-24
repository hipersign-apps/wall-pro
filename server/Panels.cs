using System.Collections.Concurrent;
using System.IO.Ports;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace WallPro;

/// <summary>
/// 0.9 touch panels. A tablet opens /panel and shows a six-digit code; an editor types the code in the console
/// (Meeting room → Touch panels) and the tablet receives its own key. No passwords are typed on the tablet.
/// </summary>
public class Panels
{
    record Pair(string Code, DateTime Created, string Ip) { public string? Key; public string? Name; }
    readonly ConcurrentDictionary<string, Pair> _pairs = new();
    readonly Store _store;
    public Panels(Store store) { _store = store; }

    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    void Prune() { foreach (var kv in _pairs) if (DateTime.UtcNow - kv.Value.Created > TimeSpan.FromMinutes(15)) _pairs.TryRemove(kv.Key, out _); }

    /// <summary>A tablet asks to be paired: returns an id to poll and the code to show.</summary>
    public (string id, string code)? Start(string ip)
    {
        Prune();
        if (_pairs.Count >= 30 || _pairs.Values.Count(p => p.Ip == ip) >= 3) return null;
        string code;
        do code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"); while (_pairs.Values.Any(p => p.Code == code));
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _pairs[id] = new Pair(code, DateTime.UtcNow, ip);
        return (id, code);
    }

    /// <summary>The tablet polls; once paired it gets its key exactly once.</summary>
    public object? Poll(string id)
    {
        Prune();
        if (!_pairs.TryGetValue(id, out var p)) return null;
        if (p.Key == null) return new { state = "waiting", code = p.Code };
        _pairs.TryRemove(id, out _);
        return new { state = "paired", key = p.Key, name = p.Name };
    }

    /// <summary>An editor typed the code shown on a tablet.</summary>
    public Panel? Approve(string code, string name, Actor who)
    {
        Prune();
        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        var kv = _pairs.FirstOrDefault(x => x.Value.Code == code && x.Value.Key == null);
        if (kv.Value == null) return null;
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var panel = new Panel { Id = Store.NewId("tp"), Name = name, KeyHash = Hash(key), Ip = kv.Value.Ip, LastSeen = DateTime.UtcNow };
        _store.SavePanel(panel);
        kv.Value.Key = key; kv.Value.Name = name;
        _store.Log(who, "Room", $"Paired touch panel {name} ({kv.Value.Ip})");
        return panel;
    }

    /// <summary>24 Dec 2026 (Simulator): a virtual door panel, paired at once.</summary>
    public (Panel panel, string key) SimPanel(string name, string? space, Actor who)
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var panel = new Panel { Id = Store.NewId("tp"), Name = name, KeyHash = Hash(key), Ip = "simulator", LastSeen = DateTime.UtcNow, Mode = "door", Space = space, Sim = true, SimKey = key };
        _store.SavePanel(panel); _store.Log(who, "Simulator", $"Made the virtual door panel {name}");
        return (panel, key);
    }

    // PIN for the panel's settings: a few tries a minute per panel.
    readonly ConcurrentDictionary<string, (int n, DateTime t)> _tries = new();
    public bool CheckPin(string panelId, string pin)
    {
        var now = DateTime.UtcNow;
        var t = _tries.GetOrAdd(panelId, (0, now));
        if (now - t.t > TimeSpan.FromMinutes(1)) t = (0, now);
        if (t.n >= 5) return false;
        var ok = _store.Settings.PanelPinHash.Length > 0 && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash("pin:" + pin)), Encoding.ASCII.GetBytes(_store.Settings.PanelPinHash));
        _tries[panelId] = ok ? (0, now) : (t.n + 1, t.t);
        return ok;
    }
}

/// <summary>0.9: sends a room button's commands to equipment: lighting, blinds, projectors, matrix switchers, relays.</summary>
public class Devices
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    readonly IServiceProvider _sp;
    public Devices(IServiceProvider sp) { _sp = sp; }

    /// <summary>Text with \r \n \t \\ and \xHH escapes, as most room equipment manuals write their commands.</summary>
    public static byte[] Unescape(string s)
    {
        var o = new List<byte>();
        for (int i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                var n = s[++i];
                switch (n)
                {
                    case 'r': o.Add(13); continue;
                    case 'n': o.Add(10); continue;
                    case 't': o.Add(9); continue;
                    case '\\': o.Add((byte)'\\'); continue;
                    case 'x' when i + 2 < s.Length && Uri.IsHexDigit(s[i + 1]) && Uri.IsHexDigit(s[i + 2]):
                        o.Add(Convert.ToByte(s.Substring(i + 1, 2), 16)); i += 2; continue;
                    default: o.Add((byte)'\\'); o.Add((byte)n); continue;
                }
            }
            o.AddRange(Encoding.UTF8.GetBytes(c.ToString()));
        }
        return o.ToArray();
    }

    static string Show(byte[] b, int n)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < n && i < 80; i++) sb.Append(b[i] is >= 32 and < 127 ? ((char)b[i]).ToString() : $"\\x{b[i]:X2}");
        return sb.ToString();
    }

    static (string host, int port) HostPort(string t)
    {
        var i = t.LastIndexOf(':');
        if (i <= 0 || !int.TryParse(t[(i + 1)..], out var port) || port is < 1 or > 65535) throw new ArgumentException("Write the address as host:port, for example 192.168.1.50:23.");
        return (t[..i].Trim('[', ']'), port);
    }

    public async Task<string> Run(DeviceAction a, Actor who)
    {
        if (a.DelayMs > 0) await Task.Delay(Math.Min(a.DelayMs, 10000));
        switch (a.Kind)
        {
            case "tcp":
            {
                var (h, p) = HostPort(a.Target);
                using var c = new TcpClient();
                using var cts = new CancellationTokenSource(3000);
                await c.ConnectAsync(h, p, cts.Token);
                var s = c.GetStream(); var data = Unescape(a.Data);
                await s.WriteAsync(data, cts.Token);
                var buf = new byte[256]; var n = 0;
                try { using var rc = new CancellationTokenSource(700); n = await s.ReadAsync(buf, rc.Token); } catch (OperationCanceledException) { }
                return n > 0 ? $"sent {data.Length} bytes, reply: {Show(buf, n)}" : $"sent {data.Length} bytes";
            }
            case "udp":
            {
                var (h, p) = HostPort(a.Target);
                using var u = new UdpClient(); var data = Unescape(a.Data);
                await u.SendAsync(data, data.Length, h, p);
                return $"sent {data.Length} bytes";
            }
            case "serial":
            {
                var data = Unescape(a.Data);
                using var port = new SerialPort(a.Target, a.Baud is > 0 and <= 921600 ? a.Baud : 9600, Parity.None, 8, StopBits.One) { ReadTimeout = 500, WriteTimeout = 1000 };
                port.Open(); port.Write(data, 0, data.Length);
                await Task.Delay(300);
                var n = port.BytesToRead; var buf = new byte[Math.Min(n, 256)]; if (n > 0) port.Read(buf, 0, buf.Length);
                return n > 0 ? $"sent {data.Length} bytes, reply: {Show(buf, buf.Length)}" : $"sent {data.Length} bytes";
            }
            case "http":
            {
                if (!Uri.TryCreate(a.Target, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) throw new ArgumentException("Write a full address starting with http:// or https://.");
                var m = a.Method?.ToUpperInvariant() is "POST" or "PUT" ? new HttpMethod(a.Method.ToUpperInvariant()) : HttpMethod.Get;
                using var req = new HttpRequestMessage(m, uri);
                if (m != HttpMethod.Get && a.Data.Length > 0)
                    req.Content = new StringContent(a.Data, Encoding.UTF8, a.Data.TrimStart().StartsWith('{') || a.Data.TrimStart().StartsWith('[') ? "application/json" : "text/plain");
                if (!string.IsNullOrEmpty(uri.UserInfo))
                    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.UnescapeDataString(uri.UserInfo))));
                using var r = await Http.SendAsync(req);
                return $"HTTP {(int)r.StatusCode} {r.ReasonPhrase}";
            }
            case "wol": await ScreenControl.WakeOnLan(a.Target); return "wake-up sent";
            case "command": return _sp.GetRequiredService<Commands>().Run(a.Data, who);
            default: throw new ArgumentException("Unknown kind of action.");
        }
    }

    /// <summary>Runs every step of a button in order; one failing step does not stop the others.</summary>
    public async Task<List<string>> Press(RoomButton b, Actor who)
    {
        var res = new List<string>();
        foreach (var a in b.Actions)
            try { res.Add(await Run(a, who)); }
            catch (Exception e) { res.Add("failed: " + (e is AggregateException ae ? ae.InnerException?.Message : e.Message)); }
        _sp.GetRequiredService<Store>().Log(who, "Room", $"Room control: {b.Group} · {b.Label}" + (res.Any(r => r.StartsWith("failed")) ? " (" + string.Join("; ", res.Where(r => r.StartsWith("failed"))) + ")" : ""));
        return res;
    }
}
