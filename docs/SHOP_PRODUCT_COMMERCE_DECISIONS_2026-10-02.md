# Shop Product / Commerce Decision Table — 2026-10-02

> **STATUS: PRODUCT DECISION PACKAGE ONLY — NO UNITY INTEGRATION AUTHORIZED.**  
> Nothing in this document authorizes FR/MS, Shop UI, platform-store configuration or production deployment. Every proposed product remains hidden until its listed approval and backend gates are complete.

## Decision summary

- Advance the six Economy Blueprint Gem top-ups as **candidates**, with their Gem quantities treated as the complete grant—not base plus bonus.
- Display only the price returned by the player's platform store. Never hard-code or currency-convert the Blueprint's USD planning prices.
- Launch with **no first-purchase bonus, bonus-Gem split, percentage badge, crossed-out price or `BEST VALUE` claim**.
- Keep the existing repeatable **Single Sigil**. Reject a same-price Daily Sigil; the two must not coexist.
- Reject the current Weekly Muster Chest. At 2,450 Gems it gives exactly the same contents and price as buying Scout + Warband separately while requiring a more complex limited-offer transaction.
- Advance five zero-power cosmetic families using the individually locked prices, but no concrete cosmetic can ship before it has a named asset/content ID and durable ownership/equip support.
- Reject the current premium pass commercialization. An 800-Gem track whose paid reward is 30,000 Gold conflicts with the current no-Gems-to-Gold commercial gate. Keep the free track; redesign premium later as cosmetic-only.
- Do not create direct Evolution, Permit, Materials, Gold-support, Event Medal, Market Credit or building-speed-up products.

## 1. Platform Gem top-up candidates

All are platform **consumable IAPs**, repeatable, with no reset, expiry, first-purchase multiplier or retained `OWNED` state. Canonical IDs are internal catalogue IDs. Apple/Google product identifiers must be supplied by Commerce and mapped one-to-one; this document does not invent an app bundle/package namespace.

| Canonical SKU | Player title | Exact grant | USD planning tier only | Platform product ID | CTA | Receipt/result |
|---|---|---:|---:|---|---|---|
| `iap_gems_pouch_60` | Gem Pouch | 60 Gems | $0.99 | **COMMERCE REQUIRED** | `BUY • {LOCALIZED PRICE}` | Verified receipt grants exactly 60 Gems. |
| `iap_gems_satchel_330` | Gem Satchel | 330 Gems | $4.99 | **COMMERCE REQUIRED** | Same | Grants exactly 330 Gems. |
| `iap_gems_chest_700` | Gem Chest | 700 Gems | $9.99 | **COMMERCE REQUIRED** | Same | Grants exactly 700 Gems. |
| `iap_gems_vault_1500` | Gem Vault | 1,500 Gems | $19.99 | **COMMERCE REQUIRED** | Same | Grants exactly 1,500 Gems. |
| `iap_gems_hoard_4000` | Gem Hoard | 4,000 Gems | $49.99 | **COMMERCE REQUIRED** | Same | Grants exactly 4,000 Gems. |
| `iap_gems_trove_8500` | Dragon's Gem Trove | 8,500 Gems | $99.99 | **COMMERCE REQUIRED** | Same | Grants exactly 8,500 Gems. |

The USD column is catalogue planning evidence from `Economy_Blueprint.md`, not player-facing price authority and not approval to configure either store.

### Localized pricing source

| Field | Product decision |
|---|---|
| Displayed price | Use the formatted localized price returned by the active platform store for the mapped product. |
| Currency, tax and regional rounding | Platform-owned. The client and backend must not calculate an exchange rate or append a converted USD value. |
| Product enablement | BE/Commerce catalogue controls whether the canonical SKU and platform mapping are enabled for the account/store/region. |
| Missing or stale metadata | Disable purchase with `STORE UNAVAILABLE`; do not show the USD planning tier as fallback. |
| Purchase amount | Backend catalogue maps the verified platform product ID to one immutable Gem quantity above. The client-supplied amount is never authoritative. |
| Price changes | Commerce changes the platform product configuration. UI refreshes platform metadata; no app content update should be needed merely to reflect a localized price. |

### Bonus and value policy

- The listed Gem quantity is the **entire grant**. Do not represent any portion as “bonus Gems.”
- No first-purchase double grant, temporary top-up bonus, subscription grant or bonus reset.
- Do not display `+9%`, `+16%`, `+24%`, `+32%`, `+40%`, `BEST VALUE`, `% OFF` or crossed-out prices at launch.
- Larger packs may have a better effective rate because of their approved total quantities, but presentation remains truthful and simple: **exact Gems + localized price**.
- Any future bonus campaign is a new Product/Commerce proposal requiring an exact base amount, bonus amount, eligibility window, refund treatment, regional review and economy simulation.

## 2. Single Sigil and limited-offer decision

### Commercial comparison

| Candidate | Player receives | Price | Difference from repeatable products | Product decision |
|---|---|---:|---|---|
| `pack_single_sigil` — Single Sigil | 1 Normal draw; no High draw or rarity floor | 150 Gems | Existing repeatable base offer | **KEEP as the one canonical single-draw offer.** |
| `offer_daily_sigil` — Daily Sigil | The same 1 Normal draw | The same 150 Gems | Adds a daily lock but no extra value | **REJECT. Do not coexist, replace or display.** |
| `offer_weekly_muster_chest` — Weekly Muster Chest | 1 Scout + 1 Warband: 14 draws, 11 Normal + 3 High, with their two independent floors | 2,450 Gems | Exact component sum; no saving, extra draw, stronger floor or exclusive content | **REJECT current proposal.** |

This conclusion does not require a new reward simulation: both limited offers are exact-content/exact-price compositions of existing products. Daily Sigil is strictly less available than Single Sigil, while Weekly Muster has identical economic output to separate purchases and a higher settlement cost. Discounting either would introduce a new economy value and require a fresh simulation; none is approved here.

### Limited-offer policy

- **No gameplay-resource limited offer is worth adding to the launch catalogue under current values.**
- Do not create urgency merely by limiting an unchanged product.
- A future limited lane should use already-approved, zero-power cosmetics only, with no discount required. It becomes viable only after concrete cosmetic assets, ownership, preview/equip behavior, trusted start/end times and entitlement receipts exist.
- Expiry must affect availability to buy, never ownership after purchase.

## 3. Cosmetic SKU families

These family prices were individually locked in `OWNER_REVIEW_LOG.md`. They provide no gameplay stats, currency, cards, progression, status or competitive advantage. Exact products remain hidden until Product names the asset/content ID and owner approves that item.

| Canonical family pattern | Player receives | Gem price | Ownership and limit | CTA / receipt | Exclusions |
|---|---|---:|---|---|---|
| `cos_card_frame_{content_id}` | One named cosmetic card-frame entitlement | 150 | Permanent; one purchase per entitlement | `PREVIEW`, then `UNLOCK • 150 GEMS`; durable receipt; `OWNED` after grant | Cannot alter card stats/readability or reuse earned champion/ranked frames. |
| `cos_victory_vfx_{content_id}` | One named victory visual-effect entitlement | 300 | Permanent; one purchase per entitlement | `PREVIEW`, then `UNLOCK • 300 GEMS`; durable receipt | No combat-resolution, timing or reward effect. |
| `cos_deployment_vfx_{content_id}` | One named card-deployment visual-effect entitlement | 450 | Permanent; one purchase per entitlement | `PREVIEW`, then `UNLOCK • 450 GEMS`; durable receipt | No targeting, lane, cost or card-state effect. |
| `cos_avatar_skin_{content_id}` | One named player-avatar appearance entitlement | 500 | Permanent; one purchase per entitlement | `PREVIEW`, then `UNLOCK • 500 GEMS`; durable receipt | Not an Avatar level/stat/spell entitlement and not an earned-status skin. |
| `cos_arena_theme_{content_id}` | One named arena presentation theme | 1,000 | Permanent; one purchase per entitlement | `PREVIEW`, then `UNLOCK • 1,000 GEMS`; durable receipt | No board geometry, rule, visibility or competitive-information change. |

Common unavailable states: `OWNED`, `NOT ENOUGH GEMS`, `ENTITLEMENT SERVICE UNAVAILABLE`, `CONTENT UNAVAILABLE`, or `OFFER ENDED`. A purchase is successful only after the permanent entitlement receipt is durable. Preview must never be mistaken for ownership.

**Rejected for now:** cosmetic bundles, random cosmetic boxes, duplicates, paid earned-prestige/status cosmetics and `BEST VALUE` bundle claims. Earlier bundle notes do not provide stable exact contents compatible with the newer no-`BEST VALUE` catalogue rule.

## 4. Premium pass decision

| Item | Decision |
|---|---|
| Existing free 28-day track | **KEEP.** Its eight approved Gold tiers total 15,000 Gold and remain gameplay progression, not a commercial SKU. |
| Current `season_pass_premium_28d` proposal | **REJECT FOR COMMERCIALIZATION under current authority.** Spending 800 Gems to unlock a 30,000-Gold paid track is functionally a Gems-to-Gold commercial path and lacks durable premium entitlement persistence. Keep it hidden and keep paid claims refusing. |
| Existing 800-Gem price | Does not transfer automatically to a redesigned pass. A different reward composition invalidates the old value basis. |
| Future redesign | Candidate: a 28-day **cosmetic-only** premium track using named, non-status card frames, avatar skins, arena themes or VFX. No Gold, Gems, cards, caches, Stamina, Evolution, Permits, Materials, Event Medals, Market Credits or building acceleration. |
| Redesign gates | Exact assets and tier order, separate free-track value, owner approval, new pricing/value review, permanent entitlement ownership, season authority, idempotent purchase/tier claims, expiry/grace/refund rules, and economy/engagement simulation. |

## 5. Final Product decision table

`Yes` under **Hidden** means no Shop/Unity presentation may be built from this row yet.

| Product / policy | Approved candidate | Rejected | Requires BE | Requires owner | Hidden until approval | Final Product decision |
|---|:---:|:---:|:---:|:---:|:---:|---|
| Six Gem top-ups, exact quantities above | Yes | No | Yes | Yes | Yes | Advance to owner/Commerce review as platform-consumable candidates. No store configuration or UI yet. |
| Platform localized-price source | Yes | No | Yes | No | Yes | Platform metadata is the only player-facing price source; missing metadata disables purchase. |
| Exact-grant/no-bonus policy | Yes | No | Yes | Yes | Yes | No base/bonus split, first-purchase bonus or comparative badge. |
| Repeatable Single Sigil, 1 Normal draw / 150 Gems | Yes | No | No new BE requirement identified for existing behavior | No new owner decision | Yes | Keep as the sole single-draw offer under the wider Shop integration hold. |
| Daily Sigil at 1 draw / 150 Gems | No | Yes | No | No | Yes | Remove from the candidate catalogue; it is a worse copy of Single Sigil. |
| Weekly Muster at 14 draws / 2,450 Gems | No | Yes | No new work authorized | No | Yes | Reject; component parity does not justify limited-offer complexity. |
| Gameplay-resource limited offers at launch | No | Yes | No | No | Yes | Do not add one without a genuinely new, approved and simulated proposition. |
| Time-limited cosmetic rotation | Conditional | No | Yes | Yes | Yes | Future candidate only after concrete cosmetic entitlements exist; availability may expire, ownership may not. |
| Five individual cosmetic families | Yes | No | Yes | Yes, per concrete asset | Yes | Advance family definitions and locked individual prices; actual SKUs require named content. |
| Cosmetic bundles / random cosmetic boxes | No | Yes | No | Required to reopen | Yes | Keep out of catalogue. |
| Current 800-Gem premium Gold pass | No | Yes | Yes if ever reopened | Yes | Yes | Keep free track; paid unlock and claims remain unavailable. |
| Future cosmetic-only premium pass | Conditional | No | Yes | Yes | Yes | Redesign from zero; do not inherit the 800-Gem price automatically. |
| Direct Evolution or evolved-card products | No | Yes | No | Required to reopen | Yes | Forbidden under current authority. |
| Permits or evolution-material products | No | Yes | No | Required to reopen | Yes | Earned-only. |
| Construction Materials or Gold-support products | No | Yes | No | Required to reopen | Yes | No commercial conversion or offset. |
| Event Medal or Market Credit products | No | Yes | No | Required to reopen | Yes | Never purchasable under current authority. |
| Building speed-up products | No | Yes under current authority | No work authorized | Required through separate amendment | Yes | Amendment remains a proposal only; no Shop/Empire product exists. |

## Release boundary

- No FR/MS integration is authorized.
- No Unity, platform-store, remote-config or backend catalogue changes are authorized.
- “Approved candidate” means complete enough for owner/Commerce review, not approved for production.
- Rejected and prohibited rows must not appear as disabled or “coming soon” Shop cards.
- Until the owner approves the Gem catalogue and Commerce/BE completes store mapping and verified settlement, the entire Gem top-up and cosmetic catalogue remains hidden.
