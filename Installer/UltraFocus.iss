#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define HostKey "NativeMessagingHosts\app.ultrafocus.bridge"
[Setup]
AppName=UltraFocus
AppVersion={#Version}
AppPublisher=UltraFocus
AppPublisherURL=https://github.com/MingyangWang-Tom/UltraFocus
AppUpdatesURL=https://github.com/MingyangWang-Tom/UltraFocus/releases
VersionInfoVersion={#Version}.0
VersionInfoDescription=UltraFocus Setup
SetupIconFile=..\Desktop\UltraFocus.ico
UninstallDisplayIcon={app}\UltraFocus.exe
WizardStyle=modern dynamic
WizardImageFile=Welcome.png
WizardSmallImageFile=..\Extension\icon-128.png
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
DisableWelcomePage=no
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
UsePreviousTasks=no
CloseApplications=no
RestartApplications=no
SetupMutex=Local\UltraFocus.Install
Compression=lzma2/fast
SolidCompression=yes
SignTool=ultrafocus
SignedUninstaller=yes
#ifdef SmokeRoot
AppId=UltraFocusSmoke
DefaultDirName={#SmokeRoot}
CreateUninstallRegKey=no
#else
AppId=UltraFocus.Desktop
DefaultDirName={localappdata}\Programs\UltraFocus
AppMutex=Local\UltraFocus.Tray
#endif

[Messages]
#ifdef TestBuild
WelcomeLabel1=UltraFocus {#Version} - Testing channel
WelcomeLabel2=Windows cannot verify the publisher of this test build. Continue only if you trust the source and have checked the download.%n%nUltraFocus can notify you of new test and stable releases. You choose what to download and install manually.
#else
WelcomeLabel1=Welcome to UltraFocus
WelcomeLabel2=Install UltraFocus {#Version} for your Windows account. The .NET runtime is included. Your profiles and schedules are kept during upgrades.%n%nFor website filtering, connect Chrome or Edge from Settings after setup.
#endif
SetupAppRunningError=Finish your focus session and choose Quit from the UltraFocus tray menu, then try again.
UninstallAppRunningError=Finish your focus session and choose Quit from the UltraFocus tray menu before uninstalling.

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#Bridge}\UltraFocus.Bridge.exe"; DestDir: "{app}"; DestName: "UltraFocus.Bridge-{#Version}.exe"; Flags: ignoreversion

#ifndef SmokeRoot
[Tasks]
Name: "desktop"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "startup"; Description: "Start UltraFocus in the tray when I sign in"

[Icons]
Name: "{userprograms}\UltraFocus"; Filename: "{app}\UltraFocus.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\UltraFocus"; Filename: "{app}\UltraFocus.exe"; WorkingDir: "{app}"; Tasks: desktop

[Registry]
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "UltraFocus"; ValueData: """{app}\UltraFocus.exe"" --tray"; Tasks: startup
Root: HKCU; Subkey: "{#RunKey}"; ValueName: "UltraFocus"; Flags: deletevalue; Tasks: not startup
Root: HKCU; Subkey: "Software\Google\Chrome\{#HostKey}"; ValueType: string; ValueData: "{app}\bridge.json"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Edge\{#HostKey}"; ValueType: string; ValueData: "{app}\bridge.json"; Flags: uninsdeletekey

[Run]
Filename: "{app}\UltraFocus.exe"; WorkingDir: "{app}"; Description: "Launch UltraFocus"; Flags: postinstall nowait skipifsilent
#endif

[Code]
function LegacyInstall: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\Uninstall.ps1')) and
    FileExists(ExpandConstant('{app}\UltraFocus.Bridge.exe'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then exit;
  // Keep the old uninstall path intact until the new payload has installed.
  if LegacyInstall then begin
    DeleteFile(ExpandConstant('{app}\Install.ps1'));
    DeleteFile(ExpandConstant('{app}\Policy.ps1'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Engine.exe'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Engine.dll'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Engine.deps.json'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Engine.runtimeconfig.json'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Bridge.exe'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Bridge.dll'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Bridge.deps.json'));
    DeleteFile(ExpandConstant('{app}\UltraFocus.Bridge.runtimeconfig.json'));
    DeleteFile(ExpandConstant('{app}\Uninstall.ps1'));
  end;
#ifndef SmokeRoot
  if not WizardIsTaskSelected('desktop') and (GetPreviousData('CreatedDesktop', '0') = '1') then
    DeleteFile(ExpandConstant('{userdesktop}\UltraFocus.lnk'));
#endif
end;

#ifndef SmokeRoot
procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  if WizardIsTaskSelected('desktop') then SetPreviousData(PreviousDataKey, 'CreatedDesktop', '1')
  else SetPreviousData(PreviousDataKey, 'CreatedDesktop', '0');
end;

function InitializeSetup: Boolean;
var
  Attempt: Integer;
  InstalledVersion, SetupVersion: Int64;
begin
  Result := False;
  if IsAdmin then begin
    SuppressibleMsgBox('Run this installer normally under your own account, without administrator elevation.', mbError, MB_OK, IDOK);
    exit;
  end;
  if RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\UltraFocus') or
     FileExists(ExpandConstant('{commonpf64}\UltraFocus\owner.sid')) then begin
    SuppressibleMsgBox('The UltraFocus service installation requires manual updates. Remove it before switching to the standard version. Profiles are stored separately.', mbError, MB_OK, IDOK);
    exit;
  end;
  if not StrToVersion('{#Version}.0', SetupVersion) then exit;
  if GetPackedVersion(ExpandConstant('{localappdata}\Programs\UltraFocus\UltraFocus.exe'), InstalledVersion) then
    if ComparePackedVersion(InstalledVersion, SetupVersion) > 0 then begin
      SuppressibleMsgBox('A newer version of UltraFocus is already installed.', mbError, MB_OK, IDOK);
      exit;
    end;
  // The running app hands off to setup and releases its mutex on shutdown.
  for Attempt := 1 to 50 do begin
    if not CheckForMutexes('Local\UltraFocus.Tray') then break;
    Sleep(100);
  end;
  Result := True;
end;

procedure InitializeWizard;
begin
  if FileExists(ExpandConstant('{localappdata}\Programs\UltraFocus\UltraFocus.exe')) then begin
    if not RegValueExists(HKCU, '{#RunKey}', 'UltraFocus') then WizardSelectTasks('!startup');
    if FileExists(ExpandConstant('{userdesktop}\UltraFocus.lnk')) then WizardSelectTasks('desktop');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if (CurUninstallStep = usUninstall) and RegQueryStringValue(HKCU, '{#RunKey}', 'UltraFocus', Value)
     and (CompareText(Value, ExpandConstant('"{app}\UltraFocus.exe" --tray')) = 0) then
    RegDeleteValue(HKCU, '{#RunKey}', 'UltraFocus');
end;
#endif
