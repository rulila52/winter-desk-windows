param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64')
. "$PSScriptRoot\common.ps1"
$target=Join-Path $Root "out\$Runtime"
Invoke-Dotnet @('publish',"$Root\src\WinterDesk\WinterDesk.csproj",'-c','Release','-r',$Runtime,'--self-contained','true','-o',$target)
if(-not (Test-Path -LiteralPath "$target\WinterDesk.exe")){throw 'No application output.'}
Write-Host "Built: $target\WinterDesk.exe"
