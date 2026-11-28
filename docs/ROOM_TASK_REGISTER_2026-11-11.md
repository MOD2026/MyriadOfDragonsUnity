# Room task register (CC13, 2026-11-11, replaces ROOM_TASK_REGISTER_2026-11-09)

Integration worktree: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity. Latest toured build: 8c9f57c1a (tour 18). In the CU build now: 0576d9354 (CU-276 a,b,c).
Status words: ON SCREEN = seen working in a tour. APPLIED = committed on integration, not yet seen. HANDED = room delivered, not yet applied. OPEN = room is working. NOT STARTED.

## CU (build/apply)
| Task | What | Status |
|---|---|---|
| CU-276 | FR-395 (32f35f53a), CR-612 (76a41e937), CR-613 (0576d9354) applied; FR-396 (81e8598d7) NOT in it (addendum arrived late) | APPLIED, build running, then tour 19 |
| CU-277 | FR-396 + whatever is handed over | NOT STARTED, waits for my GO after tour 19 |

## CR
| Task | What | Status |
|---|---|---|
| CR-608 | Battle slot alignment | ON SCREEN (offSlot=0) |
| CR-609 | Result, Deck, Quests day labels | ON SCREEN, side effects fixed in CR-612 |
| CR-610 | Vanguard band, plaques, slot table | ON SCREEN (band judged ugly -> CR-612) |
| CR-611 | Tavern strings bound to StringTable | APPLIED (CU-273b) |
| CR-612 | Quests CLAIMED/DAY, Deck stats, Vanguard crop, [TOUCH] audit | APPLIED (CU-276b), not yet seen |
| CR-613 | Expedition buttons and history table | APPLIED (CU-276c), not yet seen |

## FR
| Task | What | Status |
|---|---|---|
| FR-392 | Home plate sizing + chip row + enemy position | ON SCREEN (names/chips fixed; enemies still invisible) |
| FR-393 | Home ground/prop art | ON SCREEN (patches wrong, props=0) -> FR-395 |
| FR-394 | Vein Relay + War Room first pass | ON SCREEN (partial) -> FR-396 |
| FR-395 | Enemy render zero-size fix, patches below plates, props fallback | APPLIED (CU-276a), not yet seen |
| FR-396 | Vein Relay intro layout, War Room cards | HANDED (81e8598d7), waits for CU-277 |

## WH
| Task | What | Status |
|---|---|---|
| WH-361 | Chat, Settings, Story, Events, Shop small fixes | ON SCREEN (small); screens 6-7 re-run |
| WH-362/363 | Guild Hall, World Map, building sheet | APPLIED (CU-275d), not yet seen as a whole |
| WH-365 | Expedition | ON SCREEN, NOT FIXED -> replaced by CR-613 |
| (open) | WH has no open task now | needs a new brief |

## ST
| Task | What | Status |
|---|---|---|
| ST batch 1 LISTINGS | 10 public-listing locales | HANDED, public-release draft only (closed test uses en_closedtest) |
| ST batch 2 UI_KEYS | collection chips + Tavern keys, 17 locales | HANDED; tavern.upgrade_unlock still to add |
| ST batch 3 TUTORIAL | 21 strings, 17 locales | OPEN |
| ST extra | closed-test listing for 14 more locales | OPEN |

## Me (CC13)
| Task | Status |
|---|---|
| Tours + evidence (tour 12..18 saved under ROOM_BRIEFS/tour_2026-11-11) | ongoing |
| DEC1 lane plan, UI quality targets, ST input bundle | DONE (docs/) |
| First-run tutorial capture on a fresh profile | NOT STARTED |
| Avatar 3D body decision (ship 2D portrait) | OPEN decision |
| Android build + size measure on final HEAD | NOT STARTED (after UI freeze) |
| Stale docs (OWNER_FEEDBACK_TRACE FR-353 NPC claim) | OPEN |

## GPT rooms
| Task | Status |
|---|---|
| BS UI benchmark | DONE, proposed targets only (docs/UI_QUALITY_TARGETS_2026-11-11.md) |
| UI Home art (ground + props) | DONE, owner approved, bound in FR-393 |

## Owner-only (risk for Dec 1)
- Host legal pages (privacy, terms, delete-account).
- Release keystore + Play Console steps.
- Transparent consent logo file.
- Approve/replace any new art.

## DEEP PENDING AUDIT (CC13, 2026-11-11 evening)
A. Big tickets: (1) Battle+Formation on Plate_Final, old fallback removed = CR-615 (in CU-280, unseen); (2) enemy units invisible on red board = FR-400/402 (6th attempt, in CU-280, unseen); (3) 3D animated Lady = FR-401 (in CU-280, unseen); (4) figure skeleton animation = BLOCKED on owner Mixamo rigging of 9 starter figures (docs/MIXAMO_SHORTLIST_2026-11-11.md); (5) old 2D approved plates still drawn on Battle HUD/Formation avatar block/lane plaques/backdrops (list in CR-615 report) + other screens not audited (CR-616); (6) Home world flat: props small, banner overlaps CASTLE plate (FR-400 asked).
B. Round C feedback unverified: C1 ToS page (CR-581), C5 Avatar back dead buttons (CR-582), C11 Command Circuit opens old battle scene (CR-584), C15 tutorial per Vanguard mode (ST-7/CR-584), C16 3D Spell Library (UX-208), Round A 16/17 guild/embassy/donations vs mock, NPC workers (AN-77) -> CR-616 audits.
C. Quality: [ALIGN] ~320 (was 345), [TOUCH] undersized=73 (<56 px) -> WH-366, Vanguard crest over 'MISSIONS & CARGO', Expedition blank history row + REWARDS clip, Vein Relay/War Room partial, first-run tutorial never captured on a fresh profile.
D. Release: Android size unmeasured since Lady FBX (6.6 MB) + Plate_Final (3.8 MB) + ground art (base module was 192.5 of 200 MB) -> CU-281; EditMode suite not run for days, several stale tests; no store screenshots/feature graphic/icon in repo; ST-303 tutorial strings, ST-304 closed-test listings 14 locales; stale docs (OWNER_FEEDBACK_TRACE says NPC walkers IN BUILD: false).
E. Owner-only: Mixamo rigging, legal pages hosting, release keystore, Play Console steps, transparent consent logo, tester recruitment.
