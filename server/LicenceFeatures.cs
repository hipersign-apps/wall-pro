namespace WallPro;

/// <summary>
/// 12 Dec 2026: "Licence & features": per product, what the licence gives this PC — the licence itself, what is included
/// in its tier, what Pro adds, and the add-ons (purchased, a trial, or not purchased) — built from the licence, so it always
/// matches what the controller allows. Everyone signed in may read it; quotes go to the supplying partner.
/// </summary>
public static class LicenceFeatures
{
    public record Item(string Id, string Name, string Status, string Detail, bool Quote = false);
    public record Section(string Id, string Name, string State, string StateText, string? Tier, string? Amount, string? Until, int? DaysLeft,
        List<Item> Included, List<Item> Pro, List<Item> Addons, bool Quote);

    static string TierName(string? t) => t switch { "free" => "Free plan", "standard" => "Standard", "workplace" => "Workplace", "enterprise" => "Enterprise", null => "", _ => "Plus" };
    static string Date(string? d) => d != null && DateTime.TryParse(d, out var x) ? x.ToString("d MMM yyyy") : "";

    public static object View(Licence lic, Store store)
    {
        var pro = lic.Current().Pro;
        var list = new List<Section>();
        foreach (var id in Licence.ProductIds)
        {
            var p = lic.ProductState(id);
            bool on = p.State is "licensed" or "trial";
            string stateText = p.State switch
            {
                "licensed" => p.Until != null ? $"Licensed until {Date(p.Until)}" + (p.DaysLeft is int d && d <= 30 ? $" ({d} days left)" : "") : "Licensed, permanent",
                "trial" => $"Trial: {p.DaysLeft} day{(p.DaysLeft == 1 ? "" : "s")} left",
                "expired" => $"Licence ended on {Date(p.Until)}",
                "trial-ended" => "The trial has ended",
                "unlicensed" => "Not licensed: the trial has ended",
                "soon" => "Coming in a later version",
                _ => "Not purchased",
            };
            string Inc() => !on ? "locked" : p.State == "trial" ? "trial" : "included";
            var included = new List<Item>(); var proList = new List<Item>(); var addons = new List<Item>();
            string? amount = null;
            switch (id)
            {
                case "videowall":
                    amount = p.State == "licensed" ? (p.Qty > 0 ? $"Up to {p.Qty} displays" : "Any number of displays") : null;
                    foreach (var (fid, name, det) in new[]
                    {
                        ("wall", "Wall control and layouts", "Windows, presets, layouts on any number of displays, wall messages"),
                        ("sources", "Sources", "IP cameras (RTSP, SRT), capture inputs, PCs, web pages, pictures, videos, PDFs, tickers and clocks"),
                        ("schedules", "Schedules and layout tour", "Layouts that change by time, and a tour through layouts"),
                        ("displays", "Displays and screen power", "Bezel correction, LED walls, screen on/off"),
                        ("audio", "Audio", "Sound from sources, volume and mute"),
                        ("alarms", "Alarms", "Alarm rules that bring up layouts and messages"),
                        ("control", "Control systems and API", "Telnet / RS-232 commands, the HTTP API and the web console"),
                    }) included.Add(new(fid, name, Inc(), det));
                    foreach (var (fid, name) in Licence.ProFeatures)
                        proList.Add(new(fid, name, !on ? "locked" : pro ? (p.State == "trial" ? "trial" : "included") : "not", pro ? "" : "In the Plus tier", on && !pro));
                    var ops = lic.Seats("operator").Allowed; var nodes = lic.Seats("nodes").Allowed;
                    addons.Add(Count("operatorPcs", "Operator PCs", "Operator node and operator connect (Hipersign Operator app)", ops, "connected at once"));
                    addons.Add(Count("displayNodes", "Display nodes", "Windows and Android Display Node apps", nodes, ""));
                    var sh = lic.Share();
                    addons.Add(new("share", "Wireless share", sh.From switch
                    {
                        "addon" => "purchased", "rooms" => "with-rooms", "rooms-trial" => "trial", "test" => "purchased", "trial-ended" => "ended", _ => "not",
                    }, sh.From switch
                    {
                        "addon" => "Browser sharing, AirPlay, Miracast and laptop cable sources",
                        "rooms" => "Comes with Meet Pro; not part of Wall Pro",
                        "" => "Browser sharing, AirPlay, Miracast and laptop cable sources",
                        _ => sh.Note,
                    }, sh.From is "" or "trial-ended" or "rooms-trial"));
                    addons.Add(AiItem("ai", "Control-room AI", "Wall commands in English and Arabic, ask the control room, incidents, reports, procedures, vision (needs suitable hardware)", p));
                    break;
                case "rooms":
                    amount = p.State == "licensed" ? (p.Qty > 0 ? $"{p.Qty} room{(p.Qty == 1 ? "" : "s")}" : "Any number of rooms") : null;
                    foreach (var (fid, name, det) in new[]
                    {
                        ("room", "Room control", "Room overview, screen control, sources, layouts, displays and audio for the room's screens"),
                        ("share", "Wireless sharing", "Browser sharing, AirPlay, Miracast and laptop cable: included in Meet Pro"),
                        ("panels", "Touch panels and controls", "Room touch panel, custom buttons, PIN"),
                        ("calendar", "Calendar", "The room's meetings from Microsoft 365 or Google"),
                        ("byom", "Bring your own meeting", "The laptop's meeting on the room screens, camera and microphone"),
                        ("idle", "Welcome and idle screens", "Welcome screen with the sharing QR code, idle signage, sleep"),
                        ("door", "The room's own door panel", "One door panel for this room (others are Book Pro)"),
                    }) included.Add(new(fid, name, Inc(), det));
                    proList.Add(new("recording", "Recording the room's screens", !on ? "locked" : pro ? (p.State == "trial" ? "trial" : "included") : "not", pro ? "" : "In the Plus tier", on && !pro));
                    addons.Add(AiItem("ai", "Meeting-room AI", "Live captions, meeting notes and summaries, voice commands, people count (private, on this PC)", p));
                    break;
                case "booking":
                    amount = p.State == "licensed" ? (p.Qty > 0 ? $"{p.Qty} door panel{(p.Qty == 1 ? "" : "s")} for other rooms" : "Any number of door panels") : p.State == "trial" ? "Any number of door panels during the trial" : null;
                    foreach (var (fid, name, det) in new[]
                    {
                        ("doors", "Door panels", "Book, check in, extend and end meetings at the door"),
                        ("calendars", "Calendars", "Microsoft 365 and Google room calendars"),
                        ("signage", "Signage on panels", "Pictures and videos on door panels between meetings"),
                        ("media", "Media library", "Content for the panels"),
                        ("reports", "Reports", "Room use, no-shows and check-ins"),
                    }) included.Add(new(fid, name, Inc(), det));
                    break;
                case "queue":
                    // 25 Dec 2026: Hipersign Queue Pro, licensed by counters open at the same time.
                    amount = p.State == "licensed" ? (p.Qty > 0 ? $"{p.Qty} open counter{(p.Qty == 1 ? "" : "s")}" : "Any number of counters") : p.State == "trial" ? "Any number of counters during the trial" : null;
                    foreach (var (fid, name, det) in new[]
                    {
                        ("join", "Tickets", "Kiosk with ticket printer, phone page by QR code, WhatsApp chat and reception"),
                        ("serve", "Counters", "Call, recall, hold, transfer, notes, priority rules with a reason for every place"),
                        ("tv", "Waiting-room screens", "Board, all counters or one number, voice in three languages, your own pictures and videos"),
                        ("appointments", "Appointments", "Online booking, reminders, check-in by code, calendar feed"),
                        ("journeys", "Visit journeys", "One ticket for a visit with several steps"),
                        ("manage", "Planning and reports", "Forecast, counters needed, reports by service and staff, ratings, several branches"),
                    }) included.Add(new(fid, name, Inc(), det));
                    break;
                case "signage":
                    // 12 Dec 2026: phase 1 of Hipersign Sign Pro.
                    amount = p.State == "licensed" ? (p.Qty > 0 ? $"{p.Qty} screen{(p.Qty == 1 ? "" : "s")}" : "Any number of screens") : p.State == "trial" ? "Any number of screens during the trial" : null;
                    foreach (var (fid, name, det) in new[]
                    {
                        ("screens", "Screens", "Pair Android, Windows and browser players with a code; groups, live status, screenshots"),
                        ("playlists", "Playlists", "Pictures, videos, web pages and text slides, with transitions and play dates"),
                        ("layouts", "Layouts", "Ready-made layouts: full screen, ticker, split, L-bar, menu board, portrait"),
                        ("schedule", "Schedule", "By day, hour and date, per screen or group, with priorities"),
                        ("alerts", "Alerts", "Emergency, warning and notice messages over everything, within seconds"),
                        ("offline", "Offline playback", "Screens keep playing from their own storage when the network is down"),
                        ("reports", "Proof of play", "What played where and how long, and screen uptime, with CSV export"),
                    }) if (fid != "reports" || p.Tier == "free" || lic.SignEdition() == null) included.Add(fid is "alerts" or "reports" && p.Tier == "free" ? new(fid, name, "not", det + ". Not in the free plan: upgrade to Standard or higher.", true) : new(fid, name, Inc(), det));
                    // 16 Dec 2026 (R1): what the Sign Pro Cloud free plan leaves out.
                    if (p.Tier == "free")
                        foreach (var (fid, name) in new[] { ("sync", "Screens in step and video walls"), ("kiosks", "Touch kiosks"), ("users", "More console users and branches"), ("approval", "Approval before publishing"), ("api", "API"), ("storage", "More than 1 GB of content") })
                            included.Add(new(fid, name, "not", "Not in the free plan: upgrade to Standard or higher.", true));
                    // 31 Dec 2026: what Plus and Enterprise add, on licences sold with the edition split.
                    else if (lic.SignEdition() != null)
                        foreach (var f in Licence.SignEditions)
                        {
                            var off = lic.FreeBlock(f.Id) != null;
                            proList.Add(new(f.Id, f.Name, !on ? "locked" : off ? "not" : p.State == "trial" ? "trial" : "included", off ? (f.Edition == "pro" ? "In Plus and Enterprise" : "In Enterprise") : f.Detail, on && off));
                        }
                    break;
            }
            // 24 Dec 2026: Way Pro. Standard has the 2D map, Plus adds 3D.
            if (id == "wayfinding")
            {
                amount = p.State == "licensed" ? (p.Qty > 0 ? $"{p.Qty} kiosk{(p.Qty == 1 ? "" : "s")}" : "Any number of kiosks") : p.State == "trial" ? "Any number of kiosks during the trial" : null;
                foreach (var (fid, name, det) in new[]
                {
                    ("map", "Map editor", "Draw floors, or start from a floor plan picture, PDF or DXF drawing"),
                    ("directory", "Directory and search", "Places, people, opening hours and live lists, in several languages"),
                    ("routes", "Routes", "The way across floors, step-free routes, closures and evacuation"),
                    ("phonemap", "Phone map", "The route on the visitor's phone from a QR code"),
                    ("insights", "Insights", "What visitors look for, and what they do not find"),
                }) included.Add(new(fid, name, Inc(), det));
                var flat = p.State == "licensed" && p.Tier == "standard";
                proList.Add(new("map3d", "3D map", !on ? "locked" : flat ? "not" : p.State == "trial" ? "trial" : "included", flat ? "In the Plus tier" : "The building in 3D, stacked floors and the animated walk", flat));
            }
            list.Add(new(id, id switch { "videowall" => "Wall Pro", "rooms" => "Meet Pro", "booking" => "Book Pro", "queue" => "Queue Pro", "wayfinding" => "Way Pro", _ => "Sign Pro" },
                p.State, stateText, on || p.State is "expired" ? TierName(p.Tier) : null, amount, p.Until, p.DaysLeft, included, proList, addons,
                p.State is not ("licensed" or "soon")));
        }
        var key = lic.Current();
        return new { products = list, partner = lic.Supplier(), customer = key.Customer, machine = key.Machine, keyId = key.Id, at = DateTime.UtcNow.ToString("o") };

        static Item Count(string id, string name, string what, int n, string unit) =>
            n == 0 ? new(id, name, "not", what + ". Not included in Standard, Plus or the trial.", true)
                   : new(id, name, "purchased", what + (n > 100000 ? ". Any number." : $". {n}{(unit.Length > 0 ? " " + unit : "")}."));
    }

    public static Item AiItem(string id, string name, string what, Licence.SuiteProduct p)
    {
        var w = what.Length > 0 ? what + ". " : "";
        if (p.State == "licensed" && p.Ai != null && DateTime.TryParse(p.Ai, out var u))
            return u > DateTime.UtcNow ? new(id, name, "purchased", $"{w}Yearly add-on, paid until {u:d MMM yyyy}.") : new(id, name, "ended", $"{w}The yearly add-on ended on {u:d MMM yyyy}.", true);
        if (p.State == "trial") return new(id, name, "trial", $"{w}Can be tried during the trial; afterwards it is a yearly add-on, not part of the product.", true);
        return new(id, name, "not", w + "A yearly add-on, not included in the product.", true);
    }
}
