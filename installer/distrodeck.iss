; Per-user installer. Built by the release pipeline:
;   iscc /DAppVersion=1.0.0 /DArch=x64 /DPublisher=... /DRepository=https://... /DSource=..\publish\x64 /O..\dist installer\distrodeck.iss
#ifndef AppVersion
  #error Set AppVersion
#endif
#ifndef Arch
  #error Set Arch to x64 or arm64
#endif
#ifndef Publisher
  #error Set Publisher
#endif
#ifndef Repository
  #error Set Repository
#endif

[Setup]
; Never change the id: Windows uses it to recognize updates.
AppId={{B0A5E8F2-6C0D-4C53-9B0E-6B1E6E0C7A41}
AppName=Distrodeck
AppVersion={#AppVersion}
AppVerName=Distrodeck {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#Repository}
AppSupportURL={#Repository}/issues
AppMutex=Distrodeck
DefaultDirName={localappdata}\Programs\Distrodeck
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.22000
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
OutputBaseFilename=Distrodeck-{#AppVersion}-{#Arch}-setup
SetupIconFile=..\src\Distrodeck.App\app.ico
WizardImageFile=side.bmp
WizardSmallImageFile=logo.bmp
UninstallDisplayIcon={app}\Distrodeck.exe
LicenseFile=..\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto
#ifdef SignedUninstallerDir
SignedUninstaller=yes
SignedUninstallerDir={#SignedUninstallerDir}
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[InstallDelete]
; Files of the previous version that no longer exist must not stay behind.
Type: files; Name: "{app}\*.dll"
Type: filesandordirs; Name: "{app}\pt-BR"
Type: filesandordirs; Name: "{app}\licenses"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\Distrodeck"; Filename: "{app}\Distrodeck.exe"

[Run]
Filename: "{app}\Distrodeck.exe"; Description: "{cm:LaunchProgram,Distrodeck}"; Flags: nowait postinstall skipifsilent
; The app updating itself: it closed to be replaced, so it opens again.
Filename: "{app}\Distrodeck.exe"; Flags: nowait; Check: ShouldRelaunch

[Registry]
; Written by the app when "Start with Windows" is on. Settings in %APPDATA%\Distrodeck are kept: they hold the password of the copies.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Distrodeck"; ValueType: none; Flags: uninsdeletevalue

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Distrodeck\WebView2"
Type: dirifempty; Name: "{localappdata}\Distrodeck"

[Code]
function ShouldRelaunch: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;
