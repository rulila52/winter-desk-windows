param([ValidateSet('win-x64','win-arm64')][string]$Runtime='win-x64',[switch]$Launch)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$source=Join-Path $root 'app'
if(-not (Test-Path -LiteralPath "$source\WinterDesk.exe")){$source=Join-Path $root "out\$Runtime"}
if(-not (Test-Path -LiteralPath "$source\WinterDesk.exe")){throw 'Application files missing. Extract the entire release ZIP or build from source.'}
$programs=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
$dest=[IO.Path]::GetFullPath((Join-Path $programs 'WinterDesk'))
if($dest -ne (Join-Path $programs 'WinterDesk')){throw 'Unexpected install path.'}
function Assert-PlainDirectory([string]$path){
    if(Test-Path -LiteralPath $path){
        $item=Get-Item -LiteralPath $path -Force
        if(-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Unsafe directory: $path"}
    }
}
Assert-PlainDirectory $programs; Assert-PlainDirectory $dest; Assert-PlainDirectory $source
if((Test-Path -LiteralPath $dest) -and -not (Test-Path -LiteralPath "$dest\.winterdesk-install" -PathType Leaf)){throw 'Existing directory is not a Winter Desk installation.'}
if((Test-Path -LiteralPath $dest) -and (Get-ChildItem -LiteralPath $dest -Recurse -Force | Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint} | Select-Object -First 1)){throw 'Install folder contains a link; refusing replacement.'}
$exe=Join-Path $dest 'WinterDesk.exe'
$running=@(Get-Process -Name WinterDesk -ErrorAction SilentlyContinue)
if($Launch){foreach($process in $running){if($process.Path -and $process.Path -ne $exe){throw 'Quit the running Winter Desk preview from its tray icon before installing.'}}}
foreach($process in $running | Where-Object{try{$_.Path -eq $exe}catch{$false}}){
    Stop-Process -InputObject $process -ErrorAction Stop
    if(-not $process.WaitForExit(5000)){throw 'The installed Winter Desk did not stop.'}
}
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
$null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $menu)
$shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($menu)
$shortcut.TargetPath=$exe;$shortcut.WorkingDirectory=$dest;$shortcut.Save()
Write-Host "Installed: $exe"
if($Launch){Start-Process -FilePath $exe}
