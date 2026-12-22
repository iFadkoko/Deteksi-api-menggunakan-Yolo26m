; ===========================================================================
; FireGuard AI — Windows End-User Installer Script (Inno Setup 6)
; Builds: Release\Installer\FireGuardAI-Setup-2.0.0-win-x64.exe
; ===========================================================================

#define MyAppName "FireGuard AI"
#define MyAppFullName "FireGuard AI — YOLOv26m Fire & Smoke Detection"
#define MyAppVersion "2.0.0"
#define MyAppPublisher "FireGuard AI Project"
#define MyAppExeName "FireGuardAI.exe"
#define SourceDir "..\Release\Portable\FireGuardAI"

[Setup]
AppId={{9B4E7D21-C3F4-4B1A-8E55-A1D2C3F4E501}
AppName={#MyAppName}
AppVerName={#MyAppFullName} v{#MyAppVersion}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\FireGuardAI
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Release\Installer
OutputBaseFilename=FireGuardAI-Setup-{#MyAppVersion}-win-x64
SetupIconFile=..\App\FireGuardAI\Assets\app.ico
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\{#MyAppExeName}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoDescription={#MyAppFullName} Installer

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
