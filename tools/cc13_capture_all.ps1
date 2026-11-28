# CR-381: one Unity run that produces every screen CC13 judges. Wraps tools\cc13_capture_run.ps1 (exit 3 = Unity busy).
# Usage: powershell -ExecutionPolicy Bypass -File tools\cc13_capture_all.ps1 [-Tag all] [-Minutes 60]
# Outputs: artifacts\mock_<screen>_work\<screen>.png (see docs\CAPTURE_BATCH_LIST.md). Results: artifacts\cc13_<Tag>.xml / .log
param([string]$Tag = "all", [int]$Minutes = 60, [switch]$Store)
Set-Location (Split-Path $PSScriptRoot -Parent)
$tests = @(
  "CaptureHomeCity", "CaptureHomeHexActions",
  "CaptureRealmMap", "CaptureRealmZoom", "CaptureWorldMapFilmstrip",
  "CaptureResultProgress", "CaptureLevelUp5", "CaptureLevelUpTier", "CaptureLevelUpNonTier",
  "CaptureCommandCircuit",
  "CaptureCampaignLevelOne", "CaptureCampaignStagePopup", "CaptureCampaignStars",
  "CaptureDeck", "CaptureCards", "CaptureLineup", "CaptureAvatar", "CaptureAcademy",
  "CaptureBattlePlacing", "CaptureBattleCombat", "CaptureBattleResult", "CaptureBattleVictory",
  "CaptureAccountModals",
  "CapturePremiumReveal6Star", "CapturePremiumReveal7Star"
)
# CR-415: -Store renders the eight populated store-listing frames (seeded profile, Assets/Tests/Editor/StoreCaptureTests.cs) into artifacts\store_captures\ instead
if ($Store) { $tests = @("StoreCapture_") }
$filter = ($tests | ForEach-Object { "MockProofCapture.$_" }) -join "|"
& powershell -ExecutionPolicy Bypass -File "$PSScriptRoot\cc13_capture_run.ps1" -Tag $Tag -Filter $filter -Minutes $Minutes
exit $LASTEXITCODE
