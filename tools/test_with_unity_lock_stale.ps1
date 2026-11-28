$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('unity-lock-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $root 'tickets') -Force | Out-Null
Set-Content -LiteralPath (Join-Path $root 'unity.lock') -Value ''
$wrapper = Join-Path $PSScriptRoot 'with_unity_lock.ps1'
$out = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $wrapper -Who TEST -Short -NoUnityWait -QueueDir $root -Work $PSScriptRoot -Cmd 'Write-Output STALE_EMPTY_LOCK_TEST_OK' 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0 -or $out -notmatch 'STALE_EMPTY_LOCK_TEST_OK') { throw "empty-lock test failed: $out" }
Write-Output 'PASS: empty lock is reclaimable'
Remove-Item -LiteralPath $root -Recurse -Force

$root = Join-Path $env:TEMP ('unity-lock-live-holder-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $root 'tickets') -Force | Out-Null
$holderCommand = "`$f=[System.IO.File]::Open('$root\unity.lock',[System.IO.FileMode]::OpenOrCreate,[System.IO.FileAccess]::ReadWrite,[System.IO.FileShare]::None); `$f.SetLength(0); Start-Sleep -Seconds 5; `$f.Dispose()"
$holder = Start-Process powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-Command',$holderCommand) -PassThru
try {
    Start-Sleep -Milliseconds 300
    if ($holder.HasExited) { throw "live-holder process exited early with code $($holder.ExitCode)" }
    $out = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $wrapper -Who TEST2 -Short -NoUnityWait -MaxWaitMinutes 0 -QueueDir $root -Work $PSScriptRoot -Cmd 'Write-Output LIVE_HOLDER_SECOND_RAN' 2>&1 | Out-String)
    if ($out -match 'LIVE_HOLDER_SECOND_RAN') { throw 'live-holder test failed: second wrapper ran while lock was held' }
    Write-Output 'PASS: live holder blocks second wrapper even with empty lock text'
} finally {
    if (-not $holder.HasExited) { $holder | Stop-Process -Force }
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
