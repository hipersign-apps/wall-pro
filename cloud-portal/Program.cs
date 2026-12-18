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
//   LICENCE_URL            e.g. https://licence.hipersignerp.cloud   LICENCE_ADMIN_API_KEY  (both optional: without them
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
app.MapGet("/api/state", (HttpContext c) => { var u = Me(c); return Results.Ok(new { setup = users.Count == 0, me = u == null ? null : new { u.Name, u.Username, u.Role }, domain, licence = LicenceOn() }); });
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

// ---------- staff (owners add and switch off staff) ----------
app.MapGet("/api/users", () => Results.Ok(users.Select(u => new { u.Id, u.Name, u.Username, u.Role, u.On })));
app.MapPost("/api/users", (HttpContext c, JsonElement b) =>
{
    var me = Me(c)!; if (me.Role != "owner") return Results.Json(new { error = "Only an owner can add people." }, statusCode: 403);
    var name = (S(b, "name") ?? "").Trim(); var un = (S(b, "username") ?? "").Trim().ToLowerInvariant(); var role = S(b, "role") == "owner" ? "owner" : "staff";
    if (name.Length is 0 or > 60 || !System.Text.RegularExpressions.Regex.IsMatch(un, "^[a-z0-9._-]{3,30}$")) return Bad("Give a name and a username (3-30 of a-z, 0-9, . _ -).");
    if (users.Any(x => x.Username == un)) return Bad("That username is taken.");
    var pw = NewPassword(); var u = new PUser { Id = NewToken()[..10], Name = name, Username = un, Hash = Hash(pw), Role = role };
    users.Add(u); SaveUsers(); Audit(me, $"Added {role} {name} ({un})");
    return Results.Ok(new { password = pw });
});
app.MapPost("/api/users/{id}/on", (HttpContext c, string id, JsonElement b) =>
{
    var me = Me(c)!; if (me.Role != "owner") return Results.Json(new { error = "Only an owner can do this." }, statusCode: 403);
    var u = users.FirstOrDefault(x => x.Id == id); if (u == null) return Results.NotFound(); if (u.Id == me.Id) return Bad("Not your own account.");
    u.On = b.ValueKind == JsonValueKind.Object && b.TryGetProperty("on", out var v) && v.ValueKind == JsonValueKind.True;
    if (!u.On) foreach (var kv in sessions.Where(x => x.Value.uid == u.Id).ToList()) sessions.TryRemove(kv.Key, out _);
    SaveUsers(); Audit(me, $"{(u.On ? "Switched on" : "Switched off")} {u.Name}"); return Results.Ok(new { ok = true });
});
app.MapGet("/api/audit", () =>
{
    var p = Path.Combine(dataDir, "audit.log"); if (!File.Exists(p)) return Results.Ok(Array.Empty<JsonNode>());
    return Results.Ok(File.ReadLines(p).TakeLast(300).Reverse().Select(l => JsonNode.Parse(l)).ToList());
});

// ---------- customers ----------
app.MapGet("/api/clients", async () =>
{
    var r = await Agent(new { op = "list" }, 60); if (Err(r) is { } e) return Bad(e);
    var list = r!["customers"]!.AsArray().Select(x => { var n = x!["name"]!.GetValue<string>(); clients.TryGetValue(n, out var m);
        return new { name = n, url = $"https://{n}.{domain}", company = x["company"]?.GetValue<string>(), tz = x["tz"]?.GetValue<string>(), created = x["created"]?.GetValue<string>(),
            state = x["state"]?.GetValue<string>(), asleep = x["asleep"]?.GetValue<bool>() ?? false, mem = x["mem"]?.GetValue<string>(), cpu = x["cpu"]?.GetValue<string>(), plan = m }; }).ToList();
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

app.Run();

class PUser { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Username { get; set; } = ""; public string Hash { get; set; } = ""; public string Role { get; set; } = "staff"; public bool On { get; set; } = true; }
class PClient
{
    public string Tier { get; set; } = "standard"; public int Screens { get; set; } public string? Until { get; set; }
    public string Contact { get; set; } = ""; public string Email { get; set; } = ""; public string Phone { get; set; } = ""; public string Note { get; set; } = "";
    /// <summary>18 Dec 2026: the company's own number and email (Contact, Email and Phone are the contact person's).</summary>
    public string CompanyPhone { get; set; } = ""; public string CompanyEmail { get; set; } = "";
    public string? OrderId { get; set; } public string? Code { get; set; } public string? Activated { get; set; } public string By { get; set; } = ""; public string Created { get; set; } = "";
}
