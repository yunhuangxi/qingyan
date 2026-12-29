#Requires -Version 7.0
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath (Join-Path $Folder '清晏.exe')).Path
$tools=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $tools -latest -products '*' -prerelease -requires Microsoft.Component.MSBuild -property installationPath
$csc=Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$work=(New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('..\artifacts\check-'+[guid]::NewGuid().ToString('N')))).FullName
$runner=Join-Path $work 'QyFixture.exe'
$refs=@('System.dll','System.Core.dll','System.Xaml.dll','System.Xml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$parameters=@('/nologo','/langversion:latest','/codepage:65001',"/out:$runner","/reference:$binary")
foreach($ref in $refs){$parameters+="/reference:$framework\$ref"}
& $csc @parameters (Join-Path $PSScriptRoot 'ProtectionCheck.cs')
if($LASTEXITCODE){throw 'Test compilation failed.'}
$old=$env:QY_TEST_APP
try{
    $env:QY_TEST_APP=$binary
    & $runner
    if($LASTEXITCODE){throw 'Protection checks failed.'}
} finally {
    $env:QY_TEST_APP=$old
}
