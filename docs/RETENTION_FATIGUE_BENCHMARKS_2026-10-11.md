# BS-04 — Retention and fatigue benchmarks

Date: 2026-10-11. Documentation only. Status: evidence and proposed evaluation bands, not economy approval. Canonical checkout: `ms/beta-metagame-surfaces-2026-09-29`; inspected HEAD `dee1cabc6bb9a4408293db4a6339ad7d3595a486`, descendant of `a4144f02`. Tests: **NOT RUN (owner order)**. No Unity, builds or simulations executed.

## 1. Benchmark table and limits

D1/D7/D30 mean install-cohort users active on that exact day, not cumulative return. Session duration is per session, not daily playtime. First-week cohort means accounts in their first seven days; a global engagement average is not a first-week benchmark. Public title-specific retention and first-week session data for the named games were not verified. Never substitute genre averages for their private analytics.

| Source / population | D1 | D7 | D30 | Average session duration reported | Sessions/day reported | First-week session metrics |
|---|---:|---:|---:|---|---|---|
| GameAnalytics 2026 report; 2025 calendar data, all mobile genres, P50 | Approximately 22% | Just under 4% | Approximately 0.7–0.8% | Approximately 3.1–3.5 min | Approximately 3.8 | **UNVERIFIED**; report values are not first-week cohorts |
| GameAnalytics 2025 report; 2024 data, all mobile genres, P50 | **UNVERIFIED**: page narrative and chart description disagree; no selected D1 figure | 3.42–3.94% | **UNVERIFIED**: report uses D28 | 5–6 min | Approximately 4 | **UNVERIFIED** |
| GameAnalytics 2025 report; general midcore discussion, not card-only | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | 10–15 min, contextual range | 6–7, contextual range | **UNVERIFIED** |
| GameAnalytics 2025 Card / Strategy genre cuts | Exact figures **UNVERIFIED** in this review | **UNVERIFIED** | **UNVERIFIED**; D28 is not D30 | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** |
| GameAnalytics 2026 Card / Strategy / collection-RPG cuts | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED**: report explicitly omits genre cuts |
| AppFollow 2026 KPI guide; broad mobile-game editorial ranges, not a disclosed card-game cohort | 25–35% | 10–15% | 2–5% | Comparable numeric figure not used | Comparable numeric figure not used | **UNVERIFIED** |
| Marvel Snap, Hearthstone, Clash Royale, Summoners War, RAID, AFK Arena, Genshin: individual title cohorts | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** | **UNVERIFIED** |

Sources: [GameAnalytics 2026](https://www.gameanalytics.com/reports/2026-mobile-pc-gaming-benchmarks), [GameAnalytics 2025](https://www.gameanalytics.com/cn/reports/2025-mobile-gaming-benchmarks), [AppFollow KPI guide](https://appfollow.io/blog/mobile-game-kpis).

The 2026 report samples live games above its MAU threshold, not prototypes. The 2025 Card grouping is not established as exclusively collectible battlers; do not assume it excludes other card games. AppFollow ranges use a different, less explicit methodology and cannot be pooled with GameAnalytics medians. Card/collection/strategy segmentation and OS, country, acquisition source and payer mix must accompany Myriad comparisons. First-week engagement remains a measurement gap, not a licence to invent a target from a published all-user average.

Supplementary report: [Mobile Casual Benchmarks 2025](https://files.gameindustrylibrary.com/documents/mobile-casual-benchmarks-report-2025.pdf). It is a casual/advertising-oriented population, not a clean collection-battler cohort; uncertain chart values/units were excluded rather than converted into false precision.

## 2. Shipped energy designs and reported fatigue

Exact first-hour/first-week exhaustion timestamps are **UNVERIFIED for every comparator**. They depend on play speed, build version, level-up grants, events and inventory. No source establishes a universal first paywall. A resource gate with a free recovery path is a wait, not a mandatory purchase.

| Game | First hour / first week design | First wait or purchase pressure | Player-reported fatigue, evidence quality |
|---|---|---|---|
| Clash Royale | Core battles are not restricted by account stamina; publisher explicitly says players can battle without restrictions. Elixir is an in-match resource. Same distinction applies during the first week; exact progression-gate arrival is **UNVERIFIED**. | Card progression and limited reward opportunities are distinct from permission to battle. Do not rely on obsolete chest-slot pacing: its 2025 update changed rewards. | A player reports burnout from facing over-levelled cards/heroes and mode-specific claims. Anecdote, not prevalence or a first-week estimate. |
| Marvel Snap | Standard Ranked has no identified account-stamina entry gate; match Energy is spent on cards. Support describes separate special-mode resources, notably Diner bubs. Exact current beginner progression throughput **UNVERIFIED**; absence of a published stamina gate is not an audited all-mode guarantee. | Collection/mission progression and special-event stakes can constrain goals without forbidding ordinary matches. No verified first-hour purchase requirement. | Players report event-mission grind and stacked reward obligations. Historical anecdotes, not measured early retention. |
| Hearthstone | Core play is free to continue; buying cards is optional. Mana is a match resource. First week centres on learning/collection, not a documented stamina refill timer. | Access to desired cards or paid modes is separate from a stamina wall in core play. Exact first deck-budget frustration **UNVERIFIED**. | Players describe event quests demanding repeated daily attendance. Anecdotal, mode/version dependent. |
| Summoners War | Scenario/dungeon play uses regenerating account Energy; other activity allowances differ. Early quests and progression alter available stock. Precise first-hour/first-week supply **UNVERIFIED**. | Exhausted Energy causes waiting, use of earned stock or refill spending; timing is not fixed. Current regeneration-rate number intentionally omitted because primary-source verification was absent. | A player describes long-term burnout after a patch. It does not establish first-week incidence or one universal cause. |
| RAID | Energy is charged for PvE attempts including failures. A dated specialist guide reports regeneration below cap and beginner missions/quests supporting progression. First-week intensity depends on starter development and repeat farming. | Depletion leads to regeneration or refill sources; paid buying is not the only route. Exact first exhaustion **UNVERIFIED**. | Players report repetitive daily/weekly chores and event burden. Anecdote, not a representative survey. |
| AFK Arena | Campaign is not constrained by an entry-energy pool in the cited design analysis; progression eventually depends on accumulated development resources. First hour can involve repeated attempts; first week introduces idle/progression waits. | A difficulty/resource wall rather than an energy-entry wall. Historical idle-bank duration is not adopted as a current policy value. | Players describe returning repeatedly without progress and resource-collection obligations. Historical anecdote; first-week timing **UNVERIFIED**. |
| Genshin | Exploration/story and Resin-funded repeatable reward collection are separate. Repeatable Domain rewards use Resin at the reward point; tutorial/story is not universally Resin-gated. First-week unlock timing varies. | Resin limits reward farming, not all world play. Exact first Resin exhaustion and paid-refill requirement **UNVERIFIED**. | Players describe daily Resin/commission loops becoming chores and reducing that routine to recover enjoyment. Anecdotes, predominantly established players. |

Matching mechanics sources:
- Clash Royale: [April update: unrestricted battles and changed reward loop](https://supercell.com/en/games/clashroyale/blog/release-notes/april-update/); [Elixir](https://ingame.help.supercellsupport.com/clash-royale/en/articles/elixir.html).
- Snap: [official mode descriptions](https://marvelsnap.helpshift.com/hc/en/3-marvel-snap/faq/92-how-many-game-modes-are-there-and-what-is-the-difference/?p=all%2F1000). This establishes mode distinctions, not a timed beginner stamina experiment.
- Hearthstone: [official free-play description](https://hearthstone.blizzard.com/en-us?promo=false).
- Summoners War: [community Energy reference](https://summonerswar.fandom.com/wiki/Energy). Secondary mechanics evidence; exact current values unverified.
- RAID: [HellHades beginner Energy guide, published March 2024](https://hellhades.com/beginners-energy-guide-raid-shadow-legends/). Specialist secondary source, not current publisher attestation.
- AFK Arena: [Game Developer design analysis](https://www.gamedeveloper.com/design/flexible-time-session-design-in-afk-arena).
- Genshin: [community Domain reward reference](https://genshin-impact.fandom.com/wiki/Domain), [Resin reference](https://genshin-impact.fandom.com/wiki/Original_Resin). Secondary sources, not proof of current beginner timings.

Matching player-report sources (self-selected, cannot establish rates or causal effects):
- [Clash Royale: over-levelled opponents and claim frustration](https://www.reddit.com/r/ClashRoyale/comments/1puxoo2/this_is_annoying/).
- [Snap: High Voltage mission burden](https://www.reddit.com/r/MarvelSnap/comments/1hq5u4n/does_anyone_else_feel_the_high_voltage_hard/).
- [Hearthstone: event quest attendance burden](https://www.reddit.com/r/hearthstone/comments/1qs3cua/this_new_quest_seems_pretty_reasonable_thanks/).
- [Summoners War: long-term burnout report](https://www.reddit.com/r/summonerswar/comments/i2p4y6/the_burnout_is_real_and_this_patch_caused_it/).
- [RAID: daily/weekly chores](https://www.reddit.com/r/RaidShadowLegends/comments/1ixh14a).
- [AFK Arena: repeated visits without progress](https://www.reddit.com/r/afkarena/comments/czs2bw).
- [Genshin: reducing Resin routine](https://www.reddit.com/r/Genshin_Impact/comments/1j6ji32).

## 3. Myriad baseline and target bands

Read-only local evidence: `Assets/Scripts/Save/PlayerProfile.cs:22–23` defaults Stamina/maxStamina to 100; `Assets/Scripts/UI/GameBootstrap.cs:3718` defines Campaign attempt cost 1. The profile comments describe a rolling 24-hour ladder. `docs/Economy_Blueprint.md:200` instead says daily reset; the current request fixes four refills per 24 hours. This report does not reinterpret the authoritative reset or change its implementation. `docs/Shop_V1_Release_Contract.md:76` documents refill clamping/overflow loss. Actual fresh-account grants, free replenishment and all non-Campaign drains have not been established here.

Conditional arithmetic, not simulation: with exactly 100 starting Stamina, cost 1 per attempt, no other drains or grants, 100 attempts are affordable and attempt 101 is blocked. Failures/retries consume the attempt allowance. Minutes/day of exhaustion are **UNVERIFIED**. Resetting refill purchase eligibility does not itself replenish Stamina. The previously described no-free-regeneration rule therefore requires an explicit existing F2P supply trace; do not call this a harmless overnight wait without one.

The request asks for ranges but prohibits invented numbers. Accordingly the following numeric ranges are explicitly **PROPOSED / UNVERIFIED evaluation hypotheses**, not observed benchmarks, approved economy values or implementation instructions. They tune the evaluation of existing content only. If even provisional hypotheses are not authorised, retain the formulas/qualitative criteria and do not adopt the ranges.

| Measure | Proposed evaluation band — UNVERIFIED | Reason and trade-off | Evidence relationship |
|---|---|---|---|
| First forced Stamina stop | No stop during the first complete onboarding/core-loop session; inspect cumulative active play at 30–60 min | Protect first-session understanding; earlier selling may lift refill conversion while losing non-payers. This is a lower-bound review window, not an instruction to force a stop at its end. | Unrestricted core play in Clash Royale/Hearthstone demonstrates the alternative; no source validates an exact Myriad minute. |
| Battles before first wait | Evaluate a floor of 10–20 meaningful completed battles; actual affordable attempts remain production-derived | Enough encounters to learn and make deck choices. At cost 1 and default 100 stock, reducing allowance to this band would contradict current values; do not do it. Completed battles and paid attempts are different denominators. | Production arithmetic above; exact desirable floor **UNVERIFIED**. |
| Comfortable voluntary session | 5–15 active min, with ability to stop after an existing result/claim | Anchored to published broad-mobile 5–6 and general-midcore 10–15 min discussion, not card-specific first-week evidence. Do not stretch a session with mandatory claims or cap optional longer play. | GameAnalytics 2025; Myriad band **UNVERIFIED**. |
| First major difficulty spike | Evaluate days 3–7 for a typical non-payer; keep earlier challenges teachable | Allows learning before a resource-dependent wall, but calendar speed varies. Validate by stage/attempt history, not a day-based lock; no new unlock schedule. Whales must not purchase their way past every meaningful decision. | Player reports establish difficulty/grind risk, not these days. **UNVERIFIED** hypothesis. |
| Meaningful reward feedback/session | 1–3 existing-authority outcomes visible to the player | Count a settled existing battle/quest outcome, not animated coins or new grants. Every session should show progress or a clear next step; frequent new payouts would inflate faucets. Currency quantities remain unchanged. | AppFollow supports core-loop/reward health generally; count band **UNVERIFIED**, not a payout entitlement. |
| Novelty cadence in onboarding | One existing story beat, tactical situation or explained option per 2–4 battles | Alternate explanation with practice; no automatic card/spell grant. Too frequent instruction overloads players, too sparse makes chapter clearing repetitive. | Design hypothesis **UNVERIFIED**; use authored content, not new mechanics. |
| Novelty during first week | One meaningful existing-content discovery per 1–2 voluntary sessions | Can be story or a different encounter, not necessarily a new system. Sparse authored chapters constrain this; do not disguise repeated generic text as novelty. | Design hypothesis **UNVERIFIED**; not a live-ops schedule. |

Do not convert these bands into new costs, stamina grants, reward amounts, unlock days or currency prices. No exact retention acceptance threshold is approved by this report. For context, AppFollow's broad ranges are higher than GameAnalytics medians; neither determines Myriad viability without acquisition cost and lifetime-value evidence.

F2P versus whale: F2P needs a demonstrable way to resume Campaign under existing supply rules after exhaustion; a refill-only paid dead end is not a retention loop. Payers receive more approved throughput but face the same finite refill ceiling. Do not remove that ceiling or introduce regeneration here. Track content depletion and repetitive grinding separately from spending: a whale can churn from running out of authored goals while a non-payer churns at a supply wall. Optional free modes count as an alternative only when actually available and enjoyable; they do not prove Campaign access is sustainable.

## 4. Five most likely Myriad fatigue points, ranked

These are hypotheses from the supplied design and limited local evidence, not measured incidents or results.

1. **Stamina depletion with no clear F2P resume path.** The four-refill cap is not free replenishment; cumulative retries may exhaust a non-payer. Check existing grants and return instructions before treating this as intentional pacing. Comparator: RAID's documented regeneration/quest support versus Myriad's unverified renewal path.
2. **Long Campaign with insufficient authored/tactical variation.** Eighteen chapter titles do not guarantee eighteen chapters of interesting progression; prior supplied facts say later chapters have generic story text. Generic text plus repeat fights can erode curiosity before a stamina wall. Track novelty intervals using existing content.
3. **Stacked daily/event/guild obligations.** Daily Login, quests, Pass, Permit, Activities and Guild can become a checklist with multiple claims. Keep optional commitments visibly optional and retain the pause-not-reset streak rule. RAID/Snap/Hearthstone anecdotes support this as a risk, not a churn-rate estimate.
4. **Difficulty, duplicate and building-resource bottlenecks stacking together.** A player losing repeatedly while unable to improve a deck/building experiences spend pressure rather than useful challenge. Stage failures, resource availability and collection changes need a joined history; no invented catch-up grants.
5. **Navigation and presentation work eclipsing play.** Repeated hub returns, unavailable panels, long reveal sequences and claim ambiguity make a short session feel administrative. Keep the approved Back/Close, skip, Reduced Motion and immediate receipt truth; do not add routes or animations to solve it.

## 5. Evidence needed to accept or reject the hypotheses

Prepare measurement requirements only; do not add code or run tests under the owner stop order. Measure first-session Formation/Battle/Result completion; elapsed active time to first insufficient-Stamina outcome; attempts and successes before that outcome; retry losses; existing grants by source; next-session return and playable balance; route dwell; claim failures; novelty exposure; stage-specific difficulty; voluntary session end; OS/country/install-source cohorts; payer status defined before the evaluated outcome. Do not classify players by future spend when estimating an early paywall effect.

Separate exact-day D1/D7/D30 from rolling retention. First-week session averages must include a clearly defined active-user denominator and AFK/background exclusion. Report distributions, not only means. A paid-conversion improvement without retained non-payers is not sufficient evidence of fatigue reduction. No benchmark here establishes that longer sessions or more daily visits are inherently better.

Deliverable contains public evidence, stated gaps and proposed bands only. No mechanics, reward amounts, refill prices, content approvals, backend policy or feature scope changed.
