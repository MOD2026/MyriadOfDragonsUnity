# P2622 - balance of the tutorial and all 63 beta stages (in-engine, real BattleController path)

Method: P2618 harness; Battle V2 rules, BattleV2Config.ApplyForMatch(stage), real adaptive enemy HP, real enemy trickle, AdvanceCombatTick, the real dry-run player policy between clashes (reinforce at windows, best ready spell), card_skills ON. Player = the P2044 starter deck auto-placed (lane preference by role). 40 seeds per stage (60 for the tutorial). Stars by StageStars.Evaluate (V2 table); clashes lost / cards lost counted as GameBootstrap.ShowClashEffects. No balance number was changed.

**Pacing assumption (mine; no per-stage level table exists in the data):** stage number i of 63 in file order (1-1 = 1 ... 3-30 = 63): Castle = Avatar = Barracks level 2 + floor(0.4 i) (2 at 1-1, 10 at 1-20, 27 at 3-30); the starter deck only, card level i, skill level min(5, 1 + i/16). Anchored loosely on docs/PROGRESSION_SIMULATION_2026-10-15.md (Castle 5 by day 3, 10 by day 5, 15 by day 20, 25 by day 106). A real player may be ahead of or behind this.

## (1) Tutorial (60 seeds each; Avatar 1 / Castle 1, starter deck, card level 1)

| run | stage | wins | clashes min / median / max | expected clashes | outside expected range | Avatar HP left, median | verdict |
|---|---|---|---|---|---|---|---|
| campaign path (V2 band) | 1-1 | 60/60 | 23 / 33 / 34 | - | - | 100% | DRAGS |
| campaign path (V2 band) | 1-2 | 60/60 | 24 / 34 / 36 | - | - | 100% | DRAGS |
| campaign path (V2 band) | 1-3 | 55/60 | 26 / 36 / 40 | - | - | 100% | LOSES 5 of 60 |
| tutorial board, guided policy | 1-1 | 60/60 | 6 / 6 / 6 | 5-7 | 0/60 | 200 HP | OK |
| tutorial board, nocast policy | 1-1 | 60/60 | 6 / 6 / 6 | 5-7 | 0/60 | 200 HP | OK |
| tutorial board, guided policy | 1-2 | 60/60 | 7 / 7 / 7 | 5-7 | 0/60 | 148 HP | OK |
| tutorial board, nocast policy | 1-2 | 60/60 | 7 / 7 / 7 | 5-7 | 0/60 | 148 HP | OK |
| tutorial board, guided policy | 1-3 | 60/60 | 6 / 6 / 6 | 5-7 | 0/60 | 200 HP | OK |
| tutorial board, nocast policy | 1-3 | 60/60 | 7 / 7 / 7 | 5-7 | 0/60 | 200 HP | OK |

## (2) All 63 stages (40 seeds each)

| stage | boss | Castle/Avatar | win rate | median clashes | stars 1 / 2 / 3 (of wins) | median Avatar HP left (wins) | flags |
|---|---|---|---|---|---|---|---|
| 1-1 |  | 2 | 100% (40/40) | 33 | 0 / 0 / 40 | 100% | 100% WIN, ALWAYS 3 STARS |
| 1-2 |  | 2 | 100% (40/40) | 34 | 0 / 0 / 40 | 100% | 100% WIN, ALWAYS 3 STARS |
| 1-3 |  | 3 | 100% (40/40) | 35 | 0 / 2 / 38 | 100% |  |
| 1-4 |  | 3 | 100% (40/40) | 36 | 0 / 7 / 33 | 100% |  |
| 1-5 |  | 4 | 100% (40/40) | 34 | 0 / 0 / 40 | 100% | 100% WIN, ALWAYS 3 STARS |
| 1-6 |  | 4 | 100% (40/40) | 34 | 0 / 0 / 40 | 100% | 100% WIN, ALWAYS 3 STARS |
| 1-7 |  | 4 | 100% (40/40) | 36 | 0 / 8 / 32 | 100% |  |
| 1-8 |  | 5 | 100% (40/40) | 35 | 5 / 20 / 15 | 56% |  |
| 1-9 |  | 5 | 100% (40/40) | 28 | 0 / 9 / 31 | 100% |  |
| 1-10 |  | 6 | 100% (40/40) | 33.5 | 1 / 30 / 9 | 69% |  |
| 1-11 |  | 6 | 100% (40/40) | 32 | 2 / 29 / 9 | 95% |  |
| 1-12 | boss | 6 | 100% (40/40) | 40 | 11 / 6 / 23 | 43% |  |
| 2-1 |  | 7 | 100% (40/40) | 20 | 4 / 23 / 13 | 97% |  |
| 2-2 |  | 7 | 55% (22/40) | 26 | 2 / 20 / 0 | 53% | WIN<70% (normal) |
| 2-3 |  | 8 | 93% (37/40) | 20 | 9 / 28 / 0 | 77% |  |
| 2-4 |  | 8 | 100% (40/40) | 21 | 0 / 37 / 3 | 85% |  |
| 2-5 |  | 8 | 100% (40/40) | 20 | 0 / 31 / 9 | 98% |  |
| 2-6 |  | 9 | 100% (40/40) | 25 | 5 / 35 / 0 | 50% |  |
| 2-7 |  | 9 | 100% (40/40) | 20 | 4 / 33 / 3 | 94% |  |
| 2-8 |  | 10 | 100% (40/40) | 21 | 0 / 40 / 0 | 76% |  |
| 2-9 |  | 10 | 100% (40/40) | 21 | 13 / 25 / 2 | 77% |  |
| 2-10 |  | 10 | 100% (40/40) | 20 | 9 / 13 / 18 | 98% |  |
| 2-11 |  | 11 | 100% (40/40) | 20 | 9 / 19 / 12 | 94% |  |
| 2-12 |  | 11 | 100% (40/40) | 21 | 0 / 40 / 0 | 76% |  |
| 2-13 |  | 12 | 100% (40/40) | 21 | 3 / 37 / 0 | 83% |  |
| 2-14 |  | 12 | 100% (40/40) | 23 | 1 / 39 / 0 | 56% |  |
| 2-15 |  | 12 | 100% (40/40) | 21 | 0 / 35 / 5 | 94% |  |
| 2-16 |  | 13 | 100% (40/40) | 25 | 6 / 34 / 0 | 41% |  |
| 2-17 |  | 13 | 100% (40/40) | 20 | 4 / 24 / 12 | 97% |  |
| 2-18 |  | 14 | 100% (40/40) | 21 | 0 / 40 / 0 | 81% |  |
| 2-19 |  | 14 | 100% (40/40) | 22 | 0 / 40 / 0 | 77% |  |
| 2-20 |  | 14 | 100% (40/40) | 21 | 0 / 40 / 0 | 82% |  |
| 2-21 | boss | 15 | 100% (40/40) | 24 | 3 / 35 / 2 | 78% |  |
| 3-1 |  | 15 | 100% (40/40) | 18.5 | 7 / 12 / 21 | 100% |  |
| 3-2 |  | 16 | 100% (40/40) | 20 | 0 / 30 / 10 | 95% |  |
| 3-3 |  | 16 | 100% (40/40) | 19 | 0 / 36 / 4 | 93% |  |
| 3-4 |  | 16 | 100% (40/40) | 21 | 0 / 27 / 13 | 89% |  |
| 3-5 |  | 17 | 100% (40/40) | 21.5 | 9 / 31 / 0 | 55% |  |
| 3-6 |  | 17 | 100% (40/40) | 20 | 5 / 21 / 14 | 90% |  |
| 3-7 |  | 18 | 100% (40/40) | 19 | 7 / 3 / 30 | 100% |  |
| 3-8 |  | 18 | 100% (40/40) | 21 | 1 / 33 / 6 | 74% |  |
| 3-9 |  | 18 | 100% (40/40) | 21 | 2 / 38 / 0 | 87% |  |
| 3-10 |  | 19 | 100% (40/40) | 21 | 9 / 31 / 0 | 38% |  |
| 3-11 |  | 19 | 100% (40/40) | 19 | 9 / 2 / 29 | 100% |  |
| 3-12 |  | 20 | 100% (40/40) | 19 | 1 / 12 / 27 | 100% |  |
| 3-13 |  | 20 | 100% (40/40) | 19 | 0 / 37 / 3 | 86% |  |
| 3-14 |  | 20 | 100% (40/40) | 19 | 0 / 19 / 21 | 100% |  |
| 3-15 |  | 21 | 100% (40/40) | 20 | 2 / 37 / 1 | 84% |  |
| 3-16 |  | 21 | 100% (40/40) | 20 | 0 / 29 / 11 | 94% |  |
| 3-17 |  | 22 | 100% (40/40) | 20 | 0 / 40 / 0 | 82% |  |
| 3-18 |  | 22 | 100% (40/40) | 20 | 3 / 15 / 22 | 100% |  |
| 3-19 |  | 22 | 100% (40/40) | 20 | 2 / 22 / 16 | 99% |  |
| 3-20 |  | 23 | 100% (40/40) | 20 | 0 / 37 / 3 | 84% |  |
| 3-21 |  | 23 | 100% (40/40) | 37 | 25 / 6 / 9 | 20% |  |
| 3-22 |  | 24 | 100% (40/40) | 19 | 2 / 8 / 30 | 100% |  |
| 3-23 |  | 24 | 100% (40/40) | 20 | 5 / 28 / 7 | 84% |  |
| 3-24 |  | 24 | 100% (40/40) | 19.5 | 0 / 36 / 4 | 94% |  |
| 3-25 |  | 25 | 100% (40/40) | 20 | 14 / 26 / 0 | 83% |  |
| 3-26 |  | 25 | 100% (40/40) | 25 | 1 / 37 / 2 | 62% |  |
| 3-27 |  | 26 | 100% (40/40) | 19 | 11 / 0 / 29 | 100% |  |
| 3-28 |  | 26 | 100% (40/40) | 21 | 1 / 37 / 2 | 82% |  |
| 3-29 |  | 26 | 100% (40/40) | 10 | 10 / 8 / 22 | 100% |  |
| 3-30 | boss | 27 | 100% (40/40) | 19 | 0 / 17 / 23 | 95% |  |

## Flags
- Normal stages with win rate < 70%: 2-2 55%
- Stages won 100% with 3 stars every time (no challenge): 1-1, 1-2, 1-5, 1-6
- Bosses under 40%: none
- Normal stages whose median clash count is at the 40 cap: none
- Stages with an OnMatchCompleted count other than 1: none
- Biggest difficulty jumps between neighbours (file order), by win-rate fall: 2-1->2-2 win -45 points, median clashes +6, median HP left -44 points, 1-1->1-2 win 0 points, median clashes +1, median HP left 0 points, 1-2->1-3 win 0 points, median clashes +1, median HP left 0 points, 1-3->1-4 win 0 points, median clashes +1, median HP left 0 points, 1-4->1-5 win 0 points, median clashes -2, median HP left 0 points
- Biggest jumps by median Avatar HP left (wins), largest fall: 3-20->3-21 -64 points, 2-15->2-16 -54 points, 1-11->1-12 -52 points

Totals: 2520 stage matches over 63 stages.
