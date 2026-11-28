# CC12 cleanup inventory — 2026-10-15

**Worktree:** `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`  
**Branch:** `ms/beta-metagame-surfaces-2026-09-29`  
**HEAD at inventory:** `56733ec91b802ae2f110712858854c09667e9497`  
**Unity ownership:** no `Unity.exe` or `PackageManager.exe` found. `UnityCrashHandler64` PID **31040** is active from the protected `Builds\Windows64Demo` player, so all filesystem archival steps touching the integration checkout are deferred.

## Safety decision

No archive move, `.gitignore` edit, metadata commit, or artifact-tail operation was performed in this pass. The crash handler is treated as an active owner of the build and the owner explicitly said `Builds\Windows64Demo` is being tested. The primary checkout was read-only inspected only.

## MOD/demo inventory

| Category | Evidence | Classification |
|---|---|---|
| Compile defines and release switches | `Assets/Scripts/Metagame/ReleaseFlags.cs`, `TelemetrySwitch.cs`, `DemoData/*`, `MOD_DEMO_DATA` references across scripts/tests | KEEP / source; not archiveable |
| Demo gateways and demo presenters | `Assets/Scripts/Metagame/DemoData/*`, `Assets/Scripts/Frontier/Demo*`, `DemoHomeBannerSource.cs`, `EmpireDemoBuildings.cs` | KEEP / authored source; not archiveable |
| Demo/acceptance documents | `handover/DEMO_COVERAGE_2026-10-08.md`, `CC12_DEMO_DATA_SEAMS_2026-10-07.md`, related handoffs | KEEP / evidence and authority docs |
| MOD/demo build | `Builds/Windows64Demo` | KEEP / owner testing; explicitly protected |
| Other suffixed builds | Other `Builds/*Demo*`, `*_prebuild`, `*_preexisting` if present | ARCHIVE candidate only after PID 31040 exits and per-folder reference check |
| Scratch names | `tools/scratch_settings_reduced_motion/`, `wh_hang_profile_trace.txt`, `last_test_*` | ARCHIVE candidate; untracked/temporary, but deferred while active owner exists |
| MOD/demo references in docs | `docs/NAV_BLUEPRINT_V4_2026-10-14.md`, locked register, handover ledgers | KEEP; authority/evidence |

The broad scan found MOD/demo naming in source, docs, handoffs, tests and build tooling. Naming alone is not proof of disposable output; source and authority files are protected.

## Untracked groups

| Group | Inventory result | Disposition |
|---|---|---|
| Untracked `.meta` files for committed assets/scripts/tests | 10 paths, including `card_face_crops.json.meta`, `CircuitTrialBank.cs.meta`, `EmpireFreeSlotLine.cs.meta`, `CardFaceArt.cs.meta`, and related tests | OWNER/author WIP; preserve |
| `last_test_*` result dumps | 144 untracked entries reported by the checkout; includes named test result text files and evolution/FR result dumps | ARCHIVE candidate after lock/owner check; do not delete |
| `wh_hang_profile_trace.txt` | root untracked diagnostic | ARCHIVE candidate after lock/owner check |
| `tools/scratch_settings_reduced_motion/` | root scratch directory | ARCHIVE candidate after lock/owner check |
| Modified tracked `.meta` files | **166** | Verification/commit deferred until active owner exits; do not blanket-stage |
| Other tracked source/assets/WIP | Existing dirty paths, including protected UI/Empire/Spell assets | KEEP; never archive under this task |

## Artifacts

Five largest artifact subfolders by measured file bytes:

| Folder | Bytes | Approx. MB | Planned rule |
|---|---:|---:|---|
| `artifacts/captures_8dba3f7a` | 181,229,351 | 172.88 | archive only if older than two newest and inactive |
| `artifacts/captures_1a3bc2b4` | 175,808,234 | 167.66 | archive only if older than two newest and inactive |
| `artifacts/fr66b_chunk_03_batch` | 116,496,396 | 111.10 | preserve until per-file classification |
| `artifacts/fr66b_chunk_02_batch` | 102,657,366 | 97.88 | preserve until per-file classification |
| `artifacts/fr67c_focus_batch` | 78,340,247 | 74.69 | preserve until per-file classification |

No directly contained `artifacts/*.log` over 50 MB was returned by the inventory command. Capture directories were enumerated but not moved because PID 31040 remains active and newest-two status must be evaluated immediately before moving.

## Metadata rule

There are 166 modified `.meta` paths. Each must be checked individually with `git diff`: only texture import-setting changes (`textureCompression`, `overridden`, `crunched`, platform overrides) may be included. Any `guid`, `spriteMode`, pivot, border, or sprite-sheet change is excluded and listed for owner review. This pass did not stage or commit any metadata.

## Protected original checkout

`C:\Users\zihan\Downloads\MyriadOfDragonsUnity` was not modified. Read-only snapshot:

- branch: `cr/battle-result-art-binding`
- modified tracked count: 50 (status-summary count at inventory time)
- deleted tracked count: 173
- untracked count: 144
- comparison/recommendation: requires a separate `git cherry`/path comparison against integration; no cleanup action is authorized here.

## Backup branches

| Branch | Tip | Commit date |
|---|---|---|
| `backup/codex-5037-before-sync-2` | `946dcc43` | 2026-10-14 20:35:08 +08:00 |
| `backup/codex-5037-before-sync-2026-10-14` | `7d475ce7` | 2026-10-14 19:43:55 +08:00 |
| `backup/codex-5037-before-sync-2026-10-15` | `94368b0b` | 2026-10-15 00:31:22 +08:00 |
| `backup/codex-5037-before-sync-2026-10-15b` | `d9a585b7` | 2026-10-15 01:35:22 +08:00 |

No backup branch was changed.

## Deferred actions and owner decisions

After PID 31040 exits and remains absent, the explicitly permitted actions can be rechecked: archive qualifying large logs/captures, archive root scratch dumps, add the requested ignore patterns, and verify/commit only safe metadata. The archive destination is `C:\Users\zihan\Archive\MOD_cleanup_2026-10-15\`, preserving relative paths. No item is safe to move while active ownership of the tested Windows64Demo environment cannot be ruled out.
