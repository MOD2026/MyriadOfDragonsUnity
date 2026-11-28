# Battle redesign - simulation baseline (P1413 steps 1 and 2)

Written by `BattleRedesignBaselineTests` (EditMode, in-engine: the real `BattleController` / `LaneBattleResolver` / card database; nothing replicated outside the engine). Run under the OWNER EXCEPTION in `docs/LOCKED_DECISIONS_REGISTER.md` (OWNER DIRECTION v2, 2026-11-17) for this simulation only.

- Battles per scenario per profile: **300** (seeds 1000..1299; the same seeds, decks and shuffles for every scenario, so scenarios are paired).
- Both sides play the same tier loadout (`AIEnemySpellbookResolver`), same deployment (`DeployWholeSquad` / `SimpleAIOpponent`), Avatar HP and Resource from the real `PlayerEmpireData` for the profile.
- `HarnessMirrored` casting: both sides cast from the harness after each tick, same legality (`AISpellCaster.TrySelectCast`), same gate (45% per eligible cast, AvatarStrike one 10% commitment roll per match, seeded), first caster alternates by seed. Symmetric, so it is the driver for every comparison.
- `NativeProductionLike` is a cross-check only: the enemy casts inside the tick with the real gate and tier, the player casts after the tick with no gate (the existing matrix's own pattern).
- Tick cap is `BattleController.MaxCombatTicks` = 12 (a const). A longer fight cannot be played by this harness; it shows only as a larger *cap-decided* share.
- One tick is one clash round, so 'clashes to first unit death' is a tick number.

## Baseline - today's rules

| scenario | profile | battles | casts/side | ticks | cap-decided | spell share (unit HP) | spell share (avatar HP) | clashes to 1st unit death | P win | E win | draw |
|---|---|---|---|---|---|---|---|---|---|---|---|
| BASELINE harness-mirrored | Avatar10/Castle10 (Novice) | 300 | 0.52 (P 0.49 / E 0.54) | 9.72 | 36.3% | 3.0% | 1.7% | 1.00 (100% had one) | 37.0% | 26.0% | 37.0% |
| BASELINE native production-like (cross-check) | Avatar10/Castle10 (Novice) | 300 | 0.69 (P 1.23 / E 0.15) | 8.09 | 13.3% | 2.4% | 13.9% | 1.00 (100% had one) | 73.3% | 13.3% | 13.3% |
| BASELINE harness-mirrored | Avatar25/Castle15 (Apprentice) | 300 | 0.36 (P 0.33 / E 0.40) | 10.35 | 44.3% | 1.5% | 1.6% | 1.00 (100% had one) | 30.7% | 24.0% | 45.3% |
| BASELINE native production-like (cross-check) | Avatar25/Castle15 (Apprentice) | 300 | 0.65 (P 0.86 / E 0.44) | 10.13 | 24.7% | 1.6% | 10.5% | 1.00 (100% had one) | 57.0% | 18.3% | 24.7% |

Reading it: **casts/side** is spells actually cast per side per battle (the brief expected about 8-10 and a 12-tick battle); **cap-decided** is the share of battles that reached the 12-tick cap with both Avatars alive; **spell share (unit HP)** is the share of all HP removed from units that came from spells rather than clashes; **spell share (avatar HP)** the same for Avatar HP (a different scale: clash/overflow damage is multiplied for Avatars, spell damage through an empty lane is too, so read it only against the same column).

## Knob sanity (ILLUSTRATIVE values, not proposals)

These exist only to show every knob is wired and moves its number the right way; the test asserts those directions. The real parameter table is BS33 v2 and will replace these rows.

| scenario | profile | battles | casts/side | ticks | cap-decided | spell share (unit HP) | spell share (avatar HP) | clashes to 1st unit death | P win | E win | draw |
|---|---|---|---|---|---|---|---|---|---|---|---|
| hp x2 [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.88 (P 0.80 / E 0.95) | 6.64 | 6.0% | 4.4% | 1.7% | 1.01 (100% had one) | 53.0% | 39.0% | 8.0% |
| resist 0.5 (all classes) [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.56 (P 0.52 / E 0.60) | 9.23 | 31.3% | 2.4% | 1.5% | 1.00 (100% had one) | 39.3% | 28.0% | 32.7% |
| cooldown +3 [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.49 (P 0.47 / E 0.50) | 9.66 | 36.3% | 2.8% | 1.7% | 1.00 (100% had one) | 36.7% | 26.0% | 37.3% |
| spells free [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.53 (P 0.51 / E 0.55) | 9.72 | 36.3% | 3.0% | 1.7% | 1.00 (100% had one) | 37.0% | 26.0% | 37.0% |
| cap 2 casts/side [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.52 (P 0.49 / E 0.54) | 9.72 | 36.3% | 3.0% | 1.7% | 1.00 (100% had one) | 36.7% | 26.3% | 37.0% |
| 3 slots [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.47 (P 0.44 / E 0.49) | 9.93 | 40.7% | 3.0% | 0.0% | 1.00 (100% had one) | 34.3% | 24.3% | 41.3% |
| reinforce for Energy [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.63 (P 0.63 / E 0.62) | 9.39 | 19.0% | 2.6% | 2.1% | 1.00 (100% had one) | 42.3% | 36.7% | 21.0% |
| combined (hp x2, resist 0.5, free, cooldown +3) [mirrored] | Avatar10/Castle10 (Novice) | 300 | 0.78 (P 0.74 / E 0.81) | 6.02 | 3.0% | 2.2% | 1.7% | 1.01 (100% had one) | 53.3% | 39.3% | 7.3% |
| hp x2 [player scenario vs enemy baseline] | Avatar10/Castle10 (Novice) | 300 | 0.51 (P 0.42 / E 0.60) | 3.94 | 1.0% | 4.1% | 0.8% | 1.00 (100% had one) | 98.3% | 0.7% | 1.0% |
| resist 0.5 (all classes) [player scenario vs enemy baseline] | Avatar10/Castle10 (Novice) | 300 | 0.55 (P 0.49 / E 0.60) | 9.47 | 33.7% | 2.7% | 1.6% | 1.00 (100% had one) | 40.3% | 24.7% | 35.0% |
| combined (hp x2, resist 0.5, free, cooldown +3) [player scenario vs enemy baseline] | Avatar10/Castle10 (Novice) | 300 | 0.53 (P 0.45 / E 0.60) | 3.79 | 0.7% | 2.6% | 1.0% | 1.00 (100% had one) | 98.7% | 0.7% | 0.7% |
| reinforce for Energy [player scenario vs enemy baseline] | Avatar10/Castle10 (Novice) | 300 | 0.90 (P 0.60 / E 1.19) | 7.68 | 0.0% | 6.8% | 1.6% | 1.00 (100% had one) | 91.3% | 7.3% | 1.3% |
| hp x2 [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.75 (P 0.71 / E 0.79) | 7.14 | 5.3% | 3.0% | 1.0% | 1.00 (100% had one) | 47.3% | 45.7% | 7.0% |
| resist 0.5 (all classes) [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.36 (P 0.33 / E 0.40) | 10.05 | 42.7% | 1.1% | 1.5% | 1.00 (100% had one) | 32.3% | 24.3% | 43.3% |
| cooldown +3 [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.36 (P 0.33 / E 0.39) | 10.35 | 44.3% | 1.5% | 1.6% | 1.00 (100% had one) | 31.0% | 24.0% | 45.0% |
| spells free [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.37 (P 0.33 / E 0.40) | 10.56 | 54.7% | 1.5% | 1.8% | 1.00 (100% had one) | 25.0% | 20.0% | 55.0% |
| cap 2 casts/side [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.36 (P 0.33 / E 0.40) | 10.35 | 44.3% | 1.5% | 1.6% | 1.00 (100% had one) | 30.7% | 24.0% | 45.3% |
| 3 slots [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.31 (P 0.28 / E 0.34) | 10.51 | 49.0% | 1.5% | 0.0% | 1.00 (100% had one) | 27.7% | 22.3% | 50.0% |
| reinforce for Energy [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.49 (P 0.47 / E 0.52) | 10.32 | 37.3% | 1.5% | 2.4% | 1.00 (100% had one) | 31.0% | 31.7% | 37.3% |
| combined (hp x2, resist 0.5, free, cooldown +3) [mirrored] | Avatar25/Castle15 (Apprentice) | 300 | 0.79 (P 0.79 / E 0.79) | 6.68 | 2.7% | 1.8% | 1.4% | 1.00 (100% had one) | 50.7% | 44.7% | 4.7% |
| hp x2 [player scenario vs enemy baseline] | Avatar25/Castle15 (Apprentice) | 300 | 0.41 (P 0.40 / E 0.41) | 4.34 | 1.0% | 2.2% | 0.6% | 1.00 (100% had one) | 97.7% | 1.0% | 1.3% |
| resist 0.5 (all classes) [player scenario vs enemy baseline] | Avatar25/Castle15 (Apprentice) | 300 | 0.36 (P 0.33 / E 0.40) | 10.20 | 43.0% | 1.2% | 1.6% | 1.00 (100% had one) | 32.3% | 23.7% | 44.0% |
| combined (hp x2, resist 0.5, free, cooldown +3) [player scenario vs enemy baseline] | Avatar25/Castle15 (Apprentice) | 300 | 0.41 (P 0.43 / E 0.38) | 4.20 | 0.3% | 1.1% | 1.3% | 1.00 (100% had one) | 99.0% | 0.3% | 0.7% |
| reinforce for Energy [player scenario vs enemy baseline] | Avatar25/Castle15 (Apprentice) | 300 | 0.81 (P 0.68 / E 0.93) | 8.49 | 0.0% | 5.1% | 1.2% | 1.00 (100% had one) | 93.0% | 6.7% | 0.3% |

Scenario knobs: 
- **hp x2**: hp x2.00, spells cost Energy
- **resist 0.5 (all classes)**: hp x1.00, resist Warrior 0.50/Knight 0.50/Strategist 0.50/Perfect 0.50, spells cost Energy
- **cooldown +3**: hp x1.00, cooldown +3, spells cost Energy
- **spells free**: hp x1.00, spells free
- **cap 2 casts/side**: hp x1.00, spells cost Energy, cap 2 casts
- **3 slots**: hp x1.00, spells cost Energy, 3 slots
- **reinforce for Energy**: hp x1.00, spells free, reinforce 2/window @ Energy 0,20,30,40,55,70,85,100
- **combined (hp x2, resist 0.5, free, cooldown +3)**: hp x2.00, resist Warrior 0.50/Knight 0.50/Strategist 0.50/Perfect 0.50, cooldown +3, spells free

## Run record and findings (added by hand after the run)

- Harness commit `77969614` (+ report-first fix `d8e9afdd`). Run 2 (the one that produced this file): HEAD `d8e9afdd5492dba03bd81c9c7a38ce31d06acb4b` before and after, Unity closed, 0 `error CS`. Run 1 failed on the first relationship assertion before writing anything (same seeds, so run 2's numbers are what run 1 would have shown).
- Test verdict: **FAILED on the four HP relationships below.** They are findings, not noise, and are left failing on purpose.

**1. Today's casts per battle are about 0.3-0.7 per side under the AI policy, not 8-10.** The brief's expected 8-10 describes an active player. `AISpellCaster` is deliberately restrained (lethal / threat-gated, 45% gate, one AvatarStrike commitment roll), so it is NOT a proxy for a human caster. To compare against 8-10 the harness needs a second, human-like policy (cast the first legal candidate whenever a spell is off cooldown). Not built yet; say if wanted.

**2. A unit dies in the first clash in every battle (1.00 ticks to first death, 100% of battles) in both profiles.** Under today's stats and 10-card decks the opening clash is already decisive for units.

**3. Mirrored baseline is fair but indecisive:** player win 37% / 31%, enemy 26% / 24%, draws 37% / 45% (the two sides tie or both survive to the cap); 36% / 44% of battles reach the 12-tick cap with both Avatars alive. The native production-like split favours the player (73% / 57%) because the player casts ungated; that is the asymmetry the harness driver removes.

**4. Spells are a small share of damage today:** 1.5-3.0% of unit HP removed, under 2% of Avatar HP (mirrored baseline). Resistance 0.5 therefore barely moves anything yet (spell share 3.0% -> 2.4%).

**5. UNEXPLAINED, do not use HP numbers yet: doubling unit HP (both sides) made battles SHORTER (9.72 -> 6.64 ticks; cap-decided 36% -> 6%; Avatar 25/15: 10.35 -> 7.14, 44% -> 5%), and a doubled side beats a baseline side 98% of the time in about 4 ticks.** The HP boost is `BuffMaxHealth` on deployed units after `ConfirmFormation`, and I have not isolated why this shortens fights. Either it is a real dynamic of the lane/overflow rules (units that survive the first clash keep dealing damage while the opposing lane empties and overflow lands on the Avatar) or it is a harness defect. A one-battle trace of an hp x1 vs hp x2 pair would settle it; it needs a further run.

Consequence for the redesign: raising card HP alone may shorten, not lengthen, fights under the current resolver; this is a hypothesis from one sweep, not a conclusion.

## Limits (read before using a number)
- Resistance is a flat per-unit reduction of spell damage (round(damage x resistance), never below 0), applied through a temporary Shield on the defending units. It is not a percentage of the unit's HP and no shipped rule defines it.
- Battle length is capped at 12 ticks by a shipped const; scenarios that want fights to run toward 3 minutes cannot be played, only their cap-decided share observed. A seam (making the cap an injectable value) would be a shipped-code change and needs a decision.
- Reinforcement is modelled at the real windows (ticks 4 and 8), Energy-priced with Resource topped up, without the real synergy re-buff.
- Deployment is the existing whole-squad policy for both sides; a different deploy policy changes every number here.
- 'Win rate' is a mirrored harness on the same loadout: near 50% means the harness is fair, it is not a player win rate.

## Relationship checks
- **VIOLATED**: Avatar10/Castle10 (Novice): more HP must not shorten battles   Expected: greater than or equal to 9.7166666656666667d   But was:  6.6366666666666667d
- **VIOLATED**: Avatar10/Castle10 (Novice): more HP must not make cap-decided battles rarer   Expected: greater than or equal to 0.36333333233333331d   But was:  0.059999999999999998d
- **VIOLATED**: Avatar25/Castle15 (Apprentice): more HP must not shorten battles   Expected: greater than or equal to 10.353333332333333d   But was:  7.1399999999999997d
- **VIOLATED**: Avatar25/Castle15 (Apprentice): more HP must not make cap-decided battles rarer   Expected: greater than or equal to 0.44333333233333333d   But was:  0.053333333333333337d
