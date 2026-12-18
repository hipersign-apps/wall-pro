// Hipersign cloud portal: billing (Sign Pro Cloud phase D, Sign Pro R2, 18 Dec 2026).
//
// Hipersign bills its Sign Pro Cloud customers per player licence, yearly or monthly (monthly = the yearly price / 10,
// as decided in the cloud plan). An invoice is made for the next period; its payment link comes from Razorpay (rupees,
// UPI, cards, net banking) or Stripe (other currencies), and the gateway's signed webhook marks it paid. Paying moves the
// customer's plan end date on, and the licence order with it. A daily round makes renewal invoices before the end date
// and, only if the owner turns it on, suspends a customer whose grace period after the end date is over.
//
// The gateway keys are typed by an owner on the portal's Billing page, kept encrypted on disk (billing.key next to the
// data, readable by the portal only) and never sent back to a browser.
//
// For tests: RAZORPAY_API and STRIPE_API point the gateway calls elsewhere.
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

public class BillingSettings
{
    public string Company { get; set; } = "Hipersign";
    public string Address { get; set; } = "";
    public string TaxId { get; set; } = "";          // GSTIN / TRN printed on invoices
    public string Footer { get; set; } = "Thank you for choosing Hipersign Sign Pro Cloud.";
    public string Prefix { get; set; } = "HSC";
    public Dictionary<string, int> NextNo { get; set; } = new();   // per year
    /// <summary>Yearly price per player licence, per edition and currency (in the currency's units, e.g. 60 = USD 60.00).</summary>
    public Dictionary<string, Dictionary<string, decimal>> Prices { get; set; } = new()
    {
        ["standard"] = new() { ["USD"] = 60, ["INR"] = 5100 },
        ["pro"] = new() { ["USD"] = 96, ["INR"] = 8200 },
        ["enterprise"] = new() { ["USD"] = 144, ["INR"] = 12300 },
    };
    public Dictionary<string, TaxRule> Taxes { get; set; } = new() { ["INR"] = new() { Name = "GST", Rate = 18 } };
    public int RenewDays { get; set; } = 15;      // renewal invoice this many days before the end date
    public int GraceDays { get; set; } = 15;      // after the end date, before "overdue" becomes "grace over"
    public bool SuspendAfterGrace { get; set; }   // off unless an owner turns it on
    public string PublicUrl { get; set; } = "https://signpro.hipersign.com";
    public string RazorpayKeyId { get; set; } = "";
    public string? RazorpaySecret { get; set; }        // encrypted
    public string? RazorpayWebhookSecret { get; set; } // encrypted
    public string? StripeSecret { get; set; }          // encrypted
    public string? StripeWebhookSecret { get; set; }   // encrypted
}
public class TaxRule { public string Name { get; set; } = ""; public decimal Rate { get; set; } }
public class Invoice
{
    public string Id { get; set; } = ""; public string No { get; set; } = ""; public string Client { get; set; } = ""; public string Company { get; set; } = "";
    public string Email { get; set; } = ""; public string Phone { get; set; } = ""; public string Contact { get; set; } = "";
    public string Currency { get; set; } = "USD"; public string Tier { get; set; } = "standard"; public int Screens { get; set; } public string Cycle { get; set; } = "year";
    public string From { get; set; } = ""; public string To { get; set; } = "";
    /// <summary>Amounts in the currency's smallest unit (paise, cents).</summary>
    public long Unit { get; set; } public long Subtotal { get; set; } public string TaxName { get; set; } = ""; public decimal TaxRate { get; set; } public long Tax { get; set; } public long Total { get; set; }
    public string Status { get; set; } = "open";   // open, paid, void
    public string Created { get; set; } = ""; public string Due { get; set; } = ""; public string By { get; set; } = "";
    public string Gateway { get; set; } = ""; public string LinkId { get; set; } = ""; public string LinkUrl { get; set; } = "";
    public string? PaidAt { get; set; } public string PaidRef { get; set; } = ""; public string PaidBy { get; set; } = ""; public string Note { get; set; } = "";
}

public class Billing
{
    public static readonly string[] Currencies = { "INR", "USD", "EUR", "GBP", "AED", "SAR", "QAR", "SGD" };
    readonly string _dir; readonly byte[] _key; readonly object _gate = new();
    public BillingSettings Set { get; private set; }
    public List<Invoice> Invoices { get; private set; }
    static readonly JsonSerializerOptions Jo = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
    static string RazorpayApi => Environment.GetEnvironmentVariable("RAZORPAY_API") is { Length: > 0 } v ? v.TrimEnd('/') : "https://api.razorpay.com";
    static string StripeApi => Environment.GetEnvironmentVariable("STRIPE_API") is { Length: > 0 } v ? v.TrimEnd('/') : "https://api.stripe.com";

    public Billing(string dir)
    {
        _dir = dir;
        var kf = Path.Combine(dir, "billing.key");
        if (!File.Exists(kf)) { File.WriteAllBytes(kf, RandomNumberGenerator.GetBytes(32)); try { File.SetUnixFileMode(kf, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { } }
        _key = File.ReadAllBytes(kf);
        Set = Load<BillingSettings>("billing.json"); Invoices = Load<List<Invoice>>("invoices.json");
    }
    T Load<T>(string f) where T : new() { var p = Path.Combine(_dir, f); try { return File.Exists(p) ? JsonSerializer.Deserialize<T>(File.ReadAllText(p), Jo) ?? new T() : new T(); } catch { return new T(); } }
    void Save<T>(string f, T v) { var p = Path.Combine(_dir, f); File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(v, Jo)); File.Move(p + ".tmp", p, true); }
    public void SaveSettings() { lock (_gate) Save("billing.json", Set); }
    public void SaveInvoices() { lock (_gate) Save("invoices.json", Invoices); }

    // ---------- secrets ----------
    public string Seal(string plain)
    {
        var nonce = RandomNumberGenerator.GetBytes(12); var pt = Encoding.UTF8.GetBytes(plain); var ct = new byte[pt.Length]; var tag = new byte[16];
        using var g = new AesGcm(_key, 16); g.Encrypt(nonce, pt, ct, tag);
        return Convert.ToBase64String(nonce.Concat(tag).Concat(ct).ToArray());
    }
    public string? Open(string? sealedText)
    {
        if (string.IsNullOrEmpty(sealedText)) return null;
        try { var b = Convert.FromBase64String(sealedText); var pt = new byte[b.Length - 28]; using var g = new AesGcm(_key, 16); g.Decrypt(b[..12], b[28..], b[12..28], pt); return Encoding.UTF8.GetString(pt); }
        catch { return null; }
    }
    public bool RazorpayOn => Set.RazorpayKeyId.Length > 0 && Open(Set.RazorpaySecret) is { Length: > 0 };
    public bool StripeOn => Open(Set.StripeSecret) is { Length: > 0 };
    public string GatewayFor(string currency) => currency == "INR" ? (RazorpayOn ? "razorpay" : StripeOn ? "stripe" : "") : (StripeOn ? "stripe" : RazorpayOn ? "razorpay" : "");

    // ---------- money ----------
    public static long Minor(decimal units) => (long)Math.Round(units * 100m, MidpointRounding.AwayFromZero);
    public static string Money(long minor, string cur) => cur + " " + (minor / 100m).ToString("#,##0.00", System.Globalization.CultureInfo.InvariantCulture);
    public decimal? Yearly(string tier, string cur) => Set.Prices.TryGetValue(tier, out var t) && t.TryGetValue(cur, out var p) && p > 0 ? p : null;

    /// <summary>Makes the invoice for a customer's next period (from its plan end date, or today if that has passed).</summary>
    public (Invoice? inv, string? err) Make(string client, PClientView c, string by, string? note = null)
    {
        if (c.Tier is not ("standard" or "pro" or "enterprise")) return (null, "Only paid editions are invoiced.");
        if (!Currencies.Contains(c.Currency)) return (null, "Choose the customer's currency first.");
        var y = Yearly(c.Tier, c.Currency); if (y == null) return (null, $"There is no {c.Currency} price for this edition: set it on the Billing page.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var end = DateOnly.TryParseExact(c.Until ?? "", "yyyy-MM-dd", out var u) ? u : today.AddDays(-1);
        var from = end >= today ? end.AddDays(1) : today;
        lock (_gate)
        {
            // One open invoice per period: a second press gives the same invoice back.
            var same = Invoices.FirstOrDefault(i => i.Client == client && i.Status != "void" && i.From == from.ToString("yyyy-MM-dd"));
            if (same != null) return (same, null);
            var to = (c.Cycle == "month" ? from.AddMonths(1) : from.AddYears(1)).AddDays(-1);
            var unit = Minor(c.Cycle == "month" ? y.Value / 10m : y.Value);
            var sub = unit * c.Screens; var tr = Set.Taxes.TryGetValue(c.Currency, out var t) ? t : new TaxRule();
            var tax = (long)Math.Round(sub * tr.Rate / 100m, MidpointRounding.AwayFromZero);
            var year = DateTime.UtcNow.Year.ToString(); var n = Set.NextNo.TryGetValue(year, out var nn) ? nn : 1; Set.NextNo[year] = n + 1; SaveSettings();
            var inv = new Invoice
            {
                Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant(), No = $"{Set.Prefix}-{year}-{n:0000}", Client = client, Company = c.Company, Email = c.Email, Phone = c.Phone, Contact = c.Contact,
                Currency = c.Currency, Tier = c.Tier, Screens = c.Screens, Cycle = c.Cycle, From = from.ToString("yyyy-MM-dd"), To = to.ToString("yyyy-MM-dd"),
                Unit = unit, Subtotal = sub, TaxName = tr.Name, TaxRate = tr.Rate, Tax = tax, Total = sub + tax,
                Created = DateTime.UtcNow.ToString("o"), Due = (from > today ? from : today.AddDays(7)).ToString("yyyy-MM-dd"), By = by, Note = note ?? ""
            };
            Invoices.Add(inv); SaveInvoices(); return (inv, null);
        }
    }

    /// <summary>A payment link for an open invoice, from the gateway for its currency.</summary>
    public async Task<string?> Link(Invoice inv)
    {
        if (inv.Status != "open") return "This invoice is not open.";
        if (inv.LinkUrl.Length > 0) return null;
        var gw = GatewayFor(inv.Currency); if (gw == "") return "No payment gateway is set up: an owner adds the Razorpay or Stripe keys on the Billing page.";
        var what = $"Hipersign Sign Pro Cloud {TierName(inv.Tier)}: {inv.Screens} player licence{(inv.Screens == 1 ? "" : "s")}, {inv.From} to {inv.To} (invoice {inv.No})";
        try
        {
            if (gw == "razorpay")
            {
                var req = new HttpRequestMessage(HttpMethod.Post, RazorpayApi + "/v1/payment_links");
                req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(Set.RazorpayKeyId + ":" + Open(Set.RazorpaySecret))));
                var phone = new string(inv.Phone.Where(char.IsDigit).ToArray());
                req.Content = new StringContent(JsonSerializer.Serialize(new
                {
                    amount = inv.Total, currency = inv.Currency, accept_partial = false, reference_id = inv.No, description = what.Length > 2048 ? what[..2048] : what,
                    customer = new { name = inv.Contact.Length > 0 ? inv.Contact : inv.Company, email = inv.Email, contact = phone.Length >= 8 ? "+" + phone : null },
                    notify = new { sms = true, email = true }, reminder_enable = true,
                    callback_url = Set.PublicUrl.TrimEnd('/') + "/pay/done", callback_method = "get",
                    notes = new { invoice = inv.No, client = inv.Client }
                }, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }), Encoding.UTF8, "application/json");
                var r = await Http.SendAsync(req); var j = JsonNode.Parse(await r.Content.ReadAsStringAsync());
                if (!r.IsSuccessStatusCode) return "Razorpay: " + (j?["error"]?["description"]?.GetValue<string>() ?? ((int)r.StatusCode).ToString());
                inv.LinkId = j!["id"]!.GetValue<string>(); inv.LinkUrl = j["short_url"]!.GetValue<string>();
            }
            else
            {
                var sk = Open(Set.StripeSecret)!;
                async Task<JsonNode> Post(string path, Dictionary<string, string> f)
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, StripeApi + path) { Content = new FormUrlEncodedContent(f) };
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sk);
                    var r = await Http.SendAsync(req); var j = JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
                    if (!r.IsSuccessStatusCode) throw new Exception("Stripe: " + (j["error"]?["message"]?.GetValue<string>() ?? ((int)r.StatusCode).ToString()));
                    return j;
                }
                // A price for exactly this invoice, then a payment link for it (a link does not run out, unlike a checkout).
                var price = await Post("/v1/prices", new() { ["currency"] = inv.Currency.ToLowerInvariant(), ["unit_amount"] = inv.Total.ToString(), ["product_data[name]"] = what.Length > 250 ? what[..250] : what });
                var link = await Post("/v1/payment_links", new()
                {
                    ["line_items[0][price]"] = price["id"]!.GetValue<string>(), ["line_items[0][quantity]"] = "1",
                    ["metadata[invoice]"] = inv.No, ["metadata[client]"] = inv.Client,
                    ["after_completion[type]"] = "redirect", ["after_completion[redirect][url]"] = Set.PublicUrl.TrimEnd('/') + "/pay/done",
                });
                inv.LinkId = link["id"]!.GetValue<string>(); inv.LinkUrl = link["url"]!.GetValue<string>();
            }
            inv.Gateway = gw; SaveInvoices(); return null;
        }
        catch (Exception e) { return e.Message; }
    }

    // ---------- gateway webhooks ----------
    static bool HexEq(string a, string b) => a.Length == b.Length && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a.ToLowerInvariant()), Encoding.ASCII.GetBytes(b.ToLowerInvariant()));
    static string Hmac(string key, string text) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    /// <summary>Razorpay: X-Razorpay-Signature is the HMAC-SHA256 of the body with the webhook secret. Returns the paid
    /// invoice (or null when the event is not a payment of ours).</summary>
    public (Invoice? inv, string? err) Razorpay(string body, string? sig)
    {
        var sec = Open(Set.RazorpayWebhookSecret); if (sec == null) return (null, "no webhook secret");
        if (sig == null || !HexEq(Hmac(sec, body), sig)) return (null, "bad signature");
        var j = JsonNode.Parse(body); if (j?["event"]?.GetValue<string>() != "payment_link.paid") return (null, null);
        var pl = j["payload"]?["payment_link"]?["entity"]; var id = pl?["id"]?.GetValue<string>(); var refNo = pl?["reference_id"]?.GetValue<string>();
        var pay = j["payload"]?["payment"]?["entity"]?["id"]?.GetValue<string>() ?? id ?? "";
        lock (_gate)
        {
            var inv = Invoices.FirstOrDefault(i => i.LinkId == id && id != null) ?? Invoices.FirstOrDefault(i => i.No == refNo);
            if (inv == null) return (null, "unknown invoice");
            var amt = pl?["amount_paid"]?.GetValue<long>() ?? pl?["amount"]?.GetValue<long>() ?? 0;
            if (amt < inv.Total) return (null, "amount paid is less than the invoice");
            return inv.Status == "open" ? (Paid(inv, "razorpay " + pay, "Razorpay"), null) : (inv, null);
        }
    }
    /// <summary>Stripe: Stripe-Signature "t=…,v1=…" is the HMAC-SHA256 of "t.body" with the endpoint secret; at most 5
    /// minutes old.</summary>
    public (Invoice? inv, string? err) Stripe(string body, string? header)
    {
        var sec = Open(Set.StripeWebhookSecret); if (sec == null) return (null, "no webhook secret");
        if (header == null) return (null, "bad signature");
        var parts = header.Split(',').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToList();
        var t = parts.FirstOrDefault(p => p[0] == "t")?[1]; var v1 = parts.Where(p => p[0] == "v1").Select(p => p[1]).ToList();
        if (t == null || !long.TryParse(t, out var ts) || Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ts) > 300) return (null, "bad signature");
        var want = Hmac(sec, t + "." + body); if (!v1.Any(v => HexEq(v, want))) return (null, "bad signature");
        var j = JsonNode.Parse(body); if (j?["type"]?.GetValue<string>() != "checkout.session.completed") return (null, null);
        var o = j["data"]?["object"]; if (o?["payment_status"]?.GetValue<string>() != "paid") return (null, null);
        var link = o["payment_link"]?.GetValue<string>(); var no = o["metadata"]?["invoice"]?.GetValue<string>();
        lock (_gate)
        {
            var inv = Invoices.FirstOrDefault(i => i.LinkId == link && link != null) ?? Invoices.FirstOrDefault(i => i.No == no && no != null);
            if (inv == null) return (null, "unknown invoice");
            if ((o["amount_total"]?.GetValue<long>() ?? 0) < inv.Total) return (null, "amount paid is less than the invoice");
            return inv.Status == "open" ? (Paid(inv, "stripe " + (o["payment_intent"]?.GetValue<string>() ?? o["id"]?.GetValue<string>() ?? ""), "Stripe"), null) : (inv, null);
        }
    }
    /// <summary>Marks an invoice paid (the caller moves the plan on).</summary>
    public Invoice Paid(Invoice inv, string reference, string by)
    {
        inv.Status = "paid"; inv.PaidAt = DateTime.UtcNow.ToString("o"); inv.PaidRef = reference.Length > 120 ? reference[..120] : reference; inv.PaidBy = by; SaveInvoices(); return inv;
    }
    public static string TierName(string t) => t switch { "pro" => "Plus", "enterprise" => "Enterprise", _ => "Standard" };

    /// <summary>Where a customer stands: ok, renew (end date close), overdue (past it, within grace), grace-over.</summary>
    public string State(string client, string? until)
    {
        if (!DateOnly.TryParseExact(until ?? "", "yyyy-MM-dd", out var u)) return "ok";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (u >= today) return u.DayNumber - today.DayNumber <= Set.RenewDays ? "renew" : "ok";
        return today.DayNumber - u.DayNumber <= Set.GraceDays ? "overdue" : "grace-over";
    }

    /// <summary>A printable invoice (HTML; the browser's Print → PDF makes the file).</summary>
    public string Html(Invoice i)
    {
        string E(string s) => System.Net.WebUtility.HtmlEncode(s ?? "");
        var paidAt = i.PaidAt ?? "";
        var stamp = i.Status == "paid" ? "<div class=\"stamp\">PAID " + E(paidAt.Length >= 10 ? paidAt[..10] : paidAt) + "</div>" : i.Status == "void" ? "<div class=\"stamp void\">VOID</div>" : "";
        var taxId = Set.TaxId.Length > 0 ? "<div>Tax ID: " + E(Set.TaxId) + "</div>" : "";
        var taxRow = i.Tax > 0 ? "<tr><td colspan=\"3\" class=\"r\">" + E(i.TaxName) + " " + i.TaxRate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%</td><td class=\"r\">" + E(Money(i.Tax, i.Currency)) + "</td></tr>" : "";
        var pay = i.Status == "open" && i.LinkUrl.Length > 0 ? "<div class=\"pay\">Pay online: <a href=\"" + E(i.LinkUrl) + "\">" + E(i.LinkUrl) + "</a></div>" : i.Status == "paid" ? "<div class=\"pay\">Paid " + E(paidAt) + " · " + E(i.PaidRef) + "</div>" : "";
        var addr = E(Set.Address).Replace("\n", "<br>");
        var cycle = i.Cycle == "month" ? "monthly" : "yearly";
        var date = i.Created.Length >= 10 ? i.Created[..10] : i.Created;
        var css = "body{font:14px/1.5 system-ui,Segoe UI,Arial,sans-serif;color:#0f1b33;max-width:820px;margin:30px auto;padding:0 24px}h1{font-size:26px;margin:0}" +
            ".top{display:flex;justify-content:space-between;gap:20px;border-bottom:2px solid #0b1b3f;padding-bottom:14px;margin-bottom:18px}.muted{color:#5b6780}" +
            "table{width:100%;border-collapse:collapse;margin:18px 0}th,td{padding:9px 8px;border-bottom:1px solid #e3e8f2;text-align:left}td.r,th.r{text-align:right}tfoot td{font-weight:600}" +
            ".stamp{display:inline-block;border:3px solid #047857;color:#047857;font-weight:800;padding:4px 12px;border-radius:6px;transform:rotate(-4deg);font-size:20px}.stamp.void{border-color:#b42318;color:#b42318}" +
            ".pay{margin-top:14px;padding:12px;background:#f4f6fb;border-radius:8px}@media print{.noprint{display:none}}";
        return $"""
<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Invoice {E(i.No)}</title><style>{css}</style></head><body>
<div class="top"><div><h1>{E(Set.Company)}</h1><div class="muted">{addr}</div>{taxId}</div>
<div style="text-align:right"><h1>Invoice</h1><div><b>{E(i.No)}</b></div><div class="muted">Date {E(date)} · Due {E(i.Due)}</div>{stamp}</div></div>
<div><b>Bill to</b><br>{E(i.Company)}<br>{E(i.Contact)}<br>{E(i.Email)} · {E(i.Phone)}<br><span class="muted">Console: {E(i.Client)}</span></div>
<table><thead><tr><th>Description</th><th class="r">Qty</th><th class="r">Unit price</th><th class="r">Amount</th></tr></thead><tbody>
<tr><td>Hipersign Sign Pro Cloud, {E(TierName(i.Tier))} edition: player licence, {cycle}<br><span class="muted">{E(i.From)} to {E(i.To)}</span></td><td class="r">{i.Screens}</td><td class="r">{E(Money(i.Unit, i.Currency))}</td><td class="r">{E(Money(i.Subtotal, i.Currency))}</td></tr>
</tbody><tfoot>{taxRow}<tr><td colspan="3" class="r">Total</td><td class="r">{E(Money(i.Total, i.Currency))}</td></tr></tfoot></table>
{pay}
<p class="muted" style="margin-top:24px">{E(Set.Footer)}</p><p class="noprint"><button onclick="print()">Print or save as PDF</button></p>
</body></html>
""";
    }
}
/// <summary>What billing needs to know about a customer.</summary>
public record PClientView(string Company, string Contact, string Email, string Phone, string Tier, int Screens, string? Until, string Currency, string Cycle);
