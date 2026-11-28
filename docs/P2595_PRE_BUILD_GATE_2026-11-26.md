# P2595 - pre-build gate: the frozen Battle V2 gates at the current integration HEAD (in-engine, real configuration path)

Method as P2550 / P2499: BattleV2Config.ApplyForMatch(stageId), real dry run with the file target and sponge cap, real controller fights, 100 seeds per stage and formation, no hooks; books ch1 Novice, ch2 Veteran, ch3 Master, ch4 Titan. spend = standard; minsave = top 5 (ch2) / 7 (ch3, ch4) by Attack+Health; ch1 minimum saver = standard (N = 5), so ch1 shows the standard row and the 3-card stress as a diagnostic. Gates: normal win >=95 std / >=90 minsave, window >=60, contact >=55, watchable >=60, empty siege <=20, final siege <=25, cap binding <=25; boss win >=90 / >=85, window >=70, contact >=65, watchable >=70, empty siege <=15, final siege <=35, cap binding <=25; draws 0.

| chapter | band | formation | fights | win | window | contact | watchable | empty siege | final siege | cap binding | draws | verdict | drift vs P2550 (points: win / window / contact / watchable / final siege / cap) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | normal | spend | 800 | 100.0% | 67.9% | 56.0% | 88.7% | 0.9% | 18.5% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 1 | normal | save3 | 800 | 77.9% | 54.3% | 65.3% | 91.9% | 0.3% | 1.0% | 0.0% | 0 | diagnostic | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 1 | boss | spend | 100 | 100.0% | 95.0% | 67.0% | 99.9% | 0.1% | 2.0% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 1 | boss | save3 | 100 | 39.0% | 24.0% | 67.4% | 100.0% | 0.1% | 2.0% | 0.0% | 0 | diagnostic | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 2 | normal | spend | 2000 | 100.0% | 74.0% | 69.9% | 82.4% | 0.1% | 1.2% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 2 | normal | minsave | 2000 | 99.3% | 83.5% | 83.9% | 89.9% | 0.3% | 5.9% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 2 | boss | spend | 100 | 100.0% | 72.0% | 82.4% | 92.3% | 0.8% | 28.0% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 2 | boss | minsave | 100 | 100.0% | 90.0% | 90.7% | 97.8% | 0.9% | 32.0% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 3 | normal | spend | 2900 | 100.0% | 73.6% | 88.6% | 92.8% | 0.2% | 6.1% | 5.8% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 3 | normal | minsave | 2900 | 99.7% | 60.3% | 90.9% | 95.4% | 0.2% | 5.7% | 1.3% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 3 | boss | spend | 100 | 100.0% | 92.0% | 94.0% | 97.3% | 0.1% | 3.0% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 3 | boss | minsave | 100 | 100.0% | 80.0% | 95.7% | 98.7% | 0.1% | 2.0% | 0.0% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 4 | normal | spend | 3000 | 100.0% | 76.2% | 88.4% | 92.6% | 0.2% | 4.7% | 1.2% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |
| 4 | normal | minsave | 3000 | 99.5% | 61.0% | 90.6% | 95.4% | 0.2% | 4.8% | 0.2% | 0 | PASS | 0.0 / 0.0 / 0.0 / 0.0 / 0.0 / 0.0 |

Gated cells: 12; failing: 0. Cells whose numbers differ from P2550 at all: none (every compared metric identical to the P2550 rows).
