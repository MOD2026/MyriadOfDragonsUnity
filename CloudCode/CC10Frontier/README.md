# CC10Frontier module (Cloud Code) — beta authority layer

Implements `docs/CC10_BETA_AUTHORITY_2026-09-27.md` in full: `CC10FrontierService`, server-owned state for all nine
CC10 beta systems, and one shared authority pipeline (`CC10FrontierService.RunAsync`) used by every mutating command.
Authored, server-tested, **not deployed**.

## What is server-owned (authority rules 1–8)

- **State:** Tavern/missions/world-map/NPC-spot/cargo/individual-research state lives on the player's own document
  (`PlayerFrontierState`, Cloud Save, AccessToken). Guild research and guild-scoped territory ownership live on shared
  documents (`GuildFrontierState` per guild, `TerritoryBoardState` one shared board across all guilds, `RankingSeasonState`
  one shared season ledger) — Custom Items, ServiceToken for writes, same live-verified pattern Bazaar already uses.
- **Clock:** `GetServerUtc()` / every result's `serverUtcMs`+`utcDayKey` is the only clock authority; a client
  `clientDisplayUtcMs` field exists on every request but is never read by a rule.
- **Frozen MatchResult:** CC10 never touches `MatchResult`. A mission/cargo battle needs a `BattleAttestation`
  (mission/encounter/attempt/seed/deck-snapshot/ruleset/result-hash/replay-hash/outcome) that the server verifies before
  anything settles; client result data is advisory only.
- **Receipts/idempotency:** every settlement is a `CC10Receipt`, keyed uniquely by (namespace, entity, attempt, reward
  contract, settlement version); a repeated `requestId` replays the original receipt, a differently-keyed duplicate
  returns `ALREADY_COMMITTED`.
- **CAS/races:** `stateVersion` is the client-visible compare-and-swap value; the store's own WriteLock enforces the real
  CAS, so the first valid commit always wins a two-client race and the loser gets `CONFLICT` with the fresh version.
- **Atomic settlement:** one document = one atomic commit; a mutation is computed on a private in-memory copy and either
  fully committed or not written at all (see `CoreProtocolTests` for a real injected-storage-failure rollback case).
- **Reconnect/offline:** an `OfflineQueued` command is rejected unless it replays an already-committed `requestId`; a
  stale `expectedAuthorityGeneration` forces a reload before any further mutation.
- **Emergency disable:** `CC10DisableState` (Remote Config: `cc10.authorityGeneration`, `cc10.disabled`) makes a
  disabled system read-only — mutations rejected, reads unaffected.

## Locked economy, enforced not just documented

`CC10RowSet.Validate()` runs once at construction and **refuses to build the service** if the row catalog
contradicts the authority record: the shared 900 Gold/day cap, the Tavern 5,400G+5,400M/26h45m 1–10 track, and the
three locked mission rows (Patrol 10stam/30m/300G+200M/3-per-day/8h refresh; Rescue 60m/2/12h; Convoy 120m/1/24h).
Campaign Materials source is recorded as the current production 2,300 total (not the non-authoritative 1,815,000
ladder comment). `ExpeditionGoldReport` lets the client's existing Empire Expedition transaction consume the shared
cap without CC10 ever paying Gold on top of it — it is clamped, never able to raise the cap.

## Deliberately not invented (fails closed or reports 0/0 until supplied)

- **Battle attestation verifier — COMPLETE, temporary Platform/SRE ownership pass (continues 4deee700; no separate
  platform room exists, so this pass acted as the temporary owner of the remaining authority gaps):** CR's pure
  verification core (`Assets/Scripts/Battle/Attestation/Core/`, `a23c8bce`) is now ported VERBATIM into this project
  under `AttestationCore/*.cs` (same `MyriadOfDragons.Battle.AttestationCore` namespace, zero UnityEngine/
  BattleController reference - this project's own netstandard2.1 build has no such reference available, so this is
  provably engine-independent, not merely by convention) and actually EXECUTES in-process inside
  `HeadlessReplayBattleAttestationVerifier` - real, running, server-side code, not a stub. Completed this pass:
  - **Authenticated transcript reference fetch:** `ITranscriptBlobStore`/`HttpTranscriptBlobStore` (`CC10TranscriptStore.cs`)
    fetch the transcript by its own content-hash reference from a trusted store - never trust a client-resubmitted
    blob (`BattleAttestation.ReplayTranscriptBlob` is now superseded/unused for verification, kept only for wire
    back-compat - see its own doc comment for why an inline client blob can never be stronger evidence than the
    seed/deck/ruleset binding already provides).
  - **Signing/verification boundary:** the fetched record's signature is verified via the EXISTING `ICC10Signer`
    ("transcript" domain) - no new key material, no new signing scheme. A signature failure is treated as an
    infrastructure problem (misconfigured/rotated key), never player tamper.
  - **Executable server-side Battle replay verification:** CR's own ported `PureBattleAttestationVerifier.VerifyByReference`
    runs in-process to check transcript self-consistency, deck-hash agreement, claimed-result-hash agreement,
    outcome agreement, and structural plausibility (`ValidateResult`) - genuinely executable, not hand-duplicated
    logic. The one check that boundary explicitly cannot perform without an engine (does the transcript actually
    play out to the claimed result) is still supplied by the trusted headless replay service
    (`IHeadlessReplayClient`), which now returns its own independently-computed result BREAKDOWN (ticks/health/
    reason), hashed by BE itself via the SAME ported `AttestationHashing.MatchResultHash` function - a single source
    of hash truth, never a hash the external service invents on its own.
  - **Server UTC authority / authority-generation handling / emergency-disable:** all inherited unchanged from the
    shared `RunAsync` pipeline this verifier is only ever invoked from - it reads no client-supplied time field and
    has no separate authority surface to bypass. Proven end to end (not just asserted) by
    `HeadlessReplayAttestationTests.cs`'s `EmergencyDisable_...`/`StaleAuthorityGeneration_...` cases, which show a
    genuinely-valid attestation is still rejected before ever reaching the transcript store when the system is
    disabled or the authority generation is stale.
  - **Fail-closed Valid/Invalid/Unverified:** unchanged contract, now backed by real ported verification: `Valid`
    only when the fetched-and-signed transcript, its deck/seed bindings, and the independently-replayed result all
    agree with the claim; `Invalid` (a real strike) only on a genuine, attributable disagreement; `Unverified` (no
    strike, retryable) whenever the transcript store, signer, or replay service could not produce a trustworthy
    answer.
  - **New documented cross-boundary convention (`CC10Hashing.DeriveRngSeed`):** BE's `EncounterSeed` is a hex-64 hash
    (`CC10Hashing.Seed`), never a bare int, but CR's ported `PureReplayTranscript.RngSeed` is a plain int (it seeds
    Unity's real RNG). `DeriveRngSeed` is the documented transform - the same "first 8 hex chars as a number"
    convention `CC10RowSet.NpcPoolFor` already uses - and the real Battle client/headless replay service MUST derive
    its actual RNG seed the same way, or every attestation will show a genuine (and correct) seed mismatch.
  - **Genuine remaining cross-team item, NOT silently assumed resolved:** DeckSnapshotHash canonicalization. BE
    stores whatever opaque hash the client submits at mission assignment; CR's ported `AttestationHashing.DeckSnapshotHash`
    expects a specific canonical form (`"deck\n"` + comma-joined ordered card ids). Whether the real Battle client
    already computes `DeckSnapshotHash` this exact way is an open question BE cannot answer alone (it would mean
    touching Battle/Save code BE must not own) - flagged explicitly in `CC10HeadlessReplay.cs`'s header comment and
    here, not glossed over.
  - Superseded doc below (architecture choice, infra dependency framing) retained for the historical record of why a
    trusted headless service was chosen over an engine-independent reimplementation:** the production
  `IBattleAttestationVerifier` is now `HeadlessReplayBattleAttestationVerifier` (`CC10HeadlessReplay.cs`), wired as
  the module's own DEFAULT via its parameterless constructor - not a placeholder swapped out later. **Chosen
  architecture: a trusted headless Unity replay service, not an engine-independent reimplementation of combat
  math.** This project's own standing rule (`docs/AI_CONTRIBUTING.md`; CLAUDE.md non-negotiable #4, "simulate
  in-engine, never in an external model") already recorded a real failure of the alternative: an external Python
  replica of this combat math predicted ~89% knockouts where the real game produced ~50% because it silently ignored
  a Resource constraint. A from-scratch reimplementation of `BattleController`'s real rules inside Cloud Code would
  repeat that mistake at far higher stakes (gating real settlement, not a balance report), and BE is explicitly
  forbidden from touching Battle/Unity code that could otherwise keep an in-repo copy in sync. Integrates CR's pure
  verification core (`Assets/Scripts/Battle/Attestation/Core/`, commit `a23c8bce`, on `cr/battle-attestation-adapter`
  as of this pass - not yet merged into this branch): that engine-independent core validates every binding/hash/
  tamper/duplicate/retry rule but intentionally fails closed (`Unverified`) unless an independently-produced actual
  replay result is supplied - `HeadlessReplayBattleAttestationVerifier` supplies exactly that missing piece for BE's
  own DTO shape, following the same binding-then-replay-then-compare structure.
  - **Production boundary:** BE never executes Unity and never re-derives a combat outcome itself. It (1) re-hashes
    the client-submitted `BattleAttestation.ReplayTranscriptBlob` (new field - the actual serialized transcript,
    required because BE's wire attestation only ever carried a hash before) and confirms it equals the
    already-structurally-bound `ReplayTranscriptHash` (everything else - mission/encounter/seed/deck/ruleset binding,
    hash format, attempt-id reuse - is still `CheckAttestationAsync`'s job, unchanged); (2) calls
    `IHeadlessReplayClient.ReplayAsync`, POSTing the transcript to a Platform/SRE-owned HTTPS endpoint (URL + bearer
    token + timeout read from Remote Config via `IHeadlessReplayConfig` - reference-only, no secret invented, same
    pattern as `RemoteConfigCC10SigningKeyProvider`) with a bounded timeout (default 5s); (3) compares the
    SERVICE's own computed outcome/result-hash to the client's claim - never the reverse. `Valid` only on genuine
    agreement; `Invalid` (a real strike, via `CheckAttestationAsync`'s existing caller) only on genuine disagreement
    or a self-inconsistent blob; `Unverified` (no strike, retryable) whenever the service could not be reached,
    errored, or timed out - a transient outage can never become a false tamper strike.
  - **Infrastructure dependency:** requires Platform/SRE to stand up and secure the headless replay service itself (a
    deterministic build of the real Battle simulation, callable over HTTPS) and to configure its endpoint/token in
    Remote Config. Until that exists, `IHeadlessReplayConfig`'s shipped default (`RemoteConfigHeadlessReplayConfig`)
    returns no endpoint, `NotConfiguredHeadlessReplayClient` reports `Unavailable`, and every attestation stays
    `Unverified` - the exact same fail-closed shape as every other not-yet-wired BE seam.
  - **Wiring for the real service:** `new CC10FrontierModule(new HttpHeadlessReplayClient(realConfig))`. The generic
    `CC10FrontierModule(IBattleAttestationVerifier)` constructor remains for tests/alternate verifier shapes.
  - Tests: `HeadlessReplayAttestationTests.cs` - valid victory, valid loss, tampering (self-inconsistent blob,
    rejected before ever reaching the replay service), replay mismatch (service genuinely disagrees), unavailable
    replay, timeout, a crashing replay client (treated as unavailable, never a false strike), duplicate-request
    receipt replay (never re-invokes the replay service), and retry with a fresh request id after an Unverified
    attempt (never committed, so it genuinely re-runs verification).
- **Signing:** `ICC10Signer` — receipts and guild-membership snapshots need Platform/SRE's real key. Shipped default
  (`NotConfiguredCC10Signer`) returns `SIGNING_NOT_CONFIGURED`/fails every verify, so nothing ever settles unsigned.
  **Key rotation/configuration:** `RotatingHmacCC10Signer` + `ICC10SigningKeyProvider` (reference implementation
  `RemoteConfigCC10SigningKeyProvider`, reading only key IDs and a current-key pointer from Remote Config, never
  generating or defaulting key material itself) let Platform/SRE rotate keys with an overlap window — sign with the
  current key, verify against any key still present in the ring. Wire a real signer via
  `new CC10FrontierModule(signer, operatorAuthority)`; the no-argument constructor stays on the fail-closed default.
- **Operator authority:** season create/accept/freeze/publish/archive, and contest resolution, need a named operator
  id (Remote Config `cc10.operatorPlayerIds`, comma-separated player ids — external, Platform/SRE-owned). `ICC10OperatorAuthority.CheckAsync`
  returns a three-state `OperatorAuthorityResult` (`Unavailable`/`NotOperator`/`Operator`) so a config-read outage is
  never confused with "the caller genuinely isn't an operator" or with "no operator is configured yet" — both of
  those, and the shipped no-argument default, report `Unavailable`, which the service turns into `AUTHORITY_UNAVAILABLE`
  (distinct from `OPERATOR_REQUIRED`, a real, loaded rejection). No operator identity is ever invented here.
- **Research node catalog — RESOLVED:** replaced by the approved BS catalog
  (`CC10_BETA_RESEARCH_INTERCEPT_MINIGAME_DECISION_2026-09-27.md` §1): `IND_CAPACITY_01`/`IND_CONSTRUCTION_01`/
  `IND_CODEX_01`/`IND_EXPEDITION_01` (individual, gated by Tavern level and/or the Central Realm phase - "Frontier
  Registry" and "Central Realm unlocked" are the same milestone this module already models) and
  `GUILD_TERRITORY_01`/`GUILD_RESEARCH_01`/`GUILD_CHRONICLE_01` (guild, `GUILD_TERRITORY_01` additionally gated on
  the starting player's own Central Realm phase and the guild's live top-three ranking). All real rows are `Approved
  = true` with the exact catalog costs/durations; `RequiredContributionPoints` is 0 for every real row (the approved
  catalog gates on cost+duration only, not a per-member contribution count) - `ContributeGuildResearchAsync` stays
  available for WH/DTO compatibility as a no-op-gate action.
- **NPC interception rate — RESOLVED:** replaced the flat 0% with the approved per-band rates
  (`CC10RowSet.ThreatBands[].NpcInterceptPercent`: Home Outpost 0%, Outer 10%, Inner 20%, Central 30%), looked up from
  the cargo's own target node's phase. `NpcInterceptPercentOverrideForTests` is a test-only hook to force a
  deterministic roll; production wiring never sets it.
- **Threat curve — RESOLVED:** the approved HP/damage/reward multipliers and `AIDifficultyTier` name per band
  (`CC10_BETA_WORLD_MAP_THREAT_CURVE_DECISION_2026-09-27.md`), enforced by `Validate()` and exposed read-only via
  `ThreatBandDto` on `MissionDto`/`FrontierSnapshotResult`. `ThreatBandMath.ResolveHp/ResolveDamage` implements the
  exact `max(1, ceil/floor(base * multiplier))` formula as pure, independently-testable functions — CC10 owns no NPC
  base-stat catalog (that is Battle's `AIOpponentScaling`), so it cannot itself resolve a live encounter's stats.
- **Minigame — expanded to the packet's full 9 states, still 0/0 reward:** `MinigameStatus` is now
  `Available`/`Started`/`Active`/`Submitted`/`Verified`/`Claimed`/`Failed`/`Expired`/`Abandoned`. `Available` is never a
  session's own `Status` - it is the client-inferred state when no session document exists yet. `CreateMinigameSession`
  creates the session directly in `Started` (the approved contract has no separate "declare start" server call, so
  `Started` IS the moment the session exists and is playable - this is the same state a prior pass called `Active`);
  `Active` is reserved for a future explicit mid-session checkpoint and is not currently produced by the server, but
  `Submit`/`Abandon` accept a session in either state identically so wiring `Active` in later needs no gate changes.
  Verification (`SubmitMinigameResult`) is deliberately separate from claim (`ClaimMinigameResult`); `AbandonMinigameSession`
  is a separate endpoint; a 10-minute server cooldown follows Failed/Expired/Abandoned before a new session may start
  (`Claimed` has none). `IMinigameVerifier`'s shipped default still only checks the proof is a real 64-hex hash
  (structural, not gameplay-verified) and the claim reward stays `CC10_ECONOMY_NEUTRAL_0_0` — no minigame exists yet.
- **NPC pool catalog — RESOLVED:** the approved 10 named pools (`CC10RowSet.NpcPools`) are bound to their
  band's `ThreatBandRow` (Ashen Initiates/Home Outpost; Ashroad Bandits, Vein Wolves, Ruin Wardens/Outer Marches;
  Ironroot Druids, Bone Legion, Titanbound Marauders/Inner Reach; Olympus Envoy, Elder Dragon, Titan Warden/Central
  Realm), each with its own `EncounterType`/`Archetype`/lane composition (2/2/2, 3/3/3, 4/4/4, 5/5/5 matching the
  band's deck size). `Validate()` enforces exactly 10 pools, the 1/3/3/3 per-band split and every pool's lane count
  against its band. `AssignMission` binds each mission to a pool deterministically via `NpcPoolFor(band,
  encounterSeed)` (SHA-256 of the mission's own server-issued `EncounterSeed`, so it is stable and reproducible for
  the verifier/replay) and exposes it as `MissionDto.NpcPool`; the full catalog is additionally exposed read-only via
  `FrontierSnapshotResult.NpcPools` for the client to render pool flavor without waiting on an assignment. No NPC
  base-stat catalog is added - a pool shares its band's existing HP/damage/reward multipliers, it does not add new
  ones.
- **Research cancellation now refunds in full:** the BS packet's "cancellation is allowed before Completing, with
  reserved costs restored" rule is now implemented for both individual (`CancelResearch`) and guild
  (`CancelGuildResearch`, a new endpoint) research - the atomic charge at Start is a reservation, not a forfeit, and
  Cancel credits the exact Start cost back on the cancellation receipt (`GoldCredit`/`MaterialsCredit`, not just a
  bare state removal as a prior pass implemented it). `GuildFrontierState` gained its own `ResearchAttempts` counter
  (mirroring the player document's) so a Cancel-then-restart on the same node gets a fresh receipt key rather than
  colliding with the prior attempt's.

## Read DTOs for the client

`GetFrontierState` (existing) now also returns `phase`/`phases` (unlock state per phase), `threatBands` (the four
approved bands), and `tavernCatalog` (the full 1-10 cost/duration track, not just the current level). `GetGuildState`
is a new read-only endpoint (`GuildQueryRequest{ guildId }` → `GuildSnapshotResult`): guild research state,
membership epoch/member count, and this guild's OWN territory contribution/ownership rows joined from the shared
cross-guild board — never another guild's. Together with the existing `nodes`/`spots`/`research`/`cargo`/`minigame`
fields and `GetRankingView`, every state category asked for (phase/node map, base placement and occupied locations,
hotspot state, Tavern level rows, research state, guild territory/contribution, individual/guild rankings, minigame
state, cargo state) has a read DTO.

**Fixed along the way:** `ContributeTerritoryAsync`'s ranking event was landing on the shared territory board's own
outbox, not the contributing guild's document — `ProjectRankingEventsAsync`'s guild-scope path now also reads that
second source (its own cursor), so guild top-three eligibility via territory contribution actually works. Caught by
this pass's own contest-enrollment tests.

## World Map phase model (docs/CC10_BETA_WORLD_MAP_PHASE_MODEL_2026-09-27.md)

Four server-authored phases (`MapPhase`), each gated by CC10's own Tavern level plus a client-reported Campaign
chapter flag (see the flagged gap below); adjacency-only expansion (`ExpandNode`, 0 Gold/0 Materials/0 Stamina -
"no additional map currency" per §7, since the Tavern project that unlocked the phase already paid); permanent
prior-location occupancy (`OwnedNodes` only ever grows - no relocation/abandonment/transfer endpoint exists at all,
proven by `NoRelocationOrTeleportEndpointExists`); deterministic hotspot ids from
`mapCatalogVersion+regionId+serverCycleKey+hotspotOrdinal` (§3); outer-to-central threat bands as read-only catalog
data on `MapNodeRow.EncounterBand`; the Central Realm's three fixed contest districts on a shared `ContestBoardState`
board (genuine cross-guild CAS race, same pattern as territory), eligibility from the live top-3 guild ranking
snapshot, enrollment closing at Frozen, resolution requiring an operator and a Published season.

**Flagged gap, not guessed past:** "Charter Campaign N complete" is a real phase-unlock input this module cannot
independently verify without touching Unity Save/PlayerProfile (frozen, out of scope). It is a client-reported,
monotonic, set-once-per-chapter fact (`ReportCampaignChapterComplete`) - the same shape as the already-shipped
`ReportExpeditionGold` pattern. It gates only which bound NPC rows/hotspots and Central-Realm entry a player can
reach, never currency directly. CR/MS/Platform-SRE should replace it with a true server-verified source.

## Cargo band reconciliation, Tavern active-mission slots, automatic 7-day UTC seasons (continues 253834ab)

- **Cargo band correction — RESOLVED:** the Vein Convoy mission row now targets `titan_vein_depths`, a new Central
  Realm map node adjacent to the existing `titan_vein` (Inner Reach) exploration node, instead of `titan_vein`
  itself. This reconciles the packet's cargo table (`CC10_CARGO_TITAN_VEIN_COURIER_V1`: Central band, 30%
  intercept) with the mission row's own target phase, `AssignMission`'s `ThreatBandFor`/`NpcPoolFor` lookups, and
  `ScoutCargo`'s intercept-rate lookup - all four now agree on Central, none silently stayed on Inner's 20%.
  `titan_vein` itself, its adjacency chain, and every existing phase-unlock/adjacency test are unchanged.
- **Tavern active-mission slots — RESOLVED:** `CC10RowSet.MaxActiveMissionsForLevel(level)` implements the packet's
  exact per-level table (L1-3: 2, L4-7: 3, L8-9: 4, L10: 5), enforced by `Validate()` against all ten levels.
  `TavernDto.ActiveMissionSlots` exposes the caller's current cap, recomputed every command/read in `Housekeep`
  (never stale, never client-set). `AssignMission` counts the player's own Active missions and rejects with the new
  `MISSION_SLOTS_FULL` inside the same atomic CAS commit as every other Assign guard, so it is receipt-safe (a
  rejected command never commits, so retrying its own requestId re-evaluates real state) and race-safe (the first
  valid CAS commit wins; a concurrent loser's stale commit fails with `Conflict` and its retry sees the winner's
  fresh count). With the real 3-mission-type catalog, the cap can only ever bind at the L1-3 tier (2 real types would
  be needed to fill it, but only one type unlocks that early) - the enforcement is nonetheless tested directly via
  synthetic Active-mission seeding on the document, proving the count check itself independent of the separate
  one-active-per-type rule.
- **Automatic 7-day UTC seasons / Monday-UTC reset — RESOLVED:** `CC10Time.WeekStartUtcMs`/`WeekEndUtcMs`/`WeekKey`
  compute the real Monday-00:00-UTC week boundary (the Unix epoch is a Thursday, so every calculation shifts by the
  3-day offset before taking it modulo a week). Territory's `RollWindow` now keys its window to this real week
  (`WindowId` = the Monday date string) instead of an arbitrary 24h slice, and rolls automatically on every
  Contribute/Settle call with no separate reset call required. Rankings gained `EnsureAcceptingSeason`/
  `AutoAdvanceSeasons`: any season still Accepting seven UTC days after it started auto-advances straight to
  Published with no operator call (Frozen is instantaneous - nothing further scores once the week is over), and if
  no season is currently Accepting at all, a fresh Monday-week-keyed season is auto-created and immediately
  Accepting - `ProjectRankingEvents` never returns `SEASON_STATE_INVALID` for "nobody created one yet" any more. An
  operator who already created/accepted a differently-named season (e.g. for a contest cycle) is left completely
  untouched and used as-is; the explicit Create/Accept/Freeze/Publish/Archive endpoints remain as an operator
  override, simply never required. Deterministic tie order (score, then earlier server receipt timestamp via
  `LastScoredUtcMs`, then the immutable pseudonym) was already correct and is unchanged. **Bug found and fixed while
  wiring this in:** `RunAsync`'s transition runs against a private clone that is only ever persisted on a committing
  outcome - `EnsureAcceptingSeason`'s bootstrap/auto-advance mutation was being silently discarded whenever a
  `ProjectRankingEvents` call happened to find zero fresh events (a very common case, e.g. the very first call of a
  new week). Fixed by having `EnsureAcceptingSeason` report whether it changed anything, and forcing a real (empty)
  commit in that case instead of `Outcome.Unchanged`.
- **Explicitly kept untouched, per this dispatch's own scope:** card training/evolution stay Collection/Save-owned;
  card leveling and evolution are not implemented in CC10Frontier and this pass adds nothing there.

## World Map strategic occupancy read data (continues 5183947c; for WH/GUI consumption)

Extends the World Map read contract (`GetFrontierState`'s `nodes`, and the contest enroll/resolve results' own
`ContestDistrictDto`) with server-authoritative occupancy data - no new mutation endpoint, no change to
Discover/Expand's existing contracts.

- **Player base identity, privacy-safe:** `MapNodeDto.OccupantDisplayId` - the CALLING player's own pseudonym
  (`CC10Hashing.PlayerPseudonym`, the same stable id already used everywhere else in this module) when they own that
  node, `null` otherwise. This beta's World Map has **no cross-player occupancy board** - `PlayerFrontierState.OwnedNodes`
  is private per-player state, so the only occupant identity this endpoint can ever expose is the caller's own,
  never another player's raw id, pseudonym, or any other identifying data. `FrontierSnapshotResult.YourDisplayId`
  exposes the same value once, for the client to compare directly against any node's `OccupantDisplayId`.
- **Owner guild identity/color key:** deliberately NOT added to `MapNodeDto` - a player-owned exploration node has no
  guild-affiliation concept in this beta (the player document carries no guild reference at all; membership lives
  only on the guild's own document, keyed by pseudonym, with no reverse index). Guild ownership is a real, shared,
  cross-guild concern only for the three Central Realm contest districts, so `ContestDistrictDto` gained
  `EnrolledGuildColorKey`/`OwnerGuildColorKey` - a deterministic palette-index (`CC10Hashing.GuildColorKey`, 0..11,
  `CC10Hashing.GuildColorPaletteSize`) derived from the already-verified `EnrolledGuildPseudonym`/`OwnerGuildPseudonym`
  on the shared contest board. The server names an INDEX into the client's own fixed color palette, never an RGB/hex
  value and never anything a client could supply - the same guild always resolves to the same index.
- **Occupied/available state:** unchanged existing `Owned`/`Available`/`Expanded` booleans.
- **Node coordinates / stable layout key:** `MapNodeDto.LayoutX`/`LayoutY` - new hand-authored, server-authoritative
  fields on `MapNodeRow`'s catalog data (identical for every player and every read), enforced unique by `Validate()`
  so no two nodes can ever collide onto the same position. WH/GUI must never invent or compute a node's position.
- **Phase visibility / adjacency-discovery visibility:** unchanged existing `PhaseUnlocked`/`Discovered`/`Neighbors`.
- **Central contest ownership:** unchanged `ContestDistrictDto.OwnerGuildPseudonym`/`Status`, now also carrying the
  color key above.
- **Deterministic ordering:** `Nodes` was already returned in the server's own fixed catalog order (`_rows.Nodes`
  iteration order); confirmed explicitly with tests rather than left implicit - stable across repeated reads and
  identical across different players regardless of their own ownership state.
- **Offline/reconnect-safe:** no new read-time branch on connectivity state; an offline-queued mutation is still
  rejected by the existing shared pipeline rule, and an ordinary read immediately after always reflects real,
  unmutated server state - there is no separate "was offline" code path to keep in sync.

Tests: `WorldMapOccupancyTests.cs` (new, 14 tests) - occupant display id is the caller's own pseudonym never their
raw player id, an unowned node has no occupant id, two different players' own reads never reveal each other's
identity, phase/adjacency visibility fields, contest ownership staying on `ContestDistrictDto` rather than
`MapNodeDto`, guild-color-key determinism and cross-guild variation, a real contest enrollment's color key matching
the deterministic derivation, a tampered duplicate layout position failing `Validate()`, the DTO shape making
duplicate occupancy structurally impossible (`OccupantDisplayId` is a single nullable string, never a list), stable
node ordering across repeated reads and across different players, and offline-queued rejection with an unaffected
subsequent real read.

## Attestation operational layer (continues a5e17638/6e93d10d; temporary Platform/SRE ownership)

Testable operations layer around the attestation infrastructure - no live endpoint or key fabricated anywhere.

- **Structured, player-data-free audit events** (`CC10AttestationOps.cs`): `IAttestationAuditLog`/`AttestationAuditEvent`
  record every stage (transcript fetch requested/result, signature verify result, replay requested/result/timeout,
  final verdict) using ONLY technical identifiers - transcript hash reference, a synthetic correlation id
  (`BattleAttemptId`), a verdict string, a structured reason code, timing. Never a player id, pseudonym, deck
  contents, or transcript blob content - checked structurally by tests, not just documented. Shipped default
  (`NoOpAttestationAuditLog`) records nothing; `RecordingAttestationAuditLog` is the in-memory capture buffer tests
  (and a minimal real deployment) can use. `HeadlessReplayBattleAttestationVerifier` gained optional
  `IAttestationAuditLog`/`ICC10Clock` constructor parameters (both default to no-op/no-timing for backward
  compatibility with the existing production wiring).
- **Signing-key rotation with overlap AND expiry** (`CC10Infrastructure.cs`): `CC10SigningKey` gained an optional
  `ExpiresAtUtcMs` - a key still physically present in the ring (the existing overlap mechanism) fails verification
  once its own expiry passes, ending its grace period on a real schedule rather than requiring a synchronous removal
  from the ring the instant rotation happens. `RotatingHmacCC10Signer` takes an optional `ICC10Clock` to enforce this
  (omitting it disables expiry entirely, for existing call sites); signing with an expired "current" key also fails
  closed (a Platform/SRE configuration error, never silently signed anyway). `RemoteConfigCC10SigningKeyProvider`
  reads an optional per-key `cc10.signingKeyExpiresAtUtcMs.<keyId>` Remote Config value.
- **Endpoint configuration validation** (`HeadlessReplayEndpointValidation`): a shared check for both the transcript
  store and headless replay endpoint shapes - missing endpoint object, empty/malformed URL, or non-positive timeout
  are each their own reason code, distinguishing "nobody configured this yet" from "someone configured it wrong."
  `HttpHeadlessReplayClient`/`HttpTranscriptBlobStore` both call it before ever making a request, auditing a
  `ConfigValidationFailed` event and reporting Unavailable/not-found on failure - never a guessed verdict.
- **Deployment-readiness fail-fast check** (`CC10AttestationDeploymentReadiness`): `Check`/`ValidateOrThrow` given a
  transcript-store endpoint, replay endpoint, and signing key ring report/throw on every missing or invalid piece.
  Deliberately NOT called by `CC10FrontierModule`'s own constructors (which must keep working with partial/absent
  config and route to Unverified at runtime, like every other BE seam) - this is an explicit opt-in a deployment's
  own startup/CI script calls once, so a missing secret or endpoint becomes a build/startup failure instead of a
  silent runtime Unverified.

Tests: `AttestationOperationalLayerTests.cs` (new, 18 tests) - active-key sign/verify, previous-key overlap across a
real rotation, an unknown key id failing verification, an expired-but-still-present key failing verification exactly
at its own expiry instant (one ms before it still verifies), signing with an expired current key failing closed,
every endpoint-validation reason code, deployment-readiness reporting/throwing on missing pieces and passing when
everything is real, transcript-store failure and replay timeout both producing Unverified with the matching audit
event, and a full audit-trail scan proving no player id/pseudonym/blob/deck field ever appears (both by value and
structurally, via reflection over `AttestationAuditEvent`'s own property names).

## Vein Relay minigame (docs/CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md, continues a5e17638)

The prior beta minigame stub (client-submitted score + structural proof-hash check) is now a real, fully
server-authoritative minigame: **Vein Relay**. The player selects Front/Middle/Back for each of 12 server-derived
pulses; the server never trusts a client score.

- **State machine:** `Available` (Created, no cost) → `Active` (Started - the 30s window begins here, not at
  Create; a second Start call replays the original receipt) → verified via one `SubmitMinigameResult` call carrying
  the full 12-action stream → `Verified`/`Failed`/`Expired`, then the separate `ClaimMinigameResult` → `Claimed`.
  `Abandoned` is available from `Available` or `Active`. A `CreateMinigameSession` call while a session is already
  live returns the EXISTING session rather than erroring or creating a second one.
- **Deterministic target sequence:** `CC10FrontierService.TargetLaneFor(seed, rulesetVersion, sessionId, round)` -
  `HMAC-SHA256(seed, rulesetVersion+sessionId+round)`, first 8 bytes as a big-endian uint64, mod 3 (0=Front/1=Middle/
  2=Back). Pure function, never stored - recomputed at verification time, same pattern as `NpcPoolFor`. Fully
  specified so a real Battle-side UI can derive the identical sequence to render live pulses.
  `CC10FrontierService.CanonicalTranscriptHash` is the matching canonical serialization the server recomputes from
  the accepted stream and compares to the client's own claimed hash - a mismatch is a changed/tampered stream
  (`MINIGAME_INVALID_STREAM`, `Failed`).
- **Score:** `correctSelections × 100` (0-1200), computed server-side by replaying the 12 accepted actions against
  the target sequence; no client score is ever accepted (the old `Score`/`ProofHash` fields are gone from the wire
  contract - `MinigameSubmitRequest` now carries `Actions`/`TranscriptHash` only). Exactly 12 actions in strict round
  order 0-11 required; missing/duplicate/out-of-order/extra/invalid-lane all fail as `MINIGAME_INVALID_STREAM`.
  9-12 correct is `Verified`; 0-8 is `Failed`.
- **Timing:** 30-second deadline from Start (`MinigameSessionTtlMs = 30_000`, enforced by `Validate()`), 10-minute
  cooldown after Failed/Expired/Abandoned before a new session (unchanged `MinigameCooldownMs`), both real server UTC
  - clock rollback is rejected by the shared pipeline, clock advance genuinely crosses the deadline/clears the
  cooldown rather than shortening it artificially.
- **Replay/idempotency/anti-replay:** a duplicate `requestId` replays the original receipt (shared pipeline,
  unchanged); a resubmission of an already-verified/claimed session with an IDENTICAL stream/hash is a harmless
  `AlreadyCommitted` replay; a DIFFERENT stream/hash for that same session is `Conflict` - never a second result.
- **Ranking:** new `RankingScope.Minigame` - kept deliberately separate from `RankingScope.Individual`'s purely
  additive per-claim points, because Vein Relay's own rule ("if a later verified score is higher, it atomically
  replaces the player's prior minigame score") is max-replace, not addition; blending the two would have corrupted
  Individual's semantics. `SeasonEntryState.Minigame` is a new, separate score dictionary;
  `ProjectRankingEventsAsync`/`GetRankingViewAsync` both branch on scope. Failed/Expired/Abandoned sessions emit no
  event at all.
- **Zero economy, always:** every receipt (create/start/submit/fail/expire/abandon/claim) is 0 Gold/0 Materials/0
  Stamina; no permanent-progression delta on any outcome.
- **Offline/reconnect:** inherited unchanged from the shared pipeline - an `OfflineQueued` command is rejected
  unless it replays an already-committed requestId; a session whose deadline passed while disconnected is found
  genuinely `Expired` on the first reconnected read/command, with no special-casing for having been offline.
- **Reduced Motion:** the server has no such concept anywhere in its wire contract or rules - verification, timing,
  seed, and score are identical regardless of what the client renders, by construction (asserted structurally in
  tests, not just by convention).

**Aligned to two external references this pass (read via `git show`, never merged into this branch)** after the
initial implementation shipped with an internally-consistent but non-matching algorithm on each:
- `TargetLaneFor` now reduces the FULL 32-byte HMAC digest mod 3 via Horner's method (`mod = (mod*256+b) % 3` per
  byte), matching the MS oracle (`b807aecb`, `Cc10VeinRelayMinigameValidationTests.cs`) byte-for-byte - the prior
  version truncated to the first 8 bytes, which disagrees with the oracle for most seeds.
- `CanonicalTranscriptHash` now matches the real shipped GUI client (`52fe785e`, `Cc10VeinRelaySession.ComputeTranscriptHash`)
  byte-for-byte: `"sessionId|seed"` then `"|roundIndex:LaneName:clientTick"` per action, hex SHA-256 - deliberately
  omitting `rulesetVersion` even though the packet's own §5 prose lists it, because the shipped client's real hash
  never includes it and `rulesetVersion` is independently server-bound per session anyway (never a client-supplied
  value the hash needs to protect). `MinigameSubmitRequest` also tolerates (and ignores) the real client's legacy
  `score`/`proofHash` fields without failing deserialization.
- **Deck snapshot hash binding** (`docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md`, checked against CR
  `48586a92`): confirmed BE's existing `CheckAttestationAsync` binding was ALREADY correct (mission assignment binds
  `DeckSnapshotHash` as an opaque string; any later attestation with a different value - reordered deck, a shuffled
  draw-pile order, a post-battle hand, or a stale ruleset - is already rejected as `ATTESTATION_INVALID`) - no
  production change was needed here, only explicit tests locking in the named scenarios with the real
  `AttestationHashing.DeckSnapshotHash` algorithm instead of arbitrary opaque hashes.

Tests: `VeinRelayMinigameTests.cs` (30 tests) covers the packet's full §7 required-evidence list: seed
determinism across two identical replays, score calculation across the 0-12 range, success at 9/failure at 8,
missing/duplicate/out-of-order/extra/invalid-lane/late/tampered streams, the full state machine including
Abandon/pre-verification-claim rejection, 30s timeout + 10-minute cooldown + restart/reconnect + clock rollback/
advance, duplicate-operation/duplicate-session/conflicting-transcript handling, two genuine two-client CAS races
(Submit and Claim), one-ranking-event-per-season with higher-score replacement (and lower-score non-downgrade),
zero-economy on every outcome, offline-queued rejection, and Reduced-Motion structural independence.

## Deployment

Publish profile at `Properties/PublishProfiles/CloudCode.pubxml` (same as every other module). **Not deployed** —
this PR is server-authoritative foundation code and tests only, per the dispatch's own scope.

## Tests

`CC10Frontier.ServerTests` (dotnet test): 296/296 passing (282 prior + 14 new in `WorldMapOccupancyTests.cs` - see
the World Map occupancy section above; 264 before that + 18 in `AttestationOperationalLayerTests.cs` - see the attestation operational layer section above; 226 prior to that, with
the old score/proof-hash minigame tests
removed and replaced by the new dedicated `VeinRelayMinigameTests.cs` (30 tests) and
`VeinRelayOracleAndDeckHashTests.cs` (13 tests: MS-oracle byte-for-byte cross-check across three seed/ruleset/session
combinations, GUI-client transcript-hash byte-for-byte cross-check, legacy-field JSON tolerance, and the six named
deck-snapshot-hash scenarios), plus small updates elsewhere for the new Available/Active session flow). Prior
coverage summary retained below; `HeadlessReplayAttestationTests.cs`
rewritten - now 15 tests - to exercise the real authenticated-fetch + signing + ported-core pipeline: valid
victory/loss via a genuinely fetched-and-signed transcript, transcript-not-found, invalid signature, replay
mismatch, replay unavailable/timeout/throwing, duplicate-request replay with no re-fetch/re-replay, fresh-requestId
retry after Unverified, emergency-disable rejecting a genuinely-valid attestation before it ever reaches the
transcript store, stale authority-generation gating before any verification runs, and the two `NotConfigured*`
fail-closed defaults), in-memory fault-injectable fakes (`TestHarness.cs`), no network/Unity dependency. Coverage:
state transitions per system, duplicate claims, two-client CAS races (including a genuine cross-guild territory race
over the shared board and a Tavern-slot race), atomic rollback under an injected storage failure, UTC-day cap
boundaries (exact fill, over-cap rejection with no partial settlement), reconnect/offline rejection (including
replay of an offline-queued command's own prior success), clock rollback/advance abuse, anti-cheat (unbound/tampered
attestation strikes, three-strike lockout, reused battle-attempt-id rejection, and now genuine ported-core-backed
verification with an authenticated transcript store and signing boundary), and emergency disable (per-system and
all-disabled). Sibling modules unaffected: Telemetry 50/50, GuildExpedition 51/51, PermitWeekKey 37/37.
