[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [switch]$DryRun,
    [string]$ExistingAab = '',
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe',
    [string]$ReleaseRoot = 'C:\Users\zihan\Builds\Release'
)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
$settingsPath = Join-Path $ProjectPath 'ProjectSettings\ProjectSettings.asset'
$settings = Get-Content -LiteralPath $settingsPath -Raw
$manifestPath = Join-Path $ProjectPath 'Assets\Plugins\Android\AndroidManifest.xml'
$packageManifestPath = Join-Path $ProjectPath 'Packages\manifest.json'

function Test-16KbAlignment([string]$AabPath) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($AabPath)
    $failed = $false
    try {
        $soEntries = @($zip.Entries | Where-Object { $_.FullName -match '(^|/)lib/arm64-v8a/[^/]+\.so$' })
        if ($soEntries.Count -eq 0) {
            Write-Host '16 KB native alignment: FAIL (no lib/arm64-v8a/*.so entries found in AAB)'
            return $false
        }
        foreach ($entry in $soEntries) {
            $ms = New-Object System.IO.MemoryStream
            $stream = $entry.Open()
            try { $stream.CopyTo($ms) } finally { $stream.Dispose() }
            $bytes = $ms.ToArray()
            $ms.Dispose()
            if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x7f -or $bytes[1] -ne 0x45 -or $bytes[2] -ne 0x4c -or $bytes[3] -ne 0x46) {
                Write-Host ("16 KB ELF: FAIL {0} (not a valid ELF image)" -f $entry.FullName)
                $failed = $true
                continue
            }
            $class = $bytes[4]
            $little = $bytes[5] -eq 1
            if (-not $little) {
                Write-Host ("16 KB ELF: FAIL {0} (big-endian ELF is unsupported by this audit)" -f $entry.FullName)
                $failed = $true
                continue
            }
            if ($class -eq 2) {
                $phoff = [BitConverter]::ToInt64($bytes, 32)
                $phentsize = [BitConverter]::ToUInt16($bytes, 54)
                $phnum = [BitConverter]::ToUInt16($bytes, 56)
                $alignOffset = 48
            } elseif ($class -eq 1) {
                $phoff = [BitConverter]::ToUInt32($bytes, 28)
                $phentsize = [BitConverter]::ToUInt16($bytes, 42)
                $phnum = [BitConverter]::ToUInt16($bytes, 44)
                $alignOffset = 28
            } else {
                Write-Host ("16 KB ELF: FAIL {0} (unknown ELF class {1})" -f $entry.FullName, $class)
                $failed = $true
                continue
            }
            $loadAlignments = @()
            for ($n = 0; $n -lt $phnum; $n++) {
                $base = [int]$phoff + ($n * $phentsize)
                if ($base + $alignOffset + ($(if ($class -eq 2) { 8 } else { 4 })) -gt $bytes.Length) { break }
                $type = [BitConverter]::ToUInt32($bytes, $base)
                if ($type -eq 1) {
                    $align = if ($class -eq 2) { [BitConverter]::ToUInt64($bytes, $base + $alignOffset) } else { [BitConverter]::ToUInt32($bytes, $base + $alignOffset) }
                    $loadAlignments += $align
                }
            }
            $display = ($loadAlignments | ForEach-Object { '0x{0:X}' -f $_ }) -join ', '
            $ok = $loadAlignments.Count -gt 0 -and ($loadAlignments | Where-Object { $_ -lt 0x4000 }).Count -eq 0
            Write-Host ("16 KB ELF: {0} LOAD alignment={1} ({2})" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $display, $entry.FullName)
            if (-not $ok) { $failed = $true }
        }
    } finally { $zip.Dispose() }
    $zipalign = Join-Path ${env:ProgramFiles} 'Unity\Hub\Editor\6000.5.6f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\build-tools\36.0.0\zipalign.exe'
    if (Test-Path -LiteralPath $zipalign) {
        $null = & $zipalign -c -P 16 4 $AabPath 2>&1
        if ($LASTEXITCODE -ne 0) { Write-Host "zipalign: FAIL (-c -P 16 4)"; $failed = $true }
        else { Write-Host "zipalign: PASS (-c -P 16 4)" }
    } else { Write-Host "zipalign: NOT VERIFIED (tool not found: $zipalign)"; $failed = $true }
    Write-Host ("16 KB native alignment: {0}" -f $(if ($failed) { 'FAIL' } else { 'PASS' }))
    return (-not $failed)
}

if ($ExistingAab) {
    $failures = @()
    function Report-Existing([string]$Label, [bool]$Pass, [string]$Detail) {
        if ($Pass) { Write-Output ("{0}: PASS ({1})" -f $Label, $Detail) }
        else { Write-Output ("{0}: FAIL ({1})" -f $Label, $Detail); $script:failures += $Label }
    }
    $target = [regex]::Match($settings, '(?m)^\s*AndroidTargetSdkVersion:\s*(\d+)').Groups[1].Value.Trim()
    $min = [regex]::Match($settings, '(?m)^\s*AndroidMinSdkVersion:\s*(\d+)').Groups[1].Value.Trim()
    $abis = [regex]::Match($settings, '(?m)^\s*AndroidTargetArchitectures:\s*(\d+)').Groups[1].Value.Trim()
    Report-Existing 'Target API' ($target -eq '36') $target
    Report-Existing 'minSdk' ($min -eq '26') $min
    Report-Existing 'ARM64-only architecture mask' ($abis -eq '2') $abis
    $androidManifest = if (Test-Path $manifestPath) { Get-Content $manifestPath -Raw } else { '' }
    Report-Existing 'appCategory' ($androidManifest -match 'android:appCategory\s*=\s*"game"') 'game'
    $packageManifest = if (Test-Path $packageManifestPath) { Get-Content $packageManifestPath -Raw } else { '' }
    Report-Existing 'Billing package' ($packageManifest -match 'com\.unity\.purchasing') 'com.unity.purchasing'
    Report-Existing 'Notifications package' ($packageManifest -match 'com\.unity\.mobile\.notifications') 'com.unity.mobile.notifications'
    $versionCodePath = Join-Path $ProjectPath 'ProjectSettings\AndroidVersionCode.txt'
    $versionCode = if (Test-Path $versionCodePath) { (Get-Content $versionCodePath -Raw).Trim() } else { '' }
    Report-Existing 'Version code' ($versionCode -match '^\d+$') $versionCode
    $packageId = [regex]::Match($settings, '(?m)^\s*Android:\s*([^\r\n]+)').Groups[1].Value.Trim()
    Report-Existing 'Package ID' ($packageId -eq 'com.myriadofdragons') $packageId
    $aab = Get-Item -LiteralPath $ExistingAab -ErrorAction Stop
    Write-Output "AAB path: $($aab.FullName)"
    Write-Output "AAB bytes: $($aab.Length)"
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectPath 'tools\cc13_aab_size.ps1') -AabPath $aab.FullName
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectPath 'tools\cc13_play_size.ps1') -Aab $aab.FullName
    if ($LASTEXITCODE -ne 0) { $failures += 'Play download size' }
    if (-not (Test-16KbAlignment $aab.FullName)) { $failures += '16 KB native alignment' }
    if ($failures.Count -gt 0) { Write-Output ("DRY-RUN RESULT: FAIL ({0})" -f ($failures -join ', ')); exit 1 }
    Write-Output 'DRY-RUN RESULT: PASS'
    exit 0
}

function Require-Setting([string]$Pattern, [string]$Expected, [string]$Label) {
    $m = [regex]::Match($settings, $Pattern)
    if (-not $m.Success -or $m.Groups[1].Value.Trim() -ne $Expected) {
        throw "Release gate refused: $Label must be '$Expected'; found '$($m.Groups[1].Value.Trim())'."
    }
    Write-Output ("{0}: PASS ({1})" -f $Label, $Expected)
}

Require-Setting '(?m)^\s*AndroidTargetSdkVersion:\s*(\d+)' '36' 'Target API'
Require-Setting '(?m)^\s*AndroidMinSdkVersion:\s*(\d+)' '26' 'minSdk'
Require-Setting '(?m)^\s*AndroidTargetArchitectures:\s*(\d+)' '2' 'ARM64-only architecture mask'

if (-not (Test-Path -LiteralPath $manifestPath)) { throw "Release gate refused: AndroidManifest.xml not found: $manifestPath" }
$androidManifest = Get-Content -LiteralPath $manifestPath -Raw
if ($androidManifest -notmatch 'android:appCategory\s*=\s*"game"') { throw 'Release gate refused: AndroidManifest.xml lacks android:appCategory="game".' }
Write-Output 'appCategory: PASS (game)'

$packageManifest = if (Test-Path -LiteralPath $packageManifestPath) { Get-Content -LiteralPath $packageManifestPath -Raw } else { '' }
if ($packageManifest -notmatch 'com\.unity\.purchasing') { throw 'Release gate refused: com.unity.purchasing is not present.' }
if ($packageManifest -notmatch 'com\.unity\.mobile\.notifications') { throw 'Release gate refused: com.unity.mobile.notifications is not present.' }
Write-Output 'Billing package: PASS (com.unity.purchasing)'
Write-Output 'Notifications package: PASS (com.unity.mobile.notifications)'

$versionCodePath = Join-Path $ProjectPath 'ProjectSettings\AndroidVersionCode.txt'
if (-not (Test-Path -LiteralPath $versionCodePath)) { throw "Release gate refused: version-code file missing: $versionCodePath" }
$versionCode = (Get-Content -LiteralPath $versionCodePath -Raw).Trim()
if ($versionCode -notmatch '^\d+$') { throw "Release gate refused: invalid version code '$versionCode'." }
Write-Output "Version code: PASS ($versionCode)"

$productMatch = [regex]::Match($settings, '(?m)^[ \t]*productName:[ \t]*([^\r\n]+)')
$versionMatch = [regex]::Match($settings, '(?m)^[ \t]*bundleVersion:[ \t]*([^\r\n]+)')
$product = if ($productMatch.Success) { $productMatch.Groups[1].Value.Trim() } else { '' }
$version = if ($versionMatch.Success) { $versionMatch.Groups[1].Value.Trim() } else { '' }
if ($product -ne 'Myriad of Dragons' -or $version -ne '0.1.0') {
    throw "Release settings refused: expected productName='Myriad of Dragons', bundleVersion='0.1.0'; found productName='$product', bundleVersion='$version'."
}

if (-not (Test-Path -LiteralPath $UnityPath)) { throw "Unity editor not found: $UnityPath" }
$unityShortPath = (& cmd.exe /c "for %I in (`"$UnityPath`") do @echo %~sI").Trim()
if ([string]::IsNullOrWhiteSpace($unityShortPath)) { throw "Could not resolve a short Unity editor path: $UnityPath" }
$hash = (git -C $ProjectPath rev-parse --short HEAD).Trim()
$stamp = Get-Date -Format 'yyyyMMdd_HHmm'
$logRelative = "artifacts\cc13_release_candidate_$hash.log"
$logPath = Join-Path $ProjectPath $logRelative
$method = if ($DryRun) { 'MyriadOfDragons.Editor.AndroidReleaseBuild.BuildMeasureAab' } else { 'MyriadOfDragons.Editor.AndroidReleaseBuild.BuildReleaseApk' }
$aabRelative = if ($DryRun) { 'Builds\Android\measure\MyriadOfDragons_MEASURE.aab' } else { 'Builds\Android\MyriadOfDragons_Release.aab' }
$aabPath = Join-Path $ProjectPath $aabRelative
$wrapper = Join-Path $ProjectPath 'tools\with_unity_lock.ps1'
$unityCommand = "$unityShortPath -batchmode -projectPath $ProjectPath -executeMethod $method -logFile $logRelative"

Write-Output "HEAD: $hash"
Write-Output "Mode: $(if ($DryRun) { 'DRY-RUN / measure flow (not for store)' } else { 'RELEASE' })"
Write-Output "Command: $unityCommand"
& powershell -NoProfile -ExecutionPolicy Bypass -File $wrapper -Who FR -Cmd $unityCommand
if ($LASTEXITCODE -ne 0) { throw "Unity release command failed with exit code $LASTEXITCODE. See $logPath" }

$logText = if (Test-Path -LiteralPath $logPath) { Get-Content -LiteralPath $logPath -Raw } else { '' }
$successMarker = if ($DryRun) { 'MEASURE SUCCESS' } else { 'SUCCESS' }
if ($logText -notmatch [regex]::Escape($successMarker)) {
    throw "Release command returned without the expected '$successMarker' marker. See $logPath"
}

if (-not (Test-Path -LiteralPath $aabPath)) { throw "Expected AAB not found: $aabPath" }
$aab = Get-Item -LiteralPath $aabPath
Write-Output "AAB bytes: $($aab.Length)"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectPath 'tools\cc13_aab_size.ps1') -AabPath $aab.FullName
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $ProjectPath 'tools\cc13_play_size.ps1') -Aab $aab.FullName
if ($LASTEXITCODE -ne 0) { throw "Play download-size check failed with exit code $LASTEXITCODE." }

if (-not (Test-16KbAlignment $aab.FullName)) { throw 'Release gate refused: 16 KB native alignment check failed.' }

if (-not $DryRun) {
    New-Item -ItemType Directory -Force -Path $ReleaseRoot | Out-Null
    $destination = Join-Path $ReleaseRoot ("{0}_{1}.aab" -f $stamp, $hash)
    Copy-Item -LiteralPath $aab.FullName -Destination $destination
    Write-Output "Release copy: $destination"
}

Write-Output 'Manual checklist:'
Write-Output '- OWNER: provide the production upload keystore and configure Play App Signing.'
Write-Output '- OWNER: provide the keystore password through the approved environment/secret store; it is not read or stored by this script.'
Write-Output '- OWNER: verify package ID, versionCode, signing identity, release links and Play Console upload permissions.'
Write-Output '- DEV: inspect the generated AAB manifest and Play pre-launch checks before upload.'
