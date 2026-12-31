// Hipersign licence server: online activation of Wall Pro licences.
//
// Hipersign staff create an order (customer, edition, tier, displays, end date, how many PCs) in the admin page and send the
// customer its activation code. A controller activates with the code and its Machine ID and gets a signed licence key for
// that PC. Controllers check in once a day: a renewed or upgraded order reaches them by itself, a revoked one is removed.
// Sites without internet use the offline page (code + Machine ID -> licence file).
//
// Keys are signed with Hipersign's ONLINE signing key (not the master licence key, which stays offline). Wall Pro 1.4 and
// later trust both. Settings (environment):
//   LICENCE_SIGNING_KEY     path of the online signing key (PEM, P-256)            default /keys/hipersign-online-private.pem
//   LICENCE_ADMIN_PASSWORD  password of the admin page (required)
//   LICENCE_ADMIN_API_KEY   optional, 32+ characters: lets the Hipersign cloud portal manage orders (header X-Admin-Key)
//   LICENCE_DATA            folder for the database                                 default /data
//   ASPNETCORE_URLS         where to listen                                          default http://+:8080 (put HTTPS in front)
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
var app = builder.Build();

string Env(string n, string d) => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : d;
var dataDir = Env("LICENCE_DATA", "/data"); Directory.CreateDirectory(dataDir);
var keyPath = Env("LICENCE_SIGNING_KEY", "/keys/hipersign-online-private.pem");
var adminPw = Environment.GetEnvironmentVariable("LICENCE_ADMIN_PASSWORD") ?? "";
if (adminPw.Length < 10) { Console.Error.WriteLine("Set LICENCE_ADMIN_PASSWORD (10 characters or more)."); return 1; }
if (!File.Exists(keyPath)) { Console.Error.WriteLine($"The signing key {keyPath} was not found (LICENCE_SIGNING_KEY)."); return 1; }
using var signer = ECDsa.Create(); signer.ImportFromPem(File.ReadAllText(keyPath));
var adminHash = SHA256.HashData(Encoding.UTF8.GetBytes(adminPw));

var db = new Db(Path.Combine(dataDir, "licences.db"));
var sessions = new ConcurrentDictionary<string, DateTime>();
var tries = new ConcurrentDictionary<string, (int n, DateTime since)>();

// ---------- licence keys ----------
const string Alpha = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
string Rand(int n) { var b = RandomNumberGenerator.GetBytes(n); return new string(b.Select(x => Alpha[x % 32]).ToArray()); }
string NewCode() { var r = Rand(16); return $"HSWP-{r[..4]}-{r[4..8]}-{r[8..12]}-{r[12..]}"; }
string NormCode(string? c) => new string((c ?? "").ToUpperInvariant().Where(ch => char.IsLetterOrDigit(ch)).ToArray()) is { Length: 20 } s && s.StartsWith("HSWP")
    ? $"HSWP-{s[4..8]}-{s[8..12]}-{s[12..16]}-{s[16..]}" : "";
string NormMachine(string? m) => (m ?? "").Trim().ToUpperInvariant();
bool MachineOk(string m) => System.Text.RegularExpressions.Regex.IsMatch(m, "^[A-Z0-9]{5}(-[A-Z0-9]{5}){3}$");
string B64u(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

// ---------- 10 Dec 2026: licence key v2, one key for every Hipersign product ----------
// An order lists product lines: the product, its tier, how many (displays, rooms, door panels, players), its last day and
// (Video Wall and Meeting Rooms) the last day of the yearly AI add-on. The key carries them as "products", plus the old
// fields worked out from them, so a controller from before v2 still understands the key.
string[] ProductIds = { "videowall", "rooms", "booking", "signage", "queue", "wayfinding", "network" };
Dictionary<string, string[]> Tiers = new() { ["videowall"] = new[] { "standard", "pro" }, ["rooms"] = new[] { "standard", "pro" }, ["booking"] = new[] { "standard", "pro", "workplace" }, ["signage"] = new[] { "standard", "pro", "enterprise" }, ["queue"] = new[] { "standard", "pro" }, ["wayfinding"] = new[] { "standard", "pro", "enterprise" }, ["network"] = new[] { "standard", "pro", "enterprise" } };   // 12 Dec 2026: "pro" is shown as Plus; Sign Pro also has Enterprise
List<Line> Lines(Order o)
{
    if (string.IsNullOrEmpty(o.Products)) return new();
    try { return JsonSerializer.Deserialize<List<Line>>(o.Products, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new(); } catch { return new(); }
}
static string DefaultSup(string created, string tier) => (DateTime.TryParse(created, out var c) ? c : DateTime.UtcNow).Date.AddYears(tier == "enterprise" ? 3 : 1).AddDays(-1).ToString("yyyy-MM-dd");
string? Latest(IEnumerable<string?> days) { var l = days.ToList(); if (l.Count == 0 || l.Any(d => d == null)) return null; return l.Max(); }
void PutProducts(JsonObject body, List<Line> lines, bool trial)
{
    var prods = new JsonObject();
    foreach (var l in lines)
    {
        var j = new JsonObject { ["tier"] = l.Tier, ["qty"] = l.Qty };
        if (l.Until is { Length: > 0 }) j["until"] = l.Until;
        if (l.Ai is { Length: > 0 }) j["ai"] = l.Ai;
        // 15 Dec 2026: support and updates plan, per product: updates released after this day need a renewed plan.
        if (l.Sup is { Length: > 0 }) j["sup"] = l.Sup;
        // 10 Dec 2026: paid add-ons on the Video Wall line, none included in Standard or Pro: operator PCs and display
        // nodes (a number, -1 = any) and wireless share.
        if (l.Ops is { } ops && ops != 0) j["ops"] = ops;
        if (l.Nodes is { } nodes && nodes != 0) j["nodes"] = nodes;
        if (l.Share == true) j["share"] = true;
        // 31 Dec 2026: Sign Pro licences sold from now on follow the edition split (Standard, Plus, Enterprise).
        if (l.Ed is > 0) j["ed"] = l.Ed;
        if (trial) j["trial"] = 1;
        prods[l.P] = j;
    }
    body["products"] = prods;
    // The old fields, for controllers from before v2.
    var wall = lines.FirstOrDefault(l => l.P == "videowall"); var rooms = lines.FirstOrDefault(l => l.P == "rooms"); var book = lines.FirstOrDefault(l => l.P == "booking");
    body["edition"] = wall != null ? "controller" : "room";
    body["tier"] = (wall ?? rooms)?.Tier == "standard" ? "standard" : "pro";
    body["displays"] = wall?.Qty ?? 0;
    body["expires"] = Latest(lines.Select(l => l.Until is { Length: > 0 } u ? u : null));
    if (book != null) body["doors"] = book.Qty;
    var ai = new[] { wall?.Ai, rooms?.Ai }.Where(x => x is { Length: > 0 }).Max();
    if (ai != null) body["ai"] = ai;
}
string Sign(JsonObject body) { var data = Encoding.UTF8.GetBytes(body.ToJsonString()); return "HWP1." + B64u(data) + "." + B64u(signer.SignData(data, HashAlgorithmName.SHA256)); }
string TrialKey(string machine, string product, string until) {
    var body = new JsonObject { ["id"] = "T-" + Rand(10), ["customer"] = "Trial", ["machine"] = machine, ["issued"] = DateTime.UtcNow.ToString("yyyy-MM-dd"), ["online"] = 1, ["trial"] = 1 };
    PutProducts(body, new() { new Line(product, Tiers[product][^1], 0, until, product is "videowall" or "rooms" ? until : null, Sup: until) }, true);
    return Sign(body);
}
string Describe(Order o) { var l = Lines(o); return l.Count == 0 ? $"{o.Edition} {o.Tier}, {o.Displays} displays" : string.Join("; ", l.Select(x => $"{x.P} {x.Tier} ×{x.Qty}{(x.Until != null ? " until " + x.Until : "")}{(x.Sup != null ? ", support until " + x.Sup : "")}{(x.Ai != null ? ", AI until " + x.Ai : "")}{(x.Ops is int o && o != 0 ? $", {(o < 0 ? "any" : o)} operator PCs" : "")}{(x.Nodes is int nn && nn != 0 ? $", {(nn < 0 ? "any" : nn)} nodes" : "")}{(x.Share == true ? ", wireless share" : "")}")); }

string MakeKey(Order o, string keyId, string machine)
{
    var body = new JsonObject
    {
        ["id"] = keyId, ["customer"] = o.Customer, ["edition"] = o.Edition, ["tier"] = o.Tier, ["displays"] = o.Displays,
        ["expires"] = o.Expires, ["machine"] = machine, ["issued"] = DateTime.UtcNow.ToString("yyyy-MM-dd"), ["order"] = o.Id, ["online"] = 1,
    };
    if (o.Brand is { Length: > 0 }) body["brand"] = o.Brand;
    if (o.Ai is { Length: > 0 }) body["ai"] = o.Ai;   // 1.6: last day of the yearly meeting-room AI add-on
    if (o.Doors > 0) body["doors"] = o.Doors;           // 1.9: RoomBook door panels
    // 15 Dec 2026: a line with no support date gets the plan included with the purchase, counted from the order's day:
    // 1 year for Standard, Plus and Workplace, 3 years for Enterprise. "since" lets the controller count the same way
    // for keys from before support dates.
    body["since"] = DateTime.TryParse(o.Created, out var cr) ? cr.ToString("yyyy-MM-dd") : null;
    if (Lines(o) is { Count: > 0 } lines) PutProducts(body, lines.Select(l => l.Sup == null ? l with { Sup = l.Until ?? DefaultSup(o.Created, l.Tier) } : l).ToList(), false);   // annual licences: support while renewed
    if (PartnerOf(o) is { } pa) body["partner"] = pa;
    return Sign(body);   // IEEE P1363, as Wall Pro expects
}
// What the key says, without the issue date: when this changes, the controller gets a new key on its next check-in.
JsonObject? PartnerOf(Order o)
{
    if (o.Partner is not { Length: > 2 }) return null;
    try { var n = JsonNode.Parse(o.Partner) as JsonObject; return n != null && n.Any(kv => kv.Value?.ToString() is { Length: > 0 }) ? n : null; } catch { return null; }
}
string Terms(Order o) => (o.Partner is { Length: > 2 } pt ? "pa:" + pt + "|" : "") + $"{o.Customer}|{o.Edition}|{o.Tier}|{o.Displays}|{o.Expires}|{o.Brand}" + (o.Ai is { Length: > 0 } ai ? "|ai:" + ai : "") + (o.Doors > 0 ? "|doors:" + o.Doors : "") + (o.Products is { Length: > 0 } pr ? "|p:" + pr : "");

(int status, object body) Activate(string? codeIn, string? machineIn, string? name, string? version)
{
    var code = NormCode(codeIn); var machine = NormMachine(machineIn);
    if (code.Length == 0) return (400, new { error = "That is not an activation code. It looks like HSWP-XXXX-XXXX-XXXX-XXXX." });
    if (!MachineOk(machine)) return (400, new { error = "The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST (System → Licence)." });
    var o = db.OrderByCode(code);
    if (o == null) return (404, new { error = "This activation code is not known. Check it, or ask Hipersign." });
    if (o.Revoked) return (403, new { error = "This activation code has been withdrawn. Ask Hipersign." });
    var lastDay = Lines(o) is { Count: > 0 } ls ? Latest(ls.Select(l => l.Until is { Length: > 0 } u ? u : null)) : o.Expires;
    if (lastDay is { Length: > 0 } ex && DateTime.TryParse(ex, out var exp) && exp.Date < DateTime.UtcNow.Date)
        return (403, new { error = $"The licence for this code ended on {exp:d MMM yyyy}. Ask Hipersign to renew it." });
    var act = db.Activations(o.Id).FirstOrDefault(a => a.Machine == machine && a.Released == null);
    if (act == null)
    {
        var used = db.Activations(o.Id).Count(a => a.Released == null);
        if (used >= o.Seats)
            return (409, new { error = $"{(o.Seats == 1 ? "This code is already in use on another PC" : $"All {o.Seats} PCs for this code are in use")}. On the PC it should move from, use System → Licence → Move to another PC, or ask Hipersign to add one." });
        act = new Activation(0, o.Id, machine, "L-" + Rand(10), "", Terms(o), name ?? "", version ?? "", DateTime.UtcNow.ToString("o"), DateTime.UtcNow.ToString("o"), null);
        act = act with { Key = MakeKey(o, act.KeyId, machine) };
        db.AddActivation(act);
        db.Log(o.Id, $"Activated on {machine}{(string.IsNullOrEmpty(name) ? "" : $" ({name})")}");
    }
    else if (act.Terms != Terms(o))
    {
        act = act with { Key = MakeKey(o, act.KeyId, machine), Terms = Terms(o) };
        db.UpdateKey(act);
    }
    db.Seen(act.Id, name, version);
    return (200, new { key = act.Key, customer = o.Customer, edition = o.Edition, tier = o.Tier });
}

// Simple brake against guessing codes: 20 activation attempts a minute per address.
bool Braked(HttpContext c)
{
    var ip = c.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim() ?? c.Connection.RemoteIpAddress?.ToString() ?? "?";
    var now = DateTime.UtcNow;
    var t = tries.AddOrUpdate(ip, _ => (1, now), (_, v) => now - v.since > TimeSpan.FromMinutes(1) ? (1, now) : (v.n + 1, v.since));
    return t.n > 20;
}
string? S(JsonElement b, string n) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

// ---------- for controllers ----------
app.MapGet("/", () => Results.Text("Hipersign licence server", "text/plain"));
app.MapGet("/v1/ping", () => Results.Ok(new { ok = true, time = DateTime.UtcNow }));
app.MapPost("/v1/activate", (HttpContext c, JsonElement b) =>
{
    if (Braked(c)) return Results.Json(new { error = "Too many tries. Wait a minute." }, statusCode: 429);
    var (st, body) = Activate(S(b, "code"), S(b, "machine"), S(b, "name"), S(b, "version"));
    return Results.Json(body, statusCode: st);
});
// Daily check-in: a changed order (renewed, upgraded, more displays) comes back as a new key; a withdrawn one as "revoked".
app.MapPost("/v1/refresh", (JsonElement b) =>
{
    var act = db.ActivationByKey(S(b, "keyId") ?? "", NormMachine(S(b, "machine")));
    if (act == null) return Results.Ok(new { status = "unknown" });
    if (act.Released != null) return Results.Ok(new { status = "released" });
    var o = db.Order(act.OrderId)!;
    db.Seen(act.Id, S(b, "name"), S(b, "version"));
    if (o.Revoked) return Results.Ok(new { status = "revoked", message = "Hipersign withdrew this licence." });
    if (act.Terms == Terms(o)) return Results.Ok(new { status = "ok" });
    act = act with { Key = MakeKey(o, act.KeyId, act.Machine), Terms = Terms(o) };
    db.UpdateKey(act); db.Log(o.Id, $"New key sent to {act.Machine} (order changed)");
    return Results.Ok(new { status = "updated", key = act.Key });
});
// 10 Dec 2026: a 90-day trial of one product, once per machine. Asking again during the trial (after reinstalling, say)
// gives the same key back; after it ends the answer is no.
const int TrialDays = 90;
app.MapPost("/v1/trial", (HttpContext c, JsonElement b) =>
{
    if (Braked(c)) return Results.Json(new { error = "Too many tries. Wait a minute." }, statusCode: 429);
    var machine = NormMachine(S(b, "machine")); var product = S(b, "product") ?? "";
    if (!MachineOk(machine)) return Results.Json(new { error = "The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST." }, statusCode: 400);
    if (!ProductIds.Contains(product) || product == "signage") return Results.Json(new { error = "There is no trial of that product yet." }, statusCode: 400);
    var t = db.Trial(machine, product);
    if (t != null)
    {
        if (DateTime.Parse(t.Until).Date >= DateTime.UtcNow.Date) return Results.Ok(new { key = t.Key, until = t.Until, again = true });
        return Results.Json(new { error = $"The 90-day trial on this PC ended on {DateTime.Parse(t.Until):d MMM yyyy}. Ask Hipersign for a licence." }, statusCode: 409);
    }
    var until = DateTime.UtcNow.Date.AddDays(TrialDays - 1).ToString("yyyy-MM-dd");
    var key = TrialKey(machine, product, until);
    db.AddTrial(new Trial(machine, product, DateTime.UtcNow.ToString("o"), until, key, S(b, "name") ?? "", "online"));
    return Results.Ok(new { key, until });
});

// 11 Dec 2026: "Request renewal" on a locked product's page. Shown in the admin page under Requests.
app.MapPost("/v1/renewal", (HttpContext c, JsonElement b) =>
{
    if (Braked(c)) return Results.Json(new { error = "Too many tries. Wait a minute." }, statusCode: 429);
    var machine = NormMachine(S(b, "machine")); var product = S(b, "product") ?? "";
    if (!MachineOk(machine)) return Results.Json(new { error = "The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST." }, statusCode: 400);
    if (!ProductIds.Contains(product)) return Results.Json(new { error = "Unknown product." }, statusCode: 400);
    string Cut(string? v, int n) => (v ?? "").Trim() is var t && t.Length > n ? t[..n] : (v ?? "").Trim();
    var id = db.AddRenewal(machine, product, Cut(S(b, "customer"), 120), Cut(S(b, "keyId"), 60), Cut(S(b, "contact"), 200), Cut(S(b, "note"), 1000), Cut(S(b, "pc"), 80), Cut(S(b, "state"), 30));
    return Results.Ok(new { ok = true, id });
});

// "Move to another PC": frees this PC's place on the code.
app.MapPost("/v1/release", (JsonElement b) =>
{
    var act = db.ActivationByKey(S(b, "keyId") ?? "", NormMachine(S(b, "machine")));
    if (act == null || act.Released != null) return Results.Ok(new { ok = true });
    db.Release(act.Id); db.Log(act.OrderId, $"Released by {act.Machine} (moving to another PC)");
    return Results.Ok(new { ok = true });
});

// ---------- offline activation (a site without internet: someone types the code and Machine ID here) ----------
app.MapGet("/offline", () => Results.Content(OfflinePage(null, null, null, null), "text/html; charset=utf-8"));
app.MapPost("/offline", async (HttpContext c) =>
{
    if (Braked(c)) return Results.Content(OfflinePage(null, null, "Too many tries. Wait a minute.", null), "text/html; charset=utf-8");
    var f = await c.Request.ReadFormAsync();
    string? code = f["code"], machine = f["machine"];
    // A request file made by the controller (System → Licence → No internet) carries both.
    if (f.Files.GetFile("request") is { Length: > 0 and < 10_000 } file)
        try
        {
            using var r = new StreamReader(file.OpenReadStream()); var j = JsonDocument.Parse(await r.ReadToEndAsync()).RootElement;
            code = S(j, "code") ?? code; machine = S(j, "machine") ?? machine;
        }
        catch { return Results.Content(OfflinePage(code, machine, "That file is not a Wall Pro activation request.", null), "text/html; charset=utf-8"); }
    var (st, body) = Activate(code, machine, "offline", null);
    var j2 = JsonSerializer.SerializeToElement(body);
    return Results.Content(st == 200 ? OfflinePage(code, machine, null, S(j2, "key")) : OfflinePage(code, machine, S(j2, "error"), null), "text/html; charset=utf-8");
});
app.MapGet("/offline/licence.hwl", (string key) => Results.File(Encoding.UTF8.GetBytes(key + "\n"), "application/octet-stream", "wallpro-licence.hwl"));

// ---------- admin (Hipersign staff) ----------
// 16 Dec 2026: the Hipersign cloud portal creates and changes orders with an API key (LICENCE_ADMIN_API_KEY, 32+
// characters) sent as "X-Admin-Key"; no key set = only the admin page's sign-in works.
var adminApiKey = Environment.GetEnvironmentVariable("LICENCE_ADMIN_API_KEY") ?? "";
bool ApiKeyOk(HttpContext c) => adminApiKey.Length >= 32 && c.Request.Headers["X-Admin-Key"].ToString() is { Length: > 0 } k
    && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(k)), System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(adminApiKey)));
bool Admin(HttpContext c) => ApiKeyOk(c) || c.Request.Cookies["hlsid"] is { } t && sessions.TryGetValue(t, out var exp) && exp > DateTime.UtcNow;
app.MapGet("/admin", () => Results.File(Path.Combine(AppContext.BaseDirectory, "wwwroot", "admin.html"), "text/html; charset=utf-8"));
app.MapPost("/admin/api/login", async (HttpContext c, JsonElement b) =>
{
    if (Braked(c)) return Results.Json(new { error = "Too many tries. Wait a minute." }, statusCode: 429);
    if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(S(b, "password") ?? "")), adminHash))
    { await Task.Delay(800); return Results.Json(new { error = "Wrong password." }, statusCode: 401); }
    var t = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)); sessions[t] = DateTime.UtcNow.AddHours(12);
    c.Response.Cookies.Append("hlsid", t, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = c.Request.IsHttps || c.Request.Headers["X-Forwarded-Proto"] == "https", MaxAge = TimeSpan.FromHours(12) });
    return Results.Ok(new { ok = true });
});
app.MapPost("/admin/api/logout", (HttpContext c) => { if (c.Request.Cookies["hlsid"] is { } t) sessions.TryRemove(t, out _); return Results.Ok(new { ok = true }); });
app.MapGet("/admin/api/orders", (HttpContext c) => !Admin(c) ? Results.Unauthorized() : Results.Ok(new
{
    orders = db.Orders().Select(o => { var acts = db.Activations(o.Id); return new { o.Id, o.Code, o.Customer, o.Edition, o.Tier, o.Displays, o.Expires, o.Seats, o.Note, o.Brand, o.Revoked, o.Created, o.Ai, o.Doors, partner = o.Partner is { } pj ? JsonNode.Parse(pj) : null, products = Lines(o), summary = Describe(o), used = acts.Count(a => a.Released == null) }; })
}));
app.MapGet("/admin/api/orders/{id}", (HttpContext c, string id) =>
{
    if (!Admin(c)) return Results.Unauthorized();
    var o = db.Order(id); if (o == null) return Results.NotFound();
    return Results.Ok(new { order = o, products = Lines(o), activations = db.Activations(id).Select(a => new { a.Id, a.Machine, a.KeyId, a.Name, a.Version, a.Activated, a.LastSeen, a.Released, upToDate = a.Terms == Terms(o) }), log = db.LogOf(id) });
});
static string? PartnerJson(JsonElement b, string? old)
{
    if (!b.TryGetProperty("partner", out var p) || p.ValueKind != JsonValueKind.Object) return old;
    string C(string n, int max) => (p.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "").Trim() is var t && t.Length > max ? t[..max] : (p.TryGetProperty(n, out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()!.Trim() : "");
    var o = new JsonObject { ["name"] = C("name", 120), ["phone"] = C("phone", 40), ["email"] = C("email", 120) };
    return o.Any(kv => kv.Value?.ToString() is { Length: > 0 }) ? o.ToJsonString() : null;
}
Order? FromBody(JsonElement b, Order? old)
{
    string Pick(string n, string d) => S(b, n) ?? d;
    int PickI(string n, int d) => b.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Max(0, v.GetInt32()) : d;
    var o = new Order(old?.Id ?? "O-" + Rand(8), old?.Code ?? NewCode(), Pick("customer", old?.Customer ?? "").Trim(),
        Pick("edition", old?.Edition ?? "controller") == "room" ? "room" : "controller", Pick("tier", old?.Tier ?? "pro") == "standard" ? "standard" : "pro",
        PickI("displays", old?.Displays ?? 0), S(b, "expires") is { } e ? (e.Trim().Length == 0 ? null : e.Trim()) : old?.Expires,
        Math.Max(1, PickI("seats", old?.Seats ?? 1)), Pick("note", old?.Note ?? ""), S(b, "brand") is { } br ? (br.Trim().Length == 0 ? null : br.Trim()) : old?.Brand,
        b.TryGetProperty("revoked", out var rv) && rv.ValueKind is JsonValueKind.True or JsonValueKind.False ? rv.GetBoolean() : old?.Revoked ?? false,
        old?.Created ?? DateTime.UtcNow.ToString("o"),
        S(b, "ai") is { } ai ? (ai.Trim().Length == 0 ? null : ai.Trim()) : old?.Ai,
        PickI("doors", old?.Doors ?? 0), old?.Products, PartnerJson(b, old?.Partner));
    if (b.TryGetProperty("products", out var pv) && pv.ValueKind == JsonValueKind.Array)
    {
        var lines = new List<Line>();
        // 31 Dec 2026: a Sign Pro line sold before the edition split keeps every feature, also when its order is changed.
        var oldSign = old == null ? null : Lines(old).FirstOrDefault(x => x.P == "signage");
        // A new order for a customer who bought Sign Pro before the split (same name) keeps every feature too, e.g. a renewal;
        // "all": true on the line does the same for a customer written differently.
        static string Same(string n) => new(n.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var before = oldSign == null && Same(o.Customer).Length > 0 && db.Orders().Any(x => Same(x.Customer) == Same(o.Customer) && Lines(x).Any(l => l.P == "signage" && l.Ed is null or 0));
        foreach (var ln in pv.EnumerateArray())
        {
            var p = S(ln, "p") ?? ""; if (!ProductIds.Contains(p) || lines.Any(x => x.P == p)) return null;
            var tier = S(ln, "tier") ?? Tiers[p][^1]; if (!Tiers[p].Contains(tier)) return null;
            var qty = ln.TryGetProperty("qty", out var q) && q.TryGetInt32(out var qi) ? Math.Max(0, qi) : 0;
            string? D(string n) => S(ln, n) is { } x && x.Trim().Length > 0 ? x.Trim() : null;
            int? N(string n) => p == "videowall" && ln.TryGetProperty(n, out var nv) && nv.TryGetInt32(out var ni) && ni >= -1 ? ni : null;
            bool? Sh() => p == "videowall" && ln.TryGetProperty("share", out var sv) && sv.ValueKind == JsonValueKind.True ? true : null;
            var l = new Line(p, tier, qty, D("until"), p is "videowall" or "rooms" ? D("ai") : null, N("ops"), N("nodes"), Sh(), D("sup"), p != "signage" ? null : ln.TryGetProperty("all", out var al) && al.ValueKind == JsonValueKind.True ? null : oldSign != null ? oldSign.Ed : before ? null : 1);
            if (l.Until != null && !DateTime.TryParse(l.Until, out _) || l.Ai != null && !DateTime.TryParse(l.Ai, out _) || l.Sup != null && !DateTime.TryParse(l.Sup, out _)) return null;
            lines.Add(l);
        }
        o = o with { Products = lines.Count == 0 ? null : JsonSerializer.Serialize(lines, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) };
    }
    if (o.Customer.Length == 0) return null;
    if (o.Expires != null && !DateTime.TryParse(o.Expires, out _)) return null;
    if (o.Ai != null && !DateTime.TryParse(o.Ai, out _)) return null;
    return o;
}
app.MapPost("/admin/api/orders", (HttpContext c, JsonElement b) =>
{
    if (!Admin(c)) return Results.Unauthorized();
    var o = FromBody(b, null); if (o == null) return Results.BadRequest(new { error = "Give the customer, at most one line per product with a known tier, and dates like 2027-12-31 (or none)." });
    db.SaveOrder(o); db.Log(o.Id, $"Order created: {Describe(o)}, {o.Seats} PC(s)");
    return Results.Ok(new { order = o });
});
app.MapPut("/admin/api/orders/{id}", (HttpContext c, string id, JsonElement b) =>
{
    if (!Admin(c)) return Results.Unauthorized();
    var old = db.Order(id); if (old == null) return Results.NotFound();
    var o = FromBody(b, old); if (o == null) return Results.BadRequest(new { error = "Give the customer, at most one line per product with a known tier, and dates like 2027-12-31 (or none)." });
    db.SaveOrder(o); db.Log(o.Id, $"Order changed: {Describe(o)}, {o.Seats} PC(s){(o.Revoked ? ", WITHDRAWN" : "")}");
    return Results.Ok(new { order = o });
});
app.MapGet("/admin/api/renewals", (HttpContext c) => !Admin(c) ? Results.Unauthorized() : Results.Ok(new { renewals = db.Renewals() }));
app.MapPost("/admin/api/renewals/{id}/done", (HttpContext c, long id) => { if (!Admin(c)) return Results.Unauthorized(); db.RenewalDone(id); return Results.Ok(new { ok = true }); });
app.MapGet("/admin/api/trials", (HttpContext c) => !Admin(c) ? Results.Unauthorized() : Results.Ok(new { trials = db.Trials() }));
// A trial key for a site without internet (or a longer trial Hipersign agrees to): made here, recorded like an online one.
app.MapPost("/admin/api/trials", (HttpContext c, JsonElement b) =>
{
    if (!Admin(c)) return Results.Unauthorized();
    var machine = NormMachine(S(b, "machine")); var product = S(b, "product") ?? "";
    var days = b.TryGetProperty("days", out var dv) && dv.TryGetInt32(out var di) ? Math.Clamp(di, 1, 365) : TrialDays;
    if (!MachineOk(machine)) return Results.BadRequest(new { error = "The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST." });
    if (!ProductIds.Contains(product)) return Results.BadRequest(new { error = "Choose a product." });
    var until = DateTime.UtcNow.Date.AddDays(days - 1).ToString("yyyy-MM-dd");
    var key = TrialKey(machine, product, until);
    db.AddTrial(new Trial(machine, product, DateTime.UtcNow.ToString("o"), until, key, S(b, "note") ?? "", "admin"));
    return Results.Ok(new { key, until });
});
app.MapPost("/admin/api/activations/{id}/release", (HttpContext c, long id) =>
{
    if (!Admin(c)) return Results.Unauthorized();
    var a = db.ActivationById(id); if (a == null) return Results.NotFound();
    db.Release(id); db.Log(a.OrderId, $"Released {a.Machine} by Hipersign");
    return Results.Ok(new { ok = true });
});

app.Run();
return 0;

static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
static string OfflinePage(string? code, string? machine, string? error, string? key) => $$"""
<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Wall Pro offline activation</title>
<style>body{font:15px/1.5 Segoe UI,Arial,sans-serif;margin:0;background:#f1f5f9;color:#0f172a}main{max-width:640px;margin:40px auto;background:#fff;border-radius:14px;padding:28px;box-shadow:0 4px 24px #0001}
h1{font-size:22px;margin:0 0 6px}label{display:block;margin:14px 0 4px;font-weight:600}input[type=text]{width:100%;box-sizing:border-box;padding:10px;border:1px solid #cbd5e1;border-radius:8px;font:15px monospace}
button,.btn{margin-top:18px;background:#1d4ed8;color:#fff;border:0;border-radius:8px;padding:10px 18px;font:600 15px Segoe UI,Arial;text-decoration:none;display:inline-block}
.err{background:#fee2e2;color:#991b1b;padding:10px 12px;border-radius:8px;margin-top:14px}.ok{background:#dcfce7;padding:12px;border-radius:8px;margin-top:14px}textarea{width:100%;height:90px;font:12px monospace;box-sizing:border-box}.muted{color:#64748b;font-size:13.5px}</style></head>
<body><main><h1>Wall Pro offline activation</h1><p class="muted">For a controller without internet. On the controller: System → Licence → <b>No internet?</b> gives a request file, or read its Machine ID there.</p>
{{(key != null ? $"""<div class="ok"><b>Done.</b> Take this licence file to the controller and load it in System → Licence → <b>Load licence file</b> (or paste the key).<br><a class="btn" href="/offline/licence.hwl?key={Uri.EscapeDataString(key)}">Download the licence file</a><textarea readonly>{H(key)}</textarea></div>""" : "")}}
{{(error != null ? $"""<div class="err">{H(error)}</div>""" : "")}}
<form method="post" enctype="multipart/form-data"><label>Request file from the controller</label><input type="file" name="request" accept=".json,.wpreq">
<p class="muted">or type both:</p><label>Activation code</label><input type="text" name="code" placeholder="HSWP-XXXX-XXXX-XXXX-XXXX" value="{{H(code)}}">
<label>Machine ID</label><input type="text" name="machine" placeholder="ABCDE-FGHIJ-KLMNO-PQRST" value="{{H(machine)}}"><button>Make the licence file</button></form></main></body></html>
""";

// Partner (11 Dec 2026): the partner who supplied the products to this customer, as JSON {name, phone, email}; their
// contact is what a locked product's page offers for renewal (never Hipersign's own).
record Order(string Id, string Code, string Customer, string Edition, string Tier, int Displays, string? Expires, int Seats, string Note, string? Brand, bool Revoked, string Created, string? Ai = null, int Doors = 0, string? Products = null, string? Partner = null);
/// <summary>10 Dec 2026: one product of an order: videowall (qty = displays), rooms (rooms), booking (door panels), signage (players).</summary>
record Line(string P, string Tier, int Qty, string? Until, string? Ai, int? Ops = null, int? Nodes = null, bool? Share = null, string? Sup = null, int? Ed = null);
record Trial(string Machine, string Product, string Started, string Until, string Key, string Note, string How);
record Activation(long Id, string OrderId, string Machine, string KeyId, string Key, string Terms, string Name, string Version, string Activated, string LastSeen, string? Released);

class Db
{
    readonly string _cs; readonly object _lock = new();
    public Db(string path)
    {
        _cs = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        Run("""
            CREATE TABLE IF NOT EXISTS orders(id TEXT PRIMARY KEY, code TEXT UNIQUE, customer TEXT, edition TEXT, tier TEXT, displays INT, expires TEXT, seats INT, note TEXT, brand TEXT, revoked INT, created TEXT);
            CREATE TABLE IF NOT EXISTS activations(id INTEGER PRIMARY KEY AUTOINCREMENT, order_id TEXT, machine TEXT, key_id TEXT UNIQUE, key TEXT, terms TEXT, name TEXT, version TEXT, activated TEXT, last_seen TEXT, released TEXT);
            CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY AUTOINCREMENT, order_id TEXT, at TEXT, text TEXT);
            """);
        try { Run("ALTER TABLE orders ADD COLUMN ai TEXT"); } catch (SqliteException) { }   // 1.6: AI add-on; already there after the first start
        try { Run("ALTER TABLE orders ADD COLUMN doors INT DEFAULT 0"); } catch (SqliteException) { }   // 1.9 RoomBook door panels
        try { Run("ALTER TABLE orders ADD COLUMN products TEXT"); } catch (SqliteException) { }        // 10 Dec 2026: licence key v2
        try { Run("ALTER TABLE orders ADD COLUMN partner TEXT"); } catch (SqliteException) { }         // 11 Dec 2026: the supplying partner
        Run("CREATE TABLE IF NOT EXISTS renewals(id INTEGER PRIMARY KEY AUTOINCREMENT, at TEXT, machine TEXT, product TEXT, customer TEXT, key_id TEXT, contact TEXT, note TEXT, pc TEXT, state TEXT, done TEXT);");
        Run("CREATE TABLE IF NOT EXISTS trials(machine TEXT, product TEXT, started TEXT, until TEXT, key TEXT, note TEXT, how TEXT, PRIMARY KEY(machine, product));");
    }
    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }
    void Run(string sql, params (string, object?)[] ps)
    {
        lock (_lock) { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value); cmd.ExecuteNonQuery(); }
    }
    List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] ps)
    {
        lock (_lock)
        {
            using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
            using var r = cmd.ExecuteReader(); var l = new List<T>(); while (r.Read()) l.Add(map(r)); return l;
        }
    }
    static string? N(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    static Order O(SqliteDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), N(r, 6), r.GetInt32(7), N(r, 8) ?? "", N(r, 9), r.GetInt32(10) != 0, r.GetString(11), N(r, 12), r.IsDBNull(13) ? 0 : r.GetInt32(13), N(r, 14), N(r, 15));
    static Activation A(SqliteDataReader r) => new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), N(r, 6) ?? "", N(r, 7) ?? "", r.GetString(8), r.GetString(9), N(r, 10));
    const string OC = "id,code,customer,edition,tier,displays,expires,seats,note,brand,revoked,created,ai,doors,products,partner";
    const string AC = "id,order_id,machine,key_id,key,terms,name,version,activated,last_seen,released";
    public List<Order> Orders() => Query($"SELECT {OC} FROM orders ORDER BY created DESC", O);
    public Order? Order(string id) => Query($"SELECT {OC} FROM orders WHERE id=$i", O, ("$i", id)).FirstOrDefault();
    public Order? OrderByCode(string code) => Query($"SELECT {OC} FROM orders WHERE code=$c", O, ("$c", code)).FirstOrDefault();
    public void SaveOrder(Order o) => Run("INSERT INTO orders(id,code,customer,edition,tier,displays,expires,seats,note,brand,revoked,created,ai,doors,products,partner) VALUES($i,$c,$cu,$e,$t,$d,$x,$s,$n,$b,$r,$cr,$ai,$do,$pr,$pa) ON CONFLICT(id) DO UPDATE SET customer=$cu,edition=$e,tier=$t,displays=$d,expires=$x,seats=$s,note=$n,brand=$b,revoked=$r,ai=$ai,doors=$do,products=$pr,partner=$pa",
        ("$i", o.Id), ("$c", o.Code), ("$cu", o.Customer), ("$e", o.Edition), ("$t", o.Tier), ("$d", o.Displays), ("$x", o.Expires), ("$s", o.Seats), ("$n", o.Note), ("$b", o.Brand), ("$r", o.Revoked ? 1 : 0), ("$cr", o.Created), ("$ai", o.Ai), ("$do", o.Doors), ("$pr", o.Products), ("$pa", o.Partner));
    public List<Activation> Activations(string orderId) => Query($"SELECT {AC} FROM activations WHERE order_id=$o ORDER BY id", A, ("$o", orderId));
    public Activation? ActivationByKey(string keyId, string machine) => Query($"SELECT {AC} FROM activations WHERE key_id=$k AND machine=$m", A, ("$k", keyId), ("$m", machine)).FirstOrDefault();
    public Activation? ActivationById(long id) => Query($"SELECT {AC} FROM activations WHERE id=$i", A, ("$i", id)).FirstOrDefault();
    public void AddActivation(Activation a) => Run("INSERT INTO activations(order_id,machine,key_id,key,terms,name,version,activated,last_seen) VALUES($o,$m,$k,$key,$t,$n,$v,$a,$a)",
        ("$o", a.OrderId), ("$m", a.Machine), ("$k", a.KeyId), ("$key", a.Key), ("$t", a.Terms), ("$n", a.Name), ("$v", a.Version), ("$a", a.Activated));
    public void UpdateKey(Activation a) => Run("UPDATE activations SET key=$key, terms=$t WHERE id=$i", ("$key", a.Key), ("$t", a.Terms), ("$i", a.Id));
    public void Seen(long id, string? name, string? version) => Run("UPDATE activations SET last_seen=$s, name=COALESCE($n,name), version=COALESCE($v,version) WHERE id=$i",
        ("$s", DateTime.UtcNow.ToString("o")), ("$n", string.IsNullOrEmpty(name) ? null : name), ("$v", string.IsNullOrEmpty(version) ? null : version), ("$i", id));
    public void Release(long id) => Run("UPDATE activations SET released=$r WHERE id=$i", ("$r", DateTime.UtcNow.ToString("o")), ("$i", id));
    public void Log(string orderId, string text) => Run("INSERT INTO log(order_id,at,text) VALUES($o,$a,$t)", ("$o", orderId), ("$a", DateTime.UtcNow.ToString("o")), ("$t", text));
    public Trial? Trial(string machine, string product) => Query("SELECT machine,product,started,until,key,note,how FROM trials WHERE machine=$m AND product=$p", r => new Trial(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), N(r, 5) ?? "", N(r, 6) ?? ""), ("$m", machine), ("$p", product)).FirstOrDefault();
    public List<Trial> Trials() => Query("SELECT machine,product,started,until,key,note,how FROM trials ORDER BY started DESC LIMIT 500", r => new Trial(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), N(r, 5) ?? "", N(r, 6) ?? ""));
    public void AddTrial(Trial t) => Run("INSERT INTO trials(machine,product,started,until,key,note,how) VALUES($m,$p,$s,$u,$k,$n,$h) ON CONFLICT(machine,product) DO UPDATE SET started=$s,until=$u,key=$k,note=$n,how=$h",
        ("$m", t.Machine), ("$p", t.Product), ("$s", t.Started), ("$u", t.Until), ("$k", t.Key), ("$n", t.Note), ("$h", t.How));
    public long AddRenewal(string machine, string product, string customer, string keyId, string contact, string note, string pc, string state)
    {
        return Query("INSERT INTO renewals(at,machine,product,customer,key_id,contact,note,pc,state) VALUES($a,$m,$p,$c,$k,$ct,$n,$pc,$s) RETURNING id", r => r.GetInt64(0), ("$a", DateTime.UtcNow.ToString("o")), ("$m", machine), ("$p", product),
            ("$c", customer), ("$k", keyId), ("$ct", contact), ("$n", note), ("$pc", pc), ("$s", state)).FirstOrDefault();
    }
    public List<object> Renewals() => Query("SELECT id,at,machine,product,customer,key_id,contact,note,pc,state,done FROM renewals ORDER BY id DESC LIMIT 500", r => (object)new
    {
        id = r.GetInt64(0), at = r.GetString(1), machine = r.GetString(2), product = r.GetString(3), customer = N(r, 4) ?? "", keyId = N(r, 5) ?? "",
        contact = N(r, 6) ?? "", note = N(r, 7) ?? "", pc = N(r, 8) ?? "", state = N(r, 9) ?? "", done = N(r, 10)
    });
    public void RenewalDone(long id) => Run("UPDATE renewals SET done=$d WHERE id=$i", ("$d", DateTime.UtcNow.ToString("o")), ("$i", id));
    public List<object> LogOf(string orderId) => Query("SELECT at,text FROM log WHERE order_id=$o ORDER BY id DESC LIMIT 100", r => (object)new { at = r.GetString(0), text = r.GetString(1) }, ("$o", orderId));
}
