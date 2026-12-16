using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace WallPro;

/// <summary>
/// 16 Dec 2026 (Sign Pro R1, competitor plan row 9): emergency alerts from official feeds. Every minute each feed is
/// read: CAP 1.2 alerts (one alert, or RSS/Atom entries that carry CAP fields or link to CAP files, as India's SACHET,
/// the UAE's NCEMA and most national agencies publish). Alerts that match the feed's severity and area go on the chosen
/// screens through the same path as an alert typed in the console (on screen within 5 seconds), and come down when the
/// feed cancels them, they expire, or they leave the feed. Someone can still clear one by hand; it then stays down.
/// </summary>
public class SignageAlertFeeds : BackgroundService
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static SignageAlertFeeds() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("HipersignSignPro/1.0 (alerts)"); }
    readonly Store _store;
    readonly Dictionary<string, (DateTime at, CapAlert? a)> _capFiles = new();
    public SignageAlertFeeds(Store store) { _store = store; }

    public record CapAlert(string Id, string Status, string MsgType, List<string> Refs, string Severity, string Urgency, string Event, string Headline, string Instruction, string Area, DateTime? Expires, DateTime? Sent);

    static readonly string[] Order = { "Minor", "Moderate", "Severe", "Extreme" };
    public static int Rank(string s) => Array.FindIndex(Order, o => o.Equals(s, StringComparison.OrdinalIgnoreCase));

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // WALLPRO_CAP_SECS: a shorter check for the tests.
        var every = int.TryParse(Environment.GetEnvironmentVariable("WALLPRO_CAP_SECS"), out var es) && es > 0 ? es : 60;
        await Task.Delay(TimeSpan.FromSeconds(Math.Min(20, every)), stop).ContinueWith(_ => { });
        while (!stop.IsCancellationRequested)
        {
            foreach (var f in _store.Settings.DsAlertFeeds.Where(f => f.On).ToList())
                try { await Apply(f); } catch { }
            // Alerts of feeds that were removed or turned off come down.
            var live = _store.Settings.DsAlertFeeds.Where(f => f.On).Select(f => f.Id).ToHashSet();
            foreach (var al in _store.DsAlerts.Where(a => a.Feed.Length > 0 && !live.Contains(a.Feed)).ToList()) _store.DeleteDs("dsalert", al.Id);
            try { await Task.Delay(TimeSpan.FromSeconds(every), stop); } catch { }
        }
    }

    /// <summary>Reads a feed and returns its alerts (newest state of each message).</summary>
    public async Task<List<CapAlert>> Read(string url)
    {
        var text = await Get(url);
        var x = Parse(text);
        var list = new List<CapAlert>();
        if (x.Root == null) return list;
        if (x.Root.Name.LocalName == "alert") { if (Cap(x.Root) is CapAlert a) list.Add(a); return list; }
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var entries = x.Descendants("item").Concat(x.Descendants(atom + "entry")).Take(60).ToList();
        var fetched = 0;
        foreach (var e in entries)
        {
            // CAP inside the entry (an <alert>, or cap: fields as the US weather service's Atom feed has).
            if (e.Descendants().FirstOrDefault(d => d.Name.LocalName == "alert") is XElement inner && Cap(inner) is CapAlert a1) { list.Add(a1); continue; }
            if (e.Elements().Any(d => d.Name.NamespaceName.Contains("cap", StringComparison.OrdinalIgnoreCase)) && CapFields(e) is CapAlert a2) { list.Add(a2); continue; }
            // A link to a CAP file: read it (each file once, kept for a day).
            var link = e.Elements().Where(d => d.Name.LocalName == "link").Select(d => (string?)d.Attribute("href") ?? d.Value).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u))?.Trim();
            if (link != null && Uri.TryCreate(new Uri(url), link, out var lu) && (lu.Scheme == "https" || lu.Scheme == "http"))
            {
                var key = lu.ToString();
                if (_capFiles.TryGetValue(key, out var c) && DateTime.UtcNow - c.at < TimeSpan.FromHours(24)) { if (c.a != null) list.Add(c.a); continue; }
                if (fetched++ < 15)
                    try { var cx = Parse(await Get(key)); var ca = cx.Root?.Name.LocalName == "alert" ? Cap(cx.Root) : null; _capFiles[key] = (DateTime.UtcNow, ca); if (ca != null) { list.Add(ca); continue; } }
                    catch { _capFiles[key] = (DateTime.UtcNow, null); }
            }
            // A plain news item: shown as a Minor alert from its title, only if the feed takes Minor ones.
            var title = e.Elements().FirstOrDefault(d => d.Name.LocalName == "title")?.Value.Trim() ?? "";
            var id = e.Elements().FirstOrDefault(d => d.Name.LocalName is "guid" or "id")?.Value.Trim() ?? title;
            if (title.Length > 0) list.Add(new CapAlert(id, "Actual", "Alert", new(), "Minor", "", "", title, "", "", null, null));
        }
        if (_capFiles.Count > 2000) foreach (var k in _capFiles.Where(k => DateTime.UtcNow - k.Value.at > TimeSpan.FromHours(24)).Select(k => k.Key).ToList()) _capFiles.Remove(k);
        return list;
    }

    static async Task<string> Get(string url)
    {
        using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        r.EnsureSuccessStatusCode();
        if (r.Content.Headers.ContentLength > 5_000_000) throw new Exception("The feed is too big.");
        var t = await r.Content.ReadAsStringAsync(); return t.Length > 5_000_000 ? t[..5_000_000] : t;
    }
    static XDocument Parse(string text)
    {
        using var rd = System.Xml.XmlReader.Create(new StringReader(text), new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 6_000_000 });
        return XDocument.Load(rd);
    }
    static string V(XElement? e, string name) => e?.Elements().FirstOrDefault(d => d.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value.Trim() ?? "";
    static DateTime? T(string s) => DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d.UtcDateTime : null;

    /// <summary>A CAP 1.2 &lt;alert&gt;: the first &lt;info&gt; in English if there is one.</summary>
    static CapAlert? Cap(XElement a)
    {
        var infos = a.Elements().Where(d => d.Name.LocalName == "info").ToList();
        var info = infos.FirstOrDefault(i => V(i, "language").StartsWith("en", StringComparison.OrdinalIgnoreCase)) ?? infos.FirstOrDefault();
        var id = V(a, "identifier"); if (id.Length == 0) return null;
        var refs = V(a, "references").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(r => r.Split(',').ElementAtOrDefault(1) ?? r).ToList();
        var area = info == null ? "" : string.Join(", ", info.Elements().Where(d => d.Name.LocalName == "area").Select(ar => V(ar, "areaDesc")).Where(s => s.Length > 0));
        return new CapAlert(id, V(a, "status"), V(a, "msgType"), refs, V(info, "severity"), V(info, "urgency"), V(info, "event"), V(info, "headline"), V(info, "instruction"), area, T(V(info, "expires")), T(V(a, "sent")));
    }
    /// <summary>An Atom entry with cap: fields.</summary>
    static CapAlert? CapFields(XElement e)
    {
        var id = V(e, "id"); if (id.Length == 0) return null;
        return new CapAlert(id, V(e, "status") is { Length: > 0 } st ? st : "Actual", V(e, "msgType") is { Length: > 0 } mt ? mt : "Alert", new(), V(e, "severity"), V(e, "urgency"), V(e, "event"), V(e, "title"), "", V(e, "areaDesc"), T(V(e, "expires")), T(V(e, "sent")));
    }

    /// <summary>Whether a message is for the screens of this feed (status, severity, area, not expired or cancelled).</summary>
    public static bool Matches(DsAlertFeed f, CapAlert a, ICollection<string> cancelled)
    {
        if (!a.Status.Equals("Actual", StringComparison.OrdinalIgnoreCase) && !(f.Tests && a.Status is "Test" or "Exercise")) return false;
        if (a.MsgType.Equals("Cancel", StringComparison.OrdinalIgnoreCase) || cancelled.Contains(a.Id)) return false;
        if (a.Expires is DateTime ex && ex <= DateTime.UtcNow) return false;
        if (Rank(a.Severity) < Math.Max(0, Rank(f.MinSeverity))) return false;
        var words = f.Area.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length > 0 && !words.Any(w => a.Area.Contains(w, StringComparison.OrdinalIgnoreCase) || a.Headline.Contains(w, StringComparison.OrdinalIgnoreCase))) return false;
        return true;
    }
    public static string Text(CapAlert a)
    {
        var t = a.Headline.Length > 0 ? a.Headline : a.Event;
        if (a.Instruction.Length > 0) t += " " + a.Instruction;
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ").Trim();
        return t.Length > 300 ? t[..297] + "…" : t;
    }
    public static string Style(CapAlert a) => Rank(a.Severity) >= 2 ? "emergency" : Rank(a.Severity) == 1 ? "warning" : "info";

    async Task Apply(DsAlertFeed f)
    {
        List<CapAlert> list;
        try { list = await Read(f.Url); f.Error = ""; }
        catch (Exception e) { f.Error = e.Message.Length > 200 ? e.Message[..200] : e.Message; f.Checked = DateTime.UtcNow; _store.SaveSettings(_store.Settings); return; }
        var cancelled = list.Where(a => a.MsgType.Equals("Cancel", StringComparison.OrdinalIgnoreCase)).SelectMany(a => a.Refs).ToHashSet();
        // An Update replaces the message it refers to.
        foreach (var u in list.Where(a => a.MsgType.Equals("Update", StringComparison.OrdinalIgnoreCase))) foreach (var r in u.Refs) cancelled.Add(r);
        var want = list.Where(a => Matches(f, a, cancelled) && !f.Dismissed.Contains(a.Id)).GroupBy(a => a.Id).Select(g => g.Last()).Take(5).ToList();
        var mine = _store.DsAlerts.Where(a => a.Feed == f.Id).ToList();
        foreach (var al in mine.Where(m => want.All(w => AlertId(f, w) != m.Id))) _store.DeleteDs("dsalert", al.Id);
        foreach (var w in want)
        {
            var id = AlertId(f, w); var text = Text(w); var style = Style(w);
            var until = w.Expires ?? DateTime.UtcNow.AddHours(6);
            var cur = mine.FirstOrDefault(m => m.Id == id);
            if (cur != null && cur.Text == text && cur.Style == style && cur.Until == until && cur.Pos == f.Pos && cur.Groups.SequenceEqual(f.Groups) && cur.Players.SequenceEqual(f.Players)) continue;
            _store.SaveDs(new DsAlert { Id = id, Text = text, Style = style, Pos = f.Pos, Groups = f.Groups.ToList(), Players = f.Players.ToList(), Since = cur?.Since ?? DateTime.UtcNow, Until = until, By = "Alert feed: " + f.Name, Feed = f.Id, Key = w.Id });
            if (cur == null) _store.Log(Actor.System, "Signage", $"Alert from the feed \"{f.Name}\" ({w.Severity}): \"{text}\"", style == "emergency" ? "Warning" : "OK");
        }
        f.Checked = DateTime.UtcNow; f.Active = want.Count; _store.SaveSettings(_store.Settings);
    }
    static string AlertId(DsAlertFeed f, CapAlert a) => "cap" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(f.Id + "|" + a.Id)))[..16].ToLowerInvariant();
}
