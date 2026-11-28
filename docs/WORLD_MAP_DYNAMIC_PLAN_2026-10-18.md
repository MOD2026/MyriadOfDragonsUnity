# World Map dynamic layer: plan (CR, 2026-10-18, CR-240)

Rules come from LOCKED_DECISIONS_REGISTER rows dated 2026-10-18 (WORLD MAP OWNER RULES / DESIGN v2 / DYNAMIC LAYER). Static map ships in Build 2 (review build); dynamic before the public beta.

## Part 1: static map (review build) - size M
Presenter-side only (`Cc10FrontierPresenter.cs` / `Cc10FrontierBoards.cs`, reservation needed): full-bleed 1920x1080 plate, 20 nodes from `WorldMap3DV1/node_positions_ux74.json`, labels, short dotted routes, detail panel x1490-1900 / y60-940, tab bar, close, legend, zoom.

## Part 2: plain code (namespace MyriadOfDragons.WorldMap, no MonoBehaviour logic) - size L
| Class | Job | Size |
|---|---|---|
| `WorldMapRules` (static) | pure rules: Frontier Action accrual (cap 60, +1/30 min, start 60, Scout 2, mission 10), relocation price (outside enclave 100,000 Gold + 15,000 Materials; inside 10,000 + 1,500; writ 1,500 Contribution once a week; 7-day cooldown), scouting (2/day, 10 min, one adjacent fogged node), march slots (Barracks 1/5/10/20/30 + Academy Logistics I-IV + VIP 1/3 for slots 4-5), cargo token position from persisted start/end times, raider events (max 2/day, only while Scouting, loss forfeits cargo reward), recall (Accepted/Scouting only), daily seeded markers (Patrol, Relic Rescue, Vein Convoy -> existing Tavern missions, 900 Gold daily cap unchanged) | M |
| `IWorldMapGateway` | read state, commands: PlaceBase, Relocate, Scout, QueueMarch, Recall | S |
| `LocalDemoWorldMapGateway` | in-memory + own save file; implements the gateway with `WorldMapRules` | M |
| `WorldMapState` (+ `WorldMapStateStore`) | persisted state in its OWN file `worldmap_state.json` via a small store | S |
| node catalog json | add `startEligible` to 8 nodes (one per region) | S |
| screens | base placement on first entry, relocation confirm, march queue, scout, markers, cargo token + dotted route | L |

## State (new file, NOT PlayerProfile)
frontierAction {value, lastUtcTicks}; baseNodeId; lastRelocateUtcTicks; writLastUtcTicks; scoutsToday {dayKey, count}; revealedNodeIds[]; marches[] {slot, cargoId, state, startUtcTicks, endUtcTicks, route[]}; raiders {dayKey, count}.

## PlayerProfile (FROZEN): what I would need added, only if we want cloud save
Nothing is required: the local demo uses its own file. For cloud sync later: one string field `worldMapStateJson`. Guild enclave region and Contribution balance come from guild data (hidden when absent, no "unavailable" text).

## Open for the owner
Where the Guild Shop writ is granted (existing Guild Shop has no item for it).
