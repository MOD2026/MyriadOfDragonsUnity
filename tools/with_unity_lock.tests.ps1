param([string]$Wrapper = (Join-Path $PSScriptRoot 'with_unity_lock.ps1'))
$ErrorActionPreference = 'Stop'
$q = Join-Path ([System.IO.Path]::GetTempPath()) ('unity-lock-test-' + [guid]::NewGuid())
$tickets = Join-Path $q 'tickets'
New-Item -ItemType Directory -Force -Path $tickets | Out-Null
try {
    $lock = Join-Path $q 'unity.lock'
    Set-Content -LiteralPath $lock -Value 'fake pid=999999 started=2020-01-01' -Encoding utf8
    (Get-Item $lock).LastWriteTime = (Get-Date).AddMinutes(-5)
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Wrapper -Who LOCKTEST -Short -MaxWaitMinutes 1 -QueueDir $q -Work $PSScriptRoot -Cmd 'exit 0'
    if ($LASTEXITCODE -ne 0) { throw "dead-owner reclaim test failed: exit $LASTEXITCODE" }
    $live = Join-Path $q 'unity.lock'
    Set-Content -LiteralPath $live -Value "live pid=0 started=$(Get-Date -Format s)"
    $holderFs = [IO.File]::Open($live,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    $holderFs.SetLength(0)
    $liveText = [Text.Encoding]::UTF8.GetBytes("live pid=$PID")
    $holderFs.Write($liveText,0,$liveText.Length)
    $holderFs.Flush()
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Wrapper -Who LOCKTEST -Short -MaxWaitMinutes 0 -QueueDir $q -Work $PSScriptRoot -Cmd 'exit 0'
    if ($LASTEXITCODE -ne 124) { throw "live-owner protection test failed: exit $LASTEXITCODE" }
    if (-not (Test-Path -LiteralPath $live)) { throw 'live lock was reclaimed' }
    $holderFs.Dispose()
    $childProbe = Join-Path $q 'lingering-child.ps1'
    $launcherProbe = Join-Path $q 'launcher.ps1'
    $childPidFile = Join-Path $q 'child.pid'
    Set-Content -LiteralPath $childProbe -Value "Set-Content -LiteralPath '$childPidFile' -Value \`$PID; Start-Sleep -Seconds 20"
    Set-Content -LiteralPath $launcherProbe -Value "Start-Process powershell.exe -ArgumentList @('-NoProfile','-File','$childProbe') | Out-Null"
    $started = Get-Date
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Wrapper -Who LOCKTEST -Short -QueueDir $q -Work $PSScriptRoot -Script $launcherProbe
    $elapsed = ((Get-Date) - $started).TotalSeconds
    if ($LASTEXITCODE -ne 0 -or $elapsed -gt 10) { throw "lingering-child test failed: exit $LASTEXITCODE elapsed $elapsed" }
    if (Test-Path -LiteralPath $childPidFile) { Stop-Process -Id ([int](Get-Content $childPidFile)) -Force -ErrorAction SilentlyContinue }
    'PASS dead-owner-reclaim'
    'PASS live-owner-protected'
}
finally { Remove-Item -LiteralPath $q -Recurse -Force -ErrorAction SilentlyContinue }
