; Inno Setup script for Attener.
; 1) From the repo root, publish the app:
;    dotnet publish Attener.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o bin/installer/x64
; 2) Open this file in Inno Setup and press Compile (F9). The setup file lands in installer/Output.
; For ARM64, publish with -r win-arm64 -o bin/installer/arm64 and compile with /DArch=arm64.

#ifndef Arch
  #define Arch "x64"
#endif
#define AppVersion "1.0.0"

[Setup]
; Keep AppId the same forever, so a newer setup updates the installed app.
AppId={{143C1C20-853F-4BDB-98DE-B263C405DC33}
AppName=Attener
AppVersion={#AppVersion}
AppPublisher=madebyzaid
; Installs for the current user only, so no administrator prompt.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Attener
DisableProgramGroupPage=yes
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
SetupIconFile=..\Assets\Attener.ico
UninstallDisplayIcon={app}\Attener.exe
OutputDir=Output
OutputBaseFilename=Attener-Setup-{#AppVersion}-{#Arch}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

; Attendance data lives in %LOCALAPPDATA%\Attener and is never touched by install or uninstall.
[Files]
Source: "..\bin\installer\{#Arch}\Attener.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Assets\Fonts\OFL.txt"; DestDir: "{app}\Assets\Fonts"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Attener"; Filename: "{app}\Attener.exe"
Name: "{userdesktop}\Attener"; Filename: "{app}\Attener.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Attener.exe"; Description: "Open Attener"; Flags: nowait postinstall skipifsilent
