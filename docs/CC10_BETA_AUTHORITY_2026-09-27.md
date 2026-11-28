# CC10 Beta Authority Record

**Status:** APPROVED FOR BETA IMPLEMENTATION SCOPE  
**Owner:** Command Centre / BS  
**Supersedes:** `CC10_PVE_PERSISTENT_FRONTIER_PRODUCT_DIRECTION_2026-09-27.md` for beta scope.  
**Boundary:** This record changes documentation authority only. It does not implement code, Save, backend, runtime assets, or UI.

## Decision

All nine CC10 frontier systems are included in the beta scope. None is deferred, blocked, or client-authoritative. The superseded direction document is historical context and must not be used to gate beta implementation.

## Non-art implementation authority

| System | Beta rule | Owner | Status |
|---|---|---|---|
| Card leveling | Use existing `CardProgressionRecord`; levels 1–100; Training XP is card-bound; `XpCostForNextLevel(level) = max(1, level) * 100`; Training changes only `cardLevel`/`trainingXp`; no duplicate consumption; existing migration remains authoritative. | Collection/Save + BE adapter | CLEAR |
| Tavern | Use existing 1–10 upgrade table: total 5,400 Gold + 5,400 Materials over 26h45m; project rows are included, not additional. | BE Frontier owner | CLEAR |
| Missions | NPC Patrol 10 Stamina/30m/300 Gold + 200 Materials/3 per day/8h refresh; Relic Rescue 10/60m/300 + 200/2 per day/12h; Vein Convoy 10/120m/300 + 200/1 per day/24h. Existing reward contracts only. | BE Frontier owner + MS | CLEAR |
| Gold | CC10 shares the existing 900 Gold UTC-day cap with Empire Expedition. Validate the complete reward before mutation; reject the entire claim after the cap would be crossed; no partial settlement. | BE + MS | CLEAR |
| Campaign Materials | Use the current production Campaign reward rows totaling 2,300 Materials. The 1,815,000 ladder comment is non-authoritative. | MS + BE | CLEAR |
| World map | Deterministic region/node discovery surface for CC10 missions. Travel costs 0 and grants 0 in beta; Stamina is consumed only at mission assignment. | BE Frontier owner | CLEAR |
| NPC spots | Patrol, Relic Rescue, and Vein Convoy are mission sources, not independent faucets. Spot state is server-owned and inherits the bound mission row. | BE Frontier owner | CLEAR |
| Guild territory | Beta includes server-owned guild territory, signed membership snapshots, contribution commands, contest/ownership state, CAS, UTC windows, and emergency disable. No client PvP or unsourced reward. If no approved territory reward row exists, beta contribution/reward is economy-neutral at 0/0. | Guild service + BE | CLEAR |
| Individual research | Beta includes server-owned research nodes, prerequisite, start/complete/cancel state, UTC timers, receipts, and existing-currency contracts only. Missing approved row means 0 cost/0 effect, not a client-defined value. | BE Frontier owner + MS | CLEAR |
| Guild research | Beta includes guild-owned research state, signed membership snapshot, contribution ledger, UTC timer, CAS and receipts. Missing approved row means 0 cost/0 effect. | Guild service + BE | CLEAR |
| Individual rankings | Beta includes server-attested outcome events, season create/accept/freeze/publish/archive, deterministic ties, privacy boundary, and replay-safe event cursors. Scoring/viewing costs 0; rewards are 0 unless an existing reward contract is named. | Ranking service | CLEAR |
| Guild rankings | Same server event model, scoped to signed guild/territory/research outcomes and membership snapshots. No client score or hidden personal data. | Ranking service + Guild | CLEAR |
| Minigame | Optional beta side activity. Use server-created session/seed and verified result; it cannot gate progression. Cost/reward is 0 unless an existing reward contract is explicitly bound. | Minigame service + Battle | CLEAR |
| Cargo | Beta includes temporary custody only: accepted/scouting/active/delivered/claimed plus intercepted/abandoned/expired/failed terminals; server target eligibility, defense snapshot, UTC expiry, CAS receipts, and atomic settlement. Permanent progression cannot be lost. | BE Frontier + Battle + Guild | CLEAR |

## Shared authority rules

1. `CC10FrontierService` owns CC10 mission, project, journal, node, research, ranking projection, minigame, cargo, request-ledger, and receipt state.
2. `PlayerProfile` remains the existing wallet/card projection. No new CC10 PlayerProfile field is permitted.
3. `GetServerUtc()` is the only clock authority. Client time is display-only.
4. `MatchResult` remains frozen. CC10 uses a server-verified attestation bound to mission, encounter, attempt, seed, deck snapshot, ruleset, result hash, replay hash, and outcome.
5. Receipts are unique by player, namespace, entity, attempt, reward contract, and settlement version. Duplicate requests replay the original receipt; competing requests return `Conflict`/`AlreadyCommitted`.
6. Settlement validates cap, cost, ownership, attestation, and state version before an all-or-nothing commit. No client rollback or offline claim is accepted.
7. First valid compare-and-swap wins every two-client race. Reconnect reloads authoritative state and may retry the original request ID.
8. Every system has a server emergency-disable generation. Disabled systems are read-only and reject new mutations without changing state.

## Ownership assignment

Zihan must assign named people to these already-defined roles before implementation starts: BE Frontier Lead, Platform/SRE UTC and signing owner, Collection/Save owner, Battle owner, Guild owner, Ranking owner, Minigame owner, MS economy validator, MOS/Save validator, and WH/UIUX presenter owner. This is staffing, not an unresolved product decision.

## Acceptance gate

Implementation is accepted only after the responsible rooms provide tests for state transitions, receipts, idempotency, atomic rollback, two-client races, reconnect/offline rejection, clock rollback/advance, anti-cheat, emergency disable, and MOS v1.1 compatibility. MS must run the production-code economy simulation for every nonzero reward row. UIUX/AD art promotion remains the only separate presentation/art gate; the visual handoff cannot override this authority.
