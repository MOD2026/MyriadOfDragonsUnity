# World Map client (MT-55 step 4, MT-56)

Screen: `Assets/Scripts/WorldMap/WorldMapRealmScreen.cs` (the isometric realm map; CaptureRealmMap / Placement / Relocation / Tap / Tick / Zoom use it with `DemoWorldMapGateway`). Gateways: `Assets/Scripts/Metagame/WorldMapGateway.cs`. Contract: `docs/WORLD_MAP_SERVER_CONTRACT_2026-10-18.md` ("CC13 client wire extension").

## Which gateway the screen gets (`WorldMapServices.Gateway()`)

| Build | Gateway |
|---|---|
| review build (`MOD_DEMO_DATA`) or the editor, with `ReviewBuild.IsOn` | `DemoWorldMapGateway` (canned review realm) |
| `world_map` flag ON | `StickyIdWorldMapGateway(RealmWorldMapGateway(HttpWorldMapGateway))`: the contract functions of module `CC10Frontier` (overview, tile, offer, state, scout, march, recall) each limited to 8 s; chunk reads, Place and Relocate through the registered functions (`GetWorldMapRegion`, `PlaceWorldMapBase`, `RelocateWorldMapBase`) |
| `world_map` flag OFF | `StickyIdWorldMapGateway(LocalWorldMapGateway)`: an in-memory server for the player's own realm following the contract rules, no network |

`Cc10FrontierPresenter.OpenWorldMapSpatialView` and `Cc10FrontierWorldMap.RenderWorldMapScreen` now always open the realm screen through `WorldMapReviewKit.Build` (before, only a review build did; a real build showed the older Cc10 panel). The older Cc10 panel code stays only for the PlayMode tests that still drive it (`WorldMapServices.LegacyMapForTests`, set by `LegacyWorldMapPanelSetUp`); delete both together when those tests are retired.

## Behaviour
* Offer: exactly three cells, 10 minutes, no reroll (the screen already had the picker). Place, scout (cost 2, two a day, 60 Frontier Action accruing 1 per 30 min), march (slots), recall (new RECALL button, only in Accepted / Scouting), relocate (cooldown, no active march, scouted cell), arrived march -> CLAIM through the existing grant route (`WorldMarchClaim`, applied once).
* The map clock follows the server time of the last state for every gateway except the canned review realm (`SyncClock`), so a real march animates and arrives on time.
* `StickyIdWorldMapGateway`: the screen asks with a new request id every time; an offline answer keeps the first id for the retry (replay), a definitive answer ends the intent.
* Offline: the screen's neutral retry state (`OfflineRetryState`); mutations are never optimistic. `WorldMapCodes.Message` gives the one neutral line per refusal.
* The static 20-node UX74 map (the minimap's overview) is a review-build page only now.

## Not verified / needed
* The CC10Frontier functions are not deployed (contract); the new wire reply shape is from the contract table, not from a running server.
* `GetWorldMapState` has no base field in the contract: the base comes from the registered base snapshot and is merged in.
* BE: deploy the functions, then switch `world_map` ON in `release_flags.json`.
