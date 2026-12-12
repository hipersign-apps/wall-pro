using System.Xml.Linq;

namespace WallPro;

/// <summary>
/// 1.2 on-wall messages and text: a message across a wall (emergency, warning or info, until cleared or for some
/// minutes), tickers whose text comes from an RSS/Atom feed, and ticker text set from the API or Telnet.
/// </summary>
public class WallMessages : BackgroundService
{
    readonly Store _store;
    readonly ILogger<WallMessages> _log;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    readonly Dictionary<string, DateTime> _feedAt = new();

    public WallMessages(Store store, ILogger<WallMessages> log) { _store = store; _log = log; }

    public static string? Set(Store store, Actor who, string? wall, string text, string? style, string? pos, bool blink, int minutes, bool span = false)
    {
        wall = string.IsNullOrEmpty(wall) ? "main" : wall;
        if (wall != "main" && store.ExtraWalls.All(w => w.Id != wall)) return "Unknown wall.";
        if (!who.CanWall(wall)) return "You cannot use that wall.";
        text = (text ?? "").Trim(); if (text.Length == 0) return "Type the message.";
        if (text.Length > 300) text = text[..300];
        var m = new WallMessage
        {
            Wall = wall, Text = text, Style = style is "emergency" or "warning" ? style : "info", Pos = pos is "top" or "middle" or "full" ? pos : "bottom",
            Blink = blink, Span = span, Until = minutes > 0 ? DateTime.UtcNow.AddMinutes(Math.Min(minutes, 7 * 24 * 60)) : null, By = who.Name
        };
        var st = store.Settings;
        st.Messages.RemoveAll(x => Store.SameWall(x.Wall, wall)); st.Messages.Add(m);
        store.SaveSettings(st);
        store.Log(who, "Message", $"{(m.Style == "emergency" ? "Emergency message" : m.Style == "warning" ? "Warning" : "Message")} on {WallName(store, wall)}{(span ? " (across the entire wall)" : "")}: \"{text}\"{(m.Until != null ? $" until {m.Until.Value.ToLocalTime():HH:mm}" : "")}", m.Style == "emergency" ? "Warning" : "OK");
        return null;
    }

    public static bool Clear(Store store, Actor who, string? wall)
    {
        wall = string.IsNullOrEmpty(wall) ? "main" : wall;
        var st = store.Settings;
        if (st.Messages.RemoveAll(x => Store.SameWall(x.Wall, wall)) == 0) return false;
        store.SaveSettings(st); store.Log(who, "Message", $"Cleared the message on {WallName(store, wall)}");
        return true;
    }

    static string WallName(Store store, string wall) => wall == "main" ? store.Wall.Name : store.ExtraWalls.FirstOrDefault(w => w.Id == wall)?.Name ?? wall;

    /// <summary>Text of a ticker set by a control system.</summary>
    public static string? SetTickerText(Store store, Actor who, Source s, string text)
    {
        if (s.Type != SourceTypes.Ticker) return "Only text tickers have text to set.";
        text = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (text.Length == 0) return "Type the text.";
        if (text.Length > 2000) text = text[..2000];
        s.Addr = text; s.Feed = null; store.SaveSource(s);
        store.Log(who, "Source", $"New text for {s.Name}");
        return null;
    }

    /// <summary>Reads an RSS 2.0 or Atom feed and joins its newest headlines.</summary>
    public static async Task<(string? text, int count, string? error)> ReadFeed(string url, CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("HipersignWallPro/1.2");
            using var res = await Http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) return (null, 0, $"The feed answered {(int)res.StatusCode} {res.ReasonPhrase}");
            var xml = await res.Content.ReadAsStringAsync(ct);
            var doc = XDocument.Parse(xml);
            var titles = doc.Descendants().Where(e => e.Name.LocalName is "item" or "entry")
                .Select(e => e.Elements().FirstOrDefault(x => x.Name.LocalName == "title")?.Value?.Trim())
                .Where(t => !string.IsNullOrEmpty(t)).Select(t => System.Net.WebUtility.HtmlDecode(t!)).Take(15).ToList();
            if (titles.Count == 0) return (null, 0, "No headlines found: is this an RSS or Atom feed?");
            return (string.Join("   ·   ", titles), titles.Count, null);
        }
        catch (Exception e) { return (null, 0, "The feed could not be read: " + e.Message); }
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                // Messages with an end time end by themselves.
                var st = _store.Settings;
                if (st.Messages.RemoveAll(m => m.Until != null && m.Until <= DateTime.UtcNow) > 0) { _store.SaveSettings(st); _store.Log(Actor.System, "Message", "A message on the wall ended"); }
                // Feed tickers.
                foreach (var s in _store.Sources.Where(x => x.Type == SourceTypes.Ticker && !string.IsNullOrEmpty(x.Feed)).ToList())
                {
                    if (_feedAt.TryGetValue(s.Id, out var at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(Math.Clamp(s.FeedMin, 1, 1440))) continue;
                    _feedAt[s.Id] = DateTime.UtcNow;
                    var (text, n, err) = await ReadFeed(s.Feed!, ct);
                    var cur = _store.Sources.FirstOrDefault(x => x.Id == s.Id); if (cur == null || cur.Feed != s.Feed) continue;
                    cur.FeedStatus = err ?? $"{n} headlines, read {DateTime.Now:HH:mm}";
                    if (text != null && text != cur.Addr) { cur.Addr = text; _store.SaveSource(cur); }
                    else _store.Touch("sources");
                    if (err != null) _log.LogInformation("Feed {Name}: {Err}", cur.Name, err);
                }
            }
            catch (Exception e) { _log.LogDebug("Messages: {Msg}", e.Message); }
            await Task.Delay(5000, ct).ContinueWith(_ => { });
        }
    }

    public void FeedChanged(string id) { lock (_feedAt) _feedAt.Remove(id); }
}
