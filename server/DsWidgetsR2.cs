using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R2, competitor plan row 6): 17 more widgets, 40 in all. As before, anything a widget needs from
/// the internet or the local network goes through the controller (SignageFeeds), only for addresses that are in a widget.
/// </summary>
public static class DsWidgetsR2
{
    public static readonly string[] Types = { "forecast", "aqi", "sun", "map", "quote", "wifi", "review", "progress", "kpi", "leaderboard", "snapshot", "hours", "monthcal", "analog", "queueboard", "announce", "value" };
    static bool Web(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && (x.Scheme == "https" || x.Scheme == "http");
    static string Clean(string? s, int max)
    {
        s = (s ?? "").Replace("\r", "");
        s = new string(s.Where(c => c == '\n' || !char.IsControl(c)).ToArray()).Trim();
        return s.Length > max ? s[..max] : s;
    }
    static string Lines(string? s, int maxLines, int maxLen) => string.Join("\n", Clean(s, 20000).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(maxLines).Select(l => l.Length > maxLen ? l[..maxLen] : l));
    static bool Place(DsWidget w) => double.IsFinite(w.Lat) && double.IsFinite(w.Lon) && Math.Abs(w.Lat) <= 90 && Math.Abs(w.Lon) <= 180 && !(w.Lat == 0 && w.Lon == 0);
    static readonly Regex HoursLine = new(@"^(mon|tue|wed|thu|fri|sat|sun)[a-z]*(\s*[-–]\s*(mon|tue|wed|thu|fri|sat|sun)[a-z]*)?\s*[: ]\s*(closed|([01]?\d|2[0-3])[:.][0-5]\d\s*[-–]\s*([01]?\d|2[0-4])[:.][0-5]\d(\s*,\s*([01]?\d|2[0-3])[:.][0-5]\d\s*[-–]\s*([01]?\d|2[0-4])[:.][0-5]\d)?)$", RegexOptions.IgnoreCase);

    /// <summary>Checks and copies the fields of an R2 widget into o; returns a message for the person, or null.</summary>
    public static string? Clean(DsWidget w, DsWidget o)
    {
        switch (w.Type)
        {
            case "forecast": case "aqi": case "sun": case "map":
                if (!Place(w)) return "Search for the place and choose it from the list.";
                o.Lat = Math.Round(w.Lat, 4); o.Lon = Math.Round(w.Lon, 4); o.Place = Clean(w.Place, 120);
                if (w.Type == "forecast") o.Opt = w.Opt is "3" or "5" or "7" ? w.Opt : "5";
                if (w.Type == "map") o.Zoom = Math.Clamp(w.Zoom is <= 0 or 100 ? 15 : w.Zoom, 3, 19);
                if (w.Type == "sun") o.H24 = w.H24;
                break;
            case "quote":
                o.Text = Lines(w.Text, 200, 400); if (o.Text.Length == 0) return "Type at least one quote (one per line; add \" — author\" at the end if you like).";
                o.Mode = w.Mode == "rotate" ? "rotate" : "daily"; o.Every = Math.Clamp(w.Every <= 0 ? 20 : w.Every, 5, 600); break;
            case "wifi":
                o.Name = Clean(w.Name, 32); if (o.Name.Length == 0) return "Type the Wi-Fi network name.";
                o.Opt = w.Opt is "WEP" or "nopass" ? w.Opt : "WPA";
                o.Text = o.Opt == "nopass" ? "" : Clean(w.Text, 63); if (o.Opt != "nopass" && o.Text.Length == 0) return "Type the Wi-Fi password (or choose \"No password\").";
                o.Mode = w.Mode == "hide" ? "hide" : "show"; break;   // show or hide the password in writing (the QR code has it anyway)
            case "review":
                o.Url = Clean(w.Url, 1000); if (!Web(o.Url)) return "Paste your review link (Google: Business Profile → Ask for reviews → copy the link).";
                o.Mode = w.Mode is "google" or "tripadvisor" or "facebook" or "zomato" or "justdial" ? w.Mode : "other"; break;
            case "progress":
                o.Mode = w.Mode == "sheet" ? "sheet" : "text"; o.Base = Clean(w.Base, 4);
                if (o.Mode == "sheet") { var u = SignageFeeds.SheetUrl(Clean(w.Url, 1000)); if (!Web(u)) return "Paste the Google Sheet link (shared with \"Anyone with the link\")."; o.Url = u; }
                else
                {
                    var m = Regex.Match(Clean(w.Text, 60).Replace(",", ""), @"^\s*(-?\d+(\.\d+)?)\s*/\s*(\d+(\.\d+)?)\s*$");
                    if (!m.Success || double.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture) <= 0) return "Type the figures as \"done / target\", e.g. 64000 / 100000.";
                    o.Text = m.Groups[1].Value + "/" + m.Groups[3].Value;
                }
                break;
            case "kpi": case "leaderboard":
            {
                var u = SignageFeeds.SheetUrl(Clean(w.Url, 1000)); if (!Web(u)) return "Paste the Google Sheet link (shared with \"Anyone with the link\").";
                o.Url = u; o.Base = Clean(w.Base, 4);
                if (w.Type == "leaderboard") { o.Opt = w.Opt is "3" or "5" or "10" ? w.Opt : "5"; o.Mode = w.Mode == "low" ? "low" : "high"; }   // low: the smallest number wins (times)
                break;
            }
            case "snapshot":
                o.Url = Clean(w.Url, 1000); if (!Web(o.Url)) return "Paste the camera's picture address (its snapshot or JPEG link), starting with http:// or https://";
                o.Every = Math.Clamp(w.Every <= 0 ? 10 : w.Every, 2, 600); o.Zoom = w.Zoom == 1 ? 1 : 0; break;   // Zoom 1 = fill (crop), else fit
            case "hours":
            {
                var rows = Lines(w.Text, 14, 80).Split('\n').Where(l => l.Length > 0).ToList();
                if (rows.Count == 0) return "Type the opening hours, one line per day or days, e.g. \"Mon-Fri 09:00-18:00\".";
                foreach (var r in rows) if (!HoursLine.IsMatch(r)) return $"Write each line as \"Mon-Fri 09:00-18:00\", \"Sat 10:00-13:00, 16:00-20:00\" or \"Sun closed\". This one does not fit: {r}";
                o.Text = string.Join("\n", rows); o.H24 = w.H24; break;
            }
            case "monthcal":
            {
                var rows = Lines(w.Text, 60, 80).Split('\n').Where(l => l.Length > 0).ToList();
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^([0-2]?\d|3[01])[-/.](0?[1-9]|1[0-2])\s+\S")) return $"Write each marked day as \"25-12 Christmas\". This one does not fit: {r}";
                o.Text = string.Join("\n", rows); o.Opt = w.Opt == "sunday" ? "sunday" : "monday"; break;
            }
            case "announce":
                o.Text = Lines(w.Text, 4, 160); if (o.Text.Length == 0) return "Type the announcement.";
                o.Mode = w.Mode is "pulse" or "scroll" ? w.Mode : "still"; break;
            case "value":   // a number pushed from a sensor, script or the API, through the same store as Now serving
                o.Name = Clean(w.Name, 40); if (o.Name.Length == 0) return "Name the value, for example Temperature or Visitors today.";
                o.Base = Clean(w.Base, 8); break;
            case "analog": o.Opt = w.Opt == "plain" ? "plain" : "numbers"; break;
            case "queueboard":
            {
                var names = Lines(w.Text, 12, 40).Split('\n').Where(l => l.Length > 0).Distinct().ToList();
                if (names.Count == 0) return "Type the counters to show, one per line (the names used in Now serving).";
                o.Text = string.Join("\n", names); break;
            }
        }
        return null;
    }
}
