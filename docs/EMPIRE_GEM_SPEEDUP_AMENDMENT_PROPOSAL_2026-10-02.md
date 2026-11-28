# Empire Gem Construction Speed-Up Amendment Proposal

**Date:** 2026-10-02  
**Status:** PROPOSAL ONLY — not approved, not implemented, not eligible for Shop or Empire UI  
**Recommendation:** **REVISE, then conditionally approve the guarded model.** Do not approve client-only settlement.

## 1. Authority change proposed

### Old rule

`docs/EMPIRE_SCHEMA_LOCK_2026-08-22.md` permits Gold + Construction Materials + a client-clock pacing timer and explicitly forbids Gem construction speed-ups.

### Proposed replacement rule

An active Castle, Barracks or Gate project may purchase a bounded reduction of its **remaining construction time** with Gems only when trusted settlement is available. The purchase:

- never starts an upgrade;
- never pays, refunds or substitutes its Gold or Construction Materials cost;
- never bypasses Castle prerequisites, paid milestone targets, building caps or the one-slot rule;
- never grants a level directly;
- preserves `Idle → Building → ReadyToCollect → CompleteClaimed`;
- may only change `endsAtUtcMs` and, when the trusted current time reaches the revised end, move `Building → ReadyToCollect`;
- never performs the separate claim that applies the building level.

This is speed to the same F2P endpoint, not exclusive content or a higher terminal power ceiling. It does create earlier access to already-approved building benefits, so the caps below are mandatory competitive-pacing controls.

### Affected contracts

MOS economy policy, Empire schema lock, construction timer/rules/service, Gem wallet ledger, trusted time, receipt/idempotency service, save hydration, customer-support compensation and future Empire presentation. A PlayerProfile/save-shape change is likely and remains frozen until separately coordinated.

## 2. Proposed commercial contract

| Area | Proposed contract |
|---|---|
| Product identity | **Direct Gem action only.** No inventory consumable, tradable item, gift, paid bundle or stockpile. It is contextual to the one active project, not an IAP product. |
| Eligibility | Original project duration must be **at least 24 hours** and status must be `Building`. Shipped target levels 1–10 (30 minutes–8 hours) remain waiting-only. No paid action when less than **6 hours** remains. |
| Cost formula | `priceGems = roundUpTo5(max(120, ceil(reductionHours) × 12 × (1 + 0.08 × (targetLevel − 11))))`, valid only for target L11–L30. Quote is recalculated by the server from trusted remaining time. |
| Project cap | Total non-natural reduction from paid speed-ups plus any approved Embassy help must not exceed `min(50% × originalDuration, 72 hours)`. Store original duration and cumulative reductions; never infer the cap from a mutable end timestamp. |
| Partial reductions | Allow fixed **6-hour** and **24-hour** actions when the full amount fits the unused project cap, weekly allowance and remaining time. A partial action must not leave 1–5:59 hours; the player waits or uses eligible Finish Now. |
| Finish Now | Allowed only when remaining time is **6–72 hours**, at least half of original duration has elapsed or been preserved, and the exact remaining duration fits every unused cap. It uses the same formula with no discount. High-level projects therefore cannot be finished near their start. |
| Account limits | Proposed: maximum **72 reduced hours per rolling 7 days** and **4 settled actions per rolling 24 hours**. Both are server-account limits across all devices. No paid carry-over. |
| Discount/reference price | None. No crossed-out price, percentage saving, `BEST VALUE`, urgency timer or bulk discount. Larger reductions are the same level-adjusted hourly rate. |
| State semantics | The action is never `OWNED` or `CLAIMED`. A successful receipt is `SETTLED`; project history records the reduction. UI may say `TIME REDUCED`. `PURCHASED` is not a durable offer state because the action can remain available within its caps. |
| Free alternative | Wait for the same project to complete. Existing approved Embassy construction-help may reduce time without IAP when that system is available, but shares the project reduction cap. Gold and Construction Materials remain gameplay-earned. |

### Candidate action/SKU table

These are canonical **transaction action IDs**, not platform-store SKUs.

| Action ID / title | Exact contents | Price | Limit / reset | CTA | Unavailable reason | Receipt behavior |
|---|---|---|---|---|---|---|
| `empire_speedup_direct_6h` — **Advance Construction 6h** | Reduce the active project's remaining time by exactly 6 hours. No currency/resource/level grant. | Dynamic formula; minimum 120 Gems. | Shared project, rolling-day and rolling-week caps. | `REDUCE 6H • {QUOTE} GEMS` | `SHORT BUILD — WAIT`, `LESS THAN 6H REMAINS`, `PROJECT LIMIT REACHED`, `WEEKLY LIMIT REACHED`, `NOT ENOUGH GEMS`, `OFFLINE`, `QUOTE EXPIRED`, `PROJECT CHANGED`, `SERVICE DISABLED`. | Atomic Gem debit + revised end time + counters + immutable receipt. Refresh timer; no reward reveal. |
| `empire_speedup_direct_24h` — **Advance Construction 24h** | Reduce remaining time by exactly 24 hours. | Dynamic formula; no bulk discount. | Same shared caps; only when the action does not leave an invalid sub-6h remainder. | `REDUCE 24H • {QUOTE} GEMS` | Same reasons. | Same atomic receipt. |
| `empire_speedup_finish_now` — **Finish Construction** | Reduce exactly the trusted remaining duration and, if revised end is reached, enter `ReadyToCollect`. Does **not** claim the building level. | Exact remaining billable hours through the same formula. | Remaining 6–72h and all project/account conditions must fit. | `FINISH • {QUOTE} GEMS` | Same reasons plus `TOO EARLY TO FINISH`. | Atomic receipt; then show the existing `COLLECT` state, not a level-up reveal. |

### Quote examples

| Target level | 6h | 24h | 72h / Finish ceiling |
|---:|---:|---:|---:|
| L11 | 120 Gems | 290 Gems | 865 Gems |
| L15 | 120 Gems | 385 Gems | 1,145 Gems |
| L20 | 125 Gems | 500 Gems | 1,490 Gems |
| L25 | 155 Gems | 615 Gems | 1,835 Gems |
| L30 | 185 Gems | 730 Gems | 2,180 Gems |

These are proposed outputs of the formula, not approved live prices.

## 3. Trusted settlement and failure contract

1. **Atomic command:** client sends an idempotency key, project ID, expected project version, chosen action and short-lived quote ID. It never sends an authoritative clock or price.
2. **Server checks:** emergency flag; account/project identity; `Building` state; trusted current time; original duration; target level; unchanged project version; remaining time; prerequisite/resource charge evidence; Gem balance; project/account caps; prior idempotency result.
3. **Single transaction:** debit Gems, revise `endsAtUtcMs`, increment paid/all-source reduction counters, increment rolling limits, append the immutable receipt and increment project version. If the revised end is at/before server time, set `ReadyToCollect`. Commit all or none.
4. **Receipt fields:** receipt/idempotency ID, account ID, project ID/version, building/target, trusted timestamp, old/new end time, exact reduction seconds, Gems debited, formula/version, rolling-limit usage, resulting status.
5. **Claim stays separate:** only the existing idempotent claim path changes `ReadyToCollect → CompleteClaimed` and applies the level.

### Time, reconnect and race handling

- Monetized timers require server-authoritative UTC. The current `DateTimeOffset.UtcNow` client clock is presentation-only and is insufficient for approval.
- No purchase while offline. Offline countdown is an estimate; reconnect hydrates the authoritative project, wallet, counters and receipt.
- Client clock rollback or advance never changes eligibility, price, remaining time or settlement. Suspicious drift may be telemetered but must not confiscate value.
- Two-client attempts use project-version compare-and-swap plus account-ledger serialization. One transaction settles; the loser receives `PROJECT_CHANGED` and refreshes. Replaying the winning idempotency key returns the same receipt without a second debit.

### Save failure and refunds

- If the server transaction aborts, no Gem debit, timer reduction or counter change exists.
- If the server commits but local save/cache write fails, do **not** refund automatically: reconnect rehydrates the durable reduced timer and Gem balance from the receipt.
- If a verified backend defect debits without preserving the reduction, customer support issues a compensating Gem-ledger credit tied to the original receipt. Never silently add Gems or rewrite project history on the client.

### Emergency disable

One server-controlled kill switch disables quoting and settlement immediately. Clients hide/disable all actions and show `SPEED-UPS TEMPORARILY UNAVAILABLE`. Existing builds continue on trusted time; settled reductions and receipts remain valid; ordinary waiting and collecting remain available.

## 4. Source-backed economy model

### Live inputs used

- Duration bands from `EmpireConstructionTimer`: L1–5 30–60m; L6–10 4–8h; L11–15 1–3d; L16–20 4–8d; L21–25 8–12d; L26–30 7–14d.
- Real Castle L2–30, Barracks L5/10/15/20/25/30 and Gate L3/6/9/12/15/18/21/24/27/30 Gold tables.
- Real shared Materials ladder: 181,500 Materials per building from L1→L30.
- One account-wide construction slot and real Castle prerequisite tables.

Model endpoint is explicitly **Empire lane complete: Castle L30 + Barracks L30 + Gate L30, all claimed**. The documents do not define a whole-game “end,” so this proposal makes no broader claim.

| Track | Projects | Required Gold | Required Materials | Natural serial time | Impossible best-case paid reduction* | Time still required* | Gems at every project cap |
|---|---:|---:|---:|---:|---:|---:|---:|
| Castle L1→30 | 29 | 727,450 | 181,500 | 143.89d | 48.50d | 95.39d | 26,565 |
| Barracks L1→30 | 6 | 411,200 | 181,500 | 37.38d | 10.50d | 26.88d | 6,080 |
| Gate L1→30 | 10 | 640,900 | 181,500 | 52.74d | 17.25d | 35.49d | 9,635 |
| **All three** | **45** | **1,779,550** | **544,500** | **234.00d** | **76.25d** | **157.75d** | **42,280** |

\* Deliberately over-favourable to spending: assumes all Gold/Materials/prerequisites are instantly available, applies every project cap, and ignores the rolling weekly limit. The real result can only be slower.

### Required verification findings

- **F2P progress:** pass by contract. Waiting completes the identical project and there is no speed-up gate. The natural serial timer total is 234 days before resource acquisition constraints.
- **Speed, not exclusive power:** pass with wording caveat. Spending shortens time to existing levels but cannot create a level, stat ceiling, deck slot, route, card or resource unavailable to F2P.
- **Long-term construction remains meaningful:** pass in the over-favourable model. At least 157.75 days, or 67.4% of natural serial construction time, remains even before weekly throttling.
- **$10,000/month cannot finish this Empire endpoint inside three months:** pass in the over-favourable model. Using the Blueprint's still-proposed top-up rate, $10,000 can supply far more than 42,280 Gems, so money is not the constraint; the project caps still leave 157.75 days. This is not a claim that the whole game has a defined end.
- **Gem-per-card/power:** pass structurally. The action grants zero cards and no extra terminal building power, so it cannot improve Gem-per-card or create a higher Gem-bought power ceiling. It does buy earlier access to existing power and must therefore retain all caps.
- **Gold/Materials sinks:** pass structurally. The model consumes the unchanged 1,779,550 Gold and 544,500 Materials. Speed-up settlement cannot refund, substitute or purchase either resource.

### Validation status

A proposal-only Unity EditMode harness was created against the live methods and then removed. Unity never reached compilation/tests because the Licensing Client repeatedly disconnected; the guarded run exited **1**, produced no results XML and logged no `error CS`. The table above is therefore a source-derived deterministic calculation, **not a claimed green in-engine test result**. Re-run the same assertions in Unity after licensing is restored and before approval.

## 5. Product/BE and owner decisions still required

| Decision | Owner needed |
|---|---|
| Approve direct-only actions; reject consumable inventory and Shop bundles | Owner / Product |
| Approve formula constants: 120-Gem floor, 12 Gems/hour, +8% per target level above L11, round-up-to-5 | Owner / Product / Economy |
| Approve 24h original-duration eligibility, 6h remaining floor, shared 50%/72h project cap | Owner / Product / Battle |
| Approve Finish Now and the 6–72h window | Owner / Product |
| Approve rolling 72h/week and four actions/24h; define exact rolling-window implementation | Owner / Product / BE |
| Decide whether Embassy help shares the cap exactly as proposed and define migration for already-reduced projects | Owner / Battle / BE |
| Assign trusted-time, wallet-ledger, idempotency, project-version and receipt service ownership | Owner / BE |
| Approve additive save/server fields and migration: original duration, paid/free reduction totals, project version, receipt references and rolling usage | Owner / Save owners / BE |
| Approve telemetry, support compensation and fraud thresholds | Product / BE / Support |
| Re-run and sign off economy simulation with real resource earn schedules and trusted backend behavior | Economy / BE / QA |

## 6. Recommendation and release gate

**REVISE.** The bounded direct-spend concept is commercially viable and respects the existing economy better than a consumable or unlimited “Finish Now” system. Approve the concept only after the formula, limits, Embassy interaction, backend ownership and save amendment are signed, and after the in-engine model is green.

Until then:

- speed-ups remain hidden in Shop and Empire;
- FR/MS must not integrate UI;
- no client-only Gem debit or clock mutation may ship;
- no marketing, value badge or package may imply the feature is available.
