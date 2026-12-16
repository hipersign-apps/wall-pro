using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 16 Dec 2026 (Sign Pro R1, "quick gaps" of the competitor plan): the checks for the 15 newer widgets. Anything a
/// widget fetches from the internet goes through the controller (SignageFeeds) and only for addresses that are in a
/// widget, like the older ones.
/// </summary>
public static class DsWidgetsR1
{
    static bool Web(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && (x.Scheme == "https" || x.Scheme == "http");
    static string Clean(string? s, int max)
    {
        s = (s ?? "").Replace("\r", "");
        s = new string(s.Where(c => c == '\n' || !char.IsControl(c)).ToArray()).Trim();
        return s.Length > max ? s[..max] : s;
    }
    static string Lines(string? s, int maxLines, int maxLen) => string.Join("\n", Clean(s, 20000).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(maxLines).Select(l => l.Length > maxLen ? l[..maxLen] : l));

    public static readonly string[] Currencies = { "INR", "AED", "SAR", "QAR", "KWD", "OMR", "BHD", "USD", "EUR", "GBP", "SGD", "MYR", "AUD", "CAD", "JPY", "CNY", "CHF", "LKR", "BDT", "NPR", "PKR", "ZAR", "NZD", "HKD", "THB" };

    /// <summary>Checks and copies the fields of a newer widget into o; returns a message for the person, or null.</summary>
    public static string? Clean(DsWidget w, DsWidget o)
    {
        o.Every = Math.Clamp(w.Every <= 0 ? 10 : w.Every, 3, 600);
        switch (w.Type)
        {
            case "dashboard":
            {
                var u = Clean(w.Url, 2000); if (!Web(u)) return "Paste the dashboard's link, starting with https://";
                o.Url = Embed(u); o.Refresh = Math.Clamp(w.Refresh, 0, 1440); o.Zoom = Math.Clamp(w.Zoom <= 0 ? 100 : w.Zoom, 25, 400);
                o.Scroll = Math.Clamp(w.Scroll, 0, 20000); o.Left = Math.Clamp(w.Left, 0, 20000); break;
            }
            case "prayer":
                if (!double.IsFinite(w.Lat) || !double.IsFinite(w.Lon) || Math.Abs(w.Lat) > 90 || Math.Abs(w.Lon) > 180 || (w.Lat == 0 && w.Lon == 0)) return "Search for the city and choose it from the list.";
                o.Lat = Math.Round(w.Lat, 4); o.Lon = Math.Round(w.Lon, 4); o.Place = Clean(w.Place, 120);
                o.Mode = w.Mode is "karachi" or "mwl" or "isna" or "egypt" or "makkah" or "dubai" or "kuwait" or "qatar" ? w.Mode : "karachi";
                o.Opt = w.Opt == "hanafi" ? "hanafi" : "shafi"; o.Text = Lines(w.Text, 1, 60); break;   // Text: optional minutes to add per prayer (e.g. "0 2 0 0 0 0")
            case "dates":
                o.Opt = string.Join(",", (w.Opt ?? "").Split(',').Select(x => x.Trim()).Where(x => x is "gregorian" or "hijri" or "indian" or "malayalam" or "tamil" or "arabic" or "hindi").Distinct());
                if (o.Opt.Length == 0) o.Opt = "gregorian,hijri,indian"; o.H24 = w.H24; break;
            case "rates":
            {
                o.Base = Currencies.Contains(w.Base) ? w.Base : "INR";
                var list = (w.Text ?? "").Split(new[] { ',', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().ToUpperInvariant()).Where(x => Currencies.Contains(x) && x != o.Base).Distinct().Take(12).ToList();
                o.Opt = w.Opt is "gold" or "gold-only" ? w.Opt : "";
                if (list.Count == 0 && o.Opt != "gold-only") return "Choose at least one currency to show.";
                o.Text = string.Join(",", list); o.Caption = Clean(w.Caption, 200); break;
            }
            case "ticker":
                o.Mode = w.Mode is "rss" or "sheet" ? w.Mode : "text";
                if (o.Mode == "text") { o.Text = Lines(w.Text, 50, 300); if (o.Text.Length == 0) return "Type at least one message."; }
                else { var u = Clean(w.Url, 1000); if (o.Mode == "sheet") u = SignageFeeds.SheetUrl(u); if (!Web(u)) return "Type the whole address, starting with https://"; o.Url = u; }
                o.Every = Math.Clamp(w.Every <= 0 ? 6 : w.Every, 1, 20);   // speed 1 (slow) to 20 (fast)
                break;
            case "events":
            {
                var u = Clean(w.Url, 1000).Replace("webcal://", "https://"); if (!Web(u)) return "Paste the calendar's ICS address (Google: Settings → Secret address in iCal format; Outlook: Publish calendar → ICS).";
                o.Url = u; o.Mode = w.Mode is "week" ? "week" : "today"; o.H24 = w.H24; break;
            }
            case "rooms": o.Text = Lines(w.Text, 1, 60); o.H24 = w.H24; break;   // Text: only rooms on this site (empty = all)
            case "slides":
            {
                var u = Clean(w.Url, 2000); if (!Web(u)) return "Paste the presentation's publish or embed link.";
                o.Url = Slides(u, Math.Clamp(w.Every <= 0 ? 10 : w.Every, 3, 600)); break;
            }
            case "social":
            {
                var links = Clean(w.Text, 20000).Split('\n').Select(l => l.Trim()).Where(l => SocialEmbed(l) != null).Distinct().Take(20).ToList();
                if (links.Count == 0) return "Paste at least one Instagram, Facebook or X post link (one per line).";
                o.Text = string.Join("\n", links); o.Every = Math.Clamp(w.Every <= 0 ? 15 : w.Every, 5, 600); break;
            }
            case "people":
                o.Mode = w.Mode == "sheet" ? "sheet" : "text";
                if (o.Mode == "sheet") { var u = SignageFeeds.SheetUrl(Clean(w.Url, 1000)); if (!Web(u)) return "Paste the Google Sheet link (shared with \"Anyone with the link\")."; o.Url = u; }
                else { o.Text = Lines(w.Text, 500, 200); if (o.Text.Length == 0) return "Type at least one person: name, date (e.g. 25-12), and birthday, anniversary or welcome."; }
                o.Opt = w.Opt is "week" ? "week" : "today"; o.Every = Math.Clamp(w.Every <= 0 ? 8 : w.Every, 3, 120); break;
            case "menu":
            {
                var u = SignageFeeds.SheetUrl(Clean(w.Url, 1000)); if (!Web(u)) return "Paste the Google Sheet link (shared with \"Anyone with the link\").";
                o.Url = u; o.Base = Clean(w.Base, 4); if (o.Base.Length == 0) o.Base = "₹"; o.Every = Math.Clamp(w.Every <= 0 ? 12 : w.Every, 3, 120); break;
            }
            case "worldclock":
            {
                var zones = Clean(w.Text, 4000).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(8).ToList();
                var ok = new List<string>();
                foreach (var z in zones) { var parts = z.Split('=', 2); var id = parts[0].Trim(); try { TimeZoneInfo.FindSystemTimeZoneById(id); ok.Add(parts.Length > 1 ? id + "=" + Clean(parts[1], 30) : id); } catch { return $"\"{id}\" is not a time zone. Choose from the list."; } }
                if (ok.Count == 0) return "Choose at least one city.";
                o.Text = string.Join("\n", ok); o.H24 = w.H24; break;
            }
            case "safety":
                if (!DateTime.TryParseExact(w.To ?? "", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var since)) return "Choose the date of the last accident (or the day counting started).";
                o.To = since.ToString("yyyy-MM-dd"); o.Text = Lines(w.Text, 1, 10); break;   // Text: best record in days (optional)
            case "notices":
                o.Text = Clean(w.Text, 20000).Split("\n\n").Select(b => b.Trim()).Where(b => b.Length > 0).Take(30).Select(b => b.Length > 600 ? b[..600] : b) is var blocks ? string.Join("\n\n", blocks) : "";
                if (o.Text.Length == 0) return "Type at least one notice (a blank line between notices).";
                o.Every = Math.Clamp(w.Every <= 0 ? 10 : w.Every, 3, 600); break;
            case "schedule":
            {
                var rows = Clean(w.Text, 20000).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(40).ToList();
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^([01]?\d|2[0-3])[:.][0-5]\d(\s*[-–]\s*([01]?\d|2[0-3])[:.][0-5]\d)?\s+\S")) return $"Each line starts with a time, e.g. \"09:30-10:15 Opening talk\". This one does not: {r}";
                if (rows.Count == 0) return "Type the day's schedule, one line per session.";
                o.Text = string.Join("\n", rows); o.H24 = w.H24; break;
            }
        }
        return null;
    }

    /// <summary>A dashboard link as people copy it, made ready to show full size on a screen.</summary>
    public static string Embed(string u)
    {
        // Looker Studio: …/reporting/ID/page/P → …/embed/reporting/ID/page/P
        var m = Regex.Match(u, @"^https://(lookerstudio|datastudio)\.google\.com/(?:u/\d+/)?reporting/([^/?#]+)(/page/[^/?#]+)?");
        if (m.Success && !u.Contains("/embed/")) return $"https://lookerstudio.google.com/embed/reporting/{m.Groups[2].Value}{m.Groups[3].Value}";
        // Grafana dashboards: kiosk mode (no menus).
        if (Regex.IsMatch(u, @"/d/[A-Za-z0-9_-]+") && !Regex.IsMatch(u, @"[?&]kiosk")) return u + (u.Contains('?') ? "&" : "?") + "kiosk";
        // Tableau Public: the bare view.
        if (u.Contains("public.tableau.com/views/") && !u.Contains(":embed")) return u + (u.Contains('?') ? "&" : "?") + ":embed=y&:showVizHome=no&:toolbar=no";
        // Power BI "Publish to web" (app.powerbi.com/view?r=…) works as it is; a report link gets the embed view.
        var pb = Regex.Match(u, @"^https://app\.powerbi\.com/groups/[^/]+/reports/([0-9a-f-]{36})", RegexOptions.IgnoreCase);
        if (pb.Success) return $"https://app.powerbi.com/reportEmbed?reportId={pb.Groups[1].Value}&autoAuth=true&navContentPaneEnabled=false&filterPaneEnabled=false";
        return u;
    }

    /// <summary>Google Slides (published) and PowerPoint for the web (embed) links, playing on their own in a loop.</summary>
    public static string Slides(string u, int secs)
    {
        var g = Regex.Match(u, @"^https://docs\.google\.com/presentation/d/(e/)?([A-Za-z0-9_-]+)");
        if (g.Success)
            return g.Groups[1].Success
                ? $"https://docs.google.com/presentation/d/e/{g.Groups[2].Value}/embed?start=true&loop=true&delayms={secs * 1000}&rm=minimal"
                : $"https://docs.google.com/presentation/d/{g.Groups[2].Value}/embed?start=true&loop=true&delayms={secs * 1000}&rm=minimal";
        if (u.Contains("onedrive.live.com/embed") || u.Contains("powerpoint.officeapps.live.com") || u.Contains("1drv.ms") || u.Contains("sharepoint.com"))
            return u + (u.Contains('?') ? "&" : "?") + "action=embedview&wdAr=1.7777777777777777&wdAutoAdvance=true&wdSlideTime=" + secs + "&wdLoop=true";
        return u;
    }

    /// <summary>The official embed address of a public Instagram, Facebook or X post (no account or key needed).</summary>
    public static string? SocialEmbed(string u)
    {
        var ig = Regex.Match(u, @"^https://(www\.)?instagram\.com/(p|reel|tv)/([A-Za-z0-9_-]+)");
        if (ig.Success) return $"https://www.instagram.com/{ig.Groups[2].Value}/{ig.Groups[3].Value}/embed/captioned/";
        if (Regex.IsMatch(u, @"^https://(www\.|m\.)?facebook\.com/\S+")) return "https://www.facebook.com/plugins/post.php?show_text=true&width=500&href=" + Uri.EscapeDataString(u);
        var x = Regex.Match(u, @"^https://(www\.)?(twitter|x)\.com/[^/]+/status/(\d+)");
        if (x.Success) return $"https://platform.twitter.com/embed/Tweet.html?id={x.Groups[3].Value}&theme=light&dnt=true";
        return null;
    }
}
