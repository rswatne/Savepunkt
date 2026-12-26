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
DefaultDirName={code:InstallRoot}\Savepunkt
DefaultGroupName=Savepunkt
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
UsePreviousPrivileges=yes
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
DisableDirPage=no
MinVersion=10.0
WizardStyle=modern
UninstallDisplayIcon={app}\Savepunkt.exe
SetupIconFile=..\Resources\Savepunkt.ico
OutputDir=..\artifacts\{#Version}
#ifdef MoveChild
OutputBaseFilename=MoveChild
#else
OutputBaseFilename=Savepunkt-{#Version}-Setup
#endif
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
#ifndef MoveChild
Source: "..\obj\MoveChild.exe"; Flags: dontcopy
#endif
; Development versions had higher numbers, so never keep an existing file for its version.
Source: "..\bin\Release\net48\Savepunkt.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "Savepunkt-LICENSE.txt"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\Savepunkt"; Filename: "{app}\Savepunkt.exe"
Name: "{autodesktop}\Savepunkt"; Filename: "{app}\Savepunkt.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\Savepunkt.exe"; Description: "Launch Savepunkt"; Flags: nowait postinstall skipifsilent; Check: OfferLaunch
Filename: "{app}\Savepunkt.exe"; Flags: nowait runasoriginaluser skipifnotsilent; Check: IsAppUpdate
[UninstallRun]
Filename: "{app}\Savepunkt.exe"; Parameters: "--remove-task"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveScheduledTask"
[Code]
function InstallRoot(Param: String): String;
begin
  if not IsAdminInstallMode then
    Result := ExpandConstant('{userpf}')
  else if IsWin64 then
    Result := ExpandConstant('{commonpf64}')
  else
    Result := ExpandConstant('{commonpf32}');
end;
function OfferLaunch(): Boolean;
begin
  { A directly elevated child cannot safely launch the app as the original user. }
  Result := not (IsAdminInstallMode and (ExpandConstant('{param:SPMOVE|0}') = '1'));
end;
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
#include "Migration.iss"
#include "MoveWizard.iss"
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
