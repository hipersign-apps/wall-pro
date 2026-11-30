using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.4 central management phase 2: copies the idle screen (with its pictures and videos), layouts (with their sources
/// and files) and alert settings from one controller to others. The central console does it through each controller's
/// own console API over the tunnel, as the person who started it, so every change is checked and logged on the
/// controller as if made there. Passwords are never copied (each controller keeps its own).
/// </summary>
public class CopyJob
{
    public string Id { get; set; } = "";
    public string From { get; set; } = "";
    public string FromName { get; set; } = "";
    public bool Signage { get; set; }
    public bool Alerts { get; set; }
    public List<string> Layouts { get; set; } = new();   // layout ids on the source controller
    public List<string> LayoutNames { get; set; } = new();
    public string State { get; set; } = "running";        // running, done
    public string? Note { get; set; }
    public string By { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public List<CopyTarget> Targets { get; set; } = new();
}
public class CopyTarget
{
    public string Device { get; set; } = "";
    public string Name { get; set; } = "";
    public string State { get; set; } = "waiting";          // waiting, working, done, failed
    public List<string> Lines { get; set; } = new();
}

public class FleetCopy
{
    readonly Store _store; readonly Fleet _fleet; readonly RemoteConsole _rc; readonly ILogger<FleetCopy> _log;
    public readonly ConcurrentDictionary<string, CopyJob> Jobs = new();
    public FleetCopy(Store store, Fleet fleet, RemoteConsole rc, ILogger<FleetCopy> log) { _store = store; _fleet = fleet; _rc = rc; _log = log; }

    static readonly string[] FileTypes = { SourceTypes.Media, SourceTypes.Image, SourceTypes.Document };

    public CopyJob Start(Device from, IEnumerable<Device> to, bool signage, bool alerts, List<string> layouts, Actor who)
    {
        foreach (var old in Jobs.Values.Where(j => j.State == "done" && DateTime.UtcNow - j.Created > TimeSpan.FromDays(1)).ToList()) Jobs.TryRemove(old.Id, out _);
        var job = new CopyJob
        {
            Id = Store.NewId("cp"), From = from.Id, FromName = from.Name, Signage = signage, Alerts = alerts, Layouts = layouts, By = who.Name,
            Targets = to.Select(d => new CopyTarget { Device = d.Id, Name = d.Name }).ToList(),
        };
        Jobs[job.Id] = job;
        var what = string.Join(", ", new[] { signage ? "the idle screen" : null, layouts.Count > 0 ? $"{layouts.Count} layout(s)" : null, alerts ? "alert settings" : null }.Where(x => x != null));
        _store.Log(who, "Sites", $"Copying {what} from {from.Name} to {job.Targets.Count} controller(s)");
        _ = Task.Run(() => Run(job, who));
        return job;
    }

    async Task Run(CopyJob job, Actor who)
    {
        var tmp = Path.Combine(_store.DataDir, "copy-" + job.Id);
        try
        {
            Directory.CreateDirectory(tmp);
            // 1. read everything from the source controller
            var (st0, state, e0) = await _rc.Json(job.From, "GET", "/api/state", who);
            if (state == null) throw new InvalidOperationException($"Cannot read {job.FromName}: {e0}");
            var srcSources = state["sources"]?.AsArray().Select(x => x!).ToList() ?? new();
            JsonNode? signage = null, alerts = null; var exports = new List<JsonNode>();
            var files = new HashSet<string>();   // source ids on the source controller whose files are needed
            if (job.Signage)
            {
                var (_, room, e1) = await _rc.Json(job.From, "GET", "/api/room", who);
                signage = room?["signage"] ?? throw new InvalidOperationException($"Cannot read the idle screen of {job.FromName}: {e1}");
                foreach (var it in signage["items"]?.AsArray() ?? new JsonArray())
                    if ((string?)it?["kind"] == "source" && (string?)it["src"] is string sid) files.Add(sid);
            }
            foreach (var lid in job.Layouts)
            {
                var (_, ex, e2) = await _rc.Json(job.From, "GET", $"/api/layouts/{Uri.EscapeDataString(lid)}/export", who);
                if (ex == null) throw new InvalidOperationException($"Cannot read a layout of {job.FromName}: {e2}");
                exports.Add(ex);
                foreach (var s in ex["sources"]?.AsArray() ?? new JsonArray())
                    if (FileTypes.Contains((string?)s?["type"]) && (string?)s!["id"] is string sid) files.Add(sid);
            }
            if (job.Alerts)
            {
                alerts = state["settings"]?["alerts"]?.DeepClone();
                if (alerts == null) throw new InvalidOperationException("Copying alert settings needs an administrator.");
                alerts.AsObject().Remove("hasSecret");
            }
            // files: downloaded once to this console
            var local = new Dictionary<string, (string path, string name, string type)>();
            foreach (var sid in files)
            {
                var s = srcSources.FirstOrDefault(x => (string?)x["id"] == sid); if (s == null) continue;
                var name = (string?)s["name"] ?? sid; var type = (string?)s["type"] ?? "";
                var ext = Path.GetExtension((string?)s["addr"] ?? ""); if (ext.Length == 0) ext = type == SourceTypes.Document ? ".pdf" : type == SourceTypes.Media ? ".mp4" : ".png";
                var path = Path.Combine(tmp, sid + ext);
                await using (var f = File.Create(path))
                {
                    var (code, err) = await _rc.Call(job.From, "GET", $"/api/sources/{Uri.EscapeDataString(sid)}/file", who, null, null, f);
                    if (code != 200) throw new InvalidOperationException($"Cannot download {name} from {job.FromName}: {err ?? code.ToString()}");
                }
                local[sid] = (path, name, type);
            }
            // 2. each target in turn
            foreach (var t in job.Targets)
            {
                t.State = "working"; _store.Touch("fleet");
                try { await CopyTo(job, t, who, signage, alerts, exports, local); t.State = "done"; _fleet.Note(t.Device, "ok", $"Copied from {job.FromName} by {who.Name}"); }
                catch (Exception e) { t.State = "failed"; t.Lines.Add(e.Message); _fleet.Note(t.Device, "problem", $"Copy from {job.FromName} failed: {e.Message}"); }
                _store.Touch("fleet");
            }
            var ok = job.Targets.Count(t => t.State == "done");
            job.Note = $"{ok} of {job.Targets.Count} done";
        }
        catch (Exception e)
        {
            job.Note = e.Message;
            foreach (var t in job.Targets.Where(t => t.State is "waiting" or "working")) { t.State = "failed"; t.Lines.Add("Not copied: " + e.Message); }
        }
        finally
        {
            job.State = "done"; _store.Touch("fleet");
            _store.Log(who, "Sites", $"Copy from {job.FromName}: {job.Note}");
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    async Task CopyTo(CopyJob job, CopyTarget t, Actor who, JsonNode? signage, JsonNode? alerts, List<JsonNode> exports, Dictionary<string, (string path, string name, string type)> local)
    {
        if (!_fleet.IsOnline(t.Device)) throw new InvalidOperationException("Offline.");
        var dev = _store.Devices.FirstOrDefault(d => d.Id == t.Device);
        if (dev?.Status?["caps"]?.AsArray().Any(x => (string?)x == "tunnel") != true) throw new InvalidOperationException("Runs a version before 1.4: update it first.");
        var (_, state, e0) = await _rc.Json(t.Device, "GET", "/api/state", who);
        if (state == null) throw new InvalidOperationException(e0);
        var have = state["sources"]?.AsArray().Select(x => x!).ToList() ?? new();
        // files: reuse one with the same name and type, otherwise upload it
        var map = new Dictionary<string, string>();
        foreach (var (sid, f) in local)
        {
            var same = have.FirstOrDefault(x => (string?)x["type"] == f.type && (string?)x["name"] == f.name);
            if (same != null) { map[sid] = (string)same["id"]!; continue; }
            var id = await Upload(t.Device, who, f.path, f.name);
            map[sid] = id; t.Lines.Add($"Uploaded {f.name}");
        }
        foreach (var ex in exports)
        {
            var body = ex.DeepClone().AsObject(); body["replace"] = true;
            var (_, r, e) = await _rc.Json(t.Device, "POST", "/api/import", who, body);
            if (r?["layout"] == null) throw new InvalidOperationException($"Layout {(string?)ex["layout"]?["name"]}: {e}");
            var l = r["layout"]!;
            t.Lines.Add($"Layout {(string?)l["name"]} {((bool?)l["replaced"] == true ? "replaced" : "added")}" + ((int?)l["left"] is > 0 ? $" ({(int?)l["left"]} window(s) left out: their sources are not on this controller)" : ""));
        }
        if (signage != null)
        {
            var items = new JsonArray();
            foreach (var it in signage["items"]?.AsArray() ?? new JsonArray())
            {
                var n = it!.DeepClone().AsObject();
                if ((string?)n["kind"] == "source")
                {
                    if ((string?)n["src"] is string s && map.TryGetValue(s, out var ns)) n["src"] = ns; else continue;
                }
                items.Add(n);
            }
            var body = new JsonObject
            {
                ["on"] = signage["on"]?.DeepClone(), ["afterMin"] = signage["afterMin"]?.DeepClone(), ["from"] = signage["from"]?.DeepClone(), ["to"] = signage["to"]?.DeepClone(),
                ["days"] = signage["days"]?.DeepClone(), ["corner"] = signage["corner"]?.DeepClone(), ["items"] = items,
            };
            var (_, _, e) = await _rc.Json(t.Device, "PUT", "/api/room/signage", who, body);
            if (e != null) throw new InvalidOperationException("Idle screen: " + e);
            t.Lines.Add($"Idle screen: {items.Count} slide(s)");
        }
        if (alerts != null)
        {
            var (_, _, e) = await _rc.Json(t.Device, "PUT", "/api/alerts", who, alerts);
            if (e != null) throw new InvalidOperationException("Alert settings: " + e);
            t.Lines.Add("Alert settings (its own e-mail password is kept)");
        }
    }

    public async Task<string> Upload(string device, Actor who, string path, string name)
    {
        var boundary = "----wallpro" + Guid.NewGuid().ToString("N");
        var multi = path + ".form";
        await using (var o = File.Create(multi))
        {
            async Task W(string s) => await o.WriteAsync(Encoding.UTF8.GetBytes(s));
            await W($"--{boundary}\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\n{name}\r\n");
            await W($"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{Path.GetFileName(path)}\"\r\nContent-Type: application/octet-stream\r\n\r\n");
            await using (var i = File.OpenRead(path)) await i.CopyToAsync(o);
            await W($"\r\n--{boundary}--\r\n");
        }
        try
        {
            await using var body = File.OpenRead(multi);
            using var ms = new MemoryStream();
            var (code, err) = await _rc.Call(device, "POST", "/api/media", who, body, "multipart/form-data; boundary=" + boundary, ms);
            JsonNode? j = null; try { j = JsonNode.Parse(ms.ToArray()); } catch { }
            if (code != 200 || (string?)j?["id"] is not string id) throw new InvalidOperationException($"Uploading {name}: {err ?? (string?)j?["error"] ?? code.ToString()}");
            return id;
        }
        finally { try { File.Delete(multi); } catch { } }
    }
}
