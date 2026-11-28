# Economy diagnostic, Malaysia soft launch (2026-10-22)

Task MT-122. Internal doc. No code, constant or test changed by this work.
Pinned HEAD at read time: `1eb5a9200` (branch `ms/beta-metagame-surfaces-2026-09-29`). Several seats share trees; re-pin before acting on any figure.

## 0. Method and evidence grade

- No Unity run. `CombinedSixMonthEconomySimulationTests` asserts relationships only and prints no ledger, so a run would add no numbers. Every figure below is DERIVED by reading constants (file + name given), not MEASURED. Where a figure needs a run it says so.
- Currency conversion: RM to USD is an ASSUMPTION of about RM4.4 per USD (not sourced; Play local price tiers decide the real MYR price). RM10-30 is about US$2.3-6.8; RM300 is about US$68.
- Assert relationships, not magnitudes: the findings that matter are the relationships (F2P gem income is finite, ladder is flat, ceiling is below whale spend), not the exact numbers.

## (a) F2P player

### Gems per day by source
| Source | Gems/day | Basis |
|---|---|---|
| Daily login | 0 | `DailyLoginQuestsService.LoginTable`: Gold/Materials/Stamina/PassXp/Chest only |
| Daily quests | 0 | `GrantQuestRewards`: Gold, Materials, Stamina, Pass XP only |
| Battles (replay) | 0 | `BattleResultRewards.Compute`: Replay pays nothing |
| Battles (first clear) | 8 per stage, 440 per chapter finale | `CampaignGemRewardRules.RegularStageGems`, `ChapterFinaleGems` |
| Battle Pass free track | 0 (Gold only) | `BattlePassOpenValues.FreeTierGold` |
| Events | 0 | `EventLedgerActive` is false; Event Medals mint 0 |
| Start balance | 150 once | `PlayerProfile.gems` default |

Relationship: Gems are a finite, one-time campaign faucet, not a daily income. Lifetime total Ch1-18 = 11,880 (`CampaignGemRewardRules.LockedTotalCh1Through18`), 495 regular stages + 18 finales = about 660 per chapter. After the campaign is cleared, F2P gem income is zero.

### Gold per day (capped sources, all derived)
- Solo Circuit 1,250 (`SoloCollectionCircuit.MaxGoldPerDay`)
- Expedition 900 (`EmpireExpeditionOpenValues.DailyExpeditionGoldCap`), costs 3 x 10 Stamina
- Battle Pass free: 15,000 per 28-day season = about 536/day (`FreeTierGold` sum, `SeasonLengthDays`)
- Login about 86/day average (150+150+300 over a 7-day cycle), quests 75/day (`QuestGold` 25 x 3)
- Total about 2,850/day at every cap; campaign first-clear Gold is extra and not in the simulation.
- Six-month sim (183 days) F2P repeatable Gold (circuit + expedition + free pass) = 228,750 + 164,700 + 90,000 = 483,450, which the test asserts is below the Empire L30 sink.

### Stamina
- Cap 100 (`PlayerProfile.maxStamina`), regen +1 per 180 min = 8/day (`StaminaRegen.IntervalMinutes`).
- Free adds: quests 9/day (`QuestStamina` 3 x 3), login about 3.6/day. Total about 20.6/day. Campaign attempt costs 1 (`GameBootstrap.CampaignStaminaCostPerAttempt`); Expedition costs 10 per clear.
- Refills per day for F2P: 0 assumed. The ladder (`ShopStaminaCatalog.GemCosts` 30/60/120/240, max 4 per rolling 24h, +50 each) is gated by `ReviewBuild.IsOn`; in a store build `TryGetNextGemCost` refuses. Max possible is 4/day (450 gems for 200 Stamina).
- Store-build caveat: `DailyLoginQuestsOpenValues.QuestClaimAvailable` is false without `MOD_DEMO_DATA`, so quest Stamina/Gold may be zero in a store build until a server claim exists. Login goes through the server `DailyLoginClaimFlow`.

### Time to milestones
- First 5-star (derived, `CollectionPackReceiptService` thresholds, `CollectionPackCatalog`):
  - Single Sigil 150 gems: 3% per draw, expected about 5,000 gems per 5-star, never advances pity (0 High draws).
  - Scout Cache 800: P(5-star+) about 24% per pack, expected about 3,350 gems.
  - Warband 1,650: about 40%, expected about 4,100.
  - Legion Cache 4,000: 100% (`FloorMinRarity` 5), the only deterministic route.
  - Campaign pace: about 660 gems per chapter, so Legion (3,850 more gems after the 150 start) needs about 6 chapters, about 166 stages. At the 100 starting Stamina plus about 20/day with no Expedition that is about 4-8 days stamina-bound; with Expedition and real battle time expect 10-14 days. A Scout-only F2P reaches the first pack around day 2-4 and hits the 5-star in expectation around day 6-10.
- Full 10-card deck at level 25: ambiguous in the brief. Players already own 10 starter cards at level 1 (`GameBootstrap.ApprovedStarterCollectionCardIds`).
  - Card level reading: `CollectionTrainingRules.XpCostForNextLevel` = 100 x level, so one card to L25 = 100 x (1+...+24) = 30,000 XP; ten cards = 300,000 XP. XP comes only from burning cards (`CollectionBurnRules.TrainingXpByRarity` 10/25/60/150/350/800/1800). Expected XP per gem is about 0.30-0.38 (Scout best), so 300,000 XP is roughly 790,000 gems. F2P lifetime 11,880 gems yields about 4,500 XP, about 1.5% of the target. Not reachable by F2P at any day count; one card needs about 79,000 gems.
  - Empire reading (Castle L25): cumulative Gold to Castle L25 about 310,450 (`PlayerEmpireData.GoldCostToReachCastleLevel`), about 109 days at the Gold caps above, before build timers.
  - Needs owner clarification of which "level 25" the launch target means.

## (b) Light spender and whale

Catalog (`PurchaseCatalog.Products`, mirrored from `docs/IAP_PLAN_2026-10-18.md`): $0.99/150, $4.99/750, $9.99/1,500, $19.99/3,000, $49.99/7,500 gems; `monthly_gem_ledger` $9.99 = 50 gems/day x 30 = 1,500; `first_muster_bundle` $9.99 once = Scout Cache + 670 gems + 1 Energy Potion. Rolling 30-day ceiling $49.99 (`PurchaseCatalog.RollingCeilingUsdCents` 4999, `CeilingWindowDays` 30).

Gems per USD is flat at about 150 across all five packs (151.5, 150.3, 150.2, 150.1, 150.0). The smallest pack is the best rate by about 1%. There is no volume ladder.

- Light spender (RM10-30, about 330-1,000 gems/month): one Scout Cache per month, or the first_muster_bundle once. About 1.0-1.3 extra Scout-equivalents versus the F2P campaign pace of roughly 3-4 in the first month. Over the first 30 days spend roughly doubles gem supply; after campaign exhaustion it is the only gem income.
- Whale (RM300+, about $68+): blocked by design. The $49.99 ceiling caps any account at 7,500 gems per 30 days (about RM220), with `PURCHASE_LIMIT_REACHED` beyond that. Max yearly spend about $600 = about 90,000 gems, about 34,000 XP (about 11% of the 300,000 XP deck target) and about 11 Legion packs per year at the cap. The RM300+ whale persona does not exist under the current ceiling; revenue per paying user is capped at about 8x the light spender's top end.
- Outpacing F2P: at ceiling a payer gets 7,500 gems/month, 100% more than the F2P lifetime campaign total after 1.6 months and equal to F2P's whole campaign every 47 days.
- Fairness: pity counts only High draws (`CollectionPackReceiptService.TryResolveDraw`): 5-star+ forced at 10 High draws without one (`HighPityMissesFor5StarPlus`), 7-star at 60 (`HighPityMissesFor7Star`). High draws per pack: Scout 1, Warband 2, Legion 4, Single 0. F2P reaching the 5-star pity needs 10 Scouts = 8,000 gems = 67% of lifetime campaign gems, so pity does NOT meaningfully protect F2P; the 7-star pity needs 60 High draws = 48,000 gems, over 6 months at the ceiling. The guaranteed lines that matter are the pack floors: Scout 2-star, Warband 3-star, Legion 5-star (`FloorMinRarity`); only Legion guarantees a 5-star, at 4,000 gems. `normalPityMisses` is tracked but never forces a draw; the Shop banner advertises High pity only.

## (c) Sinks and sources after day 30

- Gold: sources about 2,850/day capped; sinks dwarf them. Castle L1-L30 alone = 727,450 Gold (derived sum of `GoldCostToReachCastleLevel`), more than the whole F2P six-month sim income of 483,450, plus Barracks and Gate. Gold is scarce, not inflating. Loyalty Gold (500/2,000/4,000/8,000 rungs = 180,000) needs 80,000 gems spent = about $533 at 150 gems/$, beyond the monthly ceiling for 11 months.
- Gems: F2P source goes to zero once campaign is cleared; sinks are packs, stamina ladder (review only), VIP. This is a dead currency for F2P after the campaign, not inflation. Payers' gems accumulate only as fast as the ceiling allows.
- Stamina: sources 20.6/day versus Expedition 30/day plus campaign 1/attempt; always scarce for F2P, which is the intended pull to the ladder (30/60/120/240 gems for 50, escalating, 4/day).
- VIP is dominated: Monthly 3,000 gems (`VipSubscriptionOpenValues.MonthlyGemPrice`) buys 4 claims x 50 = 200 Stamina; the ladder buys the same 200 Stamina for 450 gems. VIP costs 6.7x as much. Weekly 800 / Fortnight 1,500 are likewise dominated.
- Event Medals dead in beta (`EventLedgerActive` false). GuildContribution and DragonRelic exist as enum values with no checked source in this pass.
- Loyalty accrues 1 point per 10 gems spent (`GemsPerLoyaltyPoint`); a ceiling-capped payer earns at most 750 points/month, the 8,000 top rung is about 11 months away.

## (d) Price ladder versus comparable shipped games

| Title | Pack ladder (USD price: amount) | Value spread | Source |
|---|---|---|---|
| Myriad of Dragons | $0.99:150, $4.99:750, $9.99:1,500, $19.99:3,000, $49.99:7,500 | about 150 per $ flat, smallest best | `PurchaseCatalog.Products` |
| Clash Royale (fan wiki) | $0.99:80, $4.99:500, $9.99:1,200, $19.99:2,500, $49.99:6,500, $99.99:14,000 | 80 to 140 per $, +75% from smallest to largest | https://clashroyale.fandom.com/wiki/Gems?oldid=5302 (also https://clashroyale.fandom.com/zh/wiki/Gems); no official Supercell page found |
| Pokemon TCG Pocket (late-2024 guide) | $0.99:5, $4.99:26, $9.99:57, $19.99:120, $39.99:250, $99.99:690 Poke Gold | about 5.1 to 6.9 per $, +37% | https://gamewith.net/pokemon-tcg-pocket/48602 ; later snapshot lists different top tiers (500 at $99.99), so unverified: https://apppricinglab.com/iap/apple/6479970832 |
| Marvel Snap (undated guide) | Gold 300, 700, 1,450, 2,600, 3,850, 8,000 for $4.99 up to $99.99 | about 60 to 80 per $, +33% | https://marvelsnapzone.com/the-ultimate-guide-to-bundles/ ; secondary mention in https://www.bluestacks.com/blog/game-guides/marvel-snap/msvn-bundles-guide-en.html |

First-purchase offers:
- Searches found no sourced first-purchase double-gems offer for Clash Royale or Pokemon TCG Pocket, so no claim is made about them. Clash Royale gives 100 gems at install (source: the Clash Royale fandom Gems page above), and the App Store listing shows "Special Offer" bundles priced $2.99-$9.99 with contents unlabelled (https://apps.apple.com/us/app/clash-royale/id1053012308).
- Marvel Snap: one guide cites a $3 Welcome Bundle with a variant, avatar and 700 Gold (https://marvelsnapzone.com/the-ultimate-guide-to-bundles/); unverified and undated, so use as a directional reference only.
- Our first_muster_bundle $9.99 = Scout Cache (800 gem price) + 670 gems + Energy Potion (30 gems at ladder step 1) = about 1,500 gem-equivalent, identical to the plain $9.99 1,500-gem pack. It carries no first-purchase uplift. The monthly_gem_ledger is the same 1,500 gems for $9.99 but drip-fed, with no backfill of missed days, so it is strictly worse than the pack unless it is meant as a retention hook.
- Relationship that holds against every sourced comparator: the three titles' ladders reward bigger packs by +33% to +75%; ours rewards them by 0%, and our two "value" products also carry 0% bonus.
- Evidence limits: sources are fan wikis/guides, not official store pages. Re-verify in Play Console price templates before launch. No Malaysian (MYR) comparator prices were found.

## (e) Risks ranked and the constants to tune (nothing changed)

1. Gems have no repeatable F2P faucet. Tune: add a daily/weekly gem line, e.g. `DailyLoginQuestsService.LoginTable` (a Gems field does not exist, so this needs a new field and an owner call) or `BattlePassOpenValues.FreeTierGold` neighbours; or reduce reliance by lowering `CollectionPackCatalog` costs. Cheapest existing knob: `CampaignGemRewardRules.RegularStageGems` (8) and `ChapterFinaleGems` (440), but they only stretch a finite pool; `LockedTotalCh1Through18` and the `CampaignMapPresenter.ApplyLockedCampaignGemRewards` check must move with them.
2. Flat 150 gems per $ and a value-neutral first-purchase bundle. Tune: `PurchaseCatalog.Products` GemGrant values (gems_750, gems_1500, gems_3000, gems_7500) and `first_muster_bundle` GemGrant (670); the server mirror `CloudCode/MonetizationContracts ApprovedIapCatalog` must change in step.
3. $49.99 rolling ceiling blocks the RM300+ whale and caps revenue. Tune: `PurchaseCatalog.RollingCeilingUsdCents` (4999) and the server equivalent; an owner/compliance call, not a balance tweak.
4. Pity does not protect F2P (10 High draws is 67% of lifetime gems; Single packs never count). Tune: `CollectionSchemaRules.HighPityMissesFor5StarPlus` (10), `HighPityMissesFor7Star` (60), and Single Sigil High-draw count in `CollectionPackCatalog` (`new CollectionPackSku(SingleSigilSkuId, 150, 1, 0, 0)`); also floors `FloorMinRarity` on Scout/Warband.
5. Card level 25 across a deck is unreachable and burn-only (about 0.3-0.4 XP/gem). Tune: `CollectionTrainingRules.XpCostForNextLevel` (100 x level), `CollectionBurnRules.TrainingXpByRarity`.
6. VIP is dominated by the Stamina ladder. Tune: `VipSubscriptionOpenValues.MonthlyGemPrice` (3000), `WeeklyGemPrice` (800), `FortnightGemPrice` (1500), `PlanMaxClaims`.
7. Quest and login income are gated in store builds, so real-build Stamina/Gold income is lower than the table. Tune/ship: `DailyLoginQuestsOpenValues.QuestClaimAvailable` path (server claim), `StaminaRegen.IntervalMinutes` (180) if the free 8/day is too tight.
8. Stamina ladder disabled in store builds (`ReviewBuild.IsOn` in `ShopStaminaCatalog.TryGetNextGemCost`), removing the main gem sink and the stamina-to-gem pull for payers. Tune: `ShopStaminaCatalog.GemCosts` (30/60/120/240) once enabled; `EmpireExpeditionOpenValues.StaminaCostPerClear` (10).

## Top 5 risks (summary)
1. No repeatable gem income for F2P after the finite 11,880-gem campaign pool.
2. Flat 150 gems/$ ladder and first_muster_bundle with zero uplift (comparators give +33% to +75% for big packs).
3. $49.99/30-day ceiling makes the RM300+ whale path impossible.
4. Pity and guarantees are out of F2P reach (10 High draws = 8,000 gems; only a 4,000-gem Legion pack guarantees a 5-star).
5. Level-25 deck is unreachable by any route (about 300,000 XP, about 790,000 gems) and the term needs defining.
