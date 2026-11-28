# Shop boards review — 2026-10-12

The approved Shop folder contains 17 full board/reference PNGs matching the requested exec-name sweep, including all exec boards currently present plus the named Card Reveal reference. This is documentation-only.

| Board | What it shows | Runtime screen | Data status | Tier | Recommendation | Dimensions |
|---|---|---|---|---|---|---|
| 09_CardReveal_ApprovedReference.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1448x1086 |
| exec-03d72c56-55cd-47ff-9a42-c60b958c4d4b.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 918x1713 |
| exec-0710f7c6-c022-4491-b195-469395a169aa.png | catalog, package or offer board | Shop catalog / package detail | YES: ShopPresenter, ShopCatalog, ShopStaminaCatalog | beta | BIND | 1672x941 |
| exec-27c6e1f9-4175-479a-bd0a-9aaa4397e4c2.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 948x1659 |
| exec-3ca0c381-cb42-4e8d-ae85-52c4396ea194.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1448x1086 |
| exec-4008cefc-996e-40fd-bbe5-a95094d4ba76.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1224x1285 |
| exec-4010ab6e-316a-4f40-af1d-84102d9743d9.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1442x1091 |
| exec-5cc5841e-9576-446b-b6da-ed2bd9162d2b.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1254x1254 |
| exec-7fe9c6a5-d9dc-4571-8da7-4f9c0ff8fc42.png | catalog, package or offer board | Shop catalog / package detail | YES: ShopPresenter, ShopCatalog, ShopStaminaCatalog | beta | BIND | 1672x941 |
| exec-a194ea41-43a8-4ed0-a2a1-2fddb4ceb536.png | VIP or premium offer board | VIP subscription / premium offer | PARTLY: VipSubscriptionPresenter; real-money commerce locked | post-beta | PARK | 1672x941 |
| exec-a41b9da7-acb4-473a-b4db-374875d745a4.png | VIP or premium offer board | VIP subscription / premium offer | PARTLY: VipSubscriptionPresenter; real-money commerce locked | post-beta | PARK | 1672x941 |
| exec-b41143f2-31e4-4ae0-a3af-6ccb06eb3f51.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1172x1342 |
| exec-ccd4a092-eeea-41bd-b93a-7fc0c41af422.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 941x1672 |
| exec-cda088d3-ea97-492f-bf44-792b0d5c81dc.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 918x1714 |
| exec-d2388da7-6b48-4ac8-a1a8-8cfbf80187fc.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1254x1254 |
| exec-e307b3af-5538-414c-8c4c-57a5a3dc540e.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1448x1086 |
| exec-fe4a1124-1dc6-4ad9-812d-d305d66cd737.png | card reveal / pack-open presentation | Pack open | PARTLY: PackOpenOverlayPresenter; contents runtime-owned | beta | BIND | 1448x1086 |

## Presenter/data basis
- Shop catalog/stamina: ShopPresenter.cs, ShopCatalog, ShopStaminaCatalog.
- Pack reveal: PackOpenOverlayPresenter.cs; contents remain runtime-owned.
- Purchase result: PurchaseSuccessRevealPresenter.cs; art does not grant purchase authority.
- VIP/premium/real-money boards are PARK because commerce is locked by the D-notes.
- Bazaar is browse-only and is not treated as a Shop purchase screen.

## Counts
- BIND: **15**
- BUILD: **0**
- PARK: **2**
