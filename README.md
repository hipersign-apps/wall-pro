# Hipersign Wall Pro

Video wall controller software for Hipersign V-Server controllers (HS-VSU UHD and HS-VSF FHD), replacing the
white-labelled 4thewall Designer. Version 0.1 is the first working core: control server, web console and wall
engine, built into one Windows installer by GitHub Actions.

## How it fits together

| Part | Folder | What it does |
| --- | --- | --- |
| Control server | `server/` (.NET 8) | REST API, web console host, users and roles, sources, layouts, schedules, event log, Telnet and RS232 control, starts and watches the engine. Data in one SQLite file. |
| Wall engine | `engine/` (C++17, Direct3D 11 / Direct2D) | Draws the layout across all monitors, plays sources, reports status, sends live preview images. Restarted automatically if it ever stops. |
| Web console | `console/` (HTML/JS) | The operator and admin interface, served by the control server on port 8080. |
| Installer | `installer/` (Inno Setup) | Installs everything, the GStreamer video runtime, firewall rules and start at logon. |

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

## What works in 0.1

- Sources: HDMI capture inputs (Magewell, detected automatically), RTSP/RTMP/HLS/UDP/SRT streams with a
  backup address and automatic reconnect, video files and images (upload in the console), test patterns.
- Wall: any grid up to 8×8 displays, windows with move, resize, snap, crop, layers, captions and borders.
- Layouts with live or preview editing, undo, recall; schedules that run on the controller.
- Users with Administrator, Editor, Operator and API client roles; locked out after 5 wrong passwords.
- Control: HTTP API with an API key, Telnet on port 23 and RS232, all with the same commands (`HELP`).
- Event log of every change, CSV download, configuration backup and restore.
- Engine supervision: if the engine stops, it restarts within about a second and restores the layout.

## Not in 0.1 yet

Web pages, VNC and RDP sources (0.2); audio routing and mixing; operator PC agent; wall streaming and
soft KVM; multi-controller central manager; Magewell SDK low-latency capture (0.1 uses Windows Media
Foundation); bezel compensation; HTTPS.

## Building

Push to `main` and GitHub Actions builds the installer on Windows. Locally on Windows:

```
cmake -S engine -B build/engine -G "Visual Studio 17 2022" -A x64 && cmake --build build/engine --config Release
dotnet publish server/WallPro.Server.csproj -c Release -r win-x64 --self-contained true -o dist/server
```

For development the server also runs on Linux or macOS (`dotnet run --project server`); without an engine
the console still works and shows the engine as offline.

Copyright © Hipersign. All rights reserved. Third-party components: see THIRD-PARTY-NOTICES.md.
