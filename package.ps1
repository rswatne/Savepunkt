[CmdletBinding()]
param([switch]$PortableOnly,[string]$Compiler)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
  & "$PSScriptRoot\build.ps1"
  $exe=Get-Item 'bin\Release\net48\Savepunkt.exe'
  $version=([xml](Get-Content Savepunkt.csproj -Raw)).SelectSingleNode('//Version').InnerText
  if($version -notmatch '^\d+\.\d+\.\d+$' -or $exe.VersionInfo.FileVersion -ne "$version.0"){throw 'Version mismatch'}
  $name="Savepunkt-$version"
  $out=Join-Path $PSScriptRoot "artifacts\$version"
  if($PortableOnly){$out=Join-Path $out "portable-only"}
  $unpacked=Join-Path $out "$name-portable"
  if(Test-Path -LiteralPath $unpacked){
    $known="$name.exe",'LICENSE','Data','Data\Savepunkt.portable' | ForEach-Object {Join-Path $unpacked $_}
    $extra=Get-ChildItem -LiteralPath $unpacked -Recurse -Force | Where-Object {$_.FullName -notin $known}
    if($extra){throw "$unpacked contains other files, such as portable settings. Move the folder before packaging."}
  }
  $stage=Join-Path $PSScriptRoot ('obj\package-'+[guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory -Force $out,"$stage\Data" | Out-Null
  Copy-Item -LiteralPath $exe.FullName -Destination "$stage\$name.exe"
  Copy-Item LICENSE $stage
  New-Item -ItemType File "$stage\Data\Savepunkt.portable" | Out-Null
  Compress-Archive -Path "$stage\*" -DestinationPath "$out\$name-portable.zip" -Force
  Expand-Archive -LiteralPath "$out\$name-portable.zip" -DestinationPath $unpacked -Force
  if($PortableOnly){Write-Host "$out\$name-portable.zip";return}
  Copy-Item $exe.FullName "$out\$name.exe"
  if(!$Compiler){
    $Compiler=@((Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
      "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
      "$HOME\AppData\Local\Programs\Inno Setup 6\ISCC.exe",
      "C:\Program Files (x86)\Inno Setup 6\ISCC.exe") | Where-Object {$_ -and (Test-Path -LiteralPath $_)} | Select-Object -First 1
  }
  if(!$Compiler){throw 'Install Inno Setup 6 or specify -Compiler.'}
  & $Compiler /Q /DMoveChild "/O$PSScriptRoot\obj" "/DVersion=$version" Installer\Savepunkt.iss
  if($LASTEXITCODE){throw 'Migration installer build failed'}
  & $Compiler /Q "/DVersion=$version" Installer\Savepunkt.iss
  if($LASTEXITCODE){throw 'Inno Setup failed'}
  $source=@('App.cs','MainWindow.xaml.cs','App.xaml','MainWindow.xaml','Savepunkt.csproj','LICENSE','README.md','CHANGELOG.md','PROJECT.md','ROADMAP.md','AGENTS.md','.gitignore','.gitattributes','test.ps1','build.ps1','package.ps1','release.ps1','Resources\db','Resources\applications.json','Resources\Savepunkt.ico','Installer\Savepunkt.iss','Installer\Migration.iss','Installer\MoveWizard.iss','Tools\IconMaker.cs','Tests\Migration.ps1')
  foreach($dir in 'Core','Features','Tests','Views','Themes','docs'){
    $source+=Get-ChildItem -File $dir | Where-Object {$_.Extension -in '.cs','.xaml','.png','.svg'} | ForEach-Object {Join-Path $dir $_.Name}
  }
  $sourceRoot=Join-Path $stage 'source'
  foreach($item in $source){
    $target=Join-Path $sourceRoot $item
    New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
    Copy-Item -LiteralPath $item -Destination $target
  }
  Compress-Archive -Path "$sourceRoot\*" -DestinationPath "$out\$name-source.zip" -Force
  $files="$name.exe","$name-Setup.exe","$name-portable.zip","$name-source.zip"
  $sums=$files | ForEach-Object { (Get-FileHash "$out\$_" -Algorithm SHA256).Hash.ToLower()+"  $_" }
  [IO.File]::WriteAllText("$out\SHA256SUMS.txt",($sums -join "`n")+"`n",[Text.Encoding]::ASCII)
  Write-Host "Built $out"
} finally {
  if($stage -and (Test-Path -LiteralPath $stage)){
    $actual=(Resolve-Path -LiteralPath $stage).Path
    if($actual -eq $stage -and (Split-Path $actual) -eq (Join-Path $PSScriptRoot 'obj') -and (Split-Path $actual -Leaf) -match '^package-[a-f0-9]{32}$'){
      Remove-Item -LiteralPath $actual -Recurse -Force
    }
  }
  Pop-Location
}
