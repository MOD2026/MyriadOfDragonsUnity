# Integration tests for tools/run_editmode_tests.ps1 using a FAKE Unity (tools/tests/fake_unity.*).
# No Unity, no licence, no project: every scenario runs a COPY of the runner inside a throwaway
# fixture "worktree" under %TEMP%, so the real worktree, real Unity processes and real locks are
# never touched.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/tests/test_run_editmode_tests.ps1
#
# Exit 0 = every scenario behaved as specified; 1 = at least one failed. The exit code of the
# runner is read DIRECTLY ($LASTEXITCODE right after the call), never through a pipe.

# "Continue", not "Stop": under Stop, Windows PowerShell 5.1 turns any stderr line from a native
# child into a terminating error, which would abort a scenario instead of failing it.
$ErrorActionPreference = "Continue"
$here = $PSScriptRoot
$toolsDir = Split-Path -Parent $here
$runnerSrc = Join-Path $toolsDir "run_editmode_tests.ps1"
if (-not (Test-Path $runnerSrc)) { throw "runner not found: $runnerSrc" }

$fx = Join-Path ([System.IO.Path]::GetTempPath()) ("runner_it_" + [guid]::NewGuid().ToString("N"))
$fxTools = Join-Path $fx "tools"
$fxFake = Join-Path $fx "fake"
New-Item -ItemType Directory -Force -Path $fxTools, $fxFake | Out-Null
Copy-Item $runnerSrc (Join-Path $fxTools "run_editmode_tests.ps1")
Copy-Item (Join-Path $here "fake_unity.ps1") $fxFake
Copy-Item (Join-Path $here "fake_unity.cmd") $fxFake
$runner = Join-Path $fxTools "run_editmode_tests.ps1"
$fakeUnity = Join-Path $fxFake "fake_unity.cmd"
$statusFile = Join-Path $fx "results.runner.json"
$lockFile = Join-Path $fx ".unity_batch.lock"
$noBusy = "runner_it_no_such_process"

$script:failures = 0
$script:passes = 0
function Pass([string]$n) { Write-Host "PASS  $n"; $script:passes++ }
function Fail([string]$n, [string]$why) { Write-Host "FAIL  $n :: $why"; $script:failures++ }
function Expect([string]$name, [bool]$ok, [string]$why) { if ($ok) { Pass $name } else { Fail $name $why } }

function Reset-Fixture {
    foreach ($f in @("results.xml", "run.log", "results.runner.json", "runner_status.json", ".unity_batch.lock", "batch_out")) {
        $p = Join-Path $fx $f
        if (Test-Path $p) { Remove-Item $p -Recurse -Force }
    }
    Remove-Item Env:\FAKE_UNITY_MODE -ErrorAction SilentlyContinue
}

# Runs the runner and returns the exit code, all output and the parsed status file.
function Invoke-Runner {
    param([string]$Mode = "pass", [string[]]$Extra = @(), [string[]]$Base = $null, [string]$UnityExe = $fakeUnity, [int]$Stall = 12, [switch]$Tail)
    if ($null -eq $Base) {
        $Base = @("-UnityExe", $UnityExe, "-BusyProcessNames", $noBusy, "-PollSeconds", "1", "-StallCheckSeconds", "$Stall",
                  "-TimeoutMinutes", "2", "-LockWaitSeconds", "2", "-TestFilter", "MyriadOfDragons.Tests.Dummy")
    }
    $env:FAKE_UNITY_MODE = $Mode
    if ($Tail) {
        $lines = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $runner @Base @Extra 2>&1 | ForEach-Object { "$_" } | Select-Object -Last 3)
        $code = $LASTEXITCODE
        $out = ($lines -join "`n")
    }
    else {
        $out = (& powershell -NoProfile -ExecutionPolicy Bypass -File $runner @Base @Extra 2>&1 | Out-String)
        $code = $LASTEXITCODE
    }
    Remove-Item Env:\FAKE_UNITY_MODE -ErrorAction SilentlyContinue
    # Normal runs write results.runner.json; a refusal caused by an unusable -ResultsPath falls back
    # to <worktree>/runner_status.json. Either way a status file must exist.
    $st = $null
    $fallbackStatus = Join-Path $fx "runner_status.json"
    if (Test-Path $statusFile) { $st = Get-Content $statusFile -Raw | ConvertFrom-Json }
    elseif (Test-Path $fallbackStatus) { $st = Get-Content $fallbackStatus -Raw | ConvertFrom-Json }
    return [pscustomobject]@{ Exit = $code; Out = $out; Status = $st }
}

function Expect-Run {
    param([string]$Name, [string]$Mode, [int]$ExitCode, [string]$Verdict, [string[]]$Extra = @(), [scriptblock]$More = $null, [string]$UnityExe = $fakeUnity, [int]$Stall = 12)
    Reset-Fixture
    $r = Invoke-Runner -Mode $Mode -Extra $Extra -UnityExe $UnityExe -Stall $Stall
    if ($r.Exit -ne $ExitCode) { Fail $Name "runner exit $($r.Exit), expected $ExitCode`n$($r.Out)"; return $r }
    if ($null -eq $r.Status) { Fail $Name "no status file written`n$($r.Out)"; return $r }
    if ($r.Status.verdict -ne $Verdict) { Fail $Name "verdict '$($r.Status.verdict)', expected '$Verdict' ($($r.Status.reason))"; return $r }
    if ($r.Status.runnerExitCode -ne $ExitCode) { Fail $Name "status runnerExitCode $($r.Status.runnerExitCode) != $ExitCode"; return $r }
    if ($r.Out -notmatch "RUNNER-RESULT verdict=$Verdict runnerExitCode=$ExitCode") { Fail $Name "missing RUNNER-RESULT line`n$($r.Out)"; return $r }
    if ($Verdict -ne "PASSED" -and $r.Out -match "TESTS PASSED") { Fail $Name "claimed TESTS PASSED on a $Verdict run"; return $r }
    if ($More) { $err = & $More $r; if ($err) { Fail $Name $err; return $r } }
    Pass $Name
    return $r
}

Write-Host "=== run_editmode_tests.ps1 integration tests (fake Unity, fixture $fx) ==="
try {
    # ---- outcomes ----
    Expect-Run "green run: PASSED, real Unity exit 0, executed tests, exit 0" "pass" 0 "PASSED" @() {
        param($r)
        if ($r.Status.unityExitCode -ne 0) { return "unityExitCode $($r.Status.unityExitCode)" }
        if ($r.Status.results.executed -ne 3) { return "executed $($r.Status.results.executed)" }
        if ($r.Out -notmatch "TESTS PASSED") { return "PASSED run did not say so" }
        if (Test-Path $lockFile) { return "lock left behind after a clean run" }
    } | Out-Null

    Expect-Run "failing test: TESTS_FAILED, REAL Unity exit code 2 recorded, runner exit 1" "fail" 1 "TESTS_FAILED" @() {
        param($r)
        if ($r.Status.unityExitCode -ne 2) { return "real Unity exit code lost: $($r.Status.unityExitCode)" }
        if ($r.Out -notmatch "unityExitCode=2") { return "result line hides the Unity exit code" }
        if ($r.Status.results.failed -ne 1) { return "failed count $($r.Status.results.failed)" }
    } | Out-Null

    Expect-Run "EMPTY (0-byte) results XML is rejected even though Unity exited 0" "empty-xml" 3 "RESULTS_INVALID" @() {
        param($r)
        if ($r.Status.reason -notmatch "empty") { return "reason does not say empty: $($r.Status.reason)" }
        if ($r.Status.unityExitCode -ne 0) { return "unityExitCode $($r.Status.unityExitCode)" }
    } | Out-Null
    Expect-Run "MISSING results XML is rejected even though Unity exited 0" "missing-xml" 3 "RESULTS_INVALID" @() {
        param($r) if ($r.Status.reason -notmatch "missing") { return "reason: $($r.Status.reason)" }
    } | Out-Null
    Expect-Run "summary-only XML (no test-case records) is rejected" "nocase-xml" 3 "RESULTS_INVALID" @() {
        param($r) if ($r.Status.reason -notmatch "no <test-case>") { return "reason: $($r.Status.reason)" }
    } | Out-Null
    Expect-Run "green XML but Unity exits 1: NOT claimed as a pass" "pass-but-exit1" 8 "UNITY_EXIT_INCONSISTENT" @() {
        param($r) if ($r.Status.unityExitCode -ne 1) { return "unityExitCode $($r.Status.unityExitCode)" }
    } | Out-Null

    Expect-Run "fatal licensing message + no results = UNITY_LICENSING_FAILURE" "licensing" 7 "UNITY_LICENSING_FAILURE" @() {
        param($r)
        if (@($r.Status.log.licensingEvidence).Count -lt 1) { return "no licensing evidence recorded" }
        if ($r.Status.unityExitCode -ne 1) { return "unityExitCode $($r.Status.unityExitCode)" }
    } | Out-Null
    Expect-Run "BENIGN licensing chatter + no results is NOT licensing (RESULTS_INVALID)" "benign-nox" 3 "RESULTS_INVALID" | Out-Null
    Expect-Run "compiler error in log = COMPILE_OR_BATCH_ABORT" "compile-error" 5 "COMPILE_OR_BATCH_ABORT" | Out-Null
    Expect-Run "Aborting batchmode = COMPILE_OR_BATCH_ABORT" "abort" 5 "COMPILE_OR_BATCH_ABORT" | Out-Null

    # ---- stall / kill ----
    $r = Expect-Run "stalled Unity is killed: TIMEOUT_OR_STALL, no real exit code invented" "hang" 124 "TIMEOUT_OR_STALL" @() {
        param($r) if ($null -ne $r.Status.unityExitCode) { return "a killed process must not report an exit code: $($r.Status.unityExitCode)" }
    } $fakeUnity 3
    Start-Sleep -Seconds 1
    $leftover = @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object { $_.CommandLine -match "fake_unity\.ps1" })
    Expect "stall kill leaves no orphaned fake-Unity process" ($leftover.Count -eq 0) "$($leftover.Count) orphan(s) still running"
    $leftover | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

    # ---- preflight refusals (exit 10, distinct from a failing test) ----
    Expect-Run "absolute results path refused" "pass" 10 "PREFLIGHT_REFUSED" @("-ResultsPath", (Join-Path $env:TEMP "abs.xml")) | Out-Null
    Expect-Run "'..' escape refused" "pass" 10 "PREFLIGHT_REFUSED" @("-LogPath", "../escape.log") | Out-Null
    Expect-Run "missing Unity.exe refused" "pass" 10 "PREFLIGHT_REFUSED" @() $null (Join-Path $fx "nope.exe") | Out-Null

    # The guard treats any process whose NAME is in -BusyProcessNames as a foreign Unity. Using this
    # test host's own process name makes the guard fire deterministically without a real Unity.
    $me = (Get-Process -Id $PID).ProcessName
    Reset-Fixture
    $r = Invoke-Runner -Mode "pass" -Base @("-UnityExe", $fakeUnity, "-BusyProcessNames", $me, "-PollSeconds", "1", "-StallCheckSeconds", "12", "-TimeoutMinutes", "2", "-LockWaitSeconds", "2", "-TestFilter", "X")
    # @( if ... ) so a single match is still an array (a bare `$x = if {...}` unrolls it and .Count is null).
    $mine = @(if ($r.Status) { $r.Status.blockers | Where-Object { $_.pid -eq $PID } })
    Expect "foreign-Unity guard: exit 10, verdict PREFLIGHT_REFUSED (not 1, which means failed tests)" ($r.Exit -eq 10 -and $r.Status.verdict -eq "PREFLIGHT_REFUSED") "exit $($r.Exit) verdict $($r.Status.verdict)`n$($r.Out)"
    Expect "foreign-Unity guard records the blocking PID and a projectPath field" ($mine.Count -eq 1 -and $mine[0].PSObject.Properties['projectPath']) "blockers: $($r.Status.blockers | ConvertTo-Json -Compress)"
    Expect "foreign-Unity guard names the blocking PID in the reason" ($r.Status.reason -match "#$PID") $r.Status.reason
    Expect "foreign-Unity guard never launched Unity" (-not (Test-Path (Join-Path $fx "results.xml"))) "results.xml exists"

    # ---- launch failure ----
    $broken = Join-Path $fx "broken.exe"; Set-Content -Path $broken -Value "this is not a program"
    Expect-Run "unlaunchable Unity = UNITY_LAUNCH_FAILED" "pass" 9 "UNITY_LAUNCH_FAILED" @() {
        param($r) if ($r.Status.reason -notmatch "never launched") { return "reason: $($r.Status.reason)" }
    } $broken | Out-Null

    # ---- shared lock: starvation vs everything else ----
    Reset-Fixture
    [ordered]@{ pid = $PID; owner = "other-seat"; startedAt = (Get-Date).ToString("o"); projectPath = $fx; worktreeRoot = $fx } | ConvertTo-Json | Set-Content $lockFile
    $r = Invoke-Runner -Mode "pass"
    Expect "live lock holder: LOCK_STARVED, exit 6 (not a Unity/licensing failure)" ($r.Exit -eq 6 -and $r.Status.verdict -eq "LOCK_STARVED") "exit $($r.Exit) verdict $($r.Status.verdict)`n$($r.Out)"
    $h = if ($r.Status) { $r.Status.lock.blocker.holder } else { $null }
    Expect "starvation records the blocking PID" ($h -and [int]$h.pid -eq $PID) "holder: $($h | ConvertTo-Json -Compress)"
    Expect "starvation records liveness and the holder's project path" ($h -and $h.alive -eq $true -and $h.projectPath -eq $fx) "holder: $($h | ConvertTo-Json -Compress)"
    Expect "starvation message names the PID and says it is contention" ($r.Status.reason -match "PID $PID" -and $r.Status.reason -match "NOT a Unity or licensing failure") $r.Status.reason
    Expect "starvation never launched Unity and never deleted the other seat's lock" ((-not (Test-Path (Join-Path $fx "results.xml"))) -and (Test-Path $lockFile)) "results exists or lock removed"
    Remove-Item $lockFile -Force -ErrorAction SilentlyContinue

    Reset-Fixture
    [ordered]@{ pid = 2147483000; owner = "dead-seat"; startedAt = (Get-Date).AddHours(-3).ToString("o") } | ConvertTo-Json | Set-Content $lockFile
    $r = Invoke-Runner -Mode "pass"
    Expect "stale lock (dead owner) is reclaimed and the run proceeds to PASSED" ($r.Exit -eq 0 -and $r.Status.verdict -eq "PASSED" -and -not (Test-Path $lockFile)) "exit $($r.Exit) verdict $($r.Status.verdict) lockLeft=$(Test-Path $lockFile)"

    # ---- the caller's pipe must not hide the result ----
    Reset-Fixture
    $r = Invoke-Runner -Mode "fail" -Tail
    Expect "even through '| Select-Object -Last 3' the RUNNER-RESULT line carries the real Unity exit code" ($r.Out -match "RUNNER-RESULT verdict=TESTS_FAILED runnerExitCode=1 unityExitCode=2") $r.Out
    Expect "runner's own exit code survives the pipe" ($r.Exit -eq 1) "exit $($r.Exit)"

    # ---- batch mode ----
    Reset-Fixture
    $cl = Join-Path $fx "classes.txt"; Set-Content $cl @("PassClass", "FailClass")
    $bStatus = Join-Path $fx "batch_out/runner_status.json"
    $r = Invoke-Runner -Mode "by-filter" -Extra @("-ClassListFile", $cl, "-BatchOutDir", "batch_out") -Base @("-UnityExe", $fakeUnity, "-BusyProcessNames", $noBusy, "-PollSeconds", "1", "-StallCheckSeconds", "12", "-TimeoutMinutes", "2", "-LockWaitSeconds", "2")
    $bs = if (Test-Path $bStatus) { Get-Content $bStatus -Raw | ConvertFrom-Json } else { $null }
    Expect "batch with one failing class: exit 1, TESTS_FAILED" ($r.Exit -eq 1 -and $bs -and $bs.verdict -eq "TESTS_FAILED") "exit $($r.Exit) $($r.Out)"
    Expect "batch status lists each class with its own verdict and Unity exit code" ($bs -and @($bs.classes).Count -eq 2 -and $bs.classes[0].verdict -eq "PASSED" -and $bs.classes[1].verdict -eq "TESTS_FAILED" -and $bs.classes[1].unityExitCode -eq 2) ($bs.classes | ConvertTo-Json -Compress)
    Reset-Fixture
    $r = Invoke-Runner -Mode "pass" -Extra @("-ClassListFile", $cl, "-BatchOutDir", "batch_out") -Base @("-UnityExe", $fakeUnity, "-BusyProcessNames", $noBusy, "-PollSeconds", "1", "-StallCheckSeconds", "12", "-TimeoutMinutes", "2", "-LockWaitSeconds", "2")
    Expect "batch where every class passes: exit 0, PASSED" ($r.Exit -eq 0 -and (Get-Content $bStatus -Raw | ConvertFrom-Json).verdict -eq "PASSED") "exit $($r.Exit) $($r.Out)"
    Reset-Fixture
    $empty = Join-Path $fx "empty_classes.txt"; Set-Content $empty @("", "  ")
    $r = Invoke-Runner -Mode "pass" -Extra @("-ClassListFile", $empty, "-BatchOutDir", "batch_out") -Base @("-UnityExe", $fakeUnity, "-BusyProcessNames", $noBusy, "-PollSeconds", "1", "-LockWaitSeconds", "2")
    Expect "empty class list is NOT a pass (nothing ran)" ($r.Exit -eq 3 -and $r.Out -notmatch "TESTS PASSED") "exit $($r.Exit) $($r.Out)"

    # ---- isolation: the runner copy derived its project from the FIXTURE, not from this repo ----
    Reset-Fixture
    $r = Invoke-Runner -Mode "pass"
    Expect "runner derived ProjectPath from the fixture worktree (status.project.path)" ($r.Status -and $r.Status.project.path -eq (Resolve-Path $fx).Path) "project.path = $($r.Status.project.path)"
    $realRoot = Split-Path -Parent $toolsDir
    $strays = @("results.xml", "results.runner.json", "run.log", ".unity_batch.lock") | Where-Object { Test-Path (Join-Path $realRoot $_) }
    Expect "no stray results/status/log/lock in the real worktree" (@($strays).Count -eq 0) "found in $realRoot : $($strays -join ', ')"
}
finally {
    Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -match "runner_it_" } | Where-Object { $_.ProcessId -ne $PID } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Remove-Item $fx -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host "INTEGRATION: $script:passes passed, $script:failures failed."
if ($script:failures -eq 0) { exit 0 } else { exit 1 }
