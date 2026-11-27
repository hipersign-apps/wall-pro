; Hipersign Room Connect: installs the laptop app and registers the "Hipersign Room Camera" virtual camera.
; Built by CI after: dotnet publish (dist\connect\app) and the camera DLL (dist\connect\HipersignRoomCamera.dll).
#ifndef AppVersion
  #define AppVersion "0.9.0"
#endif
[Setup]
AppId={{6C3F2B7E-2A55-4E0B-9B8C-1D1D2A0C9E31}
AppName=Hipersign Room Connect
AppVersion={#AppVersion}
AppPublisher=Hipersign
DefaultDirName={autopf}\Hipersign\Room Connect
DefaultGroupName=Hipersign
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=HipersignRoomConnect-Setup-{#AppVersion}
SetupIconFile=..\engine\src\wallpro.ico
UninstallDisplayIcon={app}\HipersignRoomConnect.exe
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
MinVersion=10.0.19041
WizardStyle=modern

[Files]
Source: "..\dist\connect\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
; regserver registers the camera's media source for Windows' Frame Server (HKLM CLSID).
Source: "..\dist\connect\HipersignRoomCamera.dll"; DestDir: "{app}"; Flags: ignoreversion regserver 64bit

[Icons]
Name: "{group}\Hipersign Room Connect"; Filename: "{app}\HipersignRoomConnect.exe"
Name: "{autodesktop}\Hipersign Room Connect"; Filename: "{app}\HipersignRoomConnect.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"

[Run]
Filename: "{app}\HipersignRoomConnect.exe"; Description: "Start Hipersign Room Connect"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
function InitializeSetup(): Boolean;
var V: TWindowsVersion;
begin
  Result := True;
  GetWindowsVersionEx(V);
  if V.Build < 22000 then
    MsgBox('Windows 10 detected. The app installs and sends your meeting sound to the room, but the room camera ' +
           '("Hipersign Room Camera") needs Windows 11.', mbInformation, MB_OK);
end;
