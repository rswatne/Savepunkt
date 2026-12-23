procedure CompleteMigration(Folder: String; CrossMode: Boolean);
var Ok: Boolean;
begin
  Ok := False;
  try
    Ok := FinishMove(Folder,CrossMode);
  except
    Log(GetExceptionMessage);
  end;
  if not Ok then
    SuppressibleMsgBox('Setup could not complete migration. Check the new installation and the previous folder before removing anything:' + #13#10 + PreviousDir,mbError,MB_OK,IDOK);
end;

procedure InitializeWizard();
var Other: String;
begin
  PreviousDir := RegisteredDir(IsAdminInstallMode);
  if (PreviousDir = '') or WizardSilent or IsAppUpdate or
     (ExpandConstant('{param:SPMOVE|0}') = '1') then exit;
  ScopePage := CreateInputOptionPage(wpWelcome, 'Existing Savepunkt installation',
    'Keep or move your installation', 'Current location:' + #13#10 + PreviousDir +
    '' + #13#10#13#10 + 'Close Savepunkt, including its tray icon. Profiles and backups stay in place.',True,False);
  ScopePage.Add('Update here or choose another folder on the next page');
  if IsAdminInstallMode then Other := 'Move to this user only (removes the shared installation)'
  else Other := 'Move to all users (Program Files, requires administrator approval)';
  ScopePage.Add(Other);
  ScopePage.SelectedValueIndex := 0;
end;

function LaunchMove(Params: String; ToAllUsers: Boolean; var Code: Integer): Boolean;
var SetupPath: String;
begin
#ifdef MoveChild
  Result := False;
  Code := 13;
#else
  SetupPath := ExpandConstant('{tmp}\MoveChild.exe');
  ExtractTemporaryFile('MoveChild.exe');
  if not CheckFile(SetupPath,'{#GetSHA256OfFile("..\obj\MoveChild.exe")}') then begin
    Result := False;
    Code := 13;
    exit;
  end;
  Code := 0;
  if ToAllUsers then
    Result := ShellExec('runas',SetupPath,Params,ExtractFileDir(SetupPath),SW_SHOWNORMAL,ewWaitUntilTerminated,Code)
  else
    Result := ExecAsOriginalUser(SetupPath,Params,ExtractFileDir(SetupPath),SW_SHOWNORMAL,ewWaitUntilTerminated,Code);
#endif
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var Params, Destination: String;
    ExitCode: Integer;
    Started: Boolean;
begin
  Result := True;
  if ScopePage = nil then exit;
  if (CurPageID <> ScopePage.ID) or (ScopePage.SelectedValueIndex <> 1) then exit;
  Result := False;
  if RegKeyExists(InstallHive(not IsAdminInstallMode),ProductKey) then begin
    MsgBox('Another installation already exists in that mode. No files have been moved.',mbError,MB_OK);
    exit;
  end;
  if not CapturePrevious() then begin
    MsgBox('Cannot verify the previous installation. Check for portable mode or missing files.',mbError,MB_OK);
    exit;
  end;
  if IsAdminInstallMode then Params := '/CURRENTUSER' else Params := '/ALLUSERS';
  if FileExists(ExpandConstant('{autodesktop}\Savepunkt.lnk')) then Params := Params + ' /TASKS="desktopicon"';
  Params := Params + ' /SPMOVE=1 /NORESTART /LOG';
  WizardForm.Hide;
  try
    try
      Started := LaunchMove(Params,not IsAdminInstallMode,ExitCode);
    except
      MsgBox('Setup could not start the move.' + #13#10 + GetExceptionMessage,mbError,MB_OK);
      exit;
    end;
  finally
    WizardForm.Show;
  end;
  if not Started or (ExitCode <> 0) then begin
    if (not Started and (ExitCode = 1223)) or (Started and (ExitCode = 2)) then
      MsgBox('Move canceled. Your original installation was kept.',mbInformation,MB_OK)
    else if not Started then
      MsgBox('Windows could not start Setup. Error ' + IntToStr(ExitCode) + ': ' +
        SysErrorMessage(ExitCode) + #13#10 + 'Your original installation was kept.',mbError,MB_OK)
    else
      MsgBox('Setup stopped with exit code ' + IntToStr(ExitCode) + '. Check the latest Setup Log in the Windows temporary folder. Your original installation was kept.',mbError,MB_OK);
    exit;
  end;
  Destination := RegisteredDir(not IsAdminInstallMode);
  CompleteMigration(Destination,True);
  SwitchComplete := True;
  WizardForm.Close;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if SwitchComplete then begin Cancel := True; Confirm := False; end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Target: String;
begin
  Result := '';
  Target := RemoveBackslashUnlessRoot(ExpandConstant('{app}'));
  if (PreviousDir = '') and RegKeyExists(InstallHive(IsAdminInstallMode),ProductKey) then begin
    Result := 'Could not verify the existing installation. Repair it before changing its location.';
    exit;
  end;
  Moving := (PreviousDir <> '') and not SamePath(PreviousDir,Target);
  if FileExists(Target + '\Data\Savepunkt.portable') then
    Result := 'Choose a folder separate from your portable copy.'
  else if (Moving or (ExpandConstant('{param:SPMOVE|0}') = '1')) and
    (FileExists(Target + ExeName) or FileExists(Target + Uninstaller)) then
    Result := 'Choose a new folder for the installation.'
  else if Moving then begin
    if IsAppUpdate then Result := 'Run Setup manually to change folders.'
    else if not CapturePrevious() then
      Result := 'Cannot verify the old installation. Check for missing files or portable mode.'
    else if not WizardSilent then
      if MsgBox('Move Savepunkt from' + #13#10 + PreviousDir + #13#10 + 'to' + #13#10 + Target +
        '' + #13#10#13#10 + 'After verification, Setup will remove the previous program files. Backups and settings stay in place.',
        mbConfirmation,MB_YESNO or MB_DEFBUTTON2) <> IDYES then Result := 'Move canceled. Select the original folder to update in place.';
  end;
  if (Result = '') and (Moving or (ExpandConstant('{param:SPMOVE|0}') = '1')) then
    if not VerifiedPackage() then Result := 'Savepunkt verification failed. Your existing installation was kept.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssDone) and Moving then CompleteMigration(ExpandConstant('{app}'),False);
end;
