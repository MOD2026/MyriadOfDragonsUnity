# Branch cleanup report (MT-161, 2026-10-25)

Nothing was deleted. The owner approves deletions by line number. The standing order of 2026-10-25 is NO NEW BRANCHES (see `docs/LOCKED_DECISIONS_REGISTER.md`).

Integration = branch `ms/beta-metagame-surfaces-2026-09-29` at `68425c5bba14d65ddeda711a26409e713be5b80c` (the `fr-integration` worktree). For every branch: `git merge-base --is-ancestor` (is it already part of integration), `git cherry` (which commits are on integration by patch id), and a subject check on the commits `git cherry` could not match. SAFE TO DELETE is only used when every commit is on integration. Limits: a commit that FR ported with edits has a different patch id and shows as not ported; the subject check marks those ASK FR. Squash-merged work with a new subject is shown UNPORTED until FR says otherwise.

## Counts

| Group | Count |
|---|---:|
| Local branches | 20 |
| Remote-tracking branches (`origin/*`, `local/*`) | 13 |
| SAFE TO DELETE | 12 |
| ASK FR (subjects match, patch ids differ) | 2 |
| UNPORTED (holds work not on integration) | 19 |

## The table

| # | Branch | Last commit | Last subject | Ahead of integration | Not on integration (+) | On integration (-) | Worktree | Status | Why |
|---:|---|---|---|---:|---:|---:|---|---|---|
| 1 | `origin/cursor/set-up-dev-environment-7431` (remote) | 2026-08-28 | Add Cloud Agent environment: Unity 6000.5.6f1 install + license activa | 2 | 2 | 0 | - | **UNPORTED** | 2 commit(s) not on integration |
| 2 | `origin/cursor/runner-harden-b33a63f-7431` (remote) | 2026-08-31 | harden(runner): worktree-derived ProjectPath, path/lock/process/XML gu | 1 | 1 | 0 | - | **UNPORTED** | 1 commit(s) not on integration |
| 3 | `origin/be-tip` (remote) | 2026-09-01 | fix(friends): close raw-account-ID leak in ListFriends via alias-only  | 7 | 7 | 0 | - | **UNPORTED** | 7 commit(s) not on integration |
| 4 | `origin/r012` (remote) | 2026-09-01 | feat(chat): reconcile Chat authority contract v1 and approved copy ont | 50 | 50 | 0 | - | **UNPORTED** | 50 commit(s) not on integration |
| 5 | `origin/rc1` (remote) | 2026-09-02 | fix(home): show real Daily Login status in the previously-empty Quests | 81 | 76 | 5 | - | **UNPORTED** | 76 commit(s) not on integration |
| 6 | `local/cc10` (remote) | 2026-09-27 | feat(cc10): implement CC10FrontierService - server authority for all 9 | 28 | 27 | 1 | - | **UNPORTED** | 27 commit(s) not on integration |
| 7 | `local/cc10wm` (remote) | 2026-09-27 | feat(cc10): implement the approved World Map phase model on top of e79 | 29 | 28 | 1 | - | **UNPORTED** | 28 commit(s) not on integration |
| 8 | `local/wh-cc10` (remote) | 2026-09-27 | feat(frontier): consume BE 5ca919f6 - GetGuildState, full minigame lif | 22 | 13 | 8 | - | **UNPORTED** | 13 commit(s) not on integration |
| 9 | `origin/wh/cc10-beta-metagame-integration` (remote) | 2026-10-03 | WH: wire GetResearchCatalog (BE baac6c8b) into the beta client | 42 | 32 | 9 | - | **UNPORTED** | 32 commit(s) not on integration |
| 10 | `ms/codex-5037` | 2026-10-15 | MS-116: bind Mail inbox to MailChat3DV1 | 1 | 1 | 0 | `5037/MyriadOfDragonsUnity` | **UNPORTED** | 1 commit(s) not on integration |
| 11 | `archive/wh-237` | 2026-10-24 | WH-238: fix deck cost spread and daily login text fit | 3 | 2 | 1 | - | **UNPORTED** | 2 commit(s) not on integration |
| 12 | `be/work-2026-10-21` | 2026-10-25 | BE-3: guarantee Realm test clone teardown | 27 | 24 | 3 | `be-work/MyriadOfDragonsUnity` | **UNPORTED** | 24 commit(s) not on integration |
| 13 | `cr/battle-result-art-binding` | 2026-10-25 | docs: ten more new Tencent models and final base-free table | 102 | 77 | 24 | `C:/Users/zihan/Downloads/MyriadOfDragonsUnity` | **UNPORTED** | 77 commit(s) not on integration |
| 14 | `cr/cr-454-battle-fix` | 2026-10-25 | CR-469 (Battle, Avatar, Home): table C triage: one row bound, the rest | 29 | 19 | 0 | `cr-440` | **UNPORTED** | 19 commit(s) not on integration |
| 15 | `ms/ms-67-faucet-tests` | 2026-10-25 | MS-67: add relational free-gems faucet tests | 1 | 1 | 0 | `ms-67` | **UNPORTED** | 1 commit(s) not on integration |
| 16 | `ms/ms-68-metagame-ui` | 2026-10-25 | MS-71 bind approved Home rail nav and HUD plates | 8 | 7 | 0 | `ms-68` | **UNPORTED** | 7 commit(s) not on integration |
| 17 | `ms/ms-69-content-batches` | 2026-10-25 | MS-70 correct localization glossary terms | 2 | 2 | 0 | `ms-69` | **UNPORTED** | 2 commit(s) not on integration |
| 18 | `mt/mt-154-st15` | 2026-10-25 | MT-154: placeholder regex without C# escapes (the first version had an | 2 | 2 | 0 | - | **UNPORTED** | 2 commit(s) not on integration |
| 19 | `wh/wh-259-ui-fixes` | 2026-10-25 | WH-259: add Avatar and stage layout guards | 21 | 4 | 17 | - | **UNPORTED** | 4 commit(s) not on integration |
| 20 | `cr/cr-446-battle-motion` | 2026-10-24 | CR-448: autopilot 'strip NAME FPS FRAMES' (fixed-step frame strip via  | 7 | 1 | 6 | - | **ASK FR** | the 1 commit(s) not matched by patch id have the same subject as a commit on integration (ported with edits?) |
| 21 | `cr/cr-449-skeletal-prep` | 2026-10-25 | CR-453: skeleton pilot builder (barbarian, undead_pirate), dev-only ba | 11 | 2 | 9 | - | **ASK FR** | the 2 commit(s) not matched by patch id have the same subject as a commit on integration (ported with edits?) |
| 22 | `origin/main` (remote) | 2026-08-07 | Initial commit - Myriad of Dragons codebase | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 23 | `origin/cursor/reduced-motion-shimmer-gate-7431` (remote) | 2026-08-28 | Add reduced-motion gate (MotionPolicy) and wire it into the hand-card  | 1 | 0 | 1 | - | **SAFE TO DELETE** | every commit is on integration (by patch id: 1 ported) |
| 24 | `main` | 2026-08-29 | fix(ui): improve Settings Back hit target and language selection | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 25 | `origin/cc5/ad-evidence-b33a63f` (remote) | 2026-08-30 | feat(vip): bind plan sockets to their own art and free benefit cells 0 | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 26 | `origin/vip-tip` (remote) | 2026-09-01 | fix(chat): stop covering drawer chrome and fill the rail's dead space | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 27 | `wh/work-2026-10-19` | 2026-10-19 | CR-307: Battle V4 stage 3 on the GUI-8 pieces: Tile_Blue/Red + Plinth  | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 28 | `archive/wh-int` | 2026-10-22 | test: add WH batch 19 polish coverage | 2 | 0 | 2 | - | **SAFE TO DELETE** | every commit is on integration (by patch id: 2 ported) |
| 29 | `wh/work-7a00` | 2026-10-22 | WH batches 11-12: settle overlay and story layout tests | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 30 | `archive/fr-191` | 2026-10-24 | BE-120/124/125/127: server gaps, deploy runbook, truth table, guild ha | 1 | 0 | 1 | - | **SAFE TO DELETE** | every commit is on integration (by patch id: 1 ported) |
| 31 | `cr/cr-443-baked-home-loader` | 2026-10-24 | CR-444: the baked Barracks and Gate follow the building tier (exact, e | 2 | 0 | 2 | - | **SAFE TO DELETE** | every commit is on integration (by patch id: 2 ported) |
| 32 | `cu/icon-fix-2026-10-25` | 2026-10-25 | CR-449: prepare BattleFigure skeletal animation hooks and editor impor | 0 | 0 | 0 | - | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration) |
| 33 | `ms/beta-metagame-surfaces-2026-09-29` | 2026-10-25 | tools: merge_st_content.py, validate and merge ST content translations | 0 | 0 | 0 | `fr-integration/MyriadOfDragonsUnity` | **SAFE TO DELETE** | every commit is on integration (it is an ancestor of integration); checked out in a worktree: detach or remove that worktree first |

## What the unported and ASK FR branches hold

### `origin/cursor/set-up-dev-environment-7431` (UNPORTED)

2 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-08-28. Worktree: none.

- `89630cfb4 Add Node test harness for the matchmaking Loot Lock validator`
- `38f06d060 Add Cloud Agent environment: Unity 6000.5.6f1 install + license activation + Linux EditMode runner`

### `origin/cursor/runner-harden-b33a63f-7431` (UNPORTED)

1 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-08-31. Worktree: none.

- `de31acc77 harden(runner): worktree-derived ProjectPath, path/lock/process/XML guards, error-CS/abort hard-fail, -SelfTest`

### `origin/be-tip` (UNPORTED)

7 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-09-01. Worktree: none.

- `b39afac85 feat(be): canonical Bazaar/Chat backend settlement and DTO contract (single BE-owned commit)`
- `a63955288 feat(privacy): implement and test the Product-Owner-approved online-game privacy policy`
- `eb4bd6884 fix(chat): remove senderAccountId entirely from client ChatMessageDto (VS-reported defect)`
- `dacbe95ef feat(bazaar): add journal enumeration index for a real 365-day purge sweep`
- `5c8d09c18 fix(social): split internal DM identity models from public client DTOs`
- `7b3cd31e7 fix(social): classify all four flagged raw-ID fields; close ReportSubmission leak`
- `ab9ee6413 fix(friends): close raw-account-ID leak in ListFriends via alias-only contract`

### `origin/r012` (UNPORTED)

50 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-09-01. Worktree: none.

- `b39afac85 feat(be): canonical Bazaar/Chat backend settlement and DTO contract (single BE-owned commit)`
- `a63955288 feat(privacy): implement and test the Product-Owner-approved online-game privacy policy`
- `eb4bd6884 fix(chat): remove senderAccountId entirely from client ChatMessageDto (VS-reported defect)`
- `dacbe95ef feat(bazaar): add journal enumeration index for a real 365-day purge sweep`
- `dec8996e6 docs(chat): prep presentation integration, no glyph wiring`
- `c92b110f8 test(chat): cover Chat presentation states and the render-nothing glyph lock`
- `239ec61c2 chore(chat): add Unity-generated meta for ChatPresentationStateTests`
- `13c3b5216 feat(chat): semantic state keys, accessibility labels, alias-only display`
- `f616cfb46 feat(chat): display server alias, drop the raw-id client field (BE 3b80477)`
- `57b9eee22 test(chat): assert screen-reader reading order of the Chat canvas`
- `e3eddd0ee test(chat): retarget the raw-id guard at the canonical BE DTO`
- `7cf1dab54 test(chat): restore the structural raw-id guard after BE eb4bd68`
- ... and 38 more

### `origin/rc1` (UNPORTED)

76 commit(s) not matched on integration; 5 already on integration by patch id. Last commit 2026-09-02. Worktree: none.

- `b39afac85 feat(be): canonical Bazaar/Chat backend settlement and DTO contract (single BE-owned commit)`
- `a63955288 feat(privacy): implement and test the Product-Owner-approved online-game privacy policy`
- `eb4bd6884 fix(chat): remove senderAccountId entirely from client ChatMessageDto (VS-reported defect)`
- `dacbe95ef feat(bazaar): add journal enumeration index for a real 365-day purge sweep`
- `dec8996e6 docs(chat): prep presentation integration, no glyph wiring`
- `c92b110f8 test(chat): cover Chat presentation states and the render-nothing glyph lock`
- `239ec61c2 chore(chat): add Unity-generated meta for ChatPresentationStateTests`
- `13c3b5216 feat(chat): semantic state keys, accessibility labels, alias-only display`
- `f616cfb46 feat(chat): display server alias, drop the raw-id client field (BE 3b80477)`
- `57b9eee22 test(chat): assert screen-reader reading order of the Chat canvas`
- `e3eddd0ee test(chat): retarget the raw-id guard at the canonical BE DTO`
- `7cf1dab54 test(chat): restore the structural raw-id guard after BE eb4bd68`
- ... and 64 more

### `local/cc10` (UNPORTED)

27 commit(s) not matched on integration; 1 already on integration by patch id. Last commit 2026-09-27. Worktree: none.

- `b39afac85 feat(be): canonical Bazaar/Chat backend settlement and DTO contract (single BE-owned commit)`
- `a63955288 feat(privacy): implement and test the Product-Owner-approved online-game privacy policy`
- `eb4bd6884 fix(chat): remove senderAccountId entirely from client ChatMessageDto (VS-reported defect)`
- `dacbe95ef feat(bazaar): add journal enumeration index for a real 365-day purge sweep`
- `5c8d09c18 fix(social): split internal DM identity models from public client DTOs`
- `7b3cd31e7 fix(social): classify all four flagged raw-ID fields; close ReportSubmission leak`
- `ab9ee6413 fix(friends): close raw-account-ID leak in ListFriends via alias-only contract`
- `034b11418 fix(friends): add server-side alias-to-account routing for accept/decline/remove/gift`
- `d94ed8068 fix(social): correct CreateDirectMessageRequest.targetAccountId to targetAliasId`
- `13ce45cef test(social): update ReportPrivacyContractTests for the corrected DM targetAliasId field`
- `a54c698cf fix(social): correct SubmitReportRequest.targetAccountId to targetAliasId`
- `e2de26320 fix(social): close the guild identity/membership/chat raw-ID leak`
- ... and 15 more

### `local/cc10wm` (UNPORTED)

28 commit(s) not matched on integration; 1 already on integration by patch id. Last commit 2026-09-27. Worktree: none.

- `b39afac85 feat(be): canonical Bazaar/Chat backend settlement and DTO contract (single BE-owned commit)`
- `a63955288 feat(privacy): implement and test the Product-Owner-approved online-game privacy policy`
- `eb4bd6884 fix(chat): remove senderAccountId entirely from client ChatMessageDto (VS-reported defect)`
- `dacbe95ef feat(bazaar): add journal enumeration index for a real 365-day purge sweep`
- `5c8d09c18 fix(social): split internal DM identity models from public client DTOs`
- `7b3cd31e7 fix(social): classify all four flagged raw-ID fields; close ReportSubmission leak`
- `ab9ee6413 fix(friends): close raw-account-ID leak in ListFriends via alias-only contract`
- `034b11418 fix(friends): add server-side alias-to-account routing for accept/decline/remove/gift`
- `d94ed8068 fix(social): correct CreateDirectMessageRequest.targetAccountId to targetAliasId`
- `13ce45cef test(social): update ReportPrivacyContractTests for the corrected DM targetAliasId field`
- `a54c698cf fix(social): correct SubmitReportRequest.targetAccountId to targetAliasId`
- `e2de26320 fix(social): close the guild identity/membership/chat raw-ID leak`
- ... and 16 more

### `local/wh-cc10` (UNPORTED)

13 commit(s) not matched on integration; 8 already on integration by patch id. Last commit 2026-09-27. Worktree: none.

- `9812b82f6 feat(battle): owner-signed deck curve 7->15, Option A cap, 4+3 hotkey model`
- `291510a80 feat(battle): runtime presentation gaps - reduced-motion still effects, art fallback, start banner, result entrance, retry-blocked`
- `b62c4e029 feat(battle): UI Beta pack - clipped VFX stage, target marker, Replay/Retry/Return to Empire, clean restarts`
- `2e432265e feat(battle): in-game motion - placement, start, clash pulse, attack/hit, result reveal, restart cleanup`
- `99b6a4823 feat(battle): result icon integration from the approved atlas slices; deterministic Chapter 1 stage tests`
- `522d3f423 fix(permit): server allowlists activityId - client-invented ids could mint unlimited weekly permits`
- `3b06162f7 fix(tests): ChapterOneOpeningTimingTests - Opening is video now, Victory still static`
- `f092818fa Track retained implementation files and CC10 authority`
- `31ee4f1b8 Remove obsolete generated cleanup artifacts`
- `e3c5932c1 feat(frontier): CC10 beta client integration layer (Tavern/missions/map/spots/territory/research/rankings/minigame/cargo)`
- `57bb6df34 feat(frontier): adapt CC10 client/presenter to the real BE-published CC10Frontier contract`
- `ea28b8945 feat(frontier): adopt BE World Map phase model + settlement-closure error codes (3c4e5816..b49d1bd6)`
- ... and 1 more

### `origin/wh/cc10-beta-metagame-integration` (UNPORTED)

32 commit(s) not matched on integration; 9 already on integration by patch id. Last commit 2026-10-03. Worktree: none.

- `9812b82f6 feat(battle): owner-signed deck curve 7->15, Option A cap, 4+3 hotkey model`
- `291510a80 feat(battle): runtime presentation gaps - reduced-motion still effects, art fallback, start banner, result entrance, retry-blocked`
- `b62c4e029 feat(battle): UI Beta pack - clipped VFX stage, target marker, Replay/Retry/Return to Empire, clean restarts`
- `2e432265e feat(battle): in-game motion - placement, start, clash pulse, attack/hit, result reveal, restart cleanup`
- `99b6a4823 feat(battle): result icon integration from the approved atlas slices; deterministic Chapter 1 stage tests`
- `522d3f423 fix(permit): server allowlists activityId - client-invented ids could mint unlimited weekly permits`
- `3b06162f7 fix(tests): ChapterOneOpeningTimingTests - Opening is video now, Victory still static`
- `f092818fa Track retained implementation files and CC10 authority`
- `31ee4f1b8 Remove obsolete generated cleanup artifacts`
- `e3c5932c1 feat(frontier): CC10 beta client integration layer (Tavern/missions/map/spots/territory/research/rankings/minigame/cargo)`
- `57bb6df34 feat(frontier): adapt CC10 client/presenter to the real BE-published CC10Frontier contract`
- `ea28b8945 feat(frontier): adopt BE World Map phase model + settlement-closure error codes (3c4e5816..b49d1bd6)`
- ... and 20 more

### `ms/codex-5037` (UNPORTED)

1 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-15. Worktree: C:/Users/zihan/.codex/worktrees/5037/MyriadOfDragonsUnity.

- `c28138f25 MS-116: bind Mail inbox to MailChat3DV1`

### `archive/wh-237` (UNPORTED)

2 commit(s) not matched on integration; 1 already on integration by patch id. Last commit 2026-10-24. Worktree: none.

- `ae549c64d fix localized text fit boxes`
- `93be5f171 widen shared localized action boxes`

### `be/work-2026-10-21` (UNPORTED)

24 commit(s) not matched on integration; 3 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/.codex/worktrees/be-work/MyriadOfDragonsUnity.

- `22e6b2d88 feat(realm): add beta deployment kit and admin metrics`
- `63e614af5 test(realm): compile admin metrics coverage`
- `d9b6c4324 test(cc10): guard unavailable client call contracts`
- `0d5697de3 feat(realm): complete export and retention evidence`  (same subject exists on integration)
- `77a4fb57f docs: map closed-build CC10 server gaps`
- `c9551754c docs: complete CC10 server gap ownership map`
- `4eb4fb5a6 docs: finish Realm staging deploy kit`
- `ebe708ecf docs: document closed-test progress persistence`
- `9b11f8b7a feat(cc10): register fail-closed guild read handlers`
- `914b5dd6c docs: record closed-test server truth`
- `ebd22105f docs: record CC10 test baseline limitation`
- `75ff8e9a9 docs: specify public free gem claims`
- ... and 12 more

### `cr/battle-result-art-binding` (UNPORTED)

77 commit(s) not matched on integration; 24 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/Downloads/MyriadOfDragonsUnity.

- `9812b82f6 feat(battle): owner-signed deck curve 7->15, Option A cap, 4+3 hotkey model`
- `291510a80 feat(battle): runtime presentation gaps - reduced-motion still effects, art fallback, start banner, result entrance, retry-blocked`
- `b62c4e029 feat(battle): UI Beta pack - clipped VFX stage, target marker, Replay/Retry/Return to Empire, clean restarts`
- `2e432265e feat(battle): in-game motion - placement, start, clash pulse, attack/hit, result reveal, restart cleanup`
- `99b6a4823 feat(battle): result icon integration from the approved atlas slices; deterministic Chapter 1 stage tests`
- `522d3f423 fix(permit): server allowlists activityId - client-invented ids could mint unlimited weekly permits`
- `3b06162f7 fix(tests): ChapterOneOpeningTimingTests - Opening is video now, Victory still static`
- `f092818fa Track retained implementation files and CC10 authority`
- `31ee4f1b8 Remove obsolete generated cleanup artifacts`
- `9288b1498 CR-CC11-066 Add approved Auto Battle presentation control`
- `3e86870ef CR-CC11-GUI-BATTLE-001 Bind Candidate 056: add visible Target Cancel control`
- `9f5770e96 Fix Empire presentation`
- ... and 65 more

### `cr/cr-454-battle-fix` (UNPORTED)

19 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/.codex/worktrees/cr-440.

- `168ceac38 CR-451: weapon sockets for skeletal battle figures (data, hand-bone attach, tests; not compiled or run)`  (same subject exists on integration)
- `f79356fba CR-453: skeleton pilot builder (barbarian, undead_pirate), dev-only battle_3d_figures override, plan section 11`  (same subject exists on integration)
- `af5c4cb0c CR-454: non-readable-texture flash no longer kills HitRoutine (B1), spell rail narrowed clear of the painted recesses (B2), ticker`  (same subject exists on integration)
- `25ab430c4 CR-450: Mixamo attack trimmed to frames 17-47 and played at 1.5x (contact ~0.24 s), event ratio from the trimmed clip, death at 2.`  (same subject exists on integration)
- `cb2398a78 CR-454: presentation routines complete through a fault handler (hit, lunge, shake), flash failures never stop knock-back or death;`
- `8b9d8ca11 CR-455: Home 3D look pass: antialiased leaf edges (sharpened alpha + AlphaToMask), softer sun and blob shadows, level tags on the `
- `699de6f2f CR-458: BattleFigureAnimTests: AreNotEqual has no delta overload (CS1503); use Greater on the absolute difference`
- `4cc02e80c CR-456: Home baked 3D assembly plan: 2D fallback path, GLB sources and sizes, placement list, budget (option A 11.7 MB fits 15.3 M`
- `d3f5a4537 CR-459: 3D Home device floor (3500 MB RAM and 1000 MB graphics memory on top of the tier test), development-build Home frame-time `
- `88f99518a CR-460: Baked3D size: editor builder (ASTC textures, compressed meshes, prefabs from GLBs kept outside Resources), texture postpro`
- `ec654aa59 CR-461: repair EmpireWorldDiorama.cs class header swallowed by the CR-455 edit (CS1022): DioramaLook and HomeTagLook before the or`
- `0e5109d59 CR-462: QualitySettings.antiAliasing (capital A) in EmpireWorldPilot and HomeFrameSampler`
- ... and 7 more

### `ms/ms-67-faucet-tests` (UNPORTED)

1 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/.codex/worktrees/ms-67.

- `c8aed8de8 MS-67: add relational free-gems faucet tests`

### `ms/ms-68-metagame-ui` (UNPORTED)

7 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/.codex/worktrees/ms-68.

- `c982e7240 MS-68 fix shop featured text layout`
- `bc139f074 MS-68 fix Frontier Festival text layout`
- `1b79ba964 MS-68 fit Battle Pass captions`
- `267a71654 MS-68 fit Command Circuit header and trial text`
- `c46b6cc80 MS-68 hide Home chrome behind Vanguard hub`
- `47de37434 MS-71 use approved ShopV2 popup frame`
- `4dfda9c58 MS-71 bind approved Home rail nav and HUD plates`

### `ms/ms-69-content-batches` (UNPORTED)

2 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-25. Worktree: C:/Users/zihan/.codex/worktrees/ms-69.

- `4c051e18b MS-69 prepare game content localization batches`
- `5c4a9dc50 MS-70 correct localization glossary terms`

### `mt/mt-154-st15` (UNPORTED)

2 commit(s) not matched on integration; 0 already on integration by patch id. Last commit 2026-10-25. Worktree: none.

- `0a7ae7f2c MT-154: ST-15 translations (9 keys) in the 16 non-English tables, English in en.json, test for presence, placeholders and non-Engl`
- `c8a368b6d MT-154: placeholder regex without C# escapes (the first version had an invalid string escape)`

### `wh/wh-259-ui-fixes` (UNPORTED)

4 commit(s) not matched on integration; 17 already on integration by patch id. Last commit 2026-10-25. Worktree: none.

- `9f7414ad6 WH-249 keep campaign stamina value on one line`
- `c1efe1a41 WH-249 fit shop pack description text`
- `2ea4cbc6b WH-250 bind Battle reserve rail art`  (same subject exists on integration)
- `776b1395a WH-254 show Single Sigil pity note`

### `cr/cr-446-battle-motion` (ASK FR)

1 commit(s) not matched on integration; 6 already on integration by patch id. Last commit 2026-10-24. Worktree: none.

- `f3082adb4 CR-446 fix: restore the existing BattleMotionTests.cs (I had overwritten it); the new tests live in BattleMotionV2Tests.cs`  (same subject exists on integration)

### `cr/cr-449-skeletal-prep` (ASK FR)

2 commit(s) not matched on integration; 9 already on integration by patch id. Last commit 2026-10-25. Worktree: none.

- `f3082adb4 CR-446 fix: restore the existing BattleMotionTests.cs (I had overwritten it); the new tests live in BattleMotionV2Tests.cs`  (same subject exists on integration)
- `9f9177c6d CR-453: skeleton pilot builder (barbarian, undead_pirate), dev-only battle_3d_figures override, plan section 11`  (same subject exists on integration)

## Worktrees (checked-out state)

```
C:/Users/zihan/Downloads/MyriadOfDragonsUnity                       b3d4df5b7 [cr/battle-result-art-binding]
C:/m                                                                8e02ae39c (detached HEAD)
C:/m145                                                             8e02ae39c (detached HEAD) prunable
C:/Users/zihan/.codex/worktrees/5037/MyriadOfDragonsUnity           c28138f25 [ms/codex-5037]
C:/Users/zihan/.codex/worktrees/baseline-clean                      07b015906 (detached HEAD)
C:/Users/zihan/.codex/worktrees/be-work/MyriadOfDragonsUnity        60ecaa897 [be/work-2026-10-21]
C:/Users/zihan/.codex/worktrees/cr-440                              5cea57b3b [cr/cr-454-battle-fix]
C:/Users/zihan/.codex/worktrees/f206/MyriadOfDragonsUnity           432e539de (detached HEAD)
C:/Users/zihan/.codex/worktrees/fr-integration/MyriadOfDragonsUnity 68425c5bb [ms/beta-metagame-surfaces-2026-09-29]
C:/Users/zihan/.codex/worktrees/ms-67                               c8aed8de8 [ms/ms-67-faucet-tests]
C:/Users/zihan/.codex/worktrees/ms-68                               4dfda9c58 [ms/ms-68-metagame-ui]
C:/Users/zihan/.codex/worktrees/ms-69                               5c4a9dc50 [ms/ms-69-content-batches]
C:/Users/zihan/.codex/worktrees/mt-143                              68425c5bb (detached HEAD)
C:/Users/zihan/.codex/worktrees/wh-240                              6cf8fbeff (detached HEAD)
```

Detached worktrees (`C:/m`, `baseline-clean`, `f206`, `mt-143`, `wh-240`) hold no branch. `C:/m145` is marked prunable (its folder is gone or moved): `git worktree prune` removes the record; nothing else is affected.

## My own branches today (MT)

Deleted after `git cherry` showed them ported: `mt/mt-143-closed-test-entry-points`, `mt/mt-149-test-fixes`, `mt/mt-151-pity-note-l10n`. Kept: `mt/mt-154-st15` (2 commits, not on integration: `0a7ae7f2c`, `c8a368b6d`): FR ports by hash, then it can be deleted. `mt-143` is now a detached worktree at integration `68425c5bba14d65ddeda711a26409e713be5b80c`.
