# CC12 2026-10-15: NON-DESTRUCTIVE archive of huge Codex session files. Run ONLY with Codex fully closed.
# It MOVES (never deletes) the listed session files to an archive folder and writes a manifest so they can be moved back.
# It refuses to run if any Codex process is alive or if a file was written in the last 15 minutes (= a LIVE room).
param(
  [string[]]$Files = @(
    "C:\Users\zihan\.codex\sessions\2026\08\09\rollout-2026-08-09T09-27-26-019fe421-c4a6-78d0-875e-44403462303b.jsonl",
    "C:\Users\zihan\.codex\sessions\2026\09\30\rollout-2026-09-30T00-16-45-01a0edf4-4a77-7652-8b93-159adcfc068d.jsonl"),
  [string]$Archive = "C:\Users\zihan\Archive\codex_sessions_2026-10-15",
  [switch]$WhatIfOnly
)
$procs = Get-Process | Where-Object { $_.Name -like 'codex*' -and $_.Name -ne 'codex-windows-sandbox-service' }
if ($procs) { Write-Host "REFUSED: Codex is still running:"; $procs | Format-Table Id,Name -AutoSize; exit 2 }
New-Item -ItemType Directory -Force $Archive | Out-Null
$manifest = @()
foreach ($f in $Files) {
  if (-not (Test-Path $f)) { Write-Host "skip (missing): $f"; continue }
  $fi = Get-Item $f
  if ((Get-Date) - $fi.LastWriteTime -lt [TimeSpan]::FromMinutes(15)) { Write-Host "REFUSED (written in the last 15 min, live room?): $f"; continue }
  $dest = Join-Path $Archive $fi.Name
  $manifest += [pscustomobject]@{ Original = $f; Archived = $dest; MB = [math]::Round($fi.Length/1MB); Moved = (Get-Date).ToString('s') }
  if ($WhatIfOnly) { Write-Host "WOULD MOVE $f -> $dest ($([math]::Round($fi.Length/1MB)) MB)"; continue }
  Move-Item -LiteralPath $f -Destination $dest
  Write-Host "MOVED $f -> $dest"
}
if (-not $WhatIfOnly) { $manifest | ConvertTo-Json | Set-Content (Join-Path $Archive "MANIFEST.json") -Encoding UTF8 }
Write-Host "Done. To restore: move the file back to its Original path."
