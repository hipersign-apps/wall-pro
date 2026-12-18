using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R4, competitor plan row 6): 20 more widgets, 60 in all. None needs a new internet service:
/// they draw from what is typed, the clock, the media library and the counters and values (API, Telnet, webhook).
/// </summary>
public static class DsWidgetsR4
{
    public static readonly string[] Types = { "digital", "since", "nextup", "rating", "daymenu", "html", "holiday", "onduty", "occupancy", "vcard",
        "upi", "scoreboard", "wayfinding", "gauge", "spotlight", "testimonial", "status", "deadlines", "pricetag", "greet" };
    static string Clean(string? s, int max)
    {
        s = (s ?? "").Replace("\r", "");
        s = new string(s.Where(c => c == '\n' || c == '\t' || !char.IsControl(c)).ToArray()).Trim();
        return s.Length > max ? s[..max] : s;
    }
    static List<string> Lines(string? s, int maxLines, int maxLen) => Clean(s, 40000).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(maxLines).Select(l => l.Length > maxLen ? l[..maxLen] : l).ToList();
    static readonly Regex Hm = new(@"^([01]?\d|2[0-3])[:.][0-5]\d$");
    static readonly Regex Duty = new(@"^(mon|tue|wed|thu|fri|sat|sun|daily)[a-z]*(\s*[-–]\s*(mon|tue|wed|thu|fri|sat|sun)[a-z]*)?\s+([01]?\d|2[0-3])[:.][0-5]\d\s*[-–]\s*([01]?\d|2[0-4])[:.][0-5]\d\s+\S", RegexOptions.IgnoreCase);

    /// <summary>Checks and copies an R4 widget's fields into o; a message for the person, or null.</summary>
    public static string? Clean(DsWidget w, DsWidget o, Func<string, bool> isPicture)
    {
        switch (w.Type)
        {
            case "digital": o.H24 = w.H24; o.Opt = w.Opt == "seconds" ? "seconds" : ""; break;
            case "since":
                if (!DateTime.TryParseExact(w.To ?? "", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _)) return "Choose the date to count from.";
                o.To = w.To!; o.Mode = w.Mode == "full" ? "full" : "days"; break;
            case "nextup":
            {
                var rows = Lines(w.Text, 60, 80);
                foreach (var r in rows) if (!Hm.IsMatch(r.Split(' ', 2)[0])) return $"Write each line as \"14:30 Bus to Kochi\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type the times, one per line, e.g. \"14:30 Bus to Kochi\".";
                o.Text = string.Join("\n", rows); o.H24 = w.H24; break;
            }
            case "rating":
                if (!double.TryParse(w.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var stars) || stars < 0 || stars > 5) return "Type the rating, from 0 to 5 (e.g. 4.7).";
                o.Text = Math.Round(stars, 1).ToString(System.Globalization.CultureInfo.InvariantCulture); o.Base = Clean(w.Base, 20);
                o.Mode = w.Mode is "google" or "tripadvisor" or "zomato" or "swiggy" or "justdial" or "facebook" ? w.Mode : "other"; break;
            case "daymenu":
            {
                var rows = Lines(w.Text, 7, 300);
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^(mon|tue|wed|thu|fri|sat|sun)[a-z]*\s*[:\-–]\s*\S", RegexOptions.IgnoreCase)) return $"Write each line as \"Mon: Dosa, sambar\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type one line for each day, e.g. \"Mon: Dosa, sambar\".";
                o.Text = string.Join("\n", rows); break;
            }
            case "html":
                o.Text = Clean(w.Text, 30000); if (o.Text.Length == 0) return "Paste the HTML to show."; o.Every = Math.Clamp(w.Every, 0, 1440); break;   // reload every N minutes
            case "holiday":
            {
                var rows = Lines(w.Text, 60, 80);
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^([0-2]?\d|3[01])[-/.](0?[1-9]|1[0-2])[-/.](20\d\d)\s+\S")) return $"Write each line as \"26-01-2027 Republic Day\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type the holidays, one per line, e.g. \"26-01-2027 Republic Day\".";
                o.Text = string.Join("\n", rows); break;
            }
            case "onduty":
            {
                var rows = Lines(w.Text, 40, 120);
                foreach (var r in rows) if (!Duty.IsMatch(r)) return $"Write each line as \"Mon-Fri 09:00-17:00 Dr. Rao (Room 4)\" or \"Daily 20:00-08:00 Night nurse\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type who is on duty, one line per shift.";
                o.Text = string.Join("\n", rows); o.H24 = w.H24; break;
            }
            case "occupancy":
                o.Name = Clean(w.Name, 40); if (o.Name.Length == 0) return "Name the counter that has the number of people inside (e.g. Inside).";
                if (w.Every < 1) return "Type how many people may be inside."; o.Every = Math.Min(w.Every, 100000); break;
            case "vcard":
                o.Name = Clean(w.Name, 80); if (o.Name.Length == 0) return "Type the name on the card.";
                o.Text = string.Join("\n", Lines(w.Text, 6, 120)); break;   // phone, e-mail, company, website, title, address
            case "upi":
                o.Url = Clean(w.Url, 80); if (!Regex.IsMatch(o.Url, @"^[A-Za-z0-9._-]{2,64}@[A-Za-z][A-Za-z0-9.-]{1,40}$")) return "Type the UPI ID, e.g. shopname@okaxis.";
                o.Name = Clean(w.Name, 60); if (o.Name.Length == 0) return "Type the name customers see when they pay.";
                o.Base = Clean(w.Base, 12); if (o.Base.Length > 0 && !Regex.IsMatch(o.Base, @"^\d{1,8}(\.\d{1,2})?$")) return "The amount is a number such as 150 or 99.50 (or leave it empty).";
                break;
            case "scoreboard":
            {
                var names = Lines(w.Text, 2, 30); if (names.Count != 2) return "Type the two teams, one per line. Their scores are the values with those names (set from the console, API, Telnet or the webhook).";
                o.Text = string.Join("\n", names); o.Caption = Clean(w.Caption, 120); break;
            }
            case "wayfinding":
            {
                var rows = Lines(w.Text, 8, 60);
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^(left|right|up|down|ahead|back|upstairs|downstairs|lift|←|→|↑|↓|↖|↗|↙|↘)\s+\S", RegexOptions.IgnoreCase)) return $"Start each line with the way (left, right, ahead, back, upstairs, downstairs, lift or an arrow), e.g. \"left Toilets\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type the places, one per line, e.g. \"left Toilets\".";
                o.Text = string.Join("\n", rows); break;
            }
            case "gauge":
                o.Name = Clean(w.Name, 40); if (o.Name.Length == 0) return "Name the value to show (e.g. Solar power).";
                o.Base = Clean(w.Base, 8);
                var gm = Regex.Match(Clean(w.Text, 40), @"^\s*(-?\d+(\.\d+)?)\s*(?:-|to|–)\s*(-?\d+(\.\d+)?)\s*$");
                if (!gm.Success || double.Parse(gm.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture) <= double.Parse(gm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)) return "Type the range as \"0 - 100\".";
                o.Text = gm.Groups[1].Value + "-" + gm.Groups[3].Value; break;
            case "spotlight":
                o.Name = Clean(w.Name, 40); if (!isPicture(o.Name)) return "Choose the picture from the media library.";
                o.Text = string.Join("\n", Lines(w.Text, 4, 200)); if (o.Text.Length == 0) return "Type the name and a line or two (e.g. Employee of the month).";
                break;
            case "testimonial":
            {
                var rows = Lines(w.Text, 40, 400); if (rows.Count == 0) return "Type what customers said, one per line, with \" — name\" at the end.";
                o.Text = string.Join("\n", rows); o.Every = Math.Clamp(w.Every <= 0 ? 12 : w.Every, 4, 600); break;
            }
            case "status":
            {
                o.Name = Clean(w.Name, 40); if (o.Name.Length == 0) return "Name the value that holds the status (e.g. Shop).";
                var rows = Lines(w.Text, 10, 80);
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^[^=]{1,40}=\s*(green|amber|red|blue|grey|gray)(\s*,\s*.+)?$", RegexOptions.IgnoreCase)) return $"Write each line as \"Open = green, Come in!\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type the states, e.g. \"Open = green, Come in!\" and \"Closed = red, Back at 2 pm\".";
                o.Text = string.Join("\n", rows); break;
            }
            case "deadlines":
            {
                var rows = Lines(w.Text, 12, 80);
                foreach (var r in rows) if (!Regex.IsMatch(r, @"^(20\d\d)-(0[1-9]|1[0-2])-([0-2]\d|3[01])\s+\S")) return $"Write each line as \"2027-03-31 Year-end close\". This one does not fit: {r}";
                if (rows.Count == 0) return "Type the dates, one per line, e.g. \"2027-03-31 Year-end close\".";
                o.Text = string.Join("\n", rows); break;
            }
            case "pricetag":
            {
                o.Text = Clean(w.Text, 80); if (o.Text.Length == 0) return "Type the product name.";
                o.Base = Clean(w.Base, 4);
                double Num(string? s) => double.TryParse((s ?? "").Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : -1;
                var now = Num(w.To); var was = Num(w.DoneText);
                if (now <= 0) return "Type the price.";
                if (was >= 0 && was <= now && Clean(w.DoneText, 20).Length > 0) return "The old price must be higher than the new one (or leave it empty).";
                o.To = Clean(w.To, 20); o.DoneText = was > now ? Clean(w.DoneText, 20) : "";
                o.Name = Clean(w.Name, 40); if (o.Name.Length > 0 && !isPicture(o.Name)) o.Name = "";   // an optional picture
                break;
            }
            case "greet":
            {
                var rows = Lines(w.Text, 20, 60); o.Text = string.Join("\n", rows.Count > 0 ? rows : new List<string> { "Welcome", "സ്വാഗതം", "स्वागत है", "வரவேற்கிறோம்", "أهلاً وسهلاً", "Bienvenue", "Willkommen", "歡迎", "ようこそ" });
                o.Every = Math.Clamp(w.Every <= 0 ? 3 : w.Every, 2, 60); break;
            }
        }
        return null;
    }
}
