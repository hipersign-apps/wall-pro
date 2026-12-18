; Hipersign Sign Pro Player for Windows (14 Dec 2026). Installs for the signed-in user (no administrator needed), starts
; when that user signs in, and takes the controller's address from the setup file's name, as the controller names it:
; "HipersignSignPlayer-Setup [192.168.20.8 8080].exe" (it can be changed on the setup page).
; Built by CI after: dotnet publish (dist\signplayer\app).
#ifndef AppVersion
  #define AppVersion "0.9.0"
#endif
[Setup]
AppId={{9B1E6D42-7C3A-4F58-A1E2-5D0C8B7F3A61}
AppName=Hipersign Sign Pro Player
AppVersion={#AppVersion}
AppPublisher=Hipersign
DefaultDirName={localappdata}\Programs\Hipersign\Sign Pro Player
DefaultGroupName=Hipersign
DisableProgramGroupPage=yes
DisableDirPage=yes
OutputDir=Output
OutputBaseFilename=HipersignSignPlayer-Setup-{#AppVersion}
SetupIconFile=..\engine\src\wallpro.ico
UninstallDisplayIcon={app}\HipersignSignPlayer.exe
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
MinVersion=10.0.17763
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Files]
Source: "..\dist\signplayer\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Hipersign Sign Pro Player"; Filename: "{app}\HipersignSignPlayer.exe"
Name: "{userstartup}\Hipersign Sign Pro Player"; Filename: "{app}\HipersignSignPlayer.exe"; Tasks: startup

[Tasks]
Name: "startup"; Description: "Start the player when this PC signs in (recommended for a signage screen)"

[Registry]
Root: HKCU; Subkey: "Software\Hipersign\SignPlayer"; ValueType: string; ValueName: "Server"; ValueData: "{code:ServerAddress}"; Flags: uninsdeletekey

[Run]
; 18 Dec 2026: the watchdog: every minute Windows starts the player again if it is not running (it waits 10 minutes
; after someone closes it by hand; the console can turn it off). Runs as the signed-in user, while signed in.
Filename: "schtasks.exe"; Parameters: "/Create /F /SC MINUTE /MO 1 /TN ""Hipersign Sign Pro Player watchdog"" /TR ""\""{app}\HipersignSignPlayer.exe\"" --watchdog"""; Flags: runhidden; Tasks: startup
Filename: "{app}\HipersignSignPlayer.exe"; Description: "Start the player now"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /F /TN ""Hipersign Sign Pro Player watchdog"""; Flags: runhidden; RunOnceId: "DelWatchdog"

[Code]
var AddrPage: TInputQueryWizardPage;

{ "HipersignSignPlayer-Setup [192.168.20.8 8080] (1).exe" -> "192.168.20.8:8080" }
function AddressFromFileName(): String;
var N: String; A, B: Integer;
begin
  Result := '';
  N := ExtractFileName(ExpandConstant('{srcexe}'));
  A := Pos('[', N); B := Pos(']', N);
  if (A > 0) and (B > A + 1) then begin
    Result := Copy(N, A + 1, B - A - 1);
    StringChangeEx(Result, ' ', ':', True);
  end;
end;

procedure InitializeWizard();
begin
  AddrPage := CreateInputQueryPage(wpSelectTasks, 'Hipersign controller', 'Which controller does this screen play from?',
    'The address of the Hipersign controller. It is shown in the console under Sign Pro, Screens, Add screen. It can be changed later on the screen with Ctrl+Shift+S.');
  AddrPage.Add('Controller address (for example 192.168.20.8:8080):', False);
  AddrPage.Values[0] := GetPreviousData('Server', AddressFromFileName());
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'Server', AddrPage.Values[0]);
end;

function ServerAddress(Param: String): String;
begin
  Result := Trim(AddrPage.Values[0]);
end;

function WebView2Installed(): Boolean;
var V: String;
begin
  Result := RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', V) and (V <> '') and (V <> '0.0.0.0');
  if not Result then
    Result := RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', V) and (V <> '') and (V <> '0.0.0.0');
end;

function InitializeSetup(): Boolean;
var Code: Integer;
begin
  Result := True;
  if not WebView2Installed() then
    if MsgBox('This PC does not have the Microsoft WebView2 Runtime, which the player needs (it comes with Windows 11 and Microsoft Edge).' + #13#10#13#10 +
              'Open Microsoft''s download page now? Install it, then run this setup again.', mbConfirmation, MB_YESNO) = IDYES then
    begin
      ShellExec('open', 'https://go.microsoft.com/fwlink/p/?LinkId=2124703', '', '', SW_SHOWNORMAL, ewNoWait, Code);
      Result := False;
    end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  { 18 Dec 2026: tells the player, when it starts again, that its installer closed it (not a crash). }
  ForceDirectories(ExpandConstant('{localappdata}\Hipersign\SignPlayer'));
  SaveStringToFile(ExpandConstant('{localappdata}\Hipersign\SignPlayer\installing.txt'), GetDateTimeString('yyyy-mm-dd hh:nn:ss', '-', ':'), False);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /t /im HipersignSignPlayer.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(600);
  Result := '';
end;

function InitializeUninstall(): Boolean;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /t /im HipersignSignPlayer.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := True;
end;
