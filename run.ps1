param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64')
$ErrorActionPreference='Stop'
$app=Join-Path $PSScriptRoot "out\$Runtime\WinterDesk.exe"
if(-not (Test-Path -LiteralPath $app)){throw 'Build first: .\build.ps1'}
Start-Process -FilePath $app
