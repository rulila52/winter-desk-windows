$ErrorActionPreference='Stop'
$programs=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
$dest=[IO.Path]::GetFullPath((Join-Path $programs 'WinterDesk'))
$exe=Join-Path $dest 'WinterDesk.exe'
if($dest -ne (Join-Path $programs 'WinterDesk')){throw 'Unexpected install path.'}
if(-not (Test-Path -LiteralPath $dest)){Write-Host 'Winter Desk is not installed.';return}
if(-not (Test-Path -LiteralPath "$dest\.winterdesk-install" -PathType Leaf)){throw 'Install marker missing; refusing deletion.'}
$resolved=(Resolve-Path -LiteralPath $dest).Path
if($resolved -ne $dest -or [IO.Path]::GetDirectoryName($resolved) -ne $programs){throw 'Unexpected resolved install path.'}
foreach($path in @($programs,$dest)){if((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unsafe install directory.'}}
if(Get-ChildItem -LiteralPath $dest -Recurse -Force | Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint} | Select-Object -First 1){throw 'Install folder contains a link; refusing deletion.'}
foreach($process in @(Get-Process -Name WinterDesk -ErrorAction SilentlyContinue|Where-Object{try{$_.Path -eq $exe}catch{$false}})){
    Stop-Process -InputObject $process -ErrorAction Stop
    if(-not $process.WaitForExit(5000)){throw 'The installed Winter Desk did not stop.'}
}
$menu=Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Winter Desk.lnk'
if(Test-Path -LiteralPath $menu){
    $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($menu)
    if($shortcut.TargetPath -eq $exe){Remove-Item -LiteralPath $menu -Force}
}
$run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$value=$null
if(Test-Path -LiteralPath $run){
    $key=Get-Item -LiteralPath $run
    try{$value=$key.GetValue('WinterDesk',$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)}finally{$key.Dispose()}
}
if($value -eq ('"'+$exe+'" --background') -or $value -eq ('"'+$exe+'"')){Remove-ItemProperty -Path $run -Name 'WinterDesk'}
$resolved=(Resolve-Path -LiteralPath $dest).Path
if($resolved -ne $dest -or [IO.Path]::GetDirectoryName($resolved) -ne $programs){throw 'Unexpected resolved install path.'}
Remove-Item -LiteralPath $resolved -Recurse -Force
Write-Host 'Uninstalled. Personal decorations are preserved in LocalAppData\WinterDesk.'
