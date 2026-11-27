# Hipersign Room Connect (laptop app)

Lets Teams, Zoom, Meet or Webex on a Windows laptop use a Wall Pro meeting room's camera and speakers
(the room microphone follows with a signed audio driver).

- `RoomConnect/` — C# WinForms + WebView2 app. Hosts the room's `https://<room>:8443/connect?app=1` page, trusts the
  room's self-signed certificate for the typed address (pinned on first use), creates the session virtual camera via
  `HipersignRoomCamera.dll`, copies room camera frames from the page (shared buffer, I420/NV12/RGBA) into the camera's
  shared section as NV12 only while a meeting app has the camera open, and sends the laptop's sound (WASAPI loopback,
  20 ms float chunks) to the page, which plays it into the call to the room. Optionally mutes the laptop speakers.
- `vcam/` — C++ Media Foundation media source for `MFCreateVirtualCamera` (Windows 11): NV12 1920x1080 / 1280x720 /
  640x360 at 30 fps from the shared section `Global\HipersignRoomCamera` (see `shared.h`), a dark slate when there is
  no picture. `regsvr32` registers it (the installer does). Builds with MSVC (CMake) or MinGW (`mfcompat.h`).
- `RoomConnect.iss` — Inno Setup installer (admin; registers the camera). CI builds it and the Wall Pro installer
  ships it, so laptops can download it from the room at `/app/room-connect.exe` (linked from `/connect`).
