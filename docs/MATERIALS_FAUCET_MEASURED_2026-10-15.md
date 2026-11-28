# Materials faucet, measured (CR-121, updated CR-137: package C)

> **CURRENT (CR-137, D397 FINAL, package C).** Circuit **800** per trial (ceiling 2,400 a day until the carryover bank, CR-138, raises it to 4,800); daily login **100** flat; daily quests **100** each (300 a day); campaign chapter 1 unchanged (6,700), chapters 2-18 **50** per first-clear stage (501 stages = 25,050), total **31,750**; Expedition / Frontier 200 (unchanged). No server rule holds any of these values (the CloudCode grep finds Materials only in the CC10 Frontier rows). The older sections below are history; their regular-player table is replaced by this one.
>
> Regular player, cumulative Materials earned (same policy and assumptions as before: Stamina-limited, no Stamina bought, campaign unslowed by the Gate, every quest done; computed by a line-for-line mirror of the loop, pinned by the test):
>
> | Day | Campaign | Expedition | Circuit | Login | Quests | **Total** |
> |---:|---:|---:|---:|---:|---:|---:|
> | 30 | 17,250 | 5,800 | 72,000 | 3,000 | 9,000 | **107,050** |
> | 60 | 28,250 | 9,800 | 144,000 | 6,000 | 18,000 | **206,050** |
> | 90 | 31,750 | 16,800 | 216,000 | 9,000 | 27,000 | **300,550** |
> | 120 | 31,750 | 25,200 | 288,000 | 12,000 | 36,000 | **392,950** |
> | 150 | 31,750 | 33,600 | 360,000 | 15,000 | 45,000 | **485,350** |
>
> Castle + Barracks + Gate (544,500) is reached a little after day 165 at this pace; the Circuit is about 74% of the faucet. The "campaign funds all ten buildings" claim (1,815,000) is false: the campaign pays 31,750, 1.7% of it.


Read-only measurement. No value was changed. The numbers come from the real code and data through `Assets/Scripts/Empire/MaterialsFaucetMeasurement.cs`; `Assets/Tests/Editor/MaterialsFaucetMeasurementTests.cs` pins them. The tests were written, NOT run (no Unity run); the daily-player numbers below were computed by a line-for-line mirror of the same loop, so the first real run is the confirmation.

## Headline
- The whole campaign (513 stages) grants **6,700** Materials, all in Chapter 1. Chapters 2 to 18 grant 0. Replays grant nothing.
- Taking ONE building from Lv 1 to Lv 30 costs **181,500**. Castle + Barracks + Gate = **544,500**. All ten laddered buildings = **1,815,000**.
- The comment above `EmpireMaterialsLadder` says the 1,815,000 total matches "the existing campaign Materials faucet exactly". That is not what the code does: the campaign is 6,700, **0.37%** of 1,815,000.
- A regular player (below) has earned **582,025** Materials by day 150 with the D387 Circuit (1,200 per trial). Before D387 it was 64,650.

## Sources
| # | Source | Materials | Limit | Code |
|---|---|---|---|---|
| 1 | Campaign first clear | 1-1: 300, 1-2: 450, 1-3: 650, 1-4: 900, 1-5 to 1-12: 550 each. Total 6,700. Chapters 2-18: 0 | First clear only; replay = 0 | `CampaignMapPresenter.cs:184-195` (stage rows), `:135` (`Chapter1LateStageMaterials = 550`), grant `HomePagePresenter.cs:739`, replay rule `BattleResultRewards.cs:33` |
| 2 | Empire Expedition clear | 200 per clear | 10 Stamina per clear; 900 Gold daily cap / 300 Gold per clear = 3 clears = **600/day** | `EmpireExpeditionCatalog.cs:47,50,55,58`, grant `EmpireExpeditionClearTransaction.cs:178` |
| 3 | Frontier missions (CC10) | 200 per mission claim (Patrol, Rescue, Convoy) | Daily limits 3 + 2 + 1 = 6, but the **same 900 Gold cap is shared with the Expedition**, so 3 claims/day in total. 1,200/day if only the limits applied | `Cc10Rules.cs:19,21,39-41`, server `CloudCode/CC10Frontier/CC10Rows.cs:182-188`, `CC10FrontierService.Missions.cs:280,292` (claim refused when the Gold cap would be exceeded) |
| 4 | Solo Collection Circuit | **1,200 per trial (D387, was 50)** x 3 trials = 3,600/day; the 7-day cycle pays no Materials (CR-128, was 125 and clipped to 0 by the ceiling) | Daily ceiling **3,600** (was 275) | `SoloCollectionCircuit.cs:111,119,141`; bonus flag `:277`, reset only after a gap `:311` |
| 5 | Daily login | 3 + tier (tier 0-5 repeating) = 33 per 6 days, 5.5/day | Once per UTC day | `DailyLoginQuestsService.cs:27`, grant `:206` |
| 6 | Daily quests | 2 per quest x 3 = 6/day | 3 slots/day | `DailyLoginQuestsService.cs:33`, grant `:218` |
| 7 | Shop loyalty | 50 (250 pts) + 100 (500 pts) + 250 (2,000 pts) = 400 once | Needs Gem spend (paid) | `ShopLoyaltyService.cs:197-199`, grant `:485` |
| - | Mail rewards | Server-defined (`MailContracts.cs:14` names materials); no client value to measure | - | not measured |
| - | Tavern / Research | These are Materials SINKS (`Cc10Rules.cs:14` 5,400 for the Tavern), not grants | - | - |

Greps for `constructionMaterials` writes found exactly four client grant sites (campaign, Expedition, login/quest, loyalty). Shop packs, events and Battle Pass grant none.

## Findings
1. **After D387 (CR-126) the Circuit is the dominant faucet: 3,600 a day against 600 for the Expedition.** The 125 cycle Materials bonus is removed (CR-128): it was clipped to 0 by the ceiling, so the totals below did not change.
1b. *(history)* **The Circuit's "7-day cycle" Materials bonus (125) paid once per streak, then was removed in CR-128.** `cycleBonusClaimed` is set at the first 7-day streak and is reset only when a day is missed (`SoloCollectionCircuit.cs:277,311`). An unbroken daily player gets 125 once, not every seven days.
2. **Stamina, not caps, limits the regular player.** The code has no passive regeneration. Stamina comes from the 100 start, login (+5) and quests (+3 each, 9/day). Fourteen a day cannot fund both 8 campaign wins (1 each) and the 30 an Expedition cap needs.
3. **Expedition and Frontier are one faucet.** The server shares the 900 Gold cap, so running both does not double the Materials.

## The ladder (sink)
| Item | Materials | Code |
|---|---|---|
| One building, Lv 1 to 30 | 5x1,100 + 5x2,200 + 5x4,400 + 5x7,700 + 5x11,000 + 4x12,375 = 181,500 | `EmpireBuildingRoster.cs:201-206` |
| Castle + Barracks + Gate | 544,500 | 3 x 181,500 |
| All ten laddered buildings | 1,815,000 | 10 x 181,500 |

## Regular player, cumulative Materials EARNED (not net of spending), with the D387 Circuit values (1,200 per trial, 3,600 a day)
Policy: login claim, 8 campaign wins a day in stage order (1 Stamina each), 3 quests, 3 Circuit trials, then Expedition/Frontier clears with the Stamina left (max 3). From a fresh profile (100 Stamina, cap 100). Assumptions that are NOT in the code: the Gate/Castle gates never slow the campaign (so the campaign share is an upper bound), no Stamina is bought, the wins cost no Stamina once the campaign is cleared (the 513th stage falls on day 70 because Stamina, not the 8 wins, limits the pace), every quest is completed by the daily wins. The Circuit trials cost no Stamina and have no unlock condition in the code. The totals were computed by a line-for-line mirror of the loop (Unity was not run); the test pins them.

| Day | Campaign | Expedition / Frontier | Circuit | Login | Quests | **Total** |
|---:|---:|---:|---:|---:|---:|---:|
| 30 | 6,700 | 5,800 | 108,000 | 165 | 180 | **120,845** |
| 60 | 6,700 | 9,800 | 216,000 | 330 | 360 | **233,190** |
| 90 | 6,700 | 16,800 | 324,000 | 495 | 540 | **348,535** |
| 120 | 6,700 | 25,200 | 432,000 | 660 | 720 | **465,280** |
| 150 | 6,700 | 33,600 | 540,000 | 825 | 900 | **582,025** |

Before D387 (Circuit 50 per trial, ceiling 275) the same player had 17,470 / 26,315 / 38,160 / 51,405 / 64,650 at the same days.

## What it means
- Castle + Barracks + Gate (544,500) is covered by about day 140 for a player who clears the Circuit every day; all ten laddered buildings (1,815,000) by about day 470.
- The theoretical ceiling with unlimited Stamina is 600 (Expedition) + 3,600 (Circuit) + 5.5 (login) + 6 (quests) = about 4,212 a day.
- The Circuit alone is about 86% of the daily faucet, and it needs no Stamina: the pace of the economy is now set by one daily screen, not by Stamina.
