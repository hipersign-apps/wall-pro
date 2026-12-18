using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace WallPro;

/// <summary>
/// 12 Dec 2026 (Sign Pro phase 2b): what widgets need from the internet, fetched by the controller (screens never reach
/// out themselves, and keep the last answer when the internet is down): weather (Open-Meteo, no key), news feeds (RSS or
/// Atom) and tables (CSV, including a Google Sheet shared by link). Only addresses that are in a widget can be fetched,
/// so this is not an open proxy.
/// </summary>
public class SignageFeeds
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    static SignageFeeds() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("HipersignSignPro/1.0"); }
    readonly Store _store;
    readonly ConcurrentDictionary<string, (DateTime at, object data)> _cache = new();
    public SignageFeeds(Store store) { _store = store; }
    static string Meteo => Environment.GetEnvironmentVariable("WALLPRO_OPENMETEO") ?? "https://api.open-meteo.com";
    static string Geo => Environment.GetEnvironmentVariable("WALLPRO_GEOCODE") ?? "https://geocoding-api.open-meteo.com";

    IEnumerable<DsWidget> Widgets() => _store.DsPlaylists.SelectMany(p => p.Items).Where(i => i.Kind == "widget" && i.Widget != null).Select(i => i.Widget!);

    /// <summary>A Google Sheet link as people copy it (…/edit#gid=0) becomes its CSV export address.</summary>
    public static string SheetUrl(string url)
    {
        var m = System.Text.RegularExpressions.Regex.Match(url, @"^https://docs\.google\.com/spreadsheets/d/([A-Za-z0-9_-]+)(?:/[^#?]*)?(?:[?#].*?gid=(\d+))?");
        if (!m.Success || url.Contains("/export?") || url.Contains("output=csv")) return url;
        return $"https://docs.google.com/spreadsheets/d/{m.Groups[1].Value}/export?format=csv" + (m.Groups[2].Success ? "&gid=" + m.Groups[2].Value : "");
    }

    async Task<object> Cached(string key, TimeSpan life, Func<Task<object>> get)
    {
        if (_cache.TryGetValue(key, out var c) && DateTime.UtcNow - c.at < life) return c.data;
        try { var d = await get(); _cache[key] = (DateTime.UtcNow, d); return d; }
        catch (Exception e)
        {
            // Keep showing the last answer when the internet is down; say how old it is.
            if (_cache.TryGetValue(key, out c)) return new { stale = true, since = c.at.ToString("o"), error = e.Message, data = c.data };
            throw;
        }
    }

    public async Task<object> Weather(double lat, double lon, bool forWidget = true)
    {
        lat = Math.Round(lat, 2); lon = Math.Round(lon, 2);
        if (forWidget && !Widgets().Any(w => w.Type is "weather" or "forecast" && Math.Abs(Math.Round(w.Lat, 2) - lat) < 0.006 && Math.Abs(Math.Round(w.Lon, 2) - lon) < 0.006)) throw new UnauthorizedAccessException("No weather widget for that place.");
        return await Cached($"w|{lat}|{lon}", TimeSpan.FromMinutes(15), async () =>
        {
            var u = $"{Meteo}/v1/forecast?latitude={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}&longitude={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                "&current=temperature_2m,relative_humidity_2m,weather_code,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=8";   // 18 Dec 2026: 8 days for the forecast widget (R2)
            var j = JsonNode.Parse(await Http.GetStringAsync(u))!;
            return new { current = j["current"], daily = j["daily"] };
        });
    }

    /// <summary>13 Dec 2026, smart content: the weather now where the screens are (Settings.DsPlace), for weather and
    /// temperature rules. The sky in a word from the WMO weather code.</summary>
    public async Task<object?> Facts()
    {
        var pl = _store.Settings.DsPlace; if (pl.Lat == 0 && pl.Lon == 0) return null;
        try
        {
            var w = System.Text.Json.JsonSerializer.SerializeToNode(await Weather(pl.Lat, pl.Lon, false))!;
            var cur = (w["data"] ?? w)["current"]; if (cur == null) return null;
            var code = (int?)cur["weather_code"] ?? 0; var t = (double?)cur["temperature_2m"];
            var sky = code switch { 0 or 1 => "clear", 2 or 3 => "cloudy", 45 or 48 => "fog", >= 51 and <= 67 or >= 80 and <= 82 => "rain", >= 71 and <= 77 or 85 or 86 => "snow", >= 95 => "storm", _ => "cloudy" };
            return new { place = pl.Name, code, sky, rain = sky is "rain" or "storm", tempC = t, stale = w["stale"] != null };
        }
        catch { return null; }
    }

    public async Task<object> Geocode(string q)
    {
        var u = $"{Geo}/v1/search?name={Uri.EscapeDataString(q)}&count=6&language=en&format=json";
        var j = JsonNode.Parse(await Http.GetStringAsync(u))!;
        return (j["results"] as JsonArray ?? new()).Select(r => new { name = (string?)r!["name"], region = (string?)r["admin1"], country = (string?)r["country"], lat = (double?)r["latitude"], lon = (double?)r["longitude"] }).ToList();
    }

    public async Task<object> Feed(string url)
    {
        // 16 Dec 2026 (R1): the ticker, people and menu widgets read feeds and sheets too.
        bool Uses(DsWidget w) => w.Url == url && (w.Type is "rss" or "sheet" or "menu" or "kpi" or "leaderboard" || (w.Type == "progress" && w.Mode == "sheet") || (w.Type == "ticker" && w.Mode is "rss" or "sheet") || (w.Type == "people" && w.Mode == "sheet"));
        // 18 Dec 2026 (R3): "show this when a cell of the sheet…" rules read sheets too.
        var rule = _store.DsPlaylists.SelectMany(p => p.Items).Select(i => i.When).Where(w => w != null).SelectMany(w => new[] { w! }.Concat(w!.Also ?? new())).Any(w => w.Kind == "sheet" && w.Url == url);
        if (!rule && !Widgets().Any(Uses)) throw new UnauthorizedAccessException("No widget uses that address.");
        var sheet = rule || Widgets().Any(w => Uses(w) && (w.Type is "sheet" or "menu" or "people" or "kpi" or "leaderboard" or "progress" || w.Mode == "sheet"));
        return await Cached("f|" + url, TimeSpan.FromMinutes(sheet ? 2 : 10), async () =>
        {
            using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            r.EnsureSuccessStatusCode();
            if (r.Content.Headers.ContentLength > 3_000_000) throw new Exception("The file is too big for a screen.");
            var text = await r.Content.ReadAsStringAsync(); if (text.Length > 3_000_000) text = text[..3_000_000];
            return sheet ? new { rows = Csv(text).Take(200).Select(x => x.Take(12).ToList()).ToList() } : Rss(text);
        });
    }

    // ---------- 18 Dec 2026 (R2) ----------
    static string AirApi => Environment.GetEnvironmentVariable("WALLPRO_AIR") ?? "https://air-quality-api.open-meteo.com";

    /// <summary>Air quality now (Open-Meteo, no key): the US and European index, PM2.5, PM10 and ozone.</summary>
    public async Task<object> Air(double lat, double lon)
    {
        lat = Math.Round(lat, 2); lon = Math.Round(lon, 2);
        if (!Widgets().Any(w => w.Type == "aqi" && Math.Abs(Math.Round(w.Lat, 2) - lat) < 0.006 && Math.Abs(Math.Round(w.Lon, 2) - lon) < 0.006)) throw new UnauthorizedAccessException("No air quality widget for that place.");
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return await Cached($"a|{lat}|{lon}", TimeSpan.FromMinutes(30), async () =>
        {
            var j = JsonNode.Parse(await Http.GetStringAsync($"{AirApi}/v1/air-quality?latitude={lat.ToString(ci)}&longitude={lon.ToString(ci)}&current=us_aqi,european_aqi,pm2_5,pm10,ozone&timezone=auto"))!;
            return new { current = j["current"] };
        });
    }

    /// <summary>18 Dec 2026 (R3 rules): air quality now where the screens are (Settings.DsPlace), for "air quality" rules.</summary>
    public async Task<object?> AirFacts()
    {
        var pl = _store.Settings.DsPlace; if (pl.Lat == 0 && pl.Lon == 0) return null;
        var lat = Math.Round(pl.Lat, 2); var lon = Math.Round(pl.Lon, 2); var ci = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            var o = await Cached($"a|{lat}|{lon}", TimeSpan.FromMinutes(30), async () =>
            {
                var j = JsonNode.Parse(await Http.GetStringAsync($"{AirApi}/v1/air-quality?latitude={lat.ToString(ci)}&longitude={lon.ToString(ci)}&current=us_aqi,european_aqi,pm2_5,pm10,ozone&timezone=auto"))!;
                return new { current = j["current"] };
            });
            var n = System.Text.Json.JsonSerializer.SerializeToNode(o)!; var cur = (n["data"] ?? n)["current"];
            return new { aqi = (double?)cur?["us_aqi"], pm25 = (double?)cur?["pm2_5"] };
        }
        catch { return null; }
    }

    /// <summary>A camera's still picture (snapshot or JPEG link), fetched by the controller so the screens need neither
    /// the camera's network nor its address. Only pictures, at most 6 MB, only for an address in a widget.</summary>
    public async Task<(byte[] data, string type)> Snapshot(string url)
    {
        if (!Widgets().Any(w => w.Type == "snapshot" && w.Url == url)) throw new UnauthorizedAccessException("No camera picture widget uses that address.");
        var every = Widgets().Where(w => w.Type == "snapshot" && w.Url == url).Min(w => Math.Max(2, w.Every));
        var got = await Cached("s|" + url, TimeSpan.FromSeconds(Math.Max(1, every - 1)), async () =>
        {
            using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            r.EnsureSuccessStatusCode();
            var type = r.Content.Headers.ContentType?.MediaType ?? "";
            if (!type.StartsWith("image/")) throw new Exception("That address does not give a picture.");
            if (r.Content.Headers.ContentLength > 6_000_000) throw new Exception("The picture is too big.");
            var b = await r.Content.ReadAsByteArrayAsync(); if (b.Length > 6_000_000) throw new Exception("The picture is too big.");
            return (object)Tuple.Create(b, type);
        });
        // When the camera is not reachable, Cached gives the last picture wrapped with "stale".
        if (got is Tuple<byte[], string> t) return (t.Item1, t.Item2);
        var data = got.GetType().GetProperty("data")?.GetValue(got) as Tuple<byte[], string>;
        if (data != null) return (data.Item1, data.Item2);
        throw new Exception("No picture.");
    }

    // ---------- 16 Dec 2026 (R1) ----------
    static string Fx => Environment.GetEnvironmentVariable("WALLPRO_FX") ?? "https://open.er-api.com";
    static string Gold => Environment.GetEnvironmentVariable("WALLPRO_GOLD") ?? "https://api.gold-api.com";

    /// <summary>Exchange rates against the widget's home currency (open.er-api.com, no key, daily), and the gold price
    /// (gold-api.com, no key) as 24 and 22 carat per gram in that currency.</summary>
    public async Task<object> Rates(string bas)
    {
        if (!Widgets().Any(w => w.Type == "rates" && w.Base == bas)) throw new UnauthorizedAccessException("No rates widget for that currency.");
        var fx = await Cached("fx|USD", TimeSpan.FromMinutes(60), async () =>
        {
            var j = JsonNode.Parse(await Http.GetStringAsync($"{Fx}/v6/latest/USD"))!;
            if ((string?)j["result"] is string res && res != "success") throw new Exception("The rates service answered " + res);
            return new { rates = j["rates"], updated = (string?)j["time_last_update_utc"] ?? "" };
        });
        var fxn = System.Text.Json.JsonSerializer.SerializeToNode(fx)!; var fxd = fxn["data"] ?? fxn;
        var usd = fxd["rates"] as JsonObject ?? new();
        double R(string c) => usd[c] is JsonNode n ? (double)n : double.NaN;
        var perBase = R(bas);
        var list = DsWidgetsR1.Currencies.Where(c => c != bas && !double.IsNaN(R(c))).ToDictionary(c => c, c => Math.Round(perBase / R(c), 4));   // 1 unit of c in the home currency
        object? gold = null;
        if (Widgets().Any(w => w.Type == "rates" && w.Base == bas && w.Opt is "gold" or "gold-only"))
            try
            {
                var g = await Cached("gold", TimeSpan.FromMinutes(30), async () => { var j = JsonNode.Parse(await Http.GetStringAsync($"{Gold}/price/XAU"))!; return new { usdOz = (double?)j["price"] ?? double.NaN, at = (string?)j["updatedAt"] ?? "" }; });
                var gn = System.Text.Json.JsonSerializer.SerializeToNode(g)!; var gd = gn["data"] ?? gn;
                var oz = (double?)gd["usdOz"] ?? double.NaN;
                if (double.IsFinite(oz) && oz > 0) { var g24 = oz / 31.1035 * perBase; gold = new { k24 = Math.Round(g24, 2), k22 = Math.Round(g24 * 0.916, 2), k18 = Math.Round(g24 * 0.75, 2), stale = gn["stale"] != null }; }
            }
            catch { }
        return new { @base = bas, rates = list, gold, updated = (string?)fxd["updated"] ?? "", stale = fxn["stale"] != null };
    }

    /// <summary>A calendar's events (ICS), today and the next 7 days.</summary>
    public async Task<object> Events(string url)
    {
        if (!Widgets().Any(w => w.Type == "events" && w.Url == url)) throw new UnauthorizedAccessException("No calendar widget uses that address.");
        return await Cached("ics|" + url, TimeSpan.FromMinutes(5), async () =>
        {
            using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            r.EnsureSuccessStatusCode();
            var text = await r.Content.ReadAsStringAsync(); if (text.Length > 5_000_000) text = text[..5_000_000];
            if (!text.Contains("BEGIN:VCALENDAR")) throw new Exception("That address is not a calendar (ICS) file.");
            var from = DateTime.UtcNow.Date.AddDays(-1); var to = from.AddDays(9);
            return new { events = Ics.Parse(text, from, to).OrderBy(m => m.Start).Take(200).Select(m => new { title = m.Private ? "Busy" : m.Title, start = m.Start.ToString("o"), end = m.End.ToString("o") }).ToList() };
        });
    }

    static object Rss(string xml)
    {
        using var rd = System.Xml.XmlReader.Create(new StringReader(xml), new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 5_000_000 });
        var x = XDocument.Load(rd);
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var title = x.Root?.Element("channel")?.Element("title")?.Value ?? x.Root?.Element(atom + "title")?.Value ?? "";
        var items = x.Descendants("item").Select(i => new { title = i.Element("title")?.Value?.Trim() ?? "", date = i.Element("pubDate")?.Value ?? "" })
            .Concat(x.Descendants(atom + "entry").Select(e => new { title = e.Element(atom + "title")?.Value?.Trim() ?? "", date = e.Element(atom + "updated")?.Value ?? "" }))
            .Where(i => i.title.Length > 0).Take(30).ToList();
        return new { title, items };
    }

    /// <summary>CSV with quotes ("a, b"), doubled quotes and line breaks inside quotes.</summary>
    public static List<List<string>> Csv(string s)
    {
        var rows = new List<List<string>>(); var row = new List<string>(); var f = new System.Text.StringBuilder(); bool q = false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (q) { if (c == '"') { if (i + 1 < s.Length && s[i + 1] == '"') { f.Append('"'); i++; } else q = false; } else f.Append(c); continue; }
            if (c == '"') q = true;
            else if (c == ',') { row.Add(f.ToString()); f.Clear(); }
            else if (c == '\n' || c == '\r') { if (c == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++; row.Add(f.ToString()); f.Clear(); if (row.Any(x => x.Length > 0)) rows.Add(row); row = new(); }
            else f.Append(c);
        }
        row.Add(f.ToString()); if (row.Any(x => x.Length > 0)) rows.Add(row);
        return rows;
    }
}
