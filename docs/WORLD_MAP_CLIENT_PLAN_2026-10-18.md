# World Map client plan: shared realm (CR, CR-264, plan only)

Written against `docs/WORLD_MAP_SERVER_CONTRACT_2026-10-18.md` (reads, offer, place, relocate, scout, markers, marches). Nothing here is built. `PlayerProfile` stays frozen; all state lives in the server snapshot and a small client cache file. The earlier private-per-player gateway plan is dropped.

## 1. Gateway interface (S)
`IWorldMapGateway` in `MyriadOfDragons.WorldMap`, one async method per contract function, DTOs mirroring the JSON (opaque ids, `catalogVersion`, `mapVersion`, `occupancyVersion`, `stateVersion`, `serverUtcMs`, typed `errorCode`):
`GetCatalog`, `GetOverview`, `GetZoneChunk(zoneId, chunkX, chunkY)`, `GetTile(locationId)`, `GetPlacementOffer`, `GetState`, `PlaceBase(offerId, locationId, requestId, versions)`, `RelocateBase`, `ScoutNode`, `GetDailyMarkers`, `AcceptMarker`, `GetMarches`, `StartMarch`, `RecallMarch`.
Every mutation takes an immutable `requestId` (kept across retries so replays return the same receipt) and `expectedStateVersion`. The real implementation is a `Cc10FrontierClient`-style Cloud Code caller (fail-closed when social/network is off, same `Cc10Errors` vocabulary). Reads obey the cache rules: overview 60 s, tile deltas not more often than 10 s.

## 2. Demo gateway (M)
`DemoWorldMapGateway` (MOD_DEMO_DATA only): a fixed small realm built from `node_positions_ux74.json` for the catalog, generated chunks, three offered placement cells, in-memory occupancy, and the same typed errors (OCCUPIED, STALE_VERSION, OFFER_EXPIRED, NOT_ELIGIBLE) so every error screen can be shown. Server rules are NOT re-implemented in the client: the demo returns canned, self-consistent answers and keeps its own tiny state in memory (nothing in `PlayerProfile`).

## 3. Client state and cache (S)
`WorldMapClientState`: last catalog (keyed by `catalogVersion`), private snapshot (base, discovered, scouted, Frontier Action, cooldown, marches, markers), loaded chunk dictionary keyed `(zone, cx, cy)` with version watermarks, pending request ids. A cache file `world_map_cache.json` (catalog + last overview) only avoids re-downloading the catalog; the server is authoritative and a reconnect always reloads the snapshot. Frontier Action is displayed from `current` + `nextAccrualUtcMs` using the server clock offset (`Cc10ServerClock`), never the device clock.

## 4. Isometric chunk streaming and rendering (L)
Tiles (`WorldMap3DV1/pieces/Terrain_*`) are isometric: a diamond footprint about 2:1 (width : height). So the chunk grid uses an isometric projection, not a flat grid:
- A chunk is the contract's 20 x 20 cells. Cell (i, j) in a chunk draws at `screen = origin + ((i - j) * tileW / 2, (i + j) * tileH / 2)` with `tileH = tileW / 2`; depth order = `i + j` (back to front), so a taller marker overlaps the tile behind it.
- Streaming: keep the 3 x 3 chunks around the view centre; request a missing chunk through `GetZoneChunk`, evict beyond 5 x 5; at most 2 chunk requests in flight; deltas by `GetTile` for the selected/visible tiles at the 10 s cadence.
- Rendering uses a pool of `Image`s per visible tile (no per-tile GameObject churn): terrain tile, then marker layer (`Marker_Base_Own/Ally/Guild`, `Marker_Enclave_Corner`, `Marker_Hotspot_Patrol/Relic/Convoy`, `Marker_Cargo_Squad`, `Marker_Raider`, `Marker_ScoutCamp`), fog `Terrain_Fog` over undiscovered cells.
- Zoom levels: overview (zone summaries, the UX74 painting stays as the overview backdrop), zone (chunks). Pan = drag with inertia; clamp to the zone bounds.
- The static UX74 review screen (`WorldMapReviewKit`) stays the Build 2 map; this replaces it for the public beta.
- Needs a decision before starting: tile pixel size (tile art is opaque and under 200 KB; at what on-screen width, and how many tiles are visible). Tell CC13 before the layout is fixed, as asked.

## 5. Screens (M)
- Placement (first entry): the offer's three cells shown as three `Marker_Placement_Wells` wells on the map, an offer countdown from `expiresUtcMs`, CONFIRM; typed errors for expired/occupied/stale.
- Tile detail panel (reuse the UX74 detail panel layout): public state, permitted actions only.
- Scout, daily markers (3, open the existing Tavern mission), march queue (slots 1-5 with the server's eligibility reason), recall (only Accepted/Scouting).
- Relocation: only shown with a server-provided cost; enclave path hidden when guild data is absent (no "unavailable" text).
- Frontier Action pill; cargo squad token moving along the server's route from start/end times.

## 6. Tests (S)
Plain-code tests: isometric projection and depth order, chunk window/eviction, request-id replay, version-stale handling, error mapping. No MonoBehaviour logic.

## Size
Gateway S, demo gateway M, state/cache S, isometric streaming and rendering L, screens M, tests S. Total about XL.

## Not verified / open
The Realm service is not deployed (contract says so), so only the demo gateway can run. Chunk byte size and request cost limits are server configuration. Tile size on screen and the zone/overview art are open (see section 4).
