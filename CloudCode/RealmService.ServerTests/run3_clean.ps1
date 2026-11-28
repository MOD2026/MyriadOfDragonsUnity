$ErrorActionPreference = 'Continue'
$env:DOTNET_ROLL_FORWARD = 'Major'
$env:REALM_IAP_JOBS_ENABLED = 'false'
$env:DOTNET_ENVIRONMENT = 'Testing'
$root = $PSScriptRoot
$project = Join-Path $root 'RealmService.ServerTests.csproj'
$runId = [Guid]::NewGuid().ToString('N')
$clean = Join-Path $root ("bin\clean_{0}" -f $runId)
$results = Join-Path $root ("run3_clean_results_{0}.txt" -f $runId)
$ownedPid = $null

function Stop-ProcessTree([int] $processId) {
    $children = Get-CimInstance Win32_Process -Filter "ParentProcessId=$processId" -ErrorAction SilentlyContinue
    foreach ($child in $children) { Stop-ProcessTree ([int]$child.ProcessId) }
    Stop-Process -Id $processId -Force -ErrorAction SilentlyContinue
}

Remove-Item -LiteralPath $results -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $clean -Force | Out-Null
dotnet build $project --no-restore --configuration Release --output $clean | Out-File (Join-Path $root 'run3_clean_build.log')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$allPassed = $true
for ($run = 1; $run -le 3; $run++) {
    $folder = Join-Path $root ("bin\run_{0}_{1}" -f $run, $runId)
    $log = Join-Path $root ("run3_clean_run_{0}_{1}.log" -f $run, $runId)
    Copy-Item -LiteralPath $clean -Destination $folder -Recurse
    Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue
    $dll = Join-Path $folder 'RealmService.ServerTests.dll'
    $process = Start-Process dotnet -ArgumentList @('test', $dll, '--no-build', '--logger', 'console;verbosity=minimal') -WorkingDirectory $root -RedirectStandardOutput $log -RedirectStandardError ($log + '.err') -PassThru
    $ownedPid = $process.Id
    Wait-Process -Id $ownedPid
    $output = (Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue) + (Get-Content -LiteralPath ($log + '.err') -Raw -ErrorAction SilentlyContinue)
    $match = [regex]::Matches($output, '(?m)^(Passed!|Failed!).*$') | Select-Object -Last 1
    if ($null -eq $match) {
        Add-Content -LiteralPath $results -Value ("run {0}: NO SUMMARY" -f $run)
        Add-Content -LiteralPath $results -Value ((Get-Content -LiteralPath $log -Tail 20 -ErrorAction SilentlyContinue) -join [Environment]::NewLine)
        $allPassed = $false
    } else {
        $line = "run {0}: {1}" -f $run, $match.Value.Trim()
        Add-Content -LiteralPath $results -Value $line
        Write-Output $line
        if ($match.Value -notmatch 'Failed:\s+0') { $allPassed = $false }
    }
    Stop-ProcessTree $ownedPid
    $ownedPid = $null
}
if (-not $allPassed) { exit 1 }
exit 0
