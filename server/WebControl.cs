using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>1.1: page controls for web page sources, shared by the REST API and Telnet.</summary>
public static class WebControl
{
    public static readonly string[] Actions = { "reload", "hard", "home", "back", "forward", "pause", "resume", "zoomin", "zoomout", "zoomreset", "zoom", "top", "bottom", "scroll", "open", "fullvideo" };

    static readonly Dictionary<string, string> Words = new()
    {
        ["reload"] = "refresh", ["hard"] = "hard refresh (cache cleared)", ["home"] = "back to its own address", ["back"] = "back", ["forward"] = "forward",
        ["pause"] = "auto-refresh paused", ["resume"] = "auto-refresh resumed", ["zoomin"] = "zoom in", ["zoomout"] = "zoom out", ["zoomreset"] = "zoom reset",
        ["top"] = "scroll to the top", ["fullvideo"] = "video full screen on/off", ["bottom"] = "scroll to the bottom",
    };

    /// <summary>The engine event for one control, or null with the reason.</summary>
    public static string? Event(JsonElement b, out string why, out string what)
    {
        why = ""; what = "";
        var act = (b.TryGetProperty("action", out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : "")?.Trim().ToLowerInvariant() ?? "";
        int? num = null; string? url = null;
        if (b.TryGetProperty("zoom", out var z) && z.TryGetInt32(out var zi)) num = zi;
        if (b.TryGetProperty("dy", out var d) && d.TryGetInt32(out var di)) num = di;
        if (b.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String) url = u.GetString();
        return Make(act, num, url, out why, out what);
    }

    public static string? Make(string act, int? num, string? url, out string why, out string what)
    {
        why = ""; what = "";
        if (!Actions.Contains(act)) { why = "Use " + string.Join(", ", Actions) + "."; return null; }
        var o = new JsonObject { ["k"] = "web", ["do"] = act };
        switch (act)
        {
            case "zoom":
                if (num is not (>= 25 and <= 400)) { why = "Zoom is 25 to 400 (%)."; return null; }
                o["zoom"] = num; what = $"zoom {num}%"; break;
            case "scroll":
                if (num is not (>= -20000 and <= 20000) || num == 0) { why = "Scroll by dy pixels, -20000 to 20000 (minus is up)."; return null; }
                o["dy"] = num; what = $"scroll {(num > 0 ? "down" : "up")} {Math.Abs(num.Value)} px"; break;
            case "open":
                if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) { why = "Give a full http:// or https:// address."; return null; }
                o["url"] = uri.ToString(); what = "showing " + uri; break;
            default: what = Words[act]; break;
        }
        return o.ToJsonString();
    }
}
