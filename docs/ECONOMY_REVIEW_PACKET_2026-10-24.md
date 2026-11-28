# Economy review packet for AD and BS (CC13, 2026-10-24)

Attach this whole file to the AD and BS rooms. They cannot read the repo, so everything they may use is here. Source: docs/ECONOMY_DIAGNOSTIC_2026-10-22.md (derived from code constants, not measured). Anything not in this file is NOT a fact for this review; say "unknown" instead of using memory.

## Facts (current code)
- Free Gems today: 150 once at start, 8 per regular campaign first clear, 440 per chapter finale. Lifetime Ch1-18 = 11,880. Daily login, daily quests, battles, Battle Pass free track and events pay 0 Gems today. After the campaign is cleared, free Gem income is 0.
- Free Gold per day, all caps: about 2,850. Castle L1-L30 costs 727,450 Gold, so Gold is scarce.
- Stamina: cap 100, +8/day regen, about 20/day free adds. Campaign attempt costs 1, Expedition 10.
- Paid packs: $0.99 150, $4.99 750, $9.99 1,500, $19.99 3,000, $49.99 7,500 Gems. About 150 Gems per $, flat.
- Rolling spend ceiling $49.99 per 30 days (server enforced).
- Packs: Single Sigil 150 Gems (3% five-star, no pity progress), Scout Cache 800 (about 24% five-star+), Warband 1,650 (about 40%), Legion Cache 4,000 (guaranteed five-star+).
- Pity counts High draws only: 5-star+ forced after 10 High draws, 7-star after 60. Scout gives 1 High draw, Warband 2, Legion 4, Single 0.
- VIP monthly costs 3,000 Gems for 200 Stamina that the Stamina ladder sells for 450 Gems.

## LOCKED by the owner. Do not propose changing any of these.
1. Free Gems come only from campaign first clears, quests and daily login. Events pay no Gems. Login streak pauses, never resets.
2. Flat IAP rate, NO first-purchase bonus. first_muster_bundle = 1 Scout Cache + 670 Gems + 1 Energy Potion, one-time.
3. Monthly ledger = 50 Gems/day for 30 days = 1,500 Gems, $9.99.
4. $49.99 rolling 30-day ceiling for the closed test.
5. Pack pity and floors as above. VIP is convenience-only.

## Questions (only these)
Q1. Free Gems from daily login and daily quests are allowed by lock 1 but pay 0 today. Propose a daily Gem amount for login (with a day-7 bonus) and for the three daily quests, and a weekly amount if you want one. Give day-1, day-7 and day-30 totals for a free player and say how many Scout Caches the free player gets in the first 30 days including the 11,880-Gem campaign pool at a realistic clear pace.
Q2. Must free-Gem claims be validated by the server before a public release? The two-bucket wallet decision keeps free Gems client-side.
Q3. Is anything in the facts above a fairness problem for a free player or a spender that the locks do not already cover? Name it and the smallest fix that stays inside the locks.
For every number you propose give the comparable shipped game and a source link you actually opened. If you cannot, mark it UNVERIFIED.
Reply as: table of changes (APPROVE / CHANGE with the exact new number / REJECT) plus the three answers.
