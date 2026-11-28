# Fake Unity.exe for tools/tests/test_run_editmode_tests.ps1. Launched by the runner exactly like the
# real editor: `-batchmode -projectPath <p> -runTests -testPlatform EditMode -testResults <rel> -logFile <rel> [-testFilter <f>]`
# with the project as working directory. Behaviour comes from the FAKE_UNITY_MODE environment variable.
# It never touches anything outside the working directory it is given.

$a = @($args)
function Arg-After([string]$name) {
    for ($i = 0; $i -lt $a.Count - 1; $i++) { if ($a[$i] -eq $name) { return $a[$i + 1] } }
    return $null
}
$resultsRel = Arg-After "-testResults"
$logRel     = Arg-After "-logFile"
$filter     = Arg-After "-testFilter"
$mode       = $env:FAKE_UNITY_MODE
if (-not $mode) { $mode = "pass" }
if ($mode -eq "by-filter") { $mode = if ($filter -and $filter -match "Fail") { "fail" } else { "pass" } }

$benign = @(
    "[Licensing::Module] LicensingClient has failed validation; ignoring",
    "[Licensing::Module] Error: Access token is unavailable; failed to update",
    "[Licensing::Client] Successfully resolved entitlement details"
)
function Write-Log([string[]]$lines) { if ($logRel) { Set-Content -Path $logRel -Value $lines -Encoding UTF8 } }
function Write-Xml([string]$body) { if ($resultsRel) { Set-Content -Path $resultsRel -Value $body -Encoding UTF8 } }

$passXml = '<test-run testcasecount="3" passed="3" failed="0" skipped="0"><test-suite><test-case result="Passed"/><test-case result="Passed"/><test-case result="Passed"/></test-suite></test-run>'
$failXml = '<test-run testcasecount="3" passed="2" failed="1" skipped="0"><test-suite><test-case result="Passed"/><test-case result="Passed"/><test-case result="Failed"/></test-suite></test-run>'

switch ($mode) {
    "pass"            { Write-Log ($benign + "tests done"); Write-Xml $passXml; exit 0 }
    "fail"            { Write-Log ($benign + "1 test failed"); Write-Xml $failXml; exit 2 }
    "pass-but-exit1"  { Write-Log ($benign + "tests done"); Write-Xml $passXml; exit 1 }
    "empty-xml"       { Write-Log ($benign + "done"); [System.IO.File]::WriteAllBytes((Join-Path (Get-Location) $resultsRel), [byte[]]@()); exit 0 }
    "missing-xml"     { Write-Log ($benign + "done, wrote nothing"); exit 0 }
    "nocase-xml"      { Write-Log ($benign + "done"); Write-Xml '<test-run testcasecount="5" passed="5" failed="0" skipped="0"></test-run>'; exit 0 }
    "licensing"       { Write-Log ($benign + "No valid Unity Editor license found. Please activate your license."); exit 1 }
    "benign-nox"      { Write-Log $benign; exit 1 }
    "compile-error"   { Write-Log ($benign + "Assets\X.cs(1,1): error CS0103: The name 'Y' does not exist"); exit 1 }
    "abort"           { Write-Log ($benign + "Aborting batchmode due to failure: exception"); exit 1 }
    "hang"            { Write-Log ($benign + "started, then silence"); Start-Sleep -Seconds 120; exit 0 }
    default           { Write-Log @("unknown fake mode: $mode"); exit 99 }
}
