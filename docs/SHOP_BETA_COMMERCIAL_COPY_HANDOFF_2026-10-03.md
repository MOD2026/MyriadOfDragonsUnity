# Shop Beta Commercial Copy Handoff

**Date:** 2026-10-03  
**Owner:** MT / Product  
**Consumer:** MS  
**Status:** FINAL COPY INPUT FOR MS INTEGRATION  
**Scope:** Player-facing copy only. No price, reward, receipt, backend-contract or Unity change is authorized by this document.

## 1. Included beta catalogue

The beta Shop contains exactly these five player-facing offer families:

1. **Single Sigil**;
2. **Scout Cache**;
3. **Warband Cache**;
4. **Legion Cache**;
5. **Stamina Potion**, presented as one adaptive tile backed by the existing four-step Stamina ladder.

Daily Sigil, Weekly Muster, Gem top-ups, evolution packages, cosmetics, premium pass and building speed-ups are excluded. Do not render excluded products, empty placeholders or `COMING SOON` tiles.

## 2. Available-state tile copy

All strings below are literal player-facing copy. Dynamic values are enclosed in braces.

| Offer | Contents eyebrow | Contents text | Guarantee / value line | Available CTA | Supporting progress |
|---|---|---|---|---|---|
| **Single Sigil** | `1 DRAW` | `1 NORMAL` / `One Normal draw.` | `LOWEST GEM COST PER DRAW` | `OPEN 1 • 150 GEMS` | None. Do not show High-pity progress. |
| **Scout Cache** | `5 DRAWS` | `4 NORMAL + 1 HIGH` | `At least one 2★+ card in this cache.` / `1 HIGH DRAW • 2★+ FLOOR` | `OPEN 5 • 800 GEMS` | `{toward5}/10 to 5★+ · {toward7}/60 to 7★` |
| **Warband Cache** | `9 DRAWS` | `7 NORMAL + 2 HIGH` | `At least one 3★+ card in this cache.` / `2 HIGH DRAWS • 3★+ FLOOR` | `OPEN 9 • 1,650 GEMS` | `{toward5}/10 to 5★+ · {toward7}/60 to 7★` |
| **Legion Cache** | `20 DRAWS` | `16 NORMAL + 4 HIGH` | `At least one 5★+ card in this cache.` / `4 HIGH DRAWS • 5★+ FLOOR` | `OPEN 20 • 4,000 GEMS` | `{toward5}/10 to 5★+ · {toward7}/60 to 7★` |
| **Stamina Potion** | `RESTORES UP TO 50 STAMINA` | `Restores up to 50 Stamina.` | `Purchase {step} of 4 • rolling 24-hour window.` / `Stamina is capped at {max}; excess is lost.` | Step 1: `REFILL +50 • 30 GEMS`; Step 2: `REFILL +50 • 60 GEMS`; Step 3: `REFILL +50 • 120 GEMS`; Step 4: `REFILL +50 • 240 GEMS` | `{purchasesUsed}/4 REFILLS USED` |

When the shared High-pity banner is present, use this exact expanded copy for Scout, Warband and Legion instead of repeating the compact line on every tile:

`High pity · {toward5}/10 pulls to 5★+ PITY SAVE · {toward7}/60 pulls to 7★ PITY SAVE`

The cache rarity floor applies to the complete cache receipt. Do not rewrite a floor as multiple guaranteed cards. Single Sigil has no rarity floor and does not advance High pity.

## 3. Pack state copy

This table applies to Single Sigil, Scout Cache, Warband Cache and Legion Cache. Replace `{offer}` with the exact tile name.

| State | CTA | Player-facing status / confirmation | Integration behavior |
|---|---|---|---|
| **Available** | Use the offer CTA in section 2. | No additional status sentence. | Offer is repeatable with no purchase limit, reset or expiry. |
| **Processing** | `OPENING…` | `Resolving your draw…` | Disable the CTA and suppress repeat taps while the active receipt resolves. |
| **Purchased / success** | After the reveal closes, restore the normal available CTA. | `OPENED {offer}` | Show the existing card reveal, then expose `VIEW COLLECTION`. Refresh Gems, collection and applicable pity. |
| **Limit reached** | Not applicable. | No limit-reached copy. | Packs are repeatable. Never show `LIMIT REACHED`, `PURCHASED`, `CLAIMED` or `OWNED` on a pack tile. |
| **Unavailable — insufficient Gems** | `NOT ENOUGH GEMS` | `You need {shortfall} more Gems.` | Disabled. Do not begin a receipt or route to a hidden Gem store. |
| **Unavailable — content mismatch** | `UPDATE REQUIRED` | `Update the game to open this cache.` | Disabled. Do not spend Gems or substitute rewards. |
| **Unavailable — other validated block** | `UNAVAILABLE` | `This offer is currently unavailable.` | Disabled. Display only when the existing validation contract returns an unavailable result not covered above. |
| **Error — fulfilment failed** | Restore the normal available CTA. | `{offer}: reward could not be fulfilled. No Gems were spent.` | Do not show a success reveal or partial reward. Existing receipt recovery and retry rules remain unchanged. |

`OPENED` is the pack purchase confirmation. It is not a persistent ownership state. The receipt records the transaction; the repeatable tile returns to its available state.

## 4. Stamina Potion state copy

The Shop renders one Stamina Potion tile only. It advances in place through the existing 30 → 60 → 120 → 240 Gem ladder.

| State | CTA | Player-facing status / confirmation | Integration behavior |
|---|---|---|---|
| **Available** | Use the current-step CTA in section 2. | `Restores up to 50 Stamina.` | Show only the current valid ladder step and `{purchasesUsed}/4 REFILLS USED`. |
| **Available — partial refill / overflow disclosure** | Keep the current-step CTA. | `You can receive {actualAdded} of 50 Stamina. Excess is lost. Spend {price} Gems?` | Show before confirmation when fewer than 50 Stamina can be added. Preserve the tile disclosure: `Restores up to 50 Stamina.` |
| **Processing** | `REFILLING…` | `Restoring Stamina…` | Disable the CTA and suppress repeat taps. |
| **Purchased / success** | Advance to the next-step CTA, or `LIMIT REACHED` after step 4. | `STAMINA RESTORED • +{actualAdded}` / `{current}/{max} STAMINA` | Increase `{purchasesUsed}/4 REFILLS USED` only after successful fulfilment. Earlier steps are purchased for the active rolling window but are not rendered as separate tiles. |
| **Limit reached** | `LIMIT REACHED` | `4/4 refills used • available when the rolling 24-hour window resets.` | Disabled until the existing rolling window resets. Add `AVAILABLE IN {time}` only when the active ladder state can calculate it reliably. Never say `tomorrow`, `midnight` or `daily`. |
| **Unavailable — insufficient Gems** | `NOT ENOUGH GEMS` | `You need {shortfall} more Gems for this refill.` | Disabled. Do not change Stamina, Gems or ladder progress. |
| **Unavailable — stale or wrong ladder step** | `UNAVAILABLE` | `This refill is no longer available. Review the current refill and try again.` | Refresh the adaptive tile from the existing ladder state. Do not charge or advance the ladder. |
| **Unavailable — other validated block** | `UNAVAILABLE` | `Stamina refill is currently unavailable.` | Disabled. Do not change Stamina, Gems or ladder progress. |
| **Error — fulfilment failed** | Restore the current-step CTA. | `Stamina could not be restored. No Gems were spent.` | Do not advance the ladder. Existing settlement and rollback rules remain unchanged. |

The exact overflow disclosure is mandatory: **`Restores up to 50 Stamina.`** Do not shorten it to `+50 Stamina` as a contents promise.

## 5. Integration lock

- Use the exact names, contents, prices, CTAs and state strings in this handoff.
- Available, processing, unavailable and error states must be distinguishable by text, not color alone.
- Contents and guarantee copy must appear above the CTA and must not overlap tabs or pity text.
- Do not add discounts, crossed-out prices, countdown urgency, fiat equivalents, `BEST VALUE`, bonus claims or unsupported guarantees.
- Do not change pack reveal order, pity, duplicate handling, collection persistence, rolling limits, receipt behavior or Stamina settlement.
- This handoff supplies copy for MS integration only. It does not authorize new products, Product/BE contract changes or edits outside the approved Shop presentation scope.
