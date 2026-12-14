#define AppName "ZeroPad"
#ifndef MyAppVersion
  #define MyAppVersion "0.2.0"
#endif
#define AppPublisher "Aasimabdul"
#define AppExeName "ZeroPad.exe"

[Setup]
AppId={{7B9B1D44-6B9A-4D3D-8F02-3C0B4C7F0A21}
AppName={#AppName}
AppVersion={#MyAppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\ZeroPad
DefaultGroupName=ZeroPad
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=ZeroPad-v{#MyAppVersion}-Setup-x64
SetupIconFile=..\windows\ZeroPad.Server\zeropad.ico
UninstallDisplayIcon={app}\ZeroPad.exe
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
Uninstallable=yes

[Tasks]
Name: "vigemdriver"; Description: "Install virtual gamepad driver (ViGEmBus 1.22.0; required for Xbox/XInput output)"; GroupDescription: "Optional components:"
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\artifacts\ZeroPad\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\windows\ZeroPad.Server\zeropad.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "Install-ViGEmBus.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\ZeroPad"; Filename: "{app}\ZeroPad.exe"; IconFilename: "{app}\zeropad.ico"
Name: "{autodesktop}\ZeroPad"; Filename: "{app}\ZeroPad.exe"; IconFilename: "{app}\zeropad.ico"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File \"{app}\\Install-ViGEmBus.ps1\""; Description: "Install virtual gamepad driver"; StatusMsg: "Checking and installing virtual gamepad driver..."; Flags: waituntilterminated; Tasks: vigemdriver
Filename: "{app}\ZeroPad.exe"; Description: "Launch ZeroPad"; Flags: postinstall nowait skipifsilent
