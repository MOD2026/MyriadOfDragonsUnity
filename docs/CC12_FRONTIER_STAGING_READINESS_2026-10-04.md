# CC12 Frontier staging readiness

Status: **FAIL-CLOSED — provider and staging subscription unavailable**

## Scope

The local Frontier endpoints are `InspectWorldMapLocation`, `PlaceWorldMapBase`, and
`RelocateWorldMapBase`. `frontier_authority_state` is player-scoped and is not a shared
occupancy authority.

`FrontierOperations.DefaultMutationsEnabled` is explicitly `false`. A staging deployment
must not enable it until all shared-authority checks below pass.

## Required provider evidence

- non-production subscription/account and approved region;
- managed PostgreSQL-compatible service with serializable transactions;
- catalog source containing only opaque server-owned location IDs, legal-placement state and
  catalog version;
- shared occupancy and player-base transaction boundary;
- independent request/receipt ledger keyed by account ID and request ID;
- server UTC source;
- configured cooldown and eligibility policy;
- emergency-disable source with monotonic `disableGeneration`;
- managed identity, secret store, private/service-to-service HTTPS path and certificate;
- monitoring, rollback and recovery destinations;
- explicit production-account separation.

## Required proof before enablement

Two-client occupancy race, stale catalog/map/occupancy versions, duplicate replay,
payload-hash conflict, relocation rollback, receipt recovery after restart, cooldown
restart persistence, participant-lock ownership/expiry, reconnect refresh, clock
rollback/advance immunity, emergency disable, Guild non-bypass and Cargo eligibility-only
boundaries.

No cells, coordinates, cooldown duration, receipt retention, provider IDs, credentials,
army IDs, rewards or currencies are defined by this checklist.
