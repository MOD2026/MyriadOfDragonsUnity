# Shop Commercial Offer Payload — 2026-10-02

**Purpose:** implementation contract for MS and UI/UX. This payload makes every visible offer answer **what the player receives, what it costs, and what happens after purchase** without inventing unapproved economy or backend behavior.

**Authority order used:** running code and tests; `docs/MOS_v1.1.md`; current Shop contracts; draft economy documents only where explicitly marked **PROPOSED**.

## 1. Release boundary

| Offer family | Release status | Rendering rule |
|---|---|---|
| Cache/card packs | **APPROVED + IMPLEMENTED** | Render the four contracted SKUs below. |
| Stamina purchases | **APPROVED + IMPLEMENTED LOCALLY** | Render as one progressive refill ladder, not four unrelated products. |
| Daily limited package | **PROPOSED; PRODUCT/BE INPUT MISSING** | Do not render an empty card or placeholder offer. |
| Weekly limited package | **PROPOSED; PRODUCT/BE INPUT MISSING** | Do not render an empty card or placeholder offer. |
| Standard Gem packs / IAP top-ups | Premium-currency role approved; products and commerce flow **NOT APPROVED/IMPLEMENTED** | Hide the section until Product supplies SKUs and Commerce/BE supplies localized products and receipt fulfilment. |

The draft IAP ladder in `docs/Economy_Blueprint.md` is not final pricing and must not be copied into production UI.

## 2. Shared implementation schema

MS may use different transport names, but every visible offer must resolve these fields. Fields marked **Product** or **BE** are proposals, not existing server guarantees.

| Field | Owner | Rule |
|---|---|---|
| `offerId` | Product/MS | Stable identifier. Existing cache and Stamina identifiers are locked below. |
| `offerType` | Product/MS | `daily_limited`, `weekly_limited`, `gem_topup`, `collection_pack`, or `stamina_refill`. |
| `title` | Product | Existing approved titles are locked below. Unresolved titles must not be invented by UI. |
| `contentItems[]` | Product | Each item needs `contentId`, player-facing `label`, and `quantity`. Pack draw classes/floors use the contracted fields below. |
| `priceType` | Product/Commerce | `gems`, another approved game currency, `platform_money`, or `free`. No other currency may be inferred. |
| `priceAmount` | Product/Commerce | Game-currency amount, or platform-localized price returned by the store. |
| `referencePrice` | Product/Commerce | Optional. Omit unless it is an approved, genuine comparable price in the same market. |
| `discountLabel` | Product | Optional. Must be derived from approved price data; never hand-authored as unsupported savings. |
| `purchaseLimit` | Product | Optional integer and scope. Omit rather than imply unlimited/once-only behavior. |
| `remainingPurchases` | BE/local contracted state | Drives Available versus Purchased/Limit Reached. |
| `startsAtUtc`, `expiresAtUtc`, `resetsAtUtc` | BE | Required for real limited offers. Must come from trusted time before limited offers ship. |
| `availabilityState` | BE/local contracted state | `available`, `claimed`, `purchased`, `owned`, `locked`, `expired`, `limit_reached`, or `unavailable`. |
| `unavailableReason` | BE/local validation | Short player-readable reason; never leave a disabled CTA unexplained. |
| `ctaMode` | Derived | `CLAIM` for free claims; `BUY` for ordinary purchases; `OPEN` for caches; `REFILL` for Stamina. |
| `receiptId`, `fulfilmentState` | Transaction authority | Required for idempotent fulfilment. Current cache receipts are local/in-process, not a durable server guarantee. |

State words are not interchangeable:

- **CLAIMED**: a free limited reward was collected.
- **PURCHASED**: a consumable offer limit was used.
- **OWNED**: a durable non-consumable entitlement exists. Do not use for Gems, caches, bundles, or Stamina.
- **UNAVAILABLE**: include the reason.

## 3. Offer definitions

### 3.1 Daily limited package — PROPOSED schema only

| Field | Decision |
|---|---|
| Title | **UNRESOLVED — Product.** UI may use section label `DAILY`, not an invented product title. |
| Contents | **UNRESOLVED — Product:** complete `contentItems[]`. |
| Price | **UNRESOLVED — Product/Commerce:** `priceType` and `priceAmount`. |
| Reference price / discount | Absent unless Product approves both the comparison basis and displayed claim. |
| Purchase limit | **UNRESOLVED — Product.** “Daily” does not by itself authorize once-per-day. |
| Reset / expiry | **REQUIRED BE:** trusted `startsAtUtc`, `expiresAtUtc` and/or `resetsAtUtc`. Local device time is insufficient for a commercial limited offer. |
| States | Available; Claimed if free; Purchased if paid limit used; Expired; Unavailable with reason. |
| CTA | Derived: `CLAIM` when free, otherwise `BUY • {approved/localized price}`. |
| Receipt / reveal | Soft-currency: atomic validate → fulfil → spend → persist. Platform money: verified idempotent receipt before fulfilment. Reveal must enumerate the granted contents. |

### 3.2 Weekly limited package — PROPOSED schema only

| Field | Decision |
|---|---|
| Title | **UNRESOLVED — Product.** UI may use section label `WEEKLY`, not an invented product title. |
| Contents | **UNRESOLVED — Product:** complete `contentItems[]`. |
| Price | **UNRESOLVED — Product/Commerce.** |
| Reference price / discount | Absent unless approved against a genuine comparison. |
| Purchase limit | **UNRESOLVED — Product.** Weekly cadence does not define quantity. |
| Reset / expiry | **REQUIRED BE:** trusted weekly window and explicit timezone/cadence. Do not assume Monday or local midnight. |
| States | Available; Claimed/Purchased as appropriate; Expired; Unavailable with reason. |
| CTA | `CLAIM` when free; otherwise `BUY • {approved/localized price}`. |
| Receipt / reveal | Same transaction rules as Daily; confirmation lists every granted item and quantity. |

### 3.3 Standard Gem packs — PRODUCT/COMMERCE/BE unresolved

| Field | Decision |
|---|---|
| Contents | Gems only: `baseGemAmount`; optional `bonusGemAmount` only when Product approves it. |
| Price | Platform product ID and localized store price from Commerce. No hard-coded USD display. |
| Reference price / discount | No crossed-out price. Optional bonus percentage must be mathematically derived from an approved base amount. |
| Purchase limit | **UNRESOLVED — Product.** Do not assume repeatable or first-purchase behavior. |
| Reset / expiry | None unless Product explicitly defines a time-limited or first-purchase variant. |
| States | Available; Processing; Purchased confirmation; Store unavailable; Region/account restricted. No `OWNED` state. |
| CTA | Platform-localized price, e.g. `BUY • {localizedPrice}`. |
| Receipt / reveal | Store purchase → BE verification → idempotent Gem grant → updated balance confirmation. This path does not currently exist and must not be simulated by local profile mutation. |

No Gem-pack title, amount, price, bonus, badge, or first-purchase multiplier is approved in the current authority set.

### 3.4 Cache/card packs — APPROVED

| SKU / approved title | Player-facing contents copy | Price | Reference/discount | Limit and timing | CTA | Receipt/reveal |
|---|---|---:|---|---|---|---|
| `pack_single_sigil` — **Single Sigil** | `1 Normal Draw` | **150 Gems** | No discount. Badge permitted: `BEST GEMS PER DRAW`. | Repeatable; no limit/reset/expiry. | `OPEN • 150` with Gem icon | Atomic local pack receipt; reveal one card; refresh wallet/collection. |
| `pack_scout_cache` — **Scout Cache** | `5 Draws` / `4 Normal + 1 High` / `At least one 2★+` | **800 Gems** | No discount. | Repeatable; no limit/reset/expiry. | `OPEN 5 • 800` | Sequential five-card reveal; tap/skip progression; Collection follow-up. |
| `pack_warband_cache` — **Warband Cache** | `9 Draws` / `7 Normal + 2 High` / `At least one 3★+` | **1,650 Gems** | No discount. | Repeatable; no limit/reset/expiry. | `OPEN 9 • 1,650` | Sequential nine-card reveal; Collection follow-up. |
| `pack_legion_cache` — **Legion Cache** | `20 Draws` / `16 Normal + 4 High` / `At least one 5★+` | **4,000 Gems** | No discount; never `BEST VALUE`. | Repeatable; no limit/reset/expiry. | `OPEN 20 • 4,000` | Sequential twenty-card reveal; Collection follow-up. |

Contract rules:

- Approved inverse unit-value order is **150 < 160 < 183.3 < 200 Gems per card**. Larger caches sell volume and stronger draw composition/floors, not a bulk discount.
- High draws advance the existing account pity counters: 5★+ save at 10 misses and 7★ save at 60 misses.
- Show one account-level pity component within the Cache section/details. Do not layer the full pity sentence over tabs or repeat it as dense copy on every tile.
- No claimed/owned state applies. Use Available or Unavailable.
- Unavailable reasons supported by current validation: insufficient Gems, collection migration required, invalid SKU, empty grant pool, or save failure.
- Current receipt processing validates, resolves draws, mutates, and saves with rollback on save failure. Its idempotency cache is in-process and must not be described as server-backed or durable across sessions.
- Cache purchase never silently edits the active deck.

### 3.5 Stamina purchases — APPROVED LOCAL CONTRACT

| Field | Decision |
|---|---|
| Approved title | **Stamina Refill**. Present as one ladder, not four separate products. |
| Contents | **+50 Stamina** per purchase, clamped to `maxStamina`. Current behavior can waste overflow and does not block purchase at the cap. |
| Price sequence | **30 → 60 → 120 → 240 Gems**, purchased strictly in order. |
| Reference price / discount | None. Do not use savings or value badges. |
| Purchase limit | **4 purchases per rolling 24-hour window.** |
| Reset / expiry | Current implementation uses local `DateTime.UtcNow` and persisted local profile fields. It is not trusted server time. Copy must say `24H REFILL LIMIT`, not promise a calendar-day reset. |
| States | Earlier tiers: `PURCHASED`; next tier: Available; later tiers: `LOCKED`; after fourth: `LIMIT REACHED`; insufficient balance: Unavailable with `NOT ENOUGH GEMS`. |
| CTA | `REFILL +50 • {current Gem cost}`. At limit: `LIMIT REACHED`. |
| Receipt / reveal | Immediate Stamina/wallet update and compact success confirmation. No pack-opening reveal. Current save path is local; no server settlement guarantee. |

## 4. Required commercial presentation

1. **Featured:** Daily/Weekly only when complete Product and BE payloads exist. No decorative empty cards.
2. **Gems:** hide until real store products and verified fulfilment exist.
3. **Caches:** show product art, draw count, Normal/High split, guarantee floor, price, and action in that order.
4. **Supplies:** show the single Stamina refill proposition and compact four-step progression. Never leave the Supplies lane blank.
5. Move pity into Cache context. Navigation and offer discovery must remain unobstructed.
6. A disabled action always exposes a reason; a completed transaction always enumerates what was granted.

## 5. Product/BE decisions still required

- Daily package title, contents, currency/payment type, price, limit, schedule and artwork.
- Weekly package title, contents, currency/payment type, price, limit, schedule and artwork.
- Every standard Gem top-up product ID, title, base Gems, optional bonus Gems, localized price source, limit and first-purchase policy.
- Any legitimate reference-price basis or discount claim.
- Trusted offer-time authority, remaining-purchase state and durable idempotent settlement for limited offers.
- Store receipt verification, refund/chargeback handling and reconciliation for real-money purchases.
- Whether Stamina purchases should be blocked at full Stamina or grant overflow; current behavior clamps and may waste value, and this payload does not change it.

Until those decisions land, MS must omit the unresolved offer or field rather than manufacture copy, prices, rewards, countdowns, discounts, or guarantees.
