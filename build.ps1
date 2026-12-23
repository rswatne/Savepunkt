[CmdletBinding()]
param([ValidateSet('Release','Debug','Tests','Demo')][string]$Configuration='Release')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
  dotnet build Savepunkt.csproj --configuration $Configuration --nologo --verbosity quiet
  if ($LASTEXITCODE) {throw "Build failed ($Configuration)"}
} finally { Pop-Location }
