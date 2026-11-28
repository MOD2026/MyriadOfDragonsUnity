# CC13 files-created ledger (disk hygiene)

Owner complaint 2026-11-17: files created during tours/art work piled up and ate disk. This ledger lists every place CC13 writes outside the repo, why, and when it is deleted. Updated every time a new location is used.

| Location | What | Size | Delete when |
|---|---|---|---|
| `C:\Users\zihan\.codex\ROOM_BRIEFS\tourbuild_<hash>\` | Private copy of a Windows build (~2 GB) used for a tour; the screenshots live in its `tour_out`, `cast_out`, `filmstrip`, `creature_shots`, `shots` folders | ~2 GB per build | **Immediately after the frames are captured: delete the game files (exe, Data, D3D12, MonoBleedingEdge, dll), keep the frame folders.** Done 2026-11-17: 50 GB freed, ~1.2 GB of frames kept. |
| `C:\Users\zihan\.codex\ROOM_BRIEFS\bak_af46\` | Empty save-backup folder | 0 | any time |
| `C:\Users\zihan\Downloads\hf_spell_clips\` | The 11 Higgsfield spell clips (5 s, 2560x1440, ~7 MB each) + contact sheets + 3 encoded gate clips (`batch1`, `batch2`, `batch3`, `encoded`) | ~120 MB | Source of the shipped clips; keep until the clips are final, then archive |
| `C:\Users\zihan\AppData\Local\Temp\claude\...\scratchpad\` | Temporary frames, contact sheets, reference crops | small | cleared by the system |

Rules (standing, see LOCKED_DECISIONS_REGISTER 2026-11-17): (1) a tour copy is deleted right after its frames are captured; (2) nothing new is created in `Downloads` without being listed here; (3) CU owns the integration `Builds\Windows64Demo` and its tours from now on.

Not created by CC13 but large (found 2026-11-17, owner decides): `Downloads\fr1025_compile.log` (8.1 GB), other `fr*_compile*.log` files, old trees `Downloads\fr-1114`, `fr-1121a`, `fr-1198`, `cu-p763`.

## Cleanup log
- 2026-11-17: 25 tour copies emptied (50 GB), older tour frame folders deleted (5.3 GB), all `Downloads\*.log` deleted (7.7 GB, incl. an 8.1 GB `fr1025_compile.log`), 7 `P###_SMOKE_COPY` build copies emptied (~14 GB, shots kept), 18 old FR worktrees removed (78 GB; each HEAD kept as git tag `archive/wt-<name>`). Kept: `fr-1198` (FR active), `cu-p763` (CR needs its castle anchor images; copy them out, then delete).
- Free disk 107 GB -> 262 GB.

- 2026-11-17: added `C:\Users\zihan\.codex\ROOM_BRIEFS\ref_empire_owner_picks\` (3 small reference frames the owner chose for the Empire look: frames 3, 9, 12; about 1 MB). Delete when the Empire art is approved.
- 2026-11-17: added `C:\Users\zihan\.codex\ROOM_BRIEFS\hf_refs\` (4 small reference images for HF: battle board + 3 school paintings, about 2 MB). Delete when the spell clips are done.
- 2026-11-17 (handover sweep): `ROOM_BRIEFS\tourbuild_55a7` still held ~50 MB of game files (exe, Data, dlls) - deleted, only `tour_out` frames (42 MB) remain (keep until CR's frame fixes are verified). `ROOM_BRIEFS\hf_refs` deleted (spell clips done). No Unity.exe or MyriadOfDragons.exe running. Scratch files in the Claude scratchpad (`rarity_nameless_options.png`, `rarity_bg_options.png`) are throwaway, not authoritative. Still present, not CC13's and left for the owner: `Downloads\cu-p763`, `Downloads\fr-1198`, `Downloads\MoD_vs_battle_sim` (VS's live worktree - keep). Small older ROOM_BRIEFS items (styleB_2026-11-14 26 MB, wh_snapshot_8f3adb149 21 MB, mockmatch 19 MB, rigged_import_2026-11-14* ~80 MB total) predate today; review for deletion.
- 2026-11-17 (owner asked to tidy Downloads): 28 Tencent *.glb files (hash-named, 1,445 MB) in Downloads were byte-identical (SHA256) to files in AN_OUT/AN89 - sent to the Recycle Bin. One incomplete browser download (Unconfirmed 101493.crdownload, 47 MB) sent to the Recycle Bin. Nothing else moved: remaining Downloads items are other seats work trees, the main project, or the owners personal files (see chat list).
- 2026-11-17 (Downloads tidy, verified): removed worktree Downloads/cu-p763 via git worktree remove (clean tree; its 2 unique commits are patch-equivalent to integration commits 2d63e8461 and a75f14ee1). Recycled 5 loose PNGs (all SHA256-identical to files in UIUX_ART_LIBRARY_CLEAN or _Sorted) and 6 P###_SMOKE_COPY folders (old CU smoke logs/screens of superseded builds, not referenced by any doc). KEPT: fr-1198 (FR LIVE worktree on fr-1395-rebase, 89 untracked work files; earlier ledger note calling it old was WRONG), MoD_vs_battle_sim (VS live), hf_spell_clips (raw Higgsfield masters, credits spent), AD_UPLOAD (stale 11-04 audit zips, not verified useless), _Sorted, MOM_video_work, fonttmp, personal files.
