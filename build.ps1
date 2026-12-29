#Requires -Version 7.0
# Build from the repository root. No installation or elevation required.
[CmdletBinding()]
param([string]$VSRoot, [string]$SdkVersion)
$ErrorActionPreference='Stop'
if(!$IsWindows -or ![Environment]::Is64BitProcess){throw 'Use 64-bit PowerShell 7 on Windows.'}
Push-Location -LiteralPath $PSScriptRoot
try {
    $pf86=[Environment]::GetFolderPath('ProgramFilesX86')
    if(!$VSRoot){
        $where=Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
        if(!(Test-Path -LiteralPath $where)){throw 'Install Visual Studio Build Tools or pass -VSRoot.'}
        $VSRoot=& $where -latest -products '*' -prerelease -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 Microsoft.Component.MSBuild -property installationPath
    }
    if(!$VSRoot){throw 'MSBuild and the MSVC x86/x64 toolchain are required.'}
    $csc=Join-Path $VSRoot 'MSBuild\Current\Bin\Roslyn\csc.exe'
    $vc=Join-Path $VSRoot 'VC\Auxiliary\Build\vcvars32.bat'
    $fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $metadata=Join-Path $pf86 'Windows Kits\10\UnionMetadata'
    if(!$SdkVersion){
        $SdkVersion=Get-ChildItem -LiteralPath $metadata -Directory |
            Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Windows.winmd')) } |
            Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
    }
    if(!$SdkVersion){throw 'Install a Windows 10 or 11 SDK with Windows.winmd.'}
    $winmd=Join-Path $metadata "$SdkVersion\Windows.winmd"
    foreach($file in @($csc,$vc,$winmd,"$fw\WPF\PresentationFramework.dll")){
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing prerequisite $file"}
    }
    $work='artifacts\'+[guid]::NewGuid().ToString('N')
    $release=(New-Item -ItemType Directory -Path "$work\release\清晏").FullName
    $obj= (New-Item -ItemType Directory -Path "$work\obj").FullName
    # The upstream runtime is distributed unchanged and verified both here and at launch.
    $yrZip=Join-Path $PSScriptRoot 'artifacts\engines17\yara-x-v1.25.0-x86_64-pc-windows-msvc.zip'
    if(!(Test-Path -LiteralPath $yrZip)){
        [void](New-Item -ItemType Directory -Path (Split-Path $yrZip) -Force)
        Invoke-WebRequest -Uri 'https://github.com/VirusTotal/yara-x/releases/download/v1.25.0/yara-x-v1.25.0-x86_64-pc-windows-msvc.zip' -OutFile "$obj\yr.zip"
        $yrZip="$obj\yr.zip"
    }
    if((Get-FileHash -LiteralPath $yrZip).Hash -ne '9798c3bcb81652df005f00b9b72e92732c998e925a2973dbd2558ad6f5ccc0ea'){throw 'Unexpected YARA-X archive'}
    $zipFile=[IO.Compression.ZipFile]::OpenRead($yrZip)
    try{[IO.Compression.ZipFileExtensions]::ExtractToFile($zipFile.GetEntry('yr.exe'),"$release\yr.exe")}finally{$zipFile.Dispose()}
    Copy-Item -LiteralPath 'resources/Engine-Notices.txt' -Destination $release
    # Ask the vendor's environment script for compiler paths without changing the parent process.
    $environment=& $env:ComSpec /d /c ('call "'+$vc+'" >nul && set')
    if($LASTEXITCODE){throw 'VC environment initialization failed.'}
    $buildEnv=@{}
    foreach($pair in $environment){
        if($pair -match '^(Path|LIB|LIBPATH|INCLUDE|WindowsSdkDir|WindowsSDKVersion|VCToolsInstallDir)=(.*)$'){
            $buildEnv[$Matches[1]]=$Matches[2]
        }
    }
    function Invoke-QingyanCompiler([string]$Name,[string[]]$Arguments){
        $compiler=$buildEnv['Path'].Split(';') | Where-Object {$_} |
            ForEach-Object {Join-Path $_ $Name} | Where-Object {Test-Path -LiteralPath $_ -PathType Leaf} |
            Select-Object -First 1
        if(!$compiler){throw "Missing compiler $Name"}
        $info=[Diagnostics.ProcessStartInfo]::new($compiler)
        $info.WorkingDirectory=$PSScriptRoot
        $info.UseShellExecute=$false
        $info.CreateNoWindow=$true
        foreach($key in $buildEnv.Keys){$info.Environment[$key]=$buildEnv[$key]}
        foreach($argument in $Arguments){$info.ArgumentList.Add($argument)}
        $p=[Diagnostics.Process]::Start($info)
        try{$p.WaitForExit();if($p.ExitCode){throw "$Name failed with exit code $($p.ExitCode)"}}finally{$p.Dispose()}
    }
    Invoke-QingyanCompiler 'rc.exe' @('/nologo','/fo',"$obj\tray.res",'src\Resident.rc')
    Invoke-QingyanCompiler 'cl.exe' @('/nologo','/utf-8','/EHsc','/O2','/guard:cf','/MT','/std:c++20','/permissive-',"/Fo:$obj\resident.obj",'src\Resident.cpp',"$obj\tray.res",'/link','/SUBSYSTEM:WINDOWS','/DYNAMICBASE','/NXCOMPAT','/GUARD:CF',"/OUT:$obj\Tray.exe",'User32.lib','Advapi32.lib','Shell32.lib','WindowsApp.lib','Wevtapi.lib')
    Copy-Item -LiteralPath "$obj\Tray.exe" -Destination "$release\清晏守护.exe"
    $refs=@('System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Runtime.WindowsRuntime.dll','System.Runtime.InteropServices.WindowsRuntime.dll','System.Runtime.dll','System.Threading.Tasks.dll','System.dll','Microsoft.VisualBasic.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Management.dll','System.Web.Extensions.dll','System.Xaml.dll','Microsoft.CSharp.dll','System.Xml.dll','System.Xml.Linq.dll','System.Security.dll','System.ServiceProcess.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
    $r=@('/nologo','/langversion:latest','/codepage:65001','/optimize+','/unsafe+','/deterministic+','/platform:anycpu','/win32manifest:src/manifest.xml','/utf8output')
    foreach($ref in $refs){$r+="/reference:$fw\$ref"}
    $r+='/resource:resources/offline.qdb,offline.qdb'
    $r+='/resource:resources/clamav-1.5.5.sha256,clam.manifest'
    $r+='/resource:resources/Jade128.png,jade'
    $r+='/resource:resources/Lake.png,lake'
    $r+='/resource:resources/Overture.jpg,overture'
    $r+=@("/reference:$winmd",'/win32icon:resources/Qingyan.ico','/resource:src/styles.xaml,theme','/target:winexe','/main:MainApp',"/out:$release\清晏.exe")
    & $csc @r 'src\*.cs'
    if($LASTEXITCODE){throw 'C# compilation failed.'}
    foreach($font in @('JetBrainsMono-Regular.ttf','QingyanSerif.ttf','JetBrainsMono-OFL.txt','NotoSerifSC-OFL.txt')){
        Copy-Item -LiteralPath "resources\$font" -Destination $release
    }
    $app=(Get-Item -LiteralPath "$release\清晏.exe").VersionInfo.FileVersion
    $tray=(Get-Item -LiteralPath "$release\清晏守护.exe").VersionInfo.FileVersion
    if($app -ne $tray){throw 'Application and tray versions differ.'}
    $version=([version]$app).ToString(3)
    $zip=Join-Path $PSScriptRoot "$work\Qingyan-$version-Windows.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($release,$zip,[IO.Compression.CompressionLevel]::Optimal,$true,[Text.Encoding]::UTF8)
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,(Join-Path $PSScriptRoot "$work\verify"),[Text.Encoding]::UTF8)
    $verified=Join-Path $PSScriptRoot "$work\verify\清晏"
    if(@(Get-ChildItem -File -LiteralPath $verified).Count -ne 8){throw 'Unexpected package contents.'}
    foreach($file in (Get-ChildItem -File -LiteralPath $release)){
        if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $verified $file.Name)).Hash){throw "Archive mismatch $($file.Name)"}
    }
    Write-Host "ZIP  $zip"
    Write-Host "SHA256 $((Get-FileHash -LiteralPath $zip).Hash)"
} finally {
    Pop-Location
}
