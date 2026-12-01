; Windows setup for AZ Itqan (compiled by release-windows.ps1). Keep this file ASCII.
; Per-user install (no admin) into the same folder Install.cmd uses, so the in-app updater can write there.
#ifndef Version
  #define Version "0.0.0"
#endif
#ifndef Source
  #error Source (the staged app folder) must be passed with /DSource=...
#endif

[Setup]
AppId={{B7E3B0B4-5C1E-4E0B-9A55-2B8F6E0F7A21}
AppName=AZ Itqan
AppVersion={#Version}
AppPublisher=AZ Creative
AppPublisherURL=https://github.com/abdostudio/az-itqan
DefaultDirName={localappdata}\Programs\AZ Itqan
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=AZ-Itqan-{#Version}-Windows-Setup
SetupIconFile=src\Resources\icon.ico
UninstallDisplayIcon={app}\AZ Itqan.exe
UninstallDisplayName=AZ Itqan
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Languages]
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{userprograms}\AZ Itqan"; Filename: "{app}\AZ Itqan.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\AZ Itqan.exe"; Description: "{cm:LaunchProgram,AZ Itqan}"; Flags: nowait postinstall skipifsilent

; "Start with Windows" is managed by the app itself (Settings); just clean its entry on uninstall.
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "AZ Itqan"; ValueType: none; Flags: dontcreatekey uninsdeletevalue

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ""AZ Itqan.exe"""; Flags: runhidden; RunOnceId: "stop"
