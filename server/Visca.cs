using System.Collections.Concurrent;
using System.Net.Sockets;

namespace WallPro;

/// <summary>
/// 1.7 VISCA over IP, for PTZ cameras that are not ONVIF (or whose ONVIF pan/tilt is poor): Sony's protocol on UDP
/// 52381 (with its 8-byte header), or raw VISCA on any other port (PTZOptics, Lumens, AVer, Marshall: UDP 1259 or
/// TCP 5678; "tcp:" before the address picks TCP). The address is the source's "VISCA address", e.g.
/// 192.168.1.60:52381 or tcp:192.168.1.60:5678.
/// </summary>
public static class Visca
{
    static readonly ConcurrentDictionary<string, uint> Seq = new();

    static async Task Send(string address, byte[] visca)
    {
        var tcp = address.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase);
        var a = tcp ? address[4..] : address;
        var i = a.LastIndexOf(':');
        if (i <= 0 || !int.TryParse(a[(i + 1)..], out var port)) throw new Onvif.OnvifException("The VISCA address should look like 192.168.1.60:52381.");
        var host = a[..i];
        if (tcp)
        {
            using var c = new TcpClient(); using var cts = new CancellationTokenSource(2000);
            await c.ConnectAsync(host, port, cts.Token);
            await c.GetStream().WriteAsync(visca, cts.Token);
            return;
        }
        byte[] pkt = visca;
        if (port == 52381)
        {
            // Sony VISCA over IP: type 0x0100 (command), payload length, sequence number.
            var seq = Seq.AddOrUpdate(address, 1, (_, s) => s + 1);
            pkt = new byte[8 + visca.Length];
            pkt[0] = 0x01; pkt[1] = 0x00; pkt[2] = 0; pkt[3] = (byte)visca.Length;
            pkt[4] = (byte)(seq >> 24); pkt[5] = (byte)(seq >> 16); pkt[6] = (byte)(seq >> 8); pkt[7] = (byte)seq;
            visca.CopyTo(pkt, 8);
        }
        using var u = new UdpClient();
        await u.SendAsync(pkt, pkt.Length, host, port);
    }

    /// <summary>pan, tilt, zoom: -1..1 (right, up, in are positive), as the ONVIF continuous move.</summary>
    public static async Task Move(string address, double pan, double tilt, double zoom)
    {
        byte ps = (byte)Math.Clamp(Math.Round(Math.Abs(pan) * 0x18), 1, 0x18), ts = (byte)Math.Clamp(Math.Round(Math.Abs(tilt) * 0x14), 1, 0x14);
        byte pd = pan > 0.02 ? (byte)2 : pan < -0.02 ? (byte)1 : (byte)3, td = tilt > 0.02 ? (byte)1 : tilt < -0.02 ? (byte)2 : (byte)3;
        if (pd != 3 || td != 3) await Send(address, new byte[] { 0x81, 0x01, 0x06, 0x01, ps, ts, pd, td, 0xFF });
        if (Math.Abs(zoom) > 0.02)
        {
            var sp = (byte)Math.Clamp(Math.Round(Math.Abs(zoom) * 7), 0, 7);
            await Send(address, new byte[] { 0x81, 0x01, 0x04, 0x07, (byte)((zoom > 0 ? 0x20 : 0x30) | sp), 0xFF });
        }
    }

    public static async Task Stop(string address)
    {
        await Send(address, new byte[] { 0x81, 0x01, 0x06, 0x01, 0x01, 0x01, 0x03, 0x03, 0xFF });
        await Send(address, new byte[] { 0x81, 0x01, 0x04, 0x07, 0x00, 0xFF });
    }

    public static Task Home(string address) => Send(address, new byte[] { 0x81, 0x01, 0x06, 0x04, 0xFF });
    /// <summary>Presets 0..127 (VISCA numbers them; the console shows "Preset 1" for 0).</summary>
    public static Task Recall(string address, int n) => Send(address, new byte[] { 0x81, 0x01, 0x04, 0x3F, 0x02, (byte)Math.Clamp(n, 0, 127), 0xFF });
    public static Task Store(string address, int n) => Send(address, new byte[] { 0x81, 0x01, 0x04, 0x3F, 0x01, (byte)Math.Clamp(n, 0, 127), 0xFF });
}
