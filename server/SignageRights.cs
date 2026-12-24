using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing.Template;

namespace WallPro;

sealed class HasBody : Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature { public bool CanHaveBody => true; }

/// <summary>A change to what screens show, waiting for someone who may approve it (13 Dec 2026).</summary>
public class DsChange
{
    public string Id { get; set; } = "";
    public string ById { get; set; } = "";
    public string By { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Method { get; set; } = "";
    public string Path { get; set; } = "";
    public string Body { get; set; } = "";
    public string Summary { get; set; } = "";
    /// <summary>"layout:ID" / "playlist:ID" to preview, when there is one.</summary>
    public string Content { get; set; } = "";
    /// <summary>pending, approved, rejected, withdrawn or failed.</summary>
    public string Status { get; set; } = "pending";
    public string Decider { get; set; } = "";
    public DateTime? Decided { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>
/// 13 Dec 2026 (Sign Pro phase 2c): who may change what the screens show.
/// <list type="bullet">
/// <item>Branch managers: a person limited to some screen groups sees and controls only those screens, and schedules only
/// for them (not "every screen").</item>
/// <item>Approval: when it is on, what editors publish (schedule entries, defaults, Play now, and changes to playlists and
/// layouts that are on screens) waits for an administrator or an approver; drafts and new content do not.</item>
/// </list>
/// Requests are checked before they reach the Sign Pro endpoints; an approved change is the same request run again, in
/// the approver's name.
/// </summary>
public class SignageRights
{
    readonly Store _store;
    public SignageRights(Store store) { _store = store; }

    public User? UserOf(Actor a) => _store.Users.FirstOrDefault(u => u.Id == a.Id);
    /// <summary>The screen groups this person looks after; null = every screen.</summary>
    public HashSet<string>? Groups(Actor a) => a.Level >= 3 ? null : UserOf(a)?.SignGroups is { } g ? new HashSet<string>(g, StringComparer.OrdinalIgnoreCase) : null;
    public HashSet<string>? Players(Actor a) => Groups(a) is { } g ? _store.DsPlayers.Where(p => p.Groups.Any(g.Contains)).Select(p => p.Id).ToHashSet() : null;
    public bool CanApprove(Actor a) => a.Level >= 3 || UserOf(a)?.SignApprover == true;
    public bool NeedsApproval(Actor a) => _store.Settings.DsApproval && !CanApprove(a) && a.Level >= 2;
    /// <summary>An entry (players, groups) within this person's screens.</summary>
    public bool Within(Actor a, IEnumerable<string>? players, IEnumerable<string>? groups)
    {
        var g = Groups(a); if (g == null) return true;
        var pl = players?.ToList() ?? new(); var gr = groups?.ToList() ?? new();
        if (pl.Count == 0 && gr.Count == 0) return false;   // "every screen"
        var ps = Players(a)!;
        return pl.All(ps.Contains) && gr.All(g.Contains);
    }
    public bool Live(string cref) => _store.Settings.DsDefault == cref || _store.DsPlayers.Any(p => p.Default == cref) || _store.DsEvents.Any(e => e.On && e.Content == cref)
        || (cref.StartsWith("playlist:") && _store.DsLayouts.Any(l => l.Zones.Any(z => z.Playlist == cref[9..]) && Live("layout:" + l.Id)))
        || (cref.StartsWith("playlist:") && _store.DsKiosks.Any(k => (k.Attract == cref[9..] || k.AllButtons().Any(b => b.Target == cref)) && Live("kiosk:" + k.Id)));

    public record Verdict(int Status, string? Error, string? Summary, string? Content);

    /// <summary>null: go on. Otherwise refused (403) or held for approval (202).</summary>
    public Verdict? Check(Actor a, string method, string path, string body)
    {
        JsonObject? b = null; try { b = JsonNode.Parse(body.Length > 0 ? body : "{}") as JsonObject; } catch { }
        b ??= new JsonObject();
        List<string> Arr(string k) => (b![k] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? new();
        string S(string k) { try { return (string?)b![k] ?? ""; } catch { return b![k]?.ToString() ?? ""; } }
        var seg = path.Split('/', StringSplitOptions.RemoveEmptyEntries);   // api, ds, ...
        if (seg.Length < 3) return null;
        var what = seg[2];
        var g = Groups(a);
        Verdict No(string m) => new(403, m, null, null);
        // ---- branch managers ----
        if (g != null)
        {
            const string only = "You look after some screen groups only: choose screens or groups of yours.";
            switch (what)
            {
                case "schedule" when method == "PUT":
                    if (!Within(a, Arr("players"), Arr("groups"))) return No(only);
                    if (S("id") is { Length: > 0 } eid && _store.DsEvents.FirstOrDefault(e => e.Id == eid) is { } old && !Within(a, old.Players, old.Groups)) return No("That schedule entry is not for your screens.");
                    break;
                case "schedule" when method == "DELETE" && seg.Length > 3:
                    if (_store.DsEvents.FirstOrDefault(e => e.Id == seg[3]) is { } de && !Within(a, de.Players, de.Groups)) return No("That schedule entry is not for your screens.");
                    break;
                case "playnow": case "alerts" when method == "POST":
                    if (!Within(a, Arr("players"), Arr("groups"))) return No(only); break;
                case "default": return No("What every screen plays is for administrators; set the default of your own screens on each screen.");
                case "players" when seg.Length > 3 && seg[3] == "pair":
                    if (Arr("groups").Count == 0 || !Arr("groups").All(g.Contains)) return No("Put the new screen in one of your groups."); break;
                case "players" when seg.Length > 3:
                    if (!Players(a)!.Contains(seg[3])) return No("That screen is not one of yours.");
                    if (method == "PUT" && b["groups"] is JsonArray && (Arr("groups").Count == 0 || !Arr("groups").All(g.Contains))) return No("Keep the screen in one of your groups.");
                    break;
            }
        }
        // ---- approval ----
        if (!NeedsApproval(a)) return null;
        string Name(string cref) => cref.StartsWith("layout:") ? "layout " + (_store.DsLayouts.FirstOrDefault(l => l.Id == cref[7..])?.Name ?? "?") : cref.StartsWith("playlist:") ? "playlist " + (_store.DsPlaylists.FirstOrDefault(p => p.Id == cref[9..])?.Name ?? "?") : cref.StartsWith("kiosk:") ? "kiosk " + (_store.DsKiosks.FirstOrDefault(k => k.Id == cref[6..])?.Name ?? "?") : "nothing";
        string Where() { var pl = Arr("players").Select(id => _store.DsPlayers.FirstOrDefault(p => p.Id == id)?.Name ?? id); var gr = Arr("groups").Select(x => "group " + x); var all = gr.Concat(pl).ToList(); return all.Count == 0 ? "every screen" : string.Join(", ", all); }
        Verdict Hold(string summary, string content = "") => new(202, null, summary, content);
        switch (what)
        {
            case "schedule" when method == "PUT":
            {
                var days = Arr("days").Select(int.Parse).ToList(); var dn = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
                var when = (days.Count == 0 ? "every day" : string.Join(" ", days.Where(d => d is >= 0 and <= 6).Select(d => dn[d]))) + (S("from").Length > 0 ? $" {S("from")}–{S("to")}" : ", all day");
                var isNew = S("id").Length == 0; var nm = S("name").Length > 0 ? S("name") : Name(S("content"));
                return Hold($"{(isNew ? "Schedule" : "Change the schedule entry")} \"{nm}\": {Name(S("content"))} on {Where()}, {when}{(b["on"] is JsonValue ov && ov.TryGetValue<bool>(out var on) && !on ? " (switched off)" : "")}", S("content"));
            }
            case "schedule" when method == "DELETE":
                return Hold($"Remove the schedule entry \"{_store.DsEvents.FirstOrDefault(e => e.Id == (seg.Length > 3 ? seg[3] : ""))?.Name ?? "?"}\"");
            case "default": return Hold($"Every screen plays {Name(S("content"))} when nothing is scheduled", S("content"));
            case "playnow": return Hold($"Play now: {Name(S("content"))} on {Where()} for {(b["minutes"] is JsonNode mn ? mn.ToString() : "60")} min", S("content"));
            case "players" when method == "PUT" && seg.Length == 4 && b["default"] is not null:
            {
                var p = _store.DsPlayers.FirstOrDefault(x => x.Id == seg[3]); if (p == null || p.Default == S("default")) return null;
                return Hold($"Screen {p.Name} plays {(S("default").Length > 0 ? Name(S("default")) : "the default for all screens")} when nothing is scheduled", S("default"));
            }
            case "playlists" when method == "PUT" && S("id").Length > 0 && Live("playlist:" + S("id")):
                return Hold($"Change the playlist \"{S("name")}\", which is on screens now", "playlist:" + S("id"));
            case "layouts" when method == "PUT" && S("id").Length > 0 && Live("layout:" + S("id")):
                return Hold($"Change the layout \"{S("name")}\", which is on screens now", "layout:" + S("id"));
            case "kiosks" when method == "PUT" && S("id").Length > 0 && Live("kiosk:" + S("id")):
                return Hold($"Change the kiosk \"{S("name")}\", which is on screens now", "kiosk:" + S("id"));
        }
        return null;
    }

    /// <summary>Runs a held request again, in the approver's name, through the same endpoint.</summary>
    public static async Task<(int status, string body)> Replay(WebApplication app, DsChange ch, Actor approver)
    {
        var sources = app.Services.GetRequiredService<EndpointDataSource>();
        foreach (var ep in sources.Endpoints.OfType<RouteEndpoint>())
        {
            if (ep.Metadata.GetMetadata<HttpMethodMetadata>() is not { } mm || !mm.HttpMethods.Contains(ch.Method)) continue;
            var values = new RouteValueDictionary();
            var matcher = new TemplateMatcher(TemplateParser.Parse(ep.RoutePattern.RawText ?? ""), new RouteValueDictionary());
            if (!matcher.TryMatch(ch.Path, values)) continue;
            using var scope = app.Services.CreateScope();
            var ctx = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            ctx.Request.Method = ch.Method; ctx.Request.Path = ch.Path; ctx.Request.ContentType = "application/json";
            var bytes = System.Text.Encoding.UTF8.GetBytes(ch.Body); ctx.Request.Body = new MemoryStream(bytes); ctx.Request.ContentLength = bytes.Length;
            ctx.Request.RouteValues = values; ctx.SetEndpoint(ep); ctx.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature>(new HasBody());
            ctx.Items["hs.actor"] = approver; ctx.Items["hs.replay"] = true;
            var resp = new MemoryStream(); ctx.Response.Body = resp;
            await ep.RequestDelegate!(ctx);
            return (ctx.Response.StatusCode, System.Text.Encoding.UTF8.GetString(resp.ToArray()));
        }
        return (404, "{\"error\":\"That kind of change is no longer possible.\"}");
    }
}
