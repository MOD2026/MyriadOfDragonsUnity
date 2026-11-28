[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe',
    [string]$ReleaseRoot = 'C:\Users\zihan\.codex\RELEASE_OUT',
    [string]$ExpectedHead = ''
)

$ErrorActionPreference = 'Stop'
$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
$repo = $ProjectPath
$versionPath = Join-Path $repo 'ProjectSettings\AndroidVersionCode.txt'
$aabPath = Join-Path $repo 'Builds\Android\MyriadOfDragons_Release.aab'
$logRelative = 'artifacts\release\build_play_aab.log'
$logPath = Join-Path $repo $logRelative
$wrapper = Join-Path $repo 'tools\with_unity_lock.ps1'
$buildMethod = 'MyriadOfDragons.Editor.AndroidReleaseBuild.BuildReleaseApk'

function Require-Env([string]$Name) {
    $value = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($value)) { throw "Missing required signing environment variable: $Name" }
    return $value
}

$head = (git -C $repo rev-parse HEAD).Trim()
if ($ExpectedHead -and $head -ne $ExpectedHead) { throw "HEAD guard failed: expected $ExpectedHead, found $head." }
$dirty = @(git -C $repo status --porcelain)
if ($dirty.Count -gt 0) { throw "Release build requires a clean tree; $($dirty.Count) status entries found." }
$null = Require-Env 'MYRIAD_KEYSTORE'; $null = Require-Env 'MYRIAD_KEY_ALIAS'
$null = Require-Env 'MYRIAD_KEYSTORE_PASS'; $null = Require-Env 'MYRIAD_KEY_PASS'
if (-not (Test-Path -LiteralPath $UnityPath)) { throw "Unity editor not found: $UnityPath" }
if (-not (Test-Path -LiteralPath $wrapper)) { throw "Unity lock wrapper not found: $wrapper" }
if (-not (Test-Path -LiteralPath $versionPath)) { throw "Version counter not found: $versionPath" }

$versionBefore = (Get-Content -LiteralPath $versionPath -Raw).Trim()
if ($versionBefore -notmatch '^\d+$' -or [int]$versionBefore -lt 1) { throw "Invalid Android version counter: '$versionBefore'" }
$versionBeforeInt = [int]$versionBefore
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $logPath) | Out-Null
$unityCommand = "`"$UnityPath`" -batchmode -projectPath `"$repo`" -executeMethod $buildMethod -logFile `"$logRelative`""
Write-Output "HEAD: $head"; Write-Output "Android versionCode before build: $versionBeforeInt"; Write-Output "Unity method: $buildMethod"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $wrapper -Who FR -Work $repo -Cmd $unityCommand
if ($LASTEXITCODE -ne 0) { throw "Unity release build failed with exit code $LASTEXITCODE. See $logPath" }
if (-not (Test-Path -LiteralPath $aabPath)) { throw "Release AAB not found: $aabPath" }
$aab = Get-Item -LiteralPath $aabPath
$versionAfter = (Get-Content -LiteralPath $versionPath -Raw).Trim()
if ($versionAfter -notmatch '^\d+$' -or [int]$versionAfter -le $versionBeforeInt) { throw "Build did not advance AndroidVersionCode.txt: before=$versionBeforeInt after='$versionAfter'" }
$bytes = [int64]$aab.Length
if ($bytes -gt 200000000) { throw "AAB exceeds hard 200,000,000-byte limit: $bytes bytes" }
if ($bytes -gt 196000000) { Write-Warning "AAB is above the 196,000,000-byte warning gate: $bytes bytes" }

$outDir = Join-Path $ReleaseRoot ((Get-Date -Format 'yyyy-MM-dd') + '_' + $head)
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outAab = Join-Path $outDir 'MyriadOfDragons_Release.aab'; Copy-Item -LiteralPath $aab.FullName -Destination $outAab -Force
$sha = (Get-FileHash -LiteralPath $outAab -Algorithm SHA256).Hash
$date = Get-Date -Format 'yyyy-MM-ddTHH:mm:ssK'
Set-Content -LiteralPath (Join-Path $outDir 'SHA256.txt') -Value $sha -Encoding ascii
@("HEAD=$head","versionCode=$versionAfter","sizeBytes=$bytes","date=$date") | Set-Content -LiteralPath (Join-Path $outDir 'BUILD_INFO.txt') -Encoding ascii
git -C $repo add -- ProjectSettings/AndroidVersionCode.txt
git -C $repo commit --only ProjectSettings/AndroidVersionCode.txt -m "release: advance Android version code to $versionAfter"
Write-Output "AAB: $outAab"; Write-Output "AAB bytes: $bytes"; Write-Output "SHA-256: $sha"; Write-Output "BUILD_INFO: $(Join-Path $outDir 'BUILD_INFO.txt')"
