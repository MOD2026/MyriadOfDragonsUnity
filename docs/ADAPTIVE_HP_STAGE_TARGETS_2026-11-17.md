# Adaptive enemy HP: per-stage target ticks (locked 2026-11-17)

Source: BS P1661, vetted by CC14. Target = clashes the fight should last (adaptive enemy HP). Hard cap 28.
Boss stages = the last stage of each chapter. CC14 checked this against `OptionalBattleArt.IsBossGroup` / the campaign map (the chapter-end node is the last stage of the last group), so 1-12, 2-21 and 3-30 are bosses. No mini-boss is identified in the repo data; none is marked.

| Stages | Target |
|---|---|
| 1-1 | 8 |
| 1-2 | 9 |
| 1-3 to 1-7 | 10 |
| 1-8 to 1-10 | 11 |
| 1-11 | 12 |
| **1-12 (boss)** | 20 |
| 2-1 to 2-7 | 14 |
| 2-8 to 2-15 | 15 |
| 2-16 to 2-20 | 16 |
| **2-21 (boss)** | 20 |
| 3-1 to 3-9 | 18 |
| 3-10 to 3-21 | 19 |
| 3-22 to 3-29 | 20 |
| **3-30 (boss)** | 24 |

Chapters 4 and above: not in the closed test (`max_chapter` 3). Use the chapter 3 value until designed.

## Stars (human-play rule, BS P1661)
- 3 stars: ticks taken <= target + 1.
- 2 stars: ticks taken <= target + 3.
- 1 star: any win.
- Thresholds clamp to the cap (28).
- Recheck after real testers play (VS found only a 73.9% three-star share when the live player differs from the dry-run policy; VS P1662 tests human-like policies).

## Watch item: real time
Serial lane presentation is about 3.5 s per active lane per clash. At 3 active lanes that is 10.5 s per clash, so a 19-20 tick battle with all lanes active would be about 3.3 minutes. Lanes empty as units die, so the average is lower. Measure real battle minutes on the next tour before changing any target.
