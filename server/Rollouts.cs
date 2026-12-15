using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>1.4 central management phase 2: one update package sent to many controllers, a few at a time.</summary>
public class Rollout
{
    public string Id { get; set; } = "";
    public string File { get; set; } = "";          // package name in the central console's updates folder
    public string Version { get; set; } = "";
    public string Sha { get; set; } = "";           // SHA-256 of the package file, checked by each controller after download
    public long Bytes { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime? Finished { get; set; }
    public string By { get; set; } = "";
    /// <summary>running, paused, done, cancelled.</summary>
    public string State { get; set; } = "running";
    public string? Note { get; set; }
    public int Batch { get; set; } = 1;             // controllers updated at the same time
    public bool StopOnFail { get; set; } = true;    // pause the rollout when one controller fails
    public bool WaitIdle { get; set; } = true;      // wait while a room is in use or a recording is running
    public int? FromHour { get; set; }              // only start updates between these hours (central console's time)
    public int? ToHour { get; set; }
    public List<RolloutTarget> Targets { get; set; } = new();
}

public class RolloutTarget
{
    public string Device { get; set; } = "";
    public string Name { get; set; } = "";
    public string Site { get; set; } = "";
    /// <summary>waiting, sending, downloading, installing, done, failed, skipped.</summary>
    public string State { get; set; } = "waiting";
    public int Pct { get; set; }
    public string? Message { get; set; }
    public string? From { get; set; }
    public DateTime? Started { get; set; }
    public DateTime Changed { get; set; } = DateTime.UtcNow;
    public DateTime? RetryAt { get; set; }
}

/// <summary>Central console: starts each controller's update when its turn comes, and follows it to the end.</summary>
public class RolloutRunner : BackgroundService
{
    readonly Store _store; readonly Fleet _fleet; readonly ILogger<RolloutRunner> _log;
    readonly object _gate = new();
    static readonly string[] Active = { "sending", "downloading", "installing" };
    static readonly string[] Final = { "done", "failed", "skipped" };
    public static string PackageDir = "";

    public RolloutRunner(Store store, Fleet fleet, ILogger<RolloutRunner> log)
    {
        _store = store; _fleet = fleet; _log = log;
        Fleet.Reported += OnReport;
        Fleet.UpdateProgress += OnProgress;
    }

    static readonly Actor Me = new("rollout", "Update rollout", Roles.Admin);
    void Save(Rollout r) => _store.SaveRollout(r);
    void Set(RolloutTarget t, string state, string? msg = null, int? pct = null)
    {
        t.State = state; t.Changed = DateTime.UtcNow; if (msg != null) t.Message = msg; if (pct != null) t.Pct = pct.Value;
    }

    public static string? Problem(Rollout r) =>
        !System.IO.File.Exists(Path.Combine(PackageDir, r.File)) ? $"The package {r.File} is no longer on this console." : null;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await Tick(); } catch (Exception e) { _log.LogWarning(e, "rollout"); }
            await Task.Delay(5000, stop).ContinueWith(_ => { });
        }
    }

    public static bool InHours(Rollout r, DateTime local)
    {
        if (r.FromHour is not int f || r.ToHour is not int t || f == t) return true;
        var h = local.Hour;
        return f < t ? h >= f && h < t : h >= f || h < t;   // e.g. 22 to 6 crosses midnight
    }

    async Task Tick()
    {
        foreach (var r in _store.Rollouts.Where(x => x.State == "running").ToList())
        {
            var now = DateTime.UtcNow; bool changed = false;
            // Controllers that stopped answering.
            foreach (var t in r.Targets.Where(t => Active.Contains(t.State)))
            {
                var limit = t.State == "installing" ? TimeSpan.FromMinutes(15) : TimeSpan.FromMinutes(30);
                if (now - t.Changed > limit)
                {
                    Set(t, "failed", t.State == "installing" ? "Did not come back after installing. Check the controller." : "No progress from the controller.");
                    changed = true; Event(t, "problem", $"Update to {r.Version} failed: {t.Message}");
                }
            }
            if (r.StopOnFail && r.Targets.Any(t => t.State == "failed"))
            {
                r.State = "paused"; r.Note = $"Paused because {r.Targets.First(t => t.State == "failed").Name} failed. Check it, then press Resume to carry on with the others.";
                _store.Log(Me, "Sites", $"Update rollout to {r.Version} paused: {r.Targets.First(t => t.State == "failed").Name} failed"); Save(r); continue;
            }
            if (r.Targets.All(t => Final.Contains(t.State)))
            {
                r.State = "done"; r.Finished = now; var ok = r.Targets.Count(t => t.State == "done");
                r.Note = $"{ok} of {r.Targets.Count} updated" + (r.Targets.Any(t => t.State == "failed") ? $", {r.Targets.Count(t => t.State == "failed")} failed" : "");
                _store.Log(Me, "Sites", $"Update rollout to {r.Version} finished: {r.Note}"); Save(r); continue;
            }
            var prob = Problem(r);
            if (prob != null) { r.State = "paused"; r.Note = prob; Save(r); continue; }
            if (!InHours(r, DateTime.Now))
            {
                var note = $"Waiting for the update hours ({r.FromHour:00}:00–{r.ToHour:00}:00).";
                if (r.Note != note) { r.Note = note; changed = true; }
                if (changed) Save(r);
                continue;
            }
            if (r.Note?.StartsWith("Waiting for the update hours") == true) { r.Note = null; changed = true; }
            var slots = Math.Clamp(r.Batch, 1, 50) - r.Targets.Count(t => Active.Contains(t.State));
            foreach (var t in r.Targets.Where(t => t.State == "waiting" && (t.RetryAt == null || t.RetryAt <= now)).ToList())
            {
                if (slots <= 0) break;
                var dev = _store.Devices.FirstOrDefault(d => d.Id == t.Device);
                if (dev == null) { Set(t, "skipped", "The controller was removed."); changed = true; continue; }
                if (!_fleet.IsOnline(dev.Id)) { if (t.Message != "Offline; it is updated when it comes back.") { t.Message = "Offline; it is updated when it comes back."; changed = true; } continue; }
                if (dev.Status?["caps"]?.AsArray().Any(x => (string?)x == "update") != true)
                { Set(t, "failed", "This controller runs a version before 1.4, which cannot be updated from here. Install 1.4 on it once with the installer."); changed = true; continue; }
                var cur = Installed(dev);
                if (cur == r.Version) { Set(t, "done", $"Already on {r.Version}.", 100); changed = true; continue; }
                slots--;
                t.From = cur; t.Started = now; t.RetryAt = null; Set(t, "sending", "Asking the controller to update", 0); Save(r);
                var res = await _fleet.Command(dev.Id, new { cmd = "update", rollout = r.Id, version = r.Version, sha = r.Sha, bytes = r.Bytes, waitIdle = r.WaitIdle }, 15000);
                lock (_gate)
                {
                    if (res == null) { Set(t, "waiting", "No answer; trying again in 2 minutes."); t.RetryAt = now.AddMinutes(2); }
                    else if ((bool?)res["ok"] == true) { if (t.State == "sending") Set(t, "downloading", "Downloading the package", 0); Event(t, "info", $"Updating to {r.Version}"); }
                    else if ((bool?)res["busy"] == true) { Set(t, "waiting", (string?)res["text"] + " Trying again in 5 minutes."); t.RetryAt = now.AddMinutes(5); }
                    else { Set(t, "failed", (string?)res["text"] ?? "The controller refused the update."); Event(t, "problem", $"Update to {r.Version} refused: {t.Message}"); }
                }
                changed = true;
            }
            if (changed) Save(r);
        }
    }

    /// <summary>Version installed on a controller (from its last status).</summary>
    public static string? Installed(Device d) => (string?)d.Status?["update"]?["package"] ?? (string?)d.Status?["version"] ?? d.Version;

    void Event(RolloutTarget t, string level, string text) => _fleet.Note(t.Device, level, text);

    /// <summary>The controller's progress messages: {type:"upd", rollout, state, pct, text}.</summary>
    void OnProgress(Device dev, JsonNode m)
    {
        var r = _store.Rollouts.FirstOrDefault(x => x.Id == (string?)m["rollout"]); if (r == null) return;
        var t = r.Targets.FirstOrDefault(x => x.Device == dev.Id); if (t == null || Final.Contains(t.State)) return;
        lock (_gate)
        {
            var st = (string?)m["state"]; var text = (string?)m["text"];
            switch (st)
            {
                case "downloading": Set(t, "downloading", text ?? "Downloading the package", (int?)m["pct"]); break;
                case "installing": Set(t, "installing", text ?? "Installing; the wall restarts", 100); break;
                case "busy": Set(t, "waiting", (text ?? "The room is in use.") + " Trying again in 5 minutes."); t.RetryAt = DateTime.UtcNow.AddMinutes(5); break;
                case "failed": Set(t, "failed", text ?? "The update failed."); Event(t, "problem", $"Update to {r.Version} failed: {t.Message}"); break;
                default: return;
            }
        }
        Save(r);
    }

    /// <summary>Each status from a controller: an update it was installing has finished (or was undone).</summary>
    void OnReport(Device dev, JsonNode? status)
    {
        foreach (var r in _store.Rollouts.Where(x => x.State is "running" or "paused"))
        {
            var t = r.Targets.FirstOrDefault(x => x.Device == dev.Id && Active.Contains(x.State)); if (t == null) continue;
            // While installing, "to" is the new version; after an undo, "from" is the version that was undone.
            var u = status?["update"]; var st = (string?)u?["state"]; var to = (string?)u?["to"]; var from = (string?)u?["from"];
            DateTime? upd = null; try { upd = (DateTime?)u?["updated"]; } catch { }
            if (t.Started != null && upd != null && upd < t.Started) continue;   // an older update's result
            lock (_gate)
            {
                if (st == "done" && (to == r.Version || Installed(dev) == r.Version)) { Set(t, "done", $"Running {r.Version}", 100); Event(t, "ok", $"Updated to {r.Version}"); }
                else if (st is "rolledback" or "failed" && (from == r.Version || to == r.Version)) { Set(t, "failed", (string?)u?["message"] ?? "The update was undone."); Event(t, "problem", $"Update to {r.Version} undone: {t.Message}"); }
                else if (st is "applying" or "started" && to == r.Version && t.State != "installing") Set(t, "installing", st == "started" ? "Installed; waiting for it to start" : "Installing; the wall restarts", 100);
                else continue;
            }
            Save(r);
        }
    }

    public Rollout Create(string file, Updates.Manifest m, IEnumerable<Device> devices, int batch, bool stopOnFail, bool waitIdle, int? fromHour, int? toHour, Actor by)
    {
        var path = Path.Combine(PackageDir, file);
        string sha; using (var f = System.IO.File.OpenRead(path)) sha = Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
        var r = new Rollout
        {
            Id = Store.NewId("ro"), File = file, Version = m.Version, Sha = sha, Bytes = new FileInfo(path).Length, By = by.Name,
            Batch = Math.Clamp(batch, 1, 50), StopOnFail = stopOnFail, WaitIdle = waitIdle,
            FromHour = fromHour is >= 0 and < 24 ? fromHour : null, ToHour = toHour is >= 0 and < 24 ? toHour : null,
            Targets = devices.Select(d => new RolloutTarget { Device = d.Id, Name = d.Name, Site = d.Site, From = Installed(d) }).ToList(),
        };
        Save(r);
        _store.Log(by, "Sites", $"Started sending update {m.Version} to {r.Targets.Count} controller(s), {r.Batch} at a time");
        return r;
    }

    public string? Act(Rollout r, string act, string? device, Actor by)
    {
        lock (_gate)
        {
            switch (act)
            {
                case "pause": if (r.State != "running") return "The rollout is not running."; r.State = "paused"; r.Note = $"Paused by {by.Name}. Updates already started finish."; break;
                case "resume":
                    if (r.State != "paused") return "The rollout is not paused.";
                    if (Problem(r) is string p) return p;
                    foreach (var t in r.Targets.Where(t => t.State == "failed" && (device == null || t.Device == device))) { t.State = "skipped"; t.Message = "Failed: " + t.Message; }
                    r.State = "running"; r.Note = null; break;
                case "retry":
                    var tr = r.Targets.FirstOrDefault(t => t.Device == device && t.State is "failed" or "skipped") ?? null;
                    if (tr == null) return "Nothing to try again.";
                    Set(tr, "waiting", "Trying again", 0); tr.RetryAt = null;
                    if (r.State is "done" or "paused") { r.State = "running"; r.Finished = null; r.Note = null; }
                    break;
                case "skip":
                    var ts = r.Targets.FirstOrDefault(t => t.Device == device && t.State == "waiting");
                    if (ts == null) return "Only a controller that is still waiting can be skipped.";
                    Set(ts, "skipped", $"Skipped by {by.Name}"); break;
                case "cancel":
                    if (r.State is "done" or "cancelled") return "The rollout has finished.";
                    foreach (var t in r.Targets.Where(t => t.State == "waiting")) Set(t, "skipped", "Cancelled");
                    r.State = "cancelled"; r.Finished = DateTime.UtcNow; r.Note = $"Cancelled by {by.Name}. Updates already started finish on their own."; break;
                default: return "Unknown action.";
            }
        }
        Save(r);
        _store.Log(by, "Sites", $"Update rollout to {r.Version}: {act}{(device != null ? " " + r.Targets.FirstOrDefault(t => t.Device == device)?.Name : "")}");
        return null;
    }
}

/// <summary>Controller side of a rollout: download the package from the central console, check it and hand it to the helper.</summary>
public static class RemoteUpdate
{
    static int _running;
    public static Action? BeforeExit;   // keeps sign-ins across the restart

    /// <summary>Hands a checked package to the helper service; the server then exits and the keeper starts the new version.</summary>
    public static async Task<JsonObject> HandOver(object request)
    {
        var r = await HelperClient.Call(request, 120000);
        if (r["error"] != null) return r;
        BeforeExit?.Invoke();
        _ = Task.Run(async () => { await Task.Delay(1500); Environment.Exit(0); });
        return r;
    }

    /// <summary>15 Dec 2026: why this controller may not install a package (its support plan), or null.</summary>
    public static Func<Updates.Manifest, string?>? Gate;
    /// <summary>Starts the work and answers at once; progress goes to the central console as "upd" messages.</summary>
    public static object Start(JsonNode m, string baseUrl, string? pin, string device, string token, string folder, Func<string?> busy,
                               Func<object, Task> send, Store store, Actor central)
    {
        var rid = (string?)m["rollout"] ?? ""; var version = (string?)m["version"] ?? ""; var sha = ((string?)m["sha"] ?? "").ToLowerInvariant();
        if (rid.Length == 0 || sha.Length != 64) return new { ok = false, text = "The update request is not complete." };
        if (Updates.Installed()?.Version == version) return new { ok = false, text = $"Already on {version}." };
        if (busy() is string why) return new { ok = false, busy = true, text = why };
        if (Interlocked.Exchange(ref _running, 1) == 1) return new { ok = false, busy = true, text = "An update is already being downloaded." };
        _ = Task.Run(async () =>
        {
            Task Say(string state, string? text = null, int? pct = null) => send(new { type = "upd", rollout = rid, state, text, pct });
            var path = Path.Combine(folder, $"central-{Clean(version)}.wpu");
            try
            {
                Directory.CreateDirectory(folder);
                using var h = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = (_, cert, _, _) => pin == null || string.Equals(cert?.GetCertHashString(), pin, StringComparison.OrdinalIgnoreCase)
                };
                using var http = new HttpClient(h) { Timeout = Timeout.InfiniteTimeSpan };
                using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/fleet/package/{rid}");
                req.Headers.Add("X-Fleet-Id", device); req.Headers.Add("X-Fleet-Token", token);
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(60));
                using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"The central console refused the download ({(int)res.StatusCode}).");
                var total = res.Content.Headers.ContentLength ?? (long?)m["bytes"] ?? 0;
                await Say("downloading", "Downloading the package", 0);
                using (var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    await using (var src = await res.Content.ReadAsStreamAsync(cts.Token))
                    await using (var dst = System.IO.File.Create(path))
                    {
                        var buf = new byte[1 << 16]; long got = 0; int n, lastPct = 0; var lastSay = DateTime.UtcNow;
                        while ((n = await src.ReadAsync(buf, cts.Token)) > 0)
                        {
                            await dst.WriteAsync(buf.AsMemory(0, n), cts.Token); sha256.AppendData(buf, 0, n); got += n;
                            var pct = total > 0 ? (int)(got * 100 / total) : 0;
                            if (pct != lastPct && DateTime.UtcNow - lastSay > TimeSpan.FromSeconds(3)) { lastPct = pct; lastSay = DateTime.UtcNow; await Say("downloading", $"Downloading the package ({got / 1048576} of {total / 1048576} MB)", pct); }
                        }
                    }
                    if (Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant() != sha) throw new InvalidOperationException("The downloaded package is damaged (checksum differs). It will be downloaded again if you retry.");
                }
                var man = Updates.Open(path, out var err) ?? throw new InvalidOperationException(err ?? "The package cannot be read.");
                if (man.Version != version) throw new InvalidOperationException($"The package is version {man.Version}, not {version}.");
                if (Gate?.Invoke(man) is string no) { await Say("refused", no); return; }   // 15 Dec 2026: the support plan
                if (busy() is string why2) { await Say("busy", why2); return; }
                await Say("installing", "Installing; the wall restarts for about a minute");
                store.Log(central, "System", $"Installing update {version} sent by the central console (from {Updates.Installed()?.Version ?? "?"}); the wall restarts");
                var r = await HandOver(new { op = "update.apply", package = path });
                if (r["error"] != null) throw new InvalidOperationException((string?)r["error"]);
            }
            catch (Exception e)
            {
                try { System.IO.File.Delete(path); } catch { }
                store.Log(central, "System", $"Update {version} from the central console failed: {e.Message}", "Warning");
                await Say("failed", e.Message);
            }
            finally { Interlocked.Exchange(ref _running, 0); }
        });
        return new { ok = true, text = "Downloading" };
    }

    static string Clean(string s) => new(s.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-').Take(40).ToArray());
}
