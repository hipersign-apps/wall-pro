// Hipersign cloud portal (Sign Pro Cloud, phase C, 16 Dec 2026).
// Hipersign staff sign in here to create customers, see how each one is doing, suspend/resume/remove them and open a
// customer's console as "Hipersign support". It never runs Docker itself: everything on the host goes through the host
// agent (deploy/signpro-cloud/agent/hs-agent.py) over a Unix socket, which only knows a short list of operations.
//
// Environment:
//   PORTAL_DATA            folder for users.json, clients.json, audit.log (default /data)
//   PORTAL_SETUP_CODE      one-time code to create the first owner account (then ignored)
//   AGENT_SOCK             /run/hipersign/agent.sock          AGENT_TOKEN_FILE  /run/hipersign/agent.token
//   CUSTOMER_DOMAIN        signpro.hipersign.com (customers are https://<name>.<CUSTOMER_DOMAIN>)
//   LICENCE_URL            e.g. https://licence.hipersign.com   LICENCE_ADMIN_API_KEY  (both optional: without them
//                          the licence is added by hand, as before)
//   PORTAL_INSECURE_COOKIE 1 only for local tests over plain http
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var app = builder.Build();

string Env(string n, string d = "") => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : d;
var dataDir = Env("PORTAL_DATA", "/data"); Directory.CreateDirectory(dataDir);
var domain = Env("CUSTOMER_DOMAIN", "signpro.hipersign.com");
var licenceUrl = Env("LICENCE_URL").TrimEnd('/'); var licenceKey = Env("LICENCE_ADMIN_API_KEY");
var secureCookie = Env("PORTAL_INSECURE_COOKIE") != "1";
var jo = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
var gate = new object();

T Load<T>(string f) where T : new() { var p = Path.Combine(dataDir, f); try { return File.Exists(p) ? JsonSerializer.Deserialize<T>(File.ReadAllText(p), jo) ?? new T() : new T(); } catch { return new T(); } }
void Save<T>(string f, T v) { var p = Path.Combine(dataDir, f); File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(v, jo)); File.Move(p + ".tmp", p, true); }
var users = Load<List<PUser>>("users.json");
var clients = Load<Dictionary<string, PClient>>("clients.json");
var bill = new Billing(dataDir);   // 18 Dec 2026 (R2): Sign Pro Cloud billing (Billing.cs)
void SaveUsers() { lock (gate) Save("users.json", users); }
void SaveClients() { lock (gate) Save("clients.json", clients); }
void Audit(PUser? u, string what) { lock (gate) File.AppendAllText(Path.Combine(dataDir, "audit.log"), JsonSerializer.Serialize(new { t = DateTime.UtcNow.ToString("o"), who = u?.Name ?? "-", what }) + "\n"); }

// ---------- passwords and sessions ----------
static string Hash(string pw) { var salt = RandomNumberGenerator.GetBytes(16); var h = Rfc2898DeriveBytes.Pbkdf2(pw, salt, 210_000, HashAlgorithmName.SHA256, 32); return $"pbkdf2$210000${Convert.ToBase64String(salt)}${Convert.ToBase64String(h)}"; }
static bool Verify(string pw, string stored)
{
    var p = stored.Split('$'); if (p.Length != 4 || p[0] != "pbkdf2") return false;
    var h = Rfc2898DeriveBytes.Pbkdf2(pw, Convert.FromBase64String(p[2]), int.Parse(p[1]), HashAlgorithmName.SHA256, 32);
    return CryptographicOperations.FixedTimeEquals(h, Convert.FromBase64String(p[3]));
}
static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
static string NewPassword() { const string a = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789"; return new string(RandomNumberGenerator.GetBytes(14).Select(b => a[b % a.Length]).ToArray()); }
var sessions = new ConcurrentDictionary<string, (string uid, DateTime exp)>();
var fails = new ConcurrentDictionary<string, List<DateTime>>();
const string Cookie = "hpsid";
PUser? Me(HttpContext c)
{
    if (c.Request.Cookies[Cookie] is not { } t || !sessions.TryGetValue(t, out var s) || s.exp < DateTime.UtcNow) return null;
    var u = users.FirstOrDefault(x => x.Id == s.uid && x.On); if (u == null) return null;
    sessions[t] = (s.uid, DateTime.UtcNow.AddHours(12)); return u;
}
string Ip(HttpContext c) => c.Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim() is { Length: > 0 } f ? f : c.Connection.RemoteIpAddress?.ToString() ?? "?";
bool Braked(string ip) { var l = fails.GetOrAdd(ip, _ => new()); lock (l) { l.RemoveAll(t => t < DateTime.UtcNow.AddMinutes(-10)); return l.Count >= 8; } }
void Failed(string ip) { var l = fails.GetOrAdd(ip, _ => new()); lock (l) l.Add(DateTime.UtcNow); }
void SignIn(HttpContext c, PUser u)
{
    var t = NewToken(); sessions[t] = (u.Id, DateTime.UtcNow.AddHours(12));
    c.Response.Cookies.Append(Cookie, t, new CookieOptions { HttpOnly = true, Secure = secureCookie, SameSite = SameSiteMode.Strict, IsEssential = true });
}
static string? S(JsonElement b, string n) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
static int I(JsonElement b, string n, int d) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.TryGetInt32(out var i) ? i : d;
static IResult Bad(string m) => Results.BadRequest(new { error = m });

// Every API call except sign-in needs a signed-in person; state-changing calls also need the X-Portal header (with the
// Strict cookie this stops other sites from posting here).
app.Use(async (c, next) =>
{
    c.Response.Headers["X-Frame-Options"] = "DENY"; c.Response.Headers["X-Content-Type-Options"] = "nosniff";
    c.Response.Headers["Referrer-Policy"] = "same-origin";
    c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; frame-ancestors 'none'";
    var p = c.Request.Path.Value ?? "";
    if (p.StartsWith("/api/") && c.Request.Method != "GET" && c.Request.Headers["X-Portal"] != "1") { c.Response.StatusCode = 403; return; }
    if (p.StartsWith("/api/") && p is not ("/api/login" or "/api/setup" or "/api/state") && Me(c) == null) { c.Response.StatusCode = 401; await c.Response.WriteAsJsonAsync(new { error = "Sign in again." }); return; }
    await next();
});
app.UseDefaultFiles(); app.UseStaticFiles();

// ---------- the host agent ----------
async Task<JsonNode?> Agent(object req, int timeoutS = 180)
{
    var tokenFile = Env("AGENT_TOKEN_FILE", "/run/hipersign/agent.token");
    var body = JsonSerializer.SerializeToNode(req)!.AsObject(); body["token"] = File.ReadAllText(tokenFile).Trim();
    using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutS));
    await s.ConnectAsync(new UnixDomainSocketEndPoint(Env("AGENT_SOCK", "/run/hipersign/agent.sock")), cts.Token);
    await s.SendAsync(Encoding.UTF8.GetBytes(body.ToJsonString() + "\n"), SocketFlags.None, cts.Token);
    var ms = new MemoryStream(); var buf = new byte[65536];
    while (true) { var n = await s.ReceiveAsync(buf, SocketFlags.None, cts.Token); if (n == 0) break; ms.Write(buf, 0, n); if (buf[n - 1] == '\n') break; }
    return JsonNode.Parse(ms.ToArray());
}
async Task<JsonNode?> Call(string name, string method, string path, object? body = null) => await Agent(new { op = "call", name, method, path, body });
string? Err(JsonNode? r) => r?["error"]?.GetValue<string>();

// ---------- the licence server ----------
HttpClient lic = new() { Timeout = TimeSpan.FromSeconds(20) };
bool LicenceOn() => licenceUrl.Length > 0 && licenceKey.Length >= 32;
async Task<JsonNode?> Licence(HttpMethod m, string path, object body)
{
    var req = new HttpRequestMessage(m, licenceUrl + path) { Content = JsonContent.Create(body) };
    req.Headers.Add("X-Admin-Key", licenceKey);
    var r = await lic.SendAsync(req); var txt = await r.Content.ReadAsStringAsync();
    if (!r.IsSuccessStatusCode) throw new Exception(JsonNode.Parse(txt.Length > 0 ? txt : "{}")?["error"]?.GetValue<string>() ?? $"licence server: {(int)r.StatusCode}");
    return JsonNode.Parse(txt);
}
static object Products(string tier, int screens, string? until) => new[] { new { p = "signage", tier, qty = screens, until } };
// 17 Dec 2026: no free plan (Adipoly: B2B business). A customer already on it can still be moved off it.
static bool TierOk(string t) => t is "standard" or "pro" or "enterprise";
// 18 Dec 2026 (Adipoly's notes of 17 Dec): the details every new Sign Pro client must have, checked here as in the form.
static string? DetailsBad(PClient p, string company)
{
    static bool Mail(string e) => System.Text.RegularExpressions.Regex.IsMatch(e, @"^[^@\s]+@[^@\s]+\.[a-zA-Z]{2,}$");
    static bool Tel(string t) => System.Text.RegularExpressions.Regex.IsMatch(t, @"^\+[0-9][0-9 \-]{6,18}[0-9]$") && t.Count(char.IsDigit) is >= 8 and <= 15;
    if (company.Length < 2) return "Type the company name.";
    if (!Tel(p.CompanyPhone)) return "Type the company's contact number with the country code, e.g. +91 484 123 4567.";
    if (!Mail(p.CompanyEmail)) return "Type the company's email address.";
    if (p.Contact.Length < 2) return "Type the contact person's name.";
    if (!Tel(p.Phone)) return "Type the contact person's mobile number with the country code, e.g. +91 98470 12345.";
    if (!Mail(p.Email)) return "Type the contact person's email address.";
    if (p.Screens < 1) return "Type the number of signage player licences bought (1 or more).";
    if (p.Contact.Length > 80 || p.Email.Length > 120 || p.Phone.Length > 40 || p.CompanyEmail.Length > 120 || p.CompanyPhone.Length > 40 || p.Note.Length > 300) return "Some details are too long.";
    return null;
}
static bool DateOk(string? d) => d == null || DateTime.TryParseExact(d, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _);

// ---------- sign-in ----------
app.MapGet("/api/state", (HttpContext c) => { var u = Me(c); return Results.Ok(new { setup = users.Count == 0, me = u == null ? null : new { u.Name, u.Username, u.Role }, domain, licence = LicenceOn(), licenceAdmin = u == null || licenceUrl.Length == 0 ? null : licenceUrl + "/admin" }); });
app.MapPost("/api/setup", (HttpContext c, JsonElement b) =>
{
    var code = Env("PORTAL_SETUP_CODE"); var ip = Ip(c);
    if (users.Count > 0) return Bad("Already set up.");
    if (Braked(ip)) return Results.Json(new { error = "Too many tries. Wait ten minutes." }, statusCode: 429);
    if (code.Length < 12 || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(S(b, "code") ?? "")), SHA256.HashData(Encoding.UTF8.GetBytes(code)))) { Failed(ip); return Bad("That setup code is not right."); }
    var name = (S(b, "name") ?? "").Trim(); var un = (S(b, "username") ?? "").Trim().ToLowerInvariant(); var pw = S(b, "password") ?? "";
    if (name.Length is 0 or > 60 || !System.Text.RegularExpressions.Regex.IsMatch(un, "^[a-z0-9._-]{3,30}$")) return Bad("Give your name and a username (3-30 of a-z, 0-9, . _ -).");
    if (pw.Length < 12) return Bad("Use a password of at least 12 characters.");
    var u = new PUser { Id = NewToken()[..10], Name = name, Username = un, Hash = Hash(pw), Role = "owner" };
    users.Add(u); SaveUsers(); Audit(u, "Set up the portal (first owner account)"); SignIn(c, u);
    return Results.Ok(new { ok = true });
});
app.MapPost("/api/login", (HttpContext c, JsonElement b) =>
{
    var ip = Ip(c); if (Braked(ip)) return Results.Json(new { error = "Too many tries. Wait ten minutes." }, statusCode: 429);
    var un = (S(b, "username") ?? "").Trim().ToLowerInvariant(); var u = users.FirstOrDefault(x => x.Username == un && x.On);
    if (u == null || !Verify(S(b, "password") ?? "", u.Hash)) { Failed(ip); Audit(null, $"Failed sign-in as '{un[..Math.Min(un.Length, 30)]}' from {ip}"); return Bad("Wrong username or password."); }
    SignIn(c, u); Audit(u, $"Signed in from {ip}"); return Results.Ok(new { ok = true });
});
app.MapPost("/api/logout", (HttpContext c) => { if (c.Request.Cookies[Cookie] is { } t) sessions.TryRemove(t, out _); c.Response.Cookies.Delete(Cookie); return Results.Ok(new { ok = true }); });
app.MapPost("/api/password", (HttpContext c, JsonElement b) =>
{
    var u = Me(c)!; if (!Verify(S(b, "old") ?? "", u.Hash)) return Bad("Your current password is not right.");
    var pw = S(b, "password") ?? ""; if (pw.Length < 12) return Bad("Use a password of at least 12 characters.");
    u.Hash = Hash(pw); SaveUsers(); Audit(u, "Changed their password");
    foreach (var kv in sessions.Where(x => x.Value.uid == u.Id && x.Key != c.Request.Cookies[Cookie]).ToList()) sessions.TryRemove(kv.Key, out _);
    return Results.Ok(new { ok = true });
});

// ---------- staff ----------
// 24 Dec 2026: three roles. Owner: everything. Manager: everything except removing a customer and anything about
// owners (adding, switching off, deleting, resetting or changing an owner, or making someone an owner).
// Staff: create, open and look after customers. There is always at least one owner who is switched on.
static bool Mgr(PUser u) => u.Role is "owner" or "manager";
static string RoleOf(string? r) => r is "owner" or "manager" ? r : "staff";
static string RoleName(string r) => r == "owner" ? "owner" : r == "manager" ? "manager" : "staff";
bool LastOwner(PUser u) => u.Role == "owner" && u.On && users.Count(x => x.Role == "owner" && x.On) <= 1;
IResult? MayManage(PUser me, PUser u, string what)
{
    if (!Mgr(me)) return Results.Json(new { error = $"Only an owner or a manager can {what}." }, statusCode: 403);
    if (u.Id == me.Id) return Bad("Not your own account.");
    if (u.Role == "owner" && me.Role != "owner") return Results.Json(new { error = $"Only an owner can {what} an owner." }, statusCode: 403);
    return null;
}
void EndSessions(PUser u) { foreach (var kv in sessions.Where(x => x.Value.uid == u.Id).ToList()) sessions.TryRemove(kv.Key, out _); }
app.MapGet("/api/users", () => Results.Ok(users.Select(u => new { u.Id, u.Name, u.Username, u.Role, u.On })));
app.MapPost("/api/users", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can add people." }, statusCode: 403);
    var name = (S(b, "name") ?? "").Trim(); var un = (S(b, "username") ?? "").Trim().ToLowerInvariant(); var role = RoleOf(S(b, "role"));
    if (role == "owner" && me.Role != "owner") return Results.Json(new { error = "Only an owner can add an owner." }, statusCode: 403);
    if (name.Length is 0 or > 60 || !System.Text.RegularExpressions.Regex.IsMatch(un, "^[a-z0-9._-]{3,30}$")) return Bad("Give a name and a username (3-30 of a-z, 0-9, . _ -).");
    if (users.Any(x => x.Username == un)) return Bad("That username is taken.");
    var typed = S(b, "password") ?? ""; if (typed.Length is > 0 and < 12) return Bad("Use a password of at least 12 characters, or leave it empty to have one made.");
    var pw = typed.Length > 0 ? typed : NewPassword(); var u = new PUser { Id = NewToken()[..10], Name = name, Username = un, Hash = Hash(pw), Role = role };
    users.Add(u); SaveUsers(); Audit(me, $"Added {RoleName(role)} {name} ({un})");
    return Results.Ok(new { password = typed.Length > 0 ? null : pw });
});
app.MapPost("/api/users/{id}/on", (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; var u = users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    if (MayManage(me, u, "switch off") is { } no) return no;
    var on = b.ValueKind == JsonValueKind.Object && b.TryGetProperty("on", out var v) && v.ValueKind == JsonValueKind.True;
    if (!on && LastOwner(u)) return Bad("This is the last owner who is switched on: make another owner first.");
    u.On = on; if (!u.On) EndSessions(u);
    SaveUsers(); Audit(me, $"{(u.On ? "Switched on" : "Switched off")} {u.Name}"); return Results.Ok(new { ok = true });
});
app.MapPost("/api/users/{id}/role", (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; var u = users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    if (MayManage(me, u, "change the role of") is { } no) return no;
    var role = RoleOf(S(b, "role"));
    if (role == "owner" && me.Role != "owner") return Results.Json(new { error = "Only an owner can make someone an owner." }, statusCode: 403);
    if (u.Role == "owner" && role != "owner" && LastOwner(u)) return Bad("This is the last owner who is switched on: make another owner first.");
    var was = u.Role; u.Role = role; SaveUsers(); Audit(me, $"Changed {u.Name} from {RoleName(was)} to {RoleName(role)}"); return Results.Ok(new { ok = true });
});
app.MapPost("/api/users/{id}/password", (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; var u = users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    if (MayManage(me, u, "reset the password of") is { } no) return no;
    var typed = S(b, "password") ?? ""; if (typed.Length is > 0 and < 12) return Bad("Use a password of at least 12 characters, or leave it empty to have one made.");
    var pw = typed.Length > 0 ? typed : NewPassword(); u.Hash = Hash(pw); EndSessions(u);
    SaveUsers(); Audit(me, $"Reset the password of {u.Name}"); return Results.Ok(new { password = typed.Length > 0 ? null : pw });
});
app.MapDelete("/api/users/{id}", (HttpContext c, string id) =>
{
    var me = Me(c)!; var u = users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound();
    if (MayManage(me, u, "delete") is { } no) return no;
    if (LastOwner(u)) return Bad("This is the last owner who is switched on: make another owner first.");
    users.Remove(u); EndSessions(u); SaveUsers(); Audit(me, $"Deleted {RoleName(u.Role)} {u.Name} ({u.Username})"); return Results.Ok(new { ok = true });
});
app.MapGet("/api/audit", () =>
{
    var p = Path.Combine(dataDir, "audit.log"); if (!File.Exists(p)) return Results.Ok(Array.Empty<JsonNode>());
    return Results.Ok(File.ReadLines(p).TakeLast(300).Reverse().Select(l => JsonNode.Parse(l)).ToList());
});

// ---------- customers ----------
// 18 Dec 2026: owners upgrade the whole cloud from here (no server console needed): the host pulls the newest release,
// builds it and moves every customer in turn (upgrade.sh). The portal restarts near the end; the page keeps asking.
app.MapPost("/api/upgrade", async (HttpContext c) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can upgrade the cloud." }, statusCode: 403);
    var r = await Agent(new { op = "upgrade" }, 60); if (Err(r) is { } e) return Bad(e);
    Audit(me, "Started the cloud upgrade"); return Results.Ok(new { ok = true, already = (bool?)r!["already"] ?? false });
});
app.MapGet("/api/upgrade", async (HttpContext c) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can upgrade the cloud." }, statusCode: 403);
    var r = await Agent(new { op = "upgrade-status" }, 30); if (Err(r) is { } e) return Bad(e);
    return Results.Ok(r);
});
app.MapGet("/api/clients", async () =>
{
    var r = await Agent(new { op = "list" }, 60); if (Err(r) is { } e) return Bad(e);
    var list = r!["customers"]!.AsArray().Select(x => { var n = x!["name"]!.GetValue<string>(); clients.TryGetValue(n, out var m);
        return new { name = n, url = $"https://{n}.{domain}", company = x["company"]?.GetValue<string>(), tz = x["tz"]?.GetValue<string>(), created = x["created"]?.GetValue<string>(),
            state = x["state"]?.GetValue<string>(), asleep = x["asleep"]?.GetValue<bool>() ?? false, mem = x["mem"]?.GetValue<string>(), cpu = x["cpu"]?.GetValue<string>(), plan = m,
            billing = m == null || m.Tier == "free" ? "ok" : bill.State(n, m.Until), openInvoices = bill.Invoices.Count(i => i.Client == n && i.Status == "open") }; }).ToList();
    return Results.Ok(new { clients = list, host = r["host"] });
});
app.MapGet("/api/clients/{name}/status", async (string name) =>
{
    var r = await Call(name, "GET", "/api/cloud/status"); if (Err(r) is { } e) return Bad(e);
    return (int?)r!["status"] == 200 ? Results.Ok(r["body"]) : Bad("The customer's server did not answer (" + r["status"] + ").");
});
app.MapPost("/api/clients", async (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!;
    var name = (S(b, "name") ?? "").Trim().ToLowerInvariant(); var company = (S(b, "company") ?? "").Trim(); var tz = S(b, "tz") ?? "Asia/Kolkata";
    var tier = S(b, "tier") ?? "standard"; var screens = I(b, "screens", 0); var until = S(b, "until") is { Length: > 0 } u0 ? u0 : null;
    var plan = new PClient { Tier = tier, Screens = screens, Until = until, Contact = (S(b, "contact") ?? "").Trim(), Email = (S(b, "email") ?? "").Trim(), Phone = (S(b, "phone") ?? "").Trim(),
        CompanyPhone = (S(b, "companyPhone") ?? "").Trim(), CompanyEmail = (S(b, "companyEmail") ?? "").Trim(), Note = (S(b, "note") ?? "").Trim(), By = me.Name, Created = DateTime.UtcNow.ToString("o") };
    if (!TierOk(tier) || screens is < 1 or > 5000 || !DateOk(until)) return Bad("Choose the edition, the number of signage player licences bought (1 or more) and an end date like 2027-12-31.");
    if (DetailsBad(plan, company) is string bad) return Bad(bad);
    var r = await Agent(new { op = "create", name, company, tz, plan = tier == "free" ? "free" : "paid" }, 300); if (Err(r) is { } e) return Bad(e);
    Audit(me, $"Created customer {name} ({company}, {tz})");
    clients[name] = plan; SaveClients();
    var notes = new List<string>();
    // A random first password for the customer's admin, instead of admin/admin; they choose their own at first sign-in.
    var pw = NewPassword(); var setPw = false;
    for (var i = 0; i < 30 && !setPw; i++)
    {
        var x = await Call(name, "POST", "/api/cloud/admin-password", new { password = pw, email = plan.Email });
        if ((int?)x?["status"] == 200) setPw = true; else await Task.Delay(2000);
    }
    if (!setPw) notes.Add("The server took too long to start: the first sign-in is admin / admin until you set it again from the customer's page.");
    if (tier == "free") notes.Add("Free plan: 3 screens and 1 GB of content, no licence needed. It rests after a day with no screen or person connected and wakes on the next visit. Change the plan on the customer's page when they upgrade.");
    else if (LicenceOn())
        try
        {
            var o = await Licence(HttpMethod.Post, "/admin/api/orders", new { customer = company, seats = 1, products = Products(tier, screens, until), note = $"Sign Pro Cloud: {name}.{domain} (by {me.Name})" });
            plan.OrderId = o!["order"]!["id"]!.GetValue<string>(); plan.Code = o["order"]!["code"]!.GetValue<string>(); SaveClients();
            var a = await Call(name, "POST", "/api/cloud/activate", new { code = plan.Code });
            if ((int?)a?["status"] == 200) { plan.Activated = DateTime.UtcNow.ToString("o"); SaveClients(); Audit(me, $"Licence {plan.OrderId} made and activated for {name}"); }
            else notes.Add("The licence order was made but not activated yet: " + (a?["body"]?["error"]?.GetValue<string>() ?? Err(a) ?? "no answer").TrimEnd('.') + ". Press Activate on the customer's page.");
        }
        catch (Exception ex) { notes.Add("No licence yet: " + ex.Message); }
    else notes.Add("The licence server is not connected to the portal: make a Sign Pro order there (any PC) and press Activate on the customer's page with its code.");
    return Results.Ok(new { url = $"https://{name}.{domain}", password = setPw ? pw : null, code = plan.Code, notes });
});
app.MapPost("/api/clients/{name}/admin-password", async (HttpContext c, string name) =>
{
    var me = Me(c)!; var pw = NewPassword();
    var x = await Call(name, "POST", "/api/cloud/admin-password", new { password = pw, email = clients.TryGetValue(name, out var cp) ? cp.Email : "" }); if (Err(x) is { } e) return Bad(e);
    if ((int?)x!["status"] != 200) return Bad("The customer's server did not answer.");
    Audit(me, $"Reset the admin password of {name}"); return Results.Ok(new { password = pw });
});
app.MapPost("/api/clients/{name}/activate", async (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; clients.TryGetValue(name, out var plan);
    var code = (S(b, "code") ?? plan?.Code ?? "").Trim(); if (code.Length < 10) return Bad("Give the activation code (HSWP-…).");
    var x = await Call(name, "POST", "/api/cloud/activate", new { code }); if (Err(x) is { } e) return Bad(e);
    if ((int?)x!["status"] != 200) return Bad(x["body"]?["error"]?.GetValue<string>() ?? "Not activated.");
    if (plan != null) { plan.Code = code; plan.Activated = DateTime.UtcNow.ToString("o"); SaveClients(); }
    Audit(me, $"Activated {name}'s licence"); return Results.Ok(x["body"]);
});
// 18 Dec 2026: a customer's details can be corrected later (the company name too); every field stays compulsory.
app.MapPost("/api/clients/{name}/details", async (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; if (!clients.TryGetValue(name, out var plan)) return Results.NotFound();
    var company = (S(b, "company") ?? "").Trim();
    var n = new PClient { Tier = plan.Tier, Screens = plan.Screens, Until = plan.Until, Contact = (S(b, "contact") ?? "").Trim(), Email = (S(b, "email") ?? "").Trim(), Phone = (S(b, "phone") ?? "").Trim(),
        CompanyPhone = (S(b, "companyPhone") ?? "").Trim(), CompanyEmail = (S(b, "companyEmail") ?? "").Trim(), Note = (S(b, "note") ?? "").Trim() };
    if (DetailsBad(n, company) is string bad) return Bad(bad);
    var r = await Agent(new { op = "company", name, company }); if (Err(r) is { } e) return Bad(e);
    var emailChanged = n.Email != plan.Email;
    plan.Contact = n.Contact; plan.Email = n.Email; plan.Phone = n.Phone; plan.CompanyPhone = n.CompanyPhone; plan.CompanyEmail = n.CompanyEmail; plan.Note = n.Note; SaveClients();
    Audit(me, $"Changed the details of {name} ({company}; contact {n.Contact}, {n.Email}, {n.Phone}; company {n.CompanyPhone}, {n.CompanyEmail})");
    return Results.Ok(new { ok = true, emailChanged });
});
app.MapPost("/api/clients/{name}/plan", async (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; if (!clients.TryGetValue(name, out var plan)) return Results.NotFound();
    var tier = S(b, "tier") ?? plan.Tier; var screens = I(b, "screens", plan.Screens); var until = S(b, "until") is { } u0 ? (u0.Length > 0 ? u0 : null) : plan.Until;
    if (tier == "free") { screens = 3; until = null; }
    if (!TierOk(tier) || screens is < 1 or > 5000 || !DateOk(until)) return Bad("Choose the edition, the number of screens and an end date like 2027-12-31.");
    // 16 Dec 2026 (R1): moving to or from the free plan remakes the customer's container with the plan (data kept).
    if ((tier == "free") != (plan.Tier == "free"))
    {
        var pr = await Agent(new { op = "plan", name, plan = tier == "free" ? "free" : "paid" }, 300); if (Err(pr) is { } pe) return Bad(pe);
    }
    if (tier == "free") { plan.Tier = tier; plan.Screens = screens; plan.Until = null; SaveClients(); Audit(me, $"Moved {name} to the free plan"); return Results.Ok(new { ok = true, note = "Now on the free plan: 3 screens, 1 GB." }); }
    if (plan.OrderId != null && LicenceOn())
        try { await Licence(HttpMethod.Put, "/admin/api/orders/" + plan.OrderId, new { products = Products(tier, screens, until) }); }
        catch (Exception ex) { return Bad(ex.Message); }
    plan.Tier = tier; plan.Screens = screens; plan.Until = until; SaveClients();
    Audit(me, $"Changed {name}'s plan: {tier}, {screens} screens, until {until ?? "no end"}");
    return Results.Ok(new { ok = true, note = plan.OrderId == null ? "Saved here only: change the order on the licence server too." : "The customer's server picks it up at its next licence check (within a day)." });
});
app.MapPost("/api/clients/{name}/{op:regex(^(suspend|resume)$)}", async (HttpContext c, string name, string op) =>
{
    var me = Me(c)!; var r = await Agent(new { op, name }); if (Err(r) is { } e) return Bad(e);
    Audit(me, $"{(op == "suspend" ? "Suspended" : "Resumed")} {name}"); return Results.Ok(new { ok = true });
});
app.MapPost("/api/clients/{name}/remove", async (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; if (me.Role != "owner") return Results.Json(new { error = "Only an owner can remove a customer." }, statusCode: 403);
    if (S(b, "confirm") != name) return Bad("Type the customer's name to confirm.");
    var r = await Agent(new { op = "remove", name, confirm = name }); if (Err(r) is { } e) return Bad(e);
    Audit(me, $"Removed {name} (its data volume is kept)"); return Results.Ok(new { ok = true });
});
app.MapPost("/api/clients/{name}/open", async (HttpContext c, string name) =>
{
    var me = Me(c)!; var r = await Call(name, "POST", "/api/cloud/sso", new { who = me.Name }); if (Err(r) is { } e) return Bad(e);
    if ((int?)r!["status"] != 200) return Bad("The customer's server did not answer.");
    Audit(me, $"Opened {name}'s console as Hipersign support");
    return Results.Ok(new { url = $"https://{name}.{domain}" + r["body"]!["path"]!.GetValue<string>() });
});

// ---------- 30 Dec 2026: Licences: Hipersign staff make and change licence orders for every Pro Suite product here,
// through the licence server's admin API (the portal's LICENCE_ADMIN_API_KEY), with no separate sign-in.
async Task<(bool ok, string text)> LicSend(HttpMethod m, string path, JsonElement? body = null)
{
    if (!LicenceOn()) return (false, "The licence server is not connected to the portal (LICENCE_URL and LICENCE_ADMIN_API_KEY in portal/.env).");
    try
    {
        var req = new HttpRequestMessage(m, licenceUrl + path); req.Headers.Add("X-Admin-Key", licenceKey);
        if (body is { } b) req.Content = JsonContent.Create(b);
        var r = await lic.SendAsync(req); var txt = await r.Content.ReadAsStringAsync();
        if (r.IsSuccessStatusCode) return (true, txt.Length > 0 ? txt : "{}");
        string? err = null; try { err = JsonNode.Parse(txt)?["error"]?.GetValue<string>(); } catch { }
        return (false, err ?? $"The licence server answered {(int)r.StatusCode}.");
    }
    catch (Exception ex) { return (false, "The licence server did not answer: " + ex.Message); }
}
async Task<IResult> LicProxy(HttpMethod m, string path, JsonElement? body = null)
{ var (ok, t) = await LicSend(m, path, body); return ok ? Results.Content(t, "application/json") : Bad(t); }
app.MapGet("/api/licences", () => LicProxy(HttpMethod.Get, "/admin/api/orders"));
app.MapGet("/api/licences/{id}", (string id) => LicProxy(HttpMethod.Get, "/admin/api/orders/" + Uri.EscapeDataString(id)));
app.MapPost("/api/licences", async (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can make licences." }, statusCode: 403);
    var (ok, t) = await LicSend(HttpMethod.Post, "/admin/api/orders", b); if (!ok) return Bad(t);
    Audit(me, $"Made a licence for {S(b, "customer")}"); return Results.Content(t, "application/json");
});
app.MapPut("/api/licences/{id}", async (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can change licences." }, statusCode: 403);
    var (ok, t) = await LicSend(HttpMethod.Put, "/admin/api/orders/" + Uri.EscapeDataString(id), b); if (!ok) return Bad(t);
    Audit(me, $"Changed licence {id}" + (b.TryGetProperty("revoked", out var rv) ? (rv.ValueKind == JsonValueKind.True ? " (withdrawn)" : " (restored)") : ""));
    return Results.Content(t, "application/json");
});
// A licence with Sign Pro can be put on a Sign Pro Cloud customer: linked to its plan and activated on its server.
app.MapPost("/api/licences/{id}/cloud", async (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can do this." }, statusCode: 403);
    var name = S(b, "client") ?? ""; if (!clients.TryGetValue(name, out var plan)) return Bad("Choose a Sign Pro Cloud customer.");
    var (ok, t) = await LicSend(HttpMethod.Get, "/admin/api/orders/" + Uri.EscapeDataString(id)); if (!ok) return Bad(t);
    var o = JsonNode.Parse(t);
    var code = o?["order"]?["code"]?.GetValue<string>() ?? ""; var sign = o?["products"]?.AsArray().FirstOrDefault(x => x?["p"]?.GetValue<string>() == "signage");
    if (sign == null) return Bad("This licence has no Sign Pro line.");
    var x = await Call(name, "POST", "/api/cloud/activate", new { code }); if (Err(x) is { } e) return Bad(e);
    if ((int?)x!["status"] != 200) return Bad(x["body"]?["error"]?.GetValue<string>() ?? "Not activated.");
    plan.OrderId = id; plan.Code = code; plan.Activated = DateTime.UtcNow.ToString("o");
    var tier = sign["tier"]?.GetValue<string>(); if (tier is "standard" or "pro" or "enterprise") plan.Tier = tier;
    if ((int?)sign["qty"] is int q && q > 0) plan.Screens = q; plan.Until = sign["until"]?.GetValue<string>();
    SaveClients(); Audit(me, $"Licence {id} put on {name} and activated");
    return Results.Ok(x["body"]);
});

// ---------- 18 Dec 2026 (R2): billing (phase D) ----------
PClientView View(string name, PClient p, string company) => new(company, p.Contact, p.Email, p.Phone, p.Tier, p.Screens, p.Until, p.Currency, p.Cycle);
async Task<string> Company(string name) { try { var r = await Agent(new { op = "list" }, 60); return r?["customers"]?.AsArray().FirstOrDefault(x => x?["name"]?.GetValue<string>() == name)?["company"]?.GetValue<string>() ?? name; } catch { return name; } }
// Paying moves the customer's plan end date to the end of the paid period, and the licence order with it.
async Task<string?> Extend(Invoice inv, PUser? me)
{
    if (!clients.TryGetValue(inv.Client, out var plan)) return "The customer is gone.";
    if (string.CompareOrdinal(inv.To, plan.Until ?? "") > 0) plan.Until = inv.To;
    plan.Tier = inv.Tier; plan.Screens = Math.Max(plan.Screens, inv.Screens); SaveClients();
    Audit(me, $"Invoice {inv.No} paid ({Billing.Money(inv.Total, inv.Currency)}, {inv.PaidRef}): {inv.Client} runs until {plan.Until}");
    if (plan.OrderId != null && LicenceOn())
        try { await Licence(HttpMethod.Put, "/admin/api/orders/" + plan.OrderId, new { products = Products(plan.Tier, plan.Screens, plan.Until) }); }
        catch (Exception ex) { Audit(me, $"Licence order {plan.OrderId} not moved on: {ex.Message}"); return "Paid, but the licence order could not be changed: " + ex.Message; }
    // A customer suspended for not paying runs again.
    if (plan.SuspendedForPayment) { try { await Agent(new { op = "resume", name = inv.Client }); } catch { } plan.SuspendedForPayment = false; SaveClients(); Audit(me, $"Resumed {inv.Client} after payment"); }
    return null;
}
object SettingsView(bool owner) { var s = bill.Set; return new { s.Company, s.Address, s.TaxId, s.Footer, s.Prefix, s.Prices, s.Taxes, s.RenewDays, s.GraceDays, s.SuspendAfterGrace, s.PublicUrl,
    razorpayKeyId = owner ? s.RazorpayKeyId : (s.RazorpayKeyId.Length > 0 ? "set" : ""), razorpay = bill.RazorpayOn, razorpayWebhook = bill.Open(s.RazorpayWebhookSecret) != null,
    stripe = bill.StripeOn, stripeWebhook = bill.Open(s.StripeWebhookSecret) != null, currencies = Billing.Currencies,
    webhooks = new { razorpay = s.PublicUrl.TrimEnd('/') + "/pay/razorpay", stripe = s.PublicUrl.TrimEnd('/') + "/pay/stripe" } }; }
app.MapGet("/api/billing", (HttpContext c) => Results.Ok(SettingsView(Mgr(Me(c)!))));
app.MapPost("/api/billing", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can change billing." }, statusCode: 403);
    BillingSettings n; try { n = b.Deserialize<BillingSettings>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!; } catch { return Bad("Check the billing details."); }
    var s = bill.Set; string T(string? x, int max) => (x ?? "").Trim() is var t && t.Length > max ? t[..max] : (x ?? "").Trim();
    if (!System.Text.RegularExpressions.Regex.IsMatch(n.Prefix ?? "", "^[A-Z0-9]{2,8}$")) return Bad("The invoice prefix is 2 to 8 capital letters or digits, e.g. HSC.");
    if (!Uri.TryCreate(n.PublicUrl, UriKind.Absolute, out var pu) || pu.Scheme != "https") return Bad("The portal's public address starts with https://");
    foreach (var (tier, cur) in n.Prices ?? new()) { if (tier is not ("standard" or "pro" or "enterprise")) return Bad("Unknown edition in the prices.");
        foreach (var (k, v) in cur) if (!Billing.Currencies.Contains(k) || v < 0 || v > 1_000_000) return Bad($"Check the {k} price of {Billing.TierName(tier)}."); }
    foreach (var (k, v) in n.Taxes ?? new()) if (!Billing.Currencies.Contains(k) || v.Rate is < 0 or > 50 || (v.Name ?? "").Length > 20) return Bad($"Check the {k} tax.");
    s.Company = T(n.Company, 120); s.Address = T(n.Address, 400); s.TaxId = T(n.TaxId, 40); s.Footer = T(n.Footer, 300); s.Prefix = n.Prefix!; s.PublicUrl = n.PublicUrl.TrimEnd('/');
    s.Prices = n.Prices ?? s.Prices; s.Taxes = n.Taxes ?? s.Taxes; s.RenewDays = Math.Clamp(n.RenewDays, 1, 90); s.GraceDays = Math.Clamp(n.GraceDays, 0, 90); s.SuspendAfterGrace = n.SuspendAfterGrace;
    bill.SaveSettings(); Audit(me, "Changed the billing settings"); return Results.Ok(SettingsView(true));
});
// The gateway keys: typed by an owner, kept encrypted, never shown again. An empty field leaves a key as it is; "clear" removes it.
app.MapPost("/api/billing/keys", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can set the payment keys." }, statusCode: 403);
    var s = bill.Set; var changed = new List<string>();
    string? K(string n) => S(b, n)?.Trim();
    if (K("razorpayKeyId") is { Length: > 0 } id) { if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^rzp_(test|live)_[A-Za-z0-9]{8,30}$")) return Bad("A Razorpay Key Id looks like rzp_live_… (or rzp_test_… for trying)."); s.RazorpayKeyId = id; changed.Add("Razorpay key id"); }
    if (K("razorpaySecret") is { Length: > 0 } rs) { if (rs.Length is < 12 or > 80) return Bad("Check the Razorpay key secret."); s.RazorpaySecret = bill.Seal(rs); changed.Add("Razorpay secret"); }
    if (K("razorpayWebhookSecret") is { Length: > 0 } rw) { if (rw.Length is < 8 or > 120) return Bad("Check the Razorpay webhook secret."); s.RazorpayWebhookSecret = bill.Seal(rw); changed.Add("Razorpay webhook secret"); }
    if (K("stripeSecret") is { Length: > 0 } ss) { if (!System.Text.RegularExpressions.Regex.IsMatch(ss, "^(sk|rk)_(test|live)_[A-Za-z0-9]{10,200}$")) return Bad("A Stripe secret key looks like sk_live_… (or a restricted key rk_live_…)."); s.StripeSecret = bill.Seal(ss); changed.Add("Stripe secret key"); }
    if (K("stripeWebhookSecret") is { Length: > 0 } sw) { if (!sw.StartsWith("whsec_") || sw.Length > 200) return Bad("A Stripe webhook signing secret starts with whsec_."); s.StripeWebhookSecret = bill.Seal(sw); changed.Add("Stripe webhook secret"); }
    if (K("clear") is "razorpay") { s.RazorpayKeyId = ""; s.RazorpaySecret = null; s.RazorpayWebhookSecret = null; changed.Add("Razorpay keys removed"); }
    if (K("clear") is "stripe") { s.StripeSecret = null; s.StripeWebhookSecret = null; changed.Add("Stripe keys removed"); }
    bill.SaveSettings(); if (changed.Count > 0) Audit(me, "Payment keys: " + string.Join(", ", changed));
    return Results.Ok(SettingsView(true));
});
app.MapPost("/api/clients/{name}/billing", (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; if (!clients.TryGetValue(name, out var plan)) return Results.NotFound();
    var cur = S(b, "currency") ?? plan.Currency; var cyc = S(b, "cycle") ?? plan.Cycle;
    if (!Billing.Currencies.Contains(cur) || cyc is not ("year" or "month")) return Bad("Choose the currency and yearly or monthly.");
    plan.Currency = cur; plan.Cycle = cyc; plan.AutoRenew = !(b.TryGetProperty("autoRenew", out var ar) && ar.ValueKind == JsonValueKind.False); SaveClients();
    Audit(me, $"Billing of {name}: {cur}, {(cyc == "month" ? "monthly" : "yearly")}, renewal invoices {(plan.AutoRenew ? "on" : "off")}"); return Results.Ok(new { ok = true });
});
app.MapGet("/api/invoices", (string? client) => Results.Ok(bill.Invoices.Where(i => client == null || i.Client == client).OrderByDescending(i => i.Created).Take(500)
    .Select(i => new { i.Id, i.No, i.Client, i.Company, i.Currency, i.Tier, i.Screens, i.Cycle, i.From, i.To, amount = i.Total, total = Billing.Money(i.Total, i.Currency), i.Status, i.Created, i.Due, i.Gateway, i.LinkUrl, i.PaidAt, i.PaidRef, i.PaidBy, i.Note })));
app.MapPost("/api/clients/{name}/invoices", async (HttpContext c, string name, JsonElement b) =>
{
    var me = Me(c)!; if (!clients.TryGetValue(name, out var plan)) return Results.NotFound();
    var (inv, err) = bill.Make(name, View(name, plan, await Company(name)), me.Name, S(b, "note")); if (err != null) return Bad(err);
    Audit(me, $"Invoice {inv!.No} for {name}: {Billing.Money(inv.Total, inv.Currency)}, {inv.From} to {inv.To}");
    var linkErr = b.TryGetProperty("link", out var l) && l.ValueKind == JsonValueKind.False ? null : await bill.Link(inv);
    return Results.Ok(new { invoice = inv, linkError = linkErr });
});
app.MapPost("/api/invoices/{id}/link", async (HttpContext c, string id) =>
{
    var me = Me(c)!; var inv = bill.Invoices.FirstOrDefault(i => i.Id == id); if (inv == null) return Results.NotFound();
    if (await bill.Link(inv) is string e) return Bad(e);
    Audit(me, $"Payment link for invoice {inv.No} ({inv.Gateway})"); return Results.Ok(new { inv.LinkUrl, inv.Gateway });
});
// Paid another way (bank transfer, cheque): an owner marks it paid with the reference.
app.MapPost("/api/invoices/{id}/paid", async (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can mark an invoice paid." }, statusCode: 403);
    var inv = bill.Invoices.FirstOrDefault(i => i.Id == id); if (inv == null) return Results.NotFound(); if (inv.Status != "open") return Bad("This invoice is not open.");
    var refr = (S(b, "ref") ?? "").Trim(); if (refr.Length < 3) return Bad("Type the payment reference (bank transfer number, cheque number…).");
    bill.Paid(inv, "manual " + refr, me.Name); var w = await Extend(inv, me);
    return Results.Ok(new { ok = true, warning = w, until = clients.TryGetValue(inv.Client, out var p) ? p.Until : null });
});
app.MapPost("/api/invoices/{id}/void", (HttpContext c, string id) =>
{
    var me = Me(c)!; var inv = bill.Invoices.FirstOrDefault(i => i.Id == id); if (inv == null) return Results.NotFound(); if (inv.Status != "open") return Bad("Only an open invoice can be cancelled.");
    inv.Status = "void"; bill.SaveInvoices(); Audit(me, $"Cancelled invoice {inv.No}"); return Results.Ok(new { ok = true });
});
app.MapGet("/api/invoices/{id}/print", (string id) => bill.Invoices.FirstOrDefault(i => i.Id == id) is { } inv ? Results.Content(bill.Html(inv), "text/html; charset=utf-8") : Results.NotFound());
// The gateways' webhooks (outside /api: no sign-in; each is checked by its signature).
async Task<string> Body(HttpContext c) { c.Request.EnableBuffering(); using var rd = new StreamReader(c.Request.Body, Encoding.UTF8, leaveOpen: true); var t = await rd.ReadToEndAsync(); return t.Length > 1_000_000 ? "" : t; }
app.MapPost("/pay/razorpay", async (HttpContext c) =>
{
    var (inv, err) = bill.Razorpay(await Body(c), c.Request.Headers["X-Razorpay-Signature"].FirstOrDefault());
    if (err is "bad signature" or "no webhook secret") return Results.StatusCode(401);
    if (inv is { Status: "paid" } && inv.PaidBy == "Razorpay" && clients.TryGetValue(inv.Client, out var p) && string.CompareOrdinal(inv.To, p.Until ?? "") > 0) await Extend(inv, null);
    else if (err != null) Audit(null, "Razorpay webhook: " + err);
    return Results.Ok(new { ok = true });
});
app.MapPost("/pay/stripe", async (HttpContext c) =>
{
    var (inv, err) = bill.Stripe(await Body(c), c.Request.Headers["Stripe-Signature"].FirstOrDefault());
    if (err is "bad signature" or "no webhook secret") return Results.StatusCode(400);
    if (inv is { Status: "paid" } && inv.PaidBy == "Stripe" && clients.TryGetValue(inv.Client, out var p) && string.CompareOrdinal(inv.To, p.Until ?? "") > 0) await Extend(inv, null);
    else if (err != null) Audit(null, "Stripe webhook: " + err);
    return Results.Ok(new { received = true });
});
app.MapGet("/pay/done", () => Results.Content("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Thank you</title></head><body style=\"font:16px system-ui;text-align:center;padding:12vh 20px;color:#0f1b33\"><h1>Thank you</h1><p>Your payment to Hipersign has been received. Your Sign Pro Cloud plan is renewed within a few minutes; a receipt comes by email.</p></body></html>", "text/html"));
// The daily round: renewal invoices before the end date, and (only when turned on) suspending after the grace period.
async Task BillingRound()
{
    foreach (var (name, plan) in clients.ToList())
    {
        if (plan.Tier is not ("standard" or "pro" or "enterprise") || plan.Currency.Length == 0) continue;
        var st = bill.State(name, plan.Until);
        if (plan.AutoRenew && st is "renew" or "overdue" && bill.GatewayFor(plan.Currency) != "")
        {
            var (inv, err) = bill.Make(name, View(name, plan, await Company(name)), "renewal");
            if (inv != null && inv.LinkUrl.Length == 0 && inv.Status == "open") { var le = await bill.Link(inv); Audit(null, le == null ? $"Renewal invoice {inv.No} for {name} with a {inv.Gateway} payment link" : $"Renewal invoice {inv.No} for {name}, no link: {le}"); }
            else if (err != null) Audit(null, $"No renewal invoice for {name}: {err}");
        }
        if (st == "grace-over" && bill.Set.SuspendAfterGrace && !plan.SuspendedForPayment)
            try { var r = await Agent(new { op = "suspend", name }); if (Err(r) == null) { plan.SuspendedForPayment = true; SaveClients(); Audit(null, $"Suspended {name}: not paid {bill.Set.GraceDays} days after {plan.Until}"); } } catch { }
    }
}
var roundTimer = new Timer(_ => { try { BillingRound().Wait(); } catch { } }, null, TimeSpan.FromMinutes(Env("BILLING_ROUND_SECS").Length > 0 ? 0 : 3), Env("BILLING_ROUND_SECS") is { Length: > 0 } rs0 ? TimeSpan.FromSeconds(int.Parse(rs0)) : TimeSpan.FromHours(6));
app.MapPost("/api/billing/round", async (HttpContext c) => { var me = Me(c)!; if (!Mgr(me)) return Results.StatusCode(403); await BillingRound(); return Results.Ok(new { ok = true }); });

// ---------- 18 Dec 2026: support assistant (Claude) and update requests (Support.cs) ----------
var sup = new Support(dataDir, bill, Path.Combine(AppContext.BaseDirectory, "knowledge"));
string CustomerContext(string? name)
{
    if (string.IsNullOrEmpty(name) || !clients.TryGetValue(name, out var p)) return "";
    var open = sup.Requests.Where(r => r.Customer == name && r.Status is not ("released" or "rejected")).Take(5).Select(r => $"- open request ({r.Kind}, {r.Status}): {r.Text}");
    return $"Sign Pro Cloud customer \"{name}\": {Billing.TierName(p.Tier)} edition, {p.Screens} player licences, plan until {p.Until}, contact {p.Contact}." +
        (bill.State(name, p.Until) is var st && st != "ok" ? $" Billing: {st}." : "") + "\n" + string.Join("\n", open);
}
app.MapGet("/api/support", (HttpContext c) => Results.Ok(new { on = sup.On, sup.Set.Model, sup.Set.ClientChat, sup.Set.PerHour, sup.Set.PerDay, sup.Set.PerMonth, knowledge = sup.KnowledgeSections,
    open = sup.Requests.Count(r => r.Status == "new") }));
app.MapPost("/api/support", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager can change the support assistant." }, statusCode: 403);
    if (S(b, "key") is { Length: > 0 } k) { if (!k.StartsWith("sk-ant-") || k.Length > 300) return Bad("An Anthropic API key starts with sk-ant-."); sup.SetKey(k); Audit(me, "Support assistant: API key saved"); }
    if (S(b, "clear") == "key") { sup.SetKey(null); Audit(me, "Support assistant: API key removed"); }
    if (S(b, "model") is { Length: > 0 } m) { if (!System.Text.RegularExpressions.Regex.IsMatch(m, "^claude-[a-z0-9.-]{3,60}$")) return Bad("Check the model name, e.g. claude-sonnet-5-5."); sup.Set.Model = m; }
    if (b.TryGetProperty("clientChat", out var cc) && cc.ValueKind is JsonValueKind.True or JsonValueKind.False) sup.Set.ClientChat = cc.GetBoolean();
    int Lim(string n, int now, int max) => b.TryGetProperty(n, out var v) && v.TryGetInt32(out var x) ? Math.Clamp(x, 1, max) : now;
    sup.Set.PerHour = Lim("perHour", sup.Set.PerHour, 500); sup.Set.PerDay = Lim("perDay", sup.Set.PerDay, 5000); sup.Set.PerMonth = Lim("perMonth", sup.Set.PerMonth, 50000);
    sup.SaveSettings(); return Results.Ok(new { ok = true, on = sup.On });
});
// Engineers: ask, or translate a customer's message.
app.MapPost("/api/support/chat", async (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!sup.Allow("staff:" + me.Name)) return Bad("Too many questions this hour; try again a little later.");
    try
    {
        var who = S(b, "customer"); var ctx = CustomerContext(who);
        if (S(b, "mode") == "translate")
        {
            var o = await sup.Translate(ctx, S(b, "message") ?? "", S(b, "draft"));
            return Results.Content(o.ToJsonString(), "application/json");
        }
        var (reply, kind, sum) = await sup.Engineer(ctx, b.TryGetProperty("messages", out var ms) ? ms : default);
        return Results.Ok(new { reply, suggest = kind == null ? null : new { kind, summary = sum } });
    }
    catch (ArgumentException e) { return Bad(e.Message); }
    catch (InvalidOperationException e) { return Results.Json(new { error = e.Message }, statusCode: 502); }
});
// Customers' consoles (outside /api: the controller signs in with its licence key, checked here).
app.MapPost("/support/client", async (HttpContext c, JsonElement b) =>
{
    if (!sup.Set.ClientChat || !sup.On) return Results.Json(new { error = "The Hipersign assistant is not available right now. Use Hipersign support by phone or e-mail." }, statusCode: 503);
    var lic = Support.Licensed(c.Request.Headers["X-Hipersign-Licence"].FirstOrDefault(), c.Request.Headers["X-Hipersign-Machine"].FirstOrDefault());
    if (lic is null) return Results.Json(new { error = "Only licensed Hipersign controllers can use the assistant." }, statusCode: 401);
    var (id, cust) = lic.Value;
    if (!sup.Allow("key:" + id)) return Results.Json(new { error = "You have asked a lot of questions today. Please wait a little, or use Hipersign support by phone or e-mail." }, statusCode: 429);
    var label = (cust.Length > 0 ? cust : "licence") + " · key " + id;   // who it is comes from the signed key, not from the message
    try
    {
        var (reply, req) = await sup.Client(label, (S(b, "version") ?? "").Length > 20 ? "" : S(b, "version") ?? "", b.TryGetProperty("messages", out var ms) ? ms : default);
        if (req != null) Audit(null, $"Support request from {label}: {req.Text}");
        return Results.Ok(new { reply, request = req == null ? null : new { req.Id, req.Kind } });
    }
    catch (ArgumentException e) { return Bad(e.Message); }
    catch (InvalidOperationException) { return Results.Json(new { error = "The assistant could not answer just now. Please try again in a minute." }, statusCode: 502); }
});
// The update-request list.
app.MapGet("/api/requests", (string? status) => Results.Ok(sup.Requests.Where(r => status == null || r.Status == status).OrderByDescending(r => r.Created).Take(500)));
app.MapPost("/api/requests", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; var t = (S(b, "text") ?? "").Trim(); if (t.Length < 5) return Bad("Describe the issue or the request.");
    var kind = S(b, "kind") is "feature" or "update" ? S(b, "kind")! : "issue";
    var r = sup.Add(new SupportRequest { Kind = kind, Customer = S(b, "customer") ?? "", Product = S(b, "product") ?? "Sign Pro", Version = S(b, "version") ?? "", Text = t, Chat = S(b, "chat") ?? "", Source = "engineer: " + me.Name }, me.Name);
    Audit(me, $"Raised a {kind} request: {t}"); return Results.Ok(r);
});
app.MapPost("/api/requests/{id}", (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager approves requests." }, statusCode: 403);
    var r = sup.Requests.FirstOrDefault(x => x.Id == id); if (r == null) return Results.NotFound();
    var st = S(b, "status"); if (st is not (null or "new" or "approved" or "planned" or "released" or "rejected")) return Bad("Unknown status.");
    if (st != null) r.Status = st; if (S(b, "target") is string tg) r.Target = tg.Trim().Length > 20 ? tg.Trim()[..20] : tg.Trim(); if (S(b, "note") is string nt) r.Note = nt.Length > 500 ? nt[..500] : nt;
    r.Updated = DateTime.UtcNow.ToString("o"); sup.SaveRequests(); Audit(me, $"Request {r.Id} → {r.Status}{(r.Target.Length > 0 ? " (" + r.Target + ")" : "")}: {r.Text}"); return Results.Ok(r);
});
// Release: the approved and planned requests that a version solves are marked released with it.
app.MapPost("/api/requests/release", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (!Mgr(me)) return Results.Json(new { error = "Only an owner or a manager releases updates." }, statusCode: 403);
    var ver = (S(b, "version") ?? "").Trim(); if (!System.Text.RegularExpressions.Regex.IsMatch(ver, @"^\d+\.\d+\.\d+$")) return Bad("Type the version that went out, e.g. 0.9.240.");
    var ids = b.TryGetProperty("ids", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => x.GetString()).ToHashSet() : new HashSet<string?>();
    var done = sup.Requests.Where(r => ids.Contains(r.Id) && r.Status is "approved" or "planned" or "new").ToList();
    foreach (var r in done) { r.Status = "released"; r.Target = ver; r.Updated = DateTime.UtcNow.ToString("o"); }
    sup.SaveRequests(); Audit(me, $"Released {ver}: {done.Count} request{(done.Count == 1 ? "" : "s")} solved"); return Results.Ok(new { released = done.Count });
});

app.Run();

class PUser { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Username { get; set; } = ""; public string Hash { get; set; } = ""; public string Role { get; set; } = "staff"; public bool On { get; set; } = true; }
class PClient
{
    public string Tier { get; set; } = "standard"; public int Screens { get; set; } public string? Until { get; set; }
    public string Contact { get; set; } = ""; public string Email { get; set; } = ""; public string Phone { get; set; } = ""; public string Note { get; set; } = "";
    /// <summary>18 Dec 2026: the company's own number and email (Contact, Email and Phone are the contact person's).</summary>
    public string CompanyPhone { get; set; } = ""; public string CompanyEmail { get; set; } = "";
    /// <summary>18 Dec 2026 (R2): billing: the customer's currency, yearly or monthly, and renewal invoices made by themselves.</summary>
    public string Currency { get; set; } = ""; public string Cycle { get; set; } = "year"; public bool AutoRenew { get; set; } = true; public bool SuspendedForPayment { get; set; }
    public string? OrderId { get; set; } public string? Code { get; set; } public string? Activated { get; set; } public string By { get; set; } = ""; public string Created { get; set; } = "";
}
