using System.Net.Http.Json;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// 0.8 licensing, kept simple. A licence key is issued by Hipersign for one PC (its Machine ID) and signed with
/// Hipersign's private key; Wall Pro checks it with the public key below, offline. Without a key the first 30 days
/// are a full trial. After that, or with a key for another PC, an expired key or more displays than licensed,
/// everything keeps working but every display shows a small "Unlicensed copy" mark and the console says why.
///
/// Key: "HWP1." + base64url(JSON) + "." + base64url(ECDSA P-256 SHA-256 signature of the JSON bytes).
/// JSON: { id, customer, edition: "controller" | "room", displays (0 = any), expires ("yyyy-mm-dd" or null),
///         machine ("ABCDE-FGHIJ-KLMNO-PQRST" or "*"), issued }
/// Keys are made with tools/licence (Hipersign only; it needs the private key).
/// </summary>
public class Licence
{
    // 1.4: keys from the online licence server are signed with a separate online key, so the master key stays offline.
    const string OnlinePublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAElRXJ58O4RkQR1L63HVUTLTrP19FFoVMdJvfiYxvX2Mp3kcKfyXOhkCdmgh+MP/NzW6gZVCS1UhBtIpddxBGgSQ==";
    public const string DefaultServer = "https://licence.hipersign.com";
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEbumdbFWVDwYj3qY1u//BIDRKojx2uebkhNlxQ7XIByo17P6aqz5fTNQ5BYUv3EZETqFw3lyTnfv+nRxp/B9Vnw==";
    public const int TrialDays = 30;

    public record Key(string Id, string Customer, string Edition, int Displays, string? Expires, string Machine, string? Issued, string Tier = "pro", bool Online = false, string? Brand = null, string? Ai = null, int Doors = 0, Dictionary<string, Line>? Prods = null, bool Trial = false, Partner? Supplier = null, string? Since = null);
    /// <summary>11 Dec 2026: the partner who supplied the products to this customer, offered for renewals (never Hipersign's own contact).</summary>
    public record Partner(string Name, string Phone, string Email);
    /// <summary>10 Dec 2026, licence key v2: one product of a key (qty: displays, rooms, door panels or players; 0 = any).</summary>
    /// <summary>10 Dec 2026: operator PCs, display nodes and wireless share are paid add-ons on the Wall Pro line
    /// (ops/nodes: how many, -1 = any; share: wireless share). Nothing is included with Standard or Plus, and trials do not include them.</summary>
    public record Line(string Tier, int Qty, string? Until, string? Ai, int? Ops = null, int? Nodes = null, bool Share = false, string? Sup = null, int Ed = 0);
    /// <summary>Tier: "standard" or "pro". Pro: whether the Plus features are on (always during the trial, and while the wall
    /// shows an unlicensed/expired mark, so a control room never stops working; only a Standard key switches them off).</summary>
    public record Info(string State, string Message, string? Watermark, string Edition, string? Customer, int Displays,
        string? Expires, int? DaysLeft, string Machine, string? Id, string Tier = "pro", bool Pro = true);

    /// <summary>1.4: what the Plus tier adds to the Standard tier.</summary>
    public static readonly (string Id, string Name)[] ProFeatures =
    {
        ("ownership", "Wall ownership (take control, hand over)"),
        ("routing", "Routing matrix and Telnet ROUTE"),
        ("central", "Central console (Sites) for other controllers"),
        ("recording", "Recording the wall, windows and sources"),
        ("redundancy", "Redundant pair: a backup controller that takes over by itself"),   // 28 Dec 2026
    };
    public static Licence? Instance;
    /// <summary>The product name shown on the wall's licence marks (a partner's name while its branding is in use).</summary>
    public static Func<string> Product = () => "Hipersign Pro Suite";
    /// <summary>True when Hipersign (the master or the online key) signed this data.</summary>
    public static bool SignedByHipersign(byte[] data, byte[] sig)
    {
        foreach (var pub in new[] { PublicKey, OnlinePublicKey })
        {
            using var ec = ECDsa.Create(); ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(pub), out _);
            if (ec.VerifyData(data, sig, HashAlgorithmName.SHA256)) return true;
        }
        return false;
    }
    /// <summary>Null when the feature may be used; otherwise the message to show.</summary>
    public string? Block(string feature)
    {
        var i = Current(); if (i.Pro) return null;
        var name = ProFeatures.FirstOrDefault(f => f.Id == feature).Name ?? feature;
        return $"{name} is in the Plus tier of Wall Pro. This controller has a Standard licence: ask Hipersign to upgrade it to Plus (System → Licence).";
    }

    /// <summary>1.6: the meeting-room AI is a yearly add-on. A key carries "ai": the add-on's last day.
    /// During the trial the AI may be tried; a key without "ai" leaves it off; an ended add-on stops it.</summary>
    public record AiInfo(bool Allowed, string State, string Message, string? Until, int? DaysLeft);
    public AiInfo Ai()
    {
        // 10 Dec 2026: the AI add-on of the Wall Pro or Meet Pro line (licence key v2 or an old key); otherwise a
        // running product trial lets it be tried.
        if (Environment.GetEnvironmentVariable("WALLPRO_TEST_NO_AI") == "1") return new AiInfo(false, "none", "No AI add-on (test).", null, 0);   // tests only
        var w = ProductState("videowall"); var r = ProductState("rooms");
        var ai = new[] { w, r }.Where(x => x.State == "licensed").Select(x => x.Ai).Where(x => x != null && DateTime.TryParse(x, out _)).OrderByDescending(x => x).FirstOrDefault();
        var days = DaysTo(ai) ?? 0;
        if (ai != null && days > 0) return new AiInfo(true, "active", $"AI add-on until {DateTime.Parse(ai):d MMM yyyy}.", ai, days);
        if (w.State == "trial" || r.State == "trial")
        {
            var t = w.State == "trial" ? w : r;
            return new AiInfo(true, "trial", "The AI can be tried during the trial. Afterwards it needs the yearly AI add-on.", t.Until, t.DaysLeft);
        }
        if (ai != null) return new AiInfo(false, "expired", $"The AI add-on ended on {DateTime.Parse(ai):d MMM yyyy}. Ask Hipersign to renew it; the rest keeps working.", ai, 0);
        return new AiInfo(false, "none", MainKey() == null ? "The meeting-room AI needs the yearly AI add-on on this PC's licence. Ask Hipersign." : "This licence has no AI add-on. Ask Hipersign to add the yearly AI.", null, null);
    }

    /// <summary>1.9 RoomBook: door panels for spaces are licensed by number ("doors" in the key). A room's own door panel is free.
    /// During the trial any number may be used; past the number (or without a valid key) the extra panels show a small mark.</summary>
    public (bool Ok, int Allowed, string Message) Doors()
    {
        // 10 Dec 2026: from the Book Pro product (licence key v2, old "doors" keys, or its 90-day trial).
        var p = ProductState("booking");
        if (p.State == "trial") return (true, p.Qty > 0 ? p.Qty : int.MaxValue, $"Book Pro trial: any number of door panels for {p.DaysLeft} more days.");
        if (p.State == "licensed") return p.Qty > 0 ? (true, p.Qty, $"Book Pro for {p.Qty} door panel{(p.Qty == 1 ? "" : "s")}.") : (true, int.MaxValue, "Book Pro for any number of door panels.");
        if (p.State == "expired") return (false, 0, "The Book Pro licence has ended. Ask Hipersign to renew it.");
        return (false, 0, "Door panels for other rooms need Book Pro on this server's licence. Ask Hipersign, or try it free for 90 days.");
    }

    // ---------- 10 Dec 2026: licence key v2, one key for every Hipersign product, and 90-day product trials ----------
    public static readonly string[] ProductIds = { "videowall", "rooms", "booking", "signage", "queue", "wayfinding" };
    static Dictionary<string, Line>? ReadProducts(JsonElement r)
    {
        if (!r.TryGetProperty("products", out var p) || p.ValueKind != JsonValueKind.Object) return null;
        var d = new Dictionary<string, Line>();
        foreach (var e in p.EnumerateObject())
        {
            if (!ProductIds.Contains(e.Name) || e.Value.ValueKind != JsonValueKind.Object) continue;
            string? S(string n) => e.Value.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } x ? x : null;
            int? I(string n) => e.Value.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Max(-1, v.GetInt32()) : null;
            bool B(string n) => e.Value.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
            d[e.Name] = new Line(S("tier") ?? "pro", Math.Max(0, I("qty") ?? 0), S("until"), S("ai"), I("ops"), I("nodes"), B("share"), S("sup"), I("ed") ?? 0);
        }
        return d;
    }
    /// <summary>The products a key licenses. Keys from before v2: the Controller edition is the video wall and the meeting
    /// room; the Room edition the meeting room; door panels Book Pro.</summary>
    public static Dictionary<string, Line> LinesOf(Key k)
    {
        if (k.Prods != null) return k.Prods;
        var d = new Dictionary<string, Line>();
        if (k.Edition != "room") d["videowall"] = new Line(k.Tier, k.Displays, k.Expires, k.Ai);   // 10 Dec 2026: old keys include no operator PCs or nodes either
        d["rooms"] = new Line(k.Tier, 1, k.Expires, k.Ai);
        if (k.Doors > 0) d["booking"] = new Line("pro", k.Doors, k.Expires, null);
        return d;
    }
    static int? DaysTo(string? until) => until != null && DateTime.TryParse(until, out var u) ? (int)Math.Ceiling((u.Date.AddDays(1) - DateTime.Now).TotalDays) : null;
    bool ForThisPc(Key k) => k.Machine == "*" || string.Equals(k.Machine, MachineId(), StringComparison.OrdinalIgnoreCase);
    Key? MainKey() => _store.Settings.LicenceKey is { Length: > 0 } t && Parse(t, out _) is { } k && ForThisPc(k) && !k.Trial ? k : null;
    List<Key> TrialKeys() => _store.Settings.TrialKeys.Select(t => Parse(t, out _)).Where(k => k != null && k.Trial && ForThisPc(k)).Select(k => k!).ToList();

    /// <summary>One product's licence on this PC: licensed, expired, trial, trial-ended, off (or soon, for Signage).</summary>
    public record SuiteProduct(string Id, string State, string? Note, string? Tier = null, int Qty = 0, string? Until = null, int? DaysLeft = null, string? Ai = null, bool CanTry = false, int Ed = 0);
    public SuiteProduct ProductState(string id)
    {
        var main = MainKey();
        if (main != null && LinesOf(main).TryGetValue(id, out var l))
        {
            var dl = DaysTo(l.Until);
            if (dl is null or > 0) return new(id, "licensed", null, l.Tier, l.Qty, l.Until, dl, l.Ai, Ed: l.Ed);
            // An ended product falls back to a running trial of it, if there is one.
            if (TrialLine(id) is not { } tl) return new(id, "expired", $"Ended on {DateTime.Parse(l.Until!):d MMM yyyy}", l.Tier, l.Qty, l.Until, 0, l.Ai);
        }
        // 16 Dec 2026 (R1): Sign Pro Cloud's free plan, when no licence for Sign Pro was bought.
        if (id == "signage" && ServerRole.CloudFree) return new(id, "licensed", "Free plan", "free", ServerRole.FreeScreens, null, null, null);
        if (TrialLine(id) is { } t) return t;
        var ended = TrialKeys().FirstOrDefault(k => LinesOf(k).ContainsKey(id));
        if (ended != null) { var u = LinesOf(ended)[id].Until; return new(id, "trial-ended", $"The 90-day trial ended on {(u != null ? DateTime.Parse(u).ToString("d MMM yyyy") : "")}", Until: u, DaysLeft: 0); }
        // No key at all: the first 30 days are a trial of everything (as since 0.8).
        if (_store.Settings.LicenceKey is not { Length: > 0 } && Current() is { State: "trial" } st)
            return new(id, "trial", $"Trial: {st.DaysLeft} days left", "pro", 0, null, st.DaysLeft, CanTry: true);
        // No key and the first 30 days are over: everything keeps working with the "Unlicensed copy" mark, as since 0.8.
        if (_store.Settings.LicenceKey is not { Length: > 0 }) return new(id, "unlicensed", "The trial has ended: ask Hipersign for a licence", CanTry: true);
        return new(id, "off", null, CanTry: true);
    }
    // ---------- 15 Dec 2026: support and updates plan, per product ----------
    // A licence is for ever; the plan (included: 1 year, 3 years for Enterprise; renewals 15% a year)
    // covers updates released up to its last day, new player and panel apps, and Hipersign's remote help. When it ends
    // everything keeps working; only newer updates are refused (security fixes never are), and going back always works.
    public record SupportInfo(string Product, string State, string? Until, int? DaysLeft, string Note);
    /// <summary>The plan's last day for a product of the main key: its "sup" date, or for keys from before support dates,
    /// 1 year from the key's first day ("since", else "issued"). Null: no date known (no limit).</summary>
    public static string? SupportUntil(Key k, Line l)
    {
        // 15 Dec 2026 (Adipoly): an annual (subscription) licence includes support for as long as it is renewed, like the
        // AI plans: its support runs at least to the licence's own last day.
        if (l.Until != null && DateTime.TryParse(l.Until, out var lu) && !(l.Sup != null && DateTime.TryParse(l.Sup, out var s0) && s0 > lu)) return lu.ToString("yyyy-MM-dd");
        if (l.Sup != null && DateTime.TryParse(l.Sup, out var s)) return s.ToString("yyyy-MM-dd");
        var start = k.Since ?? k.Issued;
        return start != null && DateTime.TryParse(start, out var st) ? st.Date.AddYears(1).AddDays(-1).ToString("yyyy-MM-dd") : null;
    }
    public SupportInfo Support(string id)
    {
        var ps = ProductState(id); var main = MainKey();
        if (ps.State == "trial") return new(id, "trial", ps.Until, ps.DaysLeft, "Updates are included during the trial.");
        if (ps.State != "licensed" || main == null || !LinesOf(main).TryGetValue(id, out var l)) return new(id, "none", null, null, "");
        var u = SupportUntil(main, l);
        if (u == null) return new(id, "active", null, null, "Support and updates included.");
        var days = DaysTo(u) ?? 0;
        if (days <= 0) return new(id, "ended", u, 0, $"The support plan ended on {DateTime.Parse(u):d MMM yyyy}. Everything keeps working; updates released after that day and Hipersign's remote help need a renewed plan.");
        if (l.Until != null && u == DateTime.Parse(l.Until).ToString("yyyy-MM-dd"))
            return new(id, days <= 60 ? "ending" : "active", u, days, $"Annual licence: support and updates are included while it is renewed (this year until {DateTime.Parse(u):d MMM yyyy}).");
        return new(id, days <= 60 ? "ending" : "active", u, days, $"Support and updates until {DateTime.Parse(u):d MMM yyyy} ({days} day{(days == 1 ? "" : "s")} left).");
    }
    /// <summary>Why this update may not be installed (null: it may). It needs every licensed product's plan to cover the
    /// day the update was released. Security updates and trials are never refused.</summary>
    public string? UpdateBlock(string? built, bool security)
    {
        if (security || built == null || !DateTime.TryParse(built, out var rel)) return null;
        var main = MainKey(); if (main == null) return null;
        var late = new List<string>();
        foreach (var (id, l) in LinesOf(main))
        {
            if (ProductState(id).State != "licensed") continue;
            var u = SupportUntil(main, l);
            if (u != null && rel.ToUniversalTime().Date > DateTime.Parse(u).Date) late.Add($"{Names.GetValueOrDefault(id, id)} (plan ended {DateTime.Parse(u):d MMM yyyy})");
        }
        return late.Count == 0 ? null : $"This update was released on {rel:d MMM yyyy}, after the support plan ended for {string.Join(", ", late)}. Renew the support plan to install it. Everything else keeps working, and updates released before that day can still be installed.";
    }
    static readonly Dictionary<string, string> Names = new() { ["videowall"] = "Wall Pro", ["rooms"] = "Meet Pro", ["booking"] = "Book Pro", ["signage"] = "Sign Pro", ["queue"] = "Queue Pro", ["wayfinding"] = "Way Pro" };

    SuiteProduct? TrialLine(string id)
    {
        foreach (var k in TrialKeys())
            if (LinesOf(k).TryGetValue(id, out var l) && DaysTo(l.Until) is > 0 and var d)
                return new(id, "trial", $"Trial: {d} day{(d == 1 ? "" : "s")} left", l.Tier, l.Qty, l.Until, d, l.Ai);
        return null;
    }
    /// <summary>11 Dec 2026: a product whose licence or trial has ended (or that was never bought) is locked at once, no
    /// grace days: its pages show the lock screen and its API refuses changes. The wall keeps its last layout with the mark.</summary>
    public bool Locked(string id) => ProductState(id).State is "expired" or "trial-ended" or "unlicensed" or "off";
    /// <summary>16 Dec 2026 (R1): Sign Pro on the free plan (cloud).</summary>
    public bool SignFree => ProductState("signage").Tier == "free";
    public const string FreeUpgrade = "Upgrade from the free plan to Standard or higher to use it (Licence & features, or ask Hipersign).";
    /// <summary>What the free plan leaves out: a message for the person, or null when the feature may be used.</summary>
    public string? FreeBlock(string feature) => !SignFree ? EditionBlock(feature) : feature switch
    {
        "sync" => "Screens playing in step are not in the free plan. " + FreeUpgrade,
        "wall" => "One picture across several screens (video wall) is not in the free plan. " + FreeUpgrade,
        "kiosk" => "Touch kiosks are not in the free plan. " + FreeUpgrade,
        "alerts" => "Alerts on the screens are not in the free plan. " + FreeUpgrade,
        "reports" => "Proof-of-play reports are not in the free plan. " + FreeUpgrade,
        "users" => "The free plan has one console user. " + FreeUpgrade,
        "approval" => "Approval before publishing is not in the free plan. " + FreeUpgrade,
        "api" => "The API is not in the free plan. " + FreeUpgrade,
        _ => null
    };

    // ---------- 31 Dec 2026 (Adipoly): what each Sign Pro edition contains ----------
    // Only licences sold from now on are split: their signage line carries "ed": 1. A line without it (every licence sold
    // before) keeps every feature in every edition, and so do trials. What exists keeps playing; only making new things or
    // switching a feature on is refused.
    public static readonly (string Id, string Name, string Detail, string Edition)[] SignEditions =
    {
        ("kiosk", "Touch kiosks", "Touch pages, folders and search on the screens", "pro"),
        ("sync", "Screens in step and video walls", "Several screens play together, or show one picture across them", "pro"),
        ("reports", "Proof of play", "What played where and how long, and screen uptime, with CSV export", "pro"),
        ("approval", "Approval before publishing", "What editors publish waits for an approver", "pro"),
        ("sso", "Single sign-on", "Microsoft Entra ID, Google Workspace, OpenID Connect and SAML", "enterprise"),
        ("ads", "Ad sales", "Advertisers, campaigns, booking calendar and invoices", "enterprise"),
        ("api", "API and webhooks", "Other systems control the screens and hear about events", "enterprise"),
    };
    static int EditionRank(string? tier) => tier switch { "standard" => 1, "pro" => 2, _ => 3 };
    /// <summary>The Sign Pro edition whose limits apply, or null when nothing is limited. The build test sets
    /// HIPERSIGN_TEST_SIGN_EDITION to try an edition during the trial; it can only take features away.</summary>
    public string? SignEdition()
    {
        var p = ProductState("signage");
        if (p.State == "licensed" && p.Ed > 0) return p.Tier;
        return p.State == "trial" && Environment.GetEnvironmentVariable("HIPERSIGN_TEST_SIGN_EDITION") is "standard" or "pro" ? Environment.GetEnvironmentVariable("HIPERSIGN_TEST_SIGN_EDITION") : null;
    }
    /// <summary>The API and single sign-on belong to the whole controller: another licensed product keeps them on.</summary>
    bool OtherProductOn() => ProductIds.Any(id => id != "signage" && ProductState(id).State is var st && (st == "licensed" || st == "trial" && ProductState("signage").State == "licensed"));
    string? EditionBlock(string feature)
    {
        if (feature == "wall") feature = "sync";
        var f = SignEditions.FirstOrDefault(x => x.Id == feature); if (f.Id == null) return null;
        if (SignEdition() is not { } ed || EditionRank(ed) >= EditionRank(f.Edition)) return null;
        if (feature is "api" or "sso" && OtherProductOn()) return null;
        return f.Edition == "pro" ? $"{f.Name}: in Sign Pro Plus and Enterprise. Ask your supplier to upgrade this licence (Licence & features)."
            : $"{f.Name}: in Sign Pro Enterprise. Ask your supplier to upgrade this licence (Licence & features).";
    }
    public static string LockedMessage(string name) => $"The {name} licence has ended, so changes are locked. Renew it under System → Licence, or ask Hipersign.";

    /// <summary>10 Dec 2026: how many operator PCs ("operator") or display nodes ("nodes") may be used at once. They are
    /// add-ons bought on the Wall Pro line (a number, or -1 for any); Standard and Pro include none, nor do trials.</summary>
    public (int Allowed, string Message) Seats(string kind)
    {
        var name = kind == "operator" ? "operator PC" : "display node";
        if (TestAddons()) return (int.MaxValue, $"Any number of {name}s (build test).");
        if (Locked("videowall")) return (0, LockedMessage("Wall Pro"));
        var line = VideoWallLine();
        var n = line == null ? 0 : (kind == "operator" ? line.Ops : line.Nodes) ?? 0;
        if (n < 0) return (int.MaxValue, $"Any number of {name}s.");
        if (n == 0) return (0, $"{char.ToUpper(name[0]) + name[1..]}s are an add-on to Wall Pro, not included in Standard, Plus or the trial. Ask Hipersign.");
        return (n, $"This licence allows {n} {name}{(n == 1 ? "" : "s")}. Ask Hipersign for more.");
    }
    /// <summary>The bought Wall Pro line (an ended one too: nothing stops when a licence ends).</summary>
    /// <summary>For the automated build tests only: WALLPRO_TEST_ADDONS=1 opens the add-ons, and only during a Wall Pro trial.</summary>
    bool TestAddons() => Environment.GetEnvironmentVariable("WALLPRO_TEST_ADDONS") == "1" && ProductState("videowall").State == "trial";
    Line? VideoWallLine() => MainKey() is { } key && LinesOf(key).TryGetValue("videowall", out var l) ? l : null;
    /// <summary>10 Dec 2026: wireless share (browser, AirPlay, Miracast, laptop cable) is part of Meet Pro, and an
    /// add-on to Wall Pro.</summary>
    public bool ShareOn() => !Locked("rooms") || (VideoWallLine()?.Share == true && !Locked("videowall")) || TestAddons();
    public const string ShareOffMessage = "Wireless share is an add-on to Wall Pro (or comes with Meet Pro). Ask your supplier.";

    /// <summary>12 Dec 2026: where wireless share comes from, so nobody takes it for part of Wall Pro. "addon" (bought
    /// on the Wall Pro line), "rooms" (a Meet Pro licence), "rooms-trial" (only the Meet Pro trial: it stops
    /// when that ends), "test", or "" when off ("trial-ended" when it stopped because the Meet Pro trial ended).</summary>
    public record ShareInfo(bool On, string From, string? Until, int? DaysLeft, string Note);
    public ShareInfo Share()
    {
        var rooms = ProductState("rooms");
        if (VideoWallLine()?.Share == true && !Locked("videowall")) return new(true, "addon", null, null, "Wireless share add-on on the Wall Pro licence.");
        if (rooms.State == "licensed") return new(true, "rooms", rooms.Until, null, "Comes with the Meet Pro licence.");
        if (rooms.State == "trial") return new(true, "rooms-trial", rooms.Until, rooms.DaysLeft,
            $"On only because of the Meet Pro trial ({rooms.DaysLeft} day{(rooms.DaysLeft == 1 ? "" : "s")} left). It is not part of Wall Pro: it stops when the trial ends, unless Meet Pro or the Wireless share add-on is bought.");
        if (TestAddons()) return new(true, "test", null, null, "Test build.");
        if (rooms.State == "trial-ended") return new(false, "trial-ended", rooms.Until, 0, "Wireless share stopped: it came with the Meet Pro trial, which has ended. It is an add-on to Wall Pro, or comes with Meet Pro. Ask your supplier.");
        return new(false, "", null, null, ShareOffMessage);
    }
    public string ShareOffText() => Share().Note;
    /// <summary>Days left when wireless share rests only on the Meet Pro trial (null otherwise): the sharing page, the
    /// room screen and the AirPlay name then say "Trial", so the people sharing see it too.</summary>
    public int? ShareTrialDays() => Share() is { From: "rooms-trial" } s ? s.DaysLeft ?? 0 : null;

    public static bool On(SuiteProduct p) => p.State is "licensed" or "trial";
    public List<SuiteProduct> Products(string? only) =>
        ProductIds.Select(id => only != null && id != only ? new SuiteProduct(id, "off", null) : ProductState(id)).ToList();

    /// <summary>Starts this PC's 90-day trial of a product on Hipersign's licence server (once per PC and product).</summary>
    public async Task<string?> StartTrial(string product)
    {
        if (!ProductIds.Contains(product)) return "There is no trial of that product yet.";   // 12 Dec 2026: Sign Pro too
        var (j, err) = await Call("/v1/trial", new { machine = MachineId(), product, name = Environment.MachineName, version = Version });
        if (err != null) return err;
        return Apply(Str(j, "key") ?? "");
    }

    /// <summary>11 Dec 2026: "Request renewal" on a locked product's page; it appears under Requests in the licence server's admin page.</summary>
    public async Task<string?> RequestRenewal(string product, string contact, string note, bool quote = false)
    {
        if (!ProductIds.Contains(product)) return "Unknown product.";
        var k = MainKey();
        var (_, err) = await Call("/v1/renewal", new { machine = MachineId(), product, customer = k?.Customer, keyId = k?.Id, contact, note,
            pc = Environment.MachineName, state = quote ? "quote" : ProductState(product).State, version = Version });   // 12 Dec 2026: "quote" from Licence & features
        return err;
    }
    /// <summary>Who to ask for a renewal: the supplying partner on the licence key.</summary>
    public Partner? Supplier() => MainKey()?.Supplier;

    readonly Store _store;
    static string? _machine;

    public Licence(Store store)
    {
        _store = store; Instance = this;
        // 30 Dec 2026: on Sign Pro Cloud a customer's server is a container, recreated at every upgrade, so its own ID changed
        // and the licence then said "for another PC". The ID is now kept in the customer's data (which survives upgrades):
        // first the one already in the stored licence key, else the one worked out now.
        if (ServerRole.Cloud)
            try
            {
                var f = Path.Combine(store.DataDir, "machine-id.txt");
                var kept = File.Exists(f) ? File.ReadAllText(f).Trim().ToUpperInvariant() : "";
                if (!System.Text.RegularExpressions.Regex.IsMatch(kept, "^[A-Z0-9]{5}(-[A-Z0-9]{5}){3}$"))
                {
                    kept = store.Settings.LicenceKey is { Length: > 0 } t && Parse(t, out _) is { } k && k.Machine is { Length: 23 } km && km != "*" ? km.ToUpperInvariant() : MachineId();
                    File.WriteAllText(f, kept);
                }
                _machine = kept;
            }
            catch { }
    }

    /// <summary>This PC's ID, from the motherboard (SMBIOS UUID), so it survives a Windows reinstall.</summary>
    public static string MachineId()
    {
        if (_machine != null) return _machine;
        string raw = "";
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"(Get-CimInstance Win32_ComputerSystemProduct).UUID\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
                raw = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(15000);
                // Some boards report all zeros or FFs: fall back to Windows' own ID.
                if (raw.Length < 8 || raw.Trim('0', '-', 'F', 'f').Length == 0)
                    raw = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", "") as string ?? "";
            }
            else if (File.Exists("/etc/machine-id")) raw = File.ReadAllText("/etc/machine-id").Trim();
        }
        catch { }
        if (raw.Length == 0) raw = Environment.MachineName;
        var h = SHA256.HashData(Encoding.UTF8.GetBytes("hipersign-wallpro|" + raw.ToUpperInvariant()));
        const string A = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no 0/O or 1/I to misread
        var sb = new StringBuilder();
        for (int i = 0; i < 20; i++) { if (i > 0 && i % 5 == 0) sb.Append('-'); sb.Append(A[h[i] % 32]); }
        return _machine = sb.ToString();
    }

    /// <summary>Checks a key's signature; null if it is not a valid Hipersign key.</summary>
    public static Key? Parse(string? text, out string error)
    {
        error = "";
        var t = (text ?? "").Trim().Replace("\r", "").Replace("\n", "").Replace(" ", "");
        var parts = t.Split('.');
        if (parts.Length != 3 || parts[0] != "HWP1") { error = "This is not a Wall Pro licence key."; return null; }
        try
        {
            var json = B64(parts[1]); var sig = B64(parts[2]);
            bool Signed(string pub) { using var ec = ECDsa.Create(); ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(pub), out _); return ec.VerifyData(json, sig, HashAlgorithmName.SHA256); }
            if (!Signed(PublicKey) && !Signed(OnlinePublicKey)) { error = "The licence key is damaged or was not issued by Hipersign."; return null; }
            using var d = JsonDocument.Parse(json);
            var r = d.RootElement;
            string S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            return new Key(S("id"), S("customer"), S("edition") == "room" ? "room" : "controller",
                r.TryGetProperty("displays", out var dp) && dp.ValueKind == JsonValueKind.Number ? dp.GetInt32() : 0,
                S("expires") is { Length: > 0 } ex ? ex : null, S("machine") is { Length: > 0 } m ? m : "*", S("issued") is { Length: > 0 } iss ? iss : null,
                S("tier") == "standard" ? "standard" : "pro",   // keys made before 1.4 have no tier: they keep everything
                r.TryGetProperty("online", out var on) && on.ValueKind == JsonValueKind.Number && on.GetInt32() == 1, S("brand") is { Length: > 0 } br ? br : null,
                S("ai") is { Length: > 0 } ai ? ai : null,
                r.TryGetProperty("doors", out var dr) && dr.ValueKind == JsonValueKind.Number ? dr.GetInt32() : 0,
                ReadProducts(r), r.TryGetProperty("trial", out var tr) && tr.ValueKind == JsonValueKind.Number && tr.GetInt32() == 1,
                r.TryGetProperty("partner", out var pa) && pa.ValueKind == JsonValueKind.Object ? new Partner(P(pa, "name"), P(pa, "phone"), P(pa, "email")) : null,
                S("since") is { Length: > 0 } sn ? sn : null);
            static string P(JsonElement o, string n) => o.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
        }
        catch { error = "The licence key could not be read. Copy the whole key again."; return null; }
    }

    static byte[] B64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    /// <summary>The trial's first day, set once and kept (protected) in the settings.</summary>
    DateTime TrialStart()
    {
        var s = _store.Settings;
        if (Secrets.Unprotect(s.TrialStart) is string t && DateTime.TryParse(t, null, System.Globalization.DateTimeStyles.RoundtripKind, out var d)) return d;
        var now = DateTime.UtcNow;
        s.TrialStart = Secrets.Protect(now.ToString("o")); _store.SaveSettings(s);
        return now;
    }

    Info? _cached; DateTime _cachedAt;
    /// <summary>The status, worked out at most once a minute.</summary>
    public Info Current()
    {
        if (_cached == null || DateTime.UtcNow - _cachedAt > TimeSpan.FromMinutes(1)) { _cached = Status(); _cachedAt = DateTime.UtcNow; }
        return _cached;
    }
    public void Invalidate() => _cached = null;

    public Info Status()
    {
        var machine = MachineId();
        var displays = Math.Max(1, _store.Walls.Sum(w => w.Cols * w.Rows));
        var key = _store.Settings.LicenceKey is { Length: > 0 } k ? Parse(k, out _) : null;
        if (key == null && ServerRole.CloudFree)
            return new Info("licensed", $"Sign Pro Cloud free plan: {ServerRole.FreeScreens} screens and 1 GB of content. Upgrade for more screens, storage and every feature.", null, "free", "Free plan", ServerRole.FreeScreens, null, null, machine, null, "free", false);
        if (key == null)
        {
            var start = TrialStart();
            var left = TrialDays - (int)Math.Floor(Math.Max(0, (DateTime.UtcNow - start).TotalDays));
            // 10 Dec 2026: after the first 30 days, a running 90-day trial of Wall Pro or Meet Pro keeps the wall unmarked.
            if (left <= 0 && (TrialLine("videowall") ?? TrialLine("rooms")) is { } pt)
                return new Info("trial", $"{(pt.Id == "videowall" ? "Wall Pro" : "Meet Pro")} trial: {pt.DaysLeft} day{(pt.DaysLeft == 1 ? "" : "s")} left. Ask Hipersign for a licence.", null, "trial", null, 0, pt.Until, pt.DaysLeft, machine, null);
            return left > 0
                ? new Info("trial", $"Trial: {left} day{(left == 1 ? "" : "s")} left. Send the Machine ID to Hipersign for a licence key.", null, "trial", null, 0, null, left, machine, null)
                : new Info("unlicensed", "The trial has ended. Send the Machine ID to Hipersign for a licence key; until then the wall shows \"Unlicensed copy\".",
                    $"Unlicensed copy · {Product()}", "none", null, 0, null, 0, machine, null);
        }
        var edition = (key.Edition == "room" ? "Room edition" : "Controller edition") + (key.Tier == "standard" ? " Standard" : " Plus");
        if (key.Machine != "*" && !string.Equals(key.Machine, machine, StringComparison.OrdinalIgnoreCase))
            return new Info("wrong-machine", $"This licence is for another PC ({key.Machine}). This PC is {machine}.", $"Licence is for another PC · {Product()}", key.Edition, key.Customer, key.Displays, key.Expires, null, machine, key.Id);
        int? days = null;
        if (key.Expires != null && DateTime.TryParse(key.Expires, out var exp))
        {
            days = (int)Math.Ceiling((exp.Date.AddDays(1) - DateTime.Now).TotalDays);
            if (days <= 0) return new Info("expired", $"The licence ended on {exp:d MMM yyyy}. Ask Hipersign to renew it.", $"Licence expired · {Product()}", key.Edition, key.Customer, key.Displays, key.Expires, 0, machine, key.Id);
        }
        if (key.Prods != null && key.Prods.TryGetValue("videowall", out var vw) && DaysTo(vw.Until) is <= 0 && TrialLine("videowall") == null)
            return new Info("expired", $"Wall Pro ended on {DateTime.Parse(vw.Until!):d MMM yyyy}. Ask Hipersign to renew it.", $"Licence expired · {Product()}", key.Edition, key.Customer, key.Displays, vw.Until, 0, machine, key.Id);
        if (key.Displays > 0 && displays > key.Displays)
            return new Info("over-limit", $"{edition} for {key.Displays} display{(key.Displays == 1 ? "" : "s")}, but the wall has {displays}.", $"Licence covers {key.Displays} displays · {Product()}", key.Edition, key.Customer, key.Displays, key.Expires, days, machine, key.Id, key.Tier, key.Tier == "pro");
        if (key.Prods != null)
        {   // licence key v2: the products, each with its own quantity and date
            static string Nm(string id) => id switch { "videowall" => "Wall Pro", "rooms" => "Meet Pro", "booking" => "Book Pro", "queue" => "Queue Pro", "wayfinding" => "Way Pro", _ => "Sign Pro" };
            var parts = key.Prods.Select(p => $"{Nm(p.Key)} {(p.Value.Tier == "standard" ? "Standard" : p.Value.Tier == "workplace" ? "Workplace" : p.Value.Tier == "enterprise" ? "Enterprise" : "Plus")}{(p.Value.Until != null && DateTime.TryParse(p.Value.Until, out var pu) ? $" until {pu:d MMM yyyy}" : "")}");
            return new Info("licensed", $"Licence for {key.Customer}: {string.Join(", ", parts)}.", null, key.Edition, key.Customer, key.Displays, key.Expires, days, machine, key.Id, key.Tier, key.Tier == "pro");
        }
        var until = days != null ? $", until {DateTime.Parse(key.Expires!):d MMM yyyy}" : ", permanent";
        return new Info("licensed", $"{edition} for {key.Customer}: {(key.Displays > 0 ? $"up to {key.Displays} displays" : "any number of displays")}{until}.", null, key.Edition, key.Customer, key.Displays, key.Expires, days, machine, key.Id, key.Tier, key.Tier == "pro");
    }

    // ---------- 1.4 online activation ----------
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    string ServerUrl => (_store.Settings.LicenceServer is { Length: > 0 } u ? u : DefaultServer).TrimEnd('/');
    static string Version => typeof(Licence).Assembly.GetName().Version?.ToString(3) ?? "";
    static string? Str(JsonElement j, string n) => j.ValueKind == JsonValueKind.Object && j.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    async Task<(JsonElement body, string? error)> Call(string path, object body)
    {
        try
        {
            using var r = await Http.PostAsJsonAsync(ServerUrl + path, body);
            var txt = await r.Content.ReadAsStringAsync();
            JsonElement j; try { j = JsonDocument.Parse(txt).RootElement.Clone(); } catch { return (default, $"The licence server answered {(int)r.StatusCode} {r.ReasonPhrase}."); }
            return r.IsSuccessStatusCode ? (j, null) : (j, Str(j, "error") ?? $"The licence server answered {(int)r.StatusCode}.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        { return (default, $"Could not reach the licence server ({ServerUrl}). Check this PC's internet connection, or use \"No internet?\" to activate with a file."); }
    }

    /// <summary>Activates with a code from Hipersign: the server answers with a key for this PC.</summary>
    public async Task<string?> ActivateOnline(string code)
    {
        var raw = new string((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
        code = raw.Length == 20 && raw.StartsWith("HSWP") ? $"HSWP-{raw[4..8]}-{raw[8..12]}-{raw[12..16]}-{raw[16..]}" : (code ?? "").Trim().ToUpperInvariant();
        var (j, err) = await Call("/v1/activate", new { code, machine = MachineId(), name = Environment.MachineName, version = Version });
        if (err != null) return err;
        var e = Apply(Str(j, "key") ?? ""); if (e != null) return e;
        var s = _store.Settings; s.LicenceCode = code; s.LicenceChecked = DateTime.UtcNow; _store.SaveSettings(s);
        return null;
    }

    /// <summary>Once a day: picks up a renewed or upgraded licence, and removes a withdrawn one. Only for keys from the
    /// licence server. Returns what changed (for the event log), or null.</summary>
    public async Task<string?> CheckIn()
    {
        var k = _store.Settings.LicenceKey is { Length: > 0 } t ? Parse(t, out _) : null;
        if (k == null || !k.Online) return null;
        var (j, err) = await Call("/v1/refresh", new { keyId = k.Id, machine = MachineId(), name = Environment.MachineName, version = Version });
        if (err != null) return null;   // offline today: try again later; the key keeps working
        var s = _store.Settings; s.LicenceChecked = DateTime.UtcNow; _store.SaveSettings(s);
        switch (Str(j, "status"))
        {
            case "updated" when Str(j, "key") is { } nk && Apply(nk) == null: return "The licence was updated by Hipersign: " + Current().Message;
            case "revoked": case "released":
                s.LicenceKey = null; s.LicenceCode = null; _store.SaveSettings(s); Invalidate();
                return Str(j, "status") == "revoked" ? "Hipersign withdrew this licence." : "This PC's licence was released on the licence server.";
        }
        return null;
    }

    /// <summary>"Move to another PC": frees this PC's place on the code and removes the key here.</summary>
    public async Task<string?> Release()
    {
        var k = _store.Settings.LicenceKey is { Length: > 0 } t ? Parse(t, out _) : null;
        if (k is { Online: true })
        {
            var (_, err) = await Call("/v1/release", new { keyId = k.Id, machine = MachineId() });
            if (err != null) return err;
        }
        var s = _store.Settings; s.LicenceKey = null; _store.SaveSettings(s); Invalidate();
        return null;
    }

    /// <summary>A request file for a site without internet: taken to the offline page on any PC with internet.</summary>
    public object RequestFile(string code) => new { kind = "wallpro-activation-request", code = (code ?? "").Trim().ToUpperInvariant(), machine = MachineId(),
        name = Environment.MachineName, version = Version, made = DateTime.UtcNow.ToString("o"), offlinePage = ServerUrl + "/offline" };
    public string Server => ServerUrl;

    /// <summary>Stores a key after checking it. Returns an error message, or null.</summary>
    public string? Apply(string text)
    {
        var key = Parse(text, out var err);
        if (key == null) return err;
        if (key.Machine != "*" && !string.Equals(key.Machine, MachineId(), StringComparison.OrdinalIgnoreCase))
            return $"This key is for another PC ({key.Machine}). This PC's Machine ID is {MachineId()}.";
        var s = _store.Settings;
        if (key.Trial)
        {   // a product trial: kept beside the licence key, replacing an older trial key of the same product
            var mine = LinesOf(key).Keys.ToHashSet();
            s.TrialKeys = s.TrialKeys.Where(t => Parse(t, out _) is not { } k || !LinesOf(k).Keys.Any(mine.Contains)).Append(text.Trim()).ToList();
        }
        else s.LicenceKey = text.Trim();
        _store.SaveSettings(s);
        Invalidate();
        return null;
    }
}
