# Timeout-guarded EditMode batch runner (HARDENED, multi-seat).
#
# Why this exists: on 2026-08-23 a batch run silently stalled inside SaveSystem.Save's file-write
# sequence and sat unnoticed for 50+ minutes with a live process but a dead log. This wrapper kills
# the run and says so instead of hanging forever unwatched, runs each class in its own short-lived
# Unity process to sidestep a deep-in-one-batch stall, and refuses to run unless a set of safety
# guards pass.
#
# 2026-08-31 hardening (AN-runner-harden): worktree-derived ProjectPath, relative+contained output
# paths, concurrent-Unity and git index.lock refusal, guarded stale-output removal and launch,
# `error CS` / `Aborting batchmode` hard failures, `-quit` never passed, `-SelfTest`.
#
# 2026-09-20 multi-seat hardening (LK), runner/infrastructure only:
#   - Every outcome is classified with its own verdict AND its own exit code, so the code that
#     survives a caller's `| tail` / robocopy / wrapper tells you WHY, not just "failed".
#   - Shared-lock starvation (exit 6) is distinct from Unity/licensing failure (exit 7), from a
#     preflight refusal (exit 10), and from a test failure (exit 1).
#   - Licensing is only ever blamed on a FATAL signature in a run that produced no valid results.
#     Benign lines such as "LicensingClient has failed validation; ignoring" and
#     "Access token is unavailable; failed to update" appear in SUCCESSFUL logs and never classify.
#   - Empty, missing, malformed, zero-test, record-less or self-inconsistent results XML is rejected.
#     "Passed" requires: real Unity exit code 0, a valid XML with executed tests, zero failures,
#     no compiler error / batch abort in the log. Nothing else prints "TESTS PASSED".
#   - The REAL Unity exit code (not a pipe's or a copier's) is recorded; a null/unavailable code is
#     its own verdict, never read as success.
#   - The blocker is recorded: for a lock, the holder's PID, liveness, project path, owner, start
#     time and command line; for foreign Unity processes, each PID and its -projectPath.
#   - A machine-readable status file (<results>.runner.json, or <BatchOutDir>/runner_status.json)
#     and a final `RUNNER-RESULT ...` line are always written, so a truncated tail still shows them.
#   - Unchanged: ProjectPath derives from the worktree holding this script; outputs stay relative
#     and inside it; the lock file stays per-worktree (.unity_batch.lock).
#
# Exit codes (also the `verdict` in the status file):
#     0  PASSED                   valid XML, tests executed, none failed, Unity exit 0, clean log
#     1  TESTS_FAILED             valid XML with at least one failed test
#     3  RESULTS_INVALID          XML missing / empty / malformed / zero-test / inconsistent
#     5  COMPILE_OR_BATCH_ABORT   `error CS` or `Aborting batchmode` in the log
#     6  LOCK_STARVED             could not get the shared Unity batch lock in time (blocker recorded)
#     7  UNITY_LICENSING_FAILURE  fatal licensing signature and no valid results
#     8  UNITY_EXIT_INCONSISTENT  exit code unavailable, or non-zero exit with an otherwise green XML
#     9  UNITY_LAUNCH_FAILED      Start-Process could not launch Unity
#    10  PREFLIGHT_REFUSED        bad paths, foreign Unity running, git index.lock, Unity.exe missing
#   124  TIMEOUT_OR_STALL         killed after timeout / log stall
#   NOTE: refusals used to exit 1 (same as failed tests). They now exit 10.
#
# Usage:
#   powershell -File tools/run_editmode_tests.ps1
#   powershell -File tools/run_editmode_tests.ps1 -TestFilter "MyriadOfDragons.Tests.BattleLogicTests"
#   powershell -File tools/run_editmode_tests.ps1 -ClassListFile tools/batch_classes.txt -BatchOutDir batch_out
#   powershell -File tools/run_editmode_tests.ps1 -SelfTest      # no Unity; validates guards/classifier
#   powershell -File tools/tests/test_run_editmode_tests.ps1     # fake-Unity integration tests
# Do not rely on a pipe's status ($LASTEXITCODE after `| tail`): read the exit code of the runner
# itself, the RUNNER-RESULT line, or the status file.

param(
    # Empty => derived from the worktree containing this script (see $WorktreeRoot below).
    [string]$ProjectPath = "",
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe",
    [string]$ResultsPath = "results.xml",
    [string]$LogPath = "run.log",
    [int]$TimeoutMinutes = 25,
    [int]$StallCheckSeconds = 120,
    # A run is only "stalled" when the log AND the Unity process CPU are both flat. CPU counts as advancing when the process used at least
    # this fraction of one core between two polls (a hung editor idles near 0; a busy quiet test sits near 1.0).
    [double]$CpuActiveFraction = 0.05,
    [string]$TestFilter = "",
    [string[]]$TestFilters = @(),
    [string]$ClassListFile = "",
    [string]$BatchOutDir = "batch_out",
    [string]$NamespacePrefix = "MyriadOfDragons.Tests.",
    [ValidateSet("EditMode","PlayMode")]
    [string]$TestPlatform = "EditMode",
    # Relative, worktree-contained. Empty => <ResultsPath>.runner.json, or <BatchOutDir>/runner_status.json.
    [string]$StatusPath = "",
    [switch]$TestLogDiet,
    # Test seams (defaults preserve the original behaviour).
    [int]$PollSeconds = 15,
    [int]$LockWaitSeconds = 600,
    [string[]]$BusyProcessNames = @("Unity","UnityPackageManager"),
    [switch]$SelfTest
)

# ---------------------------------------------------------------------------
# Worktree root: derived from THIS script's location (tools/ -> parent). This is what makes the
# runner safe to use from an isolated `git worktree` - it never defaults to a shared checkout.
# ---------------------------------------------------------------------------
$scriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$WorktreeRoot = (Resolve-Path (Join-Path $scriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($ProjectPath)) {
    $ProjectPath = $WorktreeRoot
}
else {
    $ProjectPath = (Resolve-Path $ProjectPath).Path
}

# ---------------------------------------------------------------------------
# Exit codes / verdicts. One table, used by the classifier, the status file and -SelfTest.
# ---------------------------------------------------------------------------
$ExitCodes = [ordered]@{
    PASSED                  = 0
    TESTS_FAILED            = 1
    RESULTS_INVALID         = 3
    COMPILE_OR_BATCH_ABORT  = 5
    LOCK_STARVED            = 6
    UNITY_LICENSING_FAILURE = 7
    UNITY_EXIT_INCONSISTENT = 8
    UNITY_LAUNCH_FAILED     = 9
    PREFLIGHT_REFUSED       = 10
    TIMEOUT_OR_STALL        = 124
}

# FATAL licensing signatures only. These are documented Unity message strings; none of them appears
# in any healthy local log, and they are NOT yet observed in a real local failure (extend this list
# from real evidence). The benign lines a healthy run prints are listed so -SelfTest can prove they
# never match.
$LicensingFatalSignatures = @(
    "No valid Unity Editor license found",
    "has not been activated with a valid License"
)
$LicensingBenignExamples = @(
    "[Licensing::Module] LicensingClient has failed validation; ignoring",
    "[Licensing::Module] Error: Access token is unavailable; failed to update",
    "[Licensing::Client] Successfully resolved entitlement details"
)

# ---------------------------------------------------------------------------
# Guard / validator functions (pure enough to unit-test via -SelfTest, no Unity needed).
# ---------------------------------------------------------------------------

# Reject absolute paths and `..` escapes; return the resolved absolute path when contained.
function Assert-RelativeContained {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string]$Value,
        [Parameter(Mandatory)][string]$Root
    )
    if ([string]::IsNullOrWhiteSpace($Value)) { throw "$Name must not be empty." }
    if ([System.IO.Path]::IsPathRooted($Value)) {
        throw "$Name must be a relative path inside the worktree; got absolute path '$Value'."
    }
    $rootFull = [System.IO.Path]::GetFullPath($Root)
    $rootWithSep = $rootFull.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    $full = [System.IO.Path]::GetFullPath((Join-Path $rootFull $Value))
    if ($full -ne $rootFull -and -not $full.StartsWith($rootWithSep, [System.StringComparison]::Ordinal)) {
        throw "$Name escapes the worktree: '$Value' resolves to '$full' outside '$rootFull'."
    }
    return $full
}

# Concurrent-Unity probe. The leading comma forces a real array return even when empty (PowerShell
# otherwise unrolls an empty collection to $null on return, which would make .Count blow up).
function Get-ConcurrentUnityProcesses {
    param([string[]]$Names = $script:BusyProcessNames)
    return ,@(Get-Process -Name $Names -ErrorAction SilentlyContinue)
}

# The -projectPath a Unity command line was started with (quoted or bare, flag quoted or bare).
function Get-ProjectPathFromCommandLine {
    param([string]$CommandLine)
    if ([string]::IsNullOrWhiteSpace($CommandLine)) { return $null }
    $m = [regex]::Match($CommandLine, '(?i)(?:^|[\s"])-projectPath"?\s+(?:"([^"]+)"|(\S+))')
    if (-not $m.Success) { return $null }
    if ($m.Groups[1].Success) { return $m.Groups[1].Value }
    return $m.Groups[2].Value
}

# One record per blocking process: PID, name, the project it has open, start time.
function Get-BlockerInfo {
    param([object[]]$Processes)
    $out = @()
    foreach ($p in $Processes) {
        $cmd = $null
        try {
            $cim = Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)" -ErrorAction Stop
            if ($cim) { $cmd = $cim.CommandLine }
        } catch { }
        $proj = Get-ProjectPathFromCommandLine -CommandLine $cmd
        $started = $null
        try { $started = $p.StartTime.ToString("o") } catch { }
        $out += [pscustomobject]@{
            pid         = $p.Id
            name        = $p.ProcessName
            projectPath = if ($proj) { $proj } else { "(not on command line)" }
            startedAt   = $started
        }
    }
    return $out
}

# Resolve the correct Git index.lock path even inside a linked worktree.
function Get-GitIndexLockPath {
    param([Parameter(Mandatory)][string]$Root)
    try {
        $p = (& git -C $Root rev-parse --git-path index.lock 2>$null)
        if ($LASTEXITCODE -eq 0 -and $p) {
            if ([System.IO.Path]::IsPathRooted($p)) { return $p }
            return (Join-Path $Root $p)
        }
    }
    catch { }
    return (Join-Path $Root ".git/index.lock")
}

# Delete stale output safely: a failed delete is a hard error, never a silent reuse of stale data.
function Invoke-GuardedRemove {
    param([Parameter(Mandatory)][string]$Path)
    if (Test-Path $Path) {
        try { Remove-Item $Path -Force -ErrorAction Stop }
        catch { throw "Failed to remove stale output '$Path': $($_.Exception.Message)" }
        if (Test-Path $Path) { throw "Stale output still present after removal: '$Path'." }
    }
}

# Log lines that prove a compiler error or batch abort (hard-failure evidence).
function Get-LogHardErrors {
    param([Parameter(Mandatory)][string]$LogPath)
    if (-not (Test-Path $LogPath)) { return @() }
    return @(Select-String -Path $LogPath -SimpleMatch -Pattern "error CS","Aborting batchmode" -ErrorAction SilentlyContinue)
}

# Log lines carrying a FATAL licensing signature. Benign licensing chatter never matches.
function Get-LicensingFailureEvidence {
    param([Parameter(Mandatory)][string]$LogPath)
    if (-not (Test-Path $LogPath)) { return @() }
    return @(Select-String -Path $LogPath -SimpleMatch -Pattern $script:LicensingFatalSignatures -ErrorAction SilentlyContinue)
}

# Validate a results XML. Missing / empty / malformed / no <test-run> / zero tests / no <test-case>
# records / a summary that disagrees with its records / nothing actually executed all throw.
# A summary attribute alone is never trusted: counts come from the per-test records.
function Get-ValidatedResults {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path $Path)) { throw "Results XML missing: '$Path'." }
    $item = Get-Item $Path -ErrorAction Stop
    if ($item.Length -eq 0) { throw "Results XML empty (0 bytes): '$Path'." }
    $raw = Get-Content $Path -Raw -ErrorAction Stop
    if ([string]::IsNullOrWhiteSpace($raw)) { throw "Results XML empty (whitespace only): '$Path'." }
    try { $xml = [xml]$raw }
    catch { throw "Results XML malformed: '$Path' ($($_.Exception.Message))." }
    $run = $xml.'test-run'
    if ($null -eq $run) { throw "Results XML has no <test-run> root: '$Path'." }
    $declared = 0
    if ($run.HasAttribute('testcasecount')) { $declared = [int]$run.testcasecount }
    if ($declared -le 0) { throw "Zero tests declared (testcasecount=$declared): '$Path' - not a passing run." }
    $cases = @($xml.SelectNodes('//test-case'))
    if ($cases.Count -eq 0) { throw "Results XML declares $declared tests but contains no <test-case> records: '$Path'." }
    if ($cases.Count -ne $declared) { throw "Results XML is inconsistent: testcasecount=$declared but $($cases.Count) <test-case> records: '$Path'." }
    $passed = 0; $failed = 0; $skipped = 0; $inconclusive = 0
    foreach ($c in $cases) {
        switch -Regex ($c.GetAttribute('result')) {
            '^Passed'        { $passed++ }
            '^Failed'        { $failed++ }
            '^(Skipped|Ignored)' { $skipped++ }
            default          { $inconclusive++ }
        }
    }
    if (($passed + $failed) -eq 0) { throw "No test executed ($skipped skipped, $inconclusive inconclusive of $declared): '$Path' - not a passing run." }
    if ($run.HasAttribute('failed') -and [int]$run.failed -ne $failed) {
        throw "Results XML is inconsistent: <test-run failed=$($run.failed)> but $failed failed <test-case> records: '$Path'."
    }
    return [pscustomobject]@{
        Total = $declared; Executed = ($passed + $failed)
        Passed = $passed; Failed = $failed; Skipped = $skipped; Inconclusive = $inconclusive
    }
}

# Never allow -quit alongside -runTests (it silently no-ops the whole run).
function Assert-NoQuit {
    param([Parameter(Mandatory)][string[]]$UnityArgs)
    if ($UnityArgs -contains "-quit") {
        throw "Refusing to run: '-quit' must never be passed with -runTests (it silently no-ops)."
    }
}

# The real exit code of a launched process, or $null when it cannot be read. Windows PowerShell
# returns a null ExitCode for a Start-Process -PassThru object whose handle was never cached, so the
# caller must touch .Handle right after launch; this never guesses a code.
function Get-ProcessExitCodeSafe {
    param([Parameter(Mandatory)]$Proc)
    try { $Proc.WaitForExit() } catch { }
    try { $c = $Proc.ExitCode } catch { return $null }
    if ($null -eq $c) { return $null }
    return [int]$c
}

# ---------------------------------------------------------------------------
# Classifier: ONE place that turns "what happened" into a verdict + exit code. Pure: reads only the
# log and results files it is handed. Precedence, most to least specific:
#   launch failure -> timeout/stall -> compile error -> [no valid results: licensing -> batch abort
#   -> invalid results] -> [valid results: batch abort -> unknown/inconsistent exit -> failed tests
#   -> PASSED].
# ---------------------------------------------------------------------------
function Resolve-RunOutcome {
    param(
        [Nullable[int]]$UnityExitCode = $null,
        [bool]$Launched = $true,
        [bool]$Killed = $false,
        [string]$KillReason = "",
        [string]$LaunchError = "",
        [Parameter(Mandatory)][string]$LogPath,
        [Parameter(Mandatory)][string]$ResultsPath
    )
    $codes = $script:ExitCodes
    $mk = {
        param($verdict, $reason, $res, $hard, $lic)
        [pscustomobject]@{
            Verdict = $verdict; RunnerExit = $codes[$verdict]; Reason = $reason
            UnityExitCode = $UnityExitCode; Results = $res
            LogHardErrors = @($hard | ForEach-Object { $_.Line.Trim() })
            LicensingEvidence = @($lic | ForEach-Object { $_.Line.Trim() })
        }
    }
    $unityTxt = if ($null -eq $UnityExitCode) { "unavailable" } else { "$UnityExitCode" }

    if (-not $Launched) { return (& $mk "UNITY_LAUNCH_FAILED" "Unity was never launched: $LaunchError" $null @() @()) }
    if ($Killed)        { return (& $mk "TIMEOUT_OR_STALL" "Unity was killed: $KillReason. Real exit code is unavailable for a killed process." $null @() @()) }

    $hard = @(Get-LogHardErrors -LogPath $LogPath)
    $compile = @($hard | Where-Object { $_.Line -match 'error CS' })
    $abort   = @($hard | Where-Object { $_.Line -match 'Aborting batchmode' })
    if ($compile.Count -gt 0) {
        return (& $mk "COMPILE_OR_BATCH_ABORT" "Compiler error in log: $($compile[0].Line.Trim()) (Unity exit code $unityTxt)." $null $hard @())
    }

    $res = $null; $resErr = $null
    try { $res = Get-ValidatedResults -Path $ResultsPath } catch { $resErr = $_.Exception.Message }

    if ($null -eq $res) {
        $lic = @(Get-LicensingFailureEvidence -LogPath $LogPath)
        if ($lic.Count -gt 0) {
            return (& $mk "UNITY_LICENSING_FAILURE" "Fatal licensing signature in log and no valid results: $($lic[0].Line.Trim()) (Unity exit code $unityTxt)." $null $hard $lic)
        }
        if ($abort.Count -gt 0) {
            return (& $mk "COMPILE_OR_BATCH_ABORT" "Batch abort in log: $($abort[0].Line.Trim()) (Unity exit code $unityTxt). $resErr" $null $hard @())
        }
        return (& $mk "RESULTS_INVALID" "$resErr (Unity exit code $unityTxt)." $null $hard @())
    }

    if ($abort.Count -gt 0) {
        return (& $mk "COMPILE_OR_BATCH_ABORT" "Batch abort in log despite a results file: $($abort[0].Line.Trim()) (Unity exit code $unityTxt)." $res $hard @())
    }
    if ($null -eq $UnityExitCode) {
        return (& $mk "UNITY_EXIT_INCONSISTENT" "Unity's exit code could not be read, so a green-looking XML is not trusted as a pass." $res $hard @())
    }
    if ($res.Failed -gt 0) {
        return (& $mk "TESTS_FAILED" "$($res.Failed) of $($res.Executed) executed tests failed (Unity exit code $unityTxt)." $res $hard @())
    }
    if ($UnityExitCode -ne 0) {
        return (& $mk "UNITY_EXIT_INCONSISTENT" "Results XML shows no failures but Unity exited with code $UnityExitCode - not claimed as a pass." $res $hard @())
    }
    return (& $mk "PASSED" "$($res.Executed) tests executed, $($res.Passed) passed, 0 failed, Unity exit code 0." $res $hard @())
}

# ---------------------------------------------------------------------------
# Shared batch lock: record who holds it, read it back, never delete someone else's.
# ---------------------------------------------------------------------------
function Get-LockOwnerInfo {
    param([Parameter(Mandatory)][string]$Path)
    $info = [ordered]@{
        exists = $false; parseable = $false; pid = $null; alive = $false; owner = $null
        projectPath = "(not recorded)"; worktreeRoot = $null; startedAt = $null; ageSeconds = $null
        machine = $null; commandLine = $null
    }
    if (-not (Test-Path $Path)) { return [pscustomobject]$info }
    $info.exists = $true
    try {
        $j = Get-Content $Path -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        $info.parseable = $true
        $info.pid = $j.pid
        $info.owner = $j.owner
        if ($j.projectPath) { $info.projectPath = $j.projectPath }
        $info.worktreeRoot = $j.worktreeRoot
        $info.startedAt = $j.startedAt
        $info.machine = $j.machine
        if ($j.startedAt) { try { $info.ageSeconds = [int]((Get-Date) - [datetime]$j.startedAt).TotalSeconds } catch { } }
        if ($j.pid) {
            $info.alive = [bool](Get-Process -Id ([int]$j.pid) -ErrorAction SilentlyContinue)
            try {
                $cim = Get-CimInstance Win32_Process -Filter "ProcessId=$([int]$j.pid)" -ErrorAction Stop
                if ($cim) { $info.commandLine = $cim.CommandLine }
            } catch { }
        }
    }
    catch { }
    return [pscustomobject]$info
}

function Try-AcquireUnityBatchLock {
    param([string]$Path, [int]$OwnerPid)
    try {
        $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try {
            $writer = New-Object System.IO.StreamWriter($stream)
            $json = [ordered]@{
                pid = $OwnerPid; owner = "coding-seat-batch-wrapper"; startedAt = (Get-Date).ToString("o")
                projectPath = $ProjectPath; worktreeRoot = $WorktreeRoot; machine = $env:COMPUTERNAME
                runnerScript = $MyInvocation.ScriptName; resultsPath = $ResultsPath
            } | ConvertTo-Json
            $writer.Write($json)
            $writer.Flush()
        }
        finally { $stream.Dispose() }
        return $true
    }
    catch [System.IO.IOException] { return $false }
}

# Only ever remove a lock this process owns.
function Remove-OwnedUnityBatchLock {
    param([string]$Path, [int]$OwnerPid)
    $info = Get-LockOwnerInfo -Path $Path
    if ($info.exists -and $info.parseable -and [int]$info.pid -eq $OwnerPid) {
        Remove-Item $Path -Force -ErrorAction SilentlyContinue
    }
}

# ---------------------------------------------------------------------------
# Status file + final result line.
# ---------------------------------------------------------------------------
function Write-RunnerStatusFile {
    param([string]$Path, $Status)
    if ([string]::IsNullOrWhiteSpace($Path)) { return }
    try {
        $dir = Split-Path -Parent $Path
        if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        $json = $Status | ConvertTo-Json -Depth 8
        [System.IO.File]::WriteAllText($Path, $json, (New-Object System.Text.UTF8Encoding($false)))
    }
    catch { Write-Host "WARNING: could not write runner status file '$Path': $($_.Exception.Message)" }
}

function Format-RunnerResultLine {
    param($Status)
    $r = $Status.results
    $u = if ($null -eq $Status.unityExitCode) { "none" } else { "$($Status.unityExitCode)" }
    $n = if ($r) { "executed=$($r.executed) passed=$($r.passed) failed=$($r.failed) skipped=$($r.skipped)" } else { "executed=none" }
    return "RUNNER-RESULT verdict=$($Status.verdict) runnerExitCode=$($Status.runnerExitCode) unityExitCode=$u $n reason=`"$($Status.reason)`""
}

# ---------------------------------------------------------------------------
# Stall detection (pure, unit-tested by -SelfTest). Stalled = the log length AND the Unity process CPU time have BOTH
# been flat for longer than StallCheckSeconds. A quiet, CPU-bound test (log flat, CPU busy) is never killed for being quiet.
# ---------------------------------------------------------------------------
function Test-CpuAdvanced {
    param([double]$CpuDeltaSeconds, [double]$ElapsedSeconds, [double]$ActiveFraction)
    return ($CpuDeltaSeconds -ge ($ActiveFraction * $ElapsedSeconds))
}

function Test-RunStalled {
    param([double]$LogFlatSeconds, [double]$CpuFlatSeconds, [int]$StallCheckSeconds)
    return (($LogFlatSeconds -gt $StallCheckSeconds) -and ($CpuFlatSeconds -gt $StallCheckSeconds))
}

function New-StallState {
    param([datetime]$Start)
    return @{ LogLength = -1; LogChange = $Start; SampleTime = $Start; CpuSeconds = $null; CpuChange = $Start; LogFlatSeconds = 0.0; CpuFlatSeconds = 0.0 }
}

# One poll. CpuSeconds = $null means "cannot read the process CPU": fall back to the old log-only rule (CPU treated as flat as the log).
function Update-StallState {
    param($State, [datetime]$Now, [long]$LogLength, $CpuSeconds, [int]$StallCheckSeconds, [double]$CpuActiveFraction)
    if ($LogLength -ne $State.LogLength) { $State.LogLength = $LogLength; $State.LogChange = $Now }
    $elapsed = ($Now - $State.SampleTime).TotalSeconds
    if ($null -eq $CpuSeconds) {
        $State.CpuChange = $State.LogChange
    }
    else {
        if ($null -ne $State.CpuSeconds -and $elapsed -gt 0) {
            if (Test-CpuAdvanced -CpuDeltaSeconds ([double]$CpuSeconds - [double]$State.CpuSeconds) -ElapsedSeconds $elapsed -ActiveFraction $CpuActiveFraction) { $State.CpuChange = $Now }
        }
        $State.CpuSeconds = [double]$CpuSeconds
    }
    $State.SampleTime = $Now
    $State.LogFlatSeconds = ($Now - $State.LogChange).TotalSeconds
    $State.CpuFlatSeconds = ($Now - $State.CpuChange).TotalSeconds
    return (Test-RunStalled -LogFlatSeconds $State.LogFlatSeconds -CpuFlatSeconds $State.CpuFlatSeconds -StallCheckSeconds $StallCheckSeconds)
}

# ---------------------------------------------------------------------------
# -SelfTest: exercise every guard/validator/classifier with fixtures. Launches NO Unity.
# ---------------------------------------------------------------------------
if ($SelfTest) {
    $fails = 0
    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("runner_selftest_" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    function Check {
        param([string]$Name, [scriptblock]$Body)
        try { & $Body; Write-Host "PASS  $Name" }
        catch { Write-Host "FAIL  $Name :: $($_.Exception.Message)"; $script:fails++ }
    }
    function Expect-Throw {
        param([string]$Name, [scriptblock]$Body, [string]$Match = "")
        $msg = $null
        try { & $Body } catch { $msg = $_.Exception.Message }
        if ($null -eq $msg) { Write-Host "FAIL  $Name :: expected an error, none thrown"; $script:fails++ }
        elseif ($Match -and $msg -notmatch $Match) { Write-Host "FAIL  $Name :: error '$msg' did not match '$Match'"; $script:fails++ }
        else { Write-Host "PASS  $Name" }
    }
    function New-Xml {
        param([string]$Name, [string]$Body)
        $p = Join-Path $tmp $Name; Set-Content -Path $p -Value $Body -Encoding UTF8; return $p
    }
    function New-Log {
        param([string]$Name, [string[]]$Lines)
        $p = Join-Path $tmp $Name; Set-Content -Path $p -Value $Lines -Encoding UTF8; return $p
    }
    $okXml = '<test-run testcasecount="3" passed="3" failed="0" skipped="0"><test-suite><test-case result="Passed"/><test-case result="Passed"/><test-case result="Passed"/></test-suite></test-run>'
    $failXml = '<test-run testcasecount="3" passed="2" failed="1" skipped="0"><test-suite><test-case result="Passed"/><test-case result="Passed"/><test-case result="Failed"/></test-suite></test-run>'
    $cleanLog = New-Log "clean.log" @("compiling","[Licensing::Client] Successfully resolved entitlement details","tests done")

    Write-Host "=== run_editmode_tests.ps1 -SelfTest (no Unity) ==="

    # --- path guards ---
    $nativeAbs = [System.IO.Path]::GetFullPath((Join-Path $tmp "abs_results.xml"))
    Expect-Throw "reject absolute output path"    { Assert-RelativeContained -Name "ResultsPath" -Value $nativeAbs -Root $tmp }
    Expect-Throw "reject .. escape"               { Assert-RelativeContained -Name "BatchOutDir" -Value "../escape" -Root $tmp }
    Check        "accept relative contained path" { $r = Assert-RelativeContained -Name "ResultsPath" -Value "results.xml" -Root $tmp; if (-not $r.StartsWith((Resolve-Path $tmp).Path)) { throw "not contained: $r" } }
    Check        "ProjectPath derives from this worktree, not a hardcoded checkout" {
        $expected = (Resolve-Path (Join-Path $scriptRoot "..")).Path
        if ($WorktreeRoot -ne $expected) { throw "WorktreeRoot '$WorktreeRoot' != script's worktree '$expected'" }
        if ($ProjectPath -ne $WorktreeRoot) { throw "ProjectPath '$ProjectPath' != worktree '$WorktreeRoot'" }
    }

    # --- concurrent process probe / blocker info ---
    Check "concurrent-Unity probe returns array" { $p = Get-ConcurrentUnityProcesses -Names "runner_selftest_no_such_process"; if ($null -eq $p -or $p.Count -ne 0) { throw "expected empty array" } }
    Check "blocker info records PID and a project path" {
        $me = Get-Process -Id $PID
        $b = @(Get-BlockerInfo -Processes @($me))
        if ($b.Count -ne 1 -or $b[0].pid -ne $PID) { throw "pid not recorded" }
        if (-not $b[0].projectPath) { throw "projectPath field missing" }
    }
    Check "projectPath parsed from a bare command line" { $v = Get-ProjectPathFromCommandLine 'Unity.exe -batchmode -projectPath C:\a\b -runTests'; if ($v -ne 'C:\a\b') { throw "got '$v'" } }
    Check "projectPath parsed from a quoted command line" { $v = Get-ProjectPathFromCommandLine '"C:\Program Files\Unity.exe" -batchmode -projectPath "C:\my proj\x" -logFile a'; if ($v -ne 'C:\my proj\x') { throw "got '$v'" } }
    Check "projectPath parsed from a quoted-flag worker command line" { $v = Get-ProjectPathFromCommandLine 'Unity.exe "-adb2" "-projectPath" "C:/w/p" "-logFile" "x"'; if ($v -ne 'C:/w/p') { throw "got '$v'" } }
    Check "no -projectPath gives null" { if ($null -ne (Get-ProjectPathFromCommandLine 'Unity.exe -batchmode')) { throw "expected null" } }

    # --- git index.lock / guarded remove ---
    Check "git index.lock detected when present" {
        $fakeRoot = Join-Path $tmp "fakerepo"; New-Item -ItemType Directory -Force -Path (Join-Path $fakeRoot ".git") | Out-Null
        $lock = Join-Path $fakeRoot ".git/index.lock"; Set-Content -Path $lock -Value "x"
        $detected = Get-GitIndexLockPath -Root $fakeRoot
        if (-not (Test-Path $detected)) { throw "did not resolve/detect the lock at $detected" }
    }
    Check "guarded remove deletes stale output" {
        $f = Join-Path $tmp "stale.xml"; Set-Content -Path $f -Value "old"
        Invoke-GuardedRemove -Path $f
        if (Test-Path $f) { throw "stale file still present" }
        Invoke-GuardedRemove -Path (Join-Path $tmp "does_not_exist.xml")
    }

    # --- log scans ---
    Check "log hard-error scan finds error CS" { $lg = New-Log "cs.log" @("ok","Assets\X.cs(1,1): error CS0103: bad","done"); if ((Get-LogHardErrors -LogPath $lg).Count -eq 0) { throw "not detected" } }
    Check "log hard-error scan finds Aborting batchmode" { $lg = New-Log "abort.log" @("start","Aborting batchmode due to failure"); if ((Get-LogHardErrors -LogPath $lg).Count -eq 0) { throw "not detected" } }
    Check "clean log has no hard errors" { if ((Get-LogHardErrors -LogPath $cleanLog).Count -ne 0) { throw "false positive" } }
    Check "BENIGN licensing lines from real successful logs never count as licensing failure" {
        $lg = New-Log "benign_lic.log" $LicensingBenignExamples
        $ev = @(Get-LicensingFailureEvidence -LogPath $lg)
        if ($ev.Count -ne 0) { throw "false positive: $($ev[0].Line)" }
    }
    Check "fatal licensing signature is detected" {
        $lg = New-Log "fatal_lic.log" @("[Licensing::Module] LicensingClient has failed validation; ignoring","No valid Unity Editor license found. Please activate your license.")
        if (@(Get-LicensingFailureEvidence -LogPath $lg).Count -ne 1) { throw "not detected" }
    }

    # --- results XML validation ---
    Expect-Throw "missing XML rejected"        { Get-ValidatedResults -Path (Join-Path $tmp "nope.xml") } "missing"
    Expect-Throw "0-byte XML rejected as empty" { $e = Join-Path $tmp "empty.xml"; [System.IO.File]::WriteAllBytes($e, [byte[]]@()); Get-ValidatedResults -Path $e } "empty \(0 bytes\)"
    Expect-Throw "whitespace-only XML rejected as empty" { $e = New-Xml "ws.xml" "   "; Get-ValidatedResults -Path $e } "empty"
    Expect-Throw "malformed XML rejected"      { Get-ValidatedResults -Path (New-Xml "bad.xml" "<not-closed>") } "malformed"
    Expect-Throw "no <test-run> root rejected"  { Get-ValidatedResults -Path (New-Xml "root.xml" "<other/>") } "no <test-run>"
    Expect-Throw "zero-test XML rejected"      { Get-ValidatedResults -Path (New-Xml "zero.xml" '<test-run testcasecount="0" passed="0" failed="0" skipped="0"></test-run>') } "Zero tests"
    Expect-Throw "summary with NO test-case records rejected (cannot be trusted)" { Get-ValidatedResults -Path (New-Xml "norecs.xml" '<test-run testcasecount="83" passed="83" failed="0" skipped="0"></test-run>') } "no <test-case> records"
    Expect-Throw "summary disagreeing with records rejected" { Get-ValidatedResults -Path (New-Xml "mismatch.xml" '<test-run testcasecount="5" passed="5" failed="0" skipped="0"><test-case result="Passed"/></test-run>') } "inconsistent"
    Expect-Throw "all-skipped run rejected (nothing executed)" { Get-ValidatedResults -Path (New-Xml "skip.xml" '<test-run testcasecount="2" passed="0" failed="0" skipped="2"><test-case result="Skipped"/><test-case result="Skipped"/></test-run>') } "No test executed"
    Expect-Throw "failed attribute disagreeing with records rejected" { Get-ValidatedResults -Path (New-Xml "failattr.xml" '<test-run testcasecount="2" passed="2" failed="1" skipped="0"><test-case result="Passed"/><test-case result="Passed"/></test-run>') } "inconsistent"
    Check        "valid XML returns counts from the records" {
        $r = Get-ValidatedResults -Path (New-Xml "ok.xml" $okXml)
        if ($r.Total -ne 3 -or $r.Executed -ne 3 -or $r.Passed -ne 3 -or $r.Failed -ne 0) { throw "bad parse: $($r | ConvertTo-Json -Compress)" }
    }

    # --- -quit / exit-code table ---
    Expect-Throw "reject -quit in args" { Assert-NoQuit -UnityArgs @("-batchmode","-runTests","-quit") }
    Check        "accept args without -quit" { Assert-NoQuit -UnityArgs @("-batchmode","-runTests","-testPlatform","EditMode") }
    Check        "exit codes are unique" { $v = @($ExitCodes.Values); if (($v | Select-Object -Unique).Count -ne $v.Count) { throw "duplicate exit code" } }
    Check        "lock starvation, licensing and refusal have different exit codes" {
        if ($ExitCodes.LOCK_STARVED -eq $ExitCodes.UNITY_LICENSING_FAILURE -or $ExitCodes.LOCK_STARVED -eq $ExitCodes.PREFLIGHT_REFUSED -or $ExitCodes.UNITY_LICENSING_FAILURE -eq $ExitCodes.PREFLIGHT_REFUSED) { throw "collision" }
        if ($ExitCodes.PREFLIGHT_REFUSED -eq $ExitCodes.TESTS_FAILED) { throw "refusal must not look like a test failure" }
    }

    # --- exit code reader ---
    Check "real exit code is read from a finished process" {
        $p = Start-Process -FilePath "cmd.exe" -ArgumentList "/c","exit 7" -PassThru -WindowStyle Hidden
        $null = $p.Handle
        $c = Get-ProcessExitCodeSafe -Proc $p
        if ($c -ne 7) { throw "expected 7, got '$c'" }
    }

    # --- classifier table ---
    $okX = New-Xml "c_ok.xml" $okXml; $failX = New-Xml "c_fail.xml" $failXml
    $missX = Join-Path $tmp "c_missing.xml"; $emptyX = Join-Path $tmp "c_empty.xml"; [System.IO.File]::WriteAllBytes($emptyX, [byte[]]@())
    $csLog = New-Log "c_cs.log" @("Assets\A.cs(1,1): error CS0103: nope")
    $abLog = New-Log "c_ab.log" @("Aborting batchmode due to failure: exception")
    $licLog = New-Log "c_lic.log" @("[Licensing::Module] Error: Access token is unavailable; failed to update","No valid Unity Editor license found. Please activate your license.")
    $benLog = New-Log "c_ben.log" $LicensingBenignExamples
    function Expect-Outcome {
        param([string]$Name, [string]$Verdict, [hashtable]$Params)
        Check $Name {
            $o = Resolve-RunOutcome @Params
            if ($o.Verdict -ne $Verdict) { throw "verdict '$($o.Verdict)' expected '$Verdict' ($($o.Reason))" }
            if ($o.RunnerExit -ne $ExitCodes[$Verdict]) { throw "runner exit $($o.RunnerExit) != $($ExitCodes[$Verdict])" }
        }
    }
    Expect-Outcome "classify: green XML + Unity 0 = PASSED"                       PASSED                  @{ UnityExitCode=0; LogPath=$cleanLog; ResultsPath=$okX }
    Expect-Outcome "classify: failed test, Unity 2 = TESTS_FAILED"                TESTS_FAILED            @{ UnityExitCode=2; LogPath=$cleanLog; ResultsPath=$failX }
    Expect-Outcome "classify: MISSING XML is never PASSED (Unity 0)"              RESULTS_INVALID         @{ UnityExitCode=0; LogPath=$cleanLog; ResultsPath=$missX }
    Expect-Outcome "classify: EMPTY XML is never PASSED (Unity 0)"                RESULTS_INVALID         @{ UnityExitCode=0; LogPath=$cleanLog; ResultsPath=$emptyX }
    Expect-Outcome "classify: green XML but Unity exit 1 is NOT a pass"           UNITY_EXIT_INCONSISTENT @{ UnityExitCode=1; LogPath=$cleanLog; ResultsPath=$okX }
    Expect-Outcome "classify: unreadable Unity exit code is NOT a pass"           UNITY_EXIT_INCONSISTENT @{ UnityExitCode=$null; LogPath=$cleanLog; ResultsPath=$okX }
    Expect-Outcome "classify: compiler error"                                     COMPILE_OR_BATCH_ABORT  @{ UnityExitCode=1; LogPath=$csLog; ResultsPath=$missX }
    Expect-Outcome "classify: batch abort, no XML"                                COMPILE_OR_BATCH_ABORT  @{ UnityExitCode=1; LogPath=$abLog; ResultsPath=$missX }
    Expect-Outcome "classify: batch abort even WITH a green XML"                  COMPILE_OR_BATCH_ABORT  @{ UnityExitCode=0; LogPath=$abLog; ResultsPath=$okX }
    Expect-Outcome "classify: fatal licensing + no XML = UNITY_LICENSING_FAILURE" UNITY_LICENSING_FAILURE @{ UnityExitCode=1; LogPath=$licLog; ResultsPath=$missX }
    Expect-Outcome "classify: BENIGN licensing lines + no XML is NOT licensing"   RESULTS_INVALID         @{ UnityExitCode=1; LogPath=$benLog; ResultsPath=$missX }
    Expect-Outcome "classify: launch failure"                                     UNITY_LAUNCH_FAILED     @{ Launched=$false; LogPath=$cleanLog; ResultsPath=$missX }
    Expect-Outcome "classify: killed = TIMEOUT_OR_STALL"                          TIMEOUT_OR_STALL        @{ Killed=$true; KillReason="stalled"; LogPath=$cleanLog; ResultsPath=$missX }
    # --- stall detection: log AND CPU must both be flat ---
    Check "stall: log flat + CPU advancing is NOT stalled (a quiet CPU-bound test is never killed)" {
        $t0 = Get-Date; $st = New-StallState -Start $t0; $stalled = $false; $cpu = 0.0
        for ($i = 1; $i -le 20; $i++) { $cpu += 14.0; $stalled = Update-StallState -State $st -Now $t0.AddSeconds(15 * $i) -LogLength 500 -CpuSeconds $cpu -StallCheckSeconds 120 -CpuActiveFraction 0.05 }
        if ($stalled) { throw "killed a busy run after $([int]$st.LogFlatSeconds)s of quiet log" }
        if ($st.LogFlatSeconds -le 120) { throw "fixture did not hold the log flat long enough" }
    }
    Check "stall: log flat + CPU flat IS stalled (exit 124 class)" {
        $t0 = Get-Date; $st = New-StallState -Start $t0; $stalled = $false; $cpu = 3.0
        for ($i = 1; $i -le 12; $i++) { $cpu += 0.01; $stalled = Update-StallState -State $st -Now $t0.AddSeconds(15 * $i) -LogLength 500 -CpuSeconds $cpu -StallCheckSeconds 120 -CpuActiveFraction 0.05; if ($stalled) { break } }
        if (-not $stalled) { throw "a deadlocked run (flat log, idle CPU) was not detected" }
        $o = Resolve-RunOutcome -Killed $true -KillReason "stalled" -LogPath $cleanLog -ResultsPath $missX
        if ($o.Verdict -ne "TIMEOUT_OR_STALL" -or $o.RunnerExit -ne 124) { throw "stalled run classified '$($o.Verdict)' / $($o.RunnerExit)" }
    }
    Check "stall: a growing log is never stalled, even with idle CPU" {
        $t0 = Get-Date; $st = New-StallState -Start $t0; $stalled = $false; $len = 100
        for ($i = 1; $i -le 30; $i++) { $len += 10; $stalled = Update-StallState -State $st -Now $t0.AddSeconds(15 * $i) -LogLength $len -CpuSeconds 1.0 -StallCheckSeconds 120 -CpuActiveFraction 0.05 }
        if ($stalled) { throw "killed a run whose log is still growing" }
    }
    Check "stall: unreadable CPU falls back to the log-only rule" {
        $t0 = Get-Date; $st = New-StallState -Start $t0; $stalled = $false
        for ($i = 1; $i -le 12; $i++) { $stalled = Update-StallState -State $st -Now $t0.AddSeconds(15 * $i) -LogLength 500 -CpuSeconds $null -StallCheckSeconds 120 -CpuActiveFraction 0.05; if ($stalled) { break } }
        if (-not $stalled) { throw "log-flat run with no CPU reading was not stalled" }
    }
    Check "stall: a CPU burst resets the CPU-flat clock" {
        $t0 = Get-Date; $st = New-StallState -Start $t0; $cpu = 0.0
        for ($i = 1; $i -le 6; $i++) { $cpu += 0.01; [void](Update-StallState -State $st -Now $t0.AddSeconds(15 * $i) -LogLength 500 -CpuSeconds $cpu -StallCheckSeconds 120 -CpuActiveFraction 0.05) }
        $cpu += 10.0; [void](Update-StallState -State $st -Now $t0.AddSeconds(15 * 7) -LogLength 500 -CpuSeconds $cpu -StallCheckSeconds 120 -CpuActiveFraction 0.05)
        if ($st.CpuFlatSeconds -gt 1) { throw "CPU burst did not reset the flat clock ($($st.CpuFlatSeconds)s)" }
    }
    Check "stall: results XML present and Unity exited => normal verdict, stall logic never consulted" {
        $o = Resolve-RunOutcome -UnityExitCode 0 -LogPath $cleanLog -ResultsPath $okX
        if ($o.Verdict -ne "PASSED") { throw "got '$($o.Verdict)'" }
    }
    Check "classifier keeps the REAL Unity exit code in its result" { $o = Resolve-RunOutcome -UnityExitCode 2 -LogPath $cleanLog -ResultsPath $failX; if ($o.UnityExitCode -ne 2) { throw "lost the code" } }

    # --- lock owner records ---
    Check "lock info reports a LIVE holder with PID and project path" {
        $lk = Join-Path $tmp "live.lock"
        [ordered]@{ pid = $PID; owner = "t"; startedAt = (Get-Date).ToString("o"); projectPath = "C:\some\proj"; worktreeRoot = "C:\some" } | ConvertTo-Json | Set-Content $lk
        $i = Get-LockOwnerInfo -Path $lk
        if (-not $i.alive -or [int]$i.pid -ne $PID -or $i.projectPath -ne "C:\some\proj") { throw ($i | ConvertTo-Json -Compress) }
    }
    Check "lock info reports a DEAD holder as not alive" {
        $lk = Join-Path $tmp "dead.lock"
        [ordered]@{ pid = 2147483000; owner = "t"; startedAt = (Get-Date).ToString("o") } | ConvertTo-Json | Set-Content $lk
        $i = Get-LockOwnerInfo -Path $lk
        if ($i.alive) { throw "reported alive" }
        if ($i.projectPath -ne "(not recorded)") { throw "should say not recorded for an old-format lock" }
    }
    Check "unparseable lock is reported, not thrown" { $lk = Join-Path $tmp "junk.lock"; Set-Content $lk "not json {{{"; $i = Get-LockOwnerInfo -Path $lk; if (-not $i.exists -or $i.parseable) { throw "wrong flags" } }
    Check "a lock owned by someone else is never removed" {
        $lk = Join-Path $tmp "other.lock"
        [ordered]@{ pid = 4; owner = "other"; startedAt = (Get-Date).ToString("o") } | ConvertTo-Json | Set-Content $lk
        Remove-OwnedUnityBatchLock -Path $lk -OwnerPid $PID
        if (-not (Test-Path $lk)) { throw "removed another owner's lock" }
    }
    Check "a lock owned by this process is removed" {
        $lk = Join-Path $tmp "mine.lock"
        [ordered]@{ pid = $PID; owner = "me"; startedAt = (Get-Date).ToString("o") } | ConvertTo-Json | Set-Content $lk
        Remove-OwnedUnityBatchLock -Path $lk -OwnerPid $PID
        if (Test-Path $lk) { throw "own lock left behind" }
    }

    # --- status file / result line ---
    Check "status file round-trips and the result line carries the real Unity exit code" {
        $st = [ordered]@{ verdict = "TESTS_FAILED"; runnerExitCode = 1; unityExitCode = 2; reason = "1 of 3"; results = [ordered]@{ executed = 3; passed = 2; failed = 1; skipped = 0 } }
        $sp = Join-Path $tmp "status.json"; Write-RunnerStatusFile -Path $sp -Status $st
        $back = Get-Content $sp -Raw | ConvertFrom-Json
        if ($back.unityExitCode -ne 2 -or $back.verdict -ne "TESTS_FAILED") { throw "round trip lost data" }
        $line = Format-RunnerResultLine -Status $st
        if ($line -notmatch 'unityExitCode=2' -or $line -notmatch 'runnerExitCode=1') { throw $line }
    }
    Check "result line says unityExitCode=none when unavailable (never a fake 0)" {
        $line = Format-RunnerResultLine -Status ([ordered]@{ verdict = "UNITY_EXIT_INCONSISTENT"; runnerExitCode = 8; unityExitCode = $null; reason = "x"; results = $null })
        if ($line -notmatch 'unityExitCode=none') { throw $line }
    }

    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host ""
    if ($fails -eq 0) { Write-Host "SELFTEST: all guard checks passed."; exit 0 }
    else { Write-Host "SELFTEST: $fails guard check(s) FAILED."; exit 1 }
}

# ---------------------------------------------------------------------------
# Run state: the status record every exit path fills in and always writes.
# ---------------------------------------------------------------------------
$script:StatusFull = $null
$script:Status = [ordered]@{
    schema = "run_editmode_tests.status/1"
    verdict = $null; runnerExitCode = $null; unityExitCode = $null; reason = $null
    startedAt = (Get-Date).ToString("o"); endedAt = $null
    runner = [ordered]@{ pid = $PID; machine = $env:COMPUTERNAME; script = $MyInvocation.MyCommand.Path; psVersion = $PSVersionTable.PSVersion.ToString() }
    project = [ordered]@{ path = $ProjectPath; worktreeRoot = $WorktreeRoot }
    request = [ordered]@{ testFilter = $TestFilter; testFilters = @($TestFilters); classListFile = $ClassListFile; testPlatform = $TestPlatform; resultsPath = $ResultsPath; logPath = $LogPath }
    results = $null; log = $null
    lock = [ordered]@{ file = $null; acquired = $false; attempts = 0; waitedSeconds = 0; blocker = $null }
    blockers = @()
    classes = @()
}

# Single exit funnel: records the verdict, ALWAYS writes the status file and prints the result line.
function Complete-Run {
    param([Parameter(Mandatory)][string]$Verdict, [string]$Reason = "", [Nullable[int]]$UnityExitCode = $null, $Results = $null)
    $script:Status.verdict = $Verdict
    $script:Status.runnerExitCode = $script:ExitCodes[$Verdict]
    $script:Status.reason = $Reason
    if ($null -ne $UnityExitCode) { $script:Status.unityExitCode = [int]$UnityExitCode }
    if ($null -ne $Results) {
        $script:Status.results = [ordered]@{ total = $Results.Total; executed = $Results.Executed; passed = $Results.Passed; failed = $Results.Failed; skipped = $Results.Skipped; inconclusive = $Results.Inconclusive }
    }
    $script:Status.endedAt = (Get-Date).ToString("o")
    Write-RunnerStatusFile -Path $script:StatusFull -Status $script:Status
    if ($Verdict -eq "PASSED") { Write-Host "TESTS PASSED: $Reason" } else { Write-Host "NOT PASSED [$Verdict]: $Reason" }
    if ($script:StatusFull) { Write-Host "Status file: $script:StatusFull" }
    Write-Host (Format-RunnerResultLine -Status $script:Status)
    exit $script:Status.runnerExitCode
}

# ---------------------------------------------------------------------------
# Preflight guards (run in order, all BEFORE any Unity launch or lock creation).
# ---------------------------------------------------------------------------
# The status file is resolved FIRST and on its own, so even a refusal caused by a bad -ResultsPath /
# -LogPath / -BatchOutDir still leaves a status file behind. If the requested or derived status
# path is itself invalid, fall back to <worktree>/runner_status.json rather than writing nothing.
try {
    $statusRel = if ($StatusPath -ne "") { $StatusPath }
                 elseif ($ClassListFile -ne "") { "$BatchOutDir/runner_status.json" }
                 else { [System.IO.Path]::ChangeExtension($ResultsPath, ".runner.json") }
    $script:StatusFull = Assert-RelativeContained -Name "StatusPath" -Value $statusRel -Root $ProjectPath
}
catch {
    try {
        $script:StatusFull = Assert-RelativeContained -Name "StatusPath" -Value "runner_status.json" -Root $ProjectPath
        Write-Host "NOTE: requested/derived status path is not usable ($($_.Exception.Message)); writing runner_status.json in the worktree root instead."
    }
    catch { $script:StatusFull = $null }
}
try {
    $resultsFull = Assert-RelativeContained -Name "ResultsPath" -Value $ResultsPath -Root $ProjectPath
    $logFull     = Assert-RelativeContained -Name "LogPath"     -Value $LogPath     -Root $ProjectPath
    $null        = Assert-RelativeContained -Name "BatchOutDir"  -Value $BatchOutDir  -Root $ProjectPath
}
catch {
    Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason $_.Exception.Message
}

# Refuse to run against tracked code/config edits. Ignore Unity metadata and generated
# content so a tree with only .meta/untracked noise remains runnable.
$guardHead = (& git -C $ProjectPath rev-parse --short HEAD 2>$null).Trim()
$guardPaths = @("*.cs", "*.json", "*.csv", "*.asmdef", "*.asset")
$guardNames = @(& git -C $ProjectPath diff --name-only -- Assets Config 2>$null)
$guardDiff = @($guardNames | Where-Object {
    $_ -match '\.(cs|json|csv|asmdef|asset)$' -and
    $_ -notmatch '\.meta$' -and
    $_ -notmatch '(^|/|\\)(Library|Temp|artifacts)(/|\\)' -and
    $_ -notmatch '^Assets/Resources/.+\.(png|jpg)$'
})
Write-Host "PRE-RUN GIT GUARD: HEAD=$guardHead"
Write-Host "PRE-RUN GIT GUARD: checked=Assets/Config {*.cs,*.json,*.csv,*.asmdef,*.asset}, excluding *.meta, Library, Temp, artifacts, Resources image files"
$guardResult = if ($guardDiff.Count -eq 0) { "CLEAN" } else { "DIRTY" }
Write-Host "PRE-RUN GIT GUARD: result=$guardResult"
if ($guardDiff.Count -gt 0) {
    $details = ($guardDiff -join " | ")
    Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason "Tracked Assets/Config changes present before Unity launch: $details"
}

# refuse if Unity or UnityPackageManager is already running; record every blocker's PID + project.
$concurrent = Get-ConcurrentUnityProcesses
if ($concurrent.Count -gt 0) {
    $script:Status.blockers = @(Get-BlockerInfo -Processes $concurrent)
    $names = ($script:Status.blockers | ForEach-Object { "$($_.name)#$($_.pid) project=$($_.projectPath)" }) -join "; "
    Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason "Foreign Unity process(es) already running (exclusive project lock): $names."
}

# refuse if a Git operation is mid-flight (index.lock present).
$gitIndexLock = Get-GitIndexLockPath -Root $ProjectPath
if (Test-Path $gitIndexLock) {
    Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason "Git index.lock present at '$gitIndexLock' (a Git operation is in progress). Do not run mid-commit/mid-rebase."
}

# Unity executable must exist (guarded launch precondition).
if (-not (Test-Path $UnityExe)) {
    Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason "Unity.exe not found at '$UnityExe'."
}

# ---------------------------------------------------------------------------
# One Unity process. Returns the facts; the classifier decides what they mean.
# ---------------------------------------------------------------------------
function Invoke-SingleRun {
    param(
        [string]$ResultsPath,
        [string]$LogPath,
        [string]$TestFilter,
        [int]$TimeoutMinutes,
        [int]$StallCheckSeconds,
        [string[]]$MultiFilter = @()
    )

    $resultsFull = Assert-RelativeContained -Name "ResultsPath" -Value $ResultsPath -Root $ProjectPath
    $logFull     = Assert-RelativeContained -Name "LogPath"     -Value $LogPath     -Root $ProjectPath
    Invoke-GuardedRemove -Path $logFull
    Invoke-GuardedRemove -Path $resultsFull
    # Last-test marker: the Editor callback (Assets/Editor/TestRunLastTestMarker.cs) rewrites this small file at every test start, so a
    # killed run can still say which test was running even when the (buffered) log cannot.
    $lastTestRel = "last_test_" + [System.IO.Path]::GetFileNameWithoutExtension($ResultsPath) + ".txt"
    $lastTestFull = Assert-RelativeContained -Name "LastTestFile" -Value $lastTestRel -Root $ProjectPath
    Invoke-GuardedRemove -Path $lastTestFull

    $unityArgs = @(
        "-batchmode", "-projectPath", $ProjectPath,
        "-runTests", "-testPlatform", $TestPlatform,
        "-testResults", $ResultsPath, "-logFile", $LogPath,
        "-lastTestFile", $lastTestRel
    )
    if ($TestLogDiet) { $unityArgs += "-test-log-diet" }
    if ($MultiFilter.Count -gt 0) {
        # Unity does NOT OR repeated -testFilter flags; it takes a semicolon-separated list.
        $unityArgs += @("-testFilter", ($MultiFilter -join ';'))
        Write-Host "Multi-filter run ($($MultiFilter.Count) filters, one shared Unity process): $($MultiFilter -join ', ')"
    }
    elseif ($TestFilter -ne "") {
        $unityArgs += @("-testFilter", $TestFilter)
    }

    Assert-NoQuit -UnityArgs $unityArgs

    # Guarded launch: a failed Start-Process is a verdict, not a null-ref later.
    $proc = $null
    try {
        $proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -WorkingDirectory $ProjectPath -PassThru -ErrorAction Stop
    }
    catch {
        Write-Host "Failed to launch Unity ('$UnityExe'): $($_.Exception.Message)"
        return [pscustomobject]@{ Launched = $false; Killed = $false; KillReason = ""; UnityExitCode = $null; LaunchError = $_.Exception.Message; UnityPid = $null }
    }
    if ($null -eq $proc) {
        Write-Host "Failed to launch Unity ('$UnityExe'): Start-Process returned no process object."
        return [pscustomobject]@{ Launched = $false; Killed = $false; KillReason = ""; UnityExitCode = $null; LaunchError = "no process object"; UnityPid = $null }
    }
    # Cache the handle NOW: without it Windows PowerShell can return a null ExitCode later.
    try { $null = $proc.Handle } catch { }

    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    $stall = New-StallState -Start (Get-Date)
    $lastLogLength = -1
    $stalledNow = $false

    while (-not $proc.HasExited -and (Get-Date) -lt $deadline) {
        Start-Sleep -Seconds $PollSeconds
        $currentLength = if (Test-Path $logFull) { (Get-Item $logFull).Length } else { 0 }
        $lastLogLength = $currentLength
        $cpuSeconds = $null
        try { $proc.Refresh(); $cpuSeconds = $proc.TotalProcessorTime.TotalSeconds } catch { $cpuSeconds = $null }
        $stalledNow = Update-StallState -State $stall -Now (Get-Date) -LogLength $currentLength -CpuSeconds $cpuSeconds -StallCheckSeconds $StallCheckSeconds -CpuActiveFraction $CpuActiveFraction
        if ($stalledNow) {
            Write-Host "STALLED: log has not grown in $([int]$stall.LogFlatSeconds)s (last size $lastLogLength bytes) AND Unity CPU has been flat for $([int]$stall.CpuFlatSeconds)s - killing early."
            break
        }
    }

    if (-not $proc.HasExited) {
        $reason = if ((Get-Date) -ge $deadline) { "exceeded $TimeoutMinutes minute timeout" } else { "log and Unity CPU both flat for over $StallCheckSeconds seconds" }
        Write-Host "TIMEOUT/STALL: Unity EditMode run $reason - killing process tree (PID $($proc.Id))."
        if (Test-Path -LiteralPath $lastTestFull) {
            Write-Host "LAST TEST STARTED ($lastTestRel): $((Get-Content -LiteralPath $lastTestFull -Raw -ErrorAction SilentlyContinue).Trim())"
        }
        else {
            Write-Host "LAST TEST STARTED: unknown ($lastTestRel was not written - the Editor marker did not run before the stall)."
        }
        # Whole tree, so no orphaned worker keeps holding the project after the runner exits.
        & taskkill.exe /PID $proc.Id /T /F 2>&1 | Out-Null
        if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
        return [pscustomobject]@{ Launched = $true; Killed = $true; KillReason = $reason; UnityExitCode = $null; LaunchError = $null; UnityPid = $proc.Id }
    }

    $code = Get-ProcessExitCodeSafe -Proc $proc
    $codeTxt = if ($null -eq $code) { "unavailable" } else { "$code" }
    Write-Host "Unity exited with code $codeTxt."
    return [pscustomobject]@{ Launched = $true; Killed = $false; KillReason = ""; UnityExitCode = $code; LaunchError = $null; UnityPid = $proc.Id }
}

# ---------------------------------------------------------------------------
# Cross-seat lock: claim .unity_batch.lock atomically; release on exit. Per-worktree, as before.
# ---------------------------------------------------------------------------
$lockFile = Join-Path $ProjectPath ".unity_batch.lock"
$script:Status.lock.file = $lockFile

$lockStart = Get-Date
$lockDeadline = $lockStart.AddSeconds($LockWaitSeconds)
$lockAttempt = 0
$lockAcquired = $false
$lastBlocker = $null

while (-not $lockAcquired) {
    $lockAttempt++
    if (Try-AcquireUnityBatchLock -Path $lockFile -OwnerPid $PID) {
        # Re-check for a live interactive Editor after acquiring, so nothing slips in before launch.
        $late = Get-ConcurrentUnityProcesses
        if ($late.Count -gt 0) {
            Remove-OwnedUnityBatchLock -Path $lockFile -OwnerPid $PID
            $lastBlocker = [ordered]@{ kind = "foreign-unity"; processes = @(Get-BlockerInfo -Processes $late) }
            Write-Host "Unity started outside this lock (likely an interactive Editor) - releasing and waiting."
        }
        else { $lockAcquired = $true; break }
    }
    else {
        $held = Get-LockOwnerInfo -Path $lockFile
        if ($held.exists -and $held.parseable -and $held.pid -and -not $held.alive) {
            Write-Host "Stale lock file found (owner process $($held.pid) no longer running) - reclaiming it."
            Remove-Item $lockFile -Force -ErrorAction SilentlyContinue
            # Only retry at once if the delete really worked; otherwise fall through to the
            # deadline check so an undeletable lock cannot spin this loop forever.
            if (-not (Test-Path $lockFile)) { continue }
        }
        $lastBlocker = [ordered]@{ kind = "lock-holder"; holder = $held }
    }

    if ((Get-Date) -ge $lockDeadline) {
        $script:Status.lock.attempts = $lockAttempt
        $script:Status.lock.waitedSeconds = [int]((Get-Date) - $lockStart).TotalSeconds
        $script:Status.lock.blocker = $lastBlocker
        if ($lastBlocker -and $lastBlocker.kind -eq "lock-holder") {
            $h = $lastBlocker.holder
            $who = "PID $($h.pid) alive=$($h.alive) project='$($h.projectPath)' owner='$($h.owner)' since $($h.startedAt)"
        }
        elseif ($lastBlocker) {
            $who = ($lastBlocker.processes | ForEach-Object { "$($_.name)#$($_.pid) project=$($_.projectPath)" }) -join "; "
        }
        else { $who = "unknown blocker" }
        Complete-Run -Verdict "LOCK_STARVED" -Reason "Starved waiting for the shared Unity batch lock after $lockAttempt attempts over $($script:Status.lock.waitedSeconds)s (ceiling ${LockWaitSeconds}s). This is contention, NOT a Unity or licensing failure. Blocked by: $who. Lock file: $lockFile."
    }

    $baseDelaySeconds = [Math]::Min(30, [Math]::Pow(2, [Math]::Min($lockAttempt, 5)))
    $jitterSeconds = Get-Random -Minimum 0.0 -Maximum ($baseDelaySeconds * 0.5)
    $remaining = ($lockDeadline - (Get-Date)).TotalSeconds
    Start-Sleep -Seconds ([Math]::Max(0.2, [Math]::Min($baseDelaySeconds + $jitterSeconds, $remaining + 0.2)))
}
$script:Status.lock.acquired = $true
$script:Status.lock.attempts = $lockAttempt
$script:Status.lock.waitedSeconds = [int]((Get-Date) - $lockStart).TotalSeconds

try {

if ($ClassListFile -ne "") {
    if (-not (Test-Path $ClassListFile)) {
        Complete-Run -Verdict "PREFLIGHT_REFUSED" -Reason "ClassListFile not found: $ClassListFile"
    }

    $outDirFull = Assert-RelativeContained -Name "BatchOutDir" -Value $BatchOutDir -Root $ProjectPath
    New-Item -ItemType Directory -Force -Path $outDirFull | Out-Null

    $classes = @(Get-Content $ClassListFile | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne "" })
    $totalPassed = 0; $totalFailed = 0; $totalCases = 0; $totalExecuted = 0
    $summaryLines = @()
    $classOutcomes = @()
    # Worst outcome wins the batch exit code (most alarming first).
    $severity = @("TIMEOUT_OR_STALL","UNITY_LICENSING_FAILURE","UNITY_LAUNCH_FAILED","COMPILE_OR_BATCH_ABORT","UNITY_EXIT_INCONSISTENT","RESULTS_INVALID","TESTS_FAILED")

    foreach ($class in $classes) {
        $filter = "$NamespacePrefix$class"
        $classResults = "$BatchOutDir/$class.results.xml"
        $classLog = "$BatchOutDir/$class.log"

        Write-Host "=== Running $class ==="
        $run = Invoke-SingleRun -ResultsPath $classResults -LogPath $classLog -TestFilter $filter -TimeoutMinutes $TimeoutMinutes -StallCheckSeconds $StallCheckSeconds
        $o = Resolve-RunOutcome -UnityExitCode $run.UnityExitCode -Launched $run.Launched -Killed $run.Killed -KillReason $run.KillReason -LaunchError $run.LaunchError `
                -LogPath (Join-Path $ProjectPath $classLog) -ResultsPath (Join-Path $ProjectPath $classResults)
        $classOutcomes += $o
        $cases = if ($o.Results) { $o.Results.Total } else { "-" }
        $pass  = if ($o.Results) { $o.Results.Passed } else { "-" }
        $fail  = if ($o.Results) { $o.Results.Failed } else { "-" }
        if ($o.Results) { $totalCases += $o.Results.Total; $totalExecuted += $o.Results.Executed; $totalPassed += $o.Results.Passed; $totalFailed += $o.Results.Failed }
        $uc = if ($null -eq $o.UnityExitCode) { "none" } else { "$($o.UnityExitCode)" }
        $summaryLines += "$class`t$($o.Verdict)`t$cases`t$pass`t$fail`t$uc"
        $script:Status.classes += [ordered]@{ class = $class; verdict = $o.Verdict; runnerExitCode = $o.RunnerExit; unityExitCode = $o.UnityExitCode; reason = $o.Reason; log = $classLog; results = $classResults }
    }

    $summaryPath = Join-Path $outDirFull "SUMMARY.tsv"
    "class`tverdict`tcases`tpassed`tfailed`tunityExitCode" | Out-File -FilePath $summaryPath -Encoding utf8
    $summaryLines | Out-File -FilePath $summaryPath -Encoding utf8 -Append

    Write-Host ""
    Write-Host "=== BATCH RUN COMPLETE ==="
    Write-Host "Classes run: $($classes.Count)"
    Write-Host "Aggregate: $totalCases cases, $totalPassed passed, $totalFailed failed"
    Write-Host "Per-class summary: $summaryPath"

    $agg = [pscustomobject]@{ Total = $totalCases; Executed = $totalExecuted; Passed = $totalPassed; Failed = $totalFailed; Skipped = 0; Inconclusive = 0 }
    $bad = @($classOutcomes | Where-Object { $_.Verdict -ne "PASSED" })
    if ($classes.Count -eq 0) {
        Complete-Run -Verdict "RESULTS_INVALID" -Reason "ClassListFile '$ClassListFile' listed no classes - nothing was run, so nothing is claimed as passed."
    }
    if ($bad.Count -eq 0) {
        Complete-Run -Verdict "PASSED" -Reason "All $($classes.Count) classes passed ($totalExecuted tests executed)." -UnityExitCode 0 -Results $agg
    }
    $worst = $null
    foreach ($v in $severity) { if (@($bad | Where-Object { $_.Verdict -eq $v }).Count -gt 0) { $worst = $v; break } }
    if (-not $worst) { $worst = "UNITY_EXIT_INCONSISTENT" }
    $names = ($bad | ForEach-Object { "$($_.Verdict)" }) -join ", "
    Complete-Run -Verdict $worst -Reason "$($bad.Count) of $($classes.Count) classes did not pass ($names)." -Results $agg
}

$resolvedMulti = @()
if ($TestFilters.Count -gt 0) {
    $resolvedMulti = $TestFilters |
        ForEach-Object { $_ -split ',' } |
        ForEach-Object { $_.Trim() } |
        Where-Object { $_ -ne '' } |
        ForEach-Object {
            if ($_ -like "$NamespacePrefix*") { $_ } else { "$NamespacePrefix$_" }
        }
}

$run = Invoke-SingleRun -ResultsPath $ResultsPath -LogPath $LogPath -TestFilter $TestFilter -TimeoutMinutes $TimeoutMinutes -StallCheckSeconds $StallCheckSeconds -MultiFilter $resolvedMulti
$o = Resolve-RunOutcome -UnityExitCode $run.UnityExitCode -Launched $run.Launched -Killed $run.Killed -KillReason $run.KillReason -LaunchError $run.LaunchError -LogPath $logFull -ResultsPath $resultsFull

$script:Status.log = [ordered]@{ path = $LogPath; hardErrorLines = $o.LogHardErrors; licensingEvidence = $o.LicensingEvidence }
if ($o.Results) { Write-Host "Tests executed: $($o.Results.Executed) of $($o.Results.Total) (passed $($o.Results.Passed), failed $($o.Results.Failed), skipped $($o.Results.Skipped))" }
Complete-Run -Verdict $o.Verdict -Reason $o.Reason -UnityExitCode $o.UnityExitCode -Results $o.Results

}
finally {
    Remove-OwnedUnityBatchLock -Path $lockFile -OwnerPid $PID
}
