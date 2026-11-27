using System.Net;
using System.Net.Sockets;
using System.Text;

namespace WallPro;

/// <summary>
/// 0.8: a small read-only SNMP agent (v1 and v2c: Get, GetNext, GetBulk) so network monitoring tools (PRTG, Zabbix,
/// Nagios, SolarWinds, LibreNMS…) can watch the controller, plus v2c traps when an alert starts or clears.
/// It answers the standard system group (1.3.6.1.2.1.1) and the Wall Pro tree described in HIPERSIGN-WALLPRO-MIB.txt.
/// Off by default; set on the System page (community, port, trap receiver).
/// </summary>
public class Snmp : BackgroundService
{
    /// <summary>
    /// Enterprise subtree. 1.3.6.1.4.1.{Pen}. Hipersign should register its own free Private Enterprise Number with
    /// IANA (https://pen.iana.org) and put it here and in the MIB; until then this placeholder is used.
    /// </summary>
    public const int Pen = 61868;
    public static readonly uint[] Root = { 1, 3, 6, 1, 4, 1, Pen, 1 };          // wallPro
    static readonly uint[] Traps = { 1, 3, 6, 1, 4, 1, Pen, 1, 0 };             // wallProTraps
    static readonly uint[] SysUpTime = { 1, 3, 6, 1, 2, 1, 1, 3, 0 };
    static readonly uint[] SnmpTrapOid = { 1, 3, 6, 1, 6, 3, 1, 1, 4, 1, 0 };

    readonly Store _store;
    readonly EngineLink _link;
    readonly Health _health;
    readonly Licence _licence;
    readonly ILogger<Snmp> _log;
    readonly DateTime _start = DateTime.UtcNow;
    public string Status { get; private set; } = "Off";
    int _requests;

    public Snmp(Store store, EngineLink link, Health health, Licence licence, ILogger<Snmp> log)
    { _store = store; _link = link; _health = health; _licence = licence; _log = log; Alerts.Raised += e => _ = Trap(e); }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var s = _store.Settings;
            if (!s.SnmpOn) { Status = "Off"; await Task.Delay(3000, ct).ContinueWith(_ => { }); continue; }
            var port = s.SnmpPort is > 0 and < 65536 ? s.SnmpPort : 161;
            UdpClient? udp = null;
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
                Status = $"Listening on UDP {port}";
                _log.LogInformation("SNMP agent on UDP {Port}", port);
                using var restart = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var sig = (s.SnmpOn, port, s.SnmpCommunity);
                _ = Task.Run(async () =>
                {   // reopen when the settings change
                    while (!restart.IsCancellationRequested)
                    {
                        await Task.Delay(2000, restart.Token).ContinueWith(_ => { });
                        var n = _store.Settings; if ((n.SnmpOn, n.SnmpPort is > 0 and < 65536 ? n.SnmpPort : 161, n.SnmpCommunity) != sig) restart.Cancel();
                    }
                });
                while (!restart.IsCancellationRequested)
                {
                    UdpReceiveResult r;
                    try { r = await udp.ReceiveAsync(restart.Token); } catch (OperationCanceledException) { break; }
                    try { var reply = Handle(r.Buffer); if (reply != null) await udp.SendAsync(reply, r.RemoteEndPoint, ct); }
                    catch (Exception e) { _log.LogDebug("SNMP: {Msg}", e.Message); }
                }
            }
            catch (SocketException e)
            {
                Status = $"UDP {port} is in use (is the Windows SNMP service running?): {e.Message}";
                _log.LogWarning("SNMP: {Status}", Status);
                await Task.Delay(30000, ct).ContinueWith(_ => { });
            }
            finally { udp?.Dispose(); }
        }
    }

    // ================= request handling =================
    byte[]? Handle(byte[] pkt)
    {
        var msg = Ber.Read(pkt, 0, out _);
        if (msg.Tag != 0x30) return null;
        var parts = msg.Children();
        if (parts.Count < 3) return null;
        var version = (int)parts[0].Int();                  // 0 = v1, 1 = v2c
        if (version is not (0 or 1)) return null;
        var community = Encoding.UTF8.GetString(parts[1].Value);
        var want = _store.Settings.SnmpCommunity;
        if (string.IsNullOrEmpty(want) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(community), Encoding.UTF8.GetBytes(want))) return null;
        var pdu = parts[2];
        var p = pdu.Children(); if (p.Count < 4) return null;
        var reqId = p[0].Int(); var a1 = (int)p[1].Int(); var a2 = (int)p[2].Int();
        var binds = p[3].Children().Select(vb => vb.Children()[0].Oid()).ToList();
        Interlocked.Increment(ref _requests);

        var mib = Build();
        var outBinds = new List<(uint[] oid, byte[] val)>();
        int err = 0, errIdx = 0;
        switch (pdu.Tag)
        {
            case 0xA0: // Get
                for (int i = 0; i < binds.Count; i++)
                {
                    var hit = mib.FirstOrDefault(m => Oids.Cmp(m.oid, binds[i]) == 0);
                    if (hit.oid != null) outBinds.Add(hit);
                    else if (version == 0) { err = 2; errIdx = i + 1; outBinds.Add((binds[i], Ber.Null())); }
                    else outBinds.Add((binds[i], new byte[] { 0x80, 0 }));   // noSuchObject
                }
                break;
            case 0xA1: // GetNext
                for (int i = 0; i < binds.Count; i++)
                {
                    var next = Next(mib, binds[i]);
                    if (next.oid != null) outBinds.Add(next);
                    else if (version == 0) { err = 2; errIdx = i + 1; outBinds.Add((binds[i], Ber.Null())); }
                    else outBinds.Add((binds[i], new byte[] { 0x82, 0 }));   // endOfMibView
                }
                break;
            case 0xA5 when version == 1: // GetBulk: a1 = non-repeaters, a2 = max-repetitions
            {
                int nonRep = Math.Clamp(a1, 0, binds.Count), maxRep = Math.Clamp(a2, 0, 50);
                for (int i = 0; i < nonRep; i++) { var n = Next(mib, binds[i]); outBinds.Add(n.oid != null ? n : (binds[i], new byte[] { 0x82, 0 })); }
                var cur = binds.Skip(nonRep).ToList();
                for (int r = 0; r < maxRep && cur.Count > 0 && outBinds.Count < 200; r++)
                    for (int i = 0; i < cur.Count; i++)
                    {
                        var n = Next(mib, cur[i]);
                        if (n.oid != null) { outBinds.Add(n); cur[i] = n.oid; } else outBinds.Add((cur[i], new byte[] { 0x82, 0 }));
                    }
                break;
            }
            case 0xA3: // Set: read-only agent
                err = version == 0 ? 2 : 17; errIdx = 1;   // noSuchName / notWritable
                outBinds.AddRange(binds.Select(b => (b, Ber.Null())));
                break;
            default: return null;
        }
        var resp = Ber.Tlv(0xA2, Ber.Cat(Ber.Int(reqId), Ber.Int(err), Ber.Int(errIdx), Ber.Seq(outBinds.Select(b => Ber.Seq(Ber.Oid(b.oid), b.val)).ToArray())));
        return Ber.Seq(Ber.Int(version), Ber.Str(community), resp);
    }

    static (uint[] oid, byte[] val) Next(List<(uint[] oid, byte[] val)> mib, uint[] after)
    {
        foreach (var m in mib) if (Oids.Cmp(m.oid, after) > 0) return m;
        return (null!, null!);
    }

    uint Ticks() => (uint)((DateTime.UtcNow - _start).TotalMilliseconds / 10);

    static uint[] O(uint[] baseOid, params uint[] tail) => baseOid.Concat(tail).ToArray();

    /// <summary>The whole tree, sorted, built fresh for each request (it is small).</summary>
    List<(uint[] oid, byte[] val)> Build()
    {
        var l = new List<(uint[], byte[])>();
        var s = _store.Settings; var h = _health.Now; var lic = _licence.Current();
        var ver = typeof(Snmp).Assembly.GetName().Version?.ToString(3) ?? "";
        uint[] sys = { 1, 3, 6, 1, 2, 1, 1 };
        l.Add((O(sys, 1, 0), Ber.Str($"Hipersign Wall Pro {ver} video wall controller on {h.Os}")));
        l.Add((O(sys, 2, 0), Ber.Oid(Root)));
        l.Add((O(sys, 3, 0), Ber.Ticks(Ticks())));
        l.Add((O(sys, 4, 0), Ber.Str(s.SnmpContact)));
        l.Add((O(sys, 5, 0), Ber.Str(Environment.MachineName)));
        l.Add((O(sys, 6, 0), Ber.Str(s.SnmpLocation)));
        l.Add((O(sys, 7, 0), Ber.Int(72)));

        var problems = Alerts.Active;
        var lay = _store.OnWallLayout;
        var g = O(Root, 1);
        l.Add((O(g, 1, 0), Ber.Str(ver)));
        l.Add((O(g, 2, 0), Ber.Str(lic.State)));
        l.Add((O(g, 3, 0), Ber.Int(_link.Connected ? 1 : 2)));
        l.Add((O(g, 4, 0), Ber.Str(lay?.Name ?? "")));
        l.Add((O(g, 5, 0), Ber.Gauge((uint)Math.Max(0, Math.Round(Fps())))));
        l.Add((O(g, 6, 0), Ber.Int(!_link.Connected && OperatingSystem.IsWindows() ? 3 : problems.Count > 0 ? 2 : 1)));
        l.Add((O(g, 7, 0), Ber.Gauge((uint)problems.Count)));
        l.Add((O(g, 8, 0), Ber.Str(_store.Wall.Name)));
        l.Add((O(g, 9, 0), Ber.Gauge((uint)(_store.Wall.Cols * _store.Wall.Rows))));

        var hw = O(Root, 2);
        static uint U(double? v) => (uint)Math.Max(0, Math.Round(v ?? 0));
        var gpu = h.Gpus.FirstOrDefault();
        var sysDisk = h.Disks.FirstOrDefault();
        l.Add((O(hw, 1, 0), Ber.Gauge(U(h.CpuLoad))));
        l.Add((O(hw, 2, 0), Ber.Int((long)Math.Round(h.CpuTemp ?? 0))));
        l.Add((O(hw, 3, 0), Ber.Gauge(U(h.MemUsedPct))));
        l.Add((O(hw, 4, 0), Ber.Gauge(U(gpu?.Load))));
        l.Add((O(hw, 5, 0), Ber.Int((long)Math.Round(gpu?.Temp ?? 0))));
        l.Add((O(hw, 6, 0), Ber.Gauge(gpu?.MemTotalMb > 0 ? U(100 * gpu.MemUsedMb / gpu.MemTotalMb) : 0)));
        l.Add((O(hw, 7, 0), Ber.Gauge(U(sysDisk?.FreePct))));
        l.Add((O(hw, 8, 0), Ber.Ticks((uint)Math.Min(uint.MaxValue, h.UptimeSec * 100))));
        l.Add((O(hw, 9, 0), Ber.Str(gpu?.Name ?? "")));
        l.Add((O(hw, 10, 0), Ber.Str(h.Cpu)));

        // Sources table: wallProSourceEntry = Root.3.1.<column>.<index>
        var src = _store.Sources.ToList();
        var onWall = new HashSet<string>(lay?.Wins.Select(w => w.Src) ?? Enumerable.Empty<string>());
        var cols = new Func<Source, int, byte[]>[]
        {
            (x, i) => Ber.Int(i), (x, i) => Ber.Str(x.Name), (x, i) => Ber.Str(x.Type), (x, i) => Ber.Str(x.State ?? ""),
            (x, i) => Ber.Int(StateCode(x.State)), (x, i) => Ber.Str(x.Fmt ?? ""), (x, i) => Ber.Int(onWall.Contains(x.Id) ? 1 : 2), (x, i) => Ber.Str(x.Id)
        };
        for (uint c = 0; c < cols.Length; c++)
            for (int i = 0; i < src.Count; i++) l.Add((O(Root, 3, 1, c + 1, (uint)(i + 1)), cols[c](src[i], i + 1)));

        // Screens table: Root.4.1.<column>.<index>
        var scr = _store.Screens.ToList();
        for (int i = 0; i < scr.Count; i++) l.Add((O(Root, 4, 1, 1, (uint)(i + 1)), Ber.Int(i + 1)));
        for (int i = 0; i < scr.Count; i++) l.Add((O(Root, 4, 1, 2, (uint)(i + 1)), Ber.Str(scr[i].Name)));
        for (int i = 0; i < scr.Count; i++) l.Add((O(Root, 4, 1, 3, (uint)(i + 1)), Ber.Str(scr[i].State ?? "")));
        for (int i = 0; i < scr.Count; i++) l.Add((O(Root, 4, 1, 4, (uint)(i + 1)), Ber.Str(scr[i].Detail ?? "")));

        // Active problems table: Root.5.1.<column>.<index>
        for (int i = 0; i < problems.Count; i++) l.Add((O(Root, 5, 1, 1, (uint)(i + 1)), Ber.Int(i + 1)));
        for (int i = 0; i < problems.Count; i++) l.Add((O(Root, 5, 1, 2, (uint)(i + 1)), Ber.Str(problems[i].Kind)));
        for (int i = 0; i < problems.Count; i++) l.Add((O(Root, 5, 1, 3, (uint)(i + 1)), Ber.Str(problems[i].Name)));
        for (int i = 0; i < problems.Count; i++) l.Add((O(Root, 5, 1, 4, (uint)(i + 1)), Ber.Str(problems[i].Detail)));

        l.Sort((a, b) => Oids.Cmp(a.Item1, b.Item1));
        return l;
    }

    double Fps() { try { return _link.Status?["fps"]?.GetValue<double>() ?? 0; } catch { return 0; } }

    public static int StateCode(string? s) => s switch
    {
        "playing" or "ok" => 1, "connecting" => 2, "nosignal" => 3, "error" or "unsupported" => 4, _ => 5
    };

    // ================= traps =================
    /// <summary>Sends a v2c trap for an alert that started (wallProProblem) or cleared (wallProCleared).</summary>
    public async Task Trap(Alerts.AlertEvent e)
    {
        var s = _store.Settings;
        if (!s.SnmpOn || string.IsNullOrWhiteSpace(s.SnmpTrapHost)) return;
        try
        {
            var trapOid = O(Traps, e.Ok ? 2u : 1u);
            var binds = new[]
            {
                Ber.Seq(Ber.Oid(SysUpTime), Ber.Ticks(Ticks())),
                Ber.Seq(Ber.Oid(SnmpTrapOid), Ber.Oid(trapOid)),
                Ber.Seq(Ber.Oid(O(Root, 6, 1, 0)), Ber.Str(e.Kind)),
                Ber.Seq(Ber.Oid(O(Root, 6, 2, 0)), Ber.Str(e.Name)),
                Ber.Seq(Ber.Oid(O(Root, 6, 3, 0)), Ber.Str(e.Detail)),
                Ber.Seq(Ber.Oid(O(Root, 6, 4, 0)), Ber.Str(Environment.MachineName)),
            };
            var pdu = Ber.Tlv(0xA7, Ber.Cat(Ber.Int(Random.Shared.Next(1, int.MaxValue)), Ber.Int(0), Ber.Int(0), Ber.Seq(binds)));
            var pkt = Ber.Seq(Ber.Int(1), Ber.Str(s.SnmpCommunity), pdu);
            using var u = new UdpClient();
            var host = s.SnmpTrapHost.Trim(); var port = 162;
            var colon = host.LastIndexOf(':');
            if (colon > 0 && int.TryParse(host[(colon + 1)..], out var p)) { port = p; host = host[..colon]; }
            await u.SendAsync(pkt, pkt.Length, host, port);
        }
        catch (Exception x) { _log.LogWarning("SNMP trap: {Msg}", x.Message); }
    }
}

/// <summary>OID ordering (lexicographic by arc).</summary>
public static class Oids
{
    public static int Cmp(uint[] a, uint[] b)
    {
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++) if (a[i] != b[i]) return a[i].CompareTo(b[i]);
        return a.Length.CompareTo(b.Length);
    }
    public static string Str(uint[] o) => string.Join(".", o);
}

/// <summary>Just enough BER for SNMP.</summary>
public static class Ber
{
    public class Node
    {
        public byte Tag; public byte[] Value = Array.Empty<byte>();
        public List<Node> Children() { var l = new List<Node>(); int i = 0; while (i < Value.Length) { l.Add(Read(Value, i, out var n)); i = n; } return l; }
        public long Int() { long v = Value.Length > 0 && (Value[0] & 0x80) != 0 ? -1 : 0; foreach (var b in Value) v = (v << 8) | b; return v; }
        public uint[] Oid()
        {
            var o = new List<uint>(); if (Value.Length == 0) return o.ToArray();
            o.Add((uint)(Value[0] / 40)); o.Add((uint)(Value[0] % 40));
            uint cur = 0; for (int i = 1; i < Value.Length; i++) { cur = (cur << 7) | (uint)(Value[i] & 0x7f); if ((Value[i] & 0x80) == 0) { o.Add(cur); cur = 0; } }
            return o.ToArray();
        }
    }

    public static Node Read(byte[] b, int at, out int next)
    {
        if (at + 2 > b.Length) throw new FormatException("short");
        var tag = b[at]; int len = b[at + 1], i = at + 2;
        if ((len & 0x80) != 0)
        {
            int n = len & 0x7f; if (n is 0 or > 3 || i + n > b.Length) throw new FormatException("length");
            len = 0; for (int k = 0; k < n; k++) len = (len << 8) | b[i++];
        }
        if (len < 0 || i + len > b.Length) throw new FormatException("overrun");
        next = i + len;
        return new Node { Tag = tag, Value = b[i..(i + len)] };
    }

    public static byte[] Tlv(byte tag, byte[] v)
    {
        byte[] len = v.Length < 128 ? new[] { (byte)v.Length } : v.Length < 256 ? new byte[] { 0x81, (byte)v.Length } : new byte[] { 0x82, (byte)(v.Length >> 8), (byte)v.Length };
        return Cat(new[] { tag }, len, v);
    }
    public static byte[] Cat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
    public static byte[] Seq(params byte[][] items) => Tlv(0x30, Cat(items));
    public static byte[] Null() => new byte[] { 0x05, 0 };
    public static byte[] Str(string s) => Tlv(0x04, Encoding.UTF8.GetBytes(s ?? ""));
    public static byte[] Int(long v)
    {
        var bytes = new List<byte>();
        do { bytes.Insert(0, (byte)(v & 0xff)); v >>= 8; } while (!(v == 0 && (bytes[0] & 0x80) == 0) && !(v == -1 && (bytes[0] & 0x80) != 0));
        return Tlv(0x02, bytes.ToArray());
    }
    static byte[] Unsigned(byte tag, uint v)
    {
        var bytes = new List<byte>(); ulong x = v;
        do { bytes.Insert(0, (byte)(x & 0xff)); x >>= 8; } while (x != 0);
        if ((bytes[0] & 0x80) != 0) bytes.Insert(0, 0);
        return Tlv(tag, bytes.ToArray());
    }
    public static byte[] Gauge(uint v) => Unsigned(0x42, v);
    public static byte[] Ticks(uint v) => Unsigned(0x43, v);
    public static byte[] Oid(uint[] o)
    {
        var b = new List<byte> { (byte)(o[0] * 40 + o[1]) };
        foreach (var arc in o.Skip(2))
        {
            var stack = new Stack<byte>(); var x = arc; stack.Push((byte)(x & 0x7f)); x >>= 7;
            while (x > 0) { stack.Push((byte)(0x80 | (x & 0x7f))); x >>= 7; }
            b.AddRange(stack);
        }
        return Tlv(0x06, b.ToArray());
    }
}
