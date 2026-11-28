# CC12 World Map Placement and Relocation Beta Authority

**Status:** APPROVED-BETA  
**Authority date:** 2026-10-04  
**Scope:** World Map base placement and relocation only

## Current execution decision — 2026-10-04

- World Map placement and relocation remain approved beta scope, but deployment and player-facing enablement are **DEFERRED** while the World Map UI is still being completed.
- World Map discovery remains available as the current zero-cost, zero-reward feature.
- No staging settlement service is being provisioned for player testing yet. Integration will begin when the UI is ready for a coordinated end-to-end test window.
- Until then, the existing fail-closed behavior remains authoritative; no optimistic or locally simulated placement success is allowed.

## Locked decisions

- World Map base placement and relocation are **APPROVED-BETA** features.
- World Map discovery remains zero-cost and zero-reward.
- The client must not perform optimistic placement or relocation mutation.
- Placement and relocation use only server-returned opaque `LocationId`/`nodeId` and `ChunkId` values.
- The compare-and-swap boundary requires `mapVersion` and `occupancyVersion`.
- Occupancy, base location, cooldown, versions and receipt state mutate atomically.
- A duplicate `requestId` retries the original receipt.
- Conflicting payloads for an existing request return `Conflict`.
- Offline placement and relocation are unavailable.
- Other-player base visibility is not approved.

## Remaining implementation dependencies

The following values and deployment details remain unresolved and must not be invented:

- relocation cooldown duration;
- receipt retention and replay window;
- catalog rollover cadence;
- authoritative UTC deployment identity;
- emergency-disable configuration key and generation;
- shared transaction deployment.

These dependencies do not remove placement or relocation from beta. They are required before production enablement of the approved beta scope.

## Prohibited inference

Clients and presentation layers must not fabricate cells, coordinates, candidates, occupancy, ownership, cooldowns or eligibility. They may display only server-returned values and server-authorized outcomes.

