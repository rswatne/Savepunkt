#define AppVersion GetFileVersion("..\bin\Release\net48\Savepunkt.exe")
#ifndef Version
#error Pass Version from package.ps1
#endif
[Setup]
AppId={{DB43087F-703B-4DB1-96FB-1A413DCA4F24}
AppName=Savepunkt
AppVersion={#Version}
VersionInfoVersion={#AppVersion}
AppPublisher=Savepunkt
DefaultDirName={localappdata}\Programs\Savepunkt
DefaultGroupName=Savepunkt
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=no
MinVersion=10.0
WizardStyle=modern
UninstallDisplayIcon={app}\Savepunkt.exe
SetupIconFile=..\Resources\Savepunkt.ico
OutputDir=..\artifacts\{#Version}
OutputBaseFilename=Savepunkt-{#Version}-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "..\bin\Release\net48\Savepunkt.exe"; DestDir: "{app}"
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "Savepunkt-LICENSE.txt"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Savepunkt"; Filename: "{app}\Savepunkt.exe"
Name: "{userdesktop}\Savepunkt"; Filename: "{app}\Savepunkt.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Savepunkt.exe"; Description: "Launch Savepunkt"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Savepunkt.exe"; Flags: nowait skipifnotsilent; Check: IsAppUpdate
[Code]
function IsAppUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:SAVEUPDATE|0}') = '1';
end;
function InitializeSetup(): Boolean;
var Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then MsgBox('Install Microsoft .NET Framework 4.8 or later first.', mbError, MB_OK);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\Data\Savepunkt.portable')) then
    Result := 'Choose a folder separate from your portable copy.';
end;
procedure CurUninstallStepChanged(Step: TUninstallStep);
var Command, RunKey: String;
begin
  if Step = usUninstall then begin
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'SavepunktScheduledBackup', Command) and
       (CompareText(Command, '"' + ExpandConstant('{app}\Savepunkt.exe') + '" --scheduled') = 0) then
      RegDeleteValue(HKCU, RunKey, 'SavepunktScheduledBackup');
  end;
end;
