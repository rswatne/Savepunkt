[CmdletBinding()]
param([switch]$Visual)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\build.ps1" -Configuration Tests
$base=[IO.Path]::GetFullPath([Environment]::GetFolderPath('LocalApplicationData'))
$testRoot=Join-Path $base ('sp-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $testRoot | Out-Null
Push-Location $testRoot
try {
  & "$PSScriptRoot\bin\Tests\net48\Savepunkt.exe" test
  if ($LASTEXITCODE) {throw 'Regression tests failed'}
  if ($Visual) {
    & "$PSScriptRoot\build.ps1" -Configuration Demo
    New-Item -ItemType Directory -Path outputs | Out-Null
    foreach($mode in 'light','dark'){
      & "$PSScriptRoot\bin\Demo\net48\Savepunkt.exe" $mode
      if($LASTEXITCODE){throw "Demo failed ($mode)"}
      $actual="outputs\Savepunkt-1.0-$mode.png"
      $reference="$PSScriptRoot\docs\Savepunkt-1.4.0-$mode.png"
      if((Get-FileHash $actual).Hash -ne (Get-FileHash $reference).Hash){throw "Review $mode rendering on this PC. Pixel output depends on fonts and DPI."}
      if((Get-FileHash "outputs\Library-$mode.png").Hash -ne (Get-FileHash "$PSScriptRoot\docs\Library-1.4.0-$mode.png").Hash){throw "Review library rendering in $mode"}
      if((Get-FileHash "outputs\Find-games-$mode.png").Hash -ne (Get-FileHash "$PSScriptRoot\docs\Find-games-$mode.png").Hash){throw "Review Find games in $mode"}
      Write-Host "$mode matches the 1.4.0 demos"
    }
  }
} finally {
  Pop-Location
  $resolved=(Resolve-Path -LiteralPath $testRoot).Path
  if ($resolved -eq $testRoot -and (Split-Path $resolved -Leaf) -match '^sp-[a-f0-9]{10}$' -and $resolved.StartsWith($base,[StringComparison]::OrdinalIgnoreCase)){
    Remove-Item -LiteralPath $resolved -Recurse -Force
  }
}
