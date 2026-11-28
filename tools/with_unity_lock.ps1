# One Unity at a time. Every room runs ANY Unity command through this wrapper, from ANY worktree.
# Usage (one command line in -Cmd; -Work = the worktree the command must run in; add -Short for jobs under ~10 minutes, -Build only for a player/AAB build):
#   powershell -ExecutionPolicy Bypass -File C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity\tools\with_unity_lock.ps1 -Who CR -Short -Work C:\path\to\my\worktree -Cmd "powershell -ExecutionPolicy Bypass -File tools/run_editmode_tests.ps1 -TestFilter X -ResultsPath cr_x.xml -LogPath cr_x.log"
# One shared queue for ALL worktrees: C:\Users\zihan\.codex\UNITY_QUEUE (the lock and the tickets live there, not inside a worktree).
# Order: SHORT jobs (-Short) go before LONG jobs; inside each group first come first served. A long job that has waited more than 12 minutes is promoted to the front. Every job has a hard run cap (short 12 min, normal 15, -Build 60) so nobody waits more than ~15 minutes; use tools/run_classes_queued.ps1 to run long test lists as short slices.
# A running job is never interrupted. Tickets of dead processes are removed. Waits max 90 minutes by default; prints the queue position every minute.
param(
    [string]$Who = "unknown",
    [int]$MaxWaitMinutes = 90,
    [switch]$Short,
    [switch]$Build,
    [switch]$NoUnityWait,
    [double]$CapMinutes = 0,
    [string]$QueueDir = "C:\Users\zihan\.codex\UNITY_QUEUE",
    [string]$Work = "",
    [string]$Cmd = "",
    [string]$Script = "",
    [string[]]$ScriptArgs = @()
)
$root = if ($Work) { $Work } else { Split-Path $PSScriptRoot -Parent }
$lockPath = Join-Path $queueDir "unity.lock"
$ticketDir = Join-Path $queueDir "tickets"
New-Item -ItemType Directory -Force -Path $ticketDir | Out-Null
if ([string]::IsNullOrWhiteSpace($Cmd) -and [string]::IsNullOrWhiteSpace($Script)) { Write-Host 'usage: with_unity_lock.ps1 -Who ROOM [-Short] -Work <worktree> -Script <script.ps1>'; exit 2 }
$displayCommand = if ($Script) { "-File $Script $($ScriptArgs -join ' ')" } else { $Cmd }

$kind = if ($Short) { "S" } else { "L" }
$ticketName = ('{0:D20}_{1}_{2}_{3}.ticket' -f [DateTime]::UtcNow.Ticks, $kind, ($Who -replace '[^A-Za-z0-9]', ''), $PID)
$ticket = Join-Path $ticketDir $ticketName
Set-Content -Path $ticket -Value "$Who $kind $PID $(Get-Date -Format s) work=$root :: $displayCommand"

function Remove-DeadTickets {
    foreach ($f in Get-ChildItem -Path $ticketDir -Filter *.ticket -ErrorAction SilentlyContinue) {
        $pidText = ($f.BaseName -split '_')[-1]
        $p = 0
        if ([int]::TryParse($pidText, [ref]$p)) {
            if (-not (Get-Process -Id $p -ErrorAction SilentlyContinue)) { Remove-Item $f.FullName -Force -ErrorAction SilentlyContinue }
        }
    }
}

function Test-StaleLock {
    if (-not (Test-Path -LiteralPath $lockPath)) { return $false }
    $owner = [string](Get-Content -LiteralPath $lockPath -Raw -ErrorAction SilentlyContinue)
    if ($null -eq $owner) { $owner = "" }
    $owner = $owner.Trim()
    if ([string]::IsNullOrWhiteSpace($owner)) {
        Write-Host "[unity queue] lock text unavailable; relying on the OS-held lock handle"
        return $true
    }
    if ($owner -match 'pid=(?<pid>\d+)' -and -not (Get-Process -Id ([int]$Matches.pid) -ErrorAction SilentlyContinue)) {
        Write-Host "[unity queue] stale lock: owner PID $($Matches.pid) is not alive; reclaiming"
        return $true
    }
    if ($owner -match 'pid=\d+') { return $false }
    $ageMinutes = ((Get-Date) - (Get-Item -LiteralPath $lockPath).LastWriteTime).TotalMinutes
    if ($ageMinutes -gt 3 -and -not (Get-Process Unity -ErrorAction SilentlyContinue)) {
        Write-Host "[unity queue] stale lock: owner text unreadable and lock is $([math]::Round($ageMinutes,1)) minutes old with no Unity.exe; reclaiming"
        return $true
    }
    return $false
}

# Sort key: 0 = short or long-but-waited>45min, 1 = long; then ticket time.
function Get-Order {
    $now = [DateTime]::UtcNow
    $items = foreach ($f in Get-ChildItem -Path $ticketDir -Filter *.ticket -ErrorAction SilentlyContinue) {
        $parts = $f.BaseName -split '_'
        $ticks = 0L; [void][long]::TryParse($parts[0], [ref]$ticks)
        $age = ($now - [DateTime]::new($ticks, [DateTimeKind]::Utc)).TotalMinutes
        $rank = if ($parts[1] -eq 'S' -or $age -gt 12) { 0 } else { 1 }
        [pscustomobject]@{ Name = $f.Name; Rank = $rank; Ticks = $ticks }
    }
    @($items | Sort-Object Rank, Ticks)
}

function Invoke-PostJobCleanup {
    param([int]$FinishedPid, [string]$ProjectRoot)
    $logPath = Join-Path $ProjectRoot "artifacts\post_job_cleanup.log"
    $logDir = Split-Path -Parent $logPath
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    Add-Content -LiteralPath $logPath -Value ("[{0}] finished pid={1} work={2}" -f (Get-Date -Format s), $FinishedPid, $ProjectRoot)

    $gradlew = Join-Path $ProjectRoot "gradlew.bat"
    if (Test-Path -LiteralPath $gradlew) {
        try {
            $gradleOutput = & $gradlew --stop 2>&1 | Out-String
            Add-Content -LiteralPath $logPath -Value ("gradlew --stop exit={0}`n{1}" -f $LASTEXITCODE, $gradleOutput.Trim())
        } catch { Add-Content -LiteralPath $logPath -Value ("gradlew --stop failed: {0}" -f $_.Exception.Message) }
    } else { Add-Content -LiteralPath $logPath -Value "gradlew --stop skipped: no project wrapper" }

    $names = @('Unity','UnityPackageManager','Unity.Licensing.Client','UnityShaderCompiler','il2cpp','UnityLinker','bee_backend','MyriadOfDragons')
    $children = @{}
    $all = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)
    foreach ($p in $all) { $children[[int]$p.ProcessId] = @($children[[int]$p.ProcessId] + @([int]$p.ParentProcessId)) }
    $ownedIds = [System.Collections.Generic.HashSet[int]]::new()
    $queue = [System.Collections.Generic.Queue[int]]::new(); $queue.Enqueue($FinishedPid)
    while ($queue.Count -gt 0) { $parent = $queue.Dequeue(); foreach ($p in $all | Where-Object { $_.ParentProcessId -eq $parent }) { if ($ownedIds.Add([int]$p.ProcessId)) { $queue.Enqueue([int]$p.ProcessId) } } }
    foreach ($p in $all) {
        $name = [IO.Path]::GetFileNameWithoutExtension([string]$p.Name)
        $cmdline = [string]$p.CommandLine
        $pathMatch = $cmdline.IndexOf($ProjectRoot, [StringComparison]::OrdinalIgnoreCase) -ge 0
        $lineageMatch = $ownedIds.Contains([int]$p.ProcessId)
        if (($names -contains $name) -and ($pathMatch -or $lineageMatch)) {
            try { Stop-Process -Id ([int]$p.ProcessId) -Force -ErrorAction Stop; Add-Content -LiteralPath $logPath -Value ("stopped {0} pid={1} parent={2} reason={3}" -f $name, $p.ProcessId, $p.ParentProcessId, $(if ($pathMatch) { 'project-path' } else { 'finished-job-lineage' })) }
            catch { Add-Content -LiteralPath $logPath -Value ("could-not-stop {0} pid={1}: {2}" -f $name, $p.ProcessId, $_.Exception.Message) }
        }
    }
}

$deadline = (Get-Date).AddMinutes($MaxWaitMinutes)
$lastNote = Get-Date '2000-01-01'
$fs = $null
try {
    while ($null -eq $fs) {
        Remove-DeadTickets
        if (Test-StaleLock) {
            try { Remove-Item -LiteralPath $lockPath -Force -ErrorAction Stop } catch { }
        }
        $order = Get-Order
        $pos = 0
        for ($i = 0; $i -lt $order.Count; $i++) { if ($order[$i].Name -eq $ticketName) { $pos = $i + 1 } }
        if ($pos -le 1) {
            try { $fs = [System.IO.File]::Open($lockPath, [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None) } catch { $fs = $null }
        }
        if ($null -eq $fs) {
            if (((Get-Date) - $lastNote).TotalSeconds -ge 60) { Write-Host "[unity queue] $Who waiting, position $pos of $($order.Count) ($kind)"; $lastNote = Get-Date }
            if ((Get-Date) -gt $deadline) { Write-Host "UNITY LOCK TIMEOUT after $MaxWaitMinutes min"; exit 124 }
            Start-Sleep -Seconds 3
        }
    }
    $fs.SetLength(0)
    $stamp = Get-Date -Format s
    $bytes = [System.Text.Encoding]::UTF8.GetBytes("$Who $kind pid=$PID started=$stamp work=$root :: $displayCommand")
    $fs.Write($bytes, 0, $bytes.Length); $fs.Flush()
    # Wait for any Unity process started outside this wrapper (a room still on the old call), up to 12 minutes.
    $until = (Get-Date).AddMinutes(12)
    while (-not $NoUnityWait -and (Get-Process Unity -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Seconds 3 }
    Set-Location $root
    # Hard cap on how long ONE job may hold the lock (so nobody waits more than ~15 minutes): short 12, normal 15, build unlimited-ish (60).
    $cap = if ($CapMinutes -gt 0) { $CapMinutes } elseif ($Build) { 60 } elseif ($Short) { 12 } else { 15 }
    if ($Script) {
        $scriptPath = if ([IO.Path]::IsPathRooted($Script)) { $Script } else { Join-Path $root $Script }
        $childArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-File',$scriptPath) + @($ScriptArgs)
    } else { $childArgs = @('-NoProfile','-ExecutionPolicy','Bypass','-Command',$Cmd) }
    $psi = Start-Process -FilePath "powershell.exe" -ArgumentList $childArgs -WorkingDirectory $root -NoNewWindow -PassThru
    $null = $psi.Handle   # cache the handle so ExitCode is readable after exit
    if (-not $psi.WaitForExit([int]($cap * 60 * 1000))) {
        Write-Host "[unity queue] $Who job exceeded the $cap minute cap: killing it so the queue keeps moving. Split the work into shorter slices (tools/run_classes_queued.ps1) and resubmit the rest."
        & taskkill /PID $psi.Id /T /F | Out-Null
        Invoke-PostJobCleanup -FinishedPid $psi.Id -ProjectRoot $root
        exit 124
    }
    $psi.WaitForExit()
    $jobExit = $psi.ExitCode
    Invoke-PostJobCleanup -FinishedPid $psi.Id -ProjectRoot $root
    exit $jobExit
}
finally {
    if ($fs) { $fs.Dispose() }
    Remove-Item $ticket -Force -ErrorAction SilentlyContinue
}



