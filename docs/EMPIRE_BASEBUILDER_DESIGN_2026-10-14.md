# Empire base-builder design (BS-31 reply reviewed by CC12, 2026-10-14)
Source: BS-31 (arrived via the AD room). Status: PROPOSED, owner art decision D307 stands; save field needs owner + VS approval (FROZEN PlayerProfile).

## Verified against code (Assets/Scripts/Empire/EmpireConstructionRules.cs:9-23)
Real building ids (10): Castle, Barracks, Gate, Storage, TrainingGrounds, Quarry, Academy, TreeOfKnowledge, Embassy, Prison. Old saves hold ids 0-3.
BS-31 ERRORS: it listed War Room and Vein Relay as buildings (they are Vanguard activities, not Empire buildings) and omitted Gate. It named "Citadel": the code calls it Castle. Corrected catalogue below.
Also existing: ONE construction slot (a single build at a time) already exists; placement must reuse it, not add queues.

## Adopted (reasonable, matches reference)
- Snapped grid, free arrangement, move anytime, confirm/cancel, save on confirm; no rotation, no delete, no storage mode in slice 1.
- Castle FIXED (anchor). Gate FIXED (entrance, also the city edge). Eight placeable: Barracks, Storage, TrainingGrounds, Quarry, Academy, TreeOfKnowledge, Embassy, Prison. Unlock by existing level rules; no new numbers.
- Per-building record (additive, ONE new PlayerProfile field, needs approval): id, level, gridX, gridY, state(Placed/UnderConstruction/Locked). Orientation dropped (no rotation).
- Roads NOT placed by the player: NPCs follow generated paths between building anchors (keeps the walker sim; the road graph is rebuilt from anchors).
- Liveness, one loop per building: Castle window light + banners, Barracks sparring/torch, Gate torches, Storage lantern, TrainingGrounds sparring dust, Quarry dust + work, Academy rune glow, TreeOfKnowledge magic glow, Embassy banner sway, Prison torch flame. Particle budgets profiled, not guessed.
- First experience: Castle + Gate placed, rest bare; first build prompt = Barracks (it has known gameplay meaning).
- First playable slice: Castle fixed, Barracks + one more placeable, snapped move, confirm/cancel, save/load, liveness loops.
## UNVERIFIED / open
- Grid dimensions and counts (no terrain metrics yet: UX art decides tile size). Reference claims beyond Clash of Clans (State of Survival, Whiteout, AoE Mobile, RoK free arrangement) are UNVERIFIED by BS; CC12 watched the videos but did not confirm free placement.
- Particle caps; mobile readability of 10 buildings at 1920x1080.

## SUPERSEDING ADDENDUM: BS's own BS-31 reply (received after the first one), verified
Verified: EmpireBuildingRoster.cs lists EXACTLY 11 buildings: Castle, Barracks, Storage, TrainingGrounds, Quarry, Gate, Academy, Embassy, TreeOfKnowledge, Prison, GuildHall. (The 10-id construction enum omits GuildHall; the roster is the authority.) The first reply (via AD) and CC12's 10-building correction above are SUPERSEDED on the catalogue.
ADOPTED from BS (better than the first reply):
- Castle + Gate FIXED; NINE placeable: Barracks, Storage, TrainingGrounds, Quarry, Academy, TreeOfKnowledge, Embassy, Prison, GuildHall (GuildHall locate-able but entry stays unavailable while guild services are hidden).
- Save record = PLACEMENT ONLY: buildingId, gridX, gridY, reserved orientation (always Default). Do NOT duplicate level/construction state/cost. One record per building (max 11). ONE additive PlayerProfile field (FROZEN: owner + VS approval). Migration supplies a deterministic legacy layout for existing profiles; new players get bare land.
- Placement never grants anything (no level/card/Gold/deck slot); upgrade stays in the building-detail panel with the existing quote/confirm path; never show an enabled paid Upgrade on a building with no real benefit.
- Roads decorative splines; a moved building moves only its attached approach/ambient anchor; walkers never affect gameplay.
- Liveness: pooled sprite-strip ambient layers (not realtime particle systems), cull off-screen, Reduced Motion freezes to a still frame; budgets UNVERIFIED until profiled.
- First run: bare terrain, fixed Castle and Gate, ONE Barracks ghost + one instruction; first action is placement not purchase.
OPEN for the owner: D307 conflicts with the current rule "all visible buildings start at Level 1": new players may own all nine at Level 1 but see them only in the Build catalogue until placed (needs an explicit presentation/migration decision, Save behavior must not change silently).

## Unlock / build order (owner 2026-10-14: "build the buildings ONE BY ONE, unlocked by a requirement"; checked against docs and code)
FOUND in the written docs (docs/LOCKED_DECISIONS_REGISTER.md:228-232, EmpireBuildingRoster.cs:171-180):
- "Two free simultaneous construction slots (no paid slot)": CORRECTION to the earlier "one construction slot" (that was wrong).
- Barracks, Gate, Castle, Academy, Embassy are available at Phase-1 start, UNGATED by Castle level.
- Levels: Barracks/Gate max level tracks Castle level (e.g. Castle 15 -> Barracks max 15 / Gate max 13) (register:290).
- Materials ladder locked (181,500 Materials per building L1-L30); Castle/Gate prerequisites exist in code.
NOT FOUND ANYWHERE in the docs: any unlock requirement for the other SIX buildings (Storage, Training Grounds, Quarry, Tree of Knowledge, Prison, Guild Hall). The roster comment says the register "does not state a start-gate for the other 6". The owner believes a written interlock doc exists; CC12 searched docs/ and code and did not find it. Do NOT invent gates.
DECISION NEEDED (BS-32, then AD): propose the unlock requirement for those six (candidates drawn only from existing mechanics: Castle level, Barracks level, Stage cleared in the campaign, Gold/Materials already in the ladder) and the first-run order: start with Castle+Gate fixed, then place buildings ONE AT A TIME as each unlocks; placing = choosing the spot for an unlocked building, building = existing construction (two slots).

## INTERLOCK FOUND (deeper search, 2026-10-14)
Written in docs/LOCKED_DECISIONS_REGISTER.md:244-260 and 273-289, tools/seat_mailbox.md:1184, 4070-4135, code Assets/Scripts/Empire/PlayerEmpireData.cs:356-384 and EmpireConstructionRules.cs:96-115.
THE INTERLOCK IS ABOUT UPGRADE LEVELS, NOT BUILDING ACCESS: the Castle level gates how high Gate and Barracks may be upgraded.
- Barracks (milestones 1/5/10/15/20/25/30) needs Castle 1/3/7/12/18/24/30 (MinimumCastleForBarracksLevel).
- Gate has its own sparse curve, MinimumCastleForGateLevel (PlayerEmpireData.cs:356; example in register: Castle 15 -> Gate max 13).
- Castle upgrades need no prerequisite; the other buildings (Storage/Training Grounds/Quarry/Academy/Tree of Knowledge/Embassy/Prison) have NO coded Castle prerequisite in TryStart (only Castle/Barracks/Gate are handled there) and no written one.
- DAY-1 RULE (EmpireBuildingRoster.cs:45, mailbox 4077): "all visible at Level 1, upgrade-gated, NOT access-gated". Embassy/Prison/GuildHall levels default 1 (VS commit 7d99e23); copy "STRUCTURE LEVEL n" shipped (e499838).
- Two construction slots; timers 30-60 min (T1-5) up to 7-14 d (T26-30); Materials ladder locked; ~6.7 months core spine with 2 builders.
CONFLICT with owner D307/D310 ("build one by one, unlocked by a requirement"): the Day-1 rule makes every building available from the start. The owner's new rule REPLACES Day-1 for access. It adds an ACCESS gate (new); it must not touch the locked upgrade interlock tables, costs or timers.

## BS-32 access unlocks (received 2026-10-14, reviewed by CC12) - PROPOSED, AD review pending
Order and gates (BS): Castle, Barracks, Gate = start. Quarry: Castle Lv2 + clear 1-1. Storage: Castle Lv3 + clear 1-3. Training Grounds: Barracks Lv5 + clear 1-6. Tree of Knowledge: clear Chapter 1. Academy and Embassy: available at start, NOT forced in the tutorial. Prison: Gate Lv3 + clear 2-3. Guild Hall: Castle Lv10 + complete Chapter 2 (entry stays hidden/unavailable while guild services are off). No gate uses Gems, Permits, purchase or time-skip; construction speed-up must never bypass a gate.
CC12 CHECKS:
- Gate Lv3 is a real paid milestone (PaidGateMilestones 3,6,9,...) and the code already ties Gate level to chapter (GateLevelForChapter: Ch2 -> Gate 3): consistent.
- Barracks Lv5 is a real milestone (1/5/10/15/...): OK.
- RISK: Prison and Guild Hall need Chapter 2 content; the beta is Chapter 1 only, so those two would never unlock in the beta. Treat them as "visible but locked: requirement shown" in beta.
- INCONSISTENCY: BS says Quarry/Storage effects are "not implemented", the roster says Quarry "Fully functional" (sole passive Materials producer) and Storage "Fully functional". UNVERIFIED which is true in running code: needs a code check before any copy promises an effect.
- BS first-30-minute claims are UNVERIFIED against construction durations (30-60 min at T1-5), so a Quarry/Storage placement does not finish inside the first 30 minutes anyway.


## AD-19 review and CC12 decision (D313) - table LOCKED with changes
CODE CHECK (settles the dispute): quarryLevel and storageLevel exist and are saved (PlayerProfile.cs:182-184) and read/written by EmpireBuildingRoster.cs:70-91, but NOTHING in Assets/Scripts/Empire (PlayerEmpireData and the rules) applies a production or capacity effect from them. So BS is right: Quarry and Storage have NO running effect in this build; the roster's "Fully functional" is design intent, not shipped behaviour.
LOCKED: all BS-32 gates as proposed (Castle/Gate/Barracks start; Quarry Castle2+1-1; Storage Castle3+1-3; Training Grounds Barracks5+1-6; Tree of Knowledge clear Ch1; Prison Gate3+2-3; Guild Hall Castle10+Ch2; Academy and Embassy at start, not forced).
CHANGES (AD): (1) any building with no real effect in the beta (Quarry, Storage, Academy nodes, Embassy, Prison, Guild Hall) shows an honest line in its detail panel: "No gameplay bonus in this beta yet." and never implies production, capacity or hidden rewards; (2) Prison and Guild Hall are VISIBLE BUT LOCKED with the requirement shown ("Available in Chapter 2"), no fake timers and no upgrade-path preview; (3) Tree of Knowledge is reachable in the beta (Chapter 1 exists); (4) next building is shown as a silhouette after its predecessor gate is cleared; (5) academy/embassy must not be pushed in the tutorial.
Open (not blocking): Quarry/Storage effect design is a separate decision (BS-33), outside this table.
