# Hipersign Wall Pro

Video wall controller software for Hipersign V-Server controllers (HS-VSU UHD and HS-VSF FHD), replacing the
white-labelled 4thewall Designer. Control server, web console and wall engine, built into one Windows installer
by GitHub Actions. Current version: 0.4 (adds screen power control, phone and tablet sharing, room approval, alerts, backgrounds, fades and rotation).

## How it fits together

| Part | Folder | What it does |
| --- | --- | --- |
| Control server | `server/` (.NET 8) | REST API, web console host, users and roles, sources, layouts, schedules, event log, Telnet and RS232 control, starts and watches the engine. Data in one SQLite file. |
| Wall engine | `engine/` (C++17, Direct3D 11 / Direct2D) | Draws the layout across all monitors, plays sources, reports status, sends live preview images. Restarted automatically if it ever stops. |
| Web console | `console/` (HTML/JS) | The operator and admin interface, served by the control server on port 8080. |
| RDP helper | `engine/rdp-helper/` (C, FreeRDP 3) | One process per RDP session, sharing the screen with the engine through shared memory. |
| AirPlay receiver | `airplay/` (UxPlay 1.74, GPLv3, built in MSYS2) | A separate program (`airplay\uxplay.exe`) that the server starts for meeting rooms: iPhones, iPads and Macs mirror with Screen Mirroring; it hands the video to the engine as H.264 RTP on `127.0.0.1:5300`. Source shipped in `airplay\source`. |
| Share app | `android/` (Kotlin, WebRTC) | Hipersign Share for Android: whole-screen sharing into the room; installed with Wall Pro in `{app}\android` and served to phones at `/app/hipersign-share.apk`. |
| Installer | `installer/` (Inno Setup) | Installs everything, the GStreamer and WebView2 runtimes, firewall rules and start at logon. |

The server owns all configuration; the engine only draws what it is sent over `127.0.0.1:5251`
(see [docs/ENGINE-PROTOCOL.md](docs/ENGINE-PROTOCOL.md)).

## Install and first use

1. Download `HipersignWallPro-Setup-x.y.z.exe` from the latest run under **Actions** (artifact
   *HipersignWallPro-Setup*) or from **Releases**.
2. Run it as administrator. It installs the GStreamer runtime too, if missing.
3. Open `http://localhost:8080` (or `http://<controller-ip>:8080` from another PC).
4. Sign in as **admin / admin**. You are asked to set a new password straight away.
5. The engine opens. With fewer monitors than wall displays (an office PC), it shows the whole wall in a
   preview window; on a V-Server with one monitor per display it covers all monitors. Change this under
   **Displays → Output mode**.

Arrange the monitors in Windows display settings in the same grid as the wall (for example 2×2).

## What works

- Sources: HDMI capture inputs (Magewell, detected automatically), RTSP/RTMP/HLS/UDP/SRT streams with a
  backup address and automatic reconnect, video files and images (upload in the console), test patterns.
- **0.2:** web pages (Microsoft Edge WebView2, rendered at a chosen resolution, zoom, timed reload, no
  scrollbars), VNC (view only, own RFB client: Raw, CopyRect, Hextile; None or VNC-password sign-in),
  RDP (view only, FreeRDP helper process, user and domain sign-in).
- **0.2 audio:** sound from video files, HLS/HTTP/UDP streams, web pages and HDMI inputs (each input mapped once
  to its Windows audio input), master volume and mute, choice of output device, several windows mixed.
  RTSP cameras play without sound.
- Wall: any grid up to 8×8 displays, windows with move, resize, snap, crop, layers, captions and borders.
- **0.3 wall editing:** grid tool (split the whole wall, every display or one display into up to 8×8 cells,
  snap to it and fill it with sources in one step; grids can be mixed), picture shape (stretch, fit, fill),
  opacity, bezel compensation, clock and text ticker windows, source cycles (one window showing several
  sources in turn), layout tour.
- **0.3 sources:** soft KVM from the console for VNC, RDP and web sources (live picture, your keyboard and mouse
  on that computer); PDF documents with page turning; "This PC": an application window (Teams, Zoom,
  PowerPoint) or a monitor of the controller.
- **0.3 meeting rooms:** wireless screen sharing from a laptop browser (no app, up to 4 presenters, a code that
  changes each meeting), welcome screen with QR code, automatic room layouts, tablet control page at
  `/room`, End meeting. Sharing uses HTTPS on port 8443 with a self-signed certificate (browsers warn once).
- **0.4:** screen power over PJLink, Samsung MDC and LG (network or RS232) with Wake-on-LAN, from the console,
  schedules, Telnet (`SCREENS ON|OFF`) and the meeting room; phones and tablets share their camera, photos,
  videos or a PDF from any browser (phone browsers cannot share the whole screen); host approval of presenters;
  a laptop-cable HDMI input that joins the room layout when a picture arrives; idle screen sleep; email and
  webhook alerts when inputs, streams, the engine or screens fail and recover; layout background pictures,
  cross-fades between layouts and window rotation.
- **0.5 AirPlay:** iPhones, iPads and Macs mirror their whole screen, with sound, to the meeting room from
  Control Center → Screen Mirroring (no app, no Apple Bonjour install). The room name is the AirPlay name;
  the first time in each meeting a device types the room code; host approval and Stop work as for browser
  shares; one device mirrors at a time. Not certified by Apple.
- **0.6 Miracast:** Android phones (Smart View, Cast, Screen mirroring) and Windows laptops (Windows key + K)
  project to the room. Windows' own receiver, the Wireless Display app (an optional feature the installer can
  add), runs behind the wall; the engine captures it with Windows.Graphics.Capture and shows who is connected.
  Needs a Wi-Fi card with Wi-Fi Direct. Phones see the PC's Windows name. "This PC" windows can also be
  captured with WGC (`wgc:<title>`), which includes video that PrintWindow misses.
- **0.7 Hipersign Share (Android app, `android/`):** shares the whole phone screen into the room's existing
  wireless sharing (same code, approval, layouts and Stop as laptops), so it covers Pixel and every other
  Android 8+ phone. The controller serves the app itself: on Android the share page shows "Share my whole
  screen", which opens the app or downloads it. CI tests it in an Android 14 emulator against the real server.
- **0.8 Sell-ready:** window labels (position, size, colour), thick or blinking borders, crop and zoom per
  window (up to 8×) with a default crop per source. Rights per user: which sources and layouts each operator or
  editor may use, enforced by the server for the console, the API, Telnet and RS232. Sign-in with Active
  Directory or another LDAP directory, with directory groups mapped to a role and rights (nested AD groups count).
  Two-step sign-in with any authenticator app (TOTP), optional or required for everyone, with an admin reset.
  Licensing: a signed key per PC (Machine ID from the motherboard), Controller or Room edition, a displays limit,
  permanent or until a date; 30-day full trial, after which the wall shows a small "Unlicensed copy" mark and
  keeps working. Keys are made by Hipersign with `tools/make-licence.py` and Hipersign's private key, which is
  never in this repository.
- **0.8 Monitoring and integration:** hardware health (processor load and temperature, memory, disks, NVIDIA card
  load/temperature/memory/fan, uptime) on the System page, with alert limits that use the existing email/webhook
  alerts. A read-only SNMP v1/v2c agent (status, hardware, sources, screens, active problems) with traps when an
  alert starts or clears; MIB in `console/sdk/HIPERSIGN-WALLPRO-MIB.txt` (enterprise number is a placeholder until
  Hipersign's IANA PEN is assigned). `HEALTH?` command. Published API: `/api/openapi.json` (generated by
  `tools/gen-openapi.py`), a reference page at `/api.html`, and single-file clients for Python, JavaScript and C#
  in `console/sdk/` (served at `/sdk/`).
- **0.8 Any hardware:** each graphics card draws its own monitors (one window, device and swap chain per card,
  set up automatically when a wall spans several cards; `WALLPRO_ONE_SURFACE=1` turns it off). Capture inputs:
  Media Foundation devices (Magewell, AVerMedia, USB), DirectShow-only cards (`dshow:<name>`), and Blackmagic
  DeckLink SDI/HDMI (`decklink:N`, with sound from the signal).
- **0.8 ONVIF cameras:** Sources → Find cameras (WS-Discovery) or by address; sign in, pick a stream profile, add.
  Pan/tilt/zoom cameras get a control screen (hold arrows or arrow keys, zoom, speed, home, presets, save preset),
  `POST /api/sources/{id}/ptz` and Telnet `PTZ <source> LEFT|...|PRESET <name>`. Moves stop by themselves after
  10 s. `tools/onvif-mock.py` is a pretend PTZ camera for tests.
- **0.8 Alarms:** rules started by an HTTP call (`/api/alarm/<name>?key=…[&state=clear]` for fire panels, access
  control, VMS, SCADA), `ALARM <name>` over Telnet/RS232, a source losing or regaining its signal, or any health
  alert. They put a layout on the wall (the previous one returns when cleared), outline sources in blinking red,
  switch screens on, run control commands and send the alert email/webhook/SNMP trap. Acknowledge, clear, clear
  after N seconds, priorities.
- **0.9 Touch panel:** open `http://<controller>:8080/panel` on a tablet or touch screen, then pair it in the console
  (Meeting room → Touch panels → Pair a panel, six-digit code; no password typed on the tablet). Home (room code, QR,
  presenters with Let in / Stop, screens, mute, End meeting, quick lights/blinds), Layout (live picture of the room
  screen, layouts), Camera (hold-to-move pan/tilt/zoom, positions, show on screen), Room (lights, blinds, display,
  climate buttons), Sound. Clock screen after 2 idle minutes; settings behind a PIN. **Room controls** send TCP, UDP,
  serial (RS232), HTTP, Wake-on-LAN or Wall Pro commands, in steps with waits, with a Test button per step.
  A panel acts as an operator limited to the room (its camera, no wall layouts).
- **0.9 Room booking:** Meeting room → Room booking connects the room's calendar: Microsoft 365 / Exchange Online
  (Graph, application permission Calendars.ReadWrite, room mailbox), Google Workspace (service account key, room
  calendar shared with it), a published ICS link (read-only) or Wall Pro's own calendar. Panels show In use / Free
  until, today's meetings, Book now (15/30/60 min, never over the next meeting), Extend, End now and Check in; a panel
  can be set as a **door panel** (big red/green/amber status outside the room). The room gets ready 2 minutes before a
  meeting (screens on, title on the welcome screen), resets when the last meeting ends, and gives the room back (decline
  or delete) when nobody checks in within the chosen minutes. Sharing counts as checking in. Private meetings show only
  the organiser. `tools/calendar-mock.py` pretends to be Microsoft 365, Google and an ICS calendar for tests.
- **0.9 Bring your own meeting (first part):** Meeting room → Bring your own meeting lends the room's camera,
  microphone and speakers to a laptop. The controller keeps `byom-room.html` running in a small off-screen Edge window
  (camera and microphone with echo cancellation; the laptop's meeting sound plays from the same window so the echo
  canceller hears it). The laptop opens `https://<controller>:8443/connect` (Hipersign Room Connect), types the room
  code, sees the room camera and microphone level and can send its sound to the room; one laptop at a time; End
  meeting or Disconnect (console, panel) ends it. **Hipersign Room Connect** (`connect-app/`, Windows app, downloadable
  from the room) adds "Hipersign Room Camera" (Windows 11 virtual camera) for Teams/Zoom/Meet/Webex and sends the
  laptop's meeting sound to the room; the room microphone needs a signed audio driver (next).
- **1.0 LED walls:** Displays → Wall setup → "LED wall through an LED processor or sending card". Give the output
  resolution, the LED area (width, height and position inside each output) and the cabinet size; Wall Pro draws
  each output's part of the wall pixel for pixel in that area and keeps the rest black, and layouts use the LED
  pixels. The built-in **LED cabinets** test pattern outlines and numbers every cabinet (O1 · C2 R3 = output 1,
  column 2, row 3) with red/green corner marks to spot missing, swapped or turned cabinets.
- **1.0 EDID:** Displays → EDID. **Outputs** (NVIDIA professional cards: RTX A/T series such as the T1000, Quadro):
  each output's screen or LED processor, its EDID resolution, **Lock** (keep the EDID even when the screen is off or
  unplugged, so Windows does not drop or rearrange outputs), **Lock all connected outputs**, **Unlock**, **Set…** (force
  an EDID for any resolution, e.g. an LED processor's input size, built with CVT reduced blanking, or from a .bin
  file) and **Save .bin**. **Capture inputs** (Magewell): what each input offers sources, presets 1080p60, 1080p50,
  720p60, 1920×1200, 2560×1440, 4K30, 4K60, any resolution or a .bin file, and **Restore original** (the card's own
  EDID is kept the first time it is changed). Needs Magewell's capture library (LibMWCapture.dll from Magewell's
  capture SDK) on the PC. Done by the **Hipersign Wall Pro helper** Windows service (same program, `--helper`,
  LocalSystem), which the installer adds, because these changes need administrator rights. Telnet: `EDID?`,
  `EDID LOCK`, `EDID UNLOCK`, `EDID INPUT <n> <preset>|RESTORE` (administrator). API: `/api/edid…`.
- **1.0 Videos and live previews:** a video source can loop (default) or play once and stay on its last picture
  (Edit on the Sources page). Restart, pause and play from the source preview on the Wall page, `POST
  /api/sources/{id}/playback {action: restart|pause|play}` or Telnet/RS232 `VIDEO <source> RESTART|PAUSE|PLAY`. The
  Wall page's source list shows a small live picture of each visible source (every 4 s; "Live" switch to turn it
  off), the Sources page shows the same live pictures (click one for a bigger live view), and the preview box shows the chosen source live. Sources that are not on a wall are started for previews
  at most 12 at a time.
- **1.0 Idle screen (signage):** Meeting room → Idle screen. While nobody uses the room, the room screen plays a
  playlist of uploaded pictures and videos (MP4/WebM, without sound), web pages, text slides and the sharing screen,
  with a small "Share to this screen" card (code and QR) in the corner. It starts after N idle minutes within the
  chosen hours and days, stops at once when someone shares, plugs in, connects a laptop or draws, and 15 minutes
  before a booked meeting. During its hours it keeps the screens on. Preview from the console.
- **1.0 Central management (Sites):** any Wall Pro server can be the central console (System → Central management →
  "Use this server as the central console"). Press **Add a controller** on its Sites page for a one-time code (works
  once, for two days); on each controller, System → Central management, type the central console's address and the
  code. Controllers connect out over HTTPS 8443 (works through NAT and firewalls; nothing to open at the sites), pin
  the central console's certificate, and reconnect on their own. The Sites page shows every controller by site with
  its live picture, online state, health, problems, the room's meeting and next booking, and licence days; search,
  site filter and "only those needing attention". Click a controller to open its console, put a layout on its wall,
  turn screens on or off, end the meeting, restart the engine or send any control command, rename it, move it to
  another site, or remove it. **Room use** reports meetings, hours in use, utilisation against working hours
  (9:00–18:00, Monday to Friday), average meeting, screen shares, laptop calls on the room camera and hours booked per
  room for 7, 30, 90 or 365 days, with a CSV download. **Events** lists what happened on every controller (offline,
  online, problems and when they were solved). Problems and offline controllers also raise this server's alerts.
- **0.9 Annotation and whiteboard:** `/draw` (touch panel Draw tab, console "Draw / whiteboard", "Draw on the room
  screen" links on the share and Room Connect pages for anyone with the room code). Pen, highlighter, line, arrow,
  rectangle, ellipse, text, eraser, 8 colours, 3 sizes, undo, clear; over the live room picture or a whiteboard;
  pages; everyone draws at once in their own colour, the host can lock drawing; Save this page (JPEG) or all pages (PDF)
  with a QR code to download (`/saved/...`, kept a day). The engine draws the strokes over the main wall (so the wall,
  snapshots and saved files show them). Optional: the room's own touch screen draws (Meeting room settings).
  End meeting clears the drawing.
- **0.8 Hardware check:** System page → Hardware check (also opened by the installer's last page) rates processor,
  memory, disk, every graphics card, display outputs, hardware video decoding, H.265, network streams, capture
  inputs and temperatures as OK / note / fix, with a plain-language fix and a downloadable report for the customer.
- **0.8 Several walls:** one controller drives several walls, each on its own outputs (Displays page: Add another
  wall, tick its outputs; the main wall takes every output nobody else uses), with its own layouts, live view,
  snapshots and on-wall layout. A wall switcher sits in the top bar. Users and directory groups can be limited
  to chosen walls. Recall, schedules, tours and alarms put a layout on its own wall.
- Layouts with live or preview editing, undo, recall; schedules that run on the controller.
- Users with Administrator, Editor, Operator and API client roles; locked out after 5 wrong passwords.
  VNC and RDP passwords are encrypted with Windows DPAPI.
- Control: HTTP API with an API key, Telnet on port 23 and RS232, all with the same commands (`HELP`),
  including `AUDIO VOLUME`, `AUDIO MUTE`, `AUDIO SOURCE`, `TOUR START`, `DOC NEXT` and `ROOM END`.
- Event log of every change, CSV download, configuration backup and restore.
- Engine supervision: if the engine stops, it restarts within about a second and restores the layout.

- **1.1 wall editor:** select several windows (drag a box on the empty wall, or Shift/Ctrl+click), move them
  together, line them up (left, centre, right, top, middle, bottom), spread them evenly, make them the same size;
  copy, paste and duplicate (also into another layout); redo as well as undo; magnetic guides to other windows,
  display edges and the wall middle when snap is off (hold Alt to place freely); group windows so they move
  together; lock windows so they cannot be moved, resized or removed; mirror a picture left-right or upside down.
  Keyboard: Ctrl+Z/Y, Ctrl+C/V/X/D, Ctrl+A, Ctrl+G (Shift to ungroup), Ctrl+L, Delete, arrows.

- **1.1 web page controls:** for every web page source, from its preview, its window settings, the API
  (`POST /api/sources/{id}/web`) and Telnet (`WEB <source> ...`): refresh, hard refresh (clears the cache),
  back to its own address, back, forward, pause and resume auto-refresh, zoom, scroll (up, down, top, bottom),
  and show another address for now without changing the saved one. The source's status shows the page title,
  the zoom, a paused auto-refresh and when it is showing another address.

- **1.1 organising:** folders (categories) for sources and layouts, with sub-folders (`Lobby/Cameras`), shared
  by everyone; personal favourites (★) shown first and as a filter on the Wall page; move several sources to a
  folder at once; duplicate a source; lock a layout so only administrators can change or delete it (others can
  still put it on the wall); export one layout with its sources, or chosen sources, as a `.wallpro.json` file and
  import it on another controller (existing sources are reused, new ones are added without passwords, the layout is
  scaled to the wall size; video, image and PDF files are not in the file).

- **1.1 security basics** (Users and access → Security): console only over HTTPS for other computers (this PC and
  the wall engine stay on HTTP; switch it on from an https:// page), your own HTTPS certificate (.pfx) instead of the
  built-in one, sign-out after idle minutes and after hours without use, password rules (length, mixed case and
  number, symbol, maximum age) for local accounts, and how many wrong passwords lock a sign-in name and for how long,
  with a list of locked names and Unlock.

- **1.1 schedules and maintenance:** schedules can repeat monthly (days of the month such as 1, 15 and the last
  day, or the 2nd Tuesday / last Friday) or run once on a date, and can restart or shut down the controller or run
  any control command (for example `WEB Dashboard RELOAD`). Maintenance windows (regular, or started by hand for a
  number of minutes, also with Telnet `MAINTENANCE ON 60` / `OFF` / `MAINTENANCE?`) hold health alerts and signal
  alarms; the top bar shows when maintenance is on. Administrators can restart or shut down the controller from the
  console.

- **1.2 signal health:** the engine checks the picture of every source on the wall twice a second (64 brightness
  samples) and reports how long it has not changed and how long it has been black. Alarm rules can start when a
  source's picture freezes or goes black for a number of seconds (and end when it is back), and alert emails,
  webhooks and SNMP traps can report a frozen camera/input or a black picture. Display outputs the controller has
  seen are remembered: one that disappears (cable out, screen dead) shows "Display disconnected" in the top bar and
  on the Displays page, sends an alert, and can start an alarm; "Forget missing displays" accepts a screen taken
  away on purpose.

- **1.2 picture controls per window** (window settings → Picture): brightness, contrast, saturation, hue, colour
  temperature, gamma and sharpness, and a colour key (green screen) with tolerance; "Back to normal" resets them.
  The engine applies them on the graphics card with Direct2D effects (sharpness and the colour key need Windows 10
  or later). Window fields `bright`, `contrast`, `sat`, `hue`, `temp`, `gamma`, `sharp`, `key`, `keyTol`.

- **1.2 messages on the wall:** a message (information, warning or emergency; band at the top, middle or bottom,
  or the whole screen; blinking; until cleared or for some minutes) shown on every display over everything, from
  the Wall page ("Message…"), `POST /api/message`, Telnet `MESSAGE "text" EMERGENCY 10 MIDDLE` / `MESSAGE CLEAR`, or
  an alarm rule (an emergency message while the alarm is on). Text tickers can take their text from an RSS or Atom
  news feed, read every few minutes, or have it set by a control system (`POST /api/sources/{id}/text`, Telnet
  `TEXT <ticker> "text"`).

- **1.2 sound:** live sound meters for every window with sound (Audio page), and per window a level (0–150 %),
  its own speakers, a delay for lip sync with slow screens, and a priority: windows with a priority take turns,
  only the highest one whose source has a picture plays, and the next one takes over when it loses its signal
  (sound failover). The meters come from GStreamer's `level` element in the engine.

- **1.2 QA pass:** every console page and dialog opened as Administrator, Editor and Operator with no script errors;
  every API endpoint called with good, missing and malformed input and each role (malformed input now gets a 400
  with a plain message instead of a 500); backups now include users and restore onto another controller without
  cloning its identity (central management, certificate, outputs, room token); the installer no longer stacks
  duplicate firewall rules on upgrade and can keep the PC and screens awake.

## Not yet

Operator PC agent; wall streaming; soft KVM with the controller's own mouse on the wall; remote software
updates from the central console; Magewell SDK low-latency capture (Windows Media Foundation for now); sound from the Android app; an iPhone app; Google Cast only through a Google TV device on an HDMI input; meeting calendars; audio level meters; smooth video inside web pages
(web pages update as they repaint, which suits dashboards). Backups restored on another PC
need VNC/RDP passwords re-entered (they are encrypted for the original machine).

## Building

Push to `main` and GitHub Actions builds the installer on Windows. Locally on Windows:

```
cmake -S engine -B build/engine -G "Visual Studio 17 2022" -A x64 && cmake --build build/engine --config Release
dotnet publish server/WallPro.Server.csproj -c Release -r win-x64 --self-contained true -o dist/server
```

For development the server also runs on Linux or macOS (`dotnet run --project server`); without an engine
the console still works and shows the engine as offline.

Copyright © Hipersign. All rights reserved. Third-party components: see THIRD-PARTY-NOTICES.md.
