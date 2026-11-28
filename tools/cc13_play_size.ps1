# Play-style download size of an AAB (what Google Play counts against the 200 MB base-module limit).
# Usage: powershell -ExecutionPolicy Bypass -File tools/cc13_play_size.ps1 [-Aab <path>]   (default: the newest launcher-release.aab under this worktree's Library/Bee)
# Needs the bundletool jar (owner-approved download): C:\Users\zihan\.codex\GLB_TOOLS\bundletool\bundletool.jar and Unity's bundled JDK.
param(
    [string]$Aab = ""
)
$root = Split-Path $PSScriptRoot -Parent
$java = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\java.exe"
$bt = "C:\Users\zihan\.codex\GLB_TOOLS\bundletool\bundletool.jar"
if (-not $Aab) { $Aab = Join-Path $root "Library\Bee\Android\Prj\IL2CPP\Gradle\launcher\build\outputs\bundle\release\launcher-release.aab" }
if (-not (Test-Path $Aab)) { Write-Host "AAB not found: $Aab"; exit 2 }
if (-not (Test-Path $java)) { Write-Host "Java not found: $java"; exit 2 }
if (-not (Test-Path $bt)) { Write-Host "bundletool not found: $bt"; exit 2 }
$apks = Join-Path $env:TEMP ("cc13_play_size_{0}.apks" -f [Guid]::NewGuid().ToString('N'))
& $java -jar $bt build-apks --bundle=$Aab --output=$apks --overwrite --mode=default
if ($LASTEXITCODE -ne 0) { throw "bundletool build-apks failed with exit code $LASTEXITCODE" }
$sizeOutput = @(& $java -jar $bt get-size total --apks=$apks 2>&1)
if ($LASTEXITCODE -ne 0) { throw "bundletool get-size failed with exit code $LASTEXITCODE" }
$numbers = $sizeOutput | ForEach-Object { [regex]::Matches(([string]$_), '\d+') } | ForEach-Object { $_.Value } | Where-Object { $_ -ne '' }
if (-not $numbers) { throw "Could not parse a byte count from bundletool output: $($sizeOutput -join ' ')" }
$maxBytes = [long]$numbers[-1]
$limit = 200 * 1000 * 1000
Write-Host ("AAB bytes: {0:N0}" -f (Get-Item $Aab).Length)
Write-Host ("Play download (max): {0:N1} MB  | limit 200 MB  | {1}" -f ($maxBytes / 1e6), $(if ($maxBytes -le $limit) { "UNDER" } else { "OVER by {0:N1} MB" -f (($maxBytes - $limit) / 1e6) }))
Remove-Item $apks -Force -ErrorAction SilentlyContinue
