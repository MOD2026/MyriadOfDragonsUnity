# Beta blockers (CC13, 2026-10-16): what stops a playable DEMO review build, and who clears it

Rule (D7/D8): review builds are the DEMO variant (Builds\Windows64Demo); no screen shows "not available" or an empty panel; store blockers (AAB size, keystore, server authority, privacy forms) do NOT block a review build.

## A. Build blockers (act now)
| # | Blocker | Owner | Clear |
|---|---|---|---|
| A1 | Last build FR-71 is stale (HEAD 4cf1493e); nothing since is playable | FR | FR-75 now (interim build), then a second build after the last binds |
| A2 | Unity contention: CR/WH captures and FR build share one Unity | CC13 rule | during FR-75 no capture runs (stated in the prompts) |
| A3 | Two code rooms in one tree break each other's compile | CC13 rule D433 | in force; WH narrowed |
| A4 | MS room cannot write the repo | owner (optional) | MS out; binds moved to CR/WH (D426) |
| A5 | ~500 Unity-rewritten .meta files dirty the tree | CU | do NOT commit them; CU restores after the build (CU-54) |

## B. Screen gaps (screens not yet at their mock)
Landed with captures: Landing, Building sheet, World Map (selected-node state unseen), Lineup board, Guild (landing/members/rankings/donations/embassy), Settings, Quests (partial), Shop (Packs ok, Supplies partial).
In progress: Cards+Evolution, Deck, Battle Result (CR-170), War Room, Memory Expedition (CR-168), Quests rebuild, Tavern (CR-172), Campaign (WH-76.1), Story, Chat/Mail (WH-76).
Cut, unbound: Command Circuit, Vein Relay, Frontier/Activities hubs, ExpeditionScreens, AcademyResearch: not in the next build (their screens show the existing look); queued after.
Parked: Guild Expedition (destination mock vs objectives data) until a demo-only rebuild (D438); Empire ground extension (skipped for beta).

## C. Design blockers for BS/AD (BS-63 / AD-45): beta default already chosen so nothing waits
| # | Question | CC13 beta default (applies unless BS/AD/owner overrule) |
|---|---|---|
| C1 | Daily Login: service has 6 days, mock UX73 shows 7 (Day 7 laurel chest) | keep 6 cells in the SERVICE (LoginWellCount = 6, DailyLoginQuestsService.cs:22). UPDATED 2026-10-18: the review-build kit draws a laurel "Day 7" frame on the cycle's last (6th) day, so the screen shows a Day 7 medallion over a 6-day cycle: owner to decide 6 or 7 before the public beta |
| C2 | Settings: mock has Music/Effects volume sliders; game has one Audio on/off | show the single on/off toggle; no dead sliders |
| C3 | Settings language chips: nothing reads the language | show only "More languages soon" |
| C4 | Guild Expedition: mock = destinations with ASSIGN/ENTER; data = objectives + milestones | screen parked and hidden in the review build; rebuilt later demo-only |
| C5 | Login: Email/Facebook (owner 2026-10-13) vs Apple/Google store rules; Facebook logo usage | landing shows the existing Continue only; provider buttons not built; Facebook glyph left blank |
| C6 | Empire expansion (BS-61 provisional): not needed for the review build | not built; revisit after the build |
| C7 | Premium card animation policy (D431/D432) | pilot after the build; static fallback ships |

## D. Store blockers (not for the review build; tracked)
AAB 277 MB vs 200 MB (card.png 64 MB + legacy Empire terrain 47 MB + Chapter 1 clips in Resources), debug keystore, device-clock Daily Login (D3), account deletion/export and UGC report/block contracts fail-closed, privacy policy and Data safety forms, real-phone test never done.

## B2. Screen-by-screen status vs the owner's 63 screenshots (CC13 audit 2026-10-16, code references of each 3D kit + captures opened)
BOUND with a capture: Landing, Building sheet, World Map (selected-node state unseen), Lineup board+panels, Guild landing/members/rankings/donations/embassy, Settings (review trims), Campaign, Story, Chat, Mail, Quests (partial: rows not yet on the blank kit), Shop Packs/Supplies (ShopV2, not Shop3DV1 by decision), Friends, Battle Pass, Avatar (partial), Spell Library (partial), Empire home chrome (CR-167).
IN QUEUE: Cards+Evolution, Deck, Battle Result (CR-170, Result3DV1 has 0 code references), War Room + Memory Expedition (CR-168), Quests rebuild + Tavern (CR-172, Tavern3DV1 has 0 references).
ORPHANED until now (kits cut, 0 code references, nobody assigned after MS left): Command Circuit (CommandCircuit3DV1), Vein Relay / Cargo (VeinRelay3DV1), Activities hub (ActivitiesHub3DV1), Academy research (AcademyResearch3DV1); Frontier hub partial (FrontierHub3DV1: 1 file). -> WH-77 / WH-78 issued.
PARKED: Guild Expedition (hidden in review build), Bazaar (gated, no demo), Tutorial cues (no mock), Empire ground extension (skipped).
