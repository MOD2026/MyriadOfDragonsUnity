# P2630 - 2-2 data fix (APPLIED), first-battle length 1-1..1-3 (NOT applied: needs owner decision)

Base: integration `a2f8e5379` (P2623). Harness = P2618/P2622/P2623 (real BattleController, V2 rules, `BattleV2Config.ApplyForMatch`, real adaptive enemy HP, dry-run player policy). Variants are applied in memory by `StageDataSweepP2630Tests` (`BetaStageData.SetForTests`, `BattleV2Config.SetFileTextForTests`); the same test re-reads the shipped files after the change. Every variant row below is in `docs/p2630_out/*.md`. No frozen number was changed.

## (1) Stage 2-2: lever and measurement
Baseline (P2622/P2623): 22/40 = 55%. Levers tried on 2-2 only (starter deck, pace offset 0, 40 seeds):

| variant | win | median clashes | stars 1/2/3 | median HP left |
|---|---|---|---|---|
| baseline (enemy damage 0.8 from the ch2 band, enemy skill level 2) | 22/40 (55%) | 26 | 2 / 20 / 0 | 53% |
| enemy skill level 1 (beta row) | 24/40 (60%) | 24 | 1 / 23 / 0 | 54% |
| enemy damage 0.70 (stage rule) | 24/40 (60%) | 24 | 2 / 22 / 0 | 62% |
| enemy damage 0.65 | 28/40 (70%) | 22.5 | 0 / 28 / 0 | 67% |
| **enemy damage 0.60** | **40/40 (100%)** | 19 | 0 / 39 / 1 | 87% |
| enemy damage 0.50 | 40/40 (100%) | 19 | 0 / 39 / 1 | 91% |
| enemy skill level 0 (beta row) | 38/40 (95%) | 20 | 0 / 38 / 0 | 61% |

Chosen lever: **a per-stage rule in the chapter 2 normal band of `battle_v2_chapters.json`: stage 2-2 only, `enemyUnitDamageMultiplier` 0.6** (the band's own value 0.8 stays for 2-1 and 2-3 and every other chapter 2 stage; no change to the band HP multiplier, the sponge cap, or the decks). It keeps the enemy skills (level 2). Alternative that also passes: enemy skill level 0 on the 2-2 beta row (95%), which removes all enemy skills on that stage. Damage 0.65 and below-0.70 variants do not reach 85%.

Applied change (1 line): ch2 normal `"stages": [ { "upToStage": 99, ... } ]` became three rules: `upToStage 1` (as before), `upToStage 2` with `enemyUnitDamageMultiplier 0.6`, `upToStage 99` (as before); all three keep `refillClashes [8, 16, 24, 32]`, startUnits 0.

After the change, read from the shipped files (40 seeds; the player level offset changes nothing for these stages, the three offsets give identical rows):

| stage | offset | before | after |
|---|---|---|---|
| 2-2 | -2 / 0 / +2 | 22/40, median 26 clashes, HP left 53% | **40/40**, 19 clashes, HP 87%, stars 0 / 39 / 1 |
| 2-1 (watch) | -2 / 0 / +2 | 40/40, 20 clashes | 40/40, 20 clashes (identical rows) |
| 2-3 (watch) | -2 / 0 / +2 | 37/40, 37/40, 40/40 | 37/40, 37/40, 40/40 (identical rows) |

2-1 and 2-3 moved by 0 points. The change is a 3-star-light result (1 of 40), i.e. 2-2 is now easy, with HP 87% left: a smaller drop (0.62 to 0.64) was not measured; the step between 0.65 (70%) and 0.60 (100%) is steep.

Tests after the change: `BattleV2ConfigTests` + `BetaStageDataTests` 24/24 passed (0 `error CS`); the band file validates.

## (2) First battle length 1-1..1-3 from the campaign map (fresh player: Avatar 1 / Castle 1, starter deck, card level 1)
Today (base, 60 seeds in P2622, 20-30 seeds here): 1-1 33, 1-2 34, 1-3 36 clashes (at 4.5 s per clash about 150 s), enemy Avatar HP 1360 / 1245 / 969.

**Root cause (code, not data):** `AdaptiveEnemyHp.ComputeV2` aims the search at `adaptiveTargetClashes` = 38 from the data file (`mid = target`, `AdaptiveEnemyHp.cs:197-217`) for EVERY stage, while the tutorial window is 5-7: after a win at clash 30 the next guess raises the HP by 38/30 up to the sponge cap (8 x tier HP 170 = 1360), so the enemy Avatar sits at the cap and the fight takes about 30 clashes. The 5-7 window is only the acceptance test, not the aim. A per-stage aim does not exist in the data.

Data-only levers measured (all on 1-1, 1-2, 1-3, fresh player, 20 seeds; median clashes 1-1 / 1-2 / 1-3): startUnits 1: 31 / 34 / 37; refill [8,16]: 30-33; refill [30] / [20] / [14] / [10]: 30 / 30 / 30-31; start 1 + refill [16]: 29 / 30 / 30; enemy damage 0.15: 31 / 33.5 / 30. **None gets below 29 clashes** (enemy Avatar HP stays 1360).

The only lever that moves it is the **sponge cap** (frozen; not applied; "needs owner decision"). Measured with the ch1 normal band cap changed in memory, 30 seeds, win 100% on 1-1 and 1-2 and 93-100% on 1-3, stars almost all 3:

| spongeCapMultiple (enemy Avatar HP) | 1-1 | 1-2 | 1-3 |
|---|---|---|---|
| 8 (today, 1360) | 33 | 34 | 36 |
| 6 (1020) | 28.5 | 31 | 36 (93% win) |
| 5 (850) | 25.5 | 29 | 34.5 (93%) |
| 4 (680) | 21 | 25 | 30.5 (93%) |
| 3 (510) | 17 | 21 | 26 (100%) |
| **2 (340)** | **11** | **13.5** | **18.5** (max 24; 100%) |

To reach the requested <= 16 clashes on all three the cap would have to be about 2 (and 1-3 would still be 18.5); at 3 only 1-1 is near 16. The cap is a band value shared by every chapter 1 normal stage (1-1..1-11), so lowering it also shortens 1-4..1-11; a per-stage cap needs a new data field and a small code change in `BattleV2Config`. Neither was applied. Owner decision needed: lower the chapter 1 normal cap, add a per-stage cap, or make `ComputeV2` aim at the middle of the stage's own window (code).

## (3) Gate re-run after applying (1) (P2595 suite, 100 seeds, chapters 1-4 normal and boss, standard and minimum saver)
Run as `P2595_Ch1..Ch4` then `P2595_Report` through `with_unity_lock.ps1 -Script`, 0 `error CS`, 5/5 passed. Full table: `docs/p2630_gate_rows/gate_table.md`; rows in `docs/p2630_gate_rows/`. Result: **12 gated cells, 0 failing.** Worst margin per gate over all 12 cells (limits are the frozen `Gate99` values):

| gate | limit (normal / boss) | worst cell value | result |
|---|---|---|---|
| win | >= 95 spend, 90 minsave / 90, 85 | 99.4% (ch2 normal minsave) | PASS |
| window | >= 60 / 70 | 60.3% (ch3 normal minsave); boss 72.0% | PASS |
| contact | >= 55 / 65 | 56.0% (ch1 normal); boss 67.0% | PASS |
| watchable | >= 60 / 70 | 82.5% (ch2 normal spend); boss 92.3% | PASS |
| empty siege | <= 20 / 15 | 0.9% | PASS |
| final siege | <= 25 / 35 | 18.5% (ch1 normal); boss 32.0% | PASS |
| cap binding | <= 25 | 5.8% (ch3 normal spend) | PASS |
| draws | 0 | 0 | PASS |

Drift versus the P2550 numbers: only the two chapter 2 normal cells moved (spend: window +1.9, contact +0.2, watchable +0.1, final siege +0.2; minsave: win +0.1, window +1.7, contact +0.2, watchable +0.1, final siege +0.3); all ten other cells are identical to the row. Cause: 2-2 is one of the 20 chapter 2 stages in the gate set and it is now easier.

Not run: other decks, a pace profile other than the P2622 assumption, the rest of the EditMode suite at this HEAD.
