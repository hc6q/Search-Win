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
Source: "..\..\full\Search\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\Search"; Filename: "{app}\Search.exe"
Name: "{userdesktop}\Search"; Filename: "{app}\Search.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Search.exe"; Description: "{cm:LaunchProgram,Search}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Search.exe"; Flags: nowait; Check: IsSearchUpdate
[Code]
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
