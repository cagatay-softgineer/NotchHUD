; Inno Setup script for NotchHUD. Built by build-release.ps1:
;   ISCC.exe /DMyVersion=1.2.0 /DSourceDir=<self-contained publish folder> /DOutputDir=<dist> installer\NotchHUD.iss

#ifndef MyVersion
  #define MyVersion "0.0.0"
#endif
#ifndef SourceDir
  #error SourceDir must point at the self-contained publish folder
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{6B0F3E7A-2C4D-4E7B-9A51-3D2F8C1E9B40}
AppName=NotchHUD
AppVersion={#MyVersion}
AppVerName=NotchHUD {#MyVersion}
AppPublisher=cagatay-softgineer
AppPublisherURL=https://github.com/cagatay-softgineer/NotchHUD
AppSupportURL=https://github.com/cagatay-softgineer/NotchHUD/issues
AppUpdatesURL=https://github.com/cagatay-softgineer/NotchHUD/releases
DefaultDirName={autopf}\NotchHUD
DefaultGroupName=NotchHUD
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDir}
OutputBaseFilename=NotchHUD-{#MyVersion}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\assets\NotchHUD.ico
UninstallDisplayIcon={app}\NotchHUD.exe
UninstallDisplayName=NotchHUD
VersionInfoVersion={#MyVersion}
CloseApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "Start NotchHUD when I sign in"; GroupDescription: "Startup:"
Name: "pawnio"; Description: "Install the PawnIO sensor driver (needed for CPU temperature)"; GroupDescription: "Sensors:"; Check: not PawnIOInstalled

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
; Official signed PawnIO setup (https://pawnio.eu), downloaded and hash-checked by build-release.ps1.
Source: "redist\PawnIO_setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: pawnio

[Icons]
Name: "{autoprograms}\NotchHUD"; Filename: "{app}\NotchHUD.exe"
Name: "{autodesktop}\NotchHUD"; Filename: "{app}\NotchHUD.exe"; Tasks: desktopicon

[Run]
; Same scheduled task NotchHUD's own "Start with Windows" setting creates (runs elevated at sign-in, no UAC prompt).
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /TN ""NotchHUD"" /TR ""\""{app}\NotchHUD.exe\"""" /SC ONLOGON /RL HIGHEST /F"; Flags: runhidden; Tasks: autostart
Filename: "{tmp}\PawnIO_setup.exe"; Parameters: "-install -silent"; StatusMsg: "Installing the PawnIO sensor driver..."; Flags: waituntilterminated; Tasks: pawnio
; NotchHUD requires admin, so it must inherit setup's elevated token. Without runascurrentuser a
; postinstall entry runs as the original, non-elevated user and Windows refuses to start it.
Filename: "{app}\NotchHUD.exe"; Description: "Start NotchHUD now"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""NotchHUD"" /F"; Flags: runhidden; RunOnceId: "RemoveTask"
Filename: "{sys}\taskkill.exe"; Parameters: "/IM NotchHUD.exe /F"; Flags: runhidden; RunOnceId: "StopApp"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""NotchHUD phone view"""; Flags: runhidden; RunOnceId: "RemoveFirewallRule"

[UninstallDelete]
; Where updates are unpacked. Settings and history in the user's folder stay.
Type: filesandordirs; Name: "{commonappdata}\NotchHUD"

[Code]
// Ask a running NotchHUD to quit (it saves the current session), then make sure it is gone.
procedure StopNotchHUD();
var
  ResultCode, I: Integer;
begin
  SaveStringToFile(ExpandConstant('{localappdata}\NotchHUD\command.txt'), 'quit', False);
  for I := 1 to 20 do
  begin
    Sleep(250);
    Exec(ExpandConstant('{cmd}'), ExpandConstant('/C {sys}\tasklist.exe /FI "IMAGENAME eq NotchHUD.exe" | {sys}\find.exe /I "NotchHUD.exe" >nul'), ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
    if ResultCode <> 0 then Exit;
  end;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM NotchHUD.exe /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

// PawnIO is the driver the sensor library uses to read CPU temperature.
function PawnIOInstalled(): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\PawnIO');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopNotchHUD();
  Result := '';
end;
