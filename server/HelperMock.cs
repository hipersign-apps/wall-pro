using System.Text.Json;
using System.Text.Json.Nodes;
namespace WallPro;

/// <summary>Testing without Windows hardware (WALLPRO_HELPER_MOCK=1): two NVIDIA outputs and two Magewell inputs.</summary>
public static class HelperMock
{
    static readonly Dictionary<uint, (bool connected, byte[]? edid, bool forced)> Outs = new()
    {
        [0x80061082] = (true, Edid.Build("LED VX1000", 1920, 1080, 60), false),
        [0x80061083] = (true, Edid.Build("Samsung UH55F", 1920, 1080, 60, "1080p60"), false),
        [0x80061084] = (false, null, false),
    };
    static readonly Dictionary<int, byte[]> Ins = new() { [0] = Edid.ForPreset("4k60")!, [1] = Edid.ForPreset("1080p60")! };
    static readonly HashSet<int> Saved = new();
    public static JsonObject Call(object req) => JsonNode.Parse(Call0(req).ToJsonString())!.AsObject();   // as if it came over the pipe
    static JsonObject Call0(object req)
    {
        var q = JsonSerializer.SerializeToNode(req)!.AsObject(); var op = (string?)q["op"];
        switch (op)
        {
            case "status": return new() { ["ok"] = true, ["nvidia"] = true, ["magewell"] = true };
            case "component.install": return Components.Start((string?)q["id"] ?? "", Environment.GetEnvironmentVariable("WALLPRO_DATA") ?? Keeper.DataDir).AsObject();
            case "component.jobs": return new() { ["jobs"] = Components.JobsNode() };
            case "outputs":
                var a = new JsonArray();
                foreach (var (id, o) in Outs) a.Add(new JsonObject { ["id"] = (long)id, ["gpu"] = "NVIDIA T1000", ["connector"] = "DisplayPort", ["connected"] = o.connected || o.forced, ["active"] = o.connected, ["forced"] = o.forced, ["edid"] = o.edid == null ? null : Convert.ToBase64String(o.edid) });
                return new() { ["ok"] = true, ["outputs"] = a };
            case "output.set":
            {
                var id = (uint)(long)q["id"]!; if (!Outs.TryGetValue(id, out var o)) return new() { ["error"] = "No such display." };
                if (q["edid"] is JsonNode n && (string?)n is string b) Outs[id] = (o.connected, Convert.FromBase64String(b), true);
                else Outs[id] = (o.connected, o.connected ? o.edid : null, false);
                return new() { ["ok"] = true };
            }
            case "inputs":
                var ia = new JsonArray();
                foreach (var (i, e) in Ins) ia.Add(new JsonObject { ["index"] = i, ["family"] = "Pro Capture", ["product"] = i == 0 ? "Pro Capture HDMI 4K Plus" : "Pro Capture Dual HDMI", ["edid"] = Convert.ToBase64String(e), ["saved"] = Saved.Contains(i) });
                return new() { ["ok"] = true, ["inputs"] = ia };
            case "input.set": { var i = (int)q["index"]!; Saved.Add(i); Ins[i] = Convert.FromBase64String((string)q["edid"]!); return new() { ["ok"] = true }; }
            case "input.restore": { var i = (int)q["index"]!; Ins[i] = i == 0 ? Edid.ForPreset("4k60")! : Edid.ForPreset("1080p60")!; return new() { ["ok"] = true }; }
        }
        return new() { ["error"] = "Unknown request." };
    }
}
