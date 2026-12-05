using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.8 MCP server: AI agents (Claude, Copilot Studio, n8n, a company's own agent) control the room and the walls and
/// read what happened, over the Model Context Protocol (JSON-RPC 2.0 on POST /mcp, "streamable HTTP" answered as
/// plain JSON). It is off until an administrator switches it on; agents sign in with the API key
/// (Authorization: Bearer &lt;key&gt; or X-Api-Key) or a user's session, and every tool goes through Wall Pro's own
/// API with the agent's rights, so it can do exactly what that caller may do. Reading meeting notes, asking about
/// past meetings and shift reports need a second switch.
/// </summary>
public static class Mcp
{
    const string Version = "2025-06-18";

    record Tool(string Name, string Description, JsonObject Schema, Func<JsonObject, Ctx, Task<object?>> Run, bool Notes = false);
    public record Ctx(HttpContext Http, Actor Who);

    static JsonObject Props(params (string name, string type, string desc, bool req)[] p)
    {
        var props = new JsonObject(); var req = new JsonArray();
        foreach (var x in p) { props[x.name] = new JsonObject { ["type"] = x.type, ["description"] = x.desc }; if (x.req) req.Add(x.name); }
        return new JsonObject { ["type"] = "object", ["properties"] = props, ["required"] = req };
    }

    static readonly HttpClient Self = new(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>Calls Wall Pro's own API on this PC as the agent (same key or session), so its rights apply.</summary>
    static async Task<JsonNode?> Api(Ctx c, HttpMethod m, string path, object? body = null)
    {
        var r = new HttpRequestMessage(m, $"http://127.0.0.1:{EngineLink.HttpPort}{path}");
        var h = c.Http.Request.Headers;
        if (h.Authorization.Count > 0) r.Headers.TryAddWithoutValidation("Authorization", h.Authorization.ToString());
        if (h["X-Api-Key"].Count > 0) r.Headers.TryAddWithoutValidation("X-Api-Key", h["X-Api-Key"].ToString());
        if (h.Cookie.Count > 0) r.Headers.TryAddWithoutValidation("Cookie", h.Cookie.ToString());
        if (body != null) r.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var res = await Self.SendAsync(r);
        var t = await res.Content.ReadAsStringAsync();
        JsonNode? j = null; try { j = t.Length > 0 ? JsonNode.Parse(t) : null; } catch { }
        if (!res.IsSuccessStatusCode) throw new McpError((string?)j?["error"] ?? $"Wall Pro answered {(int)res.StatusCode}.");
        return j;
    }
    class McpError : Exception { public McpError(string m) : base(m) { } }

    static string? S(JsonObject a, string k) => a[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : a[k]?.ToString();
    static bool B(JsonObject a, string k) => a[k] is JsonValue v && (v.TryGetValue<bool>(out var b) ? b : (S(a, k) ?? "").ToLowerInvariant() is "true" or "on" or "yes");
    static int? I(JsonObject a, string k) => a[k] is JsonValue v && v.TryGetValue<int>(out var i) ? i : int.TryParse(S(a, k), out var j) ? j : null;

    static List<Tool> Tools(IServiceProvider sp) => new()
    {
        new("room_status", "What the meeting room is doing now: meeting, people in the room, who is sharing, captions, camera, the current and next booking.",
            Props(), async (a, c) =>
            {
                var r = await Api(c, HttpMethod.Get, "/api/room") as JsonObject;
                return new
                {
                    name = (string?)r?["name"], meetingSince = (string?)r?["meetingSince"], people = r?["people"]?.GetValue<int?>(), cameraOn = r?["cameraOn"]?.GetValue<bool>(),
                    sharing = r?["presenters"]?.AsArray().Select(p => (string?)p?["name"]).ToList(), captions = r?["captions"], layout = (string?)r?["layout"],
                    now = r?["booking"]?["now"], next = r?["booking"]?["next"],
                };
            }),
        new("start_meeting", "Start a meeting in the room (screens on, room layout, captions if set).", Props(), async (a, c) => await Api(c, HttpMethod.Post, "/api/room/start")),
        new("end_meeting", "End the meeting: sharing stops, the camera goes off, meeting notes are written if the AI is on.", Props(), async (a, c) => await Api(c, HttpMethod.Post, "/api/room/end")),
        new("join_call", "Join the booked Teams, Zoom, Meet or Webex call on the laptop connected with Room Connect.", Props(), async (a, c) => await Api(c, HttpMethod.Post, "/api/room/join")),
        new("book_room", "Book the room from now.", Props(("minutes", "integer", "15 to 240", true), ("title", "string", "What the meeting is", false)),
            async (a, c) => await Api(c, HttpMethod.Post, "/api/room/book", new { minutes = I(a, "minutes") ?? 30, title = S(a, "title") })),
        new("set_captions", "Live captions on the wall on or off.", Props(("on", "boolean", "true for on", true)), async (a, c) => await Api(c, HttpMethod.Post, "/api/ai/captions", new { on = B(a, "on") })),
        new("set_camera", "The room camera on (shown on the wall and to the laptop's call) or off.", Props(("on", "boolean", "true for on", true)), async (a, c) => await Api(c, HttpMethod.Post, "/api/room/camera", new { on = B(a, "on") })),
        new("set_room_layout", "How shared screens are arranged on the room's wall.", Props(("layout", "string", "auto, full, side, quad or camera", true)),
            async (a, c) => await Api(c, HttpMethod.Put, "/api/room", new { layout = S(a, "layout") })),
        new("screens_power", "Switch the room's screens or the wall's displays on or off.", Props(("on", "boolean", "true for on", true)), async (a, c) => await Api(c, HttpMethod.Post, "/api/screens/power", new { on = B(a, "on") })),
        new("list_sources", "The inputs that can be shown on the walls (cameras, PCs, streams, web pages...), with their state.", Props(), async (a, c) =>
            ((await Api(c, HttpMethod.Get, "/api/state"))?["sources"]?.AsArray() ?? new JsonArray()).Select(s => new { id = (string?)s?["id"], name = (string?)s?["name"], type = (string?)s?["type"], state = (string?)s?["state"] }).ToList()),
        new("list_layouts", "The saved layouts of the walls, and which one is on each wall now.", Props(), async (a, c) =>
        {
            var st = await Api(c, HttpMethod.Get, "/api/state");
            return new { onWall = st?["settings"]?["onWall"] ?? st?["onWall"], layouts = (st?["layouts"]?.AsArray() ?? new JsonArray()).Select(l => new { id = (string?)l?["id"], name = (string?)l?["name"], wall = (string?)l?["wallId"] }).ToList() };
        }),
        new("recall_layout", "Put a saved layout on its wall.", Props(("layout", "string", "the layout's name or id", true)), async (a, c) => await Api(c, HttpMethod.Post, "/api/recall", new { layout = S(a, "layout"), id = S(a, "layout") })),
        new("route_source", "Show a source in one window of the layout on a wall.", Props(("source", "string", "source name or id", true), ("window", "string", "window number or name, 1 = first", true), ("wall", "string", "wall name or id (main if left out)", false)),
            async (a, c) => await Api(c, HttpMethod.Post, "/api/route", new { source = S(a, "source"), window = S(a, "window"), wall = S(a, "wall") })),
        new("wall_message", "Show a message across a wall (information, warning or emergency).", Props(("text", "string", "up to 400 characters", true), ("style", "string", "info, warning or emergency", false), ("minutes", "integer", "how long; 0 = until cleared", false), ("wall", "string", "wall (main if left out)", false)),
            async (a, c) => await Api(c, HttpMethod.Post, "/api/message", new { text = S(a, "text"), style = S(a, "style") ?? "info", minutes = I(a, "minutes") ?? 5, wall = S(a, "wall"), pos = "bottom" })),
        new("list_alarms", "Alarms active on the walls now.", Props(), async (a, c) => (await Api(c, HttpMethod.Get, "/api/state"))?["alarms"]),
        new("list_meetings", "Past meetings kept on this room PC (with notes, people, words heard).", Props(), (a, c) => Task.FromResult<object?>(sp.GetRequiredService<AiNotes>().List()), Notes: true),
        new("get_meeting_notes", "The notes of a past meeting (summary, decisions, action items).", Props(("id", "string", "the meeting id from list_meetings", true)),
            (a, c) => Task.FromResult<object?>(AiNotes.ValidId(S(a, "id") ?? "") ? sp.GetRequiredService<AiNotes>().NotesText(S(a, "id")!) ?? "This meeting has no notes." : "No such meeting."), Notes: true),
        new("ask_room", "Ask about past meetings in this room (\"what did we decide about the budget?\"). Answers from the kept notes and transcripts, naming the meetings.",
            Props(("question", "string", "the question", true)), async (a, c) => await sp.GetRequiredService<AiAgent>().Ask(S(a, "question") ?? ""), Notes: true),
        new("shift_report", "A control-room shift report from the log: alarms and who dealt with them, faults, open items.", Props(("hours", "integer", "how many hours back (since the last shift change if left out)", false)),
            async (a, c) => (await sp.GetRequiredService<AiAgent>().Shift(I(a, "hours"), c.Who)).Text, Notes: true),
    };

    public static void Map(WebApplication app, Func<HttpContext, Actor?> who)
    {
        var store = app.Services.GetRequiredService<Store>();
        app.MapGet("/mcp", () => Results.StatusCode(405));
        app.MapPost("/mcp", async (HttpContext c) =>
        {
            if (!store.Settings.AiMcp) return Results.Json(new { error = "The MCP server is switched off (Meeting room → Meeting-room AI → AI agents)." }, statusCode: 404);
            var a = who(c);
            if (a == null) { c.Response.Headers.WWWAuthenticate = "Bearer realm=\"Hipersign Wall Pro\""; return Results.Json(new { error = "Sign in with the API key (Authorization: Bearer <key>)." }, statusCode: 401); }
            JsonNode? req; try { req = await JsonNode.ParseAsync(c.Request.Body); } catch { return Rpc(null, error: (-32700, "Parse error")); }
            if (req is JsonArray) return Rpc(null, error: (-32600, "Batches are not supported."));
            var id = req?["id"]?.DeepClone(); var method = (string?)req?["method"] ?? "";
            if (id == null) return Results.StatusCode(202);   // notifications (initialized, cancelled)
            var tools = Tools(app.Services).Where(t => !t.Notes || store.Settings.AiMcpNotes).ToList();
            switch (method)
            {
                case "initialize":
                    return Rpc(id, new
                    {
                        protocolVersion = Version, capabilities = new { tools = new { listChanged = false } },
                        serverInfo = new { name = "hipersign-wall-pro", title = "Hipersign Wall Pro", version = typeof(Mcp).Assembly.GetName().Version?.ToString(3) ?? "" },
                        instructions = $"You control the meeting room and video walls \"{store.Settings.RoomName}\" with Hipersign Wall Pro. Use room_status first. Every action is logged under the API client."
                    });
                case "ping": return Rpc(id, new { });
                case "tools/list":
                    return Rpc(id, new { tools = tools.Select(t => new { name = t.Name, description = t.Description, inputSchema = t.Schema }) });
                case "tools/call":
                    var name = (string?)req?["params"]?["name"]; var args = req?["params"]?["arguments"] as JsonObject ?? new JsonObject();
                    var tool = tools.FirstOrDefault(t => t.Name == name);
                    if (tool == null) return Rpc(id, error: (-32602, $"Unknown tool {name}."));
                    try
                    {
                        var r = await tool.Run(args, new Ctx(c, a));
                        // Actions answer "Done."; the room's whole state is for room_status.
                        var reads = name is "room_status" or "list_sources" or "list_layouts" or "list_alarms" or "list_meetings" or "get_meeting_notes" or "ask_room" or "shift_report";
                        var text = !reads ? "Done." : r is string s ? s : JsonSerializer.Serialize(r, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false });
                        if (text.Length > 60000) text = text[..60000] + "…";
                        store.Log(a, "AI", $"Agent used {name}");
                        return Rpc(id, new { content = new[] { new { type = "text", text } }, isError = false });
                    }
                    catch (Exception e) when (e is McpError or InvalidOperationException or HttpRequestException or TaskCanceledException || e.GetType() == typeof(Exception))
                    { return Rpc(id, new { content = new[] { new { type = "text", text = e.Message } }, isError = true }); }
                default: return Rpc(id, error: (-32601, $"Unknown method {method}."));
            }
        });
    }

    static IResult Rpc(JsonNode? id, object? result = null, (int code, string msg)? error = null) =>
        Results.Json(error is { } e ? new { jsonrpc = "2.0", id, error = new { e.code, message = e.msg } } : (object)new { jsonrpc = "2.0", id, result });
}
