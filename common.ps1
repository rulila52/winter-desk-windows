$ErrorActionPreference='Stop'
$Root=$PSScriptRoot
function Get-Dotnet {
    $portable=Join-Path $Root '.dotnet10\dotnet.exe'
    if(Test-Path -LiteralPath $portable){return $portable}
    $installed=Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if(-not $installed){throw 'Install .NET 10 SDK or run setup-sdk.ps1.'}
    if(-not ((& $installed.Source --list-sdks) -match '^10\.')) {throw 'Install .NET 10 SDK or run setup-sdk.ps1.'}
    return $installed.Source
}
function Invoke-Dotnet([string[]]$Arguments){
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    & (Get-Dotnet) @Arguments
    if($LASTEXITCODE -ne 0){throw ".NET command failed: $LASTEXITCODE"}
}
