# Runs a list of EditMode test classes as SHORT slices, each slice taking its own turn in the shared Unity queue,
# so no room ever waits behind one long batch (max wait target: 15 minutes).
# Usage (from anywhere):
#   powershell -ExecutionPolicy Bypass -File C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity\tools\run_classes_queued.ps1 -Who MT -Work C:\path\to\my\worktree -ClassListFile mt117_batch.txt [-ChunkClasses 3] [-OutDir queued_out]
# - One class name per line in -ClassListFile (relative to -Work, or absolute).
# - Each slice = ChunkClasses classes (default 3) = one ticket (-Short, hard cap 12 minutes) in the shared queue.
# - Resumable: a slice whose <OutDir>\slice_N\runner_status.json already has a verdict is skipped.
# - Prints one line per slice and a final summary; exit code 0 only if every slice passed.
param(
    [Parameter(Mandatory = $true)][string]$Who,
    [Parameter(Mandatory = $true)][string]$Work,
    [Parameter(Mandatory = $true)][string]$ClassListFile,
    [int]$ChunkClasses = 3,
    [string]$OutDir = "queued_out",
    [switch]$NoUnityWait
)
$lock = Join-Path $PSScriptRoot "with_unity_lock.ps1"
$list = if ([IO.Path]::IsPathRooted($ClassListFile)) { $ClassListFile } else { Join-Path $Work $ClassListFile }
$classes = @(Get-Content $list | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne "" })
if ($classes.Count -eq 0) { Write-Host "no classes in $list"; exit 2 }
$outAbs = Join-Path $Work $OutDir
New-Item -ItemType Directory -Force -Path $outAbs | Out-Null
$slices = [math]::Ceiling($classes.Count / [double]$ChunkClasses)
$passed = 0; $failed = 0; $bad = @()
for ($s = 1; $s -le $slices; $s++) {
    $sliceDir = Join-Path $outAbs ("slice_{0:D2}" -f $s)
    $status = Join-Path $sliceDir "runner_status.json"
    if (Test-Path $status) {
        $j = Get-Content $status -Raw | ConvertFrom-Json
        if ($j.verdict) { Write-Host ("slice {0}/{1} already done: {2}" -f $s, $slices, $j.verdict); if ($j.verdict -eq "PASSED") { $passed++ } else { $failed++; $bad += "slice $s $($j.verdict)" }; continue }
    }
    New-Item -ItemType Directory -Force -Path $sliceDir | Out-Null
    $mine = @($classes | Select-Object -Skip (($s - 1) * $ChunkClasses) -First $ChunkClasses)
    $sliceList = Join-Path $sliceDir "classes.txt"
    Set-Content -Path $sliceList -Value $mine -Encoding ascii
    $rel = $OutDir + "\slice_{0:D2}" -f $s
    $cmd = "powershell -NoProfile -ExecutionPolicy Bypass -File tools/run_editmode_tests.ps1 -ClassListFile $rel\classes.txt -BatchOutDir $rel -TimeoutMinutes 10"
    Write-Host ("slice {0}/{1}: {2}" -f $s, $slices, ($mine -join ","))
    if ($NoUnityWait) { & powershell -NoProfile -ExecutionPolicy Bypass -File $lock -Who $Who -Short -NoUnityWait -Work $Work -Cmd $cmd } else { & powershell -NoProfile -ExecutionPolicy Bypass -File $lock -Who $Who -Short -Work $Work -Cmd $cmd }
    $code = $LASTEXITCODE
    $verdict = "UNKNOWN"
    if (Test-Path $status) { $verdict = (Get-Content $status -Raw | ConvertFrom-Json).verdict }
    Write-Host ("  -> slice {0}: {1} (exit {2})" -f $s, $verdict, $code)
    if ($verdict -eq "PASSED") { $passed++ } else { $failed++; $bad += "slice $s [$($mine -join ',')] $verdict" }
}
Write-Host ("QUEUED-RUN {0} slices: passed={1} not-passed={2}" -f $slices, $passed, $failed)
$bad | ForEach-Object { Write-Host "  $_" }
exit ([int]($failed -gt 0))

