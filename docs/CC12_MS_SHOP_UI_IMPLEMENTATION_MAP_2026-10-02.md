# Shop UI Implementation Map — Future Monetization Package

**Status: PLANNING ONLY. No Unity code changes accompany this document.** Nothing in this
document ships until BS (balance), AD (art), MT (mechanics/tech), BE (backend contract) and the
owner have each separately approved the specific package it maps to. This document does not
set a single price, reward value, speed-up rate, or drop odd anywhere — every numeric example
below is explicitly marked as illustrative only.

**Grounded in (read before writing this):**
- `Assets/Scripts/UI/ShopPresenter.cs`, `ShopV1UiLibrary.cs`, `PackOpenOverlayPresenter.cs`,
  `PackOpenRevealRunner.cs` — the current, real, shipped Shop implementation (verified directly,
  not from a stale doc; see "Correction" note below).
- `docs/Economy_Blueprint.md` (v0.1, draft-for-attack status) — currency rules, shop tab
  structure, forbidden-SKU boundary (§6.3), conversion-graph bans (§5).
- `docs/MOS_v1.1.md` / `docs/DOCUMENT_AUTHORITY_AND_STATUS_2026-09-16.md` — locked currency names
  (Event Medals, Market Credits), locked 1–12 stat scale, no-initiative rule (not shop-relevant
  but confirms which docs are current authority).
- `docs/EMPIRE_SCHEMA_LOCK_2026-08-22.md` — Castle/Barracks/Gate ship Phase 1; **Academy/Embassy
  explicitly "later,"** no speed-up purchase exists or is approved for Empire construction
  (timers are pacing-only, Gems forbidden for construction).
- `docs/CHATGPT_ASSIGN_SHOP_BURN_BIBLE_2026-08-22.md` — locked pricing philosophy (**inverse bulk
  discount**: smallest pack = best gem/card value, larger packs deliberately worse value, no whale
  bulk discount), 1★ burn-fodder rule, VIP/loyalty concept, ultra-whale ($10k/mo) sim gate.

**Correction to a stale doc:** `docs/Shop_V1_Release_Contract.md` describes a 4-SKU catalogue
(`pack_novice`/`pack_dragon`/`res_gold`/`res_energy`) and claims `AttemptPurchase` does not route
through `CurrencyManager`. Both are now out of date — the shipped catalogue is the 8-SKU set
(`pack_single_sigil`, `pack_scout_cache`, `pack_warband_cache`, `pack_legion_cache`, `res_energy`,
`res_stamina_60/120/240`) and `AttemptPurchase` already uses
`CurrencyManager.GetBalance`/`SpendCurrency`. Do not plan against that doc's capability matrix;
plan against the live code cited above. Flagging this for whoever owns doc hygiene — not fixing
it in this pass since it's out of scope for a UI plan.

---

## 0. What already exists and must not be re-invented

This package extends the real Shop, it does not replace it. Reusable infrastructure, verified
directly in code this session:

| Piece | What it is |
|---|---|
| `ShopV1UiLibrary` wells | `ProductArtWell`, `ProductNameWell`, `PriceWell`, `PityWell`, `BuyActionWell` (gem-pack tile, normalized top-left rects) and `StaminaIconWell`/`StaminaCopyWell`/`StaminaBuyWell` (stamina tile). New lanes reuse this well system rather than inventing a second one. |
| `ApplyGemPackTileFrame` | Shared gem-pack tile frame, full-bleed fill (`preserveAspect = false`, fixed this session after a letterboxing bug). |
| `ApplyStaminaTierSprite` | Per-tier locked/unlocked stamina ladder art. |
| `HasApprovedProductArt` + "ART UNAVAILABLE" placeholder | The existing truthful-missing-art pattern (catalogue tile shows a text placeholder and becomes non-selectable; detail panel folds the same check into `canBuy`). Every new lane's missing-art state reuses this pattern, not a new one. |
| Buy lock / watchdog / error state | `primaryButton.interactable = false` on purchase start, restored in `AttemptPurchase`'s `finally` via `RefreshDetailPanel()`; a bounded `Invoke`/`CancelInvoke` watchdog as a safety net for a future async regression; a distinct red tint on the detail panel's `PrimaryPlate` after a failed attempt on the same item, cleared on success or re-selection. New lanes' Buy controls reuse this exact pattern. |
| `HomeV3UiLibrary.LoadCardFrameForRarity` | The real, in-use Common/Rare/Epic/Legendary card-frame authority (not the unused `CardTileView` class). Any lane showing a card (reveal, evolution preview) uses this, never a second frame system. |
| `PackOpenOverlayPresenter` / `PackOpenRevealRunner` | The real reveal/receipt flow: receipt-before-reveal ordering, `MotionPolicy.ReduceMotion`-gated stagger/punch animation (Reduced Motion jumps straight to the final state), tap-to-advance, Skip. New lanes that reveal a result (Evolution outcome, a future bundle) reuse this runner, not a new animation system. |
| `CollectionPackPityCopy` | The one real pity-copy source (`FormatPackTileLine`, `FormatShopBanner`). Any lane showing pity text reads from here or does not show pity text at all — never a hand-written pity string. |

---

## 1. Shared rules across every lane

These apply to all seven lanes below and are not repeated per-lane except where a lane needs an
exception.

- **Card layout authority:** reuse `ShopV1UiLibrary`'s normalized-well system per tile; a lane
  that needs a well shape the current five (`ProductArtWell`/`ProductNameWell`/`PriceWell`/
  `PityWell`/`BuyActionWell`) don't cover gets its own named well constants in the same library,
  never inline magic numbers in the presenter.
- **Contents disclosure:** every tile states, in runtime text, exactly what the player receives —
  quantity, type, and (for a pack with variable contents) the guarantee floor if one is supplied
  by Product/BE. A tile with unknown contents does not render a guess; it renders the
  unavailable/placeholder state (§0).
- **Price/value hierarchy:** follows the locked inverse-bulk-discount philosophy
  (`CHATGPT_ASSIGN_SHOP_BURN_BIBLE`) — the smallest/cheapest option in a lane shows the best
  value-per-unit figure, larger options show worse value-per-unit, and the UI never claims a
  superlative ("best value") unless that specific comparison is actually computed from real
  catalogue data at render time (not a hand-written string — the "best gem/card value" removal
  this session, `CC12-MS-SHOP-COPY-AND-FALLBACK-FIX-252`, is the precedent: no unverifiable claim,
  ever).
- **Purchase limits:** any per-day/per-week/per-account cap is rendered as runtime text
  ("2 of 3 today") sourced from a real counter Product/BE supplies — never inferred or
  hard-coded client-side beyond what the existing Stamina ladder's 4/24h cap already does
  (`ShopStaminaCatalog.MaxPurchasesPerRollingDay`, the one real precedent for a rolling-window cap
  in this codebase).
- **Reset/expiry:** any countdown or "resets at" text requires a real server-trusted or at minimum
  server-synced timestamp. `PlayerProfile` currently has no such field for anything Shop-related
  (confirmed by rereading `Shop_V1_Release_Contract.md`'s §1 gap analysis, still accurate on this
  specific point even though its catalogue table is stale) — this is a hard blocker for Daily/Weekly
  lanes specifically, covered below.
- **States, every lane:** `Loading` (compact skeleton, no blank dark panel), `Normal`,
  `Purchased`/`Claimed` (dimmed, label changed, Buy replaced with a claimed marker — never just
  disappears, since a vanished control reads as a bug), `Locked` (dimmed, a real reason visible —
  never a silent absence), `Unavailable` (the existing ART UNAVAILABLE / missing-data pattern),
  `Error` (existing red PrimaryPlate tint + truthful status line + Retry only when the real
  purchase flow still permits one).
- **Receipt/reveal:** any lane whose reward is non-deterministic (a pack) uses the existing
  `PackOpenOverlayPresenter` flow unmodified in architecture — receipt resolved server/logic-side
  before any reveal animation starts, Reduced Motion jumps to the same final state, MOCK/DEV
  surfaces (if any lane needs one for inspection) follow the `MailMockDev` precedent: clearly
  labeled, compiled out of production via `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, zero references
  from production code.
- **Hidden-until-approved, every lane:** any field this document does not cite a real source for
  (a price, a reward quantity, a reset cadence, a purchase cap, a speed-up rate) renders as the
  Unavailable state, not a placeholder number. This is the single rule every lane below inherits
  without exception.

---

## 2. Daily / Weekly Offers lane

**Economy_Blueprint reference:** §6.1 structure names this `FEATURED` (rotating bundles,
first-purchase offers, season pass) as a distinct top-level Shop tab from `PACKS`/`RESOURCES`/
`COSMETICS`.

- **Card layout:** a horizontal strip of up to 3 cards (Daily) and up to 4 cards (Weekly), each
  the same tile shape as a gem-pack tile (`ShopV1UiLibrary` wells) with an added countdown chip in
  the card's top band.
- **Contents disclosure:** identical rule to Packs (§3) — exact reward list, no "mystery bundle"
  framing unless Product/BE explicitly supplies randomized contents with published odds (required
  by `Economy_Blueprint` §6.3's "randomised boxes without published odds" ban).
- **Price/value hierarchy:** Daily offers priced below the equivalent Weekly offer's per-day
  value, per the inverse-discount philosophy; exact figures await BS.
- **Purchase limits:** exactly one claim/purchase per offer per reset window, per account.
- **Reset/expiry:** **hard blocker, not a UI gap.** No trusted clock or reset-timestamp field
  exists in `PlayerProfile` today (confirmed, §1 above). This lane cannot ship a real countdown
  until BE supplies a server-synced reset timestamp per offer. Until then, this lane's UI
  implementation is the Unavailable state for every slot, with copy explaining offers are not yet
  available — never a client-clock-derived fake countdown (a local-clock "daily reset" is exactly
  the rollback-exploitable pattern `EMPIRE_SCHEMA_LOCK` already rejected for anything with real
  value attached).
- **Purchased/claimed/locked/unavailable:** Purchased/Claimed dims the card and shows next-reset
  text (once real); Unavailable is the default state until BE ships the reset field.
- **Receipt/reveal:** reuses `PackOpenOverlayPresenter` if the offer grants packs; a pure-currency
  or pure-resource offer skips reveal and goes straight to the existing "Purchased {title}."
  status-line pattern already used by Packs/Stamina.
- **Loading/error:** standard lane states (§1); a failed fetch of the day's offer set shows one
  Retry, never a stale cached offer silently re-shown as current.
- **Hidden until approved:** the entire lane, until BE ships (a) a reset-timestamp source and (b)
  Product approves specific offer contents/pricing. No placeholder offer card renders in the
  interim — the tab itself may exist, empty-state only ("Offers rotate soon.").

---

## 3. Packs lane (extends the live 4-pack catalogue)

This lane already ships (`pack_single_sigil`/`pack_scout_cache`/`pack_warband_cache`/
`pack_legion_cache`) — this section maps how a **future, approved** addition to it (a 5th tier, a
bundle, a limited pack) fits the existing architecture, not a redesign of what's live.

- **Card layout:** unchanged — `CreateGemPackShopCardTile`'s existing well layout
  (`ProductArtWell`/`ProductNameWell`/`PriceWell`/`PityWell`), `ApplyGemPackTileFrame` for the
  shared frame.
- **Contents disclosure:** draw count + guarantee floor, exact existing copy pattern
  (`"{NormalDrawCount} Normal + {HighDrawCount} High — at least one {FloorMinRarity}★+"`) — a new
  pack tier supplies its own `CollectionPackSku` entry with these same fields, never a new copy
  format.
- **Price/value hierarchy:** inverse-discount — a new, larger tier must show a worse (or equal,
  never better) gems/card figure than every existing smaller tier, verified against
  `CollectionPackCatalog.HasInverseGemPerCardOrdering()` (the real existing invariant check, already
  asserted via `Debug.LogError` if violated — a new tier that breaks this ordering is a BS/data
  bug, not a UI bug, and the UI must not hide that error).
- **Purchase limits:** none today (repeatable while unowned cards remain, per the existing
  deterministic-grant rule) unless a future tier is explicitly limited-supply, in which case it
  needs the same per-day/per-account counter infrastructure as §2.
- **Reset/expiry:** none for a standard catalogue tier; a limited-time pack variant inherits §2's
  hard blocker (no trusted clock yet).
- **Purchased/claimed/locked/unavailable:** Unavailable reuses the existing `HasApprovedProductArt`
  + ART UNAVAILABLE pattern verbatim for a new tier whose art hasn't landed yet — this is already
  implemented infrastructure, a new tier just plugs into it.
- **Receipt/reveal:** `PackOpenOverlayPresenter` unmodified — rarity frames via
  `HomeV3UiLibrary.LoadCardFrameForRarity` (already wired this session), receipt-before-reveal,
  Reduced Motion parity.
- **Loading/error:** existing Buy-lock/watchdog/error-tint system, unmodified.
- **Hidden until approved:** any new tier's price, draw counts, and guarantee floor — rendered as
  Unavailable (not built, not just hidden) until `CollectionPackCatalog` carries a real,
  BS-approved entry for it.

---

## 4. Stamina lane (extends the live 4-tier ladder)

Already ships (`res_energy` + `res_stamina_60/120/240`, the 30/60/120/240 gem-cost ladder,
`StaminaGrantPerPotion = 50`, 4-per-24h rolling cap). This section maps a **future** change
(a 5th tier, a different grant amount) onto the existing architecture only — it does not propose
new numbers.

- **Card layout:** unchanged — `CreateStaminaShopCardTile`'s existing wells
  (`StaminaIconWell`/`StaminaCopyWell`/`StaminaBuyWell`), `ApplyStaminaTierSprite` per tier.
- **Contents disclosure:** `"Stamina Refill +{grant}"` copy (fixed from "Stamina Potion" this
  session — see `CC12-MS-PACK-REVEAL-FEEDBACK-270`) — a new tier reuses this exact format with its
  own grant value.
- **Price/value hierarchy:** the existing ladder already escalates (30→60→120→240 gems); a new
  tier must extend the escalation, never undercut an earlier tier's gems-per-stamina rate.
- **Purchase limits:** the existing `MaxPurchasesPerRollingDay` rolling-window cap — already real,
  already enforced (`ShopStaminaCatalog.IsGemCostAllowedNow`). A new tier is subject to the same
  cap, not a separate one.
- **Reset/expiry:** the existing rolling 24h window — already real, already client-verifiable
  against `ShopStaminaCatalog.NowUtcTicks()` (not server-trusted, but this is a non-monetary soft
  cap on a repeatable resource, the same risk class already accepted for the live ladder — not a
  new exposure).
- **Purchased/claimed/locked/unavailable:** Locked state is the existing ladder-blocked copy
  (`ShopStaminaCatalog.IsGemCostAllowedNow`'s real error message) — a new tier reuses this, never
  a new locked-reason string invented client-side.
- **Receipt/reveal:** none — stamina purchases resolve directly to the existing
  `"Purchased {title}."` status-line pattern, no reveal overlay (matches current behavior).
- **Loading/error:** existing Buy-lock/watchdog/error-tint system, unmodified.
- **Hidden until approved:** a 5th tier's price/grant amount, and any proposal to change the
  escalation curve or the daily cap — both require BS sign-off before any tile renders; until then
  the ladder stays exactly 4 tiles.

---

## 5. Card Evolution lane (not yet in Shop — new surface)

**Grounded in:** `CollectionEvolutionRules`/`CollectionBurnRules` (real, tested systems already
live in Collection — `CollectionPresenter.FormatEvolveButtonLabel`, `GetDustBalance`,
`GoldCostForNextStep`) and `CHATGPT_ASSIGN_SHOP_BURN_BIBLE`'s locked 1★-fodder rule. This lane is
**Shop-surfaced access to an already-real mechanic**, not a new mechanic — Evolution/burn
contents/costs are not Shop's to define.

- **Card layout:** not a catalogue tile — a focused single-card detail view (reuses
  `HomeV3UiLibrary.LoadCardFrameForRarity` for the card itself) with a materials/dust cost
  breakdown row beneath it, entered from Collection's existing Evolve button (`EvolveButtonLabel`)
  routed through Shop only if/when Product decides Evolution materials should be *purchasable*
  (currently they are earned via burn only — see Explicit reject list, Economy_Blueprint §6.3's
  "no shop path to an event-exclusive reward" principle extends here: if evolution materials stay
  burn-only by design, this lane renders nothing to purchase, only a read-only cost preview with a
  deep link back to Collection).
- **Contents disclosure:** exact gold/dust cost for the next step, read directly from
  `CollectionEvolutionRules.GoldCostForNextStep` / `CollectionBurnRules`'s dust yield tables — never
  a Shop-invented number.
- **Price/value hierarchy:** not Shop-priced at all unless Product approves a *material bundle*
  SKU (e.g., "Dust Pack") — if approved, that bundle's price/value is reviewed exactly like a
  Resources-lane SKU (§6), not invented here.
- **Purchase limits:** inherits whatever limit a future material-bundle SKU gets (§6's rules);
  the burn/evolve action itself has no purchase limit, it's a Collection-owned action.
- **Reset/expiry:** none identified; evolution steps are not time-gated today.
- **Purchased/claimed/locked/unavailable:** Locked when the player lacks materials (existing
  Collection copy, reused verbatim, not reworded by Shop); Unavailable if `CollectionEvolutionRules`
  reports no further step exists for this card's rarity.
- **Receipt/reveal:** if a material bundle ships, its grant reveal is a plain status-line result
  (matches Resources lane, §6) — not a card-reveal animation, since no new card is granted.
- **Loading/error:** standard lane states (§1).
- **Hidden until approved:** whether Evolution materials become purchasable **at all**. Until
  Product/BS/MT make that call, this lane is read-only (cost preview + deep link to Collection),
  with zero Buy control anywhere in it.

---

## 6. Resources lane (extends the live Stamina/Gold-conversion pattern)

**Economy_Blueprint reference:** §6.2's `RESOURCES` table (Gold Cache, Reagent Bundle — both
explicitly marked provisional/unpriced in that draft).

- **Card layout:** same tile shape as Stamina (`StaminaIconWell`/`StaminaCopyWell`/
  `StaminaBuyWell`-equivalent wells, one new icon per resource type) — this lane is architecturally
  identical to Stamina, just a different resource field.
- **Contents disclosure:** `"+{amount} {ResourceName}"`, same format family as Stamina's
  `"Stamina Refill +{grant}"`.
- **Price/value hierarchy:** inverse-discount across tiers if the resource has multiple purchase
  sizes (mirrors Stamina's 30/60/120/240 ladder shape) — exact gem costs await BS.
- **Purchase limits:** none by default (a currency conversion is freely repeatable, matching the
  existing Stamina/Gold-Vault precedent) unless Product caps a specific resource.
- **Reset/expiry:** none, unless the resource is itself time-gated (would then inherit §2's
  trusted-clock blocker).
- **Purchased/claimed/locked/unavailable:** Locked only if a cap is later added; otherwise always
  Normal/Buy-able when the player can afford it, exactly like the existing Gold-conversion and
  Stamina items.
- **Receipt/reveal:** none — direct currency conversion, same as Stamina (status-line only).
- **Loading/error:** standard lane states (§1).
- **Hidden until approved:** every resource type beyond the two already live (Stamina, and the
  already-existing currency-conversion pattern) — Economy_Blueprint's own Gold Cache / Reagent
  Bundle rows are explicitly provisional and must not render until BS supplies real gem costs and
  BE confirms the Reagent field actually exists in the save schema (it does not today).

---

## 7. Cosmetics lane (not yet in Shop — new surface)

**Economy_Blueprint reference:** §6.1 (`COSMETICS` tab), §6.2 (frames/avatars/board skins/castle
decoration, explicitly the Prestige track — §3.1's rule that `powerClass == Prestige` objects
carry zero competitive effect, ever).

- **Card layout:** a grid tile per cosmetic (reuses the same well family as Packs —
  `ProductArtWell`/`ProductNameWell`/`PriceWell`), no Pity well (cosmetics are deterministic
  purchases, not packs).
- **Contents disclosure:** exactly which cosmetic slot/asset is granted and where the player can
  see/equip it afterward (a deep link to the equip surface, e.g. Avatar or Collection frame
  picker) — a cosmetic tile must never claim a reward with no real equip surface behind it yet.
- **Price/value hierarchy:** some gem-purchasable, some gold-purchasable, **some neither**
  (event/milestone-only cosmetics never appear in this lane at all — Economy_Blueprint §3.1 rule 1:
  `EventOnly` acquisition can never reach a shop SKU). This boundary must be enforced by what data
  the Shop's cosmetic query is even allowed to read, not by a UI-side filter a future content
  change could bypass.
- **Purchase limits:** typically none (a cosmetic, once purchased, becomes Claimed permanently —
  see below) unless Product defines a limited/seasonal cosmetic, which then inherits §2's
  trusted-clock blocker for its expiry.
- **Reset/expiry:** none for a permanent cosmetic; seasonal cosmetics inherit §2's blocker.
- **Purchased/claimed/locked/unavailable:** **Claimed is permanent** for a standard cosmetic — the
  tile shows an "OWNED" state (dimmed, no Buy control, matches the "never just disappears" rule in
  §1) rather than reverting to purchasable. Locked if the cosmetic has a progression prerequisite
  (e.g., Empire level) — real reason text required, never silent.
  Unavailable if no equip surface exists yet for that cosmetic category.
- **Receipt/reveal:** a lightweight confirmation (not a full `PackOpenOverlayPresenter` reveal,
  since there's no randomness/multi-item reveal to perform) — a single "Equip now?" prompt
  reusing the existing modal-overlay pattern (`PackOpenOverlayPresenter`'s dim+panel convention),
  not a new modal system.
- **Loading/error:** standard lane states (§1).
- **Hidden until approved:** the entire lane. No cosmetic asset, price, or equip surface currently
  exists in this codebase to map against — this section is architecture-only until Product/AD
  supply the first real cosmetic SKU and BE confirms a field to persist ownership of it.

---

## 8. Building convenience lane (Empire speed-ups) — explicitly conditional

**This lane does not exist unless and until speed-up purchases are separately approved.**
`EMPIRE_SCHEMA_LOCK_2026-08-22.md` is unambiguous: Empire construction timers are **pacing-only,
single-player, client-clock-display, with Gems explicitly forbidden for construction** — "no
speed-up purchase exists" is a locked decision, not an oversight. This section is written only so
the UI shape is ready *if* that lock is ever revisited by the owner; it is not a request to revisit
it, and nothing here should be read as proposing the lock change.

- **Card layout:** if ever approved, a contextual single-action prompt inside the Empire building
  panel itself (Castle/Barracks/Gate — never a generic catalogue tile), reusing whatever
  building-panel chrome CR's Empire replacement work establishes, not a new Shop tile family.
- **Contents disclosure:** exact time reduction and exact price, both BS-approved, both
  server-verified if any real-money cost attaches (per `EMPIRE_SCHEMA_LOCK` rule 8: "monetised ...
  timed builds need server time" — a client-only timer cannot host a paid speed-up at all under the
  current lock).
- **Price/value hierarchy, purchase limits, reset/expiry:** entirely undefined — none of this
  exists to map yet.
- **States:** N/A until the feature exists.
- **Receipt/reveal:** a plain confirmation, not a reveal (no randomness).
- **Hidden until approved:** everything. This entire section is a placeholder acknowledging the
  dispatch's own "future building convenience only if speed-ups are later approved" phrasing — it
  is not scaffolding to build against today.

---

## 9. Summary table

| Lane | Ships today? | Blocking gap before extension/launch |
|---|---|---|
| Daily/Weekly Offers | No | Trusted reset-clock field (BE); offer contents (Product) |
| Packs | **Yes (4 SKUs)** | New tier needs BS price/guarantee-floor approval only |
| Stamina | **Yes (4 tiers)** | New tier needs BS price/grant approval only |
| Card Evolution | No (Collection-only today) | Product decision: does Shop sell materials at all |
| Resources | Partial (Stamina counts) | New resource type needs BS price + BE schema field |
| Cosmetics | No | First real cosmetic SKU, price, and equip surface (AD/BE/Product) |
| Building convenience | No | Owner must reopen the locked no-speed-up Empire decision first |

**Net:** two of seven lanes already ship and only need normal BS-approved content additions; the
other five need a real upstream decision (BE schema, Product content, or an owner policy change)
before any UI work can start, not more UI design. This document is the map to apply once each
specific blocker clears — it is not itself a request to clear any of them.
