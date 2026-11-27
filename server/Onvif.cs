using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace WallPro;

/// <summary>
/// 0.8: ONVIF IP cameras. Finds cameras on the network (WS-Discovery), reads their stream addresses (media
/// profiles) so they can be added as sources with one click, and moves pan/tilt/zoom cameras (continuous move,
/// stop, presets, home). Works with Axis, Hikvision, Dahua, Hanwha, Bosch, Uniview, Sony and most other brands
/// that support ONVIF Profile S. Sign-in: WS-Security UsernameToken digest, with HTTP Digest/Basic as well.
/// </summary>
public class Onvif
{
    readonly ILogger<Onvif> _log;
    // Camera clock minus ours, per device: the sign-in digest carries a time the camera checks.
    readonly ConcurrentDictionary<string, TimeSpan> _skew = new();
    readonly ConcurrentDictionary<string, (string? media, string? ptz)> _services = new();
    // Continuous moves are stopped by the server too, in case the console never sends Stop.
    readonly ConcurrentDictionary<string, CancellationTokenSource> _moves = new();

    public Onvif(ILogger<Onvif> log) => _log = log;

    public record Found(string Address, string Name, string Hardware, string Ip, List<string> XAddrs);
    public record Profile(string Token, string Name, int Width, int Height, string Encoding, bool Ptz, string? StreamUri, string? SnapshotUri);
    public record DeviceInfo(string Manufacturer, string Model, string Firmware, string Serial, List<Profile> Profiles, bool HasPtz);
    public record Preset(string Token, string Name);

    // ================= discovery =================

    /// <summary>WS-Discovery probe on every IPv4 network, answers collected for a few seconds.</summary>
    public async Task<List<Found>> Discover(int seconds = 3)
    {
        var found = new ConcurrentDictionary<string, Found>();
        var locals = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.SupportsMulticast)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        if (locals.Count == 0) locals.Add(IPAddress.Any);
        var tasks = locals.Select(async local =>
        {
            try
            {
                using var udp = new UdpClient(new IPEndPoint(local, 0));
                udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 2);
                var msg = Encoding.UTF8.GetBytes(Probe());
                var group = new IPEndPoint(IPAddress.Parse(Environment.GetEnvironmentVariable("WALLPRO_ONVIF_PROBE_TO") ?? "239.255.255.250"), 3702);
                await udp.SendAsync(msg, msg.Length, group);
                await Task.Delay(150); await udp.SendAsync(msg, msg.Length, group);   // UDP: send twice
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
                while (!cts.IsCancellationRequested)
                {
                    UdpReceiveResult r;
                    try { r = await udp.ReceiveAsync(cts.Token); } catch (OperationCanceledException) { break; }
                    try
                    {
                        var x = XDocument.Parse(Encoding.UTF8.GetString(r.Buffer));
                        foreach (var m in x.Descendants().Where(e => e.Name.LocalName == "ProbeMatch"))
                        {
                            var xaddrs = (Child(m, "XAddrs") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                            if (xaddrs.Count == 0) continue;
                            var scopes = (Child(m, "Scopes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            string Scope(string kind) => Uri.UnescapeDataString(scopes.FirstOrDefault(s => s.Contains("/" + kind + "/"))?.Split("/" + kind + "/").Last() ?? "");
                            var addr = Child(m, "Address") ?? xaddrs[0];
                            // Prefer the address on the network that answered.
                            var best = xaddrs.FirstOrDefault(u => u.Contains(r.RemoteEndPoint.Address.ToString())) ?? xaddrs[0];
                            found[addr] = new Found(addr, Scope("name").Replace('_', ' '), Scope("hardware"), r.RemoteEndPoint.Address.ToString(),
                                new[] { best }.Concat(xaddrs.Where(u => u != best)).ToList());
                        }
                    }
                    catch { }   // not an ONVIF answer
                }
            }
            catch (Exception e) { _log.LogDebug("ONVIF discovery on {Local}: {Msg}", local, e.Message); }
        });
        await Task.WhenAll(tasks);
        return found.Values.OrderBy(f => f.Ip, StringComparer.Ordinal).ToList();
    }

    static string Probe() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" " +
        "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header>" +
        $"<w:MessageID>uuid:{Guid.NewGuid()}</w:MessageID><w:To e:mustUnderstand=\"true\">urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To>" +
        "<w:Action e:mustUnderstand=\"true\">http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header>" +
        "<e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>";

    // ================= device and media =================

    /// <summary>Signs in and reads the camera: maker, model, and each stream profile with its RTSP address.</summary>
    public async Task<DeviceInfo> Inspect(string xaddr, string? user, string? pass)
    {
        CheckUrl(xaddr);
        await Clock(xaddr);
        var info = await Call(xaddr, user, pass, "<tds:GetDeviceInformation xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");
        var (media, ptz) = await Services(xaddr, user, pass);
        var profiles = new List<Profile>();
        var pr = await Call(media ?? xaddr, user, pass, "<trt:GetProfiles xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\"/>");
        foreach (var p in pr.Descendants().Where(e => e.Name.LocalName == "Profiles"))
        {
            var token = (string?)p.Attribute("token") ?? ""; if (token.Length == 0) continue;
            var enc = p.Descendants().FirstOrDefault(e => e.Name.LocalName == "VideoEncoderConfiguration");
            var res = enc?.Descendants().FirstOrDefault(e => e.Name.LocalName == "Resolution");
            int.TryParse(Child(res, "Width"), out var w); int.TryParse(Child(res, "Height"), out var h);
            string? uri = null, snap = null;
            try
            {
                var su = await Call(media ?? xaddr, user, pass,
                    "<trt:GetStreamUri xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\" xmlns:tt=\"http://www.onvif.org/ver10/schema\"><trt:StreamSetup><tt:Stream>RTP-Unicast</tt:Stream>" +
                    $"<tt:Transport><tt:Protocol>RTSP</tt:Protocol></tt:Transport></trt:StreamSetup><trt:ProfileToken>{X(token)}</trt:ProfileToken></trt:GetStreamUri>");
                uri = su.Descendants().FirstOrDefault(e => e.Name.LocalName == "Uri")?.Value.Trim();
            }
            catch (Exception e) { _log.LogDebug("ONVIF stream URI {Token}: {Msg}", token, e.Message); }
            try
            {
                var sn = await Call(media ?? xaddr, user, pass, $"<trt:GetSnapshotUri xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\"><trt:ProfileToken>{X(token)}</trt:ProfileToken></trt:GetSnapshotUri>");
                snap = sn.Descendants().FirstOrDefault(e => e.Name.LocalName == "Uri")?.Value.Trim();
            }
            catch { }
            profiles.Add(new Profile(token, (string?)p.Elements().FirstOrDefault(e => e.Name.LocalName == "Name") ?? token, w, h, Child(enc, "Encoding") ?? "",
                p.Elements().Any(e => e.Name.LocalName == "PTZConfiguration") && ptz != null, uri, snap));
        }
        return new DeviceInfo(Child(info, "Manufacturer") ?? "", Child(info, "Model") ?? "", Child(info, "FirmwareVersion") ?? "", Child(info, "SerialNumber") ?? "",
            profiles.OrderByDescending(p => p.Width * p.Height).ToList(), ptz != null);
    }

    async Task<(string? media, string? ptz)> Services(string xaddr, string? user, string? pass)
    {
        if (_services.TryGetValue(xaddr, out var s)) return s;
        string? media = null, ptz = null;
        try
        {
            var caps = await Call(xaddr, user, pass, "<tds:GetCapabilities xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"><tds:Category>All</tds:Category></tds:GetCapabilities>");
            string? Addr(string section) => caps.Descendants().FirstOrDefault(e => e.Name.LocalName == section)?.Elements().FirstOrDefault(e => e.Name.LocalName == "XAddr")?.Value.Trim();
            media = Addr("Media"); ptz = Addr("PTZ");
        }
        catch (Exception e) { _log.LogDebug("ONVIF capabilities: {Msg}", e.Message); }
        // Cameras behind NAT or with a second address report their own idea of the host: keep the one we reached.
        media = SameHost(media, xaddr); ptz = SameHost(ptz, xaddr);
        if (media != null || ptz != null) _services[xaddr] = (media, ptz);   // a failed read is tried again next time
        return (media, ptz);
    }

    static string? SameHost(string? u, string xaddr)
    {
        if (u == null || !Uri.TryCreate(u, UriKind.Absolute, out var a) || !Uri.TryCreate(xaddr, UriKind.Absolute, out var b)) return u;
        return new UriBuilder(a) { Host = b.Host, Port = a.Port == 80 && b.Port != 80 ? b.Port : a.Port }.Uri.ToString();
    }

    /// <summary>Reads the camera's clock (no sign-in needed) so the digest's time matches it.</summary>
    async Task Clock(string xaddr)
    {
        if (_skew.ContainsKey(DeviceKey(xaddr))) return;
        try
        {
            var r = await Call(xaddr, null, null, "<tds:GetSystemDateAndTime xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");
            var utc = r.Descendants().FirstOrDefault(e => e.Name.LocalName == "UTCDateTime");
            int G(string part, string n) { int.TryParse(Child(utc?.Elements().FirstOrDefault(e => e.Name.LocalName == part), n), out var v); return v; }
            if (utc != null)
            {
                var cam = new DateTime(G("Date", "Year"), G("Date", "Month"), G("Date", "Day"), G("Time", "Hour"), G("Time", "Minute"), G("Time", "Second"), DateTimeKind.Utc);
                _skew[DeviceKey(xaddr)] = cam - DateTime.UtcNow;
                return;
            }
        }
        catch { }
        _skew[DeviceKey(xaddr)] = TimeSpan.Zero;
    }

    // ================= PTZ =================

    public async Task Move(string xaddr, string? user, string? pass, string profile, double pan, double tilt, double zoom, string key)
    {
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) throw new OnvifException("This camera does not report pan, tilt or zoom.");
        await Clock(xaddr);
        pan = Math.Clamp(pan, -1, 1); tilt = Math.Clamp(tilt, -1, 1); zoom = Math.Clamp(zoom, -1, 1);
        var ic = System.Globalization.CultureInfo.InvariantCulture;
        await Call(ptz, user, pass,
            $"<tptz:ContinuousMove xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\" xmlns:tt=\"http://www.onvif.org/ver10/schema\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken><tptz:Velocity>" +
            $"<tt:PanTilt x=\"{pan.ToString("0.###", ic)}\" y=\"{tilt.ToString("0.###", ic)}\"/><tt:Zoom x=\"{zoom.ToString("0.###", ic)}\"/></tptz:Velocity><tptz:Timeout>PT10S</tptz:Timeout></tptz:ContinuousMove>");
        // Safety stop after 10 seconds in case nobody sends Stop (a dropped connection, a closed tablet).
        if (_moves.TryRemove(key, out var old)) old.Cancel();
        var cts = new CancellationTokenSource(); _moves[key] = cts;
        _ = Task.Delay(10000, cts.Token).ContinueWith(async t => { if (!t.IsCanceled) { _moves.TryRemove(key, out _); try { await Stop(xaddr, user, pass, profile, key); } catch { } } });
    }

    public async Task Stop(string xaddr, string? user, string? pass, string profile, string key)
    {
        if (_moves.TryRemove(key, out var c)) c.Cancel();
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) throw new OnvifException("This camera does not report pan, tilt or zoom.");
        await Call(ptz, user, pass, $"<tptz:Stop xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken><tptz:PanTilt>true</tptz:PanTilt><tptz:Zoom>true</tptz:Zoom></tptz:Stop>");
    }

    public async Task<List<Preset>> Presets(string xaddr, string? user, string? pass, string profile)
    {
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) return new();
        await Clock(xaddr);
        var r = await Call(ptz, user, pass, $"<tptz:GetPresets xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken></tptz:GetPresets>");
        return r.Descendants().Where(e => e.Name.LocalName == "Preset")
            .Select(p => new Preset((string?)p.Attribute("token") ?? "", Child(p, "Name") ?? (string?)p.Attribute("token") ?? ""))
            .Where(p => p.Token.Length > 0).ToList();
    }

    public async Task GotoPreset(string xaddr, string? user, string? pass, string profile, string token)
    {
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) throw new OnvifException("This camera does not report pan, tilt or zoom.");
        await Clock(xaddr);
        await Call(ptz, user, pass, $"<tptz:GotoPreset xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken><tptz:PresetToken>{X(token)}</tptz:PresetToken></tptz:GotoPreset>");
    }

    public async Task<string> SavePreset(string xaddr, string? user, string? pass, string profile, string name, string? token)
    {
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) throw new OnvifException("This camera does not report pan, tilt or zoom.");
        await Clock(xaddr);
        var r = await Call(ptz, user, pass, $"<tptz:SetPreset xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken>" +
            $"<tptz:PresetName>{X(name)}</tptz:PresetName>{(token != null ? $"<tptz:PresetToken>{X(token)}</tptz:PresetToken>" : "")}</tptz:SetPreset>");
        return r.Descendants().FirstOrDefault(e => e.Name.LocalName == "PresetToken")?.Value ?? token ?? "";
    }

    public async Task Home(string xaddr, string? user, string? pass, string profile)
    {
        var (_, ptz) = await Services(xaddr, user, pass);
        if (ptz == null) throw new OnvifException("This camera does not report pan, tilt or zoom.");
        await Clock(xaddr);
        await Call(ptz, user, pass, $"<tptz:GotoHomePosition xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\"><tptz:ProfileToken>{X(profile)}</tptz:ProfileToken></tptz:GotoHomePosition>");
    }

    // ================= SOAP =================

    public class OnvifException : Exception { public OnvifException(string m) : base(m) { } }

    static void CheckUrl(string xaddr)
    {
        if (!Uri.TryCreate(xaddr, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https"))
            throw new OnvifException("The camera address should look like http://192.168.1.64/onvif/device_service");
    }

    async Task<XElement> Call(string url, string? user, string? pass, string body)
    {
        CheckUrl(url);
        var header = "";
        if (!string.IsNullOrEmpty(user))
        {
            var nonce = RandomNumberGenerator.GetBytes(16);
            var created = (DateTime.UtcNow + _skew.GetValueOrDefault(DeviceKey(url))).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            var digest = Convert.ToBase64String(SHA1.HashData(nonce.Concat(Encoding.UTF8.GetBytes(created + (pass ?? ""))).ToArray()));
            header = "<s:Header><Security s:mustUnderstand=\"1\" xmlns=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd\"><UsernameToken>" +
                     $"<Username>{X(user)}</Username><Password Type=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest\">{digest}</Password>" +
                     $"<Nonce EncodingType=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary\">{Convert.ToBase64String(nonce)}</Nonce>" +
                     $"<Created xmlns=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd\">{created}</Created></UsernameToken></Security></s:Header>";
        }
        var env = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\">{header}<s:Body>{body}</s:Body></s:Envelope>";
        using var handler = new HttpClientHandler
        {
            Credentials = string.IsNullOrEmpty(user) ? null : new NetworkCredential(user, pass ?? ""),   // cameras that want HTTP Digest as well
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true                              // cameras use self-signed certificates
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
        using var content = new StringContent(env, Encoding.UTF8, "application/soap+xml");
        HttpResponseMessage resp;
        try { resp = await http.PostAsync(url, content); }
        catch (TaskCanceledException) { throw new OnvifException("The camera did not answer in time."); }
        catch (HttpRequestException e) { throw new OnvifException("The camera cannot be reached: " + e.Message); }
        var text = await resp.Content.ReadAsStringAsync();
        XDocument doc;
        try { doc = XDocument.Parse(text); }
        catch { throw new OnvifException(resp.StatusCode == HttpStatusCode.Unauthorized ? "The camera refused the user name or password." : $"The camera answered {(int)resp.StatusCode} without ONVIF data."); }
        var bodyEl = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Body") ?? throw new OnvifException("Not an ONVIF answer.");
        var fault = bodyEl.Elements().FirstOrDefault(e => e.Name.LocalName == "Fault");
        if (fault != null)
        {
            var all = string.Join(" ", fault.Descendants().Where(e => !e.HasElements).Select(e => e.Value.Trim()));
            if (resp.StatusCode == HttpStatusCode.Unauthorized || all.Contains("NotAuthorized", StringComparison.OrdinalIgnoreCase) || all.Contains("FailedAuthentication", StringComparison.OrdinalIgnoreCase)
                || all.Contains("not authorized", StringComparison.OrdinalIgnoreCase))
                throw new OnvifException("The camera refused the user name or password.");
            var reason = fault.Descendants().FirstOrDefault(e => e.Name.LocalName == "Text")?.Value ?? all;
            throw new OnvifException("The camera said: " + (reason.Length > 200 ? reason[..200] : reason));
        }
        return bodyEl.Elements().FirstOrDefault() ?? bodyEl;
    }

    static string DeviceKey(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? $"{u.Scheme}://{u.Authority}" : url;

    static string X(string s) => System.Security.SecurityElement.Escape(s) ?? "";
    static string? Child(XElement? e, string local) => e?.Descendants().FirstOrDefault(x => x.Name.LocalName == local)?.Value.Trim();
}
