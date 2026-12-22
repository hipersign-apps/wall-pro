; Hipersign Wall Pro installer (Inno Setup 6). Built by .github/workflows/build.yml.
; Layout after install:
;   {app}\server\WallPro.Server.exe   control server + web console host, starts at logon
;   {app}\engine\WallEngine.exe       wall renderer, started and watched by the server
;   {app}\console\                    web console files
;   {app}\airplay\uxplay.exe          AirPlay receiver (UxPlay, GPLv3, separate program; source in {app}\airplay\source)
;   C:\ProgramData\Hipersign\WallPro  database, media, logs (kept on uninstall)

; 1.4 white-label: a partner build passes /DAppName= /DShortName= /DPublisher= /DPublisherURL= /DOutName= /DBrandHwb=
; (see the "partner" input of the workflow). Internal names (service, data folder, firewall rules) stay the same, so
; updates and support work the same for every brand.
#ifndef AppName
  ; 12 Dec 2026: the suite (Wall Pro, Meet Pro, Book Pro, Sign Pro); folders, service and AppId unchanged
  #define AppName "Hipersign Pro Suite"
#endif
#ifndef ShortName
  #define ShortName "Wall Pro"
#endif
#ifndef Publisher
  #define Publisher "Hipersign"
#endif
#ifndef PublisherURL
  #define PublisherURL "https://www.hipersign.com"
#endif
#ifndef OutName
  #define OutName "HipersignWallPro-Setup"
#endif
#ifndef AppVersion
  #define AppVersion "0.9.0"
#endif

[Setup]
AppId={{8C6E2B4A-5F0D-4C2E-9B7A-3D1E6F2A9C11}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#PublisherURL}
DefaultDirName={autopf}\{#Publisher}\{#ShortName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputBaseFilename={#OutName}-{#AppVersion}
SetupIconFile=..\engine\src\wallpro.ico
UninstallDisplayIcon={app}\engine\WallEngine.exe
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
MinVersion=10.0.17763
CloseApplications=no
; 12 Dec 2026: what the PC needs, including the private AI and the vision AI (phase 2), shown before installing.
InfoBeforeFile=requirements.txt

[Tasks]
Name: desktopicon; Description: "Put a shortcut to the web console on the desktop"
Name: power; Description: "Keep this PC and its screens awake (no sleep, no screen switch-off, no hibernation) - recommended for a video wall controller"
Name: miracast; Description: "Set up Miracast for meeting rooms: add Windows' Wireless Display feature (needs internet and a Wi-Fi card; can take several minutes) and let phones project without a pop-up on this PC"; Flags: unchecked

[Dirs]
; The server runs as the signed-in user, so it needs write access to its data folder.
Name: "{commonappdata}\Hipersign\WallPro"; Permissions: users-modify

[Files]
#ifdef BrandHwb
; The partner's signed branding package (used while the licence is for that partner, or during the trial).
Source: "{#BrandHwb}"; DestDir: "{commonappdata}\Hipersign\WallPro"; DestName: "brand.hwb"; Flags: ignoreversion
#endif
Source: "..\dist\server\*"; DestDir: "{app}\server"; Flags: recursesubdirs ignoreversion
Source: "..\dist\engine\*"; DestDir: "{app}\engine"; Flags: ignoreversion
; 22 Dec 2026: the engine's own copy of the Microsoft C++ runtime for the GStreamer plugins (see engine/src/gst.cpp)
Source: "..\dist\engine\crt\*"; DestDir: "{app}\engine\crt"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\console\*"; DestDir: "{app}\console"; Flags: recursesubdirs ignoreversion
Source: "..\dist\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
; 1.4: list of installed files with their checksums (System > Updates > Check installation), signed by Hipersign.
Source: "..\dist\manifest.json"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\manifest.sig"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
#ifdef WithShareApp
Source: "..\dist\android\HipersignShare.apk"; DestDir: "{app}\android"; Flags: ignoreversion
#endif
; 1.9: RoomBook Panel, served to door panels at /app/roombook-panel.apk (its version beside it for the app's own updates).
Source: "..\dist\android\HipersignRoomBook.apk"; DestDir: "{app}\android"; Flags: ignoreversion skipifsourcedoesntexist
; 12 Dec 2026: the Sign Pro player for Android, served to screens at /app/sign-player.apk.
Source: "..\dist\android\HipersignSignPlayer.apk"; DestDir: "{app}\android"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\android\HipersignRoomBook.json"; DestDir: "{app}\android"; Flags: ignoreversion skipifsourcedoesntexist
#ifdef WithRoomConnect
; 0.9: laptops download Hipersign Room Connect from the room itself (/app/room-connect.exe, linked from /connect).
Source: "..\dist\connect-setup\HipersignRoomConnect-Setup.exe"; DestDir: "{app}\connect"; Flags: ignoreversion
#endif
; 14 Dec 2026: the Sign Pro player for Windows PCs, served to screens at /app/sign-player.exe.
Source: "..\dist\signplayer-setup\HipersignSignPlayer-Setup.exe"; DestDir: "{app}\connect"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\signplayer-setup\HipersignSignPlayer-linux.deb"; DestDir: "{app}\connect"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\signplayer-setup\HipersignSignPlayer-brightsign.zip"; DestDir: "{app}\connect"; Flags: ignoreversion skipifsourcedoesntexist
; 1.4: the Operator app for operator PCs, downloaded from the controller (/app/operator.exe)
Source: "..\dist\operator\HipersignOperator.exe"; DestDir: "{app}\operator"; Flags: ignoreversion skipifsourcedoesntexist
; 1.5 operator node: the screen sender the Operator app fetches from the controller (LGPL FFmpeg build)
Source: "..\dist\operator\ffmpeg.exe"; DestDir: "{app}\operator"; Flags: ignoreversion skipifsourcedoesntexist
; 1.5: the Display Node setup that display PCs download from the controller (/app/display-node-setup.exe)
Source: "..\dist\node\HipersignDisplayNode-Setup.exe"; DestDir: "{app}\node"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\node\HipersignDisplayNode.apk"; DestDir: "{app}\node"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\dist\operator\FFMPEG-LICENSE.txt"; DestDir: "{app}\operator"; Flags: ignoreversion skipifsourcedoesntexist
#ifdef WithAirPlay
Source: "..\dist\airplay\*"; DestDir: "{app}\airplay"; Flags: recursesubdirs ignoreversion
#endif
#ifdef WithGStreamer
; Kept in {app}\node: display nodes copy it from the controller when they are installed (1.5).
Source: "..\deps\gstreamer-runtime.msi"; DestDir: "{app}\node"; Flags: ignoreversion
#endif
Source: "..\deps\MicrosoftEdgeWebview2Setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall skipifsourcedoesntexist
Source: "..\deps\vc_redist.x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall skipifsourcedoesntexist

[Icons]
Name: "{group}\{#AppName} console"; Filename: "http://localhost:8080/"; IconFilename: "{app}\engine\WallEngine.exe"
Name: "{group}\Start {#ShortName}"; Filename: "{app}\server\WallPro.Server.exe"; WorkingDir: "{app}\server"
; 22 Dec 2026: the diagnose file without the control server (for a V-Server whose server does not start)
Name: "{group}\Hipersign Support Pack"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\server\support\support-pack.ps1"""; WorkingDir: "{app}\server\support"; IconFilename: "{sys}\shell32.dll"; IconIndex: 23
Name: "{group}\Uninstall {#ShortName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#ShortName} console"; Filename: "http://localhost:8080/"; IconFilename: "{app}\engine\WallEngine.exe"; Tasks: desktopicon

[Registry]
; Start the control server at every logon. Video walls usually auto-login a dedicated Windows user.
; Miracast: no "allow this device?" pop-up on the controller (nobody is there to click it) and no PIN.
Root: HKLM; Subkey: "SOFTWARE\Microsoft\MiracastReceiver"; ValueType: dword; ValueName: "ConsentToast"; ValueData: 0; Tasks: miracast
Root: HKLM; Subkey: "SOFTWARE\Microsoft\MiracastReceiver"; ValueType: dword; ValueName: "Primary Authorization Method"; ValueData: 1; Tasks: miracast
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HipersignWallPro"; ValueData: """{app}\server\WallPro.Server.exe"""; Flags: uninsdeletevalue

[Run]
; 1.0 helper service (LocalSystem): EDID locking on NVIDIA outputs and EDIDs on Magewell inputs need administrator rights.
Filename: "{sys}\sc.exe"; Parameters: "create HipersignWallProHelper binPath= ""\""{app}\server\WallPro.Server.exe\"" --helper"" start= auto DisplayName= ""Hipersign Wall Pro helper"""; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "config HipersignWallProHelper binPath= ""\""{app}\server\WallPro.Server.exe\"" --helper"" start= auto"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "description HipersignWallProHelper ""Hipersign Wall Pro: sets and locks EDIDs on graphics outputs and capture inputs."""; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "failure HipersignWallProHelper reset= 3600 actions= restart/5000/restart/5000/restart/10000"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "sdset HipersignWallProHelper D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRRCWDWO;;;BA)(A;;CCLCSWRPLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)S:(AU;FA;CCDCLCSWRPWPDTLOCRRCWDWO;;;WD)"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "start HipersignWallProHelper"; Flags: runhidden waituntilterminated
#ifdef WithGStreamer
Filename: "msiexec.exe"; Parameters: "/i ""{app}\node\gstreamer-runtime.msi"" /passive /norestart ADDLOCAL=ALL"; StatusMsg: "Installing the GStreamer video runtime..."; Check: NeedGStreamer; Flags: waituntilterminated
#endif
; 22 Dec 2026: GStreamer's plugins need the Microsoft C++ runtime 14.40 or newer (the V-Server had 14.26 and crashed)
Filename: "{tmp}\vc_redist.x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "Installing the Microsoft Visual C++ runtime..."; Check: NeedVCRedist; Flags: waituntilterminated
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "Installing the Microsoft Edge WebView2 runtime for web page sources..."; Check: NeedWebView2; Flags: waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro console"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro console"" dir=in action=allow protocol=TCP localport=8080"; Flags: runhidden; StatusMsg: "Opening firewall ports..."
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro sharing"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro sharing"" dir=in action=allow protocol=TCP localport=8443"; Flags: runhidden; StatusMsg: "Opening firewall ports..."
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro remote consoles"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro remote consoles"" dir=in action=allow protocol=TCP localport=8090"; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro Telnet"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro Telnet"" dir=in action=allow protocol=TCP localport=23"; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro SNMP"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro SNMP"" dir=in action=allow protocol=UDP localport=161"; Flags: runhidden
; 1.5 operator node: operator PCs send their screens here (SRT over UDP).
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro operator screens"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro operator screens"" dir=in action=allow protocol=UDP localport=9100-9163"; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro display nodes"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro display nodes"" dir=in action=allow protocol=UDP localport=9200-9263"; Flags: runhidden
#ifdef WithAirPlay
; AirPlay: iPhones find the room by mDNS (UDP 5353) and connect on fixed ports (uxplay -p).
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro AirPlay"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Hipersign Wall Pro AirPlay"" dir=in action=allow program=""{app}\airplay\uxplay.exe"" enable=yes"; Flags: runhidden
#endif
Filename: "{sys}\powercfg.exe"; Parameters: "/change standby-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\powercfg.exe"; Parameters: "/change monitor-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\powercfg.exe"; Parameters: "/change hibernate-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\powercfg.exe"; Parameters: "/hibernate off"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\dism.exe"; Parameters: "/Online /Add-Capability /CapabilityName:App.WirelessDisplay.Connect~~~~0.0.1.0 /NoRestart"; StatusMsg: "Adding Windows' Wireless Display feature for Miracast (this can take several minutes)..."; Flags: runhidden waituntilterminated; Tasks: miracast
Filename: "{app}\server\WallPro.Server.exe"; WorkingDir: "{app}\server"; Description: "Start Wall Pro now"; Flags: nowait postinstall runasoriginaluser
Filename: "http://localhost:8080/#hwcheck"; Description: "Open the web console and check this PC's hardware"; Flags: shellexec nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C echo stop> ""{commonappdata}\Hipersign\WallPro\keeper.stop"""; Flags: runhidden; RunOnceId: "StopKeeper"
Filename: "{sys}\sc.exe"; Parameters: "stop HipersignWallProHelper"; Flags: runhidden waituntilterminated; RunOnceId: "StopHelper"
Filename: "{sys}\sc.exe"; Parameters: "delete HipersignWallProHelper"; Flags: runhidden waituntilterminated; RunOnceId: "DeleteHelper"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM WallPro.Server.exe"; Flags: runhidden; RunOnceId: "KillServer"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM WallEngine.exe"; Flags: runhidden; RunOnceId: "KillEngine"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM WallRdp.exe"; Flags: runhidden; RunOnceId: "KillRdp"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM uxplay.exe"; Flags: runhidden; RunOnceId: "KillAirPlay"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro AirPlay"""; Flags: runhidden; RunOnceId: "FwAirPlay"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro console"""; Flags: runhidden; RunOnceId: "FwConsole"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro sharing"""; Flags: runhidden; RunOnceId: "FwSharing"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro Telnet"""; Flags: runhidden; RunOnceId: "FwTelnet"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro remote consoles"""; Flags: runhidden; RunOnceId: "FwRemote"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro SNMP"""; Flags: runhidden; RunOnceId: "FwSnmp"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro operator screens"""; Flags: runhidden; RunOnceId: "FwSenders"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro display nodes"""; Flags: runhidden; RunOnceId: "FwNodes"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Hipersign Wall Pro control server"""; Flags: runhidden; RunOnceId: "FwServer"

[Code]
function NeedGStreamer: Boolean;
begin
  Result := (not FileExists(ExpandConstant('{commonpf64}\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll')))
        and (not FileExists('C:\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll'));
end;

function NeedVCRedist: Boolean;
var Major, Minor: Cardinal;
begin
  Result := FileExists(ExpandConstant('{tmp}\vc_redist.x64.exe'));
  if Result and RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Major', Major)
     and RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Minor', Minor)
     and ((Major > 14) or ((Major = 14) and (Minor >= 40))) then Result := False;
end;

function NeedWebView2: Boolean;
var V: String;
begin
  Result := FileExists(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'));
  if Result and RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', V)
     and (V <> '') and (V <> '0.0.0.0') then Result := False;
end;

procedure StopWallPro;
var R, I: Integer;
begin
  // 1.4: the keeper restarts the server when it stops; ask it to stop first.
  ForceDirectories(ExpandConstant('{commonappdata}\Hipersign\WallPro'));
  SaveStringToFile(ExpandConstant('{commonappdata}\Hipersign\WallPro\keeper.stop'), 'stop', False);
  // The server restarts the engine and helpers when they stop, so stop the server first, then the rest; twice,
  // because a helper may have been restarted in between.
  // The helper service runs the server program too; stop it so its file can be replaced.
  Exec(ExpandConstant('{sys}\sc.exe'), 'stop HipersignWallProHelper', '', SW_HIDE, ewWaitUntilTerminated, R);
  Sleep(1500);
  for I := 1 to 2 do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM WallPro.Server.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM WallEngine.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM WallRdp.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM uxplay.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM RoomConnect.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Sleep(800);
  end;
end;

// Runs on the "Preparing to install" page, before any file is copied.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopWallPro;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var R: Integer;
begin
  if CurStep = ssInstall then
  begin
    // Stop a running copy so its files can be replaced during an upgrade.
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WallPro.Server.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WallEngine.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WallRdp.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM uxplay.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
  end;
end;
