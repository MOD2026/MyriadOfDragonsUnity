param([string]$Tag="x",[string]$Filter="MyriadOfDragons.Tests.MockProofCapture",[int]$Minutes=35)
Set-Location (Split-Path $PSScriptRoot -Parent)
if(Get-Process Unity -EA SilentlyContinue){"unity busy";exit 3}
$q="artifacts\unity_queue.txt"; $keep=@(); if(Test-Path $q){$keep=Get-Content $q}
"cc13 capture run $Tag $(Get-Date -f s)" | Set-Content $q
$xml="artifacts\cc13_$Tag.xml"; $log="artifacts\cc13_$Tag.log"
$p=Start-Process "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe" -ArgumentList '-batchmode','-projectPath',"`"$PWD`"",'-runTests','-testPlatform','EditMode','-testFilter',$Filter,'-testResults',"`"$PWD\$xml`"",'-logFile',"`"$PWD\$log`"" -WindowStyle Hidden -PassThru
$dl=(Get-Date).AddMinutes($Minutes)
while(-not $p.HasExited -and (Get-Date) -lt $dl){Start-Sleep 20; if(Test-Path $log){if(((Get-Date)-(Get-Item $log).LastWriteTime).TotalMinutes -gt 10){"STALL";break}}}
$keep | Set-Content $q
"exited $($p.HasExited)"
Select-String -Path $log -Pattern "error CS" | Select -First 5 | % {$_.Line.Substring(0,[Math]::Min(200,$_.Line.Length))}
if(Test-Path $xml){[regex]::Match((Get-Content $xml -Raw),'<test-run[^>]*').Value.Substring(0,200)}
