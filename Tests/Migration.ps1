# Compile an isolated per-user fixture. Never use the production AppId, shortcuts or Run value.
param([string]$Compiler="$HOME\AppData\Local\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
$id=[guid]::NewGuid().ToString().ToUpper()
$base=Join-Path $repo "obj\move-$id"
$old="$base\old app"
$new="$base\new app"
$login="SavepunktTest-$id"
$run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$key="HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{$id}_is1"
New-Item -ItemType Directory "$base\Installer","$base\bin\Release\net48","$base\Resources","$base\portable\Data","$base\icons" | Out-Null
Copy-Item "$repo\bin\Release\net48\Savepunkt.exe" "$base\bin\Release\net48"
Copy-Item "$repo\Resources\Savepunkt.ico" "$base\Resources"
Copy-Item "$repo\LICENSE" $base
foreach($f in Get-ChildItem "$repo\Installer\*.iss"){
  $src=(Get-Content $f.FullName -Raw).Replace('DB43087F-703B-4DB1-96FB-1A413DCA4F24',$id).Replace('SavepunktScheduledBackup',$login).Replace('{autoprograms}',"$base\icons").Replace('{autodesktop}',"$base\icons")
  if($src.Contains('PrivilegesRequired=admin') -and !$src.Contains("AppId={{$id}")){throw 'Fixture setup ID'}
  if($f.Name -eq 'Migration.iss'){
    $src=$src.Replace('Result := CheckFile(ExpandConstant(''{tmp}'') + ExeName, ExpectedExe);','if ExpandConstant(''{param:FAILCHECK|0}'') = ''1'' then Result := CheckFile(ExpandConstant(''{tmp}'') + ExeName, ExpectedLicense) else Result := CheckFile(ExpandConstant(''{tmp}'') + ExeName, ExpectedExe);')
  }
  if($f.Name -eq 'MoveWizard.iss'){
    # Exercise the embedded installer handoff without elevating or writing HKLM.
    $src=$src.Replace("ShellExec('runas',","ShellExec('open',")
    $probe=@'
var Target: String;
    ProbeCode: Integer;
begin
  if ExpandConstant('{param:HANDOFF|0}') = '1' then begin
    if not LaunchMove('/CURRENTUSER /SPMOVE=1 /LOG="' + ExpandConstant('{src}') + '\child.log" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="' + ExpandConstant('{app}') + '"',True,ProbeCode) or (ProbeCode <> 0) then
      Result := 'Handoff failed ' + IntToStr(ProbeCode) + ' ' + ExpandConstant('{srcexe}')
    else
      Result := 'Handoff complete';
    Log(Result);
    exit;
  end;
'@
    $src=$src.Replace([string][char]13,'').Replace("var Target: String;`nbegin",$probe)
  }
  Set-Content "$base\Installer\$($f.Name)" $src -Encoding utf8BOM
}
$version=([xml](Get-Content "$repo\Savepunkt.csproj" -Raw)).Project.PropertyGroup[0].Version
New-Item -ItemType Directory "$base\obj" | Out-Null
& $Compiler /Q /DMoveChild "/O$base\obj" "/DVersion=$version" "$base\Installer\Savepunkt.iss"
if($LASTEXITCODE){throw 'Fixture child compile failed'}
& $Compiler /Q "/DVersion=$version" "$base\Installer\Savepunkt.iss"
if($LASTEXITCODE){throw 'Fixture compile failed'}
$exe="$base\artifacts\$version\Savepunkt-$version-Setup.exe"
function Invoke-FixtureSetup($dir,$expected){
  $log="$base\$expected.log"
  $extra=if($expected -eq 'failedcheck'){'/FAILCHECK=1'}else{''}
  $p=Start-Process $exe -ArgumentList "$extra /CURRENTUSER /VERYSILENT /NORESTART /SUPPRESSMSGBOXES /DIR=""$dir"" /LOG=""$log""" -WindowStyle Hidden -PassThru -Wait
  if(($p.ExitCode -eq 0) -ne ($expected -notin 'blocked','failedcheck')){Get-Content $log -Tail 15;throw "Unexpected $expected result $($p.ExitCode)"}
}
try {
  $handoff=Start-Process $exe -ArgumentList "/CURRENTUSER /HANDOFF=1 /VERYSILENT /NORESTART /SUPPRESSMSGBOXES /DIR=""$old"" /LOG=""$base\handoff.log""" -WindowStyle Hidden -PassThru -Wait
  if(!(Select-String -Path "$base\handoff.log" -Pattern 'Handoff complete' -Quiet) -or !(Test-Path "$old\Savepunkt.exe")){throw "Installer handoff failed. See $base\handoff.log"}
  Write-Host 'Embedded installer handoff OK (non-elevated fixture)'
  if(!(Test-Path $key)){throw 'Missing fixture registration'}
  Get-ItemProperty $key | Select-Object InstallLocation,UninstallString,DisplayName | Format-List
  Set-Content "$old\personal.txt" 'keep'
  Set-Content "$base\portable\Data\Savepunkt.portable" 'keep'
  # The task name is fixed per account, so only test it when no real schedule exists.
  $tasks=New-Object -ComObject Schedule.Service; $tasks.Connect(); $folder=$tasks.GetFolder('\')
  $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value; $task="Savepunkt backup $sid"
  $testTask=!(Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)
  if($testTask){
    $xml='<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task"><Triggers><TimeTrigger><StartBoundary>2099-01-01T00:00:00</StartBoundary></TimeTrigger></Triggers><Principals><Principal id="Author"><UserId>'+$sid+'</UserId><LogonType>InteractiveToken</LogonType></Principal></Principals><Actions Context="Author"><Exec><Command>'+$old+'\Savepunkt.exe</Command><Arguments>--run-schedule</Arguments></Exec></Actions></Task>'
    $null=$folder.RegisterTask($task,$xml,6,$null,$null,3)
  } else {Write-Host 'Scheduled task check skipped. This account has a real Savepunkt schedule.'}
  Set-ItemProperty -Path $run -Name $login -Value ('"'+$old+'\Savepunkt.exe" --scheduled')
  Invoke-FixtureSetup "$base\portable" 'blocked'
  if(!(Test-Path "$old\Savepunkt.exe") -or (Test-Path "$base\portable\Savepunkt.exe")){throw 'Portable guard'}
  Invoke-FixtureSetup $new 'failedcheck'
  if(!(Test-Path "$old\Savepunkt.exe") -or (Test-Path "$new\Savepunkt.exe") -or (Get-ItemPropertyValue $key InstallLocation).TrimEnd('\') -ne $old){throw 'Verification rollback failed'}
  Write-Host 'Verification rollback OK'
  Invoke-FixtureSetup $new 'moved'
  if((Test-Path "$old\Savepunkt.exe") -or !(Test-Path "$new\Savepunkt.exe") -or (Get-Content "$old\personal.txt") -ne 'keep'){Get-Content "$base\moved.log" -Tail 10;throw "Move failed $base"}
  if((Get-ItemPropertyValue $run $login) -ne ('"'+$new+'\Savepunkt.exe" --scheduled')){throw 'Startup mismatch'}
  if((New-Object -ComObject WScript.Shell).CreateShortcut("$base\icons\Savepunkt.lnk").TargetPath -ne "$new\Savepunkt.exe"){throw 'Shortcut mismatch'}
  if($testTask -and (Get-ScheduledTask -TaskName $task).Actions[0].Execute -ne "$new\Savepunkt.exe"){throw 'Scheduled task was not moved'}
  Invoke-FixtureSetup $new 'inplace'
  if(!(Test-Path "$new\Savepunkt.exe")){throw 'In-place failed'}
  # A development version with a higher number must be replaced as well.
  $higher="$base\higher.exe"
  powershell.exe -NoProfile -Command "Add-Type -OutputType ConsoleApplication -OutputAssembly '$higher' -TypeDefinition '[assembly: System.Reflection.AssemblyFileVersion(""9.0.0.0"")] class P { static void Main() {} }'"
  if((Get-Item $higher).VersionInfo.FileVersion -ne '9.0.0.0'){throw 'Higher version fixture'}
  # Windows may still be scanning the file that was just installed.
  for($try=1;;$try++){
    try{Copy-Item $higher "$new\Savepunkt.exe" -Force -ErrorAction Stop;break}
    catch [IO.IOException]{if($try -ge 20){throw};Start-Sleep -Milliseconds 500}
  }
  Invoke-FixtureSetup $new 'lowerversion'
  if((Get-FileHash "$new\Savepunkt.exe").Hash -ne (Get-FileHash "$repo\bin\Release\net48\Savepunkt.exe").Hash){throw 'Setup kept the higher version'}
  Write-Host 'Replaced a higher version number.'
  Write-Host 'Verified move, portable guard, user file, login, shortcut and in-place upgrade.'
} finally {
  foreach($dir in $new,$old){
    if(Test-Path "$dir\unins000.exe"){Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT /NORESTART' -WindowStyle Hidden -Wait}
  }
  if($testTask){
    $left=Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue
    if($left -and $left.Actions[0].Execute -like "$base\*"){Unregister-ScheduledTask -TaskName $task -Confirm:$false;throw 'Uninstall left the scheduled task'}
    Write-Host 'Scheduled task moved and removed with the fixture.'
  }
  Remove-ItemProperty $run -Name $login -ErrorAction SilentlyContinue
}
