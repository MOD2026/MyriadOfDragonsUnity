# P2639 - per-stage sponge cap multiple (1-1, 1-2, 1-3 = 2)

Base: integration `f68387534` (contains P2630). No frozen number changed: the band-wide `spongeCapMultiple` values in `battle_v2_chapters.json` are untouched.

## Change
- `BetaStageData.cs`: `BetaStageRow` gets an optional `public int spongeCapMultiple;` (0 = the row does not carry it).
- `BattleV2Config.cs`: `BandFor` resolves `SpongeCapMultiple = StageCapOverride(stageId) ?? b.spongeCapMultiple`; new private helper `StageCapOverride` reads the stage row (positive value only). `ApplyForMatch` stores it in `Active`, and `AdaptiveEnemyHp.ComputeV2` already reads `BattleV2Config.SpongeCapMultiple(stage)` = `Active.SpongeCapMultiple`, so the search ceiling is `2 x tier HP` on those three stages. Every stage without the field keeps the band value.
- `beta_stage_data.json`: `"spongeCapMultiple": 2` on rows 1-1, 1-2, 1-3 only (3 of 63 rows).

## Re-measure from the real files (fresh player: Avatar 1 / Castle 1, starter deck, card level 1, 40 seeds each, campaign path with the V2 band)
| stage | win | median / mean / max clashes | stars 1 / 2 / 3 | median Avatar HP left | median enemy Avatar HP |
|---|---|---|---|---|---|
| 1-1 | 40/40 (100%) | 11 / 10.1 / 13 | 0 / 0 / 40 | 100% | 340 |
| 1-2 | 40/40 (100%) | 13 / 12.4 / 15 | 0 / 0 / 40 | 100% | 340 |
| 1-3 | 40/40 (100%) | 19 / 17.5 / 24 | 0 / 0 / 40 | 100% | 340 |

Before (P2622, 60 seeds, same player): 33 / 34 / 36 median clashes, 1-3 55/60. At 4.5 s per clash the first battle goes from about 150 s to about 50 s. 1-3 is above the requested 16 (median 19, max 24), as measured in P2630 (18.5 at 30 seeds). All three are 3 stars in 40 of 40 wins, so there is no star challenge on them.

## P2595 gate, chapter 1 normal cells only (100 seeds, `P2595_Ch1` then the report; chapters 2-4 rows were not re-run)
The gate set for chapter 1 starts at stage 1-4 (stages 1-1..1-3 are not in it), so the cells are expected to be unchanged; they are identical to P2595 (drift 0.0 on every metric).

| cell | fights | win | window | contact | watchable | empty siege | final siege | cap binding | draws | verdict |
|---|---|---|---|---|---|---|---|---|---|---|
| ch1 normal, standard (spend) | 800 | 100.0% | 67.9% | 56.0% | 88.7% | 0.9% | 18.5% | 0.0% | 0 | PASS |
| ch1 normal, 3-card stress (the chapter 1 "minimum saver", diagnostic, not gated) | 800 | 77.9% | 54.3% | 65.3% | 91.9% | 0.3% | 1.0% | 0.0% | 0 | diagnostic |

Per gate (limit, value): win >= 95, 100.0 PASS; window >= 60, 67.9 PASS; contact >= 55, 56.0 PASS; watchable >= 60, 88.7 PASS; empty siege <= 20, 0.9 PASS; final siege <= 25, 18.5 PASS; cap binding <= 25, 0.0 PASS; draws 0, 0 PASS. The chapter 1 boss rows (same test method) are also unchanged: spend 100.0 / 95.0 / 67.0 / 99.9 / 0.1 / 2.0 / 0.0 / 0 PASS. Nothing reverted.

## What was run
One Unity invocation through `with_unity_lock.ps1 -Script` with three test methods (no whole class): `P2595_Ch1`, `P2595_Report` (reads the rows, writes the gate table), and `P2630_Sweep` (only to re-measure 1-1..1-3 from the shipped files, as asked); 3/3 passed, 0 `error CS`. No other test or class was run, including the config/stage-data tests that read these files; those were not run.
