# Shared World Map Realm service architecture

Status: architecture only. No Realm service, datastore, endpoint, or mutation is built or enabled by this note.

## Authority and UGS boundary

The locked decision makes the World Map a shared realm. Cloud Save remains suitable for player-private state such as Frontier Action, scouting progress, marker views, and cargo custody, but it is not the shared occupancy authority: a player-scoped document cannot safely compare-and-set a cell against concurrent writes from other players.

The UGS pieces remain:

| Piece | Role | Boundary |
|---|---|---|
| Cloud Code `CC10Frontier` | Authenticated entry point and response adapter | Binds `IExecutionContext.PlayerId`, server UTC, request IDs, and fail-closed errors; it must call the Realm service for shared operations. |
| Cloud Save | Private player projection | Frontier Action, scouting/fog, marker/cargo views and private receipts only; never shared occupancy. |
| Cloud Code configuration/secrets | Non-production service URL and service credential reference | No client credential or client-defined legality. |
| Realm service | Shared catalog, occupancy, enclaves, hotspots, march locks and transaction receipts | Provider-neutral HTTPS service owned by BE/Platform. |

Relevant Unity documentation to verify during implementation: [Cloud Code](https://docs.unity.com/ugs/en-us/manual/cloud-code/manual), [Cloud Save](https://docs.unity.com/ugs/en-us/manual/cloud-save/manual), and [Cloud Code C# modules](https://docs.unity.com/ugs/en-us/manual/cloud-code/manual/modules). These pages do not establish a shared transactional cell-grid primitive. If the selected UGS services cannot provide conditional compare-and-set across player-owned records, the cheapest alternative is a small BE-owned service backed by a managed relational database with serializable transactions; provider selection and provisioning remain owner decisions.

## Realm data model

- Realm: one 400 x 400 logical grid, 160,000 cells, with the locked 3 x 3 km fog-block interpretation.
- Cell: opaque `locationId`, logical coordinates, `occupancyState`, `occupancyVersion`, `catalogVersion`, optional private owner reference, and spacing/legality metadata owned by the catalog.
- Eligibility: 15% of cells are legal for bases; the exact published cell set is configuration, not client-derived.
- Base: one cell; the two-cell spacing rule is evaluated transactionally against neighboring occupancy.
- Zones: Outer, Mid, Inner, and Central using the locked radius bands; new bases are offered Outer Tier-I cells only.
- Guild enclave: a 25 x 25 plot allocation with a guild owner and versioned allocation state. The ten-member threshold and R5 selection are authority inputs.
- Daily hotspots: 400 realm-level NPC hotspots per UTC day, distributed 160/120/80/40 by zone and one per 10 x 10 sector. Hotspot identity and seed are server-owned.
- Chunks: 20 x 20 cells. A chunk snapshot includes only public/allowed marker state and an opaque snapshot/version identity; other-player cargo is represented only by generic capped tokens.

## Atomic operations

Every mutation uses authenticated identity, immutable `requestId`, payload hash, server UTC and a durable receipt ledger. A request ID replay returns the original receipt; the same request ID with a different payload returns `Conflict`.

1. `PlaceOrRelocateBase`: transactionally checks emergency generation, catalog version, map/occupancy versions, eligibility, spacing, cooldown and current ownership; acquires the target cell with conditional compare-and-set; for relocation it releases the old cell and acquires the new cell in the same serializable transaction; persists private projection, cooldown, versions and receipt or rolls all of them back.
2. `AllocateEnclave`: locks the guild allocation row and eligible 25 x 25 plot range, writes the guild version and receipt atomically.
3. `AcceptHotspot`: locks the realm/day hotspot row and the caller's mission/cargo binding; it cannot mint a second reward lane.
4. `AcquireMarchLock`: locks the cargo/participant row with owner and expiry; reconnect reads the persisted lock and never rerolls a raid.
5. `Receipt`: unique key `(accountId, requestId)` plus payload hash and serialized response; receipt insertion participates in the same mutation transaction.

If the production provider cannot implement these operations with serializable isolation and conditional predicates, all mutations return `UNAVAILABLE`/`STORAGE_FAILURE`; Cloud Code must not fall back to player-scoped writes.

## Reads and cost shape

- Overview: returns realm/catalog identity, painted-continent overview metadata, zone summaries and version watermarks; target cache is 60 seconds.
- Zone chunk: returns a bounded bundle of 20 x 20 chunks for a requested zone window, with public occupancy/marker projection only; the service must enforce server pagination and response-size limits.
- Tile: returns one cell's authoritative public state plus permitted interaction metadata; tile deltas are no more frequent than the locked 10-second cadence.

Exact storage/request pricing is provider-specific and intentionally unresolved. The implementation should batch chunk reads, cache immutable catalog data by `catalogVersion`, and avoid per-tile fan-out. No cost or quota is invented here.

## Proof realm

The first proof target is one full-size realm closed at 300 players. Proof must cover two-client placement races, relocation rollback, stale catalog/map/occupancy versions, receipt replay/conflict, enclave allocation, hotspot acceptance, march-lock expiry, reconnect, and emergency disable before any player-facing mutation is enabled.

## Hosting comparison

### Workload used for comparison

The BS-75 estimate is 22 reads and up to 14 writes per active player per day. Applying the requested 20x peak-planning factor gives 720 planned operations per active player per day. This is a planning envelope, not a forecast of database transactions: a chunk read may be served from a cache, while a placement transaction may perform several SQL statements.

| Players | Planning operations/day | 30-day planning operations/month |
|---:|---:|---:|
| 300 | 216,000 | 6,480,000 |
| 3,000 | 2,160,000 | 64,800,000 |
| 20,000 | 14,400,000 | 432,000,000 |

Exact monthly provider bills are **UNVERIFIED** until region, instance size, cache ratio, egress, backups, log retention and concurrency are known. No price is invented below.

### A — Managed PostgreSQL plus Cloud Run

Candidates are Supabase Postgres, Neon Postgres, or Google Cloud SQL for PostgreSQL behind a BE-owned Cloud Run HTTPS service. The service executes `PlaceOrRelocateBase` in a serializable transaction, uses conditional updates/row locks, and stores the receipt ledger in the same database. Cloud Run is a natural HTTPS boundary, but the Cloud Run-to-database path and region must be chosen to keep Cloud Code latency acceptable.

- Cost at 300 / 3,000 / 20,000 players: **UNVERIFIED**. The workload table above is the sizing input; current [Supabase pricing](https://supabase.com/pricing), [Neon pricing](https://neon.tech/pricing), [Cloud SQL pricing](https://cloud.google.com/sql/pricing), and [Cloud Run pricing](https://cloud.google.com/run/pricing) must be checked for the selected region and plan.
- Latency from Cloud Code: **UNVERIFIED**; measure Cloud Code → Cloud Run → database in the approved region, including cold start and retry budgets. Keep the service-to-service path private/authenticated where the provider supports it.
- Secret storage: store only a service credential reference in Cloud Code configuration/secrets; Cloud Run should use a managed identity/service account to access the database secret from the provider secret store. Never send database credentials to the client.
- Backup/restore: use managed point-in-time recovery and an isolated restore drill; verify that catalog, occupancy, receipts and disable-generation state restore consistently.
- Owner setup: select provider/region/data residency, create the non-production project/database, private networking or allowlist, service identity, secret rotation, schema migration pipeline, backups, monitoring, rollback image, emergency-disable store and Cloud Code allowlisted HTTPS credential.
- Assessment: strongest fit for serializable cross-player transactions and a proof realm; Cloud SQL is the most conventional managed option, while Supabase/Neon may be cheaper at small scale but require plan-specific verification.

### B — Unity Gaming Services only

The relevant [UGS Cloud Save documentation](https://docs.unity.com/ugs/en-us/manual/cloud-save/manual) describes player data and access patterns, and [UGS Cloud Code documentation](https://docs.unity.com/ugs/en-us/manual/cloud-code/manual) describes server execution. The reviewed UGS documentation does **not** identify a shared 400 x 400 cell-grid store with serializable transactions or compare-and-set across unrelated players. Cloud Code/Cloud Save therefore cannot be treated as a Realm occupancy authority for this design.

- Cost at all three player counts: **UNVERIFIED / not computable** for the required primitive; no UGS-only success path is approved.
- Latency from Cloud Code: **UNVERIFIED** and not sufficient evidence of atomicity.
- Secret storage: UGS configuration/secrets could hold a service credential, but there is no approved UGS shared transactional datastore to receive it.
- Backup/restore: player-data backup semantics do not establish atomic restore of a shared occupancy grid and receipt ledger.
- Owner setup: only reconsider this option if Unity documents and enables a shared conditional transaction primitive covering the cell, versions, receipt, and relocation rows.
- Assessment: stays rejected for the current Realm contract; it would leave the core race unresolved.

### C — Single-region BE service with self-managed PostgreSQL

Run the same provider-neutral HTTPS Realm service and PostgreSQL schema on one small non-production VM or container host, with PostgreSQL serializable transactions and a managed or separately replicated backup target. This is operationally simpler to start and may be cheaper for the 300-player proof realm, but it transfers patching, failover, capacity and incident responsibility to BE/Platform.

- Cost at 300 / 3,000 / 20,000 players: **UNVERIFIED**; compute, disk, egress, backup, redundancy and operator time must be priced for the selected host. At 20,000 players the single-host design requires an explicit capacity/failover review.
- Latency from Cloud Code: **UNVERIFIED**; a same-region HTTPS service plus database can be low-latency, but no target is assumed until measured.
- Secret storage: use the host/cloud secret store and short-lived service identity where available; inject only the database reference into the service, and store the Cloud Code-to-service credential in Cloud Code secrets.
- Backup/restore: BE owns scheduled physical/logical backups, encryption, restore testing, failover promotion and receipt/catalog consistency checks.
- Owner setup: choose host/region, network allowlist, TLS certificate, managed identity or service account, secret rotation, PostgreSQL hardening, backup destination, monitoring, rollback image and emergency-disable propagation.
- Assessment: reasonable only for a time-boxed 300-player proof realm; not the recommended public-beta foundation without managed failover.

## Recommendation

Recommend **A: managed PostgreSQL plus Cloud Run**, with Google Cloud SQL as the default candidate to evaluate first because it provides a conventional PostgreSQL transaction model and a single-cloud HTTPS/runtime boundary. This is a recommendation, not provider approval. Supabase and Neon remain cost/operability alternatives; current prices, region, residency, quotas, failover and Cloud Code latency are **UNVERIFIED**. Option B is not acceptable unless Unity documents the missing shared CAS primitive. Option C is a proof-only fallback with higher operational risk.

## Unresolved deployment decisions

- BE/Platform must select and provision the shared transactional datastore and service identity.
- The authoritative UTC source, emergency-disable store/key, receipt retention, catalog publication cadence, and provider region remain configuration decisions.
- No production resource, provider, cooldown, cell list, receipt window, or success response is created by this architecture note.
