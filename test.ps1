param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[string]$OutputDirectory)
. "$PSScriptRoot\common.ps1"
Invoke-Dotnet @('run','--project',"$Root\tests\WinterDesk.Tests\WinterDesk.Tests.csproj",'-c','Release','--disable-build-servers','-p:UseSharedCompilation=false')
$target=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $Root "out\$Runtime"}
& "$Root\build.ps1" -Runtime $Runtime -OutputDirectory $target
$app=Join-Path $target 'WinterDesk.exe'
function Invoke-Smoke([string]$Flag,[string]$Log){
    $logPath=Join-Path $env:TEMP $Log
    for($attempt=1;$attempt -le 2;$attempt++){
        $before=Get-Date
        $proc=Start-Process -FilePath $app -ArgumentList $Flag -PassThru -WindowStyle Hidden
        if(-not $proc.WaitForExit(60000)){Stop-Process -Id $proc.Id -ErrorAction SilentlyContinue;throw "Smoke timed out: $Flag"}
        $fresh=(Test-Path -LiteralPath $logPath) -and (Get-Item -LiteralPath $logPath).LastWriteTime -ge $before
        if($fresh){Get-Content -LiteralPath $logPath}
        elseif($proc.ExitCode -eq -1073741819 -and $attempt -eq 1){Write-Warning "Process failed before smoke report (0xC0000005); retrying once: $Flag";Start-Sleep -Seconds 2;continue}
        else{throw "No fresh smoke output: $Flag (exit $($proc.ExitCode))"}
        if($proc.ExitCode -ne 0){throw "Smoke test $Flag exit code: $($proc.ExitCode)"}
        return
    }
}
Invoke-Smoke '--gpu-host-smoke-test' 'winter-desk-gpu-host-smoke.txt'
Invoke-Smoke '--smoke-test' 'winter-desk-smoke.txt'
Invoke-Smoke '--panel-smoke-test' 'winter-desk-panel-smoke.txt'
Copy-Item -LiteralPath (Join-Path $env:TEMP 'winter-desk-preview.png') -Destination "$Root\out\preview.png" -Force
