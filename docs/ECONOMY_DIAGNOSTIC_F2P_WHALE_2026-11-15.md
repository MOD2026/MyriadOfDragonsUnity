# F2P / whale diagnostic (CC13, 2026-11-15) - DIAGNOSTIC ONLY, nothing here is locked

Inputs: WH423 `FREE_GEM_INCOME_30D.md` (source/config audit, file:line per number), `docs/MONETISATION_PROPOSED_2026-11-14.md`, BS-14 (arithmetic only). Closed test has `wallet=false`, `store_iap=false`: this is about the PUBLIC plan, not the test.

## Numbers (from code)
- Free Gems per 30 days: REALISTIC 710 (login 350 + daily quests 360), MAX 2,510 (adds campaign first clears 1,800). Achievements, free Battle Pass, events: 0 Gems.
- Pack prices: Sigil 150 (1 draw), Scout 800 (5 draws, min rarity 2), Warband 1,650 (9 draws, min 3), Legion 4,000 (20 draws, min 5).
- Pity: forced 5+ after 10 draws below 5; forced 7-star after 60 draws below 7 (counters on PlayerProfile). Duplicate-to-credit conversion NOT FOUND.

## What each player gets in 30 days (pack arithmetic)
| Player | Gems | Scouts (800) | Draws | Pity reached |
|---|---:|---:|---:|---|
| Free, realistic | 710 | 0 (0.9) | 4 singles | no |
| Free, max (everything) | 2,510 | 3 | 15 | 5+ pity once |
| $20 (1,920 incl. 20% first bonus) | 1,920 | 2 (+2 Sigil) | 12 | 5+ pity once |
| $100 (10,800 incl. bonus) | 10,800 | 13 (+2 Sigil) | 65 | 7-star pity once (needs 60) |

## Findings
1. A realistic free player cannot afford even one Scout Cache per month (710 < 800): one Scout every ~34 days. The full-engagement ceiling (2,510) is 3.5x that.
2. $20 buys ~2.7x a realistic free month; $100 buys ~15x (4.3x the free maximum). The 7-star pity (60 draws) is reached inside ONE $100 purchase and never by a free player within a year at the realistic rate (60 draws = 12 Scouts = 9,600 Gems = 13.5 months).
3. Per-draw price RISES with bundle size: Sigil 150, Scout 160, Warband 183, Legion 200 Gems per draw. Bulk is dearer per draw (the bundle buys a rarity floor). Unusual vs the genre; confirm it is intended. Spenders get floors, not discounts.
4. Duplicate conversion is not implemented (or not found): a duplicate pull is a dead draw, which hurts free players most.
5. Free Battle Pass pays Gold only; events pay no Gems: the free Gem faucet is narrow (login + quests + one-off campaign).

## Verdict (PROPOSED, for owner/BS)
- Closed test: fine (no purchases).
- Public launch: do NOT lock the Gem ladder or sell random packs until: (a) duplicate conversion exists and is shown, (b) the free Gem faucet allows >= 1 Scout per ~2 weeks at realistic play (raise daily quests or add a weekly Gem source, or lower Scout), (c) the per-draw ladder is intentional and documented, (d) odds/pity/pool are shown before purchase.
- Unknown: real engagement rates, whale spend distribution (no public number).
