# Shop Commerce Candidate Table — Owner / Commerce / BE Sign-Off

**Date:** 2026-10-02  
**Status:** FINAL CANDIDATE RECORDS — NOT PRODUCTION APPROVAL  
**Integration authority:** NONE. Unity, FR and MS integration is expressly not authorized.

This package narrows `SHOP_PRODUCT_COMMERCE_DECISIONS_2026-10-02.md` to the only candidates allowed in this review:

- six fiat-purchased Gem top-ups;
- five Gem-purchased, zero-power cosmetic families;
- the repeatable Gem-purchased Single Sigil.

Daily Sigil, Weekly Muster, the premium Gold pass, Evolution, Permits, evolution materials, Construction Materials, Gold support, Event Medals, Market Credits and building speed-ups are excluded and must not be created as store or catalogue records.

## Commerce rules applying to every candidate

1. **Hidden by default.** A record is not client-visible until Owner, Commerce and BE sign every applicable gate and explicitly authorize a later integration task.
2. **No invented fiat display.** Fiat prices come only from the active platform's localized product metadata. If metadata is absent or stale, purchasing is unavailable.
3. **No bonus or comparison claims.** No `BONUS`, `EXTRA`, first-purchase multiplier, `% OFF`, crossed-out/reference price, `BEST VALUE`, or “better rate” badge is approved.
4. **Client values are untrusted.** BE resolves the verified platform product ID or internal SKU to its immutable grant/entitlement and idempotent receipt.
5. **No guest/offline commerce.** Candidates require an authenticated, recoverable account and reachable settlement service. Local-only mutation is not an approved purchase path.
6. **No platform IDs for virtual goods.** Cosmetics and Single Sigil are bought with Gems and are internal catalogue records, not separate Apple/Google IAP products.

The Unity project currently has `companyName: DefaultCompany` and no configured application identifier. The portable candidate IDs below therefore avoid a fabricated reverse-DNS namespace. Commerce must confirm availability and may rename them before creating store records; after creation, IDs should be treated as immutable.

## 1. Platform Gem top-ups

All six candidates are **consumable IAPs**, repeatable without reset or expiry. The listed Gem quantity is the total grant.

| Candidate platform product ID | Internal SKU | Player title | Localized price source | Total grant | Region / platform availability | Refund / reversal candidate policy | Account eligibility | Claims policy | Sign-off / visibility |
|---|---|---|---|---|---|---|---|---|---|
| `mod.gems.pouch60` | `iap_gems_pouch_60` | Gem Pouch | Formatted current price from Apple App Store or Google Play product metadata for this ID. Never fall back to `$0.99`. | **60 Gems** | Candidate: iOS App Store and Google Play only where the app and product are enabled. No direct/web SKU. Region, tax and currency are platform-controlled. | Cancellation/failed verification: no grant. Verified platform refund/chargeback: reverse exactly 60 Gems once through the BE ledger. If already spent, record equivalent Gem debt and block further Gem spending until non-negative; do not delete cards or progression. Fraud/account action remains a separate reviewed policy. | Authenticated recoverable account in good standing; BE reachable; platform purchase permitted; product enabled for store/region; no unresolved transaction for the same purchase token. | Total grant only. No bonus, reference-price or value claim. | **Requires Owner + Commerce + BE. Hidden.** |
| `mod.gems.satchel330` | `iap_gems_satchel_330` | Gem Satchel | Same platform metadata rule; never fall back to `$4.99`. | **330 Gems** | Same platform/region rule. | Same policy; reverse exactly 330 Gems once. | Same eligibility. | Total grant only; no `+9%` claim. | **Requires Owner + Commerce + BE. Hidden.** |
| `mod.gems.chest700` | `iap_gems_chest_700` | Gem Chest | Same platform metadata rule; never fall back to `$9.99`. | **700 Gems** | Same platform/region rule. | Same policy; reverse exactly 700 Gems once. | Same eligibility. | Total grant only; no `+16%` claim. | **Requires Owner + Commerce + BE. Hidden.** |
| `mod.gems.vault1500` | `iap_gems_vault_1500` | Gem Vault | Same platform metadata rule; never fall back to `$19.99`. | **1,500 Gems** | Same platform/region rule. | Same policy; reverse exactly 1,500 Gems once. | Same eligibility. | Total grant only; no `+24%` claim. | **Requires Owner + Commerce + BE. Hidden.** |
| `mod.gems.hoard4000` | `iap_gems_hoard_4000` | Gem Hoard | Same platform metadata rule; never fall back to `$49.99`. | **4,000 Gems** | Same platform/region rule. | Same policy; reverse exactly 4,000 Gems once. | Same eligibility. | Total grant only; no `+32%` or `BEST VALUE` claim. | **Requires Owner + Commerce + BE. Hidden.** |
| `mod.gems.trove8500` | `iap_gems_trove_8500` | Dragon's Gem Trove | Same platform metadata rule; never fall back to `$99.99`. | **8,500 Gems** | Same platform/region rule. | Same policy; reverse exactly 8,500 Gems once. | Same eligibility. | Total grant only; no `+40%` or `BEST VALUE` claim. | **Requires Owner + Commerce + BE. Hidden.** |

### Required BE settlement for all top-ups

Platform receipt/purchase token → platform verification → canonical product mapping → idempotent Gem grant → durable receipt and wallet balance → client refresh. Reconciliation must handle delayed completion, replay, cancellation, refund and chargeback without granting or reversing twice.

The proposed Gem-debt treatment is a **candidate owner/BE decision**, not an existing server guarantee. If rejected, Owner and BE must select another exploit-safe reversal policy before any top-up is enabled.

## 2. Zero-power cosmetic families

`Platform product ID` is deliberately **N/A**: these are purchased with Gems, so submitting each cosmetic as a separate fiat IAP would create a second, unapproved commercial path. `{content_id}` must resolve to one named, approved asset and entitlement definition before a concrete record can exist.

| Candidate platform product ID | Internal SKU pattern | Exact entitlement | Price source | Region / platform availability | Refund / reversal candidate policy | Account eligibility | Claims policy | Sign-off / visibility |
|---|---|---|---|---|---|---|---|---|---|
| **N/A — virtual good** | `cos_card_frame_{content_id}` | One permanent entitlement to the named cosmetic card frame identified by `{content_id}`. Ownership does not grant or modify a card. | **150 Gems** from the signed internal catalogue; no localized fiat equivalent displayed. | Candidate on every supported client where the exact asset is installed and the BE catalogue enables it. May be region-disabled for legal/content reasons. | Atomic failure: no Gem debit and no entitlement. Duplicate retry returns the original receipt. Support correction only: atomically revoke the exact entitlement and credit exactly 150 Gems; no partial refund. Platform refund is not applicable to this Gem purchase. | Authenticated account; entitlement service available; content version compatible; not already owned; at least 150 Gems; no settlement in progress. | No bonus/reference-price claim. Never sell earned champion, ranked, guild or event-prestige frames. | **Requires named asset + Owner + Commerce catalogue + BE. Hidden.** |
| **N/A — virtual good** | `cos_victory_vfx_{content_id}` | One permanent entitlement to the named victory VFX. It changes presentation only after the authoritative result. | **300 Gems** from internal catalogue; no fiat comparison. | Same rule; asset must exist on the client. | Same atomic/support policy; exact correction credit 300 Gems. | Same, with at least 300 Gems. | No power, reward, timing or outcome claim. | **Requires named asset + Owner + Commerce catalogue + BE. Hidden.** |
| **N/A — virtual good** | `cos_deployment_vfx_{content_id}` | One permanent entitlement to the named deployment VFX. It changes presentation only. | **450 Gems** from internal catalogue; no fiat comparison. | Same rule. | Same atomic/support policy; exact correction credit 450 Gems. | Same, with at least 450 Gems. | No targeting, lane, cost, card-state or readability advantage. | **Requires named asset + Owner + Commerce catalogue + BE. Hidden.** |
| **N/A — virtual good** | `cos_avatar_skin_{content_id}` | One permanent entitlement to the named player-avatar appearance. | **500 Gems** from internal catalogue; no fiat comparison. | Same rule. | Same atomic/support policy; exact correction credit 500 Gems. | Same, with at least 500 Gems. | No Avatar level, HP, Resource, spell or status entitlement. | **Requires named asset + Owner + Commerce catalogue + BE. Hidden.** |
| **N/A — virtual good** | `cos_arena_theme_{content_id}` | One permanent entitlement to the named arena presentation theme. | **1,000 Gems** from internal catalogue; no fiat comparison. | Same rule. | Same atomic/support policy; exact correction credit 1,000 Gems. | Same, with at least 1,000 Gems. | No geometry, rules, visibility, information or competitive advantage. | **Requires named asset + Owner + Commerce catalogue + BE. Hidden.** |

Cosmetic purchase limit is one per entitlement. Successful state is `OWNED`. Offer availability may later expire, but a settled entitlement never expires merely because its offer ends.

## 3. Repeatable Single Sigil

| Candidate platform product ID | Internal SKU | Exact contents | Price source | Region / platform availability | Refund / reversal candidate policy | Account eligibility | Claims policy | Sign-off / visibility |
|---|---|---|---|---|---|---|---|---|---|
| **N/A — virtual good** | `pack_single_sigil` | **1 Normal draw.** No High draw and no rarity floor. Existing duplicate, collection and receipt rules apply. | **150 Gems** from the approved internal economy catalogue; no localized fiat equivalent or reference price displayed. | Candidate on every supported client where collection/pack content is compatible and the internal catalogue enables the SKU. No daily/weekly schedule, region-specific price or expiry. | Before durable draw receipt: failed transaction leaves Gems and collection unchanged. After a durable/revealed draw: consumable result is not reversed for buyer remorse. Duplicate retry returns the same receipt, never another draw. Verified settlement defect uses support compensation; it must not reroll the card. | Authenticated account; collection/content version valid; at least 150 Gems; purchase service available; no unresolved request using the same idempotency key. Repeatable with no account/day/week limit. | No bonus, discount, rarity guarantee, reference-price or `BEST VALUE` claim. CTA candidate: `OPEN 1 • 150 GEMS`. | **Requires Owner confirmation + BE receipt/recovery review. Hidden under the Shop integration hold.** |

## 4. Sign-off matrix

| Record family | Owner signs | Commerce signs | BE signs | Candidate can become visible now? |
|---|---|---|---|---|
| Six Gem top-ups | Quantities, names, no-bonus policy, account/refund policy | Store IDs, store creation, regions, platform tiers and localized metadata availability | Receipt verification, grant ledger, idempotency, reconciliation, refund/chargeback and Gem-debt behavior | **No** |
| Five cosmetic families | Each named asset, zero-power classification, Gem price and exclusion from earned prestige | Internal catalogue ID, availability dates/regions and content-version mapping | Durable ownership, equip state, atomic Gem spend, replay and support reversal | **No** |
| Repeatable Single Sigil | Retain repeatable 150-Gem offer and exact no-floor wording | Internal catalogue availability only; no platform product | Atomic spend/draw/grant receipt, idempotent replay and recovery | **No** |

## 5. Explicitly absent records

The following have **no candidate platform product ID, no internal commercial SKU and no authorization to create either** in this package:

- Daily Sigil;
- Weekly Muster Chest;
- premium Gold pass;
- direct Evolution or evolved-card products;
- Ascension Permits or evolution-material products;
- Construction Materials or Gold-support products;
- Event Medal or Market Credit products;
- building speed-up products.

## Final release boundary

This document is ready only for **Owner / Commerce / BE sign-off**. Approval of the table would authorize later store/backend preparation only to the extent explicitly stated in that approval. It does not authorize Unity work, Shop presentation, FR work, MS work, publishing, store submission or live enablement.
