param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[string]$OutputDirectory)
. "$PSScriptRoot\common.ps1"
Invoke-Dotnet @('run','--project',"$Root\tests\WinterDesk.Tests\WinterDesk.Tests.csproj",'-c','Release')
$target=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $Root "out\$Runtime"}
& "$Root\build.ps1" -Runtime $Runtime -OutputDirectory $target
$app=Join-Path $target 'WinterDesk.exe'
function Invoke-Smoke([string]$Flag,[string]$Log){
    $before=Get-Date
    $proc=Start-Process -FilePath $app -ArgumentList $Flag -PassThru -WindowStyle Hidden
    if(-not $proc.WaitForExit(60000)){Stop-Process -Id $proc.Id -ErrorAction SilentlyContinue;throw "Smoke timed out: $Flag"}
    $logPath=Join-Path $env:TEMP $Log
    if((Test-Path -LiteralPath $logPath) -and (Get-Item -LiteralPath $logPath).LastWriteTime -ge $before){Get-Content -LiteralPath $logPath}
    else{throw "No fresh smoke output: $Flag (exit $($proc.ExitCode))"}
    if($proc.ExitCode -ne 0){throw "Smoke test $Flag exit code: $($proc.ExitCode)"}
}
Invoke-Smoke '--gpu-host-smoke-test' 'winter-desk-gpu-host-smoke.txt'
Invoke-Smoke '--smoke-test' 'winter-desk-smoke.txt'
Invoke-Smoke '--panel-smoke-test' 'winter-desk-panel-smoke.txt'
Copy-Item -LiteralPath (Join-Path $env:TEMP 'winter-desk-preview.png') -Destination "$Root\out\preview.png" -Force
