using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 13 Dec 2026, Sign Pro phase 2d (Private AI for signage, the yearly add-on), part 1: "Write my slide".
/// The user types what the slide is for ("Biryani offer 20% off today, red colours"); the AI on this controller (the
/// text model, or the vision model / Hipersign AI box, which writes too) chooses one of the designer's ready-made
/// slides and writes its words, in English, Malayalam, Tamil, Hindi or Arabic. The console fills the slide (design.js
/// templates, in the brand kit's colours unless colours were asked for) and opens it in the designer.
/// Without a running model, a quick built-in writer picks the slide and the words from the request itself (English
/// only), so the button always gives something to start from. Nothing leaves the controller.
/// </summary>
public class SignageAi
{
    readonly Ai _ai;
    readonly Licence _licence;
    public SignageAi(Ai ai, Licence licence) { _ai = ai; _licence = licence; }

    /// <summary>The designer's slides and their words, in the order the console fills them: texts go into the slide's
    /// text blocks in order, rows (name, price, note) into its price lists.</summary>
    public record Slot(string Id, string Name, string Texts, string Rows, int MaxRows);
    public static readonly Slot[] Slots =
    {
        new("offer", "Offer of the day (landscape)", "1 small line above (e.g. TODAY ONLY), 2 the big offer (e.g. 20% OFF, 3 words at most), 3 what it is on (one short sentence), 4 a button (e.g. Ask our staff)", "", 0),
        new("poster", "Offer poster (portrait screens)", "1 small line above, 2 the big offer (4 words at most), 3 what it is on and when", "", 0),
        new("menu3", "Menu with 3 dishes and pictures", "1 title, 2 a footer line (where to order, hours)", "exactly 3 dishes with prices", 3),
        new("menu6", "Price list in 2 columns", "1 title", "4 to 10 items with prices (note: a few words, may be empty)", 10),
        new("welcome", "Welcome a guest", "1 Welcome, 2 the guest's name and company, 3 a short friendly line", "", 0),
        new("notice", "Notice board", "1 NOTICE (or another label), 2 the headline, 3 the details (2 or 3 sentences)", "", 0),
        new("token", "Now serving (token number)", "1 Now serving, 2 the token (e.g. A 042), 3 the counter", "", 0),
        new("events", "Events today", "1 title", "the events: name = event, price = time (e.g. 14:00), note = place", 8),
        new("birthday", "Happy birthday", "1 Happy birthday!, 2 the person's name, 3 a short wish", "", 0),
        new("closed", "Holiday / closed notice", "1 the headline (e.g. We are closed on 25 December), 2 when it opens again", "", 0),
    };
    public static readonly Dictionary<string, string> Languages = new()
    { ["en"] = "English", ["ml"] = "Malayalam", ["ta"] = "Tamil", ["hi"] = "Hindi", ["ar"] = "Arabic" };

    /// <summary>Colours asked for in words: [main, second, accent, dark, light], as the templates use them.</summary>
    public static readonly Dictionary<string, string[]> Palettes = new()
    {
        ["red"] = new[] { "#b91c1c", "#7f1d1d", "#fbbf24", "#1c0a0a", "#ffffff" },
        ["green"] = new[] { "#166534", "#14532d", "#facc15", "#052e16", "#ffffff" },
        ["blue"] = new[] { "#1d4ed8", "#1e3a8a", "#fbbf24", "#0b1530", "#ffffff" },
        ["orange"] = new[] { "#ea580c", "#9a3412", "#fde047", "#1c0d05", "#ffffff" },
        ["yellow"] = new[] { "#eab308", "#a16207", "#b91c1c", "#1a1405", "#ffffff" },
        ["purple"] = new[] { "#7e22ce", "#581c87", "#facc15", "#1a0b2e", "#ffffff" },
        ["pink"] = new[] { "#db2777", "#9d174d", "#fde68a", "#2a0a18", "#ffffff" },
        ["gold"] = new[] { "#a16207", "#713f12", "#fde68a", "#111111", "#fffbeb" },
        ["black"] = new[] { "#111111", "#262626", "#f59e0b", "#000000", "#ffffff" },
        ["teal"] = new[] { "#0f766e", "#134e4a", "#fcd34d", "#042f2e", "#ffffff" },
        ["white"] = new[] { "#1f2937", "#475569", "#dc2626", "#111827", "#ffffff" },
    };

    public record Row(string Name, string Price, string Note);
    public record Result(string Template, List<string> Texts, List<Row> Rows, string[]? Colors, string Lang, bool Model, string Note);

    public object Status()
    {
        var a = _licence.Ai();
        return new
        {
            allowed = a.Allowed, model = a.Allowed && _ai.WriterReady,
            message = !a.Allowed ? "Write my slide is part of the Private AI add-on. " + a.Message
                : _ai.WriterReady ? "The AI on this controller writes the slide." : "The AI model is not running, so a quick built-in writer is used (English only). Switch the AI on (AI page) for better slides and other languages.",
            languages = Languages.Select(kv => new { id = kv.Key, name = kv.Value }),
        };
    }
    public string? Blocked() => _licence.Ai().Allowed ? null : "Write my slide is part of the Private AI add-on. " + _licence.Ai().Message;

    // ---------- writing a slide ----------
    public async Task<Result> Write(string prompt, string lang, string shape, CancellationToken ct = default)
    {
        prompt = prompt.Trim(); if (!Languages.ContainsKey(lang)) lang = "en";
        var colors = ColorsIn(prompt);
        if (_ai.WriterReady)
        {
            try
            {
                var sys = "You write the words for a digital signage slide (a TV screen in a shop, restaurant, office or hospital). " +
                    "Choose ONE slide from this list and write its words. Slides:\n" +
                    string.Join("\n", Slots.Select(x => $"- {x.Id}: {x.Name}. Texts: {x.Texts}." + (x.MaxRows > 0 ? $" Rows: {x.Rows}." : ""))) +
                    $"\nRules: words for a screen read from 3 metres: short, no hashtags or emojis, no quotes around texts. Keep prices and numbers the user gave (currency as written, ₹ if Indian rupees). " +
                    $"The screen is {(shape == "portrait" ? "portrait (use poster for offers)" : "landscape")}. Write in {Languages[lang]}" + (lang != "en" ? " (its own script; keep brand names, prices and numbers as they are)" : "") + ". " +
                    "Answer with JSON only: {\"template\":\"id\",\"texts\":[\"...\"],\"rows\":[{\"name\":\"\",\"price\":\"\",\"note\":\"\"}]}";
                var ans = await _ai.Write(sys, prompt, 900, ct);
                var r = Parse(ans, lang, colors);
                if (r != null) return r;
            }
            catch (Exception) { /* fall back to the built-in writer */ }
        }
        var q = Quick(prompt, shape, colors);
        return q with { Note = lang != "en" ? $"Written in English: {Languages[lang]} needs the AI model, which is not running." : q.Note };
    }

    /// <summary>The words of a slide in another language (the AI model is needed).</summary>
    public async Task<(List<string> texts, List<Row> rows)?> Translate(List<string> texts, List<Row> rows, string lang, CancellationToken ct = default)
    {
        if (!_ai.WriterReady || !Languages.ContainsKey(lang)) return null;
        var sys = $"Translate the words of a signage slide into {Languages[lang]}, in its own script. Keep brand names, prices, numbers, times and currency symbols as they are. " +
            "Keep each text short, about as long as the original. Answer with JSON only, the same shape: {\"texts\":[...],\"rows\":[{\"name\":\"\",\"price\":\"\",\"note\":\"\"}]}";
        string ans;
        try { ans = await _ai.Write(sys, JsonSerializer.Serialize(new { texts, rows = rows.Select(x => new { name = x.Name, price = x.Price, note = x.Note }) }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), 1200, ct); }
        catch (Exception) { return null; }
        var o = Json(ans); if (o == null) return null;
        var t = (o["texts"] as JsonArray)?.Select(x => Clip((string?)x, 300)).ToList() ?? new();
        var rr = RowsOf(o["rows"]);
        if (t.Count != texts.Count) return null;
        return (t, rr.Count == rows.Count ? rr : rows);
    }

    /// <summary>Part 2, content check: spelling and grammar mistakes in a slide's words (the AI model is needed). Only
    /// mistakes found word for word in the slide are returned, so "Use it" replaces exactly that text.</summary>
    public record Spell(string Text, string Fix, string Why);
    public async Task<List<Spell>?> Spelling(List<string> texts, CancellationToken ct = default)
    {
        if (!_ai.WriterReady) return null;
        var sys = "You proofread the words of a digital signage slide (shop, restaurant, office). Find spelling and grammar mistakes only. " +
            "Do not change brand names, dish names in Indian languages, prices, times, capital letters used on purpose, or the style. " +
            "Answer with JSON only: {\"issues\":[{\"text\":\"the wrong words exactly as written\",\"fix\":\"the corrected words\",\"why\":\"a few words\"}]} ({\"issues\":[]} when all is right).";
        string ans;
        try { ans = await _ai.Write(sys, string.Join("\n", texts.Select((t, i) => $"{i + 1}. {t}")), 700, ct); } catch (Exception) { return null; }
        var o = Json(ans); if (o == null) return null;
        return (o["issues"] as JsonArray)?.OfType<JsonObject>().Select(x => new Spell(Clip((string?)x["text"], 120), Clip((string?)x["fix"], 120), Clip((string?)x["why"], 80)))
            .Where(x => x.Text.Length > 0 && x.Fix.Length > 0 && x.Text != x.Fix && texts.Any(t => t.Contains(x.Text))).DistinctBy(x => x.Text).Take(20).ToList() ?? new();
    }

    Result? Parse(string ans, string lang, string[]? colors)
    {
        var o = Json(ans); if (o == null) return null;
        var id = ((string?)o["template"] ?? "").Trim().ToLowerInvariant();
        var slot = Slots.FirstOrDefault(x => x.Id == id); if (slot == null) return null;
        var texts = (o["texts"] as JsonArray)?.Select(x => Clip((string?)x, 300)).Take(6).ToList() ?? new();
        if (texts.Count == 0 || texts.All(x => x.Length == 0)) return null;
        var rows = slot.MaxRows > 0 ? RowsOf(o["rows"]).Take(slot.MaxRows).ToList() : new List<Row>();
        return new Result(slot.Id, texts, rows, colors, lang, true, "");
    }
    static List<Row> RowsOf(JsonNode? n) => (n as JsonArray)?.OfType<JsonObject>().Select(x => new Row(Clip((string?)x["name"], 80), Clip((string?)x["price"], 30), Clip((string?)x["note"], 80))).Where(x => x.Name.Length > 0).ToList() ?? new();
    static JsonObject? Json(string ans)
    {
        var a = ans.IndexOf('{'); var b = ans.LastIndexOf('}'); if (a < 0 || b <= a) return null;
        try { return JsonNode.Parse(ans[a..(b + 1)]) as JsonObject; } catch { return null; }
    }
    static string Clip(string? s, int n) { s = (s ?? "").Replace("\r", "").Trim().Trim('"'); return s.Length > n ? s[..n] : s; }

    public static string[]? ColorsIn(string p)
    {
        foreach (var kv in Palettes) if (Regex.IsMatch(p, $@"\b{kv.Key}\b", RegexOptions.IgnoreCase)) return kv.Value;
        return null;
    }

    // ---------- the built-in writer (no model) ----------
    static readonly Regex PriceRx = new(@"(?<name>[\p{L}][\p{L}\p{M}0-9 '&\-]{1,40}?)\s*(?:[-:@=]|\bfor\b|\bat\b)?\s*(?<cur>₹|rs\.?|inr|aed|sar|qar|\$|€|£)?\s*(?<num>\d{1,6}(?:[.,]\d{1,2})?)\s*(?<cur2>₹|rs|inr|aed|sar|qar|/-)?(?=\s*(?:,|;|\n|$|and\b))", RegexOptions.IgnoreCase);
    static readonly string[] Fillers = { "make", "create", "a", "an", "the", "slide", "for", "please", "screen", "with", "colours", "colors", "colour", "color", "theme", "today", "now", "write", "this", "next", "all", "every" };

    public static Result Quick(string p, string shape, string[]? colors)
    {
        var low = p.ToLowerInvariant();
        bool Has(params string[] w) => w.Any(x => low.Contains(x));
        var clean = Regex.Replace(p, @"\b(" + string.Join("|", Palettes.Keys) + @")\b\s*(colou?rs?|theme)?", "", RegexOptions.IgnoreCase);
        clean = Regex.Replace(clean, @"\s{2,}", " ").Trim(' ', ',', '.', '-');
        var pct = Regex.Match(p, @"(\d{1,2})\s*%");
        var prices = PriceRx.Matches(clean).Select(m => new Row(Cap(m.Groups["name"].Value.Trim(' ', ',', '-')), Money(m), "")).Where(x => !Regex.IsMatch(x.Name, @"^(off|upto|up to|only|from|offer)$", RegexOptions.IgnoreCase)).ToList();
        string Words(string s) { var w = s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => !Fillers.Contains(x.ToLowerInvariant().Trim(',', '.'))); return Cap(string.Join(' ', w).Trim(' ', ',', '.')); }
        var when = Has("today") ? "TODAY ONLY" : Has("weekend") ? "THIS WEEKEND" : Has("tomorrow") ? "TOMORROW" : "SPECIAL OFFER";

        if (Has("birthday"))
        {
            var name = Regex.Match(clean, @"birthday\s+(?:to|for|of|wishes for)?\s*([\p{Lu}][\p{L}.]+(?:\s+[\p{Lu}][\p{L}.]+){0,3})").Groups[1].Value;
            return new("birthday", new() { "Happy birthday!", name.Length > 0 ? name : "Our star", "Wishing you a wonderful year from all of us" }, new(), colors, "en", false, "");
        }
        if (Has("welcome"))
        {
            var guest = Regex.Replace(clean, @"(?i)^.*?welcome\s*(slide)?\s*(for|to)?\s*", "").Trim();
            return new("welcome", new() { "Welcome", guest.Length > 0 ? Cap(guest) : "Our guests", "We are glad to have you with us today" }, new(), colors, "en", false, "");
        }
        if (Has("closed", "holiday", "shut"))
        {
            var d = Regex.Match(clean, @"(?i)(on|for)\s+(.+?)(?:,|\.|$|open)").Groups[2].Value.Trim();
            var open = Regex.Match(clean, @"(?i)(open(?:s|ing)?\s+(?:again\s+)?(?:on\s+)?.+)$").Groups[1].Value.Trim();
            return new("closed", new() { d.Length > 0 ? "We are closed on " + d : "We are closed today", open.Length > 0 ? Cap(open) : "We open again on the next working day." }, new(), colors, "en", false, "");
        }
        if (Has("token", "now serving", "queue"))
        {
            var t = Regex.Match(p, @"\b([A-Z]?\s?\d{1,4})\b"); var c = Regex.Match(p, @"(?i)counter\s*(\d+)");
            return new("token", new() { "Now serving", t.Success ? t.Value.Trim() : "A 001", c.Success ? "Counter " + c.Groups[1].Value : "Counter 1" }, new(), colors, "en", false, "");
        }
        if (Has("event", "agenda", "programme", "program", "schedule"))
        {
            var ev = Regex.Matches(clean, @"([\p{L}][\p{L} '&\-]{2,40}?)\s*(?:at|@|-)?\s*(\d{1,2}[:.]\d{2}|\d{1,2}\s?(?:am|pm))", RegexOptions.IgnoreCase)
                .Select(m => new Row(Cap(Regex.Replace(m.Groups[1].Value, @"(?i)^(events?|today'?s?|agenda|schedule)\s*:?\s*", "").Trim()), m.Groups[2].Value.Replace('.', ':'), "")).Where(x => x.Name.Length > 0).Take(8).ToList();
            return new("events", new() { "Today's events" }, ev, colors, "en", false, ev.Count == 0 ? "Add the events and their times in the designer." : "");
        }
        if (Has("menu", "price list", "rate") || (prices.Count >= 2 && !pct.Success))
        {
            var title = Has("breakfast") ? "Breakfast menu" : Has("lunch") ? "Lunch menu" : Has("dinner") ? "Dinner menu" : Has("drink", "juice", "coffee", "tea") && prices.Count > 0 ? "Drinks" : "Menu";
            if (prices.Count is > 0 and <= 3) return new("menu3", new() { title, "Order at the counter" }, prices.Take(3).ToList(), colors, "en", false, prices.Count < 3 ? "Add the other dishes in the designer." : "");
            return new("menu6", new() { title }, prices.Take(10).ToList(), colors, "en", false, prices.Count == 0 ? "Add the dishes and prices in the designer." : "");
        }
        if (pct.Success || Has("offer", "off", "sale", "discount", "free", "deal", "buy 1", "buy one", "combo"))
        {
            var big = pct.Success ? pct.Groups[1].Value + "% OFF" : Regex.Match(clean, @"(?i)buy\s*(1|one)\s*get\s*(1|one)\s*free").Success ? "BUY 1 GET 1 FREE" : Has("free") ? "FREE" : "SPECIAL OFFER";
            var on = Words(Regex.Replace(clean, @"(?i)(\d{1,2}\s*%\s*(off)?|buy\s*(1|one)\s*get\s*(1|one)\s*free|\b(offer|sale|discount|deal|off|on|weekend|tomorrow)\b)", " "));
            var detail = on.Length > 0 ? "On " + on.ToLowerInvariant() + (prices.Count == 1 ? $", now {prices[0].Price}" : "") : "Ask our staff for details";
            if (shape == "portrait") return new("poster", new() { when == "SPECIAL OFFER" ? "Special offer" : Cap(when.ToLowerInvariant()), big, detail }, new(), colors, "en", false, "");
            return new("offer", new() { when, big, detail, "Ask our staff" }, new(), colors, "en", false, "");
        }
        // Anything else: a notice.
        var parts = Regex.Split(clean, @"(?<=[.!?])\s+|,\s+", RegexOptions.None).Where(x => x.Trim().Length > 0).ToList();
        var head = Words(parts.FirstOrDefault() ?? clean); var rest = string.Join(". ", parts.Skip(1).Select(x => Cap(x.Trim(' ', '.'))));
        return new("notice", new() { Has("urgent", "important") ? "IMPORTANT" : "NOTICE", head.Length > 0 ? head : "Notice", rest.Length > 0 ? rest + "." : "" }, new(), colors, "en", false, "");
    }
    static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    static string Money(Match m)
    {
        var cur = (m.Groups["cur"].Value + m.Groups["cur2"].Value).ToLowerInvariant().Replace("/-", "").Trim('.');
        var n = m.Groups["num"].Value;
        return cur switch { "₹" or "rs" or "inr" or "" => "₹" + n, "$" or "€" or "£" => cur + n, _ => cur.ToUpperInvariant() + " " + n };
    }
}
