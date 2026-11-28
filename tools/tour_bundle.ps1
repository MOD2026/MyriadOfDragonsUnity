param(
    [string]$BuildRoot = "Builds\Windows64Demo",
    [string]$OutputDir = "",
    [int]$TimeoutMinutes = 20,
    [double]$HoldSeconds = 1.0
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
Set-Location $project
$exe = Join-Path $BuildRoot 'MyriadOfDragons.exe'
if (!(Test-Path -LiteralPath $exe)) { throw "Player not found: $exe" }
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $project ("ROOM_BRIEFS\tourbuild_" + (git rev-parse --short HEAD))
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$log = Join-Path $OutputDir 'tour.log'
$args = @('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-mod-tour',$OutputDir,'-mod-tour-hold',$HoldSeconds,'-mod-lang','en','-logFile',$log)
$p = Start-Process -FilePath (Join-Path $project $exe) -WorkingDirectory (Join-Path $project $BuildRoot) -ArgumentList $args -PassThru
$deadline = (Get-Date).AddMinutes($TimeoutMinutes)
while (!$p.HasExited -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 5 }
if (!$p.HasExited) {
    $crumbs = if (Test-Path $log) { Select-String -LiteralPath $log -Pattern '\[MOD-TOUR\]|RuntimeBreadcrumb|17_Spells|Spells|Exception' | Select-Object -Last 30 | ForEach-Object { $_.Line } } else { @('tour log not created') }
    $crumbs | Set-Content (Join-Path $OutputDir 'hang_diagnostics.txt')
    Stop-Process -Id $p.Id -Force
    throw "Tour timed out after $TimeoutMinutes minutes; see $($OutputDir)\hang_diagnostics.txt"
}
"exit_code=$($p.ExitCode)" | Set-Content (Join-Path $OutputDir 'tour_result.txt')
if (Test-Path $log) {
    $lines = Get-Content $log
    $done = $lines | Select-String '\[MOD-TOUR\] DONE'
    $last = $lines | Select-String '\[MOD-TOUR\]' | Select-Object -Last 1
    "done=$([bool]$done)" | Add-Content (Join-Path $OutputDir 'tour_result.txt')
    "last_tour_line=$($last.Line)" | Add-Content (Join-Path $OutputDir 'tour_result.txt')
}
Write-Output "tour_output=$OutputDir"
Write-Output "tour_log=$log"
Write-Output "exit_code=$($p.ExitCode)"
