<#
Realm world-map capacity harness (local, non-production only).

Runs tools/RealmLoadTest (a .NET load generator) against a RealmService + PostgreSQL you already started.
The previous PowerShell implementation (ForEach-Object -Parallel, a new HttpClient and TCP connection per request) needed
PowerShell 7 and could not be run on Windows PowerShell 5.1; this wrapper works on both and keeps the same parameters.

  $env:REALM_SERVICE_KEY = '<the key the service was started with>'
  $env:REALM_LOAD_PG_CONN = 'Host=localhost;Port=5432;Database=realm_load;Username=...;Password=...'   # optional: enables -Seed and the DB connection line
  ./tools/realm_load_test.ps1 -BaseUrl http://127.0.0.1:5087 -Players 1000 -DurationSeconds 60 -Seed

-ClientMode shared (default) | per-worker | per-request (legacy behaviour: one TCP connection per request)
-Seed   gives every load-player a base, a legal march target and a Delivered cargo so march/claim do real work.
        Start the service with REALM_TEST_AVATAR_LEVEL=30 REALM_TEST_BARRACKS_LEVEL=30 REALM_TEST_VIP_TIER=3 so the seeded accounts are eligible.
-Scenarios A,B,C   (C = 100 concurrent relocations to one seeded cell + 100 concurrent claims of one seeded Delivered reward; needs REALM_LOAD_PG_CONN, exits 1 on FAIL)
-Calls chunks,overview,march   limit Scenario A to one call type
#>
param(
    [string]$BaseUrl = $(if ($env:REALM_LOAD_BASE_URL) { $env:REALM_LOAD_BASE_URL } else { 'http://127.0.0.1:5087' }),
    [int]$Players = 1000,
    [int]$DurationSeconds = 60,
    [ValidateSet('shared', 'per-worker', 'per-request')][string]$ClientMode = 'shared',
    [string]$PgConn = $env:REALM_LOAD_PG_CONN,
    [switch]$Seed,
    [string]$Scenarios = 'A,B,C',
    [string]$Calls = 'chunks,overview,march',
    [string]$Out = ''
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:REALM_SERVICE_KEY)) { throw 'REALM_SERVICE_KEY is required.' }
$env:DOTNET_ROLL_FORWARD = 'Major'
$project = Join-Path $PSScriptRoot 'RealmLoadTest\RealmLoadTest.csproj'
$build = Join-Path ([IO.Path]::GetTempPath()) 'realm_load_test_build'
dotnet build $project -c Release -o $build --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'RealmLoadTest build failed.' }

$arguments = @('--base-url', $BaseUrl, '--players', $Players, '--duration', $DurationSeconds, '--client-mode', $ClientMode, '--scenarios', $Scenarios, '--calls', $Calls)
if ($PgConn) { $arguments += @('--pg-conn', $PgConn) }
if ($Seed) { $arguments += '--seed' }
if ($Out) { $arguments += @('--out', $Out) }
& dotnet (Join-Path $build 'RealmLoadTest.dll') @arguments
exit $LASTEXITCODE
