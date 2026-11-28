# Branch and worktree policy (CC13, 2026-10-16; owner delegated: "create more trees, keep every branch and work clean")

## Trees
| Tree | Path | Branch | Who edits C# there |
|---|---|---|---|
| Integration (canonical) | C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity | ms/beta-metagame-surfaces-2026-09-29 | CR, WH (two code rooms) + CC13 landing commits |
| Room 3 (UI fixes) | C:\Users\zihan\.codex\worktrees\r3-ui\MyriadOfDragonsUnity | room3/ui-fixes (cut from 36456e65) | the third code room only |
| UX art | ...\worktrees\f206 (detached, art only) | none | nobody edits code |
| MS | ...\worktrees\5037 | ms/codex-5037 | OUT (sandbox cannot write the repo) |
| Main checkout | C:\Users\zihan\Downloads\MyriadOfDragonsUnity | cr/battle-result-art-binding | stale, mixed-owner: do not use |

## Rules
1. One room per tree. Two rooms never edit the same tree. More code rooms = more trees.
2. Every room commits only its own files with `git commit --only <paths>`; never `git add -A`, never amend/reset/stash/clean, never delete another room's branch or lock.
3. Room 3 lands work on integration by FAST-FORWARD only (see the amendment): the room rebases its OWN branch onto the current integration HEAD, compiles the rebased tip, CC13 runs git merge --ff-only, and only when git status shows no uncommitted change under Assets/Scripts. No cherry-picks, no merge commits.
4. Room 3 re-syncs from integration before each new screen with git rebase integration on its own branch; if that conflicts it stops and tells CC13 (it never force-resolves).
5. New files first, wire last; compile (tools\compile_check.ps1 -ProjectPath <this tree>) before and after every edit; commit each green step.
6. Never commit Unity-rewritten .meta files (texture import settings), logs, captures (artifacts\ is gitignored), builds, Library, Temp.
7. Branch hygiene: no new branch without CC13; stale branches are NEVER deleted without an inventory (CU-55 report) and the owner's OK: 76 local/remote branches exist (22 lk/, 15 gui/, 11 wh/, 5 cr/, 5 backup/, 3 cursor/ ...); 6 backup bundles hold commits that are on no branch.
8. After the beta: CC13 produces one merge plan (integration -> main) with a diff-by-owner list before any release branch exists.

## Amendment (CC13, 2026-10-16, after the owner's warning that a past multi-tree setup broke branches for nights)
- Landing is by FAST-FORWARD, not cherry-pick: before a hand-over the room rebases ITS OWN branch onto the current integration HEAD; CC13 then runs git merge --ff-only. No merge commits, no duplicate hashes, linear history.
- Room 3 owns files, not themes: only the presenter/library files of its listed screens; a shared file (GameBootstrap.cs, HomeV3UiLibrary.cs, UiBackButton, CinzelScreenSkin, PlateTextField, EmpireHomeRoutes) needs CC13's OK first and is landed alone.
- Room 3 stays HELD (not started) until the independent review (read-only agent) answers; the owner decides after reading it.

## FILE OWNERSHIP (per the independent review of 2026-10-16; confirm with CR and WH BEFORE room 3 starts)
- ROOM 3 only: SettingsPresenter.cs; DailyLoginQuestsPresenter.cs, DailyLoginQuestsPresenter.Kit.cs, DailyLoginQuestsUiLibrary.cs; SpellLoadoutPickerPresenter.cs, SpellLoadoutPickerPresenter.Library3D.cs, SpellLoadoutUiLibrary.cs; the Command Circuit / Vein Relay presenters (SoloCircuitPresenter and its Vein Relay counterpart).
- CR only: Collection/Cards, Deck, Lineup, Battle Result, War Room, Memory Expedition presenters, Tavern (Cc10FrontierBoards.cs Tavern part), EmpirePresenter, WorldMap, EmpireBuildingDetail, StartupSoftLanding.
- WH only: Guild*, Campaign*, Story*, ChatSocial*, MailInbox*, Activities/Frontier hub, Academy research.
- SHARED (needs CC13 OK, lands alone): GameBootstrap.cs (79 commits in 14 days: the worst conflict point), HomeV3UiLibrary.cs, UiBackButton.cs, CinzelScreenSkin.cs, PlateTextField.cs, EmpireHomeRoutes.
- PRECONDITIONS for room 3: (a) CR and WH each confirm in one line they will NOT touch the room-3 files; (b) r3-ui compiles: Unity must open that project once to generate csproj and Library (first import is slow); tools\compile_check.ps1 must be run with -ProjectPath set to r3-ui (its default is the Downloads checkout); (c) room 3 rebases onto the current integration HEAD (it is 3 commits behind).

## OWNER DECISION 2026-10-16: NO third code room. Room 3 cancelled: its worktree r3-ui and the empty branch room3/ui-fixes (zero unique commits, created by CC13 the same day) were removed. The earlier room-3 sections above are void; the two-writer protocol in docs\REPO_AUDIT_PACKET_2026-10-16.md section 4 applies, pending BS/AD audit.
