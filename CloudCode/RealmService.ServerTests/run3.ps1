$ErrorActionPreference = 'Continue'
$env:DOTNET_ROLL_FORWARD = 'Major'
$project = Join-Path $PSScriptRoot 'RealmService.ServerTests.csproj'
$results = Join-Path $PSScriptRoot 'run3_results.txt'
Remove-Item -LiteralPath $results -Force -ErrorAction SilentlyContinue

# Remove only stale test runners. Never touch a process younger than ten minutes.
$cutoff = (Get-Date).AddMinutes(-10)
Get-CimInstance Win32_Process -Filter "Name = 'testhost.exe' OR Name = 'dotnet.exe'" -ErrorAction SilentlyContinue |
    Where-Object {
        $started = $_.CreationDate
        $startTime = $null
        if ($started -is [datetime]) { $startTime = $started }
        elseif ($started) { try { $startTime = [Management.ManagementDateTimeConverter]::ToDateTime([string]$started) } catch { $startTime = $null } }
        $startTime -and ($startTime -lt $cutoff) -and
        ($_.Name -eq 'testhost.exe' -or $_.CommandLine -match '(?i)dotnet(\.exe)?\s+test\b')
    } |
    ForEach-Object {
        Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
    }

$allPassed = $true
for ($run = 1; $run -le 3; $run++) {
    $outputPath = Join-Path $PSScriptRoot ("run3_run_{0}.log" -f $run)
    $errorPath = Join-Path $PSScriptRoot ("run3_run_{0}.err" -f $run)
    Remove-Item -LiteralPath $outputPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $errorPath -Force -ErrorAction SilentlyContinue
    $process = Start-Process -FilePath 'dotnet' -ArgumentList @('test', $project, '--no-restore', '--logger', 'console;verbosity=minimal') -WorkingDirectory $PSScriptRoot -RedirectStandardOutput $outputPath -RedirectStandardError $errorPath -PassThru -Wait
    $output = ((Get-Content -LiteralPath $outputPath -Raw -ErrorAction SilentlyContinue) + (Get-Content -LiteralPath $errorPath -Raw -ErrorAction SilentlyContinue))
    $summary = [regex]::Matches($output, '(?m)^(Passed!|Failed!).*$') | Select-Object -Last 1
    if ($null -eq $summary) {
        Add-Content -LiteralPath $results -Value "run ${run}: RETRY"
        dotnet build-server shutdown | Out-Null
        $retryPath = Join-Path $PSScriptRoot ("run3_run_{0}_retry.log" -f $run)
        $retryErrorPath = Join-Path $PSScriptRoot ("run3_run_{0}_retry.err" -f $run)
        Remove-Item -LiteralPath $retryPath -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $retryErrorPath -Force -ErrorAction SilentlyContinue
        $retryProcess = Start-Process -FilePath 'dotnet' -ArgumentList @('test', $project, '--no-restore', '--logger', 'console;verbosity=minimal') -WorkingDirectory $PSScriptRoot -RedirectStandardOutput $retryPath -RedirectStandardError $retryErrorPath -PassThru -Wait
        $retryOutput = ((Get-Content -LiteralPath $retryPath -Raw -ErrorAction SilentlyContinue) + (Get-Content -LiteralPath $retryErrorPath -Raw -ErrorAction SilentlyContinue))
        $summary = [regex]::Matches($retryOutput, '(?m)^(Passed!|Failed!).*$') | Select-Object -Last 1
        if ($null -eq $summary) {
            $line = "run ${run}: NO SUMMARY (exit $($retryProcess.ExitCode))"
            $allPassed = $false
        } else {
            $line = "run ${run}: $($summary.Value.Trim())"
            if ($summary.Value -notmatch 'Failed:\s+0') { $allPassed = $false }
        }
    } else {
        $line = "run ${run}: $($summary.Value.Trim())"
        if ($summary.Value -notmatch 'Failed:\s+0') { $allPassed = $false }
    }
    Add-Content -LiteralPath $results -Value $line
    dotnet build-server shutdown | Out-Null
}
if (-not $allPassed) { exit 1 }
exit 0
