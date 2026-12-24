$ErrorActionPreference='Stop'
$installer=Join-Path $PSScriptRoot 'dotnet-install.ps1'
Invoke-WebRequest -UseBasicParsing https://dot.net/v1/dotnet-install.ps1 -OutFile $installer
& $installer -Channel 10.0 -InstallDir (Join-Path $PSScriptRoot '.dotnet10') -NoPath
if(-not (Test-Path (Join-Path $PSScriptRoot '.dotnet10\dotnet.exe'))){throw 'SDK install did not complete.'}
