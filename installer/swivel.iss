; Swivel per-user installer (Inno Setup 6). No admin, no UAC prompt.
; Built by .github/workflows/release.yml:  ISCC.exe /DAppVersion=1.2.3 installer\swivel.iss

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{B7E2C4A1-5D3F-4E8B-9A61-2F0C7D9E4B13}
AppName=Swivel
AppVersion={#AppVersion}
AppPublisher=Swivel contributors
AppVerName=Swivel {#AppVersion}
; Per-user install into %LOCALAPPDATA%\Programs\Swivel
PrivilegesRequired=lowest
DefaultDirName={autopf}\Swivel
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName=Swivel
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=Swivel-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Swivel.exe
UninstallDisplayName=Swivel
; Close a running Swivel before installing or uninstalling.
AppMutex=SwivelSingleInstance-6c1f0e2a
CloseApplications=yes
#if FileExists(AddBackslash(SourcePath) + "..\assets\swivel.ico")
SetupIconFile=..\assets\swivel.ico
#endif

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
; Everything dotnet publish wrote: Swivel.exe plus the self-contained .NET runtime files.
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Swivel"; Filename: "{app}\Swivel.exe"
Name: "{autodesktop}\Swivel"; Filename: "{app}\Swivel.exe"; Tasks: desktopicon

[Registry]
; Swivel itself writes this value only if you tick "Start with Windows".
; ValueType none = the installer never creates it; it is only removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Swivel"; ValueType: none; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Swivel.exe"; Description: "Open Swivel"; Flags: nowait postinstall skipifsilent

; Saved layouts in %APPDATA%\Swivel are kept on uninstall so a reinstall keeps them.
; Delete that folder by hand to remove them.
