using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WallPro;

// 1.0: the same program also runs as the Wall Pro helper service (administrator tasks such as EDID locking).
if (args.Contains("--helper")) { Environment.Exit(Helper.Main(args)); }

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
var cfg = builder.Configuration;

string dataDir = Environment.GetEnvironmentVariable("WALLPRO_DATA") ?? cfg["DataDir"] ??
    (OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hipersign", "WallPro")
        : Path.Combine(AppContext.BaseDirectory, "data"));
string consoleDir = cfg["ConsolePath"] ?? new[]
{
    Path.Combine(AppContext.BaseDirectory, "..", "console"),
    Path.Combine(AppContext.BaseDirectory, "console"),
    Path.Combine(Directory.GetCurrentDirectory(), "..", "console"),
}.Select(Path.GetFullPath).FirstOrDefault(d => File.Exists(Path.Combine(d, "index.html"))) ?? Path.Combine(AppContext.BaseDirectory, "console");

// HTTP for the console (8080) and HTTPS (8443, self-signed) because browsers only share screens from secure pages.
var httpsPort = int.TryParse(cfg["HttpsPort"], out var hp) ? hp : 8443;
Directory.CreateDirectory(dataDir);
// 22 Dec 2026 (V-Server crash): one control server per data folder. A second copy (started by a second keeper, by hand,
// or at logon while one already runs) used to run beside the first: two servers, two engines on the same displays and
// capture channels, and hundreds of quick crashes. A second copy now says so and leaves at once (exit code 3); its
// keeper sees the note and stops too, instead of starting it again and again.
System.Threading.Mutex? oneServer = null;
if (OperatingSystem.IsWindows())
{
    var key = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataDir).ToLowerInvariant())))[..12];
    oneServer = new System.Threading.Mutex(false, @"Global\HipersignWallProServer-" + key);
    bool mine;
    try { mine = oneServer.WaitOne(0); } catch (System.Threading.AbandonedMutexException) { mine = true; }   // the last one crashed: ours now
    if (!mine)
    {
        try { File.AppendAllText(Path.Combine(dataDir, "keeper.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} Another control server is already running; this copy ({Environment.ProcessId}) leaves\n"); File.WriteAllText(Keeper.AnotherFile, Environment.ProcessId.ToString()); SupportLog.Init(dataDir); SupportLog.Write("START", "WARN", $"A second control server ({Environment.ProcessId}) was started and left: one already runs"); } catch { }
        Environment.Exit(3);
    }
}
if (cfg["Urls"] is string urls)
{
    builder.WebHost.UseUrls(urls);
    var m = System.Text.RegularExpressions.Regex.Match(urls, @"http://[^;]*?:(\d+)");
    if (m.Success) EngineLink.HttpPort = int.Parse(m.Groups[1].Value);
    httpsPort = 0;
}
else
{
    var httpPort = int.TryParse(cfg["HttpPort"], out var p0) ? p0 : 8080;
    EngineLink.HttpPort = httpPort;
    System.Security.Cryptography.X509Certificates.X509Certificate2? cert = null;
    if (httpsPort > 0) { try { cert = Certs.LoadOrCreate(dataDir); Certs.Current = cert; } catch (Exception e) { Console.WriteLine("HTTPS disabled: " + e.Message); httpsPort = 0; } }
    builder.WebHost.ConfigureKestrel(k =>
    {
        k.ListenAnyIP(httpPort);
        // 1.4: remote-console port of a central console (controllers' consoles, through their own connection).
        RemoteConsole.Port = int.TryParse(cfg["RemotePort"], out var rp) ? rp : 8090;
        if (RemoteConsole.Port > 0) k.ListenAnyIP(RemoteConsole.Port);
        // 1.1: the certificate can be swapped while running (Security → own certificate).
        if (cert != null) k.ListenAnyIP(httpsPort, l => l.UseHttps(o => o.ServerCertificateSelector = (_, _) => Certs.Current));
    });
}
Room.HttpsPort = httpsPort;
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 2L * 1024 * 1024 * 1024);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 2L * 1024 * 1024 * 1024);   // 1.4: update packages are over 128 MB
builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; });
builder.Logging.AddProvider(new ServerLog());   // 14 Dec 2026: kept for the diagnose file

var store = new Store(dataDir);
SupportLog.Init(dataDir);   // 22 Dec 2026: the support log (logs\support-YYYY-MM-DD.log)
builder.Services.AddSingleton(store);
builder.Services.AddSingleton<DirectoryLogin>();
builder.Services.AddSingleton<Auth>();
builder.Services.AddSingleton<Sso>();
builder.Services.AddSingleton<SignageAiImage>();
builder.Services.AddSingleton<Webhooks>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<Webhooks>());
builder.Services.AddSingleton<Clock>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<Clock>());   // 19 Dec 2026
builder.Services.AddSingleton<Licence>();
builder.Services.AddSingleton<Brand>();
builder.Services.AddSingleton<EngineLink>();
builder.Services.AddSingleton<Nodes>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<EngineLink>());
builder.Services.AddSingleton<Supervisor>();
// 1.4 recovery mode (--recovery, started by the keeper after 3 quick crashes): only the console and the API run, so
// someone can go back a version, restore a backup or read the logs. No wall engine, schedules, tours or alarms.
var recovery = args.Contains("--recovery");
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Supervisor>());
builder.Services.AddSingleton<Commands>();
builder.Services.AddHostedService<TelnetServer>();
builder.Services.AddSingleton<WallMessages>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<WallMessages>());
if (!recovery) builder.Services.AddHostedService<SerialControl>();
if (!recovery) builder.Services.AddHostedService<Scheduler>();
if (!recovery) builder.Services.AddHostedService<TourRunner>();
builder.Services.AddSingleton<Hub>();
builder.Services.AddSingleton<Room>();
builder.Services.AddSingleton<ScreenControl>();
builder.Services.AddSingleton<Redundancy>(); if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Redundancy>());   // 28 Dec 2026: redundant pair
if (!recovery) builder.Services.AddHostedService<RoomTicker>();
builder.Services.AddSingleton<Ai>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Ai>());
builder.Services.AddSingleton<AiCaptions>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiCaptions>());
builder.Services.AddSingleton<AiFaces>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiFaces>());
builder.Services.AddSingleton<AiCommands>();
builder.Services.AddSingleton<AiWall>();
builder.Services.AddSingleton<AiAsk>();
builder.Services.AddSingleton<AiTriage>();  // 12 Dec 2026: control-room AI, alarm triage
builder.Services.AddSingleton<AiSops>();    // and the SOP assistant
builder.Services.AddSingleton<LightVideos>();   // 30 Dec 2026: lighter copies of videos for weak boxes
builder.Services.AddSingleton<DigitalSignage>();   // 12 Dec 2026: Hipersign Sign Pro
builder.Services.AddSingleton<SignageFeeds>();
// 16 Dec 2026 (R1): emergency alert feeds (CAP).
builder.Services.AddSingleton<SignageAlertFeeds>(); if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<SignageAlertFeeds>());
builder.Services.AddSingleton<SignageRights>();
builder.Services.AddSingleton<SignageAi>();
builder.Services.AddSingleton<SignageAudience>();
builder.Services.AddSingleton<Diagnostics>();
builder.Services.AddSingleton<SignageWatch>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<SignageWatch>());
builder.Services.AddSingleton<LedProcessors>();   // 12 Dec 2026: NovaStar LED processors
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<LedProcessors>());
builder.Services.AddHostedService<ShareWatch>();   // warns before and when wireless share stops with the Meet Pro trial
builder.Services.AddSingleton<AiFeatures>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<AiFeatures>());   // AI features panel, load guard
builder.Services.AddSingleton<AiVision>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<AiVision>());   // phase 2: vision
builder.Services.AddSingleton<AiIncidents>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<AiIncidents>());   // and incident reports     // 12 Dec 2026: control-room AI, ask the control room   // 12 Dec 2026: control-room AI, wall commands
builder.Services.AddSingleton<AiFraming>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiFraming>());
builder.Services.AddSingleton<AiPresence>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiPresence>());
builder.Services.AddSingleton<AiNotes>();
builder.Services.AddSingleton<AiAgent>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiAgent>());
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AiNotes>());
builder.Services.AddSingleton<WayPro>(); if (!recovery) builder.Services.AddHostedService<WayProTicker>();   // 24 Dec 2026: Hipersign Way Pro, wayfinding
builder.Services.AddSingleton<AirPlay>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<AirPlay>());
builder.Services.AddSingleton<Miracast>();
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Miracast>());
builder.Services.AddSingleton<Alerts>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Alerts>());
builder.Services.AddSingleton<Health>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Health>());
// 22 Dec 2026: machine information, version check and the support log's regular lines
builder.Services.AddSingleton<MachineInfo>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MachineInfo>());
builder.Services.AddHostedService<SupportWatch>();
builder.Services.AddSingleton<Onvif>();
builder.Services.AddSingleton<Alarms>();
builder.Services.AddSingleton<Recorder>();
builder.Services.AddSingleton<Panels>();
builder.Services.AddSingleton<Devices>();
builder.Services.AddSingleton<Booking>();
if (!recovery) builder.Services.AddHostedService<BookingTicker>();
builder.Services.AddSingleton<QueueService>(); if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<QueueService>());   // 25 Dec 2026: Hipersign Queue Pro
builder.Services.AddSingleton<Spaces>();
if (!recovery) builder.Services.AddHostedService<SpacesTicker>();
builder.Services.AddSingleton<Byom>();
builder.Services.AddSingleton<Ink>();
builder.Services.AddSingleton<Signage>();
builder.Services.AddSingleton<Fleet>();
builder.Services.AddSingleton<FleetAgent>();
builder.Services.AddSingleton<WallOwners>(); builder.Services.AddSingleton<Operators>(); builder.Services.AddSingleton<RemoteConsole>(); builder.Services.AddSingleton<FleetCopy>(); builder.Services.AddSingleton<FleetLibrary>();
builder.Services.AddSingleton<RolloutRunner>(); builder.Services.AddHostedService(sp => sp.GetRequiredService<RolloutRunner>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<FleetAgent>());
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Byom>());
if (!recovery) builder.Services.AddHostedService(sp => sp.GetRequiredService<Alarms>());
builder.Services.AddSingleton<Snmp>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Snmp>());
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
});

var app = builder.Build();
var cloudSso = new System.Collections.Concurrent.ConcurrentDictionary<string, (string who, DateTime exp)>();
// 16 Dec 2026: in Sign Pro Cloud every request comes through Caddy, so the real address of a screen or a person is in
// X-Forwarded-For. Trusted only from the Docker networks (Caddy), never from the internet; Caddy replaces any
// X-Forwarded-For a client sends. Screens' IPs, sign-in brakes and the event log then see the real address.
if (ServerRole.Cloud)
{
    var fwd = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions { ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto, ForwardLimit = 1 };
    fwd.KnownNetworks.Clear(); fwd.KnownProxies.Clear();
    fwd.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("172.16.0.0"), 12));
    fwd.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("::ffff:172.16.0.0"), 108));
    app.UseForwardedHeaders(fwd);
}
app.Services.GetRequiredService<Nodes>();   // 1.5: ready before the engine asks for its display node streams
var auth = app.Services.GetRequiredService<Auth>();
var hooks = app.Services.GetRequiredService<Webhooks>();
var rightsSvc = app.Services.GetRequiredService<SignageRights>();
auth.LoadAfterRestart(Path.Combine(store.DataDir, "sessions.restart"));
RemoteUpdate.BeforeExit = () => auth.SaveForRestart(Path.Combine(store.DataDir, "sessions.restart"));
RolloutRunner.PackageDir = Path.Combine(store.DataDir, "updates");
var link = app.Services.GetRequiredService<EngineLink>();
var licence = app.Services.GetRequiredService<Licence>();
var brand = app.Services.GetRequiredService<Brand>();
EngineLink.Watermark = () => licence.Current().Watermark;
// Re-check the licence now and then (the trial ends, a key expires) and update the wall when the mark changes.
string? lastMark = licence.Current().Watermark;
_ = MagewellDriver.Version;   // 2 Jan 2027: read in the background now, so the hardware check has it when it is opened
var licTimer = new Timer(_ => { try { licence.Invalidate(); var m = licence.Current().Watermark; if (m != lastMark) { lastMark = m; link.SendScene(); } } catch { } }, null, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10));
var sup = app.Services.GetRequiredService<Supervisor>();
var cmds = app.Services.GetRequiredService<Commands>();
var hub = app.Services.GetRequiredService<Hub>();
var room = app.Services.GetRequiredService<Room>();
{ var sgn = app.Services.GetRequiredService<Signage>(); room.StayOn = () => store.Settings.SignageOn && store.Settings.SignageItems.Count > 0 && sgn.InHours(DateTime.Now); }
room.ShowRoom = () => { if (store.Settings.OnWall != "L-room" && store.Layouts.Any(l => l.Id == "L-room")) { store.StopTour(Actor.System); store.SetOnWall("L-room"); } };
var screens = app.Services.GetRequiredService<ScreenControl>();
var airplay = app.Services.GetRequiredService<AirPlay>();
var recorder = app.Services.GetRequiredService<Recorder>();   // 1.3: listens to the engine from the start
// 1.3: the console, API and control commands must answer even when the engine keeps every core busy (software
// encoding of a 4K recording on a PC without a hardware encoder). The server needs little CPU, so the wall loses nothing.
if (OperatingSystem.IsWindows())
    try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal; } catch { }
var miracast = app.Services.GetRequiredService<Miracast>();
var alerts = app.Services.GetRequiredService<Alerts>();
hub.Wire(store, link);
store.Log(Actor.System, "System", $"Control server {typeof(Store).Assembly.GetName().Version?.ToString(3)} started{(recovery ? " in RECOVERY MODE (no wall engine, schedules or alarms)" : "")}; data in {dataDir}");
// 22 Dec 2026: capture inputs made twice for one channel (the V-Server's four sources for Magewell channel 00-1) are merged.
foreach (var (kept, removed) in store.MergeDuplicateCaptureInputs())
    store.Log(Actor.System, "Source", $"Merged duplicate capture inputs into \"{kept}\" (same channel): removed {string.Join(", ", removed.Select(n => "\"" + n + "\""))}", "Warning");
// 1.4: the keeper starts the server again after an update or a crash (Windows; not when it started this server).
Keeper.StartIfNeeded();
if (!OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("WALLPRO_APP_DIR") is { Length: > 0 })
    try { Directory.CreateDirectory(Updates.UpdDir); File.WriteAllText(Path.Combine(Updates.UpdDir, "server.pid"), Environment.ProcessId.ToString()); } catch { }
{
    // What happened to the last update, once, in the event log.
    var ust = Updates.ReadStatus();
    if (ust.State is "rolledback" or "failed" && DateTime.UtcNow - ust.Updated < TimeSpan.FromMinutes(30))
        store.Log(Actor.System, "System", ust.Message ?? "An update was undone.", "Warning");
}
// 1.4: after an update, tell the helper this version is healthy once the console answers and the wall engine is connected
// (or, on a PC without the engine, after 60 s). If it never does, the helper puts the old version back.
// 4 Dec 2026: keep trying for as long as the update waits (the helper may be stopped and started later), and try to start
// the helper service when it is not running; until then the console says so instead of "installed and starting".
if (!recovery)
    _ = Task.Run(async () =>
    {
        var t0 = DateTime.UtcNow; DateTime lastStart = DateTime.MinValue; var warned = false;
        while (true)
        {
            await Task.Delay(5000);
            var ust = Updates.ReadStatus();
            if (ust.State != "started") return;
            var mine = Updates.Installed()?.Version;
            if (mine != ust.To) return;
            var engineOk = link.Connected || (!File.Exists(sup.EnginePath) && DateTime.UtcNow - t0 > TimeSpan.FromSeconds(60));
            if (!engineOk || DateTime.UtcNow - t0 < TimeSpan.FromSeconds(15)) continue;
            var r = await HelperClient.Call(new { op = "update.ok", version = mine });
            if (r["error"] == null) { store.Log(Actor.System, "System", $"Updated from {ust.From} to {mine}: running normally"); return; }
            if (r["noHelper"] != null)
            {
                if (DateTime.UtcNow - lastStart > TimeSpan.FromMinutes(1)) { lastStart = DateTime.UtcNow; var why = HelperClient.TryStartService(); if (!warned) { warned = true; store.Log(Actor.System, "System", $"Version {mine} is running, but the Wall Pro helper service is not running" + (why == null ? "; asked Windows to start it" : ": " + why), "Warning"); } }
                await Task.Delay(5000);
                continue;
            }
            store.Log(Actor.System, "System", "Update health report: " + (string?)r["error"], "Warning");
            return;
        }
    });

app.UseWebSockets();
// 1.4: everything on the remote-console port goes to a controller's console.
var remote = app.Services.GetRequiredService<RemoteConsole>();
// 15 Dec 2026 (Sign Pro Cloud): in Hipersign's cloud the container is updated and run by Hipersign, so the customer's
// console cannot install updates, stop the engine or change the server's own network and maintenance settings.
app.Use(async (c, next) =>
{
    if (ServerRole.Cloud && c.Request.Method != "GET" && ServerRole.CloudBlocked(c.Request.Path.Value ?? ""))
    { c.Response.StatusCode = 403; await c.Response.WriteAsJsonAsync(new { error = "Hipersign runs this part of Sign Pro Cloud for you." }); return; }
    await next();
});
// 28 Dec 2026 (redundant pair): the standby controller takes its setup from the active one, so changes made on it would be
// overwritten: they are refused with a pointer to the active controller (signing in, the pair itself and the engine stay open).
app.Use(async (c, next) =>
{
    var path = c.Request.Path.Value ?? "";
    if (Redundancy.Standby && c.Request.Method != "GET" && path.StartsWith("/api/") && !path.StartsWith("/api/pair") && !path.StartsWith("/api/login")
        && !path.StartsWith("/api/logout") && !path.StartsWith("/api/engine") && !path.StartsWith("/api/me") && !path.StartsWith("/api/screens/"))
    {
        var p = app.Services.GetRequiredService<Store>().Settings.Pair;
        c.Response.StatusCode = 409;
        await c.Response.WriteAsJsonAsync(new { error = $"This is the standby controller of a redundant pair. Make changes on the controller that drives the wall{(p?.Peer is string u ? " (" + u + ")" : "")}.", standby = true, active = p?.Peer });
        return;
    }
    await next();
});
// 16 Dec 2026 (R1): when anyone (a screen, a person) last used this server; the cloud host lets a free account sleep
// after a day without any (it wakes on the next visit).
var lastUse = DateTime.UtcNow;
app.Use(async (c, next) => { if (!c.Request.Path.StartsWithSegments("/api/cloud")) lastUse = DateTime.UtcNow; await next(); });
app.Use(async (c, next) => { if (RemoteConsole.Port > 0 && c.Connection.LocalPort == RemoteConsole.Port) await remote.Handle(c); else await next(); });
// 1.2 QA: a request in the wrong shape (an array instead of an object, a number instead of text, a missing field)
// is the caller's mistake: answer 400 with a plain message, never a bare 500. Real faults are logged.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception e) when (!ctx.Response.HasStarted && ctx.Request.Path.StartsWithSegments("/api")
        && e is InvalidOperationException or KeyNotFoundException or FormatException or System.Text.Json.JsonException or ArgumentException or BadHttpRequestException)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { error = "The request is not in the expected form. Check the API reference (/api.html)." });
    }
    catch (Exception e) when (!ctx.Response.HasStarted && ctx.Request.Path.StartsWithSegments("/api") && e is not OperationCanceledException)
    {
        app.Logger.LogError(e, "{Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        try { app.Services.GetRequiredService<Store>().Log(Actor.System, "System", $"Internal error on {ctx.Request.Method} {ctx.Request.Path}: {e.GetType().Name}: {e.Message}", "Error"); } catch { }
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { error = "Something went wrong on the controller. The details are in the event log." });
    }
});
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    // 18 Dec 2026 (R2): the player page may be shown in the Samsung (Tizen) and LG (webOS) apps' frame; it has no
    // buttons that change anything (pairing is done from the console), so framing it is harmless.
    if (!ctx.Request.Path.Equals("/signage", StringComparison.OrdinalIgnoreCase)) ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    await next();
});
// 1.1: once the own certificate is loaded (needs the settings), use it.
Certs.LoadCustom(dataDir, store.Settings.CertPassword);
// 1.1 security: console only over HTTPS for other PCs (this PC, the wall engine and its pages stay on HTTP).
app.Use(async (ctx, next) =>
{
    if (store.Settings.HttpsOnly && !ctx.Request.IsHttps && Room.HttpsPort > 0 && !System.Net.IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress ?? System.Net.IPAddress.Loopback))
    {
        var path = ctx.Request.Path.Value ?? "";
        if (path.StartsWith("/trust")) { await next(); return; }   // the certificate itself is fetched before it is trusted
        var host = ctx.Request.Host.Host;
        var to = $"https://{(host.Contains(':') ? "[" + host + "]" : host)}:{Room.HttpsPort}{path}{ctx.Request.QueryString}";
        if (path.StartsWith("/api/") || path.StartsWith("/ws"))
        {
            ctx.Response.StatusCode = 403;
            await ctx.Response.WriteAsJsonAsync(new { error = "This controller only accepts the console over HTTPS: " + to });
            return;
        }
        ctx.Response.Redirect(to, false, true);
        return;
    }
    // Changes count as activity for the idle sign-out (reading does not: open consoles refresh by themselves).
    if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method)) auth.Touch(ctx);
    await next();
});
// 0.8: when two-step sign-in is required, a person who has not set it up yet can only do that (and sign out).
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value ?? "";
    if (p.StartsWith("/api/") && !p.StartsWith("/api/me/") && p is not ("/api/login" or "/api/login/code" or "/api/logout" or "/api/state")
        && auth.Resolve(ctx) is { Needs2fa: true })
    {
        ctx.Response.StatusCode = 403;
        await ctx.Response.WriteAsJsonAsync(new { error = "Set up two-step sign-in first.", setup2fa = true });
        return;
    }
    await next();
});
// 1.9: a RoomBook door panel of another room only reaches its own door calls, nothing else on this server.
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value ?? "";
    if ((p.StartsWith("/api/") || p.StartsWith("/ws")) && !p.StartsWith("/api/door") && p is not ("/api/panel/pin" or "/api/panel/me")
        && ctx.Request.Headers.ContainsKey("X-Panel-Key") && auth.Resolve(ctx) is { IsPanel: true, Role: "Door panel" })
    {
        ctx.Response.StatusCode = 403;
        await ctx.Response.WriteAsJsonAsync(new { error = "A door panel can only show and book its own room." });
        return;
    }
    await next();
});
// 13 Dec 2026 (Sign Pro): branch managers act only on their screens, and with approval on, what editors publish waits.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? ""; var m = ctx.Request.Method;
    if (!path.StartsWith("/api/ds/") || m is "GET" or "HEAD" or "OPTIONS" || ctx.Items.ContainsKey("hs.replay")) { await next(); return; }
    var a0 = auth.Resolve(ctx); if (a0 == null || a0.Level >= 3) { await next(); return; }
    var rights0 = ctx.RequestServices.GetRequiredService<SignageRights>();
    ctx.Request.EnableBuffering(); string body0;
    using (var rd = new StreamReader(ctx.Request.Body, System.Text.Encoding.UTF8, false, 4096, leaveOpen: true)) body0 = await rd.ReadToEndAsync();
    ctx.Request.Body.Position = 0;
    var v = rights0.Check(a0, m, path, body0);
    if (v == null) { await next(); return; }
    if (v.Status == 403) { ctx.Response.StatusCode = 403; await ctx.Response.WriteAsJsonAsync(new { error = v.Error }); return; }
    var st0 = ctx.RequestServices.GetRequiredService<Store>();
    var ch = new DsChange { Id = Store.NewId("chg"), ById = a0.Id, By = a0.Name, Method = m, Path = path, Body = body0.Length > 200_000 ? body0[..200_000] : body0, Summary = v.Summary ?? "", Content = v.Content ?? "" };
    st0.SaveChange(ch); st0.Log(a0, "Signage", "Waiting for approval: " + ch.Summary);
    ctx.Response.StatusCode = 202; await ctx.Response.WriteAsJsonAsync(new { pending = true, id = ch.Id, summary = ch.Summary });
});
// 11 Dec 2026: an ended product is locked at once. Its changes are refused here (console, API, apps alike); reading stays
// open so the wall keeps its last layout and the door panels their schedule. The wall pages serve Wall Pro and Meeting
// Rooms alike, so they lock only when both have ended. Users, logs, system, licence and updates always stay open.
string? LockedProduct(string path, string method)
{
    bool write = method is not ("GET" or "HEAD" or "OPTIONS");
    bool L(string id) => licence.Locked(id);
    bool Seg(params string[] ps) => ps.Any(x => path == x || path.StartsWith(x + "/"));
    if (!write) return null;   // operator PCs and display nodes are refused by their own seat check, with the reason
    if (Seg("/api/operators", "/api/nodes", "/api/route", "/api/walls", "/api/ai/wall", "/api/ai/sops", "/api/ai/vision", "/api/led")) return L("videowall") ? "Wall Pro" : null;
    if (Seg("/api/layouts", "/api/sources", "/api/displays", "/api/wall", "/api/recall", "/api/schedules", "/api/tour", "/api/groups",
            "/api/folders", "/api/recordings", "/api/edid", "/api/screens", "/api/command", "/api/message", "/api/onvif", "/api/audio", "/api/alarms"))
        return L("videowall") && L("rooms") ? "Wall Pro" : null;
    if (Seg("/api/room") || (Seg("/api/panel") && path is not ("/api/panel/pin" or "/api/panel/me"))) return L("rooms") ? "Meet Pro" : null;
    if (Seg("/api/booking", "/api/spaces", "/api/spaces-accounts")) return L("booking") ? "Book Pro" : null;
    if (Seg("/api/panels")) return L("rooms") && L("booking") ? "Meet Pro and Book Pro" : null;
    if (Seg("/api/media")) return L("videowall") && L("rooms") && L("booking") && L("signage") && L("queue") && L("wayfinding") ? "Hipersign" : null;
    // 24 Dec 2026: Way Pro; showing the way out on the kiosks always works.
    if (Seg("/api/way") && !Seg("/api/way/evac", "/api/way/k", "/api/way/p")) return L("wayfinding") ? "Way Pro" : null;
    // 12 Dec 2026: Sign Pro; an emergency alert still goes out on a locked product (safety first).
    if (Seg("/api/ds") && !Seg("/api/ds/alerts")) return L("signage") ? "Sign Pro" : null;
    return null;
}
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value ?? "";
    if (p.StartsWith("/api/") && LockedProduct(p, ctx.Request.Method) is { } prod)
    {
        ctx.Response.StatusCode = 403;
        await ctx.Response.WriteAsJsonAsync(new { error = Licence.LockedMessage(prod), locked = prod });
        return;
    }
    await next();
});
// How long the server itself took for an API call (diagnostics: tells a slow server from a slow network or client).
app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/api")) { await next(); return; }
    var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
    ctx.Response.OnStarting(() => { ctx.Response.Headers["X-Elapsed-Ms"] = ((int)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds).ToString(); return Task.CompletedTask; });
    await next();
});
if (Directory.Exists(consoleDir))
{
    var fp = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(consoleDir);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fp });
    var types = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
    types.Mappings[".mjs"] = "text/javascript"; types.Mappings[".webmanifest"] = "application/manifest+json";
    types.Mappings[".py"] = "text/x-python; charset=utf-8"; types.Mappings[".cs"] = "text/plain; charset=utf-8";
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fp, ContentTypeProvider = types, OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
}

// ---------- helpers ----------
Actor? Who(HttpContext c) { var w = c.Items.TryGetValue("hs.actor", out var ha) && ha is Actor hx ? hx : auth.Resolve(c); return w is { Role: Roles.Api } && licence.FreeBlock("api") != null ? null : w; }   // 13 Dec 2026: an approved change runs in the approver's name; 16 Dec 2026 (R1): no API on the free plan
var owners = app.Services.GetRequiredService<WallOwners>();
// 1.4 control room: a wall taken by someone else answers 423 with who has it.
IResult Taken(string why) => Results.Json(new { error = why, taken = true }, statusCode: 423);
IResult Deny(Actor? a) => a == null ? Results.Json(new { error = "Sign in first." }, statusCode: 401) : Results.Json(new { error = "Your role cannot do that." }, statusCode: 403);
IResult Bad(string msg) => Results.Json(new { error = msg }, statusCode: 400);
string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "?";
static string Clean(string? s, int max = 200) => (s ?? "").Trim() is var t && t.Length > max ? t[..max] : (s ?? "").Trim();

object SourceView(Source s) => new
{
    s.Id, s.Name, s.Type, typeLabel = SourceTypes.Label(s.Type), s.Addr, s.Backup, s.AddrLow, s.Transport, s.LowLatency, s.Loop, s.ReconnectSec,
    s.Reload, s.Zoom, s.User, hasSecret = !string.IsNullOrEmpty(s.Secret), s.State, s.Fmt, s.Width, s.Height, s.AudioDevice,
    s.Color, s.Bg, s.Speed, s.Items, s.Interval, s.DefaultCrop, onvif = s.Onvif != null, s.Ptz, s.Visca, folder = s.Folder ?? "", s.Feed, s.FeedMin, s.FeedStatus,
    tags = s.Tags ?? new(), expires = s.Expires ?? "", mw = s.MediaW, mh = s.MediaH, dur = s.Duration, bytes = s.Bytes, light = app.Services.GetRequiredService<LightVideos>().View(s),
    page = s.Type == SourceTypes.Document ? s.Page : (int?)null, pages = s.Type == SourceTypes.Document ? Docs.Pages(s.Id) : (int?)null,
    sender = s.Type == SourceTypes.Sender ? app.Services.GetRequiredService<Operators>().SenderView(s.Id) : null,
    // 31 Dec 2026: a capture input whose device the engine no longer lists (not counted, and it can be deleted).
    gone = link.DeviceGone(s)
};

object EngineView() => new
{
    connected = link.Connected, version = link.Version, supervised = sup.Enabled, restarts = sup.Restarts,
    stopped = sup.Paused, stoppedUntil = sup.PausedUntil?.ToString("o"), stoppedBy = sup.PausedBy, maintenance = store.Settings.Maintenance,
    rdpHelper = link.RdpHelper, gstreamer = link.GStreamer, audioIn = link.AudioIn, audioOut = link.AudioOut, windows = link.Windows,
    since = link.ConnectedAt?.ToString("o"), status = link.Status
};

object MeView(Actor a)
{
    var u = store.Users.FirstOrDefault(x => x.Id == a.Id);
    return new { a.Id, a.Name, a.Role, level = a.Level, mustChange = u?.MustChange ?? false, kind = u?.Kind ?? (a.Id == "central" ? "central" : "api"), totpOn = u?.TotpOn ?? false,
        setup2fa = a.Needs2fa, restricted = a.Restricted, require2fa = store.Settings.Require2fa, favs = u?.Favs ?? new List<string>(), menu = u?.Menu, roleMenu = store.Settings.RoleMenus.GetValueOrDefault(a.Role), roleMenus = a.Level >= 3 ? store.Settings.RoleMenus : null, idleMinutes = store.Settings.IdleMinutes,
        pwRules = new { min = Math.Clamp(store.Settings.PwMinLen, 8, 64), mix = store.Settings.PwMix, symbol = store.Settings.PwSymbol } };
}
object StateFor(Actor a)
{
    if (a.Needs2fa) return new { me = MeView(a) };
    // People with limited rights see their layouts, and their sources plus any other source those layouts show (locked).
    var lays = store.Layouts.Where(l => a.CanLayout(l.Id) && a.CanWall(l.WallId)).ToList();
    var shown = new HashSet<string>(lays.SelectMany(l => l.Wins.Select(w => w.Src)));
    var lic = licence.Current();
    return new
    {
    me = MeView(a),
    wall = store.Wall,
    walls = store.Walls.Where(w => a.CanWall(w.Id)).Select(w => new { w.Id, w.Name, w.Cols, w.Rows, w.Dw, w.Dh, w.Bg, w.Bezel, w.Monitors, w.Network, onWall = store.OnWallOf(w.Id), w.Grids }),
    onWall = store.Settings.OnWall,
    pair = store.Settings.Pair is { Role: not "off" } pp ? new { role = pp.Role, active = pp.Active, peer = pp.Peer, peerName = pp.PeerName } : null,   // 28 Dec 2026
    sources = store.OrderedSources().Where(s => a.CanSource(s.Id) || shown.Contains(s.Id)).Select(s => a.CanSource(s.Id) ? SourceView(s) : LockedView(s)),
    mediaFolders = MediaFolderList(),   // 19 Dec 2026
    layouts = lays,
    groups = a.Level >= 3 ? store.Groups : null,
    licence = new { lic.State, lic.Message, lic.Edition, lic.DaysLeft, watermark = lic.Watermark != null, lic.Tier, lic.Pro },
    products = licence.Products(ServerRole.Only),
    addons = new { operatorPcs = licence.Seats("operator").Allowed, displayNodes = licence.Seats("nodes").Allowed, share = licence.ShareOn(), shareInfo = licence.Share() },
    security = a.Level >= 3 ? new { store.Settings.Require2fa, store.Settings.HttpsOnly, store.Settings.IdleMinutes, store.Settings.SessionHours,
        store.Settings.PwMinLen, store.Settings.PwMix, store.Settings.PwSymbol, store.Settings.PwMaxDays, store.Settings.LockFails, store.Settings.LockMinutes,
        cert = Certs.Info(), httpsPort = Room.HttpsPort, locked = auth.Locked().Select(l => new { l.name, until = l.until.ToString("o") }), sso = new { on = store.Settings.SsoOn, kind = store.Settings.SsoKind, preset = store.Settings.SsoPreset, name = store.Settings.SsoName, issuer = store.Settings.SsoIssuer, clientId = store.Settings.SsoClientId,
            hasSecret = !string.IsNullOrEmpty(store.Settings.SsoClientSecret), samlUrl = store.Settings.SsoSamlUrl, samlIssuer = store.Settings.SsoSamlIssuer, samlCert = store.Settings.SsoSamlCert,
            groupsClaim = store.Settings.SsoGroupsClaim, domains = store.Settings.SsoDomains, defaultRole = store.Settings.SsoDefaultRole, only = store.Settings.SsoOnly },
        dirOn = store.Settings.DirOn, dirServer = store.Settings.DirServer, dirPort = store.Settings.DirPort,
        dirSsl = store.Settings.DirSsl, dirDomain = store.Settings.DirDomain, dirBaseDn = store.Settings.DirBaseDn, dirBindUser = store.Settings.DirBindUser,
        dirHasSecret = !string.IsNullOrEmpty(store.Settings.DirBindSecret) } : null,
    schedules = store.Schedules,
    maintenance = Scheduler.MaintenanceNow(store), maintWindows = store.Settings.Maint,
    messages = store.Settings.Messages.Where(m => a.CanWall(m.Wall) && (m.Until == null || m.Until > DateTime.UtcNow)),
    missingOutputs = store.MissingOutputs,
    recordingNow = store.Recordings.Count(r => r.State == "recording"),
    recovery,
    // 1.4 control room: who controls each wall, and who is using a computer window
    owners = owners.Walls.Select(kv => new { wall = kv.Key, key = kv.Value.Key, name = kv.Value.Name, role = kv.Value.Role, since = kv.Value.Since.ToString("o"), note = kv.Value.Note, mine = kv.Value.Key == owners.KeyOf(a), canTakeOver = owners.CanTakeOver(a, kv.Value) }),
    kvm = owners.KvmView(),
    control = new { idleMin = store.Settings.OwnIdleMin, takeover = store.Settings.OwnTakeover, controlSystems = store.Settings.OwnControlSystems, kvmLockSec = store.Settings.KvmLockSec },
    meKey = owners.KeyOf(a),
    picture = store.Picture.ToDictionary(kv => kv.Key, kv => new { kv.Value.still, kv.Value.black }),
    alarmRules = a.Level >= 2 ? store.AlarmRules : null,
    alarms = app.Services.GetRequiredService<Alarms>().Now.Select(x => new { x.Id, x.RuleId, x.Name, x.Reason, since = x.Since.ToString("o"), x.Acked, x.AckedBy, x.Priority }),
    screens = store.Screens.Select(x => new { x.Id, x.Name, x.Protocol, x.Transport, x.Host, x.Port, x.SerialPort, x.Baud, x.SetId, x.Mac, hasSecret = !string.IsNullOrEmpty(x.Secret), x.State, x.Detail, x.Input, x.InputBackup, x.Output, x.InputNow }),
    users = a.Level >= 3 ? store.Users.Select(u => new { u.Id, u.Name, u.Username, u.Email, u.Role, u.Group, u.On, u.Last, u.Kind, u.TotpOn, u.Sources, u.Layouts, u.Walls, u.NoRecord, u.SignGroups, u.SignApprover }) : null,
    settings = new
    {
        store.Settings.AutoStart, store.Settings.Kiosk, store.Settings.Ntp, store.Settings.Lang, store.Settings.TelnetPort,
        telnetPassword = a.Level >= 3 ? store.Settings.TelnetPassword : null, store.Settings.SerialPort, store.Settings.SerialBaud,
        apiKey = a.Level >= 3 ? store.Settings.ApiKey : null, store.Settings.EngineMode,
        store.Settings.MasterVolume, store.Settings.MasterMute, store.Settings.AudioOut,
        store.Settings.TourLayouts, store.Settings.TourSec, store.Settings.TourOn, store.Settings.TransitionMs, store.Settings.ShrinkPictures, store.Settings.LowStreamBelow,
        store.Settings.WinStyles,
        store.Settings.LabelSize, store.Settings.LabelColor, store.Settings.LabelBg, store.Settings.LabelBgOpacity,
        alerts = a.Level >= 3 ? new { to = store.Settings.AlertTo, smtpHost = store.Settings.SmtpHost, smtpPort = store.Settings.SmtpPort, smtpTls = store.Settings.SmtpTls,
            smtpUser = store.Settings.SmtpUser, hasSecret = !string.IsNullOrEmpty(store.Settings.SmtpSecret), from = store.Settings.AlertFrom, webhook = store.Settings.AlertWebhook,
            delaySec = store.Settings.AlertDelaySec, sources = store.Settings.AlertSources, engine = store.Settings.AlertEngine, screens = store.Settings.AlertScreens,
            hardware = store.Settings.AlertHardware, cpuTemp = store.Settings.HealthCpuTemp, gpuTemp = store.Settings.HealthGpuTemp, cpuLoad = store.Settings.HealthCpuLoad,
            memory = store.Settings.HealthMemory, diskFree = store.Settings.HealthDiskFree,
            displays = store.Settings.AlertDisplays, frozenSec = store.Settings.AlertFrozenSec, blackSec = store.Settings.AlertBlackSec } : null,

        snmp = a.Level >= 3 ? new { on = store.Settings.SnmpOn, port = store.Settings.SnmpPort, community = store.Settings.SnmpCommunity, trapHost = store.Settings.SnmpTrapHost,
            contact = store.Settings.SnmpContact, location = store.Settings.SnmpLocation, enterprise = $"1.3.6.1.4.1.{Snmp.Pen}" } : null
    },
    engine = EngineView(),
    server = new { hideMore = brand.Active != null, version = typeof(Store).Assembly.GetName().Version?.ToString(3), machine = Environment.MachineName, os = System.Runtime.InteropServices.RuntimeInformation.OSDescription, dataDir,
        // How other computers on the network reach this console (the installer opens port 8080 in the firewall).
        lan = Room.LanAddresses().Select(ip => $"http://{ip}:{EngineLink.HttpPort}").ToList(), centralOn = store.Settings.CentralOn,
        // 1.9: "booking" = a RoomBook server only (Linux, on-premise or in Hipersign's cloud): no wall, no meeting room PC.
        // 15 Dec 2026: "signage" = a Sign Pro server only; cloud = one customer's container in Hipersign's cloud.
        role = ServerRole.Only ?? "controller", cloud = ServerRole.Cloud }
    };
}
object LockedView(Source s) => new { s.Id, s.Name, s.Type, typeLabel = SourceTypes.Label(s.Type), s.State, s.Fmt, locked = true, s.Items, Addr = "" };
// Rights check for one source or layout; a 403 with a plain reason.
IResult NoRight(string what) => Results.Json(new { error = $"You do not have access to this {what}." }, statusCode: 403);
// A new source or layout made by someone with limited rights joins their own list (local accounts; directory rights come from groups).
void Grant(Actor a, string? source = null, string? layout = null)
{
    if (a.Level >= 3) return;
    var u = store.Users.FirstOrDefault(x => x.Id == a.Id); if (u == null || u.Kind is "directory" or "sso") return;
    var ch = false;
    if (source != null && u.Sources != null && !u.Sources.Contains(source)) { u.Sources.Add(source); ch = true; }
    if (layout != null && u.Layouts != null && !u.Layouts.Contains(layout)) { u.Layouts.Add(layout); ch = true; }
    if (ch) store.SaveUser(u);
}

static void Norm(Win w, Wall wall)
{
    w.W = Math.Clamp(w.W, 32, wall.Width); w.H = Math.Clamp(w.H, 18, wall.Height);
    w.X = Math.Clamp(w.X, 0, wall.Width - w.W); w.Y = Math.Clamp(w.Y, 0, wall.Height - w.H);
    w.Crop = NormCrop(w.Crop);
    w.Label = (w.Label ?? "").Trim() is var lb && lb.Length > 80 ? lb[..80] : lb;
    if (w.LabelPos is not ("tl" or "tc" or "tr" or "bl" or "bc" or "br")) w.LabelPos = "tl";
    w.BorderW = Math.Clamp(w.BorderW, 0, 60);
    if (string.IsNullOrEmpty(w.Id)) w.Id = Store.NewId("w");
    if (!System.Text.RegularExpressions.Regex.IsMatch(w.Bcol ?? "", "^#[0-9a-fA-F]{6}$")) w.Bcol = "#e5484d";
    if (w.Fit is not ("stretch" or "fit" or "fill")) w.Fit = "stretch";
    w.Opacity = Math.Clamp(w.Opacity == 0 ? 100 : w.Opacity, 5, 100);
    w.Rotate = ((w.Rotate % 360) + 360) % 360;   // 10 Dec 2026 (note 1): any whole angle, not only 90/180/270
    w.Bright = Math.Clamp(w.Bright, -100, 100); w.Contrast = Math.Clamp(w.Contrast, -100, 100); w.Sat = Math.Clamp(w.Sat, -100, 100);
    w.Hue = Math.Clamp(w.Hue, -180, 180); w.Temp = Math.Clamp(w.Temp, -100, 100); w.Sharp = Math.Clamp(w.Sharp, 0, 100);
    w.Gamma = w.Gamma <= 0 ? 1 : Math.Round(Math.Clamp(w.Gamma, 0.2, 3), 2); w.KeyTol = Math.Clamp(w.KeyTol, 0, 100);
    if (w.Key != null && !System.Text.RegularExpressions.Regex.IsMatch(w.Key, "^#[0-9a-fA-F]{6}$")) w.Key = null;
    w.Vol = Math.Clamp(w.Vol, 0, 150); w.AudioDelay = Math.Clamp(w.AudioDelay, 0, 5000); w.AudioPrio = Math.Clamp(w.AudioPrio, 0, 9);
    w.AudioOut = string.IsNullOrWhiteSpace(w.AudioOut) ? null : (w.AudioOut.Length > 400 ? w.AudioOut[..400] : w.AudioOut);
    if (w.Group is { } g) w.Group = g.Length == 0 ? null : g[..Math.Min(40, g.Length)];
}
/// <summary>Crop as % trimmed from each side. Up to 8x zoom: at least 12% of the picture stays, both ways.</summary>
static double[] NormCrop(double[]? c)
{
    var o = new double[4];
    if (c is not { Length: 4 }) return o;
    for (int i = 0; i < 4; i++) o[i] = Math.Round(Math.Clamp(double.IsFinite(c[i]) ? c[i] : 0, 0, 88), 2);
    if (o[0] + o[2] > 88) { var k = 88 / (o[0] + o[2]); o[0] *= k; o[2] *= k; }
    if (o[1] + o[3] > 88) { var k = 88 / (o[1] + o[3]); o[1] *= k; o[3] *= k; }
    return o;
}
void NormLayoutBg(Layout l)
{
    l.Bg = System.Text.RegularExpressions.Regex.IsMatch(l.Bg ?? "", "^#[0-9a-fA-F]{6}$") ? l.Bg! : "";
    if (l.BgImage != null && !store.Sources.Any(x => x.Id == l.BgImage && x.Type == SourceTypes.Image)) l.BgImage = null;
}
static string Hex(string? v, string dflt) => System.Text.RegularExpressions.Regex.IsMatch(v ?? "", "^#[0-9a-fA-F]{6}$") ? v! : dflt;

// ---------- sign-in ----------
app.MapPost("/api/login", (HttpContext c, JsonElement b) =>
{
    var u = b.TryGetProperty("username", out var x) ? x.GetString() ?? "" : "";
    var p = b.TryGetProperty("password", out var y) ? y.GetString() ?? "" : "";
    return LoginReply(c, auth.Login(u, p, Ip(c)));
});
// ---------- 18 Dec 2026 (R3): single sign-on (OpenID Connect / SAML) ----------
app.MapGet("/api/login/sso", (Sso sso) => Results.Ok(new { on = sso.On, button = sso.On ? sso.Button : null, only = sso.On && store.Settings.SsoOnly, preset = store.Settings.SsoPreset }));
app.MapGet("/auth/sso/start", async (HttpContext c, Sso sso) =>
{
    if (!sso.On) return Results.Redirect("/#sso=" + Uri.EscapeDataString("Single sign-on is not set up."));
    try { return Results.Redirect(await sso.Start(c)); }
    catch (Exception e) { store.Log(new Actor("", "system", ""), "User", "Single sign-on: the provider cannot be reached (" + e.Message + ")", "Error"); return Results.Redirect("/#sso=" + Uri.EscapeDataString("The sign-in provider cannot be reached. Try again or use a local account.")); }
});
IResult SsoDone(HttpContext c, Sso sso, Sso.Person? p, string? err, string how)
{
    User? u = null;
    if (p != null) (u, err) = sso.Account(p);
    if (u == null) { store.Log(new Actor("", "unknown", ""), "User", $"Single sign-on refused{(p != null ? " for " + p.Login : "")} from {Ip(c)}: {err}", "Denied"); return Results.Redirect("/#sso=" + Uri.EscapeDataString(err ?? "Sign-in failed.")); }
    var r = auth.StartSso(u, Ip(c), how);
    c.Response.Cookies.Append(Auth.Cookie, r.Token!, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, Secure = c.Request.IsHttps });
    return Results.Redirect("/");
}
app.MapGet("/auth/sso/callback", async (HttpContext c, Sso sso, string? code, string? state, string? error) =>
{
    Sso.Person? p = null; string? err;
    try { (p, err) = await sso.Callback(c, code, state, error); } catch (Exception e) { err = "The sign-in could not be finished (" + e.GetType().Name + ")."; }
    return SsoDone(c, sso, p, err, "single sign-on (OpenID)");
});
app.MapPost("/auth/saml/acs", async (HttpContext c, Sso sso) =>
{
    var f = c.Request.HasFormContentType ? await c.Request.ReadFormAsync() : null;
    var (p, err) = sso.Acs(c, f?["SAMLResponse"].ToString(), f?["RelayState"].ToString());
    return SsoDone(c, sso, p, err, "single sign-on (SAML)");
}).DisableAntiforgery();
app.MapGet("/auth/saml/metadata", (HttpContext c, Sso sso) => Results.Text(sso.Metadata(c), "application/samlmetadata+xml"));
// Step 2 for people with two-step sign-in: the code from their authenticator app.
app.MapPost("/api/login/code", (HttpContext c, JsonElement b) =>
    LoginReply(c, auth.LoginCode(b.TryGetProperty("ticket", out var t) ? t.GetString() ?? "" : "", b.TryGetProperty("code", out var k) ? k.GetString() ?? "" : "", Ip(c))));
IResult LoginReply(HttpContext c, Auth.LoginResult r)
{
    if (r.Ticket != null && r.Token == null)
        return r.Error == null ? Results.Ok(new { ok = false, needCode = true, ticket = r.Ticket }) : Results.Json(new { error = r.Error, needCode = true, ticket = r.Ticket }, statusCode: 401);
    if (r.Token == null) return Results.Json(new { error = r.Error }, statusCode: 401);
    c.Response.Cookies.Append(Auth.Cookie, r.Token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, IsEssential = true, Secure = c.Request.IsHttps });
    var user = r.User!;
    return Results.Ok(new { ok = true, token = r.Token, name = user.Name, role = user.Role, mustChange = user.MustChange && user.Kind is not ("directory" or "sso"), setup2fa = r.Setup2fa });
}
// ---------- 16 Dec 2026: "Forgot password?" ----------
// A reset link by email to the address set for the account (Users page), valid 30 minutes and once. The answer is the
// same whether the account exists or not. No email or no mail server: the person is told to ask an administrator
// (or, on Sign Pro Cloud, Hipersign support, who can set a new admin password from the portal).
var resets = new System.Collections.Concurrent.ConcurrentDictionary<string, (string uid, DateTime exp)>();
var resetAsks = new System.Collections.Concurrent.ConcurrentDictionary<string, List<DateTime>>();
app.MapPost("/api/login/forgot", async (HttpContext c, JsonElement b, Alerts alerts) =>
{
    var ip = Ip(c); var asks = resetAsks.GetOrAdd(ip, _ => new());
    lock (asks) { asks.RemoveAll(t => t < DateTime.UtcNow.AddHours(-1)); if (asks.Count >= 5) return Results.Json(new { error = "Too many requests. Try again in an hour." }, statusCode: 429); asks.Add(DateTime.UtcNow); }
    var who = (Str(b, "who") ?? "").Trim();
    const string generic = "If that account has an email address, a link to choose a new password is on its way (valid 30 minutes). No email? Ask your administrator to set a new password on the Users page.";
    if (who.Length == 0) return Bad("Type your user name or email address.");
    var u = store.Users.FirstOrDefault(x => x.On && x.Kind == "local" && (x.Username.Equals(who, StringComparison.OrdinalIgnoreCase) || (x.Email.Length > 0 && x.Email.Equals(who, StringComparison.OrdinalIgnoreCase))));
    if (u == null || u.Email.Length == 0) { store.Log(Actor.System, "User", $"Password reset asked for '{who[..Math.Min(who.Length, 40)]}' from {ip}: no account with an email"); return Results.Ok(new { message = generic, cloud = ServerRole.Cloud }); }
    var t = Store.NewKey() + Store.NewKey(); resets[t] = (u.Id, DateTime.UtcNow.AddMinutes(30));
    var link = $"{c.Request.Scheme}://{c.Request.Host}/?reset={t}";
    var r = await alerts.Mail(new[] { u.Email }, "Hipersign: choose a new password",
        $"Hello {u.Name},\n\nSomeone (hopefully you) asked to reset the password of '{u.Username}' on {c.Request.Host}.\n\nChoose a new password here (valid 30 minutes, once):\n{link}\n\nIf you did not ask, ignore this email; your password stays as it is.\n\nHipersign");
    store.Log(Actor.System, "User", $"Password reset link for {u.Username} from {ip}: {r}");
    return Results.Ok(new { message = generic, cloud = ServerRole.Cloud });
});
app.MapPost("/api/login/reset", (HttpContext c, JsonElement b) =>
{
    var t = Str(b, "token") ?? ""; var pw = Str(b, "password") ?? "";
    if (!resets.TryGetValue(t, out var r) || r.exp < DateTime.UtcNow) return Bad("This link has expired or was already used. Ask for a new one.");
    var u = store.Users.FirstOrDefault(x => x.Id == r.uid && x.On); if (u == null) return Bad("This account is switched off.");
    if (Auth.PasswordProblem(pw, store.Settings, u.Username) is string pp) return Bad(pp);
    resets.TryRemove(t, out _);
    u.Hash = Auth.Hash(pw); u.MustChange = false; u.PwChanged = DateTime.UtcNow; store.SaveUser(u); auth.EndSessionsFor(u.Id);
    store.Log(Actor.System, "User", $"{u.Username} chose a new password with an emailed reset link ({Ip(c)})");
    return Results.Ok(new { ok = true, username = u.Username });
});
app.MapGet("/api/session", (HttpContext c) => Results.Ok(new { signedIn = Who(c) != null }));
app.MapPost("/api/logout", (HttpContext c) =>
{
    if (Who(c) is Actor who) owners.SignedOut(who);   // 1.4: walls this person controlled are free again
    var t = c.Request.Cookies[Auth.Cookie]; if (t != null) auth.Logout(t);
    c.Response.Cookies.Delete(Auth.Cookie); return Results.Ok(new { ok = true });
});
app.MapPost("/api/me/password", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a == null) return Deny(a);
    var u = store.Users.FirstOrDefault(x => x.Id == a.Id); if (u == null || u.Kind is "directory" or "sso") return Bad("This account cannot change a password here.");
    var cur = b.GetProperty("current").GetString() ?? ""; var nw = b.GetProperty("next").GetString() ?? "";
    if (!Auth.Verify(cur, u.Hash)) return Bad("The current password is wrong.");
    if (Auth.PasswordProblem(nw, store.Settings, u.Username) is string pp) return Bad(pp);
    if (Auth.Verify(nw, u.Hash)) return Bad("Choose a password different from the current one.");
    u.Hash = Auth.Hash(nw); u.MustChange = false; u.PwChanged = DateTime.UtcNow; store.SaveUser(u);
    store.Log(a, "User", "Changed own password");
    return Results.Ok(new { ok = true });
});

// ---------- two-step sign-in (0.8) ----------
app.MapPost("/api/me/2fa/start", (HttpContext c) =>
{
    var a = Who(c); var u = a == null ? null : store.Users.FirstOrDefault(x => x.Id == a.Id);
    if (u == null) return Deny(a);
    var (secret, uri) = auth.StartTotp(u);
    return Results.Ok(new { secret, uri });
});
app.MapPost("/api/me/2fa/confirm", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); var u = a == null ? null : store.Users.FirstOrDefault(x => x.Id == a.Id);
    if (u == null) return Deny(a);
    if (!auth.ConfirmTotp(u, b.TryGetProperty("code", out var k) ? k.GetString() ?? "" : "", Auth.Token(c)))
        return Bad("That code is not right. Check the phone's clock, then type the newest code.");
    store.Log(a!, "User", "Switched on two-step sign-in");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/me/2fa/off", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); var u = a == null ? null : store.Users.FirstOrDefault(x => x.Id == a.Id);
    if (u == null) return Deny(a);
    if (store.Settings.Require2fa) return Bad("Two-step sign-in is required for everyone here.");
    if (!auth.CheckCode(u, b.TryGetProperty("code", out var k) ? k.GetString() ?? "" : "")) return Bad("That code is not right.");
    auth.ClearTotp(u); store.Log(a!, "User", "Switched off two-step sign-in");
    return Results.Ok(new { ok = true });
});

// ---------- 1.4 white-label ----------
// Public: the share pages, the wall's own screens and the sign-in page show the partner's name and logo.
app.MapGet("/api/brand", () =>
{
    var b = brand.Active;
    return Results.Ok(b == null ? new { active = false } : (object)new { active = true, b.Id, b.Product, b.Company, b.Accent, b.SupportEmail, b.SupportPhone, b.SupportUrl, b.About, apps = b.Apps, logo = b.LogoSha != null ? "/api/brand/logo?v=" + b.LogoSha[..8] : null });
});
app.MapGet("/api/brand/logo", () => brand.Logo is { } l ? Results.File(l, "image/png") : Results.NotFound());
app.MapGet("/api/brand/installed", (HttpContext c) =>
    Who(c) is not { Level: >= 3 } ? Deny(Who(c)) : Results.Ok(new { installed = brand.Installed, active = brand.Active != null, why = brand.Why }));
app.MapPost("/api/brand", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    using var m = new MemoryStream(); await c.Request.Body.CopyToAsync(m);
    if (m.Length == 0 || m.Length > 5_000_000) return Bad("Choose the branding package (.hwb) from Hipersign.");
    var err = brand.Install(m.ToArray()); if (err != null) return Bad(err);
    store.Log(a, "System", $"Installed the branding package for {brand.Installed!.Product} ({brand.Installed.Id})");
    var st = licence.Current(); lastMark = st.Watermark; link.SendScene(); store.Touch("all");
    return Results.Ok(new { installed = brand.Installed, active = brand.Active != null, why = brand.Why });
});
app.MapDelete("/api/brand", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    brand.Remove(); store.Log(a, "System", "Removed the branding package");
    var st = licence.Current(); lastMark = st.Watermark; link.SendScene(); store.Touch("all");
    return Results.Ok(new { ok = true });
});

// ---------- 1.4 languages ----------
// Public: the share pages and the wall's own screens need it before anyone signs in.
app.MapGet("/api/language", () => Results.Ok(new { lang = store.Settings.Language ?? "en" }));
app.MapPut("/api/language", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var l = Str(b, "lang"); if (l is not ("en" or "ar" or "zh")) return Bad("Choose English, Arabic or Chinese.");   // 19 Dec 2026: Chinese
    store.Settings.Language = l == "en" ? null : l; store.SaveSettings(store.Settings);
    store.Log(a, "System", $"Default language: {(l == "ar" ? "Arabic" : l == "zh" ? "Chinese" : "English")}");
    link.SendScene(); store.Touch("all");   // the wall's own pages (welcome, sharing) reload in the new language
    return Results.Ok(new { lang = l });
});

// ---------- licence (0.8) ----------
app.MapGet("/api/licence", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    var st = licence.Status();
    var k = store.Settings.LicenceKey is { Length: > 0 } t ? Licence.Parse(t, out _) : null;
    return Results.Ok(new { st.State, st.Message, st.Watermark, st.Edition, st.Customer, st.Displays, st.Expires, st.DaysLeft, st.Machine, st.Id, st.Tier, st.Pro,
        proFeatures = Licence.ProFeatures.Select(f => new { id = f.Id, name = f.Name }),
        ai = licence.Ai(), support = SupportList(),
        products = licence.Products(ServerRole.Only),
        seats = new { operatorPcs = new { allowed = licence.Seats("operator").Allowed, used = app.Services.GetRequiredService<Operators>().Machines() }, displayNodes = new { allowed = licence.Seats("nodes").Allowed, used = store.Nodes.Count(x => x.Approved) }, share = licence.ShareOn(), shareInfo = licence.Share() }, supplier = licence.Supplier(), aiNeeds = Ai.VisionNeeds,
        online = k?.Online == true, code = k?.Online == true ? store.Settings.LicenceCode : null, @checked = store.Settings.LicenceChecked, server = licence.Server });
});
// 10 Dec 2026: "Try free for 90 days" for one product: the licence server gives a trial key for this PC (once per product).
app.MapPost("/api/licence/trial", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var product = Str(b, "product") ?? "";
    if (Licence.On(licence.ProductState(product))) return Bad("This product is already licensed or in its trial here.");
    var err = await licence.StartTrial(product);
    if (err != null) return Bad(err);
    store.Log(a, "System", $"Started the 90-day trial of {product}");
    lastMark = licence.Current().Watermark; link.SendScene(); store.Touch("all");
    return Results.Ok(licence.ProductState(product));
});
// 11 Dec 2026: a locked product's "Request renewal": to the licence server, and the WhatsApp/email contact for the console's links.
app.MapPost("/api/licence/renewal", async (HttpContext c, JsonElement b, Brand brand) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var product = Str(b, "product") ?? "";
    var quote = Str(b, "kind") == "quote"; var support = Str(b, "kind") == "support";   // 15 Dec 2026: support plan renewals
    var note = support ? ("SUPPORT PLAN RENEWAL (support and updates, 15% of the licence price a year). " + (Str(b, "note") ?? "")).Trim() : Str(b, "note") ?? "";
    var err = await licence.RequestRenewal(product, Str(b, "contact") ?? "", note, quote);
    if (err != null) return Bad(err);
    store.Log(a, "System", quote ? $"Asked the supplier for a quote ({product}): {Str(b, "note")}" : support ? $"Asked the supplier to renew the support plan of {product}" : $"Asked the supplier to renew {product}");
    return Results.Ok(new { ok = true });
});
// 12 Dec 2026: Licence & features, for everyone signed in (read-only).
app.MapGet("/api/licence/features", (HttpContext c) => Who(c) is { Level: >= 0 } ? Results.Ok(LicenceFeatures.View(licence, store)) : Deny(Who(c)));
app.MapGet("/api/licence/contact", (HttpContext c, Brand brand) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    // 11 Dec 2026: the partner who supplied the products (on the licence key), else a white-label brand's support
    // contact; never Hipersign's own. Nothing known: only the request (to the licence server, or copied by hand).
    var p = licence.Supplier(); var b = brand.Active;
    string Digits(string? x) => new((x ?? "").Where(char.IsDigit).ToArray());
    if (p != null && (p.Phone.Length > 0 || p.Email.Length > 0)) return Results.Ok(new { company = p.Name.Length > 0 ? p.Name : "your supplier", phone = p.Phone, whatsapp = Digits(p.Phone), email = p.Email });
    if (b != null) return Results.Ok(new { company = b.Company, phone = b.SupportPhone ?? "", whatsapp = Digits(b.SupportPhone), email = b.SupportEmail ?? "" });
    return Results.Ok(new { company = "", phone = "", whatsapp = "", email = "" });
});
// 1.4 online activation: with the code Hipersign sent; the key comes back from the licence server.
app.MapPost("/api/licence/activate", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var err = await licence.ActivateOnline(Str(b, "code") ?? "");
    if (err != null) return Bad(err);
    var st = licence.Current(); lastMark = st.Watermark;
    store.Log(a, "System", $"Activated online: {st.Message}");
    link.SendScene(); store.Touch("all");
    return Results.Ok(st);
});
// ---------- 16 Dec 2026: Sign Pro Cloud: the Hipersign portal talks to each customer's server ----------
// Only in the cloud role, and only with this container's own token (CLOUD_TOKEN, set by the host when the customer is
// created; the portal gets it from the host agent). Customers' own users cannot reach these.
bool CloudOk(HttpContext c)
{
    var tok = Environment.GetEnvironmentVariable("CLOUD_TOKEN") ?? "";
    if (!ServerRole.Cloud || tok.Length < 24) return false;
    var h = c.Request.Headers.Authorization.ToString();
    var given = h.StartsWith("Bearer ") ? h[7..] : "";
    return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(given)), System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(tok)));
}
app.MapGet("/api/cloud/status", (HttpContext c, DigitalSignage ds) =>
{
    if (!CloudOk(c)) return Results.NotFound();
    var st = licence.Current(); var sp = licence.Products(ServerRole.Only).FirstOrDefault(p => p.Id == "signage");
    long dataBytes = 0; try { dataBytes = new DirectoryInfo(store.DataDir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch { }
    var players = store.DsPlayers;
    return Results.Ok(new
    {
        version = typeof(Store).Assembly.GetName().Version?.ToString(3),
        screens = players.Count, online = players.Count(p => ds.LiveOf(p.Id)?.Seen is DateTime t && DateTime.UtcNow - t < TimeSpan.FromSeconds(90)),
        dataMb = dataBytes / 1048576, users = store.Users.Count(u => u.Kind != "support"),
        idleMinutes = (int)(DateTime.UtcNow - lastUse).TotalMinutes, plan = licence.SignFree ? "free" : "paid",
        lastSignIn = store.Users.Where(u => u.Kind != "support" && u.Last != null).Select(u => u.Last).OrderByDescending(x => x).FirstOrDefault(),
        licence = new { state = st.State, message = st.Message, signage = sp == null ? null : new { sp.State, sp.Tier, sp.Qty, sp.Until } },
        timeZone = DigitalSignage.Iana(TimeZoneInfo.Local)
    });
});
app.MapPost("/api/cloud/sso", (HttpContext c, JsonElement b) =>
{
    if (!CloudOk(c)) return Results.NotFound();
    var who = (Str(b, "who") ?? "").Trim(); if (who.Length is 0 or > 80) return Bad("Who is opening it?");
    var t = Store.NewKey(); cloudSso[t] = (who, DateTime.UtcNow.AddSeconds(60));
    return Results.Ok(new { path = "/cloud-sso?t=" + t });
});
app.MapGet("/cloud-sso", (HttpContext c, string t) =>
{
    if (!ServerRole.Cloud || !cloudSso.TryRemove(t ?? "", out var s) || s.exp < DateTime.UtcNow) return Results.Content("<p style=\"font:16px system-ui;padding:24px\">This link has expired. Open the console again from the Hipersign portal.</p>", "text/html");
    var token = auth.StartSupport(s.who, Ip(c));
    c.Response.Cookies.Append(Auth.Cookie, token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, Secure = true });
    return Results.Redirect("/#signage");
});
// The portal gives each new customer a random first password instead of admin/admin (they choose their own at first sign-in).
app.MapPost("/api/cloud/admin-password", (HttpContext c, JsonElement b) =>
{
    if (!CloudOk(c)) return Results.NotFound();
    var pw = Str(b, "password") ?? ""; if (pw.Length < 12) return Bad("At least 12 characters.");
    var u = store.Users.FirstOrDefault(x => x.Username == "admin" && x.Kind != "support"); if (u == null) return Bad("No admin account.");
    u.Hash = Auth.Hash(pw); u.MustChange = true; u.On = true;
    var em = (Str(b, "email") ?? "").Trim(); if (em.Contains('@') && em.Length <= 120) u.Email = em;
    store.SaveUser(u); auth.EndSessionsFor(u.Id);
    store.Log(Actor.System, "User", "The admin account's password was set by the Hipersign portal");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/cloud/activate", async (HttpContext c, JsonElement b) =>
{
    if (!CloudOk(c)) return Results.NotFound();
    var err = await licence.ActivateOnline(Str(b, "code") ?? "");
    if (err != null) return Bad(err);
    var st = licence.Current(); lastMark = st.Watermark; store.Log(Actor.System, "System", $"Activated online by the Hipersign portal: {st.Message}");
    store.Touch("all"); return Results.Ok(new { st.State, st.Message });
});
app.MapPost("/api/licence/checkin", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var changed = await licence.CheckIn();
    if (changed != null) { store.Log(a, "System", changed); var st = licence.Current(); lastMark = st.Watermark; link.SendScene(); store.Touch("all"); }
    return Results.Ok(new { changed = changed ?? "No change: the licence is up to date." });
});
// "Move to another PC": gives this PC's place on the code back to the licence server and removes the key here.
app.MapPost("/api/licence/release", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var err = await licence.Release();
    if (err != null) return Bad(err);
    var st = licence.Current(); lastMark = st.Watermark;
    store.Log(a, "System", "Released the licence from this PC (to move it to another PC)");
    link.SendScene(); store.Touch("all");
    return Results.Ok(st);
});
// No internet: a request file to take to the offline page; the licence file it gives is loaded like a pasted key.
app.MapGet("/api/licence/request", (HttpContext c, string? code) =>
    Who(c) is not { Level: >= 3 } ? Deny(Who(c)) : Results.File(JsonSerializer.SerializeToUtf8Bytes(licence.RequestFile(code ?? ""), new JsonSerializerOptions { WriteIndented = true }),
        "application/json", $"wallpro-activation-{Licence.MachineId()}.json"));
app.MapPut("/api/licence/server", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var u = (Str(b, "url") ?? "").Trim();
    if (u.Length > 0 && !(Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")) return Bad("Give the licence server's address, like https://licence.hipersign.com");
    store.Settings.LicenceServer = u.Length == 0 || u.TrimEnd('/') == Licence.DefaultServer ? null : u.TrimEnd('/'); store.SaveSettings(store.Settings);
    return Results.Ok(new { server = licence.Server });
});
// Daily check-in with the licence server (keys from it only): renewals and upgrades arrive by themselves.
_ = Task.Run(async () =>
{
    await Task.Delay(TimeSpan.FromMinutes(2));
    while (true)
    {
        try
        {
            var last = store.Settings.LicenceChecked;
            if (last == null || DateTime.UtcNow - last > TimeSpan.FromHours(23))
                if (await licence.CheckIn() is string changed)
                {
                    store.Log(Actor.System, "System", changed);
                    var st = licence.Current(); lastMark = st.Watermark; link.SendScene(); store.Touch("all");
                }
        }
        catch { }
        await Task.Delay(TimeSpan.FromHours(1));
    }
});
app.MapPost("/api/licence", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var err = licence.Apply(b.TryGetProperty("key", out var k) ? k.GetString() ?? "" : "");
    if (err != null) return Bad(err);
    var st = licence.Current(); lastMark = st.Watermark;
    store.Log(a, "System", $"Added a licence key: {st.Message}");
    link.SendScene(); store.Touch("all");
    return Results.Ok(st);
});

// ---------- read ----------
app.MapGet("/api/state", (HttpContext c) => Who(c) is { } a ? Results.Ok(StateFor(a)) : Deny(null));
app.MapGet("/api/status", (HttpContext c) =>
{
    if (Who(c) == null) return Deny(null);
    var lay = store.OnWallLayout;
    return Results.Ok(new { engine = link.Connected ? "running" : "stopped", fps = link.Status?["fps"], wall = store.Wall.Name, layout = lay?.Name, layoutId = lay?.Id, windows = lay?.Wins.Count ?? 0 });
});
// 28 Dec 2026 (camera load test, tools/load-test): what the engine does now: its processor use, memory, slowest loop,
// pictures per second, data loaded onto the graphics cards, and per source the pictures made, drawn and missed.
app.MapGet("/api/engine/perf", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var st = link.Status;
    return Results.Ok(new { engine = link.Connected ? "running" : "stopped", fps = st?["fps"], gpu = st?["gpu"], perf = st?["perf"], surfaces = st?["surfaces"],
        sources = (st?["sources"] as System.Text.Json.Nodes.JsonArray)?.Select(x => new { id = (string?)x?["id"], state = (string?)x?["state"], fmt = (string?)x?["fmt"], pps = x?["pps"], made = x?["made"], miss = x?["miss"], size = (string?)x?["size"], want = x?["want"] }) });
});
app.MapGet("/api/logs", (HttpContext c, string? q, string? cat, int? limit) =>
    Who(c) == null ? Deny(null) : Results.Ok(store.Logs(q, cat, limit ?? 300)));
app.MapGet("/api/engine/snapshot", async (HttpContext c, int? w, string? wall) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    if (!a.CanWall(wall)) return NoRight("wall");
    var b = await link.Snapshot(w ?? 960, wall);
    return b == null ? Results.NoContent() : Results.File(b, "image/jpeg");
});

// ---------- 1.4 updates and recovery ----------
// Packages are uploaded into the data folder, checked here for quick feedback, and installed by the helper service, which
// checks them again itself. Administrators only.
// 15 Dec 2026: the support and updates plan of each product bought or on trial here.
object SupportList() => Licence.ProductIds.Select(licence.Support).Where(x => x.State != "none").Select(x => new { product = x.Product, state = x.State, until = x.Until, daysLeft = x.DaysLeft, note = x.Note }).ToList();
RemoteUpdate.Gate = m => licence.UpdateBlock(m.Built, m.Security);
string UpdIn() { var d = Path.Combine(dataDir, "updates"); Directory.CreateDirectory(d); return d; }
app.MapGet("/api/updates", async (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var hs = await HelperClient.Call(new { op = "status" }, 2500);
    var files = new DirectoryInfo(UpdIn()).GetFiles("*.wpu").OrderByDescending(f => f.LastWriteTimeUtc).Select(f =>
    {
        var m = Updates.Open(f.FullName, out var err);
        return new { name = f.Name, bytes = f.Length, at = f.LastWriteTimeUtc, version = m?.Version, built = m?.Built, files = m?.Files.Count, error = err,
            security = m?.Security == true, blocked = m == null ? null : licence.UpdateBlock(m.Built, m.Security) };
    }).ToList();
    var inst = Updates.Installed();
    return Results.Ok(new
    {
        version = typeof(Store).Assembly.GetName().Version?.ToString(3), package = inst?.Version, built = inst?.Built, signed = Updates.InstalledSigned(),
        status = Updates.ReadStatus(), backups = Updates.Backups(), recovery, packages = files,
        support = SupportList(),
        helper = hs["error"] == null, helperError = (string?)hs["error"], now = DateTime.UtcNow,
    });
});
app.MapPost("/api/updates/helper/start", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var why = HelperClient.TryStartService();
    if (why != null) return Bad(why);
    store.Log(a, "System", "Started the Wall Pro helper service");
    return Results.Ok();
});
// ---------- 1.6 meeting-room AI ----------
var ai = app.Services.GetRequiredService<Ai>(); Ai.Instance = ai;
app.Services.GetRequiredService<AiCommands>();   // 1.7b: ready before the listener hears anything
app.MapGet("/api/ai", (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(ai.View()) : Deny(Who(c)));
app.MapPut("/api/ai", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var s = store.Settings; var was = s.AiOn;
    if (b["speechModel"] is JsonValue sm) { var v = (string?)sm ?? ""; if (v != "" && Ai.Find(v) is not { Kind: "speech" }) return Bad("Unknown speech model."); s.AiSpeechModel = v; }
    if (b["textModel"] is JsonValue tm) { var v = (string?)tm ?? ""; if (v != "" && Ai.Find(v) is not { Kind: "text" }) return Bad("Unknown text model."); s.AiTextModel = v; }
    if (b["gpu"] is JsonValue g) s.AiGpu = (bool?)g ?? true;
    if (b["notesDays"] is JsonValue nd) s.AiNotesDays = Math.Clamp((int?)nd ?? 30, 1, 365);
    if (b["faces"] is JsonValue fc)
    {
        var want = (bool?)fc ?? false;
        // Face prints and pictures identify people: switching faces off deletes every one kept.
        if (s.AiFaces && !want) app.Services.GetRequiredService<AiFaces>().DeleteAll();
        s.AiFaces = want;
    }
    if (b["captionsAuto"] is JsonValue ca) s.AiCaptionsAuto = (bool?)ca ?? true;
    if (b["language"] is JsonValue lg) { var v = (string?)lg ?? "auto"; if (v is not ("auto" or "en" or "hi" or "ar" or "zh" or "yue" or "es" or "de" or "it" or "fr")) return Bad("Unknown language."); s.AiLanguage = v; }
    if (b["captionsEnglish"] is JsonValue ce) s.AiCaptionsEnglish = (bool?)ce ?? false;
    if (b["mic"] is JsonValue mc) s.AiMic = ((string?)mc ?? "").Trim();
    if (b["captionsOnWall"] is JsonValue cw) s.AiCaptionsOnWall = (bool?)cw ?? true;
    if (b["captionWall"] is JsonValue cwl) { var v = (string?)cwl ?? "main"; if (v != "main" && store.ExtraWalls.All(w => w.Id != v)) return Bad("Unknown wall."); s.AiCaptionWall = v; }
    if (b["captionSize"] is JsonValue cs) s.AiCaptionSize = Math.Clamp((int?)cs ?? 5, 2, 12);
    if (b["captionTop"] is JsonValue ct) s.AiCaptionTop = (bool?)ct ?? false;
    if (b["captionLines"] is JsonValue cl) s.AiCaptionLines = Math.Clamp((int?)cl ?? 2, 1, 3);
    if (b["notes"] is JsonValue nn) s.AiNotes = (bool?)nn ?? true;
    if (b["notesEmail"] is JsonValue ne) s.AiNotesEmail = (bool?)ne ?? true;
    if (b["notesTo"] is JsonValue nt)
    {
        var list = ((string?)nt ?? "").Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var badMail = list.FirstOrDefault(x => !System.Net.Mail.MailAddress.TryCreate(x, out _)); if (badMail != null) return Bad($"\"{badMail}\" is not an email address.");
        s.AiNotesTo = string.Join(", ", list);
    }
    if (b["notesToOrganizer"] is JsonValue no) s.AiNotesToOrganizer = (bool?)no ?? true;
    if (b["notesEnglish"] is JsonValue nen) s.AiNotesEnglish = (bool?)nen ?? true;
    if (b["speakers"] is JsonValue spk) s.AiSpeakers = (bool?)spk ?? true;
    if (b["voices"] is JsonValue vo)
    {
        var want = (bool?)vo ?? false;
        if (s.AiVoices && !want)
        {
            // Voice prints identify people: switching this off deletes every one kept.
            app.Services.GetRequiredService<AiCaptions>().Speakers.Forget(null);
            try { foreach (var f in Directory.GetFiles(Path.Combine(ai.Root, "meetings"), "*.voices.json")) File.Delete(f); } catch { }
        }
        s.AiVoices = want;
    }
    if (b["captionNames"] is JsonValue cn) s.AiCaptionNames = (bool?)cn ?? false;
    if (b["presence"] is JsonValue pr) s.AiPresence = (bool?)pr ?? false;
    if (b["framing"] is JsonValue fr) s.AiFraming = (bool?)fr ?? false;
    if (b["erpUrl"] is JsonValue eu)
    {
        var v = ((string?)eu ?? "").Trim().TrimEnd('/');
        if (v.Length > 0 && (!Uri.TryCreate(v, UriKind.Absolute, out var euu) || euu.Scheme is not ("https" or "http"))) return Bad("The ERP address should look like https://nexus365.hipersignerp.cloud.");
        s.AiErpUrl = v;
    }
    if (b["erpKey"] is JsonValue ek) s.AiErpKey = ((string?)ek ?? "").Trim();
    // 12 Dec 2026, phase 2: vision (this PC or a separate AI box), watching cameras, indexing recordings.
    if (b["visionOn"] is JsonValue von) s.AiVisionOn = (bool?)von ?? false;
    if (b["visionModel"] is JsonValue vmo) { var v = (string?)vmo ?? ""; if (v != "" && Ai.Find(v) is not { Kind: "vision" }) return Bad("Unknown vision model."); s.AiVisionModel = v; }
    if (b["visionUrl"] is JsonValue vu) { var v = ((string?)vu ?? "").Trim(); if (v != "" && !Uri.TryCreate(v, UriKind.Absolute, out var vuri) | (vuri?.Scheme is not ("http" or "https") && v != "")) return Bad("The AI box address looks like http://192.168.1.50:8090"); s.AiVisionUrl = v; }
    if (b["visionKey"] is JsonValue vk) s.AiVisionKey = ((string?)vk ?? "").Trim();
    if (b["watchOn"] is JsonValue wo) s.AiWatchOn = (bool?)wo ?? false;
    if (b["watchSec"] is JsonValue ws) s.AiWatchSec = Math.Clamp((int?)ws ?? 60, 10, 3600);
    if (b["watchSources"] is JsonArray wsa) s.AiWatchSources = wsa.Select(x => (string?)x ?? "").Where(id => store.Sources.Any(z => z.Id == id)).Distinct().ToList();
    if (b["indexRecordings"] is JsonValue ir) s.AiIndexRecordings = (bool?)ir ?? true;
    if (b["indexEverySec"] is JsonValue ie) s.AiIndexEverySec = Math.Clamp((int?)ie ?? 10, 2, 120);
    if (b["erpSecret"] is JsonValue es && ((string?)es ?? "").Trim() is { Length: > 0 } esv) s.AiErpSecret = Secrets.Protect(esv);
    if (b["erpDoctype"] is JsonValue ed) s.AiErpDoctype = (string?)ed == "Task" ? "Task" : "ToDo";
    if (b["erpAuto"] is JsonValue ea) s.AiErpAuto = (bool?)ea ?? false;
    if (b["shiftTimes"] is JsonValue sht)
    {
        var parts = ((string?)sht ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(x => !TimeSpan.TryParse(x, out var ts) || ts < TimeSpan.Zero || ts >= TimeSpan.FromDays(1))) return Bad("Shift changes are times such as 06:00, 14:00, 22:00.");
        s.AiShiftTimes = string.Join(", ", parts);
    }
    if (b["shiftEmail"] is JsonValue she) s.AiShiftEmail = (bool?)she ?? true;
    if (b["mcp"] is JsonValue mcpv) { var mcpOn = (bool?)mcpv ?? false; if (mcpOn && string.IsNullOrEmpty(s.ApiKey)) s.ApiKey = Store.NewKey(); s.AiMcp = mcpOn; }
    if (b["mcpNotes"] is JsonValue mn) s.AiMcpNotes = (bool?)mn ?? false;
    if (b["ptzTrack"] is JsonValue pt) s.AiPtzTrack = (bool?)pt ?? false;
    if (b["voiceCommands"] is JsonValue vc) s.AiVoiceCommands = (bool?)vc ?? false;
    if (b["wakeWord"] is JsonValue ww) { var v = ((string?)ww ?? "").Trim(); if (v.Length is < 3 or > 30) return Bad("The wake word should be 3 to 30 characters, such as \"Wall Pro\"."); s.AiWakeWord = v; }
    if (b["wakeOnEntry"] is JsonValue we) s.AiWakeOnEntry = (bool?)we ?? true;
    if (b["emptyMin"] is JsonValue em) s.AiEmptyMin = Math.Clamp((int?)em ?? 10, 0, 240);
    if (b["checkInMin"] is JsonValue ci) s.CalCheckInMin = Math.Clamp((int?)ci ?? 0, 0, 60);
    if (b["on"] is JsonValue on)
    {
        var want = (bool?)on ?? false;
        if (want && licence.Ai() is { Allowed: false } li) return Bad(li.Message);
        s.AiOn = want;
    }
    store.SaveSettings(s); ai.Kick();
    _ = app.Services.GetRequiredService<Byom>().SettingsChanged();   // the room's video-call page: frames and framing
    store.Log(a, "AI", s.AiOn != was ? (s.AiOn ? $"Meeting-room AI switched on ({s.AiSpeechModel}, {s.AiTextModel})" : "Meeting-room AI switched off")
        : $"AI settings changed ({s.AiSpeechModel}, {s.AiTextModel}, {(s.AiGpu ? "graphics" : "processor only")}, notes kept {s.AiNotesDays} days, faces {(s.AiFaces ? "on" : "off")})");
    return Results.Ok(ai.View());
});
app.MapPost("/api/ai/models/{id}/download", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (ai.StartDownload(id) is string err) return Bad(err);
    store.Log(a, "AI", $"Downloading the AI model {id}"); return Results.Ok();
});
app.MapDelete("/api/ai/models/{id}/download", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    ai.CancelDownload(id); return Results.Ok();
});
app.MapDelete("/api/ai/models/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (ai.DeleteModel(id) is string err) return Bad(err);
    store.Log(a, "AI", $"Removed the AI model {id}"); return Results.Ok();
});
app.MapPost("/api/ai/import", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var (copied, problems) = await ai.Import(((string?)b["folder"] ?? "").Trim());
    return Results.Ok(new { copied, problems });
});
app.MapPost("/api/ai/pack", async (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!c.Request.HasFormContentType) return Bad("Send the .wpa file as a form upload.");
    var f = (await c.Request.ReadFormAsync()).Files.FirstOrDefault();
    if (f == null || !f.FileName.EndsWith(".wpa", StringComparison.OrdinalIgnoreCase)) return Bad("Choose a Wall Pro AI pack (.wpa).");
    var tmp = Path.Combine(store.DataDir, "ai", "upload.wpa");
    Directory.CreateDirectory(Path.GetDirectoryName(tmp)!);
    await using (var o = File.Create(tmp)) await f.CopyToAsync(o);
    try
    {
        if (ai.InstallPack(tmp, out var ver) is string err) { store.Log(a, "AI", $"Refused AI pack {f.FileName}: {err}", "Warning"); return Bad(err); }
        store.Log(a, "AI", $"Installed AI pack {ver}"); return Results.Ok(new { version = ver });
    }
    finally { try { File.Delete(tmp); } catch { } }
});
app.MapGet("/api/ai/mics", async (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(await AiCaptions.Microphones()) : Deny(Who(c)));
// Captions for the touch panel and the console: anyone who may use the room sees them and switches them on or off.
app.MapGet("/api/ai/captions", (HttpContext c) => Who(c) is { Level: >= 1 } ? Results.Ok(app.Services.GetRequiredService<AiCaptions>().View()) : Deny(Who(c)));
app.MapPost("/api/ai/captions", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 1) return Deny(a);
    var on = (bool?)b["on"] ?? false;
    if (on && ai.Blocker() is string why) return Bad(why);
    var cap = app.Services.GetRequiredService<AiCaptions>(); cap.Switch(on);
    store.Log(a, "AI", on ? "Captions switched on" : "Captions switched off");
    return Results.Ok(cap.View());
});
app.MapPost("/api/ai/captions/preview", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    app.Services.GetRequiredService<AiCaptions>().Preview(); return Results.Ok();
});
// 1.6c meeting notes and transcripts (administrators: they hold what was said in the room).
var notesSvc = app.Services.GetRequiredService<AiNotes>();
app.MapGet("/api/ai/meetings", (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(notesSvc.List()) : Deny(Who(c)));
app.MapGet("/api/ai/meetings/{id}/notes", (HttpContext c, string id) =>
    Who(c) is not { Level: >= 3 } ? Deny(Who(c)) : !AiNotes.ValidId(id) ? Results.NotFound() : notesSvc.NotesText(id) is string t ? Results.Text(t, "text/markdown; charset=utf-8") : Results.NotFound());
app.MapGet("/api/ai/meetings/{id}/transcript", (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 3 } a) return Deny(Who(c));
    if (!AiNotes.ValidId(id) || notesSvc.TranscriptText(id) is not string t) return Results.NotFound();
    store.Log(a, "AI", $"Opened the transcript of meeting {id}");
    return Results.File(Encoding.UTF8.GetBytes(t), "text/plain; charset=utf-8", $"meeting-{id}.txt");
});
app.MapPost("/api/ai/meetings/{id}/notes", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!AiNotes.ValidId(id) || !notesSvc.Exists(id)) return Results.NotFound();
    if (!ai.TextReady && ai.Blocker() is string why) return Bad(why);
    notesSvc.Redo(id); store.Log(a, "AI", $"Asked for new notes for meeting {id}"); return Results.Ok();
});
app.MapPost("/api/ai/meetings/{id}/send", async (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    var to = ((string?)b["to"] ?? "").Trim();
    if (await notesSvc.Send(id, to.Length > 0 ? to : null) is string err) return Bad(err);
    return Results.Ok();
});
// 1.6d speakers of a meeting: who they were, naming them, remembering their voices.
app.MapGet("/api/ai/meetings/{id}/speakers", (HttpContext c, string id) =>
    Who(c) is not { Level: >= 3 } ? Deny(Who(c)) : !AiNotes.ValidId(id) || !notesSvc.Exists(id) ? Results.NotFound() : Results.Ok(notesSvc.Speakers(id)));
app.MapPut("/api/ai/meetings/{id}/speakers", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!AiNotes.ValidId(id) || !notesSvc.Exists(id)) return Results.NotFound();
    var names = (b["names"] as JsonObject)?.ToDictionary(kv => kv.Key, kv => (string?)kv.Value ?? "") ?? new();
    if (names.Keys.Any(k => !int.TryParse(k, out _))) return Bad("Speakers are numbered.");
    var remember = (b["remember"] as JsonArray)?.Select(x => (int?)x ?? 0).Where(x => x > 0).ToList() ?? new();
    if (notesSvc.Name(id, names, remember) is string err) return Bad(err);
    store.Log(a, "AI", $"Named the speakers of meeting {id}");
    return Results.Ok(notesSvc.Speakers(id));
});
// 1.6e faces of a meeting.
var facesSvc = app.Services.GetRequiredService<AiFaces>();
app.MapPost("/api/ai/faces/frame", async (HttpContext c) =>
{
    // Only the room's own video-call page (on this PC, with the room token) sends camera frames.
    if (c.Connection.RemoteIpAddress is not { } ip || !System.Net.IPAddress.IsLoopback(ip)) return Results.StatusCode(403);
    // (An administrator signed in on this PC may send them too: the AI test does.)
    if ((c.Request.Query["t"].FirstOrDefault() is not { Length: > 0 } t || t != store.Settings.RoomToken) && Who(c) is not { Level: >= 3 }) return Results.StatusCode(403);
    using var ms = new MemoryStream(); await c.Request.Body.CopyToAsync(ms);
    if (ms.Length is > 0 and < 4_000_000) facesSvc.Post(ms.ToArray());
    return Results.Ok();
});
app.MapGet("/api/ai/meetings/{id}/faces", (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    return Results.Ok(notesSvc.Faces(id));
});
app.MapGet("/api/ai/meetings/{id}/faces/{n:int}", (HttpContext c, string id, int n) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    if (!AiNotes.ValidId(id) || !AiFaces.ValidN(n) || !File.Exists(facesSvc.Picture(id, n))) return Results.NotFound();
    c.Response.Headers.CacheControl = "no-store";
    return Results.File(File.ReadAllBytes(facesSvc.Picture(id, n)), "image/bmp");
});
app.MapPut("/api/ai/meetings/{id}/faces", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    var names = (b["names"] as JsonObject)?.ToDictionary(kv => kv.Key, kv => (string?)kv.Value ?? "") ?? new();
    if (names.Keys.Any(k => !int.TryParse(k, out _))) return Bad("People are numbered.");
    var remember = (b["remember"] as JsonArray)?.Select(x => (int?)x ?? 0).Where(x => x > 0).ToList() ?? new();
    if (notesSvc.NameFaces(id, names, remember) is string err) return Bad(err);
    store.Log(a, "AI", $"Named the people seen in meeting {id}");
    return Results.Ok(notesSvc.Faces(id));
});
app.MapDelete("/api/ai/faces", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var name = c.Request.Query["name"].FirstOrDefault();
    facesSvc.Forget(string.IsNullOrEmpty(name) ? null : name);
    store.Log(a, "AI", string.IsNullOrEmpty(name) ? "Forgot all remembered faces" : $"Forgot the face of {name}");
    return Results.Ok();
});
// 1.7 room use (counts only).
app.MapGet("/api/ai/occupancy", (HttpContext c) =>
    Who(c) is not { Level: >= 3 } ? Deny(Who(c)) : Results.Ok(app.Services.GetRequiredService<AiPresence>().Report(Math.Clamp(int.TryParse(c.Request.Query["days"], out var d) ? d : 14, 1, 92))));
app.MapDelete("/api/ai/voices", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var name = c.Request.Query["name"].FirstOrDefault();
    app.Services.GetRequiredService<AiCaptions>().Speakers.Forget(string.IsNullOrEmpty(name) ? null : name);
    store.Log(a, "AI", string.IsNullOrEmpty(name) ? "Forgot all remembered voices" : $"Forgot the voice of {name}");
    return Results.Ok();
});
app.MapDelete("/api/ai/meetings/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    notesSvc.Delete(id); store.Log(a, "AI", $"Deleted the transcript and notes of meeting {id}"); return Results.Ok();
});
// 1.7b: try a voice command by typing it ("Wall Pro, captions on"), as if it had been heard.
app.MapPost("/api/ai/commands/try", async (HttpContext c, JsonObject b) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    var cmds = app.Services.GetRequiredService<AiCommands>();
    if (!cmds.On) return Bad("Switch on voice commands first.");
    var text = ((string?)b["text"] ?? "").Trim();
    if (!await cmds.Handle(text)) return Bad($"That does not start with the wake word \"{store.Settings.AiWakeWord}\".");
    return Results.Ok(cmds.Last.First());
});
// 1.8 action items to Hipersign ERP, ask the room, shift reports, MCP.
var agent = app.Services.GetRequiredService<AiAgent>();
// 12 Dec 2026: control-room AI, step 1: wall commands, typed or spoken, in English and Arabic. A command becomes a plan;
// the operator applies it (decision support only, nothing changes the wall by itself).
app.MapGet("/api/ai/wall", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    // 12 Dec 2026: the page says plainly that the private AI is a yearly add-on, and its state on this licence.
    var v = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(app.Services.GetRequiredService<AiWall>().View(), Json.Opts))!.AsObject();
    v["addon"] = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(LicenceFeatures.AiItem("ai", "Control Room Private AI", "", licence.ProductState("videowall")), Json.Opts));
    return Results.Ok(v);
});
app.MapPost("/api/ai/wall/ask", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var (plan, err) = await app.Services.GetRequiredService<AiWall>().Ask((string?)b["text"] ?? "", a, (string?)b["wall"], c.RequestAborted);
    return plan == null ? Bad(err ?? "Sorry, I did not understand.") : Results.Ok(plan);
});
app.MapPost("/api/ai/wall/apply", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var r = await app.Services.GetRequiredService<AiWall>().Apply((string?)b["id"] ?? "", a);
    return r.StartsWith('!') ? Bad(r[1..]) : Results.Ok(new { ok = true, result = r });
});
app.MapPost("/api/ai/wall/question", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    try { return Results.Ok(await app.Services.GetRequiredService<AiAsk>().Ask((string?)b["text"] ?? "", c.RequestAborted)); }
    catch (Exception e) { return Bad(e.Message); }
});
app.MapGet("/api/ai/wall/incidents", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    if (app.Services.GetRequiredService<AiWall>().Blocker() != null) return Results.Ok(new { incidents = Array.Empty<object>() });
    var sops = app.Services.GetRequiredService<AiSops>();
    // 12 Dec 2026 (step 5): each incident with its procedures (SOP) and the steps ticked so far.
    return Results.Ok(new { incidents = app.Services.GetRequiredService<AiTriage>().Incidents(a).Select(i => new
    {
        i.Id, i.Since, i.Headline, i.Summary, i.Items, i.Sources, i.Suggestion,
        sops = sops.For(i).Select(s => new { s.Id, s.Name, s.Steps, done = sops.Done(i.Id, s.Id) }),
    }) });
});
app.MapPost("/api/ai/wall/incidents/{id}/explain", async (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    try { return Results.Ok(new { text = await app.Services.GetRequiredService<AiTriage>().Explain(id, a, (bool?)b["arabic"] ?? false, c.RequestAborted) }); }
    catch (Exception e) { return Bad(e.Message); }
});
app.MapGet("/api/ai/wall/reports", (HttpContext c) => Who(c) is { Level: >= 1 } ? Results.Ok(new { incidents = app.Services.GetRequiredService<AiIncidents>().List(), shifts = agent.ShiftList() }) : Deny(Who(c)));
app.MapGet("/api/ai/wall/reports/{id}", (HttpContext c, string id) =>
    Who(c) is not { Level: >= 1 } ? Deny(Who(c)) : app.Services.GetRequiredService<AiIncidents>().Report(id) is { } t ? Results.Ok(new { text = t }) : Results.NotFound());
app.MapGet("/api/ai/wall/reports/{id}/{name}", (HttpContext c, string id, string name) =>
    Who(c) is not { Level: >= 1 } ? Deny(Who(c)) : app.Services.GetRequiredService<AiIncidents>().Picture(id, name) is { } f ? Results.File(f, "image/jpeg") : Results.NotFound());
app.MapGet("/api/ai/sops", (HttpContext c) => Who(c) is { Level: >= 1 } ? Results.Ok(app.Services.GetRequiredService<AiSops>().List()) : Deny(Who(c)));
app.MapPut("/api/ai/sops", (HttpContext c, List<AiSops.Sop> list) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    return app.Services.GetRequiredService<AiSops>().Save(list, a) is { } err ? Bad(err) : Results.Ok(app.Services.GetRequiredService<AiSops>().List());
});
app.MapPost("/api/ai/wall/incidents/{id}/step", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var inc = app.Services.GetRequiredService<AiTriage>().Incidents(a, false).FirstOrDefault(i => i.Id == id); if (inc == null) return Bad("That incident is over.");
    return app.Services.GetRequiredService<AiSops>().Tick(inc, (string?)b["sop"] ?? "", (int?)b["step"] ?? -1, (bool?)b["done"] ?? true, a) is { } err ? Bad(err) : Results.Ok(new { ok = true });
});
app.MapPost("/api/ai/wall/incidents/{id}/sop-wall", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var inc = app.Services.GetRequiredService<AiTriage>().Incidents(a, false).FirstOrDefault(i => i.Id == id); if (inc == null) return Bad("That incident is over.");
    return app.Services.GetRequiredService<AiSops>().ToWall(inc, (string?)b["sop"] ?? "", a) is { } err ? Bad(err) : Results.Ok(new { ok = true });
});
// 12 Dec 2026, control-room AI phase 2: vision (watching the cameras, searching what they and the recordings showed).
app.MapGet("/api/ai/vision", (HttpContext c) => Who(c) is { Level: >= 1 } ? Results.Ok(app.Services.GetRequiredService<AiVision>().View()) : Deny(Who(c)));
app.MapPut("/api/ai/vision/rules", (HttpContext c, List<AiWatchRule> rules) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (rules.Count > 50) return Bad("At most 50 things to look for.");
    foreach (var r in rules)
    {
        r.Text = (r.Text ?? "").Trim(); if (r.Text.Length == 0) return Bad("Say what to look for.");
        if (r.Text.Length > 200) r.Text = r.Text[..200];
        if (string.IsNullOrEmpty(r.Id)) r.Id = Store.NewId("wr");
        r.Sources = (r.Sources ?? new()).Where(id => store.Sources.Any(x => x.Id == id)).Distinct().ToList();
        r.From = TimeSpan.TryParse(r.From, out var f) ? f.ToString(@"hh\:mm") : ""; r.To = TimeSpan.TryParse(r.To, out var t) ? t.ToString(@"hh\:mm") : "";
        r.Priority = Math.Clamp(r.Priority, 1, 3);
    }
    var s = store.Settings; s.AiWatchRules = rules; store.SaveSettings(s);
    store.Log(a, "AI", $"Vision: {rules.Count} thing{(rules.Count == 1 ? "" : "s")} to look for");
    return Results.Ok(app.Services.GetRequiredService<AiVision>().View());
});
app.MapPost("/api/ai/vision/search", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    try { return Results.Ok(await app.Services.GetRequiredService<AiVision>().Search((string?)b["text"] ?? "", (bool?)b["summary"] ?? false, c.RequestAborted)); }
    catch (Exception e) { return Bad(e.Message); }
});
app.MapGet("/api/ai/vision/pictures/{name}", (HttpContext c, string name) =>
    Who(c) is not { Level: >= 1 } ? Deny(Who(c)) : app.Services.GetRequiredService<AiVision>().Picture(name) is { } f ? Results.File(f, "image/jpeg") : Results.NotFound());
// 12 Dec 2026: the AI features panel (a switch per feature, rated for this PC), the speed test and the load guard.
app.MapGet("/api/ai/features", (HttpContext c) => Who(c) is { Level: >= 1 } ? Results.Ok(app.Services.GetRequiredService<AiFeatures>().View()) : Deny(Who(c)));
app.MapPost("/api/ai/features/setup", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var on = app.Services.GetRequiredService<AiFeatures>().SetUp(a); return Results.Ok(new { on, view = app.Services.GetRequiredService<AiFeatures>().View() });
});
app.MapPost("/api/ai/features/test", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    try { return Results.Ok(await app.Services.GetRequiredService<AiFeatures>().Test(c.RequestAborted)); } catch (Exception e) { return Bad("The speed test stopped: " + e.Message); }
});
app.MapPut("/api/ai/features/guard", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    app.Services.GetRequiredService<AiFeatures>().Guard((bool?)b["on"] ?? true, a); return Results.Ok(new { ok = true });
});
app.MapPost("/api/ai/features/{id}", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var r = app.Services.GetRequiredService<AiFeatures>().Set(id, (bool?)b["on"] ?? false, (bool?)b["confirm"] ?? false, (int?)b["hours"] ?? 2, a);
    return r == "confirm" ? Results.Json(new { confirm = true, error = "This PC does not run this well: confirm to run it for a set time." }, statusCode: 409) : r != null ? Bad(r) : Results.Ok(app.Services.GetRequiredService<AiFeatures>().View());
});
app.MapPost("/api/ai/wall/cancel", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    app.Services.GetRequiredService<AiWall>().Cancel((string?)b["id"] ?? ""); return Results.Ok(new { ok = true });
});
app.MapPost("/api/ai/erp/test", async (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    try { return Results.Ok(new { user = await agent.TestErp() }); } catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/ai/meetings/{id}/erp", async (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    try { return Results.Ok(new { made = await agent.SendToErp(id, a) }); } catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/ai/meetings/{id}/items", async (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 3 }) return Deny(Who(c));
    if (!AiNotes.ValidId(id)) return Results.NotFound();
    try { return Results.Ok(await agent.Items(id)); } catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/ai/ask", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var q = ((string?)b["question"] ?? "").Trim(); if (q.Length is < 3 or > 500) return Bad("Ask a question (up to 500 characters).");
    try { var r = await agent.Ask(q); store.Log(a, "AI", $"Asked the room: {q}"); return Results.Ok(r); } catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/ai/shift", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    try { return Results.Ok(await agent.Shift((int?)b["hours"] is int h ? Math.Clamp(h, 1, 24) : null, a)); } catch (Exception e) { return Bad(e.Message); }
});
app.MapGet("/api/ai/shifts", (HttpContext c) => Who(c) is { Level: >= 2 } ? Results.Ok(agent.ShiftList()) : Deny(Who(c)));
app.MapGet("/api/ai/shifts/{id}", (HttpContext c, string id) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : agent.ShiftText(id) is string t ? Results.Text(t, "text/markdown; charset=utf-8") : Results.NotFound());
app.MapPost("/api/ai/shifts/{id}/wall", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    return agent.ShowOnWall(id, a) is string err ? Bad(err) : Results.Ok();
});
Mcp.Map(app, Who);
app.MapPost("/api/ai/test", async (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(await ai.Test()) : Deny(Who(c)));
app.MapPost("/api/updates/upload", async (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!c.Request.HasFormContentType) return Bad("Send the .wpu file as a form upload.");
    var form = await c.Request.ReadFormAsync();
    var f = form.Files.FirstOrDefault();
    if (f == null || !f.FileName.EndsWith(".wpu", StringComparison.OrdinalIgnoreCase)) return Bad("Choose a Wall Pro update package (.wpu).");
    var name = string.Concat(Path.GetFileName(f.FileName).Split(Path.GetInvalidFileNameChars()));
    var path = Path.Combine(UpdIn(), name);
    await using (var o = File.Create(path)) await f.CopyToAsync(o);
    var m = Updates.Open(path, out var err);
    if (m == null) { File.Delete(path); store.Log(a, "System", $"Refused update package {name}: {err}", "Warning"); return Bad(err!); }
    store.Log(a, "System", $"Uploaded update package {name} (version {m.Version})");
    return Results.Ok(new { name, version = m.Version, files = m.Files.Count });
});
app.MapDelete("/api/updates/files/{name}", (HttpContext c, string name) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var p = Path.Combine(UpdIn(), Path.GetFileName(name));
    if (!File.Exists(p)) return Results.NotFound();
    File.Delete(p); return Results.Ok();
});
async Task<IResult> HandOver(Actor a, object request, string what)
{
    // The helper waits for this server to exit before it touches the files; the keeper starts the right version afterwards.
    var r = await RemoteUpdate.HandOver(request);
    if (r["error"] != null) return Bad((string)r["error"]!);
    store.Log(a, "System", what);
    return Results.Ok(r);
}
app.MapPost("/api/updates/apply", async (HttpContext c, JsonObject body) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var p = Path.Combine(UpdIn(), Path.GetFileName((string?)body["file"] ?? ""));
    var m = Updates.Open(p, out var err);
    if (m == null) return Bad(err ?? "Choose a package.");
    // 15 Dec 2026: updates released after the support plan ended need a renewed plan (security updates never do).
    if (licence.UpdateBlock(m.Built, m.Security) is string no) { store.Log(a, "System", $"Update {m.Version} not installed: the support plan has ended", "Warning"); return Bad(no); }
    if (recorder.Busy) return Bad("A recording or an export is running. Stop it first: the update restarts the wall.");
    return await HandOver(a, new { op = "update.apply", package = p }, $"Installing update {m.Version} (from {Updates.Installed()?.Version ?? "?"}); the wall restarts");
});
app.MapPost("/api/updates/rollback", async (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    return await HandOver(a, new { op = "update.rollback" }, "Going back to the version before the last update; the wall restarts");
});
app.MapGet("/api/updates/check", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    return Results.Ok(Updates.CheckInstall());
});
app.MapPost("/api/recovery/exit", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!recovery) return Bad("The controller is not in recovery mode.");
    Keeper.NextStartNormal();
    store.Log(a, "System", "Leaving recovery mode: the control server restarts normally");
    _ = Task.Run(async () => { await Task.Delay(1500); Environment.Exit(0); });
    return Results.Ok();
});

// ---------- 1.3 recording ----------
// Operators may record the walls and sources they can use; editors and administrators delete recordings and
// change where and how they are recorded.
app.MapGet("/api/recordings", (HttpContext c, Recorder rec) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    var list = store.Recordings.Where(r => a.Level >= 2 || (r.Src != null ? a.CanSource(r.Src) : a.CanWall(r.Wall)))
        .OrderByDescending(r => r.Started).Select(rec.View).ToList();
    return Results.Ok(new { recordings = list, storage = rec.Summary(), settings = new { dir = store.Settings.RecordDir ?? "", store.Settings.RecordFps, store.Settings.RecordQuality, store.Settings.RecordPieceMin, store.Settings.RecordKeepDays, store.Settings.RecordMaxGB, store.Settings.RecordMakeRoom, store.Settings.RecordSound }, canRecord = a.CanRecord });
});
app.MapPost("/api/recordings", async (HttpContext c, Recorder rec, Recorder.StartRequest q) =>
{
    var a = Who(c); if (a == null || a.Level < 1 || a.IsPanel) return Deny(a);
    if (!a.CanRecord) return Results.Json(new { error = "You may not start recordings. An administrator can allow it in Users and access." }, statusCode: 403);
    var (r, err) = await rec.Start(a, q);
    return r == null ? Bad(err!) : Results.Ok(rec.View(r));
});
app.MapPost("/api/recordings/{id}/stop", (HttpContext c, Recorder rec, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 1 || a.IsPanel) return Deny(a);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (a.Level < 2 && !(r.Src != null ? a.CanSource(r.Src) : a.CanWall(r.Wall))) return NoRight("recording");
    rec.Stop(a, r);
    return Results.Ok(rec.View(r));
});
app.MapPost("/api/recordings/{id}", (HttpContext c, string id, JsonObject body) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (body["name"] != null)
    {
        var name = ((string?)body["name"])?.Trim();
        if (string.IsNullOrEmpty(name)) return Bad("Give the recording a name.");
        r.Name = name;
    }
    if ((bool?)body["keep"] is bool keep && keep != r.Keep)
    {
        r.Keep = keep;
        store.Log(a, "Recording", $"{(keep ? "Marked" : "Unmarked")} recording \"{r.Name}\" to keep");
    }
    store.SaveRecording(r);
    return Results.Ok();
});
app.MapDelete("/api/recordings/{id}", (HttpContext c, Recorder rec, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    var why = rec.Delete(a, r);
    return why == null ? Results.Ok() : Bad(why);
});
app.MapGet("/api/recordings/{id}/files/{name}", (HttpContext c, Recorder rec, string id, string name, bool? download) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (a.Level < 2 && !(r.Src != null ? a.CanSource(r.Src) : a.CanWall(r.Wall))) return NoRight("recording");
    var f = rec.Files(r).FirstOrDefault(x => x.Name == Path.GetFileName(name));
    if (f == null) return Results.NotFound();
    var nice = $"{string.Concat(r.Name.Split(Path.GetInvalidFileNameChars()))} {r.Started.ToLocalTime():yyyy-MM-dd HHmm} {f.Name[(r.Id.Length + 1)..]}";
    return Results.File(f.FullName, "video/mp4", download == true ? nice : null, enableRangeProcessing: true);
});
app.MapPost("/api/recordings/settings", (HttpContext c, JsonObject body) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var st = store.Settings;
    var dir = ((string?)body["dir"])?.Trim() ?? "";
    if (dir.Length > 0)
    {
        if (!Path.IsPathFullyQualified(dir)) return Bad("Give the full path of the folder, for example D:\\Recordings.");
        try { Directory.CreateDirectory(dir); var t = Path.Combine(dir, ".wallpro-test"); File.WriteAllText(t, "ok"); File.Delete(t); }
        catch (Exception e) { return Bad($"Wall Pro cannot write to {dir}: {e.Message}"); }
    }
    st.RecordDir = dir.Length > 0 ? dir : null;
    st.RecordFps = Math.Clamp((int?)body["fps"] ?? st.RecordFps, 1, 60);
    var q = (string?)body["quality"] ?? st.RecordQuality; st.RecordQuality = q is "low" or "high" ? q : "standard";
    st.RecordPieceMin = Math.Clamp((int?)body["pieceMin"] ?? st.RecordPieceMin, 1, 120);
    st.RecordKeepDays = Math.Clamp((int?)body["keepDays"] ?? st.RecordKeepDays, 0, 3650);
    st.RecordMaxGB = Math.Clamp((int?)body["maxGB"] ?? st.RecordMaxGB, 0, 100000);
    st.RecordMakeRoom = (bool?)body["makeRoom"] ?? st.RecordMakeRoom;
    st.RecordSound = (bool?)body["sound"] ?? st.RecordSound;
    store.SaveSettings(st);
    store.Log(a, "Settings", "Changed the recording settings");
    return Results.Ok();
});
// 1.3 step 3: one MP4 from a recording (whole or a time range), to download or to show on the wall as a video source.
app.MapPost("/api/recordings/{id}/export", (HttpContext c, Recorder rec, string id, JsonObject body) =>
{
    var a = Who(c); if (a == null || a.Level < 1 || a.IsPanel) return Deny(a);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (a.Level < 2 && !(r.Src != null ? a.CanSource(r.Src) : a.CanWall(r.Wall))) return NoRight("recording");
    var forWall = (bool?)body["toWall"] == true;
    if (forWall && a.Level < 2) return Results.Json(new { error = "Editors and administrators add sources to the wall." }, statusCode: 403);
    var (x, err) = rec.Export(a, r, (double?)body["start"] ?? 0, (double?)body["end"] ?? 0, forWall, (string?)body["name"]);
    return x == null ? Bad(err!) : Results.Ok(rec.View(r));
});
app.MapGet("/api/recordings/{id}/exports/{xid}", (HttpContext c, Recorder rec, string id, string xid) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (a.Level < 2 && !(r.Src != null ? a.CanSource(r.Src) : a.CanWall(r.Wall))) return NoRight("recording");
    var x = r.Exports.FirstOrDefault(e => e.Id == xid); if (x == null || x.State != "done") return Results.NotFound();
    var path = rec.ExportPath(r, x); if (!File.Exists(path)) return Results.NotFound();
    return Results.File(path, "video/mp4", $"{string.Concat(x.Name.Split(Path.GetInvalidFileNameChars()))}.mp4", enableRangeProcessing: true);
});
app.MapDelete("/api/recordings/{id}/exports/{xid}", (HttpContext c, Recorder rec, string id, string xid) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    var r = store.Recordings.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    var x = r.Exports.FirstOrDefault(e => e.Id == xid); if (x == null) return Results.NotFound();
    var why = rec.DeleteExport(r, x);
    return why == null ? Results.Ok() : Bad(why);
});
// PNG pictures at full quality: a wall (as it is now) or one source.
app.MapGet("/api/snapshot.png", async (HttpContext c, string? wall, string? source, int? w) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    Source? s = null;
    if (!string.IsNullOrEmpty(source))
    {
        s = store.Sources.FirstOrDefault(x => x.Id == source); if (s == null) return Results.NotFound();
        if (!a.CanSource(s.Id)) return NoRight("source");
    }
    else if (!a.CanWall(wall)) return NoRight("wall");
    var b = await link.Png(wall, s, w ?? (s != null ? 1920 : 3840));
    if (b == null) return Results.Json(new { error = "The wall engine did not send a picture." }, statusCode: 503);
    var label = s?.Name ?? (string.IsNullOrEmpty(wall) || wall == "main" ? store.Wall.Name : store.ExtraWalls.FirstOrDefault(x => x.Id == wall)?.Name ?? "Wall");
    return Results.File(b, "image/png", $"{string.Concat(label.Split(Path.GetInvalidFileNameChars()))} {DateTime.Now:yyyy-MM-dd HHmmss}.png");
});

// ---------- PDF documents ----------
// The wall engine shows a PDF through docview.html. These three addresses need the document's token instead of a
// sign-in, because the engine's web view has no session; the token is never shown in the console.
Source? DocFor(string id, string? t) => store.Sources.FirstOrDefault(x => x.Id == id && x.Type == SourceTypes.Document && x.Token != null &&
    t != null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(x.Token), System.Text.Encoding.UTF8.GetBytes(t)));
app.MapGet("/docview/{id}/file", (string id, string? t) =>
{
    var s = DocFor(id, t); if (s == null) return Results.NotFound();
    var path = Path.Combine(store.MediaDir, Path.GetFileName(s.Addr));
    return File.Exists(path) ? Results.File(path, "application/pdf", enableRangeProcessing: true) : Results.NotFound();
});
app.MapGet("/docview/{id}/page", (HttpContext c, string id, string? t) =>
{
    var s = DocFor(id, t); if (s == null) return Results.NotFound();
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { page = s.Page });
});
app.MapGet("/docview/{id}/info", (string id, string? t, int? pages) =>
{
    var s = DocFor(id, t); if (s == null) return Results.NotFound();
    if (pages is > 0 and < 100000 && Docs.Pages(id) != pages) { Docs.SetPages(id, pages.Value); store.Touch("sources"); }
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/sources/{id}/page", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id && x.Type == SourceTypes.Document); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    return Results.Ok(new { page = Docs.Turn(store, s, b.TryGetProperty("page", out var p) ? p.GetInt32() : null, b.TryGetProperty("delta", out var d) ? d.GetInt32() : 0) });
});

// ---------- alerts (0.4) ----------
app.MapPut("/api/alerts", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    string Str(string k, int max) => b.TryGetProperty(k, out var v) ? Clean(v.GetString(), max) : "";
    s.AlertTo = Str("to", 300); s.SmtpHost = Str("smtpHost", 200); s.SmtpUser = Str("smtpUser", 200); s.AlertFrom = Str("from", 200); s.AlertWebhook = Str("webhook", 500);
    if (s.AlertWebhook.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(s.AlertWebhook, "^https?://", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return Bad("The webhook address starts with http:// or https://");
    if (b.TryGetProperty("smtpPort", out var p)) s.SmtpPort = Math.Clamp(p.GetInt32(), 1, 65535);
    if (b.TryGetProperty("smtpTls", out var t)) s.SmtpTls = t.GetBoolean();
    if (b.TryGetProperty("secret", out var pw) && !string.IsNullOrEmpty(pw.GetString())) s.SmtpSecret = Secrets.Protect(pw.GetString());
    if (b.TryGetProperty("delaySec", out var d)) s.AlertDelaySec = Math.Clamp(d.GetInt32(), 10, 3600);
    if (b.TryGetProperty("sources", out var x1)) s.AlertSources = x1.GetBoolean();
    if (b.TryGetProperty("engine", out var x2)) s.AlertEngine = x2.GetBoolean();
    if (b.TryGetProperty("screens", out var x3)) s.AlertScreens = x3.GetBoolean();
    if (b.TryGetProperty("hardware", out var x4)) s.AlertHardware = x4.GetBoolean();
    int Lim(string k, int cur, int max) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetInt32(), 0, max) : cur;
    s.HealthCpuTemp = Lim("cpuTemp", s.HealthCpuTemp, 120); s.HealthGpuTemp = Lim("gpuTemp", s.HealthGpuTemp, 120);
    s.HealthCpuLoad = Lim("cpuLoad", s.HealthCpuLoad, 100); s.HealthMemory = Lim("memory", s.HealthMemory, 100); s.HealthDiskFree = Lim("diskFree", s.HealthDiskFree, 90);
    if (b.TryGetProperty("displays", out var x5)) s.AlertDisplays = x5.GetBoolean();
    s.AlertFrozenSec = Lim("frozenSec", s.AlertFrozenSec, 3600); s.AlertBlackSec = Lim("blackSec", s.AlertBlackSec, 3600);
    if (s.AlertFrozenSec is > 0 and < 5) s.AlertFrozenSec = 5; if (s.AlertBlackSec is > 0 and < 3) s.AlertBlackSec = 3;
    store.SaveSettings(s); store.Log(a, "Alert", "Changed alert settings");
    return Results.Ok(new { ok = true });
});
// ---------- health and SNMP (0.8) ----------
app.MapGet("/api/health", (HttpContext c, Health health, Snmp snmp) =>
{
    if (Who(c) == null) return Deny(null);
    var lay = store.OnWallLayout;
    var problems = Alerts.Active;
    return Results.Ok(new
    {
        status = !link.Connected && OperatingSystem.IsWindows() ? "critical" : problems.Count > 0 ? "warning" : "ok",
        engine = new { running = link.Connected, fps = link.Status?["fps"] }, layout = lay?.Name,
        problems = problems.Select(p => new { p.Kind, p.Name, p.Detail, since = p.At.ToString("o") }),
        hardware = health.Now, snmp = snmp.Status, licence = licence.Current().State
    });
});
app.MapGet("/api/hwcheck", (HttpContext c, Health health) => Who(c) == null ? Deny(null) : Results.Ok(HwCheck.Run(link, health, store)));
app.MapPut("/api/snmp", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    if (b.TryGetProperty("on", out var on)) s.SnmpOn = on.GetBoolean();
    if (b.TryGetProperty("port", out var p)) s.SnmpPort = Math.Clamp(p.GetInt32(), 1, 65535);
    if (b.TryGetProperty("community", out var cm)) s.SnmpCommunity = Clean(cm.GetString(), 64);
    if (b.TryGetProperty("trapHost", out var th)) s.SnmpTrapHost = Clean(th.GetString(), 200);
    if (b.TryGetProperty("contact", out var ct)) s.SnmpContact = Clean(ct.GetString(), 200);
    if (b.TryGetProperty("location", out var lo)) s.SnmpLocation = Clean(lo.GetString(), 200);
    if (s.SnmpOn && s.SnmpCommunity.Length == 0) return Bad("Enter a community name.");
    store.SaveSettings(s); store.Log(a, "System", $"SNMP {(s.SnmpOn ? $"on (UDP {s.SnmpPort})" : "off")}");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/snmp/trap-test", async (HttpContext c, Snmp snmp) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!store.Settings.SnmpOn || string.IsNullOrWhiteSpace(store.Settings.SnmpTrapHost)) return Bad("Switch SNMP on and enter a trap receiver first.");
    await snmp.Trap(new Alerts.AlertEvent("Test", "Test trap", true, $"Sent by {a.Name} from the Wall Pro console", DateTime.UtcNow));
    return Results.Ok(new { ok = true });
});
// ---------- ONVIF cameras (0.8): find, add, pan/tilt/zoom ----------
app.MapPost("/api/onvif/discover", async (HttpContext c, Onvif onvif) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var found = await onvif.Discover();
    var known = store.Sources.Where(s => s.Onvif != null).Select(s => Uri.TryCreate(s.Onvif, UriKind.Absolute, out var u) ? u.Host : "").ToHashSet();
    return Results.Ok(found.Select(f => new { f.Address, f.Name, f.Hardware, f.Ip, xaddr = f.XAddrs.First(), added = known.Contains(f.Ip) }));
});
string? Str(JsonElement b, string n) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
app.MapPost("/api/onvif/inspect", async (HttpContext c, JsonElement b, Onvif onvif) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    try
    {
        var d = await onvif.Inspect(Str(b, "xaddr") ?? "", Str(b, "user"), Str(b, "password"));
        return Results.Ok(new { d.Manufacturer, d.Model, d.Firmware, d.HasPtz, profiles = d.Profiles.Select(p => new { p.Token, p.Name, p.Width, p.Height, p.Encoding, p.Ptz, hasStream = p.StreamUri != null }) });
    }
    catch (Onvif.OnvifException e) { return Bad(e.Message); }
});
app.MapPost("/api/onvif/add", async (HttpContext c, JsonElement b, Onvif onvif) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var xaddr = Str(b, "xaddr") ?? ""; var user = Str(b, "user"); var pass = Str(b, "password");
    Onvif.DeviceInfo d;
    try { d = await onvif.Inspect(xaddr, user, pass); } catch (Onvif.OnvifException e) { return Bad(e.Message); }
    var p = d.Profiles.FirstOrDefault(x => x.Token == Str(b, "profile")) ?? d.Profiles.FirstOrDefault(x => x.StreamUri != null);
    if (p?.StreamUri == null) return Bad("The camera gave no stream address for that profile.");
    // The sign-in goes to the stream separately, not inside the address.
    var uri = new UriBuilder(p.StreamUri) { UserName = "", Password = "" }.Uri.ToString();
    // 28 Dec 2026 (more cameras, step 4): the camera's smallest other profile becomes its second stream, for small windows.
    var lo = d.Profiles.Where(x => x.StreamUri != null && x.Token != p.Token && x.Width > 0 && x.Width < Math.Max(p.Width, 1) && x.Width <= 1280).OrderBy(x => x.Width).FirstOrDefault();
    var uriLow = lo == null ? null : new UriBuilder(lo.StreamUri!) { UserName = "", Password = "" }.Uri.ToString();
    var name = Clean(Str(b, "name"), 80); if (name.Length == 0) name = $"{d.Manufacturer} {d.Model}".Trim();
    var s = new Source { Name = name.Length > 0 ? name : "Camera", Type = SourceTypes.Stream, Addr = uri, AddrLow = uriLow, User = user, Secret = pass,
        Onvif = xaddr, OnvifProfile = p.Token, Ptz = p.Ptz, Transport = "TCP", LowLatency = true, Width = p.Width > 0 ? p.Width : 1920, Height = p.Height > 0 ? p.Height : 1080 };
    var r = SaveSourceFrom(a, s, null);
    store.Log(a, "Source", $"Added ONVIF camera {s.Name} ({d.Manufacturer} {d.Model}, {p.Name} {p.Width}x{p.Height}{(p.Ptz ? ", pan/tilt/zoom" : "")})");
    return r;
});
async Task<IResult> PtzDo(Actor a, Source s, Onvif onvif, Func<string, string?, string?, string, Task<object?>> act)
{
    if (s.Onvif == null || s.OnvifProfile == null) return Bad("This source is not an ONVIF camera.");
    if (!s.Ptz) return Bad("This camera does not pan, tilt or zoom.");
    try { return Results.Ok(new { ok = true, result = await act(s.Onvif, s.User, Secrets.Unprotect(s.Secret), s.OnvifProfile) }); }
    catch (Onvif.OnvifException e) { return Bad(e.Message); }
}
app.MapPost("/api/sources/{id}/ptz", async (HttpContext c, string id, JsonElement b, Onvif onvif) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    double D(string n) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    var key = "ptz:" + id;
    if (!string.IsNullOrWhiteSpace(s.Visca))
    {
        // 1.7: VISCA over IP cameras.
        try
        {
            switch (Str(b, "action"))
            {
                case "move": await Visca.Move(s.Visca, D("pan"), D("tilt"), D("zoom")); break;
                case "stop": await Visca.Stop(s.Visca); break;
                case "home": await Visca.Home(s.Visca); break;
                case "preset": if (!int.TryParse(Str(b, "preset"), out var pn)) return Bad("Choose a preset."); store.Log(a, "Source", $"{s.Name}: preset {pn + 1}"); await Visca.Recall(s.Visca, pn); break;
                case "save":
                    if (a.Level < 2) return Deny(a);
                    var slot = int.TryParse(Str(b, "preset"), out var sn) ? sn : Math.Clamp((int)D("slot"), 0, 127);
                    store.Log(a, "Source", $"{s.Name}: saved preset {slot + 1}"); await Visca.Store(s.Visca, slot); break;
                default: return Bad("Unknown camera action.");
            }
            return Results.Ok(new { ok = true });
        }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or Onvif.OnvifException or OperationCanceledException) { return Bad("The camera did not answer: " + e.Message); }
    }
    switch (Str(b, "action"))
    {
        case "move": return await PtzDo(a, s, onvif, async (x, u, p, prof) => { await onvif.Move(x, u, p, prof, D("pan"), D("tilt"), D("zoom"), key); return null; });
        case "stop": return await PtzDo(a, s, onvif, async (x, u, p, prof) => { await onvif.Stop(x, u, p, prof, key); return null; });
        case "home": return await PtzDo(a, s, onvif, async (x, u, p, prof) => { await onvif.Home(x, u, p, prof); return null; });
        case "preset":
            var tok = Str(b, "preset") ?? ""; if (tok.Length == 0) return Bad("Choose a preset.");
            store.Log(a, "Source", $"{s.Name}: preset {tok}");
            return await PtzDo(a, s, onvif, async (x, u, p, prof) => { await onvif.GotoPreset(x, u, p, prof, tok); return null; });
        case "save":
            if (a.Level < 2) return Deny(a);
            var nm = Clean(Str(b, "name"), 40); if (nm.Length == 0) return Bad("Name the preset.");
            store.Log(a, "Source", $"{s.Name}: saved preset {nm}");
            return await PtzDo(a, s, onvif, async (x, u, p, prof) => await onvif.SavePreset(x, u, p, prof, nm, Str(b, "preset")));
        default: return Bad("Unknown camera action.");
    }
});
app.MapGet("/api/sources/{id}/ptz/presets", async (HttpContext c, string id, Onvif onvif) =>
{
    var a = Who(c); if (a == null) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    // VISCA presets have numbers, not names: the first eight are offered.
    if (!string.IsNullOrWhiteSpace(s.Visca)) return Results.Ok(new { ok = true, result = Enumerable.Range(0, 8).Select(n => new Onvif.Preset(n.ToString(), $"Preset {n + 1}")) });
    return await PtzDo(a, s, onvif, async (x, u, p, prof) => await onvif.Presets(x, u, p, prof));
});

// 1.2 on-wall messages and ticker text.
app.MapPost("/api/message", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    // An emergency message goes on whoever controls the wall.
    if (Str(b, "style") != "emergency" && owners.Guard(a, Str(b, "wall")) is string tk) return Taken(tk);
    var mins = b.TryGetProperty("minutes", out var mi) && mi.TryGetInt32(out var mv) ? mv : 0;
    var err = WallMessages.Set(store, a, Str(b, "wall"), Str(b, "text") ?? "", Str(b, "style"), Str(b, "pos"), b.TryGetProperty("blink", out var bl) && bl.ValueKind == JsonValueKind.True, mins,
        b.TryGetProperty("span", out var sp) && sp.ValueKind == JsonValueKind.True);
    return err == null ? Results.Ok(new { ok = true }) : Bad(err);
});
app.MapDelete("/api/message", (HttpContext c, string? wall) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    if (!a.CanWall(wall)) return NoRight("wall");
    if (owners.Guard(a, wall) is string tk) return Taken(tk);
    return Results.Ok(new { cleared = WallMessages.Clear(store, a, wall) });
});
app.MapPost("/api/sources/{id}/text", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    var err = WallMessages.SetTickerText(store, a, s, Str(b, "text") ?? "");
    return err == null ? Results.Ok(new { ok = true }) : Bad(err);
});
// Try a news feed before saving a ticker.
app.MapPost("/api/feed/test", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var url = Str(b, "url") ?? "";
    if (!System.Text.RegularExpressions.Regex.IsMatch(url, "^https?://", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return Bad("Feed addresses start with http:// or https://");
    var (text, n, err) = await WallMessages.ReadFeed(url);
    return err != null ? Bad(err) : Results.Ok(new { count = n, text = text!.Length > 300 ? text[..300] + "…" : text });
});
// 1.2: forget display outputs that are gone on purpose (a screen taken away), so they stop being reported.
app.MapPost("/api/displays/forget", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var gone = store.MissingOutputs.ToList();
    // The outputs connected now become the known ones.
    var nowOuts = (link.Status?["outputs"] as System.Text.Json.Nodes.JsonArray ?? new()).Select(o => EngineLink.OutputLabel(o)).Where(x => x.Length > 0).Distinct().ToList();
    store.Settings.KnownOutputs = nowOuts.Count > 0 ? nowOuts : store.Settings.KnownOutputs.Where(x => !gone.Contains(x)).ToList(); store.SaveSettings(store.Settings);
    store.MissingOutputs = new(); store.Touch("engine");
    store.Log(a, "Display", gone.Count == 0 ? "No missing displays to forget" : "Forgot missing displays: " + string.Join(", ", gone));
    return Results.Ok(new { forgot = gone });
});
// ---------- alarms (0.8) ----------
app.MapPost("/api/alarms", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var id = Str(b, "id");
    var r = id == null ? new AlarmRule { Id = Store.NewId("ar") } : store.AlarmRules.FirstOrDefault(x => x.Id == id);
    if (r == null) return Results.NotFound();
    r.Name = Clean(Str(b, "name"), 80); if (r.Name.Length == 0) return Bad("Name the alarm.");
    if (store.AlarmRules.Any(x => x.Id != r.Id && string.Equals(x.Name, r.Name, StringComparison.OrdinalIgnoreCase))) return Bad("Another alarm has that name.");
    r.Trigger = Str(b, "trigger") is "webhook" or "signal-lost" or "signal-back" or "alert" or "frozen" or "black" or "display-lost" ? Str(b, "trigger")! : "webhook";
    r.Source = Str(b, "source") is string sid && store.Sources.Any(s => s.Id == sid) ? sid : null;
    if (r.Trigger is "signal-lost" or "signal-back" or "frozen" or "black" && r.Source == null) return Bad("Choose the source to watch.");
    r.Secs = b.TryGetProperty("secs", out var se) && se.ValueKind == JsonValueKind.Number ? Math.Clamp(se.GetInt32(), 3, 3600) : 10;
    r.Message = Clean(Str(b, "message"), 300) is { Length: > 0 } msg ? msg : null;
    r.Layout = Str(b, "layout") is string lid && store.Layouts.Any(l => l.Id == lid) ? lid : null;
    List<string> Arr(string n) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new();
    r.Highlight = Arr("highlight").Where(sid => store.Sources.Any(s => s.Id == sid)).Distinct().Take(32).ToList();
    r.Commands = Arr("commands").Select(x => Clean(x, 300)).Where(x => x.Length > 0).Take(16).ToList();
    bool Bo(string n, bool d) => b.TryGetProperty(n, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : d;
    r.On = Bo("on", true); r.ScreensOn = Bo("screensOn", true); r.Notify = Bo("notify", true); r.ClearOnBack = Bo("clearOnBack", true);
    r.ClearAfterSec = b.TryGetProperty("clearAfterSec", out var ca) && ca.ValueKind == JsonValueKind.Number ? Math.Clamp(ca.GetInt32(), 0, 86400) : 0;
    r.Priority = b.TryGetProperty("priority", out var pr) && pr.ValueKind == JsonValueKind.Number ? Math.Clamp(pr.GetInt32(), 1, 9) : 1;
    r.Record = Str(b, "record") is "wall" or "source" ? Str(b, "record")! : "";
    if (r.Record == "source" && r.Source == null) return Bad("Recording the alarm's source needs a source trigger (signal, frozen or black picture).");
    r.RecordMin = b.TryGetProperty("recordMin", out var rm) && rm.ValueKind == JsonValueKind.Number ? Math.Clamp(rm.GetInt32(), 0, 24 * 60) : 0;
    store.SaveAlarm(r); store.Log(a, "Alarm", $"{(id == null ? "Added" : "Edited")} alarm rule {r.Name}");
    return Results.Ok(new { ok = true, id = r.Id });
});
app.MapDelete("/api/alarms/{id}", (HttpContext c, string id, Alarms alarms) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var r = store.AlarmRules.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    alarms.Clear(id, a, "cleared (rule deleted)");
    store.DeleteAlarm(id); store.Log(a, "Alarm", $"Deleted alarm rule {r.Name}");
    return Results.Ok(new { ok = true });
});
// Start or clear an alarm by name: from the console (Test), a control system, or another system's HTTP call.
// Fire panels, access control and VMS often cannot set headers, so the API key may also come as ?key=.
app.MapMethods("/api/alarm/{name}", new[] { "GET", "POST" }, (HttpContext c, string name, Alarms alarms) =>
{
    var a = Who(c);
    if (a == null && c.Request.Query["key"].ToString() is { Length: > 0 } k && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(k), System.Text.Encoding.UTF8.GetBytes(store.Settings.ApiKey))) a = new Actor("api", "API client", Roles.Api);
    if (a is not { Level: >= 1 }) return Deny(a);
    var rule = alarms.Find(name); if (rule == null) return Results.Json(new { error = $"No alarm named \"{name}\"." }, statusCode: 404);
    var state = c.Request.Query["state"].ToString().ToLowerInvariant();
    if (state is "clear" or "off" or "0" or "false") return Results.Ok(new { ok = alarms.Clear(rule.Id, a, $"cleared by {a.Name}"), state = "clear" });
    if (!rule.On) return Bad("That alarm rule is switched off.");
    var reason = c.Request.Query["reason"].ToString(); if (reason.Length == 0) reason = $"Raised by {a.Name}";
    var x = alarms.Raise(rule, Clean(reason, 200), a);
    return Results.Ok(new { ok = true, state = "on", id = x.Id });
});
app.MapPost("/api/alarms/active/{id}/ack", (HttpContext c, string id, Alarms alarms) => Who(c) is { Level: >= 1 } a ? (alarms.Ack(id, a) ? Results.Ok(new { ok = true }) : Results.NotFound()) : Deny(Who(c)));
app.MapPost("/api/alarms/active/{id}/clear", (HttpContext c, string id, Alarms alarms) => Who(c) is { Level: >= 1 } a ? (alarms.Clear(id, a, $"cleared by {a.Name}") ? Results.Ok(new { ok = true }) : Results.NotFound()) : Deny(Who(c)));

// 4 Dec 2026: "Not secure" in the browser. The console on HTTP is not encrypted; on HTTPS the browser warns because the
// controller's certificate is its own. These pages let a PC trust this controller's certificate once, after which
// https://<controller>:8443 opens without a warning. Public: a certificate is not secret.
app.MapGet("/trust", () => Results.File(Path.Combine(consoleDir, "trust.html"), "text/html"));
app.MapGet("/trust/info", (HttpContext c) =>
{
    var host = c.Request.Host.Host;
    var info = Certs.Trust(host);
    return Results.Ok(new { info, https = Room.HttpsPort > 0 ? $"https://{(host.Contains(':') ? "[" + host + "]" : host)}:{Room.HttpsPort}/" : null,
        lan = Room.HttpsPort > 0 ? Room.LanAddresses().Select(ip => $"https://{ip}:{Room.HttpsPort}/").ToList() : new List<string>(), name = store.Settings.RoomName });
});
app.MapGet("/trust/wallpro.cer", () => Certs.Current is { } cc
    ? Results.File(cc.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Cert), "application/pkix-cert", $"wallpro-{Environment.MachineName}.cer")
    : Results.NotFound());
// 10 Dec 2026 (note 10): the same certificate with the type Android and iPadOS install as a CA certificate.
app.MapGet("/trust/wallpro.crt", () => Certs.Current is { } cc
    ? Results.File(cc.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Cert), "application/x-x509-ca-cert", $"wallpro-{Environment.MachineName}.crt")
    : Results.NotFound());
app.MapGet("/trust/trust-wallpro.cmd", () => Certs.Current is { } cc
    ? Results.File(System.Text.Encoding.ASCII.GetBytes(Certs.TrustScript(cc)), "application/octet-stream", $"trust-wallpro-{Environment.MachineName}.cmd")
    : Results.NotFound());

// The control API, described for integrators (no sign-in needed to read the description).
app.MapGet("/api/openapi.json", () => Results.File(Path.Combine(AppContext.BaseDirectory, "openapi.json"), "application/json"));

app.MapPost("/api/alerts/test", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    return Results.Ok(new { result = await alerts.Test(a) });
});

// ---------- screen power (0.4) ----------
app.MapPost("/api/screens", (HttpContext c, Screen x) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    x.Name = Clean(x.Name, 60); if (x.Name.Length == 0) return Bad("Give the screen a name.");
    if (x.Protocol is not ("pjlink" or "samsung" or "lg" or "wol")) return Bad("Choose PJLink, Samsung MDC, LG or Wake-on-LAN.");
    x.Transport = x.Transport == "serial" && x.Protocol is "samsung" or "lg" ? "serial" : "tcp";
    x.Host = Clean(x.Host, 200);
    if (x.Protocol != "wol" && x.Transport == "tcp" && !System.Text.RegularExpressions.Regex.IsMatch(x.Host, @"^[A-Za-z0-9.\-_]+$")) return Bad("Enter the screen's IP address or host name.");
    if (x.Transport == "serial" && string.IsNullOrWhiteSpace(x.SerialPort)) return Bad("Choose the COM port.");
    x.Port = x.Port is > 0 and < 65536 ? x.Port : ScreenControl.DefaultPort(x.Protocol);
    x.SetId = Math.Clamp(x.SetId, 0, 254); x.Baud = x.Baud is 9600 or 19200 or 38400 or 115200 ? x.Baud : 9600;
    x.Mac = string.IsNullOrWhiteSpace(x.Mac) ? null : Clean(x.Mac, 17).ToUpperInvariant();
    if (x.Mac != null && new string(x.Mac.Where(Uri.IsHexDigit).ToArray()).Length != 12) return Bad("A MAC address looks like 00:11:22:33:44:55.");
    if (x.Protocol == "wol" && x.Mac == null) return Bad("Wake-on-LAN needs the screen's MAC address.");
    // 28 Dec 2026 (redundant pair): the inputs of the main and backup controllers, and the output that feeds the screen.
    x.Input = string.IsNullOrWhiteSpace(x.Input) ? null : x.Input.Trim().ToLowerInvariant(); x.InputBackup = string.IsNullOrWhiteSpace(x.InputBackup) ? null : x.InputBackup.Trim().ToLowerInvariant();
    if (!ScreenControl.ValidInput(x.Input) || !ScreenControl.ValidInput(x.InputBackup)) return Bad("Choose an input such as HDMI 1, or raw:XX for a code of the screen's own.");
    if ((x.Input != null || x.InputBackup != null) && x.Protocol == "wol") return Bad("Wake-on-LAN cannot change the input: choose PJLink, Samsung MDC or LG.");
    if (x.Input != null && x.Input == x.InputBackup) return Bad("The main and backup controllers need different inputs.");
    x.Output = string.IsNullOrWhiteSpace(x.Output) ? null : Clean(x.Output, 80);
    var old = store.Screens.FirstOrDefault(y => y.Id == x.Id);
    if (old == null) { x.Id = Store.NewId("d"); x.Secret = Secrets.Protect(x.Secret); x.State = "unknown"; x.Detail = ""; }
    else { x.Secret = string.IsNullOrEmpty(x.Secret) ? old.Secret : Secrets.Protect(x.Secret); x.State = old.State; x.Detail = old.Detail; x.InputNow = old.InputNow; }
    store.SaveScreen(x); store.Log(a, "Screens", $"{(old == null ? "Added" : "Edited")} screen {x.Name}");
    return Results.Ok(new { x.Id });
});
app.MapDelete("/api/screens/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var x = store.Screens.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    store.DeleteScreen(id); store.Log(a, "Screens", $"Deleted screen {x.Name}");
    return Results.Ok(new { ok = true });
});
// 28 Dec 2026 (redundant pair, step 1): switch a screen's input (and read back what it shows).
app.MapPost("/api/screens/{id}/input", async (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var x = store.Screens.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    var input = b.TryGetProperty("input", out var i) ? (i.GetString() ?? "").Trim().ToLowerInvariant() : "";
    if (input == "main") input = x.Input ?? ""; else if (input == "backup") input = x.InputBackup ?? "";
    if (input.Length == 0 || !ScreenControl.ValidInput(input)) return Bad("Choose an input.");
    var (ok, now, line) = await screens.SetInput(x, input);
    store.Log(a, "Screens", $"Input of {x.Name}: {line}", ok ? "OK" : "Warning");
    return ok ? Results.Ok(new { ok, now, line }) : Results.Json(new { error = line[(line.IndexOf(':') + 1)..].Trim(), now }, statusCode: 502);
});
app.MapGet("/api/screens/{id}/input", async (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var x = store.Screens.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    try { var now = await screens.ReadInput(x); if (now != null) { x.InputNow = now; store.SaveScreen(x); } return Results.Ok(new { now }); }
    catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapPost("/api/screens/power", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var on = b.TryGetProperty("on", out var o) && o.GetBoolean();
    var ids = b.TryGetProperty("ids", out var i) && i.ValueKind == JsonValueKind.Array ? i.EnumerateArray().Select(v => v.GetString() ?? "").ToList() : null;
    return Results.Ok(new { results = await screens.Power(on, a, ids) });
});
app.MapPost("/api/screens/refresh", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    return Results.Ok(new { results = await screens.Refresh() });
});

// ---------- meeting room ----------
object RoomView(bool full, bool edit = false) => new
{
    locked = licence.Locked("rooms"),   // 11 Dec 2026: the touch panel shows "Licence ended" instead of its controls
    signage = full ? (object)SignageAdmin() : app.Services.GetRequiredService<Signage>().View(store.Settings.RoomToken),
    booking = app.Services.GetRequiredService<Booking>().View(full),
    ink = app.Services.GetRequiredService<Ink>().Summary(), touchInk = full ? store.Settings.RoomTouchInk : (bool?)null,
    byom = full ? app.Services.GetRequiredService<Byom>().View() : (store.Settings.ByomOn ? new { on = true } : null),
    volume = full ? store.Settings.MasterVolume : (int?)null, mute = full ? store.Settings.MasterMute : (bool?)null,
    cameraInfo = full && store.Settings.RoomCamera is string rc && store.Sources.FirstOrDefault(x => x.Id == rc) is Source cs
        ? new { cs.Id, cs.Name, ptz = cs.Ptz && cs.Onvif != null || !string.IsNullOrWhiteSpace(cs.Visca) } : null,
    screenCount = full ? store.Screens.Count : (int?)null,
    meetingSince = room.MeetingSince?.ToString("o"),
    // 1.6b: the captions button on the panel and the console (only when the meeting-room AI is on).
    // 1.7: how many people the room camera sees (null when counting is off).
    people = AiPresence.Instance?.People,
    captions = store.Settings.AiOn ? app.Services.GetRequiredService<AiCaptions>() is var cap ? new { on = cap.Wanted, state = cap.State } : null : null,
    // 4 Dec 2026: is the room camera in use (on the wall, or sent to a laptop)?
    cameraOn = store.Settings.RoomLayout == "camera" && store.Settings.RoomCamera != null && store.Settings.OnWall == "L-room" || app.Services.GetRequiredService<Byom>().CameraSending,
    buttons = full ? store.Settings.RoomButtons.Select(x => new { x.Id, x.Group, x.Label, actions = edit ? x.Actions : null }) : null,
    panelPin = full ? store.Settings.PanelPinHash.Length > 0 : (bool?)null,
    name = store.Settings.RoomName, wifi = store.Settings.RoomWifi, message = store.Settings.RoomMessage, code = store.Settings.RoomCode,
    urls = Room.HttpsPort > 0 ? Room.LanAddresses().Select(ip => $"https://{ip}:{Room.HttpsPort}/share").ToList() : new List<string>(),
    presenters = room.Presenters.Select(p => new { p.Slot, p.Name, from = full ? p.From : null, since = p.Since.ToString("o") }),
    waiting = full ? room.Waiting.Select(p => new { p.Id, p.Name, p.From }) : null,
    wired = room.Wired, approve = store.Settings.RoomApprove, hdmi = full ? store.Settings.RoomHdmi : null,
    screens = full ? store.Settings.RoomScreens : (bool?)null, sleepMin = full ? store.Settings.RoomSleepMin : (int?)null,
    auto = store.Settings.RoomAuto, layout = store.Settings.RoomLayout, camera = full ? store.Settings.RoomCamera : null,
    shareTrial = licence.ShareTrialDays(),   // 12 Dec 2026: days left when sharing rests on the Meet Pro trial
    airplay = store.Settings.RoomAirplay && airplay.Installed, airplayCode = store.Settings.RoomAirplayCode,
    airplayOn = full ? store.Settings.RoomAirplay : (bool?)null, airplayInstalled = airplay.Installed,
    airplayStatus = full ? airplay.Status() : null,
    miracast = store.Settings.RoomMiracast && Miracast.Supported, miracastName = Miracast.DeviceName,
    miracastOn = full ? store.Settings.RoomMiracast : (bool?)null, miracastStatus = full ? miracast.Status() : null
};
bool RoomTokenOk(string? t) => t != null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(t), Encoding.UTF8.GetBytes(store.Settings.RoomToken));
object SignageAdmin()
{
    var sg = app.Services.GetRequiredService<Signage>(); var s = store.Settings;
    return new { on = s.SignageOn, afterMin = s.SignageAfterMin, from = s.SignageFrom, to = s.SignageTo, days = s.SignageDays, corner = s.SignageCorner,
        items = s.SignageItems, playing = sg.Playing, reason = sg.Reason };
}
// 1.0 idle screen: the welcome page (room token) reads uploaded images and videos.
app.MapGet("/room/media/{id}", (HttpContext c, string id, string? t) =>
{
    if (!RoomTokenOk(t)) return Results.NotFound();
    var src = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Image or SourceTypes.Media);
    if (src == null) return Results.NotFound();
    var path = Path.Combine(store.MediaDir, Path.GetFileName(src.Addr)); if (!File.Exists(path)) return Results.NotFound();
    var ext = Path.GetExtension(path).ToLowerInvariant();
    var type = ext switch { ".mp4" or ".m4v" => "video/mp4", ".webm" => "video/webm", ".mov" => "video/quicktime", ".png" => "image/png", ".gif" => "image/gif", ".bmp" => "image/bmp", ".jpg" or ".jpeg" => "image/jpeg", _ => "application/octet-stream" };
    c.Response.Headers.CacheControl = "private, max-age=300";
    return Results.File(path, type, enableRangeProcessing: true);
});
app.MapPut("/api/room/signage", (HttpContext c, JsonElement b, Signage sg) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Settings;
    if (b.TryGetProperty("on", out var on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False) s.SignageOn = on.GetBoolean();
    if (b.TryGetProperty("corner", out var co) && co.ValueKind is JsonValueKind.True or JsonValueKind.False) s.SignageCorner = co.GetBoolean();
    if (b.TryGetProperty("afterMin", out var am) && am.TryGetInt32(out var ami)) s.SignageAfterMin = Math.Clamp(ami, 0, 240);
    static bool Hm(string? x) => x != null && System.Text.RegularExpressions.Regex.IsMatch(x, "^([01]\\d|2[0-3]):[0-5]\\d$");
    if (Str(b, "from") is string f) { if (!Hm(f)) return Bad("Use a time like 07:30."); s.SignageFrom = f; }
    if (Str(b, "to") is string tt) { if (!Hm(tt)) return Bad("Use a time like 20:00."); s.SignageTo = tt; }
    if (b.TryGetProperty("days", out var ds) && ds.ValueKind == JsonValueKind.Array)
        s.SignageDays = ds.EnumerateArray().Where(x => x.TryGetInt32(out var d) && d is >= 0 and <= 6).Select(x => x.GetInt32()).Distinct().OrderBy(x => x).ToList();
    if (b.TryGetProperty("items", out var its) && its.ValueKind == JsonValueKind.Array)
    {
        var list = SignItems(its, out var serr); if (serr != null) return Bad(serr);
        s.SignageItems = list!;
    }
    store.SaveSettings(s); sg.Poke(); sg.Tick();
    store.Log(a, "Room", $"Idle screen {(s.SignageOn ? "on" : "off")}, {s.SignageItems.Count} slides, {s.SignageFrom}–{s.SignageTo}");
    store.Touch("room");
    return Results.Ok(SignageAdmin());
});
// 10 Dec 2026: one playlist parser for the meeting room's idle screen and the RoomBook door panels' signage.
List<SignageItem>? SignItems(JsonElement its, out string? err)
{
    err = null;
        var list = new List<SignageItem>();
        foreach (var e in its.EnumerateArray().Take(100))
        {
            var it = new SignageItem { Id = Clean(Str(e, "id"), 40) is { Length: > 0 } id ? id : Store.NewId("sg"), Kind = Str(e, "kind") ?? "source" };
            it.Secs = e.TryGetProperty("secs", out var se) && se.TryGetInt32(out var sei) ? Math.Clamp(sei, 0, 3600) : 10;
            switch (it.Kind)
            {
                case "source":
                    var src = store.Sources.FirstOrDefault(x => x.Id == Str(e, "src") && x.Type is SourceTypes.Image or SourceTypes.Media);
                    if (src == null) { err = ("Pick an uploaded image or video for each picture slide."); return null; }
                    if (!Signage.Playable.Contains(Path.GetExtension(src.Addr).ToLowerInvariant())) { err = ($"{src.Name} cannot play on the idle screen: use MP4 (H.264) or WebM videos and PNG, JPG or GIF pictures."); return null; }
                    it.Src = src.Id; if (src.Type == SourceTypes.Image && it.Secs == 0) it.Secs = 10; break;
                case "web":
                    var u = Str(e, "url")?.Trim() ?? "";
                    if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) { err = ("Web page slides need an address starting with http:// or https://."); return null; }
                    it.Url = u[..Math.Min(500, u.Length)]; if (it.Secs == 0) it.Secs = 20; break;
                case "text":
                    it.Title = Clean(Str(e, "title"), 80); it.Text = Clean(Str(e, "text"), 240);
                    if (it.Title.Length + it.Text.Length == 0) { err = ("A text slide needs a title or a line of text."); return null; } if (it.Secs == 0) it.Secs = 10; break;
                case "info": if (it.Secs == 0) it.Secs = 10; break;
                default: { err = ("Unknown slide type."); return null; }
            }
            list.Add(it);
        }
    return list;
}
// The console's preview of the idle screen: the welcome page as if the room were idle.
app.MapGet("/api/room/signage/preview", (HttpContext c, Signage sg) =>
{
    if (Who(c) is not { Level: >= 2 }) return Deny(Who(c));
    var v = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(RoomView(false), Json.Opts))!.AsObject();
    v["signage"] = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(sg.View(store.Settings.RoomToken, true), Json.Opts));
    return Results.Ok(v);
});
app.MapGet("/room/info", (HttpContext c, string? t) =>
{
    if (!RoomTokenOk(t)) return Results.NotFound();
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(RoomView(false));
});
app.MapGet("/api/room", (HttpContext c) => Who(c) is { Level: >= 1 } a ? Results.Ok(RoomView(true, a.Level >= 2)) : Deny(Who(c)));
app.MapPut("/api/room", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Settings; var what = new List<string>();
    if (b.TryGetProperty("layout", out var l) && l.GetString() is "auto" or "full" or "side" or "quad" or "camera") { s.RoomLayout = l.GetString()!; what.Add("layout " + s.RoomLayout); }
    if (a.Level >= 2)
    {
        if (b.TryGetProperty("name", out var n)) { s.RoomName = Clean(n.GetString(), 60); what.Add("name"); }
        if (b.TryGetProperty("wifi", out var w)) { s.RoomWifi = Clean(w.GetString(), 60); what.Add("Wi-Fi"); }
        if (b.TryGetProperty("message", out var m)) { s.RoomMessage = Clean(m.GetString(), 160); what.Add("message"); }
        if (b.TryGetProperty("auto", out var au)) { s.RoomAuto = au.GetBoolean(); what.Add(s.RoomAuto ? "automatic layouts on" : "automatic layouts off"); }
        if (b.TryGetProperty("camera", out var cam)) { var id = cam.GetString(); s.RoomCamera = store.Sources.Any(x => x.Id == id) ? id : null; what.Add("camera"); }
        if (b.TryGetProperty("approve", out var ap)) { s.RoomApprove = ap.GetBoolean(); what.Add(s.RoomApprove ? "approval on" : "approval off"); }
        if (b.TryGetProperty("hdmi", out var hd)) { var id = hd.GetString(); s.RoomHdmi = store.Sources.Any(x => x.Id == id && x.Type == SourceTypes.Hdmi) ? id : null; what.Add("laptop cable input"); }
        if (b.TryGetProperty("screens", out var sc)) { s.RoomScreens = sc.GetBoolean(); what.Add("screen power"); }
        if (b.TryGetProperty("sleepMin", out var sm)) { s.RoomSleepMin = Math.Clamp(sm.GetInt32(), 0, 720); what.Add("idle sleep"); }
        if (b.TryGetProperty("airplay", out var apo)) { s.RoomAirplay = apo.GetBoolean(); what.Add(s.RoomAirplay ? "AirPlay on" : "AirPlay off"); }
        if (b.TryGetProperty("miracast", out var mco)) { s.RoomMiracast = mco.GetBoolean(); what.Add(s.RoomMiracast ? "Miracast on" : "Miracast off"); }
        if (b.TryGetProperty("airplayCode", out var apc)) { s.RoomAirplayCode = apc.GetBoolean(); what.Add(s.RoomAirplayCode ? "AirPlay asks for the code" : "AirPlay without code"); }
        if (b.TryGetProperty("touchInk", out var ti) && ti.ValueKind is JsonValueKind.True or JsonValueKind.False) { s.RoomTouchInk = ti.GetBoolean(); what.Add(s.RoomTouchInk ? "the room's touch screen draws" : "touch screen drawing off"); }
        if (b.TryGetProperty("panelPin", out var pp) && pp.ValueKind == JsonValueKind.String)
        {
            var pin = new string((pp.GetString() ?? "").Where(char.IsDigit).ToArray());
            if (pin.Length is > 0 and < 4) return Bad("Use a PIN of 4 to 8 digits.");
            s.PanelPinHash = pin.Length == 0 ? "" : Panels.Hash("pin:" + pin[..Math.Min(8, pin.Length)]); what.Add(pin.Length == 0 ? "panel PIN removed" : "panel PIN");
        }
    }
    store.SaveSettings(s);
    if (what.Count > 0) store.Log(a, "Room", "Room settings: " + string.Join(", ", what));
    room.ApplyLayout(force: b.TryGetProperty("layout", out _));
    return Results.Ok(RoomView(true));
});
app.MapPost("/api/room/end", async (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a); await room.EndMeeting(a); return Results.Ok(RoomView(true)); });
// 1.8 one-touch join of the booked Teams, Zoom, Meet or Webex call (through the laptop connected with Room Connect).
app.MapPost("/api/room/join", async (HttpContext c, Booking bk, Byom byom) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var now = DateTime.UtcNow;
    var m = bk.Current(now) ?? bk.Meetings.FirstOrDefault(x => x.Start > now && x.Start <= now.AddMinutes(15));
    if (m?.JoinUrl == null) return Bad("The booked meeting has no Teams, Zoom, Meet or Webex link.");
    if (await byom.Join(m.JoinUrl, bk.Title(m)) is string err) return Bad(err);
    room.StartMeeting(a);
    store.Log(a, "Room", $"Joining the {m.Platform} call of \"{bk.Title(m)}\" on {byom.LaptopName}");
    return Results.Ok(RoomView(true));
});
app.MapPost("/api/room/start", (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a); room.StartMeeting(a); return Results.Ok(RoomView(true)); });
// 4 Dec 2026: one switch for the room camera: on = "Presenter with camera" on the wall (and allowed for a laptop using
// Room Connect); off = camera off the wall and not sent to the laptop. End meeting always switches it off.
app.MapPost("/api/room/camera", async (HttpContext c, JsonElement b, Byom byom) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var on = b.TryGetProperty("on", out var o) && o.ValueKind == JsonValueKind.True;
    var s = store.Settings;
    if (on && s.RoomCamera == null && byom.LaptopName == null) return Bad("Choose the room camera first (Meeting room → Room settings → Camera).");
    if (on && s.RoomCamera != null) { s.RoomLayout = "camera"; store.SaveSettings(s); room.ApplyLayout(force: true); }
    if (!on && s.RoomLayout == "camera") { s.RoomLayout = "auto"; store.SaveSettings(s); room.ApplyLayout(force: true); }
    await byom.SetCamera(on, a);
    return Results.Ok(RoomView(true));
});
app.MapPost("/api/room/approve", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var ok = room.Answer(b.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "", b.TryGetProperty("ok", out var o) && o.GetBoolean(), a);
    return ok ? Results.Ok(RoomView(true)) : Results.NotFound();
});
app.MapPost("/api/room/code", (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a); room.NewCode(a); return Results.Ok(RoomView(true)); });
app.MapPost("/api/room/stop", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    await room.Stop(b.TryGetProperty("slot", out var sl) ? sl.GetInt32() : -1, a);
    return Results.Ok(RoomView(true));
});
// ---------- 1.0 central management ----------
var enrolFails = new System.Collections.Concurrent.ConcurrentDictionary<string, (int n, DateTime since)>();
app.MapPost("/fleet/enrol", (HttpContext c, JsonElement b, Fleet fleet) =>
{
    if (!store.Settings.CentralOn) return Results.NotFound();
    var ip = Ip(c);
    if (enrolFails.TryGetValue(ip, out var f) && f.n >= 10 && DateTime.UtcNow - f.since < TimeSpan.FromMinutes(10)) return Results.Json(new { error = "Too many wrong codes. Wait ten minutes." }, statusCode: 429);
    var r = fleet.Enrol(Str(b, "code") ?? "", Str(b, "id") ?? "", Str(b, "name") ?? "", Str(b, "site") ?? "", Str(b, "version"), ip, Str(b, "console"));
    if (r == null)
    {
        enrolFails.AddOrUpdate(ip, _ => (1, DateTime.UtcNow), (_, v) => DateTime.UtcNow - v.since > TimeSpan.FromMinutes(10) ? (1, DateTime.UtcNow) : (v.n + 1, v.since));
        return Results.Json(new { error = "That code is not right or has expired. Make a new one on the central console's Sites page." }, statusCode: 403);
    }
    enrolFails.TryRemove(ip, out _);
    return Results.Ok(new { device = r.Value.dev.Id, token = r.Value.token, central = store.Settings.ConsoleName ?? Environment.MachineName, site = r.Value.dev.Site });
});
app.Map("/ws/fleet", async (HttpContext c, Fleet fleet) =>
{
    if (!c.WebSockets.IsWebSocketRequest || !store.Settings.CentralOn) { c.Response.StatusCode = 404; return; }
    var dev = fleet.Check(c.Request.Headers["X-Fleet-Id"], c.Request.Headers["X-Fleet-Token"]);
    if (dev == null) { c.Response.StatusCode = 401; return; }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await fleet.Serve(dev, ws, Ip(c), c.RequestAborted);
});
app.MapGet("/api/fleet", (HttpContext c, Fleet fleet) => Who(c) is { Level: >= 1 }
    ? Results.Ok(new { on = store.Settings.CentralOn, name = store.Settings.ConsoleName ?? Environment.MachineName, devices = store.Devices.OrderBy(d => d.Site).ThenBy(d => d.Name).Select(fleet.View) })
    : Deny(Who(c)));
app.MapGet("/api/fleet/events", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    var all = new List<object>();
    foreach (var d in store.Devices) lock (d.Events) all.AddRange(d.Events.Take(100).Select(e => (object)new { at = e.At, level = e.Level, text = e.Text, device = d.Name, site = d.Site, id = d.Id }));
    return Results.Ok(all.OrderByDescending(x => (DateTime)x.GetType().GetProperty("at")!.GetValue(x)!).Take(200));
});
app.MapGet("/api/fleet/{id}", (HttpContext c, string id, Fleet fleet) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    var d = store.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound();
    List<FleetEvent> ev; lock (d.Events) ev = d.Events.Take(60).ToList();
    return Results.Ok(new { device = fleet.View(d), events = ev });
});
app.MapGet("/api/fleet/{id}/thumb", (HttpContext c, string id, Fleet fleet) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    c.Response.Headers.CacheControl = "no-store";
    return fleet.Thumb(id) is byte[] t ? Results.File(t, "image/jpeg") : Results.NotFound();
});
app.MapPost("/api/fleet/{id}/cmd", async (HttpContext c, string id, JsonElement b, Fleet fleet) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var d = store.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound();
    if (!fleet.IsOnline(id)) return Bad($"{d.Name} is offline.");
    var cmd = Str(b, "cmd") ?? "";
    if (cmd is not ("command" or "layouts" or "recall" or "thumb" or "restartengine" or "endmeeting" or "screens")) return Bad("Unknown command.");
    var payload = new Dictionary<string, object?> { ["cmd"] = cmd, ["text"] = Str(b, "text"), ["id"] = Str(b, "id"),
        ["on"] = b.TryGetProperty("on", out var on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False ? on.GetBoolean() : null };
    var r = await fleet.Command(id, payload);
    if (r == null) return Results.Json(new { error = $"{d.Name} did not answer." }, statusCode: 504);
    if (cmd != "layouts" && cmd != "thumb") store.Log(a, "Sites", $"{d.Name}: {cmd}{(Str(b, "text") is string t ? " " + t : "")} → {(string?)r["text"] ?? ((bool?)r["ok"] == true ? "OK" : "failed")}");
    return Results.Text(r.ToJsonString(), "application/json");
});
app.MapPut("/api/fleet/{id}", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var d = store.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound();
    if (Clean(Str(b, "name"), 60) is { Length: > 0 } n) d.Name = n;
    if (Clean(Str(b, "site"), 60) is { Length: > 0 } st) d.Site = st;
    store.SaveDevice(d); return Results.Ok();
});
app.MapDelete("/api/fleet/{id}", (HttpContext c, string id, Fleet fleet) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var d = store.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound();
    fleet.Remove(id); store.Log(a, "Sites", $"Removed controller {d.Name}"); return Results.Ok();
});
app.MapPost("/api/fleet/codes", (HttpContext c, JsonElement b, Fleet fleet) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!store.Settings.CentralOn) return Bad("Switch on the central console first.");
    var (code, exp) = fleet.NewCode(Clean(Str(b, "site"), 60), a);
    var lan = Room.LanAddresses().FirstOrDefault() ?? Environment.MachineName;
    return Results.Ok(new { code, expires = exp.ToString("o"), address = Room.HttpsPort > 0 ? $"https://{lan}:{Room.HttpsPort}" : $"http://{lan}:{EngineLink.HttpPort}" });
});
// ---------- 1.4: a controller's console through the central console ----------
app.MapPost("/api/fleet/{id}/remote", (HttpContext c, string id, Fleet fleet, RemoteConsole rc) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    var d = store.Devices.FirstOrDefault(x => x.Id == id); if (d == null) return Results.NotFound();
    if (!fleet.IsOnline(id)) return Bad($"{d.Name} is offline.");
    if (d.Status?["caps"]?.AsArray().Any(x => (string?)x == "tunnel") != true) return Bad($"{d.Name} runs a version before 1.4. Update it first (Sites → Updates), or open its console on its own network.");
    if (RemoteConsole.Port <= 0) return Bad("The remote-console port is switched off on this server.");
    var host = c.Request.Host.Host;
    return Results.Ok(new { url = $"http://{(host.Contains(':') ? "[" + host + "]" : host)}:{RemoteConsole.Port}/_wallpro_open?t={rc.Open(d, a)}" });
});
// ---------- 1.4: copy the idle screen, layouts and alert settings from one controller to others ----------
object CopyView(CopyJob j) => new { j.Id, j.From, j.FromName, j.Signage, j.Alerts, layouts = j.LayoutNames, j.State, j.Note, j.By, created = j.Created.ToString("o"),
    targets = j.Targets.Select(t => new { t.Device, t.Name, t.State, lines = t.Lines.ToList() }) };
app.MapPost("/api/fleet/copy", async (HttpContext c, JsonElement b, Fleet fleet, FleetCopy fc) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var from = store.Devices.FirstOrDefault(d => d.Id == Str(b, "from")); if (from == null) return Bad("Choose the controller to copy from.");
    if (!fleet.IsOnline(from.Id)) return Bad($"{from.Name} is offline.");
    if (from.Status?["caps"]?.AsArray().Any(x => (string?)x == "tunnel") != true) return Bad($"{from.Name} runs a version before 1.4: update it first.");
    var ids = b.TryGetProperty("to", out var tv) && tv.ValueKind == JsonValueKind.Array ? tv.EnumerateArray().Select(x => x.GetString() ?? "").ToHashSet() : new();
    var to = store.Devices.Where(d => ids.Contains(d.Id) && d.Id != from.Id).ToList();
    if (to.Count == 0) return Bad("Choose the controllers to copy to.");
    bool Bo(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    var lays = b.TryGetProperty("layouts", out var lv) && lv.ValueKind == JsonValueKind.Array ? lv.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Distinct().Take(100).ToList() : new();
    if (!Bo("signage") && !Bo("alerts") && lays.Count == 0) return Bad("Choose what to copy.");
    var names = new List<string>();
    if (lays.Count > 0)
    {   // names for the record, from the controller's own list
        var r = await fleet.Command(from.Id, new { cmd = "layouts" });
        var all = r?["walls"]?.AsArray().SelectMany(w => w!["layouts"]?.AsArray() ?? new JsonArray()).ToList() ?? new();
        names = lays.Select(id => (string?)all.FirstOrDefault(l => (string?)l!["id"] == id)?["name"] ?? id).ToList();
    }
    var job = fc.Start(from, to, Bo("signage"), Bo("alerts"), lays, a); job.LayoutNames = names;
    return Results.Ok(CopyView(job));
});
app.MapGet("/api/fleet/copy", (HttpContext c, FleetCopy fc) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    return Results.Ok(fc.Jobs.Values.OrderByDescending(j => j.Created).Take(20).Select(CopyView));
});
// ---------- 1.4 control room: source library and routing between rooms (central console) ----------
app.MapGet("/api/fleet/library", async (HttpContext c, bool? fresh, FleetLibrary lib) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    if (!store.Settings.CentralOn) return Bad("This server is not a central console.");
    return Results.Ok(await lib.Library(a, fresh == true));
});
app.MapPost("/api/fleet/route", async (HttpContext c, JsonElement b, FleetLibrary lib) =>
{
    var a = Who(c); if (a == null || a.Level < 2) return Deny(a);
    var (err, note) = await lib.Route(a, Str(b, "from") ?? "", Str(b, "source") ?? "", Str(b, "to") ?? "", Str(b, "wall"), Str(b, "window") ?? "");
    return err == null ? Results.Ok(new { ok = true, note }) : Bad(err);
});
// ---------- 1.4: update rollouts (central console) ----------
object RolloutView(Rollout r) => new
{
    r.Id, r.File, r.Version, r.Bytes, created = r.Created.ToString("o"), finished = r.Finished?.ToString("o"), r.By, r.State, r.Note, r.Batch, r.StopOnFail, r.WaitIdle, r.FromHour, r.ToHour,
    problem = r.State is "running" or "paused" ? RolloutRunner.Problem(r) : null,
    targets = r.Targets.Select(t => new { t.Device, t.Name, t.Site, t.State, t.Pct, t.Message, t.From, started = t.Started?.ToString("o"), changed = t.Changed.ToString("o"), online = app.Services.GetRequiredService<Fleet>().IsOnline(t.Device) }),
};
app.MapGet("/api/fleet/rollouts", (HttpContext c) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    return Results.Ok(store.Rollouts.OrderByDescending(r => r.Created).Take(50).Select(RolloutView));
});
app.MapPost("/api/fleet/rollouts", (HttpContext c, JsonElement b, RolloutRunner runner) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    if (!store.Settings.CentralOn) return Bad("This server is not a central console.");
    var file = Path.GetFileName(Str(b, "file") ?? "");
    var path = Path.Combine(UpdIn(), file);
    if (file.Length == 0 || !File.Exists(path)) return Bad("Choose an update package (upload it first).");
    var m = Updates.Open(path, out var err); if (m == null) return Bad(err!);
    var ids = b.TryGetProperty("devices", out var dv) && dv.ValueKind == JsonValueKind.Array ? dv.EnumerateArray().Select(x => x.GetString() ?? "").ToHashSet() : new HashSet<string>();
    var devs = store.Devices.Where(d => ids.Contains(d.Id)).ToList();
    if (devs.Count == 0) return Bad("Choose at least one controller.");
    var busy = store.Rollouts.Where(r => r.State is "running" or "paused").SelectMany(r => r.Targets.Where(t => t.State is not ("done" or "failed" or "skipped")).Select(t => t.Name)).Where(n => devs.Any(d => d.Name == n)).ToList();
    if (busy.Count > 0) return Bad($"Already in another rollout that has not finished: {string.Join(", ", busy.Distinct().Take(5))}.");
    int? H(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
    bool Bo(string k, bool def) => b.TryGetProperty(k, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False) ? v.GetBoolean() : def;
    var r = runner.Create(file, m, devs, H("batch") ?? 1, Bo("stopOnFail", true), Bo("waitIdle", true), H("fromHour"), H("toHour"), a);
    return Results.Ok(RolloutView(r));
});
app.MapPost("/api/fleet/rollouts/{id}/{act}", async (HttpContext c, string id, string act, RolloutRunner runner) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var r = store.Rollouts.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    string? dev = null;   // the body ({device}) is optional
    try { var txt = await new StreamReader(c.Request.Body).ReadToEndAsync(); if (txt.Trim().Length > 0 && JsonNode.Parse(txt) is JsonObject o) dev = (string?)o["device"]; } catch { return Bad("Send {\"device\": \"…\"} or nothing."); }
    var err = runner.Act(r, act, dev, a);
    return err == null ? Results.Ok(RolloutView(r)) : Bad(err);
});
app.MapDelete("/api/fleet/rollouts/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null || a.Level < 3) return Deny(a);
    var r = store.Rollouts.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    if (r.State is "running" or "paused") return Bad("Cancel the rollout first.");
    store.DeleteRollout(id); return Results.Ok();
});
// Controllers download the package of a rollout they are part of (fleet sign-in, as on the WebSocket).
app.MapGet("/fleet/package/{id}", (HttpContext c, string id, Fleet fleet) =>
{
    var dev = fleet.Check(c.Request.Headers["X-Fleet-Id"], c.Request.Headers["X-Fleet-Token"]);
    if (dev == null) return Results.Unauthorized();
    var r = store.Rollouts.FirstOrDefault(x => x.Id == id && x.Targets.Any(t => t.Device == dev.Id));
    if (r == null) return Results.NotFound();
    var p = Path.Combine(UpdIn(), r.File);
    return File.Exists(p) ? Results.File(p, "application/octet-stream", r.File, enableRangeProcessing: true) : Results.NotFound();
});
app.MapGet("/api/fleet/usage", (HttpContext c, int? days, string? format) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    var n = Math.Clamp(days ?? 30, 1, 400); var from = DateTime.Now.AddDays(-n + 1).ToString("yyyy-MM-dd");
    // Working hours for utilisation: 9:00-18:00, Monday to Friday.
    var workDays = Enumerable.Range(0, n).Select(i => DateTime.Now.Date.AddDays(-i)).Count(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));
    var rows = store.Devices.Select(d =>
    {
        var u = store.Usage.Where(x => x.Device == d.Id && string.CompareOrdinal(x.Day, from) >= 0).ToList();
        int min = u.Sum(x => x.Minutes), meet = u.Sum(x => x.Meetings);
        return new { device = d.Id, d.Name, d.Site, minutes = min, hours = Math.Round(min / 60.0, 1), meetings = meet, avgMinutes = meet > 0 ? min / meet : 0,
            shares = u.Sum(x => x.Shares), byom = u.Sum(x => x.Byom), bookedHours = Math.Round(u.Sum(x => x.Booked) / 60.0, 1), drawMinutes = u.Sum(x => x.Draw),
            utilisation = workDays > 0 ? Math.Round(100.0 * min / (workDays * 9 * 60), 1) : 0, daily = u.OrderBy(x => x.Day).Select(x => new { x.Day, x.Minutes }) };
    }).OrderByDescending(r => r.minutes).ToList();
    if (format == "csv")
    {
        var sb = new System.Text.StringBuilder("Site,Controller,Meetings,Hours in use,Utilisation % (9-18 weekdays),Average meeting (min),Screen shares,Bring your own meeting,Hours booked,Minutes drawing\r\n");
        string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        foreach (var r in rows) sb.Append($"{Q(r.Site)},{Q(r.Name)},{r.meetings},{r.hours},{r.utilisation},{r.avgMinutes},{r.shares},{r.byom},{r.bookedHours},{r.drawMinutes}\r\n");
        return Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray(), "text/csv", $"room-usage-{n}-days.csv");
    }
    return Results.Ok(new { days = n, rows });
});
app.MapPut("/api/central", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (b.TryGetProperty("on", out var on) && on.ValueKind is JsonValueKind.True && !store.Settings.CentralOn && licence.Block("central") is string pro) return Results.Json(new { error = pro, pro = true }, statusCode: 403);
    if (b.TryGetProperty("on", out on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False) store.Settings.CentralOn = on.GetBoolean();
    if (Clean(Str(b, "name"), 60) is { Length: > 0 } nm) store.Settings.ConsoleName = nm;
    store.SaveSettings(store.Settings);
    store.Log(a, "Sites", store.Settings.CentralOn ? "This server is now a central console" : "Central console switched off");
    return Results.Ok();
});
object AgentView(FleetAgent ag) => new { joined = ag.Joined, connected = ag.Connected, since = ag.ConnectedSince?.ToString("o"), problem = ag.Problem,
    url = store.Settings.CentralUrl, name = store.Settings.CentralName, site = store.Settings.CentralSite, pin = store.Settings.CentralPin,
    centralOn = store.Settings.CentralOn, centralName = store.Settings.ConsoleName ?? Environment.MachineName };
app.MapGet("/api/central", (HttpContext c, FleetAgent ag) => Who(c) is { Level: >= 2 } ? Results.Ok(AgentView(ag)) : Deny(Who(c)));
app.MapPost("/api/central/join", async (HttpContext c, JsonElement b, FleetAgent ag) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    try { await ag.Join(Str(b, "url") ?? "", Str(b, "code") ?? "", Clean(Str(b, "site"), 60), a); await Task.Delay(1500); return Results.Ok(AgentView(ag)); }
    catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/central/leave", (HttpContext c, FleetAgent ag) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    ag.Leave(a); return Results.Ok(AgentView(ag));
});

// 0.9 annotation and whiteboard: console users and paired panels draw as hosts, visitors with the room code.
app.Map("/ws/ink", async (HttpContext c, Ink ink, Room room) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    var q = c.Request.Query; bool host;
    var pk = q["k"].ToString();
    var panel = pk.Length > 0 ? store.Panels.FirstOrDefault(p => p.KeyHash == Panels.Hash(pk)) : null;
    if (panel != null || Who(c) is { Level: >= 1 }) host = true;
    else
    {
        if (q["code"].ToString().Length == 0) { using var w1 = await c.WebSockets.AcceptWebSocketAsync(); await new Room.Peer { Ws = w1 }.Post(new { type = "denied", reason = "" }); return; }
        if (room.CheckCode(q["code"].ToString(), Ip(c)) is string bad)
        { using var w0 = await c.WebSockets.AcceptWebSocketAsync(); await new Room.Peer { Ws = w0 }.Post(new { type = "denied", reason = bad }); return; }
        host = false;
    }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await ink.Serve(ws, panel != null ? panel.Name : (Who(c)?.Name ?? q["name"].ToString()), host, c.RequestAborted);
});
app.MapGet("/ink/snap", async (HttpContext c, Ink ink, string? t, int? w) =>
{
    if (ink.SnapTicketOk(t) == null) return Results.NotFound();
    c.Response.Headers.CacheControl = "no-store";
    var b = await link.Snapshot(Math.Clamp(w ?? 1280, 320, 1920), null, noInk: true);
    return b == null || b.Length == 0 ? Results.NoContent() : Results.File(b, "image/jpeg");
});
app.MapGet("/saved/{token}/{name}", (string token, string name, Ink ink) => ink.SavedFile(token, name) is string p
    ? Results.File(p, name.EndsWith(".pdf") ? "application/pdf" : "image/jpeg", name) : Results.NotFound());
app.MapGet("/draw", () => Results.File(Path.Combine(consoleDir, "draw.html"), "text/html"));
// 13 Dec 2026, Sign Pro 3: the phone page for managers (add to the home screen).
app.MapGet("/m", () => Results.File(Path.Combine(consoleDir, "m.html"), "text/html"));

// 0.9 bring your own meeting: the room media window (local, room token) and the laptop (room code).
app.Map("/ws/byom", async (HttpContext c, Byom byom) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    var q = c.Request.Query;
    if (q["role"] == "room")
    {
        if (!RoomTokenOk(q["t"]) || !System.Net.IPAddress.IsLoopback(c.Connection.RemoteIpAddress ?? System.Net.IPAddress.None)) { c.Response.StatusCode = 404; return; }
        using var rws = await c.WebSockets.AcceptWebSocketAsync();
        await byom.ServeRoom(rws, c.RequestAborted);
        return;
    }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await byom.ServeLaptop(ws, q["code"].ToString(), q["name"].ToString(), Ip(c), c.RequestAborted);
});
app.MapPut("/api/room/byom", async (HttpContext c, JsonElement b, Byom byom) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Settings;
    if (b.TryGetProperty("on", out var on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False) s.ByomOn = on.GetBoolean();
    if (Str(b, "camera") is string cam) s.ByomCamera = Clean(cam, 200);
    if (Str(b, "mic") is string mic) s.ByomMic = Clean(mic, 200);
    if (Str(b, "speaker") is string sp) s.ByomSpeaker = Clean(sp, 200);
    store.SaveSettings(s);
    store.Log(a, "Room", s.ByomOn ? $"Bring your own meeting on (camera {(s.ByomCamera.Length > 0 ? s.ByomCamera : "default")}, microphone {(s.ByomMic.Length > 0 ? s.ByomMic : "default")}, speaker {(s.ByomSpeaker.Length > 0 ? s.ByomSpeaker : "default")})" : "Bring your own meeting off");
    await byom.SettingsChanged();
    return Results.Ok(byom.View());
});
app.MapPost("/api/room/byom/disconnect", async (HttpContext c, Byom byom) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    await byom.Disconnect("The host disconnected the room's camera and microphone.");
    store.Log(a, "Room", "Disconnected the laptop from the room's camera and microphone");
    return Results.Ok(byom.View());
});
app.MapGet("/connect", (HttpContext c) => !c.Request.IsHttps && Room.HttpsPort > 0 && !System.Net.IPAddress.IsLoopback(c.Connection.LocalIpAddress ?? System.Net.IPAddress.Loopback)
    ? Results.Redirect($"https://{c.Request.Host.Host}:{Room.HttpsPort}/connect{c.Request.QueryString}")
    : Results.File(Path.Combine(consoleDir, "connect.html"), "text/html"));
app.Map("/ws/share", async (HttpContext c) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    var q = c.Request.Query;
    // 10 Dec 2026: wireless share is part of Meet Pro and an add-on to Wall Pro.
    if (q["role"] != "recv" && Licence.Instance?.ShareOn() == false) { c.Response.StatusCode = 403; await c.Response.WriteAsync(Licence.Instance?.ShareOffText() ?? Licence.ShareOffMessage); return; }
    if (q["role"] == "recv")
    {
        if (!RoomTokenOk(q["t"])) { c.Response.StatusCode = 404; return; }
        using var rws = await c.WebSockets.AcceptWebSocketAsync();
        await room.ServeReceiver(rws, int.TryParse(q["slot"], out var sl) ? sl : 0, c.RequestAborted);
        return;
    }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await room.ServeSender(ws, q["code"].ToString(), q["name"].ToString(), Ip(c), c.RequestAborted);
});
// Browsers share screens only from secure pages, so the plain address sends visitors to the HTTPS one.
app.MapGet("/share", (HttpContext c) => !c.Request.IsHttps && Room.HttpsPort > 0 && !System.Net.IPAddress.IsLoopback(c.Connection.LocalIpAddress ?? System.Net.IPAddress.Loopback)
    ? Results.Redirect($"https://{c.Request.Host.Host}:{Room.HttpsPort}/share{c.Request.QueryString}")
    : Results.File(Path.Combine(consoleDir, "share.html"), "text/html"));
app.MapGet("/room", () => Results.File(Path.Combine(consoleDir, "room.html"), "text/html"));

app.MapQueue(consoleDir, Who, store, licence);   // 25 Dec 2026: Hipersign Queue Pro

// ---------- 0.9 touch panels and room controls ----------
app.MapGet("/panel", (HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Results.File(Path.Combine(consoleDir, "panel.html"), "text/html"); });
app.MapPost("/panel/pair", (HttpContext c, Panels panels) =>
{
    var r = panels.Start(Ip(c));
    return r == null ? Results.StatusCode(429) : Results.Ok(new { id = r.Value.id, code = r.Value.code });
});
app.MapGet("/panel/pair/{id}", (HttpContext c, string id, Panels panels) => { c.Response.Headers.CacheControl = "no-store"; return panels.Poll(id) is object o ? Results.Ok(o) : Results.NotFound(); });
app.MapGet("/api/panels", (HttpContext c) => Who(c) is { Level: >= 2 }
    ? Results.Ok(store.Panels.Select(p => new { p.Id, p.Name, p.Ip, p.Mode, p.Space, p.App, p.Device, p.Os, p.Led, p.LedDriver, p.Orient, p.Display, p.IdleMin, p.SplitSide, p.SplitPct, created = p.Created.ToString("o"), lastSeen = p.LastSeen?.ToString("o") }))
    : Deny(Who(c)));
app.MapPost("/api/panels", (HttpContext c, JsonElement b, Panels panels) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var name = Clean(Str(b, "name"), 60); if (name.Length == 0) name = "Touch panel " + (store.Panels.Count + 1);
    var p = panels.Approve(Str(b, "code") ?? "", name, a);
    // 1.9: a door panel may belong to a bookable space instead of this controller's room.
    var space = Str(b, "space") is { Length: > 0 } spid && store.Spaces.Any(x => x.Id == spid) ? spid : null;
    if (Str(b, "space") is { Length: > 0 } && space == null) return Bad("That room no longer exists.");
    if (p != null && (Str(b, "mode") == "door" || space != null)) { p.Mode = "door"; p.Space = space; store.SavePanel(p); }
    return p == null ? Bad("No panel is showing that code. Open /panel on the tablet and type the six digits it shows.") : Results.Ok(new { p.Id, p.Name });
});
app.MapPut("/api/panels/{id}", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var p = store.Panels.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    var name = Clean(Str(b, "name"), 60); if (name.Length == 0) return Bad("Name the panel.");
    p.Name = name; if (Str(b, "mode") is "door" or "table") p.Mode = Str(b, "mode")!;
    if (b.TryGetProperty("space", out var spv))
    {
        var sid = spv.ValueKind == JsonValueKind.String ? spv.GetString() : null;
        if (!string.IsNullOrEmpty(sid) && store.Spaces.All(x => x.Id != sid)) return Bad("That room no longer exists.");
        p.Space = string.IsNullOrEmpty(sid) ? null : sid; if (p.Space != null) p.Mode = "door";
    }
    if (Str(b, "display") is string pd) p.Display = pd is "booking" or "idle" or "split" ? pd : "booking";
    if (Str(b, "splitSide") is string ps0) p.SplitSide = ps0 == "end" ? "end" : "start";
    if (b.TryGetProperty("splitPct", out var spp) && spp.TryGetInt32(out var sppi)) p.SplitPct = Math.Clamp(sppi, 30, 80);
    if (b.TryGetProperty("idleMin", out var pim) && pim.TryGetInt32(out var pimi)) p.IdleMin = Math.Clamp(pimi, 1, 60);
    if (Str(b, "orient") is string po) p.Orient = po is "auto" or "landscape" or "portrait" or "landscape-180" or "portrait-180" ? po : "auto";
    if (Str(b, "ledDriver") is string ld) p.LedDriver = ld == "auto" || ld == "none" || ld.StartsWith("sysfs:") || ld.StartsWith("intent:") ? Clean(ld, 200) : "auto";
    store.SavePanel(p); return Results.Ok();
});
app.MapDelete("/api/panels/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var p = store.Panels.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    store.DeletePanel(id); store.Log(a, "Room", $"Removed touch panel {p.Name}"); return Results.Ok();
});
app.MapPost("/api/panel/pin", (HttpContext c, JsonElement b, Panels panels) =>
{
    var a = Who(c); if (a is not { IsPanel: true }) return Deny(a);
    return panels.CheckPin(a.Id, Str(b, "pin") ?? "") ? Results.Ok(new { ok = true }) : Bad("Wrong PIN.");
});
app.MapGet("/api/panel/me", (HttpContext c) => Who(c) is { IsPanel: true } a && store.Panels.FirstOrDefault(x => x.Id == a.Id[6..]) is Panel p ? Results.Ok(new { id = p.Id, name = p.Name, mode = p.Mode }) : Deny(Who(c)));
app.MapDelete("/api/panel/me", (HttpContext c) =>
{
    var a = Who(c); if (a is not { IsPanel: true }) return Deny(a);
    store.DeletePanel(a.Id[6..]); store.Log(a, "Room", "Touch panel unpaired itself"); return Results.Ok();
});

// ---------- 0.9 room booking ----------
object CalView() { var s = store.Settings; return new { source = s.CalSource, msTenant = s.CalMsTenant, msClient = s.CalMsClient, msSecretSet = !string.IsNullOrEmpty(s.CalMsSecret),
    mailbox = s.CalMailbox, googleKeySet = !string.IsNullOrEmpty(s.CalGoogleKey), googleId = s.CalGoogleId, googleUser = s.CalGoogleUser, icsSet = !string.IsNullOrEmpty(s.CalIcsUrl),
    showTitles = s.CalShowTitles, allowBook = s.CalAllowBook, checkInMin = s.CalCheckInMin, autoStart = s.CalAutoStart, autoEnd = s.CalAutoEnd }; }
app.MapGet("/api/room/calendar", (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(CalView()) : Deny(Who(c)));
app.MapPut("/api/room/calendar", async (HttpContext c, JsonElement b, Booking booking) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    bool Bo(string n, bool d) => b.TryGetProperty(n, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : d;
    if (Str(b, "source") is string src) s.CalSource = src is "none" or "local" or "ms365" or "google" or "ics" ? src : "none";
    if (Str(b, "msTenant") is string t) s.CalMsTenant = Clean(t, 100);
    if (Str(b, "msClient") is string ci) s.CalMsClient = Clean(ci, 100);
    if (Str(b, "msSecret") is string se && se.Length > 0) s.CalMsSecret = Secrets.Protect(se.Trim());
    if (Str(b, "mailbox") is string mb) s.CalMailbox = Clean(mb, 200);
    if (Str(b, "googleKey") is string gk && gk.Length > 0)
    {
        try { var k = JsonDocument.Parse(gk).RootElement; if (!k.TryGetProperty("private_key", out _) || !k.TryGetProperty("client_email", out _)) return Bad("That is not a service account key: it has no private_key or client_email."); }
        catch { return Bad("Paste the whole service account key file (JSON)."); }
        s.CalGoogleKey = Secrets.Protect(gk.Trim());
    }
    if (Str(b, "googleId") is string gi) s.CalGoogleId = Clean(gi, 300);
    if (Str(b, "googleUser") is string gu) s.CalGoogleUser = Clean(gu, 200);
    if (Str(b, "ics") is string ics && ics.Length > 0) s.CalIcsUrl = Secrets.Protect(ics.Trim());
    s.CalShowTitles = Bo("showTitles", s.CalShowTitles); s.CalAllowBook = Bo("allowBook", s.CalAllowBook);
    s.CalAutoStart = Bo("autoStart", s.CalAutoStart); s.CalAutoEnd = Bo("autoEnd", s.CalAutoEnd);
    if (b.TryGetProperty("checkInMin", out var cm) && cm.ValueKind == JsonValueKind.Number) s.CalCheckInMin = Math.Clamp(cm.GetInt32(), 0, 60);
    store.SaveSettings(s); booking.Reset();
    store.Log(a, "Room", $"Room booking: {s.CalSource switch { "local" => "Wall Pro calendar", "ms365" => "Microsoft 365 " + s.CalMailbox, "google" => "Google " + s.CalGoogleId, "ics" => "published calendar link", _ => "off" }}");
    await booking.Refresh();
    return Results.Ok(new { settings = CalView(), status = booking.View(true) });
});
app.MapPost("/api/room/calendar/test", async (HttpContext c, Booking booking) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    await booking.Refresh();
    return Results.Ok(new { ok = booking.Error == null, error = booking.Error, count = booking.Meetings.Count, status = booking.View(true) });
});
async Task<IResult> Cal(HttpContext c, Func<Actor, Task> f)
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    try { await f(a); return Results.Ok(RoomView(true, a.Level >= 2)); }
    catch (CalendarException e) { return Bad(e.Message); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Bad("The calendar service cannot be reached: " + e.Message); }
}
int Mins(JsonElement b, int d) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty("minutes", out var m) && m.ValueKind == JsonValueKind.Number ? m.GetInt32() : d;
app.MapPost("/api/room/book", (HttpContext c, JsonElement b, Booking bk) => Cal(c, a => bk.BookNow(Mins(b, 30), Str(b, "title"), a)));
app.MapPost("/api/room/extend", (HttpContext c, JsonElement b, Booking bk) => Cal(c, a => bk.Extend(Mins(b, 15), a)));
app.MapPost("/api/room/checkin", (HttpContext c, Booking bk) => Cal(c, a => bk.CheckInFresh(a)));
app.MapPost("/api/room/release", (HttpContext c, Booking bk) => Cal(c, a => bk.EndEarly(a)));

// ---------- 1.9 RoomBook: bookable spaces and their door panels ----------
var roombookApk = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "android", "HipersignRoomBook.apk"));
string CleanEquip(string e) => e is "screen" or "video" or "whiteboard" or "phone" or "projector" or "accessible" or "ac" ? e : "";
object BookAccounts() { var s = store.Settings; return new { msTenant = s.BookMsTenant, msClient = s.BookMsClient, msSecretSet = !string.IsNullOrEmpty(s.BookMsSecret),
    googleKeySet = !string.IsNullOrEmpty(s.BookGoogleKey), googleUser = s.BookGoogleUser,
    roomMs = !string.IsNullOrEmpty(s.CalMsClient), roomGoogle = !string.IsNullOrEmpty(s.CalGoogleKey), color = s.BookColor, lengths = s.BookLengths, panelPin = s.PanelPinHash.Length > 0 }; }
app.MapGet("/api/spaces", (HttpContext c, Spaces spaces, Licence lic) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var d = lic.Doors();
    return Results.Ok(new { spaces = spaces.List(true), accounts = a.Level >= 3 ? BookAccounts() : null,
        licence = new { ok = d.Ok, allowed = d.Allowed == int.MaxValue ? -1 : d.Allowed, message = d.Message, used = store.Panels.Count(p => !string.IsNullOrEmpty(p.Space) && !p.Sim) },
        app = RoomBookApp() });
});
IResult? ReadSpace(JsonElement b, Space sp)
{
    bool Bo(string n, bool d) => b.TryGetProperty(n, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : d;
    if (Str(b, "name") is string n) sp.Name = Clean(n, 60);
    if (sp.Name.Length == 0) return Bad("Name the room.");
    if (store.Spaces.Any(x => x.Id != sp.Id && string.Equals(x.Name, sp.Name, StringComparison.OrdinalIgnoreCase) && x.Site == (Str(b, "site") ?? sp.Site))) return Bad("Another room on this site has that name.");
    if (Str(b, "site") is string si) sp.Site = Clean(si, 60);
    if (Str(b, "floor") is string fl) sp.Floor = Clean(fl, 30);
    if (b.TryGetProperty("capacity", out var cp) && cp.ValueKind == JsonValueKind.Number) sp.Capacity = Math.Clamp(cp.GetInt32(), 0, 2000);
    if (b.TryGetProperty("equipment", out var eq) && eq.ValueKind == JsonValueKind.Array)
        sp.Equipment = eq.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => CleanEquip(x.GetString()!)).Where(x => x.Length > 0).Distinct().ToList();
    if (Str(b, "source") is string src) sp.Source = src is "none" or "local" or "ms365" or "google" or "ics" ? src : "local";
    if (Str(b, "mailbox") is string mb) sp.Mailbox = Clean(mb, 200);
    if (Str(b, "googleId") is string gi) sp.GoogleId = Clean(gi, 300);
    if (Str(b, "ics") is string ics && ics.Length > 0) sp.IcsUrl = Secrets.Protect(ics.Trim());
    if (sp.Source == "ms365" && !sp.Mailbox.Contains('@')) return Bad("Type the room's Microsoft 365 mailbox address (room@company.com).");
    if (sp.Source == "google" && sp.GoogleId.Length == 0) return Bad("Type the room's Google calendar ID.");
    if (sp.Source == "ics" && string.IsNullOrEmpty(sp.IcsUrl)) return Bad("Paste the room's published calendar (ICS) address.");
    sp.ShowTitles = Bo("showTitles", sp.ShowTitles); sp.AllowBook = Bo("allowBook", sp.AllowBook);
    if (b.TryGetProperty("checkInMin", out var cm) && cm.ValueKind == JsonValueKind.Number) sp.CheckInMin = Math.Clamp(cm.GetInt32(), 0, 60);
    return null;
}
app.MapPost("/api/spaces", async (HttpContext c, JsonElement b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (store.Spaces.Count >= 2000) return Bad("At most 2000 rooms per server.");
    var sp = new Space { Id = Store.NewId("sp") };
    if (ReadSpace(b, sp) is IResult err) return err;
    store.SaveSpace(sp); store.Log(a, "Booking", $"Added bookable room {sp.Name}");
    if (spaces.Of(sp.Id) is Booking bk) await bk.Refresh();
    return Results.Ok(spaces.Card(sp, true));
});
app.MapPut("/api/spaces/{id}", async (HttpContext c, string id, JsonElement b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var sp = store.Spaces.FirstOrDefault(x => x.Id == id); if (sp == null) return Results.NotFound();
    var copy = JsonSerializer.Deserialize<Space>(JsonSerializer.Serialize(sp, Json.Opts), Json.Opts)!;
    if (ReadSpace(b, copy) is IResult err) return err;
    store.SaveSpace(copy); spaces.Reset(id); store.Log(a, "Booking", $"Changed bookable room {copy.Name}");
    if (spaces.Of(id) is Booking bk) await bk.Refresh();
    return Results.Ok(spaces.Card(copy, true));
});
app.MapDelete("/api/spaces/{id}", (HttpContext c, string id, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var sp = store.Spaces.FirstOrDefault(x => x.Id == id); if (sp == null) return Results.NotFound();
    foreach (var p in store.Panels.Where(p => p.Space == id).ToList()) store.DeletePanel(p.Id);
    store.DeleteSpace(id); spaces.Forget(id); store.Log(a, "Booking", $"Removed bookable room {sp.Name} and its door panels");
    return Results.Ok();
});
// 22 Dec 2026: book a free time in a room on the Wall Pro calendar from the console (drag across the day view).
app.MapPost("/api/spaces/{id}/bookings", async (HttpContext c, string id, JsonElement b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var sp = store.Spaces.FirstOrDefault(x => x.Id == id); if (sp == null) return Results.NotFound();
    if (sp.Source != "local") return Bad($"{sp.Name} uses {(sp.Source == "ms365" ? "Microsoft 365" : sp.Source == "google" ? "Google" : "another")} calendar: book it there.");
    var U0 = System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal;
    if (!DateTime.TryParse(Str(b, "start"), null, U0, out var st) || !DateTime.TryParse(Str(b, "end"), null, U0, out var en)) return Bad("Give a start and an end.");
    DateTime R5(DateTime t) => new(t.Ticks - t.Ticks % TimeSpan.FromMinutes(5).Ticks, DateTimeKind.Utc);
    st = R5(st); en = R5(en); if (en - st < TimeSpan.FromMinutes(5) || en - st > TimeSpan.FromHours(12)) return Bad("A booking is 5 minutes to 12 hours.");
    if (en <= DateTime.UtcNow) return Bad("That time has already passed.");
    var clash = store.Bookings.FirstOrDefault(x => x.Space == id && x.Start < en && x.End > st);
    if (clash != null) return Bad($"{sp.Name} is booked then ({clash.Title}, {clash.Start.ToLocalTime():HH:mm}–{clash.End.ToLocalTime():HH:mm}).");
    var bk = new LocalBooking { Id = Store.NewId("bk"), Title = Clean(Str(b, "title") ?? "", 80) is { Length: > 0 } t ? t : "Booked", Organizer = a.Name, Start = st, End = en, Space = id };
    store.SaveBooking(bk); var bo = spaces.Of(id); if (bo != null) await bo.Refresh();
    store.Log(a, "Booking", $"Booked {sp.Name} {bk.Start.ToLocalTime():HH:mm}–{bk.End.ToLocalTime():HH:mm}: {bk.Title}");
    return Results.Ok(new { id = bk.Id });
});
app.MapDelete("/api/spaces/{id}/bookings/{bid}", async (HttpContext c, string id, string bid, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var bk = store.Bookings.FirstOrDefault(x => x.Id == bid && x.Space == id); if (bk == null) return Bad("Only bookings on the Wall Pro calendar can be removed here.");
    store.DeleteBooking(bid); var bo = spaces.Of(id); if (bo != null) await bo.Refresh();
    store.Log(a, "Booking", $"Removed the booking \"{bk.Title}\""); return Results.Ok();
});
// 22 Dec 2026: move a booking Wall Pro keeps itself (rooms on the Wall Pro calendar) to another time and/or room, for
// drag and drop on the day view. Meetings from Microsoft 365 or Google are moved by their organiser in Outlook or Google
// (moving them here would change other people's invitations), so they are refused.
app.MapPost("/api/spaces/{id}/bookings/{bid}/move", async (HttpContext c, string id, string bid, JsonElement b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var bk = store.Bookings.FirstOrDefault(x => x.Id == bid && x.Space == id);
    if (bk == null) return Bad("Only bookings on the Wall Pro calendar can be moved here. Move Outlook and Google meetings in Outlook or Google.");
    var to = Str(b, "space") is { Length: > 0 } ts ? ts : id;
    var tsp = store.Spaces.FirstOrDefault(x => x.Id == to); if (tsp == null) return Bad("That room no longer exists.");
    if (tsp.Source != "local") return Bad($"{tsp.Name} uses {(tsp.Source == "ms365" ? "Microsoft 365" : tsp.Source == "google" ? "Google" : "another")} calendar: book it there.");
    var len = bk.End - bk.Start; var start = bk.Start;
    if (Str(b, "start") is string st0 && DateTime.TryParse(st0, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var st1)) start = st1;
    start = new DateTime(start.Ticks - start.Ticks % TimeSpan.FromMinutes(5).Ticks, DateTimeKind.Utc);
    if (start + len <= DateTime.UtcNow) return Bad("That time has already passed.");
    var clash = store.Bookings.FirstOrDefault(x => x.Id != bk.Id && x.Space == to && x.Start < start + len && x.End > start);
    if (clash != null) return Bad($"{tsp.Name} is booked then ({clash.Title}, {clash.Start.ToLocalTime():HH:mm}–{clash.End.ToLocalTime():HH:mm}).");
    var from = bk.Space; var was = (bk.Start, bk.Space);
    bk.Start = start; bk.End = start + len; bk.Space = to; store.SaveBooking(bk);
    foreach (var sid in new[] { from, to }.Distinct()) { var bo = spaces.Of(sid); if (bo != null) await bo.Refresh(); }
    store.Log(a, "Booking", $"Moved the booking \"{bk.Title}\" to {tsp.Name} at {bk.Start.ToLocalTime():HH:mm}");
    return Results.Ok(new { id = bk.Id, space = to, start = bk.Start.ToString("o"), end = bk.End.ToString("o") });
});
app.MapPost("/api/spaces/{id}/test", async (HttpContext c, string id, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var bk = spaces.Of(id); if (bk == null) return Results.NotFound();
    await bk.Refresh();
    return Results.Ok(new { ok = bk.Error == null, error = bk.Error, count = bk.Meetings.Count });
});
app.MapPut("/api/spaces-accounts", (HttpContext c, JsonElement b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    if (Str(b, "msTenant") is string t) s.BookMsTenant = Clean(t, 100);
    if (Str(b, "msClient") is string ci) s.BookMsClient = Clean(ci, 100);
    if (Str(b, "msSecret") is string se && se.Length > 0) s.BookMsSecret = Secrets.Protect(se.Trim());
    if (Str(b, "googleKey") is string gk && gk.Length > 0)
    {
        try { var k = JsonDocument.Parse(gk).RootElement; if (!k.TryGetProperty("private_key", out _) || !k.TryGetProperty("client_email", out _)) return Bad("That is not a service account key: it has no private_key or client_email."); }
        catch { return Bad("Paste the whole service account key file (JSON)."); }
        s.BookGoogleKey = Secrets.Protect(gk.Trim());
    }
    if (Str(b, "googleUser") is string gu) s.BookGoogleUser = Clean(gu, 200);
    if (b.TryGetProperty("clearMs", out var cms) && cms.ValueKind == JsonValueKind.True) { s.BookMsTenant = s.BookMsClient = ""; s.BookMsSecret = null; }
    if (b.TryGetProperty("clearGoogle", out var cg) && cg.ValueKind == JsonValueKind.True) { s.BookGoogleKey = null; s.BookGoogleUser = ""; }
    if (Str(b, "color") is string col) s.BookColor = System.Text.RegularExpressions.Regex.IsMatch(col, "^#[0-9a-fA-F]{6}$") ? col : "";
    if (b.TryGetProperty("lengths", out var ls) && ls.ValueKind == JsonValueKind.Array)
    {
        var l = ls.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number).Select(x => Math.Clamp(x.GetInt32(), 5, 240)).Distinct().OrderBy(x => x).Take(4).ToList();
        if (l.Count > 0) s.BookLengths = l;
    }
    // 27 Dec 2026: the panels' settings PIN (the same one Meet Pro sets), so a Book Pro server can set it too.
    if (b.TryGetProperty("panelPin", out var bpp) && bpp.ValueKind == JsonValueKind.String && (bpp.GetString() ?? "").Length > 0)
    {
        var pin = new string((bpp.GetString() ?? "").Where(char.IsDigit).ToArray());
        if (pin.Length is < 4) return Bad("Use a PIN of 4 to 8 digits.");
        s.PanelPinHash = Panels.Hash("pin:" + pin[..Math.Min(8, pin.Length)]);
    }
    if (b.TryGetProperty("clearPin", out var cpn) && cpn.ValueKind == JsonValueKind.True) s.PanelPinHash = "";
    store.SaveSettings(s); spaces.ResetAll(); store.Log(a, "Booking", "Changed Book Pro calendar accounts and door panel options");
    // 27 Dec 2026: read every room's calendar again now, so the door panels don't show "free all day" until the next refresh.
    _ = Task.Run(async () => { foreach (var sp0 in store.Spaces.ToList()) if (spaces.Of(sp0.Id) is Booking bo0) try { await bo0.Refresh(); } catch { } });
    return Results.Ok(BookAccounts());
});

// The RoomBook Panel Android app ({app}\android\HipersignRoomBook.apk), with its version beside it for the app's own updates.
object RoomBookApp()
{
    int code = 0; string? name = null;
    try { var j = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(roombookApk, ".json"))).RootElement; code = j.GetProperty("versionCode").GetInt32(); name = j.GetProperty("versionName").GetString(); } catch { }
    return new { available = File.Exists(roombookApk), versionCode = code, versionName = name, size = File.Exists(roombookApk) ? new FileInfo(roombookApk).Length : 0 };
}
app.MapGet("/app/roombook-panel.apk", () => File.Exists(roombookApk) ? Results.File(roombookApk, "application/vnd.android.package-archive", "HipersignBookPro.apk") : Results.NotFound("Book Pro Panel is not installed with this server."));
app.MapGet("/app/roombook-panel/info", () => Results.Ok(RoomBookApp()));
// 12 Dec 2026: the Sign Pro player page (any browser; also inside the Hipersign player apps).
// 24 Dec 2026: the Sign Pro user guide (console/guide/), open without signing in. The console's catch-all route would
// otherwise answer /guide/ with the console itself.
app.MapGet("/guide", (HttpContext c) => { if (!c.Request.Path.Value!.EndsWith('/')) return Results.Redirect("/guide/", permanent: true); c.Response.Headers.CacheControl = "no-cache"; var f = Path.Combine(consoleDir, "guide", "index.html"); return File.Exists(f) ? Results.File(f, "text/html; charset=utf-8") : Results.NotFound(); });
app.MapGet("/signage", (HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Results.File(Path.Combine(consoleDir, "signage.html"), "text/html"); });
app.MapGet("/door", (HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Results.File(Path.Combine(consoleDir, "door.html"), "text/html"); });

// Door panels: everything goes through the panel's own key (X-Panel-Key) and acts on its own room only.
(Panel? p, Booking? bk) DoorOf(HttpContext c, Spaces spaces)
{
    var a = Who(c); if (a is not { IsPanel: true }) return (null, null);
    var p = store.Panels.FirstOrDefault(x => "panel:" + x.Id == a.Id); if (p == null) return (null, null);
    return (p, spaces.Of(p.Space));
}
// 10 Dec 2026 (notes 14, 15): what a door panel plays besides the booking view.
string DoorTok() { if (store.Settings.DoorToken.Length == 0) { store.Settings.DoorToken = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)); store.SaveSettings(store.Settings); } return store.Settings.DoorToken; }
object? DoorSign(Panel p) => p.Display == "booking" || store.Settings.DoorSignItems.Count == 0 ? null : new
{
    mode = p.Display, idleMin = p.IdleMin, side = p.SplitSide, pct = p.SplitPct,
    items = store.Settings.DoorSignItems.Select(i =>
    {
        var src = i.Kind == "source" ? store.Sources.FirstOrDefault(x => x.Id == i.Src) : null;
        if (i.Kind == "source" && src == null) return null;
        return new { i.Id, i.Kind, i.Secs, i.Title, i.Text, i.Url, media = src == null ? null : $"/door/media/{src.Id}?k={DoorTok()}", video = src?.Type == SourceTypes.Media };
    }).Where(x => x != null && x.Kind != "info"),
};
// 10 Dec 2026: the Media library page shows each picture and video itself (signed-in users).
app.MapGet("/api/media/{id}/file", (HttpContext c, string id) =>
{
    var a = Who(c); if (a == null) return Deny(null);
    var src = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document);
    if (src == null || !a.CanSource(id)) return Results.NotFound();
    var path = Path.Combine(store.MediaDir, Path.GetFileName(src.Addr)); if (!File.Exists(path)) return Results.NotFound();
    var ext = Path.GetExtension(path).ToLowerInvariant();
    var type = ext switch { ".mp4" or ".m4v" => "video/mp4", ".webm" => "video/webm", ".mov" => "video/quicktime", ".png" => "image/png", ".gif" => "image/gif", ".bmp" => "image/bmp", ".jpg" or ".jpeg" => "image/jpeg", ".pdf" => "application/pdf", _ => "application/octet-stream" };
    c.Response.Headers.CacheControl = "private, max-age=3600";
    return Results.File(path, type, enableRangeProcessing: true);
});
app.MapGet("/door/media/{id}", (HttpContext c, string id, string? k) =>
{
    if (k == null || store.Settings.DoorToken.Length == 0 || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(k), Encoding.UTF8.GetBytes(store.Settings.DoorToken))) return Results.NotFound();
    var src = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Image or SourceTypes.Media);
    if (src == null) return Results.NotFound();
    var path = Path.Combine(store.MediaDir, Path.GetFileName(src.Addr)); if (!File.Exists(path)) return Results.NotFound();
    var ext = Path.GetExtension(path).ToLowerInvariant();
    var type = ext switch { ".mp4" or ".m4v" => "video/mp4", ".webm" => "video/webm", ".mov" => "video/quicktime", ".png" => "image/png", ".gif" => "image/gif", ".bmp" => "image/bmp", ".jpg" or ".jpeg" => "image/jpeg", _ => "application/octet-stream" };
    c.Response.Headers.CacheControl = "public, max-age=86400";
    return Results.File(path, type, enableRangeProcessing: true);
});
// 10 Dec 2026: Book Pro reports, from the event log: per room, how often it was booked at the door, checked in,
// extended, ended early and given back because nobody checked in, over the last N days.
app.MapGet("/api/booking/report", (HttpContext c, int? days) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    var d = Math.Clamp(days ?? 30, 1, 365); var since = DateTime.UtcNow.AddDays(-d);
    var names = store.Spaces.Select(x => x.Name).ToList(); var own = store.Settings.RoomName;
    var rows = new Dictionary<string, int[]>();   // booked, checked in, extended, ended early, released
    var perDay = new SortedDictionary<string, int>();
    foreach (var l in store.Logs(null, "Booking", 5000).Concat(store.Logs(null, "Room", 5000)))
    {
        if (!DateTime.TryParse(l.T, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) || t < since) continue;
        var ev = l.Ev; string room;
        if (l.Cat == "Room") room = own; else { var i = ev.IndexOf(": "); if (i <= 0) continue; room = ev[..i]; ev = ev[(i + 2)..]; }
        var k = ev.StartsWith("Booked the room now") ? 0 : ev.StartsWith("Checked in") ? 1 : ev.StartsWith("Extended") ? 2 : ev.StartsWith("Ended") && ev.Contains("early") ? 3 : ev.StartsWith("Nobody checked in") ? 4 : -1;
        if (k < 0) continue;
        if (!rows.TryGetValue(room, out var r)) rows[room] = r = new int[5];
        r[k]++;
        if (k == 0) { var day = t.ToLocalTime().ToString("yyyy-MM-dd"); perDay[day] = perDay.GetValueOrDefault(day) + 1; }
    }
    foreach (var n in names) rows.TryAdd(n, new int[5]);
    return Results.Ok(new { days = d, rooms = rows.OrderBy(x => x.Key).Select(x => new { room = x.Key, booked = x.Value[0], checkedIn = x.Value[1], extended = x.Value[2], endedEarly = x.Value[3], released = x.Value[4] }),
        perDay = perDay.Select(x => new { day = x.Key, booked = x.Value }) });
});
app.MapGet("/api/booking/signage", (HttpContext c) => Who(c) is { Level: >= 2 } ? Results.Ok(new { items = store.Settings.DoorSignItems }) : Deny(Who(c)));
app.MapPut("/api/booking/signage", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (!b.TryGetProperty("items", out var its) || its.ValueKind != JsonValueKind.Array) return Bad("No playlist.");
    var list = SignItems(its, out var err); if (err != null) return Bad(err);
    store.Settings.DoorSignItems = list!; DoorTok(); store.SaveSettings(store.Settings);
    store.Log(a, "Booking", $"Door panel signage: {list!.Count} slides");
    store.Touch("spaces");
    return Results.Ok(new { items = store.Settings.DoorSignItems });
});
// 11 Dec 2026: a door panel of another room belongs to Book Pro, the room's own door panel to Meet Pro. Once that
// licence ends, the panel keeps showing the schedule but cannot book.
string? DoorLocked(Panel p, Licence lic) => string.IsNullOrEmpty(p.Space) ? (lic.Locked("rooms") && lic.Locked("booking") ? "Meet Pro" : null) : (lic.Locked("booking") ? "Book Pro" : null);
object DoorState(Panel p, Booking bk, Licence lic, Brand brand)
{
    var sp = string.IsNullOrEmpty(p.Space) ? null : store.Spaces.FirstOrDefault(x => x.Id == p.Space);
    bool licensed = true; string? mark = null;
    if (sp != null)
    {
        var d = lic.Doors();
        var mine = store.Panels.Where(x => !string.IsNullOrEmpty(x.Space) && !x.Sim).OrderBy(x => x.Created).ToList().FindIndex(x => x.Id == p.Id);
        licensed = p.Sim || d.Ok && mine < d.Allowed;   // 24 Dec 2026: virtual door panels (Simulator) use no licence
        if (!licensed) mark = "Unlicensed · Hipersign Book Pro";
    }
    var now = DateTime.UtcNow;
    var free = bk.Current(now) == null ? (bk.Next(now)?.Start - now)?.TotalMinutes ?? 24 * 60 : 0;
    var b = brand.Active;
    return new
    {
        panel = new { p.Id, p.Name, ledDriver = p.LedDriver, orient = p.Orient },
        signage = DoorSign(p),
        room = sp == null ? new { name = store.Settings.RoomName is { Length: > 0 } rn ? rn : "Meeting room", site = "", floor = "", capacity = 0, equipment = new List<string>() }
                          : new { name = sp.Name, site = sp.Site, floor = sp.Floor, capacity = sp.Capacity, equipment = sp.Equipment },
        state = Spaces.State(bk), booking = bk.View(false),
        lengths = store.Settings.BookLengths.Where(m => m <= free).ToList(),
        brand = new { product = b?.Product ?? "Hipersign Book Pro", accent = store.Settings.BookColor is { Length: > 0 } bc ? bc : b?.Accent, logo = b != null && brand.Logo != null },
        lang = store.Settings.Lang, licensed, mark, locked = DoorLocked(p, lic) != null,
        serverTime = now.ToString("o"), tzMinutes = (int)TimeZoneInfo.Local.GetUtcOffset(now).TotalMinutes,
        app = RoomBookApp()
    };
}
app.MapGet("/api/door", (HttpContext c, Spaces spaces, Licence lic, Brand brand) =>
{
    c.Response.Headers.CacheControl = "no-store";
    var (p, bk) = DoorOf(c, spaces); if (p == null) return Results.Unauthorized();
    if (bk == null) return Results.Ok(new { removed = true });
    if (p.LastSeen == null || DateTime.UtcNow - p.LastSeen > TimeSpan.FromSeconds(60)) { p.LastSeen = DateTime.UtcNow; store.SavePanel(p); }
    return Results.Ok(DoorState(p, bk, lic, brand));
});
app.MapPost("/api/door/hello", (HttpContext c, JsonElement b, Spaces spaces) =>
{
    var (p, _) = DoorOf(c, spaces); if (p == null) return Results.Unauthorized();
    p.App = Clean(Str(b, "app"), 40); p.Device = Clean(Str(b, "device"), 80); p.Os = Clean(Str(b, "os"), 40); p.Led = Clean(Str(b, "led"), 60);
    p.LastSeen = DateTime.UtcNow; p.Ip = c.Connection.RemoteIpAddress?.MapToIPv4().ToString(); store.SavePanel(p);
    return Results.Ok(new { ledDriver = p.LedDriver, orient = p.Orient });
});
async Task<IResult> Door(HttpContext c, Spaces spaces, Licence lic, Brand brand, Func<Booking, Actor, Task> f)
{
    var (p, bk) = DoorOf(c, spaces); if (p == null) return Results.Unauthorized();
    if (bk == null) return Bad("This door panel's room was removed.");
    if (DoorLocked(p, lic) is { } lp) return Results.Json(new { error = "Booking from this panel is locked: the licence has ended. Please contact your administrator.", locked = lp }, statusCode: 403);
    try { await f(bk, Who(c)!); return Results.Ok(DoorState(p, bk, lic, brand)); }
    catch (CalendarException e) { return Bad(e.Message); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Bad("The calendar service cannot be reached: " + e.Message); }
}
app.MapPost("/api/door/book", (HttpContext c, JsonElement b, Spaces s, Licence l, Brand br) => Door(c, s, l, br, (bk, a) => bk.BookNow(Mins(b, 30), Str(b, "title"), a)));
app.MapPost("/api/door/extend", (HttpContext c, JsonElement b, Spaces s, Licence l, Brand br) => Door(c, s, l, br, (bk, a) => bk.Extend(Mins(b, 15), a)));
app.MapPost("/api/door/checkin", (HttpContext c, Spaces s, Licence l, Brand br) => Door(c, s, l, br, (bk, a) => bk.CheckInFresh(a)));
app.MapPost("/api/door/end", (HttpContext c, Spaces s, Licence l, Brand br) => Door(c, s, l, br, (bk, a) => bk.EndEarly(a)));
List<RoomButton>? ParseButtons(JsonElement arr, out string? err)
{
    err = null; var list = new List<RoomButton>();
    if (arr.ValueKind != JsonValueKind.Array) { err = "Send a list of buttons."; return null; }
    foreach (var x in arr.EnumerateArray().Take(60))
    {
        var rb = new RoomButton { Id = Str(x, "id") is string i && i.Length is > 0 and < 40 ? i : Store.NewId("rb"),
            Group = Str(x, "group") is "Lights" or "Blinds" or "Display" or "Climate" or "Other" ? Str(x, "group")! : "Other",
            Label = Clean(Str(x, "label"), 40) };
        if (rb.Label.Length == 0) { err = "Every button needs a label."; return null; }
        if (x.TryGetProperty("actions", out var acts) && acts.ValueKind == JsonValueKind.Array)
            foreach (var y in acts.EnumerateArray().Take(12))
            {
                var da = new DeviceAction { Kind = Str(y, "kind") is "tcp" or "udp" or "serial" or "http" or "wol" or "command" ? Str(y, "kind")! : "tcp",
                    Target = Clean(Str(y, "target"), 300), Data = (Str(y, "data") ?? "")[..Math.Min(2000, (Str(y, "data") ?? "").Length)],
                    Method = Str(y, "method") is "POST" or "PUT" ? Str(y, "method")! : "GET",
                    Baud = y.TryGetProperty("baud", out var bd) && bd.ValueKind == JsonValueKind.Number ? Math.Clamp(bd.GetInt32(), 300, 921600) : 9600,
                    DelayMs = y.TryGetProperty("delayMs", out var dm) && dm.ValueKind == JsonValueKind.Number ? Math.Clamp(dm.GetInt32(), 0, 10000) : 0 };
                if (da.Kind != "command" && da.Target.Length == 0) { err = $"\"{rb.Label}\": a step has no address."; return null; }
                rb.Actions.Add(da);
            }
        if (rb.Actions.Count == 0) { err = $"\"{rb.Label}\" does nothing yet: add at least one step."; return null; }
        list.Add(rb);
    }
    return list;
}
app.MapPut("/api/room/buttons", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var list = ParseButtons(b.ValueKind == JsonValueKind.Object && b.TryGetProperty("buttons", out var bb) ? bb : b, out var err);
    if (list == null) return Bad(err!);
    store.Settings.RoomButtons = list; store.SaveSettings(store.Settings);
    store.Log(a, "Room", $"Room control buttons saved ({list.Count})");
    return Results.Ok(RoomView(true, true));
});
app.MapPost("/api/room/buttons/test", async (HttpContext c, JsonElement b, Devices devices) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var list = ParseButtons(JsonDocument.Parse($"[{{\"label\":\"Test\",\"actions\":[{b.GetRawText()}]}}]").RootElement, out var err);
    if (list == null) return Bad(err!);
    try { return Results.Ok(new { result = await devices.Run(list[0].Actions[0], a) }); }
    catch (Exception e) { return Bad(e.Message); }
});
app.MapPost("/api/room/buttons/{id}", async (HttpContext c, string id, Devices devices) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var btn = store.Settings.RoomButtons.FirstOrDefault(x => x.Id == id); if (btn == null) return Results.NotFound();
    var res = await devices.Press(btn, a);
    return Results.Ok(new { ok = !res.Any(r => r.StartsWith("failed")), results = res });
});
// The Hipersign Share Android app, installed with Wall Pro ({app}\android), served to phones from the share page.
var apkPath = app.Configuration["SharePath"] ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "android", "HipersignShare.apk"));
var connectSetup = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "HipersignRoomConnect-Setup.exe"));
app.MapGet("/app/room-connect.exe", () => File.Exists(connectSetup) ? Results.File(connectSetup, "application/octet-stream", "HipersignRoomConnect-Setup.exe") : Results.NotFound());
app.MapGet("/app/room-connect/info", () => Results.Ok(new { available = File.Exists(connectSetup), size = File.Exists(connectSetup) ? new FileInfo(connectSetup).Length : 0 }));
// 12 Dec 2026: the sharing page says when sharing is a trial (no sign-in: the page is for guests).
// 22 Dec 2026: the name on the sharing page follows what the sharing came with: the Wall Pro add-on says Wall Pro,
// Meet Pro (or its trial) says Meet Pro, and a white-label brand shows its own product name.
app.MapGet("/share/info", (HttpContext c) => { c.Response.Headers.CacheControl = "no-store";
    var sh = licence.Share(); var product = brand.Active?.Product is { Length: > 0 } bp ? bp : sh.From == "addon" ? "Hipersign Wall Pro" : "Hipersign Meet Pro";
    return Results.Ok(new { trial = licence.ShareTrialDays(), product, from = sh.From }); });
app.MapGet("/app/info", () => Results.Ok(new { available = File.Exists(apkPath), size = File.Exists(apkPath) ? new FileInfo(apkPath).Length : 0 }));
app.MapGet("/app/hipersign-share.apk", () => File.Exists(apkPath)
    ? Results.File(apkPath, "application/vnd.android.package-archive", "HipersignShare.apk")
    : Results.NotFound());

// ---------- 12 Dec 2026: Hipersign Sign Pro ----------
// Players: no sign-in; each has its own key (pairing), sent as ?k= or the X-Player-Key header.
var ds = app.Services.GetRequiredService<DigitalSignage>();
var feeds = app.Services.GetRequiredService<SignageFeeds>();
(string? value, string? err) DsCounterSet(string name, string? value, string? step) => ds.Counter(name, value, step);
string? PKey(HttpContext c) => c.Request.Headers["X-Player-Key"].FirstOrDefault() ?? c.Request.Query["k"].FirstOrDefault();
app.MapPost("/signage/api/pair", (HttpContext c) =>
{
    var r = ds.PairStart(c.Connection.RemoteIpAddress?.ToString() ?? "");
    return r is { } x ? Results.Ok(new { x.id, x.code }) : Results.Json(new { error = "Too many screens are waiting to be paired. Try again in a few minutes." }, statusCode: 429);
});
app.MapGet("/signage/api/pair/{id}", (HttpContext c, string id) => { c.Response.Headers.CacheControl = "no-store"; return ds.PairPoll(id) is { } r ? Results.Ok(r) : Results.NotFound(); });
app.MapGet("/signage/api/bundle", (HttpContext c) =>
{
    var k = PKey(c); var p = ds.ByKey(k); if (p == null) return Results.Json(new { error = "This screen is not paired (or was removed)." }, statusCode: 401);
    c.Response.Headers.CacheControl = "no-store";
    return Results.Json(ds.Bundle(p, k!), Json.Opts);
});
// Checked every 5 s, so an alert or a change reaches the screens within seconds (the full report is every 30 s).
// 12 Dec 2026: what widgets fetch through the controller (a paired screen, or a signed-in console for the preview).
bool FeedOk(HttpContext c) => ds.ByKey(PKey(c)) != null || Who(c) is { Level: >= 1 };
app.MapGet("/signage/api/weather", async (HttpContext c, double lat, double lon) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    try { return Results.Ok(await feeds.Weather(lat, lon)); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapGet("/signage/api/feed", async (HttpContext c, string u) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    try { return Results.Ok(await feeds.Feed(u)); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
// 16 Dec 2026 (R1): exchange and gold rates, calendar events and Book Pro rooms for the newer widgets.
// 18 Dec 2026 (R3): an IP camera's RTSP stream as HLS for the screens (live items only; LiveRestream.cs).
var live = new LiveRestream();
app.Lifetime.ApplicationStopping.Register(() => live.Dispose());
app.MapGet("/signage/live/{id}/{file}", async (HttpContext c, string id, string file) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    var it = store.DsPlaylists.SelectMany(p => p.Items).FirstOrDefault(i => i.Id == id && i.Kind == "live" && i.Text == "rtsp");
    if (it == null) return Results.NotFound();
    var (path, err) = await live.File(id, it.Url, file);
    if (path == null) return Results.Json(new { error = err }, statusCode: 503);
    c.Response.Headers.CacheControl = "no-store";
    return Results.File(path, file.EndsWith(".m3u8") ? "application/vnd.apple.mpegurl" : "video/mp2t");
});
app.MapGet("/api/ds/live/ffmpeg", (HttpContext c) => { var a = Who(c); return a is not { Level: >= 1 } ? Deny(a) : Results.Ok(new { ffmpeg = LiveRestream.Ffmpeg() != null }); });
// 18 Dec 2026 (R2): air quality, and a camera's still picture for the camera widget.
app.MapGet("/signage/api/air", async (HttpContext c, double lat, double lon) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    try { return Results.Ok(await feeds.Air(lat, lon)); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapGet("/signage/api/snap", async (HttpContext c, string u) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    c.Response.Headers.CacheControl = "no-store";
    try { var (d, t) = await feeds.Snapshot(u); return Results.File(d, t); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapGet("/signage/api/rates", async (HttpContext c, string b) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    try { return Results.Ok(await feeds.Rates(b)); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapGet("/signage/api/events", async (HttpContext c, string u) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    try { return Results.Ok(await feeds.Events(u)); } catch (UnauthorizedAccessException e) { return Results.Json(new { error = e.Message }, statusCode: 403); } catch (Exception e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
app.MapGet("/signage/api/rooms", (HttpContext c, Spaces spaces) =>
{
    if (!FeedOk(c)) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    if (!store.DsPlaylists.SelectMany(p => p.Items).Any(i => i.Kind == "widget" && i.Widget?.Type == "rooms")) return Results.Json(new { error = "No rooms widget." }, statusCode: 403);
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { rooms = store.Spaces.OrderBy(s => s.Site).ThenBy(s => s.Floor).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Select(s =>
    {
        var b = spaces.Of(s.Id); var now = DateTime.UtcNow; var cur = b?.Current(now); var nx = b?.Next(now);
        return new { s.Name, s.Site, s.Floor, s.Capacity, state = b == null ? "off" : Spaces.State(b), now = cur == null ? null : new { title = b!.Title(cur), start = cur.Start.ToString("o"), end = cur.End.ToString("o") },
            next = nx == null ? null : new { title = b!.Title(nx), start = nx.Start.ToString("o"), end = nx.End.ToString("o") } };
    }).ToList() });
});
// 13 Dec 2026, smart content: what rules on items look at (weather where the screens are, people watching this screen).
app.MapGet("/signage/api/facts", async (HttpContext c) =>
{
    var p = ds.ByKey(PKey(c)); if (p == null) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { weather = await feeds.Facts(), air = c.Request.Query["air"] == "1" ? await feeds.AirFacts() : null, audience = ds.Audience(p.Id), at = DateTime.UtcNow.ToString("o") });
});
// ---------- 18 Dec 2026 (R3 rules): a webhook that sets a counter or value without signing in ----------
// GET or POST /signage/hook/{key}/{name}?value=12 (or step=+1, or a JSON / form body with "value"). For sensors,
// IFTTT, Zapier, Power Automate, tills and token machines. The key is a secret in the address; a new key ends the old.
string HookUrl(HttpContext c) => store.Settings.DsHookKey is { Length: > 0 } k ? $"{Sso.Origin(c)}/signage/hook/{k}/" : "";
var hookHits = new System.Collections.Concurrent.ConcurrentDictionary<string, (int n, DateTime from)>();
app.MapMethods("/signage/hook/{key}/{name}", new[] { "GET", "POST", "PUT" }, async (HttpContext c, string key, string name) =>
{
    var want = store.Settings.DsHookKey ?? "";
    if (want.Length == 0 || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(want)))
        return Results.Json(new { error = "Unknown webhook address." }, statusCode: 404);
    var ip = Ip(c); var h = hookHits.AddOrUpdate(ip, _ => (1, DateTime.UtcNow), (_, o) => DateTime.UtcNow - o.from > TimeSpan.FromMinutes(1) ? (1, DateTime.UtcNow) : (o.n + 1, o.from));
    if (h.n > 120) return Results.Json(new { error = "Too many calls; at most 120 a minute." }, statusCode: 429);
    string? value = c.Request.Query["value"].FirstOrDefault(), step = c.Request.Query["step"].FirstOrDefault();
    if (value == null && step == null && c.Request.ContentLength is > 0 and < 10000)
    {
        if (c.Request.HasFormContentType) { var f = await c.Request.ReadFormAsync(); value = f["value"].FirstOrDefault(); step = f["step"].FirstOrDefault(); }
        else
        {
            var body = await new StreamReader(c.Request.Body).ReadToEndAsync();
            try { var j = JsonNode.Parse(body); value = j?["value"]?.ToString(); step = j?["step"]?.ToString(); } catch { value = body.Trim(); }
        }
    }
    var n = Clean(Uri.UnescapeDataString(name), 40); if (n.Length == 0) return Bad("Name the value in the address.");
    var r = DsCounterSet(n, value, step); if (r.err != null) return Bad(r.err);
    return Results.Ok(new { name = n, value = r.value });
});
app.MapGet("/api/ds/hook", (HttpContext c) => Who(c) is not { Level: >= 2 } a ? Deny(Who(c)) : Results.Ok(new { url = HookUrl(c) }));
app.MapPost("/api/ds/hook", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    store.Settings.DsHookKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(); store.SaveSettings(store.Settings);
    store.Log(a, "Signage", "Made a new webhook address for counters and values (the old one stops working)");
    return Results.Ok(new { url = HookUrl(c) });
});
// ---------- 18 Dec 2026 (R4): selling ad space (DsAds.cs) ----------
// Advertisers, campaigns booked into the slots of an "ad break" playlist item, a price card per screen group, sold-out
// checks, approval, the advertiser's proof-of-play report, invoices and their export to the ERP.
object CampView(DsCampaign c)
{
    var (net, screens, days) = DsAds.Quote(store, c);
    return new { c.Id, c.Advertiser, advertiserName = store.Settings.DsAdvertisers.FirstOrDefault(a => a.Id == c.Advertiser)?.Name ?? "", c.Name, c.Media, c.Secs, c.Slots, c.From, c.Until, c.Groups, c.Players,
        c.Status, c.By, c.ApprovedBy, c.Note, c.Discount, c.Price, cardPrice = net, screens, days, c.Invoice, c.Report, c.ReportSent,
        running = c.Status == "approved" && DsAds.Day(c.From) <= DateTime.Today && DsAds.Day(c.Until) >= DateTime.Today, ended = DsAds.Day(c.Until) < DateTime.Today };
}
app.MapGet("/api/ds/ads", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var st = store.Settings;
    return Results.Json(new { settings = st.DsAds, advertisers = st.DsAdvertisers, campaigns = st.DsCampaigns.OrderByDescending(x => x.Created).Select(CampView),
        invoices = a.Level >= 2 ? st.DsAdInvoices.OrderByDescending(x => x.No) : null, canApprove = rightsSvc.CanApprove(a), canEdit = a.Level >= 2 }, Json.Opts);
});
app.MapPut("/api/ds/ads/settings", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (FreeOff("ads") is IResult foAds) return foAds;
    var st = store.Settings.DsAds;
    try
    {
        if (b["slots"] is JsonNode sl) st.Slots = Math.Clamp((int)sl, 1, 60);
        if (b["currency"] is JsonNode cu) st.Currency = Clean((string?)cu, 6).ToUpperInvariant() is { Length: 3 } cc ? cc : st.Currency;
        if (b["taxPct"] is JsonNode tp) st.TaxPct = Math.Clamp((double)tp, 0, 50);
        if (b["taxName"] is JsonNode tn) st.TaxName = Clean((string?)tn, 20);
        if (b["invoicePrefix"] is JsonNode ip) st.InvoicePrefix = Clean((string?)ip, 12);
        if (b["erpItem"] is JsonNode ei) st.ErpItem = Clean((string?)ei, 140);
        if (b["seller"] is JsonNode se) st.Seller = Clean((string?)se, 200);
        if (b["approval"] is JsonNode ap) st.Approval = (bool)ap;
        if (b["rates"] is JsonArray ra)
        {
            var list = ra.OfType<JsonObject>().Select(x => new DsAdRate { Group = Clean((string?)x["group"], 60), PerSlotDay = Math.Round(Math.Clamp((double?)x["perSlotDay"] ?? 0, 0, 1e7), 2) })
                .GroupBy(x => x.Group, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList();
            if (!list.Any(x => x.Group.Length == 0)) list.Insert(0, new DsAdRate { Group = "", PerSlotDay = st.Rates.FirstOrDefault(x => x.Group.Length == 0)?.PerSlotDay ?? 0 });
            st.Rates = list;
        }
    }
    catch { return Bad("Check the numbers."); }
    var over = store.Settings.DsCampaigns.Where(x => DsAds.Holds(x) && x.Slots > st.Slots).Select(x => x.Name).ToList();
    store.SaveSettings(store.Settings); store.Touch("signage"); store.Log(a, "Signage", $"Changed the ad break ({st.Slots} slots) and the price card");
    return Results.Json(new { settings = st, warn = over.Count > 0 ? $"These campaigns book more slots than the break has now: {string.Join(", ", over)}" : null }, Json.Opts);
});
app.MapPost("/api/ds/ads/advertisers", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("ads") is IResult foAds) return foAds;
    var id = (string?)b["id"]; var ad = id == null ? new DsAdvertiser { Id = Store.NewId("adv") } : store.Settings.DsAdvertisers.FirstOrDefault(x => x.Id == id);
    if (ad == null) return Results.NotFound();
    ad.Name = Clean((string?)b["name"] ?? ad.Name, 120); if (ad.Name.Length == 0) return Bad("Name the advertiser.");
    ad.Contact = Clean((string?)b["contact"] ?? ad.Contact, 120); ad.Phone = Clean((string?)b["phone"] ?? ad.Phone, 30); ad.TaxId = Clean((string?)b["taxId"] ?? ad.TaxId, 30);
    ad.Address = Clean((string?)b["address"] ?? ad.Address, 300); ad.ErpCustomer = Clean((string?)b["erpCustomer"] ?? ad.ErpCustomer, 140);
    ad.Email = Clean((string?)b["email"] ?? ad.Email, 200).Trim();
    if (ad.Email.Length > 0 && ad.Email.Split(',', ';').Any(e => !System.Text.RegularExpressions.Regex.IsMatch(e.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))) return Bad("Check the e-mail address.");
    if (store.Settings.DsAdvertisers.Any(x => x.Id != ad.Id && x.Name.Equals(ad.Name, StringComparison.OrdinalIgnoreCase))) return Bad("There is already an advertiser with that name.");
    if (id == null) store.Settings.DsAdvertisers.Add(ad);
    store.SaveSettings(store.Settings); store.Log(a, "Signage", $"{(id == null ? "Added" : "Changed")} advertiser {ad.Name}");
    return Results.Json(ad, Json.Opts);
});
app.MapDelete("/api/ds/ads/advertisers/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var ad = store.Settings.DsAdvertisers.FirstOrDefault(x => x.Id == id); if (ad == null) return Results.NotFound();
    if (store.Settings.DsCampaigns.Any(x => x.Advertiser == id)) return Bad("This advertiser has campaigns. Delete them first.");
    store.Settings.DsAdvertisers.Remove(ad); store.SaveSettings(store.Settings); store.Log(a, "Signage", $"Deleted advertiser {ad.Name}");
    return Results.Ok(new { ok = true });
});
// A campaign from the request (not saved): (campaign, error).
(DsCampaign?, string?) CampFrom(JsonObject b, DsCampaign? old)
{
    var x = old == null ? new DsCampaign() : System.Text.Json.JsonSerializer.Deserialize<DsCampaign>(System.Text.Json.JsonSerializer.Serialize(old))!;
    x.Advertiser = (string?)b["advertiser"] ?? x.Advertiser;
    if (!store.Settings.DsAdvertisers.Any(a => a.Id == x.Advertiser)) return (null, "Choose the advertiser.");
    x.Name = Clean((string?)b["name"] ?? x.Name, 120); if (x.Name.Length == 0) return (null, "Name the campaign.");
    if (b["media"] is JsonArray) x.Media = DsIds(b["media"]).Where(id => store.Sources.Any(s => s.Id == id && s.Type is SourceTypes.Image or SourceTypes.Media)).Take(20).ToList();
    if (x.Media.Count == 0) return (null, "Choose the advert's pictures or videos from the media library.");
    try { if (b["secs"] is JsonNode se) x.Secs = Math.Clamp((int)se, 3, 300); if (b["slots"] is JsonNode sl) x.Slots = (int)sl; if (b["discount"] is JsonNode di) x.Discount = Math.Clamp((double)di, 0, 100); }
    catch { return (null, "Check the numbers."); }
    if (x.Slots < 1 || x.Slots > store.Settings.DsAds.Slots) return (null, $"Book from 1 to {store.Settings.DsAds.Slots} slots (the ad break has {store.Settings.DsAds.Slots}).");
    x.From = DsDate((string?)b["from"] ?? x.From); x.Until = DsDate((string?)b["until"] ?? x.Until);
    if (x.From.Length == 0 || x.Until.Length == 0 || string.CompareOrdinal(x.From, x.Until) > 0) return (null, "Choose the first and last day.");
    if (b["groups"] is JsonArray) x.Groups = DsGroups(b["groups"]); if (b["players"] is JsonArray) x.Players = DsIds(b["players"]);
    if (DsAds.Screens(store, x).Count == 0) return (null, "No screen is in the chosen groups or screens.");
    x.Note = Clean((string?)b["note"] ?? x.Note, 500); if (b["report"] is JsonNode rp) x.Report = (bool)rp;
    return (x, null);
}
string? SoldOut(DsCampaign x)
{
    var (taken, where, day) = DsAds.Busiest(store, x); var n = store.Settings.DsAds.Slots;
    return taken + x.Slots > n ? $"Sold out: on {where} on {day} {taken} of {n} slots are booked{(n - taken > 0 ? $", so at most {n - taken} more" : "")}. Choose other days, fewer slots or other screens." : null;
}
app.MapPost("/api/ds/ads/quote", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("ads") is IResult foAds) return foAds;
    var old = (string?)b["id"] is string id ? store.Settings.DsCampaigns.FirstOrDefault(x => x.Id == id) : null;
    var (x, err) = CampFrom(b, old); if (x == null) return Bad(err!);
    if (old != null) x.Id = old.Id;
    var (net, screens, days) = DsAds.Quote(store, x); var (taken, where, day) = DsAds.Busiest(store, x); var st = store.Settings.DsAds;
    return Results.Ok(new { price = net, screens, days, currency = st.Currency, tax = Math.Round(net * st.TaxPct / 100, 2), free = st.Slots - taken, busiest = where, busiestDay = day, soldOut = SoldOut(x) });
});
app.MapPost("/api/ds/ads/campaigns", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("ads") is IResult foAds) return foAds;
    var id = (string?)b["id"]; var old = id == null ? null : store.Settings.DsCampaigns.FirstOrDefault(x => x.Id == id);
    if (id != null && old == null) return Results.NotFound();
    var (x, err) = CampFrom(b, old); if (x == null) return Bad(err!);
    if (old == null) { x.Id = Store.NewId("cmp"); x.By = a.Name; x.Created = DateTime.UtcNow; }
    var action = (string?)b["action"] ?? "save";   // save (draft), submit (for approval, or straight on for approvers)
    var changedPlay = old != null && (old.Slots != x.Slots || old.From != x.From || old.Until != x.Until || !old.Groups.SequenceEqual(x.Groups) || !old.Players.SequenceEqual(x.Players) || !old.Media.SequenceEqual(x.Media));
    if (action == "submit" || (old != null && DsAds.Holds(old)))
    {
        if (SoldOut(x) is string so) return Results.Json(new { error = so, soldOut = true }, statusCode: 409);
        var direct = rightsSvc.CanApprove(a) || !store.Settings.DsAds.Approval;
        if (old == null || old.Status is "draft" or "rejected" || (old.Status == "approved" && changedPlay && !direct)) { x.Status = direct ? "approved" : "pending"; x.ApprovedBy = direct ? a.Name : ""; }
    }
    else x.Status = old?.Status is "approved" or "pending" ? old.Status : "draft";
    var (net, _, _) = DsAds.Quote(store, x);
    if (x.Status != "approved" || old?.Status != "approved" || changedPlay || old.Discount != x.Discount) x.Price = net;   // the agreed price is kept once approved, unless the booking changes
    if (old != null) store.Settings.DsCampaigns[store.Settings.DsCampaigns.IndexOf(old)] = x; else store.Settings.DsCampaigns.Add(x);
    store.SaveSettings(store.Settings); store.Touch("signage");
    store.Log(a, "Signage", $"{(old == null ? "Booked" : "Changed")} ad campaign {x.Name} ({x.Slots} slot(s), {x.From} to {x.Until}): {x.Status}");
    if (x.Status == "pending" && old?.Status != "pending") hooks.Fire("campaign.pending", new { campaign = new { x.Id, x.Name, x.By } });
    return Results.Json(CampView(x), Json.Opts);
});
app.MapPost("/api/ds/ads/campaigns/{id}/{act}", async (HttpContext c, string id, string act, Alerts alerts) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var x = store.Settings.DsCampaigns.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    switch (act)
    {
        case "approve": case "reject":
            if (!rightsSvc.CanApprove(a)) return Results.Json(new { error = "Only people who may approve can do this." }, statusCode: 403);
            if (act == "approve") { if (SoldOut(x) is string so) return Results.Json(new { error = so, soldOut = true }, statusCode: 409); x.Status = "approved"; x.ApprovedBy = a.Name; }
            else { x.Status = "rejected"; x.Note = Clean(await new StreamReader(c.Request.Body).ReadToEndAsync() is var body && body.Length > 0 ? (System.Text.Json.Nodes.JsonNode.Parse(body)?["note"]?.ToString() ?? x.Note) : x.Note, 500); }
            store.SaveSettings(store.Settings); store.Touch("signage"); store.Log(a, "Signage", $"{(act == "approve" ? "Approved" : "Rejected")} ad campaign {x.Name}");
            return Results.Json(CampView(x), Json.Opts);
        case "stop":
            x.Status = "draft"; store.SaveSettings(store.Settings); store.Touch("signage"); store.Log(a, "Signage", $"Stopped ad campaign {x.Name}"); return Results.Json(CampView(x), Json.Opts);
        case "invoice":
            if (x.Status != "approved") return Bad("Only an approved campaign can be invoiced.");
            if (x.Invoice.Length > 0 && store.Settings.DsAdInvoices.Any(i => i.Id == x.Invoice)) return Bad("This campaign already has an invoice.");
            var inv = DsAds.MakeInvoice(store, x); store.Log(a, "Signage", $"Invoice {inv.No} for ad campaign {x.Name}: {inv.Total} {inv.Currency}");
            return Results.Json(inv, Json.Opts);
        case "send":
            var adv = store.Settings.DsAdvertisers.FirstOrDefault(y => y.Id == x.Advertiser);
            if (adv == null || adv.Email.Length == 0) return Bad("Add the advertiser's e-mail address first.");
            var html = DsAds.ReportHtml(store, ds.Dir, x); var (n, _, _, _) = DsAds.Plays(ds.Dir, x);
            var r = await alerts.Mail(adv.Email.Split(',', ';').Select(e => e.Trim()), $"Proof of play: {x.Name}", $"Dear {(adv.Contact.Length > 0 ? adv.Contact : adv.Name)},\n\nYour campaign \"{x.Name}\" ({x.From} to {x.Until}) has played {n:N0} times so far. The report is attached.\n\n{store.Settings.DsAds.Seller}",
                new[] { ($"proof-of-play-{x.Id}.html", System.Text.Encoding.UTF8.GetBytes(html), "text/html") });
            x.ReportSent = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); store.SaveSettings(store.Settings); store.Log(a, "Signage", $"Sent the proof-of-play report of {x.Name} to {adv.Email}: {r}");
            return Results.Ok(new { result = r });
        default: return Results.NotFound();
    }
});
app.MapDelete("/api/ds/ads/campaigns/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var x = store.Settings.DsCampaigns.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    if (x.Invoice.Length > 0 && store.Settings.DsAdInvoices.Any(i => i.Id == x.Invoice)) return Bad("This campaign has an invoice; stop it instead.");
    store.Settings.DsCampaigns.Remove(x); store.SaveSettings(store.Settings); store.Touch("signage"); store.Log(a, "Signage", $"Deleted ad campaign {x.Name}");
    return Results.Ok(new { ok = true });
});
app.MapGet("/api/ds/ads/campaigns/{id}/report", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var x = store.Settings.DsCampaigns.FirstOrDefault(y => y.Id == id); if (x == null) return Results.NotFound();
    if (c.Request.Query["format"] == "json") { var (n, secs, perDay, perScreen) = DsAds.Plays(ds.Dir, x); return Results.Ok(new { plays = n, secs, perDay, perScreen }); }
    return Results.Content(DsAds.ReportHtml(store, ds.Dir, x), "text/html; charset=utf-8");
});
app.MapGet("/api/ds/ads/calendar", (HttpContext c, string? from, int? days) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var f = DsAds.Day(from ?? "") ?? DateTime.Today; return Results.Ok(DsAds.Calendar(store, f, Math.Clamp(days ?? 28, 1, 92)));
});
// Invoices for the ERP: CSV for any accounts package, or ERPNext Sales Invoices (JSON). ?new=1: only those not yet exported.
IEnumerable<DsAdInvoice> InvSel(HttpContext c) => store.Settings.DsAdInvoices.Where(i => c.Request.Query["new"] != "1" || !i.Exported).OrderBy(i => i.No);
app.MapGet("/api/ds/ads/invoices.csv", (HttpContext c) => Who(c) is not { Level: >= 2 } a ? Deny(Who(c)) : Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(DsAds.InvoicesCsv(store, InvSel(c)))).ToArray(), "text/csv", "ad-invoices.csv"));
app.MapGet("/api/ds/ads/invoices.erpnext.json", (HttpContext c) => Who(c) is not { Level: >= 2 } a ? Deny(Who(c)) : Results.Json(DsAds.InvoicesErp(store, InvSel(c))));
app.MapPost("/api/ds/ads/invoices/exported", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var ids = DsIds(b["ids"]); var n = 0; foreach (var i in store.Settings.DsAdInvoices.Where(i => ids.Contains(i.Id) && !i.Exported)) { i.Exported = true; n++; }
    store.SaveSettings(store.Settings); store.Log(a, "Signage", $"Marked {n} ad invoice(s) as exported to the ERP"); return Results.Ok(new { marked = n });
});
app.MapGet("/api/ds/ads/invoices/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var i = store.Settings.DsAdInvoices.FirstOrDefault(x => x.Id == id); if (i == null) return Results.NotFound();
    var adv = store.Settings.DsAdvertisers.FirstOrDefault(x => x.Id == i.Advertiser); var st = store.Settings.DsAds; string H(string? v) => System.Net.WebUtility.HtmlEncode(v ?? "");
    var html = $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Invoice {H(i.No)}</title><style>body{{font:14px/1.5 system-ui,sans-serif;margin:40px;color:#18202c;max-width:760px}}table{{width:100%;border-collapse:collapse;margin:18px 0}}td,th{{padding:6px 8px;border-bottom:1px solid #dfe5ee;text-align:left}}.r{{text-align:right}}.m{{color:#5d6b80}}</style></head><body>" +
        $"<h1 style=\"margin:0\">Invoice {H(i.No)}</h1><div class=\"m\">{H(i.Date)}</div><p><b>{H(st.Seller)}</b></p><p>To: <b>{H(adv?.Name)}</b><br>{H(adv?.Address)}{(adv?.TaxId.Length > 0 ? "<br>Tax ID: " + H(adv.TaxId) : "")}</p>" +
        $"<table><tr><th>Description</th><th class=\"r\">Amount ({H(i.Currency)})</th></tr><tr><td>{H(i.Text)}</td><td class=\"r\">{i.Net:N2}</td></tr><tr><td class=\"r\">{H(st.TaxName)} {st.TaxPct}%</td><td class=\"r\">{i.Tax:N2}</td></tr><tr><td class=\"r\"><b>Total</b></td><td class=\"r\"><b>{i.Total:N2}</b></td></tr></table><script>print()</script></body></html>";
    return Results.Content(html, "text/html; charset=utf-8");
});
// ---------- 18 Dec 2026 (R3): outgoing webhooks (Webhooks.cs) ----------
object HookView(WebhookSub w) => new { w.Id, w.Name, w.Url, w.On, w.Events, hasSecret = !string.IsNullOrEmpty(w.Secret) };
app.MapGet("/api/webhooks", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    return Results.Ok(new { events = Webhooks.EventNames, hooks = store.Settings.Webhooks.Select(HookView),
        recent = hooks.Recent.Reverse().Take(50).Select(d => new { d.Id, d.Sub, d.Event, at = d.At.ToString("o"), d.Status, d.Result, d.Tries }) });
});
app.MapPost("/api/webhooks", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (FreeOff("api") is IResult fo) return fo;
    var id = (string?)b["id"]; var w = id == null ? new WebhookSub { Id = Store.NewId("wh") } : store.Settings.Webhooks.FirstOrDefault(x => x.Id == id);
    if (w == null) return Results.NotFound();
    var url = ((string?)b["url"] ?? w.Url).Trim();
    if (!Uri.TryCreate(url, UriKind.Absolute, out var wu) || wu.Scheme is not ("https" or "http")) return Bad("The address starts with https://");
    if (ServerRole.Cloud && wu.Scheme != "https") return Bad("On Sign Pro Cloud the address must start with https://");
    if (ServerRole.Cloud && (wu.IsLoopback || System.Net.IPAddress.TryParse(wu.Host, out var ipx) && (ipx.ToString().StartsWith("10.") || ipx.ToString().StartsWith("192.168.") || ipx.ToString().StartsWith("172.") || ipx.ToString().StartsWith("169.254."))))
        return Bad("On Sign Pro Cloud the address must be on the internet.");
    var evs = b["events"] is JsonArray ea ? ea.Select(x => (string?)x ?? "").Where(x => x == "*" || Webhooks.EventNames.Contains(x)).Distinct().ToList() : w.Events;
    if (evs.Count == 0) return Bad("Choose at least one event.");
    w.Url = url; w.Events = evs; w.Name = Clean((string?)b["name"] ?? w.Name, 60); if (w.Name.Length == 0) w.Name = wu.Host;
    w.On = (bool?)b["on"] ?? w.On;
    string? shown = null;
    if (w.Secret == null || (bool?)b["newSecret"] == true) { shown = Webhooks.NewSecret(); w.Secret = Secrets.Protect(shown); }
    if (id == null) { if (store.Settings.Webhooks.Count >= 20) return Bad("At most 20 webhooks."); store.Settings.Webhooks.Add(w); }
    store.SaveSettings(store.Settings); store.Log(a, "System", $"{(id == null ? "Added" : "Changed")} the webhook {w.Name} ({string.Join(", ", w.Events)})");
    return Results.Ok(new { hook = HookView(w), secret = shown });
});
app.MapDelete("/api/webhooks/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var w = store.Settings.Webhooks.FirstOrDefault(x => x.Id == id); if (w == null) return Results.NotFound();
    store.Settings.Webhooks.Remove(w); store.SaveSettings(store.Settings); store.Log(a, "System", $"Removed the webhook {w.Name}");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/webhooks/{id}/test", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var w = store.Settings.Webhooks.FirstOrDefault(x => x.Id == id); if (w == null) return Results.NotFound();
    hooks.Fire("test", new { message = "A test from Hipersign. If you can read this, the webhook works.", by = a.Name }, w);
    return Results.Ok(new { ok = true });
});
// For tests and for "send yesterday's report now".
app.MapPost("/api/webhooks/proof-of-play", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var day = DateTime.TryParse((string?)b["day"], out var d) ? d.Date : DateTime.Now.Date.AddDays(-1);
    return Results.Ok(new { sent = hooks.PotReady(day) });
});
app.MapGet("/api/ds/place", (HttpContext c) => Who(c) is not { Level: >= 1 } ? Deny(Who(c)) : Results.Ok(new { place = store.Settings.DsPlace }));
app.MapGet("/api/ds/facts", async (HttpContext c) => Who(c) is not { Level: >= 1 } ? Deny(Who(c)) : Results.Ok(new { place = store.Settings.DsPlace, weather = await feeds.Facts() }));
app.MapPut("/api/ds/place", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    double lat = 0, lon = 0; try { lat = (double?)b["lat"] ?? 0; lon = (double?)b["lon"] ?? 0; } catch { return Bad("Choose the place from the list."); }
    if (lat is < -90 or > 90 || lon is < -180 or > 180) return Bad("Choose the place from the list.");
    store.Settings.DsPlace = new DsPlace { Name = Clean((string?)b["name"], 80), Lat = lat, Lon = lon }; store.SaveSettings(store.Settings);
    store.Log(a, "Signage", "Screens are in " + (store.Settings.DsPlace.Name.Length > 0 ? store.Settings.DsPlace.Name : "(no place)") + " for weather rules");
    return Results.Ok(new { place = store.Settings.DsPlace });
});
// 13 Dec 2026, Sign Pro 2d part 4: a camera picture from a screen with the audience counter on. The faces are counted
// and the picture is dropped; the screen learns the number (for its rules).
app.MapPost("/signage/api/look", async (HttpContext c, JsonObject b) =>
{
    var p = ds.ByKey(PKey(c)); if (p == null) return Results.Json(new { error = "Not paired." }, statusCode: 401);
    var aud = app.Services.GetRequiredService<SignageAudience>();
    if (aud.Blocked(p) is string bl) return Results.Json(new { error = bl, stop = true }, statusCode: 409);
    var img = (string?)b["img"] ?? ""; var comma = img.IndexOf(','); byte[] jpg;
    try { jpg = Convert.FromBase64String(comma >= 0 ? img[(comma + 1)..] : img); } catch { return Bad("Not a picture."); }
    if (jpg.Length < 100 || jpg.Length > 600_000) return Bad("Not a picture.");
    var items = ((string?)b["items"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length is > 0 and <= 40);
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); cts.CancelAfter(TimeSpan.FromSeconds(20));
    var n = await aud.Look(p, jpg, items, cts.Token);
    return Results.Ok(new { n, by = aud.Counter });
}).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(1_000_000));
// 13 Dec 2026, Sign Pro 3: the server's clock, for screens playing in step (each takes several readings and keeps the
// fastest answer, like NTP).
app.MapGet("/signage/api/time", (HttpContext c) => { c.Response.Headers.CacheControl = "no-store"; c.Response.Headers.AccessControlAllowOrigin = "*";   // 18 Dec 2026: the Samsung / LG apps check the address with it
    return Results.Ok(new { ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }); });
app.MapGet("/signage/api/v", (HttpContext c) =>
{
    var p = ds.ByKey(PKey(c)); if (p == null) return Results.Json(new { error = "This screen is not paired (or was removed)." }, statusCode: 401);
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { v = ds.Version(p) });
});
app.MapPost("/signage/api/report", (HttpContext c, JsonObject b) =>
{
    var p = ds.ByKey(PKey(c)); if (p == null) return Results.Json(new { error = "This screen is not paired (or was removed)." }, statusCode: 401);
    return Results.Ok(ds.Report(p, b, c.Connection.RemoteIpAddress?.ToString() ?? ""));
}).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(6_000_000));
app.MapGet("/signage/media/{id}", (HttpContext c, string id) =>
{
    var p = ds.ByKey(PKey(c)); if (p == null) return Results.NotFound();
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null || ds.FileFor(p, s) is not string path) return Results.NotFound();
    var ext = Path.GetExtension(path).ToLowerInvariant();
    var type = ext switch { ".mp4" or ".m4v" => "video/mp4", ".webm" => "video/webm", ".mov" => "video/quicktime", ".png" => "image/png", ".gif" => "image/gif", ".bmp" => "image/bmp", ".jpg" or ".jpeg" => "image/jpeg", ".pdf" => "application/pdf", _ => "application/octet-stream" };
    c.Response.Headers.CacheControl = "private, max-age=604800";
    return Results.File(path, type, enableRangeProcessing: true);
});

// The Sign Pro player for Android ({app}\android\HipersignSignPlayer.apk), and a starter for Windows PCs: Microsoft Edge
// full screen on this server's player page, started at sign-in, with its own profile, and the PC kept awake.
var signApk = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "android", "HipersignSignPlayer.apk"));
// 18 Dec 2026: the version is in the file name, as for Windows.
app.MapGet("/app/sign-player.apk", () => File.Exists(signApk) ? Results.File(signApk, "application/vnd.android.package-archive", DigitalSignage.AppsBuild > 0 ? $"HipersignSignPlayer-1.0.{DigitalSignage.AppsBuild}.apk" : "HipersignSignPlayer.apk") : Results.NotFound("The Sign Pro player app is not installed with this server."));
// 14 Dec 2026: the Sign Pro player for Windows ({app}\connect\HipersignSignPlayer-Setup.exe, with the other apps for other PCs). The file is named with
// this controller's address ("[192.168.20.8 8080]"), which the setup reads, so nothing has to be typed on the screen.
var signWin = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "HipersignSignPlayer-Setup.exe"));
app.MapGet("/app/sign-player.exe", (HttpContext c) =>
{
    if (!File.Exists(signWin)) return Results.NotFound("The Sign Pro player for Windows is not installed with this server.");
    var h = c.Request.Host.Host; var port = c.Request.Host.Port ?? (c.Request.IsHttps ? 443 : 80);
    if (c.Request.IsHttps) port = EngineLink.HttpPort;   // the player uses the plain address
    if (ServerRole.Cloud) port = 443;   // 15 Dec 2026: Sign Pro Cloud is reached over https through Hipersign's proxy
    var name = System.Text.RegularExpressions.Regex.IsMatch(h, @"^[A-Za-z0-9.\-]+$") ? $"HipersignSignPlayer-Setup{(DigitalSignage.AppsBuild > 0 ? "-0.9." + DigitalSignage.AppsBuild : "")} [{h} {port}].exe" : "HipersignSignPlayer-Setup.exe";
    return Results.File(signWin, "application/octet-stream", name);
});
// 18 Dec 2026 (R2): the Sign Pro player for Linux PCs and Raspberry Pi ({app}\connect\HipersignSignPlayer-linux.deb), and a
// one-line installer with this controller's address in it:  curl -fsSL <address>/app/sign-player-linux.sh | sudo bash
var signDeb = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "HipersignSignPlayer-linux.deb"));
app.MapGet("/app/sign-player.deb", () => File.Exists(signDeb) ? Results.File(signDeb, "application/vnd.debian.binary-package", $"hipersign-sign-player_0.9.{DigitalSignage.AppsBuild}_all.deb") : Results.NotFound("The Sign Pro player for Linux is not installed with this server."));
app.MapGet("/app/sign-player-linux.sh", (HttpContext c) =>
{
    if (!File.Exists(signDeb)) return Results.NotFound("The Sign Pro player for Linux is not installed with this server.");
    var h = c.Request.Host.Host;
    if (!System.Text.RegularExpressions.Regex.IsMatch(h, @"^[A-Za-z0-9.\-]+$")) return Results.BadRequest("Open this with the controller's name or IP address.");
    // The address the screen will use: https for Sign Pro Cloud and company domains, the plain port on the LAN.
    var server = ServerRole.Cloud || (c.Request.IsHttps && h.Contains('.') && !System.Net.IPAddress.TryParse(h, out _)) ? $"https://{h}" + (ServerRole.Cloud || c.Request.Host.Port is null or 443 ? "" : ":" + c.Request.Host.Port) : $"http://{h}:{EngineLink.HttpPort}";
    var sh = $$"""
        #!/usr/bin/env bash
        # Hipersign Sign Pro player for Linux PCs and Raspberry Pi: installs the player from {{server}}
        # and sets this screen to play from it. Run:  curl -fsSL {{server}}/app/sign-player-linux.sh | sudo bash
        set -euo pipefail
        [ "$(id -u)" = 0 ] || { echo "Run it with sudo."; exit 1; }
        command -v apt-get >/dev/null || { echo "This installer is for Debian, Ubuntu and Raspberry Pi OS."; exit 1; }
        tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
        echo "Downloading the Hipersign Sign Pro player…"
        curl -fsSL -o "$tmp/hipersign-sign-player.deb" "{{server}}/app/sign-player.deb"
        chmod 644 "$tmp/hipersign-sign-player.deb"; chmod 755 "$tmp"
        if ! command -v chromium >/dev/null && ! command -v chromium-browser >/dev/null && ! command -v google-chrome-stable >/dev/null; then
          apt-get update -q; apt-get install -y -q chromium || apt-get install -y -q chromium-browser
        fi
        DEBIAN_FRONTEND=noninteractive apt-get install -y -q "$tmp/hipersign-sign-player.deb"
        SUDO_USER="${SUDO_USER:-}" hs-player-setup "{{server}}"
        echo
        echo "Installed. Restart this PC (sudo reboot): it shows a pairing code; type it in the console under Sign Pro → Screens → Add screen."
        """;
    return Results.Text(sh.Replace("\r", ""), "text/x-shellscript");
});
// 18 Dec 2026 (R2): Samsung SSSP "URL Launcher" and LG apps, once Hipersign has signed them with its partner certificates
// and put them in the apps folder (connect\tizen\SignPlayer.wgt, connect\HipersignSignPlayer-lg.ipk). The display's URL
// Launcher is set to <address>/app/tizen: it reads sssp_config.xml, installs the app and checks its version at every start.
var signWgt = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "tizen", "SignPlayer.wgt"));
var signIpk = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "HipersignSignPlayer-lg.ipk"));
app.MapGet("/app/tizen/sssp_config.xml", () =>
{
    if (!File.Exists(signWgt)) return Results.NotFound("The Samsung app is not on this controller yet. Meanwhile set the display's URL Launcher to this controller's /signage page.");
    var n = DigitalSignage.AppsBuild;
    return Results.Text($"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<widget>\n  <ver>0.{n / 256}.{n % 256}</ver>\n  <size>{new FileInfo(signWgt).Length}</size>\n  <widgetname>SignPlayer</widgetname>\n  <webtype>tizen</webtype>\n</widget>\n", "application/xml");
});
app.MapGet("/app/tizen/SignPlayer.wgt", () => File.Exists(signWgt) ? Results.File(signWgt, "application/widget", "SignPlayer.wgt") : Results.NotFound());
app.MapGet("/app/sign-player-lg.ipk", () => File.Exists(signIpk) ? Results.File(signIpk, "application/vnd.debian.binary-package", "com.hipersign.signplayer.ipk") : Results.NotFound("The LG app is not on this controller yet. Meanwhile set the display's server / URL setting to this controller's /signage page."));
// 18 Dec 2026 (R4): BrightSign: the files for the SD card (autorun.brs and the player page shell), no signing needed.
var signBs = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "connect", "HipersignSignPlayer-brightsign.zip"));
app.MapGet("/app/sign-player-brightsign.zip", () => File.Exists(signBs) ? Results.File(signBs, "application/zip", $"HipersignSignPlayer-brightsign-0.9.{DigitalSignage.AppsBuild}.zip") : Results.NotFound("The BrightSign files are not on this controller yet. Meanwhile point the player's HTML5 presentation at this controller's /signage page."));
app.MapGet("/app/sign-player/info", () => Results.Ok(new { brightsign = File.Exists(signBs), android = File.Exists(signApk), size = File.Exists(signApk) ? new FileInfo(signApk).Length : 0, windows = File.Exists(signWin), windowsSize = File.Exists(signWin) ? new FileInfo(signWin).Length : 0,
    samsung = File.Exists(signWgt), lg = File.Exists(signIpk), linux = File.Exists(signDeb), linuxVersion = File.Exists(signDeb) ? "0.9." + DigitalSignage.AppsBuild : null, androidVersion = "1.0." + DigitalSignage.AppsBuild, windowsVersion = "0.9." + DigitalSignage.AppsBuild }));
// 14 Dec 2026: the Windows starter script is gone. A .cmd from a plain http address that runs PowerShell, adds itself to
// Startup and changes power settings looks exactly like malware, so Chrome and McAfee removed it as a virus. Windows PCs
// now use Windows' own kiosk (Settings → Accounts → Other users → Set up a kiosk → Microsoft Edge → digital sign);
// a signed Windows player app comes with the code-signing certificate.
app.MapGet("/app/sign-player-windows.cmd", (HttpContext c) => Results.Text(
    $"The Windows starter file is no longer used. Install the Sign Pro player for Windows instead: {c.Request.Scheme}://{c.Request.Host.Value}/app/sign-player.exe\r\n\r\nOr, with nothing to install, on Windows 10/11 Pro: Settings > Accounts > Other users > Set up a kiosk > Microsoft Edge > " +
    $"As a digital sign or interactive display, and enter {c.Request.Scheme}://{c.Request.Host.Value}/signage?platform=Windows-PC\r\n" +
    "On other Windows: open that address in Microsoft Edge and click once to go full screen.\r\n", "text/plain", statusCode: 410));

var rights = rightsSvc;
// 13 Dec 2026: changes waiting for approval; approving runs the change in the approver's name.
app.MapGet("/api/ds/changes", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var mine = store.DsChanges.Where(x => rights.CanApprove(a) || x.ById == a.Id).OrderByDescending(x => x.At).ToList();
    return Results.Json(new { approval = store.Settings.DsApproval, canApprove = rights.CanApprove(a), pending = mine.Where(x => x.Status == "pending"), recent = mine.Where(x => x.Status != "pending").Take(50) }, Json.Opts);
});
app.MapPut("/api/ds/approval", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (((bool?)b["on"] ?? false) && FreeOff("approval") is IResult foP) return foP;
    var s = store.Settings; s.DsApproval = (bool?)b["on"] ?? false; store.SaveSettings(s); store.Touch("signage");
    store.Log(a, "Signage", s.DsApproval ? "Switched on approval of what editors publish" : "Switched off approval"); return Results.Ok(new { on = s.DsApproval });
});
app.MapPost("/api/ds/changes/{id}/{act}", async (HttpContext c, string id, string act, JsonObject? b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var ch = store.DsChanges.FirstOrDefault(x => x.Id == id); if (ch == null) return Results.NotFound();
    if (ch.Status != "pending") return Bad("That change was already " + ch.Status + ".");
    if (act == "withdraw") { if (ch.ById != a.Id && !rights.CanApprove(a)) return Deny(a); ch.Status = "withdrawn"; }
    else if (act is "approve" or "reject")
    {
        if (!rights.CanApprove(a)) return Deny(a);
        if (act == "reject") { ch.Status = "rejected"; ch.Note = Clean((string?)b?["note"], 300); }
        else
        {
            var (code, body) = await SignageRights.Replay(app, ch, a);
            if (code >= 400) { string err; try { err = (string?)JsonNode.Parse(body)?["error"] ?? body; } catch { err = body; } ch.Status = "failed"; ch.Note = err; }
            else ch.Status = "approved";
        }
    }
    else return Results.NotFound();
    ch.Decider = a.Name; ch.Decided = DateTime.UtcNow; store.SaveChange(ch);
    store.Log(a, "Signage", $"{char.ToUpper(ch.Status[0]) + ch.Status[1..]}: {ch.Summary} (asked by {ch.By}){(ch.Note.Length > 0 ? " · " + ch.Note : "")}");
    return ch.Status == "failed" ? Bad("It could not be applied: " + ch.Note) : Results.Json(ch, Json.Opts);
});

// The console. Viewing: everyone signed in; content and schedules: editors (2); pairing and removing screens: 2 and 3.
object DsView(Actor a) => new
{
    players = store.DsPlayers.Where(p => rights.Players(a)?.Contains(p.Id) ?? true).OrderBy(p => p.Name).Select(p =>
    {
        var l = ds.LiveOf(p.Id); var (mark, _) = ds.Mark(p);
        return new { p.Id, p.Name, p.Groups, p.Orientation, p.Default, p.Notes, p.Ip, p.Platform, p.Version, p.Width, p.Height, paired = p.Paired.ToString("o"), lastSeen = p.LastSeen?.ToString("o"),
            online = l?.Online ?? false, showing = l?.Showing, now = l?.Now, content = l?.Content, error = l?.Error, shotAt = l?.ShotAt?.ToString("o"), cached = l?.Cached, needed = l?.Needed, mark,
            p.Hours, p.Volume, p.Quality, p.Player, dl = l?.Dl, slow = l?.Slow.Values, p.RestartAt, p.Watchdog, p.Nudge, p.Chase, p.Audience, watching = ds.Audience(p.Id), p.Sync, p.Span, dev = l?.Dev, asleep = l?.Asleep ?? false, logAt = l?.LogAt?.ToString("o"), cacheMb = l?.CacheMb, why = ds.Why(p), p.Tz, p.Sim };
    }),
    // 13 Dec 2026: the Sign Pro player app on this controller, so the console can offer an update to older boxes.
    playerApp = File.Exists(signApk) ? "1.0." + DigitalSignage.AppsBuild : null,
    playerWin = File.Exists(signWin) ? "0.9." + DigitalSignage.AppsBuild : null,
    groups = DsAllGroups().Where(g => rights.Groups(a)?.Contains(g) ?? true),
    playlists = store.DsPlaylists.OrderBy(p => p.Name),
    layouts = store.DsLayouts.OrderBy(l => l.Name),
    kiosks = store.DsKiosks.OrderBy(k => k.Name),
    events = store.DsEvents.Where(e => rights.Groups(a) == null || rights.Within(a, e.Players, e.Groups)).OrderByDescending(e => e.Priority).ThenBy(e => e.Name),
    approval = store.Settings.DsApproval, canApprove = rights.CanApprove(a), myGroups = rights.Groups(a),
    pending = store.DsChanges.Count(x => x.Status == "pending" && (rights.CanApprove(a) || x.ById == a.Id)),
    alerts = store.DsAlerts.Where(x => x.Until == null || x.Until > DateTime.UtcNow),
    templates = DigitalSignage.Templates,
    def = store.Settings.DsDefault,
    // 16 Dec 2026 (R1): the free plan and content storage on Sign Pro Cloud, for the console's meter and "Upgrade" marks.
    plan = licence.SignFree ? "free" : null,
    storage = CloudStorage() is var (sUsed, sLimit, sFile) && sLimit > 0 ? new { used = sUsed, limit = sLimit, perFile = sFile } : null,
    brand = store.Settings.DsBrand,
    counters = store.Settings.DsCounters,
    // 12 Dec 2026: this server's addresses on the network, for the Add screen dialog (a console opened as localhost
    // would otherwise show an address the screens cannot reach).
    addrs = Room.LanAddresses().Select(ip => $"{ip}:{EngineLink.HttpPort}").ToList(),
    allowed = ds.Allowed() is var n && n == int.MaxValue ? -1 : n,
    media = store.Sources.Where(s => s.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document && a.CanSource(s.Id)).Select(s => new { s.Id, s.Name, type = s.Type == SourceTypes.Media ? "video" : s.Type == SourceTypes.Document ? "pdf" : "image", s.Fmt }),
};
// ---------- 12 Dec 2026: LED processors (NovaStar) ----------
var leds = app.Services.GetRequiredService<LedProcessors>();
object LedView(LedProc p) { var st = leds.Of(p.Id); var info = Nova.Info(p.Model);
    return new { p.Id, p.Name, p.Model, modelName = info.Name, p.Host, port = p.Port > 0 ? p.Port : info.Port, p.Wall, p.ScheduleOn, p.Schedule, p.Notes,
        inputs = info.Inputs, presets = info.Presets, layers = info.Layers, layerCount = LedProcessors.Layers(p), p.InputNames, p.PresetNames, layerInputs = st.LayerInputs.Skip(1), preset = st.Preset, online = st.Online, seen = st.ModelSeen, brightness = st.Brightness, display = st.Display, error = st.Error,
        lastSeen = st.Seen?.ToString("o"), stepNow = p.ScheduleOn ? LedProcessors.StepNow(p, DateTime.Now) : null }; }
app.MapGet("/api/led", (HttpContext c) => Who(c) is not { Level: >= 1 } a ? Deny(Who(c)) :
    Results.Ok(new { procs = store.LedProcs.OrderBy(x => x.Name).Select(LedView), models = Nova.Models.Select(m => new { m.Id, m.Name, m.Port }), canEdit = a.Level >= 3 }));
app.MapPut("/api/led", async (HttpContext c, LedProc b) =>
{
    if (Who(c) is not { Level: >= 3 } a) return Deny(Who(c));
    var old = string.IsNullOrEmpty(b.Id) ? null : store.LedProcs.FirstOrDefault(x => x.Id == b.Id);
    if (!string.IsNullOrEmpty(b.Id) && old == null) return Results.NotFound();
    var host = Clean(b.Host, 120).Trim();
    if (host.Length == 0 || Uri.CheckHostName(host) == UriHostNameType.Unknown) return Bad("Type the processor's IP address, for example 192.168.0.10");
    if (!Nova.Models.Any(m => m.Id == b.Model)) return Bad("Choose the processor model.");
    var steps = new List<LedStep>();
    foreach (var s0 in (b.Schedule ?? new()).Take(24))
    {
        if (!TimeSpan.TryParse(s0.At, out var t) || t < TimeSpan.Zero || t >= TimeSpan.FromDays(1)) return Bad("Each brightness step needs a time such as 07:30.");
        steps.Add(new LedStep { At = t.ToString(@"hh\:mm"), Pct = Math.Clamp(s0.Pct, 0, 100), Days = (s0.Days ?? new()).Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList() });
    }
    var p = new LedProc { Id = old?.Id ?? Store.NewId("led"), Name = Clean(b.Name, 60) is { Length: > 0 } n ? n : host, Model = b.Model, Host = host, Port = b.Port is > 0 and < 65536 ? b.Port : 0,
        Wall = Clean(b.Wall, 40), ScheduleOn = b.ScheduleOn && steps.Count > 0, Schedule = steps.OrderBy(x => x.At).ToList(), Notes = Clean(b.Notes, 500),
        InputNames = (b.InputNames ?? old?.InputNames ?? new()).Take(16).Select(x => Clean(x, 30)).ToList(), PresetNames = (b.PresetNames ?? old?.PresetNames ?? new()).Take(64).Select(x => Clean(x, 30)).ToList() };
    store.SaveLed(p); store.Log(a, "LED", (old == null ? "Added LED processor " : "Changed LED processor ") + p.Name);
    if (old == null || old.Host != p.Host || old.Port != p.Port || old.Model != p.Model) _ = leds.Check(p);
    if (old != null && System.Text.Json.JsonSerializer.Serialize(old.Schedule) != System.Text.Json.JsonSerializer.Serialize(p.Schedule)) leds.Of(p.Id).LastStep = "";
    return Results.Ok(LedView(p));
});
app.MapDelete("/api/led/{id}", (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 3 } a) return Deny(Who(c));
    var p = store.LedProcs.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    store.DeleteLed(id); store.Log(a, "LED", "Removed LED processor " + p.Name); return Results.Ok();
});
// 13 Dec 2026: names for a processor's inputs and presets (operators may rename; the rest of the settings stay admin).
app.MapPut("/api/led/{id}/names", (HttpContext c, string id, JsonObject b) =>
{
    if (Who(c) is not { Level: >= 2 } a) return Deny(Who(c));
    var p = store.LedProcs.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    if (b["inputs"] is JsonArray ia) p.InputNames = ia.Take(16).Select(x => Clean((string?)x, 30)).ToList();
    if (b["presets"] is JsonArray pa) p.PresetNames = pa.Take(64).Select(x => Clean((string?)x, 30)).ToList();
    store.SaveLed(p); store.Log(a, "LED", "Named the inputs and presets of " + p.Name);
    return Results.Ok(LedView(p));
});
app.MapPost("/api/led/{id}/check", async (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 1 }) return Deny(Who(c));
    var p = store.LedProcs.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    await leds.Check(p); return Results.Ok(LedView(p));
});
app.MapPost("/api/led/{id}/{what}", async (HttpContext c, string id, string what, System.Text.Json.Nodes.JsonObject b) =>
{
    if (Who(c) is not { Level: >= 1 } a) return Deny(Who(c));
    var p = store.LedProcs.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    int I(string k) { try { return (int?)b[k] ?? -1; } catch { return -1; } }
    var err = what switch
    {
        "brightness" => I("pct") is var v and >= 0 and <= 100 ? await leds.SetBrightness(a, p, v) : "Brightness is 0 to 100.",
        "display" => (string?)b["mode"] is "normal" or "freeze" or "black" ? await leds.SetDisplay(a, p, (string)b["mode"]!) : "Mode is normal, freeze or black.",
        "preset" => await leds.LoadPreset(a, p, I("n")),
        "input" => await leds.SetInput(a, p, I("layer") < 1 ? 1 : I("layer"), I("input") > 0 ? I("input") : LedProcessors.FindInput(p, (string?)b["input"] ?? "")),
        _ => "unknown"
    };
    return err == "unknown" ? Results.NotFound() : err != null ? Bad(err) : Results.Ok(LedView(p));
});

app.MapGet("/api/ds", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 0 } a) return Deny(Who(c));
    foreach (var e in store.DsEvents.Where(e => e.Until != null && e.Until < DateTime.UtcNow.AddHours(-1)).ToList()) store.DeleteDs("dsevent", e.Id);   // "Play now" that ended
    return Results.Json(DsView(a), Json.Opts);
});
// 12 Dec 2026: "Play now" on chosen screens for a while, over the schedule.
// 15 Dec 2026: time zones a screen can be given, and the account's own (this server's).
app.MapGet("/api/ds/timezones", (HttpContext c) =>
{
    if (Who(c) is not { Level: >= 0 }) return Deny(Who(c));
    var z = TimeZoneInfo.Local; return Results.Ok(new { account = DigitalSignage.Iana(z), accountOff = (int)z.GetUtcOffset(DateTime.UtcNow).TotalMinutes, zones = DigitalSignage.Zones() });
});
// 15 Dec 2026: what a screen plays now and why, every schedule entry that reaches it, and the next changes.
app.MapGet("/api/ds/players/{id}/plan", (HttpContext c, string id, DigitalSignage ds) =>
{
    if (Who(c) is not { Level: >= 1 } a) return Deny(Who(c));
    var p = store.DsPlayers.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    return Results.Ok(ds.Plan(p));
});
System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime at, List<DsEvent> list)> PlayNowUndo = new();
app.MapPost("/api/ds/playnow", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var content = (string?)b["content"] ?? ""; if (content.Length == 0 || !DsContentOk(content)) return Bad("Choose a layout or playlist.");
    // 14 Dec 2026: minutes 0 = until someone stops it.
    var mins = (int?)b["minutes"] is 0 ? 0 : Math.Clamp((int?)b["minutes"] ?? 60, 1, 7 * 1440);
    var e = new DsEvent { Id = Store.NewId("ev"), Content = content, Players = DsIds(b["players"]).Where(id => store.DsPlayers.Any(p => p.Id == id)).ToList(), Groups = DsGroups(b["groups"]), Priority = 11, On = true, Until = mins == 0 ? null : DateTime.UtcNow.AddMinutes(mins) };
    e.Name = "Play now: " + (content.StartsWith("layout:") ? store.DsLayouts.First(l => l.Id == content[7..]).Name : content.StartsWith("kiosk:") ? store.DsKiosks.First(k => k.Id == content[6..]).Name : store.DsPlaylists.First(p => p.Id == content[9..]).Name);
    // 21 Dec 2026 (Adipoly's note 3): a new Play now replaces the earlier one on the same screens, instead of piling up
    // (the earlier ones used to stay active and come back when the newer one was stopped). An earlier Play now on
    // every screen ends when the new one is on every screen too; one on other screens as well goes on for those.
    // What was ended or trimmed is kept for a few minutes, so Undo puts it back exactly.
    var replaced = new List<object>(); var before = new List<DsEvent>();
    bool newAll = e.Players.Count + e.Groups.Count == 0;
    bool covered(string pid) => e.Players.Contains(pid) || (store.DsPlayers.FirstOrDefault(p => p.Id == pid)?.Groups.Any(g => e.Groups.Contains(g, StringComparer.OrdinalIgnoreCase)) ?? false);
    foreach (var old in store.DsEvents.Where(x => x.Priority == 11 && x.On && (x.Until == null || x.Until > DateTime.UtcNow)).ToList())
    {
        bool oldAll = old.Players.Count + old.Groups.Count == 0;
        if (oldAll && !newAll) continue;
        var copy = System.Text.Json.JsonSerializer.Deserialize<DsEvent>(System.Text.Json.JsonSerializer.Serialize(old, Json.Opts), Json.Opts)!;
        if (newAll) { store.DeleteDs("dsevent", old.Id); before.Add(copy); replaced.Add(new { id = old.Id, name = old.Name, ended = true }); continue; }
        var keepP = old.Players.Where(pid => !covered(pid)).ToList();
        var keepG = old.Groups.Where(g => !e.Groups.Contains(g, StringComparer.OrdinalIgnoreCase) && !(store.DsPlayers.Where(p => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase)).All(p => covered(p.Id)) && store.DsPlayers.Any(p => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase)))).ToList();
        if (keepP.Count == old.Players.Count && keepG.Count == old.Groups.Count) continue;
        before.Add(copy);
        if (keepP.Count + keepG.Count == 0) { store.DeleteDs("dsevent", old.Id); replaced.Add(new { id = old.Id, name = old.Name, ended = true }); }
        else { old.Players = keepP; old.Groups = keepG; store.SaveDs(old); replaced.Add(new { id = old.Id, name = old.Name, ended = false }); }
    }
    if (before.Count > 0) { PlayNowUndo[e.Id] = (DateTime.UtcNow, before); foreach (var k in PlayNowUndo.Where(x => x.Value.at < DateTime.UtcNow.AddMinutes(-15)).Select(x => x.Key).ToList()) PlayNowUndo.TryRemove(k, out _); }
    store.SaveDs(e); store.Log(a, "Signage", $"{e.Name} on {(e.Players.Count + e.Groups.Count == 0 ? "every screen" : string.Join(", ", e.Groups.Concat(e.Players.Select(id => store.DsPlayers.First(p => p.Id == id).Name))))} {(mins == 0 ? "until stopped" : $"for {mins} min")}{(replaced.Count > 0 ? $" (replaces {string.Join(", ", before.Select(x => x.Name))})" : "")}");
    var res = System.Text.Json.JsonSerializer.SerializeToNode(e, Json.Opts)!.AsObject(); res["replaced"] = System.Text.Json.JsonSerializer.SerializeToNode(replaced, Json.Opts);
    return Results.Json(res, Json.Opts);
});
// 21 Dec 2026: Undo of a Play now: it stops, and what it replaced comes back as it was.
app.MapPost("/api/ds/playnow/{id}/undo", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (store.DsEvents.FirstOrDefault(x => x.Id == id) is { Priority: 11 } ev) store.DeleteDs("dsevent", ev.Id);
    var back = 0; if (PlayNowUndo.TryRemove(id, out var u)) foreach (var old in u.list) { store.SaveDs(old); back++; }
    store.Log(a, "Signage", back > 0 ? $"Play now undone; {back} earlier Play now back" : "Play now undone");
    return Results.Ok(new { back });
});
List<string> DsGroups(JsonNode? n) => (n as JsonArray)?.Select(x => Clean((string?)x, 60)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToList() ?? new();
List<string> DsIds(JsonNode? n) => (n as JsonArray)?.Select(x => Clean((string?)x, 40)).Where(x => x.Length > 0).Distinct().Take(500).ToList() ?? new();
bool DsContentOk(string c) => c.Length == 0 || (c.StartsWith("layout:") && store.DsLayouts.Any(l => l.Id == c[7..])) || (c.StartsWith("playlist:") && store.DsPlaylists.Any(p => p.Id == c[9..])) || (c.StartsWith("kiosk:") && store.DsKiosks.Any(k => k.Id == c[6..]));
app.MapPost("/api/ds/players/pair", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var p = ds.PairApprove((string?)b["code"] ?? "", Clean((string?)b["name"], 60), DsGroups(b["groups"]), (string?)b["orientation"] ?? "", a);
    return p == null ? Bad("No screen is showing that code. Check the 6 digits on the screen (codes last 30 minutes).") : Results.Json(p, Json.Opts);
});
app.MapPut("/api/ds/players/{id}", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var p = store.DsPlayers.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    if (b["name"] != null) { var n = Clean((string?)b["name"], 60); if (n.Length == 0) return Bad("Name the screen."); p.Name = n; }
    if (b["groups"] != null) p.Groups = DsGroups(b["groups"]);
    if (b["orientation"] != null) p.Orientation = DigitalSignage.Orient((string?)b["orientation"]);
    if (b["default"] != null) { var d = (string?)b["default"] ?? ""; if (!DsContentOk(d)) return Bad("That layout or playlist no longer exists."); p.Default = d; }
    if (b["notes"] != null) p.Notes = Clean((string?)b["notes"], 300);
    if (b["volume"] != null) { try { p.Volume = Math.Clamp((int?)b["volume"] ?? 80, 0, 100); } catch { return Bad("Volume is 0 to 100."); } }
    if (b["quality"] != null)
    {
        var ql = (string?)b["quality"] ?? ""; if (ql is not ("" or "hd")) return Bad("Video quality: the original files, or hd.");
        if (ql == "hd" && !LightVideos.Able) return Bad("This controller has no ffmpeg to make lighter copies.");
        if (ql == "hd" && p.Quality != "hd") app.Services.GetRequiredService<LightVideos>().Retry();
        p.Quality = ql;
    }
    if (b["player"] != null) { var vp = (string?)b["player"] ?? ""; if (vp is not ("" or "native")) return Bad("Video player: standard, or native."); p.Player = vp; }
    if (b["nudge"] != null) p.Nudge = Math.Clamp((int?)b["nudge"] ?? 0, -3000, 3000);
    if (b["chase"] != null) p.Chase = Math.Clamp((int?)b["chase"] ?? -1, -1, 63);
    if (b["watchdog"] != null) p.Watchdog = Math.Clamp((int?)b["watchdog"] ?? 60, 0, 3600);
    if (b["restartAt"] != null) { var r0 = (string?)b["restartAt"] ?? ""; if (r0.Length > 0 && !TimeSpan.TryParseExact(r0, @"hh\:mm", null, out _)) return Bad("Restart time as HH:mm."); p.RestartAt = r0; }
    if (b["audience"] != null) { try { p.Audience = (bool?)b["audience"] ?? false; } catch { return Bad("Audience: on or off."); } }
    if (b["sync"] != null) { var sy = Clean((string?)b["sync"], 40); if (sy.Length > 0 && sy != p.Sync && FreeOff("sync") is IResult fo1) return fo1; p.Sync = sy; }
    if (b["tz"] != null) { var tz = ((string?)b["tz"] ?? "").Trim(); if (tz.Length > 0 && DigitalSignage.FindZone(tz) == null) return Bad("Unknown time zone."); p.Tz = tz.Length > 0 ? DigitalSignage.Iana(DigitalSignage.FindZone(tz)!) : ""; }
    if (b.ContainsKey("span"))
    {
        if (b["span"] is not JsonObject so) p.Span = null;
        else
        {
            int I(string k, int d) { try { return (int?)so[k] ?? d; } catch { return d; } }
            var sp = new DsSpan { Cols = Math.Clamp(I("cols", 1), 1, 8), Rows = Math.Clamp(I("rows", 1), 1, 8) };
            sp.Col = Math.Clamp(I("col", 1), 1, sp.Cols); sp.Row = Math.Clamp(I("row", 1), 1, sp.Rows);
            try { sp.Bezel = Math.Clamp((double?)so["bezel"] ?? 0, 0, 20); } catch { }
            sp.Fit = (string?)so["fit"] is "stretch" or "cover" ? (string)so["fit"]! : "";
            if (sp.Cols * sp.Rows > 1 && FreeOff("wall") is IResult fo2) return fo2;
            p.Span = sp.Cols * sp.Rows > 1 ? sp : null;
        }
    }
    if (b["hours"] is JsonArray hs)
    {
        var list = new List<DsHours>();
        foreach (var h in hs.OfType<JsonObject>().Take(14))
        {
            string On = (string?)h["on"] ?? "", Off = (string?)h["off"] ?? "";
            if (!TimeSpan.TryParseExact(On, @"hh\:mm", null, out _) || !TimeSpan.TryParseExact(Off, @"hh\:mm", null, out _) || On == Off) return Bad("Each screen-hours line needs an on and an off time, for example 08:00 to 22:00.");
            list.Add(new DsHours { On = On, Off = Off, Days = (h["days"] as JsonArray ?? new()).Select(x => { try { return (int?)x ?? -1; } catch { return -1; } }).Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList() });
        }
        p.Hours = list;
    }
    store.SaveDs(p); store.Log(a, "Signage", $"Changed screen {p.Name}");
    return Results.Ok(new { ok = true });
});
app.MapDelete("/api/ds/players/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var p = store.DsPlayers.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    store.DeleteDs("dsplayer", id); store.Log(a, "Signage", $"Removed screen {p.Name}");
    return Results.Ok(new { ok = true });
});
// 24 Dec 2026: screen (display) groups as a list of their own: "+ New group" with its screens, kept while empty,
// renamed everywhere they are used, and deleted (the screens stay). Branch managers (limited to some groups) can't.
List<string> DsAllGroups() => store.Settings.DsGroupNames.Concat(store.DsPlayers.SelectMany(p => p.Groups)).Concat(store.DsEvents.SelectMany(e => e.Groups))
    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g => g, StringComparer.OrdinalIgnoreCase).ToList();
IResult? DsGroupDeny(Actor? a) => a is not { Level: >= 2 } ? Deny(a) : rights.Groups(a) != null ? Results.Json(new { error = "Only someone who looks after every screen can make, rename or delete groups." }, statusCode: 403) : null;
static bool DsRen(List<string>? l, string from, string to)
{
    if (l == null) return false; var i = l.FindIndex(x => string.Equals(x, from, StringComparison.OrdinalIgnoreCase)); if (i < 0) return false;
    l.RemoveAt(i); if (!l.Contains(to, StringComparer.OrdinalIgnoreCase)) l.Insert(i, to); return true;
}
void DsGroupSetScreens(string name, IEnumerable<string>? add, IEnumerable<string>? only)
{
    var set = only?.ToHashSet();
    foreach (var p in store.DsPlayers.ToList())
    {
        var has = p.Groups.Contains(name, StringComparer.OrdinalIgnoreCase);
        var want = set != null ? set.Contains(p.Id) : has || (add?.Contains(p.Id) ?? false);
        if (want && !has) { p.Groups.Add(name); store.SaveDs(p); }
        else if (!want && has) { p.Groups.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); store.SaveDs(p); }
    }
}
app.MapPost("/api/ds/groups", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (DsGroupDeny(a) is { } no) return no;
    var name = Clean((string?)b["name"], 60).Trim(); if (name.Length == 0) return Bad("Name the group.");
    var ids = DsIds(b["players"]).Where(id => store.DsPlayers.Any(p => p.Id == id)).ToList();
    var exists = DsAllGroups().FirstOrDefault(g => string.Equals(g, name, StringComparison.OrdinalIgnoreCase));
    if (exists != null && b["merge"]?.GetValue<bool>() != true) return Bad($"There is already a group called {exists}.");
    name = exists ?? name;
    var st = store.Settings; if (!st.DsGroupNames.Contains(name, StringComparer.OrdinalIgnoreCase)) { st.DsGroupNames.Add(name); store.SaveSettings(st); }
    DsGroupSetScreens(name, ids, null);
    return Results.Json(new { name, screens = store.DsPlayers.Count(p => p.Groups.Contains(name, StringComparer.OrdinalIgnoreCase)) });
});
app.MapPut("/api/ds/groups/{name}/screens", (HttpContext c, string name, JsonObject b) =>
{
    var a = Who(c); if (DsGroupDeny(a) is { } no) return no;
    var g = DsAllGroups().FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); if (g == null) return Results.NotFound();
    DsGroupSetScreens(g, null, DsIds(b["players"]).Where(id => store.DsPlayers.Any(p => p.Id == id)));
    var st = store.Settings; if (!st.DsGroupNames.Contains(g, StringComparer.OrdinalIgnoreCase)) { st.DsGroupNames.Add(g); store.SaveSettings(st); }
    return Results.Json(new { name = g, screens = store.DsPlayers.Count(p => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase)) });
});
app.MapPost("/api/ds/groups/rename", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (DsGroupDeny(a) is { } no) return no;
    var from = DsAllGroups().FirstOrDefault(x => string.Equals(x, (string?)b["from"] ?? "", StringComparison.OrdinalIgnoreCase)); if (from == null) return Results.NotFound();
    var to = Clean((string?)b["to"], 60).Trim(); if (to.Length == 0) return Bad("Name the group.");
    if (!string.Equals(from, to, StringComparison.OrdinalIgnoreCase) && DsAllGroups().Any(x => string.Equals(x, to, StringComparison.OrdinalIgnoreCase))) return Bad($"There is already a group called {to}.");
    // Everywhere a group name is kept: screens, schedules and Play now, alerts, alert feeds, ad campaigns and rates,
    // report mails, contacts, and the screens of branch managers.
    foreach (var p in store.DsPlayers.ToList()) if (DsRen(p.Groups, from, to)) store.SaveDs(p);
    foreach (var e in store.DsEvents.ToList()) if (DsRen(e.Groups, from, to)) store.SaveDs(e);
    foreach (var x in store.DsAlerts.ToList()) if (DsRen(x.Groups, from, to)) store.SaveDs(x);
    var st = store.Settings;
    DsRen(st.DsGroupNames, from, to); if (!st.DsGroupNames.Contains(to, StringComparer.OrdinalIgnoreCase)) st.DsGroupNames.Add(to);
    foreach (var f in st.DsAlertFeeds) DsRen(f.Groups, from, to);
    foreach (var k in st.DsCampaigns) DsRen(k.Groups, from, to);
    foreach (var r in st.DsAds.Rates) if (string.Equals(r.Group, from, StringComparison.OrdinalIgnoreCase)) r.Group = to;
    DsRen(st.DsReportMail.Groups, from, to);
    foreach (var ct in st.DsNotify.Contacts) DsRen(ct.Groups, from, to);
    store.SaveSettings(st);
    foreach (var u in store.Users.ToList()) if (DsRen(u.SignGroups, from, to)) store.SaveUser(u);
    return Results.Json(new { name = to });
});
app.MapDelete("/api/ds/groups/{name}", (HttpContext c, string name) =>
{
    var a = Who(c); if (DsGroupDeny(a) is { } no) return no;
    var g = DsAllGroups().FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); if (g == null) return Results.NotFound();
    bool In(List<string>? l) => l?.Contains(g, StringComparer.OrdinalIgnoreCase) ?? false;
    var st = store.Settings;
    // Something aimed at only this group would fall back to every screen, so those are changed first, by the person.
    var used = store.DsEvents.Where(e => In(e.Groups)).Select(e => "schedule " + e.Name)
        .Concat(store.DsAlerts.Where(x => (x.Until == null || x.Until > DateTime.UtcNow) && In(x.Groups)).Select(x => "alert " + x.Text))
        .Concat(st.DsAlertFeeds.Where(f => In(f.Groups)).Select(f => "alert feed " + f.Name))
        .Concat(st.DsCampaigns.Where(k => In(k.Groups)).Select(k => "ad campaign " + k.Name))
        .Concat(In(st.DsReportMail.Groups) ? new[] { "the weekly report mail" } : Array.Empty<string>())
        .Concat(st.DsNotify.Contacts.Where(ct => In(ct.Groups)).Select(ct => "contact " + ct.Name))
        .Concat(store.Users.Where(u => In(u.SignGroups)).Select(u => "user " + u.Name)).ToList();
    if (used.Count > 0) return Bad($"{g} is still used by {string.Join(", ", used.Take(3))}{(used.Count > 3 ? $" and {used.Count - 3} more" : "")}. Change those first, so nothing falls back to every screen.");
    var ids = store.DsPlayers.Where(p => In(p.Groups)).Select(p => p.Id).ToList();
    DsGroupSetScreens(g, null, Array.Empty<string>());
    st.DsGroupNames.RemoveAll(x => string.Equals(x, g, StringComparison.OrdinalIgnoreCase)); store.SaveSettings(st);
    return Results.Json(new { name = g, players = ids });
});
app.MapPost("/api/ds/players/{id}/cmd", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var p = store.DsPlayers.FirstOrDefault(x => x.Id == id); if (p == null) return Results.NotFound();
    var cmd = (string?)b["cmd"] ?? "";
    if (cmd is not ("reload" or "shot" or "identify" or "restart" or "log" or "update" or "wake" or "sync" or "cleanup")) return Bad("Unknown command.");
    if (cmd is "reload" or "restart" or "update" or "cleanup" && a.Level < 2) return Deny(a);
    if (cmd == "cleanup") store.Log(a, "Signage", $"Cleaned up the storage of screen {p.Name}");
    if (cmd == "update" && !File.Exists(signApk) && !File.Exists(signWin)) return Bad("The player apps are not on this controller.");
    ds.Command(id, cmd);
    if (cmd is "reload" or "restart" or "update") store.Log(a, "Signage", cmd switch { "reload" => "Reloaded", "restart" => "Restarted the player on", _ => "Sent the player app update to" } + $" screen {p.Name}");
    return Results.Ok(new { ok = true });
});
// 15 Dec 2026: update every screen's player app from the console (only those with an older app), or the chosen ones.
// 18 Dec 2026: the console's Help button asks the Hipersign assistant. The controller proves who it is with its own
// signed licence key and machine ID (never a password); the portal answers only licensed controllers.
app.MapPost("/api/support/ask", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var key = store.Settings.LicenceKey; if (string.IsNullOrEmpty(key)) return Results.Json(new { error = "The assistant is for licensed controllers. Activate the licence first (System → Licence), or contact Hipersign support." }, statusCode: 403);
    var url = (Environment.GetEnvironmentVariable("SUPPORT_URL") ?? "https://signpro.hipersign.com").TrimEnd('/') + "/support/client";
    var body = new JsonObject { ["messages"] = b["messages"]?.DeepClone(), ["version"] = typeof(Licence).Assembly.GetName().Version?.ToString(3) ?? "" };
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
        var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Add("X-Hipersign-Licence", key); req.Headers.Add("X-Hipersign-Machine", Licence.MachineId());
        var r = await http.SendAsync(req); var t = await r.Content.ReadAsStringAsync();
        return Results.Content(t.Length > 0 ? t : "{\"error\":\"No answer.\"}", "application/json", System.Text.Encoding.UTF8, (int)r.StatusCode);
    }
    catch (Exception) { return Results.Json(new { error = "The Hipersign assistant could not be reached. It needs internet; check the controller's connection, or contact Hipersign support." }, statusCode: 502); }
});
app.MapPost("/api/ds/players/update", (HttpContext c, JsonObject b, DigitalSignage ds) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (!File.Exists(signApk) && !File.Exists(signWin)) return Bad("The player apps are not on this controller.");
    var ids = (b["ids"] as JsonArray)?.Select(x => (string?)x ?? "").Where(x => x.Length > 0).ToList();
    var (sent, ask) = ds.UpdatePlayers(ids is { Count: > 0 } ? ids : null);
    store.Log(a, "Signage", $"Sent the player app update to {sent} screen{(sent == 1 ? "" : "s")}");
    return Results.Ok(new { sent, ask, android = File.Exists(signApk) ? "1.0." + DigitalSignage.AppsBuild : null, windows = File.Exists(signWin) ? "0.9." + DigitalSignage.AppsBuild : null });
});
app.MapGet("/api/ds/players/{id}/log", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var l = ds.LiveOf(id); return Results.Ok(new { at = l?.LogAt?.ToString("o"), lines = l?.Log ?? Array.Empty<string>() });
});
app.MapGet("/api/ds/players/{id}/shot", (HttpContext c, string id) =>
{
    if (Who(c) is not { Level: >= 0 }) return Deny(Who(c));
    c.Response.Headers.CacheControl = "no-store";
    return ds.ShotPath(id) is string f ? Results.File(f, "image/jpeg") : Results.NotFound();
});
// 12 Dec 2026: a designer slide as it may be stored: numbers in range, colours as #rrggbb, pictures that exist.
DsDesign? DsCleanDesign(DsDesign? d)
{
    if (d == null) return null;
    bool Pic(string? id) => !string.IsNullOrEmpty(id) && store.Sources.Any(s => s.Id == id && s.Type == SourceTypes.Image);
    double P(double v, double lo, double hi) => double.IsFinite(v) ? Math.Round(Math.Clamp(v, lo, hi), 2) : lo;
    string Col(string? c, string def) => string.IsNullOrEmpty(c) ? def : DsColor(c, def);
    var o = new DsDesign { Name = Clean(d.Name, 120), W = Math.Clamp(d.W, 320, 15360), H = Math.Clamp(d.H, 180, 15360), Bg = DsColor(d.Bg, "#0f2a5c"), BgSrc = Pic(d.BgSrc) ? d.BgSrc : "", BgDim = Math.Clamp(d.BgDim, 0, 85) };
    foreach (var e in (d.Els ?? new()).Take(60))
    {
        if (e.Type is not ("text" or "prices" or "image" or "logo" or "qr" or "shape")) continue;
        o.Els.Add(new DsEl { Id = Clean(e.Id, 20) is { Length: > 0 } eid ? eid : Store.NewId("e"), Type = e.Type, X = P(e.X, -50, 150), Y = P(e.Y, -50, 150), W = P(e.W, 0.5, 200), H = P(e.H, 0.5, 200),
            Text = Clean(e.Text, 2000), Src = Pic(e.Src) ? e.Src : "", Url = Clean(e.Url, 500), Color = Col(e.Color, "#ffffff"), Fill = Col(e.Fill, ""), Accent = Col(e.Accent, ""),
            Size = P(e.Size, 0.5, 60), Align = e.Align is "left" or "center" or "right" ? e.Align : "left", Valign = e.Valign is "top" or "middle" or "bottom" ? e.Valign : "middle",
            Weight = e.Weight is 400 or 600 or 700 or 800 ? e.Weight : 600, Font = e.Font is "brand" or "poppins" or "noto" or "playfair" or "bebas" ? e.Font : "brand", Fit = e.Fit is "contain" ? "contain" : "cover",
            Radius = P(e.Radius, 0, 50), Opacity = P(e.Opacity, 5, 100), Shadow = e.Shadow,
            Rows = (e.Rows ?? new()).Take(30).Select(r => new DsPrice { Name = Clean(r.Name, 120), Price = Clean(r.Price, 40), Note = Clean(r.Note, 160) }).ToList() });
    }
    return o;
}
// 12 Dec 2026: a widget as it may be stored.
// 13 Dec 2026, smart content: a rule on a playlist item, cleaned (null when it is not complete).
DsWhen? DsCleanWhen(DsWhen w) => DsCleanWhen1(w, true);
DsWhen? DsCleanWhen1(DsWhen w, bool top)
{
    var hmOk = (string x) => System.Text.RegularExpressions.Regex.IsMatch(x ?? "", @"^([01]\d|2[0-3]):[0-5]\d$");
    var textOp = w.Op is "is" or "isnot";
    var r = new DsWhen { Kind = w.Kind, Op = w.Op == "below" ? "below" : "above", Value = Math.Clamp(double.IsFinite(w.Value) ? w.Value : 0, -60, 100000) };
    switch (w.Kind)
    {
        case "weather": if (w.Is is not ("rain" or "clear" or "cloudy" or "snow" or "storm" or "fog")) return null; r.Is = w.Is; break;
        case "temp": break;
        case "aqi": r.Value = Math.Clamp(r.Value, 0, 500); break;   // 18 Dec 2026 (R3): air quality (US AQI) where the screens are
        case "counter":
            r.Name = Clean(w.Name, 40); if (r.Name.Length == 0) return null;
            if (textOp) { r.Op = w.Op; r.Text = Clean(w.Text, 80); r.Value = 0; }   // R3: a value is / is not a word ("Fire drill", "Open")
            break;
        case "sheet":   // R3: a cell of a sheet published to the web
            r.Url = SignageFeeds.SheetUrl(Clean(w.Url, 1000));
            if (!Uri.TryCreate(r.Url, UriKind.Absolute, out var su) || su.Scheme is not ("https" or "http")) return null;
            r.Cell = Clean(w.Cell, 6).ToUpperInvariant(); if (!System.Text.RegularExpressions.Regex.IsMatch(r.Cell, "^[A-L][1-9][0-9]{0,2}$")) return null;
            if (textOp) { r.Op = w.Op; r.Text = Clean(w.Text, 80); r.Value = 0; }
            break;
        case "audience": break;
        case "time": if (!hmOk(w.From) || !hmOk(w.To) || w.From == w.To) return null; r.From = w.From; r.To = w.To; r.Days = (w.Days ?? new()).Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList(); break;
        default: return null;
    }
    if (top && w.Also is { Count: > 0 })
    {
        var more = new List<DsWhen>();
        foreach (var x in w.Also.Take(3)) { if (DsCleanWhen1(x, false) is not { } cx) return null; more.Add(cx); }
        r.Also = more;
    }
    return r;
}
// 16 Dec 2026 (R1): what the Sign Pro Cloud free plan leaves out answers 402 with the reason and "upgrade".
IResult? FreeOff(string feature) => licence.FreeBlock(feature) is string m ? Results.Json(new { error = m, upgrade = true }, statusCode: 402) : null;
// Content storage on Sign Pro Cloud: (used, limit, largest file); no limit off the cloud.
(long used, long limit, long perFile) CloudStorage()
{
    if (!ServerRole.Cloud) return (0, 0, 0);
    var used = Directory.Exists(store.MediaDir) ? new DirectoryInfo(store.MediaDir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(x => x.Length) : 0;
    if (licence.SignFree) return (used, ServerRole.FreeBytes, ServerRole.FreeFileBytes);
    var st = licence.ProductState("signage");
    return (used, st.State == "licensed" && st.Qty > 0 ? st.Qty * ServerRole.CloudBytesPerScreen : 0, 0);
}
var DsWidgetTypes = new HashSet<string> { "clock", "countdown", "weather", "rss", "sheet", "youtube", "qr", "counter",
    "dashboard", "prayer", "dates", "rates", "ticker", "events", "rooms", "slides", "social", "people", "menu", "worldclock", "safety", "notices", "schedule" };
foreach (var t in DsWidgetsR2.Types) DsWidgetTypes.Add(t);   // 18 Dec 2026 (R2)
foreach (var t in DsWidgetsR4.Types) DsWidgetTypes.Add(t);   // 18 Dec 2026 (R4)
(DsWidget?, string?) DsCleanWidget(DsWidget? w)
{
    if (w == null || !DsWidgetTypes.Contains(w.Type)) return (null, "Choose what the widget shows.");
    var o = new DsWidget { Type = w.Type, Title = Clean(w.Title, 120), Bg = DsColor(w.Bg, "#0f2a5c"), Fg = DsColor(w.Fg, "#ffffff"), Accent = DsColor(w.Accent, "#f2a20c"), H24 = w.H24, Sound = w.Type == "youtube" && w.Sound, Caption = Clean(w.Caption, 200) };
    // 16 Dec 2026 (R1): the newer widgets have their own checks.
    if (DsWidgetsR1.Clean(w, o) is string bad) return (null, bad);
    if (DsWidgetsR2.Clean(w, o) is string bad2) return (null, bad2);
    if (DsWidgetsR4.Clean(w, o, id => store.Sources.Any(x => x.Id == id && x.Type == SourceTypes.Image)) is string bad4) return (null, bad4);
    bool Web(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && (x.Scheme == "https" || x.Scheme == "http");
    switch (o.Type)
    {
        case "countdown":
            if (!DateTime.TryParse(w.To, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var to)) return (null, "Choose the date and time the countdown runs to.");
            o.To = to.ToString("yyyy-MM-ddTHH:mm"); o.DoneText = Clean(w.DoneText, 200); break;
        case "weather":
            if (!double.IsFinite(w.Lat) || !double.IsFinite(w.Lon) || Math.Abs(w.Lat) > 90 || Math.Abs(w.Lon) > 180 || (w.Lat == 0 && w.Lon == 0)) return (null, "Search for the city and choose it from the list.");
            o.Lat = Math.Round(w.Lat, 4); o.Lon = Math.Round(w.Lon, 4); o.Place = Clean(w.Place, 120); break;
        case "rss": case "sheet": case "youtube": case "qr":
            var u = Clean(w.Url, 1000); if (o.Type == "sheet") u = SignageFeeds.SheetUrl(u);
            if (o.Type == "qr" ? u.Length == 0 : !Web(u)) return (null, o.Type == "qr" ? "Type the link or text for the QR code." : "Type the whole address, starting with https://");
            if (o.Type == "youtube" && DsYouTubeId(u) == null) return (null, "That is not a YouTube video link.");
            o.Url = u; break;
        case "counter":
            o.Name = Clean(w.Name, 40); if (o.Name.Length == 0) return (null, "Name the counter, for example Counter 1."); break;
    }
    return (o, null);
}
static string? DsYouTubeId(string u)
{
    var m = System.Text.RegularExpressions.Regex.Match(u, @"(?:youtube\.com/(?:watch\?(?:.*&)?v=|embed/|shorts/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})");
    return m.Success ? m.Groups[1].Value : null;
}
// 19 Dec 2026: a kiosk's design, every value kept within what the player draws.
DsKDesign DsKDesignClean(DsKDesign? d)
{
    d ??= new DsKDesign();
    string One(string? v, string dflt, params string[] ok) => ok.Contains(v ?? "") ? v! : dflt;
    return new DsKDesign
    {
        Shape = One(d.Shape, "any", "any", "landscape", "portrait"), Theme = Clean(d.Theme ?? "", 30), Style = One(d.Style, "tile", "tile", "glass", "outline", "card", "list", "picture"),
        Columns = Math.Clamp(d.Columns, 0, 6), Hero = d.Hero, Corners = One(d.Corners, "soft", "square", "soft", "round"), Gap = One(d.Gap, "normal", "tight", "normal", "wide"),
        TextPct = Math.Clamp(d.TextPct <= 0 ? 100 : d.TextPct, 70, 150), IconPct = Math.Clamp(d.IconPct <= 0 ? 100 : d.IconPct, 50, 200),
        Font = One(d.Font, "system", "system", "rounded", "serif", "condensed"), Align = One(d.Align, "center", "center", "left"), Clock = d.Clock,
        Banner = store.Sources.Any(s => s.Id == d.Banner && s.Type == SourceTypes.Image) ? d.Banner : "", Bg2 = d.Bg2 is { Length: > 0 } ? DsColor(d.Bg2, "") : "",
        Dim = Math.Clamp(d.Dim, 0, 80), Footer = Clean(d.Footer ?? "", 160), HomePos = One(d.HomePos, "bottom-left", "bottom-left", "bottom-center", "bottom-right", "top-left", "top-right"),
        HomeLabel = Clean(d.HomeLabel ?? "", 30), Hint = Clean(d.Hint ?? "", 80), Motion = One(d.Motion, "rise", "none", "fade", "rise", "pop"),
        IdleWarn = d.IdleWarn, Reach = d.Reach, BackLabel = Clean(d.BackLabel ?? "", 30), WarnText = Clean(d.WarnText ?? "", 80), Search = d.Search,
    };
}
// 24 Dec 2026: a kiosk's buttons and its other pages, checked. draft (the editor's live preview): nothing is refused,
// and only pages and information cards open (the rest needs saving first).
string? DsKioskButtons(DsKiosk b, bool draft, out List<DsKButton> buttons, out List<DsKPage> pages)
{
    pages = new(); buttons = new();
    var src = (b.Pages ?? new()).Where(p => p != null).Take(12).ToList();
    var ids = src.Select(p => string.IsNullOrEmpty(p.Id) ? "" : Clean(p.Id, 20)).ToList();
    for (int i = 0; i < ids.Count; i++) if (ids[i].Length == 0 || ids.IndexOf(ids[i]) != i) ids[i] = Store.NewId("kp");
    DsKInfo? Info(DsKInfo? x) => x == null ? null : new DsKInfo { Text = Clean((x.Text ?? "").Replace("\r", ""), 1500), Price = Clean(x.Price ?? "", 40), Where = Clean(x.Where ?? "", 120),
        Picture = store.Sources.Any(s => s.Id == x.Picture && s.Type == SourceTypes.Image) ? x.Picture : "", Qr = Clean(x.Qr ?? "", 500), QrLabel = Clean(x.QrLabel ?? "", 60) };
    string? One(List<DsKButton>? list, List<DsKButton> into, string where)
    {
        int n = 0;
        foreach (var x in (list ?? new()).Where(x => x != null).Take(24))
        {
            var label = Clean(x.Label ?? "", 40); n++;
            if (label.Length == 0) { if (draft) continue; return $"Every button needs a label{where}."; }
            var t = (x.Target ?? "").Trim(); var info = Info(x.Info);
            bool bad = t.StartsWith("page:") ? !ids.Contains(t[5..]) : t == "info:" ? info == null || (info.Text.Length == 0 && info.Picture.Length == 0 && info.Qr.Length == 0) :
                t.StartsWith("playlist:") ? !store.DsPlaylists.Any(p => p.Id == t[9..]) : t.StartsWith("media:") ? !store.Sources.Any(s => s.Id == t[6..]) :
                t.StartsWith("web:") ? !Uri.TryCreate(t[4..], UriKind.Absolute, out var wu) || (wu.Scheme != "http" && wu.Scheme != "https") : true;
            if (bad && !draft) return t == "info:" ? $"Write the information card of the button {label}{where}." : $"Choose what the button {label}{where} opens.";
            if (draft && !(t.StartsWith("page:") && !bad) && !(t == "info:" && !bad)) t = "";
            into.Add(new DsKButton { Id = string.IsNullOrEmpty(x.Id) ? Store.NewId("kb") : Clean(x.Id, 20), Label = label, Sub = Clean(x.Sub ?? "", 80), Icon = Clean(x.Icon ?? "", 8),
                Image = store.Sources.Any(s => s.Id == x.Image && s.Type == SourceTypes.Image) ? x.Image : "", Color = x.Color is { Length: > 0 } ? DsColor(x.Color, "") : "",
                Target = t.Length > 600 ? t[..600] : t, Info = t == "info:" ? info : null });
        }
        return null;
    }
    if (One(b.Buttons, buttons, "") is string e1) return e1;
    if (buttons.Count == 0 && !draft) return "Add at least one button.";
    for (int i = 0; i < src.Count; i++)
    {
        var p = new DsKPage { Id = ids[i], Title = Clean(src[i].Title ?? "", 80), Subtitle = Clean(src[i].Subtitle ?? "", 160) };
        var where = $" on the page {(p.Title.Length > 0 ? p.Title : (i + 1).ToString())}";
        if (One(src[i].Buttons, p.Buttons, where) is string e2) return e2;
        if (p.Buttons.Count == 0 && !draft) return $"Add at least one button{where}.";
        pages.Add(p);
    }
    return null;
}
static string DsColor(string? s, string d) => System.Text.RegularExpressions.Regex.IsMatch(s ?? "", "^#[0-9a-fA-F]{6}$") ? s! : d;
static string DsDate(string? s) => DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _) ? s! : "";
static string DsTime(string? s) => TimeSpan.TryParseExact(s ?? "", "hh\\:mm", null, out _) ? s! : "";
app.MapPut("/api/ds/playlists", (HttpContext c, DsPlaylist b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var name = Clean(b.Name, 80); if (name.Length == 0) return Bad("Name the playlist.");
    var old = string.IsNullOrEmpty(b.Id) ? null : store.DsPlaylists.FirstOrDefault(x => x.Id == b.Id);
    if (!string.IsNullOrEmpty(b.Id) && old == null) return Results.NotFound();
    var items = new List<DsItem>();
    foreach (var i in (b.Items ?? new()).Take(500))
    {
        var it = new DsItem { Id = string.IsNullOrEmpty(i.Id) ? Store.NewId("di") : Clean(i.Id, 20), Kind = i.Kind is "media" or "web" or "text" or "playlist" or "design" or "widget" or "live" or "ads" ? i.Kind : "media", Refresh = Math.Clamp(i.Refresh, 0, 1440), Zoom = i.Zoom is >= 25 and <= 400 ? i.Zoom : 100, Scroll = Math.Clamp(i.Scroll, 0, 20000),
            Src = Clean(i.Src, 40), Url = Clean(i.Url, 1000), Title = Clean(i.Title, 120), Text = Clean(i.Text, 600), Bg = DsColor(i.Bg, "#0f2a5c"), Fg = DsColor(i.Fg, "#ffffff"),
            Secs = Math.Clamp(i.Secs, 0, 86400), Transition = i.Transition is "fade" or "slide" or "none" or "slide-right" or "slide-up" or "slide-down" or "push" or "zoom" or "zoom-out" or "wipe" or "flip" ? i.Transition : "fade", Fit = i.Fit is "auto" or "blur" or "cover" or "contain" or "stretch" ? i.Fit : "auto",
            Mute = i.Mute, From = DsDate(i.From), Until = DsDate(i.Until) };
        if (it.Kind == "media" && !store.Sources.Any(s => s.Id == it.Src && s.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document)) return Bad("A picture, video or PDF in the playlist is no longer in the media library.");
        if (it.Kind == "web" && !Uri.TryCreate(it.Url, UriKind.Absolute, out var u)) return Bad("Type the whole web address, starting with https://");
        if (it.Kind == "web" && Canva.Is(it.Url)) { var (cu, ce) = Canva.Embed(it.Url); if (cu == null) return Bad(ce!); it.Url = cu; }   // 18 Dec 2026 (R3): Canva import
        if (it.Kind == "playlist" && (it.Src == b.Id || !store.DsPlaylists.Any(p => p.Id == it.Src))) return Bad("A playlist inside the playlist is missing (or is the playlist itself).");
        if (it.Kind == "text" && it.Title.Length == 0 && it.Text.Length == 0) return Bad("A text slide needs a title or text.");
        if (it.Kind == "design") { if (DsCleanDesign(i.Design) is not { } dd) return Bad("A designed slide is empty or damaged."); it.Design = dd; it.Title = dd.Name; }
        it.Proof = i.Proof;
        if (i.When != null) { if (DsCleanWhen(i.When) is not { } wn) return Bad("A rule on an item is not complete: choose what it waits for."); it.When = wn; }
        if (it.Kind == "widget")
        {
            var (wg, werr) = DsCleanWidget(i.Widget); if (wg == null) return Bad(werr!); it.Widget = wg;
            // The widget's own title is shown on screen only when one was typed; the playlist and reports always have a name.
            it.Title = wg.Title.Length > 0 ? wg.Title : wg.Type switch { "clock" => "Clock", "countdown" => "Countdown", "weather" => "Weather: " + wg.Place, "rss" => "News", "sheet" => "Table", "youtube" => "YouTube video", "qr" => "QR code", _ => "Now serving: " + wg.Name };
        }
        // 18 Dec 2026 (R3): live input: a capture stick, an HLS stream, an IP camera (RTSP, through this controller) or YouTube Live.
        if (it.Kind == "live")
        {
            it.Text = i.Text is "capture" or "hls" or "rtsp" or "youtube" ? i.Text : "capture";
            if (it.Text == "capture") it.Url = Clean(i.Url, 60);   // optional: part of the capture device's name
            else if (it.Text == "hls" && !(Uri.TryCreate(it.Url, UriKind.Absolute, out var hu) && hu.Scheme is "http" or "https")) return Bad("Paste the stream's address (an .m3u8 link), starting with https://");
            else if (it.Text == "rtsp" && !(Uri.TryCreate(it.Url, UriKind.Absolute, out var ru) && ru.Scheme is "rtsp" or "rtsps")) return Bad("Paste the camera's stream address, starting with rtsp://");
            else if (it.Text == "youtube" && !System.Text.RegularExpressions.Regex.IsMatch(it.Url, @"(youtube\.com/(watch\?(.*&)?v=|embed/|live/)|youtu\.be/)[A-Za-z0-9_-]{11}")) return Bad("Paste the YouTube Live link (youtube.com/live/… or youtube.com/watch?v=…).");
            if (it.Title.Length == 0) it.Title = it.Text switch { "capture" => "Live input", "hls" => "Live stream", "rtsp" => "Camera", _ => "YouTube Live" };
        }
        if (it.Kind != "media" && it.Kind != "live" && it.Secs == 0) it.Secs = 10;
        items.Add(it);
    }
    var pl = old ?? new DsPlaylist { Id = Store.NewId("pl") };
    pl.Name = name; pl.Items = items; pl.Shuffle = b.Shuffle; pl.Updated = DateTime.UtcNow; pl.By = a.Name;
    store.SaveDs(pl); store.Log(a, "Signage", $"{(old == null ? "Created" : "Saved")} playlist {pl.Name} ({items.Count} items)");
    hooks.Fire("content.published", new { playlist = new { pl.Id, pl.Name, items = items.Count, by = a.Name, created = old == null } });   // 18 Dec 2026 (R3)
    return Results.Json(pl, Json.Opts);
});
app.MapPut("/api/ds/layouts", (HttpContext c, DsLayout b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var name = Clean(b.Name, 80); if (name.Length == 0) return Bad("Name the layout.");
    var old = string.IsNullOrEmpty(b.Id) ? null : store.DsLayouts.FirstOrDefault(x => x.Id == b.Id);
    if (!string.IsNullOrEmpty(b.Id) && old == null) return Results.NotFound();
    var zones = new List<DsZone>();
    foreach (var z in (b.Zones ?? new()).Take(16))
    {
        var zz = new DsZone { Id = string.IsNullOrEmpty(z.Id) ? Store.NewId("z") : Clean(z.Id, 20), Name = Clean(z.Name, 40), Kind = z.Kind is "playlist" or "ticker" or "clock" or "text" ? z.Kind : "playlist",
            X = Math.Clamp(z.X, 0, 100), Y = Math.Clamp(z.Y, 0, 100), Playlist = Clean(z.Playlist, 40), Text = Clean(z.Text, 1000), Bg = DsColor(z.Bg, "#000000"), Fg = DsColor(z.Fg, "#ffffff") };
        zz.W = Math.Clamp(z.W, 1, 100 - zz.X); zz.H = Math.Clamp(z.H, 1, 100 - zz.Y);
        if (zz.Kind == "playlist" && zz.Playlist.Length > 0 && !store.DsPlaylists.Any(p => p.Id == zz.Playlist)) return Bad($"The playlist chosen for {zz.Name} no longer exists.");
        zones.Add(zz);
    }
    if (zones.Count == 0) return Bad("A layout needs at least one part.");
    var l = old ?? new DsLayout { Id = Store.NewId("ly") };
    l.Name = name; l.Template = Clean(b.Template, 30); l.Width = Math.Clamp(b.Width <= 0 ? 1920 : b.Width, 320, 15360); l.Height = Math.Clamp(b.Height <= 0 ? 1080 : b.Height, 180, 15360); l.Shape = l.Height > l.Width ? "portrait" : "landscape"; l.Bg = DsColor(b.Bg, "#000000"); l.Zones = zones; l.Updated = DateTime.UtcNow;
    store.SaveDs(l); store.Log(a, "Signage", $"{(old == null ? "Created" : "Saved")} layout {l.Name}");
    return Results.Json(l, Json.Opts);
});
// 13 Dec 2026, Sign Pro 3 part 2: touch kiosks.
app.MapPut("/api/ds/kiosks", (HttpContext c, DsKiosk b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("kiosk") is IResult foK) return foK;
    var name = Clean(b.Name, 80); if (name.Length == 0) return Bad("Name the kiosk.");
    var old = string.IsNullOrEmpty(b.Id) ? null : store.DsKiosks.FirstOrDefault(x => x.Id == b.Id);
    if (!string.IsNullOrEmpty(b.Id) && old == null) return Results.NotFound();
    if (b.Attract.Length > 0 && !store.DsPlaylists.Any(p => p.Id == b.Attract)) return Bad("The attract playlist no longer exists.");
    if (DsKioskButtons(b, false, out var btns, out var kpages) is string kerr) return Bad(kerr);
    var k = old ?? new DsKiosk { Id = Store.NewId("ki") };
    k.Name = name; k.Title = Clean(b.Title, 80); k.Subtitle = Clean(b.Subtitle, 160); k.Bg = DsColor(b.Bg, "#0f172a"); k.Fg = DsColor(b.Fg, "#ffffff"); k.Accent = DsColor(b.Accent, "#125aa7");
    k.BgSrc = store.Sources.Any(s => s.Id == b.BgSrc) ? b.BgSrc : ""; k.Logo = b.Logo; k.Attract = b.Attract; k.IdleSecs = Math.Clamp(b.IdleSecs <= 0 ? 60 : b.IdleSecs, 10, 3600); k.Buttons = btns; k.Pages = kpages; k.Design = DsKDesignClean(b.Design); k.Updated = DateTime.UtcNow;
    var kLangs = new[] { "", "en", "ar", "zh", "hi", "ml", "ta", "fr", "es", "de", "ru", "tr", "ur" };
    k.Lang = kLangs.Contains(b.Lang ?? "") ? b.Lang ?? "" : "";
    k.Langs = (b.Langs ?? new()).Where(x => x != null && Clean(x.Label ?? "", 30).Length > 0 && x.Kiosk != k.Id && store.DsKiosks.Any(o => o.Id == x.Kiosk)).Take(4)
        .Select(x => new DsKLang { Label = Clean(x.Label, 30), Kiosk = x.Kiosk }).ToList();
    store.SaveDs(k); store.Log(a, "Signage", $"{(old == null ? "Created" : "Saved")} kiosk {k.Name}");
    return Results.Json(k, Json.Opts);
});
app.MapPut("/api/ds/schedule", (HttpContext c, DsEvent b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (!DsContentOk(b.Content) || b.Content.Length == 0) return Bad("Choose a layout or playlist to play.");
    var old = string.IsNullOrEmpty(b.Id) ? null : store.DsEvents.FirstOrDefault(x => x.Id == b.Id);
    if (!string.IsNullOrEmpty(b.Id) && old == null) return Results.NotFound();
    var e = old ?? new DsEvent { Id = Store.NewId("ev") };
    e.Name = Clean(b.Name, 80); e.Content = b.Content;
    e.Players = (b.Players ?? new()).Where(id => store.DsPlayers.Any(p => p.Id == id)).Distinct().ToList();
    e.Groups = (b.Groups ?? new()).Select(g => Clean(g, 60)).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    e.Days = (b.Days ?? new()).Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList();
    e.From = DsTime(b.From); e.To = DsTime(b.To); e.StartDate = DsDate(b.StartDate); e.EndDate = DsDate(b.EndDate);
    if (e.StartDate.Length > 0 && e.EndDate.Length > 0 && string.CompareOrdinal(e.EndDate, e.StartDate) < 0) return Bad("The last day is before the first day.");
    e.Priority = Math.Clamp(b.Priority, 1, 10); e.On = b.On;
    if (e.Name.Length == 0) e.Name = (e.Content.StartsWith("layout:") ? store.DsLayouts.First(l => l.Id == e.Content[7..]).Name : e.Content.StartsWith("kiosk:") ? store.DsKiosks.First(k => k.Id == e.Content[6..]).Name : store.DsPlaylists.First(p => p.Id == e.Content[9..]).Name);
    store.SaveDs(e); store.Log(a, "Signage", $"{(old == null ? "Scheduled" : "Changed the schedule of")} {e.Name}");
    return Results.Json(e, Json.Opts);
});
app.MapDelete("/api/ds/{kind}/{id}", (HttpContext c, string kind, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var k = kind switch { "playlists" => "dsplaylist", "layouts" => "dslayout", "schedule" => "dsevent", "kiosks" => "dskiosk", _ => "" };
    if (k.Length == 0) return Results.NotFound();
    // Something still using it: say where, rather than leaving holes.
    if (k == "dsplaylist")
    {
        var users = store.DsLayouts.Where(l => l.Zones.Any(z => z.Playlist == id)).Select(l => "layout " + l.Name)
            .Concat(store.DsPlaylists.Where(p => p.Items.Any(i => i.Kind == "playlist" && i.Src == id)).Select(p => "playlist " + p.Name))
            .Concat(store.DsEvents.Where(e => e.Content == "playlist:" + id).Select(e => "the schedule entry " + e.Name))
            .Concat(store.DsKiosks.Where(x => x.Attract == id || x.AllButtons().Any(b => b.Target == "playlist:" + id)).Select(x => "kiosk " + x.Name)).ToList();
        if (users.Count > 0) return Bad("It is still used by " + string.Join(", ", users.Take(4)) + ".");
    }
    if (k == "dskiosk" && store.DsEvents.Where(e => e.Content == "kiosk:" + id).Select(e => e.Name).ToList() is { Count: > 0 } kev) return Bad("It is still scheduled: " + string.Join(", ", kev.Take(4)) + ".");
    if (k == "dslayout" && store.DsEvents.Where(e => e.Content == "layout:" + id).Select(e => e.Name).ToList() is { Count: > 0 } ev) return Bad("It is still scheduled: " + string.Join(", ", ev.Take(4)) + ".");
    var cref = k == "dsplaylist" ? "playlist:" + id : k == "dskiosk" ? "kiosk:" + id : "layout:" + id;
    if (k != "dsevent")
    {
        foreach (var p in store.DsPlayers.Where(p => p.Default == cref).ToList()) { p.Default = ""; store.SaveDs(p); }
        if (store.Settings.DsDefault == cref) { var s = store.Settings; s.DsDefault = ""; store.SaveSettings(s); }
    }
    store.DeleteDs(k, id); store.Log(a, "Signage", $"Deleted {kind.TrimEnd('s')} {id}");
    return Results.Ok(new { ok = true });
});
app.MapPut("/api/ds/default", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var d = (string?)b["content"] ?? ""; if (!DsContentOk(d)) return Bad("That layout or playlist no longer exists.");
    var s = store.Settings; s.DsDefault = d; store.SaveSettings(s); store.Touch("signage"); store.Log(a, "Signage", "Changed what plays when nothing is scheduled");
    return Results.Ok(new { ok = true });
});
// 12 Dec 2026: "now serving" counters (counter widgets): set, next, previous; operators may change them.
app.MapPost("/api/ds/counter", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var name = Clean((string?)b["name"], 40); if (name.Length == 0) return Bad("Name the counter.");
    var r = DsCounterSet(name, (string?)b["value"], (string?)b["step"]); if (r.err != null) return Bad(r.err);
    return Results.Ok(new { name, value = r.value });
});
app.MapPost("/api/ds/canva", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var (u, e) = Canva.Embed((string?)b["url"] ?? ""); return u == null ? Bad(e!) : Results.Ok(new { url = u });
});
app.MapGet("/api/ds/geocode", async (HttpContext c, string? q) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (string.IsNullOrWhiteSpace(q) || q.Length > 80) return Bad("Type a city.");
    try { return Results.Ok(await feeds.Geocode(q.Trim())); } catch (Exception e) { return Bad("Could not look up the place (is this controller on the internet?): " + e.Message); }
});
// 13 Dec 2026: Sign Pro alerts (offline, storage, temperature) to the people in charge, by email and WhatsApp.
object DsNotifyView() { var n = store.Settings.DsNotify; var u = Secrets.Unprotect(n.WaUrl) ?? "";
    return new { n.On, n.OfflineMin, n.Back, n.StorageMb, n.TempC, n.Contacts, n.WaMethod, n.WaBody, n.Country, waSet = u.Length > 0,
        waShown = u.Length == 0 ? "" : System.Text.RegularExpressions.Regex.Replace(u, @"((?:key|token|apikey|api_key|password|secret|auth)=)[^&]+", "$1•••", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
        mail = store.Settings.SmtpHost.Length > 0, recent = SignageWatch.Recent.Take(20).Select(r => new { at = r.at.ToString("o"), r.text, r.result }) }; }
app.MapGet("/api/ds/notify", (HttpContext c) => Who(c) is not { Level: >= 2 } a ? Deny(Who(c)) : Results.Ok(DsNotifyView()));
app.MapPut("/api/ds/notify", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var n = store.Settings.DsNotify;
    int I(string k, int d, int lo, int hi) { try { return Math.Clamp((int?)b[k] ?? d, lo, hi); } catch { return d; } }
    n.On = (bool?)b["on"] ?? n.On; n.Back = (bool?)b["back"] ?? n.Back;
    n.OfflineMin = I("offlineMin", n.OfflineMin, 2, 1440); n.StorageMb = I("storageMb", n.StorageMb, 0, 1_000_000); n.TempC = I("tempC", n.TempC, 0, 150);
    n.Country = new string(((string?)b["country"] ?? n.Country).Where(char.IsDigit).ToArray()).Length is var cl and <= 4 ? new string(((string?)b["country"] ?? n.Country).Where(char.IsDigit).ToArray()) : n.Country;
    n.WaMethod = (string?)b["waMethod"] == "POST" ? "POST" : "GET"; n.WaBody = Clean((string?)b["waBody"], 2000);
    if (b["waUrl"] is not null)
    {
        var u = ((string?)b["waUrl"] ?? "").Trim();
        if (u.Length > 0 && (!Uri.TryCreate(u.Replace("{to}", "x").Replace("{text}", "x"), UriKind.Absolute, out var wu) || wu.Scheme is not ("https" or "http"))) return Bad("The WhatsApp gateway address starts with https://");
        if (u.Length > 0 && !u.Contains("{text}") && !n.WaBody.Contains("{text}")) return Bad("Put {text} where the message goes (in the address, or in the body for POST).");
        n.WaUrl = u.Length > 0 ? Secrets.Protect(u) : null;
    }
    if (b["contacts"] is JsonArray cs)
    {
        var list = new List<DsContact>();
        foreach (var x in cs.OfType<JsonObject>().Take(50))
        {
            var ct = new DsContact { Name = Clean((string?)x["name"], 60), Email = Clean((string?)x["email"], 120).Trim(), WhatsApp = Clean((string?)x["whatsApp"], 30).Trim(), Groups = DsGroups(x["groups"]) };
            if (ct.Email.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(ct.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return Bad($"{ct.Email} is not an email address.");
            if (ct.WhatsApp.Length > 0 && ct.WhatsApp.Count(char.IsDigit) < 8) return Bad($"{ct.WhatsApp} is not a phone number.");
            if (ct.Email.Length == 0 && ct.WhatsApp.Length == 0) continue;
            list.Add(ct);
        }
        n.Contacts = list;
    }
    store.SaveSettings(store.Settings); store.Log(a, "Signage", "Changed the Sign Pro alerts");
    return Results.Ok(DsNotifyView());
});
app.MapPost("/api/ds/notify/test", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var ct = new DsContact { Name = Clean((string?)b["name"], 60), Email = Clean((string?)b["email"], 120).Trim(), WhatsApp = Clean((string?)b["whatsApp"], 30).Trim() };
    if (ct.Email.Length == 0 && ct.WhatsApp.Length == 0) return Bad("Type an email address or a WhatsApp number.");
    var r = await app.Services.GetRequiredService<SignageWatch>().Deliver(new() { ct }, $"Test from Hipersign Sign Pro on {Environment.MachineName}: alerts about screens will reach you like this.");
    store.Log(a, "Signage", "Sent a test alert: " + r);
    return Results.Ok(new { result = r });
});
// 12 Dec 2026: the brand kit (logo, colours, font) for designer slides.
app.MapPut("/api/ds/brand", (HttpContext c, DsBrand b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var logo = string.IsNullOrEmpty(b.Logo) ? "" : store.Sources.Any(s => s.Id == b.Logo && s.Type == SourceTypes.Image) ? b.Logo : null;
    if (logo == null) return Bad("The logo is no longer in the media library.");
    var cols = (b.Colors ?? new()).Take(5).Select(x => DsColor(x, "#000000")).ToList(); var d0 = new DsBrand().Colors; while (cols.Count < 5) cols.Add(d0[cols.Count]);
    var s = store.Settings; s.DsBrand = new DsBrand { Logo = logo, Font = b.Font is "poppins" or "noto" or "playfair" or "bebas" ? b.Font : "poppins", Colors = cols }; store.SaveSettings(s); store.Touch("signage");
    store.Log(a, "Signage", "Changed the brand kit"); return Results.Ok(s.DsBrand);
});
// Alerts: operators may send them (an emergency should not wait for an administrator).
app.MapPost("/api/ds/alerts", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    if (FreeOff("alerts") is IResult foA) return foA;
    var text = Clean((string?)b["text"], 300); if (text.Length == 0) return Bad("Type the alert.");
    var mins = (int?)b["minutes"] ?? 0;
    var al = new DsAlert { Id = Store.NewId("al"), Text = text, Style = (string?)b["style"] is "warning" or "info" ? (string)b["style"]! : "emergency", Pos = (string?)b["pos"] == "band" ? "band" : "full",
        Groups = DsGroups(b["groups"]), Players = DsIds(b["players"]), By = a.Name, Until = mins > 0 ? DateTime.UtcNow.AddMinutes(Math.Min(mins, 7 * 1440)) : null };
    store.SaveDs(al);
    var where = al.Groups.Count == 0 && al.Players.Count == 0 ? "every screen" : string.Join(", ", al.Groups.Concat(al.Players.Select(id => store.DsPlayers.FirstOrDefault(p => p.Id == id)?.Name ?? id)));
    store.Log(a, "Signage", $"{(al.Style == "emergency" ? "Emergency alert" : al.Style == "warning" ? "Warning" : "Notice")} on {where}: \"{text}\"", al.Style == "emergency" ? "Warning" : "OK");
    return Results.Json(al, Json.Opts);
});
app.MapDelete("/api/ds/alerts/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var al = store.DsAlerts.FirstOrDefault(x => x.Id == id); if (al == null) return Results.NotFound();
    store.DeleteDs("dsalert", id); store.Log(a, "Signage", $"Cleared the alert \"{al.Text}\"");
    // 16 Dec 2026 (R1): an alert from a feed, cleared by hand, is not put back by the feed.
    if (al.Feed.Length > 0 && store.Settings.DsAlertFeeds.FirstOrDefault(f => f.Id == al.Feed) is DsAlertFeed af && !af.Dismissed.Contains(al.Key))
    { af.Dismissed.Add(al.Key); if (af.Dismissed.Count > 200) af.Dismissed.RemoveRange(0, af.Dismissed.Count - 200); store.SaveSettings(store.Settings); }
    return Results.Ok(new { ok = true });
});
// 16 Dec 2026 (R1): emergency alert feeds (CAP 1.2, RSS or Atom). Administrators set them up.
object FeedView(DsAlertFeed f) => new { f.Id, f.Name, f.Url, f.On, f.MinSeverity, f.Area, f.Tests, f.Pos, f.Groups, f.Players, @checked = f.Checked?.ToString("o"), f.Error, f.Active };
app.MapGet("/api/ds/alertfeeds", (HttpContext c) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : Results.Ok(store.Settings.DsAlertFeeds.Select(FeedView)));
app.MapPut("/api/ds/alertfeeds", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("alerts") is IResult foF) return foF;
    var id = (string?)b["id"] ?? ""; var list = store.Settings.DsAlertFeeds;
    var f = id.Length > 0 ? list.FirstOrDefault(x => x.Id == id) : null; if (id.Length > 0 && f == null) return Results.NotFound();
    var url = Clean((string?)b["url"], 1000);
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http")) return Bad("Paste the feed's address, starting with https://");
    if (f == null && list.Count >= 10) return Bad("Up to 10 alert feeds.");
    f ??= new DsAlertFeed { Id = Store.NewId("af") };
    f.Name = Clean((string?)b["name"], 80); if (f.Name.Length == 0) f.Name = u.Host;
    if (f.Url != url) f.Dismissed.Clear();
    f.Url = url; f.On = (bool?)b["on"] ?? true; f.Tests = (bool?)b["tests"] ?? false;
    f.MinSeverity = (string?)b["minSeverity"] is "Extreme" or "Severe" or "Moderate" or "Minor" ? (string)b["minSeverity"]! : "Severe";
    f.Area = Clean((string?)b["area"], 300); f.Pos = (string?)b["pos"] == "band" ? "band" : "full";
    f.Groups = DsGroups(b["groups"]); f.Players = DsIds(b["players"]);
    if (!list.Contains(f)) list.Add(f);
    store.SaveSettings(store.Settings); store.Log(a, "Signage", $"Alert feed \"{f.Name}\" ({(f.On ? "on" : "off")}, {f.MinSeverity} and above{(f.Area.Length > 0 ? ", area " + f.Area : "")})");
    return Results.Ok(FeedView(f));
});
app.MapDelete("/api/ds/alertfeeds/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var f = store.Settings.DsAlertFeeds.FirstOrDefault(x => x.Id == id); if (f == null) return Results.NotFound();
    store.Settings.DsAlertFeeds.Remove(f); store.SaveSettings(store.Settings);
    foreach (var al in store.DsAlerts.Where(x => x.Feed == id).ToList()) store.DeleteDs("dsalert", al.Id);
    store.Log(a, "Signage", $"Removed the alert feed \"{f.Name}\""); return Results.Ok(new { ok = true });
});
// Test: read the feed now and say what it has and what would show (nothing goes on the screens).
app.MapPost("/api/ds/alertfeeds/test", async (HttpContext c, JsonObject b, SignageAlertFeeds af) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var url = Clean((string?)b["url"], 1000);
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http")) return Bad("Paste the feed's address, starting with https://");
    var f = new DsAlertFeed { MinSeverity = (string?)b["minSeverity"] ?? "Severe", Area = Clean((string?)b["area"], 300), Tests = (bool?)b["tests"] ?? false };
    try
    {
        var list = await af.Read(url);
        var cancelled = list.Where(x => x.MsgType.Equals("Cancel", StringComparison.OrdinalIgnoreCase)).SelectMany(x => x.Refs).ToHashSet();
        return Results.Ok(new { count = list.Count, alerts = list.Take(30).Select(x => new { x.Id, x.Severity, x.Status, x.MsgType, text = SignageAlertFeeds.Text(x), x.Area, expires = x.Expires?.ToString("o"), show = SignageAlertFeeds.Matches(f, x, cancelled) }) });
    }
    catch (Exception e) { return Bad("The feed could not be read: " + e.Message); }
});
// 13 Dec 2026, Sign Pro 2d (Private AI for signage): Write my slide, and the words of a slide in another language.
app.MapGet("/api/ds/ai", (HttpContext c) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : Results.Ok(app.Services.GetRequiredService<SignageAi>().Status()));
// ---------- 18 Dec 2026 (R4): pictures made by AI on site (SignageAiImage.cs) ----------
app.MapGet("/api/ds/ai/image", (HttpContext c, SignageAiImage ai) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : Results.Ok(ai.Status()));
app.MapPut("/api/ds/ai/image", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings; var url = ((string?)b["url"] ?? s.AiImageUrl).Trim().TrimEnd('/');
    if (url.Length > 0 && (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))) return Bad("The address starts with http:// (e.g. http://192.168.1.50:7860).");
    s.AiImageUrl = url; s.AiImageKind = (string?)b["kind"] == "a1111" ? "a1111" : "openai";
    if (b["key"] is JsonNode k) s.AiImageKey = ((string?)k ?? "").Length > 0 ? Secrets.Protect((string?)k) : null;
    store.SaveSettings(s); store.Log(a, "Signage", url.Length > 0 ? $"Set the image model ({s.AiImageKind}) at {url}" : "Removed the image model");
    return Results.Ok(app.Services.GetRequiredService<SignageAiImage>().Status());
});
app.MapPost("/api/ds/ai/image", async (HttpContext c, JsonObject b, SignageAiImage ai) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (ai.Blocked() is string bl) return Results.Json(new { error = bl }, statusCode: 402);
    if (!ai.Ready) return Bad("No image model is set up yet. An administrator adds its address under Media library → ✨ AI picture → Settings.");
    var prompt = Clean((string?)b["prompt"], 500); if (prompt.Length < 3) return Bad("Say what the picture shows, e.g. \"a plate of Kerala biryani on a banana leaf\".");
    var style = (string?)b["style"] ?? "photo"; var shape = (string?)b["shape"] is "portrait" or "square" ? (string)b["shape"]! : "landscape";
    if (CloudStorage() is var (used, limit, _) && limit > 0 && used > limit) return Results.Json(new { error = "Content storage is full.", upgrade = true }, statusCode: 402);
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); cts.CancelAfter(TimeSpan.FromMinutes(4));
    byte[] img; try { (img, _) = await ai.Make(prompt, style, shape, cts.Token); }
    catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException) { return Results.Json(new { error = e is TaskCanceledException ? "The image model took too long." : e.Message }, statusCode: 502); }
    var ext = img[0] == 0x89 ? ".png" : ".jpg"; var stored = Store.NewId("m") + ext;
    Directory.CreateDirectory(store.MediaDir); await File.WriteAllBytesAsync(Path.Combine(store.MediaDir, stored), img);
    var name = "AI · " + (prompt.Length > 50 ? prompt[..50] + "…" : prompt);
    var src = new Source { Id = Store.NewId("s"), Name = name, Type = SourceTypes.Image, Addr = stored, Fmt = $"Image · {img.Length / 1048576.0:0.0} MB", Folder = "AI pictures" };
    src.Bytes = img.Length; if (MediaInfo.ImageSize(Path.Combine(store.MediaDir, stored)) is var (iw, ih) && iw > 0) { src.MediaW = iw; src.MediaH = ih; }
    store.SaveSource(src); Grant(a, source: src.Id); store.Log(a, "Signage", $"Made a picture with AI: \"{prompt}\" ({style}, {shape})");
    return Results.Ok(new { id = src.Id, name = src.Name, w = src.MediaW, h = src.MediaH });
});
app.MapPost("/api/ds/ai/write", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var sa = app.Services.GetRequiredService<SignageAi>(); if (sa.Blocked() is string bl) return Results.Json(new { error = bl }, statusCode: 402);
    var prompt = Clean((string?)b["prompt"], 600); if (prompt.Length < 3) return Bad("Type what the slide is for, e.g. \"Biryani offer 20% off today, red colours\".");
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); cts.CancelAfter(TimeSpan.FromSeconds(90));
    var r = await sa.Write(prompt, Clean((string?)b["lang"], 5), (string?)b["shape"] == "portrait" ? "portrait" : "landscape", cts.Token);
    store.Log(a, "Signage", $"Write my slide: \"{(prompt.Length > 80 ? prompt[..80] + "…" : prompt)}\" ({r.Template}{(r.Model ? ", AI" : ", quick")})");
    return Results.Ok(r);
});
app.MapPost("/api/ds/ai/check", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var sa = app.Services.GetRequiredService<SignageAi>();
    var texts = (b["texts"] as JsonArray)?.Select(x => Clean((string?)x, 400)).Where(x => x.Length > 0).Take(60).ToList() ?? new();
    if (sa.Blocked() != null || texts.Count == 0) return Results.Ok(new { model = false, issues = Array.Empty<object>() });
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); cts.CancelAfter(TimeSpan.FromSeconds(90));
    var r = await sa.Spelling(texts, cts.Token);
    return Results.Ok(new { model = r != null, issues = (object?)r ?? Array.Empty<object>() });
});
app.MapPost("/api/ds/ai/translate", async (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var sa = app.Services.GetRequiredService<SignageAi>(); if (sa.Blocked() is string bl) return Results.Json(new { error = bl }, statusCode: 402);
    var texts = (b["texts"] as JsonArray)?.Select(x => Clean((string?)x, 300)).Take(40).ToList() ?? new();
    var rows = (b["rows"] as JsonArray)?.OfType<JsonObject>().Select(x => new SignageAi.Row(Clean((string?)x["name"], 80), Clean((string?)x["price"], 30), Clean((string?)x["note"], 80))).Take(40).ToList() ?? new();
    var lang = Clean((string?)b["lang"], 5); if (!SignageAi.Languages.ContainsKey(lang)) return Bad("Choose a language.");
    if (texts.Count + rows.Count == 0) return Bad("The slide has no words to translate.");
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); cts.CancelAfter(TimeSpan.FromSeconds(120));
    var r = await sa.Translate(texts, rows, lang, cts.Token);
    if (r == null) return Results.Json(new { error = "Translating needs the AI model, which is not running (AI page), or it gave no usable answer. Try again." }, statusCode: 409);
    store.Log(a, "Signage", $"Slide translated into {SignageAi.Languages[lang]}");
    return Results.Ok(new { texts = r.Value.texts, rows = r.Value.rows });
});
// 13 Dec 2026: the screens a report covers: one screen, one group, or all (a branch manager: only theirs).
HashSet<string>? DsReportScope(Actor a, string? player, string? group)
{
    var mine = rights.Players(a);
    IEnumerable<string> ids = store.DsPlayers.Select(p => p.Id);
    if (!string.IsNullOrEmpty(player)) ids = ids.Where(x => x == player);
    else if (!string.IsNullOrEmpty(group)) ids = store.DsPlayers.Where(p => p.Groups.Contains(group, StringComparer.OrdinalIgnoreCase)).Select(p => p.Id);
    else if (mine == null) return null;
    return ids.Where(x => mine == null || mine.Contains(x)).ToHashSet();
}
app.MapGet("/api/ds/reports", (HttpContext c, string? from, string? to, string? player, string? group, string? q, string? tag) =>
{
    if (FreeOff("reports") is IResult foR) return foR;
    if (Who(c) is not { Level: >= 0 } a) return Deny(Who(c));
    var t = DateTime.TryParse(to, out var tt) ? tt : DateTime.Now; var f = DateTime.TryParse(from, out var ff) ? ff : t.AddDays(-6);
    if (f > t || (t - f).TotalDays > 400) return Bad("Choose up to a year.");
    var scope = DsReportScope(a, player, group);
    var rep = JsonSerializer.SerializeToNode(ds.PlayReport(f, t, scope, q, tag), Json.Opts)!.AsObject();
    rep["audience"] = JsonSerializer.SerializeToNode(app.Services.GetRequiredService<SignageAudience>().Report(f, t, scope), Json.Opts);
    return Results.Ok(rep);
});
app.MapGet("/api/ds/pops", (HttpContext c, string? from, string? to, string? player, string? group, string? q, string? tag) =>
{
    if (Who(c) is not { Level: >= 0 } a) return Deny(Who(c));
    var t = DateTime.TryParse(to, out var tt) ? tt : DateTime.Now; var f = DateTime.TryParse(from, out var ff) ? ff : t.AddDays(-6);
    return Results.Ok(ds.Pops(f, t, DsReportScope(a, player, group), q, tag));
});
app.MapGet("/api/ds/pop/{day}/{file}", (HttpContext c, string day, string file) =>
{
    if (Who(c) is not { Level: >= 0 }) return Deny(Who(c));
    return ds.PopFile(day, file) is string pf ? Results.File(pf, "image/jpeg") : Results.NotFound();
});
app.MapGet("/api/ds/reportmail", (HttpContext c) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : Results.Ok(new { m = store.Settings.DsReportMail, mail = store.Settings.SmtpHost.Length > 0 }));
app.MapPut("/api/ds/reportmail", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if ((bool?)b["on"] == true && FreeOff("reports") is IResult foRm) return foRm;
    var m = store.Settings.DsReportMail;
    m.On = (bool?)b["on"] ?? m.On; try { m.Day = Math.Clamp((int?)b["day"] ?? m.Day, 0, 6); } catch { }
    var to = Clean((string?)b["to"], 500); var bad = to.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(x => !System.Text.RegularExpressions.Regex.IsMatch(x, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"));
    if (bad != null) return Bad($"{bad} is not an email address.");
    if (m.On && to.Length == 0) return Bad("Type who gets the report.");
    m.To = to; m.Q = Clean((string?)b["q"], 80); m.Tag = Clean((string?)b["tag"], 30); m.Groups = DsGroups(b["groups"]);
    store.SaveSettings(store.Settings); store.Log(a, "Signage", m.On ? $"Weekly proof-of-play report to {m.To}" : "Switched off the weekly proof-of-play report");
    return Results.Ok(new { m });
});
app.MapPost("/api/ds/reportmail/send", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (FreeOff("reports") is IResult foRs) return foRs;
    var m = store.Settings.DsReportMail; if (m.To.Length == 0) return Bad("Type who gets the report first.");
    var r = await app.Services.GetRequiredService<SignageWatch>().SendReport(m); store.Log(a, "Signage", "Sent the proof-of-play report now: " + r);
    return Results.Ok(new { result = r });
});
// A preview of a layout or playlist in the console: the player page with the signed-in user's session.
// 13 Dec 2026, Sign Pro 3 part 3: content on a USB stick, for screens with no network. A zip with one folder,
// hipersign-signage/: the player page and what it needs, bundle.json (what a screen plays: one screen's own content
// and schedule, or one playlist/layout/kiosk), and the media files. The Android player copies it from the stick and
// plays it from its own storage; a newer stick replaces it.
app.MapGet("/api/ds/usb", async (HttpContext c, string? player, string? content, string? orientation) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    DsPlayer p;
    if (!string.IsNullOrEmpty(player)) { var real = store.DsPlayers.FirstOrDefault(x => x.Id == player); if (real == null) return Results.NotFound(); p = real; }
    else
    {
        if (string.IsNullOrEmpty(content) || !DsContentOk(content)) return Bad("Choose what the screens play.");
        p = new DsPlayer { Id = "usb", Name = "USB player", Orientation = orientation is "portrait" or "portrait-left" ? orientation : "landscape", Default = content };
    }
    var json = JsonNode.Parse(JsonSerializer.Serialize(ds.Bundle(p, ""), Json.Opts))!.AsObject();
    json["mark"] = null; json["usb"] = DateTime.UtcNow.ToString("o"); json["v"] = "usb-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
    if (json["screen"] is JsonObject scr) { scr["audience"] = false; scr["sync"] = ""; }
    var files = new List<(string zipPath, string file)>();
    if (json["media"] is JsonObject m)
        foreach (var kv in m.ToList())
        {
            var src = store.Sources.FirstOrDefault(x => x.Id == kv.Key); var f = src == null ? null : ds.FileFor(p, src);
            if (f == null) { m.Remove(kv.Key); continue; }
            var name = "media/" + kv.Key + Path.GetExtension(f).ToLowerInvariant();
            if (kv.Value is JsonObject mo) mo["url"] = "/" + name;
            files.Add(("hipersign-signage/" + name, f));
        }
    var tmp = Path.Combine(Path.GetTempPath(), "hs-usb-" + Guid.NewGuid().ToString("N") + ".zip");
    await using (var fs = File.Create(tmp))
    using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
    {
        // 16 Dec 2026 (R1): every file's SHA-256 goes into the signed manifest.
        var hashes = new Dictionary<string, string>();
        const string top = "hipersign-signage/";
        void Add(string zpath, string file, bool stored) { var e = zip.CreateEntry(zpath, stored ? System.IO.Compression.CompressionLevel.NoCompression : System.IO.Compression.CompressionLevel.Fastest); using (var o = e.Open()) using (var i = File.OpenRead(file)) i.CopyTo(o); using var h = File.OpenRead(file); hashes[zpath[top.Length..]] = UsbSigning.Sha256(h); }
        void Text(string zpath, string text) { var bytes = new UTF8Encoding(false).GetBytes(text); var e = zip.CreateEntry(zpath); using (var w = e.Open()) w.Write(bytes); hashes[zpath[top.Length..]] = UsbSigning.Sha256(bytes); }
        Text("hipersign-signage/bundle.json", json.ToJsonString(Json.Opts));
        foreach (var f in new[] { "signage.html", "design.js" }) if (File.Exists(Path.Combine(consoleDir, f))) Add("hipersign-signage/" + f, Path.Combine(consoleDir, f), false);
        foreach (var d in new[] { "vendor/fonts", "vendor/pdfjs", "vendor/qrcode" })
        {
            var dir = Path.Combine(consoleDir, d); if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                Add("hipersign-signage/" + Path.GetRelativePath(consoleDir, f).Replace('\\', '/'), f, false);
        }
        foreach (var (zp, f) in files) Add(zp, f, true);   // pictures and videos are compressed already
        Text("hipersign-signage/README.txt", "Hipersign Sign Pro: content for screens without a network.\r\n\r\n" +
            "1. Copy the folder hipersign-signage to the top of a USB stick (FAT32 or exFAT).\r\n" +
            "2. Plug the stick into the HS-Media Box (Hipersign Sign Pro player app). It copies the content and plays it; the stick can then be taken out.\r\n" +
            "3. To change the content, make a new stick from the console (Sign Pro, Screens, USB) and plug it in again.\r\n\r\n" +
            $"Made {DateTime.Now:d MMM yyyy HH:mm} by {a.Name}: {(string.IsNullOrEmpty(player) ? content : "the content of screen " + p.Name)}.\r\n" +
            "\r\nThe stick is signed by this controller (manifest.sig): players that know this controller refuse a stick that was changed or made elsewhere.\r\n");
        var (manifest, sig) = UsbSigning.Sign(store.DataDir, (string?)json["v"] ?? "", hashes);
        { var e = zip.CreateEntry(top + "manifest.json"); using var w = e.Open(); w.Write(manifest); }
        { var e = zip.CreateEntry(top + "manifest.sig"); using var w = new StreamWriter(e.Open(), new UTF8Encoding(false)); w.Write(sig); }
    }
    store.Log(a, "Signage", $"Content for a USB stick: {(string.IsNullOrEmpty(player) ? content : "screen " + p.Name)} ({files.Count} files)");
    var outFs = new FileStream(tmp, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 16, FileOptions.DeleteOnClose);
    return Results.File(outFs, "application/zip", "hipersign-signage-usb.zip");
});
// ---------- 24 Dec 2026 (Adipoly): the Simulator: every product tried in the browser, with no hardware ----------
// Virtual screens (the real Sign Pro player in the browser), demo sources with simulated signals, and a virtual wall
// (the browser drawing the wall in place of the wall engine, only while no real engine is connected). Everything the
// simulator makes is marked (Sim, the "🧪 Simulator" layout folder) and goes with "Remove everything".
const string SimFolder = "🧪 Simulator";
object SimState() => new
{
    realEngine = link.RealEngine, virtualEngine = link.VirtualEngine, only = ServerRole.Only,
    wall = new { store.Wall.Name, store.Wall.Cols, store.Wall.Rows, store.Wall.Dw, store.Wall.Dh },
    screens = store.DsPlayers.Where(p => p.Sim).OrderBy(p => p.Name).Select(p => new { p.Id, p.Name, p.Orientation, key = p.SimKey, online = ds.LiveOf(p.Id)?.Online ?? false, p.Default }),
    sources = store.Sources.Where(x => x.Sim).Select(x => new { x.Id, x.Name, x.Type }),
    layouts = store.Layouts.Where(l => l.Folder == SimFolder).Select(l => new { l.Id, l.Name }),
    panels = store.Panels.Where(p => p.Sim).Select(p => new { p.Id, p.Name, key = p.SimKey, p.Space, spaceName = store.Spaces.FirstOrDefault(s => s.Id == p.Space)?.Name }),
    spaces = store.Spaces.Where(s => s.Sim).Select(s => new { s.Id, s.Name }),
    room = new { name = store.Settings.RoomName, code = store.Settings.RoomCode, onWall = store.Settings.OnWall },
};
app.MapGet("/api/sim", (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Json(SimState(), Json.Opts) : Deny(Who(c)));
app.MapPost("/api/sim/screens", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (store.DsPlayers.Count(p => p.Sim) >= 12) return Bad("The simulator has 12 virtual screens already.");
    var name = Clean((string?)b["name"], 50); if (name.Length == 0) name = "Virtual screen";
    var (pl, key) = ds.SimScreen("🧪 " + name, (string?)b["orientation"] ?? "landscape", a);
    var groups = DsGroups(b["groups"]); if (groups.Count > 0) { pl.Groups = groups; store.SaveDs(pl); }
    return Results.Json(new { pl.Id, pl.Name, pl.Orientation, key }, Json.Opts);
});
app.MapDelete("/api/sim/screens/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var p = store.DsPlayers.FirstOrDefault(x => x.Id == id && x.Sim); if (p == null) return Results.NotFound();
    store.DeleteDs("dsplayer", id); store.Log(a, "Simulator", $"Removed the virtual screen {p.Name}");
    return Results.Ok(new { ok = true });
});
// Demo sources with simulated signals (the virtual wall draws them; a real engine would show "no signal") and a
// control-room layout with them, for Wall Pro and Meet Pro.
app.MapPost("/api/sim/sources", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var made = new List<Source>();
    void Add(string id, string name, string type, string addr, string fmt)
    {
        if (store.Sources.Any(x => x.Id == id)) return;
        var src = new Source { Id = id, Name = "🧪 " + name, Type = type, Addr = addr, Fmt = fmt, Sim = true, Width = 1920, Height = 1080 };
        store.SaveSource(src); made.Add(src);
    }
    Add("sim-cam1", "Lobby camera", SourceTypes.Stream, "sim:camera/lobby", "Simulated camera");
    Add("sim-cam2", "Car park camera", SourceTypes.Stream, "sim:camera/parking", "Simulated camera");
    Add("sim-cam3", "Warehouse camera", SourceTypes.Stream, "sim:camera/warehouse", "Simulated camera");
    Add("sim-cam4", "Main gate camera", SourceTypes.Stream, "sim:camera/gate", "Simulated camera");
    Add("sim-laptop", "Meeting room laptop (HDMI)", SourceTypes.Hdmi, "sim:laptop", "Simulated input");
    Add("sim-dash", "Operations dashboard (PC)", SourceTypes.Desktop, "sim:dashboard", "Simulated PC");
    Add("sim-news", "News channel", SourceTypes.Stream, "sim:news", "Simulated TV channel");
    Add("sim-map", "Live map (PC)", SourceTypes.Desktop, "sim:map", "Simulated PC");
    if (!store.Layouts.Any(l => l.Folder == SimFolder))
    {
        double W = store.Wall.Width, H = store.Wall.Height;
        var wins = new List<Win>();
        void Win(string src, double x, double y, double w, double h, int z) => wins.Add(new Win { Id = Store.NewId("w"), Src = src, X = Math.Round(x * W), Y = Math.Round(y * H), W = Math.Round(w * W), H = Math.Round(h * H), Z = z, Cap = true });
        Win("sim-dash", 0, 0, .5, .5, 1); Win("sim-cam1", .5, 0, .25, .25, 2); Win("sim-cam2", .75, 0, .25, .25, 3); Win("sim-cam3", .5, .25, .25, .25, 4); Win("sim-cam4", .75, .25, .25, .25, 5);
        Win("sim-map", 0, .5, .5, .5, 6); Win("sim-news", .5, .5, .5, .5, 7);
        store.SaveLayout(new Layout { Id = Store.NewId("L"), Name = "🧪 Control room demo", Folder = SimFolder, Wins = wins });
        var wins2 = new List<Win>(); var keep = wins; wins = wins2;
        Win("sim-laptop", 0, 0, .75, 1, 1); Win("sim-cam1", .75, 0, .25, .5, 2); Win("sim-news", .75, .5, .25, .5, 3);
        store.SaveLayout(new Layout { Id = Store.NewId("L"), Name = "🧪 Meeting room demo", Folder = SimFolder, Wins = wins2 });
    }
    store.Log(a, "Simulator", $"Added {made.Count} demo sources with simulated signals");
    return Results.Json(SimState(), Json.Opts);
});
// A virtual door panel, on the simulator's demo room (made with a few meetings today) or on a room named.
app.MapPost("/api/sim/doorpanel", async (HttpContext c, JsonObject b, Spaces spaces) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (store.Panels.Count(p => p.Sim) >= 6) return Bad("The simulator has 6 virtual door panels already.");
    var spid = (string?)b["space"] ?? "";
    if (spid == "room") spid = "";   // this controller's own meeting room
    else if (spid.Length > 0 && !store.Spaces.Any(s => s.Id == spid)) return Bad("That room no longer exists.");
    else if (spid.Length == 0)
    {
        var sp = store.Spaces.FirstOrDefault(s => s.Sim);
        if (sp == null)
        {
            sp = new Space { Id = Store.NewId("sp"), Name = "🧪 Boardroom", Site = "Simulator", Floor = "Level 2", Capacity = 10, Equipment = new() { "screen", "video", "whiteboard" }, Sim = true };
            store.SaveSpace(sp);
            // Meetings today: one soon, two later, so the panel shows free, then busy, and the day's list.
            var now = DateTime.UtcNow; DateTime R5(DateTime t) => new(t.Ticks - t.Ticks % TimeSpan.FromMinutes(5).Ticks, DateTimeKind.Utc);
            foreach (var (from, mins, title, who) in new[] { (20, 45, "Weekly sales review", "Nadia Rahman"), (90, 60, "Customer demo: video wall", "Omar Haddad"), (200, 30, "Project stand-up", "Priya Nair") })
                store.SaveBooking(new LocalBooking { Id = Store.NewId("bk"), Title = title, Organizer = who, Start = R5(now.AddMinutes(from)), End = R5(now.AddMinutes(from + mins)), Space = sp.Id });
            if (spaces.Of(sp.Id) is Booking bo0) await bo0.Refresh();
        }
        spid = sp.Id;
    }
    var name = "🧪 Door panel · " + (spid.Length == 0 ? (store.Settings.RoomName ?? "Meeting room") : store.Spaces.First(s => s.Id == spid).Name.Replace("🧪 ", ""));
    var (pn, key) = app.Services.GetRequiredService<Panels>().SimPanel(name, spid.Length == 0 ? null : spid, a);
    return Results.Json(new { pn.Id, pn.Name, key }, Json.Opts);
});
app.MapDelete("/api/sim/panels/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var p = store.Panels.FirstOrDefault(x => x.Id == id && x.Sim); if (p == null) return Results.NotFound();
    store.DeletePanel(id); store.Log(a, "Simulator", $"Removed the virtual door panel {p.Name}");
    return Results.Ok(new { ok = true });
});
// Everything the simulator made goes; nothing else is touched.
app.MapDelete("/api/sim", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    int n = 0;
    foreach (var p in store.DsPlayers.Where(p => p.Sim).ToList()) { store.DeleteDs("dsplayer", p.Id); n++; }
    foreach (var l in store.Layouts.Where(l => l.Folder == SimFolder).ToList())
    {
        if (store.Settings.OnWall == l.Id) { var st0 = store.Settings; st0.OnWall = null; store.SaveSettings(st0); }
        store.DeleteLayout(l.Id); n++;
    }
    foreach (var src in store.Sources.Where(x => x.Sim).ToList()) { store.DeleteSource(src.Id); n++; }
    foreach (var pn in store.Panels.Where(x => x.Sim).ToList()) { store.DeletePanel(pn.Id); n++; }
    foreach (var sp in store.Spaces.Where(x => x.Sim).ToList())
    {
        foreach (var bk in store.Bookings.Where(x => x.Space == sp.Id).ToList()) store.DeleteBooking(bk.Id);
        store.DeleteSpace(sp.Id); n++;
    }
    store.Log(a, "Simulator", $"Removed everything the simulator made ({n})");
    return Results.Json(SimState(), Json.Opts);
});
// The virtual wall: the Simulator page draws the wall, as the wall engine would. Only while no real engine is
// connected; the messages lose passwords and user names, and media files become the console's own addresses.
string? SimClean(string line)
{
    JsonNode? n; try { n = JsonNode.Parse(line); } catch { return null; }
    var pre = $"http://127.0.0.1:{EngineLink.HttpPort}";
    void Walk(JsonNode? x)
    {
        if (x is JsonObject o)
        {
            o.Remove("secret"); o.Remove("user");
            var t = (string?)(o["type"] as JsonValue); var id = (string?)(o["id"] as JsonValue);
            if (t is "media" or "image" or "document" && id != null && o.ContainsKey("uri")) o["uri"] = t == "document" && ((string?)o["uri"] ?? "").StartsWith(pre) ? ((string?)o["uri"])![pre.Length..] : $"/api/media/{id}/file";
            if (o["backgroundId"] is JsonValue bid && (string?)bid is string bs && bs.Length > 0) o["background"] = $"/api/media/{bs}/file"; else if (o.ContainsKey("background")) o["background"] = null;
            foreach (var kv in o.ToList())
                if (kv.Value is JsonValue v && v.TryGetValue<string>(out var str) && str.StartsWith(pre)) o[kv.Key] = str[pre.Length..];
                else Walk(kv.Value);
        }
        else if (x is JsonArray arr) foreach (var y in arr) Walk(y);
    }
    Walk(n); return n?.ToJsonString();
}
app.Map("/api/sim/engine", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) { c.Response.StatusCode = 403; return; }
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    if (!await link.ServeVirtual(ws, SimClean, c.RequestAborted))
    {
        await ws.SendAsync(Encoding.UTF8.GetBytes("{\"type\":\"busy\",\"reason\":\"A real wall engine is connected: the wall shows on the real displays.\"}"), System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None);
        try { await ws.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "real engine", CancellationToken.None); } catch { }
    }
});
// 19 Dec 2026: the kiosk editor's live preview, with the kiosk as it is being edited (nothing is saved).
app.MapPost("/api/ds/preview/kiosk", (HttpContext c, DsKiosk b) =>
{
    var a = Who(c); if (a is not { Level: >= 0 }) return Deny(a);
    var k = new DsKiosk { Id = "draft", Name = Clean(b.Name ?? "", 80), Title = Clean(b.Title ?? "", 80), Subtitle = Clean(b.Subtitle ?? "", 160), Bg = DsColor(b.Bg, "#0f172a"), Fg = DsColor(b.Fg, "#ffffff"), Accent = DsColor(b.Accent, "#125aa7"),
        BgSrc = store.Sources.Any(s => s.Id == b.BgSrc) ? b.BgSrc : "", Logo = b.Logo, IdleSecs = 60, Design = DsKDesignClean(b.Design),
        Buttons = new() };
    DsKioskButtons(b, true, out var dbtns, out var dpages); k.Buttons = dbtns; k.Pages = dpages;
    k.Lang = new[] { "en", "ar", "zh", "hi", "ml", "ta", "fr", "es", "de", "ru", "tr", "ur" }.Contains(b.Lang ?? "") ? b.Lang! : "";
    k.Langs = (b.Langs ?? new()).Where(x => x != null && Clean(x.Label ?? "", 30).Length > 0).Take(4).Select(x => new DsKLang { Label = Clean(x.Label, 30), Kiosk = "" }).ToList();   // shown, not followed
    var fake = new DsPlayer { Id = "preview", Name = "Preview", Orientation = "landscape", Default = "kiosk:draft" };
    var json = JsonNode.Parse(JsonSerializer.Serialize(ds.PreviewKiosk(fake, k), Json.Opts))!.AsObject();
    json["entries"] = new JsonArray(); json["def"] = "kiosk:draft"; json["alerts"] = new JsonArray(); json["mark"] = null;
    if (json["media"] is JsonObject m) foreach (var kv in m.ToList()) if (kv.Value is JsonObject mo) mo["url"] = $"/api/media/{kv.Key}/file";
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(json);
});
app.MapGet("/api/ds/preview", (HttpContext c, string content) =>
{
    var a = Who(c); if (a is not { Level: >= 0 }) return Deny(a);
    if (!DsContentOk(content) || content.Length == 0) return Results.NotFound();
    var fake = new DsPlayer { Id = "preview", Name = "Preview", Orientation = "landscape", Default = content };
    var json = JsonNode.Parse(JsonSerializer.Serialize(ds.Bundle(fake, ""), Json.Opts))!.AsObject();
    json["entries"] = new JsonArray(); json["def"] = content; json["alerts"] = new JsonArray(); json["mark"] = null;
    if (json["media"] is JsonObject m) foreach (var kv in m.ToList()) if (kv.Value is JsonObject mo) mo["url"] = $"/api/media/{kv.Key}/file";
    c.Response.Headers.CacheControl = "no-store";
    return Results.Ok(json);
});

// ---------- soft KVM ----------
// Live thumbnails in the source list start sources that are not on a wall; at most this many at a time,
// so a controller with dozens of streams is not made to decode them all.
var thumbUse = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>();
const int MaxThumbsOffWall = 12;
app.MapGet("/api/sources/{id}/picture", async (HttpContext c, string id, int? w, int? thumb) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    // 4 Dec 2026 (privacy): the room camera is opened only while it is switched on or on a wall. A console preview or
    // thumbnail would otherwise keep the webcam (and its light) on after "Camera off" or End meeting.
    if (id == store.Settings.RoomCamera && !(store.Settings.RoomLayout == "camera" && store.Settings.OnWall == "L-room")
        && !store.Walls.Select(x => store.OnWallLayoutOf(x.Id)).Where(l => l != null).SelectMany(l => l!.Wins).Any(x => x.Src == id))
    { c.Response.Headers["X-Source-State"] = "off"; return Results.Json(new { error = "The room camera is switched off. Switch it on in Meeting room to see it." }, statusCode: 409); }
    if (thumb == 1)
    {
        var onWall = store.Walls.Select(x => store.OnWallLayoutOf(x.Id)).Where(l => l != null).SelectMany(l => l!.Wins).Any(x => x.Src == id);
        if (!onWall)
        {
            foreach (var k in thumbUse.Where(k => DateTime.UtcNow - k.Value > TimeSpan.FromSeconds(15)).Select(k => k.Key).ToList()) thumbUse.TryRemove(k, out _);
            if (!thumbUse.ContainsKey(id) && thumbUse.Count >= MaxThumbsOffWall) { c.Response.Headers["X-Source-State"] = "skipped"; return Results.NoContent(); }
            thumbUse[id] = DateTime.UtcNow;
        }
    }
    var p = await link.SourceSnapshot(s, w ?? 1280);
    if (p == null) return Results.Json(new { error = "The wall engine is not connected." }, statusCode: 503);
    c.Response.Headers["X-Source-State"] = p.State;
    c.Response.Headers["X-Source-Detail"] = Uri.EscapeDataString(p.Detail);
    c.Response.Headers["X-Source-Control"] = p.Controllable ? "1" : "0";
    c.Response.Headers["X-Source-Size"] = $"{p.W}x{p.H}";
    c.Response.Headers.CacheControl = "no-store";
    return p.Jpeg is { Length: > 0 } ? Results.File(p.Jpeg, "image/jpeg") : Results.NoContent();
});
// Videos: play again from the start, pause, play.
app.MapPost("/api/sources/{id}/playback", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    if (s.Type != SourceTypes.Media) return Bad("Only videos can be restarted or paused.");
    var act = Str(b, "action"); if (act is not ("restart" or "pause" or "play")) return Bad("Use restart, pause or play.");
    store.Log(a, "Control", $"Video {s.Name}: {act}");
    using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new[] { new { k = act } }));
    return link.Input(s, doc.RootElement.Clone()) ? Results.Ok(new { ok = true }) : Results.Json(new { error = "The wall engine is not connected." }, statusCode: 503);
});
// 1.1 web pages: refresh, hard refresh, home, back, forward, pause or resume auto-refresh, zoom, scroll, open another address.
app.MapPost("/api/sources/{id}/web", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    if (s.Type != SourceTypes.Web) return Bad("Only web page sources have page controls.");
    if (owners.KvmGuard(a, s) is string kv) return Taken(kv);
    var ev = WebControl.Event(b, out var why, out var what); if (ev == null) return Bad(why);
    store.Log(a, "Control", $"Web page {s.Name}: {what}");
    using var doc = JsonDocument.Parse("[" + ev + "]");
    return link.Input(s, doc.RootElement.Clone()) ? Results.Ok(new { ok = true }) : Results.Json(new { error = "The wall engine is not connected." }, statusCode: 503);
});
var kvmLogged = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>();
app.MapPost("/api/sources/{id}/input", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    if (s.Type is not (SourceTypes.Vnc or SourceTypes.Rdp or SourceTypes.Web or SourceTypes.Sender)) return Bad("Only VNC, RDP, web and operator PC sources can be controlled.");
    if (!b.TryGetProperty("events", out var ev) || ev.ValueKind != JsonValueKind.Array || ev.GetArrayLength() > 200) return Bad("Send up to 200 events.");
    if (owners.KvmGuard(a, s) is string kv) return Taken(kv);   // 1.4: one person at a time on a computer window
    // One log line per person and source every 10 minutes is enough to see who took control.
    var key = a.Id + "|" + id;
    if (!kvmLogged.TryGetValue(key, out var last) || DateTime.UtcNow - last > TimeSpan.FromMinutes(10)) { kvmLogged[key] = DateTime.UtcNow; store.Log(a, "Control", $"Took keyboard and mouse control of {s.Name}"); }
    // `at` (server clock, ms) lets the self-test measure how long input takes to reach a page without the caller's own delays.
    // 1.5: an operator PC's screen: the keys and clicks go to that PC through its Operator app.
    if (s.Type == SourceTypes.Sender) return c.RequestServices.GetRequiredService<Operators>().InputToSender(s, ev.Clone()) is string why ? Bad(why) : Results.Ok(new { ok = true, at = Environment.TickCount64 });
    return link.Input(s, ev) ? Results.Ok(new { ok = true, at = Environment.TickCount64 }) : Results.Json(new { error = "The wall engine is not connected." }, statusCode: 503);
});
// Self-test page (selftest/web-control.html) reports clicks and keys here, stamped with the server clock; the smoke test
// and support staff compare that with the `at` of the input call. Kept in memory, last 100 only, nothing private.
var selfHits = new System.Collections.Concurrent.ConcurrentQueue<object>();
app.MapPost("/selftest/hit", (JsonElement b) =>
{
    selfHits.Enqueue(new { at = Environment.TickCount64, kind = b.TryGetProperty("kind", out var k) ? k.GetString() : "?", n = b.TryGetProperty("n", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : 0 });
    while (selfHits.Count > 100) selfHits.TryDequeue(out _);
    return Results.Ok();
});
app.MapGet("/selftest/hits", () => Results.Ok(selfHits.ToArray()));

// ---------- 1.4 control room: who controls each wall ----------
app.MapPost("/api/walls/{id}/control", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    if (Str(b, "action") is "take" or "takeover" or "hand" && licence.Block("ownership") is string pro) return Results.Json(new { error = pro, pro = true }, statusCode: 403);
    var err = owners.Act(a, id, Str(b, "action") ?? "", Str(b, "to"), Str(b, "note"));
    return err == null ? Results.Ok(new { ok = true, owner = owners.Of(id) is { } o ? new { o.Name, since = o.Since.ToString("o") } : null }) : Bad(err);
});
// People a wall can be handed to (operators and up who may use it): names only.
app.MapGet("/api/users/brief", (HttpContext c, string? wall) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var w = string.IsNullOrEmpty(wall) ? "main" : wall;
    return Results.Ok(new { users = store.Users.Where(u => u.On && Roles.Level(u.Role) >= 1 && u.Role != Roles.Api && (Roles.Level(u.Role) >= 3 || u.Walls == null || u.Walls.Contains(w)))
        .Select(u => new { u.Id, u.Name, u.Role, on = u.On }) });
});
app.MapPost("/api/sources/{id}/release", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    owners.KvmRelease(a, id); return Results.Ok(new { ok = true });
});

// ---------- 1.5 display nodes (Hipersign Display Node app, Android player) ----------
// A node pairs with its own key; no user account. Approving it, choosing its wall and removing it are for admins.
app.Map("/ws/node", async (HttpContext c, Nodes nodes) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await nodes.Serve(c, ws);
});
app.MapGet("/api/nodes", (HttpContext c, Nodes nodes) => Who(c) is { Level: >= 2 } ? Results.Ok(new { nodes = nodes.View(), portBase = Nodes.PortBase }) : Deny(Who(c)));
app.MapPost("/api/nodes/{id}/approve", (HttpContext c, string id, JsonElement b, Nodes nodes) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (store.Nodes.FirstOrDefault(x => x.Id == id) is not DisplayNode n) return Results.NotFound();
    // 10 Dec 2026 (note 26): display nodes are counted on the licence.
    var (allowed, why) = licence.Seats("nodes");
    if (!n.Approved && store.Nodes.Count(x => x.Approved) >= allowed) return Results.Json(new { error = why, licence = true }, statusCode: 403);
    var err = nodes.Approve(a, n, Str(b, "code"));
    if (err == null && b.ValueKind == JsonValueKind.Object && b.TryGetProperty("wall", out _)) err = nodes.Set(a, n, b);
    return err == null ? Results.Ok(new { ok = true }) : Bad(err);
});
app.MapPut("/api/nodes/{id}", (HttpContext c, string id, JsonElement b, Nodes nodes) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (store.Nodes.FirstOrDefault(x => x.Id == id) is not DisplayNode n) return Results.NotFound();
    if (!n.Approved) return Bad("Approve this display first.");
    var err = nodes.Set(a, n, b);
    return err == null ? Results.Ok(new { ok = true }) : Bad(err);
});
app.MapPost("/api/nodes/{id}/identify", async (HttpContext c, string id, Nodes nodes) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (store.Nodes.FirstOrDefault(x => x.Id == id) is not DisplayNode n) return Results.NotFound();
    return await nodes.Identify(n) ? Results.Ok(new { ok = true }) : Bad("That display is not connected now.");
});
app.MapDelete("/api/nodes/{id}", (HttpContext c, string id, Nodes nodes) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (store.Nodes.FirstOrDefault(x => x.Id == id) is not DisplayNode n) return Results.NotFound();
    nodes.Remove(a, n);
    return Results.Ok(new { ok = true });
});
app.MapGet("/app/gstreamer-runtime.msi", () =>
{
    var p = Path.Combine(Updates.AppDir, "node", "gstreamer-runtime.msi");
    return File.Exists(p) ? Results.File(p, "application/octet-stream", "gstreamer-runtime.msi") : Results.NotFound("The video runtime is not kept on this controller; use the full Display Node setup.");
});
app.MapGet("/app/display-node.apk", () =>
{
    var p = Path.Combine(Updates.AppDir, "node", "HipersignDisplayNode.apk");
    return File.Exists(p) ? Results.File(p, "application/vnd.android.package-archive", "HipersignDisplayNode.apk") : Results.NotFound("The Android Display Node app is not installed with this controller.");
});
app.MapGet("/app/display-node-setup.exe", () =>
{
    var p = Path.Combine(Updates.AppDir, "node", "HipersignDisplayNode-Setup.exe");
    return File.Exists(p) ? Results.File(p, "application/octet-stream", "HipersignDisplayNode-Setup.exe") : Results.NotFound("The Display Node setup is not installed with this controller.");
});

// ---------- 1.4 control room: operator PCs (Hipersign Operator app) ----------
Operators.StartEcho();
app.Map("/ws/operator", async (HttpContext c, Operators ops) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    var a = Who(c); if (a is not { Level: >= 1 } || owners.KeyOf(a) == null) { c.Response.StatusCode = 401; return; }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await ops.Serve(c, a, ws);
});
app.MapGet("/api/operators", (HttpContext c, Operators ops) => Who(c) is { Level: >= 1 } ? Results.Ok(new { pcs = ops.View() }) : Deny(Who(c)));
app.MapGet("/app/operator.exe", () =>
{
    var p = Path.Combine(Updates.AppDir, "operator", "HipersignOperator.exe");
    return File.Exists(p) ? Results.File(p, "application/octet-stream", "HipersignOperator.exe") : Results.NotFound("The Operator app is not installed with this controller.");
});
// 1.5 operator node: the screen sender (an LGPL FFmpeg build) that the Operator app fetches once.
// X-Sha256 lets the app check what it has and what it got; HEAD answers without the body.
string? ffHash = null; DateTime ffTime = default;
app.MapMethods("/app/operator-ffmpeg.exe", new[] { "GET", "HEAD" }, (HttpContext c) =>
{
    var p = Path.Combine(Updates.AppDir, "operator", "ffmpeg.exe");
    if (!File.Exists(p)) return Results.NotFound("The screen sender is not installed with this controller.");
    var t = File.GetLastWriteTimeUtc(p);
    if (ffHash == null || t != ffTime)
    {
        using var f = File.OpenRead(p);
        ffHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f)); ffTime = t;
    }
    c.Response.Headers["X-Sha256"] = ffHash;
    return Results.File(p, "application/octet-stream", "ffmpeg.exe");
});

// ---------- 1.4 control room: routing matrix ----------
// Puts a source into a window of the layout on a wall, as the routing matrix and Telnet ROUTE do.
string? Route(Actor a, string? wallId, string winId, string srcId)
{
    if (licence.Block("routing") is string pro) return pro;
    var wall = store.Walls.FirstOrDefault(w => Store.SameWall(w.Id, wallId)); if (wall == null) return "No such wall.";
    if (!a.CanWall(wall.Id)) return "You have no access to this wall.";
    var lay = store.Layouts.FirstOrDefault(l => l.Id == store.OnWallOf(wall.Id)); if (lay == null) return "Nothing is on this wall: recall a layout first.";
    if (!a.CanLayout(lay.Id)) return "You may not change the layout on this wall.";
    if (lay.Locked && a.Level < 3) return "The layout on the wall is locked.";
    if (owners.Guard(a, wall.Id) is string tk) return tk;
    var w = lay.Wins.FirstOrDefault(x => x.Id == winId); if (w == null) return "That window is no longer on the wall.";
    if (w.Locked) return "That window is locked.";
    var s = store.Sources.FirstOrDefault(x => x.Id == srcId); if (s == null || !a.CanSource(s.Id)) return "No such source.";
    if (w.Src == s.Id) return null;
    var n = Store.Reading(lay).IndexOf(w) + 1;
    w.Src = s.Id; w.Crop = (s.DefaultCrop ?? new double[4]).ToArray();
    store.SaveLayout(lay);
    store.Log(a, "Window", $"Routed {s.Name} to window {n} on {wall.Name}");
    return null;
}
Commands.RouteFn = Route;
app.MapPost("/api/route", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var err = Route(a, Str(b, "wall"), Str(b, "window") ?? "", Str(b, "source") ?? "");
    return err == null ? Results.Ok(new { ok = true }) : err.Contains("controlled by") ? Taken(err) : Bad(err);
});

// ---------- operate ----------
app.MapPost("/api/recall", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var id = b.TryGetProperty("id", out var i) ? i.GetString() : null;
    var name = b.TryGetProperty("layout", out var n) ? n.GetString() : null;
    var lay = store.Layouts.FirstOrDefault(l => l.Id == id) ?? store.Layouts.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
    if (lay == null || !a.CanLayout(lay.Id) || !a.CanWall(lay.WallId)) return Results.Json(new { error = "Layout not found." }, statusCode: 404);
    if (owners.Guard(a, lay.WallId) is string tk) return Taken(tk);
    if (Store.SameWall(lay.WallId, "main")) store.StopTour(a);
    store.SetOnWall(lay.Id); store.Log(a, "Layout", $"Recalled {lay.Name}");
    return Results.Ok(new { ok = true, layout = lay.Name });
});
app.MapPut("/api/tour", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    if (owners.Guard(a, "main") is string tk) return Taken(tk);
    var s = store.Settings;
    if (b.TryGetProperty("layouts", out var ls) && ls.ValueKind == JsonValueKind.Array)
        s.TourLayouts = ls.EnumerateArray().Select(x => x.GetString() ?? "").Where(id => store.Layouts.Any(l => l.Id == id) && a.CanLayout(id)).Distinct().ToList();
    if (b.TryGetProperty("sec", out var sec)) s.TourSec = Math.Clamp(sec.GetInt32(), 5, 86400);
    if (b.TryGetProperty("on", out var on))
    {
        if (on.GetBoolean() && s.TourLayouts.Count < 2) return Bad("Choose at least two layouts for the tour.");
        if (on.GetBoolean() != s.TourOn) store.Log(a, "Layout", on.GetBoolean() ? $"Layout tour started ({s.TourLayouts.Count} layouts, {s.TourSec} s each)" : "Layout tour stopped");
        s.TourOn = on.GetBoolean();
    }
    store.SaveSettings(s);
    return Results.Ok(new { ok = true, s.TourOn, s.TourLayouts, s.TourSec });
});
app.MapPost("/api/command", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a == null) return Deny(a);
    var line = b.TryGetProperty("cmd", out var x) ? x.GetString() ?? "" : "";
    if (string.IsNullOrWhiteSpace(line)) return Results.BadRequest(new { error = "Send the command as {\"cmd\": \"...\"}, e.g. {\"cmd\": \"STATUS?\"}" });
    return Results.Ok(new { reply = cmds.Run(line, a) });
});

// ---------- 1.1 folders, favourites, lock, export and import ----------
static string? CleanFolder(string? f)
{
    if (f == null) return null;
    var parts = f.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Length > 40 ? x[..40] : x).Take(4);
    return string.Join("/", parts);
}
// Move several sources or layouts into a folder ("" = no folder).
app.MapPost("/api/folders", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var kind = Str(b, "kind"); var folder = CleanFolder(Str(b, "folder")) ?? "";
    var ids = b.TryGetProperty("ids", out var x) && x.ValueKind == JsonValueKind.Array ? x.EnumerateArray().Select(e => e.GetString() ?? "").ToHashSet() : new HashSet<string>();
    int n = 0;
    if (kind == "source")
        foreach (var s in store.Sources.Where(s => ids.Contains(s.Id) && a.CanSource(s.Id)).ToList()) { s.Folder = folder; store.SaveSource(s); n++; }
    else if (kind == "layout")
        foreach (var l in store.Layouts.Where(l => ids.Contains(l.Id) && a.CanLayout(l.Id) && a.CanWall(l.WallId)).ToList())
        { if (l.Locked && a.Level < 3) continue; l.Folder = folder; store.SaveLayout(l); n++; }
    else return Bad("kind is source or layout.");
    store.Log(a, kind == "source" ? "Source" : "Layout", folder.Length == 0 ? $"Took {n} {kind}{(n == 1 ? "" : "s")} out of their folder" : $"Moved {n} {kind}{(n == 1 ? "" : "s")} to {folder}");
    return Results.Ok(new { moved = n });
});
// Favourites belong to the signed-in person.
// 14 Dec 2026: menus in the order people want, with the pages they do not use hidden. Hiding is tidiness, not
// security: rights still decide what each person may open. System can never be hidden.
MenuPref? MenuFrom(JsonElement b)
{
    if (b.ValueKind != JsonValueKind.Object || b.TryGetProperty("reset", out var r) && r.ValueKind == JsonValueKind.True) return null;
    List<string> L(string n) => b.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.Array
        ? x.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!.Trim()).Where(s => s.Length is > 0 and <= 60 && System.Text.RegularExpressions.Regex.IsMatch(s, @"^[a-z0-9:/_-]+$")).Distinct().Take(200).ToList() : new();
    var m = new MenuPref { Order = L("order"), Hidden = L("hidden") };
    m.Hidden.Remove("system");
    return m;
}
app.MapPut("/api/me/menu", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 0 }) return Deny(a);
    var u = store.Users.FirstOrDefault(x => x.Id == a.Id); if (u == null) return Bad("Only people who sign in have their own menu.");
    u.Menu = MenuFrom(b); store.SaveUser(u);
    return Results.Ok(new { menu = u.Menu, roleMenu = store.Settings.RoleMenus.GetValueOrDefault(a.Role) });
});
app.MapPut("/api/menus/{role}", (HttpContext c, string role, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var rl = Roles.All.FirstOrDefault(x => x.Equals(role, StringComparison.OrdinalIgnoreCase)); if (rl == null) return Results.NotFound();
    var m = MenuFrom(b); if (m == null) store.Settings.RoleMenus.Remove(rl); else store.Settings.RoleMenus[rl] = m;
    store.SaveSettings(store.Settings);
    store.Log(a, "Users", m == null ? $"Reset the menu for the {rl} role" : $"Set the menu for the {rl} role ({m.Hidden.Count} hidden)");
    return Results.Ok(new { roleMenus = store.Settings.RoleMenus });
});
app.MapPost("/api/me/favs", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var u = store.Users.FirstOrDefault(x => x.Id == a.Id); if (u == null) return Bad("Only people who sign in have favourites.");
    var id = Str(b, "id") ?? ""; var on = b.TryGetProperty("on", out var o) && o.ValueKind == JsonValueKind.True;
    if (!store.Sources.Any(s => s.Id == id) && !store.Layouts.Any(l => l.Id == id)) return Results.NotFound();
    u.Favs.Remove(id); if (on) u.Favs.Insert(0, id);
    u.Favs = u.Favs.Where(f => store.Sources.Any(s => s.Id == f) || store.Layouts.Any(l => l.Id == f)).Take(200).ToList();
    store.SaveUser(u);
    return Results.Ok(new { favs = u.Favs });
});
// Lock or unlock a layout (administrators).
app.MapPost("/api/layouts/{id}/lock", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var l = store.Layouts.FirstOrDefault(x => x.Id == id); if (l == null) return Results.NotFound();
    l.Locked = b.TryGetProperty("locked", out var x) && x.ValueKind == JsonValueKind.True; store.SaveLayout(l);
    store.Log(a, "Layout", $"{(l.Locked ? "Locked" : "Unlocked")} {l.Name}");
    return Results.Ok(new { l.Id, l.Locked });
});
// A copy of a source, with its password; the copy is filed in the same folder.
app.MapPost("/api/sources/{id}/duplicate", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    if (s.Type == SourceTypes.Hdmi || SourceTypes.Room(s.Type) || s.Type == SourceTypes.Document) return Bad("Capture inputs, room sources and PDF documents cannot be copied.");
    var n = JsonSerializer.Deserialize<Source>(JsonSerializer.Serialize(s))!;
    n.Id = Store.NewId("s"); n.Name = Clean(s.Name + " copy", 80); n.State = "idle"; n.Fmt = s.Type is SourceTypes.Media or SourceTypes.Image ? s.Fmt : ""; n.Token = null;
    store.SaveSource(n); Grant(a, source: n.Id); store.Log(a, "Source", $"Copied {s.Name} to {n.Name}");
    return Results.Ok(SourceView(n));
});
// Export: a JSON file with the layout and the sources it shows, or with chosen sources. Passwords are never exported.
object ExportSource(Source s) => new { s.Id, s.Name, s.Type, s.Addr, s.Backup, s.AddrLow, s.Transport, s.LowLatency, s.Loop, s.ReconnectSec, s.Reload, s.Zoom, s.User, s.Feed, s.FeedMin,
    s.Onvif, s.OnvifProfile, s.Ptz, s.Width, s.Height, s.Color, s.Bg, s.Speed, s.Items, s.Interval, s.DefaultCrop, folder = s.Folder ?? "" };
IResult ExportFile(object body, string name) =>
    Results.File(JsonSerializer.SerializeToUtf8Bytes(body, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }), "application/json",
        string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)) + ".wallpro.json");
app.MapGet("/api/layouts/{id}/export", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var l = store.Layouts.FirstOrDefault(x => x.Id == id); if (l == null) return Results.NotFound();
    if (!a.CanLayout(id) || !a.CanWall(l.WallId)) return NoRight("layout");
    var srcIds = new HashSet<string>(l.Wins.Select(w => w.Src));
    foreach (var cy in store.Sources.Where(s => srcIds.Contains(s.Id) && s.Type == SourceTypes.Cycle).ToList()) srcIds.UnionWith(cy.Items);
    if (l.BgImage != null) srcIds.Add(l.BgImage);
    var w = store.WallOf(l);
    return ExportFile(new { kind = "wallpro-layout", version = typeof(Store).Assembly.GetName().Version?.ToString(3), exported = DateTime.UtcNow.ToString("o"), wall = new { w.Cols, w.Rows, w.Dw, w.Dh },
        layout = new { l.Name, l.Desc, l.Bg, l.BgImage, folder = l.Folder ?? "", l.Wins }, sources = store.Sources.Where(s => srcIds.Contains(s.Id)).Select(ExportSource) }, l.Name);
});
app.MapGet("/api/sources/export", (HttpContext c, string? ids) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var want = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    var list = store.Sources.Where(s => (want.Count == 0 || want.Contains(s.Id)) && a.CanSource(s.Id)).ToList();
    if (list.Count == 0) return Results.NotFound();
    return ExportFile(new { kind = "wallpro-sources", version = typeof(Store).Assembly.GetName().Version?.ToString(3), exported = DateTime.UtcNow.ToString("o"), sources = list.Select(ExportSource) }, list.Count == 1 ? list[0].Name : "sources");
});
// Import a file from either export. A source that already exists here (same id, or same type and address) is reused;
// others are added without passwords. Video, image and PDF files are not in the export: their sources are reused
// by name if this controller has them, otherwise windows showing them are left out.
app.MapPost("/api/import", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var kind = Str(b, "kind");
    if (kind is not ("wallpro-layout" or "wallpro-sources")) return Bad("This is not a Wall Pro layout or sources file.");
    if (!b.TryGetProperty("sources", out var ss) || ss.ValueKind != JsonValueKind.Array) return Bad("The file has no sources list.");
    var map = new Dictionary<string, string>(); var added = new List<string>(); var reused = new List<string>(); var skipped = new List<string>();
    var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    var incoming = ss.EnumerateArray().Take(500).Select(e => JsonSerializer.Deserialize<Source>(e.GetRawText(), opts)).Where(x => x != null).Select(x => x!).ToList();
    // Plain sources first, cycles last (they point at the others).
    foreach (var s in incoming.OrderBy(x => x.Type == SourceTypes.Cycle ? 1 : 0))
    {
        var oldId = s.Id;
        var same = store.Sources.FirstOrDefault(x => x.Id == oldId && x.Type == s.Type && (x.Addr == s.Addr || SourceTypes.Room(x.Type) || x.Type == SourceTypes.Pattern))
                ?? store.Sources.FirstOrDefault(x => x.Type == s.Type && x.Addr == s.Addr && x.Addr.Length > 0 && x.Type is not (SourceTypes.Cycle or SourceTypes.Ticker))
                ?? (s.Type is SourceTypes.Media or SourceTypes.Image or SourceTypes.Document or SourceTypes.Hdmi ? store.Sources.FirstOrDefault(x => x.Type == s.Type && x.Name == s.Name) : null);
        if (same != null) { map[oldId] = same.Id; reused.Add(same.Name); continue; }
        if (s.Type is SourceTypes.Media or SourceTypes.Image or SourceTypes.Document or SourceTypes.Hdmi || SourceTypes.Room(s.Type) || s.Type == SourceTypes.Pattern) { skipped.Add(s.Name); continue; }
        s.Items = (s.Items ?? new()).Select(i => map.GetValueOrDefault(i, "")).Where(i => i.Length > 0).ToList();
        s.Secret = null; s.Folder ??= "";
        var before = store.Sources.Select(x => x.Id).ToHashSet();
        SaveSourceFrom(a, s, null);
        var made = store.Sources.FirstOrDefault(x => !before.Contains(x.Id));
        if (made == null) { skipped.Add(s.Name); continue; }
        map[oldId] = made.Id; added.Add(made.Name);
    }
    object? layout = null;
    if (kind == "wallpro-layout" && b.TryGetProperty("layout", out var lj) && lj.ValueKind == JsonValueKind.Object)
    {
        var l = JsonSerializer.Deserialize<Layout>(lj.GetRawText(), opts)!;
        var wallId = Str(b, "wallId"); wallId = string.IsNullOrEmpty(wallId) || wallId == "main" || !store.ExtraWalls.Any(x => x.Id == wallId) ? null : wallId;
        if (!a.CanWall(wallId)) return NoRight("wall");
        var name = Clean(l.Name, 80); if (name.Length == 0) name = "Imported layout";
        // 1.4: copies from the central console replace a layout of the same name (unless it is locked) instead of adding "(2)".
        var replace = b.TryGetProperty("replace", out var rp) && rp.ValueKind == JsonValueKind.True ? store.Layouts.FirstOrDefault(x => x.Name == name && x.WallId == wallId && !x.Locked) : null;
        if (replace != null && !a.CanLayout(replace.Id)) replace = null;
        var baseName = name; if (replace == null) for (int i = 2; store.Layouts.Any(x => x.Name == name && x.WallId == wallId); i++) name = $"{baseName} ({i})";
        var wins = l.Wins.Where(w => map.ContainsKey(w.Src) && a.CanSource(map[w.Src])).ToList();
        foreach (var w in wins) { w.Src = map[w.Src]; w.Id = Store.NewId("w"); }
        var nl = new Layout { Id = replace?.Id ?? Store.NewId("L"), WallId = wallId, Name = name, Desc = Clean(l.Desc, 200), Bg = l.Bg ?? "", BgImage = l.BgImage != null ? map.GetValueOrDefault(l.BgImage) : null, Folder = CleanFolder(l.Folder) ?? "", Wins = wins };
        NormLayoutBg(nl);
        // A layout made for a wall of another size is scaled to this one.
        var w0 = store.WallOf(nl); double fx = 1, fy = 1;
        if (b.TryGetProperty("wall", out var wj) && wj.TryGetProperty("cols", out var co) && wj.TryGetProperty("dw", out var dw) && wj.TryGetProperty("rows", out var ro) && wj.TryGetProperty("dh", out var dh))
        { var ow = co.GetDouble() * dw.GetDouble(); var oh = ro.GetDouble() * dh.GetDouble(); if (ow > 0 && oh > 0) { fx = w0.Cols * w0.Dw / ow; fy = w0.Rows * w0.Dh / oh; } }
        foreach (var w in nl.Wins) { w.X *= fx; w.W *= fx; w.Y *= fy; w.H *= fy; Norm(w, w0); }
        store.SaveLayout(nl); if (replace == null) Grant(a, layout: nl.Id);
        layout = new { nl.Id, nl.Name, windows = nl.Wins.Count, left = l.Wins.Count - nl.Wins.Count, replaced = replace != null };
    }
    store.Log(a, "Import", $"Imported {(layout != null ? "a layout and " : "")}{added.Count} new source{(added.Count == 1 ? "" : "s")}" + (skipped.Count > 0 ? $"; left out {string.Join(", ", skipped.Take(5))}" : ""));
    return Results.Ok(new { layout, added, reused, skipped });
});

// ---------- layouts ----------
app.MapPost("/api/layouts", (HttpContext c, Layout l) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    l.Id = Store.NewId("L"); l.Name = Clean(l.Name, 80); if (l.Name.Length == 0) return Bad("Give the layout a name.");
    l.Desc = Clean(l.Desc, 200); NormLayoutBg(l); l.Folder = CleanFolder(l.Folder); l.Locked = l.Locked && a.Level >= 3;
    if (l.Wins.Any(w => !a.CanSource(w.Src))) return NoRight("source");
    l.WallId = string.IsNullOrEmpty(l.WallId) || l.WallId == "main" ? null : store.ExtraWalls.Any(x => x.Id == l.WallId) ? l.WallId : null;
    if (!a.CanWall(l.WallId)) return NoRight("wall");
    foreach (var w in l.Wins) { w.Id = Store.NewId("w"); Norm(w, store.WallOf(l)); }
    store.SaveLayout(l); Grant(a, layout: l.Id); store.Log(a, "Layout", $"Created layout {l.Name}");
    return Results.Ok(l);
});
app.MapPut("/api/layouts/{id}", (HttpContext c, string id, Layout l) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var old = store.Layouts.FirstOrDefault(x => x.Id == id); if (old == null) return Results.NotFound();
    if (!a.CanLayout(id)) return NoRight("layout");
    // Windows of sources this person may not use can stay where they are, but not be added or switched to.
    if ((l.Wins ?? new()).Any(w => !a.CanSource(w.Src) && !old.Wins.Any(o => o.Id == w.Id && o.Src == w.Src))) return NoRight("source");
    if (!a.CanWall(old.WallId)) return NoRight("wall");
    if (old.Locked && a.Level < 3) return Results.Json(new { error = "This layout is locked. An administrator can unlock it." }, statusCode: 403);
    if (store.IsOnAnyWall(id) && owners.Guard(a, old.WallId) is string tk) return Taken(tk);
    var next = new Layout { Id = id, WallId = old.WallId, Name = old.Name, Desc = old.Desc, Wins = l.Wins ?? new(), Bg = old.Bg, BgImage = old.BgImage, Folder = old.Folder, Locked = old.Locked };
    if (a.Level >= 2) { if (Clean(l.Name, 80).Length > 0) next.Name = Clean(l.Name, 80); next.Desc = Clean(l.Desc, 200); next.Bg = l.Bg ?? ""; next.BgImage = l.BgImage; NormLayoutBg(next); if (l.Folder != null) next.Folder = CleanFolder(l.Folder); }
    foreach (var w in next.Wins) Norm(w, store.WallOf(next));
    next.Wins.RemoveAll(w => store.Sources.All(s => s.Id != w.Src));
    store.SaveLayout(next);
    var msg = Uri.UnescapeDataString(c.Request.Headers["X-Change"].ToString());
    store.Log(a, "Window", string.IsNullOrWhiteSpace(msg) ? $"Saved {next.Name}" : Clean(msg, 200) + $" ({next.Name})");
    return Results.Ok(next);
});
app.MapDelete("/api/layouts/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var l = store.Layouts.FirstOrDefault(x => x.Id == id); if (l == null) return Results.NotFound();
    if (!a.CanLayout(id)) return NoRight("layout");
    if (l.Locked) return Bad("This layout is locked. Unlock it first (administrators).");
    if (store.IsOnAnyWall(id)) return Bad("Recall another layout before deleting the one on the wall.");
    store.DeleteLayout(id); store.Log(a, "Layout", $"Deleted {l.Name}");
    return Results.Ok(new { ok = true });
});

// ---------- sources ----------
IResult SaveSourceFrom(Actor a, Source s, Source? old)
{
    s.Name = Clean(s.Name, 80); if (s.Name.Length == 0) return Bad("Give the source a name.");
    if (!SourceTypes.All.Contains(s.Type)) return Bad("Unknown source type.");
    s.Folder = s.Folder == null ? old?.Folder : CleanFolder(s.Folder);   // not sent = keep
    s.Addr = Clean(s.Addr, 1000); s.Backup = string.IsNullOrWhiteSpace(s.Backup) ? null : Clean(s.Backup, 1000);
    s.AddrLow = s.Type != SourceTypes.Stream || string.IsNullOrWhiteSpace(s.AddrLow) ? null : Clean(s.AddrLow, 1000);   // 28 Dec 2026
    if (s.AddrLow != null && !System.Text.RegularExpressions.Regex.IsMatch(s.AddrLow, "^(rtsps?|rtmps?|https?|udp|rtp|srt)://", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        return Bad("The small second stream starts with rtsp://, rtmp://, http(s)://, udp://, rtp:// or srt:// too.");
    if (s.Type is SourceTypes.Stream or SourceTypes.Web or SourceTypes.Vnc or SourceTypes.Rdp && s.Addr.Length == 0) return Bad("Enter the address.");
    if (s.Type == SourceTypes.Stream && !System.Text.RegularExpressions.Regex.IsMatch(s.Addr, "^(rtsps?|rtmps?|https?|udp|rtp|srt)://", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        return Bad("Stream addresses start with rtsp://, rtmp://, http(s)://, udp://, rtp:// or srt://");
    if (s.Type == SourceTypes.Web && !System.Text.RegularExpressions.Regex.IsMatch(s.Addr, "^https?://", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        return Bad("Web addresses start with http:// or https://");
    s.ReconnectSec = Math.Clamp(s.ReconnectSec, 1, 300); s.Zoom = Math.Clamp(s.Zoom, 25, 400); s.Reload = Math.Clamp(s.Reload, 0, 86400);
    s.Width = Math.Clamp(s.Width == 0 ? 1920 : s.Width, 640, 3840); s.Height = Math.Clamp(s.Height == 0 ? 1080 : s.Height, 480, 2160);
    s.User = string.IsNullOrWhiteSpace(s.User) ? null : Clean(s.User, 120);
    s.AudioDevice = string.IsNullOrWhiteSpace(s.AudioDevice) ? null : Clean(s.AudioDevice, 300);
    if (s.Type is SourceTypes.Vnc or SourceTypes.Rdp && !System.Text.RegularExpressions.Regex.IsMatch(s.Addr, @"^[A-Za-z0-9.\-_\[\]:]+$"))
        return Bad("Enter a host name or IP address, optionally with :port");
    s.Color = Hex(s.Color, "#ffffff"); s.Bg = Hex(s.Bg, "#101522"); s.Speed = Math.Clamp(s.Speed == 0 ? 160 : s.Speed, 20, 2000);
    if (s.Type == SourceTypes.Clock && s.Addr is not ("time" or "date" or "datetime" or "seconds")) s.Addr = "time";
    // 1.2: a ticker can take its text from an RSS or Atom feed.
    s.Feed = s.Type == SourceTypes.Ticker && !string.IsNullOrWhiteSpace(s.Feed) ? Clean(s.Feed, 1000) : null;
    if (s.Feed != null && !System.Text.RegularExpressions.Regex.IsMatch(s.Feed, "^https?://", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return Bad("Feed addresses start with http:// or https://");
    s.FeedMin = Math.Clamp(s.FeedMin == 0 ? 10 : s.FeedMin, 1, 1440);
    s.FeedStatus = s.Feed != null && old?.Feed == s.Feed ? old.FeedStatus : s.Feed != null ? "Reading the feed…" : null;
    if (s.Feed != null && s.Addr.Length == 0) s.Addr = old?.Feed == s.Feed && old.Addr.Length > 0 ? old.Addr : "Loading the headlines…";
    if (s.Type == SourceTypes.Ticker && s.Addr.Length == 0) return Bad("Enter the text to scroll, or a news feed.");
    if (s.Type == SourceTypes.Desktop && !System.Text.RegularExpressions.Regex.IsMatch(s.Addr, @"^(monitor:[1-9]|(window|wgc):.{1,200})$"))
        return Bad("Choose a monitor, or type part of the window title.");
    s.Items ??= new();
    if (s.Type == SourceTypes.Cycle)
    {
        s.Items = s.Items.Where(id => store.Sources.Any(x => x.Id == id && x.Type != SourceTypes.Cycle) && (a.CanSource(id) || old?.Items.Contains(id) == true)).Distinct().Take(32).ToList();
        if (s.Items.Count < 2) return Bad("Pick at least two sources to cycle through.");
        s.Interval = Math.Clamp(s.Interval == 0 ? 10 : s.Interval, 3, 3600);
        s.Addr = "";
    }
    else s.Items = new();
    // 1.5: "Operator PC" sources are made by the Hipersign Operator app; an edit keeps their port, passphrase and PC.
    if (s.Type == SourceTypes.Sender && old?.Type != SourceTypes.Sender) return Bad("Operator PC sources appear when someone sends a screen from the Hipersign Operator app.");
    s.Sender = old?.Type == SourceTypes.Sender ? old.Sender : null;
    if (old?.Type == SourceTypes.Sender) { s.Type = old.Type; s.Addr = old.Addr; s.Width = old.Width; s.Height = old.Height; }
    if (old != null)
    {
        if (old.Type is SourceTypes.Hdmi or SourceTypes.Media or SourceTypes.Image or SourceTypes.Pattern or SourceTypes.Document or SourceTypes.Share or SourceTypes.Welcome) { s.Type = old.Type; s.Addr = old.Addr; }
        s.Token = old.Token; s.Page = old.Page;
        s.Secret = string.IsNullOrEmpty(s.Secret) || old.Type == SourceTypes.Sender ? old.Secret : Secrets.Protect(s.Secret);
        s.State = old.State; s.Fmt = old.Fmt;
        s.DefaultCrop = s.DefaultCrop == null ? old.DefaultCrop : NormCrop(s.DefaultCrop);
        // ONVIF details come from "Find cameras", not from the edit form.
        s.Onvif = old.Onvif; s.OnvifProfile = old.OnvifProfile; s.Ptz = old.Ptz;
    }
    else
    {
        if (s.Type == SourceTypes.Document) return Bad("Upload PDF documents with \"Upload video or image\".");
        if (SourceTypes.Room(s.Type)) return Bad("Room sources are built in.");
        s.Id = Store.NewId("s"); s.State = "idle"; s.Fmt = ""; s.Secret = Secrets.Protect(s.Secret); s.Token = null;
        if (s.Type != SourceTypes.Stream || s.Onvif is not { Length: > 0 } ov || !Uri.TryCreate(ov, UriKind.Absolute, out _)) { s.Onvif = null; s.OnvifProfile = null; s.Ptz = false; }
    }
    s.Visca = string.IsNullOrWhiteSpace(s.Visca) ? null : s.Visca.Trim()[..Math.Min(80, s.Visca.Trim().Length)];
    store.SaveSource(s); if (old == null) Grant(a, source: s.Id);
    store.Log(a, "Source", $"{(old == null ? "Added" : "Edited")} {SourceTypes.Label(s.Type).ToLowerInvariant()} {s.Name}");
    return Results.Ok(SourceView(s));
}
app.MapPost("/api/sources", (HttpContext c, Source s) => Who(c) is { Level: >= 2 } a ? SaveSourceFrom(a, s, null) : Deny(Who(c)));
// 0.8: the crop new windows of this source start with (null or all zero = none).
// 1 Jan 2027: the order of the sources in every list. {ids: [...]} puts those in that order; {reset: true} goes back.
app.MapPut("/api/sources/order", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    List<string>? ids = null;
    if (!(b.ValueKind == JsonValueKind.Object && b.TryGetProperty("reset", out var rs) && rs.ValueKind == JsonValueKind.True))
    {
        try { ids = b.GetProperty("ids").Deserialize<List<string>>(); } catch { }
        if (ids == null) return Bad("The order could not be read.");
        ids = ids.Where(x => x != null && a.CanSource(x)).ToList();
    }
    var all = store.ArrangeSources(ids);
    store.Log(a, "Source", ids == null ? "Sources back in their original order" : "Arranged the order of the sources");
    return Results.Ok(new { ids = all.Where(a.CanSource) });
});
app.MapPost("/api/sources/{id}/crop", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id);
    if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    double[]? crop = null;
    if (b.TryGetProperty("crop", out var cr) && cr.ValueKind == JsonValueKind.Array && cr.GetArrayLength() == 4)
        crop = NormCrop(cr.EnumerateArray().Select(x => x.GetDouble()).ToArray());
    s.DefaultCrop = crop is { } cc && cc.Any(v => v > 0) ? cc : null;
    store.SaveSource(s);
    store.Log(a, "Sources", s.DefaultCrop == null ? $"Cleared the default crop of {s.Name}" : $"Saved a default crop for {s.Name}");
    return Results.Ok(new { s.Id, s.DefaultCrop });
});
app.MapPut("/api/sources/{id}", (HttpContext c, string id, Source s) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var old = store.Sources.FirstOrDefault(x => x.Id == id); if (old == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    s.Id = id; return SaveSourceFrom(a, s, old);
});
app.MapDelete("/api/sources/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    // 22 Dec 2026: a capture input can be deleted when another input uses the same channel (a duplicate); the last
    // one of a channel stays, because it comes from the hardware. Its windows move to the input that stays.
    if (s.Type == SourceTypes.Hdmi)
    {
        // 31 Dec 2026: "dshow:<name>" and "<name>" are one channel; and an input whose device is no longer in the
        // controller (a renumbered or removed card) can be deleted once no layout uses it.
        var twin = store.Sources.FirstOrDefault(x => x.Id != s.Id && x.Type == SourceTypes.Hdmi && EngineLink.SameChannel(x.Addr, s.Addr));
        if (twin != null) { foreach (var l in store.Layouts.Where(l => l.Wins.Any(w => w.Src == s.Id)).ToList()) { foreach (var w in l.Wins.Where(w => w.Src == s.Id)) w.Src = twin.Id; store.SaveLayout(l); } }
        else if (!link.DeviceGone(s)) return Bad("Capture inputs come from the hardware and cannot be deleted. This is the only entry for this channel.");
        else
        {
            var used = store.Layouts.Where(l => l.Wins.Any(w => w.Src == s.Id)).Select(l => l.Name).ToList();
            if (used.Count > 0) return Bad($"This input is not connected, but it is still in the layout {string.Join(", ", used.Take(3))}. Take it out of the layout first.");
            var st = store.Settings; var ch = false;
            if (st.RoomHdmi == s.Id) { st.RoomHdmi = null; ch = true; }
            if (st.RoomCamera == s.Id) { st.RoomCamera = null; ch = true; }
            if (ch) store.SaveSettings(st);
        }
    }
    if (SourceTypes.Room(s.Type)) return Bad("Room sources are built in and cannot be deleted.");
    if (s.Type is SourceTypes.Media or SourceTypes.Image or SourceTypes.Document) { try { File.Delete(Path.Combine(store.MediaDir, Path.GetFileName(s.Addr))); } catch { } }
    store.DeleteSource(id); store.Log(a, "Source", $"Deleted {s.Name}");
    foreach (var cy in store.Sources.Where(x => x.Type == SourceTypes.Cycle && x.Items.Contains(id)).ToList()) { cy.Items.Remove(id); store.SaveSource(cy); }
    return Results.Ok(new { ok = true });
});
// 1.4: the stored file of an uploaded video, image or PDF (editors), e.g. for copying it to other controllers.
app.MapGet("/api/sources/{id}/file", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Media or SourceTypes.Image or SourceTypes.Document);
    if (s == null || !a.CanSource(s.Id)) return Results.NotFound();
    var path = Path.Combine(store.MediaDir, Path.GetFileName(s.Addr));
    return File.Exists(path) ? Results.File(path, "application/octet-stream", s.Name + Path.GetExtension(path), enableRangeProcessing: true) : Results.NotFound();
});
app.MapPost("/api/media", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (!c.Request.HasFormContentType) return Bad("Send the file as a form upload.");
    var form = await c.Request.ReadFormAsync();
    var f = form.Files.FirstOrDefault(); if (f == null || f.Length == 0) return Bad("Choose a file.");
    // 16 Dec 2026 (R1): Sign Pro Cloud storage: 1 GB and 100 MB a file on the free plan, 1 GB per licensed screen on paid plans (30 Dec 2026; was 5 GB).
    if (CloudStorage() is var (used, limit, perFile) && limit > 0)
    {
        if (perFile > 0 && f.Length > perFile) return Results.Json(new { error = $"The free plan takes files up to {perFile >> 20} MB; this one is {f.Length / 1048576.0:0} MB. " + Licence.FreeUpgrade, upgrade = true }, statusCode: 402);
        if (used + f.Length > limit) return Results.Json(new { error = $"Your storage is full: {used / 1073741824.0:0.00} GB of {limit / 1073741824.0:0.#} GB used. Remove files you no longer play, or upgrade for more space.", upgrade = true }, statusCode: 402);
    }
    var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
    var video = new[] { ".mp4", ".mov", ".mkv", ".avi", ".wmv", ".m4v", ".webm", ".ts", ".mpg", ".mpeg" };
    var image = new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };
    var office = Office.Exts.Contains(ext);
    var type = video.Contains(ext) ? SourceTypes.Media : image.Contains(ext) ? SourceTypes.Image : ext == ".pdf" || office ? SourceTypes.Document : null;
    if (type == null) return Bad("Use a video (MP4, MOV, MKV…), an image (PNG, JPG, BMP), a PDF or a PowerPoint file.");
    var stored = Store.NewId("m") + (office ? ".pdf" : ext);
    if (office)
    {
        // 12 Dec 2026: a PowerPoint (or Word) file is kept as the PDF it converts to; screens show it page by page.
        var tmp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ext);
        try
        {
            await using (var fs0 = File.Create(tmp)) await f.CopyToAsync(fs0);
            var pdf = await Office.ToPdf(tmp, c.RequestAborted);
            File.Move(pdf, Path.Combine(store.MediaDir, stored));
        }
        catch (Exception e) { return Bad(e.Message); }
        finally { try { File.Delete(tmp); } catch { } }
    }
    else { await using (var fs = File.Create(Path.Combine(store.MediaDir, stored))) await f.CopyToAsync(fs); }
    var name = Clean(form["name"].ToString(), 80); if (name.Length == 0) name = Path.GetFileName(f.FileName);
    if (office) name = Path.GetFileNameWithoutExtension(name) is { Length: > 0 } nn ? nn : name;
    var s = new Source { Id = Store.NewId("s"), Name = name, Type = type, Addr = stored, Fmt = $"{(type == SourceTypes.Media ? "Video" : type == SourceTypes.Document ? "PDF" : "Image")} · {f.Length / 1048576.0:0.0} MB" };
    if (type == SourceTypes.Document) { s.Token = Store.NewKey(); s.Page = 1; }
    s.Bytes = new FileInfo(Path.Combine(store.MediaDir, stored)).Length; if (office) s.Fmt = $"PDF (from {ext.TrimStart('.').ToUpperInvariant()}) · {s.Bytes / 1048576.0:0.0} MB"; if (type == SourceTypes.Image && MediaInfo.ImageSize(Path.Combine(store.MediaDir, stored)) is var (iw, ih) && iw > 0) { s.MediaW = iw; s.MediaH = ih; }
    var fold = Clean(form["folder"].ToString(), 60); if (fold.Length > 0) s.Folder = fold;
    store.SaveSource(s); Grant(a, source: s.Id); store.Log(a, "Source", $"Uploaded {s.Name}");
    return Results.Ok(SourceView(s));
});

// 12 Dec 2026: the media library: name, folder, tags and expiry of a file; its size as the browser measured it (videos);
// many files at once; and where each file is used.
app.MapPut("/api/media/{id}", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document); if (s == null) return Results.NotFound();
    if (!a.CanSource(id)) return NoRight("source");
    if (b["name"] is not null) { var n = Clean((string?)b["name"], 80); if (n.Length == 0) return Bad("Name the file."); s.Name = n; }
    if (b["folder"] is not null) { var f = Clean((string?)b["folder"], 60); s.Folder = f.Length > 0 ? f : null; }
    if (b["tags"] is JsonArray ta) s.Tags = MediaInfo.CleanTags(ta.Select(x => (string?)x));
    if (b["expires"] is not null) { var e = (string?)b["expires"] ?? ""; if (e.Length > 0 && !DateTime.TryParseExact(e, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _)) return Bad("Expiry date as yyyy-MM-dd."); s.Expires = e.Length > 0 ? e : null; }
    store.SaveSource(s); store.Touch("signage"); store.Log(a, "Source", $"Changed {s.Name} in the media library");
    return Results.Ok(SourceView(s));
});
app.MapPost("/api/media/{id}/info", (HttpContext c, string id, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Sources.FirstOrDefault(x => x.Id == id && x.Type is SourceTypes.Media or SourceTypes.Image); if (s == null) return Results.NotFound();
    if (s.MediaW > 0 && s.Type == SourceTypes.Image) return Results.Ok();
    int I(string k) { try { return Math.Clamp((int?)b[k] ?? 0, 0, 32768); } catch { return 0; } }
    double dur = 0; try { dur = Math.Clamp((double?)b["dur"] ?? 0, 0, 864000); } catch { }
    if (I("w") > 0 && I("h") > 0) { s.MediaW = I("w"); s.MediaH = I("h"); if (dur > 0) s.Duration = Math.Round(dur, 1); if (s.Bytes == 0 && File.Exists(Path.Combine(store.MediaDir, Path.GetFileName(s.Addr)))) s.Bytes = new FileInfo(Path.Combine(store.MediaDir, Path.GetFileName(s.Addr))).Length; store.SaveSource(s); }
    return Results.Ok();
});
app.MapPost("/api/media/bulk", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var ids = (b["ids"] as JsonArray ?? new()).Select(x => (string?)x).Where(x => x != null).Distinct().Take(1000).ToList();
    var act = (string?)b["action"] ?? ""; var val = (string?)b["value"] ?? "";
    var list = store.Sources.Where(x => ids.Contains(x.Id) && x.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document && a.CanSource(x.Id)).ToList();
    if (list.Count == 0) return Bad("Choose some files.");
    if (act == "expires" && val.Length > 0 && !DateTime.TryParseExact(val, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _)) return Bad("Expiry date as yyyy-MM-dd.");
    foreach (var s in list)
    {
        switch (act)
        {
            case "delete": try { File.Delete(Path.Combine(store.MediaDir, Path.GetFileName(s.Addr))); } catch { } store.DeleteSource(s.Id);
                foreach (var cy in store.Sources.Where(x => x.Type == SourceTypes.Cycle && x.Items.Contains(s.Id)).ToList()) { cy.Items.Remove(s.Id); store.SaveSource(cy); } continue;
            case "folder": s.Folder = Clean(val, 60) is { Length: > 0 } f ? f : null; break;
            case "tag": s.Tags = MediaInfo.CleanTags((s.Tags ?? new()).Append(val)); break;
            case "untag": s.Tags = (s.Tags ?? new()).Where(t => !t.Equals(val.Trim(), StringComparison.OrdinalIgnoreCase)).ToList(); break;
            case "expires": s.Expires = val.Length > 0 ? val : null; break;
            default: return Bad("Unknown action.");
        }
        store.SaveSource(s);
    }
    store.Touch("signage"); store.Log(a, "Source", $"Media library: {act} on {list.Count} file{(list.Count == 1 ? "" : "s")}" + (val.Length > 0 && act != "delete" ? $" ({val})" : ""));
    return Results.Ok(new { done = list.Count });
});
// 19 Dec 2026 (Adipoly: folders in the media library, made first and files kept in them): folders kept even while empty,
// renamed (their files move with them) and removed (their files stay, out of any folder).
List<string> MediaFolderList() => store.Settings.MediaFolders.Concat(store.Sources.Where(x => x.Type is SourceTypes.Image or SourceTypes.Media or SourceTypes.Document).Select(x => x.Folder ?? "")).Where(f => f.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
app.MapGet("/api/media/folders", (HttpContext c) => Who(c) is { } a ? Results.Ok(MediaFolderList()) : Deny(null));
app.MapPost("/api/media/folders", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var name = Clean((string?)b["name"] ?? "", 60).Replace("/", "-").Trim(); if (name.Length == 0) return Bad("Type a name for the folder.");
    if (MediaFolderList().Any(f => f.Equals(name, StringComparison.OrdinalIgnoreCase))) return Bad($"There is already a folder {name}.");
    store.Settings.MediaFolders.Add(name); store.SaveSettings(store.Settings); store.Touch("all"); store.Log(a, "Source", $"Media library: new folder {name}");
    return Results.Ok(MediaFolderList());
});
app.MapPut("/api/media/folders", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var from = (string?)b["from"] ?? ""; var to = Clean((string?)b["to"] ?? "", 60).Replace("/", "-").Trim();
    if (to.Length == 0) return Bad("Type the new name.");
    if (!MediaFolderList().Any(f => f.Equals(from, StringComparison.OrdinalIgnoreCase))) return Results.NotFound();
    if (!to.Equals(from, StringComparison.OrdinalIgnoreCase) && MediaFolderList().Any(f => f.Equals(to, StringComparison.OrdinalIgnoreCase))) return Bad($"There is already a folder {to}.");
    store.Settings.MediaFolders = store.Settings.MediaFolders.Select(f => f.Equals(from, StringComparison.OrdinalIgnoreCase) ? to : f).Distinct().ToList();
    if (!store.Settings.MediaFolders.Contains(to)) store.Settings.MediaFolders.Add(to);
    store.SaveSettings(store.Settings);
    foreach (var s in store.Sources.Where(x => string.Equals(x.Folder, from, StringComparison.OrdinalIgnoreCase)).ToList()) { s.Folder = to; store.SaveSource(s); }
    store.Touch("all"); store.Log(a, "Source", $"Media library: folder {from} renamed {to}");
    return Results.Ok(MediaFolderList());
});
app.MapDelete("/api/media/folders", (HttpContext c, string name) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    store.Settings.MediaFolders = store.Settings.MediaFolders.Where(f => !f.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList(); store.SaveSettings(store.Settings);
    var n = 0; foreach (var s in store.Sources.Where(x => string.Equals(x.Folder, name, StringComparison.OrdinalIgnoreCase)).ToList()) { s.Folder = null; store.SaveSource(s); n++; }
    store.Touch("all"); store.Log(a, "Source", $"Media library: folder {name} removed ({n} file{(n == 1 ? "" : "s")} kept, out of any folder)");
    return Results.Ok(new { moved = n, folders = MediaFolderList() });
});
app.MapGet("/api/media/usage", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var u = new Dictionary<string, List<string>>();
    void Add(string? id, string where) { if (string.IsNullOrEmpty(id)) return; if (!u.TryGetValue(id, out var l)) u[id] = l = new(); if (!l.Contains(where)) l.Add(where); }
    foreach (var p in store.DsPlaylists) foreach (var i in p.Items)
    {
        if (i.Kind == "media") Add(i.Src, "Sign Pro playlist: " + p.Name);
        if (i.Kind == "design" && i.Design != null) { Add(i.Design.BgSrc, "Sign Pro slide in " + p.Name); foreach (var e in i.Design.Els) Add(e.Src, "Sign Pro slide in " + p.Name); }
    }
    Add(store.Settings.DsBrand.Logo, "Sign Pro brand kit");
    foreach (var l in store.Layouts) foreach (var w in l.Wins) Add(w.Src, "Wall layout: " + l.Name);
    foreach (var cy in store.Sources.Where(x => x.Type == SourceTypes.Cycle)) foreach (var id in cy.Items) Add(id, "Cycle: " + cy.Name);
    foreach (var i in store.Settings.SignageItems) Add(i.Src, "Meeting room idle screen");
    foreach (var i in store.Settings.DoorSignItems) Add(i.Src, "Book Pro door panels");
    return Results.Ok(u);
});

// ---------- wall, schedules, users, settings ----------
// A wall: the main wall (id "main" or none) or another wall on this controller. A new id creates a wall.
IResult SaveWallFrom(Actor a, Wall w, bool create)
{
    w.Cols = Math.Clamp(w.Cols, 1, 8); w.Rows = Math.Clamp(w.Rows, 1, 8);
    if (w.Led)
    {   // LED wall: any LED area that fits inside the output, drawn pixel for pixel.
        w.OutW = Math.Clamp(w.OutW, 320, 7680); w.OutH = Math.Clamp(w.OutH, 180, 4320);
        if (w.Dw < 32 || w.Dh < 32) return Bad("The LED area must be at least 32×32 pixels.");
        w.LedX = Math.Max(0, w.LedX); w.LedY = Math.Max(0, w.LedY);
        if (w.LedX + w.Dw > w.OutW || w.LedY + w.Dh > w.OutH) return Bad($"The LED area ({w.Dw}×{w.Dh} at {w.LedX},{w.LedY}) does not fit inside the {w.OutW}×{w.OutH} output.");
        w.CabW = Math.Clamp(w.CabW, 0, 2048); w.CabH = Math.Clamp(w.CabH, 0, 2048);
        w.Bezel = 0;
    }
    else if (w.Dw is < 320 or > 7680 || w.Dh is < 180 or > 7680) return Bad("Unsupported display resolution: use 320 to 7680 pixels each way.");
    w.Name = Clean(w.Name, 60);
    w.Bezel = Math.Clamp(w.Bezel, 0, 400);
    if (!System.Text.RegularExpressions.Regex.IsMatch(w.Bg ?? "", "^#[0-9a-fA-F]{6}$")) w.Bg = "#000000";
    w.Monitors = (w.Monitors ?? new()).Select(m => Clean(m, 64)).Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(64).ToList();
    if (create) { w.Id = Store.NewId("wl"); if (w.Name.Length == 0) w.Name = $"Wall {store.ExtraWalls.Count + 2}"; w.OnWall = null; }
    else if (string.IsNullOrEmpty(w.Id) || w.Id == "main") { w.Id = "main"; if (w.Name.Length == 0) w.Name = "Main wall"; }
    else if (store.ExtraWalls.All(x => x.Id != w.Id)) return Results.NotFound();
    // 1.5: a network wall uses display nodes only (none of this PC's outputs); the main wall always has outputs.
    if (w.Id == "main") w.Network = false;
    if (w.Network) { w.Monitors.Clear(); w.Led = false; }
    if (!a.CanWall(w.Id) && !create) return NoRight("wall");
    // An output belongs to one wall only.
    var taken = store.Walls.Where(x => x.Id != w.Id).SelectMany(x => x.Monitors).ToHashSet(StringComparer.OrdinalIgnoreCase);
    if (w.Monitors.FirstOrDefault(m => taken.Contains(m)) is string dup) return Bad($"{dup} already belongs to another wall.");
    if (!create)
    {
        var old = store.WallById(w.Id); w.OnWall = old.OnWall;
        double kx = (double)w.Width / old.Width, ky = (double)w.Height / old.Height;
        foreach (var l in store.Layouts.Where(l => Store.SameWall(l.WallId, w.Id)).ToList())
        {
            foreach (var win in l.Wins) { win.X *= kx; win.Y *= ky; win.W *= kx; win.H *= ky; Norm(win, w); }
            store.SaveLayout(l);
        }
    }
    // 23 Dec 2026: the grids saved with a wall are changed only by PUT /api/walls/{id}/grids, never by saving the wall.
    w.Grids = create ? new() : (store.WallById(w.Id)?.Grids ?? new());
    store.SaveWall(w);
    if (create)
    {   // Every new wall starts with a "Display numbers" layout so installers can check the wiring.
        var l = new Layout { Id = Store.NewId("L"), Name = $"{w.Name}: display numbers", WallId = w.Id, Wins = { new Win { Id = Store.NewId("w"), Src = "p-id", X = 0, Y = 0, W = w.Width, H = w.Height, Z = 1, Cap = false } } };
        store.SaveLayout(l); store.SetOnWall(l.Id); Grant(a, layout: l.Id);
    }
    store.Log(a, "Display", $"{(create ? "Added" : "Set")} {w.Name}: {w.Cols}×{w.Rows} at {w.Dw}×{w.Dh}{(w.Led ? $" LED area in {w.OutW}×{w.OutH} outputs at {w.LedX},{w.LedY}" : "")}{(w.Monitors.Count > 0 ? ", outputs " + string.Join(", ", w.Monitors) : "")}");
    return Results.Ok(w);
}
// 23 Dec 2026 (Wall Pro grid round 2): the grids saved with a wall (shared by every console) and the window styles.
static List<double[]>? CleanCells(List<double[]>? cells)
{
    if (cells == null) return null;
    var o = new List<double[]>();
    foreach (var c in cells.Take(64))
    {
        if (c == null || c.Length != 4 || c.Any(v => double.IsNaN(v) || double.IsInfinity(v))) continue;
        double x = Math.Clamp(c[0], 0, 1), y = Math.Clamp(c[1], 0, 1), w = Math.Clamp(c[2], 0.01, 1 - x), h = Math.Clamp(c[3], 0.01, 1 - y);
        if (w >= 0.01 && h >= 0.01) o.Add(new[] { Math.Round(x, 5), Math.Round(y, 5), Math.Round(w, 5), Math.Round(h, 5) });
    }
    return o.Count > 0 ? o : null;
}
app.MapPut("/api/walls/{id}/grids", (HttpContext c, string id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var w = store.Walls.FirstOrDefault(x => Store.SameWall(x.Id, id)); if (w == null) return Results.NotFound();
    if (!a.CanWall(w.Id)) return NoRight("wall");
    List<WallGrid>? gs; try { gs = b.GetProperty("grids").Deserialize<List<WallGrid>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)); } catch { return Bad("The grids could not be read."); }
    var n = w.Cols * w.Rows; var outp = new List<WallGrid>();
    foreach (var g in (gs ?? new()).Take(40))
    {
        g.Name = Clean(g.Name, 40); if (g.Name.Length == 0) continue;
        g.Id = string.IsNullOrWhiteSpace(g.Id) ? Store.NewId("gr") : Clean(g.Id, 40);
        g.Scope = g.Scope == "display" ? "display" : "wall"; g.Disp = g.Scope == "wall" ? 0 : Math.Clamp(g.Disp, 0, n);
        g.C = Math.Clamp(g.C, 1, 8); g.R = Math.Clamp(g.R, 1, 8); g.Cells = CleanCells(g.Cells);
        outp.Add(g);
    }
    var defs = outp.Where(g => g.Default).ToList(); foreach (var g in defs.Skip(1)) g.Default = false;
    w.Grids = outp; store.SaveWall(w);
    store.Log(a, "Display", $"Saved grids of {w.Name}: {(outp.Count == 0 ? "none" : string.Join(", ", outp.Select(g => g.Name + (g.Default ? " (default)" : ""))))}");
    return Results.Ok(new { grids = w.Grids });
});
app.MapPut("/api/winstyles", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    List<WinStyle>? ss; try { ss = b.GetProperty("styles").Deserialize<List<WinStyle>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)); } catch { return Bad("The styles could not be read."); }
    var outp = new List<WinStyle>();
    foreach (var st in (ss ?? new()).Take(50))
    {
        st.Name = Clean(st.Name, 40); if (st.Name.Length == 0) continue;
        st.Id = string.IsNullOrWhiteSpace(st.Id) ? Store.NewId("ws") : Clean(st.Id, 40);
        if (!System.Text.RegularExpressions.Regex.IsMatch(st.Bcol ?? "", "^#[0-9a-fA-F]{6}$")) st.Bcol = "#e5484d";
        st.LabelPos = st.LabelPos is "tl" or "tc" or "tr" or "bl" or "bc" or "br" ? st.LabelPos : "tl";
        st.Fit = st.Fit is "stretch" or "fit" or "fill" ? st.Fit : "stretch";
        st.BorderW = Math.Clamp(st.BorderW, 0, 60); st.Opacity = Math.Clamp(st.Opacity, 0, 100);
        if (st.Crop != null && (st.Crop.Length != 4 || st.Crop.Any(v => double.IsNaN(v) || v < 0 || v > 95))) st.Crop = null;
        outp.Add(st);
    }
    var s0 = store.Settings; s0.WinStyles = outp; store.SaveSettings(s0);
    store.Log(a, "Layout", $"Saved window styles: {(outp.Count == 0 ? "none" : string.Join(", ", outp.Select(x => x.Name)))}");
    return Results.Ok(new { styles = outp });
});
app.MapPut("/api/wall", (HttpContext c, Wall w) => Who(c) is { Level: >= 2 } a ? SaveWallFrom(a, w, false) : Deny(Who(c)));
app.MapPost("/api/walls", (HttpContext c, Wall w) => Who(c) is { Level: >= 3 } a ? SaveWallFrom(a, w, true) : Deny(Who(c)));
app.MapDelete("/api/walls/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var w = store.ExtraWalls.FirstOrDefault(x => x.Id == id); if (w == null) return id == "main" ? Bad("The main wall cannot be deleted.") : Results.NotFound();
    var n = store.Layouts.Count(l => l.WallId == id);
    store.DeleteWall(id); store.Log(a, "Display", $"Deleted {w.Name} and its {n} layout{(n == 1 ? "" : "s")}");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/schedules", (HttpContext c, Schedule s) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (s.Action is not ("layout" or "screens-on" or "screens-off" or "restart" or "shutdown" or "command" or "record")) s.Action = "layout";
    if (s.Action == "record")
    {
        if (s.Rec == null) return Bad("Choose what to record.");
        s.Rec.Kind = s.Rec.Kind is "region" or "source" ? s.Rec.Kind : "wall";
        if (s.Rec.Kind == "source" && store.Sources.All(x => x.Id != s.Rec.Source)) return Bad("Pick the source to record.");
        if (s.Rec.Kind != "source" && !string.IsNullOrEmpty(s.Rec.Wall) && s.Rec.Wall != "main" && store.ExtraWalls.All(w => w.Id != s.Rec.Wall)) return Bad("Pick the wall to record.");
        s.Rec.W = Math.Clamp(s.Rec.W, 0.02, 1); s.Rec.H = Math.Clamp(s.Rec.H, 0.02, 1);
        s.Rec.X = Math.Clamp(s.Rec.X, 0, 1 - s.Rec.W); s.Rec.Y = Math.Clamp(s.Rec.Y, 0, 1 - s.Rec.H);
        s.Rec.Name = string.IsNullOrWhiteSpace(s.Rec.Name) ? null : Clean(s.Rec.Name, 80);
        if (s.RecMin < 1 || s.RecMin > 24 * 60) return Bad("Record for 1 minute to 24 hours.");
    }
    else s.Rec = null;
    if (s.Action is "restart" or "shutdown" && a.Level < 3) return Deny(a);
    if (s.Action == "layout" && store.Layouts.All(l => l.Id != s.Lay)) return Bad("Pick a layout.");
    if (s.Action == "command") { s.Cmd = Clean(s.Cmd, 300); if (s.Cmd.Length == 0) return Bad("Enter the command, e.g. WEB Dashboard RELOAD."); } else s.Cmd = null;
    if (!System.Text.RegularExpressions.Regex.IsMatch(s.Time ?? "", "^([01]\\d|2[0-3]):[0-5]\\d$")) return Bad("Time must be HH:MM.");
    s.Id = string.IsNullOrEmpty(s.Id) || store.Schedules.All(x => x.Id != s.Id) ? Store.NewId("sc") : s.Id;
    s.Days = Clean(s.Days, 60); if (!Scheduler.ValidDays(s.Days)) return Bad("Days: Daily, Mon–Fri, Sat–Sun, a list like Mon,Wed, monthly like M:1,15,L or M:2Tue, or one date like Date:2026-12-24.");
    s.LastRun = store.Schedules.FirstOrDefault(x => x.Id == s.Id)?.LastRun;
    var what = s.Action switch { "screens-on" => "screens on", "screens-off" => "screens off", "restart" => "restart the controller", "shutdown" => "shut down the controller", "command" => s.Cmd!, "record" => $"record {(s.Rec!.Kind == "source" ? store.Sources.First(x => x.Id == s.Rec.Source).Name : s.Rec.Kind == "region" ? "part of a wall" : "a wall")} for {s.RecMin} min", _ => store.Layouts.First(l => l.Id == s.Lay).Name };
    store.SaveSchedule(s); store.Log(a, "Schedule", $"Saved {s.Days} {s.Time} → {what}{(s.On ? "" : " (off)")}");
    return Results.Ok(s);
});
// 1.1 maintenance: regular windows, maintenance now for a while, and restarting the controller by hand.
app.MapPut("/api/maintenance", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var st = store.Settings;
    if (b.TryGetProperty("windows", out var ws) && ws.ValueKind == JsonValueKind.Array)
    {
        var list = new List<MaintWindow>();
        foreach (var w in ws.EnumerateArray().Take(20))
        {
            var m = JsonSerializer.Deserialize<MaintWindow>(w.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            m.Id = string.IsNullOrEmpty(m.Id) ? Store.NewId("mw") : Clean(m.Id, 20); m.Name = Clean(m.Name, 60); if (m.Name.Length == 0) m.Name = "Maintenance";
            m.Days = Clean(m.Days, 60);
            if (!Scheduler.ValidDays(m.Days)) return Bad($"{m.Name}: days are not valid.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(m.From + "|" + m.To, "^([01]\\d|2[0-3]):[0-5]\\d\\|([01]\\d|2[0-3]):[0-5]\\d$")) return Bad($"{m.Name}: times must be HH:MM.");
            if (m.From == m.To) return Bad($"{m.Name}: the start and end are the same.");
            list.Add(m);
        }
        st.Maint = list;
    }
    if (b.TryGetProperty("minutes", out var mi) && mi.TryGetInt32(out var mins))
    {
        if (mins <= 0) { st.MaintUntil = null; st.MaintBy = null; }
        else { st.MaintUntil = DateTime.UtcNow.AddMinutes(Math.Min(mins, 7 * 24 * 60)); st.MaintBy = a.Name; }
    }
    store.SaveSettings(st);
    store.Log(a, "Maintenance", b.TryGetProperty("minutes", out _) ? (st.MaintUntil != null ? $"Maintenance on until {st.MaintUntil.Value.ToLocalTime():HH:mm}" : "Maintenance ended by hand") : $"Saved {st.Maint.Count} maintenance window{(st.Maint.Count == 1 ? "" : "s")}");
    return Results.Ok(new { maintenance = Scheduler.MaintenanceNow(store), st.Maint });
});
app.MapPost("/api/system/power", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var act = Str(b, "action"); if (act is not ("restart" or "shutdown")) return Bad("Use restart or shutdown.");
    var r = Scheduler.Power(act == "restart", store, a);
    return r is "ok" or "test" ? Results.Ok(new { ok = true, inSeconds = 60 }) : Bad(r);
});
app.MapDelete("/api/schedules/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    store.DeleteSchedule(id); store.Log(a, "Schedule", "Deleted a schedule");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/users", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var id = b.TryGetProperty("id", out var i) ? i.GetString() : null;
    if (id == null && store.Users.Count(x => x.Kind != "support") >= 1 && FreeOff("users") is IResult foU) return foU;
    var u = id == null ? new User { Id = Store.NewId("u") } : store.Users.FirstOrDefault(x => x.Id == id);
    if (u == null) return Results.NotFound();
    // Rights: null (or absent) = all sources / layouts.
    List<string>? Ids(string prop, Func<string, bool> exists) =>
        b.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(exists).Distinct().ToList() : null;
    if (u.Kind is "directory" or "sso")
    {   // Directory and single sign-on people: name, role and rights come from their groups; only on/off can change here.
        if (b.TryGetProperty("on", out var don)) u.On = don.GetBoolean();
        if (!u.On) auth.EndSessionsFor(u.Id);
        store.SaveUser(u); store.Log(a, "User", $"{(u.On ? "Switched on" : "Switched off")} {(u.Kind == "sso" ? "single sign-on" : "directory")} user {u.Name}");
        return Results.Ok(new { ok = true, id = u.Id });
    }
    u.Sources = Ids("sources", sid => store.Sources.Any(s => s.Id == sid));
    u.Walls = Ids("walls", wid => store.Walls.Any(w => w.Id == wid));
    u.Layouts = Ids("layouts", lid => store.Layouts.Any(l => l.Id == lid));
    if (b.TryGetProperty("noRecord", out var nrec) && nrec.ValueKind is JsonValueKind.True or JsonValueKind.False) u.NoRecord = nrec.GetBoolean();
    if (b.TryGetProperty("signApprover", out var sap) && sap.ValueKind is JsonValueKind.True or JsonValueKind.False) u.SignApprover = sap.GetBoolean();
    if (b.TryGetProperty("signGroups", out var sgp)) u.SignGroups = sgp.ValueKind == JsonValueKind.Array ? sgp.EnumerateArray().Select(x => Clean(x.GetString(), 60)).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } sgl ? sgl : null : null;
    u.Name = Clean(b.GetProperty("name").GetString(), 80);
    u.Username = Clean(b.GetProperty("username").GetString(), 40);
    u.Role = b.GetProperty("role").GetString() ?? Roles.Operator;
    u.Group = Clean(b.TryGetProperty("group", out var g) ? g.GetString() : "All access", 60);
    if (b.TryGetProperty("email", out var em) && em.ValueKind == JsonValueKind.String)
    {
        var e = Clean(em.GetString(), 120);
        if (e.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(e, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return Bad("That email address does not look right.");
        u.Email = e;
    }
    if (u.Name.Length == 0 || u.Username.Length == 0) return Bad("Enter a name and a sign-in name.");
    if (!Roles.All.Contains(u.Role)) return Bad("Unknown role.");
    if (store.Users.Any(x => x.Id != u.Id && x.Username.Equals(u.Username, StringComparison.OrdinalIgnoreCase))) return Bad("That sign-in name is taken.");
    if (b.TryGetProperty("on", out var on)) u.On = on.GetBoolean();
    var pw = b.TryGetProperty("password", out var p) ? p.GetString() ?? "" : "";
    if (pw.Length > 0) { if (Auth.PasswordProblem(pw, store.Settings, u.Username) is string pp) return Bad(pp); u.Hash = Auth.Hash(pw); u.PwChanged = DateTime.UtcNow; u.MustChange = id != null ? u.MustChange : true; }
    else if (id == null) return Bad($"Set a first password ({Math.Clamp(store.Settings.PwMinLen, 8, 64)}+ characters).");
    if (u.Id == a.Id && (u.Role != Roles.Admin || !u.On)) return Bad("You cannot remove your own administrator access.");
    if (!u.On) auth.EndSessionsFor(u.Id);
    store.SaveUser(u); store.Log(a, "User", $"{(id == null ? "Added" : "Edited")} user {u.Name} ({u.Role})");
    return Results.Ok(new { ok = true, id = u.Id });
});
app.MapDelete("/api/users/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var u = store.Users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    if (u.Id == a.Id) return Bad("You cannot delete your own account.");
    auth.EndSessionsFor(u.Id); store.DeleteUser(u.Id); store.Log(a, "User", $"Deleted user {u.Name}");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/users/{id}/2fa/reset", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var u = store.Users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    auth.ClearTotp(u); auth.EndSessionsFor(u.Id);
    store.Log(a, "User", $"Reset two-step sign-in for {u.Name}");
    return Results.Ok(new { ok = true });
});
// Directory groups: which directory group gets which role, sources and layouts.
app.MapPost("/api/groups", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var id = b.TryGetProperty("id", out var i) ? i.GetString() : null;
    var g = id == null ? new AccessGroup { Id = Store.NewId("g") } : store.Groups.FirstOrDefault(x => x.Id == id);
    if (g == null) return Results.NotFound();
    g.Directory = Clean(b.TryGetProperty("directory", out var d) ? d.GetString() : "", 300);
    g.Name = Clean(b.TryGetProperty("name", out var n) ? n.GetString() : "", 80); if (g.Name.Length == 0) g.Name = DirectoryLogin.Cn(g.Directory);
    g.Role = b.TryGetProperty("role", out var r) ? r.GetString() ?? Roles.Operator : Roles.Operator;
    if (g.Directory.Length == 0) return Bad("Enter the directory group's name.");
    if (!Roles.All.Contains(g.Role) || g.Role == Roles.Api) return Bad("Unknown role.");
    List<string>? Ids(string prop, Func<string, bool> exists) =>
        b.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(exists).Distinct().ToList() : null;
    g.Sources = Ids("sources", sid => store.Sources.Any(s => s.Id == sid));
    g.Walls = Ids("walls", wid => store.Walls.Any(w => w.Id == wid));
    g.Layouts = Ids("layouts", lid => store.Layouts.Any(l => l.Id == lid));
    if (b.TryGetProperty("noRecord", out var gnr) && gnr.ValueKind is JsonValueKind.True or JsonValueKind.False) g.NoRecord = gnr.GetBoolean();
    store.SaveGroup(g); store.Log(a, "User", $"{(id == null ? "Added" : "Edited")} directory group {g.Name} ({g.Role})");
    return Results.Ok(new { ok = true, id = g.Id });
});
app.MapDelete("/api/groups/{id}", (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var g = store.Groups.FirstOrDefault(x => x.Id == id); if (g == null) return Results.NotFound();
    store.DeleteGroup(id); store.Log(a, "User", $"Deleted directory group {g.Name}");
    return Results.Ok(new { ok = true });
});
app.MapPut("/api/security", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    if (b.TryGetProperty("require2fa", out var r2))
    {
        var me = store.Users.FirstOrDefault(x => x.Id == a.Id);
        if (r2.GetBoolean() && me is { TotpOn: false }) return Bad("Switch on two-step sign-in for your own account first, so you are not locked out.");
        s.Require2fa = r2.GetBoolean();
    }
    if (b.TryGetProperty("httpsOnly", out var h1))
    {
        if (h1.GetBoolean() && Room.HttpsPort == 0) return Bad("HTTPS is not running on this controller.");
        if (h1.GetBoolean() && !c.Request.IsHttps && !System.Net.IPAddress.IsLoopback(c.Connection.RemoteIpAddress ?? System.Net.IPAddress.Loopback))
            return Bad($"Open the console with https:// (port {Room.HttpsPort}) first, so you are not cut off.");
        s.HttpsOnly = h1.GetBoolean();
    }
    int Num(string k, int lo, int hi, int cur) => b.TryGetProperty(k, out var v) && v.TryGetInt32(out var n) ? Math.Clamp(n, lo, hi) : cur;
    s.IdleMinutes = Num("idleMinutes", 0, 1440, s.IdleMinutes); s.SessionHours = Num("sessionHours", 1, 168, s.SessionHours);
    s.PwMinLen = Num("pwMinLen", 8, 64, s.PwMinLen); s.PwMaxDays = Num("pwMaxDays", 0, 3650, s.PwMaxDays);
    s.LockFails = Num("lockFails", 3, 20, s.LockFails); s.LockMinutes = Num("lockMinutes", 1, 1440, s.LockMinutes);
    if (b.TryGetProperty("pwMix", out var pm)) s.PwMix = pm.GetBoolean();
    if (b.TryGetProperty("pwSymbol", out var ps)) s.PwSymbol = ps.GetBoolean();
    if (b.TryGetProperty("dirOn", out var x1)) s.DirOn = x1.GetBoolean();
    if (b.TryGetProperty("dirServer", out var x2)) s.DirServer = Clean(x2.GetString(), 200);
    if (b.TryGetProperty("dirPort", out var x3)) s.DirPort = Math.Clamp(x3.GetInt32(), 0, 65535);
    if (b.TryGetProperty("dirSsl", out var x4)) s.DirSsl = x4.GetBoolean();
    if (b.TryGetProperty("dirDomain", out var x5)) s.DirDomain = Clean(x5.GetString(), 200);
    if (b.TryGetProperty("dirBaseDn", out var x6)) s.DirBaseDn = Clean(x6.GetString(), 400);
    if (b.TryGetProperty("dirBindUser", out var x7)) s.DirBindUser = Clean(x7.GetString(), 300);
    if (b.TryGetProperty("dirBindPassword", out var x8) && x8.GetString() is { Length: > 0 } bp) s.DirBindSecret = Secrets.Protect(bp);
    if (s.DirOn && s.DirServer.Length == 0) return Bad("Enter the directory server (for example dc1.corp.local).");
    // 18 Dec 2026 (R3): single sign-on
    if (b.TryGetProperty("sso", out var so) && so.ValueKind == JsonValueKind.Object)
    {
        if (!s.SsoOn && so.TryGetProperty("on", out var on0) && on0.ValueKind == JsonValueKind.True && FreeOff("sso") is IResult foSso) return foSso;
        string SS(string k, int max, string cur) => so.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (k == "samlCert" ? (v.GetString() ?? "").Trim()[..Math.Min((v.GetString() ?? "").Trim().Length, max)] : Clean(v.GetString(), max)) : cur;
        s.SsoKind = SS("kind", 10, s.SsoKind) == "saml" ? "saml" : "oidc";
        s.SsoPreset = SS("preset", 10, s.SsoPreset) is "entra" or "google" ? SS("preset", 10, s.SsoPreset) : "";
        s.SsoName = SS("name", 60, s.SsoName); s.SsoIssuer = SS("issuer", 300, s.SsoIssuer).TrimEnd('/'); s.SsoClientId = SS("clientId", 300, s.SsoClientId);
        s.SsoSamlUrl = SS("samlUrl", 500, s.SsoSamlUrl); s.SsoSamlIssuer = SS("samlIssuer", 300, s.SsoSamlIssuer); s.SsoSamlCert = SS("samlCert", 8000, s.SsoSamlCert);
        s.SsoGroupsClaim = SS("groupsClaim", 200, s.SsoGroupsClaim); s.SsoDomains = SS("domains", 500, s.SsoDomains);
        var dr = SS("defaultRole", 20, s.SsoDefaultRole); s.SsoDefaultRole = dr.Length == 0 || Roles.Level(dr) > 0 ? dr : s.SsoDefaultRole;
        if (so.TryGetProperty("clientSecret", out var cs) && cs.GetString() is { Length: > 0 } csv) s.SsoClientSecret = Secrets.Protect(csv);
        if (so.TryGetProperty("only", out var oo)) s.SsoOnly = oo.GetBoolean();
        if (so.TryGetProperty("on", out var on)) s.SsoOn = on.GetBoolean();
        if (s.SsoOn && s.SsoKind == "oidc" && (!s.SsoIssuer.StartsWith("https://") && !s.SsoIssuer.StartsWith("http://127.0.0.1") && !s.SsoIssuer.StartsWith("http://localhost") || s.SsoClientId.Length == 0)) return Bad("Enter the provider's https:// issuer address and the client ID.");
        if (s.SsoOn && s.SsoKind == "saml" && (!s.SsoSamlUrl.StartsWith("https://") && !s.SsoSamlUrl.StartsWith("http://127.0.0.1") || s.SsoSamlCert.Length < 100)) return Bad("Enter the provider's https:// sign-in address and its signing certificate.");
        if (s.SsoOnly && !s.SsoOn) s.SsoOnly = false;
    }
    store.SaveSettings(s); store.Log(a, "User", $"Changed sign-in settings (directory {(s.DirOn ? "on" : "off")}, two-step {(s.Require2fa ? "required" : "optional")}, HTTPS only {(s.HttpsOnly ? "on" : "off")}, idle sign-out {(s.IdleMinutes > 0 ? s.IdleMinutes + " min" : "off")}, passwords {s.PwMinLen}+{(s.PwMix ? " mixed" : "")}{(s.PwSymbol ? " symbol" : "")}{(s.PwMaxDays > 0 ? $", change every {s.PwMaxDays} days" : "")}, lock after {s.LockFails} for {s.LockMinutes} min)");
    return Results.Ok(new { ok = true });
});
// 1.1: unlock a sign-in name early; keep a session alive while the person uses the page; own HTTPS certificate.
app.MapPost("/api/security/unlock", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var n = Str(b, "name") ?? ""; auth.Unlock(n); store.Log(a, "User", $"Unlocked sign-in name \"{n}\"");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/me/ping", (HttpContext c) => Who(c) is { } a ? Results.Ok(new { ok = true }) : Deny(null));
app.MapPost("/api/security/cert", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!c.Request.HasFormContentType) return Bad("Send the certificate as a form upload.");
    var form = await c.Request.ReadFormAsync();
    var f = form.Files.GetFile("file"); var pw = form["password"].ToString();
    if (f == null || f.Length == 0 || f.Length > 200_000) return Bad("Choose a .pfx or .p12 file (with its private key).");
    using var ms = new MemoryStream(); await f.CopyToAsync(ms);
    var err = Certs.SaveCustom(dataDir, ms.ToArray(), pw);
    if (err != null) return Bad(err);
    store.Settings.CertPassword = Secrets.Protect(pw); store.SaveSettings(store.Settings);
    store.Log(a, "System", $"Installed an HTTPS certificate: {Certs.Current?.Subject}");
    return Results.Ok(Certs.Info());
});
app.MapDelete("/api/security/cert", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    Certs.RemoveCustom(dataDir); store.Settings.CertPassword = null; store.SaveSettings(store.Settings);
    store.Log(a, "System", "Went back to the built-in HTTPS certificate");
    return Results.Ok(Certs.Info());
});
// Try a directory sign-in without signing in: shows the groups found and what they give.
app.MapPost("/api/directory/test", (HttpContext c, JsonElement b, DirectoryLogin dir) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var r = dir.SignIn(b.TryGetProperty("username", out var u) ? u.GetString() ?? "" : "", b.TryGetProperty("password", out var p) ? p.GetString() ?? "" : "");
    if (!r.Ok) return Bad(r.Error);
    var mapped = store.Groups.Where(g => r.Groups.Any(x => DirectoryLogin.GroupMatches(g.Directory, x))).ToList();
    return Results.Ok(new { r.Account, r.DisplayName, groups = r.Groups.Select(DirectoryLogin.Cn).OrderBy(x => x), mapped = mapped.Select(g => g.Name),
        role = mapped.Count == 0 ? null : mapped.OrderByDescending(g => Roles.Level(g.Role)).First().Role });
});
app.MapPut("/api/settings", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var s = store.Settings;
    if (b.TryGetProperty("autoStart", out var x1)) s.AutoStart = x1.GetBoolean();
    // 1.4 control room
    if (b.TryGetProperty("ownIdleMin", out var oi) && oi.TryGetInt32(out var oiv)) s.OwnIdleMin = Math.Clamp(oiv, 0, 1440);
    if (Str(b, "ownTakeover") is "admins" or "higher" or "anyone") s.OwnTakeover = Str(b, "ownTakeover")!;
    if (b.TryGetProperty("ownControlSystems", out var oc) && oc.ValueKind is JsonValueKind.True or JsonValueKind.False) s.OwnControlSystems = oc.GetBoolean();
    if (b.TryGetProperty("kvmLockSec", out var kl) && kl.TryGetInt32(out var klv)) s.KvmLockSec = Math.Clamp(klv, 0, 3600);
    if (b.TryGetProperty("kiosk", out var x2)) s.Kiosk = x2.GetBoolean();
    if (b.TryGetProperty("ntp", out var x3)) s.Ntp = Clean(x3.GetString(), 100);
    if (b.TryGetProperty("lang", out var x4)) s.Lang = Clean(x4.GetString(), 30);
    if (b.TryGetProperty("telnetPort", out var x5)) s.TelnetPort = Math.Clamp(x5.GetInt32(), 0, 65535);
    if (b.TryGetProperty("telnetPassword", out var x6)) s.TelnetPassword = string.IsNullOrWhiteSpace(x6.GetString()) ? null : x6.GetString();
    if (b.TryGetProperty("serialPort", out var x7)) s.SerialPort = string.IsNullOrWhiteSpace(x7.GetString()) ? null : Clean(x7.GetString(), 20);
    if (b.TryGetProperty("serialBaud", out var x8)) s.SerialBaud = x8.GetInt32();
    if (b.TryGetProperty("engineMode", out var x9) && x9.GetString() is "auto" or "span" or "window") s.EngineMode = x9.GetString()!;
    if (b.TryGetProperty("transitionMs", out var x11)) s.TransitionMs = Math.Clamp(x11.GetInt32(), 0, 3000);
    if (b.TryGetProperty("shrinkPictures", out var xsp) && xsp.ValueKind is JsonValueKind.True or JsonValueKind.False) s.ShrinkPictures = xsp.GetBoolean();   // 28 Dec 2026
    if (b.TryGetProperty("lowStreamBelow", out var xlb) && xlb.ValueKind == JsonValueKind.Number) s.LowStreamBelow = Math.Clamp(xlb.GetInt32(), 0, 3840);
    static bool Hex(string? v) => v != null && System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9a-fA-F]{6}$");
    if (b.TryGetProperty("labelSize", out var l1)) s.LabelSize = Math.Clamp(l1.GetInt32(), 0, 200);
    if (b.TryGetProperty("labelColor", out var l2) && Hex(l2.GetString())) s.LabelColor = l2.GetString()!;
    if (b.TryGetProperty("labelBg", out var l3) && Hex(l3.GetString())) s.LabelBg = l3.GetString()!;
    if (b.TryGetProperty("labelBgOpacity", out var l4)) s.LabelBgOpacity = Math.Clamp(l4.GetInt32(), 0, 100);
    if (b.TryGetProperty("newApiKey", out var x10) && x10.GetBoolean()) { if (FreeOff("api") is IResult foK2) return foK2; s.ApiKey = Store.NewKey(); }
    store.SaveSettings(s); store.Log(a, "System", "Changed system settings");
    link.SendScene();
    return Results.Ok(new { ok = true, restartNeeded = b.TryGetProperty("telnetPort", out _) || b.TryGetProperty("serialPort", out _) });
});
// 19 Dec 2026: the controller's clock (every Sign Pro screen follows it): time server, last check, Sync now.
app.MapGet("/api/clock", (HttpContext c, Clock clk) => { var a = Who(c); if (a is null) return Deny(a); var st = clk.Now;
    return Results.Ok(new { server = st.Server, checkedAt = st.CheckedAt, offsetMs = st.OffsetMs, delayMs = st.DelayMs, result = st.Result, ok = st.Ok, setAt = st.SetAt, setResult = st.SetResult, canSet = st.CanSet, cloud = ServerRole.Cloud, now = DateTime.UtcNow.ToString("o") }); });
app.MapPut("/api/clock", async (HttpContext c, JsonElement b, Clock clk) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var srv = Clean(Str(b, "server") ?? "", 100).Trim();
    if (srv.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(srv, @"^[A-Za-z0-9.\-:\[\]]+$")) return Bad("Type a time server name or address, e.g. pool.ntp.org or 192.168.1.1.");
    var s = store.Settings; s.Ntp = srv.Length > 0 ? srv : "pool.ntp.org"; store.SaveSettings(s); store.Log(a, "System", "Time server set to " + s.Ntp);
    var st = await clk.Sync(true);
    return Results.Ok(new { server = st.Server, checkedAt = st.CheckedAt, offsetMs = st.OffsetMs, result = st.Result, ok = st.Ok, setAt = st.SetAt, setResult = st.SetResult, canSet = st.CanSet });
});
app.MapPost("/api/clock/sync", async (HttpContext c, Clock clk) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var st = await clk.Sync(true); store.Log(a, "System", "Clock synced: " + st.Result);
    return Results.Ok(new { server = st.Server, checkedAt = st.CheckedAt, offsetMs = st.OffsetMs, result = st.Result, ok = st.Ok, setAt = st.SetAt, setResult = st.SetResult, canSet = st.CanSet });
});
app.MapPut("/api/audio", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 1 }) return Deny(a);
    var s = store.Settings; var what = new List<string>();
    if (b.TryGetProperty("volume", out var v)) { s.MasterVolume = Math.Clamp(v.GetInt32(), 0, 100); what.Add($"volume {s.MasterVolume}"); }
    if (b.TryGetProperty("mute", out var m)) { s.MasterMute = m.GetBoolean(); what.Add(s.MasterMute ? "muted" : "unmuted"); }
    if (b.TryGetProperty("out", out var o)) { s.AudioOut = Clean(o.GetString(), 300); what.Add("output changed"); }
    store.SaveSettings(s); store.Log(a, "Audio", "Wall audio: " + string.Join(", ", what));
    return Results.Ok(new { ok = true });
});
// 14 Dec 2026: System → Maintenance.
app.MapPost("/api/maintenance", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var m = store.Settings.Maintenance; var was = m.On;
    m.On = (bool?)b["on"] ?? m.On; m.Show = (string?)b["show"] == "black" ? "black" : (string?)b["show"] == "slate" ? "slate" : m.Show;
    if (b["text"] != null) m.Text = Clean((string?)b["text"], 200) is { Length: > 0 } t ? t : "Under maintenance. Back shortly.";
    if (m.On && !was) { m.Since = DateTime.UtcNow; m.By = a.Name; }
    if (!m.On) { m.Since = null; m.By = ""; }
    store.SaveSettings(store.Settings); link.SendScene(); store.Done("engine");
    if (m.On != was) store.Log(a, "System", m.On ? $"Maintenance mode on ({(m.Show == "black" ? "black wall" : "maintenance slide")})" : "Maintenance mode off: the wall shows its layout again", m.On ? "Warning" : "OK");
    return Results.Ok(EngineView());
});
app.MapPost("/api/engine/stop", (HttpContext c, JsonObject b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!sup.Enabled) return Bad("The engine is not supervised on this machine (development mode).");
    int mins; try { mins = Math.Clamp((int?)b["minutes"] ?? 30, 0, 24 * 60); } catch { return Bad("Minutes as a number."); }
    sup.Pause(a, mins); return Results.Ok(EngineView());
});
app.MapPost("/api/engine/start", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    sup.Resume(a); return Results.Ok(EngineView());
});
app.MapPost("/api/engine/restart", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    if (!sup.Enabled) return Bad("The engine is not supervised on this machine (development mode).");
    sup.Restart(a); return Results.Ok(new { ok = true });
});
// 14 Dec 2026: Diagnose (System): checks with "Fix it" for small problems, and one file for Hipersign support.
app.MapGet("/api/diag", async (HttpContext c) => Who(c) is not { Level: >= 2 } a ? Deny(Who(c)) : Results.Json(new { checks = await app.Services.GetRequiredService<Diagnostics>().Run(a), at = DateTime.UtcNow }, Json.Opts));
app.MapPost("/api/diag/fix/{id}", async (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var (ok, msg) = await app.Services.GetRequiredService<Diagnostics>().Fix(id, a);
    return msg == "unknown" ? Results.NotFound() : ok ? Results.Ok(new { message = msg }) : Bad(msg);
});
app.MapGet("/api/diag/file", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var zip = await app.Services.GetRequiredService<Diagnostics>().Bundle(a);
    return Results.File(zip, "application/zip", $"hipersign-diagnose-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}.zip");
});
// 22 Dec 2026: Support page: the machine information, the version check, the support log and "Run diagnose".
app.MapGet("/api/support", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var mi = app.Services.GetRequiredService<MachineInfo>(); var link = app.Services.GetRequiredService<EngineLink>();
    var findings = mi.Now != null ? VersionCheck.Run(mi.Now) : new List<VersionCheck.Finding>();
    var dir = SupportPack.Folder(store);
    var packs = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.zip").Select(f => new FileInfo(f)).OrderByDescending(f => f.Name).Take(10).Select(f => new { name = f.Name, size = f.Length, at = f.LastWriteTimeUtc }).ToList<object>() : new List<object>();
    return Results.Json(new
    {
        machine = mi.Now, at = mi.At, findings, code = SupportPack.Code(mi.Now, findings, link), lastCrash = Supervisor.LastCrash,
        log = SupportLog.Tail(300), logFolder = SupportLog.Dir, packs, email = store.Settings.SupportEmail, catalogue = VersionCheck.Catalogue["checked"]?.ToString(),
        mail = !string.IsNullOrWhiteSpace(store.Settings.SmtpHost) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SMTP_HOST")),
    }, Json.Opts);
});
// 22 Dec 2026: the software this PC needs (Components.cs), with Install / Update / Repair, Download and the support-files pack.
async Task<JsonObject> CompCall(object req) => Environment.GetEnvironmentVariable("WALLPRO_HELPER_MOCK") == "1" ? HelperMock.Call(req) : await HelperClient.Call(req, 15000);
app.MapGet("/api/support/components", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var items = Components.List(store.DataDir);
    var jobs = await CompCall(new { op = "component.jobs" });
    var fd = Components.FilesDir(store.DataDir);
    var packs = Directory.Exists(fd) ? Directory.GetDirectories(fd).Where(d => File.Exists(Path.Combine(d, "manifest.json"))).Select(d =>
    {
        try { var m = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(d, "manifest.json"))); return (object)new { version = m?["version"]?.ToString(), built = m?["built"]?.ToString(), files = (m?["files"] as System.Text.Json.Nodes.JsonArray)?.Count ?? 0 }; }
        catch { return new { version = Path.GetFileName(d), built = (string?)null, files = 0 }; }
    }).ToList() : new List<object>();
    return Results.Json(new { items, jobs = jobs["jobs"], helper = jobs["error"]?.ToString(), packs, checkedOn = VersionCheck.Catalogue["checked"]?.ToString() }, Json.Opts);
});
app.MapPost("/api/support/components/{id}/install", async (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var comp = Components.Get(id); if (comp == null) return Results.NotFound();
    var r = await CompCall(new { op = "component.install", id });
    if (r["error"] is System.Text.Json.Nodes.JsonNode e) { store.Log(a, "System", $"{comp["name"]}: {e}", "Warning"); return Bad(e.ToString()); }
    store.Log(a, "System", $"Started installing {comp["name"]}");
    return Results.Ok(new { message = "Started. It takes a minute or two; the list shows when it is done." });
});
app.MapPost("/api/support/components/{id}/download", async (HttpContext c, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    try { var msg = await Components.Download(id, store.DataDir, app.Services.GetService<IHttpClientFactory>(), c.RequestAborted); store.Log(a, "System", msg); SupportLog.Write("SUPPORT", "INFO", msg); return Results.Ok(new { message = msg }); }
    catch (Exception e) { var m = e is HttpRequestException ? "The download did not work (no internet, or the maker's site did not answer): " + e.Message : e.Message; SupportLog.Write("SUPPORT", "WARN", $"Download {id}: {m}"); return Bad(m); }
});
app.MapPost("/api/support/files", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!c.Request.HasFormContentType) return Bad("Send the .wsf file as a form upload.");
    var form = await c.Request.ReadFormAsync(); var f = form.Files.FirstOrDefault();
    if (f == null || !f.FileName.EndsWith(".wsf", StringComparison.OrdinalIgnoreCase)) return Bad("Choose a Hipersign support-files pack (.wsf).");
    var dir = Components.FilesDir(store.DataDir); Directory.CreateDirectory(dir);
    var tmp = Path.Combine(dir, "upload.wsf");
    try
    {
        await using (var o = File.Create(tmp)) await f.CopyToAsync(o);
        if (Components.LoadPack(tmp, store.DataDir, out var ver, out var n) is string err) { store.Log(a, "System", $"Refused support files {f.FileName}: {err}", "Warning"); return Bad(err); }
        store.Log(a, "System", $"Loaded the support files {ver} ({n} files)"); SupportLog.Write("SUPPORT", "INFO", $"Support files {ver} loaded ({n} files) by {a.Name}");
        return Results.Ok(new { message = $"Support files {ver} loaded: {n} installers. Press Install next to what this PC needs.", version = ver });
    }
    finally { try { File.Delete(tmp); } catch { } }
});
app.MapGet("/api/support/log", (HttpContext c, string? q, int? lines) => Who(c) is not { Level: >= 2 } ? Deny(Who(c)) : Results.Json(new { log = SupportLog.Tail(Math.Clamp(lines ?? 500, 10, 5000), string.IsNullOrWhiteSpace(q) ? null : q) }));
app.MapPost("/api/support/run", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var mi = app.Services.GetRequiredService<MachineInfo>();
    SupportLog.Write("SUPPORT", "INFO", $"Diagnose run by {a.Name}");
    var full = await mi.Collect(true, false, c.RequestAborted);
    var zip = await app.Services.GetRequiredService<Diagnostics>().Bundle(a, full?["events"] as System.Text.Json.Nodes.JsonArray);
    var dir = SupportPack.Folder(store); Directory.CreateDirectory(dir);
    var name = $"hipersign-diagnose-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmmss}.zip";
    await File.WriteAllBytesAsync(Path.Combine(dir, name), zip);
    foreach (var old in Directory.GetFiles(dir, "*.zip").OrderByDescending(f => f).Skip(10)) try { File.Delete(old); } catch { }
    var findings = mi.Now != null ? VersionCheck.Run(mi.Now) : new List<VersionCheck.Finding>();
    var checks = await app.Services.GetRequiredService<Diagnostics>().Run(a);
    SupportLog.Write("SUPPORT", "INFO", $"Diagnose file {name} ({zip.Length / 1024} KB): {findings.Count(f => f.Status is "fail")} to fix, {findings.Count(f => f.Status is "update")} updates, {checks.Count(x => x.Status != "ok")} checks not ok");
    return Results.Json(new { name, size = zip.Length, findings, checks = checks.Where(x => x.Status != "ok"), events = (full?["events"] as System.Text.Json.Nodes.JsonArray)?.Count ?? 0, machine = mi.Now != null }, Json.Opts);
});
app.MapGet("/api/support/packs/{name}", (HttpContext c, string name) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var p = Path.Combine(SupportPack.Folder(store), Path.GetFileName(name));
    if (!name.EndsWith(".zip") || !File.Exists(p)) return Results.NotFound();
    store.Log(a, "System", $"Downloaded the diagnose file {Path.GetFileName(name)}");
    return Results.File(p, "application/zip", Path.GetFileName(name));
});
app.MapPost("/api/support/send", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var to = b.TryGetProperty("to", out var t) ? Clean(t.GetString(), 200) : store.Settings.SupportEmail;
    if (!System.Text.RegularExpressions.Regex.IsMatch(to ?? "", @"^[^@\s,;]+@[^@\s,;]+\.[^@\s,;]+$")) return Bad("Enter the support email address.");
    var note = b.TryGetProperty("note", out var n) ? Clean(n.GetString(), 2000) : "";
    var dir = SupportPack.Folder(store);
    var name = b.TryGetProperty("name", out var nm) ? Path.GetFileName(nm.GetString() ?? "") : null;
    var file = name is { Length: > 0 } && File.Exists(Path.Combine(dir, name)) ? Path.Combine(dir, name) : Directory.Exists(dir) ? Directory.GetFiles(dir, "*.zip").OrderByDescending(f => f).FirstOrDefault() : null;
    if (file == null) return Bad("Run the diagnose first.");
    var bytes = await File.ReadAllBytesAsync(file);
    // Mail servers take about 20 MB: a larger file goes without the memory dumps (they stay in the downloaded file).
    if (bytes.Length > 18_000_000)
    {
        using var src = new System.IO.Compression.ZipArchive(new MemoryStream(bytes), System.IO.Compression.ZipArchiveMode.Read);
        using var ms = new MemoryStream();
        using (var dst = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
            foreach (var e in src.Entries.Where(e => !e.FullName.EndsWith(".dmp")))
            { var ne = dst.CreateEntry(e.FullName, System.IO.Compression.CompressionLevel.Optimal); using var i = e.Open(); using var o = ne.Open(); i.CopyTo(o); }
        bytes = ms.ToArray();
    }
    if (bytes.Length > 24_000_000) return Bad("The diagnose file is too big to email. Download it and send it another way (USB stick, file sharing).");
    var mi = app.Services.GetRequiredService<MachineInfo>();
    var body = $"Diagnose file from {Environment.MachineName} ({store.Settings.RoomName}), sent by {a.Name}.\n\n{(note is { Length: > 0 } ? "Note: " + note + "\n\n" : "")}" +
               SupportPack.Code(mi.Now, mi.Now != null ? VersionCheck.Run(mi.Now) : new(), app.Services.GetRequiredService<EngineLink>()).Replace("|", "\n");
    var res = await alerts.Mail(new[] { to! }, $"Hipersign diagnose: {Environment.MachineName} {DateTime.Now:yyyy-MM-dd HH:mm}", body, new[] { (Path.GetFileName(file), bytes, "application/zip") });
    if (b.TryGetProperty("remember", out var rem) && rem.ValueKind == JsonValueKind.True) { store.Settings.SupportEmail = to!; store.SaveSettings(store.Settings); }
    SupportLog.Write("SUPPORT", res.StartsWith("email sent") ? "INFO" : "WARN", $"Diagnose file {Path.GetFileName(file)}: {res}");
    store.Log(a, "System", $"Diagnose file {Path.GetFileName(file)}: {res}", res.StartsWith("email sent") ? "OK" : "Warning");
    return res.StartsWith("email sent") ? Results.Ok(new { message = res }) : Bad(res.Length > 0 ? res : "Email not sent.");
});
app.MapGet("/api/backup", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    store.Log(a, "System", "Downloaded a configuration backup");
    var bk = JsonSerializer.SerializeToNode(store.Export(), Json.Opts)!.AsObject(); bk["way"] = app.Services.GetRequiredService<WayPro>().Export();   // 24 Dec 2026: Way Pro's venues too
    var json = JsonSerializer.SerializeToUtf8Bytes(bk, new JsonSerializerOptions(Json.Opts) { WriteIndented = true });
    return Results.File(json, "application/json", $"wallpro-backup-{DateTime.Now:yyyyMMdd-HHmm}.json");
});
app.MapPost("/api/restore", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (!b.TryGetProperty("layouts", out _) || !b.TryGetProperty("sources", out _)) return Bad("That is not a Wall Pro backup.");
    store.Import(b); if (b.TryGetProperty("way", out var wayB) && wayB.ValueKind == JsonValueKind.Object) app.Services.GetRequiredService<WayPro>().Import(JsonNode.Parse(wayB.GetRawText())!.AsObject());
    store.Log(a, "System", "Restored configuration from a backup");
    return Results.Ok(new { ok = true });
});


// ---------- 28 Dec 2026: redundant pair (Redundancy.cs) ----------
var pair = app.Services.GetRequiredService<Redundancy>();
app.MapGet("/api/pair", (HttpContext c) => Who(c) is { Level: >= 3 } ? Results.Ok(pair.View()) : Deny(Who(c)));
app.MapPost("/api/pair/code", (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (licence.Block("redundancy") is string why) return Bad(why);
    if (store.Settings.Pair?.Role == "backup") return Bad("This controller is a backup: make the code on the main controller.");
    var code = pair.NewCode(); store.Log(a, "Redundancy", "Made a pairing code");
    return Results.Ok(new { code, minutes = 10 });
});
// Called by the backup controller with the code (no sign-in: the code is the proof).
app.MapPost("/api/pair/accept", (HttpContext c, JsonElement b) =>
{
    string? S(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    var (reply, error) = pair.Accept(S("code") ?? "", S("name"), S("addr"), S("addr2"), c.Connection.RemoteIpAddress);
    return error != null ? Results.Json(new { error }, statusCode: 403) : Results.Ok(reply);
});
app.MapPost("/api/pair/join", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    if (licence.Block("redundancy") is string why) return Bad(why);
    string S(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
    if (S("addr").Length == 0 || S("code").Length == 0) return Bad("Enter the main controller's address and the code it shows.");
    if (store.Settings.Pair?.Role == "main") return Bad("This controller is a main controller of a pair: leave that pair first.");
    var err = await pair.Join(S("addr"), S("addr2"), S("code"), S("myAddr").Length > 0 ? S("myAddr") : null, S("myAddr2").Length > 0 ? S("myAddr2") : null);
    if (err != null) return Bad(err);
    store.Log(a, "Redundancy", "Joined a redundant pair as the backup controller");
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/pair/off", async (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a); await pair.Unpair(a, true); return Results.Ok(new { ok = true }); });
app.MapPost("/api/pair/options", (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    bool? Bo(string k) => b.TryGetProperty(k, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    int? In(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
    string? St(string k) => b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    if (St("sharedIp") is string ip && ip.Trim().Length > 0 && !System.Net.IPAddress.TryParse(ip.Trim(), out _)) return Bad("The shared address is an IP address such as 192.168.1.60.");
    pair.SetOptions(Bo("auto"), In("takeoverSec"), St("sharedIp"), In("sharedPrefix"), St("sharedNic"));
    store.Log(a, "Redundancy", "Changed the redundant pair's options");
    return Results.Ok(pair.View());
});
app.MapPost("/api/pair/return", async (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a); var err = await pair.ReturnToMain(a); return err == null ? Results.Ok(new { ok = true }) : Bad(err); });
app.MapPost("/api/pair/test", async (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a); var err = await pair.TestTakeover(a); return err == null ? Results.Ok(new { ok = true }) : Bad(err); });
app.MapPost("/api/pair/take", async (HttpContext c) => { var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a); var err = await pair.TakeOver("taken over by " + a.Name, a); return err == null ? Results.Ok(new { ok = true }) : Bad(err); });
// Between the two controllers: signed with the pair's key (X-Pair).
async Task<(bool ok, byte[] body)> PairSigned(HttpContext c)
{
    using var ms = new MemoryStream(); await c.Request.Body.CopyToAsync(ms); var body = ms.ToArray();
    return (pair.Verify(c.Request.Method, c.Request.Path.Value ?? "", body, c.Request.Headers["X-Pair"].ToString()), body);
}
IResult NotPaired() => Results.Json(new { error = "Not signed by this controller's pair." }, statusCode: 401);
app.MapGet("/api/pair/health", async (HttpContext c) => (await PairSigned(c)).ok ? Results.Ok(pair.Health()) : NotPaired());
app.MapPost("/api/pair/sync", async (HttpContext c) =>
{
    var (ok, body) = await PairSigned(c); if (!ok) return NotPaired();
    var b = JsonDocument.Parse(body).RootElement;
    var (done, err) = pair.Receive(b.GetProperty("rev").GetString() ?? "", b.GetProperty("epoch").GetInt64(), b.GetProperty("box").GetString() ?? "");
    return Results.Ok(new { ok = done, error = err });
});
app.MapPost("/api/pair/yield", async (HttpContext c) =>
{
    var (ok, body) = await PairSigned(c); if (!ok) return NotPaired();
    var b = JsonDocument.Parse(body).RootElement; var ep = b.TryGetProperty("epoch", out var e) ? e.GetInt64() : 0;
    var p = store.Settings.Pair;
    if (p != null && ep > p.Epoch) { p.Epoch = ep; store.SaveSettings(store.Settings); await pair.StepBack(b.TryGetProperty("why", out var w) ? w.GetString() ?? "" : "the other controller took over"); }
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/pair/resume", async (HttpContext c) =>
{
    var (ok, body) = await PairSigned(c); if (!ok) return NotPaired();
    var by = JsonDocument.Parse(body).RootElement.TryGetProperty("by", out var w) ? w.GetString() ?? "" : "";
    var err = await pair.ReturnToMain(new Actor("pair", by.Length > 0 ? by + " (on the backup)" : "The backup controller", Roles.Admin));
    return Results.Ok(new { ok = err == null, error = err });
});
app.MapPost("/api/pair/takeover", async (HttpContext c) =>
{
    var (ok, body) = await PairSigned(c); if (!ok) return NotPaired();
    var why = JsonDocument.Parse(body).RootElement.TryGetProperty("why", out var w) ? w.GetString() ?? "" : "asked by the other controller";
    var err = await pair.TakeOver(why, Actor.System);
    return Results.Ok(new { ok = err == null, error = err });
});
app.MapPost("/api/pair/clear", async (HttpContext c) => { if (!(await PairSigned(c)).ok) return NotPaired(); pair.ClearPartial(); return Results.Ok(new { ok = true }); });
app.MapPost("/api/pair/peer-off", async (HttpContext c) => { if (!(await PairSigned(c)).ok) return NotPaired(); await pair.Unpair(Actor.System, false); return Results.Ok(new { ok = true }); });

// ---------- live updates ----------
app.Map("/ws", async (HttpContext c) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; }
    if (Who(c) == null) { c.Response.StatusCode = 401; return; }
    using var ws = await c.WebSockets.AcceptWebSocketAsync();
    await hub.Serve(ws, c.RequestAborted);
});
var wayPro = app.Services.GetRequiredService<WayPro>(); wayPro.Map(app, consoleDir, Who);   // 24 Dec 2026
app.MapFallback((HttpContext c) => c.Request.Path.StartsWithSegments("/api") ? Results.NotFound() :
    File.Exists(Path.Combine(consoleDir, "index.html")) ? Results.File(Path.Combine(consoleDir, "index.html"), "text/html") : Results.Text("Hipersign Wall Pro server is running. Console files not found."));

app.Services.GetRequiredService<Ink>();   // 0.9: created now so it follows the engine and End meeting from the start
// ---------- 1.0 EDID (outputs: NVIDIA professional cards; inputs: Magewell capture cards) ----------
async Task<JsonObject> EdidCall(object req) => Environment.GetEnvironmentVariable("WALLPRO_HELPER_MOCK") == "1" ? HelperMock.Call(req) : await HelperClient.Call(req);
static JsonArray Arr(JsonObject o, string k) => o[k] as JsonArray ?? new JsonArray();
app.MapGet("/api/edid", async (HttpContext c) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var st = await EdidCall(new { op = "status" });
    JsonObject outs = new(), ins = new();
    if (st["noHelper"] == null) { outs = await EdidCall(new { op = "outputs" }); ins = await EdidCall(new { op = "inputs" }); }
    object Dec(JsonNode? n) => n is JsonNode x && (string?)x is string b64 ? Edid.Decode(Convert.FromBase64String(b64))! : null!;
    return Results.Ok(new
    {
        helper = st["noHelper"] == null, helperError = (string?)st["error"],
        nvidia = (bool?)st["nvidia"] ?? false, nvidiaWhy = (string?)st["nvidiaWhy"] ?? (string?)outs["error"],
        magewell = (bool?)st["magewell"] ?? false, magewellWhy = (string?)st["magewellWhy"] ?? (string?)ins["error"],
        outputs = Arr(outs, "outputs").Select(o => new { id = (uint)(long)o!["id"]!, gpu = (string?)o["gpu"], connector = (string?)o["connector"], connected = (bool?)o["connected"] ?? false, active = (bool?)o["active"] ?? false, forced = (bool?)o["forced"] ?? false, info = Dec(o["edid"]) }),
        inputs = Arr(ins, "inputs").Select(i => new { index = (int)i!["index"]!, product = (string?)i["product"], family = (string?)i["family"], saved = (bool?)i["saved"] ?? false, info = Dec(i["edid"]) }),
        presets = Edid.InputPresets.Select(p => new { p.Id, p.Label }),
    });
});
// Download an EDID as a .bin file (to keep, or to load into an LED processor tool).
app.MapGet("/api/edid/{kind}/{id}/file", async (HttpContext c, string kind, string id) =>
{
    var a = Who(c); if (a is not { Level: >= 2 }) return Deny(a);
    var r = await EdidCall(new { op = kind == "inputs" ? "inputs" : "outputs" });
    var item = Arr(r, kind == "inputs" ? "inputs" : "outputs").FirstOrDefault(x => (kind == "inputs" ? x!["index"]!.ToString() : x!["id"]!.ToString()) == id);
    if ((string?)item?["edid"] is not string b64) return Results.NotFound();
    return Results.File(Convert.FromBase64String(b64), "application/octet-stream", $"edid-{kind[..^1]}-{id}.bin");
});
byte[]? EdidFromBody(JsonElement b, out string? err)
{
    err = null;
    if (Str(b, "edid") is string e64) { try { var x = Convert.FromBase64String(e64); if (Edid.Decode(x) == null) { err = "That file is not an EDID."; return null; } return x; } catch { err = "That file is not an EDID."; return null; } }
    if (Str(b, "preset") is string p) { var x = Edid.ForPreset(p); if (x == null) err = "Unknown preset."; return x; }
    int w = b.TryGetProperty("width", out var ww) ? ww.GetInt32() : 0, h = b.TryGetProperty("height", out var hh) ? hh.GetInt32() : 0, hz = b.TryGetProperty("hz", out var zz) ? zz.GetInt32() : 60;
    if (w < 320 || h < 180 || w > 4096 || h > 4096 || hz < 23 || hz > 120) { err = "Give a resolution from 320×180 to 4096×4096 and 23–120 Hz."; return null; }
    if ((long)w * h * hz > 3840L * 2160 * 60 * 11 / 10) { err = "That resolution and refresh rate need more than HDMI 2.0 can carry."; return null; }
    return Edid.Build($"HPS {w}x{h}", w, h, hz);
}
app.MapPost("/api/edid/outputs/lock", async (HttpContext c, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    bool unlock = b.TryGetProperty("unlock", out var u) && u.GetBoolean();
    var only = b.TryGetProperty("ids", out var ids) && ids.ValueKind == JsonValueKind.Array ? ids.EnumerateArray().Select(x => x.GetUInt32()).ToHashSet() : null;
    var r = await EdidCall(new { op = "outputs" }); if ((string?)r["error"] is string er) return Bad(er);
    int n = 0; var errs = new List<string>();
    foreach (var o in Arr(r, "outputs"))
    {
        var id = (uint)(long)o!["id"]!; if (only != null && !only.Contains(id)) continue;
        if (unlock) { if (!((bool?)o["forced"] ?? false)) continue; }
        else if (!((bool?)o["connected"] ?? false) || ((bool?)o["forced"] ?? false) || o["edid"] == null) continue;
        var res = await EdidCall(new { op = "output.set", id, edid = unlock ? null : (string?)o["edid"] });
        if ((string?)res["error"] is string e) errs.Add(e); else n++;
    }
    store.Log(a, "Display", $"{(unlock ? "Unlocked" : "Locked")} the EDID on {n} output{(n == 1 ? "" : "s")}{(errs.Count > 0 ? ": " + errs[0] : "")}");
    return errs.Count > 0 && n == 0 ? Bad(errs[0]) : Results.Ok(new { ok = true, count = n, errors = errs });
});
app.MapPost("/api/edid/outputs/{id}", async (HttpContext c, uint id, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    var e = EdidFromBody(b, out var err); if (e == null) return Bad(err!);
    var res = await EdidCall(new { op = "output.set", id, edid = Convert.ToBase64String(e) });
    if ((string?)res["error"] is string x) return Bad(x);
    var info = Edid.Decode(e); store.Log(a, "Display", $"Forced an EDID on NVIDIA display {id:X}");
    return Results.Ok(new { ok = true, info });
});
app.MapPost("/api/edid/inputs/{index:int}", async (HttpContext c, int index, JsonElement b) =>
{
    var a = Who(c); if (a is not { Level: >= 3 }) return Deny(a);
    JsonObject res;
    if (b.TryGetProperty("restore", out var rs) && rs.GetBoolean()) res = await EdidCall(new { op = "input.restore", index });
    else { var e = EdidFromBody(b, out var err); if (e == null) return Bad(err!); res = await EdidCall(new { op = "input.set", index, edid = Convert.ToBase64String(e) }); }
    if ((string?)res["error"] is string x) return Bad(x);
    store.Log(a, "Display", $"Capture input {index + 1}: EDID {(b.TryGetProperty("restore", out _) ? "restored" : Str(b, "preset") ?? "changed")}");
    return Results.Ok(new { ok = true });
});

AiAgent.AiAskFacts = (f, t) => app.Services.GetRequiredService<AiAsk>().Facts(f, t);   // 12 Dec 2026: shift reports without the AI model
app.Run();

/// <summary>Pushes "something changed" and engine status to every open console over WebSocket.</summary>
public class Hub
{
    readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> _clients = new();
    DateTime _lastEngine;

    public void Wire(Store store, EngineLink link)
    {
        store.Changed += what => Broadcast(new { type = "changed", what });
        link.StatusChanged += () =>
        {
            if (DateTime.UtcNow - _lastEngine < TimeSpan.FromMilliseconds(900)) return;
            _lastEngine = DateTime.UtcNow;
            Broadcast(new { type = "engine", connected = link.Connected, status = link.Status });
        };
    }

    public void Broadcast(object msg)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(msg, Json.Opts));
        foreach (var ws in _clients.Keys)
        {
            if (ws.State != WebSocketState.Open) { _clients.TryRemove(ws, out _); continue; }
            var gate = _clients[ws];
            _ = Task.Run(async () =>
            {
                await gate.WaitAsync();
                try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
                catch { _clients.TryRemove(ws, out _); }
                finally { gate.Release(); }
            });
        }
    }

    public async Task Serve(WebSocket ws, CancellationToken ct)
    {
        _clients[ws] = new SemaphoreSlim(1, 1);
        var buf = new byte[1024];
        try { while (ws.State == WebSocketState.Open && !(await ws.ReceiveAsync(buf, ct)).CloseStatus.HasValue) { } }
        catch { }
        _clients.TryRemove(ws, out _);
    }
}

/// <summary>Page counts reported by the document viewer, and page turning shared by the API and Telnet.</summary>
public static class Docs
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _pages = new();
    public static int? Pages(string id) => _pages.TryGetValue(id, out var n) ? n : null;
    public static void SetPages(string id, int n) => _pages[id] = n;
    public static int Turn(Store store, Source s, int? page, int delta)
    {
        var n = page ?? s.Page + delta;
        var max = Pages(s.Id) ?? int.MaxValue;
        n = Math.Clamp(n, 1, max);
        if (n != s.Page) { s.Page = n; store.SaveSource(s); }
        return n;
    }
}
