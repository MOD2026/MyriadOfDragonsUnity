# World Map server contract — public beta

Status: BE contract handoff for the shared-realm beta. Mutations remain fail-closed until the Realm service, catalog publication, guild authority, settlement authority, and deployment configuration exist.

## Authority boundary

The server binds the player from `IExecutionContext.PlayerId`; client account/owner IDs and client clocks are never authoritative. Every mutation carries an immutable `requestId`. World Map placement uses target-cell CAS: `expectedCellVersion`, `expectedBaseVersion` for relocation, and catalog `mapVersion`; a chunk version is a cache watermark only and never a mutation precondition. An identical retry replays the original receipt. Reusing a request ID with a different payload is `REQUEST_ID_REUSED`/`Conflict` according to the existing CC10 error envelope. Offline mutations are rejected; reconnect reloads the authoritative snapshot.

The realm catalog, occupancy, enclaves, hotspots and public cargo tokens are shared Realm-service state. Frontier Action, scouting/fog, private marker views, cargo custody and private receipts remain player-scoped. Guild authority may affect only server-computed enclave state; it cannot grant ownership or bypass occupancy, CAS or eligibility.

## Shared Realm reads

All reads bind identity from the execution context, use server UTC, and return opaque server IDs and version watermarks. They never expose another player's identity or private cargo details.

`GetWorldMapOverview` response:

```json
{
  "realmId": "opaque",
  "catalogVersion": "opaque",
  "mapVersion": 0,
  "occupancyVersion": 0,
  "serverUtcMs": 0,
  "zoneSummaries": [],
  "overviewMarkers": [],
  "nextRefreshUtcMs": 0
}
```

`GetWorldMapZoneChunk` request contains `realmId`, `zoneId`, `chunkX`, `chunkY`, and optional `catalogVersion`. The response contains `realmId`, `catalogVersion`, `mapVersion`, `occupancyVersion`, `chunkX`, `chunkY`, `cells` (bounded 20 x 20 cell DTOs), public markers, generic capped cargo tokens, `serverUtcMs`, and `nextCursor` when the server needs continuation. A cell contains only opaque `locationId`, public occupancy state, enclave/eligibility state and version data permitted by policy.

`GetWorldMapTile` request contains `realmId`, opaque `locationId`, and optional expected versions. The response contains the same version watermarks, opaque location/chunk IDs, public tile state, permitted actions, server UTC and typed error state. No owner/account identity is returned.

The overview is cacheable for 60 seconds; zone chunks are read as bounded bundles; tile deltas are not requested more often than the server's 10-second cadence. Exact pagination and provider cost limits remain configuration, not client assumptions.

## Catalog read

Proposed additive CC10 endpoint: `GetWorldMapCatalog`.

Request: authenticated read; no client-owned identity, clock, coordinates, or legality fields.

Response:

```json
{
  "catalogVersion": "opaque-server-version",
  "nodes": [
    {
      "nodeId": "opaque-server-id",
      "regionId": "opaque-region-id",
      "mapX": 0,
      "mapY": 0,
      "adjacentNodeIds": [],
      "nodeLevel": 0,
      "startEligible": false,
      "requirements": []
    }
  ],
  "serverUtcMs": 0,
  "stateVersion": 0,
  "errorCode": null
}
```

`mapX`/`mapY` use the existing UX74 fractional image space: fractions of the 1920x1080 image, origin top-left. The BE-authored catalog extends the UX74 records with stable slugs, eight regions, symmetric adjacency, levels, requirements, and exactly eight start nodes. The same catalog version is stored in `CloudCode/CC10Frontier/Data/world_map_catalog.json` and the client resource.

## Private snapshot

Proposed additive CC10 endpoint: `GetWorldMapState`.

Response fields:

```json
{
  "catalogVersion": "opaque-server-version",
  "stateVersion": 0,
  "serverUtcMs": 0,
  "baseNodeId": null,
  "discoveredNodeIds": [],
  "frontierAction": { "current": 0, "cap": 0, "nextAccrualUtcMs": 0 },
  "scoutCountUtcDay": 0,
  "scoutedNodeIds": [],
  "relocationCooldownUntilUtcMs": null,
  "marches": [],
  "markers": [],
  "errorCode": null
}
```

The numeric caps, costs, cooldown duration, daily seed, marker settlement and march eligibility are server configuration inputs, not client values. The approved design values are recorded by CC12, but this contract does not fabricate a catalog, receipt, or settlement adapter.

## Place Base

Proposed endpoint: `PlaceWorldMapBase`.

Request:

```json
{
  "requestId": "immutable-client-request-id",
  "expectedStateVersion": 0,
  "expectedCatalogVersion": "opaque-server-version",
  "nodeId": "opaque-server-node-id",
  "offlineQueued": false
}
```

Before first placement the server returns exactly three offered Tier-I cells in `GetWorldMapPlacementOffer`. The offer response contains `offerId`, `catalogVersion`, `mapVersion`, `occupancyVersion`, three opaque `locationId` values, `expiresUtcMs` (10 minutes from server issue time), `serverUtcMs`, and no client-defined legality. The three cells are fixed for the offer; there is no reroll. Expired offers are rejected and require a fresh read.

`PlaceWorldMapBase` consumes `offerId` plus one offered `locationId`, `requestId`, expected `catalogVersion`, `mapVersion` and `occupancyVersion`, and confirmation. The Realm transaction conditionally acquires the cell, checks spacing and eligibility, writes the player's base projection, occupancy/version watermarks and receipt, or writes none of them. The authenticated player cannot submit another player's identity or coordinates. On success the response contains opaque `baseLocationId`, new versions, server UTC and durable `receiptId`; failure leaves state unchanged and returns `AUTHENTICATION_REQUIRED`, `INVALID_REQUEST`, `OFFER_EXPIRED`, `OCCUPIED`, `STALE_VERSION`, `NOT_ELIGIBLE`, `OFFLINE_CLAIM_REJECTED`, `AUTHORITY_UNAVAILABLE`, or `STORAGE_UNAVAILABLE`.
The frozen placement request shape is `locationId`, `requestId`, `expectedCellVersion`, `expectedBaseVersion` (relocation only), `mapVersion`, and confirmation. `expectedCellVersion` is compared only with the target cell; `expectedBaseVersion` protects the caller's current base during relocation; `mapVersion` changes only on catalog edits. A chunk snapshot version is `max(cell.occupancyVersion)` for caching and is never a write precondition. Different target cells may commit concurrently; the same target cell has exactly one CAS winner.

## Relocate Base

Proposed endpoint: `RelocateWorldMapBase`.

Request:

```json
{
  "requestId": "immutable-client-request-id",
  "expectedStateVersion": 0,
  "expectedCatalogVersion": "opaque-server-version",
  "targetNodeId": "opaque-server-node-id",
  "offlineQueued": false
}
```

The server validates the current base in shared Realm state, target discovery/scouting, active-march absence, eligibility, guild-enclave state if deployed, and the server-UTC cooldown. The approved relocation settlement is atomic: destination acquisition, prior-cell release, base projection, cooldown, resource settlement, versions, and receipt are committed together or none are committed. No optimistic client movement occurs. The receipt is the replay response for an identical request ID; a payload mismatch under the same request ID is `Conflict`.

## Frontier actions, scouting, markers and marches

These are additive read/mutation seams behind the same authenticated request/receipt/CAS envelope:

- `ScoutWorldMapNode`: adjacent undiscovered node only; server action resource, server UTC duration and daily limit; no fog return.
- `GetWorldMapDailyMarkers`: server UTC-day seed and exactly three server-selected marker records on discovered nodes; marker acceptance routes to the existing Tavern mission contract and adds no reward lane.
- `AcceptWorldMapMarker`: request carries an opaque `markerId`, expected state version and request ID. The server delegates mission creation to the existing Tavern mission authority, debits the World Map Frontier Action resource by the approved marker cost, and reuses the existing whole-claim 900 Gold UTC-day cap check. If the delegated authority or atomic settlement boundary is unavailable, the result is `AUTHORITY_UNAVAILABLE`/`STORAGE_UNAVAILABLE`; no mission, debit, reward or receipt is partially committed.
- `GetWorldMapMarches`, `StartWorldMapMarch`, `RecallWorldMapMarch`: server-read Barracks, Academy Frontier Logistics and VIP inputs; cargo state is the existing `Accepted`, `Scouting`, `Active`, `Delivered`, `Claimed`, `Intercepted`, `Abandoned`, `Expired` vocabulary. Recall is valid only in `Accepted` or `Scouting`.
- Cargo raid selection is server-seeded at acceptance and uses the existing three-lane battle resolution; no PvP, reroll, or reconnect-side reselection is introduced.

### Frontier Action and Scout

`WorldMapStateResult.frontierAction` is server-derived: `current`, `cap`, `nextAccrualUtcMs`, and `serverUtcMs`. The fixed beta resource starts at 60, caps at 60, and accrues one point per 30 server minutes, including offline accrual. `ScoutWorldMapNode` carries `requestId`, `expectedStateVersion`, `nodeId`, and `offlineQueued`; it costs 2 points, takes 10 server minutes, is limited to two accepted scouts per UTC day, and permanently adds one adjacent node to `scoutedNodeIds`. Insufficient action, non-adjacency, already revealed, daily limit, stale CAS, offline, replay, and storage outcomes are typed failures with no partial mutation.

### Daily markers

`GetWorldMapDailyMarkers` returns the server UTC `dayKey`, deterministic seed identity, and exactly three marker DTOs (`Patrol`, `RelicRescue`, `VeinConvoy`) on discovered nodes. `AcceptWorldMapMarker` carries `requestId`, `expectedStateVersion`, and opaque `markerId`; it opens the existing Tavern mission and does not create a second reward contract. The existing shared 900 Gold UTC-day cap is checked before settlement; if the whole claim would exceed the cap, the entire acceptance is rejected and no partial reward or mission claim is committed. Identical request IDs replay the original receipt; a changed marker payload under the same request ID is `Conflict`.

### March queue and raids

`GetWorldMapMarches` returns server-read-only queue requirements and current marches, including the authoritative progression-read availability and reason. Slots 1–5 require Barracks levels 1/5/10/20/30 and Academy Frontier Logistics I/II/III/IV; VIP 1 is required for slot 4 and VIP 3 for slot 5. If those player-state authorities are unavailable, `StartWorldMapMarch` remains fail-closed rather than accepting a client-supplied substitute. The server, not the client, evaluates these inputs. `RecallWorldMapMarch` accepts only `Accepted` or `Scouting`; other states reject without mutation. Cargo raid selection is fixed by a server daily seed at cargo acceptance, with at most two raider events per UTC day across the player's routes; reconnect cannot reroll. A defence loss is verified through the existing three-lane battle attestation path, transitions the cargo to `Intercepted`, and forfeits that cargo's existing reward without adding a new reward.

For the Realm HTTP implementation, march duration is `max(60 seconds, ceil(euclideanDistance(baseCell, targetCell) * 60 seconds))`, using server catalog coordinates and server UTC. Slot availability is read from the account progression authority: Barracks provides the 1/5/10/20/30 base thresholds, Academy Frontier Logistics and VIP unlock the documented upper slots, and the resulting maximum is capped at five. Only a request with `kind = "cargoRaid"` consumes one of the two per-account UTC-day raid assignments; other march kinds do not consume that limit.

### Wire additions in this slice

`WorldMapDailyMarkerDto` remains opaque (`markerId`, `markerType`, `nodeId`, `dayKey`, `seed`). `AcceptWorldMapMarkerRequest` adds `markerId` and `expectedStateVersion`; no client reward or mission ID is accepted. `WorldMapMarchesResult` exposes `eligibilityAuthorityAvailable` and, when available, server-read-only `barracksLevel`, `frontierLogisticsTier`, `vipTier`, `eligible`, and `reason`. `StartWorldMapMarchRequest` carries only `cargoId`, `slot`, `requestId`, and `expectedStateVersion`.

Cargo adds only server-owned raid identity/state: `raidDayKey`, `raidIndex`, and `raidSeed` (nullable when no seeded raid was assigned). These are set once at cargo acceptance, never recomputed on reconnect, and are not client inputs. Existing `EncounterRequired`, `EncounterId`, `EncounterSeed`, and the `BattleAttestation` request remain the authority for the defence result.

Registered/required CC10Frontier functions are `GetWorldMapCatalog`, `GetWorldMapOverview`, `GetWorldMapZoneChunk`, `GetWorldMapTile`, `GetWorldMapPlacementOffer`, `GetWorldMapState`, `PlaceWorldMapBase`, `RelocateWorldMapBase`, `ScoutWorldMapNode`, `GetWorldMapDailyMarkers`, `AcceptWorldMapMarker`, `GetWorldMapMarches`, `StartWorldMapMarch`, and `RecallWorldMapMarch`. The shared read and base-mutation functions consume the Realm service; private action/scouting/marker/cargo state remains in the player Cloud Save document. When Guild authority is absent, the enclave path is omitted from the response and is not presented as a player-facing error.

## Errors and rollback

All reads/mutations must expose typed server-owned state, never raw exceptions or client-derived success. Missing catalog, guild, settlement, receipt, or persistence authority returns `AUTHORITY_UNAVAILABLE` or `STORAGE_UNAVAILABLE`. Stale catalog/state returns `AuthorityStale` or `Conflict`. Any persistence failure rolls back or returns a resumable failure with no success receipt. Emergency disable is read-only and carries the authority generation so reconnect can refresh.

## CR client additions (PlayerProfile remains frozen)

CR must add gateway DTOs/state outside `PlayerProfile`/Save:

1. Catalog response and opaque `nodeId`/`regionId` rendering fields; never derive IDs or legality from the UX74 image JSON.
2. Private World Map snapshot: `catalogVersion`, `stateVersion`, server UTC, base node, discovered/scouted node IDs, action-resource state, cooldown, markers and march states.
3. Place/relocate request IDs, expected versions, confirmation state, receipt replay, conflict/stale/offline/unavailable rendering, and authoritative refresh on reconnect.
4. Scout, marker acceptance, march and recall request/response bindings using the server enum strings; no local reward, ownership, cooldown or clock mutation.
5. Guild-enclave and relocation-cost display only when the Guild authority returns an authoritative state; otherwise hide the enclave path.

No `PlayerProfile` field, Save schema, Battle contract, reward, currency, coordinate, node ID, receipt, or provider is added by this document.

## NOT VERIFIED / required before service enablement

- No staging/deployment evidence was verified; the Realm service and the new shared read/mutation functions remain repository-contract work only.
- The shared Realm service, transactional occupancy store, three-cell offer source, and catalog publication/rollover are not deployed.
- Guild authority was not deployed, so the guild-enclave relocation path is not offered by the new service.
- No staging/deployment evidence or real Tavern settlement/Guild authority was verified; these paths remain fail-closed until their existing authorities are available.
- The existing legacy `ExpandNode` path remains registered for CC10 compatibility; the new base-placement path does not use node claiming or territory expansion.

## CC13 client wire extension

The following authenticated CC10Frontier functions are additive and return `serverUtcMs` on every response. Mutations carry `requestId` and `expectedStateVersion`; replay returns the original receipt.

| Function | Request | Response |
|---|---|---|
| `GetWorldMapOverview` | none | `realmId`, `mapVersion`, `serverUtcMs`, `nextRefreshUtcMs`, `chunkCountsByZone`, `playerCount` |
| `GetWorldMapTile` | `locationId` | `locationId`, `occupancy` (`Empty`, `Own`, `Ally`, `Guild`, `Other`), `sector`, `isEnclave`, `actions`, `version`, `serverUtcMs` |
| `GetWorldMapPlacementOffer` | none | `offerId`, `expiresUtcMs`, `serverUtcMs`, exactly three `{locationId,x,y}` candidates; no reroll |
| `GetWorldMapState` | none | `frontierAction { current, cap, nextAccrualUtcMs }`, `scoutsToday`, `relocationCooldownUntilUtcMs`, `marches[]`, `slotsAvailable`, `serverUtcMs` |
| `ScoutWorldMapNode` | `locationId`, `requestId`, `expectedStateVersion` | updated state, `fogRevealRadius`, `serverUtcMs`, receipt |
| `StartWorldMapMarch` | `locationId`, `requestId`, `expectedStateVersion` | updated state or `NOT_ELIGIBLE`, `serverUtcMs`, receipt |
| `RecallWorldMapMarch` | `cargoId`, `requestId`, `expectedStateVersion` | updated state, `serverUtcMs`, receipt |

`GetWorldMapRegion` cells additionally carry `sector`, `terrain`, `occupancy` without identity, `isFogged`, marker records (`Patrol`, `RelicRescue`, `VeinConvoy`) and public cargo tokens `{fromCell,toCell,startUtcMs,endUtcMs}`. The server may omit fields when the shared Realm authority is unavailable; it never fabricates values. Client-handled error codes are `OCCUPIED`, `STALE_VERSION`, `OFFER_EXPIRED`, `NOT_ELIGIBLE`, `NOT_ENOUGH_ACTION`, and `AUTHORITY_UNAVAILABLE`.
