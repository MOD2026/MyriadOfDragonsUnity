# Shop catalogue reconciliation (2026-10-03)

Request: "use only the approved five-offer catalogue". Finding: **no approved five-offer catalogue exists in the repo.**

- Runtime catalogue (`CollectionPackCatalog`, `ShopStaminaCatalog`): **4 gem packs** (Single Sigil 150, Scout Cache 800, Warband Cache 1650, Legion Cache 4000 Gems) plus **4 stamina tiers** = the 8-SKU shipped set recorded in `CC12_MS_SHOP_UI_IMPLEMENTATION_MAP_2026-10-02.md`.
- "Five" appears in the docs only as the count of existing product wells in `ShopV1UiLibrary` (`ProductArtWell`, `ProductNameWell`, `PriceWell`, `PityWell`, `BuyActionWell`) and as the five currencies - not as an offer count.
- `Shop_V1_Release_Contract.md` still describes an older 4-SKU set (`pack_novice`/`pack_dragon`/`res_gold`/`res_energy`) and is stale.

Decision recorded: the Shop shows exactly the catalogue SKUs (4 packs in the packs grid, 4 stamina tiers under Supplies). No fifth product, price or reward was added. If a fifth offer is approved, it needs a `CollectionPackCatalog`/economy entry first; `ShopCleanupLayoutTests.OffersAreExactlyTheCatalogueSkus_NoInventedOffer` will then require the grid to change deliberately.
