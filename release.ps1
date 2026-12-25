param([string]$PreviousReleaseZip)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\common.ps1"
[xml]$project=Get-Content -LiteralPath "$Root\src\WinterDesk\WinterDesk.csproj" -Raw
$version=[string]($project.Project.PropertyGroup.Version)
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid release version.'}
if([Environment]::Is64BitOperatingSystem -ne $true){throw 'Use a Windows x64 build machine.'}
$out=Join-Path $Root 'out'
New-Item -ItemType Directory -Force -Path $out|Out-Null
$out=[IO.Path]::GetFullPath($out)
$zip=Join-Path $out "WinterDesk-Windows-$version-win-x64.zip"
if(Test-Path -LiteralPath $zip){throw "Release already exists: $zip"}
$stage=Join-Path $out ('release-stage-'+[guid]::NewGuid().ToString('N'))
$verify=Join-Path $out ('release-verify-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage,$verify|Out-Null
$archive=Join-Path $verify 'candidate.zip'
function Clear-GeneratedDirectory([string]$path,[string]$prefix){
    if(!(Test-Path -LiteralPath $path)){return}
    $resolved=(Resolve-Path -LiteralPath $path).Path
    if([IO.Path]::GetDirectoryName($resolved) -ne $out -or !$resolved.StartsWith((Join-Path $out $prefix),[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected cleanup directory: $resolved"}
    if((Get-Item -LiteralPath $resolved -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected directory link'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
try{
    # Full tests and a fresh self-contained publish go in the release staging folder.
    & "$Root\test.ps1" -Runtime win-x64 -OutputDirectory (Join-Path $stage 'app')
    foreach($name in @('install.ps1','uninstall.ps1','Install.cmd','Uninstall.cmd')){Copy-Item -LiteralPath (Join-Path $Root $name) -Destination $stage}
    Copy-Item -LiteralPath "$Root\README-release.txt" -Destination (Join-Path $stage 'README.txt')
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
    $z=[IO.Compression.ZipFile]::OpenRead($archive)
    try{
        $names=@($z.Entries|ForEach-Object{$_.FullName.Replace('\','/')})
        foreach($name in @('app/WinterDesk.exe','app/WinterDesk.dll','app/coreclr.dll','app/hostpolicy.dll','install.ps1','uninstall.ps1','Install.cmd','Uninstall.cmd','README.txt')){
            if($names -cnotcontains $name){throw "Missing release entry: $name"}
        }
        foreach($name in $names){
            if($name -match '(^|/)\.\.?(/|$)' -or $name -match '^[\\/]|^[A-Za-z]:' -or ($name -notlike 'app/*' -and $name -notin @('install.ps1','uninstall.ps1','Install.cmd','Uninstall.cmd','README.txt'))){throw "Unexpected entry: $name"}
        }
    }finally{$z.Dispose()}
    [IO.Compression.ZipFile]::ExtractToDirectory($archive,(Join-Path $verify 'package'))
    # Exercise the actual packaged scripts with isolated fake user directories;
    # -Launch is deliberately omitted, real settings and installed app are untouched.
    $oldLocal=$env:LOCALAPPDATA; $oldRoaming=$env:APPDATA
    try{
        $env:LOCALAPPDATA=Join-Path $verify 'local'
        $env:APPDATA=Join-Path $verify 'roaming'
        New-Item -ItemType Directory -Force -Path (Join-Path $env:LOCALAPPDATA 'WinterDesk')|Out-Null
        $sentinel=Join-Path $env:LOCALAPPDATA 'WinterDesk\settings.json'
        Set-Content -LiteralPath $sentinel -Value '{"sentinel":true}'
        $package=Join-Path $verify 'package'
        $installed=Join-Path $env:LOCALAPPDATA 'Programs\WinterDesk'
        $shortcut=Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Winter Desk.lnk'
        if($PreviousReleaseZip){
            $previous=(Resolve-Path -LiteralPath $PreviousReleaseZip).Path
            if($previous -eq $zip){throw "Previous release cannot be the target ZIP"}
            $previousPackage=Join-Path $verify "previous-package"
            [IO.Compression.ZipFile]::ExtractToDirectory($previous,$previousPackage)
            & "$previousPackage\install.ps1"
            if(!(Test-Path -LiteralPath "$installed\WinterDesk.dll")){throw "Previous release install failed"}
            $oldHash=(Get-FileHash -LiteralPath "$installed\WinterDesk.dll").Hash
            Write-Host "PASS: previous release installed in isolated user directory."
        }
        & "$package\install.ps1"
        if($PreviousReleaseZip -and ((Get-FileHash -LiteralPath "$installed\WinterDesk.dll").Hash -eq $oldHash)){throw "Upgrade did not replace previous DLL"}
        if((Get-FileHash -LiteralPath "$installed\WinterDesk.dll").Hash -ne (Get-FileHash -LiteralPath "$package\app\WinterDesk.dll").Hash){throw "Installed DLL differs from release package"}
        if(!(Test-Path -LiteralPath "$installed\.winterdesk-install") -or !(Test-Path -LiteralPath "$installed\WinterDesk.exe") -or !(Test-Path -LiteralPath $shortcut)){throw 'Installer smoke failed'}
        & "$package\install.ps1"
        if(!(Test-Path -LiteralPath "$installed\WinterDesk.exe")){throw 'Update smoke failed'}
        & "$package\uninstall.ps1"
        if((Test-Path -LiteralPath $installed) -or (Test-Path -LiteralPath $shortcut) -or !(Test-Path -LiteralPath $sentinel)){throw 'Uninstall smoke failed'}
        if((Get-Content -LiteralPath $sentinel -Raw).Trim() -ne '{"sentinel":true}'){throw 'User settings changed'}
        Write-Host 'PASS: isolated install, update, uninstall, settings preserved; no UI launched.'
    }finally{$env:LOCALAPPDATA=$oldLocal;$env:APPDATA=$oldRoaming}
    Move-Item -LiteralPath $archive -Destination $zip
    Get-Item -LiteralPath $zip|Select-Object FullName,Length
    Get-FileHash -LiteralPath $zip -Algorithm SHA256
}finally{
    Clear-GeneratedDirectory $stage 'release-stage-'
    Clear-GeneratedDirectory $verify 'release-verify-'
}
