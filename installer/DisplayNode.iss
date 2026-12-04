; Hipersign Display Node installer (Inno Setup 6). Built by .github/workflows/build.yml.
; For the small PC at a display fed over the network by a Wall Pro controller (1.5).
;   {app}\HipersignDisplayNode.exe   pairs with the controller and shows this display; starts at logon
;   {app}\engine\WallEngine.exe      the player (the same engine as the controller; hardware video decoding)
; The node's id, key and controller address are kept per user in %LOCALAPPDATA%\Hipersign\DisplayNode.
#ifndef AppName
  #define AppName "Hipersign Display Node"
#endif
#ifndef Publisher
  #define Publisher "Hipersign"
#endif
#ifndef OutName
  #define OutName "HipersignDisplayNode-Setup"
#endif
#ifndef AppVersion
  #define AppVersion "0.9.0"
#endif

[Setup]
AppId={{3F7A1C52-8D4E-4B9A-A6E1-5C2D9B7F4E83}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
DefaultDirName={autopf}\{#Publisher}\Display Node
DisableProgramGroupPage=yes
OutputBaseFilename={#OutName}
#ifdef OutDir
OutputDir={#OutDir}
#endif
SetupIconFile=..\engine\src\wallpro.ico
UninstallDisplayIcon={app}\HipersignDisplayNode.exe
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
MinVersion=10.0.17763
CloseApplications=no

[Tasks]
Name: power; Description: "Keep this PC and its screen awake (no sleep, no screen switch-off) - recommended for a display"

[Files]
Source: "..\dist\node\HipersignDisplayNode.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\engine\*"; DestDir: "{app}\engine"; Flags: ignoreversion recursesubdirs
#ifdef WithGStreamer
Source: "..\deps\gstreamer-runtime.msi"; DestDir: "{tmp}"; Flags: deleteafterinstall
#endif

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\HipersignDisplayNode.exe"

[Registry]
; Starts for whoever signs in (set the node PC to sign in automatically).
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HipersignDisplayNode"; ValueData: """{app}\HipersignDisplayNode.exe"""; Flags: uninsdeletevalue

[Run]
; With /DWithGStreamer the runtime is inside this setup (for USB installs); otherwise it is downloaded from the
; controller (its /app/gstreamer-runtime.msi) when this PC does not have it yet.
Filename: "msiexec.exe"; Parameters: "/i ""{tmp}\gstreamer-runtime.msi"" /passive /norestart ADDLOCAL=ALL"; StatusMsg: "Installing the GStreamer video runtime..."; Check: HaveGstMsi; Flags: waituntilterminated
Filename: "{sys}\powercfg.exe"; Parameters: "/change standby-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\powercfg.exe"; Parameters: "/change monitor-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{sys}\powercfg.exe"; Parameters: "/change hibernate-timeout-ac 0"; Flags: runhidden waituntilterminated; Tasks: power
Filename: "{app}\HipersignDisplayNode.exe"; Parameters: "{code:CtlArgs}"; Description: "Start the Display Node now"; Flags: nowait postinstall runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM HipersignDisplayNode.exe"; Flags: runhidden; RunOnceId: "KillNode"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM WallEngine.exe"; Flags: runhidden; RunOnceId: "KillNodeEngine"

[Code]
var CtlPage: TInputQueryWizardPage;
    DlPage: TDownloadWizardPage;

function NeedGStreamer: Boolean;
begin
  Result := (not FileExists(ExpandConstant('{commonpf64}\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll')))
        and (not FileExists('C:\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll'));
end;

function HaveGstMsi: Boolean;
begin
  Result := NeedGStreamer and FileExists(ExpandConstant('{tmp}\gstreamer-runtime.msi'));
end;

// "192.168.1.20" -> "http://192.168.1.20:8080"
function CtlBase: String;
var S, Rest: String; P: Integer;
begin
  S := Trim(CtlPage.Values[0]);
  while (Length(S) > 0) and (S[Length(S)] = '/') do Delete(S, Length(S), 1);
  if Pos('://', S) = 0 then S := 'http://' + S;
  P := Pos('://', S); Rest := Copy(S, P + 3, Length(S));
  if Pos(':', Rest) = 0 then S := S + ':8080';
  Result := S;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
#ifndef WithGStreamer
  if (CurPageID = wpReady) and NeedGStreamer then
  begin
    if Trim(CtlPage.Values[0]) = '' then
    begin
      MsgBox('This PC needs the GStreamer video runtime. Go back and type the controller''s address so it can be copied from there, or use the full Display Node setup.', mbError, MB_OK);
      Result := False; exit;
    end;
    DlPage.Clear;
    DlPage.Add(CtlBase + '/app/gstreamer-runtime.msi', 'gstreamer-runtime.msi', '');
    DlPage.Show;
    try
      try
        DlPage.Download;
      except
        MsgBox('The video runtime could not be copied from ' + CtlBase + ': ' + GetExceptionMessage + #13#10#13#10 + 'Check the address and that the controller is running, or use the full Display Node setup.', mbError, MB_OK);
        Result := False;
      end;
    finally
      DlPage.Hide;
    end;
  end;
#endif
end;

procedure InitializeWizard;
begin
  DlPage := CreateDownloadPage('Video runtime', 'Copying the GStreamer video runtime from the controller…', nil);
  CtlPage := CreateInputQueryPage(wpSelectTasks, 'Wall Pro controller', 'Which controller feeds this display?',
    'Type the address of the Wall Pro controller (for example 192.168.1.20, or 192.168.1.20:8080 if its console uses another port). ' +
    'You can leave it empty and type it on the display later (F2).');
  CtlPage.Add('Controller address:', False);
  CtlPage.Values[0] := ExpandConstant('{param:controller|}');
end;

function CtlArgs(Param: String): String;
begin
  Result := '';
  if Trim(CtlPage.Values[0]) <> '' then Result := '--controller "' + Trim(CtlPage.Values[0]) + '"';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Also kept for the app's first start under any user (it reads this when it has no address of its own).
  if (CurStep = ssPostInstall) and (Trim(CtlPage.Values[0]) <> '') then
  begin
    ForceDirectories(ExpandConstant('{commonappdata}\Hipersign\DisplayNode'));
    SaveStringToFile(ExpandConstant('{commonappdata}\Hipersign\DisplayNode\controller.txt'), Trim(CtlPage.Values[0]), False);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var R: Integer;
begin
  // The app and its engine are running when updating: stop them so their files can be replaced.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM HipersignDisplayNode.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WallEngine.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
  Result := '';
end;
