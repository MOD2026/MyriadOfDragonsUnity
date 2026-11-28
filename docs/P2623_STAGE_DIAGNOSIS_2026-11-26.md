# P2623 - diagnosis of the P2622 outliers, pacing sensitivity, tutorial route

Base: integration `c8e6d0943` (P2622). Harness = P2618/P2622 (real BattleController, V2 rules, `BattleV2Config.ApplyForMatch`, real `AdaptiveEnemyHp.Capture/Compute`, dry-run player policy). Pacing as P2622: Castle = Avatar = Barracks = 2 + floor(0.4 i), card level i. 40 seeds per cell. No balance number changed. Raw rows: `docs/p2623_rows/` (`diag.tsv` per seed, `trace.tsv` = every adaptive dry run of every seed, `sens.tsv`, `diag_stages.md` = decks, bands, trickle schedules).

## Mechanism that explains all three outliers (measured, from `trace.tsv`)
The enemy deck is a **static list per stage** (CampaignMapPresenter; no seed rule; stages 2-4 to 2-21 use a stride-3 pool rule by stage index, 2-1 to 2-3, 3-21 and 3-29 are fixed lists). The enemy Avatar HP is **not** data: `AdaptiveEnemyHp.ComputeV2` runs up to 6 dry fights per match and searches for the HP that gives a player WIN inside a clash window (**36-40 clashes**; **5-7** for 1-1..1-3; `AdaptiveEnemyHp.cs:168`). When it cannot, it keeps the "best attempt" (a win beats a loss) and only logs a flag. The first dry fight is the 12-clash probe with 100000 HP (always a loss); the rest are the search.

## (1) Stage 2-2 vs 2-1 / 2-3 (same band: chapter 2, Veteran, enemy unit HP x4, enemy damage x0.8, StartUnits 0, refills at clash 8/16/24/32, enemy skill level 2; the beta row targetClashes 14/14/15 is not used under V2)

| stage | enemy deck (ATK/HP cost, skill at L2) | sum ATK / HP / cost | win | median clashes | enemy Avatar HP (min / median / max) |
|---|---|---|---|---|---|
| 2-1 | zombified_captain 2/5 c2 Shield, eastern_sorcerer 2/5 c2 Mend, corrupted_warrior 3/5 c1 Hex | 7 / 15 / 5 | 40/40 | 20 | 444 / 506 / 1083 |
| 2-2 | undead_pirate 4/8 c2 Hex, goblin_shaman 3/8 c3 Mend, elf_wanderer 3/8 c3 Strategist | 10 / 24 / 8 | **22/40** | 26 | 276 / 514 / 602 |
| 2-3 | persian_princess 3/8 c3 Strategist, conquistador 3/8 c3 Shield, owl_keeper 4/10 c3 Mend | 10 / 26 / 9 | 37/40 | 20 | 276 / 276 / 505 |

- All 18 losing seeds of 2-2 lose **every** dry fight, including at the floor Avatar HP 276 (the tier floor): 18 of 18 (2-3: 3 of 3; 2-1: 0 losses). The search cannot go below the floor, so it keeps the lowest-gap loser (551 / 589 / 526), and the live fight loses the same way (the live match replays the dry run). In 2-2 **0 of 40** seeds win on the first search step; in 2-1, 6 of 40 do.
- What differs on paper: 2-2 has the most attack per Resource of the three (undead_pirate 4 ATK for cost 2, with the x4 HP) plus Mend and Strategist (Resource) together at skill level 2; the deck is +43% ATK and +60% HP over 2-1. 2-3 is stronger on paper, yet the same player wins 37/40 there. I did not run an ablation, so which card decides it is **not proven**. The measured fact: the starter deck cannot beat the 2-2 units even against a floor-HP enemy Avatar in 18 of 40 seeds.
- Seed dependence is through the **player's hand**, not the enemy: the enemy deployed set is identical in 40 of 40 seeds. The player deployed set `archer_elf, bunny, cleric, fox, goblin_caster, novice_knight, warrior` (29 seeds) wins 13/29 on 2-2 but 29/29 on 2-1 and 26/29 on 2-3; the other three player sets win 9/11 on 2-2.

## (2) Stages 3-21 and 3-29 (band chapter 3: Master, enemy unit HP x3, damage x0.7, StartUnits 0, refills at 8/16/24/32, enemy skill level 3)

| stage | enemy deck | win | median clashes | median Avatar HP left | enemy Avatar HP (min / median / max) |
|---|---|---|---|---|---|
| 3-20 | hooded_rogue 5/10 c4 Hex, wood_wizard 3/8 c2 Mend, conquistador 3/8 c3 Shield | 40/40 | 20 | 84% | 1284 / 1365 / 1395 |
| 3-21 | snake_archer 2/3 c1 Hex, corrupted_warrior 3/5 c1 Hex, iron_dragon 3/8 c3 Shield | 40/40 | **37** | 20% | 1684 / 3369 / 3490 |
| 3-22 | cursed_soldier 3/5 c1 Hex, elf_wanderer 3/8 c3 Strategist, shaman 4/10 c4 Mend | 40/40 | 19 | 100% | 1264 / 1434 / 2869 |
| 3-29 | archer_dragon 6/13 c5 Hex, ogre 4/10 c3 Shield, elf_wanderer 3/8 c3 Strategist | 40/40 | **10** | 100% | 598 / 662 / 1324 |

- **3-21 is the one stage that behaves as designed.** The V2 window is 36-40 clashes; its search lands a won fight inside it in 31 of 40 seeds (seed 1: 3423 HP, 38 clashes, win, no flag). Its enemy is cheap and light (cost 1+1+3), so a winning HP inside the window exists. The 20% HP left and the 25 one-star wins are what a 36-40-clash fight costs the starter deck.
- **The other stages are the ones outside the design.** Matches won inside 36-40 clashes over the P2622 rows: chapter 1 142/480 (30%; 1-4, 1-7, 1-12 above half), chapter 2 **56/840 (7%, no stage)**, chapter 3 96/1200 (8%, only 3-21). Elsewhere the search meets a cliff (3-29 seed 1: 2647 HP loses at 31 clashes, 1324 loses at 31, 662 wins at 10) and keeps the winning best attempt, so the fight is short (10-21 clashes) and flagged out of window (a log warning only).
- **3-29:** median 10 clashes because the winning attempt is at 598-662 HP (about 1/5 of 3-21's HP) and ends at clash 10; the next step up loses at clash 31. Same mechanism as the other short stages, at the extreme.

## (3) Pacing sensitivity (offset on Castle/Avatar/Barracks; card level and skill level fixed; 40 seeds)

| stage | -2: win / median clashes / median HP left | 0 | +2 |
|---|---|---|---|
| 1-3 | 40/40 / 35 / 100% | 40/40 / 35 / 100% | 40/40 / 29 / 100% |
| 2-1 | 40/40 / 20 / 97% | same | same |
| **2-2** | **22/40** / 26 / 53% | **22/40** / 26 / 53% | **22/40** / 26 / 53% |
| 2-3 | 37/40 / 20 / 77% | 37/40 / 20 / 77% | 40/40 / 20 / 85% |
| 3-20 | 40/40 / 20 / 84% | same | 40/40 / 20 / 86% |
| **3-21** | 40/40 / **37** / **20%** | 40/40 / 37 / 20% | 40/40 / 37 / 25% |
| 3-22 | 40/40 / 19 / 100% | same | same |
| 3-29 | 40/40 / **10** / 100% | 40/40 / 10 / 100% | 40/40 / 10 / 100% |

2-2 (22/40), 3-21 (37 clashes, 20-25% HP) and 3-29 (10 clashes) are outliers at **every** offset. Castle/Avatar +-2 changes almost nothing (only 2-3 at +2 goes 37/40 to 40/40 and 1-3 at +2 shortens to 29 clashes): the enemy HP is re-searched per match, and the card stats do not depend on those levels in this harness.

## (4) Tutorial route: what a fresh player gets for 1-1, 1-2, 1-3
The scripted board path exists and is ON (`release_flags.json:66` `tutorial_encounters_v2: true`), but a fresh player does not reach it for 1-1:
- After the opening story the old scripted tutorial battle is **not started** (`GameBootstrap.cs:1331` comment; `HomePagePresenter.cs:3465` `OnStoryHandoffAccepted` -> `BeginCampaignOnboarding` `:3491-3500` -> `OpenStoryCampaign`): the player lands on the campaign map at Stage 1-1.
- A tap on the stage goes `TryLaunchCampaignStage` (`HomePagePresenter.cs:3080`, `:3156`) -> `OnToBattleClicked(stageData)` (`:3370`) -> `SetPendingCampaignStageForNextMatch` + `SetBattleCanvasVisible(true)` (`:3393-3394`) -> `StartNewMatch()` (`GameBootstrap.cs:15768`) = the **campaign path with the V2 band** (`BattleV2Config.ApplyForMatch`, `GameBootstrap.cs:1882`, adaptive enemy HP; `AdaptiveEnemyHp.IsTutorialStage` only changes the window to 5-7). Nothing in `StartNewMatch` reads `TutorialRoute` (the only uses in GameBootstrap are `:1928, :2000, :2064, :2067, :15419`).
- The boards (`StartApprovedTutorialBattle(false, stageId)`, `GameBootstrap.cs:2002`; plan from `BetaStageData.BuildTutorialPlan`, `:2062-2064`) are entered **only** from `TryLaunchNextCampaignStage` (`HomePagePresenter.cs:3166-3183`: Next Stage on the result screen, 1-1 to 1-2 and 1-2 to 1-3) and from a retry of a board match (`GameBootstrap.cs:15419`). So: **1-1 = V2 campaign band always; 1-2 and 1-3 = guided boards only when reached through Next Stage from the previous route stage; a 1-2 or 1-3 launched from the map = V2 campaign band.**
- On the campaign path the 5-7 window is **not** met: the enemy Avatar HP ends at 1360 / 1251 / 1058 (median; 1360 is the sponge cap, 8 x tier HP 170), the dry run reports `best attempt: clashes=28-30 won=True hp=1360 (window 5-7)`, and the fights last 33 / 34 / 36 clashes (P2622: 1-1 60/60, 1-2 60/60, **1-3 55/60 = 5 losses**). The three boards are 6 / 7 / 6 clashes, 60/60.
- So the P2622 "1-3 loses 5 of 60" applies to a player who opens 1-3 from the map, and the "33-clash" 1-1 applies to **every** fresh player.
- Also stale: the flag note at `release_flags.json:65` says Avatar HP "240 / 200 / 120"; `beta_stage_data.json` has 40 / 40 / 60.
