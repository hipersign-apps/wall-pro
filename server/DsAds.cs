using System.Globalization;
using System.Text;

namespace WallPro;

// ---------- 18 Dec 2026 (Sign Pro R4, competitor plan row 11): selling ad space ----------

/// <summary>Who pays for adverts.</summary>
public class DsAdvertiser
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>Tax number (GSTIN, TRN…), printed on invoices.</summary>
    public string TaxId { get; set; } = "";
    public string Address { get; set; } = "";
    /// <summary>The customer's name in the ERP, for the invoice export (empty = the advertiser's name).</summary>
    public string ErpCustomer { get; set; } = "";
}

/// <summary>A booking: an advertiser's pictures or videos in a number of the ad break's slots, on some screens, for some days.</summary>
public class DsCampaign
{
    public string Id { get; set; } = "";
    public string Advertiser { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Pictures and videos from the media library; one plays in each slot, in turn.</summary>
    public List<string> Media { get; set; } = new();
    /// <summary>Seconds a picture shows (videos play to their end).</summary>
    public int Secs { get; set; } = 10;
    /// <summary>Slots booked in every ad break (share of time = Slots / the break's slots).</summary>
    public int Slots { get; set; } = 1;
    public string From { get; set; } = "";
    public string Until { get; set; } = "";
    /// <summary>Screen groups and screens; both empty = every screen.</summary>
    public List<string> Groups { get; set; } = new();
    public List<string> Players { get; set; } = new();
    /// <summary>draft, pending (waiting for approval), approved, rejected.</summary>
    public string Status { get; set; } = "draft";
    public string By { get; set; } = "";
    public string ApprovedBy { get; set; } = "";
    public string Note { get; set; } = "";
    /// <summary>Discount in % on the price card.</summary>
    public double Discount { get; set; }
    /// <summary>The price worked out when it was booked (kept as agreed even if the price card changes).</summary>
    public double Price { get; set; }
    public string Invoice { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.UtcNow;
    /// <summary>Send the proof-of-play report to the advertiser every Monday while it runs, and once at the end.</summary>
    public bool Report { get; set; } = true;
    public string ReportSent { get; set; } = "";
}

public class DsAdRate { public string Group { get; set; } = ""; public double PerSlotDay { get; set; } }
public class DsAdInvoice
{
    public string Id { get; set; } = "";
    public string No { get; set; } = "";
    public string Campaign { get; set; } = "";
    public string Advertiser { get; set; } = "";
    public string Date { get; set; } = "";
    public double Net { get; set; }
    public double Tax { get; set; }
    public double Total { get; set; }
    public string Currency { get; set; } = "INR";
    public string Text { get; set; } = "";
    public bool Exported { get; set; }
}

/// <summary>The ad break and the price card.</summary>
public class DsAdSettings
{
    /// <summary>Slots in each ad break; a campaign books some of them. All booked = sold out.</summary>
    public int Slots { get; set; } = 6;
    public string Currency { get; set; } = "INR";
    /// <summary>Price for one slot on one screen for one day; per screen group, "" = every other screen.</summary>
    public List<DsAdRate> Rates { get; set; } = new() { new DsAdRate { Group = "", PerSlotDay = 50 } };
    public double TaxPct { get; set; } = 18;
    public string TaxName { get; set; } = "GST";
    public string InvoicePrefix { get; set; } = "AD-";
    public int NextInvoice { get; set; } = 1;
    /// <summary>The ERP item code for advertising on invoices exported to the ERP.</summary>
    public string ErpItem { get; set; } = "Digital Signage Advertising";
    /// <summary>Who sells: printed on invoices and reports.</summary>
    public string Seller { get; set; } = "";
    /// <summary>Campaigns need approval before they play (people who may approve publish straight away).</summary>
    public bool Approval { get; set; } = true;
}

public static class DsAds
{
    public static DateTime? Day(string s) => DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    public static bool Holds(DsCampaign c) => c.Status is "approved" or "pending";

    /// <summary>The screens a campaign reaches.</summary>
    public static List<DsPlayer> Screens(Store s, DsCampaign c) => s.DsPlayers.Where(p => DigitalSignage.Targets(c.Players, c.Groups, p)).ToList();

    /// <summary>Two campaigns can meet on a screen on a day.</summary>
    static bool Meet(Store s, DsCampaign a, DsCampaign b)
    {
        var a0 = Day(a.From); var a1 = Day(a.Until); var b0 = Day(b.From); var b1 = Day(b.Until);
        if (a0 == null || a1 == null || b0 == null || b1 == null || a1 < b0 || b1 < a0) return false;
        var sa = Screens(s, a).Select(p => p.Id).ToHashSet();
        return Screens(s, b).Any(p => sa.Contains(p.Id)) || (sa.Count == 0 && Screens(s, b).Count == 0);
    }

    /// <summary>The fullest screen and day for this booking: slots taken by others there, and where.</summary>
    public static (int taken, string where, string day) Busiest(Store s, DsCampaign c)
    {
        var d0 = Day(c.From); var d1 = Day(c.Until); if (d0 == null || d1 == null) return (0, "", "");
        var mine = Screens(s, c); var others = s.Settings.DsCampaigns.Where(x => x.Id != c.Id && Holds(x) && Meet(s, c, x)).ToList();
        int best = 0; string where = "", when = "";
        foreach (var p in mine)
            for (var d = d0.Value; d <= d1.Value; d = d.AddDays(1))
            {
                var dd = d; var n = others.Where(x => Day(x.From) <= dd && Day(x.Until) >= dd && DigitalSignage.Targets(x.Players, x.Groups, p)).Sum(x => x.Slots);
                if (n > best) { best = n; where = p.Name; when = d.ToString("yyyy-MM-dd"); }
            }
        return (best, where, when);
    }

    /// <summary>Price on the card: slots × screens × days × the rate of each screen's dearest group, less the discount.</summary>
    public static (double net, int screens, int days) Quote(Store s, DsCampaign c)
    {
        var st = s.Settings.DsAds; var d0 = Day(c.From); var d1 = Day(c.Until);
        if (d0 == null || d1 == null || d1 < d0) return (0, 0, 0);
        var days = (int)(d1.Value - d0.Value).TotalDays + 1; var scr = Screens(s, c);
        double sum = 0;
        foreach (var p in scr)
        {
            var r = st.Rates.Where(x => x.Group.Length > 0 && p.Groups.Contains(x.Group, StringComparer.OrdinalIgnoreCase)).Select(x => x.PerSlotDay).DefaultIfEmpty(st.Rates.FirstOrDefault(x => x.Group.Length == 0)?.PerSlotDay ?? 0).Max();
            sum += r * c.Slots * days;
        }
        return (Math.Round(sum * (1 - Math.Clamp(c.Discount, 0, 100) / 100), 2), scr.Count, days);
    }

    /// <summary>Booked slots per screen group and day, for the booking calendar.</summary>
    public static object Calendar(Store s, DateTime from, int days)
    {
        var groups = s.DsPlayers.SelectMany(p => p.Groups).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        var rows = new List<object>();
        IEnumerable<(string name, List<DsPlayer> ps)> Rows() { foreach (var g in groups) yield return (g, s.DsPlayers.Where(p => p.Groups.Contains(g, StringComparer.OrdinalIgnoreCase)).ToList()); var none = s.DsPlayers.Where(p => p.Groups.Count == 0).ToList(); if (none.Count > 0) yield return ("(no group)", none); }
        var camps = s.Settings.DsCampaigns.Where(Holds).ToList();
        foreach (var (name, ps) in Rows())
        {
            var cells = new List<object>();
            for (var i = 0; i < days; i++)
            {
                var d = from.AddDays(i);
                // A group's fill on a day is its fullest screen's.
                var on = camps.Where(c => Day(c.From) <= d && Day(c.Until) >= d).ToList();
                var max = ps.Select(p => on.Where(c => DigitalSignage.Targets(c.Players, c.Groups, p)).Sum(c => c.Slots)).DefaultIfEmpty(0).Max();
                var pend = ps.Select(p => on.Where(c => c.Status == "pending" && DigitalSignage.Targets(c.Players, c.Groups, p)).Sum(c => c.Slots)).DefaultIfEmpty(0).Max();
                cells.Add(new { day = d.ToString("yyyy-MM-dd"), booked = max, pending = pend, campaigns = on.Where(c => ps.Any(p => DigitalSignage.Targets(c.Players, c.Groups, p))).Select(c => c.Id) });
            }
            rows.Add(new { group = name, screens = ps.Count, cells });
        }
        return new { slots = s.Settings.DsAds.Slots, from = from.ToString("yyyy-MM-dd"), days, rows };
    }

    /// <summary>The ad break for one screen today: the slots of each campaign that plays here, shared out in turn
    /// (A B C A B A…). Each slot becomes a picture or video item that rotates through the campaign's files.</summary>
    public static List<DsItem> Expand(Store s, DsItem br, DsPlayer? p)
    {
        var today = p != null ? DigitalSignage.LocalNow(p).Date : DateTime.Today;
        var camps = s.Settings.DsCampaigns.Where(c => c.Status == "approved" && Day(c.Until) >= today.AddDays(-1) && Day(c.From) <= today.AddDays(1) && (p == null || DigitalSignage.Targets(c.Players, c.Groups, p)))
            .Select(c => (c, media: c.Media.Where(m => s.Sources.Any(x => x.Id == m && !MediaInfo.Expired(x))).ToList())).Where(x => x.media.Count > 0).OrderBy(x => x.c.Created).ToList();
        var left = camps.ToDictionary(x => x.c.Id, x => x.c.Slots); var cap = Math.Clamp(s.Settings.DsAds.Slots, 1, 60); var outp = new List<DsItem>();
        while (outp.Count < cap && left.Values.Any(v => v > 0))
            foreach (var (c, media) in camps)
            {
                if (outp.Count >= cap || left[c.Id] <= 0) continue;
                left[c.Id]--; var adv = s.Settings.DsAdvertisers.FirstOrDefault(a => a.Id == c.Advertiser)?.Name ?? "";
                outp.Add(new DsItem { Id = $"ad{c.Id}x{outp.Count}", Kind = "media", Src = media[0], Rot = media.Count > 1 ? media : null, Camp = c.Id, Title = (adv.Length > 0 ? adv + " · " : "") + c.Name,
                    Secs = c.Secs, Transition = br.Transition, Fit = br.Fit, Mute = br.Mute, From = c.From, Until = c.Until, Proof = true });
            }
        return outp;
    }

    /// <summary>Plays of a campaign from the proof-of-play files: per day and screen.</summary>
    public static (int plays, long secs, SortedDictionary<string, int> perDay, Dictionary<string, int> perScreen) Plays(string dir, DsCampaign c)
    {
        var perDay = new SortedDictionary<string, int>(); var perScreen = new Dictionary<string, int>(); int n = 0; long secs = 0;
        var d0 = Day(c.From); var d1 = Day(c.Until); if (d0 == null || d1 == null) return (0, 0, perDay, perScreen);
        var key = "ad:" + c.Id;
        for (var d = d0.Value.AddDays(-1); d <= d1.Value.AddDays(1) && d <= DateTime.Today.AddDays(1); d = d.AddDays(1))
        {
            var f = Path.Combine(dir, $"plays-{d:yyyy-MM-dd}.jsonl"); if (!File.Exists(f)) continue;
            string[] lines; try { using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var sr = new StreamReader(fs); lines = sr.ReadToEnd().Split('\n'); } catch { continue; }
            foreach (var line in lines)
            {
                if (!line.Contains(key)) continue;
                System.Text.Json.Nodes.JsonObject? o; try { o = System.Text.Json.Nodes.JsonNode.Parse(line) as System.Text.Json.Nodes.JsonObject; } catch { continue; }
                if (o == null || (string?)o["i"] != key || !DateTime.TryParse((string?)o["t"], null, DateTimeStyles.RoundtripKind, out var t)) continue;
                var day = t.ToLocalTime().ToString("yyyy-MM-dd"); if (string.CompareOrdinal(day, c.From) < 0 || string.CompareOrdinal(day, c.Until) > 0) continue;
                n++; secs += (int?)o["s"] ?? 0; perDay[day] = perDay.GetValueOrDefault(day) + 1; var pid = (string?)o["p"] ?? ""; perScreen[pid] = perScreen.GetValueOrDefault(pid) + 1;
            }
        }
        return (n, secs, perDay, perScreen);
    }

    static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
    /// <summary>The advertiser's proof-of-play report (printable page; also the e-mail attachment).</summary>
    public static string ReportHtml(Store s, string dir, DsCampaign c)
    {
        var adv = s.Settings.DsAdvertisers.FirstOrDefault(a => a.Id == c.Advertiser); var st = s.Settings.DsAds;
        var (n, secs, perDay, perScreen) = Plays(dir, c);
        var names = s.DsPlayers.ToDictionary(p => p.Id, p => p.Name);
        var sb = new StringBuilder();
        sb.Append($"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Proof of play · {H(c.Name)}</title><style>body{{font:14px/1.5 system-ui,sans-serif;margin:32px;color:#18202c}}h1{{margin:0 0 4px;font-size:22px}}.m{{color:#5d6b80}}table{{border-collapse:collapse;margin:12px 0;min-width:340px}}td,th{{border-bottom:1px solid #dfe5ee;padding:5px 10px;text-align:left}}th{{color:#5d6b80;font-weight:600}}.big{{display:flex;gap:28px;margin:18px 0}}.big b{{display:block;font-size:26px}}</style></head><body>");
        sb.Append($"<h1>Proof of play: {H(c.Name)}</h1><div class=\"m\">{H(adv?.Name)} · {H(c.From)} to {H(c.Until)}{(st.Seller.Length > 0 ? " · " + H(st.Seller) : "")}</div>");
        sb.Append($"<div class=\"big\"><div><b>{n:N0}</b>plays</div><div><b>{secs / 3600.0:0.0} h</b>on screen</div><div><b>{perScreen.Count}</b>screens</div><div><b>{c.Slots}</b>of {st.Slots} slots in each break</div></div>");
        sb.Append("<h3>By day</h3><table><tr><th>Day</th><th>Plays</th></tr>"); foreach (var (d, k) in perDay) sb.Append($"<tr><td>{H(d)}</td><td>{k:N0}</td></tr>"); sb.Append("</table>");
        sb.Append("<h3>By screen</h3><table><tr><th>Screen</th><th>Plays</th></tr>"); foreach (var (p, k) in perScreen.OrderByDescending(x => x.Value)) sb.Append($"<tr><td>{H(names.GetValueOrDefault(p, p))}</td><td>{k:N0}</td></tr>"); sb.Append("</table>");
        sb.Append($"<p class=\"m\">Counted by each screen as it played, and sent to the controller. Made {DateTime.Now:d MMM yyyy HH:mm}.</p></body></html>");
        return sb.ToString();
    }

    /// <summary>An invoice for an approved campaign at its agreed price.</summary>
    public static DsAdInvoice MakeInvoice(Store s, DsCampaign c)
    {
        var st = s.Settings.DsAds; var adv = s.Settings.DsAdvertisers.FirstOrDefault(a => a.Id == c.Advertiser);
        var (_, screens, days) = Quote(s, c);
        var tax = Math.Round(c.Price * st.TaxPct / 100, 2);
        var inv = new DsAdInvoice { Id = Store.NewId("ai"), No = st.InvoicePrefix + st.NextInvoice.ToString("0000"), Campaign = c.Id, Advertiser = c.Advertiser, Date = DateTime.Now.ToString("yyyy-MM-dd"),
            Net = c.Price, Tax = tax, Total = c.Price + tax, Currency = st.Currency, Text = $"Advertising: {c.Name}, {c.Slots} slot(s) of {st.Slots}, {screens} screen(s), {days} day(s), {c.From} to {c.Until}" };
        st.NextInvoice++; c.Invoice = inv.Id; s.Settings.DsAdInvoices.Add(inv); s.SaveSettings(s.Settings);
        return inv;
    }
    static string Csv(string? x) => "\"" + (x ?? "").Replace("\"", "\"\"") + "\"";
    public static string InvoicesCsv(Store s, IEnumerable<DsAdInvoice> list)
    {
        var sb = new StringBuilder("Invoice,Date,Customer,Tax ID,Item,Description,Net,Tax,Total,Currency\n");
        foreach (var i in list) { var a = s.Settings.DsAdvertisers.FirstOrDefault(x => x.Id == i.Advertiser);
            sb.Append(string.Join(",", Csv(i.No), Csv(i.Date), Csv(a?.ErpCustomer is { Length: > 0 } e ? e : a?.Name), Csv(a?.TaxId), Csv(s.Settings.DsAds.ErpItem), Csv(i.Text), i.Net.ToString(CultureInfo.InvariantCulture), i.Tax.ToString(CultureInfo.InvariantCulture), i.Total.ToString(CultureInfo.InvariantCulture), Csv(i.Currency))).Append('\n'); }
        return sb.ToString();
    }
    /// <summary>Sales invoices in ERPNext's shape (Data Import or POST /api/resource/Sales Invoice).</summary>
    public static object InvoicesErp(Store s, IEnumerable<DsAdInvoice> list) => list.Select(i =>
    {
        var a = s.Settings.DsAdvertisers.FirstOrDefault(x => x.Id == i.Advertiser); var st = s.Settings.DsAds;
        return new { doctype = "Sales Invoice", customer = a?.ErpCustomer is { Length: > 0 } e ? e : a?.Name ?? "", posting_date = i.Date, currency = i.Currency, remarks = i.No + " · " + i.Text, po_no = i.No,
            items = new[] { new { item_code = st.ErpItem, description = i.Text, qty = 1, rate = i.Net } },
            taxes = st.TaxPct > 0 ? new object[] { new { charge_type = "On Net Total", description = $"{st.TaxName} {st.TaxPct}%", rate = st.TaxPct } } : Array.Empty<object>() };
    }).ToList();
}
