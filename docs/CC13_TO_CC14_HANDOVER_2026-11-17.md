# CC13 -> CC14 handover (2026-11-17)

Written by CC13 at the owner's request, because this session was compacted several times and CC13
made role and process slips late in the day (see section 9). Read this file, then
`docs/LOCKED_DECISIONS_REGISTER.md` (STANDING ORDERS first), then `docs/MOS_v1.1.md`. The register
wins over this file for anything it records; this file is the live queue and the "do not repeat" list.

Nothing here is verified by CC14 yet. Section 4 marks what CC13 verified against git/files/frames and
what is only reported by a room.

## 1. Role

CC = overseer/integrator, not a coder and not an artist. Vet room reports against git, files, logs and
real frames; dispatch labelled paste-ready prompts; report tersely in point form; use they/them.
Owner is a non-coder who approves ART only. The owner relays prompts by pasting (rooms do not see each
other; some rooms can be messaged by tool, names churn, verify with ListAgents).

Prompt format: ONE fenced block per prompt, first line `P### -> ROOM`, nothing before it. IDs run in
one sequence and are never reused. Last ID used by CC13: **P1468**. Next: P1469.

## 2. Seats (who does what; check before every dispatch)

| Room | Does | Does NOT |
|---|---|---|
| UX | ALL image/art design: T-poses, card art, UI art, castle pieces, rarity look boards | spell clips (HF does) |
| HF | ONLY room that generates Higgsfield clips (credits needed; owner approves) | anything else |
| AN-Tencent | Tencent Hunyuan3D meshes from cleared T-poses (free credits only) | spend, design |
| Mix-AN | Mixamo rigging, rig QA, clip windows, quadruped research, ring-fight profile entries | game repo edits |
| CU | the ONLY committer on the fr-integration worktree; builds, imports, tours (one per build, only when CC13 says GO) | tours unasked |
| FR | Unity gameplay/scene code (battle presentation, Empire scene, NPC rewards) | rebases onto integration HEAD itself |
| CR | Metagame UI presenters, layout, rarity code, camera anchors; implements what the owner approves | designing art looks |
| VS | simulation/tests in its OWN worktree (vs/battle-sim-v2 at C:\Users\zihan\Downloads\MoD_vs_battle_sim) | editing integration |
| BS | design/balance brainstorm (GPT); every reply gets a full diagnose + real benchmark before locking | locking |
| AD | audit review (GPT, prompt-only) | locking |
| ST | story/lore (GPT); does not reliably have the story bible, verify | locking |
| WH | docs/audits/specs (Cursor) | |

**Owner protocol (restated 2026-11-17, register STANDING ORDERS): every NON-ART task goes through BS or
AD BEFORE dispatch to a coding room.** CC13 must not write fresh non-art specs from its own head.

## 3. Hard rules to carry (full list is in the register; these were violated or at risk)

- PLAYER HAT: UI/animation is not done until CC13 has looked at a real 1920x1080 frame of the built game.
- LANDSCAPE 1920x1080 only. Never portrait.
- Asset audit BEFORE asking anyone to generate art (violated twice).
- No credits/spend without owner approval; never enter credentials; downloads need explicit permission.
- No EditMode runs except the owner's one-time exception for VS's simulation (done; do not repeat without asking).
- One Unity process at a time. Unity must exit after batch runs (CU left a stale one running today).
- CU only committer on fr-integration; no interactive git (never `git add -p`).
- Tour only on CC13's GO; delete the copied game right after frames are captured (disk hygiene;
  location ledger in docs/CC13_FILES_CREATED_LEDGER.md).
- Frozen: PlayerProfile.cs, SaveSystem.cs, SaveMigration.cs, SaveManager.cs, SaveSystemTests.cs;
  MatchResult, OnMatchCompleted, GameBootstrap.Instance, SetBattleCanvasVisible.
- Modest/opaque outfits for figures. Rarity = name-plate colour (locked palette 7 star:
  1 #9499A2, 2 #87C89E, 3 #4C8BD8, 4 #6B4398, 5 #EBBF39, 6 #DF762B, 7 #FFEB96).
- Conversation is not the system of record: every owner constraint goes into STANDING ORDERS the same turn.
- Do not agree blindly with the owner or BS: give an honest review.

## 4. State at handover

Integration build in use: **55a710a75**. Tour of it (21 frames) is at
`C:\Users\zihan\.codex\ROOM_BRIEFS\tourbuild_55a7\tour_out\` (copied game already deleted). The tour
hangs after `17_Spells` (CU's b4e85a317 auto-LEAVE+watchdog did not fix it). Build size reported by CU:
1,241.97 MB on disk (1,118.57 MB parsed).

### Verified by CC13
- Commits exist and match claims: 463c71ae5 (Castle S1-S3 fragments removed, stage 5 -> S4), 5add471ba,
  023eabc1d, 5782e2bae (FR NPC encounter rules/tests), VS 244a45ff2/1004f0ab2/e884dcd9f/44ab0b9fb
  (harness + docs in VS worktree), Mix-AN rig files in `C:\Users\zihan\.codex\AN_OUT\AN89\rigged`.
- Castle repaired S1-S3 (UX P1440 folder, `...\f206\...\TO_REVIEW\UIUX_REWORK\P1440_CastleFix\`) are clean
  (specks only). S5 is blurry and its source is shredded: **beta decision: stage 5 and levels 25+ stay on S4.**
- Frame review of 55a710a75 found UI misalignment on Deck/Cards/Formation/Shop/Home (list in P1450,
  below). CR says fixes are committed on `cr-1431` (cd388e242, 606c78043, 74e9742e4, f8549273c) but
  NOTHING is verified by frame. Home still shows the old tilted floating-island map in that build.
- Spell clips: all 36 encoded and registered (12.09 MB). Spell RULES are not settled.

### Reported only (unverified)
- Mix-AN: four humanoids rigged in the Mixamo viewer (fire_mage, glowing_sword_warrior,
  frost_enchantress, cult_devotee `_premium_v2`); Unity has NOT accepted them yet (owl_keeper was
  rejected once). Haroth v2/v2b bounced 4x on Mixamo; v2c T-pose accepted by CC13 (see queue).
- CR fixes listed above. FR NPC scene work not built.

## 5. Live queue (what each room holds RIGHT NOW). "Sent" means CC13 believes the owner pasted it; verify.

| ID | Room | Task | Status |
|---|---|---|---|
| P1454/P1459 | VS | Simulation + 4 follow-ups | DONE, results vetted (docs in VS worktree `docs/BATTLE_REDESIGN_*`) |
| P1467 | VS | Simulate BS grid: spell warm-up clashes 1-3, Avatar HP x2/2.5/3 x unit HP, overtime tick 18, cap 28, Ch1 AI limits | NOT YET PASTED (owner) |
| P1455 | CU | Kill stale Unity | DONE (CU stopped PIDs) |
| P1457/P1462 | CU | Import UX castle S1-S3 (NOT S5), compile gate, build, report stamp+size | pasted? verify |
| P1464 | CU | Import 4 new rigged humanoids (Humanoid check), register `*_premium` ids | queued after P1457 |
| P1451 | CU | Fix tour hang after 17_Spells | HELD pending BS/AD review or owner "send it" |
| P1456 | FR | NPC reward numbers + claim flow; finish P1443 scene (walk, marker, tap/detail/ACCEPT, toast, tests) | IN PROGRESS: rules+tests committed, scene flow not built |
| P1450 (v2) | CR | UI alignment fix list (Deck/Cards/Formation/Shop) with BS metrics | sent as v2 (ID reused: a violation); CR reported 5 items NOT fixed: Formation ring centring (needs [FORMATIONALIGN] tour log), Cards left portrait fill (UX call), Active Deck row 2, build stamp over Shop, shared card-metrics class |
| P1458 | UX | Castle S5 sharp + edge cleanup | UX reply: S5 cannot be cleaned; treat as dropped for beta |
| P1463 | UX | Haroth simplified-crest T-pose | DONE (v2c delivered) |
| P1466 | UX | Rarity colour-BACKGROUND options A-D (rising glow / spotlight / tint+rays / arch niche), boards for owner | **NOT YET PASTED** (replaces a withdrawn mistaken P1466 to CR) |
| P1468 | AN-Tencent | haroth_premium_v2c mesh from `AN_IN\AN89\haroth_premium_TPOSE_v2c.png`, 1 free credit (account D) | **NOT YET PASTED** |
| P1465 | Mix-AN | griffin Unity-ready export, quadruped inventory, loop windows for 4 new humanoids | sent? verify |
| P1461 | BS | spell/battle review | DONE (reply vetted, adopted as simulation grid) |
| P1420 | BS | close five design gaps | OPEN |
| P1412/P1415/P1416 | BS | fold owner v2 answers into the redesign | OPEN |
| P1443 | FR | original NPC job | superseded by P1456 |

Idle rooms (nothing to give): HF (all clips done), ST (waits for owner's native-reader check),
AN-Tencent until P1468.

## 6. Open owner decisions

1. **Rarity on tiles with no name (Active Deck, Formation hand):** owner now wants a colour BACKGROUND behind the figure, designed, several options (UX board, P1466). Option "6px line only" and "line + star number" were shown by CC13 mock (scratchpad, not authoritative). Note 5-star and 7-star yellows are close.
2. **Target battle length:** 1 tick = 2.9 s; today ~8 ticks (~23 s); owner said "can't even battle 3 min". BS recommends 24 ticks (~70 s), hard cap 28, overtime tick 18; VS: HP is the lever (x3 gives ~26 ticks but 12-33% stalls). 3 minutes is not reachable with the levers tested.
3. **Weak-spell cooldown 1 vs 2 ticks:** VS shows negligible difference; CC13 intended to lock 2 ticks (BS also says min 2). Not written to the register yet.
4. Spell/battle rules slice for the beta (caster telegraph + hero-trigger visuals vs post-beta).
5. P1451 tour hang: send now or review first.
6. Card/figure mismatches (11-16 in rarity 1-4): card art follows figure (CC13 recommendation), awaiting owner.
7. Dragonqueen final evolution pilot approval; fire_mage bare chest (keep, CC13 rec); Starveil Fae sheer midriff (keep); haroth v2c sweetheart neckline shows some chest (owner to say if modest wanted).
8. Malay/Indonesian native-reader check for ST text.
9. 8 other new-character candidates.

## 7. Locked today (all in the register; summary)

PLAYER HAT; legendary ultimates; HF-only clips; special skill = full-screen clip + battle pauses; gang
fight rules; one tour per build by CU; dragon_rider v3 approved; disk hygiene; build slimness;
Empire wandering NPC rewards (numbers REVISED by CC13 2026-11-17: 60 min dwell, 4 h cooldown after
claim, weights 50/35/15, first claim Small then 75/25, Gold cap 300 enforced, NO Gems in closed beta;
BS's "% of daily baseline" figures are unverified - 2,850 Gold/3,200 Materials appear nowhere in docs/);
UI alignment spec adopted as targets with corrections; final evolution = chase form; Tencent credits
refill; 4 new characters; owner direction v1/v2 (cooldown-driven spells, HP up + resistance, Energy for
reinforcement, caster ring glow); non-art goes through BS/AD.

The register edits are UNCOMMITTED in the main checkout (branch cr/battle-result-art-binding, many other
dirty files from other seats). CC13 did not commit them to avoid sweeping up others' changes. CC14: decide
how to land them (ask owner/CU).

## 8. Where things live

- Room briefs and tour frames: `C:\Users\zihan\.codex\ROOM_BRIEFS\` (only frame folders kept).
- Everything CC13 writes outside the repo: `docs/CC13_FILES_CREATED_LEDGER.md` (keep it current).
- Card art reference: `docs/REFERENCE_CARD_ART_INDEX_2026-11-17.md`. In-game card art =
  `Assets/Resources/CardArt/*_logo.jpg` (full illustrations with backgrounds) and
  `Assets/Resources/UI/CardTiles/V1/card_tile_art_*_v1.png` (POC cards only). The Deck frame shows figures on
  navy with no artwork background, so the deck is fed by something CC13 could NOT identify: ask CR
  which file feeds each tile before designing the rarity background.
- Mix-AN: `AN_OUT\RIG_QA.md`, `RIG_P1460.md`, `frames_P1460`, `AN_OUT\AN89\rigged`.
- Spell/battle design: docs BS32, BS33_COOLDOWN_SPELL_MODEL, BS33_SPELL_AND_BATTLE_REDESIGN_V2; VS results in
  the VS worktree `docs/BATTLE_REDESIGN_V2_SIMULATION_2026-11-17.md`, `..._HP_TRACE_...`, `..._FOLLOWUP_P1459_...`.
- NPC rewards: `Assets/Resources/Config/empire_encounters.json`, `Assets/Scripts/Empire/EmpireEncounterSystem.cs`.
- Worktrees: fr-integration at `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`; cr-1431 at
  `...\worktrees\cr-494`; VS at `C:\Users\zihan\Downloads\MoD_vs_battle_sim`.

## 9. Mistakes CC13 made (do not repeat)

- Late today: designed an art look itself and sent a design job to CR; UX makes images, CR implements.
  Check the seat table before every dispatch.
- Reused the ID P1450 ("v2") and "P1466" twice; IDs are never reused.
- Asked UX/HF for NPC art without auditing existing NPC sheets; asked AN-Tencent for a duplicate haroth credit.
- Built rarity mock composites that were wrong/misleading (composited full illustrations that the deck does not use).
- Claimed alignment fixes before any frame verified them; said S5 was clean from alpha stats while it had holes.
- Stale handoffs (tour copy of build never confirmed deleted until the ledger); one `rm` blocked by a safety check.
- Skipped the BS/AD step for non-art specs (P1443/P1450) until the owner restated the protocol.

## 10. First actions for CC14

1. Read the register STANDING ORDERS and PENDING DISPATCH (the PENDING table is stale since Aug; section 5 above is the live queue).
2. Confirm with the owner which of the NOT YET PASTED prompts were sent (P1466, P1467, P1468, P1451 decision).
3. Verify CU's build after P1457 (stamp, size, Unity exited), then ask the owner for a single GO for one tour; look at frames at 1920x1080; send CR the real misalignment list with frame paths.
4. Get BS to close P1420/P1412/P1415/P1416; when VS P1467 numbers arrive, vet them and bring the owner only the battle-length and spell-slice decisions.
5. Keep every room fed; none idle (CR is waiting on frames; Mix-AN waits on Unity acceptance).

## 11. Leftover sweep done by CC13 at handover
- Deleted the remaining ~50 MB of game files in `ROOM_BRIEFS\tourbuild_55a7` (frames kept) and `ROOM_BRIEFS\hf_refs`. No Unity/game process running at that moment.
- Uncommitted: register edits (STANDING ORDERS rows for non-art protocol, NPC numbers row, UI alignment row), this handover, the ledger update. Throwaway mocks only in the Claude scratchpad.
- Old trees not CC13's: `Downloads\fr-1198` is FR's LIVE worktree (branch fr-1395-rebase, HEAD 5782e2bae, ~89 untracked work files): NEVER delete it (CC13 earlier called it old by mistake; corrected 2026-11-17). `Downloads\cu-p763` was verified useless (clean, its 2 unique commits patch-equivalent to integration) and removed with git worktree remove on 2026-11-17. `Downloads\MoD_vs_battle_sim` is VS's live worktree.
- Chat content with no file home before this handover: the exact text of prompts P1450-P1468 lives in the conversation only. Prompts NOT yet pasted by the owner (P1466 UX rarity boards, P1467 VS grid, P1468 AN-Tencent haroth mesh) are summarised in section 5; CC14 should re-write them from section 5/6 and the register if the owner needs them re-issued, with NEW IDs (P1469+).


---
# SECOND-ROUND ADDITIONS (CC13, same day, after the owner passed the prompts to the rooms)

## 12. Status update: prompts were passed, replies are coming

The owner says all outstanding prompts have now been passed to the rooms and replies exist; the owner will
paste each room's reply to CC14. So section 5's "NOT YET PASTED" rows (P1466 UX, P1467 VS, P1468 AN-Tencent)
should be treated as SENT, results unknown. Whether P1451 (tour hang) was sent is unknown: ask.
Exact text of every prompt from P1411 to P1468 (last version of each ID) is in
`docs/CC13_PROMPT_ARCHIVE_P1411_P1468.md`. Two IDs were issued twice: P1450 (v1 to CR, then v2) and
P1466 (a mistaken first version to CR, withdrawn; the UX version is the real one). Only the final text is archived.

## 13. How to vet each room's reply when the owner pastes it (do NOT accept at face value)

Channel discipline: reply on the channel it arrived on; a paste from the owner is "room X said" - verify the room from content.
- **UX (P1466 rarity boards, P1458 castle):** open the files; check the boards use the SAME real figures across all 7 tiles, a dark figure on 4-star purple stays readable, 5-star vs 7-star yellows are distinguishable, no letters/badges, not cluttered. Bring the owner only the boards to pick from; do not pick for them. Castle: S1-S3 accepted already; S5 dropped for beta (stage 5 stays on S4).
- **VS (P1467):** check HEAD before/after, `error CS` absence, a table per cell (avg ticks and seconds at 2.9 s/tick, p90, stall rate, draw rate, cap rate, Ch1 clear time, per-rarity win rate). Reject round numbers that smell like harness artefacts (the exactly-3.00 kills was real but design-driven). VS runs in its own worktree; Unity must be released afterwards (check Get-Process Unity).
- **AN-Tencent (P1468):** check the package exists under `C:\Users\zihan\.codex\AN_OUT\tencent_ready\haroth_premium_v2c` (15k tris), credits left, account D only, nothing spent. Then Mix-AN rigs it (Mixamo bounced 4x on the previous crest/wings versions).
- **Mix-AN (P1465/P1464 context):** griffin export settings written to a doc (scale/forward axis), quadruped inventory with beta-pool marks and Mesh2Motion vs procedural per figure, clip_windows_v3.json entries for the 4 new humanoids verified by the pose reader.
- **CU (P1457/P1462/P1464/P1451):** `git log`/`git show --stat` the hashes; build stamp and size must be fresh and different from the prior (55a710a75: 1,241.97 MB actual); confirm Unity exited; confirm castle S1-S3 replaced and S5 NOT imported; confirm the four rigged humanoids were accepted as Humanoid or list rejections. Tour only on the owner's GO.
- **FR (P1456):** NPC scene flow is the missing part (walking, pulsing marker, tap/detail/ACCEPT, toast, wallet/state transaction, tests). Check `Assets/Scripts/Empire/EmpireEncounterSystem.cs` and `EmpireEncounterTests.cs`; accept only when a frame shows the NPC and the claim works end to end. Numbers locked in the register (60 min dwell, 4 h cooldown after claim, weights 50/35/15, Gold cap 300 enforced, no Gems).
- **CR (P1450 v2):** frames, not code. Needs a tour of the new build; then judge each numbered item on a real 1920x1080 frame. Known not fixed: Formation ring centring, Cards left portrait fill, Active Deck row 2, build stamp over Shop, shared card-metrics class.
- **BS (P1420, P1412/1415/1416; P1452/1453/1461 already answered):** every BS reply needs a real WebSearch benchmark before locking; BS cannot open repo files, so check its numbers against docs/files. Open BS work: close the five gaps (P1420), fold owner answers v2 into the redesign.
- **HF/ST/WH:** HF idle (all 36 clips done; 350 credits spent; 4 weak clips accepted: cinder_lash cut short, banner_of_ashes emblem, etc.). ST waits for the owner's native-reader check (Malay/Indonesian). WH produced audits/specs only; its docs are under `docs/` (SPELL_COOLDOWN_FACTS, EMPIRE_BUILDING_LEVEL_FACTS, PLAYER_HAT_SCREEN_REVIEW, UNUSED_RESOURCES_AUDIT, CARD_ART_STANDEE_AUDIT_R1_R4_VISUAL, EMPIRE_WANDERING_NPC_REWARDS_IMPLEMENTATION_SPEC, BATTLE_FRAME_ACCEPTANCE_CHECKLIST, EMPIRE_FRAME_ACCEPTANCE_CHECKLIST).

## 14. Technical facts CC14 will need (condensed; detail is in the docs named)

- **Spells:** 36 active commander spells (AvatarSpell.cs), EnergyCost ~25-60 + CooldownTicks 3-5; tick = one clash = 2.9 s (battle_spotlight.json clashMs 2900); MaxCombatTicks=12 hard-coded; Energy +18/tick +2 per living Back-lane card, max 100, spell-only (deployment uses Resource). Commander HP 320 player / 626 enemy. Clips: `Config/spell_clips.json` (snake-case ids), `Config/legendary_skills.json` (dragonqueen=celestial_verdict, archangel=sun_lance, titan_chief=magma_rend, dragon_rider=stormchain, ancient_dragon=stonewall, abyssal_horror=seismic_swap, wolf_king=aegis_return); encoder `tools/encode_spell_clip.ps1` (STANDARD 1280x720 ~0.27 MB, LEGENDARY 1080p ~0.87 MB, 3 s, impact ~1.2 s); clip folder 12.09 MB. Special skill = full-screen clip with battle paused (owner). Gang fight/caster telegraph code is FR-1414 `38970b1b5` (rebased 55a710a75).
- **Redesign (design only, nothing shipped):** BS32, BS33_COOLDOWN_SPELL_MODEL, BS33_SPELL_AND_BATTLE_REDESIGN_V2. Owner direction: cooldown-driven spells, 3-4 slots, heroes cast, HP up + spell resistance, Energy pays reinforcement. VS facts: AI casts 0.3-0.7 spells/side/battle today, spells remove 1.5-3% unit HP, battles end ~8 ticks (~23 s), HP is the lever for length (x3 + delayed ramps ~26 ticks but 12-33% stalls), 1-tick vs 2-tick weak spell negligible, free spells let the first Firestorm wipe a lane (needs a warm-up rule: BS says no spell in clashes 1-3), Celestial Verdict decides 0/300 seeds (control also wins 100%).
- **Pipeline for characters:** UX T-pose (1254x1254, strict, modest, plain bg) -> AN-Tencent Hunyuan3D 500k -> 15k-tri package -> Mix-AN Mixamo auto-rig (25 bones/22 skin clusters; 21 clusters = Unity Humanoid rejection hint) -> CU import/bake (additive ids like dragon_rider_v3, *_premium) -> FR registration. Tencent free credits ~5 per account, refill in ~11.5 h; accounts A refilled, B/C used, D has 5. Four-legged: Mixamo is humanoid-only; Mesh2Motion (free CC0) recommended; griffin pilot rigged (Fly_Flap/Glide/Idle/Walk) and imports as Generic but needs scale/rotation fix; FR procedural creature motion (3a02ddad4) is the beta baseline.
- **Empire:** world 5760x3240 (9 ground tiles + tier pieces Castle_S1..S5, <Building>_T1..T3 at 1024x1024), pan/zoom camera 0.67/1.0/1.45x (FR c8a5e8842/e7a65f97f), configs `Config/empire_world_camera.json`, `empire_building_tiers.json`, `castle_stages.json` (levels 1/7/13/19/25; others 1/10/20), `building_close_fx.json`. Legacy Empire art (~123 MB) is removable only after a frame proves the new world. NPC sheets exist in `Assets/Resources/UI/Empire/Living`.
- **Build size:** 1,241.97 MB actual (1,118.57 parsed). Housekeeping is a standing owner order (unreferenced art parked in 0dd0ea6f1; Chapter 1 videos 119 -> 6.35 MB in 06a6cfdca).
- **Tour harness:** private copy of the build run with `-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -mod-tour <out>`; hangs after 17_Spells on 55a710a75 (Spell Library leave-confirm). CC13 ran 7 tours itself; owner has said no tours until issues are fixed and only CU runs them, on GO.
- **Rarity:** name-plate colour (done by CR, `7d9d05a32` rebased); nameless tiles open (owner wants colour backgrounds behind figures; UX boards). The game labels rarities "N star" (7 star = Godlike).
- **Cards/art sources:** see section 8; the deck's real tile art file is unidentified.

## 15. Owner's recurring frustrations (read these; they set priority)

1. Art/text alignment between UI screens is still wrong after "many times of telling": fixes must be verified on real frames. This is the top issue.
2. Rooms/CC wasting tokens (duplicate tours, asking for art that already exists, regenerating assets, repeated mistakes). Audit assets first; one tour per build by CU.
3. Disk space (CC13's tour copies once ate ~50 GB; ledger exists).
4. CC mixing up room roles (UX does imaging; HF does clips; CU does builds/tours). Check the seat table first.
5. Owner does not code: give plain decisions, ask only what the owner must decide, keep replies terse.
6. Owner wants honest review, not agreement; wants non-art work vetted by BS/AD first.

## 16. CC14 start prompt (the owner pastes this FIRST into the new room)

```
P1469 -> CC14
You are CC14, the overseer/integrator seat for Myriad of Dragons (Unity 6000.5.6f1, landscape 1920x1080 only). CC13 is handing over because its session was compacted several times and it made role mistakes.
Read in this order, completely, before replying: (1) CLAUDE.md (auto-loaded), (2) docs/MOS_v1.1.md priorities, (3) docs/LOCKED_DECISIONS_REGISTER.md STANDING ORDERS (top table), (4) docs/CC13_TO_CC14_HANDOVER_2026-11-17.md (all sections incl. the SECOND-ROUND ADDITIONS), (5) docs/CC13_PROMPT_ARCHIVE_P1411_P1468.md, (6) docs/CC13_FILES_CREATED_LEDGER.md, (7) docs/CC8_ROOM_ROLES_AND_SHOWCASE_PLAN_2026-09-14.md for room roles.
Then: tell the owner in 8 lines or fewer what you understood is open (use handover sections 5, 6, 12), list anything you could not verify, and ask the owner to paste the room replies one at a time. Vet each reply per handover section 13 before relaying or dispatching anything. Rules you must not break: non-art tasks go through BS/AD before dispatch; UX does images, HF clips, CU builds/tours (tours only on the owner's GO), you do not edit game code; never reuse a prompt ID (your first new ID is P1470); verify before locking; no credits/spend without owner approval; terse point-form replies; use they/them for people.
Do not start a tour, a build or any Unity process yourself.
```
