using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// One command language for the web console's API page, Telnet and RS232, so an integrator's
/// Crestron or AMX program works over any of them. Case does not matter. Replies start with OK or ERR.
/// </summary>
public class Commands
{
    readonly Store _store;
    readonly EngineLink _link;
    readonly Supervisor _sup;
    readonly Room _room;
    readonly ScreenControl _screens;
    readonly Health _health;
    readonly Onvif _onvif;
    readonly IServiceProvider _sp;
    /// <summary>1.4: the reason a wall-changing command must wait (someone else controls the wall), or null.</summary>
    string? Owned(Actor who, string? wall) => _sp.GetRequiredService<WallOwners>().Guard(who, wall) is string g ? "ERR WallTaken " + g : null;
    /// <summary>1.4: routing (set by the server at start): actor, wall, window id, source id → error or null.</summary>
    public static Func<Actor, string?, string, string, string?>? RouteFn;
    public Commands(Store store, EngineLink link, Supervisor sup, Room room, ScreenControl screens, Health health, Onvif onvif, IServiceProvider sp) { _store = store; _link = link; _sup = sup; _room = room; _screens = screens; _health = health; _onvif = onvif; _sp = sp; }

    public const string Help =
        "Commands (case does not matter):\n" +
        "  STATUS?                          engine, wall and layout state\n" +
        "  HEALTH?                          OK / WARNING / CRITICAL, problems, processor, memory, graphics card\n" +
        "  PTZ <source> LEFT|RIGHT|UP|DOWN|IN|OUT [speed 0.1-1]   move an ONVIF camera until STOP\n" +
        "  PTZ <source> STOP | HOME | PRESET <name or number>\n" +
        "  VIDEO <source> RESTART|PAUSE|PLAY    play a video again from the start, pause it or play on\n" +
        "  WEB <source> RELOAD|HARD|HOME|BACK|FORWARD|PAUSE|RESUME|TOP|BOTTOM|ZOOMIN|ZOOMOUT|ZOOMRESET\n" +
        "  WEB <source> ZOOM <25-400> | SCROLL <pixels, minus is up> | OPEN <https://address>   web page controls\n" +
        "  EDID?                                  outputs and capture inputs with their EDID\n" +
        "  EDID LOCK|UNLOCK                       lock (or unlock) the EDID on every connected NVIDIA output\n" +
        "  EDID INPUT <n> <preset>|RESTORE        e.g. EDID INPUT 1 1080p60 (presets: 1080p60 1080p50 720p60 1200p60 1440p60 4k30 4k60)\n" +
        "  ALARM <name> [CLEAR]             start (or clear) an alarm rule;  ALARMS?  lists the alarms on now\n" +
        "  MAINTENANCE ON <minutes> | OFF    hold alerts and signal alarms;  MAINTENANCE?  says if maintenance is on\n" +
        "  MESSAGE \"<text>\" [EMERGENCY|WARNING|INFO] [minutes] [TOP|MIDDLE|BOTTOM|FULL] [WALL]   a message on each display (WALL: once across the entire wall);  MESSAGE CLEAR\n" +
        "  TEXT <ticker> \"<text>\"        new text for a text ticker\n" +
        "  RECORD WALL [<wall>] | RECORD SOURCE <source> | RECORD REGION <x> <y> <w> <h> [<wall>]   start recording (region in % of the wall)\n" +
        "  RECORD STOP <id> | RECORD STOP ALL;  RECORD?  lists the recordings running now\n" +
        "  SNAPSHOT [<wall>]                save a PNG of the wall in the recordings folder\n" +
        "  LAYOUT LIST                      numbered layouts\n" +
        "  LAYOUT RECALL \"<name>\" | <n>     put a layout on the wall\n" +
        "  ROUTE <n> \"<source>\" [WALL <name>]  put a source into window n (reading order) of the layout on the wall\n" +
        "  SOURCE LIST                      sources with their ids\n" +
        "  WINDOW ADD <source id> [DISPLAY <n>]   add a source to a display\n" +
        "  TOUR START | TOUR STOP           run or stop the layout tour\n" +
        "  DOC NEXT|PREV <doc> | DOC PAGE <n> <doc>   turn the pages of a PDF\n" +
        "  SCREENS ON|OFF|STATUS [ALL | name]   switch the physical screens\n" +
        "  ROOM END | ROOM STATUS | ROOM STOP <n> (0 = AirPlay, 9 = Miracast) | ROOM LAYOUT auto|full|side|quad|camera\n" +
        "  WALL CLEAR                       remove every window\n" +
        "  ENGINE RESTART                   restart the wall engine\n" +
        "  AUDIO VOLUME <0-100>             master volume\n" +
        "  AUDIO MUTE | AUDIO UNMUTE        master mute\n" +
        "  LED?                             LED processors with their state\n" +
        "  COUNTER <name> NEXT|PREV|RESET | COUNTER <name> SET <value>   Sign Pro \"now serving\" numbers;  COUNTER?  lists them\n" +
        "  LED <name> BRIGHTNESS <0-100> | NORMAL | FREEZE | BLACK | PRESET <n> | INPUT [<layer>] <n>   control a NovaStar LED processor\n" +
        "  AUDIO SOURCE <source id> | NONE  play the sound of that source's windows only\n" +
        "Short forms: status, layouts, recall <name>, sources, add <id> [n], clear, restart.";

    static List<string> Tokens(string line) =>
        Regex.Matches(line, "\"([^\"]*)\"|(\\S+)").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToList();

    static System.Text.Json.Nodes.JsonObject Ask(object req) => Environment.GetEnvironmentVariable("WALLPRO_HELPER_MOCK") == "1" ? HelperMock.Call(req) : HelperClient.Call(req).GetAwaiter().GetResult();

    public string Run(string line, Actor who)
    {
        var t = Tokens(line.Trim());
        if (t.Count == 0) return "";
        var w0 = t[0].ToUpperInvariant().TrimEnd('?');
        // Normalise the long Telnet forms to the short ones.
        if (w0 == "LAYOUT" && t.Count > 1) { w0 = t[1].ToUpperInvariant() == "LIST" ? "LAYOUTS" : t[1].ToUpperInvariant() == "RECALL" ? "RECALL" : w0; t.RemoveAt(0); }
        else if (w0 == "SOURCE" && t.Count > 1 && t[1].ToUpperInvariant() == "LIST") { w0 = "SOURCES"; t.RemoveAt(0); }
        else if (w0 == "WINDOW" && t.Count > 1 && t[1].ToUpperInvariant() == "ADD") { w0 = "ADD"; t.RemoveAt(0); }
        else if (w0 == "WALL" && t.Count > 1 && t[1].ToUpperInvariant() == "CLEAR") { w0 = "CLEAR"; t.RemoveAt(0); }
        else if (w0 == "ENGINE" && t.Count > 1 && t[1].ToUpperInvariant() == "RESTART") { w0 = "RESTART"; t.RemoveAt(0); }
        else if (w0 == "AUDIO" && t.Count > 1) { w0 = "AUDIO_" + t[1].ToUpperInvariant(); t.RemoveAt(0); }
        // 11 Dec 2026: once Wall Pro and Meet Pro have both ended, control systems can only ask, not change.
        if (!t[0].EndsWith('?') && w0 is not ("LAYOUTS" or "SOURCES" or "HELP" or "STATUS" or "HEALTH") && _sp.GetService<Licence>() is { } lic && lic.Locked("videowall") && lic.Locked("rooms"))
            return "ERROR " + Licence.LockedMessage("Wall Pro");
        var args = t.Skip(1).ToList();

        switch (w0)
        {
            case "HELP": return Help;
            case "COUNTER":
            {
                var dsv = _sp.GetRequiredService<DigitalSignage>();
                if (t[0].EndsWith('?') || args.Count == 0) return _store.Settings.DsCounters.Count == 0 ? "OK no counters" : string.Join("\n", _store.Settings.DsCounters.Select(kv => $"COUNTER \"{kv.Key}\" {kv.Value}"));
                if (who.Level < 1) return "ERR NotAllowed";
                if (args.Count < 2) return "ERR Usage: COUNTER <name> NEXT|PREV|RESET|SET <value>";
                var verb = args[1].ToUpperInvariant();
                var (val, err) = verb == "SET" ? (args.Count > 2 ? dsv.Counter(args[0], string.Join(' ', args.Skip(2)), null) : (null, "Usage: COUNTER <name> SET <value>")) : dsv.Counter(args[0], null, verb.ToLowerInvariant());
                if (err != null) return "ERR " + err;
                _store.Log(who, "Signage", $"Counter {args[0]}: {val}");
                return $"OK COUNTER {args[0]} {val}";
            }
            case "LED":
            {
                // 12 Dec 2026: NovaStar LED processors.
                var leds = _sp.GetRequiredService<LedProcessors>();
                if (t[0].EndsWith('?') || args.Count == 0)
                    return _store.LedProcs.Count == 0 ? "OK no LED processors" : string.Join("\n", _store.LedProcs.Select(p => { var st = leds.Of(p.Id);
                        return $"LED \"{p.Name}\" {(st.Online ? "ONLINE" : "OFFLINE")} {st.ModelSeen} brightness={(st.Brightness?.ToString() ?? "?")} {(st.Display is { Length: > 0 } d ? d.ToUpperInvariant() : "")}".TrimEnd(); }));
                if (who.Level < 1) return "ERR NotAllowed";
                var lp = _store.LedProcs.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase) || x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (lp == null) return $"ERR LedNotFound \"{args[0]}\"";
                if (args.Count < 2) return "ERR Usage: LED <name> BRIGHTNESS <0-100> | NORMAL | FREEZE | BLACK | PRESET <n> | INPUT [<layer>] <n>";
                var verb = args[1].ToUpperInvariant(); int N(int i) => args.Count > i && int.TryParse(args[i], out var v) ? v : -1;
                var err = verb switch
                {
                    "BRIGHTNESS" => N(2) is >= 0 and <= 100 ? leds.SetBrightness(who, lp, N(2)).GetAwaiter().GetResult() : "Usage: LED <name> BRIGHTNESS <0-100>",
                    "NORMAL" or "FREEZE" or "BLACK" => leds.SetDisplay(who, lp, verb.ToLowerInvariant()).GetAwaiter().GetResult(),
                    "PRESET" => leds.LoadPreset(who, lp, N(2)).GetAwaiter().GetResult(),
                    // INPUT [<layer>] <input>: the input by number, port (HDMI1) or the name given to it (Laptop).
                    "INPUT" => args.Count > 3 ? leds.SetInput(who, lp, N(2), LedProcessors.FindInput(lp, string.Join(' ', args.Skip(3)))).GetAwaiter().GetResult()
                        : leds.SetInput(who, lp, 1, LedProcessors.FindInput(lp, args.Count > 2 ? args[2] : "")).GetAwaiter().GetResult(),
                    _ => "Usage: LED <name> BRIGHTNESS <0-100> | NORMAL | FREEZE | BLACK | PRESET <n> | INPUT [<layer>] <n>"
                };
                return err == null ? $"OK LED {lp.Name} {string.Join(' ', args.Skip(1)).ToUpperInvariant()}" : "ERR " + err;
            }
            case "RECORD":
            case "RECORDINGS":
            {
                var rec = _sp.GetRequiredService<Recorder>();
                var sub = args.Count > 0 ? args[0].ToUpperInvariant() : "?";
                if (line.TrimEnd().EndsWith("?") || sub == "?" || w0 == "RECORDINGS")
                {
                    var on = _store.Recordings.Where(r => r.State == "recording").ToList();
                    return on.Count == 0 ? "OK RECORD NONE" : "OK RECORD " + on.Count + "\n" + string.Join("\n", on.Select(r => $"{r.Id} \"{r.Name}\" {r.Kind.ToUpperInvariant()} since {r.Started.ToLocalTime():HH:mm:ss}"));
                }
                if (who.Level < 1) return "ERR NotAllowed";
                if (sub == "STOP")
                {
                    if (args.Count < 2) return "ERR Usage: RECORD STOP <id> | ALL";
                    var all = args[1].Equals("ALL", StringComparison.OrdinalIgnoreCase);
                    var list = _store.Recordings.Where(r => r.State == "recording" && (all || r.Id == args[1] || r.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase))).ToList();
                    if (list.Count == 0) return all ? "OK RECORD STOP 0" : $"ERR NoRecording \"{args[1]}\"";
                    foreach (var r in list) rec.Stop(who, r, " (control command)");
                    return "OK RECORD STOP " + list.Count;
                }
                Recorder.StartRequest? q = sub switch
                {
                    "WALL" => new(  "wall", null, args.Count > 1 ? args[1] : null, null, null, null, null, null, null, null),
                    "SOURCE" when args.Count > 1 => new("source", args[1], null, null, null, null, null, null, null, null),
                    "REGION" when args.Count > 4 && double.TryParse(args[1], out var x) && double.TryParse(args[2], out var y) && double.TryParse(args[3], out var ww) && double.TryParse(args[4], out var hh)
                        => new("region", null, args.Count > 5 ? args[5] : null, x / 100, y / 100, ww / 100, hh / 100, null, null, null),
                    _ => null,
                };
                if (q == null) return "ERR Usage: RECORD WALL [<wall>] | RECORD SOURCE <source> | RECORD REGION <x> <y> <w> <h> [<wall>] | RECORD STOP <id>";
                var (started, err) = rec.Start(who, q).GetAwaiter().GetResult();
                return started == null ? "ERR " + err : $"OK RECORD {started.Id} \"{started.Name}\"";
            }
            case "SNAPSHOT":
            {
                var wall = args.Count > 0 ? args[0] : null;
                if (wall != null && wall != "main") wall = _store.ExtraWalls.FirstOrDefault(x => x.Id == wall || x.Name.Equals(wall, StringComparison.OrdinalIgnoreCase))?.Id;
                if (args.Count > 0 && wall == null) return $"ERR NoWall \"{args[0]}\"";
                if (!who.CanWall(wall)) return "ERR NotAllowed";
                var png = _link.Png(wall, null, 3840).GetAwaiter().GetResult();
                if (png == null) return "ERR The wall engine did not send a picture";
                try
                {
                    Directory.CreateDirectory(_store.RecordDir);
                    var path = Path.Combine(_store.RecordDir, $"snapshot-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                    File.WriteAllBytes(path, png);
                    return "OK SNAPSHOT " + path;
                }
                catch (Exception e) { return "ERR " + e.Message; }
            }
            case "MESSAGE":
            {
                if (args.Count == 0) return "OK MESSAGE " + (_store.Settings.Messages.FirstOrDefault(m => m.Wall == "main") is WallMessage cm ? $"\"{cm.Text}\" {cm.Style.ToUpperInvariant()}" : "NONE");
                if (args[0].Equals("CLEAR", StringComparison.OrdinalIgnoreCase)) { if (Owned(who, "main") is string oc) return oc; WallMessages.Clear(_store, who, "main"); return "OK MESSAGE CLEAR"; }
                string style = "info", pos = "bottom"; int mins = 0; bool span = false;
                foreach (var x in args.Skip(1))
                {
                    var u = x.ToUpperInvariant();
                    if (u is "EMERGENCY" or "WARNING" or "INFO") style = u.ToLowerInvariant();
                    else if (u is "TOP" or "MIDDLE" or "BOTTOM" or "FULL") pos = u.ToLowerInvariant();
                    else if (u is "WALL" or "SPAN") span = true;   // 12 Dec 2026: once across the entire wall
                    else if (int.TryParse(x, out var m)) mins = m;
                }
                if (style != "emergency" && Owned(who, "main") is string om) return om;
                var err = WallMessages.Set(_store, who, "main", args[0], style, pos, style == "emergency", mins, span);
                return err == null ? "OK MESSAGE" : "ERR " + err;
            }
            case "TEXT":
            {
                if (args.Count < 2) return "ERR Usage: TEXT <ticker> \"<text>\"";
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase) || x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{args[0]}\"";
                var err = WallMessages.SetTickerText(_store, who, s, string.Join(" ", args.Skip(1)));
                return err == null ? $"OK TEXT {s.Name}" : "ERR " + err;
            }
            case "MAINTENANCE":
            {
                if (args.Count == 0) return "OK MAINTENANCE " + (Scheduler.MaintenanceNow(_store) ?? "OFF");
                if (who.Level < 1) return "ERR NotAllowed";
                var on = args[0].ToUpperInvariant();
                var st = _store.Settings;
                if (on == "OFF") { st.MaintUntil = null; st.MaintBy = null; }
                else if (on == "ON") { int m = args.Count > 1 && int.TryParse(args[1], out var mm) ? Math.Clamp(mm, 1, 10080) : 60; st.MaintUntil = DateTime.UtcNow.AddMinutes(m); st.MaintBy = who.Name; }
                else return "ERR Usage: MAINTENANCE ON <minutes> | OFF | MAINTENANCE?";
                _store.SaveSettings(st); _store.Log(who, "Maintenance", on == "ON" ? $"Maintenance on until {st.MaintUntil!.Value.ToLocalTime():HH:mm}" : "Maintenance ended");
                return "OK MAINTENANCE " + (Scheduler.MaintenanceNow(_store) ?? "OFF");
            }
            case "ALARM":
            {
                if (args.Count < 1) return "ERR Usage: ALARM <name> [CLEAR]";
                var al = _sp.GetRequiredService<Alarms>();
                var clear = args.Count > 1 && args[^1].Equals("CLEAR", StringComparison.OrdinalIgnoreCase);
                var nm = string.Join(' ', clear ? args.Take(args.Count - 1) : args);
                var r = al.Find(nm); if (r == null) return $"ERR AlarmNotFound \"{nm}\"";
                if (clear) return al.Clear(r.Id, who, $"cleared by {who.Name}") ? $"OK ALARM {r.Name} CLEAR" : $"OK ALARM {r.Name} NOT ACTIVE";
                if (!r.On) return "ERR AlarmOff";
                al.Raise(r, $"Raised by {who.Name}", who);
                return $"OK ALARM {r.Name} ON";
            }
            case "ALARMS":
            {
                var now = _sp.GetRequiredService<Alarms>().Now;
                return now.Count == 0 ? "ALARMS 0" : "ALARMS " + now.Count + "\r\n" + string.Join("\r\n", now.Select(x => $"ALARM \"{x.Name}\" {(x.Acked ? "ACKED" : "NEW")} since={x.Since:HH:mm:ss}Z {x.Reason}"));
            }
            case "EDID?":
            case "EDID":
            {
                if (w0 == "EDID?" || args.Count == 0)
                {
                    var outs = Ask(new { op = "outputs" }); if ((string?)outs["error"] is string e1) return "ERR " + e1;
                    var sb = new System.Text.StringBuilder();
                    foreach (var o in outs["outputs"] as System.Text.Json.Nodes.JsonArray ?? new())
                    {
                        dynamic? d = (string?)o!["edid"] is string b ? Edid.Decode(Convert.FromBase64String(b)) : null;
                        sb.Append($"OUTPUT {(uint)(long)o["id"]!:X} {(string?)o["connector"]} {((bool?)o["connected"] == true ? "connected" : "not-connected")} {((bool?)o["forced"] == true ? "LOCKED" : "unlocked")} \"{d?.name ?? ""}\"\r\n");
                    }
                    var ins = Ask(new { op = "inputs" });
                    foreach (var i in ins["inputs"] as System.Text.Json.Nodes.JsonArray ?? new())
                    {
                        dynamic? d = (string?)i!["edid"] is string b ? Edid.Decode(Convert.FromBase64String(b)) : null;
                        sb.Append($"INPUT {(int)i["index"]! + 1} \"{(string?)i["product"]}\" {(d?.native is null ? "?" : $"{d!.native.w}x{d.native.h}@{d.native.hz}")}\r\n");
                    }
                    return sb.Append("OK").ToString();
                }
                if (who.Level < 3) return "ERR NotAllowed";
                var sub = args[0].ToUpperInvariant();
                if (sub is "LOCK" or "UNLOCK")
                {
                    var outs = Ask(new { op = "outputs" }); if ((string?)outs["error"] is string e2) return "ERR " + e2;
                    int n = 0; string? err = null;
                    foreach (var o in outs["outputs"] as System.Text.Json.Nodes.JsonArray ?? new())
                    {
                        bool forced = (bool?)o!["forced"] == true, conn = (bool?)o["connected"] == true;
                        if (sub == "LOCK" ? (!conn || forced || o["edid"] == null) : !forced) continue;
                        var res = Ask(new { op = "output.set", id = (uint)(long)o["id"]!, edid = sub == "LOCK" ? (string?)o["edid"] : null });
                        if ((string?)res["error"] is string e) err ??= e; else n++;
                    }
                    _store.Log(who, "Display", $"{(sub == "LOCK" ? "Locked" : "Unlocked")} the EDID on {n} outputs");
                    return err != null && n == 0 ? "ERR " + err : $"OK EDID {sub} {n}";
                }
                if (sub == "INPUT" && args.Count >= 3 && int.TryParse(args[1], out var idx))
                {
                    System.Text.Json.Nodes.JsonObject res;
                    if (args[2].Equals("RESTORE", StringComparison.OrdinalIgnoreCase)) res = Ask(new { op = "input.restore", index = idx - 1 });
                    else { var e = Edid.ForPreset(args[2].ToLowerInvariant()); if (e == null) return "ERR UnknownPreset"; res = Ask(new { op = "input.set", index = idx - 1, edid = Convert.ToBase64String(e) }); }
                    if ((string?)res["error"] is string x) return "ERR " + x;
                    _store.Log(who, "Display", $"Capture input {idx}: EDID {args[2]}");
                    return $"OK EDID INPUT {idx} {args[2].ToUpperInvariant()}";
                }
                return "ERR Usage: EDID? | EDID LOCK | EDID UNLOCK | EDID INPUT <n> <preset>|RESTORE";
            }
            case "VIDEO":
            {
                if (args.Count < 2) return "ERR Usage: VIDEO <source> RESTART|PAUSE|PLAY";
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase) || x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{args[0]}\"";
                if (s.Type != SourceTypes.Media) return "ERR NotVideo";
                var act = args[1].ToLowerInvariant(); if (act is not ("restart" or "pause" or "play")) return "ERR Usage: VIDEO <source> RESTART|PAUSE|PLAY";
                using var doc = System.Text.Json.JsonDocument.Parse($"[{{\"k\":\"{act}\"}}]");
                if (!_link.Input(s, doc.RootElement.Clone())) return "ERR EngineNotConnected";
                _store.Log(who, "Control", $"Video {s.Name}: {act}");
                return $"OK VIDEO {s.Name} {act.ToUpperInvariant()}";
            }
            case "WEB":
            {
                const string use = "ERR Usage: WEB <source> RELOAD|HARD|HOME|BACK|FORWARD|PAUSE|RESUME|TOP|BOTTOM|ZOOMIN|ZOOMOUT|ZOOMRESET|ZOOM <n>|SCROLL <n>|OPEN <url>";
                if (args.Count < 2) return use;
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase) || x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{args[0]}\"";
                if (s.Type != SourceTypes.Web) return "ERR NotWebPage";
                var act = args[1].ToLowerInvariant();
                int? n = args.Count > 2 && int.TryParse(args[2], out var v) ? v : null;
                var ev = WebControl.Make(act, n, args.Count > 2 ? args[2] : null, out var why, out var what);
                if (ev == null) return why.Length > 0 ? "ERR " + why : use;
                using var doc = System.Text.Json.JsonDocument.Parse("[" + ev + "]");
                if (!_link.Input(s, doc.RootElement.Clone())) return "ERR EngineNotConnected";
                _store.Log(who, "Control", $"Web page {s.Name}: {what}");
                return $"OK WEB {s.Name} {act.ToUpperInvariant()}";
            }
            case "PTZ":
            {
                if (args.Count < 2) return "ERR Usage: PTZ <source> LEFT|RIGHT|UP|DOWN|IN|OUT|STOP|HOME|PRESET <n>";
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase) || x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{args[0]}\"";
                if (s.Onvif == null || s.OnvifProfile == null || !s.Ptz) return "ERR NotPtz";
                var pass = Secrets.Unprotect(s.Secret);
                var sp = args.Count > 2 && double.TryParse(args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 0.05, 1) : 0.5;
                var key = "ptz:" + s.Id;
                try
                {
                    switch (args[1].ToUpperInvariant())
                    {
                        case "LEFT": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, -sp, 0, 0, key).GetAwaiter().GetResult(); break;
                        case "RIGHT": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, sp, 0, 0, key).GetAwaiter().GetResult(); break;
                        case "UP": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, 0, sp, 0, key).GetAwaiter().GetResult(); break;
                        case "DOWN": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, 0, -sp, 0, key).GetAwaiter().GetResult(); break;
                        case "IN": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, 0, 0, sp, key).GetAwaiter().GetResult(); break;
                        case "OUT": _onvif.Move(s.Onvif, s.User, pass, s.OnvifProfile, 0, 0, -sp, key).GetAwaiter().GetResult(); break;
                        case "STOP": _onvif.Stop(s.Onvif, s.User, pass, s.OnvifProfile, key).GetAwaiter().GetResult(); break;
                        case "HOME": _onvif.Home(s.Onvif, s.User, pass, s.OnvifProfile).GetAwaiter().GetResult(); break;
                        case "PRESET":
                        {
                            var want = string.Join(' ', args.Skip(2));
                            var list = _onvif.Presets(s.Onvif, s.User, pass, s.OnvifProfile).GetAwaiter().GetResult();
                            var p = list.FirstOrDefault(x => x.Name.Equals(want, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault(x => x.Token == want)
                                    ?? (int.TryParse(want, out var n) && n >= 1 && n <= list.Count ? list[n - 1] : null);
                            if (p == null) return $"ERR PresetNotFound \"{want}\"";
                            _onvif.GotoPreset(s.Onvif, s.User, pass, s.OnvifProfile, p.Token).GetAwaiter().GetResult();
                            return $"OK PTZ {s.Name} PRESET {p.Name}";
                        }
                        default: return "ERR Usage: PTZ <source> LEFT|RIGHT|UP|DOWN|IN|OUT|STOP|HOME|PRESET <n>";
                    }
                }
                catch (Onvif.OnvifException e) { return "ERR " + e.Message; }
                return $"OK PTZ {s.Name} {args[1].ToUpperInvariant()}";
            }
            case "HEALTH":
            {
                var h = _health.Now; var p = Alerts.Active;
                var g = h.Gpus.FirstOrDefault();
                var lines = new List<string> { $"HEALTH {(!_link.Connected && OperatingSystem.IsWindows() ? "CRITICAL" : p.Count > 0 ? "WARNING" : "OK")} problems={p.Count}" };
                lines.AddRange(p.Select(x => $"PROBLEM {x.Kind} \"{x.Name}\" {x.Detail}"));
                lines.Add($"CPU load={h.CpuLoad?.ToString("0") ?? "-"}% temp={h.CpuTemp?.ToString("0") ?? "-"}C memory={h.MemUsedPct:0}%");
                if (g != null) lines.Add($"GPU \"{g.Name}\" load={g.Load?.ToString("0") ?? "-"}% temp={g.Temp?.ToString("0") ?? "-"}C");
                foreach (var d in h.Disks) lines.Add($"DISK {d.Name} free={d.FreePct:0}% ({d.FreeGb:0.#} GB)");
                return string.Join("\r\n", lines);
            }
            case "SCREENS":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var op = args.FirstOrDefault()?.ToUpperInvariant();
                if (_store.Screens.Count == 0) return "ERR no screens are set up (Displays page)";
                var rest = args.Skip(1).ToList();
                var lines = op switch
                {
                    "ON" => _screens.Power(true, who, rest).GetAwaiter().GetResult(),
                    "OFF" => _screens.Power(false, who, rest).GetAwaiter().GetResult(),
                    "STATUS" => _screens.Refresh(rest).GetAwaiter().GetResult(),
                    _ => null
                };
                if (lines == null) return "ERR usage: SCREENS ON|OFF|STATUS [ALL | name ...]";
                return lines.Count == 0 ? "ERR no screen with that name" : string.Join("\r\n", lines);
            }
            case "ROOM":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var room = _room;
                var op = args.FirstOrDefault()?.ToUpperInvariant();
                switch (op)
                {
                    case "END": room.EndMeeting(who).GetAwaiter().GetResult(); return $"OK meeting ended, new code {_store.Settings.RoomCode}";
                    case "CODE": return $"OK code {_store.Settings.RoomCode}";
                    case "APPROVE" or "DECLINE":
                    {
                        var q = string.Join(' ', args.Skip(1));
                        var list = room.Waiting.Where(p => q.Length == 0 || q.Equals("ALL", StringComparison.OrdinalIgnoreCase) || p.Name.Equals(q, StringComparison.OrdinalIgnoreCase)).ToList();
                        if (list.Count == 0) return "ERR nobody is waiting" + (q.Length > 0 ? $" with the name \"{q}\"" : "");
                        foreach (var p in list) room.Answer(p.Id, op == "APPROVE", who);
                        return $"OK {(op == "APPROVE" ? "approved" : "declined")} {string.Join(", ", list.Select(p => p.Name))}";
                    }
                    case "STOP":
                        if (!int.TryParse(args.Skip(1).FirstOrDefault(), out var sl)) return "ERR usage: ROOM STOP <0-4|9> (0 = AirPlay, 9 = Miracast)";
                        room.Stop(sl, who).GetAwaiter().GetResult(); return $"OK stopped screen {sl}";
                    case "LAYOUT":
                        var l = args.Skip(1).FirstOrDefault()?.ToLowerInvariant();
                        if (l is not ("auto" or "full" or "side" or "quad" or "camera")) return "ERR usage: ROOM LAYOUT auto|full|side|quad|camera";
                        _store.Settings.RoomLayout = l; _store.SaveSettings(_store.Settings); room.ApplyLayout(force: true);
                        return $"OK room layout {l}";
                    case "STATUS":
                        var ps = room.Presenters;
                        var wt = room.Waiting;
                        return $"OK code {_store.Settings.RoomCode}, {ps.Count} sharing" + (ps.Count > 0 ? ": " + string.Join(", ", ps.Select(p => $"{p.Slot} {p.Name}")) : "") +
                               (room.Wired ? ", laptop cable connected" : "") + (wt.Count > 0 ? $", waiting: {string.Join(", ", wt.Select(p => p.Name))}" : "");
                    default: return "ERR usage: ROOM END | ROOM CODE | ROOM STATUS | ROOM STOP <n> (0 = AirPlay, 9 = Miracast) | ROOM LAYOUT <mode> | ROOM APPROVE|DECLINE [name|ALL]";
                }
            }
            case "DOC":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var op = args.FirstOrDefault()?.ToUpperInvariant();
                int? page = null; var rest = args.Skip(1).ToList();
                if (op == "PAGE") { if (rest.Count == 0 || !int.TryParse(rest[0], out var pn)) return "ERR usage: DOC PAGE <n> <document>"; page = pn; rest = rest.Skip(1).ToList(); }
                else if (op is not ("NEXT" or "PREV")) return "ERR usage: DOC NEXT|PREV <document> | DOC PAGE <n> <document>";
                var q = string.Join(' ', rest);
                var docs = _store.Sources.Where(x => x.Type == SourceTypes.Document).ToList();
                var d = q.Length == 0 ? (docs.Count == 1 ? docs[0] : null)
                    : docs.FirstOrDefault(x => x.Id.Equals(q, StringComparison.OrdinalIgnoreCase)) ?? docs.FirstOrDefault(x => x.Name.Equals(q, StringComparison.OrdinalIgnoreCase));
                if (d == null) return q.Length == 0 ? "ERR name the document" : $"ERR DocumentNotFound \"{q}\"";
                var n = Docs.Turn(_store, d, page, op == "NEXT" ? 1 : op == "PREV" ? -1 : 0);
                return $"OK {d.Name} page {n}" + (Docs.Pages(d.Id) is int max ? $" of {max}" : "");
            }
            case "TOUR":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var on = args.FirstOrDefault()?.ToUpperInvariant();
                if (on is not ("START" or "STOP")) return "ERR usage: TOUR START | TOUR STOP";
                if (Owned(who, "main") is string ot) return ot;
                if (on == "START" && _store.Settings.TourLayouts.Count(id => _store.Layouts.Any(l => l.Id == id)) < 2) return "ERR choose at least two tour layouts first";
                _store.Settings.TourOn = on == "START"; _store.SaveSettings(_store.Settings);
                _store.Log(who, "Layout", on == "START" ? "Layout tour started" : "Layout tour stopped");
                return "OK tour " + (on == "START" ? "started" : "stopped");
            }
            case "STATUS":
            {
                var lay = _store.OnWallLayout;
                var fps = _link.Status?["fps"]?.ToString() ?? "0";
                return $"OK engine={(_link.Connected ? "running" : "stopped")} fps={fps} wall=\"{_store.Wall.Name}\" layout=\"{lay?.Name}\" windows={lay?.Wins.Count ?? 0}";
            }
            case "LAYOUTS":
                return string.Join("\n", _store.Layouts.Where(l => who.CanLayout(l.Id) && who.CanWall(l.WallId)).Select((l, i) => $"{i + 1}. {l.Name} ({l.Wins.Count} windows){(_store.ExtraWalls.Count > 0 ? $" [{_store.WallOf(l).Name}]" : "")}{(_store.IsOnAnyWall(l.Id) ? "  <- on wall" : "")}"));
            case "SOURCES":
                return string.Join("\n", _store.OrderedSources().Where(s => who.CanSource(s.Id)).Select(s => $"{s.Id}  {s.Name}  [{SourceTypes.Label(s.Type)}, {s.State}]"));
            case "RECALL":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var q = string.Join(' ', args);
                var mine = _store.Layouts.Where(l => who.CanLayout(l.Id) && who.CanWall(l.WallId)).ToList();
                var lay = int.TryParse(q, out var n) && n >= 1 && n <= mine.Count ? mine[n - 1]
                    : mine.FirstOrDefault(l => l.Name.Equals(q, StringComparison.OrdinalIgnoreCase))
                      ?? mine.FirstOrDefault(l => l.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase));
                if (lay == null || q.Length == 0) return $"ERR LayoutNotFound \"{q}\"";
                if (Owned(who, lay.WallId) is string or) return or;
                _store.StopTour(who);
                _store.SetOnWall(lay.Id);
                _store.Log(who, "Layout", $"Recalled {lay.Name}");
                return $"OK recalled \"{lay.Name}\"";
            }
            case "ROUTE":
            {
                // ROUTE <window number> <source> [WALL <wall name>]
                if (who.Level < 1) return "ERR NotAllowed";
                var wi = args.FindIndex(x => x.Equals("WALL", StringComparison.OrdinalIgnoreCase));
                var wallName = wi >= 0 ? string.Join(' ', args.Skip(wi + 1)) : null;
                var rest = wi >= 0 ? args.Take(wi).ToList() : args;
                if (rest.Count < 2 || !int.TryParse(rest[0], out var wn)) return "ERR usage: ROUTE <window number> <source> [WALL <name>]";
                var wall = wallName == null ? _store.Wall : _store.Walls.FirstOrDefault(w => w.Name.Equals(wallName, StringComparison.OrdinalIgnoreCase));
                if (wall == null) return $"ERR WallNotFound \"{wallName}\"";
                var lay = _store.Layouts.FirstOrDefault(l => l.Id == _store.OnWallOf(wall.Id)); if (lay == null) return "ERR NoLayout";
                var order = Store.Reading(lay);
                if (wn < 1 || wn > order.Count) return $"ERR window must be 1 to {order.Count}";
                var q = string.Join(' ', rest.Skip(1));
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(q, StringComparison.OrdinalIgnoreCase)) ?? _store.Sources.FirstOrDefault(x => x.Name.Equals(q, StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{q}\"";
                if (RouteFn == null) return "ERR routing unavailable";
                var err = RouteFn(who, wall.Id, order[wn - 1].Id, s.Id);
                return err == null ? $"OK {s.Name} in window {wn}" : (err.Contains("controlled by") ? "ERR WallTaken " : "ERR ") + err;
            }
            case "ADD":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                if (args.Count == 0) return "ERR usage: WINDOW ADD <source id> [DISPLAY <n>]";
                var s = _store.Sources.FirstOrDefault(x => x.Id.Equals(args[0], StringComparison.OrdinalIgnoreCase))
                        ?? _store.Sources.FirstOrDefault(x => x.Name.Equals(args[0], StringComparison.OrdinalIgnoreCase));
                if (s == null || !who.CanSource(s.Id)) return $"ERR SourceNotFound \"{args[0]}\"";
                var disp = 1;
                var dn = args.Skip(1).Where(a => !a.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
                if (dn != null && !int.TryParse(dn, out disp)) return "ERR display must be a number";
                var wall = _store.Wall; var cells = wall.Cols * wall.Rows;
                if (disp < 1 || disp > cells) return $"ERR display must be 1 to {cells}";
                var lay = _store.OnWallLayout; if (lay == null) return "ERR NoLayout";
                if (!who.CanLayout(lay.Id)) return "ERR NotAllowed";
                if (Owned(who, "main") is string oa) return oa;
                var i = disp - 1;
                lay.Wins.Add(new Win
                {
                    Id = Store.NewId("w"), Src = s.Id, X = i % wall.Cols * wall.Dw, Y = i / wall.Cols * wall.Dh, W = wall.Dw, H = wall.Dh,
                    Z = lay.Wins.Count == 0 ? 1 : lay.Wins.Max(w => w.Z) + 1
                });
                _store.SaveLayout(lay);
                _store.Log(who, "Window", $"Added {s.Name} to display {disp}");
                return $"OK {s.Name} on display {disp}";
            }
            case "CLEAR":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var lay = _store.OnWallLayout; if (lay == null) return "ERR NoLayout";
                if (!who.CanLayout(lay.Id)) return "ERR NotAllowed";
                if (Owned(who, "main") is string ox) return ox;
                lay.Wins.Clear(); _store.SaveLayout(lay);
                _store.Log(who, "Window", "Cleared all windows");
                return "OK wall cleared";
            }
            case "RESTART":
                if (who.Level < 2) return "ERR NotAllowed";
                _sup.Restart(who);
                return "OK engine restart requested";
            case "AUDIO_VOLUME":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                if (args.Count == 0 || !int.TryParse(args[0], out var v) || v < 0 || v > 100) return "ERR use: AUDIO VOLUME <0-100>";
                var s = _store.Settings; s.MasterVolume = v; _store.SaveSettings(s);
                _store.Log(who, "Audio", $"Master volume {v}");
                return $"OK volume {v}";
            }
            case "AUDIO_MUTE":
            case "AUDIO_UNMUTE":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var s = _store.Settings; s.MasterMute = w0 == "AUDIO_MUTE"; _store.SaveSettings(s);
                _store.Log(who, "Audio", s.MasterMute ? "Muted the wall" : "Unmuted the wall");
                return s.MasterMute ? "OK muted" : "OK unmuted";
            }
            case "AUDIO_SOURCE":
            {
                if (who.Level < 1) return "ERR NotAllowed";
                var lay = _store.OnWallLayout; if (lay == null) return "ERR NoLayout";
                if (!who.CanLayout(lay.Id)) return "ERR NotAllowed";
                var id = args.FirstOrDefault() ?? "";
                bool none = id.Equals("NONE", StringComparison.OrdinalIgnoreCase);
                if (!none && lay.Wins.All(w => !w.Src.Equals(id, StringComparison.OrdinalIgnoreCase))) return $"ERR that source is not on the wall";
                foreach (var w in lay.Wins) w.Aud = !none && w.Src.Equals(id, StringComparison.OrdinalIgnoreCase);
                _store.SaveLayout(lay);
                var name = none ? "nothing" : _store.Sources.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name ?? id;
                _store.Log(who, "Audio", $"Wall sound from {name}");
                return $"OK sound from {name}";
            }
            default:
                return $"ERR CommandNotFound \"{t[0]}\". Type HELP.";
        }
    }
}

/// <summary>Plain-text control over TCP (Telnet). If a password is set, the first line must be LOGIN &lt;password&gt;.</summary>
public class TelnetServer : BackgroundService
{
    readonly Store _store; readonly Commands _cmd; readonly ILogger<TelnetServer> _log;
    public TelnetServer(Store store, Commands cmd, ILogger<TelnetServer> log) { _store = store; _cmd = cmd; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var port = _store.Settings.TelnetPort;
        if (port <= 0) return;
        TcpListener l;
        try { l = new TcpListener(IPAddress.Any, port); l.Start(); }
        catch (Exception e) { _store.Log(Actor.System, "System", $"Telnet port {port} unavailable: {e.Message}", "Warning"); return; }
        _log.LogInformation("Telnet control on port {Port}", port);
        while (!ct.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await l.AcceptTcpClientAsync(ct); } catch (OperationCanceledException) { break; }
            _ = Task.Run(() => Serve(c, ct), ct);
        }
        l.Stop();
    }

    async Task Serve(TcpClient c, CancellationToken ct)
    {
        using var _ = c;
        var ip = (c.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "?";
        var s = c.GetStream();
        var r = new StreamReader(s, Encoding.ASCII); var w = new StreamWriter(s, Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };
        var pass = _store.Settings.TelnetPassword;
        var ok = string.IsNullOrEmpty(pass);
        await w.WriteLineAsync("Hipersign Pro Suite ready" + (ok ? ". Type HELP." : ". Send LOGIN <password>."));
        var who = new Actor("telnet", "Telnet " + ip, Roles.Api);
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var line = await r.ReadLineAsync(ct);
                if (line == null) break;
                line = new string(line.Where(ch => ch >= 32 && ch < 127).ToArray()).Trim();
                if (line.Length == 0) continue;
                if (!ok)
                {
                    if (line.StartsWith("LOGIN ", StringComparison.OrdinalIgnoreCase) && line[6..] == pass) { ok = true; await w.WriteLineAsync("OK"); }
                    else { await w.WriteLineAsync("ERR LoginRequired"); }
                    continue;
                }
                if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase)) break;
                foreach (var l in _cmd.Run(line, who).Split('\n')) await w.WriteLineAsync(l);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException) { }
    }
}

/// <summary>RS232 control with the same commands. Off unless a COM port is set in System settings.</summary>
public class SerialControl : BackgroundService
{
    readonly Store _store; readonly Commands _cmd;
    public SerialControl(Store store, Commands cmd) { _store = store; _cmd = cmd; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var name = _store.Settings.SerialPort;
        if (string.IsNullOrWhiteSpace(name) || !OperatingSystem.IsWindows()) return;
        try
        {
            using var port = new SerialPort(name, _store.Settings.SerialBaud, Parity.None, 8, StopBits.One) { NewLine = "\r", ReadTimeout = 500 };
            port.Open();
            _store.Log(Actor.System, "System", $"RS232 control listening on {name} at {_store.Settings.SerialBaud} baud");
            var who = new Actor("serial", "RS232 " + name, Roles.Api);
            var buf = new StringBuilder();
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var ch = (char)port.ReadChar();
                    if (ch is '\r' or '\n')
                    {
                        var line = buf.ToString().Trim(); buf.Clear();
                        if (line.Length > 0) port.Write(_cmd.Run(line, who).Replace("\n", "\r\n") + "\r\n");
                    }
                    else if (buf.Length < 512) buf.Append(ch);
                }
                catch (TimeoutException) { await Task.Yield(); }
            }
        }
        catch (Exception e) { _store.Log(Actor.System, "System", $"RS232 {name} unavailable: {e.Message}", "Warning"); }
    }
}

/// <summary>Runs layout schedules on the controller clock, checked every 15 seconds.</summary>
public class Scheduler : BackgroundService
{
    readonly Store _store;
    readonly ScreenControl _screens;
    readonly IServiceProvider _sp;
    public Scheduler(Store store, ScreenControl screens, IServiceProvider sp) { _store = store; _screens = screens; _sp = sp; }
    string? _maintWas;
    static readonly string[] Wd = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

    public static bool DayMatches(string days, DayOfWeek d) => DayMatches(days, DateTime.Now.Date.AddDays(((int)d - (int)DateTime.Now.DayOfWeek + 7) % 7));
    /// <summary>Whether a schedule's days include this date (weekly lists, 1.1 monthly days, nth weekday, one date).</summary>
    public static bool DayMatches(string days, DateTime date)
    {
        days = (days ?? "").Trim();
        if (days.StartsWith("Date:")) return days[5..].Trim() == date.ToString("yyyy-MM-dd");
        if (days.StartsWith("M:"))
        {
            int last = DateTime.DaysInMonth(date.Year, date.Month);
            foreach (var part in days[2..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == "L" && date.Day == last) return true;
                if (int.TryParse(part, out var dm) && (dm == date.Day || (dm > last && date.Day == last))) return true;  // 31 in a short month = its last day
                // 2Tue = second Tuesday; LFri = last Friday
                if (part.Length >= 4 && Wd.Contains(part[^3..]) && Wd[(int)date.DayOfWeek] == part[^3..])
                {
                    var n = part[..^3];
                    if (n == "L" && date.Day + 7 > last) return true;
                    if (int.TryParse(n, out var k) && (date.Day - 1) / 7 + 1 == k) return true;
                }
            }
            return false;
        }
        var d = date.DayOfWeek;
        return days switch
        {
            "Daily" => true,
            "Mon–Fri" or "Mon-Fri" => d is >= DayOfWeek.Monday and <= DayOfWeek.Friday,
            "Sat–Sun" or "Sat-Sun" => d is DayOfWeek.Saturday or DayOfWeek.Sunday,
            _ => days.Split(',', StringSplitOptions.TrimEntries).Contains(Wd[(int)d])
        };
    }
    public static bool ValidDays(string days) => days is "Daily" or "Mon–Fri" or "Mon-Fri" or "Sat–Sun" or "Sat-Sun"
        || System.Text.RegularExpressions.Regex.IsMatch(days, @"^Date:\d{4}-\d{2}-\d{2}$")
        || System.Text.RegularExpressions.Regex.IsMatch(days, @"^M:((\d{1,2}|L|[1-4L](Sun|Mon|Tue|Wed|Thu|Fri|Sat)),)*(\d{1,2}|L|[1-4L](Sun|Mon|Tue|Wed|Thu|Fri|Sat))$")
        || days.Split(',', StringSplitOptions.TrimEntries).All(x => Wd.Contains(x)) && days.Length > 0;

    /// <summary>1.1: the maintenance window on now (by hand, or a regular one), or null.</summary>
    public static string? MaintenanceNow(Store store)
    {
        var st = store.Settings;
        if (st.MaintUntil is { } u && u > DateTime.UtcNow) return $"Maintenance by {st.MaintBy ?? "hand"} until {u.ToLocalTime():HH:mm}";
        var now = DateTime.Now; var hm = now.ToString("HH:mm");
        foreach (var w in st.Maint.Where(w => w.On))
        {
            // A window that runs past midnight (22:00–02:00) belongs to the day it starts.
            bool over = string.CompareOrdinal(w.To, w.From) <= 0;
            if (!over && DayMatches(w.Days, now.Date) && string.CompareOrdinal(hm, w.From) >= 0 && string.CompareOrdinal(hm, w.To) < 0) return $"{w.Name} until {w.To}";
            if (over && DayMatches(w.Days, now.Date) && string.CompareOrdinal(hm, w.From) >= 0) return $"{w.Name} until {w.To}";
            if (over && DayMatches(w.Days, now.Date.AddDays(-1)) && string.CompareOrdinal(hm, w.To) < 0) return $"{w.Name} until {w.To}";
        }
        return null;
    }

    /// <summary>1.1: restart or switch off the controller PC, with a minute's warning on its screen.</summary>
    public static string Power(bool restart, Store store, Actor who)
    {
        store.Log(who, "System", restart ? "Restarting the controller in 60 seconds" : "Shutting down the controller in 60 seconds", "Warning");
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("WALLPRO_POWER_TEST") == "1") return "test";
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown.exe", $"{(restart ? "/r" : "/s")} /t 60 /d p:4:1 /c \"Hipersign Wall Pro: scheduled {(restart ? "restart" : "shutdown")}\"") { UseShellExecute = false, CreateNoWindow = true });
            return "ok";
        }
        catch (Exception e) { store.Log(who, "System", "Could not restart or shut down: " + e.Message, "Error"); return e.Message; }
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (Redundancy.Standby) { await Task.Delay(5000, ct).ContinueWith(_ => { }); continue; }   // 28 Dec 2026: the active controller of the pair runs them
            var now = DateTime.Now; var hm = now.ToString("HH:mm"); var stamp = now.ToString("yyyy-MM-dd HH:mm");
            // 1.1: note when maintenance starts and ends.
            var m = MaintenanceNow(_store);
            if (m != _maintWas) { _store.Log(Actor.System, "Maintenance", m != null ? "Maintenance started: " + m + " (alerts and signal alarms are held)" : "Maintenance ended"); _maintWas = m; _store.Done("settings"); }
            try { await _sp.GetRequiredService<Recorder>().RunSchedules(now); } catch (Exception e) { _store.Log(Actor.System, "Schedule", "Scheduled recordings: " + e.Message, "Warning"); }
            var frozen = _sp.GetService<Licence>() is { } lic && lic.Locked("videowall") && lic.Locked("rooms");   // 11 Dec 2026: the wall keeps its last layout
            if (!frozen)
            foreach (var s in _store.Schedules.Where(s => s.On && s.Action != "record" && s.Time == hm && s.LastRun != stamp && DayMatches(s.Days, now.Date)).ToList())
            {
                s.LastRun = stamp; _store.SaveSchedule(s);
                if (s.Days.StartsWith("Date:")) { s.On = false; _store.SaveSchedule(s); }   // a one-day schedule is done
                var who = new Actor("schedule", "Schedule", Roles.Admin);
                if (s.Action is "screens-on" or "screens-off")
                {
                    _ = _screens.Power(s.Action == "screens-on", who);
                    continue;
                }
                if (s.Action is "restart" or "shutdown") { Power(s.Action == "restart", _store, who); continue; }
                if (s.Action == "command" && !string.IsNullOrWhiteSpace(s.Cmd))
                {
                    var reply = _sp.GetRequiredService<Commands>().Run(s.Cmd, who);
                    _store.Log(who, "Schedule", $"Ran command \"{s.Cmd}\" {s.Days} {s.Time}: {reply.Split('\n')[0]}");
                    continue;
                }
                var lay = _store.Layouts.FirstOrDefault(l => l.Id == s.Lay);
                if (lay == null) continue;
                _store.SetOnWall(lay.Id);
                _store.Log(Actor.System, "Schedule", $"Ran \"{lay.Name}\" {s.Days} {s.Time}");
            }
            await Task.Delay(15000, ct).ContinueWith(_ => { });
        }
    }
}

/// <summary>Layout tour: recalls the chosen layouts in turn while it is on.</summary>
public class TourRunner : BackgroundService
{
    readonly Store _store;
    readonly Licence? _lic;
    public TourRunner(Store store, Licence lic) { _store = store; _lic = lic; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var next = DateTime.UtcNow;
        while (!ct.IsCancellationRequested)
        {
            var st = _store.Settings;
            if (Redundancy.Standby) next = DateTime.UtcNow.AddSeconds(Math.Max(5, st.TourSec));   // 28 Dec 2026: the active controller of the pair runs the tour
            else if (!st.TourOn) next = DateTime.UtcNow;  // the first step happens as soon as the tour starts
            else if (DateTime.UtcNow >= next && !(_lic is { } l && l.Locked("videowall") && l.Locked("rooms")))   // 11 Dec 2026: locked: the wall keeps its layout
            {
                var ids = st.TourLayouts.Where(id => _store.Layouts.Any(l => l.Id == id)).ToList();
                if (ids.Count < 2) { st.TourOn = false; _store.SaveSettings(st); _store.Log(Actor.System, "Layout", "Layout tour stopped: fewer than two layouts left", "Warning"); }
                else
                {
                    var i = ids.IndexOf(st.OnWall);
                    _store.SetOnWall(ids[(i + 1) % ids.Count]);
                    next = DateTime.UtcNow.AddSeconds(Math.Clamp(st.TourSec, 5, 86400));
                }
            }
            await Task.Delay(500, ct).ContinueWith(_ => { });
        }
    }
}
