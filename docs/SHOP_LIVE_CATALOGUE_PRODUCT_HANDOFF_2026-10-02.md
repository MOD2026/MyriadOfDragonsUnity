# Shop Live Catalogue — Product Decision / Implementation Handoff

**Date:** 2026-10-02

**Authority:** Existing approved Shop commerce decisions and running catalogue contracts

**Status:** APPROVED PRODUCT HANDOFF

**Scope:** Product-facing copy and state requirements for the live five-offer catalogue only

**Integration authority:** NONE — this does not authorize Unity, FR or MS work

## 1. Final catalogue decision

The live catalogue is exactly five player-facing offer families:

1. Single Sigil;
2. Scout Cache;
3. Warband Cache;
4. Legion Cache;
5. Stamina Potion — one adaptive catalogue offer backed by the existing four-step Stamina ladder.

The four pack SKUs remain individually repeatable. The Stamina offer presents only the player's current ladder step; it does not render four competing product cards.

No additional package, limited offer, currency lane or “coming soon” card belongs in this catalogue.

## 2. Final live-offer copy table

| Catalogue offer | Internal transaction IDs | Primary contents copy | Supporting copy | Price / CTA | Guarantee and value copy | Pity / progress treatment |
|---|---|---|---|---|---|---|
| **Single Sigil** | `pack_single_sigil` | `1 DRAW` / `1 NORMAL` | `One Normal draw.` | **150 Gems** / `OPEN 1 • 150 GEMS` | `LOWEST GEM COST PER DRAW` is permitted. Do not claim a rarity floor, rare card or High draw. | Do not show High-pity progress on this tile; a Normal draw does not advance High pity. |
| **Scout Cache** | `pack_scout_cache` | `5 DRAWS` / `4 NORMAL + 1 HIGH` | `At least one 2★+ card in this cache.` | **800 Gems** / `OPEN 5 • 800 GEMS` | `1 HIGH DRAW • 2★+ FLOOR` | Show the existing account High-pity progress line. The one High draw advances existing pity normally. |
| **Warband Cache** | `pack_warband_cache` | `9 DRAWS` / `7 NORMAL + 2 HIGH` | `At least one 3★+ card in this cache.` | **1,650 Gems** / `OPEN 9 • 1,650 GEMS` | `2 HIGH DRAWS • 3★+ FLOOR` | Show the same account High-pity progress line. Both High draws advance existing pity normally. |
| **Legion Cache** | `pack_legion_cache` | `20 DRAWS` / `16 NORMAL + 4 HIGH` | `At least one 5★+ card in this cache.` | **4,000 Gems** / `OPEN 20 • 4,000 GEMS` | `4 HIGH DRAWS • 5★+ FLOOR` | Show the same account High-pity progress line. All four High draws advance existing pity normally. |
| **Stamina Potion** | Step 1 `res_energy`; Step 2 `res_stamina_60`; Step 3 `res_stamina_120`; Step 4 `res_stamina_240` | `RESTORES UP TO 50 STAMINA` | `Purchase {step} of 4 • rolling 24-hour window.` Secondary truth line: `Stamina is capped at {max}; excess is lost.` | Current step only: `REFILL +50 • 30 GEMS`, then 60, 120 or 240 Gems | No discount, savings, bonus or reference-price claim. Do not call the window “daily” or imply a midnight reset. | Show `{purchasesUsed}/4 REFILLS USED`. After step 4, replace CTA with `LIMIT REACHED` and show `AVAILABLE IN {remaining window}` only when it can be calculated reliably from the active ladder state. |

Pack floors describe the whole receipt: “at least one” means the resulting cache contains at least one card at or above that rarity. Do not rewrite Scout/Warband as multiple independent guaranteed cards. Existing duplicate and collection progression rules remain unchanged.

Exact shared High-pity banner for Scout, Warband and Legion:

`High pity · {toward5}/10 pulls to 5★+ PITY SAVE · {toward7}/60 pulls to 7★ PITY SAVE`

Exact compact per-tile line when the full banner is already visible:

`{toward5}/10 to 5★+ · {toward7}/60 to 7★`

Single Sigil displays neither line because it has no High draw.

## 3. Required product states and exact copy

### Shared pack states

| State | Tile / CTA requirement | Status or confirmation copy | Behavior requirement |
|---|---|---|---|
| Available | Normal CTA from the table | No generic status text needed. | Repeatable; no owned, claimed, daily or weekly state. |
| Insufficient Gems | Disabled CTA: `NOT ENOUGH GEMS` | `You need {shortfall} more Gems.` | No receipt, draw or wallet mutation. Do not route to a hidden Gem store. |
| Processing | Disabled CTA: `OPENING…` | `Resolving your draw…` | Suppress repeat taps for the active receipt. |
| Content mismatch | Disabled CTA: `UPDATE REQUIRED` | `Update the game to open this cache.` | No spend. Do not substitute another reward. |
| Fulfilment failure | Restore normal CTA after error | `{offer}: reward could not be fulfilled. No Gems were spent.` | No partial receipt. Retry starts or resumes according to the existing idempotency contract. |
| Success | CTA remains repeatable after reveal closes | `OPENED {offer}` | Run the existing sequential reveal, update Gem balance, collection and pity, then offer `VIEW COLLECTION`. |

Pack consumables are never labelled `OWNED`, `CLAIMED` or durably `PURCHASED`. A successful transaction is `OPENED`; the immutable receipt—not a tile badge—records it.

### Stamina states

| State | Tile / CTA requirement | Status or confirmation copy | Behavior requirement |
|---|---|---|---|
| Current step available | Show only the current price CTA | `Restores up to 50 Stamina.` | Step order is 30 → 60 → 120 → 240 Gems. |
| Earlier step used | Do not present earlier steps as purchasable cards | Progress line shows `{purchasesUsed}/4 REFILLS USED`. | Earlier step is `PURCHASED` for the rolling window, but the adaptive offer advances to the next price. |
| Insufficient Gems | Disabled CTA: `NOT ENOUGH GEMS` | `You need {shortfall} more Gems for this refill.` | No Stamina, ladder or wallet mutation. |
| Partial refill / overflow risk | CTA retains the current approved price | Before confirmation: `You can receive {actualAdded} of 50 Stamina. Excess is lost. Spend {price} Gems?` | This is disclosure for the existing clamp behavior, not an overflow grant. |
| Processing | Disabled CTA: `REFILLING…` | `Restoring Stamina…` | Suppress repeat taps. |
| Fulfilment failure | Restore current-step CTA | `Stamina could not be restored. No Gems were spent.` | Do not advance the ladder. |
| Success | Advance tile to the next price or cap state | `STAMINA RESTORED • +{actualAdded}` and `{current}/{max} STAMINA` | Record one successful ladder purchase only after fulfilment. |
| Four-step limit reached | Disabled CTA: `LIMIT REACHED` | `4/4 refills used • available when the rolling 24-hour window resets.` Add `AVAILABLE IN {time}` only when reliable. | No purchase until the existing rolling window resets. Never say “tomorrow” or “midnight.” |

The transaction may be internally represented by four SKUs, but the player-facing catalogue contains one Stamina Potion offer whose price and state advance in place.

## 4. Shared presentation rules

- Every offer must answer **what is received**, **how many**, and **what it costs** without opening secondary legal/help text.
- Contents and guarantee are visually above the CTA. Pity is supporting account progress and must not overlap tabs, price or action controls.
- Show exact Gems, never a fiat equivalent or reference price for these Gem-spend products.
- Do not display `BEST VALUE`, `% OFF`, crossed-out prices, unsupported “bonus” copy or countdown urgency.
- Purchase controls must not resemble empty wells. Available, processing and disabled states require distinct labels, not color alone.
- A failure message must say whether Gems were spent. Never show a success reveal before the durable receipt succeeds.
- Pack reveal order, pity, duplicate handling, collection persistence and Stamina settlement remain governed by their existing contracts; this handoff adds no reward mechanic.

## 5. Scope boundary and handoff decision

This document supplies the final missing Product copy/state input for a future authorized implementation of the five-offer catalogue. It does not alter prices, contents, probabilities, pity, duplicate handling, Stamina limits, receipts or settlement.

Only the five player-facing offers named in section 1 belong to this handoff. Every other offer or commercial lane is absent from this document and must not be inferred, rendered as an empty card or presented as “coming soon.”

**No Unity integration, FR dispatch or MS dispatch is authorized by this handoff.**
