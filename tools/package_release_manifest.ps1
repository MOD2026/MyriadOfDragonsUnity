# Reusable, non-destructive release packaging tool: records one candidate's handoff package into a
# single timestamped JSON release manifest, and says explicitly whether that evidence is INVALID,
# PARTIAL, or COMPLETE acceptance evidence.
#
# What it records for a candidate (a git checkout or clone that holds a player build):
#   - candidate: git HEAD, branch (or "(detached)"), branches/tags at HEAD, tracked dirt, and the
#     -ExpectedTag with the commit it resolves to
#   - player: build directory, player .exe path, Runtime.dll path + SHA-256 + size + write time, baked
#     Unity Services environment (environment names only - no project ids or other config values)
#   - build log: path, SHA-256, size, "Build Finished, Result: ..." line, error CS count, forbidden markers
#   - test results XML: path, SHA-256, size, total/passed/failed/skipped/inconclusive, start/end time
#   - test log: path, SHA-256, size, line count, error CS count
#   - runner status (optional): the tools/run_editmode_tests.ps1 status JSON (-RunnerStatus, or found
#     next to -TestResultsXml as <results>.runner.json / runner_status.json). Records runner verdict,
#     runner and Unity exit codes, execution state (executed / not-executed) and refusal (exit 10). Any
#     verdict other than PASSED, or a status that contradicts the results XML, is a finding. Absent
#     status file = manifest unchanged apart from runnerStatus.present = false. Never runs the runner.
#   - runtime captures: every PNG and every capture JSON sidecar in each capture directory, with PNG
#     SHA-256 + pixel dimensions, sidecar SHA-256, label, capturedUtc and provenance
#
# Evidence status (manifest field "evidenceStatus"):
#   INVALID  - at least one finding: required evidence is missing, or present but wrong (tracked dirt,
#              wrong commit/tag, failed build or tests, wrong dimensions, stale or duplicate capture,
#              missing sidecar/provenance, missing required runtime state, ...)
#   PARTIAL  - nothing invalid, but the package is not complete acceptance evidence yet; the reasons
#              are listed in "acceptanceGaps" (e.g. no frozen tag verified, no captures, no declared
#              required runtime states, no test log)
#   COMPLETE - nothing invalid AND: -ExpectedHead pinned, -ExpectedTag verified at HEAD, build log,
#              test results XML and test log present, at least one runtime capture, and every
#              -RequiredStates entry matched by a valid capture
#
# Stale captures: a capture is stale when its pixels match a hash in -KnownStaleHashesFile (a recycled
# frame), when it is byte-identical to another capture in the package, or when its sidecar capturedUtc is
# earlier than the candidate Runtime.dll write time (captured from an older build).
#
# NON-DESTRUCTIVE by construction:
#   - git is only read (rev-parse, symbolic-ref, for-each-ref, tag --points-at, status), always with
#     --no-optional-locks (so `status` never rewrites the index) and a process-local
#     `-c safe.directory=<root>` (never global config)
#   - no tag, branch, merge, checkout, reset, clean or delete is ever run
#   - the ONLY file written is the new manifest, opened with CreateNew (never overwrites), in -OutDir,
#     which must be outside -CandidateRoot and every -CaptureDir and must not be an existing file (exit 2)
#
# Relative -BuildDir, -BuildLog, -TestResultsXml, -TestLog and -CaptureDir paths resolve against
# -CandidateRoot. Non-capture JSON files in a capture directory (e.g. preflight.json) are listed but
# are not treated as sidecars.
#
# Usage (complete acceptance package):
#   powershell -File tools/package_release_manifest.ps1 `
#     -CandidateRoot "C:\Users\zihan\Downloads\MoD-lk-line-019" `
#     -Label "rc31" `
#     -ExpectedHead "069fa75c6fae001e9b1ba018f81293e6183815ea" `
#     -ExpectedTag "lk/FROZEN-capture-candidate-rc31" `
#     -BuildLog "lk_rc31b_build.log" `
#     -TestResultsXml "lk_rc31b_full1_results.xml" `
#     -TestLog "lk_rc31b_full1_tests.log" `
#     -CaptureDir "C:\handover\rc31_native_capture" -RequiredStates "Home,Battle" `
#     -OutDir "C:\release_manifests"
#   Omit capture/tag options to record gate-stage evidence; the manifest then says PARTIAL.
#
# Usage (run the tool's own automated tests; builds throwaway git/build/capture fixtures in %TEMP%):
#   powershell -File tools/package_release_manifest.ps1 -SelfTest
#
# Exit codes: 0 = manifest written, evidenceStatus COMPLETE.
#             1 = manifest written, evidenceStatus INVALID (findings listed in it).
#             3 = manifest written, evidenceStatus PARTIAL (acceptanceGaps listed in it).
#             2 = tool error (bad arguments, unsafe or unusable -OutDir, unreadable input); no manifest.

[CmdletBinding(DefaultParameterSetName = "Package")]
param(
    [Parameter(ParameterSetName = "Package", Mandatory = $true)]
    [string]$CandidateRoot,

    [Parameter(ParameterSetName = "Package", Mandatory = $true)]
    [string]$OutDir,

    [Parameter(ParameterSetName = "Package")]
    [string]$Label = "",

    [Parameter(ParameterSetName = "Package")]
    [string]$ExpectedHead = "",

    [Parameter(ParameterSetName = "Package")]
    [string]$ExpectedTag = "",

    [Parameter(ParameterSetName = "Package")]
    [string]$BuildDir = "Builds\Windows64",

    [Parameter(ParameterSetName = "Package")]
    [string]$PlayerExeName = "MyriadOfDragons.exe",

    # Relative to -BuildDir.
    [Parameter(ParameterSetName = "Package")]
    [string]$RuntimeDllRelativePath = "MyriadOfDragons_Data\Managed\MyriadOfDragons.Runtime.dll",

    [Parameter(ParameterSetName = "Package")]
    [string]$BuildLog = "",

    [Parameter(ParameterSetName = "Package")]
    [string]$TestResultsXml = "",

    [Parameter(ParameterSetName = "Package")]
    [string]$TestLog = "",

    # Optional runner status JSON (tools/run_editmode_tests.ps1 <results>.runner.json / runner_status.json).
    # When omitted, it is looked up next to -TestResultsXml; when neither exists the manifest still succeeds.
    [Parameter(ParameterSetName = "Package")]
    [string]$RunnerStatus = "",

    [Parameter(ParameterSetName = "Package")]
    [string[]]$CaptureDir = @(),

    [Parameter(ParameterSetName = "Package")]
    [switch]$RequireCaptures,

    [Parameter(ParameterSetName = "Package")]
    [Alias("RequiredScreens")]
    [string[]]$RequiredStates = @(),

    [Parameter(ParameterSetName = "Package")]
    [string]$KnownStaleHashesFile = "",

    [Parameter(ParameterSetName = "Package")]
    [int]$ExpectedWidth = 1920,

    [Parameter(ParameterSetName = "Package")]
    [int]$ExpectedHeight = 1080,

    [Parameter(ParameterSetName = "SelfTest", Mandatory = $true)]
    [switch]$SelfTest
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "CandidateAcceptanceLib.ps1")

$ToolName = "tools/package_release_manifest.ps1"
$SchemaVersion = 2

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

# `powershell -File` passes "-CaptureDir a,b" as ONE string; split so both call styles behave alike.
function Split-ListArg {
    param([string[]]$Values)
    if ($null -eq $Values -or $Values.Count -eq 0) { return @() }
    return @($Values | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' })
}

function Resolve-EvidencePath {
    param([string]$Path, [string]$Root)
    if ([string]::IsNullOrWhiteSpace($Path)) { return "" }
    if ([System.IO.Path]::IsPathRooted($Path)) { return [System.IO.Path]::GetFullPath($Path) }
    return [System.IO.Path]::GetFullPath((Join-Path $Root $Path))
}

function Test-PathInside {
    param([string]$Child, [string]$Parent)
    $c = [System.IO.Path]::GetFullPath($Child).TrimEnd('\', '/') + '\'
    $p = [System.IO.Path]::GetFullPath($Parent).TrimEnd('\', '/') + '\'
    return $c.StartsWith($p, [System.StringComparison]::OrdinalIgnoreCase)
}

# Read-only git: --no-optional-locks keeps `status` from refreshing/rewriting the index, and
# safe.directory is passed per process (never written to any gitconfig).
function Invoke-GitReadOnly {
    param(
        [Parameter(Mandatory)][string]$RepoPath,
        [Parameter(Mandatory)][string[]]$GitArgs
    )
    $safe = $RepoPath -replace '\\', '/'
    $allArgs = @("--no-optional-locks", "-c", "safe.directory=$safe", "-C", $RepoPath) + $GitArgs
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = "SilentlyContinue"
    try {
        $out = & git @allArgs 2>$null
        $code = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $prevEap }
    return [pscustomobject]@{ ExitCode = $code; Lines = @($out | Where-Object { $null -ne $_ } | ForEach-Object { ([string]$_).TrimEnd() }) }
}

function Get-FileFacts {
    param([string]$Path)
    if ([string]::IsNullOrEmpty($Path) -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return [ordered]@{ exists = $false; sizeBytes = $null; sha256 = $null; lastWriteUtc = $null }
    }
    $item = Get-Item -LiteralPath $Path
    return [ordered]@{
        exists       = $true
        sizeBytes    = $item.Length
        sha256       = (Get-Sha256Hex -Path $Path)
        lastWriteUtc = $item.LastWriteTimeUtc.ToString("o")
    }
}

# Null-safe property read on a ConvertFrom-Json object (missing property or null parent = $null).
function Get-JsonProp {
    param($Object, [string]$Name)
    if ($null -eq $Object) { return $null }
    $p = $Object.PSObject.Properties[$Name]
    if ($null -eq $p) { return $null }
    return $p.Value
}

# Unity/runner exit codes in the status file are ints; anything else (null, "none") means "no real code".
function ConvertTo-NullableInt {
    param($Value)
    if ($null -eq $Value) { return $null }
    $n = 0
    if ([int]::TryParse([string]$Value, [ref]$n)) { return $n }
    return $null
}

function Get-SidecarValue {
    param($Sidecar, [string]$Name)
    if ($null -eq $Sidecar) { return $null }
    if ($Sidecar.PSObject.Properties.Name -contains $Name) {
        $v = $Sidecar.$Name
        if ($null -eq $v) { return $null }
        if ($v -is [datetime]) { return $v.ToUniversalTime().ToString("o") }
        if (([string]$v).Trim() -eq "") { return $null }
        return [string]$v
    }
    return $null
}

function ConvertTo-UtcDate {
    param([string]$Text)
    $dt = [datetime]::MinValue
    $styles = [System.Globalization.DateTimeStyles]::AdjustToUniversal -bor [System.Globalization.DateTimeStyles]::AssumeUniversal
    if ([datetime]::TryParse($Text, [System.Globalization.CultureInfo]::InvariantCulture, $styles, [ref]$dt)) { return $dt }
    return $null
}

# A JSON file counts as a capture sidecar when it carries capture provenance fields; other JSON in a
# handover folder (preflight.json, acceptance reports) is listed but never treated as a sidecar.
function Test-LooksLikeCaptureSidecar {
    param($Json)
    if ($null -eq $Json) { return $false }
    $names = @($Json.PSObject.Properties.Name)
    return ($names -contains 'pngSha256') -or ($names -contains 'pngPath') -or (($names -contains 'sourceHead') -and ($names -contains 'runtimeHash'))
}

# ---------------------------------------------------------------------------
# -SelfTest: fixtures only (temp git repo, fake player, logs, results, PNGs). Each case runs the real
# CLI as a child process, exactly how a release operator would.
# ---------------------------------------------------------------------------
if ($SelfTest) {
    $script:fails = 0
    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("pkg_manifest_selftest_" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null

    function Check {
        param([string]$Name, [scriptblock]$Body)
        try { & $Body; Write-Host "PASS  $Name" }
        catch { Write-Host "FAIL  $Name :: $($_.Exception.Message)"; $script:fails++ }
    }

    function New-TestPng {
        param([string]$Path, [int]$Width, [int]$Height)
        Add-Type -AssemblyName System.Drawing -ErrorAction SilentlyContinue
        $bmp = New-Object System.Drawing.Bitmap($Width, $Height)
        try {
            # Distinct pixel per file so duplicate-pixel detection only fires where a test intends it.
            $bmp.SetPixel(0, 0, [System.Drawing.Color]::FromArgb((Get-Random -Maximum 255), (Get-Random -Maximum 255), (Get-Random -Maximum 255)))
            $bmp.SetPixel(1, 0, [System.Drawing.Color]::FromArgb((Get-Random -Maximum 255), (Get-Random -Maximum 255), (Get-Random -Maximum 255)))
            $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally { $bmp.Dispose() }
    }

    function Invoke-FixtureGit {
        param([string]$Repo, [string[]]$GitArgs)
        $prevEap = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        try {
            $all = @("-c", "user.name=selftest", "-c", "user.email=selftest@example.invalid", "-c", "core.autocrlf=false", "-C", $Repo) + $GitArgs
            $out = & git @all 2>&1
            if ($LASTEXITCODE -ne 0) { throw "git $($GitArgs -join ' ') failed: $out" }
            return @($out | ForEach-Object { [string]$_ })
        }
        finally { $ErrorActionPreference = $prevEap }
    }

    function Invoke-Tool {
        param([string[]]$ToolArgs)
        $prevEap = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        try {
            $psArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $PSCommandPath) + $ToolArgs
            $out = @(& powershell.exe @psArgs 2>&1 | ForEach-Object { [string]$_ })
            $code = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = $prevEap }
        $line = $out | Where-Object { $_ -like "MANIFEST: *" } | Select-Object -Last 1
        $path = $null
        $json = $null
        if ($line) {
            $path = $line.Substring("MANIFEST: ".Length).Trim()
            if (Test-Path -LiteralPath $path) { $json = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json }
        }
        return [pscustomobject]@{ Code = $code; Output = $out; ManifestPath = $path; Manifest = $json }
    }

    function Assert-Code {
        param($Result, [int]$Expected)
        if ($Result.Code -ne $Expected) { throw "expected exit $Expected, got $($Result.Code). Output: $($Result.Output -join ' | ')" }
    }

    function Assert-Status {
        param($Result, [string]$Status)
        if ($null -eq $Result.Manifest) { throw "no manifest written" }
        if ($Result.Manifest.evidenceStatus -ne $Status) { throw "evidenceStatus $($Result.Manifest.evidenceStatus), expected $Status; findings: $($Result.Manifest.findings -join ' | '); gaps: $($Result.Manifest.acceptanceGaps -join ' | ')" }
    }

    function Assert-Finding {
        param($Result, [string]$Pattern)
        if ($null -eq $Result.Manifest) { throw "no manifest written" }
        $hit = @($Result.Manifest.findings | Where-Object { $_ -match $Pattern })
        if ($hit.Count -eq 0) { throw "no finding matching '$Pattern'; findings: $($Result.Manifest.findings -join ' | ')" }
    }

    function Assert-Gap {
        param($Result, [string]$Pattern)
        if ($null -eq $Result.Manifest) { throw "no manifest written" }
        $hit = @($Result.Manifest.acceptanceGaps | Where-Object { $_ -match $Pattern })
        if ($hit.Count -eq 0) { throw "no acceptance gap matching '$Pattern'; gaps: $($Result.Manifest.acceptanceGaps -join ' | ')" }
    }

    function Get-TreeSnapshot {
        param([string]$Path)
        return (@(Get-ChildItem -LiteralPath $Path -Recurse -Force -File | Sort-Object FullName | ForEach-Object {
            "$($_.FullName)|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)|$(Get-Sha256Hex -Path $_.FullName)"
        }) -join "`n")
    }

    Write-Host "=== package_release_manifest.ps1 -SelfTest ==="

    try {
        # ---- fixture candidate: two commits, an old tag, a frozen tag at HEAD, player build, evidence ----
        $repo = Join-Path $tmp "candidate"
        New-Item -ItemType Directory -Force -Path $repo | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("init", "-q") | Out-Null
        Set-Content -LiteralPath (Join-Path $repo "README.txt") -Value "fixture" -Encoding ascii
        Set-Content -LiteralPath (Join-Path $repo ".gitignore") -Value "Builds/`r`n*.log`r`n*.xml`r`n*.txt.stale" -Encoding ascii
        Invoke-FixtureGit -Repo $repo -GitArgs @("add", "README.txt", ".gitignore") | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("commit", "-q", "-m", "fixture 1") | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("tag", "fixture-old") | Out-Null
        $oldHead = ([string](@(Invoke-FixtureGit -Repo $repo -GitArgs @("rev-parse", "HEAD"))[0])).Trim()
        Set-Content -LiteralPath (Join-Path $repo "NOTES.txt") -Value "second" -Encoding ascii
        Invoke-FixtureGit -Repo $repo -GitArgs @("add", "NOTES.txt") | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("commit", "-q", "-m", "fixture 2") | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("checkout", "-q", "-b", "fixture-branch") | Out-Null
        Invoke-FixtureGit -Repo $repo -GitArgs @("tag", "-a", "fixture-rc", "-m", "frozen fixture") | Out-Null
        $head = ([string](@(Invoke-FixtureGit -Repo $repo -GitArgs @("rev-parse", "HEAD"))[0])).Trim()

        $build = Join-Path $repo "Builds\Windows64"
        $managed = Join-Path $build "MyriadOfDragons_Data\Managed"
        $streaming = Join-Path $build "MyriadOfDragons_Data\StreamingAssets"
        New-Item -ItemType Directory -Force -Path $managed, $streaming | Out-Null
        [System.IO.File]::WriteAllBytes((Join-Path $build "MyriadOfDragons.exe"), [byte[]](1..64))
        $dllPath = Join-Path $managed "MyriadOfDragons.Runtime.dll"
        [System.IO.File]::WriteAllBytes($dllPath, [byte[]](65..200))
        $dllHash = Get-Sha256Hex -Path $dllPath
        $dllWriteUtc = (Get-Item -LiteralPath $dllPath).LastWriteTimeUtc
        Set-Content -LiteralPath (Join-Path $streaming "UnityServicesProjectConfiguration.json") -Encoding ascii `
            -Value '{"Keys":["com.unity.services.core.environment-name","com.unity.services.core.cloud-project-id"],"Values":[{"m_Value":"nonprod-validation"},{"m_Value":"00000000-secret-project-id"}]}'
        New-Item -ItemType Directory -Force -Path (Join-Path $repo "Builds\Empty") | Out-Null

        Set-Content -LiteralPath (Join-Path $repo "build.log") -Encoding ascii -Value "[404/660    0s] CopyFiles x`r`nBuild Finished, Result: Success."
        Set-Content -LiteralPath (Join-Path $repo "build_errors.log") -Encoding ascii -Value "Assets\X.cs(1,1): error CS0103: nope`r`nBuild Finished, Result: Failure."
        Set-Content -LiteralPath (Join-Path $repo "build_noresult.log") -Encoding ascii -Value "Starting build..."
        Set-Content -LiteralPath (Join-Path $repo "results.xml") -Encoding ascii `
            -Value '<?xml version="1.0" encoding="utf-8"?><test-run testcasecount="3" result="Passed" total="3" passed="3" failed="0" inconclusive="0" skipped="0" start-time="2026-09-15 01:00:00Z" end-time="2026-09-15 01:05:00Z"></test-run>'
        Set-Content -LiteralPath (Join-Path $repo "results_failing.xml") -Encoding ascii `
            -Value '<?xml version="1.0" encoding="utf-8"?><test-run testcasecount="3" result="Failed" total="3" passed="2" failed="1" skipped="0"></test-run>'
        # Real EditMode runs contain [Ignore]d tests: total counts them, executed does not (FR beta: 888 total, 886 executed, 2 skipped).
        Set-Content -LiteralPath (Join-Path $repo "results_skipped.xml") -Encoding ascii `
            -Value '<?xml version="1.0" encoding="utf-8"?><test-run testcasecount="5" result="Skipped:Ignored" total="5" passed="3" failed="0" inconclusive="0" skipped="2" start-time="2026-09-15 01:00:00Z" end-time="2026-09-15 01:05:00Z"></test-run>'
        Set-Content -LiteralPath (Join-Path $repo "results_skipped_inconclusive.xml") -Encoding ascii `
            -Value '<?xml version="1.0" encoding="utf-8"?><test-run testcasecount="6" result="Skipped:Ignored" total="6" passed="3" failed="0" inconclusive="1" skipped="2" start-time="2026-09-15 01:00:00Z" end-time="2026-09-15 01:05:00Z"></test-run>'
        Set-Content -LiteralPath (Join-Path $repo "tests.log") -Encoding ascii -Value "line one`r`nline two`r`nTest run finished"
        Set-Content -LiteralPath (Join-Path $repo "tests_errors.log") -Encoding ascii -Value "Assets\Y.cs(2,2): error CS1002: ; expected`r`ndone"

        # ---- runtime capture fixtures (outside the candidate root, like real handover folders) ----
        function New-Capture {
            param([string]$Dir, [string]$Name, [int]$W, [int]$H, [string]$CapLabel, [string]$SourceHead, [string]$RuntimeHash,
                  [string]$CapturedUtc = ((Get-Date).ToUniversalTime().AddSeconds(5).ToString("o")), [switch]$NoSidecar, [switch]$NoCapturedUtc, [string]$PngShaOverride = "")
            New-Item -ItemType Directory -Force -Path $Dir | Out-Null
            $png = Join-Path $Dir "$Name.png"
            New-TestPng -Path $png -Width $W -Height $H
            if (-not $NoSidecar) {
                $sha = if ($PngShaOverride) { $PngShaOverride } else { Get-Sha256Hex -Path $png }
                $s = [ordered]@{ label = $CapLabel; sourceHead = $SourceHead; runtimeHash = $RuntimeHash; pngSha256 = $sha; clientWidthPx = $W; clientHeightPx = $H }
                if (-not $NoCapturedUtc) { $s["capturedUtc"] = $CapturedUtc }
                $s | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Dir "$Name.json") -Encoding UTF8
            }
            return $png
        }
        $capGood = Join-Path $tmp "cap_good"
        New-Capture -Dir $capGood -Name "fx_Home_1920x1080" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash | Out-Null
        New-Capture -Dir $capGood -Name "fx_Battle_1920x1080" -W 1920 -H 1080 -CapLabel "fx_Battle" -SourceHead $head -RuntimeHash $dllHash | Out-Null
        Set-Content -LiteralPath (Join-Path $capGood "preflight.json") -Encoding ascii -Value '{"checked":true}'
        $capSmall = Join-Path $tmp "cap_small"
        New-Capture -Dir $capSmall -Name "fx_Home_640x480" -W 640 -H 480 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash | Out-Null
        $capNoSidecar = Join-Path $tmp "cap_nosidecar"
        New-Capture -Dir $capNoSidecar -Name "fx_Orphan" -W 1920 -H 1080 -NoSidecar | Out-Null
        $capOrphanJson = Join-Path $tmp "cap_orphanjson"
        New-Capture -Dir $capOrphanJson -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash | Out-Null
        [ordered]@{ label = "fx_Gone"; sourceHead = $head; runtimeHash = $dllHash; pngSha256 = ("f" * 64) } | ConvertTo-Json |
            Set-Content -LiteralPath (Join-Path $capOrphanJson "fx_Gone.json") -Encoding UTF8
        $capWrongCommit = Join-Path $tmp "cap_wrongcommit"
        New-Capture -Dir $capWrongCommit -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $oldHead -RuntimeHash $dllHash | Out-Null
        $capWrongDll = Join-Path $tmp "cap_wrongdll"
        New-Capture -Dir $capWrongDll -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash ("e" * 64) | Out-Null
        $capBadSha = Join-Path $tmp "cap_badsha"
        New-Capture -Dir $capBadSha -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash -PngShaOverride ("d" * 64) | Out-Null
        $capStaleTime = Join-Path $tmp "cap_staletime"
        New-Capture -Dir $capStaleTime -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash -CapturedUtc ($dllWriteUtc.AddDays(-1).ToString("o")) | Out-Null
        $capNoTime = Join-Path $tmp "cap_notime"
        New-Capture -Dir $capNoTime -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash -NoCapturedUtc | Out-Null
        $capStaleHash = Join-Path $tmp "cap_stalehash"
        $stalePng = New-Capture -Dir $capStaleHash -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash
        $staleList = Join-Path $tmp "known_stale_hashes.txt"
        Set-Content -LiteralPath $staleList -Encoding ascii -Value ("# recycled frames`r`n" + (Get-Sha256Hex -Path $stalePng).ToUpperInvariant())
        $capDup = Join-Path $tmp "cap_dup"
        New-Capture -Dir $capDup -Name "fx_Home" -W 1920 -H 1080 -CapLabel "fx_Home" -SourceHead $head -RuntimeHash $dllHash | Out-Null
        Copy-Item -LiteralPath (Join-Path $capDup "fx_Home.png") -Destination (Join-Path $capDup "fx_Battle.png")
        [ordered]@{ label = "fx_Battle"; sourceHead = $head; runtimeHash = $dllHash; pngSha256 = (Get-Sha256Hex -Path (Join-Path $capDup "fx_Battle.png")); capturedUtc = (Get-Date).ToUniversalTime().AddSeconds(5).ToString("o") } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $capDup "fx_Battle.json") -Encoding UTF8
        $capEmpty = Join-Path $tmp "cap_empty"
        New-Item -ItemType Directory -Force -Path $capEmpty | Out-Null

        $out = Join-Path $tmp "manifests"
        # Gate-stage evidence (no tag, no captures, no test log) and the complete acceptance package.
        $gate = @("-CandidateRoot", $repo, "-OutDir", $out, "-Label", "fixture", "-ExpectedHead", $head, "-BuildLog", "build.log", "-TestResultsXml", "results.xml")
        function Get-FullArgs {
            param([string]$Capture = $capGood, [string]$States = "Home,Battle", [string]$Head = $head, [string]$Tag = "fixture-rc", [string]$Out = $out)
            return @("-CandidateRoot", $repo, "-OutDir", $Out, "-Label", "fixture", "-ExpectedHead", $Head, "-ExpectedTag", $Tag,
                     "-BuildLog", "build.log", "-TestResultsXml", "results.xml", "-TestLog", "tests.log",
                     "-CaptureDir", $Capture, "-RequireCaptures", "-RequiredStates", $States)
        }

        # ===== valid complete package =====
        $r = Invoke-Tool -ToolArgs (Get-FullArgs)
        Check "Valid complete package: exit 0, evidenceStatus COMPLETE, no findings, no gaps" {
            Assert-Code $r 0; Assert-Status $r "COMPLETE"
            if (@($r.Manifest.findings).Count -ne 0 -or @($r.Manifest.acceptanceGaps).Count -ne 0 -or -not $r.Manifest.evidenceComplete) { throw "findings/gaps present" }
            if ($r.Manifest.schemaVersion -ne 2 -or $r.Manifest.tool -ne "tools/package_release_manifest.ps1" -or -not $r.Manifest.generatedUtc) { throw "header fields" }
            if ((Split-Path -Leaf $r.ManifestPath) -notmatch '^release_manifest_fixture_\d{8}T\d{9}Z\.json$') { throw "bad name $(Split-Path -Leaf $r.ManifestPath)" }
            if ((Split-Path -Parent $r.ManifestPath) -ne $out) { throw "manifest not in OutDir" }
        }
        Check "Valid complete package: candidate commit, branch and frozen tag recorded" {
            $g = $r.Manifest.git
            if ($g.head -ne $head -or -not $g.headMatches) { throw "head $($g.head)" }
            if ($g.branch -ne "fixture-branch" -or $g.detached) { throw "branch $($g.branch)" }
            if ($g.expectedTag -ne "fixture-rc" -or $g.tagResolvesTo -ne $head -or -not $g.tagMatchesHead) { throw "tag $($g | ConvertTo-Json -Compress)" }
            if (@($g.tagsAtHead) -notcontains "fixture-rc" -or $g.trackedDirtCount -ne 0) { throw "tagsAtHead/dirt" }
        }
        Check "Valid complete package: Runtime.dll hash, player path and environment (no secret config values)" {
            $p = $r.Manifest.player
            if ($p.runtimeDll.sha256 -ne $dllHash -or -not $p.exe.exists -or $p.exe.path -notlike "*\Builds\Windows64\MyriadOfDragons.exe") { throw "player $($p | ConvertTo-Json -Compress -Depth 4)" }
            if (@($p.servicesEnvironments) -notcontains "nonprod-validation") { throw "env" }
            if ((Get-Content -LiteralPath $r.ManifestPath -Raw) -match 'secret-project-id') { throw "manifest leaked a non-environment config value" }
        }
        Check "Valid complete package: build log, test XML and test log hashes and counts" {
            $b = $r.Manifest.buildLog; $t = $r.Manifest.testResults; $l = $r.Manifest.testLog
            if ($b.buildResult -ne "Success" -or $b.errorCsCount -ne 0 -or $b.sha256 -ne (Get-Sha256Hex -Path (Join-Path $repo "build.log"))) { throw "buildLog $($b | ConvertTo-Json -Compress)" }
            if ($t.total -ne 3 -or $t.passed -ne 3 -or $t.failed -ne 0 -or $t.skipped -ne 0 -or $t.sha256 -ne (Get-Sha256Hex -Path (Join-Path $repo "results.xml"))) { throw "testResults $($t | ConvertTo-Json -Compress)" }
            if ($l.lineCount -ne 3 -or $l.errorCsCount -ne 0 -or $l.sha256 -ne (Get-Sha256Hex -Path (Join-Path $repo "tests.log"))) { throw "testLog $($l | ConvertTo-Json -Compress)" }
        }
        Check "Valid complete package: every runtime PNG + JSON sidecar with dimensions and SHA-256; non-capture JSON listed only" {
            $c = $r.Manifest.captures
            $items = @($c.items)
            if ($items.Count -ne 2) { throw "items $($items.Count)" }
            foreach ($i in $items) {
                if ($i.width -ne 1920 -or $i.height -ne 1080 -or -not $i.dimensionsOk -or -not $i.provenanceOk -or $i.stale) { throw "item $($i | ConvertTo-Json -Compress)" }
                if ($i.pngSha256 -ne (Get-Sha256Hex -Path $i.pngPath) -or $i.sidecarSha256 -ne (Get-Sha256Hex -Path $i.sidecarPath) -or -not $i.capturedUtc) { throw "hashes $($i | ConvertTo-Json -Compress)" }
            }
            if (@($c.otherJsonFiles | Where-Object { $_ -like "*preflight.json" }).Count -ne 1) { throw "preflight.json not listed as other JSON" }
            if (@($c.missingRequiredStates).Count -ne 0 -or @($c.requiredStates).Count -ne 2) { throw "states" }
        }

        # ===== partial evidence =====
        $r = Invoke-Tool -ToolArgs $gate
        Check "Partial evidence (valid gate-stage package): exit 3, PARTIAL, gaps named, no findings" {
            Assert-Code $r 3; Assert-Status $r "PARTIAL"
            if (@($r.Manifest.findings).Count -ne 0 -or $r.Manifest.evidenceComplete) { throw "findings $($r.Manifest.findings -join ' | ')" }
            Assert-Gap $r 'frozen tag'; Assert-Gap $r 'runtime captures'; Assert-Gap $r 'required runtime states'; Assert-Gap $r 'test log'
        }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-ExpectedTag", "fixture-rc", "-BuildLog", "build.log", "-TestResultsXml", "results.xml", "-TestLog", "tests.log", "-CaptureDir", $capGood, "-RequiredStates", "Home,Battle")
        Check "Partial evidence: everything present but commit not pinned (-ExpectedHead) is PARTIAL" { Assert-Code $r 3; Assert-Status $r "PARTIAL"; Assert-Gap $r 'ExpectedHead' }

        # ===== missing runtime states =====
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -States "Home,Battle,Bazaar")
        Check "Missing runtime state: exit 1, INVALID, the missing state named" { Assert-Code $r 1; Assert-Status $r "INVALID"; Assert-Finding $r '^MISSING REQUIRED STATE: Bazaar' }
        $r = Invoke-Tool -ToolArgs ($gate + @("-RequireCaptures"))
        Check "Missing runtime states: -RequireCaptures with no capture directory is INVALID" { Assert-Code $r 1; Assert-Finding $r '^MISSING captures: -RequireCaptures' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capEmpty)
        Check "Missing runtime states: capture directory with no PNGs is INVALID" { Assert-Code $r 1; Assert-Finding $r '^MISSING captures: no PNG' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture (Join-Path $tmp "cap_does_not_exist"))
        Check "Missing runtime states: nonexistent capture directory is INVALID" { Assert-Code $r 1; Assert-Finding $r '^MISSING capture directory' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capNoSidecar -States "Orphan")
        Check "Missing runtime states: PNG without its JSON sidecar is INVALID" { Assert-Code $r 1; Assert-Finding $r '^MISSING SIDECAR' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capOrphanJson -States "Home")
        Check "Missing runtime states: capture sidecar whose PNG is missing is INVALID" { Assert-Code $r 1; Assert-Finding $r '^ORPHAN SIDECAR: fx_Gone\.json' }

        # ===== wrong dimensions =====
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capSmall -States "Home")
        Check "Wrong dimensions: exit 1, INVALID, real dimensions recorded" {
            Assert-Code $r 1; Assert-Status $r "INVALID"; Assert-Finding $r '^WRONG DIMENSIONS in fx_Home_640x480\.png: expected 1920x1080, got 640x480'
            $i = @($r.Manifest.captures.items)[0]
            if ($i.width -ne 640 -or $i.height -ne 480 -or $i.dimensionsOk) { throw "item $($i | ConvertTo-Json -Compress)" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs -Capture $capSmall -States "Home") + @("-ExpectedWidth", "640", "-ExpectedHeight", "480"))
        Check "Wrong dimensions: explicit -ExpectedWidth/-ExpectedHeight accepts the matching size" { Assert-Code $r 0; Assert-Status $r "COMPLETE" }

        # ===== wrong commit =====
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Head $oldHead)
        Check "Wrong commit: -ExpectedHead is not the candidate HEAD" { Assert-Code $r 1; Assert-Status $r "INVALID"; Assert-Finding $r '^HEAD MISMATCH' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Tag "fixture-old")
        Check "Wrong commit: -ExpectedTag resolves to a different commit" { Assert-Code $r 1; Assert-Finding $r '^TAG MISMATCH: fixture-old' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Tag "no-such-tag")
        Check "Wrong commit: -ExpectedTag does not exist" { Assert-Code $r 1; Assert-Finding $r '^MISSING TAG: no-such-tag' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capWrongCommit -States "Home")
        Check "Wrong commit: capture sidecar sourceHead from another commit" { Assert-Code $r 1; Assert-Finding $r '^WRONG HEAD in capture fx_Home\.png' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capWrongDll -States "Home")
        Check "Wrong commit: capture sidecar runtimeHash from another build" { Assert-Code $r 1; Assert-Finding $r '^WRONG RUNTIME HASH in capture' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capBadSha -States "Home")
        Check "Wrong commit: sidecar pngSha256 does not match the PNG" { Assert-Code $r 1; Assert-Finding $r '^SIDECAR HASH MISMATCH' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-ExpectedHead", "not-a-sha")
        Check "Wrong commit: malformed -ExpectedHead is a tool error (exit 2, no manifest)" { Assert-Code $r 2; if ($r.ManifestPath) { throw "manifest written" } }

        # ===== stale capture =====
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs -Capture $capStaleHash -States "Home") + @("-KnownStaleHashesFile", $staleList))
        Check "Stale capture: pixels match a known-stale hash" { Assert-Code $r 1; Assert-Status $r "INVALID"; Assert-Finding $r '^STALE PIXELS'; if (-not @($r.Manifest.captures.items)[0].stale) { throw "item not marked stale" } }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capStaleTime -States "Home")
        Check "Stale capture: capturedUtc earlier than the candidate Runtime.dll build" { Assert-Code $r 1; Assert-Finding $r '^STALE CAPTURE in fx_Home\.png'; if (-not @($r.Manifest.captures.items)[0].stale) { throw "item not marked stale" } }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capDup -States "Home,Battle")
        Check "Stale capture: two captures with byte-identical pixels" { Assert-Code $r 1; Assert-Finding $r '^DUPLICATE PIXELS' }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture $capNoTime -States "Home")
        Check "Stale capture: sidecar without capturedUtc cannot be proven fresh" { Assert-Code $r 1; Assert-Finding $r '^MISSING capturedUtc in sidecar for fx_Home\.png' }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-KnownStaleHashesFile", (Join-Path $tmp "no_such_list.txt")))
        Check "Stale capture: a named but missing -KnownStaleHashesFile is INVALID" { Assert-Code $r 1; Assert-Finding $r '^MISSING known-stale hash list' }

        # ===== dirty candidate =====
        $readme = Join-Path $repo "README.txt"
        $r = $null
        Set-Content -LiteralPath $readme -Value "dirty" -Encoding ascii
        try { $r = Invoke-Tool -ToolArgs (Get-FullArgs) }
        finally { Set-Content -LiteralPath $readme -Value "fixture" -Encoding ascii }
        Check "Dirty candidate: otherwise complete package is INVALID with the dirty path recorded" {
            Assert-Code $r 1; Assert-Status $r "INVALID"; Assert-Finding $r '^TRACKED DIRT: 1'
            if ((@($r.Manifest.git.trackedDirt) -join ' ') -notmatch 'README\.txt') { throw "dirt list $($r.Manifest.git.trackedDirt -join ',')" }
        }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs)
        Check "Dirty candidate: after restoring the file the same package is COMPLETE again" { Assert-Code $r 0; Assert-Status $r "COMPLETE" }

        # ===== other missing / invalid evidence =====
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-TestResultsXml", "results.xml")
        Check "Missing evidence: -BuildLog not supplied" { Assert-Code $r 1; Assert-Finding $r '^MISSING build log: -BuildLog not supplied' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-BuildLog", "nope.log", "-TestResultsXml", "results.xml")
        Check "Missing evidence: build log path missing on disk" { Assert-Code $r 1; Assert-Finding $r '^MISSING build log: .*nope\.log' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-BuildLog", "build_errors.log", "-TestResultsXml", "results.xml")
        Check "Invalid evidence: build log with error CS and a Failure result" { Assert-Code $r 1; Assert-Finding $r '^COMPILER ERRORS'; Assert-Finding $r '^BUILD RESULT' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-BuildLog", "build_noresult.log", "-TestResultsXml", "results.xml")
        Check "Invalid evidence: build log without a Build Finished line" { Assert-Code $r 1; Assert-Finding $r '^BUILD RESULT' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-BuildLog", "build.log")
        Check "Missing evidence: -TestResultsXml not supplied" { Assert-Code $r 1; Assert-Finding $r '^MISSING test results XML: -TestResultsXml not supplied' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $repo, "-OutDir", $out, "-BuildLog", "build.log", "-TestResultsXml", "results_failing.xml")
        Check "Invalid evidence: failing test results" { Assert-Code $r 1; Assert-Finding $r '^TEST FAILURES' }
        $r = Invoke-Tool -ToolArgs ($gate + @("-TestLog", "missing_tests.log"))
        Check "Missing evidence: test log path missing on disk" { Assert-Code $r 1; Assert-Finding $r '^MISSING test log' }
        $r = Invoke-Tool -ToolArgs ($gate + @("-TestLog", "tests_errors.log"))
        Check "Invalid evidence: test log with error CS" { Assert-Code $r 1; Assert-Finding $r '^COMPILER ERRORS in test log' }
        $r = Invoke-Tool -ToolArgs ($gate + @("-BuildDir", "Builds\Empty"))
        Check "Missing evidence: build directory without player/Runtime.dll" { Assert-Code $r 1; Assert-Finding $r '^MISSING player executable'; Assert-Finding $r '^MISSING Runtime\.dll' }
        $plain = Join-Path $tmp "plain"
        New-Item -ItemType Directory -Force -Path (Join-Path $plain "Builds") | Out-Null
        Copy-Item -Recurse -LiteralPath $build -Destination (Join-Path $plain "Builds")
        Copy-Item -LiteralPath (Join-Path $repo "build.log"), (Join-Path $repo "results.xml") -Destination $plain
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", $plain, "-OutDir", $out, "-BuildLog", "build.log", "-TestResultsXml", "results.xml")
        Check "Missing evidence: candidate that is not a git repository" { Assert-Code $r 1; Assert-Finding $r '^MISSING git HEAD' }
        $r = Invoke-Tool -ToolArgs @("-CandidateRoot", (Join-Path $tmp "no_such_root"), "-OutDir", $out)
        Check "Tool error: nonexistent -CandidateRoot (exit 2)" { Assert-Code $r 2 }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Capture "$capGood,$capSmall" -States "Home")
        Check "Comma-joined -CaptureDir via -File: both directories and all captures recorded" {
            Assert-Code $r 1
            if (@($r.Manifest.captures.directories).Count -ne 2 -or @($r.Manifest.captures.items).Count -ne 3) { throw "dirs $(@($r.Manifest.captures.directories).Count) items $(@($r.Manifest.captures.items).Count)" }
        }

        # ===== runner status (tools/run_editmode_tests.ps1 status JSON; fixtures mirror its real schema) =====
        function Write-RunnerStatus {
            param([string]$Name, [string]$Verdict, $RunnerExit, $UnityExit, $Executed, [int]$Failed = 0, [string]$Reason = "fixture", $Blockers = @(), [int]$Skipped = 0, [int]$Inconclusive = 0)
            $results = if ($null -eq $Executed) { $null } else { [ordered]@{ total = ($Executed + $Skipped + $Inconclusive); executed = $Executed; passed = ($Executed - $Failed); failed = $Failed; skipped = $Skipped; inconclusive = $Inconclusive } }
            $doc = [ordered]@{
                schema = "run_editmode_tests.status/1"; verdict = $Verdict; runnerExitCode = $RunnerExit; unityExitCode = $UnityExit
                reason = $Reason; project = [ordered]@{ path = "C:\fixture\project"; worktreeRoot = "C:\fixture\project" }
                results = $results; blockers = @($Blockers)
            }
            $p = Join-Path $tmp $Name
            [System.IO.File]::WriteAllText($p, ($doc | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding($false)))
            return $p
        }
        $rsPassed  = Write-RunnerStatus -Name "rs_passed.json"  -Verdict "PASSED" -RunnerExit 0 -UnityExit 0 -Executed 3 -Reason "3 tests executed, 3 passed, 0 failed, Unity exit code 0."
        $rsFailed  = Write-RunnerStatus -Name "rs_failed.json"  -Verdict "TESTS_FAILED" -RunnerExit 1 -UnityExit 2 -Executed 3 -Failed 1 -Reason "3 tests executed, 2 passed, 1 failed."
        $rsRefused = Write-RunnerStatus -Name "rs_refused.json" -Verdict "PREFLIGHT_REFUSED" -RunnerExit 10 -UnityExit $null -Executed $null -Reason "Foreign Unity process(es) already running" -Blockers @([ordered]@{ pid = 62400; name = "Unity"; project = "C:\other\project" })
        $rsLiar    = Write-RunnerStatus -Name "rs_liar.json"    -Verdict "PASSED" -RunnerExit 0 -UnityExit 0 -Executed 2
        $rsBadExit = Write-RunnerStatus -Name "rs_badexit.json" -Verdict "PASSED" -RunnerExit 0 -UnityExit 137 -Executed 3
        $rsSkipOk  = Write-RunnerStatus -Name "rs_skip_ok.json" -Verdict "PASSED" -RunnerExit 0 -UnityExit 0 -Executed 3 -Skipped 2 -Reason "3 tests executed, 3 passed, 0 failed, 2 skipped, Unity exit code 0."
        $rsSkipInc = Write-RunnerStatus -Name "rs_skip_inc.json" -Verdict "PASSED" -RunnerExit 0 -UnityExit 0 -Executed 3 -Skipped 2 -Inconclusive 1
        $rsSkipLie = Write-RunnerStatus -Name "rs_skip_lie.json" -Verdict "PASSED" -RunnerExit 0 -UnityExit 0 -Executed 5
        $rsGarbage = Join-Path $tmp "rs_garbage.json"
        Set-Content -LiteralPath $rsGarbage -Value "this is not json {" -Encoding ascii

        # Compatibility: no status file anywhere -> the earlier COMPLETE package is unchanged.
        $r = Invoke-Tool -ToolArgs (Get-FullArgs)
        Check "Runner status absent: package still COMPLETE; runnerStatus recorded as not present" {
            Assert-Code $r 0; Assert-Status $r "COMPLETE"
            $s = $r.Manifest.runnerStatus
            if ($s.present -or $s.supplied -or $s.refused -or $null -ne $s.verdict) { throw "runnerStatus $($s | ConvertTo-Json -Compress)" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsPassed))
        Check "Runner status PASSED: COMPLETE; verdict, runner/Unity exit codes and executed state recorded" {
            Assert-Code $r 0; Assert-Status $r "COMPLETE"
            $s = $r.Manifest.runnerStatus
            if (-not $s.present -or $s.verdict -ne "PASSED" -or $s.runnerExitCode -ne 0 -or $s.unityExitCode -ne 0) { throw "runnerStatus $($s | ConvertTo-Json -Compress)" }
            if ($s.executionState -ne "executed" -or $s.executed -ne 3 -or $s.failed -ne 0 -or $s.refused -or $null -ne $s.refusalExitCode) { throw "state $($s | ConvertTo-Json -Compress)" }
            if ($s.sha256 -ne (Get-Sha256Hex -Path $rsPassed)) { throw "status sha256" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsFailed))
        Check "Runner status TESTS_FAILED: INVALID with the verdict and the real Unity exit code" {
            Assert-Code $r 1; Assert-Status $r "INVALID"
            Assert-Finding $r '^RUNNER VERDICT TESTS_FAILED \(runner exit 1, Unity exit 2\)'
            $s = $r.Manifest.runnerStatus
            if ($s.verdict -ne "TESTS_FAILED" -or $s.unityExitCode -ne 2 -or $s.failed -ne 1 -or $s.executionState -ne "executed") { throw "runnerStatus $($s | ConvertTo-Json -Compress)" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsRefused))
        Check "Runner status PREFLIGHT_REFUSED: INVALID, refusal exit 10, not-executed, blocker PID/project kept" {
            Assert-Code $r 1; Assert-Status $r "INVALID"
            Assert-Finding $r '^RUNNER REFUSED \(exit 10, PREFLIGHT_REFUSED\)'
            $s = $r.Manifest.runnerStatus
            if (-not $s.refused -or $s.refusalExitCode -ne 10 -or $s.runnerExitCode -ne 10 -or $s.verdict -ne "PREFLIGHT_REFUSED") { throw "runnerStatus $($s | ConvertTo-Json -Compress)" }
            if ($s.executionState -ne "not-executed" -or $null -ne $s.unityExitCode -or $null -ne $s.executed) { throw "execution state $($s | ConvertTo-Json -Compress)" }
            $b = @($s.blockers)
            if ($b.Count -ne 1 -or $b[0].pid -ne 62400 -or $b[0].project -ne "C:\other\project") { throw "blockers $($b | ConvertTo-Json -Compress)" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", (Join-Path $tmp "no_such_status.json")))
        Check "Runner status: explicit -RunnerStatus path that does not exist is a finding, not a silent skip" {
            Assert-Code $r 1; Assert-Finding $r '^MISSING runner status: .*no_such_status\.json'
            if ($r.Manifest.runnerStatus.present) { throw "present should be false" }
        }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsGarbage))
        Check "Runner status: unreadable/non-status JSON is a finding" { Assert-Code $r 1; Assert-Finding $r '^UNREADABLE runner status' }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsLiar))
        Check "Runner status PASSED but executed count contradicts the results XML: finding" { Assert-Code $r 1; Assert-Finding $r '^RUNNER STATUS INCONSISTENT: runner executed 2 test\(s\) but the results XML reports 3' }
        $r = Invoke-Tool -ToolArgs ((Get-FullArgs) + @("-RunnerStatus", $rsBadExit))
        Check "Runner status PASSED with a non-zero Unity exit code: finding" { Assert-Code $r 1; Assert-Finding $r '^RUNNER STATUS INCONSISTENT: verdict PASSED but Unity exit code is 137' }
        # Regression: skipped/inconclusive tests are in the XML total but were never executed.
        $skipArgs = @((Get-FullArgs) | ForEach-Object { if ($_ -eq "results.xml") { "results_skipped.xml" } else { $_ } })
        $r = Invoke-Tool -ToolArgs ($skipArgs + @("-RunnerStatus", $rsSkipOk))
        Check "Runner status PASSED with skipped tests (XML total 5, 2 skipped, executed 3): COMPLETE, no false inconsistency" {
            Assert-Code $r 0; Assert-Status $r "COMPLETE"
            $s = $r.Manifest.runnerStatus
            if ($s.executed -ne 3 -or $s.skipped -ne 2 -or $s.executionState -ne "executed" -or @($s.findings).Count -ne 0) { throw "runnerStatus $($s | ConvertTo-Json -Compress)" }
            if ($r.Manifest.testResults.total -ne 5 -or $r.Manifest.testResults.skipped -ne 2) { throw "testResults $($r.Manifest.testResults | ConvertTo-Json -Compress)" }
        }
        $skipIncArgs = @((Get-FullArgs) | ForEach-Object { if ($_ -eq "results.xml") { "results_skipped_inconclusive.xml" } else { $_ } })
        $r = Invoke-Tool -ToolArgs ($skipIncArgs + @("-RunnerStatus", $rsSkipInc))
        Check "Runner status PASSED with skipped AND inconclusive tests (total 6, 2 skipped, 1 inconclusive, executed 3): COMPLETE" { Assert-Code $r 0; Assert-Status $r "COMPLETE" }
        $r = Invoke-Tool -ToolArgs ($skipArgs + @("-RunnerStatus", $rsSkipLie))
        Check "Runner status claiming skipped tests were executed (executed 5, XML total 5 with 2 skipped): still a finding" {
            Assert-Code $r 1; Assert-Finding $r '^RUNNER STATUS INCONSISTENT: runner executed 5 test\(s\) but the results XML reports 5 total \(2 skipped, 0 inconclusive; expected 3 executed\)'
        }
        # Auto-discovery: <results>.runner.json next to -TestResultsXml is picked up without -RunnerStatus.
        $disc = Join-Path $tmp "discovery"
        New-Item -ItemType Directory -Force -Path $disc | Out-Null
        Copy-Item -LiteralPath (Join-Path $repo "results.xml") -Destination (Join-Path $disc "results.xml")
        Copy-Item -LiteralPath $rsRefused -Destination (Join-Path $disc "results.runner.json")
        $discArgs = @("-CandidateRoot", $repo, "-OutDir", $out, "-Label", "fixture", "-ExpectedHead", $head, "-BuildLog", "build.log", "-TestResultsXml", (Join-Path $disc "results.xml"))
        $r = Invoke-Tool -ToolArgs $discArgs
        Check "Runner status auto-discovered next to the results XML (refused status is picked up)" {
            Assert-Code $r 1; Assert-Finding $r '^RUNNER REFUSED'
            if ($r.Manifest.runnerStatus.supplied -or -not $r.Manifest.runnerStatus.present -or $r.Manifest.runnerStatus.path -notlike "*\results.runner.json") { throw "runnerStatus $($r.Manifest.runnerStatus | ConvertTo-Json -Compress)" }
        }
        Remove-Item -LiteralPath (Join-Path $disc "results.runner.json") -Force
        $r = Invoke-Tool -ToolArgs $discArgs
        Check "Runner status auto-discovery: sibling file removed -> back to the compatible not-present manifest" {
            Assert-Code $r 3; Assert-Status $r "PARTIAL"
            if ($r.Manifest.runnerStatus.present) { throw "present should be false" }
        }

        # ===== output-folder safety =====
        $inside = Join-Path $repo "manifests_inside"
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Out $inside)
        Check "Output-folder safety: -OutDir inside -CandidateRoot is refused (exit 2) and not created" { Assert-Code $r 2; if (Test-Path -LiteralPath $inside) { throw "created $inside" } }
        $sneaky = Join-Path $tmp "elsewhere\..\candidate\Builds\m"
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Out $sneaky)
        Check "Output-folder safety: '..' path that resolves inside -CandidateRoot is refused" { Assert-Code $r 2; if (Test-Path -LiteralPath (Join-Path $repo "Builds\m")) { throw "created Builds\m" } }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Out $repo)
        Check "Output-folder safety: -OutDir equal to -CandidateRoot is refused" { Assert-Code $r 2 }
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Out (Join-Path $capGood "m"))
        Check "Output-folder safety: -OutDir inside a -CaptureDir is refused" { Assert-Code $r 2; if (Test-Path -LiteralPath (Join-Path $capGood "m")) { throw "created in capture dir" } }
        $fileOut = Join-Path $tmp "out_is_a_file.txt"
        Set-Content -LiteralPath $fileOut -Value "keep" -Encoding ascii
        $fileHash = Get-Sha256Hex -Path $fileOut
        $r = Invoke-Tool -ToolArgs (Get-FullArgs -Out $fileOut)
        Check "Output-folder safety: -OutDir that is an existing file is refused and the file is untouched" { Assert-Code $r 2; if ((Get-Sha256Hex -Path $fileOut) -ne $fileHash) { throw "file changed" } }
        $beforeRepo = Get-TreeSnapshot -Path $repo
        $beforeCaps = Get-TreeSnapshot -Path $capGood
        $r1 = Invoke-Tool -ToolArgs (Get-FullArgs)
        $firstHash = if ($r1.ManifestPath) { Get-Sha256Hex -Path $r1.ManifestPath } else { "" }
        $r2 = Invoke-Tool -ToolArgs (Get-FullArgs)
        Check "Output-folder safety: each run creates a new manifest and never overwrites an earlier one" {
            Assert-Code $r1 0; Assert-Code $r2 0
            if ($r1.ManifestPath -eq $r2.ManifestPath) { throw "same path $($r1.ManifestPath)" }
            if ((Get-Sha256Hex -Path $r1.ManifestPath) -ne $firstHash) { throw "first manifest changed" }
        }
        Check "Output-folder safety: candidate repo (incl. .git, tags, build) byte-identical after runs" {
            if ((Get-TreeSnapshot -Path $repo) -ne $beforeRepo) { throw "candidate tree changed" }
        }
        Check "Output-folder safety: capture directory byte-identical after runs" {
            if ((Get-TreeSnapshot -Path $capGood) -ne $beforeCaps) { throw "capture dir changed" }
        }
        Check "Output-folder safety: no global git config written (safe.directory stays process-local)" {
            $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
            try { $g = @(& git config --global --get-all safe.directory 2>$null) } finally { $ErrorActionPreference = $prevEap }
            if (@($g | Where-Object { $_ -like "*pkg_manifest_selftest_*" }).Count -gt 0) { throw "global safe.directory contains a fixture path" }
        }
    }
    catch {
        Write-Host "FAIL  fixture setup :: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"
        $script:fails++
    }
    finally {
        Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Host ""
    if ($script:fails -eq 0) { Write-Host "SELFTEST: all checks passed."; exit 0 }
    Write-Host "SELFTEST: $($script:fails) check(s) FAILED."
    exit 1
}

# ---------------------------------------------------------------------------
# Package mode
# ---------------------------------------------------------------------------
function Write-ToolError {
    param([string]$Message)
    # Write-Host, not Write-Error: under $ErrorActionPreference = "Stop" a Write-Error would itself
    # terminate before `exit 2`.
    Write-Host "TOOL ERROR: $Message"
}

$CaptureDir = Split-ListArg $CaptureDir
$RequiredStates = Split-ListArg $RequiredStates

try {
    if (-not (Test-Path -LiteralPath $CandidateRoot -PathType Container)) { throw "CandidateRoot does not exist or is not a directory: $CandidateRoot" }
    $root = (Resolve-Path -LiteralPath $CandidateRoot).ProviderPath.TrimEnd('\', '/')
    if ($ExpectedHead -ne "" -and $ExpectedHead -notmatch '^[0-9a-fA-F]{40}$') { throw "ExpectedHead must be a full 40-character commit SHA: $ExpectedHead" }
    if ($ExpectedWidth -le 0 -or $ExpectedHeight -le 0) { throw "ExpectedWidth/ExpectedHeight must be positive" }
    $outFull = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)).TrimEnd('\', '/')
    if (Test-PathInside -Child $outFull -Parent $root) { throw "OutDir must be outside CandidateRoot (this tool never writes into a candidate): $outFull" }
    if (Test-Path -LiteralPath $outFull -PathType Leaf) { throw "OutDir is an existing file, not a directory: $outFull" }
    $captureDirsFull = @($CaptureDir | ForEach-Object { Resolve-EvidencePath -Path $_ -Root $root })
    foreach ($cd in $captureDirsFull) {
        if (Test-PathInside -Child $outFull -Parent $cd) { throw "OutDir must be outside every CaptureDir: $outFull is inside $cd" }
    }
}
catch {
    Write-ToolError $_.Exception.Message
    exit 2
}

try {
    $findings = New-Object System.Collections.Generic.List[string]

    # ---- candidate: git ----
    $gitDirPath = Join-Path $root ".git"
    $gitDirKind = if (Test-Path -LiteralPath $gitDirPath -PathType Container) { "clone" } elseif (Test-Path -LiteralPath $gitDirPath -PathType Leaf) { "worktree" } else { "none" }
    $git = [ordered]@{}
    $git["isGitRepo"] = $false
    $git["checkoutKind"] = $gitDirKind
    $git["head"] = $null
    $git["expectedHead"] = $(if ($ExpectedHead -ne "") { $ExpectedHead.ToLowerInvariant() } else { $null })
    $git["headMatches"] = $null
    $git["branch"] = $null
    $git["detached"] = $null
    $git["branchesAtHead"] = @()
    $git["tagsAtHead"] = @()
    $git["expectedTag"] = $(if ($ExpectedTag -ne "") { $ExpectedTag } else { $null })
    $git["tagResolvesTo"] = $null
    $git["tagMatchesHead"] = $null
    $git["trackedDirtCount"] = $null
    $git["trackedDirt"] = @()

    $headRes = Invoke-GitReadOnly -RepoPath $root -GitArgs @("rev-parse", "HEAD")
    $headLine = if ($headRes.Lines.Count -gt 0) { $headRes.Lines[0].Trim().ToLowerInvariant() } else { "" }
    if ($headRes.ExitCode -ne 0 -or $headLine -notmatch '^[0-9a-f]{40}$') {
        $findings.Add("MISSING git HEAD: $root is not a readable git repository")
    }
    else {
        $git["isGitRepo"] = $true
        $git["head"] = $headLine
        $sym = Invoke-GitReadOnly -RepoPath $root -GitArgs @("symbolic-ref", "--short", "-q", "HEAD")
        if ($sym.ExitCode -eq 0 -and $sym.Lines.Count -gt 0) { $git["branch"] = $sym.Lines[0].Trim(); $git["detached"] = $false }
        else { $git["branch"] = "(detached)"; $git["detached"] = $true }
        $git["branchesAtHead"] = [string[]]@((Invoke-GitReadOnly -RepoPath $root -GitArgs @("for-each-ref", "--points-at", "HEAD", "--format=%(refname:short)", "refs/heads")).Lines | Where-Object { $_ -ne "" })
        $git["tagsAtHead"] = [string[]]@((Invoke-GitReadOnly -RepoPath $root -GitArgs @("tag", "--points-at", "HEAD")).Lines | Where-Object { $_ -ne "" })
        $status = Invoke-GitReadOnly -RepoPath $root -GitArgs @("status", "--porcelain", "--untracked-files=no")
        if ($status.ExitCode -ne 0) {
            $findings.Add("UNREADABLE git status in $root")
        }
        else {
            $dirty = @($status.Lines | Where-Object { $_ -ne "" })
            $git["trackedDirtCount"] = $dirty.Count
            $git["trackedDirt"] = [string[]]@($dirty | Select-Object -First 200)
            if ($dirty.Count -gt 0) { $findings.Add("TRACKED DIRT: $($dirty.Count) tracked file(s) modified in $root") }
        }
        if ($ExpectedHead -ne "") {
            $git["headMatches"] = ($git["head"] -eq $ExpectedHead.ToLowerInvariant())
            if (-not $git["headMatches"]) { $findings.Add("HEAD MISMATCH: expected $($ExpectedHead.ToLowerInvariant()), candidate is at $($git['head'])") }
        }
        if ($ExpectedTag -ne "") {
            $tagRes = Invoke-GitReadOnly -RepoPath $root -GitArgs @("rev-parse", "-q", "--verify", "refs/tags/$ExpectedTag^{commit}")
            $tagLine = if ($tagRes.Lines.Count -gt 0) { $tagRes.Lines[0].Trim().ToLowerInvariant() } else { "" }
            if ($tagRes.ExitCode -ne 0 -or $tagLine -notmatch '^[0-9a-f]{40}$') {
                $git["tagMatchesHead"] = $false
                $findings.Add("MISSING TAG: $ExpectedTag does not exist in $root")
            }
            else {
                $git["tagResolvesTo"] = $tagLine
                $git["tagMatchesHead"] = ($tagLine -eq $git["head"])
                if (-not $git["tagMatchesHead"]) { $findings.Add("TAG MISMATCH: $ExpectedTag resolves to $tagLine, candidate HEAD is $($git['head'])") }
            }
        }
    }

    # ---- player ----
    $buildFull = Resolve-EvidencePath -Path $BuildDir -Root $root
    $exePath = Join-Path $buildFull $PlayerExeName
    $dllFull = Join-Path $buildFull $RuntimeDllRelativePath
    $exeFacts = Get-FileFacts -Path $exePath
    $dllFacts = Get-FileFacts -Path $dllFull
    if (-not $exeFacts.exists) { $findings.Add("MISSING player executable: $exePath") }
    if (-not $dllFacts.exists) { $findings.Add("MISSING Runtime.dll: $dllFull") }
    $dllWriteUtc = if ($dllFacts.exists) { (Get-Item -LiteralPath $dllFull).LastWriteTimeUtc } else { $null }
    $dataDir = [System.IO.Path]::GetFileNameWithoutExtension($PlayerExeName) + "_Data"
    $servicesConfig = Join-Path $buildFull "$dataDir\StreamingAssets\UnityServicesProjectConfiguration.json"
    $environments = @()
    if (Test-Path -LiteralPath $servicesConfig -PathType Leaf) {
        try {
            $cfg = Get-Content -LiteralPath $servicesConfig -Raw | ConvertFrom-Json
            # Only environment-name-shaped values are recorded; project ids and any other config
            # values are deliberately never copied into the manifest.
            $environments = @($cfg.Values | ForEach-Object { [string]$_.m_Value } |
                Where-Object { $_ -match '^(production|staging|development|dev|nonprod-[a-z0-9-]+)$' } | Select-Object -Unique)
        }
        catch { $environments = @() }
    }
    $player = [ordered]@{}
    $player["buildDir"] = $buildFull
    $player["buildDirExists"] = (Test-Path -LiteralPath $buildFull -PathType Container)
    $player["exe"] = [ordered]@{ path = $exePath; exists = $exeFacts.exists; sizeBytes = $exeFacts.sizeBytes; sha256 = $exeFacts.sha256; lastWriteUtc = $exeFacts.lastWriteUtc }
    $player["runtimeDll"] = [ordered]@{ path = $dllFull; exists = $dllFacts.exists; sizeBytes = $dllFacts.sizeBytes; sha256 = $dllFacts.sha256; lastWriteUtc = $dllFacts.lastWriteUtc }
    $player["servicesConfigPath"] = $(if (Test-Path -LiteralPath $servicesConfig -PathType Leaf) { $servicesConfig } else { $null })
    $player["servicesEnvironments"] = [string[]]$environments

    # ---- build log ----
    $buildLogInfo = [ordered]@{ supplied = ($BuildLog -ne ""); path = $null; exists = $false; sizeBytes = $null; sha256 = $null; buildResult = $null; errorCsCount = $null; findings = [string[]]@() }
    if ($BuildLog -eq "") {
        $findings.Add("MISSING build log: -BuildLog not supplied")
    }
    else {
        $blPath = Resolve-EvidencePath -Path $BuildLog -Root $root
        $buildLogInfo["path"] = $blPath
        $blFacts = Get-FileFacts -Path $blPath
        $buildLogInfo["exists"] = $blFacts.exists
        if (-not $blFacts.exists) {
            $findings.Add("MISSING build log: $blPath")
        }
        else {
            $buildLogInfo["sizeBytes"] = $blFacts.sizeBytes
            $buildLogInfo["sha256"] = $blFacts.sha256
            $bl = Test-BuildLog -Path $blPath
            $buildLogInfo["errorCsCount"] = $bl.ErrorCsCount
            $buildLogInfo["findings"] = [string[]]@(foreach ($f in $bl.Findings) { [string]$f })
            foreach ($f in $bl.Findings) { $findings.Add([string]$f) }
            $text = [System.IO.File]::ReadAllText($blPath)
            $resultMatches = [regex]::Matches($text, '(?m)Build Finished, Result: (\w+)')
            if ($resultMatches.Count -gt 0) { $buildLogInfo["buildResult"] = $resultMatches[$resultMatches.Count - 1].Groups[1].Value }
            if ($buildLogInfo["buildResult"] -ne "Success") {
                $shown = if ($buildLogInfo["buildResult"]) { $buildLogInfo["buildResult"] } else { "(no 'Build Finished, Result' line)" }
                $findings.Add("BUILD RESULT not Success in ${blPath}: $shown")
            }
        }
    }

    # ---- test results XML ----
    $testInfo = [ordered]@{ supplied = ($TestResultsXml -ne ""); path = $null; exists = $false; sizeBytes = $null; sha256 = $null; total = $null; passed = $null; failed = $null; skipped = $null; inconclusive = $null; startTime = $null; endTime = $null; findings = [string[]]@() }
    if ($TestResultsXml -eq "") {
        $findings.Add("MISSING test results XML: -TestResultsXml not supplied")
    }
    else {
        $trPath = Resolve-EvidencePath -Path $TestResultsXml -Root $root
        $testInfo["path"] = $trPath
        $trFacts = Get-FileFacts -Path $trPath
        $testInfo["exists"] = $trFacts.exists
        if (-not $trFacts.exists) {
            $findings.Add("MISSING test results XML: $trPath")
        }
        else {
            $testInfo["sizeBytes"] = $trFacts.sizeBytes
            $testInfo["sha256"] = $trFacts.sha256
            $tr = Test-TestResultsXml -Path $trPath
            $testInfo["total"] = $tr.Total
            $testInfo["passed"] = $tr.Passed
            $testInfo["failed"] = $tr.Failed
            $testInfo["skipped"] = $tr.Skipped
            $testInfo["findings"] = [string[]]@(foreach ($f in $tr.Findings) { [string]$f })
            foreach ($f in $tr.Findings) { $findings.Add([string]$f) }
            if ($null -ne $tr.Total) {
                try {
                    [xml]$x = Get-Content -LiteralPath $trPath -Raw
                    $run = $x.'test-run'
                    $testInfo["startTime"] = [string]$run.'start-time'
                    $testInfo["endTime"] = [string]$run.'end-time'
                    if ($run.PSObject.Properties.Name -contains 'inconclusive' -and $run.inconclusive) { $testInfo["inconclusive"] = [int]$run.inconclusive } else { $testInfo["inconclusive"] = 0 }
                }
                catch { }
            }
        }
    }

    # ---- runner status (optional; read-only, the runner is never invoked) ----
    # tools/run_editmode_tests.ps1 verdict codes: 0 PASSED, 1 TESTS_FAILED, 3 RESULTS_INVALID,
    # 5 COMPILE_OR_BATCH_ABORT, 6 LOCK_STARVED, 7 UNITY_LICENSING_FAILURE, 8 UNITY_EXIT_INCONSISTENT,
    # 9 UNITY_LAUNCH_FAILED, 10 PREFLIGHT_REFUSED, 124 TIMEOUT_OR_STALL.
    $runnerInfo = [ordered]@{
        supplied = ($RunnerStatus -ne ""); present = $false; path = $null; sha256 = $null; schema = $null
        verdict = $null; runnerExitCode = $null; unityExitCode = $null; executionState = $null
        executed = $null; passed = $null; failed = $null; skipped = $null
        refused = $false; refusalExitCode = $null; reason = $null; projectPath = $null
        blockers = @(); findings = [string[]]@()
    }
    $rsPath = ""
    if ($RunnerStatus -ne "") {
        $rsPath = Resolve-EvidencePath -Path $RunnerStatus -Root $root
        if (-not (Test-Path -LiteralPath $rsPath -PathType Leaf)) {
            $runnerInfo["path"] = $rsPath
            $findings.Add("MISSING runner status: -RunnerStatus file not found: $rsPath")
            $rsPath = ""
        }
    }
    elseif ($TestResultsXml -ne "") {
        $xmlFull = Resolve-EvidencePath -Path $TestResultsXml -Root $root
        $sibling = [System.IO.Path]::ChangeExtension($xmlFull, ".runner.json")
        $shared = Join-Path ([System.IO.Path]::GetDirectoryName($xmlFull)) "runner_status.json"
        foreach ($cand in @($sibling, $shared)) {
            if (Test-Path -LiteralPath $cand -PathType Leaf) { $rsPath = $cand; break }
        }
    }
    if ($rsPath -ne "") {
        $rsFacts = Get-FileFacts -Path $rsPath
        $runnerInfo["present"] = $true
        $runnerInfo["path"] = $rsPath
        $runnerInfo["sha256"] = $rsFacts.sha256
        $st = $null
        try { $st = Get-Content -LiteralPath $rsPath -Raw | ConvertFrom-Json } catch { $st = $null }
        if ($null -eq $st -or $null -eq (Get-JsonProp $st "verdict")) {
            $findings.Add("UNREADABLE runner status: not valid runner status JSON (no verdict): $rsPath")
        }
        else {
            $verdict = [string](Get-JsonProp $st "verdict")
            $runnerExit = ConvertTo-NullableInt (Get-JsonProp $st "runnerExitCode")
            $unityExit = ConvertTo-NullableInt (Get-JsonProp $st "unityExitCode")
            $res = Get-JsonProp $st "results"
            $executed = ConvertTo-NullableInt (Get-JsonProp $res "executed")
            $runnerInfo["schema"] = Get-JsonProp $st "schema"
            $runnerInfo["verdict"] = $verdict
            $runnerInfo["runnerExitCode"] = $runnerExit
            $runnerInfo["unityExitCode"] = $unityExit
            $runnerInfo["executed"] = $executed
            $runnerInfo["passed"] = ConvertTo-NullableInt (Get-JsonProp $res "passed")
            $runnerInfo["failed"] = ConvertTo-NullableInt (Get-JsonProp $res "failed")
            $runnerInfo["skipped"] = ConvertTo-NullableInt (Get-JsonProp $res "skipped")
            $runnerInfo["executionState"] = $(if ($null -ne $executed -and $executed -gt 0) { "executed" } else { "not-executed" })
            $runnerInfo["reason"] = Get-JsonProp $st "reason"
            $runnerInfo["projectPath"] = Get-JsonProp (Get-JsonProp $st "project") "path"
            $runnerInfo["blockers"] = @(@(Get-JsonProp $st "blockers") | Where-Object { $null -ne $_ })
            $refused = ($verdict -eq "PREFLIGHT_REFUSED" -or $runnerExit -eq 10)
            $runnerInfo["refused"] = $refused
            if ($refused) { $runnerInfo["refusalExitCode"] = 10 }
            $rf = New-Object System.Collections.Generic.List[string]
            $ue = if ($null -ne $unityExit) { "$unityExit" } else { "none" }
            $re = if ($null -ne $runnerExit) { "$runnerExit" } else { "?" }
            if ($refused) {
                $rf.Add("RUNNER REFUSED (exit 10, PREFLIGHT_REFUSED): no tests were executed: $($runnerInfo['reason'])")
            }
            elseif ($verdict -ne "PASSED") {
                $rf.Add("RUNNER VERDICT ${verdict} (runner exit $re, Unity exit ${ue}): $($runnerInfo['reason'])")
            }
            else {
                if ($unityExit -ne 0) { $rf.Add("RUNNER STATUS INCONSISTENT: verdict PASSED but Unity exit code is ${ue}") }
                if ($null -eq $executed -or $executed -lt 1) { $rf.Add("RUNNER STATUS INCONSISTENT: verdict PASSED but no tests executed") }
                elseif ($null -ne $testInfo["total"]) {
                    # Skipped ([Ignore]d) and inconclusive tests are in the XML total but were never executed,
                    # so the expected executed count excludes them.
                    $xmlTotal = [int]$testInfo["total"]
                    $xmlSkipped = if ($null -ne $testInfo["skipped"]) { [int]$testInfo["skipped"] } else { 0 }
                    $xmlInconclusive = if ($null -ne $testInfo["inconclusive"]) { [int]$testInfo["inconclusive"] } else { 0 }
                    $expectedExecuted = $xmlTotal - $xmlSkipped - $xmlInconclusive
                    if ($executed -ne $expectedExecuted) { $rf.Add("RUNNER STATUS INCONSISTENT: runner executed $executed test(s) but the results XML reports $xmlTotal total ($xmlSkipped skipped, $xmlInconclusive inconclusive; expected $expectedExecuted executed)") }
                }
            }
            $runnerInfo["findings"] = [string[]]$rf.ToArray()
            foreach ($f in $rf) { $findings.Add($f) }
        }
    }

    # ---- test log ----
    $testLogInfo = [ordered]@{ supplied = ($TestLog -ne ""); path = $null; exists = $false; sizeBytes = $null; sha256 = $null; lineCount = $null; errorCsCount = $null }
    if ($TestLog -ne "") {
        $tlPath = Resolve-EvidencePath -Path $TestLog -Root $root
        $testLogInfo["path"] = $tlPath
        $tlFacts = Get-FileFacts -Path $tlPath
        $testLogInfo["exists"] = $tlFacts.exists
        if (-not $tlFacts.exists) {
            $findings.Add("MISSING test log: $tlPath")
        }
        else {
            $testLogInfo["sizeBytes"] = $tlFacts.sizeBytes
            $testLogInfo["sha256"] = $tlFacts.sha256
            # Streamed: real Unity test logs are ~150 MB / ~800k lines.
            $lines = 0
            $errorCs = 0
            $errorCsRegex = New-Object System.Text.RegularExpressions.Regex('error CS\d*', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
            $reader = New-Object System.IO.StreamReader($tlPath)
            try {
                while ($null -ne ($ln = $reader.ReadLine())) {
                    $lines++
                    if ($ln.IndexOf("error CS", [System.StringComparison]::OrdinalIgnoreCase) -ge 0) { $errorCs += $errorCsRegex.Matches($ln).Count }
                }
            }
            finally { $reader.Dispose() }
            $testLogInfo["lineCount"] = $lines
            $testLogInfo["errorCsCount"] = $errorCs
            if ($errorCs -gt 0) { $findings.Add("COMPILER ERRORS in test log: $errorCs 'error CS' occurrence(s) in $tlPath") }
        }
    }

    # ---- runtime captures ----
    $knownStale = @()
    $staleListInfo = [ordered]@{ supplied = ($KnownStaleHashesFile -ne ""); path = $null; exists = $false; hashCount = $null }
    if ($KnownStaleHashesFile -ne "") {
        $slPath = Resolve-EvidencePath -Path $KnownStaleHashesFile -Root $root
        $staleListInfo["path"] = $slPath
        if (-not (Test-Path -LiteralPath $slPath -PathType Leaf)) {
            $findings.Add("MISSING known-stale hash list: $slPath")
        }
        else {
            $staleListInfo["exists"] = $true
            $knownStale = @(Get-Content -LiteralPath $slPath | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ -match '^[0-9a-f]{64}$' })
            $staleListInfo["hashCount"] = $knownStale.Count
        }
    }

    $captureItems = New-Object System.Collections.Generic.List[object]
    $captureDirInfo = New-Object System.Collections.Generic.List[object]
    $otherJson = New-Object System.Collections.Generic.List[string]
    $sidecarHolders = New-Object System.Collections.Generic.List[object]
    $hashesByName = @{}
    if ($captureDirsFull.Count -eq 0 -and $RequireCaptures) {
        $findings.Add("MISSING captures: -RequireCaptures set but no -CaptureDir supplied")
    }
    foreach ($dir in $captureDirsFull) {
        $exists = Test-Path -LiteralPath $dir -PathType Container
        $pngs = @()
        $jsons = @()
        if ($exists) {
            $pngs = @(Get-ChildItem -LiteralPath $dir -File -Filter "*.png" | Sort-Object Name)
            $jsons = @(Get-ChildItem -LiteralPath $dir -File -Filter "*.json" | Sort-Object Name)
        }
        $captureDirInfo.Add([ordered]@{ path = $dir; exists = $exists; pngCount = $pngs.Count; jsonCount = $jsons.Count })
        if (-not $exists) { $findings.Add("MISSING capture directory: $dir"); continue }

        # JSON without a matching PNG: a capture sidecar is an orphan (finding); anything else is listed only.
        foreach ($j in $jsons) {
            if (Test-Path -LiteralPath (Join-Path $j.DirectoryName ($j.BaseName + ".png")) -PathType Leaf) { continue }
            $parsed = $null
            try { $parsed = Get-Content -LiteralPath $j.FullName -Raw | ConvertFrom-Json } catch { $parsed = $null }
            if (Test-LooksLikeCaptureSidecar -Json $parsed) { $findings.Add("ORPHAN SIDECAR: $($j.Name) in $dir has no matching PNG") }
            else { $otherJson.Add($j.FullName) }
        }
        if ($pngs.Count -eq 0) { $findings.Add("MISSING captures: no PNG files in $dir"); continue }

        foreach ($png in $pngs) {
            $sidecarPath = Join-Path $png.DirectoryName ($png.BaseName + ".json")
            $sidecar = $null
            $item = [ordered]@{}
            $item["pngPath"] = $png.FullName
            $item["sizeBytes"] = $png.Length
            $item["pngSha256"] = (Get-Sha256Hex -Path $png.FullName)
            $item["width"] = $null
            $item["height"] = $null
            $item["dimensionsOk"] = $false
            $item["sidecarPath"] = $null
            $item["sidecarSha256"] = $null
            $item["label"] = $null
            $item["capturedUtc"] = $null
            $item["sourceHead"] = $null
            $item["runtimeHash"] = $null
            $item["sidecarPngSha256"] = $null
            $item["provenanceOk"] = $false
            $item["stale"] = $false
            $hashesByName[$png.FullName] = $item["pngSha256"]
            if ($knownStale -contains $item["pngSha256"]) { $item["stale"] = $true }

            try {
                $dims = Get-PngDimensions -Path $png.FullName
                $item["width"] = $dims.Width
                $item["height"] = $dims.Height
                $item["dimensionsOk"] = ($dims.Width -eq $ExpectedWidth -and $dims.Height -eq $ExpectedHeight)
                if (-not $item["dimensionsOk"]) { $findings.Add("WRONG DIMENSIONS in $($png.Name): expected ${ExpectedWidth}x${ExpectedHeight}, got $($dims.Width)x$($dims.Height)") }
            }
            catch { $findings.Add("INVALID PNG $($png.Name): $($_.Exception.Message)") }

            if (-not (Test-Path -LiteralPath $sidecarPath -PathType Leaf)) {
                $findings.Add("MISSING SIDECAR for $($png.Name)")
            }
            else {
                $item["sidecarPath"] = $sidecarPath
                $item["sidecarSha256"] = Get-Sha256Hex -Path $sidecarPath
                try { $sidecar = Get-Content -LiteralPath $sidecarPath -Raw | ConvertFrom-Json }
                catch { $findings.Add("MALFORMED SIDECAR JSON: $sidecarPath ($($_.Exception.Message))") }
            }
            if ($null -ne $sidecar) {
                $item["label"] = Get-SidecarValue -Sidecar $sidecar -Name "label"
                $item["capturedUtc"] = Get-SidecarValue -Sidecar $sidecar -Name "capturedUtc"
                $item["sourceHead"] = Get-SidecarValue -Sidecar $sidecar -Name "sourceHead"
                $item["runtimeHash"] = Get-SidecarValue -Sidecar $sidecar -Name "runtimeHash"
                $item["sidecarPngSha256"] = Get-SidecarValue -Sidecar $sidecar -Name "pngSha256"
                $sidecarHolders.Add([pscustomobject]@{ Sidecar = $sidecar })
                $provOk = $true
                if (-not $item["sourceHead"] -or -not $item["runtimeHash"]) {
                    $findings.Add("MISSING PROVENANCE in $($png.Name): sidecar lacks sourceHead and/or runtimeHash"); $provOk = $false
                }
                else {
                    if ($git["head"] -and $item["sourceHead"].ToLowerInvariant() -ne $git["head"]) {
                        $findings.Add("WRONG HEAD in capture $($png.Name): sidecar $($item['sourceHead']), candidate $($git['head'])"); $provOk = $false
                    }
                    if ($dllFacts.sha256 -and $item["runtimeHash"].ToLowerInvariant() -ne $dllFacts.sha256) {
                        $findings.Add("WRONG RUNTIME HASH in capture $($png.Name): sidecar $($item['runtimeHash']), candidate $($dllFacts.sha256)"); $provOk = $false
                    }
                }
                if (-not $item["sidecarPngSha256"]) {
                    $findings.Add("MISSING pngSha256 in sidecar for $($png.Name)"); $provOk = $false
                }
                elseif ($item["sidecarPngSha256"].ToLowerInvariant() -ne $item["pngSha256"]) {
                    $findings.Add("SIDECAR HASH MISMATCH in $($png.Name): sidecar $($item['sidecarPngSha256']), file $($item['pngSha256'])"); $provOk = $false
                }
                if (-not $item["capturedUtc"]) {
                    $findings.Add("MISSING capturedUtc in sidecar for $($png.Name): capture freshness cannot be proven"); $provOk = $false
                }
                else {
                    $captured = ConvertTo-UtcDate -Text $item["capturedUtc"]
                    if ($null -eq $captured) {
                        $findings.Add("INVALID capturedUtc in sidecar for $($png.Name): $($item['capturedUtc'])"); $provOk = $false
                    }
                    elseif ($null -ne $dllWriteUtc -and $captured -lt $dllWriteUtc) {
                        $item["stale"] = $true
                        $findings.Add("STALE CAPTURE in $($png.Name): captured $($captured.ToString('o')), before the candidate Runtime.dll was written $($dllWriteUtc.ToString('o'))"); $provOk = $false
                    }
                }
                $item["provenanceOk"] = $provOk
            }
            $captureItems.Add($item)
        }
    }
    # The lib returns its List with a leading comma; wrapping the call in @() would nest that List as
    # ONE element (an empty List then stringifies to an empty "finding"). Iterate it directly.
    $duplicateList = Find-DuplicatePixelHashes -HashesByName $hashesByName -KnownStaleHashes $knownStale
    foreach ($f in $duplicateList) { $findings.Add([string]$f) }
    $missingStates = @()
    if ($RequiredStates.Count -gt 0) {
        # .ToArray(), not @($list): Windows PowerShell 5.1 throws "Argument types do not match" when
        # @() wraps a Generic.List in these contexts.
        $missingList = Find-MissingRequiredScreens -RequiredScreens $RequiredStates -Captures $sidecarHolders.ToArray()
        $missingStates = @(foreach ($m in $missingList) { [string]$m })
        foreach ($m in $missingStates) { $findings.Add("MISSING REQUIRED STATE: $m (no capture sidecar label matches)") }
    }

    # ---- evidence status: INVALID / PARTIAL / COMPLETE ----
    $gaps = New-Object System.Collections.Generic.List[string]
    if ($ExpectedHead -eq "") { $gaps.Add("candidate commit not pinned: -ExpectedHead not supplied") }
    if ($ExpectedTag -eq "") { $gaps.Add("no frozen tag verified: -ExpectedTag not supplied") }
    if ($TestLog -eq "") { $gaps.Add("no test log recorded: -TestLog not supplied") }
    if ($captureItems.Count -eq 0) { $gaps.Add("no runtime captures in the package") }
    if ($RequiredStates.Count -eq 0) { $gaps.Add("required runtime states not declared: -RequiredStates not supplied") }
    $evidenceStatus = if ($findings.Count -gt 0) { "INVALID" } elseif ($gaps.Count -gt 0) { "PARTIAL" } else { "COMPLETE" }
    $exitCode = switch ($evidenceStatus) { "COMPLETE" { 0 } "INVALID" { 1 } default { 3 } }

    # ---- manifest (Generic.Lists materialised as arrays first; see the .ToArray() note above) ----
    $now = (Get-Date).ToUniversalTime()
    $capturesBlock = [ordered]@{}
    $capturesBlock["required"] = [bool]$RequireCaptures
    $capturesBlock["expectedWidth"] = $ExpectedWidth
    $capturesBlock["expectedHeight"] = $ExpectedHeight
    $capturesBlock["knownStaleHashes"] = $staleListInfo
    $capturesBlock["directories"] = $captureDirInfo.ToArray()
    $capturesBlock["items"] = $captureItems.ToArray()
    $capturesBlock["otherJsonFiles"] = $otherJson.ToArray()
    $capturesBlock["requiredStates"] = [string[]]$RequiredStates
    $capturesBlock["missingRequiredStates"] = [string[]]$missingStates
    $manifest = [ordered]@{}
    $manifest["schemaVersion"] = $SchemaVersion
    $manifest["tool"] = $ToolName
    $manifest["generatedUtc"] = $now.ToString("o")
    $manifest["label"] = $(if ($Label -ne "") { $Label } else { $null })
    $manifest["candidateRoot"] = $root
    $manifest["evidenceStatus"] = $evidenceStatus
    $manifest["evidenceComplete"] = ($evidenceStatus -eq "COMPLETE")
    $manifest["exitCode"] = $exitCode
    $manifest["findings"] = $findings.ToArray()
    $manifest["acceptanceGaps"] = $gaps.ToArray()
    $manifest["git"] = $git
    $manifest["player"] = $player
    $manifest["buildLog"] = $buildLogInfo
    $manifest["testResults"] = $testInfo
    $manifest["testLog"] = $testLogInfo
    $manifest["runnerStatus"] = $runnerInfo
    $manifest["captures"] = $capturesBlock
    $json = $manifest | ConvertTo-Json -Depth 10
}
catch {
    Write-ToolError "could not collect evidence: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber): $($_.InvocationInfo.Line.Trim()))"
    exit 2
}

try {
    if (-not (Test-Path -LiteralPath $outFull -PathType Container)) { New-Item -ItemType Directory -Force -Path $outFull | Out-Null }
    $slugSource = if ($Label -ne "") { $Label } elseif ($git["head"]) { $git["head"].Substring(0, 8) } else { "nohead" }
    $slug = $slugSource -replace '[^A-Za-z0-9._-]', '_'
    $stamp = $now.ToString("yyyyMMdd'T'HHmmssfff'Z'")
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $bytes = $utf8NoBom.GetBytes($json)
    $manifestPath = $null
    for ($n = 0; $n -lt 20 -and $null -eq $manifestPath; $n++) {
        $suffix = if ($n -eq 0) { "" } else { "_$n" }
        $candidatePath = Join-Path $outFull "release_manifest_${slug}_${stamp}${suffix}.json"
        try {
            $fs = New-Object System.IO.FileStream($candidatePath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
            try { $fs.Write($bytes, 0, $bytes.Length) } finally { $fs.Dispose() }
            $manifestPath = $candidatePath
        }
        catch [System.IO.IOException] {
            if (-not (Test-Path -LiteralPath $candidatePath)) { throw }
        }
    }
    if ($null -eq $manifestPath) { throw "could not create a unique manifest file in $outFull" }
}
catch {
    Write-ToolError "could not write manifest: $($_.Exception.Message)"
    exit 2
}

Write-Host "MANIFEST: $manifestPath"
switch ($evidenceStatus) {
    "COMPLETE" { Write-Host "EVIDENCE: COMPLETE (acceptance evidence)" }
    "PARTIAL" {
        Write-Host "EVIDENCE: PARTIAL ($($gaps.Count) acceptance gap(s)) - valid, but not complete acceptance evidence"
        foreach ($g in $gaps) { Write-Host "  gap: $g" }
    }
    default {
        Write-Host "EVIDENCE: INVALID ($($findings.Count) finding(s))"
        foreach ($f in $findings) { Write-Host "  - $f" }
        foreach ($g in $gaps) { Write-Host "  gap: $g" }
    }
}
exit $exitCode
