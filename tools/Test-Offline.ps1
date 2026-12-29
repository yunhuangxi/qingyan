#Requires -Version 7.0
# Replays a harmless dual-engine test with Defender integration and network updates disabled.
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
$binary=(Resolve-Path -LiteralPath (Join-Path $Folder '清晏.exe')).Path
$test=(New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('..\artifacts\offline-'+[guid]::NewGuid().ToString('N')))).FullName
$old=$env:QY_TEST_APP
$oldLocal=$env:LOCALAPPDATA
try{
    $env:QY_TEST_APP=$binary
    $env:LOCALAPPDATA=$test
    $script=@'
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$a=[Reflection.Assembly]::LoadFrom($env:QY_TEST_APP)
$publicAndPrivate=[Reflection.BindingFlags]'Static,Public,NonPublic'
function Invoke-QyCheck([string]$type,[string]$name,[object[]]$params){
    for($i=0;$i -lt $params.Length;$i++){
        if($null -ne $params[$i]){$params[$i]=$params[$i].PSObject.BaseObject}
    }
    $a.GetType($type).GetMethod($name,$publicAndPrivate).Invoke($null,$params)
}
$script:passed=0
function Assert-QyCheck([bool]$ok,[string]$name){
    if(!$ok){throw "FAIL $name"}
    [Console]::WriteLine("PASS "+$name)
    $script:passed++
}
$opt=[Options]::new()
$opt.JointDefender=$false
$opt.UseClam=$false
$opt.Tray=$false
$opt.UpdateBeforeScan=$false
$opt.AIEnabled=$false
$opt.RequestAdmin=$false
[C]::Save($opt)
$job=[Work]::new()
$dir=(New-Item -ItemType Directory -Path (Join-Path $env:LOCALAPPDATA 'local-only')).FullName
$suspect=Join-Path $dir '无害自检 17.txt'
$clean=Join-Path $dir 'control.txt'
$marker='QINGYAN-LOCAL-SCAN-CHECK-17'
[IO.File]::WriteAllText($suspect,$marker)
[IO.File]::WriteAllText($clean,'clean control')
function Read-QyReport {
    Invoke-QyCheck LocalScan Scan @(3,$dir,$opt,$job,$false)
}
$r=Read-QyReport
Assert-QyCheck ($r.Checked -eq 2 -and $r.Complete -and $r.Skipped -eq 0) 'offline directory'
Assert-QyCheck ($r.Items.Count -eq 1 -and $r.Items[0].Engine -eq 'SHA-256 + YARA-X' -and $r.Items[0].Path -eq $suspect) 'merged self-test hit and clean control'
Assert-QyCheck ($r.Notes.Count -eq 2 -and $r.Updated -eq '' -and !(Test-Path ([C]::Data('local-db.try')))) 'no optional engines or downloads'
$saved=$r.Items[0]
$stamp=[IO.File]::GetLastWriteTimeUtc($suspect)
[IO.File]::WriteAllText($suspect,'X'+$marker.Substring(1))
[IO.File]::SetLastWriteTimeUtc($suspect,$stamp)
$rejected=$false
try{Invoke-QyCheck Vault HandleThreat @($saved,$true,$job)}catch{$rejected=$true}
Assert-QyCheck ($rejected -and [IO.File]::Exists($suspect)) 'same-size edit never removed'
[IO.File]::WriteAllText($suspect,$marker)
$r=Read-QyReport
Invoke-QyCheck Vault HandleThreat @($r.Items[0],$false,$job)
$row=Invoke-QyCheck Vault Isolated @()
Assert-QyCheck (![IO.File]::Exists($suspect) -and $row.Path -eq $suspect) 'quarantine'
$store=Join-Path ([C]::Root) ('isolation\'+$row.Key+'.qvi')
$bytes=[IO.File]::ReadAllBytes($store)
Assert-QyCheck (![Text.Encoding]::ASCII.GetString($bytes).Contains($marker)) 'no plaintext in isolation'
[IO.File]::WriteAllText($suspect,'new file')
$rejected=$false
try{Invoke-QyCheck Vault FromIsolation @($row,$false,$job)}catch{$rejected=$true}
Assert-QyCheck ($rejected -and [IO.File]::ReadAllText($suspect) -eq 'new file') 'restore refuses to overwrite'
[IO.File]::Move($suspect,(Join-Path $dir 'new.txt'))
Invoke-QyCheck Vault FromIsolation @($row,$false,$job)
Assert-QyCheck ([IO.File]::ReadAllText($suspect) -eq $marker -and ![IO.File]::Exists($store)) 'restore and verify'
[C]::Write([C]::Data('local-v1.qdb'),'invalid')
$r=Read-QyReport
Assert-QyCheck ($r.Items.Count -eq 1 -and $r.Items[0].Engine -eq 'SHA-256 + YARA-X') 'bad update falls back to bundled database'
Invoke-QyCheck Vault HandleThreat @($r.Items[0],$true,$job)
Assert-QyCheck (![IO.File]::Exists($suspect) -and [IO.File]::ReadAllText($clean) -eq 'clean control') 'remove explicit fixture only'
$opt.UseClam=$true
$r=Read-QyReport
Assert-QyCheck ($r.Errors -gt 0 -and !$r.Complete -and $r.Hits -eq 0 -and $r.Checked -eq 2) 'missing optional engine is visible'
$job.Stop=$true
$stopped=$false
try{Read-QyReport | Out-Null}catch{$stopped=$_.Exception.GetBaseException() -is [OperationCanceledException]}
Assert-QyCheck $stopped 'cancellation'
[Console]::WriteLine("PASS offline total $script:passed")
'@
    $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
    & "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -EncodedCommand $encoded
    if($LASTEXITCODE){throw 'Offline tests failed'}
}finally{
    $env:QY_TEST_APP=$old
    $env:LOCALAPPDATA=$oldLocal
}
