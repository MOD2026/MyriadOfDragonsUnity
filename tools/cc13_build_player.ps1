# Builds the Windows player (no smoke run) and copies it to C:\Users\zihan\Builds\MyriadPlay_<hash> with one-click launchers:
#   PLAY_GAME.bat           normal start
#   PLAY_3D_EMPIRE_PILOT.bat starts the 3D Empire pilot (-empire3d) so the owner can pan, zoom and watch the animation live
# Run it through the Unity lock:  tools/with_unity_lock.ps1 -Who CC13 -Cmd "powershell -NoProfile -ExecutionPolicy Bypass -File tools/cc13_build_player.ps1 -Tag p1"
param([string]$Tag = "p")
Set-Location (Split-Path $PSScriptRoot -Parent)
$unity = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe"
$h = (git rev-parse --short HEAD)
$log = "artifacts\cc13_buildplayer_$Tag.log"
$p = Start-Process $unity -ArgumentList '-batchmode', '-projectPath', "`"$PWD`"", '-executeMethod', 'MyriadOfDragons.Editor.WhWindowsPlayerBuild.BuildWindows64ReleaseDemo', '-quit', '-logFile', "`"$PWD\$log`"" -PassThru
$dl = (Get-Date).AddMinutes(40)
while (-not $p.HasExited -and (Get-Date) -lt $dl) { Start-Sleep 20; if (Test-Path $log) { if (((Get-Date) - (Get-Item $log).LastWriteTime).TotalMinutes -gt 12) { "BUILD STALL"; break } } }
"build exited $($p.HasExited) code $($p.ExitCode)"
Select-String -Path $log -Pattern "error CS" | Select -First 8 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(220, $_.Line.Length)) }
$exe = "Builds\Windows64Demo\MyriadOfDragons.exe"
if ($p.ExitCode -ne 0 -or -not (Test-Path $exe)) { "BUILD FAILED (exit $($p.ExitCode)): nothing copied"; exit 1 }
$dest = "C:\Users\zihan\Builds\MyriadPlay_$h"
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
Copy-Item "Builds\Windows64Demo" $dest -Recurse
Set-Content -Path "$dest\PLAY_GAME.bat" -Value "@echo off`r`nstart `"`" `"%~dp0MyriadOfDragons.exe`" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080"
# CR-3D-HOME-LIVE: PLAY.bat is the normal start; with the Pilot3D folder next to the exe the Home is the live 3D Home (delete the folder, or use PLAY_GAME.bat after removing it, for the sprite Home)
Set-Content -Path "$dest\PLAY.bat" -Value "@echo off`r`nstart `"`" `"%~dp0MyriadOfDragons.exe`" -screen-fullscreen 1 -screen-width 1920 -screen-height 1080"
Set-Content -Path "$dest\PLAY_3D_EMPIRE_PILOT.bat" -Value "@echo off`r`nstart `"`" `"%~dp0MyriadOfDragons.exe`" -empire3d -screen-fullscreen 0 -screen-width 1920 -screen-height 1080"
# CR-422: the 3D showcase (-showcase). The models are copied AFTER the build, next to the exe, and never go through the project (nothing in Resources or StreamingAssets, so nothing in any Android build).
$p3d = "$dest\Pilot3D"; New-Item -ItemType Directory -Force -Path $p3d | Out-Null
$glbSrc = "C:\Users\zihan\.codex\GLB_TOOLS\out"
$props = @("Well.glb", "TreeAutumn.glb", "TreeDead.glb", "BannerPole.glb", "MarketStall.glb", "WagonCrates.glb", "TrainingDummy.glb")
Get-ChildItem -Path $glbSrc -Filter *.glb | Where-Object { $_.Name -notlike "*_lod1.glb" -and ($_.Name -like "*_hero.glb" -or $props -contains $_.Name) } | Copy-Item -Destination $p3d
"showcase models: $((Get-ChildItem $p3d -Filter *.glb | Measure-Object).Count) files in $p3d"
Set-Content -Path "$dest\PLAY_3D_SHOWCASE.bat" -Value "@echo off`r`nstart `"`" `"%~dp0MyriadOfDragons.exe`" -showcase -screen-fullscreen 0 -screen-width 1920 -screen-height 1080"
"player $dest"
