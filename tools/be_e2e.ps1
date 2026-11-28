param([string]$BaseUrl = 'http://localhost:58080', [string]$ServiceKey = $env:REALM_SERVICE_KEY, [string]$AccountId = 'e2e-account')
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ServiceKey)) { throw 'Set REALM_SERVICE_KEY to a local test key.' }
$headers = @{ 'X-Service-Key' = $ServiceKey; 'X-Account-Id' = $AccountId }
$jsonHeaders = $headers.Clone()
$jsonHeaders['Content-Type'] = 'application/json'
function Check([string]$Name, [scriptblock]$Action) {
    try { & $Action; Write-Host "PASS $Name" } catch { Write-Host "FAIL $Name - $($_.Exception.Message)"; $script:failed = $true }
}
Check 'service health' { $h = Invoke-RestMethod "$BaseUrl/health"; if ($h.status -ne 'alive') { throw 'health not alive' } }
Check 'database readiness' { $r = Invoke-WebRequest "$BaseUrl/ready"; if ($r.StatusCode -ne 200) { throw 'not ready' } }
Check 'world map load' { $r = Invoke-RestMethod "$BaseUrl/v1/worldmap/state" -Method Post -Headers $headers -ContentType 'application/json' -Body '{}'; if ($null -eq $r) { throw 'empty state' } }
Check 'Play purchase verification boundary' { $r = Invoke-RestMethod "$BaseUrl/v1/iap/redeem" -Method Post -Headers $headers -ContentType 'application/json' -Body '{"receiptToken":"e2e-fake-token","productId":"gems_150","requestId":"e2e-iap"}'; if ([string]::IsNullOrWhiteSpace($r.code)) { throw 'missing IAP result code' }; Write-Host "  IAP code=$($r.code) (Success requires owner Play secret)" }
Check 'refund notice boundary' { $r = Invoke-RestMethod "$BaseUrl/v1/iap/refund" -Method Post -Headers $headers -ContentType 'application/json' -Body '{"receiptId":"e2e-receipt"}'; if ([string]::IsNullOrWhiteSpace($r.code)) { throw 'missing refund result code' } }
Check 'moderation report' { $r = Invoke-RestMethod "$BaseUrl/v1/safety/report" -Method Post -Headers $headers -ContentType 'application/json' -Body '{"reportedAccountId":"e2e-target","reason":"Spam","requestId":"e2e-report"}'; if ($null -eq $r.code) { throw 'missing report result' } }
Check 'account deletion request' { $r = Invoke-RestMethod "$BaseUrl/v1/account/delete/request" -Method Post -Headers $headers -ContentType 'application/json' -Body '{"requestId":"e2e-delete"}'; if ([string]::IsNullOrWhiteSpace($r.state)) { throw 'missing deletion state' } }
Check 'account data export' { $r = Invoke-RestMethod "$BaseUrl/v1/account/export/data" -Method Post -Headers $headers -ContentType 'application/json' -Body '{"requestId":"e2e-export"}'; if ($null -eq $r) { throw 'empty export' }; if ($r.accountId -and $r.accountId -ne $AccountId) { throw 'export crossed account scope' } }
Write-Host 'SKIP account create: no Realm account-create endpoint exists; account identity is supplied by X-Account-Id.'
Write-Host 'SKIP Cloud Save step: Cloud Save deletion is an owner-provisioned service-account operation, not a Realm HTTP route.'
Write-Host 'CC10 Guild handlers: GetCallerGuildIdentity and GetGuildHallManagement are registered but fail closed until the membership authority is configured.'
if ($failed) { exit 1 }; Write-Host 'E2E PASS'
