# Bazaar interim beta display - decision record (2026-10-05)

Status: needs design decisions (contract extension not designed or scheduled).
Contract owner: BE / Bazaar service (CloudCode `Bazaar` module). Client display: GUI seat (`Assets/Scripts/UI/BazaarPresenter.cs`).
Not touched by this change: `Assets/Scripts/Metagame/BazaarGateway.cs`, `Assets/Scripts/Metagame/BazaarOpenValues.cs`, CloudCode.

## Today's contract (what the client can know)

`QueryBazaarListings` -> `BazaarListingSummaryDto` has exactly: `listingId`, `instanceId`, `sellerId`, `askCredits`, `createdUtcMs`.
(`BazaarListingsQueryResult` adds `success`, `listings`, `nextPageToken`, `errorCode`.)
There is no card definition, name, rarity, level, evolution step, quantity, or seller display name. The gateway exposes no server clock.

## What the interim screen shows

| Element | Shown | Source |
|---|---|---|
| Price | `<askCredits> Market Credits` | `askCredits` |
| Age | `Listed Nm/Nh/Nd ago` (`Listing age unavailable` when `createdUtcMs <= 0`) | `createdUtcMs` vs a presenter-owned display-only clock (`DateTimeOffset.UtcNow`); formatting only, gates nothing |
| Item line | `Card identity unavailable` | constant |
| Seller line | `Seller: Anonymous` | constant |
| Empty slot | quiet `No listing` placeholder (dimmed; not a button, not raycast, no price/seller/Buy) | slot has no listing |

## What the interim screen hides, and why

- Raw `instanceId` and `sellerId` are never rendered anywhere (tiles, detail column, status line, buy-result summary). They are opaque internal ids, not player-meaningful, and `sellerId` is another player's identifier.
- No invented name, rarity, level or quantity. The feed does not carry them; fabricating them would be false data.
- The listing grid keeps the six baked shell frames, so empty slots are kept as quiet placeholders rather than collapsed (collapsing would need a layout rewrite).

## Buy is browse-only until identity is server-provided

- One predicate, `BazaarPresenter.HasServerCardIdentity(listing)`, decides whether Buy may act on a listing. It is false for every listing today's DTO can express.
- While it is false on the Browse tab, the primary action is `Button.interactable = false`, non-raycast, dimmed (veil + faded label), and the press handler refuses without calling the gateway.
- A future contract extension changes that predicate only; Buy then enables with no other rewrite.
- Direct `BuySelectedForTests` / `BuyItemAsync` remain callable by tests; the UI path is guarded.

## Future contract extension (fields only, owned by BE / Bazaar service)

Add to the listing summary:

- `cardDefinitionId`
- display name or key (name vs. localization key is a BE decision)
- `rarity`
- `cardLevel`
- `evolutionStep`
- `sellerVisibility`
- optional `sellerDisplayAlias`

`quantity` stays ABSENT. Until these are specified and shipped, the screen stays as above.

## Open values still undecided

Quoted from `BazaarOpenValues.cs`: "Bazaar shell is art-ready (Browse/Sell/My Listings/Wallet). Listing queries, prices, tax, holds, and Market Credit balances stay OPEN/server-owned - refuse local truth."
In code, `ListingQueryPageSize` and `MarketCreditBalance` are `null`; `ShellListingWellCount` is 6; `TrySelectTab`, `TrySelectListing`, `TryConfirmTransaction` return `OpenValuesNotLocked`.

Open per the owner's list (price bounds, fee, hold, listing cap, page size, tradeable cards): the code names prices, tax (fee), holds and page size explicitly; it does not name price bounds, listing cap or tradeable cards, which are also undecided. No values are proposed here.
