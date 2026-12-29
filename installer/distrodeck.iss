; Per-user installer. Built by the release pipeline:
; With /DPrivacy=<folder of the privacy policy as text>, it shows the policy and asks about the usage statistics.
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

; Windows only takes numbers here: 1.2.0-rc.1 becomes 1.2.0.
#define NumericVersion Copy(AppVersion, 1, Pos("-", AppVersion + "-") - 1)

[Setup]
; Never change the id: Windows uses it to recognize updates.
AppId={{B0A5E8F2-6C0D-4C53-9B0E-6B1E6E0C7A41}
AppName=Distrodeck
AppVersion={#AppVersion}
AppVerName=Distrodeck {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#Repository}
AppSupportURL={#Repository}/issues
VersionInfoVersion={#NumericVersion}
VersionInfoProductName=Distrodeck
VersionInfoProductTextVersion={#AppVersion}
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

#ifdef Privacy
[CustomMessages]
en.PrivacyTitle=Privacy
en.PrivacyDescription=May Distrodeck send anonymous usage statistics?
en.PrivacyShare=&Yes, share anonymous usage statistics
en.PrivacyRefuse=N&o, send nothing
ptbr.PrivacyTitle=Privacidade
ptbr.PrivacyDescription=O Distrodeck pode enviar estatísticas anônimas de uso?
ptbr.PrivacyShare=&Sim, compartilhar estatísticas anônimas de uso
ptbr.PrivacyRefuse=&Não, não enviar nada
#endif

[InstallDelete]
; Files of the previous version that no longer exist must not stay behind.
Type: files; Name: "{app}\*.dll"
Type: filesandordirs; Name: "{app}\pt-BR"
Type: filesandordirs; Name: "{app}\licenses"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
#ifdef Privacy
Source: "{#Privacy}\*.txt"; Flags: dontcopy
#endif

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

{ Closing the window leaves the app in the tray, so the uninstaller ends it. If it stays, for instance in the middle of a backup, Inno Setup asks to close it. }
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  ExitCode: Integer;
begin
  if (Step = usAppMutexCheck) and CheckForMutexes('Distrodeck') then
    Exec(ExpandConstant('{app}\Distrodeck.exe'), '--exit', '', SW_SHOWNORMAL, ewWaitUntilTerminated, ExitCode);
end;

#ifdef Privacy
var
  PrivacyPage: TWizardPage;
  ShareButton, RefuseButton: TNewRadioButton;

function HasAnswer: Boolean;
begin
  Result := ShareButton.Checked or RefuseButton.Checked;
end;

{ Who already answered, here or in the app, is not asked again. }
function HasAnswerInSettings: Boolean;
var
  Settings: AnsiString;
begin
  Result := LoadStringFromFile(ExpandConstant('{userappdata}\Distrodeck\settings.json'), Settings) and
    ((Pos('"sharesStatistics": true', String(Settings)) > 0) or (Pos('"sharesStatistics": false', String(Settings)) > 0));
end;

function ReadPolicy: String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  ExtractTemporaryFile(ActiveLanguage + '.txt');
  LoadStringsFromFile(ExpandConstant('{tmp}\') + ActiveLanguage + '.txt', Lines);
  for I := 0 to GetArrayLength(Lines) - 1 do Result := Result + Lines[I] + #13#10;
end;

procedure OnAnswer(Sender: TObject);
begin
  WizardForm.NextButton.Enabled := True;
end;

function AddAnswer(Text: String; Top: Integer): TNewRadioButton;
begin
  Result := TNewRadioButton.Create(PrivacyPage);
  Result.Parent := PrivacyPage.Surface;
  Result.Caption := Text;
  Result.Top := Top;
  Result.Width := PrivacyPage.SurfaceWidth;
  Result.Height := ScaleY(20);
  Result.Anchors := [akLeft, akRight, akBottom];
  Result.OnClick := @OnAnswer;
end;

procedure InitializeWizard;
var
  Policy: TNewMemo;
begin
  PrivacyPage := CreateCustomPage(wpLicense, CustomMessage('PrivacyTitle'), CustomMessage('PrivacyDescription'));
  Policy := TNewMemo.Create(PrivacyPage);
  Policy.Parent := PrivacyPage.Surface;
  Policy.Width := PrivacyPage.SurfaceWidth;
  Policy.Height := PrivacyPage.SurfaceHeight - ScaleY(52);
  Policy.Anchors := [akLeft, akTop, akRight, akBottom];
  Policy.ReadOnly := True;
  Policy.ScrollBars := ssVertical;
  Policy.Text := ReadPolicy;
  ShareButton := AddAnswer(CustomMessage('PrivacyShare'), PrivacyPage.SurfaceHeight - ScaleY(44));
  RefuseButton := AddAnswer(CustomMessage('PrivacyRefuse'), PrivacyPage.SurfaceHeight - ScaleY(22));
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = PrivacyPage.ID) and (WizardSilent or HasAnswerInSettings);
end;

{ Neither answer comes chosen, so going on takes a choice. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = PrivacyPage.ID then WizardForm.NextButton.Enabled := HasAnswer;
end;

{ The app reads this file when it opens, keeps the answer in its settings and removes the file. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Folder, Answer: String;
begin
  if (CurStep <> ssPostInstall) or not HasAnswer then Exit;
  Folder := ExpandConstant('{userappdata}\Distrodeck');
  if ShareButton.Checked then Answer := 'yes' else Answer := 'no';
  if ForceDirectories(Folder) then SaveStringToFile(Folder + '\statistics-answer', Answer, False);
end;
#endif
