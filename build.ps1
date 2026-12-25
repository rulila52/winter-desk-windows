param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[string]$OutputDirectory)
. "$PSScriptRoot\common.ps1"
$target=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $Root "out\$Runtime"}
Invoke-Dotnet @('publish',"$Root\src\WinterDesk\WinterDesk.csproj",'-c','Release','-r',$Runtime,'--self-contained','true','-o',$target,'--disable-build-servers','-m:1','-p:UseSharedCompilation=false')
if(-not (Test-Path -LiteralPath "$target\WinterDesk.exe")){throw 'No application output.'}
Write-Host "Built: $target\WinterDesk.exe"
