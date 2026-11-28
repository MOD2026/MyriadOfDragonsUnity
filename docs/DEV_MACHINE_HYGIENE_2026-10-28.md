# Development-machine hygiene — 2026-10-28

Read-only inventory plus a scoped post-job cleanup proposal. No antivirus, Office, driver, service, startup, or deletion action was performed.

## Pinned state and machine snapshot

- Integration HEAD: `93f949458fc6beb914f3b7d3ce7bf08fb1cb077e`
- Free physical memory at inventory: 6,976,292 KB (~6.65 GiB) of 31,961,912 KB (~30.48 GiB).
- Free virtual memory: 45,377,784 KB.
- No Unity.exe or UnityPackageManager process was present during the snapshot.
- Top memory consumers included VBCSCompiler (PID 16500, ~1.20 GiB), `claude` (PID 12920, ~644 MiB), MsMpEng (PID 27732, ~573 MiB), ChatGPT (PID 5952, ~565 MiB), several msedgewebview2 processes (~420–521 MiB each), Memory Compression (~501 MiB), Grammarly (~466 MiB), PhoneExperienceHost (~456 MiB), Surfshark (~455 MiB), and Discord (~431 MiB).
- The snapshot showed many shell/conhost/node descendants from room tooling; no process was killed.

## Processes and jobs rooms can leave behind

Potential project-owned processes: Unity.exe, Unity Hub, UnityPackageManager, Unity.Licensing.Client, UnityShaderCompiler, bee_backend, il2cpp, UnityLinker, Java/Gradle daemons, MyriadOfDragons.exe capture/autopilot players, and node/python/PowerShell children. Cleanup must match project path or finished-job lineage; process name alone is unsafe.

The queue directory contained `UNITY_QUEUE\tickets` and `unity.lock` during earlier runs. At this snapshot no active Unity process was present. Tickets should be treated as stale only through the wrapper’s existing PID-aware logic.

## Worktree and build inventory

| Path | Measured bytes | Approx. GiB | Last observed file | Owner/use status | Proposal |
|---|---:|---:|---|---|---|
| `C:\m` | 3,659,306,609 | 3.41 | 2026-10-25 | throwaway build worktree; no current room claim observed | ASK OWNER; archive/retire only after confirming no needed build state |
| `C:\m145` | absent | — | — | absent | none |
| `baseline-clean` | 8,168,525,491 | 7.61 | 2026-10-24 | baseline test/build worktree; preserve until baseline work is formally closed | KEEP for now |
| `f206` | 2,874,188,697 | 2.68 | 2026-10-25 | UX-art worktree; active | KEEP |
| `5037` | 1,905,113,628 | 1.77 | 2026-10-15 | old worktree; owner approval required | ASK OWNER |
| `be-work` | 3,133,761,719 | 2.92 | 2026-10-25 | backend worktree; active/uncertain | KEEP until BE confirms |
| `cr-440` | 2,426,382,084 | 2.26 | 2026-10-25 | CR worktree; active/uncertain | KEEP until CR confirms |
| `wh-240` | 2,463,264,084 | 2.29 | 2026-10-25 | WH worktree; active/uncertain | KEEP until WH confirms |
| `mt-143` | 2,426,425,372 | 2.26 | 2026-10-25 | MT worktree; active/uncertain | KEEP until MT confirms |
| `ms-67` | 3,772,729,826 | 3.51 | not available in snapshot output | MS worktree; active | KEEP |
| `ms-69` | 2,416,129,255 | 2.25 | not available in snapshot output | MS worktree; active | KEEP |
| `C:\Users\zihan\Builds` | 16,288,441,494 | 15.17 | not available in snapshot output | build outputs; keep newest/in-use builds | ASK OWNER line by line |

Potential reclaimable space if the owner later approves only the clearly stale candidates `C:\m` and `5037`: approximately 5.18 GiB, excluding any archive copy. No deletion is authorized by this report.

## Temporary/cache locations to review

Review `%TEMP%`, `C:\Users\zihan\AppData\Local\Temp`, Unity package/import caches, Gradle caches, and old folders under `C:\Users\zihan\Builds`. This report does not delete or alter them. Security products and system services were not changed.

## Post-job cleanup implemented

`tools/with_unity_lock.ps1` now runs a post-job cleanup on both normal exit and timeout. It:

1. runs `gradlew.bat --stop` only when the project contains that wrapper;
2. enumerates known Unity/build/player process names;
3. stops only processes whose command line contains the finished job’s project path or whose PID is in the finished child lineage;
4. logs the result to `artifacts/post_job_cleanup.log`.

The wrapper probe completed and wrote the cleanup log. No unrelated process was stopped. ProjectSettings was restored after the build/check side effect and is not part of this hygiene change.

## Owner approval required

Approve or reject each proposed stale worktree/build folder individually. In particular, do not remove `baseline-clean`, `f206`, `be-work`, `cr-440`, `wh-240`, `mt-143`, `ms-67`, or `ms-69` based on size alone.

