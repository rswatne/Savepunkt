const
  ProductKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{DB43087F-703B-4DB1-96FB-1A413DCA4F24}_is1';
  LoginKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  LoginName = 'SavepunktScheduledBackup';
  ExeName = '\Savepunkt.exe';
  LicenseName = '\Savepunkt-LICENSE.txt';
  Uninstaller = '\unins000.exe';
  UninstallData = '\unins000.dat';
  ExpectedExe = '{#GetSHA256OfFile("..\bin\Release\net48\Savepunkt.exe")}';
  ExpectedLicense = '{#GetSHA256OfFile("..\LICENSE")}';
var
  PreviousDir, OldHash, OldUninstallerHash, OldDataHash: String;
  Moving, SwitchComplete: Boolean;
  ScopePage: TInputOptionWizardPage;

function InstallHive(AllUsers: Boolean): Integer;
begin
  if AllUsers then Result := HKLM32 else Result := HKCU;
end;

function SamePath(A,B: String): Boolean;
begin
  Result := CompareText(RemoveBackslashUnlessRoot(A),RemoveBackslashUnlessRoot(B)) = 0;
end;

function RegisteredDir(AllUsers: Boolean): String;
var Folder, Command, Name: String;
    Hive: Integer;
begin
  Result := '';
  Hive := InstallHive(AllUsers);
  if not RegQueryStringValue(Hive,ProductKey,'InstallLocation',Folder) then exit;
  Folder := RemoveBackslashUnlessRoot(Folder);
  if (Length(Folder) < 4) or (Copy(Folder,2,2) <> ':\') or
     not SamePath(ExpandFileName(Folder),Folder) then exit;
  if not RegQueryStringValue(Hive,ProductKey,'DisplayName',Name) or
    (Pos('Savepunkt',Name) <> 1) then exit;
  if not RegQueryStringValue(Hive,ProductKey,'UninstallString',Command) or
    not SamePath(RemoveQuotes(Command),Folder + Uninstaller) then exit;
  Result := Folder;
end;

function GetFileAttributes(Path: String): Integer;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function NoLinks(Path: String): Boolean;
var Parent: String;
    Attr: Integer;
begin
  Result := False;
  while Length(Path) > 3 do begin
    Attr := GetFileAttributes(Path);
    if (Attr = -1) or ((Attr and $400) <> 0) then exit;
    Parent := ExtractFileDir(Path);
    if Parent = Path then exit;
    Path := Parent;
  end;
  Result := True;
end;

function CheckFile(Path, Digest: String): Boolean;
begin
  Result := FileExists(Path) and NoLinks(Path) and (CompareText(GetSHA256OfFile(Path), Digest) = 0);
end;

function CapturePrevious(): Boolean;
var VersionMS, VersionLS: Cardinal;
begin
  Result := False;
  if (PreviousDir = '') or not SamePath(RegisteredDir(IsAdminInstallMode),PreviousDir) or
     FileExists(PreviousDir + '\Data\Savepunkt.portable') or
     not NoLinks(PreviousDir + ExeName) or not NoLinks(PreviousDir + Uninstaller) or
     not NoLinks(PreviousDir + UninstallData) then exit;
  if not GetVersionNumbers(PreviousDir + ExeName,VersionMS,VersionLS) then exit;
  OldHash := GetSHA256OfFile(PreviousDir + ExeName);
  OldUninstallerHash := GetSHA256OfFile(PreviousDir + Uninstaller);
  OldDataHash := GetSHA256OfFile(PreviousDir + UninstallData);
  Result := True;
end;

function VerifiedPackage(): Boolean;
begin
  Result := False;
  try
    ExtractTemporaryFile('Savepunkt.exe');
    Result := CheckFile(ExpandConstant('{tmp}') + ExeName, ExpectedExe);
  except
    Log(GetExceptionMessage);
  end;
end;

procedure RemoveOldShortcut(Path: String);
var Shell, Shortcut: Variant;
begin
  if not FileExists(Path) or not NoLinks(Path) then exit;
  Shell := CreateOleObject('WScript.Shell');
  Shortcut := Shell.CreateShortcut(Path);
  if SamePath(Shortcut.TargetPath,PreviousDir + ExeName) then DeleteFile(Path);
end;

function FinishMove(NewDir: String; CrossMode: Boolean): Boolean;
var Command, NewCommand: String;
    Hive, TaskCode: Integer;
begin
  Result := False;
  if (NewDir = '') or SamePath(NewDir,PreviousDir) or
     not SamePath(NewDir, RegisteredDir(IsAdminInstallMode xor CrossMode)) or
     not CheckFile(NewDir + ExeName,ExpectedExe) or
     not CheckFile(NewDir + LicenseName,ExpectedLicense) or
     not FileExists(NewDir + Uninstaller) or not FileExists(NewDir + UninstallData) or
     FileExists(PreviousDir + '\Data\Savepunkt.portable') or
     not CheckFile(PreviousDir + ExeName,OldHash) or
     not CheckFile(PreviousDir + Uninstaller,OldUninstallerHash) or
     not CheckFile(PreviousDir + UninstallData,OldDataHash) then exit;
  if CrossMode and not SamePath(RegisteredDir(IsAdminInstallMode), PreviousDir) then exit;
  if RegQueryStringValue(HKCU,LoginKey,LoginName,Command) and
      (CompareText(Command,'"' + PreviousDir + ExeName + '" --scheduled') = 0) then begin
    NewCommand := '"' + NewDir + ExeName + '" --scheduled';
    if not RegWriteStringValue(HKCU,LoginKey,LoginName,NewCommand) then exit;
  end;
  { The new program moves this account's scheduled task. It ignores tasks for other copies. }
  if not Exec(NewDir + ExeName,'--move-task "' + PreviousDir + ExeName + '"','',SW_HIDE,ewWaitUntilTerminated,TaskCode) or (TaskCode <> 0) then
    Log('Scheduled task was not updated. Save the schedule again in Savepunkt.');
  RemoveOldShortcut(ExpandConstant('{autoprograms}\Savepunkt.lnk'));
  RemoveOldShortcut(ExpandConstant('{autodesktop}\Savepunkt.lnk'));
  if not DeleteFile(PreviousDir + ExeName) then exit;
  if CrossMode then begin
    Hive := InstallHive(IsAdminInstallMode);
    if not RegDeleteKeyIncludingSubkeys(Hive,ProductKey) then exit;
  end;
  if CheckFile(PreviousDir + LicenseName,ExpectedLicense) then DeleteFile(PreviousDir + LicenseName);
  Result := DeleteFile(PreviousDir + Uninstaller) and DeleteFile(PreviousDir + UninstallData);
  RemoveDir(PreviousDir);
end;
