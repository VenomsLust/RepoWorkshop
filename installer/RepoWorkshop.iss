; Inno Setup script for Repo Workshop (app + rw). Per-user install, no admin rights needed.
; The app is published self-contained, so the .NET runtime is not a dependency. Git and
; WinMerge are detected; any that are missing can be installed with winget from the wizard.
;
; Build (after publishing to out\RepoWorkshop):
;   ISCC.exe /DAppVersion=1.2.3 installer\RepoWorkshop.iss

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\out\RepoWorkshop"
#endif

[Setup]
AppId={{C72C49B6-EBDD-47C7-ACF4-2BF26BCFC07F}
AppName=Repo Workshop
AppVersion={#AppVersion}
AppVerName=Repo Workshop {#AppVersion}
AppPublisher=VenomsLust
AppPublisherURL=https://github.com/VenomsLust/RepoWorkshop
AppSupportURL=https://github.com/VenomsLust/RepoWorkshop/issues
AppCopyright=Copyright (c) 2026 VenomsLust
; Setup's file version info; SignPath checks product name and version before signing.
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Repo Workshop
VersionInfoProductTextVersion={#AppVersion}
VersionInfoCompany=VenomsLust
; Same folder publish.ps1 uses, so the installer upgrades a scripted install in place.
DefaultDirName={localappdata}\Programs\RepoWorkshop
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\out
OutputBaseFilename=RepoWorkshop-{#AppVersion}-setup
SetupIconFile=..\src\RepoWorkshop\Assets\app.ico
UninstallDisplayIcon={app}\RepoWorkshop.exe
UninstallDisplayName=Repo Workshop
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ChangesEnvironment=yes
CloseApplications=yes
; Don't relaunch from the installer's process: it has the PATH from before Git was installed.
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"
Name: "claudeskill"; Description: "Install the repo-workshop &skill for Claude Code (~\.claude\skills)"
Name: "addtopath"; Description: "Add the install folder to the user &PATH so ""rw"" works from any terminal"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\skills\repo-workshop\*"; DestDir: "{%USERPROFILE}\.claude\skills\repo-workshop"; Tasks: claudeskill; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Repo Workshop"; Filename: "{app}\RepoWorkshop.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Repo Workshop"; Filename: "{app}\RepoWorkshop.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
; Launched through Explorer so the app gets the current environment (e.g. Git just added to PATH).
Filename: "{win}\explorer.exe"; Parameters: """{app}\RepoWorkshop.exe"""; Description: "Launch Repo Workshop"; Flags: postinstall nowait skipifsilent

[Code]
const
  EnvKey = 'Environment';
  WinMergeKey = 'SOFTWARE\Thingamahoochie\WinMerge';

var
  { Wizard page listing the missing tools to install with winget (nil when nothing to offer). }
  ToolsPage: TInputOptionWizardPage;
  { Index of each tool's checkbox on ToolsPage, or -1 when it is already installed. }
  GitIndex, WinMergeIndex: Integer;
  { Full path to winget.exe, or '' when it is not available. }
  WingetPath: String;

{ True when FileName is found in a folder on the installer's PATH. }
function IsOnPath(const FileName: String): Boolean;
begin
  Result := FileSearch(FileName, GetEnv('PATH')) <> '';
end;

{ True when the registry value names an existing file (Suffix is appended to the value when given). }
function RegFileExists(const RootKey: Integer; const SubKey, ValueName, Suffix: String): Boolean;
var
  Value: String;
begin
  Result := False;
  if RegQueryStringValue(RootKey, SubKey, ValueName, Value) and (Value <> '') then begin
    if Suffix <> '' then begin
      Value := AddBackslash(Value) + Suffix;
    end;
    Result := FileExists(Value);
  end;
end;

{ Git for Windows: on PATH, or registered by its installer (machine or per-user). }
function GitInstalled: Boolean;
begin
  Result := IsOnPath('git.exe')
    or RegFileExists(HKLM64, 'SOFTWARE\GitForWindows', 'InstallPath', 'cmd\git.exe')
    or RegFileExists(HKCU, 'SOFTWARE\GitForWindows', 'InstallPath', 'cmd\git.exe')
    or FileExists(ExpandConstant('{localappdata}\Programs\Git\cmd\git.exe'));
end;

{ WinMerge: the same places WinMergeService.Detect looks. }
function WinMergeInstalled: Boolean;
begin
  Result := RegFileExists(HKCU, WinMergeKey, 'Executable', '')
    or RegFileExists(HKLM64, WinMergeKey, 'Executable', '')
    or RegFileExists(HKLM32, WinMergeKey, 'Executable', '')
    or FileExists(ExpandConstant('{commonpf64}\WinMerge\WinMergeU.exe'))
    or FileExists(ExpandConstant('{commonpf32}\WinMerge\WinMergeU.exe'))
    or FileExists(ExpandConstant('{localappdata}\Programs\WinMerge\WinMergeU.exe'))
    or IsOnPath('WinMergeU.exe');
end;

{ Path to winget.exe (an app execution alias), or '' when it isn't installed. }
function FindWinget: String;
begin
  Result := ExpandConstant('{localappdata}\Microsoft\WindowsApps\winget.exe');
  if not FileExists(Result) then begin
    Result := FileSearch('winget.exe', GetEnv('PATH'));
  end;
end;

{ Adds the "Required tools" page when Git or WinMerge is missing. }
procedure InitializeWizard;
var
  HasGit, HasWinMerge: Boolean;
  Missing: String;
begin
  GitIndex := -1;
  WinMergeIndex := -1;
  HasGit := GitInstalled;
  HasWinMerge := WinMergeInstalled;
  if HasGit and HasWinMerge then begin
    Exit;
  end;

  WingetPath := FindWinget;
  if WingetPath = '' then begin
    Missing := '';
    if not HasGit then begin
      Missing := Missing + '  - Git for Windows: https://git-scm.com/download/win' + #13#10;
    end;
    if not HasWinMerge then begin
      Missing := Missing + '  - WinMerge: https://winmerge.org/' + #13#10;
    end;
    CreateOutputMsgPage(wpSelectTasks, 'Required tools', 'Repo Workshop uses Git and WinMerge.',
      'These tools were not found, and winget is not available to install them. ' +
      'Install them before using Repo Workshop:' + #13#10#13#10 + Missing);
    Exit;
  end;

  ToolsPage := CreateInputOptionPage(wpSelectTasks, 'Required tools', 'Repo Workshop uses Git and WinMerge.',
    'These tools were not found. Select the ones to install now with winget. ' +
    'Windows may ask for permission while they install.', False, False);
  if not HasGit then begin
    GitIndex := ToolsPage.Add('Git for Windows (required)');
    ToolsPage.Values[GitIndex] := True;
  end;
  if not HasWinMerge then begin
    WinMergeIndex := ToolsPage.Add('WinMerge (used to show diffs and resolve conflicts)');
    ToolsPage.Values[WinMergeIndex] := True;
  end;
end;

{ Installs a winget package, reporting a failure to the user. }
procedure InstallWithWinget(const Id, Name: String);
var
  ResultCode: Integer;
begin
  WizardForm.StatusLabel.Caption := 'Installing ' + Name + '...';
  if not Exec(WingetPath, 'install --id ' + Id + ' --exact --silent --accept-package-agreements --accept-source-agreements',
              '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then begin
    SuppressibleMsgBox(Name + ' could not be installed (winget exit code ' + IntToStr(ResultCode) + '). ' +
      'Install it yourself before using Repo Workshop.', mbError, MB_OK, IDOK);
  end;
end;

{ True when Dir is one of the entries in the ;-separated Paths (case-insensitive). }
function PathContains(const Paths, Dir: String): Boolean;
begin
  Result := Pos(';' + Uppercase(Dir) + ';', ';' + Uppercase(Paths) + ';') > 0;
end;

{ Appends Dir to the user PATH, keeping %VAR% references unexpanded. }
procedure AddToUserPath(const Dir: String);
var
  Paths: String;
begin
  if not RegQueryStringValue(HKCU, EnvKey, 'Path', Paths) then begin
    Paths := '';
  end;
  if PathContains(Paths, Dir) then begin
    Exit;
  end;
  if (Paths <> '') and (Paths[Length(Paths)] <> ';') then begin
    Paths := Paths + ';';
  end;
  RegWriteExpandStringValue(HKCU, EnvKey, 'Path', Paths + Dir);
end;

{ Removes every Dir entry from the user PATH. }
procedure RemoveFromUserPath(const Dir: String);
var
  Paths, Rest, Item, Kept: String;
  P: Integer;
begin
  if not RegQueryStringValue(HKCU, EnvKey, 'Path', Paths) or not PathContains(Paths, Dir) then begin
    Exit;
  end;
  Rest := Paths + ';';
  Kept := '';
  while Rest <> '' do begin
    P := Pos(';', Rest);
    Item := Copy(Rest, 1, P - 1);
    Delete(Rest, 1, P);
    if (Item <> '') and (CompareText(Item, Dir) <> 0) then begin
      if Kept <> '' then begin
        Kept := Kept + ';';
      end;
      Kept := Kept + Item;
    end;
  end;
  RegWriteExpandStringValue(HKCU, EnvKey, 'Path', Kept);
end;

{ After the files are copied: install the selected tools and update PATH. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then begin
    Exit;
  end;
  if ToolsPage <> nil then begin
    WizardForm.ProgressGauge.Style := npbstMarquee;
    if (GitIndex >= 0) and ToolsPage.Values[GitIndex] then begin
      InstallWithWinget('Git.Git', 'Git for Windows');
    end;
    if (WinMergeIndex >= 0) and ToolsPage.Values[WinMergeIndex] then begin
      InstallWithWinget('WinMerge.WinMerge', 'WinMerge');
    end;
    WizardForm.ProgressGauge.Style := npbstNormal;
  end;
  if WizardIsTaskSelected('addtopath') then begin
    AddToUserPath(ExpandConstant('{app}'));
  end;
end;

{ On uninstall, take the install folder back off the user PATH. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then begin
    RemoveFromUserPath(ExpandConstant('{app}'));
  end;
end;
