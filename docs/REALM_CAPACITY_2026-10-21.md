# Realm capacity — beta

This note records the currently supported planning shape. It does not authorize a
production capacity claim or invent a placement density.

| Item | Current value | Authority / status |
|---|---|---|
| Target players per shared realm | About 1,000 | Owner beta target |
| Realm grid | 400 × 400 cells (160,000 cells) | `CloudCode/RealmService/schema.sql` |
| Chunk size | 20 × 20 cells (400 cells per chunk) | Shared World Map contract |
| Chunks in the full grid | 20 × 20 = 400 chunks | Derived from the grid and chunk size |
| Cells per player | No fixed entitlement | Placement is server-selected from legal, unoccupied cells and obeys the existing spacing/eligibility rules; it is not a reserved 160-cell allocation |
| Chunks a client may request per call | 9 | `REALM_MAX_CHUNKS_PER_CALL`; default is a 3 × 3 camera window. Larger requests are rejected with `TOO_MANY_CHUNKS`. |
| Map-read rate limit | 120 requests per minute per account by default | `REALM_MAP_READ_RATE_LIMIT_PER_MINUTE` / `REALM_MAP_READ_RATE_LIMIT_CAPACITY`; read routes only. Mutations retain their stricter route limits. |
| Load figure (players × chunks/minute) | NOT MEASURED | The BE-68 load-test harness is not present in this checkout, so no measurement is claimed. |

The arithmetic average is 160,000 / 1,000 = 160 cells per target player,
but that is only a realm-wide planning ratio. It is not a placement rule, a
guarantee of availability, or permission to expose occupancy beyond the approved
opaque server state.

For the client, CR should render the authoritative 400 × 400 logical grid through
20 × 20 chunk reads, requesting at most nine chunks per call. At far zoom, CR must
not fetch chunks: use the cached per-realm `GetWorldMapOverview` summary once per
30 seconds, whose `castleDots` contain only opaque castle locations and positions.
The server remains authoritative for legal placement,
occupancy, versions, eligibility, cooldowns, and visibility. Until a per-call
chunk limit and a measured chunks-per-minute load result are approved, clients
must use the existing bounded/read-fail-closed behavior and must not assume the
full realm can be fetched in one request.
