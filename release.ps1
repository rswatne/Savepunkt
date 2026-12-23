[CmdletBinding()]
param([switch]$Publish)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
  $v=([xml](Get-Content Savepunkt.csproj -Raw)).SelectSingleNode('//Version').InnerText
  if($v -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
  $folder="artifacts\$v"
  $hashes=Get-Content "$folder\SHA256SUMS.txt"
  $names="Savepunkt-$v.exe","Savepunkt-$v-Setup.exe","Savepunkt-$v-portable.zip","Savepunkt-$v-source.zip"
  function Test-Assets([string]$dir){
    foreach($file in $names){
      $sum=(Get-FileHash "$dir\$file").Hash.ToLower()
      if("$sum  $file" -notin $hashes){throw "Invalid checksum for $file"}
    }
  }
  Test-Assets $folder
  if(!$Publish){Write-Host 'Local checksums OK. No upload.';return}
  if(!(Get-Command gh -ErrorAction SilentlyContinue)){throw 'GitHub CLI required for publication.'}
  $repo='rswatne/Savepunkt'
  $head=git rev-parse HEAD
  if(!$head -or (git status --porcelain)){throw 'Commit and review the release first.'}
  $remote=gh api "repos/$repo/commits/main" --jq .sha
  if($LASTEXITCODE -or $remote -ne $head){throw 'Remote main must match the reviewed commit.'}
  $notes=([regex]::Match((Get-Content CHANGELOG.md -Raw -Encoding utf8),"(?ms)^## $([regex]::Escape($v))\s+(.+?)(?=^## |\z)")).Groups[1].Value.Trim()
  if(!$notes){throw 'Missing changelog entry'}
  $files=($names+'SHA256SUMS.txt') | ForEach-Object {"$folder\$_"}
  gh release create "v$v" --repo $repo --target $head --title "Savepunkt $v" --notes $notes @files
  if($LASTEXITCODE){throw 'Release creation failed'}
  $verify="obj\verify-$([guid]::NewGuid().ToString('N'))"
  gh release download "v$v" --repo $repo --dir $verify
  if($LASTEXITCODE){throw 'Download verification failed'}
  Test-Assets $verify
  if((Get-FileHash "$verify\SHA256SUMS.txt").Hash -ne (Get-FileHash "$folder\SHA256SUMS.txt").Hash){throw 'Checksum file mismatch'}
  Write-Host "Verified release v$v"
} finally {Pop-Location}
