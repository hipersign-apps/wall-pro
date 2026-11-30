using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.4 control room: the central console's source library (every controller's sources in one list) and routing between
/// rooms: a source of one controller shown in a window on another controller's wall. Network sources (cameras and
/// streams, web pages, VNC, clocks, tickers) are added to the target with the same address; uploaded videos, pictures and
/// PDFs are copied over. Inputs that only exist on their own PC (HDMI capture, its desktop, sharing) cannot be routed
/// to another controller. Passwords are never copied: the target asks for its own.
/// </summary>
public class FleetLibrary
{
    readonly Store _store; readonly Fleet _fleet; readonly RemoteConsole _rc; readonly FleetCopy _copy;
    public FleetLibrary(Store store, Fleet fleet, RemoteConsole rc, FleetCopy copy) { _store = store; _fleet = fleet; _rc = rc; _copy = copy; }

    public static readonly string[] Network = { SourceTypes.Stream, SourceTypes.Web, SourceTypes.Vnc, SourceTypes.Rdp, SourceTypes.Clock, SourceTypes.Ticker, SourceTypes.Pattern };
    public static readonly string[] Files = { SourceTypes.Media, SourceTypes.Image, SourceTypes.Document };
    static string Reason(string type) => type switch
    {
        SourceTypes.Hdmi => "a capture input of this PC",
        SourceTypes.Desktop => "this PC's own screen or window",
        SourceTypes.Share or SourceTypes.AirPlay or SourceTypes.Miracast or SourceTypes.Welcome => "this room's sharing",
        SourceTypes.Cycle => "a sequence of this controller's sources",
        _ => "only on this controller",
    };

    record Entry(DateTime At, JsonNode State);
    readonly Dictionary<string, Entry> _cache = new();

    async Task<JsonNode?> State(Device d, Actor who, bool fresh)
    {
        lock (_cache) if (!fresh && _cache.TryGetValue(d.Id, out var e) && DateTime.UtcNow - e.At < TimeSpan.FromSeconds(20)) return e.State;
        var (_, st, _) = await _rc.Json(d.Id, "GET", "/api/state", who);
        if (st != null) lock (_cache) _cache[d.Id] = new Entry(DateTime.UtcNow, st);
        return st;
    }
    static bool Tunnel(Device d) => d.Status?["caps"]?.AsArray().Any(x => (string?)x == "tunnel") == true;

    /// <summary>All controllers' sources and the windows of the layouts on their walls.</summary>
    public async Task<object> Library(Actor who, bool fresh)
    {
        var devs = _store.Devices.Where(d => _fleet.IsOnline(d.Id)).ToList();
        var tasks = devs.Select(async d =>
        {
            if (!Tunnel(d)) return new { id = d.Id, name = d.Name, site = d.Site, ok = false, why = "runs a version before 1.4", sources = (object)Array.Empty<object>(), walls = (object)Array.Empty<object>() };
            var st = await State(d, who, fresh);
            if (st == null) return new { id = d.Id, name = d.Name, site = d.Site, ok = false, why = "did not answer", sources = (object)Array.Empty<object>(), walls = (object)Array.Empty<object>() };
            var layouts = st["layouts"]?.AsArray() ?? new JsonArray();
            var srcs = st["sources"]?.AsArray().Select(s => s!).ToList() ?? new();
            var walls = (st["walls"]?.AsArray() ?? new JsonArray()).Select(w =>
            {
                var lay = layouts.FirstOrDefault(l => (string?)l!["id"] == (string?)w!["onWall"]);
                var wins = (lay?["wins"]?.AsArray() ?? new JsonArray()).Select(x => x!)
                    .OrderBy(x => Math.Round(((double?)x["y"] ?? 0) / 10)).ThenBy(x => (double?)x["x"] ?? 0).ThenBy(x => (int?)x["z"] ?? 0).ToList();
                return new
                {
                    id = (string?)w!["id"], name = (string?)w["name"], layout = (string?)lay?["name"],
                    windows = wins.Select((x, i) => new { id = (string?)x["id"], n = i + 1, source = srcs.FirstOrDefault(s => (string?)s["id"] == (string?)x["src"])?["name"]?.ToString(), locked = (bool?)x["locked"] == true }),
                };
            }).ToList();
            return new
            {
                id = d.Id, name = d.Name, site = d.Site, ok = true, why = (string?)null,
                sources = (object)srcs.Where(s => (bool?)s["locked"] != true).Select(s =>
                {
                    var t = (string?)s["type"] ?? "";
                    return new { id = (string?)s["id"], name = (string?)s["name"], type = t, typeLabel = (string?)s["typeLabel"], addr = Network.Contains(t) && t != SourceTypes.Pattern ? (string?)s["addr"] : null, folder = (string?)s["folder"],
                        routable = Network.Contains(t) || Files.Contains(t), why = Network.Contains(t) || Files.Contains(t) ? null : Reason(t), needsPassword = (bool?)s["hasSecret"] == true };
                }).ToList(),
                walls = (object)walls,
            };
        });
        return new { controllers = await Task.WhenAll(tasks) };
    }

    /// <summary>Shows source <paramref name="srcId"/> of controller <paramref name="from"/> in a window on controller <paramref name="to"/>.</summary>
    public async Task<(string? error, string? note)> Route(Actor who, string from, string srcId, string to, string? wall, string window)
    {
        var a = _store.Devices.FirstOrDefault(d => d.Id == from); var b = _store.Devices.FirstOrDefault(d => d.Id == to);
        if (a == null || b == null) return ("No such controller.", null);
        if (!_fleet.IsOnline(a.Id) || !_fleet.IsOnline(b.Id)) return ($"{(!_fleet.IsOnline(a.Id) ? a.Name : b.Name)} is offline.", null);
        if (!Tunnel(a) || !Tunnel(b)) return ("Both controllers need version 1.4 or later.", null);
        var sa = await State(a, who, true); var sb = await State(b, who, true);
        var s = sa?["sources"]?.AsArray().FirstOrDefault(x => (string?)x!["id"] == srcId);
        if (s == null || sb == null) return ("The source or the target could not be read.", null);
        var type = (string?)s["type"] ?? ""; var name = (string?)s["name"] ?? "Source";
        string? note = null, targetId;
        var have = sb["sources"]?.AsArray().Select(x => x!).ToList() ?? new();
        if (a.Id == b.Id) targetId = srcId;
        else if (Network.Contains(type))
        {
            var addr = (string?)s["addr"] ?? "";
            var same = have.FirstOrDefault(x => (string?)x["type"] == type && ((string?)x["addr"] ?? "") == addr && (type != SourceTypes.Pattern || (string?)x["name"] == name)
                                                && (addr.Length > 0 || (string?)x["name"] == name));
            if (same != null) targetId = (string)same["id"]!;
            else
            {
                // The source's settings, as its own console holds them; never its password.
                var def = s.DeepClone().AsObject();
                foreach (var k in new[] { "id", "state", "fmt", "hasSecret", "typeLabel", "onvif", "feedStatus", "locked", "token", "page", "secret" }) def.Remove(k);
                def["name"] = name + (have.Any(x => (string?)x["name"] == name) ? $" ({a.Name})" : "");
                def["folder"] = "From " + a.Name;
                var (_, made, e) = await _rc.Json(b.Id, "POST", "/api/sources", who, def);
                if ((string?)made?["id"] is not string mid) return ($"{b.Name} did not add the source: {e}", null);
                targetId = mid;
                if ((bool?)s["hasSecret"] == true) note = $"Enter its password on {b.Name} (Sources → {def["name"]}): passwords are not copied.";
            }
        }
        else if (Files.Contains(type))
        {
            var same = have.FirstOrDefault(x => (string?)x["type"] == type && (string?)x["name"] == name);
            if (same != null) targetId = (string)same["id"]!;
            else
            {
                var tmp = Path.Combine(_store.DataDir, "route-" + Guid.NewGuid().ToString("N")[..8] + (Path.GetExtension((string?)s["addr"] ?? "") is { Length: > 0 } ext ? ext : ".bin"));
                try
                {
                    await using (var f = File.Create(tmp))
                    {
                        var (code, err) = await _rc.Call(a.Id, "GET", $"/api/sources/{Uri.EscapeDataString(srcId)}/file", who, null, null, f);
                        if (code != 200) return ($"Could not take the file from {a.Name}: {err ?? code.ToString()}", null);
                    }
                    targetId = await _copy.Upload(b.Id, who, tmp, name);
                }
                catch (Exception ex) { return (ex.Message, null); }
                finally { try { File.Delete(tmp); } catch { } }
            }
        }
        else return ($"{name} is {Reason(type)}: it can only be shown on {a.Name}.", null);
        var (st2, _, e2) = await _rc.Json(b.Id, "POST", "/api/route", who, new { wall, window, source = targetId });
        if (e2 != null) return (e2, null);
        lock (_cache) _cache.Remove(b.Id);
        _store.Log(who, "Sites", $"Routed {name} from {a.Name} to {b.Name}");
        _fleet.Note(b.Id, "info", $"{who.Name} routed {name} from {a.Name} here");
        return (null, note);
    }
}
