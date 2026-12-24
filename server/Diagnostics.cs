using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 14 Dec 2026: Diagnose (System → Diagnose). Checks the controller and everything it runs: the wall engine, the
/// helper service, the PC, the licence, Sign Pro screens, LED processors, the AI, and what went wrong lately. Each
/// problem says what it means; the small ones have a "Fix it" button that does the fix here (start the helper,
/// restart the engine, restart screens that report an error, ask an LED processor again, switch on what a feature
/// needs). Bigger ones say who to call and where to look. "Download the diagnose file" makes one zip for Hipersign
/// support: the checks, versions, hardware, settings with every password and key removed, the event log, the server,
/// engine and helper logs, and the Sign Pro screens' own logs.
/// </summary>
public class Diagnostics
{
    readonly IServiceProvider _sp;
    readonly Store _store;
    public Diagnostics(IServiceProvider sp, Store store) { _sp = sp; _store = store; }

    /// <summary>One check. Product: suite (everything), wall, sign, book, meet. Status: ok, info, warn, bad.</summary>
    public record Check(string Id, string Product, string Status, string Area, string Title, string Detail, string? Fix = null, string? FixLabel = null, string? Page = null);

    T S<T>() where T : notnull => _sp.GetRequiredService<T>();

    public async Task<List<Check>> Run(Actor who)
    {
        var list = new List<Check>();
        void Add(string id, string prod, string st, string area, string title, string detail, string? fix = null, string? fixLabel = null, string? page = null) => list.Add(new Check(id, prod, st, area, title, detail, fix, fixLabel, page));
        var link = S<EngineLink>(); var sup = S<Supervisor>(); var health = S<Health>(); var lic = S<Licence>();

        // ---- the controller ----
        var li = lic.Current();
        Add("licence", "suite", li.State is "valid" ? (li.DaysLeft is < 30 ? "warn" : "ok") : li.State is "trial" ? "info" : "bad", "Licence",
            li.State is "valid" ? (li.DaysLeft is < 30 ? $"Licence ends in {li.DaysLeft} days" : "Licence is valid") : li.State is "trial" ? $"Trial{(li.DaysLeft is int d ? $", {d} days left" : "")}" : "Licence problem",
            li.Message, page: "features");
        // 15 Dec 2026: the support and updates plan of each product (per product, from the licence key).
        var pn = new Dictionary<string, (string Name, string Prod)> { ["videowall"] = ("Wall Pro", "wall"), ["rooms"] = ("Meet Pro", "meet"), ["booking"] = ("Book Pro", "book"), ["signage"] = ("Sign Pro", "sign"), ["wayfinding"] = ("Way Pro", "way") };
        foreach (var (pid, (pname, pprod)) in pn)
        {
            var sp = lic.Support(pid); if (sp.State is "none" or "trial") continue;
            if (sp.State == "ended") Add("support-" + pid, pprod, "warn", "Support plan", $"{pname}: the support and updates plan has ended", sp.Note + " Ask your supplier to renew it (System → Licence → Renew support).", page: "features");
            else if (sp.State == "ending") Add("support-" + pid, pprod, sp.DaysLeft <= 30 ? "warn" : "info", "Support plan", $"{pname}: support and updates end in {sp.DaysLeft} day{(sp.DaysLeft == 1 ? "" : "s")}", sp.Note + " Renew before then so updates keep coming.", page: "features");
            else Add("support-" + pid, pprod, "ok", "Support plan", $"{pname}: support and updates active", sp.Note);
        }
        var hs = await HelperClient.Call(new { op = "status" }, 2500);
        if (OperatingSystem.IsWindows())
            Add("helper", "suite", hs["error"] == null ? "ok" : "bad", "Helper service", hs["error"] == null ? "The helper service is running" : "The helper service is not running",
                hs["error"] == null ? "It installs updates and restarts things that stop." : "Updates cannot be installed and stopped parts are not restarted. " + (string?)hs["error"],
                hs["error"] == null ? null : "helper-start", "Start the helper", "system");
        var disk = health.Now.Disks?.FirstOrDefault();
        if (disk != null) Add("disk", "suite", disk.FreeGb >= 20 ? "ok" : disk.FreeGb >= 5 ? "warn" : "bad", "Disk", $"{disk.FreeGb:0} GB free on {disk.Name}",
            disk.FreeGb >= 20 ? "Enough room for media, recordings and updates." : "Keep 20 GB free. Delete old recordings and unused media (Media library shows where each file is used).", page: "media");
        if (health.Now.MemUsedPct > 90) Add("memory", "suite", "warn", "Memory", $"Memory {health.Now.MemUsedPct:0}% used", "Close programs on the controller PC, or lower the number of live sources.");
        if (health.Now.CpuTemp is > 85) Add("cputemp", "suite", "warn", "Processor", $"Processor at {health.Now.CpuTemp:0} °C", "Check the PC's fans and air flow; dust in the cabinet is the usual reason.");
        var since = DateTime.UtcNow.AddHours(-24).ToString("o");
        var fails = _store.Logs(null, null, 2000).Where(l => string.Compare(l.T, since, StringComparison.Ordinal) > 0 && !l.Res.Equals("OK", StringComparison.OrdinalIgnoreCase)).ToList();
        Add("events", "suite", fails.Count == 0 ? "ok" : fails.Count < 10 ? "info" : "warn", "Event log", fails.Count == 0 ? "Nothing failed in the last 24 hours" : $"{fails.Count} thing{(fails.Count == 1 ? "" : "s")} failed in the last 24 hours",
            fails.Count == 0 ? "" : "Latest: " + string.Join(" · ", fails.Take(3).Select(f => $"{f.Cat}: {f.Ev}")), page: "logs");

        // ---- Wall Pro ----
        {
            var mt = _store.Settings.Maintenance;
            if (mt.On) Add("maintenance", "wall", "warn", "Maintenance", "The walls are in maintenance mode", $"They show {(mt.Show == "black" ? "black" : "the maintenance slide")} instead of their layouts{(mt.By != "" ? $" (turned on by {mt.By})" : "")}. End it when the work is done.", "maint-off", "End maintenance", "system");
            if (sup.Paused) Add("engine", "wall", "warn", "Wall engine", "The wall engine is stopped for maintenance", sup.PausedUntil is DateTime pu ? $"It starts again by itself at {pu.ToLocalTime():HH:mm}." : "It stays stopped until someone starts it.", "engine-start", "Start the engine now", "system");
            else if (!link.Connected) Add("engine", "wall", "bad", "Wall engine", "The wall engine is not running", sup.Enabled ? "The wall shows nothing new until it runs. Restarting it usually solves this; if it keeps stopping, send the diagnose file." : "Development mode: the engine is not started by this server.",
                sup.Enabled ? "engine-restart" : null, "Restart the engine", "displays");
            else Add("engine", "wall", "ok", "Wall engine", "The wall engine is running", $"Version {link.Version}, {link.Status?["fps"]} frames a second{(sup.Restarts > 0 ? $", restarted {sup.Restarts} time{(sup.Restarts == 1 ? "" : "s")} since the server started" : "")}.");
            try
            {
                if (HwCheck.Run(link, health, _store) is var hw && JsonSerializer.SerializeToNode(hw, Json.Opts)?["items"] is JsonArray items)
                    foreach (var it in items.OfType<JsonObject>())
                    {
                        var area = (string?)it["area"] ?? ""; if (area is "Wall engine" or "Disk") continue;
                        var res = (string?)it["result"] ?? "ok";
                        Add("hw-" + Regex.Replace(area.ToLowerInvariant(), "[^a-z0-9]+", "-"), "wall", res == "fail" ? "bad" : res, area, (string?)it["detail"] ?? "", (string?)it["fix"] ?? "", page: "displays");
                    }
            }
            catch { }
            var leds = S<LedProcessors>();
            foreach (var p in _store.LedProcs)
            {
                var st = leds.Of(p.Id);
                Add("led-" + p.Id, "wall", st.Online ? "ok" : "warn", "LED processor", st.Online ? $"{p.Name} answers" : $"{p.Name} does not answer",
                    st.Online ? $"{st.ModelSeen}, brightness {st.Brightness?.ToString() ?? "?"}%" : $"{p.Host}: {st.Error}. Check that it is switched on, its network cable, and that its IP address has not changed.", st.Online ? null : "led-check", "Ask it again", "led");
            }
        }

        // ---- Sign Pro ----
        var ds = S<DigitalSignage>();
        if (_store.DsPlayers.Count > 0)
        {
            var now = DateTime.UtcNow; var off = new List<string>(); var err = new List<string>(); var low = new List<string>(); var oldWv = new List<string>(); var oldApp = new List<string>(); var badClock = new List<string>(); var noBack = new List<string>();
            // 14 Dec 2026: the Android player app the controller has, to spot boxes running an older one.
            var apk = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "android", "HipersignSignPlayer.apk"));
            var appNow = File.Exists(apk) ? "1.0." + DigitalSignage.AppsBuild : null;
            var winNow = File.Exists(Path.Combine(Path.GetDirectoryName(apk) ?? "", "..", "connect", "HipersignSignPlayer-Setup.exe")) ? "0.9." + DigitalSignage.AppsBuild : null;
            foreach (var p in _store.DsPlayers)
            {
                var l = ds.LiveOf(p.Id); var online = l?.Seen is DateTime seen && now - seen < TimeSpan.FromSeconds(90);
                if (!online) { if (SignageWatch.InHours(p, DigitalSignage.LocalNow(p))) off.Add(p.Name); continue; }
                if (!string.IsNullOrEmpty(l!.Error)) err.Add(p.Name);
                if (l.Dev is JsonObject dv && (double?)dv["freeMb"] is double fm && fm >= 0 && fm < 1024) low.Add(p.Name);
                if (l.Dev is JsonObject dw)
                {
                    if ((double?)dw["clockOffSec"] is double cos && Math.Abs(cos) >= 120) badClock.Add($"{p.Name} ({(Math.Abs(cos) >= 3600 ? $"{Math.Abs(cos) / 3600:0.#} h" : $"{Math.Round(Math.Abs(cos) / 60)} min")})");
                    var bv = (string?)dw["browser"] ?? ""; if (int.TryParse(bv.Split('.')[0], out var major) && major > 0 && major < 90) oldWv.Add($"{p.Name} ({major})");
                    // 15 Dec 2026: an Android box where the player may not open itself again after an app update.
                    if (dw["home"] is JsonValue && (bool?)dw["home"] == false && (bool?)dw["overlay"] == false && (bool?)dw["owner"] == false) noBack.Add(p.Name);
                    var av = (string?)dw["app"] ?? "";
                    // 15 Dec 2026: the Windows player too (version 0.9.N, the same build number as this controller).
                    if (winNow != null && av.StartsWith("0.9.") && av != winNow && int.TryParse(av[4..], out var wn) && int.TryParse(winNow[4..], out var wc) && wn < wc) oldApp.Add($"{p.Name} ({av})");
                    if (appNow != null && av.StartsWith("1.0.") && av != appNow && int.TryParse(av[4..], out var an) && int.TryParse(appNow[4..], out var cn) && an < cn) oldApp.Add($"{p.Name} ({av})");
                }
            }
            Add("ds-offline", "sign", off.Count == 0 ? "ok" : "warn", "Sign Pro screens", off.Count == 0 ? "Every screen that should be on is online" : $"{off.Count} screen{(off.Count == 1 ? " is" : "s are")} offline",
                off.Count == 0 ? "" : string.Join(", ", off.Take(8)) + (off.Count > 8 ? "…" : "") + ". Check the screen's power and network; the player app restarts itself after a power cut.", page: "signage");
            if (err.Count > 0) Add("ds-errors", "sign", "warn", "Sign Pro screens", $"{err.Count} screen{(err.Count == 1 ? " reports" : "s report")} a problem", string.Join(", ", err.Take(8)) + ". A restart of the player usually clears it.", "ds-restart", "Restart those players", "signage");
            if (low.Count > 0) Add("ds-storage", "sign", "warn", "Sign Pro screens", $"Storage nearly full on {low.Count} screen{(low.Count == 1 ? "" : "s")}", string.Join(", ", low.Take(8)) + ". Remove unused videos from their playlists, or use a box with more storage.", page: "signage");
            if (oldApp.Count > 0) Add("ds-app", "sign", "warn", "Sign Pro screens", $"{oldApp.Count} screen{(oldApp.Count == 1 ? " runs" : "s run")} an older player app", string.Join(", ", oldApp.Take(8)) + $". This controller has the newest. Update them: Windows players and Android boxes set up as kiosk install by themselves, other Android boxes ask once on their screen.", "ds-update", "Update the player apps", "signage");
            if (badClock.Count > 0) Add("ds-clock", "sign", "warn", "Sign Pro screens", $"The clock is wrong on {badClock.Count} screen{(badClock.Count == 1 ? "" : "s")}", string.Join(", ", badClock.Take(8)) + ". Playing and schedules use the controller's time, but secure connections, logs and USB playback need the box's own clock: set its date, time and time zone (automatic time) in the box's settings.", page: "signage");
            if (noBack.Count > 0) Add("ds-comeback", "sign", "info", "Sign Pro screens", $"{noBack.Count} Android box{(noBack.Count == 1 ? "" : "es")}: player reopens after updates with a timer only", string.Join(", ", noBack.Take(8)) + ". That works on most boxes. If one ever stays on the Android menu after an update or power cut: on the box press Back five times quickly → \"Allow Display over other apps\" or \"Make the player the home app\".", page: "signage");
            if (oldWv.Count > 0) Add("ds-webview", "sign", "info", "Sign Pro screens", $"Old built-in browser on {oldWv.Count} screen{(oldWv.Count == 1 ? "" : "s")}", string.Join(", ", oldWv.Take(8)) + ". The player is made to work with it, but some web pages shown on these screens may look wrong. If the box allows it, update \"Android System WebView\" (Settings, Apps, or the box maker's update).", page: "signage");
            var waiting = _store.DsPlayers.Where(p => p.Default == "" && _store.Settings.DsDefault == "" && !_store.DsEvents.Any(e => e.On)).Select(p => p.Name).ToList();
            if (waiting.Count > 0) Add("ds-nothing", "sign", "warn", "Sign Pro content", "Some screens have nothing to play", string.Join(", ", waiting.Take(8)) + " show a waiting screen. Choose what every screen plays when nothing is scheduled.", page: "signage");
            var n = _store.Settings.DsNotify;
            if (n.On && _store.Settings.SmtpHost.Length == 0 && string.IsNullOrEmpty(n.WaUrl)) Add("ds-alerts", "sign", "warn", "Sign Pro alerts", "Alerts are on but cannot be sent", "Set up email (System → Email) or a WhatsApp gateway (Sign Pro → Alerts).", page: "signage/alerts");
            if (_store.Settings.DsApproval && !_store.Users.Any(u => u.Role == Roles.Admin || u.SignApprover)) Add("ds-approver", "sign", "bad", "Sign Pro approval", "Approval is on but nobody can approve", "Changes from editors wait for ever. Make someone an approver (Users & access), or switch approval off.", "ds-approval-off", "Switch approval off", "signage/approvals");
            if (_store.Settings.DsReportMail.On && _store.Settings.SmtpHost.Length == 0) Add("ds-reportmail", "sign", "warn", "Sign Pro reports", "The weekly report email cannot be sent", "Set up email first (System → Email).", page: "system");
            var used = _store.DsPlaylists.SelectMany(p => p.Items).Where(i => i.Kind == "media").Select(i => i.Src).ToHashSet();
            var missing = _store.Sources.Where(s => used.Contains(s.Id) && ds.MediaFile(s) == null).Select(s => s.Name).ToList();
            if (missing.Count > 0) Add("ds-missing", "sign", "bad", "Sign Pro media", $"{missing.Count} file{(missing.Count == 1 ? " is" : "s are")} missing from the controller", string.Join(", ", missing.Take(6)) + ". Upload them again in the Media library; screens skip them meanwhile.", page: "media");
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            var expired = _store.Sources.Where(s => used.Contains(s.Id) && !string.IsNullOrEmpty(s.Expires) && string.Compare(s.Expires, today, StringComparison.Ordinal) < 0).Select(s => s.Name).ToList();
            if (expired.Count > 0) Add("ds-expired", "sign", "info", "Sign Pro media", $"{expired.Count} expired file{(expired.Count == 1 ? " is" : "s are")} still in playlists", string.Join(", ", expired.Take(6)) + ". They no longer play; remove them or change their expiry date.", page: "media");
            if (_store.DsPlayers.Any(p => p.Audience) && !_store.Settings.AiOn) Add("ds-ai", "sign", "warn", "Sign Pro audience counter", "Screens count viewers but the Private AI is off", "The audience counter needs it to count faces.", "ai-on", "Switch the AI on", "wallai");
        }

        // ---- Private AI ----
        if (_store.Settings.AiOn)
        {
            var ai = S<Ai>();
            Add("ai", "suite", ai.TextReady || ai.VisionReady ? "ok" : "warn", "Private AI", ai.TextReady || ai.VisionReady ? "The AI is running" : "The AI is switched on but no model is running",
                ai.TextReady || ai.VisionReady ? "" : "Install the AI pack, or check the AI box address, on the AI page.", page: "wallai");
        }
        return list;
    }

    /// <summary>A "Fix it" button: does the fix and says what happened (null id = unknown fix).</summary>
    public async Task<(bool ok, string message)> Fix(string id, Actor who)
    {
        switch (id)
        {
            case "helper-start":
                if (HelperClient.TryStartService() is string why) return (false, why);
                _store.Log(who, "System", "Diagnose: started the helper service"); return (true, "The helper service is starting.");
            case "maint-off":
                if (!_store.Settings.Maintenance.On) return (true, "Maintenance mode is already off.");
                _store.Settings.Maintenance.On = false; _store.Settings.Maintenance.Since = null; _store.Settings.Maintenance.By = "";
                _store.SaveSettings(_store.Settings); S<EngineLink>().SendScene(); _store.Done("engine");
                _store.Log(who, "System", "Diagnose: ended maintenance mode"); return (true, "Maintenance ended: the walls show their layouts again.");
            case "engine-start":
                S<Supervisor>().Resume(who); return (true, "The wall engine is starting.");
            case "engine-restart":
                var sup = S<Supervisor>(); if (!sup.Enabled) return (false, "The engine is not supervised on this machine.");
                sup.Restart(who); _store.Log(who, "System", "Diagnose: restarted the wall engine"); return (true, "The wall engine is restarting; the wall comes back in a few seconds.");
            case "led-check":
                var leds = S<LedProcessors>(); var back = 0;
                foreach (var p in _store.LedProcs) { await leds.Check(p); if (leds.Of(p.Id).Online) back++; }
                return (true, back == _store.LedProcs.Count ? "Every LED processor answers now." : $"{back} of {_store.LedProcs.Count} answer. Check the others' power and network.");
            case "ds-restart":
                var ds = S<DigitalSignage>(); var n = 0;
                foreach (var p in _store.DsPlayers) { var l = ds.LiveOf(p.Id); if (l != null && !string.IsNullOrEmpty(l.Error) && l.Seen is DateTime s && DateTime.UtcNow - s < TimeSpan.FromSeconds(90)) { ds.Command(p.Id, "restart"); n++; } }
                _store.Log(who, "Signage", $"Diagnose: restarted {n} player{(n == 1 ? "" : "s")} that reported a problem"); return (true, $"Restarting {n} player{(n == 1 ? "" : "s")}.");
            case "ds-update":
                {
                    var (nu, ask) = S<DigitalSignage>().UpdatePlayers();
                    _store.Log(who, "Signage", $"Diagnose: sent the player app update to {nu} screen{(nu == 1 ? "" : "s")}");
                    return (true, $"Sent the update to {nu} screen{(nu == 1 ? "" : "s")}." + (ask > 0 ? $" {ask} Android box{(ask == 1 ? " asks" : "es ask")} once on its screen: press OK there." : ""));
                }
            case "ds-approval-off":
                _store.Settings.DsApproval = false; _store.SaveSettings(_store.Settings); _store.Log(who, "Signage", "Diagnose: switched approval off");
                return (true, "Approval is off: editors' changes go to the screens straight away.");
            case "ai-on":
                _store.Settings.AiOn = true; _store.SaveSettings(_store.Settings); _store.Log(who, "AI", "Diagnose: switched the Private AI on");
                return (true, "The AI is switched on. It starts in a minute when its models are installed.");
        }
        return (false, "unknown");
    }

    // ---------- the diagnose file ----------
    static readonly Regex Secret = new("(pass|secret|key|token|pfx|cert|salt|hash|otp|totp|signature|private|pin)", RegexOptions.IgnoreCase);
    /// <summary>Settings with every password, key and token replaced, at any depth.</summary>
    public static JsonNode? Redact(JsonNode? n)
    {
        if (n is JsonObject o)
            foreach (var kv in o.ToList())
                if (Secret.IsMatch(kv.Key) && kv.Value is JsonValue v && v.ToString().Length > 0) o[kv.Key] = "(hidden)";
                else Redact(kv.Value);
        else if (n is JsonArray a) foreach (var x in a) Redact(x);
        return n;
    }
    static string Tail(string file, int max)
    {
        try
        {
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length > max) fs.Seek(-max, SeekOrigin.End);
            using var r = new StreamReader(fs); return (fs.Length > max ? "…(older lines left out)\n" : "") + r.ReadToEnd();
        }
        catch (Exception e) { return "(could not read: " + e.Message + ")"; }
    }

    public async Task<byte[]> Bundle(Actor who, JsonArray? events = null)
    {
        var checks = await Run(who);
        var mi = S<MachineInfo>(); var machine = mi.Now; var findings = machine != null ? VersionCheck.Run(machine) : new List<VersionCheck.Finding>();
        var health = S<Health>(); var link = S<EngineLink>(); var lic = S<Licence>().Current(); var ds = S<DigitalSignage>(); var leds = S<LedProcessors>();
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Text(string name, string text) { var e = zip.CreateEntry(name, CompressionLevel.Optimal); using var w = new StreamWriter(e.Open(), new UTF8Encoding(false)); w.Write(text); }
            void Json(string name, object? o) => Text(name, JsonSerializer.Serialize(o, new JsonSerializerOptions(WallPro.Json.Opts) { WriteIndented = true }));
            var ver = typeof(Store).Assembly.GetName().Version?.ToString(3);
            var summary = new StringBuilder();
            summary.AppendLine($"Hipersign Pro Suite diagnose file");
            summary.AppendLine($"Made {DateTime.Now:yyyy-MM-dd HH:mm:ss} (UTC{DateTimeOffset.Now:zzz}) by {who.Name}");
            summary.AppendLine($"Machine {Environment.MachineName}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}, server {ver}, package {Updates.Installed()?.Version}");
            summary.AppendLine($"Licence: {lic.State} {lic.Edition} for {lic.Customer}, {lic.Displays} displays, id {lic.Id}, ends {lic.Expires ?? "never"}");
            summary.AppendLine($"Engine: {(link.Connected ? "running, version " + link.Version : "not running")}");
            summary.AppendLine(); summary.AppendLine("Checks:");
            foreach (var c in checks.Where(c => c.Status != "ok")) summary.AppendLine($"  [{c.Status.ToUpperInvariant()}] {c.Area}: {c.Title}. {c.Detail}");
            if (!checks.Any(c => c.Status != "ok")) summary.AppendLine("  Everything checked is fine.");
            summary.Append(SupportPack.Report(machine, findings));
            if (Supervisor.LastCrash is JsonNode lc) { summary.AppendLine(); summary.AppendLine($"Last wall engine crash: {lc["time"]} {lc["code"]} in {lc["module"]} {lc["what"]}"); }
            summary.AppendLine(); summary.AppendLine("Support code (what the QR code on the Support page holds):"); summary.AppendLine("  " + SupportPack.Code(machine, findings, link));
            Text("README.txt", summary.ToString());
            Json("checks.json", checks);
            Json("health.json", health.Now);
            try { Json("hardware-check.json", HwCheck.Run(link, health, _store)); } catch (Exception e) { Text("hardware-check.txt", e.Message); }
            Json("engine.json", new { link.Connected, link.Version, status = link.Status, adapters = link.Adapters });
            Json("licence.json", new { lic.State, lic.Message, lic.Edition, lic.Customer, lic.Displays, lic.Expires, lic.DaysLeft, lic.Machine, lic.Id, lic.Tier, products = new[] { "videowall", "meeting", "booking", "signage" }.Select(p => S<Licence>().ProductState(p)) });
            Json("settings.json", Redact(JsonSerializer.SerializeToNode(_store.Settings, WallPro.Json.Opts)));
            Json("updates.json", new { installed = Updates.Installed(), status = Updates.ReadStatus(), backups = Updates.Backups() });
            Json("counts.json", new { sources = _store.Sources.Count, layouts = _store.Layouts.Count, walls = _store.Walls.Count(), users = _store.Users.Count, screens = _store.DsPlayers.Count, playlists = _store.DsPlaylists.Count, signLayouts = _store.DsLayouts.Count, kiosks = _store.DsKiosks.Count, schedule = _store.DsEvents.Count, ledProcessors = _store.LedProcs.Count });
            Json("sources.json", _store.Sources.Select(s => new { s.Id, s.Name, s.Type, addr = Regex.Replace(s.Addr ?? "", @"//[^/@\s]+@", "//(hidden)@") }));
            Json("walls.json", _store.Walls);
            Json("events.json", _store.Logs(null, null, 3000));
            Text("server-log.txt", string.Join("\n", ServerLog.Lines()));
            foreach (var f in new[] { "engine.log", "helper.log", "update.log", "updates.log" })
            { var p = Path.Combine(_store.DataDir, f); if (File.Exists(p)) Text("logs/" + f, Tail(p, 4_000_000)); }
            try { foreach (var f in Directory.EnumerateFiles(_store.DataDir, "*.log").Where(f => !new[] { "engine.log", "helper.log", "update.log", "updates.log" }.Contains(Path.GetFileName(f))).Take(10)) Text("logs/" + Path.GetFileName(f), Tail(f, 1_000_000)); } catch { }
            // Sign Pro: each screen with what it reported and its own log (the player keeps the last 300 lines).
            Json("signage/screens.json", _store.DsPlayers.Select(p => { var l = ds.LiveOf(p.Id); return new { p.Id, p.Name, p.Groups, p.Orientation, p.Platform, p.Default, p.Sync, p.Span, p.Audience, seen = l?.Seen, l?.Error, l?.Showing, dev = l?.Dev, asleep = l?.Asleep, log = l?.Log, logAt = l?.LogAt }; }));
            SupportPack.AddTo(zip, _store, machine, findings, events);
            Json("led.json", _store.LedProcs.Select(p => { var st = leds.Of(p.Id); return new { p.Name, p.Model, p.Host, p.Port, st.Online, st.ModelSeen, st.Brightness, st.Display, st.Error, st.Seen }; }));
        }
        _store.Log(who, "System", "Downloaded the diagnose file");
        return ms.ToArray();
    }
}

/// <summary>14 Dec 2026: the last 3000 lines the server logged (warnings and errors, and start-up), kept in memory for
/// the diagnose file: the service's console output is not kept anywhere else.</summary>
public sealed class ServerLog : ILoggerProvider
{
    static readonly ConcurrentQueue<string> Q = new();
    public static IEnumerable<string> Lines() => Q.ToArray();
    public static void Add(string line) { Q.Enqueue(line); while (Q.Count > 3000 && Q.TryDequeue(out _)) { } }
    public ILogger CreateLogger(string category) => new L(category);
    public void Dispose() { }
    sealed class L : ILogger
    {
        readonly string _cat; public L(string c) => _cat = c.Replace("WallPro.", "");
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Information && (level >= LogLevel.Warning || !_cat.StartsWith("Microsoft.AspNetCore"));
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> fmt)
        {
            if (!IsEnabled(level)) return;
            Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level.ToString()[..4].ToUpperInvariant()} {_cat}: {fmt(state, ex)}{(ex != null ? "\n  " + ex : "")}");
        }
    }
}
