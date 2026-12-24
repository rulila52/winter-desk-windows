param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[switch]$Launch)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$source=Join-Path $root "out\$Runtime"
if(-not (Test-Path -LiteralPath "$source\WinterDesk.exe")){throw 'Build first: .\build.ps1'}
$programs=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
$dest=[IO.Path]::GetFullPath((Join-Path $programs 'WinterDesk'))
if($dest -ne (Join-Path $programs 'WinterDesk')){throw 'Unexpected install path.'}
if((Test-Path $dest) -and -not (Test-Path -LiteralPath "$dest\.winterdesk-install")){throw 'Existing directory is not a Winter Desk installation.'}
$exe=Join-Path $dest 'WinterDesk.exe'
Get-Process -Name WinterDesk -ErrorAction SilentlyContinue | Where-Object{try{$_.Path -eq $exe}catch{$false}} | Stop-Process -ErrorAction Stop
New-Item -ItemType Directory -Force $programs|Out-Null
$stage=Join-Path $programs ('WinterDesk-stage-'+[guid]::NewGuid().ToString('N'))
$backup=Join-Path $programs ('WinterDesk-backup-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $stage|Out-Null
try{
    Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $stage -Recurse -Force
    New-Item -ItemType File -Path "$stage\.winterdesk-install"|Out-Null
    if(Test-Path -LiteralPath $dest){Move-Item -LiteralPath $dest -Destination $backup}
    Move-Item -LiteralPath $stage -Destination $dest
}catch{
    if((Test-Path -LiteralPath $backup) -and -not (Test-Path -LiteralPath $dest)){Move-Item -LiteralPath $backup -Destination $dest}
    throw
}
if((Test-Path -LiteralPath $backup) -and (Test-Path -LiteralPath "$backup\.winterdesk-install") -and [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($backup)) -eq $programs){Remove-Item -LiteralPath $backup -Recurse -Force}
$menu=Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Winter Desk.lnk'
$shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($menu)
$shortcut.TargetPath=$exe;$shortcut.WorkingDirectory=$dest;$shortcut.Save()
Write-Host "Installed: $exe"
if($Launch){Start-Process -FilePath $exe}
