# Closed-test economy report: 14 days

Status: blocked for the requested pack/card/evolution breakdown. The authoritative `ProgressionSimulation` model does not open packs, create card receipts, or run evolution; it only drives Castle, Barracks and Gate construction plus campaign/expedition income. I did not invent those missing outputs.

## Method actually available

The existing deterministic simulation is `ProgressionSimulation.Run` / `ProgressionSimulationBs53.Run`, with the production construction service, two construction slots, Gate floors, campaign stages, login and quest services. Its published report uses a fixed 180-day horizon and the 2-session cohort. It does not expose the requested 14-day 2-session and 6-session shop/card loop. Closed-test flags are therefore not enough to derive the missing metrics.

| Cohort | Existing authoritative day-14 result | Packs by type | New / duplicate cards | Evolutions | Gold / Gems / Materials daily earned vs spent | First 4★ / 5★ |
|---|---|---|---|---|---|---|
| 2 sessions/day | Castle 13 / Barracks 10 / Gate 6 | Not measured | Not measured | Not measured | Not emitted by this simulation at the requested granularity | Not measured |
| 6 sessions/day | Gate remains 6; extra sessions do not create additional Gate progression in the existing model | Not measured | Not measured | Not measured | Not emitted by this simulation at the requested granularity | Not measured |

## Findings

1. The available progression model reaches Gate 6 by day 14; this is the known progression ceiling for both cohorts, not a pack/card result.
2. Stamina is the activity limiter in the published progression model; pack and evolution overflow cannot be assessed because those systems are not exercised.
3. A separate deterministic shop/receipt/card-acquisition harness is required before reporting pack counts, ownership, duplicates, evolution feasibility, or first-rarity dates. CC13 should not use zeros as gameplay results.

No game numbers or economy constants were changed.
