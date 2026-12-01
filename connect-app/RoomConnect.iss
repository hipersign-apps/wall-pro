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
; A running Room Connect (it stays in the tray) holds its files: close it first, or setup stops with "DeleteFile failed; code 5".
CloseApplications=force
RestartApplications=no

[Files]
Source: "..\dist\connect\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
; regserver registers the camera's media source for Windows' Frame Server (HKLM CLSID). Only on Windows 11: the camera
; uses Windows 11's virtual camera, so on Windows 10 the DLL cannot load and registering it stopped the whole setup.
; noregerror: a failed registration never stops the install (the app and meeting sound still work).
Source: "..\dist\connect\HipersignRoomCamera.dll"; DestDir: "{app}"; Flags: ignoreversion regserver 64bit noregerror; Check: IsWin11
Source: "..\dist\connect\HipersignRoomCamera.dll"; DestDir: "{app}"; Flags: ignoreversion 64bit; Check: not IsWin11

[Icons]
Name: "{group}\Hipersign Room Connect"; Filename: "{app}\HipersignRoomConnect.exe"
Name: "{autodesktop}\Hipersign Room Connect"; Filename: "{app}\HipersignRoomConnect.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"

[Run]
Filename: "{app}\HipersignRoomConnect.exe"; Description: "Start Hipersign Room Connect"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /t /im HipersignRoomConnect.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
  Result := '';
end;

function InitializeUninstall(): Boolean;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /t /im HipersignRoomConnect.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := True;
end;

function IsWin11(): Boolean;
var V: TWindowsVersion;
begin
  GetWindowsVersionEx(V);
  Result := V.Build >= 22000;
end;

function InitializeSetup(): Boolean;
var V: TWindowsVersion;
begin
  Result := True;
  GetWindowsVersionEx(V);
  if V.Build < 22000 then
    MsgBox('Windows 10 detected. The app installs and sends your meeting sound to the room, but the room camera ' +
           '("Hipersign Room Camera") needs Windows 11.', mbInformation, MB_OK);
end;
