# Branch cleanse report — 2026-10-31

Baseline integration: `ms/beta-metagame-surfaces-2026-09-29` at `6fa390a645e0c3c2fc52e0fbd69635b5af1c3f0c`. This is an inventory only; no branch, worktree, stash, or unrelated dirty path was changed. Patch-id status uses `git cherry` against integration; “ported-edits” means the subject is represented but the patch-id differs.

B1. `origin/cursor/set-up-dev-environment-7431` — 2026-08-28; ahead 2/behind 0; 2 commits not on integration (Node loot-lock harness; Unity 6000.5.6f1 setup); owner Cursor; **EXPORT PATCH THEN DELETE**. Archive: `C:\Users\zihan\.codex\BACKUPS\branches\origin_cursor_set-up-dev-environment-7431_commits.patch`.
B2. `origin/cursor/runner-harden-b33a63f-7431` — 2026-08-31; ahead 1/behind 0; runner hardening/self-test not on integration; owner Cursor; **EXPORT PATCH THEN DELETE**. Archive: `...\origin_cursor_runner-harden-b33a63f-7431_commits.patch`.
B3. `origin/be-tip` — 2026-09-01; ahead 7/behind 0; Bazaar/Chat backend settlement, privacy and raw-ID fixes; owner BE; **EXPORT PATCH THEN DELETE**. Archive: `...\origin_be-tip_commits.patch`.
B4. `origin/r012` — 2026-09-01; ahead 50/behind 0; Chat authority, state keys, social/raw-ID guards and tests; owner BE/CC10; **EXPORT PATCH THEN DELETE**. Archive: `...\origin_r012_commits.patch`.
B5. `origin/rc1` — 2026-09-02; ahead 76/behind 5; closed-beta client/server/chat/home work; owner release integration; **EXPORT PATCH THEN DELETE**. Archive: `...\origin_rc1_commits.patch`.
B6. `local/cc10` — 2026-09-27; ahead 27/behind 1; CC10 Frontier authority/social fixes; owner CC10; **EXPORT PATCH THEN DELETE**. Archive: `...\local_cc10_commits.patch`.
B7. `local/cc10wm` — 2026-09-27; ahead 28/behind 1; CC10 World Map phase/contracts; owner CC10; **EXPORT PATCH THEN DELETE**. Archive: `...\local_cc10wm_commits.patch`.
B8. `local/wh-cc10` — 2026-09-27; ahead 13/behind 8; Battle UI/motion/result and CC10 client integration; owner WH; **EXPORT PATCH THEN DELETE**. Archive: `...\local_wh_cc10_commits.patch`.
B9. `origin/wh/cc10-beta-metagame-integration` — 2026-10-03; ahead 32/behind 9; WH CC10 metagame/frontier/research wiring; owner WH; **EXPORT PATCH THEN DELETE**. Archive: `...\origin_wh_cc10-beta-metagame-integration_commits.patch`.
B10. `ms/codex-5037` — 2026-10-15; ahead 1/behind 0; MS-116 Mail inbox binding; owner MS; **EXPORT PATCH THEN DELETE**. Archive: `...\ms_codex-5037_commits.patch`; worktree `C:\Users\zihan\.codex\worktrees\5037\MyriadOfDragonsUnity`.
B11. `archive/wh-237` — 2026-10-24; ahead 2/behind 1; WH-238 text-fit work not on integration; owner WH; **EXPORT PATCH THEN DELETE**. Archive: `...\archive_wh-237_commits.patch`.
B12. `be/work-2026-10-21` — 2026-10-25; ahead 24/behind 3; BE deployment, server truth, gaps and guild handlers; owner BE; **KEEP FOR NOW**. Worktree `C:\Users\zihan\.codex\worktrees\be-work\MyriadOfDragonsUnity`.
B13. `cr/battle-result-art-binding` — 2026-10-25; ahead 77/behind 24; CR battle/Empire/Home art-binding and docs; owner CR; **KEEP FOR NOW**. Worktree `C:\Users\zihan\Downloads\MyriadOfDragonsUnity`; commit-only archive was blocked by a locked target file.
B14. `cr/cr-454-battle-fix` — 2026-10-25; ahead 19/behind 0; remaining CR battle/figure/Home work; owner CR; **KEEP FOR NOW**. Worktree `C:\Users\zihan\.codex\worktrees\cr-440`.
B15. `ms/ms-67-faucet-tests` — 2026-10-25; ahead 1/behind 0; `c8aed8de8` faucet tests; owner MS; **KEEP FOR NOW**.
B16. `ms/ms-68-metagame-ui` — 2026-10-25; ahead 7/behind 0; Shop, Events, Battle Pass, Command Circuit and Home HUD/rails; owner MS; **KEEP FOR NOW**.
B17. `ms/ms-69-content-batches` — 2026-10-25; ahead 2/behind 0; localization batches/glossary; owner MS; **KEEP FOR NOW**.
B18. `mt/mt-154-st15` — 2026-10-25; ahead 2/behind 0; `0a7ae7f2c` translations and `c8a368b6d` regex fix; owner MT; **KEEP FOR NOW** pending CU Android build.
B19. `wh/wh-259-ui-fixes` — 2026-10-25; ahead 4/behind 17; remaining WH-249/250/254 commits; owner WH; **KEEP FOR NOW**.
B20. `cr/cr-446-battle-motion` — 2026-10-24; ahead 1/behind 6; `f3082adb4` restores the overwritten BattleMotionTests file; owner CR; **KEEP FOR NOW**. It is not duplicate implementation work.
B21. `cr/cr-449-skeletal-prep` — 2026-10-25; ahead 2/behind 9; `f3082adb4` test restoration plus `9f9177c6d` CR-453 skeleton pilot variant; owner CR; **KEEP FOR NOW**. `9f9177c6d` is a duplicate variant of already-ported CR-453 work; `f3082adb4` is not.
B22. `origin/main` — 2026-08-07; ancestor/patch-complete; **DELETE** after owner approval.
B23. `origin/cursor/reduced-motion-shimmer-gate-7431` — 2026-08-28; 1 commit represented by patch-id; **DELETE** after owner approval.
B24. `main` — 2026-08-29; ancestor; **DELETE** after owner approval.
B25. `origin/cc5/ad-evidence-b33a63f` — 2026-08-30; ancestor; **DELETE** after owner approval.
B26. `origin/vip-tip` — 2026-09-01; ancestor; **DELETE** after owner approval.
B27. `wh/work-2026-10-19` — 2026-10-19; ancestor; **DELETE** after owner approval.
B28. `archive/wh-int` — 2026-10-22; 2 commits represented by patch-id; **DELETE** after owner approval.
B29. `wh/work-7a00` — 2026-10-22; ancestor; **DELETE** after owner approval.
B30. `archive/fr-191` — 2026-10-24; 1 commit represented by patch-id; **DELETE** after owner approval.
B31. `cr/cr-443-baked-home-loader` — 2026-10-24; 2 commits represented by patch-id; **DELETE** after owner approval.
B32. `cu/icon-fix-2026-10-25` — 2026-10-25; ancestor; **DELETE** after owner approval.
B33. `ms/beta-metagame-surfaces-2026-09-29` — integration itself, 2026-10-28; **KEEP**; worktree `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`.

Worktrees not already named above: `C:\m` (detached `8e02ae39c`), `C:\Users\zihan\.codex\worktrees\baseline-clean` (detached `07b015906`), `C:\Users\zihan\.codex\worktrees\f206\MyriadOfDragonsUnity` (detached `432e539de`), `C:\Users\zihan\.codex\worktrees\mt-143` (detached at integration), and `C:\Users\zihan\.codex\worktrees\wh-240` (detached `6cf8fbeff`). `C:\m145` was already prunable per the prior cleanup report.

B34. Stash `stash@{0}` — `WIP parked by FR-214 2026-10-25`; shared integration code/config WIP; **DO NOT DROP** until each owner reclaims it.
B35. Stash `stash@{1}` — GUI Bazaar leftover metas and older-job edits; **OWNER REVIEW**, potentially droppable after path comparison.
B36. Stash `stash@{2}` — CC12-GUI-095 Unity-meta noise; **CANDIDATE DROP** after confirming no needed asset pair.
B37. Stash `stash@{3}` — `noise-pre-rebase-031`; **CANDIDATE DROP** after inspection.
B38. Stash `stash@{4}` — `pre-sync-031`; **CANDIDATE DROP** after inspection.
B39. Stash `stash@{5}` — `temp-noise-before-switch`; **CANDIDATE DROP** after inspection.
B40. Stash `stash@{6}` — `home_rebuild_wip`; active Home rebuild WIP; **KEEP FOR NOW**, owner review required.
B41. Stash `stash@{7}` — ST preservation of local files before FR detached work; **KEEP FOR NOW** until ST confirms.
B42. Stash `stash@{8}` — ST preservation of generated noise; **CANDIDATE DROP** after ST confirmation.
B43. Stash `stash@{9}` — CC5 chat presentation prep; **KEEP FOR NOW** until CC5/BE confirms port status.

B44. Current integration status remains dirty in other rooms’ paths; this report did not stage, unstage, reset, stash, delete, or modify them. No new branches were created. The previous cleanup reduced local branches from 20 to 13; this report recommends owner approval before further deletion.
