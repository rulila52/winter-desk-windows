param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[switch]$Launch)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$tracked=git status --porcelain --untracked-files=no
if($LASTEXITCODE -ne 0){throw 'Not a git checkout.'}
if($tracked){throw 'Tracked changes present. Commit or stash them before updating.'}
git pull --ff-only
if($LASTEXITCODE -ne 0){throw 'Update failed.'}
& "$PSScriptRoot\build.ps1" -Runtime $Runtime
& "$PSScriptRoot\install.ps1" -Runtime $Runtime -Launch:$Launch
