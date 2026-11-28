param(
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [string]$CompileLog = "",
    [string]$ReviewBuildFolder = "",
    [long]$SizeBudgetBytes = 200MB,
    [string]$AabPath = "",
    [string]$PlayerDataPath = "",
    [switch]$SkipCompile
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
function Fail([string]$Message) { Write-Error "[release_check] $Message"; exit 1 }
if (-not $SkipCompile) {
    $runner = Join-Path $project 'tools\compile_check.ps1'
    if (-not (Test-Path -LiteralPath $runner)) { Fail "compile_check.ps1 not found" }
    & powershell -ExecutionPolicy Bypass -File $runner -ProjectPath $project
    if ($LASTEXITCODE -ne 0) { Fail "compile_check failed with exit code $LASTEXITCODE" }
}
if ($CompileLog -and (Test-Path -LiteralPath $CompileLog) -and (Select-String -LiteralPath $CompileLog -Pattern 'not available' -SimpleMatch)) { Fail "review/build evidence contains 'not available'" }
if (-not $ReviewBuildFolder) { Fail "ReviewBuildFolder is required for the size gate" }
$folder = (Resolve-Path -LiteralPath $ReviewBuildFolder).Path
$exe = Get-ChildItem -LiteralPath $folder -Filter '*.exe' -File -Recurse | Select-Object -First 1
if (-not $exe) { Fail "no review executable found under $folder" }
$bytes = (Get-ChildItem -LiteralPath $folder -File -Recurse | Measure-Object Length -Sum).Sum
if ($bytes -gt $SizeBudgetBytes) { Fail "review build size $bytes exceeds budget $SizeBudgetBytes" }
Write-Output "[release_check] PASS bytes=$bytes budget=$SizeBudgetBytes exe=$($exe.FullName)"
if ($AabPath) {
    $aab = (Resolve-Path -LiteralPath $AabPath).Path
    $aabBytes = (Get-Item -LiteralPath $aab).Length
    Write-Output "[release_check] AAB_BYTES=$aabBytes budget=$SizeBudgetBytes result=$(if ($aabBytes -le $SizeBudgetBytes) {'PASS'} else {'FAIL'})"
    $settings = Get-Content -LiteralPath (Join-Path $project 'ProjectSettings/ProjectSettings.asset') -Raw
    $manifestPath = Join-Path $project 'Assets/Plugins/Android/AndroidManifest.xml'
    $manifest = if (Test-Path -LiteralPath $manifestPath) { Get-Content -LiteralPath $manifestPath -Raw } else { '' }
    Write-Output "[release_check] TARGET_SDK_36=$(if ($settings -match 'AndroidTargetSdkVersion:\s*36') {'PASS'} else {'FAIL'}) MIN_SDK_26=$(if ($settings -match 'AndroidMinSdkVersion:\s*26') {'PASS'} else {'FAIL'}) ARM64=$(if ($settings -match 'AndroidTargetArchitectures:\s*1') {'PASS'} else {'CHECK'}) APPCATEGORY_GAME=$(if ($manifest -match 'android:appCategory\s*=\s*\"game\"') {'PASS'} else {'FAIL'})"
    $flags = Join-Path $project 'Assets/Resources/Config/release_flags.json'
    Write-Output "[release_check] RELEASE_FLAGS=$(if (Test-Path -LiteralPath $flags) {'PASS'} else {'FAIL'})"
}
if ($PlayerDataPath -and (Test-Path -LiteralPath $PlayerDataPath)) {
    $files = Get-ChildItem -LiteralPath $PlayerDataPath -Recurse -Include *.dll,*.json -File
    $demo = @($files | Where-Object { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($_.FullName)).Contains('MOD_DEMO_DATA') })
    $unavailable = @($files | Where-Object { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($_.FullName)).Contains('unavailable') })
    Write-Output "[release_check] MOD_DEMO_DATA=$(if ($demo.Count -eq 0) {'PASS'} else {'FAIL'}) UNAVAILABLE_STRINGS=$(if ($unavailable.Count -eq 0) {'PASS'} else {'REVIEW'})"
}
