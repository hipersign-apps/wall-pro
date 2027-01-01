#!/usr/bin/env python3
"""Writes server/openapi.json, the published description of the Wall Pro control API (run after changing the API)."""
import json, os

def ref(n): return {"$ref": f"#/components/schemas/{n}"}
def body(props, required=(), example=None):
    s = {"type": "object", "properties": props}
    if required: s["required"] = list(required)
    c = {"schema": s}
    if example is not None: c["example"] = example
    return {"required": True, "content": {"application/json": c}}
def ok(desc="Done", schema=None, example=None):
    c = {"schema": schema or ref("Ok")}
    if example is not None: c["example"] = example
    return {"200": {"description": desc, "content": {"application/json": c}}, "401": {"$ref": "#/components/responses/SignIn"}, "403": {"$ref": "#/components/responses/NotAllowed"}}
S = lambda d=None, **k: {"type": "string", **({"description": d} if d else {}), **k}
I = lambda d=None, **k: {"type": "integer", **({"description": d} if d else {}), **k}
N = lambda d=None, **k: {"type": "number", **({"description": d} if d else {}), **k}
B = lambda d=None: {"type": "boolean", **({"description": d} if d else {})}
idp = [{"name": "id", "in": "path", "required": True, "schema": S()}]

def op(tag, summary, desc, role, **kw):
    o = {"tags": [tag], "summary": summary, "description": desc + f"\n\nNeeds: **{role}**.", **kw}
    o.setdefault("responses", ok())
    return o

paths = {
"/api/login": {"post": op("Sign-in", "Sign in", "Signs in with a Wall Pro account or a directory (Active Directory) account. Returns a token to send as `Authorization: Bearer <token>` (or keep the cookie). People with two-step sign-in get `needCode: true` and a `ticket`; send the 6-digit code to /api/login/code. Control systems usually use the API key instead (header `X-Api-Key`).", "anyone",
    security=[], requestBody=body({"username": S(), "password": S()}, ["username", "password"], {"username": "operator", "password": "secret"}),
    responses={"200": {"description": "Signed in, or a code is needed", "content": {"application/json": {"example": {"ok": True, "token": "3f9c…", "name": "Operator", "role": "Operator", "mustChange": False}}}}, "401": {"$ref": "#/components/responses/SignIn"}})},
"/api/login/code": {"post": op("Sign-in", "Send the two-step code", "Second step for people with two-step sign-in.", "anyone", security=[],
    requestBody=body({"ticket": S(), "code": S("6 digits from the authenticator app")}, ["ticket", "code"]))},
"/api/logout": {"post": op("Sign-in", "Sign out", "Ends the session.", "a signed-in user")},
"/api/status": {"get": op("Status", "Wall status", "Engine state, frame rate and the layout on the wall. Cheap: poll it.", "any signed-in user or the API key",
    responses=ok("Status", {"type": "object"}, {"engine": "running", "fps": 60, "wall": "Main wall", "layout": "Morning shift", "layoutId": "L-ab12", "windows": 6}))},
"/api/health": {"get": op("Status", "Health", "Overall status (`ok`, `warning`, `critical`), problems that triggered alerts, and the hardware: processor load and temperature, memory, disks, the NVIDIA card, uptime.", "any signed-in user or the API key",
    responses=ok("Health", ref("Health")))},
"/api/state": {"get": op("Status", "Everything the console shows", "Wall, layouts, sources (with live state), screens, room, engine status and settings, limited to what the caller may see. Large; for control systems prefer /api/status and the command endpoint.", "any signed-in user or the API key",
    responses=ok("State", {"type": "object"}))},
"/api/logs": {"get": op("Status", "Event log", "Newest first.", "any signed-in user or the API key",
    parameters=[{"name": "q", "in": "query", "schema": S("text to find")}, {"name": "cat", "in": "query", "schema": S("category, e.g. Layout, Source, User, Alert")}, {"name": "limit", "in": "query", "schema": I(default=300)}],
    responses=ok("Log entries", {"type": "array", "items": {"type": "object"}}))},
"/api/engine/snapshot": {"get": op("Status", "Picture of the whole wall", "A JPEG of what the wall shows now.", "any signed-in user or the API key",
    parameters=[{"name": "w", "in": "query", "schema": I("width in pixels", default=960)}],
    responses={"200": {"description": "JPEG", "content": {"image/jpeg": {}}}, "204": {"description": "The engine is not running"}})},
"/api/command": {"post": op("Control", "Run a control command", "The same commands as Telnet (port 23) and RS232, one line at a time; send `HELP` for the list. Handy for Crestron, Extron, AMX, Q-SYS and Stream Deck.\n\n```\nSTATUS?\nHEALTH?\nLAYOUT RECALL \"Morning shift\"\nLAYOUT RECALL 3\nWINDOW ADD cam-lobby DISPLAY 2\nSCREENS ON ALL\nAUDIO VOLUME 40\nROOM END\n```", "Operator (some commands Editor)",
    requestBody=body({"cmd": S()}, ["cmd"], {"cmd": "LAYOUT RECALL \"Morning shift\""}),
    responses=ok("The reply text (starts with OK or ERR)", {"type": "object", "properties": {"reply": S()}}, {"reply": "OK Morning shift"}))},
"/api/recall": {"post": op("Control", "Put a layout on the wall", "By id or by name.", "Operator",
    requestBody=body({"id": S("layout id"), "layout": S("or the layout name")}, example={"layout": "Morning shift"}))},
"/api/tour": {"put": op("Control", "Layout tour", "Shows layouts one after another.", "Operator",
    requestBody=body({"on": B(), "layouts": {"type": "array", "items": S()}, "sec": I("seconds per layout, 5–86400")}, example={"on": True, "layouts": ["L-a", "L-b"], "sec": 30}))},
"/api/audio": {"put": op("Control", "Wall sound", "Master volume and mute.", "Operator",
    requestBody=body({"volume": I(minimum=0, maximum=100), "mute": B()}, example={"volume": 40, "mute": False}))},
"/api/screens/power": {"post": op("Control", "Switch screens on or off", "PJLink, Samsung MDC, LG or Wake-on-LAN screens set up on the Displays page.", "Operator",
    requestBody=body({"on": B(), "ids": {"type": "array", "items": S(), "description": "leave out for all screens"}}, ["on"], {"on": True}),
    responses=ok("One line per screen", {"type": "object", "properties": {"results": {"type": "array", "items": S()}}}))},
"/api/screens/refresh": {"post": op("Control", "Ask every screen for its state", "", "Operator")},
"/api/sources/{id}/page": {"post": op("Control", "Turn PDF pages", "For a PDF document source.", "Operator", parameters=idp,
    requestBody=body({"page": I(), "delta": I("+1 next, -1 previous")}, example={"delta": 1}))},
"/api/sources/{id}/picture": {"get": op("Sources", "Picture of one source", "A JPEG of the source now (also when it is not on the wall). Headers X-Source-State and X-Source-Detail tell its state.", "any signed-in user with access to the source", parameters=idp + [{"name": "w", "in": "query", "schema": I(default=1280)}],
    responses={"200": {"description": "JPEG", "content": {"image/jpeg": {}}}})},
"/api/sources": {"post": op("Sources", "Add a source", "See the Source schema for the fields each type uses.", "Editor", requestBody={"required": True, "content": {"application/json": {"schema": ref("Source"), "example": {"name": "Lobby camera", "type": "stream", "addr": "rtsp://192.168.1.20/stream1"}}}},
    responses=ok("The new source, with its id", ref("Source")))},
"/api/sources/order": {"put": op("Sources", "Arrange the order of the sources", "The sources in `ids` take this order among the places they have now; the others stay where they are. The same order shows in every list, for everyone. Nothing on a wall changes.", "Editor",
    requestBody=body({"ids": {"type": "array", "items": S()}, "reset": B("true: back to the original order")}, example={"ids": ["s1a2b3c4d", "s5e6f7a8b"]}),
    responses=ok("The whole order", {"type": "object", "properties": {"ids": {"type": "array", "items": S()}}}))},
"/api/sources/{id}": {"put": op("Sources", "Change a source", "", "Editor", parameters=idp, requestBody={"required": True, "content": {"application/json": {"schema": ref("Source")}}}),
    "delete": op("Sources", "Delete a source", "Its windows are removed from layouts.", "Editor", parameters=idp)},
"/api/layouts": {"post": op("Layouts", "Create a layout", "Window positions are wall pixels.", "Editor", requestBody={"required": True, "content": {"application/json": {"schema": ref("Layout")}}},
    responses=ok("The new layout, with its id and window ids", ref("Layout")))},
"/api/layouts/{id}": {"put": op("Layouts", "Change a layout", "Saving the layout that is on the wall updates the wall at once.", "Operator (windows) / Editor", parameters=idp, requestBody={"required": True, "content": {"application/json": {"schema": ref("Layout")}}}),
    "delete": op("Layouts", "Delete a layout", "", "Editor", parameters=idp)},
"/api/onvif/discover": {"post": op("Cameras", "Find ONVIF cameras", "Asks the network for ONVIF cameras (WS-Discovery, about 3 seconds).", "Editor",
    responses=ok("Cameras that answered", {"type": "array", "items": {"type": "object", "properties": {"name": S(), "hardware": S(), "ip": S(), "xaddr": S("device service address"), "added": B()}}}))},
"/api/onvif/inspect": {"post": op("Cameras", "Sign in to a camera and list its streams", "", "Editor",
    requestBody=body({"xaddr": S("e.g. http://192.168.1.64/onvif/device_service"), "user": S(), "password": S()}, ["xaddr"]))},
"/api/onvif/add": {"post": op("Cameras", "Add a camera as a source", "Picks the given stream profile (or the first with a stream) and stores the sign-in for the stream and for pan/tilt/zoom.", "Editor",
    requestBody=body({"xaddr": S(), "user": S(), "password": S(), "profile": S("profile token from inspect"), "name": S()}, ["xaddr"]), responses=ok("The new source", ref("Source")))},
"/api/sources/{id}/ptz": {"post": op("Cameras", "Pan, tilt, zoom, presets", "`move` starts moving at the given speeds (-1 to 1) until `stop` (the server stops it after 10 s anyway); `preset` goes to a preset token; `save` stores the current position (Editor); `home` goes to the home position. Telnet: `PTZ <source> LEFT|RIGHT|UP|DOWN|IN|OUT|STOP|HOME|PRESET <name>`.", "Operator", parameters=idp,
    requestBody=body({"action": S(enum=["move", "stop", "preset", "save", "home"]), "pan": N(), "tilt": N(), "zoom": N(), "preset": S(), "name": S()}, ["action"], {"action": "move", "pan": 0.5, "tilt": 0, "zoom": 0}))},
"/api/sources/{id}/ptz/presets": {"get": op("Cameras", "List a camera's presets", "", "any signed-in user with access to the source", parameters=idp)},
"/api/alarm/{name}": {"post": op("Alarms", "Start or clear an alarm", "For fire panels, access control, VMS and SCADA systems. The alarm rule (set up on the Alarms page) decides what happens: a layout, red outlines, screens on, commands, alert email/webhook. `?state=clear` ends it; `?reason=` is shown on the alarm. Systems that cannot set headers may pass the API key as `?key=`. GET works too. Telnet: `ALARM <name> [CLEAR]`, `ALARMS?`.", "Operator or the API key",
    parameters=[{"name": "name", "in": "path", "required": True, "schema": S("alarm rule name or id")}, {"name": "state", "in": "query", "schema": S(enum=["on", "clear"])}, {"name": "reason", "in": "query", "schema": S()}, {"name": "key", "in": "query", "schema": S("API key, when headers cannot be set")}],
    responses=ok("Alarm state", {"type": "object", "properties": {"ok": B(), "state": S(), "id": S()}}))},
"/api/alarms/active/{id}/ack": {"post": op("Alarms", "Acknowledge an alarm", "Stops the blinking; the alarm stays on.", "Operator", parameters=idp)},
"/api/alarms/active/{id}/clear": {"post": op("Alarms", "Clear an alarm", "The layout that was on the wall before comes back.", "Operator", parameters=idp)},
"/api/recordings": {"get": op("Recordings", "List recordings", "Recordings this caller may see, newest first: `state` (recording, done, failed), `kind`, `seconds`, `bytes`, `files` (MP4 pieces), `stopAt`, `keep`, `trigger` (manual, schedule, alarm). Also `storage` (folder, used and free bytes) and `canRecord`.", "anyone signed in"),
    "post": op("Recordings", "Start a recording", "`kind` wall, region or source; `wall` (id or name; main by default); for a region `x`, `y`, `w`, `h` as 0..1 of the wall; for a source `source` (id or name). Optional `name`, `quality` (low, standard, high), `fps`, `minutes` (stop by itself after this long), `sound` (record what the controller plays; `hasSound` in the answer says whether it could). The controller records in H.264 MP4 on the graphics card where it can, in pieces of a few minutes. Telnet: `RECORD WALL|SOURCE|REGION …`.", "Operator with the right to record and access to the wall or source",
        requestBody=body({"kind": S(enum=["wall", "region", "source"]), "wall": S(), "source": S(), "x": N(), "y": N(), "w": N(), "h": N(), "name": S(), "quality": S(enum=["low", "standard", "high"]), "fps": I(), "minutes": I(), "sound": B()}, ["kind"], {"kind": "region", "x": 0.5, "y": 0, "w": 0.5, "h": 0.5, "minutes": 30}))},
"/api/recordings/{id}/stop": {"post": op("Recordings", "Stop a recording", "Closes the last MP4 piece. Telnet: `RECORD STOP <id>|ALL`.", "Operator", parameters=idp)},
"/api/recordings/{id}": {"post": op("Recordings", "Rename or keep a recording", "`name`; `keep: true` protects it from the clean-up rules.", "Editor", parameters=idp),
    "delete": op("Recordings", "Delete a recording", "Deletes its video files.", "Editor", parameters=idp)},
"/api/recordings/{id}/files/{name}": {"get": op("Recordings", "Download or play one piece", "MP4 (H.264). Supports HTTP range requests, so players can seek. `?download=true` names the file after the recording.", "anyone with access to the recording",
    parameters=idp + [{"name": "name", "in": "path", "required": True, "schema": S("file name from `files`")}, {"name": "download", "in": "query", "schema": B()}], responses={"200": {"description": "video/mp4"}, "206": {"description": "Part of the file"}})},
"/api/recordings/{id}/export": {"post": op("Recordings", "Export as one MP4", "Joins the recording's pieces into one MP4 without re-encoding: the whole recording, or `start` to `end` in seconds from its start (cut at the nearest key frames). `toWall: true` (editors) puts it in the media folder and adds a video source when it is ready. The export appears in the recording's `exports` (state working, done or failed).", "Operator with access; Editor for toWall",
    parameters=idp, requestBody=body({"start": N(), "end": N(), "name": S(), "toWall": B()}, [], {"start": 90, "end": 165}))},
"/api/recordings/{id}/exports/{xid}": {"get": op("Recordings", "Download an export", "MP4 with range requests.", "anyone with access to the recording",
    parameters=idp + [{"name": "xid", "in": "path", "required": True, "schema": S()}], responses={"200": {"description": "video/mp4"}}),
    "delete": op("Recordings", "Remove an export", "A copy made for the wall stays with its video source.", "Editor", parameters=idp + [{"name": "xid", "in": "path", "required": True, "schema": S()}])},
"/api/snapshot.png": {"get": op("Recordings", "PNG picture of a wall or a source", "Full quality, as the wall shows it now. `wall` (id), or `source` (id) for one source; `w` width in pixels. Telnet: `SNAPSHOT [wall]` saves one in the recordings folder.", "anyone with access",
    parameters=[{"name": "wall", "in": "query", "schema": S()}, {"name": "source", "in": "query", "schema": S()}, {"name": "w", "in": "query", "schema": I()}], responses={"200": {"description": "image/png"}})},
"/api/updates": {"get": op("System", "Installed version and update packages", "`package` (installed version), `signed`, `status` (last update: state idle, applying, started, done, rollingback, rolledback or failed, with `from`, `to`, `message`), `packages` (uploaded .wpu files with version and size), `backups` (versions you can go back to), `recovery`, `helper` (the helper service is running) and `helperError`.", "Administrator")},
"/api/updates/helper/start": {"post": op("System", "Start the helper service", "Asks Windows to start the Wall Pro helper service (it installs and undoes updates). `/api/updates` reports `helper` (running or not).", "Administrator")},
"/api/updates/upload": {"post": op("System", "Upload an update package", "Multipart field `file`: a .wpu from Hipersign. Refused unless it carries Hipersign's signature and every file matches it.", "Administrator", responses={"200": {"description": "The package's version, size and file count"}})},
"/api/updates/apply": {"post": op("System", "Install an uploaded update", "`file` (as listed in `packages`). The helper service stops the wall, keeps a backup of the files it replaces and starts the new version; if the new version does not report healthy within 3 minutes it goes back on its own. Refused while a recording is running, being saved or exported. The wall is off for about a minute.", "Administrator",
    requestBody=body({"file": S()}, ["file"], {"file": "HipersignWallPro-0.9.90.wpu"}))},
"/api/updates/rollback": {"post": op("System", "Go back to the version before the last update", "Restores the files from the newest backup; the wall restarts.", "Administrator")},
"/api/updates/files/{name}": {"delete": op("System", "Remove an uploaded package", "", "Administrator", parameters=[{"name": "name", "in": "path", "required": True, "schema": S()}])},
"/api/updates/check": {"get": op("System", "Check the installation", "Compares every installed file with the signed list of the installed version: `ok`, `files`, `problems` (path, problem: changed or missing).", "Administrator")},
"/api/recovery/exit": {"post": op("System", "Leave recovery mode", "After several quick crashes the server starts in recovery mode (only the console, no wall, schedules or sharing). This restarts it normally.", "Administrator")},
"/api/fleet/{id}/remote": {"post": op("Sites", "Open a controller's console through the central console", "Returns a one-time `url` (valid 1 minute) on the central console's remote-console port (8090). Opening it signs the browser in to the controller's console as this person (\"name (central console)\") with their role here (Editor or Administrator); every request goes over the controller's own connection to the central console, so nothing needs opening at the site. Needs a 1.4 controller.", "Editor (central console)", parameters=idp)},
"/api/fleet/copy": {"post": op("Sites", "Copy settings from one controller to others", "`from` (controller id), `to` (ids), and what: `signage` (idle screen settings and playlist), `alerts` (alert settings; each controller keeps its own e-mail password), `layouts` (layout ids on the source; a layout with the same name is replaced). Pictures and videos the slides and layouts use are copied too (reused when the target has one with the same name). Done through each controller's own API as this person, so it is checked and logged there. Needs 1.4 controllers.", "Administrator (central console)",
    requestBody=body({"from": S(), "to": {"type": "array", "items": S()}, "signage": B(), "alerts": B(), "layouts": {"type": "array", "items": S()}}, ["from", "to"], {"from": "dev-1", "to": ["dev-2", "dev-3"], "signage": True, "layouts": ["L1a2b3c"]})),
    "get": op("Sites", "Copies in progress and recent ones", "Per controller: `state` (waiting, working, done, failed) and `lines` (what was done).", "Administrator (central console)")},
"/api/sources/{id}/file": {"get": op("Sources", "Download an uploaded video, image or PDF", "The stored file, with range requests.", "Editor", parameters=idp, responses={"200": {"description": "the file"}})},
"/api/fleet/library": {"get": op("Sites", "Every controller's sources", "Per online controller: its sources (`routable`, or `why` not: capture inputs, its own screen and room sharing stay on their controller; `needsPassword`) and the windows of the layout on each of its walls (numbered in reading order, with what they show). `fresh=true` reads again (otherwise up to 20 s old).", "Editor (central console)", parameters=[{"name": "fresh", "in": "query", "schema": B()}])},
"/api/fleet/route": {"post": op("Sites", "Show a source of one controller on another controller's wall", "`from`, `source`, `to`, `wall`, `window`. Network sources (cameras and streams, web pages, VNC, RDP, clocks, tickers) are added to the target with the same address (reused if it has one); videos, pictures and PDFs are copied. Passwords are never copied: `note` says when one must be entered there. Done through the target's own API as this person.", "Editor (central console)",
    requestBody=body({"from": S(), "source": S(), "to": S(), "wall": S(), "window": S()}, ["from", "source", "to", "window"], {"from": "dev-1", "source": "s-cam", "to": "dev-2", "wall": "main", "window": "w1a2b3"}))},
"/api/fleet/rollouts": {"get": op("Sites", "Update rollouts", "The last 50, newest first: `version`, `state` (running, paused, done, cancelled), `note`, options, and `targets` (controller, site, `from` version, `state` waiting/sending/downloading/installing/done/failed/skipped, `pct`, `message`).", "Administrator (central console)"),
    "post": op("Sites", "Send an update to controllers", "`file` (a package uploaded with /api/updates/upload), `devices` (controller ids), `batch` (controllers at the same time, 1-50), `stopOnFail` (pause when one fails, default true), `waitIdle` (wait while a room is in use, a meeting is on or a recording runs, default true), `fromHour`/`toHour` (only start updates between these hours, central console's time). Each controller downloads the package from the central console over its fleet connection, checks it and installs it; a version that does not start properly is undone on the controller. Offline controllers are updated when they come back.", "Administrator (central console)",
    requestBody=body({"file": S(), "devices": {"type": "array", "items": S()}, "batch": I(), "stopOnFail": B(), "waitIdle": B(), "fromHour": I(), "toHour": I()}, ["file", "devices"], {"file": "HipersignWallPro-0.9.90.wpu", "devices": ["dev-1", "dev-2"], "batch": 2, "fromHour": 22, "toHour": 6}))},
"/api/fleet/rollouts/{id}/{act}": {"post": op("Sites", "Pause, resume, cancel; retry or skip one controller", "`act`: pause, resume (failed controllers are then skipped), cancel (controllers still waiting are skipped), retry or skip with body `{device}`.", "Administrator",
    parameters=idp + [{"name": "act", "in": "path", "required": True, "schema": S()}])},
"/api/fleet/rollouts/{id}": {"delete": op("Sites", "Remove a finished rollout", "", "Administrator", parameters=idp)},
"/api/route": {"post": op("Control", "Route a source into a window", "`window` (id of a window of the layout on the wall), `source`, optional `wall`. The routing matrix in the console uses this. Telnet: `ROUTE <n> \"<source>\" [WALL <name>]` with windows numbered in reading order (top to bottom, then left to right). Waits (423) while someone else controls the wall.", "Operator",
    requestBody=body({"wall": S(), "window": S(), "source": S()}, ["window", "source"], {"wall": "main", "window": "w1a2b3", "source": "s-cam4"}))},
"/api/walls/{id}/control": {"post": op("Control", "Take, release, hand over or take over a wall", "`action`: take, release, handover (with `to`, a user id) or takeover; optional `note`. While someone controls a wall, others get 423 (with who has it) when they recall a layout, change windows of the layout on the wall, show or clear an info or warning message, or start a tour. Emergency messages, schedules, alarms and the central console always go through; Telnet, RS232 and the API key only wait when the setting says so. A taken wall is released after the idle time and when its owner signs out. Who controls each wall is in /api/state (`owners`). Telnet: RECALL and MESSAGE answer `ERR WallTaken …`.", "Operator", parameters=idp,
    requestBody=body({"action": S(), "to": S(), "note": S()}, ["action"], {"action": "takeover", "note": "Incident on screen 3"}))},
"/api/users/brief": {"get": op("Control", "People a wall can be handed to", "Name, role and id of the people who may use the wall (`wall`).", "Operator", parameters=[{"name": "wall", "in": "query", "schema": S()}])},
"/api/sources/{id}/release": {"post": op("Control", "Let go of a computer window", "A VNC, RDP or web page source belongs to the last person who sent it mouse or keyboard for a few seconds (setting `kvmLockSec`); others get 423 meanwhile. This frees it at once.", "Operator", parameters=idp)},
"/api/room/book": {"post": op("Meeting room", "Book the room now", "`minutes` (5-240, default 30), optional `title`. Refused when the room is booked or the next meeting starts sooner. Needs a writable calendar (Microsoft 365, Google or Wall Pro).", "Operator")},
"/api/room/extend": {"post": op("Meeting room", "Extend the current meeting", "`minutes` (default 15), as long as the next meeting does not start sooner.", "Operator")},
"/api/room/release": {"post": op("Meeting room", "End the current meeting now", "Shortens the booking to now (frees the room in the calendar) and ends the meeting in the room.", "Operator")},
"/api/room/checkin": {"post": op("Meeting room", "Check in", "Marks the current meeting (or one starting within 10 minutes) as attended, so it is not released.", "Operator")},
"/api/room/calendar": {"get": op("Meeting room", "Room booking settings", "Which calendar and the booking options (secrets are never returned).", "Administrator"),
    "put": op("Meeting room", "Change room booking settings", "`source` none, local, ms365 (msTenant, msClient, msSecret, mailbox), google (googleKey JSON, googleId, googleUser), ics (ics URL); showTitles, allowBook, autoStart, autoEnd, checkInMin.", "Administrator")},
"/api/room/byom": {"put": op("Meeting room", "Bring your own meeting settings", "`on`, and the room `camera`, `mic` and `speaker` by the names the room media window reports (empty = Windows default).", "Editor")},
"/api/room/byom/disconnect": {"post": op("Meeting room", "Disconnect the laptop", "Stops the laptop using the room's camera and microphone.", "Operator")},
"/api/room/buttons": {"put": op("Meeting room", "Save the room control buttons", "Buttons for the touch panel: `group` (Lights, Blinds, Display, Climate, Other), `label`, and `actions`, each with `kind` (tcp, udp, serial, http, wol, command), `target`, `data` (\\r \\n \\xHH escapes), `method`, `baud`, `delayMs`.", "Editor",
    requestBody={"required": True, "content": {"application/json": {"example": {"buttons": [{"group": "Lights", "label": "All on", "actions": [{"kind": "tcp", "target": "192.168.1.60:23", "data": "LIGHTS ON\\r"}]}]}}}})},
"/api/room/buttons/{id}": {"post": op("Meeting room", "Press a room control button", "Runs its steps in order; `results` has one line per step.", "Operator", parameters=idp)},
"/api/panels": {"get": op("Meeting room", "Touch panels", "Paired panels with address and last seen.", "Editor"),
    "post": op("Meeting room", "Pair a touch panel", "`code` = the six digits the panel shows at /panel, `name`.", "Editor")},
"/api/panels/{id}": {"delete": op("Meeting room", "Remove a touch panel", "It returns to its pairing screen.", "Editor", parameters=idp)},
"/api/hwcheck": {"get": op("Status", "Hardware check", "Rates this PC for Wall Pro: processor, memory, disk, graphics cards, outputs, hardware decoding, capture inputs, temperatures. Each item is ok, warn or fail with a fix.", "Any signed-in user")},
"/api/wall": {"put": op("Walls", "Change a wall", "Size, display resolution, bezel, background and the controller outputs it uses (`monitors`, Windows display names such as \\\\.\\DISPLAY3). `id` = \"main\" or another wall's id. Windows scale with the wall.", "Editor",
    requestBody={"required": True, "content": {"application/json": {"schema": ref("Wall")}}}, responses=ok("The wall", ref("Wall")))},
"/api/walls": {"post": op("Walls", "Add another wall", "A controller can drive several walls, each on its own outputs with its own layouts. A new wall starts with a display-numbers layout.", "Administrator",
    requestBody={"required": True, "content": {"application/json": {"schema": ref("Wall"), "example": {"name": "Lobby wall", "cols": 2, "rows": 2, "dw": 1920, "dh": 1080, "monitors": ["\\\\.\\DISPLAY5"]}}}}, responses=ok("The new wall", ref("Wall")))},
"/api/walls/{id}": {"delete": op("Walls", "Delete a wall", "Its layouts and their schedules go too.", "Administrator", parameters=idp)},
"/api/room": {"get": op("Meeting room", "Room state", "Code, presenters, people waiting for approval, settings.", "any signed-in user or the API key", responses=ok("Room", {"type": "object"})),
    "put": op("Meeting room", "Room settings", "Name, Wi-Fi text, message, approval, automatic layout (`auto`, `full`, `side`, `quad`, `camera`), AirPlay, Miracast and more.", "Editor", requestBody=body({"name": S(), "approve": B(), "layout": S(), "airplay": B(), "miracast": B()}, example={"layout": "side"}))},
"/api/room/end": {"post": op("Meeting room", "End the meeting", "Stops every share, switches the room camera off (off the wall and no longer sent to a laptop), new code, screens off if set.", "Operator")},
"/api/room/start": {"post": op("Meeting room", "Start the meeting", "Screens on (if set), the meeting room on the wall. The room camera stays off until it is switched on.", "Operator")},
"/api/room/camera": {"post": op("Meeting room", "Room camera on or off", "`on`: true shows the room camera on the wall (\"Presenter with camera\") and allows it for a laptop using Room Connect; false takes it off the wall and stops sending it (the microphone keeps working).", "Operator", requestBody=body({"on": B()}, ["on"], {"on": False}))},
"/api/room/code": {"post": op("Meeting room", "New room code", "", "Operator")},
"/api/room/approve": {"post": op("Meeting room", "Let someone in, or decline", "", "Operator", requestBody=body({"id": S(), "ok": B()}, ["id", "ok"]))},
"/api/room/stop": {"post": op("Meeting room", "Stop a share", "Slot 0–4 (0 = AirPlay), 9 = Miracast; -1 = all.", "Operator", requestBody=body({"slot": I()}, example={"slot": 1}))},
"/api/engine/restart": {"post": op("Control", "Restart the wall engine", "The layout comes back within a few seconds.", "Editor")},
}

schemas = {
"Ok": {"type": "object", "properties": {"ok": B()}, "example": {"ok": True}},
"Error": {"type": "object", "properties": {"error": S("a sentence that can be shown to the user")}},
"Win": {"type": "object", "required": ["src", "x", "y", "w", "h"], "properties": {
    "id": S("window id; new windows get one"), "src": S("source id"), "x": N("left, wall pixels"), "y": N("top"), "w": N("width"), "h": N("height"), "z": I("stacking order"),
    "fit": S(enum=["stretch", "fit", "fill"]), "opacity": I(minimum=0, maximum=100), "rotate": I(minimum=0, maximum=359), "aud": B("play this window's sound"),
    "cap": B("show the label"), "label": S("label text; empty = the source name"), "labelPos": S(enum=["tl", "tc", "tr", "bl", "bc", "br"]),
    "border": B(), "bcol": S("border colour #rrggbb"), "borderW": I("border width 0–60 px"), "blink": B("blinking border"),
    "crop": {"type": "array", "items": N(), "minItems": 4, "maxItems": 4, "description": "percent cut from left, top, right, bottom (zoom)"}}},
"Wall": {"type": "object", "properties": {"id": S(), "name": S(), "cols": I(minimum=1, maximum=8), "rows": I(minimum=1, maximum=8), "dw": I("display width, px"), "dh": I("display height, px"), "bezel": I(), "bg": S(), "monitors": {"type": "array", "items": S()}, "onWall": S("read only: layout on this wall")}},
"Layout": {"type": "object", "required": ["name"], "properties": {"id": S(), "wallId": S("wall id (empty = main wall)"), "name": S(), "desc": S(), "bg": S("background colour"), "wins": {"type": "array", "items": ref("Win")}}},
"Source": {"type": "object", "required": ["name", "type"], "properties": {
    "id": S(), "name": S(), "type": S(enum=["hdmi", "stream", "web", "media", "image", "vnc", "rdp", "pattern", "clock", "ticker", "cycle", "desktop", "document"]),
    "addr": S("rtsp/srt/udp/http address, web page, capture device, VNC/RDP host, pattern name…"), "backup": S("backup stream address"),
    "user": S("VNC/RDP/stream user"), "password": S("write only"), "reload": I("web page reload seconds"), "zoom": I("web page zoom %"),
    "items": {"type": "array", "items": S(), "description": "cycle: source ids"}, "interval": I("cycle seconds"),
    "state": S("read only: idle, connecting, playing, nosignal, error"), "fmt": S("read only: e.g. 1920x1080@60"),
    "onvif": B("read only: added from an ONVIF camera"), "ptz": B("read only: the camera pans, tilts or zooms")}},
"Health": {"type": "object", "properties": {"status": S(enum=["ok", "warning", "critical"]), "engine": {"type": "object"}, "layout": S(),
    "problems": {"type": "array", "items": {"type": "object", "properties": {"kind": S(), "name": S(), "detail": S(), "since": S()}}},
    "hardware": {"type": "object", "properties": {"cpu": S(), "cpuLoad": N(), "cpuTemp": N(), "memTotalGb": N(), "memUsedPct": N(),
        "disks": {"type": "array", "items": {"type": "object"}}, "gpus": {"type": "array", "items": {"type": "object", "properties": {"name": S(), "load": N(), "temp": N(), "memUsedMb": N(), "memTotalMb": N(), "fan": N(), "power": N()}}},
        "uptimeSec": I(), "serverUptimeSec": I()}}, "snmp": S(), "licence": S()}},
}

spec = {
 "openapi": "3.0.3",
 "info": {"title": "Hipersign Wall Pro control API", "version": "0.8",
   "description": "Control a Hipersign Wall Pro video wall or meeting room from your own software, a control system or a script.\n\n"
     "**Address:** `http://<controller>:8080` (or `https://<controller>:8443`).\n\n"
     "**Sign-in:** for control systems use the API key from System → Control in the console, sent as the header `X-Api-Key`. It acts as an operator. "
     "People and apps can instead sign in with /api/login and send `Authorization: Bearer <token>`.\n\n"
     "**Errors** are JSON `{\"error\": \"…\"}` with status 400, 401 (sign in), 403 (not allowed for this role or these rights) or 404.\n\n"
     "**Also:** the same commands over Telnet (TCP 23) and RS232 (see /api/command), SNMP v1/v2c for monitoring (HIPERSIGN-WALLPRO-MIB), and alert webhooks.\n\n"
     "Client libraries for Python, JavaScript and C# are in the `sdk` folder of the installation and on the console's API page."},
 "servers": [{"url": "/"}],
 "security": [{"apiKey": []}, {"bearer": []}],
 "tags": [{"name": n} for n in ["Status", "Control", "Layouts", "Sources", "Walls", "Cameras", "Alarms", "Recordings", "Meeting room", "Sites", "System", "Sign-in"]],
 "paths": paths,
 "components": {"securitySchemes": {"apiKey": {"type": "apiKey", "in": "header", "name": "X-Api-Key"}, "bearer": {"type": "http", "scheme": "bearer"}},
   "responses": {"SignIn": {"description": "Not signed in, or wrong API key", "content": {"application/json": {"schema": ref("Error")}}},
                 "NotAllowed": {"description": "Not allowed for this role or these rights", "content": {"application/json": {"schema": ref("Error")}}}},
   "schemas": schemas}}

out = os.path.join(os.path.dirname(__file__), "..", "server", "openapi.json")
with open(out, "w") as f: json.dump(spec, f, indent=1)
print("wrote", out, len(paths), "paths")
