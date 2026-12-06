; Inno Setup script for OpenHaze. Produces a real installer (Start Menu
; shortcut, optional desktop shortcut and "start with Windows", a proper
; Add/Remove Programs entry) instead of shipping the raw compiled .exe as if
; it were one. Per-user install, no admin elevation required, matching the
; project's "no permission prompts" design.
;
; Built by CI via `iscc installer.iss`; OPENHAZE_VERSION is passed with /D.
#ifndef OPENHAZE_VERSION
  #define OPENHAZE_VERSION "0.0.0-dev"
#endif

[Setup]
AppId={{CC44C3A5-153D-496D-AD3F-B81B247C68DD}
AppName=OpenHaze
AppVersion={#OPENHAZE_VERSION}
AppPublisher=Jayakrishna Konda
AppPublisherURL=https://github.com/jay739/openhaze
DefaultDirName={localappdata}\Programs\OpenHaze
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes
SetupIconFile=Support\AppIcon.ico
UninstallDisplayIcon={app}\OpenHaze.exe
OutputDir=dist
OutputBaseFilename=OpenHaze-{#OPENHAZE_VERSION}-Setup
WizardStyle=modern
; OpenHaze runs continuously as a tray app; close it automatically (via
; Restart Manager) rather than failing to overwrite/delete a running .exe.
; OpenHaze exits cleanly when Restart Manager asks; "force" ends it if that
; ever fails, which loses nothing because settings are saved on every change.
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "startupicon"; Description: "Start OpenHaze automatically when Windows starts"

[Files]
Source: "OpenHaze.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\OpenHaze"; Filename: "{app}\OpenHaze.exe"
Name: "{autodesktop}\OpenHaze"; Filename: "{app}\OpenHaze.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "OpenHaze"; ValueData: """{app}\OpenHaze.exe"""; Tasks: startupicon; Flags: uninsdeletevalue
; openhaze:// links, such as openhaze://intensity?value=60, for this user. Windows
; runs OpenHaze.exe with the whole link as its argument, and RemoteCommand.cs
; accepts only the four commands, because any web page can offer such a link.
Root: HKCU; Subkey: "Software\Classes\openhaze"; ValueType: string; ValueName: ""; ValueData: "URL:OpenHaze"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\openhaze"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\openhaze\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\OpenHaze.exe"" ""%1"""

[Run]
Filename: "{app}\OpenHaze.exe"; Description: "Launch OpenHaze"; Flags: nowait postinstall skipifsilent
; OpenHaze updates itself by running this installer with /SILENT, and the
; entry above is skipped then because of its skipifsilent flag. This entry
; starts the new version instead, so the tray icon comes back after an update.
; skipifnotsilent keeps it out of normal installs, which have the checkbox.
Filename: "{app}\OpenHaze.exe"; Flags: nowait skipifnotsilent

[UninstallDelete]
; The installers OpenHaze downloads for its own updates (DownloadFolder in
; UpdateChecker.cs). Setup didn't install them, so the uninstaller has to be told.
Type: filesandordirs; Name: "{%TEMP}\OpenHaze-update"

[Code]
// A per-user install cannot replace a running OpenHaze.exe, and cannot defer
// that to a restart either, so "Do not close the applications" could only end
// in a file-in-use error. When Setup lists a running copy, keep the one choice
// that works.
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpPreparing) and WizardForm.PreparingNoRadio.Visible then
  begin
    WizardForm.PreparingYesRadio.Checked := True;
    WizardForm.PreparingNoRadio.Visible := False;
  end;
end;
