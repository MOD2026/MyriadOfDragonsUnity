# World Map hotspots and Guild economy: simulation result (MT-27, 2026-10-19)

**Verdict: the register candidates (1d3debdb) FAIL three of the PASS rules; a proposal that changes four numbers passes all of them.** Tests: WorldGuildEconomySimulationTests (6, all passed in the simulation harness run on this tree). Method, cohorts and tables are below; the raw report is artifacts/sim/world_guild.md.

## Summary

| Rule | Candidate (register) | Proposal |
|---|---|---|
| World Map faucet at most 15 percent of baseline per day | PASS for the regular cohort (Gold 11.2 percent, Materials 10.1 percent). **FAIL** for misses-2-days (Gold 24.9), casual (Gold 30.4) and weekend-only (Gold 31.4) | PASS everywhere (Gold at most 14.1, Materials at most 6.7) |
| No cohort reaches Castle, Barracks or Gate 30 more than 8 percent sooner | **FAIL**: misses-2-days Barracks 240 to 198 (17 percent), Gate 220 to 197; casual Castle 184 to 169, Barracks 235 to 188 (20 percent), Gate 215 to 183; weekend-only Castle 286 to 258 (10 percent) | PASS (largest: misses-2-days Barracks 240 to 225, 6 percent) |
| A weekend-only player pays no more than they earn | **FAIL** (Active: pays 247,000, earns 232,000) | PASS (Active pays 212,500, earns 224,400; half-active pays 106,250, earns 169,400) |

Why the percentages differ by cohort: the faucet is a flat per-march amount (4 marches a day at the player NPC tier, Tier IV from Avatar 30, reached in about 4 days of play), so it is a small share of the regular cohort 42,344 Gold a day and a large share of a casual or weekend-only cohort (about 4,100 to 15,400 Gold a day).

## The proposal (smallest change that passes)

| Item | Register | Proposal | Why |
|---|---|---|---|
| Gold per march, tier I / II / III / IV | 300 / 500 / 800 / 1,200 | **135 / 225 / 360 / 540** (x0.45) | The weakest cohort (weekend-only, 31.4 percent) needs at most x0.478; x0.45 leaves 14.1 percent |
| Materials per march | 15 / 30 / 50 / 80 | **8 / 15 / 25 / 40** (x0.50) | Casual reaches Barracks and Gate more than 8 percent sooner above about x0.55 (x0.60 fails; x0.50 passes) |
| Donations per day | 500 / 1,500 / 3,000 | **450 / 1,300 / 2,500** (4,250 a day, 85 percent) | A weekend-only player who donates every present day must not pay more than the extras earn |
| Guild Store Energy Potion | 120 Contribution, 2 a week | **remove** | It is a Stamina faucet; see ablation |
| Everything else | | unchanged | Contribution 10 / 25 / 50 per donation, Gold bundle 160, Materials bundle 160, writ 600, cosmetics, marches a day (4) |

## Ablations (what drives the failures)

Measured with the same harness, one component at a time, candidate numbers:
- World Map Gold alone: no building arrives sooner (Gold is not the constraint for these cohorts); it only counts against the 15 percent rule.
- World Map Materials alone (10 percent): misses-2-days Barracks 240 to 219, Gate 220 to 200 (9 percent sooner); casual 11 to 12 percent sooner.
- Guild Store: the Energy Potion alone (2 a week) makes misses-2-days Barracks 240 to 218 and Gate 220 to 199 (9 to 10 percent sooner): Stamina is that cohort constraint. The Gold bundle and the Materials bundle alone, and both together, change nothing past 8 percent. One potion a week still fails once the world faucet is added (Barracks 240 to 212, Gate 220 to 197); with no potion the numbers above pass.
- The effect is a cliff: misses-2-days Gate moves 220 to about 197 with any of the small doses, so there is little room between "no effect" and "more than 8 percent sooner".

## Stated assumptions (not in the register)

- Guild Store bundle sizes: Gold bundle 5,000 Gold, Materials bundle 300 Materials (the store must stay a Gold sink: 160 Contribution costs about 8,000 Gold of donations at the proposal rate).
- Avatar level = 1 + wins (one level a win), so Tier IV from Avatar 30.
- Event Medals: 0 (the event ledger is off); the 3 a week cap at tiers III and IV is not exercised.
- Donations are taken from the Gold left after the day upgrades (a donation never outbids a building); a donation the player cannot afford is skipped.
- Cohorts: the four requested (regular perfect attendance, misses 2 days a week, casual, weekend-only), each with donations every present day (Active) and every other present day (HalfActive). Baseline = the same cohort without the new faucets, from the existing cohort engine (ProgressionSimulationBs53, real construction, costs, timers, campaign, login, quests, Circuit and Expedition).

Generated in-engine by WorldGuildEconomySimulationTests (real Castle / Barracks / Gate construction, costs, timers, campaign, login, quests, Circuit and Expedition services). Faucet and donation figures: 180 days; days to level 30: 360 days. Numbers: register 2026-10-19 (candidates). Avatar level = 1 + wins; NPC tier I from the start, II at Avatar 10, III at 20, IV at 30; 4 marches a day; Event Medals 0 (the event ledger is off). Donations come out of the Gold left after the day upgrades.
Guild Store bundle SIZES are not in the register: assumed Gold bundle 5,000 Gold, Materials bundle 300 Materials; Energy Potion = the shop 50 Stamina.

## A. The register as written (candidate)

Per day = total over 180 calendar days / 180 (an absent day earns nothing). Baseline = the same cohort without the new faucets. Added = World Map marches + Guild Store bundles. Net = added Gold minus Gold donated.

| Cohort | Donations | Baseline Gold/day | World Gold/day (% base) | World Materials/day (% base) | Store Gold + Materials/day | Donated/day | Net Gold/day (% base) | Castle / Barracks / Gate 30: before | after |
|---|---|---|---|---|---|---|---|---|---|
| regular, perfect attendance | Active | 42,344 | 4,756 (11.2%) | 317 (10.1%) | 722 + 42 | 4,983 | 494 (1.2%) | 167 / 179 / 181 | 162 / 174 / 176 |
| regular, perfect attendance | HalfActive | 42,344 | 4,756 (11.2%) | 317 (10.1%) | 222 + 0 | 2,500 | 2,478 (5.9%) | 167 / 179 / 181 | 162 / 174 / 176 |
| regular, misses 2 days a week | Active | 13,726 | 3,422 (24.9%) | 228 (10.0%) | 694 + 7 | 3,594 | 522 (3.8%) | 190 / 240 / 220 | 183 / 198 / 197 |
| regular, misses 2 days a week | HalfActive | 13,726 | 3,422 (24.9%) | 228 (10.0%) | 0 + 0 | 1,806 | 1,617 (11.8%) | 190 / 240 / 220 | 183 / 199 / 197 |
| casual (2 trials a day) | Active | 15,380 | 4,671 (30.4%) | 311 (13.4%) | 694 + 42 | 4,917 | 449 (2.9%) | 184 / 235 / 215 | 169 / 188 / 183 |
| casual (2 trials a day) | HalfActive | 15,380 | 4,671 (30.4%) | 311 (13.4%) | 250 + 0 | 2,483 | 2,438 (15.9%) | 184 / 235 / 215 | 169 / 189 / 183 |
| weekend-only play | Active | 4,111 | 1,289 (31.4%) | 86 (9.4%) | 0 + 0 | 1,372 | -83 (-2.0%) | 286 / >360 / >360 | 258 / >360 / >360 |
| weekend-only play | HalfActive | 4,111 | 1,289 (31.4%) | 86 (9.4%) | 0 + 0 | 694 | 594 (14.5%) | 286 / >360 / >360 | 258 / >360 / >360 |

| Cohort | Donations | Materials baseline/day | Added Gold % | Added Materials % | Gold earned by extras | Gold donated | Contribution earned / spent | Skipped donations | Potions, Gold bundles, Materials bundles |
|---|---|---|---|---|---|---|---|---|---|
| regular, perfect attendance | Active | 3,140 | 12.9% | 11.4% | 986,000 | 897,000 | 15,250 / 14,400 | 1 | 52, 26, 25 |
| regular, perfect attendance | HalfActive | 3,140 | 11.8% | 10.1% | 896,000 | 450,000 | 7,650 / 7,520 | 0 | 52, 8, 0 |
| regular, misses 2 days a week | Active | 2,273 | 30.0% | 10.3% | 741,000 | 647,000 | 11,000 / 10,880 | 1 | 52, 25, 4 |
| regular, misses 2 days a week | HalfActive | 2,273 | 24.9% | 10.0% | 616,000 | 325,000 | 5,525 / 5,400 | 0 | 45, 0, 0 |
| casual (2 trials a day) | Active | 2,318 | 34.9% | 15.2% | 965,800 | 885,000 | 15,050 / 14,240 | 5 | 52, 25, 25 |
| casual (2 trials a day) | HalfActive | 2,318 | 32.0% | 13.4% | 885,800 | 447,000 | 7,600 / 7,560 | 1 | 51, 9, 0 |
| weekend-only play | Active | 908 | 31.4% | 9.4% | 232,000 | 247,000 | 4,200 / 4,080 | 1 | 34, 0, 0 |
| weekend-only play | HalfActive | 908 | 31.4% | 9.4% | 232,000 | 125,000 | 2,125 / 2,040 | 0 | 17, 0, 0 |

### Rules on the candidate

- regular, perfect attendance / Active: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 11.2%, Materials 10.1%); no building more than 8 percent sooner: **PASS**
- regular, perfect attendance / HalfActive: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 11.2%, Materials 10.1%); no building more than 8 percent sooner: **PASS**
- regular, misses 2 days a week / Active: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 24.9%, Materials 10.0%); no building more than 8 percent sooner: **FAIL** (Barracks 240 to 198; Gate 220 to 197)
- regular, misses 2 days a week / HalfActive: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 24.9%, Materials 10.0%); no building more than 8 percent sooner: **FAIL** (Barracks 240 to 199; Gate 220 to 197)
- casual (2 trials a day) / Active: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 30.4%, Materials 13.4%); no building more than 8 percent sooner: **FAIL** (Castle 184 to 169; Barracks 235 to 188; Gate 215 to 183)
- casual (2 trials a day) / HalfActive: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 30.4%, Materials 13.4%); no building more than 8 percent sooner: **FAIL** (Castle 184 to 169; Barracks 235 to 189; Gate 215 to 183)
- weekend-only play / Active: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 31.4%, Materials 9.4%); no building more than 8 percent sooner: **FAIL** (Castle 286 to 258); weekend-only pays no more than it earns: **FAIL** (pays 247,000, earns 232,000)
- weekend-only play / HalfActive: world-map faucet at most 15 percent of baseline per day: **FAIL** (Gold 31.4%, Materials 9.4%); no building more than 8 percent sooner: **FAIL** (Castle 286 to 258); weekend-only pays no more than it earns: **PASS** (pays 125,000, earns 232,000)

## B. Proposal (smallest change that passes every rule)

Per day = total over 180 calendar days / 180 (an absent day earns nothing). Baseline = the same cohort without the new faucets. Added = World Map marches + Guild Store bundles. Net = added Gold minus Gold donated.

| Cohort | Donations | Baseline Gold/day | World Gold/day (% base) | World Materials/day (% base) | Store Gold + Materials/day | Donated/day | Net Gold/day (% base) | Castle / Barracks / Gate 30: before | after |
|---|---|---|---|---|---|---|---|---|---|
| regular, perfect attendance | Active | 42,344 | 2,140 (5.1%) | 158 (5.0%) | 722 + 43 | 4,250 | -1,388 (-3.3%) | 167 / 179 / 181 | 166 / 178 / 180 |
| regular, perfect attendance | HalfActive | 42,344 | 2,140 (5.1%) | 158 (5.0%) | 722 + 35 | 2,125 | 737 (1.7%) | 167 / 179 / 181 | 166 / 178 / 180 |
| regular, misses 2 days a week | Active | 13,726 | 1,540 (11.2%) | 114 (5.0%) | 722 + 43 | 3,069 | -807 (-5.9%) | 190 / 240 / 220 | 183 / 225 / 206 |
| regular, misses 2 days a week | HalfActive | 13,726 | 1,540 (11.2%) | 114 (5.0%) | 722 + 13 | 1,535 | 728 (5.3%) | 190 / 240 / 220 | 183 / 227 / 208 |
| casual (2 trials a day) | Active | 15,380 | 2,102 (13.7%) | 155 (6.7%) | 722 + 42 | 4,167 | -1,342 (-8.7%) | 184 / 235 / 215 | 175 / 217 / 199 |
| casual (2 trials a day) | HalfActive | 15,380 | 2,102 (13.7%) | 155 (6.7%) | 694 + 35 | 2,083 | 713 (4.6%) | 184 / 235 / 215 | 176 / 218 / 199 |
| weekend-only play | Active | 4,111 | 580 (14.1%) | 43 (4.7%) | 667 + 3 | 1,181 | 66 (1.6%) | 286 / >360 / >360 | 272 / >360 / >360 |
| weekend-only play | HalfActive | 4,111 | 580 (14.1%) | 43 (4.7%) | 361 + 0 | 590 | 351 (8.5%) | 286 / >360 / >360 | 272 / >360 / >360 |

| Cohort | Donations | Materials baseline/day | Added Gold % | Added Materials % | Gold earned by extras | Gold donated | Contribution earned / spent | Skipped donations | Potions, Gold bundles, Materials bundles |
|---|---|---|---|---|---|---|---|---|---|
| regular, perfect attendance | Active | 3,140 | 6.8% | 6.4% | 515,200 | 765,000 | 15,300 / 8,320 | 0 | 0, 26, 26 |
| regular, perfect attendance | HalfActive | 3,140 | 6.8% | 6.2% | 515,200 | 382,500 | 7,650 / 7,520 | 0 | 0, 26, 21 |
| regular, misses 2 days a week | Active | 2,273 | 16.5% | 6.9% | 407,200 | 552,500 | 11,050 / 8,320 | 0 | 0, 26, 26 |
| regular, misses 2 days a week | HalfActive | 2,273 | 16.5% | 5.6% | 407,200 | 276,250 | 5,525 / 5,440 | 0 | 0, 26, 8 |
| casual (2 trials a day) | Active | 2,318 | 18.4% | 8.5% | 508,360 | 750,000 | 15,000 / 8,160 | 6 | 0, 26, 25 |
| casual (2 trials a day) | HalfActive | 2,318 | 18.2% | 8.2% | 503,360 | 375,000 | 7,500 / 7,360 | 3 | 0, 25, 21 |
| weekend-only play | Active | 908 | 30.3% | 5.1% | 224,400 | 212,500 | 4,250 / 4,160 | 0 | 0, 24, 2 |
| weekend-only play | HalfActive | 908 | 22.9% | 4.7% | 169,400 | 106,250 | 2,125 / 2,080 | 0 | 0, 13, 0 |

### Rules on the proposal

- regular, perfect attendance / Active: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 5.1%, Materials 5.0%); no building more than 8 percent sooner: **PASS**
- regular, perfect attendance / HalfActive: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 5.1%, Materials 5.0%); no building more than 8 percent sooner: **PASS**
- regular, misses 2 days a week / Active: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 11.2%, Materials 5.0%); no building more than 8 percent sooner: **PASS**
- regular, misses 2 days a week / HalfActive: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 11.2%, Materials 5.0%); no building more than 8 percent sooner: **PASS**
- casual (2 trials a day) / Active: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 13.7%, Materials 6.7%); no building more than 8 percent sooner: **PASS**
- casual (2 trials a day) / HalfActive: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 13.7%, Materials 6.7%); no building more than 8 percent sooner: **PASS**
- weekend-only play / Active: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 14.1%, Materials 4.7%); no building more than 8 percent sooner: **PASS**; weekend-only pays no more than it earns: **PASS** (pays 212,500, earns 224,400)
- weekend-only play / HalfActive: world-map faucet at most 15 percent of baseline per day: **PASS** (Gold 14.1%, Materials 4.7%); no building more than 8 percent sooner: **PASS**; weekend-only pays no more than it earns: **PASS** (pays 106,250, earns 169,400)
