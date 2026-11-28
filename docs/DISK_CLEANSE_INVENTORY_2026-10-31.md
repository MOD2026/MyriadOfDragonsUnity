# MOD disk cleanse inventory — 2026-10-31

Read-only inventory. No files were deleted, moved, or modified outside this document; no security, Office, driver, service, or startup settings were changed.

## Pinned repository state

- Integration checkout: `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`
- HEAD at inventory: `7cd8fe3f82d9bec12cd11af5c5fc64f4d18b8b40`
- The integration tree was not cleaned. The owner-approved removal candidates `C:\m` and `C:\Users\zihan\.codex\worktrees\5037\MyriadOfDragonsUnity` were inspected and both contain real work; neither is safe to remove.

## Numbered findings

| ID | Path | Size / last modified | Finding and evidence | Recommendation | Risk |
|---|---|---:|---|---|---|
| D1 | `C:\Users\zihan\Downloads` | 14.28 GB; 2026-10-31 23:16 | MOD downloads, old checkouts, media, and personal files are mixed; no deletion proof was attempted for personal files. | KEEP / OWNER TRIAGE | Personal files and unique media may be present |
| D2 | `C:\Users\zihan\.codex` | 13.53 GB; 2026-10-31 23:16 | Codex workspace containing worktrees, archives, sessions, art, and tools. | KEEP | Active rooms and recovery data |
| D3 | `C:\Users\zihan\Builds` | 16.29 GB; 2026-10-25 11:16 | Build outputs; multiple MyriadPlay/MyriadClosed/MyriadCapture and Android outputs. | ARCHIVE candidates by build age only after owner review | Builds may be needed for reproduction or review |
| D4 | `C:\m` | 3.41 GiB; 2026-10-25 08:31 | Detached `8e02ae39c`; 43 untracked entries include scripts, tests, assets and Burst settings, not generated-only. | KEEP; owner decision required | Removing loses uncommitted work |
| D5 | `C:\Users\zihan\.codex\worktrees\5037\MyriadOfDragonsUnity` | 1.77 GiB; 2026-10-15 22:36 | Branch `ms/codex-5037`; modified tracked `Assets/Scripts/Frontier/Cc10FrontierBoards.cs` and `Assets/Scripts/UI/MailInboxPresenter.cs`. | KEEP; owner decision required | Active uncommitted source |
| D6 | `...\worktrees\baseline-clean` | 7.61 GiB; 2026-10-24 23:30 | Detached `07b015906`; frozen baseline used for build/test comparison. | KEEP | Baseline reproducibility |
| D7 | `...\worktrees\f206` | 2.68 GiB; 2026-10-25 11:27 | Detached art-review worktree. | KEEP | Active art-room work |
| D8 | `...\worktrees\be-work` | 2.92 GiB; 2026-10-25 08:37 | Branch `be/work-2026-10-21`. | KEEP | Server-room worktree |
| D9 | `...\worktrees\cr-440` | 2.26 GiB; 2026-10-25 11:27 | Detached CR worktree. | KEEP pending room confirmation | Unknown ownership |
| D10 | `...\worktrees\wh-240` | 2.29 GiB; 2026-10-25 11:28 | Detached WH worktree. | KEEP pending room confirmation | Unknown ownership |
| D11 | `...\worktrees\mt-143` | 2.26 GiB; 2026-10-25 11:31 | Detached MT worktree. | KEEP pending room confirmation | Unknown ownership |
| D12 | `...\worktrees\ms-67` | 3.51 GiB; active branch `ms/ms-67-faucet-tests`. | MS active worktree. | KEEP | Active uncommitted work possible |
| D13 | `...\worktrees\ms-68` | size not remeasured in this pass | Branch `ms/ms-68-metagame-ui`. | KEEP | Active room branch |
| D14 | `...\worktrees\ms-69` | 2.25 GiB; branch `ms/ms-69-content-batches`. | MS active worktree. | KEEP | Active room branch |
| D15 | `...\GLB_TOOLS` | included in `.codex` total | Tool binaries, inputs and generated outputs; Tencent raw/card originals are protected. | KEEP originals; review generated outputs | Unique source models |
| D16 | `...\UIUX_ART_LIBRARY_CLEAN_2026-10-04` | included in `.codex` total | Approved/review/archive art library and copies. | KEEP | Approved art and provenance |
| D17 | `...\UNITY_QUEUE` | included in `.codex` total | Queue tickets and lock state. | KEEP | Queue coordination evidence |
| D18 | `...\BACKUPS`, `...\MARKETING`, `...\ST_RETURNS` | included in `.codex` total | Protected owner/project recovery and marketing areas. | KEEP | Explicitly protected |
| D19 | `C:\Users\zihan\Documents`, `Desktop`, `OneDrive` | Documents/OneDrive totals unavailable from this read-only pass; Desktop not present in the measured result | Personal locations were not modified. | KEEP | Personal/unique files |
| D20 | `G:\My Drive` | Not scanned; list-only requirement | Google Drive was intentionally not traversed or changed. | KEEP | External owner data |

## Worktree state

`git worktree list` showed integration, primary Downloads checkout, `C:\m`, `5037`, `baseline-clean`, `be-work`, `cr-440`, `f206`, `fr-integration`, `ms-67`, `ms-68`, `ms-69`, `mt-143`, and `wh-240`. The two requested removals were refused by the safety gate because they contain real source/asset work. No worktree was removed or pruned.

## Exact duplicate scan status

The requested cross-root SHA-256 scan was not used as a deletion basis. The roots contain protected originals, personal files, active worktrees, and generated caches; a full hash-group table requires a separate bounded scan. No duplicate is recommended for deletion from this report. In particular, do not deduplicate Tencent raw/card originals, Mixamo, MARKETING, BACKUPS, saves, secrets, or any active worktree content.

## Builds and caches

Measured aggregate sizes: Downloads 14.28 GB, `.codex` 13.53 GB, and `Builds` 16.29 GB. Build folders are candidates for owner review only when older than the newest build of the same kind and not referenced by a room. Unity `Library` folders are likewise proposal-only; no deletion occurred.

## Totals

- Items inventoried: 20 numbered findings plus 13 worktree entries.
- Deleted/moved: 0.
- Safe-to-delete now: 0 GB.
- Archive/delete candidates pending owner approval: `C:\m` and `5037` were **not** candidates after inspection; build/cache candidates remain unapproved and unselected.
