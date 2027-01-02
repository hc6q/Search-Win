#ifndef Alpha
  #error Missing Alpha version
#endif
[Setup]
AppId=hc6q.SearchWin
AppName=Search
AppVersion=0.1.0 Alpha {#Alpha}
AppPublisher=hc6q
AppPublisherURL=https://github.com/hc6q/Search-Win
AppUpdatesURL=https://github.com/hc6q/Search-Win/releases
VersionInfoVersion=0.1.0.{#Alpha}
DefaultDirName={localappdata}\Programs\SearchWin
DisableDirPage=yes
ShowLanguageDialog=no
DisableWelcomePage=yes
DisableReadyPage=no
DisableFinishedPage=yes
DisableStartupPrompt=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppMutex=Local\hc6q.SearchWin
CloseApplications=no
RestartApplications=no
WizardStyle=modern
SetupIconFile=..\Search.ico
UninstallDisplayIcon={app}\Search.exe
Compression=lzma2/fast
SolidCompression=yes
OutputDir=..\..
OutputBaseFilename=Search-Setup-x64
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "DropPrompt.exe"; Flags: dontcopy
Source: "..\..\full\Search\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\Search"; Filename: "{app}\Search.exe"
Name: "{userdesktop}\Search"; Filename: "{app}\Search.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Search.exe"; Description: "{cm:LaunchProgram,Search}"; Flags: nowait skipifsilent
Filename: "{app}\Search.exe"; Flags: nowait; Check: IsSearchUpdate
[Code]
var
  CreateDesktop: Boolean;
  Track: TBitmapImage;
  RailColor, AccentColor: TColor;
  Percent: TNewStaticText;
  Previous: Integer;

function CaptionFor(English, Portuguese: String): String;
begin
  if ActiveLanguage = 'ptbr' then Result := Portuguese else Result := English;
end;

procedure DrawProgress(Value: Integer);
var
  W, H: Integer;
  C: TCanvas;
begin
  W := Track.Width;
  H := Track.Height;
  C := Track.Bitmap.Canvas;
  C.Pen.Color := WizardForm.Color;
  C.Brush.Color := WizardForm.Color;
  C.Rectangle(0, 0, W, H);
  C.Pen.Color := RailColor;
  C.Brush.Color := RailColor;
  C.RoundRect(0, 0, W, H, H, H);
  if Value > 0 then begin
    C.Pen.Color := AccentColor;
    C.Brush.Color := AccentColor;
    C.RoundRect(0, 0, (W * Value) div 100, H, H, H);
  end;
  Track.Invalidate;
end;

procedure PrepareProgress;
var
  Light: Cardinal;
  Dark, Updating: Boolean;
  Theme, Heading: String;
  Title: TNewStaticText;
begin
  Updating := WizardSilent and (ExpandConstant('{param:SEARCHUPDATE|0}') = '1');
  Theme := 'system';
  if Updating then Theme := ExpandConstant('{param:SEARCHTHEME|system}');
  Dark := RegQueryDWordValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize',
                            'AppsUseLightTheme', Light) and (Light = 0);
  if Theme = 'dark' then Dark := True;
  if Theme = 'light' then Dark := False;
  if Updating then Heading := CaptionFor('Updating Search', 'Atualizando o Search')
  else Heading := CaptionFor('Installing Search', 'Instalando o Search');
  WizardForm.Caption := 'Search';
  WizardForm.OuterNotebook.Visible := False;
  WizardForm.BeveledLabel.Visible := False;
  WizardForm.Bevel.Visible := False;
  WizardForm.ClientWidth := ScaleX(396);
  WizardForm.ClientHeight := ScaleY(132);
  WizardForm.Color := $F5F1F1;
  if Dark then WizardForm.Color := $211E1E;
  Title := TNewStaticText.Create(WizardForm);
  Title.Parent := WizardForm;
  Title.Font.Name := 'Segoe UI Semibold';
  Title.Font.Size := 12;
  Title.Font.Color := $211E1E;
  if Dark then Title.Font.Color := clWhite;
  Title.Caption := Heading;
  Title.Left := ScaleX(24);
  Title.Top := ScaleY(20);
  Percent := TNewStaticText.Create(WizardForm);
  Percent.Parent := WizardForm;
  Percent.Font.Name := 'Segoe UI';
  Percent.Font.Size := 10;
  Percent.Font.Color := $655D59;
  if Dark then Percent.Font.Color := $CCC5C5;
  Percent.Top := ScaleY(23);
  Percent.Caption := '0%';
  Percent.Left := ScaleX(372) - Percent.Width;
  Track := TBitmapImage.Create(WizardForm);
  Track.Parent := WizardForm;
  Track.AutoSize := False;
  Track.SetBounds(ScaleX(24), ScaleY(58), ScaleX(348), ScaleY(6));
  Track.Bitmap.Width := Track.Width;
  Track.Bitmap.Height := Track.Height;
  RailColor := $DBD5D5;
  if Dark then RailColor := $484242;
  AccentColor := $D5622C;
  if Dark then AccentColor := $FF9B58;
  DrawProgress(0);
  Previous := -1;
  WizardForm.CancelButton.SetBounds(ScaleX(282), ScaleY(85), ScaleX(90), ScaleY(27));
  WizardForm.Position := poScreenCenter;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  Value: Integer;
begin
  if MaxProgress <= 0 then exit;
  Value := Round(100.0 * CurProgress / MaxProgress);
  if Value = Previous then exit;
  Previous := Value;
  DrawProgress(Value);
  Percent.Caption := IntToStr(Value) + '%';
  Percent.Left := ScaleX(372) - Percent.Width;
end;


function InitializeSetup: Boolean;
var
  Code: Integer;
begin
  Result := True;
  if WizardSilent then exit;
  Result := False;
  ExtractTemporaryFile('DropPrompt.exe');
  if not Exec(ExpandConstant('{tmp}\DropPrompt.exe'), '{#Alpha} ' + ActiveLanguage,
              ExpandConstant('{tmp}'), SW_SHOW, ewWaitUntilTerminated, Code) then begin
    MsgBox(SysErrorMessage(Code), mbError, MB_OK);
    exit;
  end;
  Result := (Code = 101) or (Code = 102);
  CreateDesktop := Code = 102;
  if not Result and (Code <> 0) then
    MsgBox('Search Installer (' + IntToStr(Code) + ')', mbError, MB_OK);
end;

// Inno retains a confirmation page when all pre-install pages are disabled.
// Only advance the ready page after the interactive prompt explicitly succeeded.
procedure CurPageChanged(CurPageID: Integer);
begin
  Log('Search page ' + IntToStr(CurPageID));
  if not WizardSilent and (CurPageID = wpReady) then
    PostMessage(WizardForm.NextButton.Handle, $00F5, 0, 0);
end;

procedure InitializeWizard;
begin
  PrepareProgress;
  if not WizardSilent then begin
    if CreateDesktop then WizardSelectTasks('desktopicon')
    else WizardSelectTasks('!desktopicon');
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := PageID = wpSelectTasks;
end;

function IsSearchUpdate: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:SEARCHUPDATE|0}') = '1');
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Cmd: String;
  Key: String;
begin
  if Step <> usUninstall then exit;
  Key := 'Software\Clients\StartMenuInternet\SearchWin';
  if RegQueryStringValue(HKCU, Key + '\shell\open\command', '', Cmd) and
     (CompareText(Cmd, ExpandConstant('"{app}\Search.exe"')) = 0) then begin
    RegDeleteValue(HKCU, 'Software\RegisteredApplications', 'SearchWin');
    RegDeleteKeyIncludingSubkeys(HKCU, Key);
  end;
  Key := 'Software\Classes\SearchWin.Url';
  if RegQueryStringValue(HKCU, Key + '\shell\open\command', '', Cmd) and
     (CompareText(Cmd, ExpandConstant('"{app}\Search.exe" "%1"')) = 0) then
    RegDeleteKeyIncludingSubkeys(HKCU, Key);
end;
