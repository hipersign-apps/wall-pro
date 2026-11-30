using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace WallPro;

/// <summary>
/// 1.4 central management phase 2: a controller's own console, opened through the central console. Browsers use the
/// central console's remote-console port (8090); each request and the live-update WebSocket go to the controller over
/// the connection it already keeps open to the central console, so nothing needs opening at the site.
///
/// Messages on the fleet WebSocket (bodies in base64 pieces of at most 96 KB, the socket's limit being 256 KB):
///   central → {type:"http", sid, method, path, headers, user, role}  {type:"httpin", sid, data, end}  {type:"httpcancel", sid}
///   controller → {type:"httpres", sid, status, headers}  {type:"httpbody", sid, data, end}
///   both ways → {type:"wsopen", sid, path, user, role}  {type:"wsmsg", sid, data}  {type:"wsclose", sid}
/// </summary>
public class RemoteConsole
{
    public const int Piece = 96 * 1024;
    public static int Port = 8090;
    public const string Cookie = "wp_remote";
    readonly Store _store; readonly Fleet _fleet;
    record Ticket(string Device, string User, string Role, DateTime Exp);
    record Sess(string Device, string User, string Role, DateTime Exp);
    readonly ConcurrentDictionary<string, Ticket> _tickets = new();
    readonly ConcurrentDictionary<string, Sess> _sessions = new();
    // one open request or WebSocket, by stream id
    sealed class Stream
    {
        public readonly TaskCompletionSource<JsonNode> Head = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly Channel<(byte[] data, bool end)> Body = Channel.CreateBounded<(byte[], bool)>(new BoundedChannelOptions(64) { SingleReader = true });
        public string Device = "";
        public WebSocket? Ws;
    }
    readonly ConcurrentDictionary<string, Stream> _streams = new();

    public RemoteConsole(Store store, Fleet fleet)
    {
        _store = store; _fleet = fleet;
        Fleet.TunnelMessage += OnMessage;
        Fleet.WentOffline += id => { foreach (var kv in _streams.Where(s => s.Value.Device == id).ToList()) End(kv.Key); };
    }

    static string Rand() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    /// <summary>A one-time link (1 minute) that opens a controller's console for this person.</summary>
    public string Open(Device d, Actor a)
    {
        foreach (var k in _tickets.Where(t => t.Value.Exp < DateTime.UtcNow).Select(t => t.Key).ToList()) _tickets.TryRemove(k, out _);
        var t = Rand();
        _tickets[t] = new Ticket(d.Id, a.Name, a.Level >= 3 ? Roles.Admin : Roles.Editor, DateTime.UtcNow.AddMinutes(1));
        _store.Log(a, "Sites", $"Opened the console of {d.Name} through the central console");
        return t;
    }

    /// <summary>Everything that arrives on the remote-console port.</summary>
    public async Task Handle(HttpContext c)
    {
        c.Response.Headers["Cache-Control"] = "no-store";
        if (!_store.Settings.CentralOn) { await Page(c, 404, "This server is not a central console."); return; }
        if (c.Request.Path == "/_wallpro_open")
        {
            var t = (string?)c.Request.Query["t"] ?? "";
            if (!_tickets.TryRemove(t, out var tk) || tk.Exp < DateTime.UtcNow) { await Page(c, 403, "This link has expired. Open the controller's console again from the Sites page of the central console."); return; }
            var sid = Rand();
            _sessions[sid] = new Sess(tk.Device, tk.User, tk.Role, DateTime.UtcNow.AddHours(8));
            c.Response.Cookies.Append(Cookie, sid, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Path = "/", Expires = DateTimeOffset.UtcNow.AddHours(8) });
            c.Response.Redirect("/"); return;
        }
        var ck = c.Request.Cookies[Cookie];
        if (ck == null || !_sessions.TryGetValue(ck, out var s) || s.Exp < DateTime.UtcNow)
        { await Page(c, 403, "Open a controller's console from the Sites page of the central console."); return; }
        var dev = _store.Devices.FirstOrDefault(d => d.Id == s.Device);
        if (dev == null) { await Page(c, 404, "This controller was removed from the central console."); return; }
        if (!_fleet.IsOnline(dev.Id)) { await Page(c, 503, $"{dev.Name} is offline. Its console opens again when it reconnects to the central console."); return; }
        if (c.WebSockets.IsWebSocketRequest) await Ws(c, dev, s);
        else await Http(c, dev, s);
    }

    static readonly string[] InHeaders = { "Accept", "Content-Type", "Range", "If-None-Match", "If-Modified-Since", "Accept-Language", "X-Requested-With" };
    static readonly HashSet<string> NoOut = new(StringComparer.OrdinalIgnoreCase) { "Set-Cookie", "Transfer-Encoding", "Connection", "Keep-Alive", "Content-Length", "Strict-Transport-Security" };

    async Task Http(HttpContext c, Device dev, Sess s)
    {
        var sid = Rand(); var st = new Stream { Device = dev.Id }; _streams[sid] = st;
        try
        {
            var hdr = new JsonObject();
            foreach (var h in InHeaders) if (c.Request.Headers.TryGetValue(h, out var v)) hdr[h] = v.ToString();
            var head = new JsonObject { ["type"] = "http", ["sid"] = sid, ["method"] = c.Request.Method, ["path"] = c.Request.Path + c.Request.QueryString, ["headers"] = hdr, ["user"] = s.User, ["role"] = s.Role };
            var hasBody = c.Request.ContentLength > 0 || c.Request.Headers.ContainsKey("Transfer-Encoding");
            head["body"] = hasBody;
            if (!await _fleet.Send(dev.Id, head.ToJsonString())) { await Page(c, 503, $"{dev.Name} is offline."); return; }
            if (hasBody)
            {
                var buf = new byte[Piece]; int n;
                while ((n = await ReadFull(c.Request.Body, buf, c.RequestAborted)) > 0)
                    await _fleet.Send(dev.Id, new JsonObject { ["type"] = "httpin", ["sid"] = sid, ["data"] = Convert.ToBase64String(buf, 0, n) }.ToJsonString());
                await _fleet.Send(dev.Id, new JsonObject { ["type"] = "httpin", ["sid"] = sid, ["end"] = true }.ToJsonString());
            }
            using var reg = c.RequestAborted.Register(() => _ = _fleet.Send(dev.Id, new JsonObject { ["type"] = "httpcancel", ["sid"] = sid }.ToJsonString()));
            var done = await Task.WhenAny(st.Head.Task, Task.Delay(60000, c.RequestAborted).ContinueWith(_ => { }));
            if (done != st.Head.Task)
            {
                if (!c.RequestAborted.IsCancellationRequested) await Page(c, 504, $"{dev.Name} did not answer. If it runs a version before 1.4, update it first (Sites → Updates).");
                return;
            }
            var res = st.Head.Task.Result;
            if ((string?)res["error"] is string err) { await Page(c, 502, err); return; }
            c.Response.StatusCode = (int?)res["status"] ?? 502;
            foreach (var kv in res["headers"]?.AsObject() ?? new JsonObject())
                if (!NoOut.Contains(kv.Key)) c.Response.Headers[kv.Key] = (string?)kv.Value;
            if ((long?)res["length"] is long len && len >= 0) c.Response.ContentLength = len;
            await foreach (var (data, end) in st.Body.Reader.ReadAllAsync(c.RequestAborted))
            {
                if (data.Length > 0) await c.Response.Body.WriteAsync(data, c.RequestAborted);
                if (end) break;
            }
        }
        catch (OperationCanceledException) { }
        finally { _streams.TryRemove(sid, out _); }
    }

    /// <summary>
    /// 1.4: the central console itself calls a controller's API through the tunnel, as <paramref name="who"/>.
    /// The answer's body goes to <paramref name="sink"/>. Returns the HTTP status, or 0 with an error.
    /// </summary>
    public async Task<(int status, string? error)> Call(string device, string method, string path, Actor who, System.IO.Stream? body, string? contentType, System.IO.Stream sink, CancellationToken ct = default)
    {
        var sid = Rand(); var st = new Stream { Device = device }; _streams[sid] = st;
        try
        {
            var hdr = new JsonObject { ["Accept"] = "application/json, */*" };
            if (contentType != null) hdr["Content-Type"] = contentType;
            var head = new JsonObject { ["type"] = "http", ["sid"] = sid, ["method"] = method, ["path"] = path, ["headers"] = hdr, ["user"] = who.Name, ["role"] = who.Level >= 3 ? Roles.Admin : Roles.Editor, ["body"] = body != null };
            if (!await _fleet.Send(device, head.ToJsonString())) return (0, "The controller is offline.");
            if (body != null)
            {
                var buf = new byte[Piece]; int n;
                while ((n = await ReadFull(body, buf, ct)) > 0)
                    if (!await _fleet.Send(device, new JsonObject { ["type"] = "httpin", ["sid"] = sid, ["data"] = Convert.ToBase64String(buf, 0, n) }.ToJsonString())) return (0, "The controller went offline.");
                await _fleet.Send(device, new JsonObject { ["type"] = "httpin", ["sid"] = sid, ["end"] = true }.ToJsonString());
            }
            var done = await Task.WhenAny(st.Head.Task, Task.Delay(120000, ct));
            if (done != st.Head.Task) return (0, "The controller did not answer.");
            var res = st.Head.Task.Result;
            if ((string?)res["error"] is string err) return (0, err);
            await foreach (var (data, end) in st.Body.Reader.ReadAllAsync(ct))
            {
                if (data.Length > 0) await sink.WriteAsync(data, ct);
                if (end) break;
            }
            return ((int?)res["status"] ?? 0, null);
        }
        catch (Exception e) { return (0, e.Message); }
        finally { _streams.TryRemove(sid, out _); }
    }
    /// <summary>A JSON call through the tunnel.</summary>
    public async Task<(int status, JsonNode? json, string? error)> Json(string device, string method, string path, Actor who, object? body = null, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        using var bs = body == null ? null : new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(body, WallPro.Json.Opts));
        var (st, err) = await Call(device, method, path, who, bs, body == null ? null : "application/json", ms, ct);
        JsonNode? j = null; try { if (ms.Length > 0) j = JsonNode.Parse(ms.ToArray()); } catch { }
        return (st, j, err ?? (st is >= 200 and < 300 ? null : (string?)j?["error"] ?? $"The controller answered {st}."));
    }

    static async Task<int> ReadFull(System.IO.Stream src, byte[] buf, CancellationToken ct)
    {
        int got = 0, n;
        while (got < buf.Length && (n = await src.ReadAsync(buf.AsMemory(got), ct)) > 0) got += n;
        return got;
    }

    async Task Ws(HttpContext c, Device dev, Sess s)
    {
        var sid = Rand(); var st = new Stream { Device = dev.Id };
        using var ws = await c.WebSockets.AcceptWebSocketAsync(); st.Ws = ws; _streams[sid] = st;
        try
        {
            await _fleet.Send(dev.Id, new JsonObject { ["type"] = "wsopen", ["sid"] = sid, ["path"] = c.Request.Path + c.Request.QueryString, ["user"] = s.User, ["role"] = s.Role }.ToJsonString());
            await foreach (var msg in Room.Messages(ws, c.RequestAborted))
                await _fleet.Send(dev.Id, new JsonObject { ["type"] = "wsmsg", ["sid"] = sid, ["data"] = msg }.ToJsonString());
        }
        finally
        {
            _streams.TryRemove(sid, out _);
            _ = _fleet.Send(dev.Id, new JsonObject { ["type"] = "wsclose", ["sid"] = sid }.ToJsonString());
        }
    }

    void End(string sid)
    {
        if (!_streams.TryRemove(sid, out var st)) return;
        st.Head.TrySetResult(new JsonObject { ["error"] = "The controller went offline." });
        st.Body.Writer.TryWrite((Array.Empty<byte>(), true));
        if (st.Ws is { State: WebSocketState.Open } w) _ = w.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "offline", CancellationToken.None);
    }

    /// <summary>Messages from a controller for an open request or WebSocket. Awaited, so a slow browser slows the controller down.</summary>
    async Task OnMessage(Device dev, JsonNode m)
    {
        var sid = (string?)m["sid"]; if (sid == null || !_streams.TryGetValue(sid, out var st) || st.Device != dev.Id) return;
        switch ((string?)m["type"])
        {
            case "httpres": st.Head.TrySetResult(m); break;
            case "httpbody":
                var data = (string?)m["data"] is string b64 ? Convert.FromBase64String(b64) : Array.Empty<byte>();
                var end = (bool?)m["end"] == true;
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                    try { await st.Body.Writer.WriteAsync((data, end), cts.Token); } catch { End(sid); }
                break;
            case "wsmsg":
                if (st.Ws is { State: WebSocketState.Open } w)
                    try { await w.SendAsync(Encoding.UTF8.GetBytes((string?)m["data"] ?? ""), WebSocketMessageType.Text, true, CancellationToken.None); } catch { }
                break;
            case "wsclose":
                if (st.Ws is { State: WebSocketState.Open } w2) try { await w2.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None); } catch { }
                break;
        }
    }

    static async Task Page(HttpContext c, int code, string text)
    {
        c.Response.StatusCode = code; c.Response.ContentType = "text/html; charset=utf-8";
        await c.Response.WriteAsync($"<!doctype html><meta name=viewport content='width=device-width'><title>Wall Pro</title><body style=\"font:16px system-ui;margin:15vh auto;max-width:520px;padding:0 20px;color:#333\"><h2>Hipersign Wall Pro</h2><p>{System.Net.WebUtility.HtmlEncode(text)}</p></body>");
    }
}

/// <summary>Controller side: runs the central console's requests against this controller's own console.</summary>
public class TunnelAgent
{
    /// <summary>Only requests from this PC that carry this (in-memory) secret are taken as coming through the tunnel.</summary>
    public static readonly string Secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public const string Header = "X-WallPro-Tunnel";
    readonly Func<object, Task> _send;
    readonly ConcurrentDictionary<string, CancellationTokenSource> _http = new();
    readonly ConcurrentDictionary<string, Channel<byte[]?>> _bodies = new();
    readonly ConcurrentDictionary<string, ClientWebSocket> _ws = new();
    static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = System.Net.DecompressionMethods.None }) { Timeout = Timeout.InfiniteTimeSpan };

    public TunnelAgent(Func<object, Task> send) { _send = send; }

    /// <summary>Who a tunnelled request acts as: the central console's user, by name, with the role they have there.</summary>
    public static Actor? Resolve(HttpContext c)
    {
        if (!c.Request.Headers.TryGetValue(Header, out var v) || !System.Net.IPAddress.IsLoopback(c.Connection.RemoteIpAddress ?? System.Net.IPAddress.None)) return null;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(v.ToString()), Encoding.ASCII.GetBytes(Secret))) return null;
        var user = Uri.UnescapeDataString(c.Request.Headers["X-WallPro-Tunnel-User"].ToString());
        var role = c.Request.Headers["X-WallPro-Tunnel-Role"].ToString() == Roles.Admin ? Roles.Admin : Roles.Editor;
        return new Actor("central", (user.Length > 0 ? user[..Math.Min(60, user.Length)] : "Someone") + " (central console)", role);
    }

    string Local(string path) => $"http://127.0.0.1:{EngineLink.HttpPort}{(path.StartsWith('/') ? path : "/" + path)}";

    public void Handle(JsonNode m)
    {
        var sid = (string?)m["sid"] ?? ""; if (sid.Length == 0) return;
        switch ((string?)m["type"])
        {
            case "http":
                var cts = new CancellationTokenSource(TimeSpan.FromHours(4)); _http[sid] = cts;
                Channel<byte[]?>? body = null;
                if ((bool?)m["body"] == true) { body = Channel.CreateUnbounded<byte[]?>(); _bodies[sid] = body; }
                _ = Task.Run(() => Request(sid, m, body, cts));
                break;
            case "httpin":
                if (_bodies.TryGetValue(sid, out var ch))
                {
                    if ((string?)m["data"] is string d) ch.Writer.TryWrite(Convert.FromBase64String(d));
                    if ((bool?)m["end"] == true) ch.Writer.TryComplete();
                }
                break;
            case "httpcancel":
                if (_http.TryRemove(sid, out var c)) c.Cancel();
                break;
            case "wsopen": _ = Task.Run(() => OpenWs(sid, m)); break;
            case "wsmsg":
                if (_ws.TryGetValue(sid, out var w) && w.State == WebSocketState.Open)
                    _ = w.SendAsync(Encoding.UTF8.GetBytes((string?)m["data"] ?? ""), WebSocketMessageType.Text, true, CancellationToken.None);
                break;
            case "wsclose":
                if (_ws.TryRemove(sid, out var w2)) _ = w2.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None).ContinueWith(_ => w2.Dispose());
                break;
        }
    }

    void Who(System.Net.Http.Headers.HttpHeaders h, JsonNode m)
    {
        h.TryAddWithoutValidation(Header, Secret);
        h.TryAddWithoutValidation("X-WallPro-Tunnel-User", Uri.EscapeDataString((string?)m["user"] ?? ""));
        h.TryAddWithoutValidation("X-WallPro-Tunnel-Role", (string?)m["role"] ?? Roles.Editor);
    }

    async Task Request(string sid, JsonNode m, Channel<byte[]?>? body, CancellationTokenSource cts)
    {
        try
        {
            using var req = new HttpRequestMessage(new HttpMethod((string?)m["method"] ?? "GET"), Local((string?)m["path"] ?? "/"));
            if (body != null) req.Content = new StreamContent(new ChannelStream(body.Reader));
            foreach (var kv in m["headers"]?.AsObject() ?? new JsonObject())
            {
                var v = (string?)kv.Value; if (v == null) continue;
                if (kv.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)) { if (req.Content != null) req.Content.Headers.TryAddWithoutValidation("Content-Type", v); }
                else req.Headers.TryAddWithoutValidation(kv.Key, v);
            }
            Who(req.Headers, m);
            using var res = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            var hdr = new JsonObject();
            foreach (var h in res.Headers.Concat(res.Content.Headers)) hdr[h.Key] = string.Join(", ", h.Value);
            await _send(new { type = "httpres", sid, status = (int)res.StatusCode, headers = hdr, length = res.Content.Headers.ContentLength });
            await using var src = await res.Content.ReadAsStreamAsync(cts.Token);
            var buf = new byte[RemoteConsole.Piece]; int n;
            while ((n = await src.ReadAsync(buf, cts.Token)) > 0)
                await _send(new { type = "httpbody", sid, data = Convert.ToBase64String(buf, 0, n) });
            await _send(new { type = "httpbody", sid, end = true });
        }
        catch (Exception e)
        {
            if (!cts.IsCancellationRequested) await _send(new { type = "httpres", sid, error = "The controller could not answer: " + e.Message });
        }
        finally { _http.TryRemove(sid, out _); _bodies.TryRemove(sid, out _); cts.Dispose(); }
    }

    async Task OpenWs(string sid, JsonNode m)
    {
        var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader(Header, Secret);
        ws.Options.SetRequestHeader("X-WallPro-Tunnel-User", Uri.EscapeDataString((string?)m["user"] ?? ""));
        ws.Options.SetRequestHeader("X-WallPro-Tunnel-Role", (string?)m["role"] ?? Roles.Editor);
        try
        {
            await ws.ConnectAsync(new Uri(Local((string?)m["path"] ?? "/ws").Replace("http://", "ws://")), CancellationToken.None);
            _ws[sid] = ws;
            await foreach (var msg in Room.Messages(ws, CancellationToken.None)) await _send(new { type = "wsmsg", sid, data = msg });
        }
        catch { }
        finally
        {
            if (_ws.TryRemove(sid, out _)) await _send(new { type = "wsclose", sid });
            ws.Dispose();
        }
    }

    /// <summary>Closes everything when the connection to the central console drops.</summary>
    public void Reset()
    {
        foreach (var c in _http.Values) try { c.Cancel(); } catch { }
        foreach (var w in _ws.Values) try { w.Abort(); w.Dispose(); } catch { }
        _http.Clear(); _ws.Clear(); _bodies.Clear();
    }

    /// <summary>A request body that arrives in pieces.</summary>
    sealed class ChannelStream : System.IO.Stream
    {
        readonly ChannelReader<byte[]?> _r; byte[]? _cur; int _pos;
        public ChannelStream(ChannelReader<byte[]?> r) { _r = r; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            while (_cur == null || _pos >= _cur.Length)
            {
                if (!await _r.WaitToReadAsync(ct)) return 0;
                if (!_r.TryRead(out _cur)) continue; _pos = 0; if (_cur == null) return 0;
            }
            var n = Math.Min(buffer.Length, _cur.Length - _pos);
            _cur.AsMemory(_pos, n).CopyTo(buffer); _pos += n; return n;
        }
        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { } public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}
