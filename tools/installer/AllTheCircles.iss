; Inno Setup script for the Windows installer. tools/Release.ps1 compiles it after the Godot export:
;   ISCC /DAppVersion=0.1.0 /DSourceDir=<export folder> /DOutputDir=<folder> tools\installer\AllTheCircles.iss
; The AppId stays the same forever: a newer Setup.exe then upgrades the installed copy in place.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #error Pass /DSourceDir=<the Godot export folder>
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif

#define AppName "All the Circles"
#define AppExe "AllTheCircles.exe"

[Setup]
AppId={{9AC04AEF-E768-48DC-9239-57C789AB1BE6}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=All the Circles
AppPublisherURL=https://github.com/Spenda4life/all-the-circles
AppUpdatesURL=https://github.com/Spenda4life/all-the-circles/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Admin by default, for Program Files and the firewall rule hosting needs. "Install for me only" (no admin) also works:
; it skips the rule, and Windows then asks to let the game through the first time it hosts.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=AllTheCircles-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}
; Close a running copy before replacing its files on an upgrade.
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; The whole export: the game, its pack and the bundled .NET runtime folder.
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; An upgrade replaces the whole game folder, so no file of an older build is left behind.
Type: filesandordirs; Name: "{app}\data_*"

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Let the game take UDP in, on every network profile (Windows often files a home network as Public): hosting needs it
; (port 47800 by default, or --port), and so does seeing hosts in the LAN list. Limited to this program and UDP.
; Delete first, so an upgrade does not stack a second rule.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#AppName}"""; Flags: runhidden; Check: IsAdminInstallMode
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""{#AppName}"" dir=in action=allow program=""{app}\{#AppExe}"" protocol=UDP profile=any enable=yes"; Flags: runhidden; Check: IsAdminInstallMode; StatusMsg: "Letting the game through the firewall..."
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#AppName}"""; Flags: runhidden; RunOnceId: "DelFirewallRule"; Check: IsAdminInstallMode
