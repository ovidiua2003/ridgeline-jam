; Inno Setup script for the Windows installer. Built by make-release.ps1 (needs Inno Setup 6.3+:
; https://jrsoftware.org/isinfo.php). Can also be compiled by hand from this folder.
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\Builds\Windows"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\Builds\Release"
#endif

[Setup]
AppId={{8E3B6C2A-5D41-4C7F-9B1E-2F6A0D9C4E71}
AppName=Ridgeline Jam
AppVersion={#AppVersion}
AppVerName=Ridgeline Jam {#AppVersion}
AppPublisher=Ridgeline Jam
DefaultDirName={autopf}\Ridgeline Jam
DefaultGroupName=Ridgeline Jam
DisableProgramGroupPage=yes
; Installs for the current user without admin rights; the setup offers "all users" too.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=RidgelineJam-{#AppVersion}-windows-setup
SetupIconFile=ridgeline.ico
UninstallDisplayIcon={app}\RidgelineJam.exe
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*_DoNotShip,*_ButDontShipItWithYourGame"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Ridgeline Jam"; Filename: "{app}\RidgelineJam.exe"
Name: "{autodesktop}\Ridgeline Jam"; Filename: "{app}\RidgelineJam.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RidgelineJam.exe"; Description: "{cm:LaunchProgram,Ridgeline Jam}"; Flags: nowait postinstall skipifsilent
