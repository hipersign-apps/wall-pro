using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace WallPro;

/// <summary>
/// 24 Dec 2026: Hipersign Way Pro, 3D and 2D wayfinding (the fifth product of the suite). Venues (floors, rooms, places,
/// lifts, kiosk positions) are drawn in the manager (/way), published as numbered versions, and shown on paired touch
/// kiosks (/way/kiosk) and on visitors' phones (/way/m/&lt;token&gt;). The maps, routes and directions are worked out in the
/// browser (console/way/core.js), so a kiosk keeps working with no network; the server keeps the data, the pairing, the
/// live state (closures, notice, evacuation), live lists from other systems, and the visit figures.
/// Everything is in its own database (way.db) and folder (way/), so the rest of the suite is not touched.
/// Errors are short codes (e_…): the manager shows them in its own language.
/// </summary>
public class WayPro
{
    public const string Id = "wayfinding";
    readonly Store _store; readonly Licence _lic; readonly Ai _ai; readonly Spaces _spaces; readonly string _cs, _files;
    readonly object _lock = new();
    readonly ConcurrentDictionary<string, JsonObject> _venues = new(), _kiosks = new(), _live = new();
    readonly ConcurrentDictionary<string, (int N, string Json)> _pub = new();
    readonly ConcurrentDictionary<string, (string Secret, DateTime At, string? Key)> _codes = new();
    readonly ConcurrentDictionary<string, (DateTime At, JsonArray Rows, string? Error)> _feeds = new();
    readonly ConcurrentDictionary<string, (DateTime From, int N)> _rate = new();
    readonly ConcurrentDictionary<string, string?> _asked = new();
    static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 3, PooledConnectionLifetime = TimeSpan.FromMinutes(10) }) { Timeout = TimeSpan.FromSeconds(12) };
    static readonly JsonSerializerOptions J = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public WayPro(Store store, Licence lic, Ai ai, Spaces spaces)
    {
        _store = store; _lic = lic; _ai = ai; _spaces = spaces;
        _files = Path.Combine(store.DataDir, "way", "files"); Directory.CreateDirectory(_files);
        _cs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(store.DataDir, "way", "way.db") }.ToString();
        using var c = Open();
        Sql(c, "PRAGMA journal_mode=WAL;");
        Sql(c, "CREATE TABLE IF NOT EXISTS docs(kind TEXT NOT NULL, id TEXT NOT NULL, json TEXT NOT NULL, PRIMARY KEY(kind,id));");
        Sql(c, "CREATE TABLE IF NOT EXISTS versions(venue TEXT NOT NULL, n INTEGER NOT NULL, at TEXT, by TEXT, note TEXT, json TEXT NOT NULL, PRIMARY KEY(venue,n));");
        Sql(c, "CREATE TABLE IF NOT EXISTS stats(day TEXT NOT NULL, venue TEXT NOT NULL, kiosk TEXT NOT NULL, type TEXT NOT NULL, k TEXT NOT NULL, n INTEGER NOT NULL, PRIMARY KEY(day,venue,kiosk,type,k));");
        Load(c);
    }
    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }
    static int Sql(SqliteConnection c, string q, params (string, object?)[] a) { using var m = c.CreateCommand(); m.CommandText = q; foreach (var (k, v) in a) m.Parameters.AddWithValue(k, v ?? DBNull.Value); return m.ExecuteNonQuery(); }
    void Load(SqliteConnection c)
    {
        _venues.Clear(); _kiosks.Clear(); _live.Clear(); _pub.Clear();
        using (var m = c.CreateCommand())
        {
            m.CommandText = "SELECT kind,id,json FROM docs"; using var r = m.ExecuteReader();
            while (r.Read()) { var o = JsonNode.Parse(r.GetString(2)) as JsonObject; if (o == null) continue; (r.GetString(0) switch { "venue" => _venues, "kiosk" => _kiosks, _ => _live })[r.GetString(1)] = o; }
        }
        using var p = c.CreateCommand(); p.CommandText = "SELECT v.venue,v.n,v.json FROM versions v JOIN (SELECT venue,MAX(n) m FROM versions GROUP BY venue) x ON x.venue=v.venue AND x.m=v.n";
        using var q = p.ExecuteReader(); while (q.Read()) _pub[q.GetString(0)] = (q.GetInt32(1), q.GetString(2));
    }
    void Put(string kind, string id, JsonObject o) { using var c = Open(); Sql(c, "INSERT INTO docs(kind,id,json) VALUES($k,$i,$j) ON CONFLICT(kind,id) DO UPDATE SET json=$j", ("$k", kind), ("$i", id), ("$j", o.ToJsonString(J))); }
    void Del(string kind, string id) { using var c = Open(); Sql(c, "DELETE FROM docs WHERE kind=$k AND id=$i", ("$k", kind), ("$i", id)); }
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    static string S(JsonNode? n, int max = 200) => n is JsonValue v && v.TryGetValue<string>(out var s) ? (s.Trim().Length > max ? s.Trim()[..max] : s.Trim()) : "";
    static JsonObject Copy(JsonNode n) => (JsonObject)JsonNode.Parse(n.ToJsonString(J))!;
    static string En(JsonNode? name) => name is JsonObject o ? S(o["en"]) is { Length: > 0 } e ? e : o.Select(x => S(x.Value)).FirstOrDefault(x => x.Length > 0) ?? "" : S(name);

    // ---------- licence ----------
    public (bool On, int Allowed, bool Flat, string State) Lic()
    {
        var p = _lic.ProductState(Id); var on = p.State is "licensed" or "trial";
        return (on, !on ? 0 : p.State == "licensed" && p.Qty > 0 ? p.Qty : int.MaxValue, p.State == "licensed" && p.Tier == "standard", p.State);
    }
    bool Marked(string kioskId) { var l = Lic(); if (!l.On) return true; if (l.Allowed == int.MaxValue) return false; return _kiosks.Values.OrderBy(k => S(k["created"])).Take(l.Allowed).All(k => S(k["id"]) != kioskId); }

    // ---------- live state ----------
    JsonObject LiveOf(string venue) => _live.GetOrAdd(venue, _ => new JsonObject { ["rev"] = 1 });
    void SaveLive(string venue, Action<JsonObject> change) { lock (_lock) { var l = Copy(LiveOf(venue)); change(l); l["rev"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); _live[venue] = l; Put("live", venue, l); } }
    /// <summary>What a kiosk needs now: closures in force (also planned ones), closed places, the notice, evacuation and the live list.</summary>
    JsonObject LiveView(string venue)
    {
        var l = LiveOf(venue); var now = DateTime.Now; var o = new JsonObject { ["closed"] = new JsonArray(), ["shut"] = l["shut"]?.DeepClone() ?? new JsonArray(), ["notice"] = l["notice"]?.DeepClone(), ["evac"] = l["evac"]?.DeepClone() };
        foreach (var x in l["closed"] as JsonArray ?? new())
        {
            if (x is not JsonObject c) continue; var from = S(c["from"]); var to = S(c["to"]);
            if ((from.Length > 0 && DateTime.TryParse(from, out var f) && f > now) || (to.Length > 0 && DateTime.TryParse(to, out var t) && t < now)) continue;
            ((JsonArray)o["closed"]!).Add((JsonNode?)JsonValue.Create(S(c["id"])));
        }
        var feeds = FeedDefs(venue);
        if (feeds.Count > 0) { var list = new JsonArray(); if (_pub.TryGetValue(venue, out var p) && JsonNode.Parse(p.Json)?["list"] is JsonArray own) foreach (var x in own) list.Add(x!.DeepClone()); foreach (var f in feeds) if (_feeds.TryGetValue(venue + "|" + S(f["id"]), out var r)) foreach (var x in r.Rows) list.Add(x!.DeepClone()); o["list"] = list; }
        return o;
    }
    string LiveEtag(JsonObject view) => Hash(view.ToJsonString(J))[..16];

    // ---------- feeds: live lists from other systems ----------
    List<JsonObject> FeedDefs(string venue) => (_venues.TryGetValue(venue, out var v) ? v["feeds"] as JsonArray : null)?.OfType<JsonObject>().Where(f => f["on"] is not JsonValue o || !o.TryGetValue<bool>(out var b) || b).ToList() ?? new();
    public async Task Tick(CancellationToken ct)
    {
        foreach (var (vid, v) in _venues.ToArray())
        {
            if (!_pub.ContainsKey(vid)) continue;
            foreach (var f in FeedDefs(vid))
            {
                var key = vid + "|" + S(f["id"]); var mins = Math.Clamp((int?)(f["mins"] as JsonValue)?.GetValue<double>() ?? 5, 1, 1440);
                if (_feeds.TryGetValue(key, out var old) && DateTime.UtcNow - old.At < TimeSpan.FromMinutes(old.Error != null ? 1 : mins)) continue;
                try { _feeds[key] = (DateTime.UtcNow, await Read(v, f, ct), null); }
                catch (Exception e) { _feeds[key] = (DateTime.UtcNow, old.Rows ?? new(), e.Message); }   // the last good list stays on the screens
            }
        }
    }
    static JsonNode? At(JsonNode? n, string path) { foreach (var p in path.Split('.', StringSplitOptions.RemoveEmptyEntries)) { if (n is JsonArray a && int.TryParse(p, out var i)) n = i >= 0 && i < a.Count ? a[i] : null; else n = (n as JsonObject)?[p]; } return n; }
    static string Text(JsonNode? n) => n switch { null => "", JsonValue v when v.TryGetValue<string>(out var s) => s, _ => n.ToJsonString(J) };
    async Task<JsonArray> Read(JsonObject venue, JsonObject f, CancellationToken ct)
    {
        var rows = new JsonArray(); var places = (venue["places"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
        string? Place(string v)
        {
            v = Norm(v); if (v.Length == 0) return null;
            string[] Names(JsonObject p) => (p["name"] as JsonObject)?.Select(x => Norm(S(x.Value))).Where(x => x.Length > 0).ToArray() ?? Array.Empty<string>();
            var hit = places.FirstOrDefault(p => Norm(S(p["id"])) == v || Norm(S(p["ref"])) == v) ?? places.FirstOrDefault(p => Names(p).Contains(v)) ?? places.FirstOrDefault(p => Names(p).Any(n => (" " + n + " ").Contains(" " + v + " ") || (" " + v + " ").Contains(" " + n + " ")));
            return hit == null ? null : S(hit["id"]);
        }
        if (S(f["kind"]) == "book")
        {
            foreach (var s in _store.Spaces) if (_spaces.Of(s.Id) is { } b) foreach (var m in b.Meetings.Where(m => m.End > DateTime.UtcNow && m.Start.ToLocalTime().Date == DateTime.Now.Date))
                        rows.Add(new JsonObject { ["at"] = m.Start.ToString("o"), ["when"] = $"{m.Start.ToLocalTime():HH:mm}–{m.End.ToLocalTime():HH:mm}", ["to"] = m.End.ToString("o"), ["place"] = Place(s.Name), ["text"] = new JsonObject { ["en"] = m.Private ? s.Name : b.Title(m) } });
            return new JsonArray(rows.OrderBy(x => S(x!["at"])).Take(60).Select(x => x!.DeepClone()).ToArray());
        }
        var url = SignageFeeds.SheetUrl(S(f["url"], 2000));
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) throw new Exception("e_url");
        using var q = new HttpRequestMessage(HttpMethod.Get, u);
        if (S(f["header"], 200) is { Length: > 0 } h && Secrets.Unprotect(S(f["secret"], 4000)) is { Length: > 0 } sv) q.Headers.TryAddWithoutValidation(h, sv);
        using var r = await Http.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, ct); if (!r.IsSuccessStatusCode) throw new Exception("HTTP " + (int)r.StatusCode);
        if (r.Content.Headers.ContentLength > 3_000_000) throw new Exception("e_big");
        await using var st = await r.Content.ReadAsStreamAsync(ct); var buf = new MemoryStream(); var tmp = new byte[65536]; int n; while ((n = await st.ReadAsync(tmp, ct)) > 0) { buf.Write(tmp, 0, n); if (buf.Length > 3_000_000) throw new Exception("e_big"); }
        var text = Encoding.UTF8.GetString(buf.ToArray()).TrimStart('\ufeff'); var map = f["map"] as JsonObject ?? new();
        string M(string k, string d) => S(map[k]) is { Length: > 0 } x ? x : d;
        IEnumerable<Func<string, string>> items;
        if (text.TrimStart().StartsWith('[') || text.TrimStart().StartsWith('{')) { var root = At(JsonNode.Parse(text), S(f["path"])); items = (root as JsonArray ?? throw new Exception("e_path")).Select(x => (Func<string, string>)(k => Text(At(x, k)))).ToList(); }
        else { var csv = SignageFeeds.Csv(text).Select(x => x.ToList()).ToList(); if (csv.Count == 0) return rows; var head = csv[0].Select(x => x.Trim().ToLowerInvariant()).ToList(); items = csv.Skip(1).Select(x => (Func<string, string>)(k => { var i = head.IndexOf(k.Trim().ToLowerInvariant()); return i >= 0 && i < x.Count ? x[i] : ""; })).ToList(); }
        foreach (var g in items.Take(200))
        {
            var name = new JsonObject(); foreach (var (k, col) in new[] { ("en", M("text", "text")), ("ar", M("ar", "text_ar")), ("zh", M("zh", "text_zh")) }) { var t = Regex.Replace(g(col), "<[^>]+>", "").Trim(); if (t.Length > 0) name[k] = t.Length > 160 ? t[..160] : t; }
            if (name.Count == 0) continue; var w = g(M("when", "when")).Trim(); if (w.Length > 10 && DateTime.TryParse(w, out var dt)) w = dt.ToString(dt.Date == DateTime.Now.Date ? "HH:mm" : "d MMM HH:mm");
            rows.Add(new JsonObject { ["when"] = w.Length > 40 ? w[..40] : w, ["place"] = Place(g(M("place", "place"))), ["text"] = name }); if (rows.Count >= 60) break;
        }
        return rows;
    }

    // ---------- venues ----------
    /// <summary>A venue as it goes to screens: the addresses and secrets of its live lists stay here.</summary>
    static JsonObject Public(JsonObject v) { var o = Copy(v); foreach (var k in new[] { "feeds", "rev", "updated", "by", "token", "phone" }) o.Remove(k); if (o["floors"] is JsonArray fl) foreach (var f in fl.OfType<JsonObject>()) f.Remove("plan"); return o; }
    JsonObject Masked(JsonObject v) { var o = Copy(v); if (o["feeds"] is JsonArray a) foreach (var f in a.OfType<JsonObject>()) { f["hasSecret"] = S(f["secret"], 4000).Length > 0; f.Remove("secret"); if (_feeds.TryGetValue(S(v["id"]) + "|" + S(f["id"]), out var r)) { f["state"] = r.Error ?? "ok"; f["rows"] = r.Rows.Count; f["at"] = r.At.ToString("o"); } } return o; }
    JsonObject Head(JsonObject v)
    {
        var id = S(v["id"]); _pub.TryGetValue(id, out var p); var l = LiveOf(id); var evac = l["evac"] is JsonValue ev && ev.TryGetValue<bool>(out var eb) ? eb : l["evac"] is JsonArray;
        return new JsonObject { ["id"] = id, ["name"] = v["name"]?.DeepClone(), ["icon"] = v["icon"]?.DeepClone(), ["type"] = v["type"]?.DeepClone(), ["rev"] = v["rev"]?.DeepClone(), ["updated"] = v["updated"]?.DeepClone(), ["by"] = v["by"]?.DeepClone(), ["published"] = p.N, ["pubRev"] = p.N > 0 ? l["pubRev"]?.DeepClone() : null,
            ["floors"] = (v["floors"] as JsonArray)?.Count ?? 0, ["places"] = (v["places"] as JsonArray)?.Count ?? 0, ["kiosks"] = _kiosks.Values.Count(k => S(k["venue"]) == id), ["evac"] = evac, ["phone"] = v["phone"]?.DeepClone(), ["token"] = v["token"]?.DeepClone() };
    }
    static bool Valid(JsonObject v) => v["floors"] is JsonArray f && f.Count <= 60 && f.All(x => x is JsonObject) && (v["places"] is null || v["places"] is JsonArray { Count: <= 20000 });
    JsonObject KioskView(JsonObject k) { var o = Copy(k); o.Remove("hash"); o["online"] = DateTime.TryParse(S(k["seen"]), null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && DateTime.UtcNow - t < TimeSpan.FromSeconds(45); o["marked"] = Marked(S(k["id"])); return o; }
    JsonObject? ByKey(HttpContext c) { var k = c.Request.Headers["X-Way-Key"].ToString(); if (k.Length < 20) return null; var h = Encoding.ASCII.GetBytes(Hash(k)); return _kiosks.Values.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(S(x["hash"])), h)); }
    bool Limit(string key, int max, int secs) { var now = DateTime.UtcNow; if (_rate.Count > 5000) foreach (var x in _rate.Where(x => now - x.Value.From > TimeSpan.FromMinutes(10)).ToArray()) _rate.TryRemove(x.Key, out _); var r = _rate.AddOrUpdate(key, (now, 1), (_, o) => now - o.From > TimeSpan.FromSeconds(secs) ? (now, 1) : (o.From, o.N + 1)); return r.N > max; }
    string Base(HttpContext c) => S(_live.TryGetValue("_settings", out var s) ? s["address"] : null) is { Length: > 0 } a ? a.TrimEnd('/') : $"{c.Request.Scheme}://{c.Request.Host.Value}";
    JsonObject Bundle(HttpContext c, string venue, JsonObject? kiosk)
    {
        _pub.TryGetValue(venue, out var p); _venues.TryGetValue(venue, out var v); var l = Lic(); var live = LiveView(venue);
        var o = new JsonObject { ["v"] = p.N, ["venue"] = p.N > 0 ? JsonNode.Parse(p.Json) : null, ["live"] = live, ["le"] = LiveEtag(live),
            ["opts"] = new JsonObject { ["flat"] = l.Flat, ["mark"] = kiosk != null ? Marked(S(kiosk["id"])) : !l.On, ["phone"] = (v?["phone"] as JsonValue)?.TryGetValue<bool>(out var ph) == true && ph && S(v["token"]).Length > 0 ? $"{Base(c)}/way/m/{S(v["token"])}" : null, ["ask"] = kiosk != null && _lic.Ai().Allowed && _ai.WriterReady } };
        if (kiosk != null) o["kiosk"] = new JsonObject { ["id"] = S(kiosk["id"]), ["name"] = S(kiosk["name"]), ["at"] = S(kiosk["at"]), ["cfg"] = kiosk["cfg"]?.DeepClone() };
        return o;
    }
    static readonly HashSet<string> EvTypes = new() { "touch", "place", "route", "search", "lang", "tour", "open" };
    void Count(string venue, string kiosk, JsonArray? ev)
    {
        if (ev == null || ev.Count == 0) return;
        using var c = Open(); using var tx = c.BeginTransaction();
        foreach (var e in ev.OfType<JsonObject>().Take(200))
        {
            var t = S(e["t"], 12); if (!EvTypes.Contains(t)) continue; var k = S(e["k"], 60); if (t == "search") k = k.ToLowerInvariant();
            var at = DateTime.TryParse(S(e["at"]), null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) && d > DateTime.UtcNow.AddDays(-14) && d < DateTime.UtcNow.AddMinutes(10) ? d.ToLocalTime() : DateTime.Now;
            void Add(string ty, string key) { using var m = c.CreateCommand(); m.Transaction = tx; m.CommandText = "INSERT INTO stats(day,venue,kiosk,type,k,n) VALUES($d,$v,$q,$t,$k,1) ON CONFLICT(day,venue,kiosk,type,k) DO UPDATE SET n=n+1"; foreach (var (a, b) in new[] { ("$d", at.ToString("yyyy-MM-dd")), ("$v", venue), ("$q", kiosk), ("$t", ty), ("$k", key) }) m.Parameters.AddWithValue(a, b); m.ExecuteNonQuery(); }
            Add(t, k); if (t == "touch" || t == "open") { Add("hour", at.ToString("HH")); if (S(e["l"], 5) is { Length: > 0 } l) Add("vlang", l); }
            if (e["ok"] is JsonValue ok && ok.TryGetValue<bool>(out var ob) && !ob) Add(t == "search" ? "nores" : "noway", k); if (t == "route" && e["free"] is JsonValue fr && fr.TryGetValue<bool>(out var fb) && fb) Add("free", k);
        }
        tx.Commit();
    }

    // ---------- backup ----------
    public JsonObject Export()
    {
        var o = new JsonObject { ["v"] = 1 }; foreach (var (n, d) in new[] { ("venues", _venues), ("kiosks", _kiosks), ("live", _live) }) o[n] = new JsonArray(d.Values.Select(x => (JsonNode)Copy(x)).ToArray());
        ((JsonArray)o["live"]!).Clear(); foreach (var (k, v) in _live) { var x = Copy(v); x["_id"] = k; ((JsonArray)o["live"]!).Add(x); }
        o["published"] = new JsonArray(_pub.Select(p => (JsonNode)new JsonObject { ["venue"] = p.Key, ["n"] = p.Value.N, ["json"] = JsonNode.Parse(p.Value.Json) }).ToArray());
        long sum = 0; var fs = new JsonObject(); foreach (var f in new DirectoryInfo(_files).GetFiles().OrderBy(f => f.Length)) { sum += f.Length; if (sum > 60_000_000) break; fs[f.Name] = Convert.ToBase64String(File.ReadAllBytes(f.FullName)); }
        o["files"] = fs; return o;
    }
    public void Import(JsonObject o)
    {
        lock (_lock)
        {
            using var c = Open(); using (var tx = c.BeginTransaction())
            {
                void X(string q, params (string, object?)[] a) { using var m = c.CreateCommand(); m.Transaction = tx; m.CommandText = q; foreach (var (k, v) in a) m.Parameters.AddWithValue(k, v ?? DBNull.Value); m.ExecuteNonQuery(); }
                X("DELETE FROM docs"); X("DELETE FROM versions");
                foreach (var (n, kind) in new[] { ("venues", "venue"), ("kiosks", "kiosk"), ("live", "live") }) foreach (var x in (o[n] as JsonArray ?? new()).OfType<JsonObject>()) { var id = S(x[kind == "live" ? "_id" : "id"]); x.Remove("_id"); if (id.Length > 0) X("INSERT OR REPLACE INTO docs(kind,id,json) VALUES($k,$i,$j)", ("$k", kind), ("$i", id), ("$j", x.ToJsonString(J))); }
                foreach (var x in (o["published"] as JsonArray ?? new()).OfType<JsonObject>()) if (x["json"] != null) X("INSERT OR REPLACE INTO versions(venue,n,at,by,note,json) VALUES($v,$n,$a,'','',$j)", ("$v", S(x["venue"])), ("$n", (int?)x["n"] ?? 1), ("$a", DateTime.UtcNow.ToString("o")), ("$j", x["json"]!.ToJsonString(J)));
                tx.Commit();
            }
            foreach (var (n, b) in o["files"] as JsonObject ?? new()) if (FileName.IsMatch(n)) try { File.WriteAllBytes(Path.Combine(_files, n), Convert.FromBase64String(S(b, int.MaxValue))); } catch (FormatException) { }
            Load(c);
        }
    }
    static readonly Regex FileName = new(@"^[a-f0-9]{24}\.(png|jpg|webp)$");
    static string? Kind(byte[] b) => b.Length > 12 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4e && b[3] == 0x47 ? "png" : b.Length > 12 && b[0] == 0xff && b[1] == 0xd8 && b[2] == 0xff ? "jpg" : b.Length > 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 ? "webp" : null;

    // ---------- the calls ----------
    public void Map(WebApplication app, string consoleDir, Func<HttpContext, Actor?> who)
    {
        IResult Err(string code, int s = 400) => Results.Json(new { error = code }, statusCode: s);
        IResult No(Actor? a) => a == null ? Err("e_signin", 401) : Err("e_role", 403);
        IResult Js(JsonNode n) => Results.Text(n.ToJsonString(J), "application/json", Encoding.UTF8);
        IResult Page(HttpContext c, string f) { c.Response.Headers.CacheControl = "no-cache"; return Results.File(Path.Combine(consoleDir, "way", f), "text/html; charset=utf-8"); }
        string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "?";
        string By(Actor a) => a.Name;
        app.MapGet("/way", (HttpContext c) => Page(c, "index.html"));
        app.MapGet("/way/kiosk", (HttpContext c) => Page(c, "kiosk.html"));
        app.MapGet("/way/m/{token}", (HttpContext c, string token) => { c.Response.Headers["Referrer-Policy"] = "no-referrer"; return Page(c, "kiosk.html"); });
        app.MapGet("/way/files/{name}", (HttpContext c, string name) => { var f = Path.Combine(_files, name); if (!FileName.IsMatch(name) || !File.Exists(f)) return Results.NotFound(); c.Response.Headers.CacheControl = "public, max-age=31536000, immutable"; return Results.File(f, name.EndsWith("png") ? "image/png" : name.EndsWith("jpg") ? "image/jpeg" : "image/webp"); });

        app.MapGet("/api/way", (HttpContext c) =>
        {
            var a = who(c); if (a == null || a.IsPanel) return No(a); var l = Lic();
            return Js(new JsonObject { ["me"] = new JsonObject { ["name"] = a.Name, ["level"] = a.Level }, ["venues"] = new JsonArray(_venues.Values.OrderBy(v => En(v["name"])).Select(v => (JsonNode)Head(v)).ToArray()), ["kiosks"] = new JsonArray(_kiosks.Values.OrderBy(k => S(k["name"])).Select(k => (JsonNode)KioskView(k)).ToArray()),
                ["licence"] = new JsonObject { ["state"] = l.State, ["allowed"] = l.Allowed == int.MaxValue ? null : l.Allowed, ["flat"] = l.Flat, ["days"] = _lic.ProductState(Id).DaysLeft }, ["address"] = S(_live.TryGetValue("_settings", out var s) ? s["address"] : null), ["base"] = Base(c), ["book"] = _store.Spaces.Count, ["ai"] = _lic.Ai().Allowed && _ai.WriterReady });
        });
        app.MapPut("/api/way/settings", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return No(a); var x = S(b["address"], 300).TrimEnd('/'); if (x.Length > 0 && !Regex.IsMatch(x, @"^https?://[^\s""'<>?#]+$")) return Err("e_url");
            var o = new JsonObject { ["address"] = x }; _live["_settings"] = o; Put("live", "_settings", o); _store.Log(a, "Way Pro", "Changed the address of the phone map"); return Results.Ok(new { ok = true });
        });
        app.MapPost("/api/way/venues", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (b["venue"] is not JsonObject v || !Valid(v)) return Err("e_venue"); if (_venues.Count >= 500) return Err("e_many");
            v = Copy(v); var id = Store.NewId("way"); v["id"] = id; v["rev"] = 1; v["updated"] = DateTime.UtcNow.ToString("o"); v["by"] = By(a); v["token"] = Store.NewKey()[..16].Replace('_', 'x').Replace('-', 'y'); if (a.Level < 3) v.Remove("feeds"); foreach (var f in (v["feeds"] as JsonArray ?? new()).OfType<JsonObject>()) f.Remove("secret");
            _venues[id] = v; Put("venue", id, v); _store.Log(a, "Way Pro", $"Created venue {En(v["name"])}"); return Js(Masked(v));
        });
        app.MapGet("/api/way/venues/{id}", (HttpContext c, string id) => { var a = who(c); if (a == null || a.IsPanel) return No(a); return _venues.TryGetValue(id, out var v) ? Js(new JsonObject { ["venue"] = Masked(v), ["live"] = Copy(LiveOf(id)), ["published"] = _pub.TryGetValue(id, out var p) ? p.N : 0 }) : Err("e_gone", 404); });
        app.MapPut("/api/way/venues/{id}", (HttpContext c, string id, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (!Valid(b)) return Err("e_venue");
            lock (_lock)
            {
                if (!_venues.TryGetValue(id, out var old)) return Err("e_gone", 404);
                // Two people editing: the second save is told, and nothing is overwritten unseen.
                if ((int?)b["rev"] != (int?)old["rev"] && c.Request.Query["force"] != "1") return Results.Json(new { error = "e_changed", by = S(old["by"]), rev = (int?)old["rev"] }, statusCode: 409);
                var v = Copy(b); v["id"] = id; v["rev"] = ((int?)old["rev"] ?? 0) + 1; v["updated"] = DateTime.UtcNow.ToString("o"); v["by"] = By(a); v["token"] = old["token"]?.DeepClone();
                if (a.Level < 3) { if (old["feeds"] != null) v["feeds"] = old["feeds"]!.DeepClone(); else v.Remove("feeds"); }   // addresses this server reads from are an administrator's to set
                else
                foreach (var f in (v["feeds"] as JsonArray ?? new()).OfType<JsonObject>())
                {
                    var was = (old["feeds"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => S(x["id"]) == S(f["id"])); var ns = S(f["secret"], 4000);
                    // A stored secret is only ever sent to the address it was entered for.
                    f["secret"] = ns.Length > 0 ? Secrets.Protect(ns) : was != null && S(was["url"], 2000) == S(f["url"], 2000) ? S(was["secret"], 4000) : ""; foreach (var k in new[] { "hasSecret", "state", "rows", "at" }) f.Remove(k);
                    if (was != null && was.ToJsonString() != f.ToJsonString()) _feeds.TryRemove(id + "|" + S(f["id"]), out _);
                }
                _venues[id] = v; Put("venue", id, v); return Results.Ok(new { rev = (int)v["rev"]! });
            }
        });
        app.MapDelete("/api/way/venues/{id}", (HttpContext c, string id) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return No(a); if (!_venues.TryRemove(id, out var v)) return Err("e_gone", 404);
            using (var q = Open()) { Sql(q, "DELETE FROM versions WHERE venue=$v", ("$v", id)); Sql(q, "DELETE FROM stats WHERE venue=$v", ("$v", id)); } Del("venue", id); Del("live", id); _pub.TryRemove(id, out _); _live.TryRemove(id, out _);
            foreach (var k0 in _kiosks.Values.Where(k => S(k["venue"]) == id).ToList()) { var k = Copy(k0); k["venue"] = ""; _kiosks[S(k["id"])] = k; Put("kiosk", S(k["id"]), k); }
            _store.Log(a, "Way Pro", $"Deleted venue {En(v["name"])}"); return Results.Ok(new { ok = true });
        });
        app.MapPost("/api/way/venues/{id}/token", (HttpContext c, string id) => { var a = who(c); if (a is not { Level: >= 3 }) return No(a); lock (_lock) { if (!_venues.TryGetValue(id, out var v)) return Err("e_gone", 404); v = Copy(v); v["token"] = Store.NewKey()[..16].Replace('_', 'x').Replace('-', 'y'); v["rev"] = ((int?)v["rev"] ?? 0) + 1; _venues[id] = v; Put("venue", id, v); _store.Log(a, "Way Pro", $"Made a new phone map address for {En(v["name"])}"); return Results.Ok(new { token = S(v["token"]), rev = (int)v["rev"]! }); } });

        void Publish(string id, JsonObject v, Actor a, string note) { lock (_lock) { var n = (_pub.TryGetValue(id, out var p) ? p.N : 0) + 1; var json = Public(v).ToJsonString(J); using var q = Open(); Sql(q, "INSERT INTO versions(venue,n,at,by,note,json) VALUES($v,$n,$a,$b,$o,$j)", ("$v", id), ("$n", n), ("$a", DateTime.UtcNow.ToString("o")), ("$b", By(a)), ("$o", note), ("$j", json)); Sql(q, "DELETE FROM versions WHERE venue=$v AND n<=$n", ("$v", id), ("$n", n - 30)); _pub[id] = (n, json); } SaveLive(id, l => l["pubRev"] = v["rev"]?.DeepClone()); }
        app.MapPost("/api/way/venues/{id}/publish", (HttpContext c, string id, JsonObject b) => { var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (!_venues.TryGetValue(id, out var v)) return Err("e_gone", 404); Publish(id, v, a, S(b["note"], 200)); _store.Log(a, "Way Pro", $"Published {En(v["name"])}, version {_pub[id].N}"); return Results.Ok(new { n = _pub[id].N }); });
        app.MapGet("/api/way/venues/{id}/versions", (HttpContext c, string id) => { var a = who(c); if (a == null || a.IsPanel) return No(a); using var q = Open(); using var m = q.CreateCommand(); m.CommandText = "SELECT n,at,by,note FROM versions WHERE venue=$v ORDER BY n DESC"; m.Parameters.AddWithValue("$v", id); using var r = m.ExecuteReader(); var l = new List<object>(); while (r.Read()) l.Add(new { n = r.GetInt32(0), at = r.GetString(1), by = r.GetString(2), note = r.GetString(3) }); return Results.Ok(l); });
        // An earlier version comes back as a new one, so going back can be undone too. The draft takes it over; floor plan pictures and live lists stay.
        app.MapPost("/api/way/venues/{id}/versions/{n:int}/restore", (HttpContext c, string id, int n) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (!_venues.TryGetValue(id, out var cur)) return Err("e_gone", 404); string? j; using (var q = Open()) { using var m = q.CreateCommand(); m.CommandText = "SELECT json FROM versions WHERE venue=$v AND n=$n"; m.Parameters.AddWithValue("$v", id); m.Parameters.AddWithValue("$n", n); j = m.ExecuteScalar() as string; }
            if (j == null) return Err("e_gone", 404); JsonObject v; lock (_lock) { v = (JsonObject)JsonNode.Parse(j)!; foreach (var k in new[] { "feeds", "token", "phone" }) if (cur[k] != null) v[k] = cur[k]!.DeepClone(); foreach (var f in (v["floors"] as JsonArray ?? new()).OfType<JsonObject>()) if ((cur["floors"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => S(x["id"]) == S(f["id"]))?["plan"] is { } pl) f["plan"] = pl.DeepClone(); v["rev"] = ((int?)cur["rev"] ?? 0) + 1; v["updated"] = DateTime.UtcNow.ToString("o"); v["by"] = By(a); _venues[id] = v; Put("venue", id, v); }
            Publish(id, v, a, $"↩ {n}"); _store.Log(a, "Way Pro", $"Put back version {n} of {En(v["name"])}"); return Results.Ok(new { n = _pub[id].N, rev = (int)v["rev"]! });
        });

        // Closures, closed places and a notice reach the kiosks within seconds, without publishing. An operator may do it.
        app.MapPost("/api/way/venues/{id}/live", (HttpContext c, string id, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 1 }) return No(a); if (!_venues.TryGetValue(id, out var v)) return Err("e_gone", 404);
            SaveLive(id, l => { foreach (var k in new[] { "closed", "shut" }) if (b[k] is JsonArray x && x.Count <= 2000) l[k] = x.DeepClone(); if (b.ContainsKey("notice")) l["notice"] = b["notice"] is JsonObject n ? new JsonObject(n.Select(x => KeyValuePair.Create<string, JsonNode?>(x.Key, S(x.Value, 300)))) : null; });
            _store.Log(a, "Way Pro", $"Changed closures or the notice of {En(v["name"])}"); return Js(Copy(LiveOf(id)));
        });
        // Evacuation: the kiosks show the way to the nearest exit. Also as one call for a fire panel: /api/way/evac/<venue>/on?key=<API key>
        // It works with an ended licence too (safety first).
        IResult Evac(Actor? a, string id, JsonNode? on)
        {
            if (a is not { Level: >= 1 }) return No(a); var ids = id == "all" ? _venues.Keys.ToList() : _venues.ContainsKey(id) ? new List<string> { id } : null; if (ids == null) return Err("e_gone", 404);
            foreach (var x in ids) SaveLive(x, l => l["evac"] = on?.DeepClone());
            var start = on is JsonArray || on is JsonValue v && v.TryGetValue<bool>(out var b) && b; foreach (var x in ids) _store.Log(a, "Way Pro", start ? $"Evacuation started on the kiosks of {En(_venues[x]["name"])}" : $"Evacuation ended on the kiosks of {En(_venues[x]["name"])}", start ? "Warning" : "OK"); return Results.Ok(new { ok = true, on = start, venues = ids.Count });
        }
        app.MapPost("/api/way/evac", (HttpContext c, JsonObject b) => Evac(who(c), S(b["venue"]), b["kiosks"] is JsonArray { Count: > 0 } k && (bool?)b["on"] == true ? k : JsonValue.Create((bool?)b["on"] == true)));
        app.MapMethods("/api/way/evac/{venue}/{state}", new[] { "GET", "POST" }, (HttpContext c, string venue, string state) =>
        {
            // A signed-in browser cannot be made to do this by a link: a GET needs the API key itself.
            var key = c.Request.Query["key"].ToString(); Actor? a = key.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(_store.Settings.ApiKey)) ? new Actor("api", "API client", Roles.Api) : HttpMethods.IsPost(c.Request.Method) ? who(c) : null;
            if (a == null && Limit("evac|" + Ip(c), 20, 60)) return Err("e_wait", 429); return state is "on" or "off" ? Evac(a, venue, JsonValue.Create(state == "on")) : Err("e_state");
        });

        // ---- pairing ----
        app.MapPost("/api/way/pair", (HttpContext c) =>
        {
            foreach (var x in _codes.Where(x => DateTime.UtcNow - x.Value.At > TimeSpan.FromMinutes(20)).ToArray()) _codes.TryRemove(x.Key, out _);
            if (_codes.Count > 300 || Limit("pair|" + Ip(c), 30, 600)) return Err("e_wait", 429); string code; do code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); while (_codes.ContainsKey(code)); var secret = Store.NewKey(); _codes[code] = (Hash(secret), DateTime.UtcNow, null); return Results.Ok(new { code, secret, mins = 15 });
        });
        app.MapPost("/api/way/pair/check", (HttpContext c, JsonObject b) => { var code = S(b["code"]); if (!_codes.TryGetValue(code, out var x) || x.Secret != Hash(S(b["secret"]))) return Err("e_gone", 404); if (x.Key == null) return Results.Ok(new { waiting = true }); _codes.TryRemove(code, out _); return Results.Ok(new { key = x.Key }); });
        app.MapPost("/api/way/kiosks", (HttpContext c, JsonObject b) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (Limit("code|" + a.Id, 12, 60)) return Err("e_wait", 429); var code = Regex.Replace(S(b["code"]), @"\D", "");
            if (!_codes.TryGetValue(code, out var x) || x.Key != null || DateTime.UtcNow - x.At > TimeSpan.FromMinutes(15)) return Err("e_code"); if (!_venues.ContainsKey(S(b["venue"]))) return Err("e_gone", 404);
            var key = Store.NewKey() + Store.NewKey(); var k = new JsonObject { ["id"] = Store.NewId("wk"), ["name"] = S(b["name"], 80) is { Length: > 0 } nm ? nm : "Kiosk", ["venue"] = S(b["venue"]), ["at"] = S(b["at"]), ["hash"] = Hash(key), ["created"] = DateTime.UtcNow.ToString("o") };
            _kiosks[S(k["id"])] = k; Put("kiosk", S(k["id"]), k); _codes[code] = (x.Secret, x.At, key); _store.Log(a, "Way Pro", $"Paired kiosk {S(k["name"])}"); return Js(KioskView(k));
        });
        app.MapPut("/api/way/kiosks/{id}", (HttpContext c, string id, JsonObject b) => { var a = who(c); if (a is not { Level: >= 2 }) return No(a); lock (_lock) { if (!_kiosks.TryGetValue(id, out var o)) return Err("e_gone", 404); var k = Copy(o); foreach (var f in new[] { "name", "venue", "at" }) if (b[f] != null) k[f] = S(b[f], 80); if (b["cfg"] is JsonObject g) k["cfg"] = g.DeepClone(); if (b["reload"] != null) k["reload"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); _kiosks[id] = k; Put("kiosk", id, k); return Js(KioskView(k)); } });
        app.MapDelete("/api/way/kiosks/{id}", (HttpContext c, string id) => { var a = who(c); if (a is not { Level: >= 2 }) return No(a); if (!_kiosks.TryRemove(id, out var k)) return Err("e_gone", 404); Del("kiosk", id); _store.Log(a, "Way Pro", $"Removed kiosk {S(k["name"])}"); return Results.Ok(new { ok = true }); });

        // ---- kiosks and phones ----
        app.MapGet("/api/way/k/bundle", (HttpContext c) => { var k = ByKey(c); if (k == null) return Err("e_unpaired", 401); c.Response.Headers.CacheControl = "no-store"; return Js(Bundle(c, S(k["venue"]), k)); });
        app.MapPost("/api/way/k/beat", (HttpContext c, JsonObject b) =>
        {
            var k = ByKey(c); if (k == null) return Err("e_unpaired", 401); var vid = S(k["venue"]); var first = DateTime.UtcNow - (DateTime.TryParse(S(k["seen"]), null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t : DateTime.MinValue) > TimeSpan.FromSeconds(60);
            lock (_lock) { k = Copy(k); k["seen"] = DateTime.UtcNow.ToString("o"); k["v"] = (b["v"] as JsonValue)?.TryGetValue<int>(out var bv) == true ? bv : 0; k["size"] = S(b["size"], 20); k["ip"] = Ip(c); if (first) k["ua"] = S(b["ua"], 200); if (_kiosks.ContainsKey(S(k["id"]))) { _kiosks[S(k["id"])] = k; if (first) Put("kiosk", S(k["id"]), k); } }
            Count(vid, S(k["id"]), b["ev"] as JsonArray); var live = LiveView(vid); var le = LiveEtag(live); _pub.TryGetValue(vid, out var p); var l = Lic();
            var o = new JsonObject { ["v"] = p.N, ["venue"] = vid, ["at"] = S(k["at"]), ["le"] = le, ["reload"] = k["reload"]?.DeepClone(), ["mark"] = Marked(S(k["id"])), ["flat"] = l.Flat }; if (S(b["le"]) != le) o["live"] = live; return Js(o);
        });
        app.MapPost("/api/way/k/ask", async (HttpContext c, JsonObject b) =>
        {
            var k = ByKey(c); if (k == null) return Err("e_unpaired", 401); var q = S(b["q"], 160); if (q.Length < 3 || !_lic.Ai().Allowed || !_ai.WriterReady || Limit("ask|" + S(k["id"]), 12, 60) || !_pub.TryGetValue(S(k["venue"]), out var p)) return Results.Ok(new { id = (string?)null });
            var key = S(k["venue"]) + p.N + "|" + q.ToLowerInvariant(); if (_asked.TryGetValue(key, out var hit)) return Results.Ok(new { id = hit }); var pl = (JsonNode.Parse(p.Json)?["places"] as JsonArray)?.OfType<JsonObject>().Take(250).ToList() ?? new();
            try { var r = await _ai.Write("You are a wayfinding kiosk. The visitor says what they need, in any language. Choose the ONE place from the list that helps best, or none. Answer with its id only, or the word none. Places:\n" + string.Join("\n", pl.Select(x => $"{S(x["id"])}: {En(x["name"])} {S(x["kw"], 80)}")), q, 20, c.RequestAborted); var id = pl.Select(x => S(x["id"])).FirstOrDefault(x => Regex.IsMatch(r, $@"(^|[^\w-]){Regex.Escape(x)}($|[^\w-])")); if (_asked.Count > 2000) _asked.Clear(); _asked[key] = id; return Results.Ok(new { id }); } catch (Exception) { return Results.Ok(new { id = (string?)null }); }
        });
        string? ByToken(string token) => token.Length < 12 ? null : _venues.Values.FirstOrDefault(v => S(v["token"]) == token && v["phone"] is JsonValue x && x.TryGetValue<bool>(out var on) && on) is { } hit ? S(hit["id"]) : null;
        // A whole building's phones can share one address (the guest Wi-Fi), so only wrong addresses are counted tightly.
        string? Phone(HttpContext c, string token, out bool many) { var id = ByToken(token); many = id == null ? Limit("p0|" + Ip(c), 60, 60) : Limit("p|" + Ip(c), 12000, 60); return id; }
        app.MapGet("/api/way/p/{token}/bundle", (HttpContext c, string token) => { var id = Phone(c, token, out var many); if (many) return Err("e_wait", 429); if (id == null || !_pub.ContainsKey(id)) return Err("e_gone", 404); c.Response.Headers.CacheControl = "no-cache"; return Js(Bundle(c, id, null)); });
        app.MapGet("/api/way/p/{token}/live", (HttpContext c, string token) => { var id = Phone(c, token, out var many); if (many) return Err("e_wait", 429); if (id == null) return Err("e_gone", 404); var l = LiveView(id); _pub.TryGetValue(id, out var p); return Js(new JsonObject { ["v"] = p.N, ["le"] = LiveEtag(l), ["live"] = l }); });
        app.MapPost("/api/way/p/{token}/ev", (HttpContext c, string token, JsonObject b) => { var id = Phone(c, token, out var many); if (many || Limit("pe|" + Ip(c), 3000, 60)) return Err("e_wait", 429); if (id == null) return Err("e_gone", 404); var ev = b["ev"] as JsonArray; if (ev is { Count: <= 40 }) Count(id, "phone", ev); return Results.Ok(new { ok = true }); });

        // ---- pictures, live lists, figures ----
        app.MapPost("/api/way/files", async (HttpContext c) =>
        {
            var a = who(c); if (a is not { Level: >= 2 }) return No(a); using var ms = new MemoryStream(); var buf = new byte[81920]; int n; while ((n = await c.Request.Body.ReadAsync(buf)) > 0) { ms.Write(buf, 0, n); if (ms.Length > 20_000_000) return Err("e_big"); }
            var d = ms.ToArray(); var k = Kind(d); if (k == null) return Err("e_picture"); var name = Convert.ToHexString(SHA256.HashData(d)).ToLowerInvariant()[..24] + "." + k; await File.WriteAllBytesAsync(Path.Combine(_files, name), d); return Results.Ok(new { url = "/way/files/" + name });
        });
        app.MapPost("/api/way/venues/{id}/feedtest", async (HttpContext c, string id, JsonObject f) =>
        {
            var a = who(c); if (a is not { Level: >= 3 }) return No(a); if (!_venues.TryGetValue(id, out var v)) return Err("e_gone", 404); var was = (v["feeds"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => S(x["id"]) == S(f["id"])); if (S(f["secret"], 4000).Length == 0 && was != null && S(was["url"], 2000) == S(f["url"], 2000)) f["secret"] = S(was["secret"], 4000);
            try { return Js(new JsonObject { ["rows"] = await Read(v, f, c.RequestAborted) }); } catch (Exception e) { return Results.Json(new { error = "e_feed", detail = e.Message }, statusCode: 400); }
        });
        List<(string Day, string Kiosk, string T, string K, int N)> Rows(string id, int days) { using var q = Open(); using var m = q.CreateCommand(); m.CommandText = "SELECT day,kiosk,type,k,n FROM stats WHERE venue=$v AND day>=$d ORDER BY day"; m.Parameters.AddWithValue("$v", id); m.Parameters.AddWithValue("$d", DateTime.Now.AddDays(1 - Math.Clamp(days, 1, 400)).ToString("yyyy-MM-dd")); using var r = m.ExecuteReader(); var l = new List<(string, string, string, string, int)>(); while (r.Read()) l.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4))); return l; }
        app.MapGet("/api/way/venues/{id}/stats", (HttpContext c, string id, int? days, string? kiosk) =>
        {
            var a = who(c); if (a == null || a.IsPanel) return No(a); var l = Rows(id, days ?? 30).Where(x => string.IsNullOrEmpty(kiosk) || x.Kiosk == kiosk).ToList(); object Top(string t, int n = 15) => l.Where(x => x.T == t && x.K.Length > 0).GroupBy(x => x.K).Select(g => new { k = g.Key, n = g.Sum(x => x.N) }).OrderByDescending(x => x.n).Take(n);
            return Results.Ok(new { visits = l.Where(x => x.T is "touch" or "open").Sum(x => x.N), routes = l.Where(x => x.T == "route").Sum(x => x.N), phone = l.Where(x => x.T == "open").Sum(x => x.N), free = l.Where(x => x.T == "free").Sum(x => x.N), days = l.Where(x => x.T is "touch" or "open").GroupBy(x => x.Day).Select(g => new { k = g.Key, n = g.Sum(x => x.N) }), hours = Top("hour", 24), langs = Top("vlang"), places = Top("route"), looked = Top("place"), searches = Top("search"), nores = Top("nores"), noway = Top("noway"), kiosks = l.Where(x => x.T is "touch" or "open").GroupBy(x => x.Kiosk).Select(g => new { k = g.Key, n = g.Sum(x => x.N) }).OrderByDescending(x => x.n) });
        });
        app.MapGet("/api/way/venues/{id}/stats.csv", (HttpContext c, string id, int? days) => { var a = who(c); if (a == null || a.IsPanel) return No(a); string Q(string s) => "\"" + (s.Length > 0 && "=+-@\t".Contains(s[0]) ? "'" : "") + s.Replace("\"", "\"\"") + "\""; return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("day,kiosk,type,item,count\r\n" + string.Concat(Rows(id, days ?? 90).Select(x => $"{x.Day},{Q(x.Kiosk)},{x.T},{Q(x.K)},{x.N}\r\n")))).ToArray(), "text/csv", "way-pro.csv"); });
    }
}
/// <summary>Reads the live lists of published venues while the server runs.</summary>
public class WayProTicker : BackgroundService
{
    readonly WayPro _w; public WayProTicker(WayPro w) { _w = w; }
    protected override async Task ExecuteAsync(CancellationToken ct) { while (!ct.IsCancellationRequested) { try { await _w.Tick(ct); } catch (OperationCanceledException) { } catch (Exception) { } try { await Task.Delay(10_000, ct); } catch (OperationCanceledException) { } } }
}
