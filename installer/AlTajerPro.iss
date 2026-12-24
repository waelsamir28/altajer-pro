; AlTajer Pro (التاجر برو) — Windows installer built with Inno Setup.
; Produces a single, fast Setup executable that installs the self-contained
; AlTajerPro.exe, creates Start Menu + optional Desktop shortcuts, and offers
; built-in Repair/Modify when the installer is run again.

#define MyAppName "AlTajer Pro"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "AlTajer Pro"
#define MyAppURL "https://github.com/waelsamir28/altajer-pro"
#define MyAppExeName "AlTajerPro.exe"

[Setup]
; Unique AppId so Windows treats re-runs as maintenance (Repair/Modify/Remove).
AppId={{A1F2C3D4-5E67-4B6C-8E2F-9A1B2C3D4E5F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=Output
OutputBaseFilename=AlTajerPro-Setup-{#MyAppVersion}
SetupIconFile=app.ico
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
CreateUninstallRegKey=yes
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
ChangesEnvironment=no

[Languages]
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
; The single-file, self-contained .NET executable published by dotnet publish.
Source: "..\publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; WorkingDir: "{app}"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
