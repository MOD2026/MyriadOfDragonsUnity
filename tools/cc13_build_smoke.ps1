param([string]$Tag="x")
Set-Location (Split-Path $PSScriptRoot -Parent)
if(Get-Process Unity -EA SilentlyContinue){"unity busy";exit 3}
$q="artifacts\unity_queue.txt"; $keep=@(); if(Test-Path $q){$keep=Get-Content $q}
"cc13 player build + smoke $Tag $(Get-Date -f s)" | Set-Content $q
$unity="C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe"
$h=(git rev-parse --short HEAD)
$log="artifacts\cc13_build_$Tag.log"
$p=Start-Process $unity -ArgumentList '-batchmode','-projectPath',"`"$PWD`"",'-executeMethod','MyriadOfDragons.Editor.WhWindowsPlayerBuild.BuildWindows64ReleaseDemo','-quit','-logFile',"`"$PWD\$log`"" -WindowStyle Hidden -PassThru
$dl=(Get-Date).AddMinutes(40)
while(-not $p.HasExited -and (Get-Date) -lt $dl){Start-Sleep 20; if(Test-Path $log){if(((Get-Date)-(Get-Item $log).LastWriteTime).TotalMinutes -gt 12){"BUILD STALL";break}}}
"build exited $($p.HasExited) code $($p.ExitCode)"
Select-String -Path $log -Pattern "error CS" | Select -First 8 | % {$_.Line.Substring(0,[Math]::Min(220,$_.Line.Length))}
$exe="Builds\Windows64Demo\MyriadOfDragons.exe"
if($p.ExitCode -ne 0 -or -not (Test-Path $exe)){ "BUILD FAILED (exit $($p.ExitCode)): not running a stale exe"; $keep | Set-Content $q; exit 1 }
$dest="C:\Users\zihan\Builds\MyriadReview_$h"
if(Test-Path $dest){Remove-Item $dest -Recurse -Force}
Copy-Item "Builds\Windows64Demo" $dest -Recurse
$pl="$env:USERPROFILE\AppData\Local\..\LocalLow\DefaultCompany\Myriad of Dragons"
Remove-Item "$pl\smoke_report.txt" -EA SilentlyContinue
$g=Start-Process "$dest\MyriadOfDragons.exe" -ArgumentList '-smoke','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080' -PassThru
$dl=(Get-Date).AddMinutes(8)
while(-not $g.HasExited -and (Get-Date) -lt $dl){Start-Sleep 10}
if(-not $g.HasExited){"SMOKE HANG: killing"; $g | Stop-Process -Force}
$out="artifacts\player_smoke_$h"; New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item "$pl\Player.log" $out -EA SilentlyContinue
Get-ChildItem $pl -Filter "smoke_report*" -EA SilentlyContinue | Copy-Item -Destination $out
$keep | Set-Content $q
"player $dest ; report $out"
