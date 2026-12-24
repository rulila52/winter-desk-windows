param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64')
. "$PSScriptRoot\common.ps1"
Invoke-Dotnet @('run','--project',"$Root\tests\WinterDesk.Tests\WinterDesk.Tests.csproj",'-c','Release')
& "$Root\build.ps1" -Runtime $Runtime
$app=Join-Path $Root "out\$Runtime\WinterDesk.exe"
$proc=Start-Process -FilePath $app -ArgumentList '--smoke-test' -Wait -PassThru -WindowStyle Hidden
Get-Content -LiteralPath (Join-Path $env:TEMP 'winter-desk-smoke.txt')
if($proc.ExitCode -ne 0){throw "Smoke test exit code: $($proc.ExitCode)"}
Copy-Item -LiteralPath (Join-Path $env:TEMP 'winter-desk-preview.png') -Destination "$Root\out\preview.png" -Force
