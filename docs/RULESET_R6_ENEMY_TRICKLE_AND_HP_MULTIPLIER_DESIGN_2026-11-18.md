# Ruleset r6 batch: enemy trickle + global Health multiplier (design and test impact, no code)

Author: CR. Status: DESIGN ONLY, for CC14 / VS / BS. Nothing here is implemented. Written so implementation can start the moment VS validates.
Ruleset: today r5 (`BattleAttestationRuleset.Revision = 5`). This batch is **r6**: it changes combat content (a new resolver step, derived card Health), so it needs the bump in the same commit and a lock regeneration by CU.

## 0. Decisions I need before coding (open points, with my recommendation)

| # | Question | Recommendation |
|---|---|---|
| D1 | Does the adaptive dry run play the arrivals? (A: yes, the schedule is part of the snapshot; B: no, the dry run ignores them) | **B for the first cut** (matches "adaptive-HP snapshot unchanged by arrivals" literally: HP computed exactly as today, the trickle adds pressure on top). A is more accurate but changes the snapshot, the probe maths and every adaptive test. VS should say which one its validation ran. |
| D2 | Do arrivals get the lane bonuses (Front +1 Attack, Middle +1 Health)? | Yes (same as any deployed unit; it is what `TryPlayCard` does). |
| D3 | Class on-play hooks (Strategist / Perfect draw) and formation synergy for an arrival? | **No** hooks, **no** synergy recompute (an arrival is authored, not played from a hand; hooks would draw from the enemy deck and break determinism of the draw pile). |
| D4 | Does the Middle-lane +1 Health, the synergy HealthBonus and the Evolution +1 stay flat after the multiplier? | Evolution +1 is applied on the BASE (1-12 scale) then multiplied. Lane +1 and synergy bonus: **flat** (they stay small relative to a 2.5x body: that is part of what BS tunes), unless VS says to scale them. |
| D5 | Spell magnitudes (damage, heal, shield) and card skill scalars (Hex Spark 1..3 etc.) | **Unchanged in r6**; the lethality batch tunes them. They become relatively weaker against 2.5x Health: flag it to VS. |

## 1. Enemy trickle: the resolver state machine

**Data (new, `Config/enemy_trickle.json`, hard-coded empty fallback = no trickle = today):** `stageId -> { waves: [ { clash: int, arrivals: [ { cardId, lanePreference: [Front|Middle|Back ...] } ] } ] }`. Validation (pure, tested): clashes strictly increasing and within `1..cap-1`; a NON-boss stage has at most ONE wave; a boss (`CampaignStageData.isBoss`: 1-12, 2-21, 3-30) at most TWO; every `cardId` exists in the card database; at most 3 arrivals per wave.

**State (per match, in `BattleController`, reset in `StartMatch`, not saved):**
`TrickleState { int NextWave; List<PendingArrival> Deferred; }` and `PendingArrival { Card card; Lane[] preference; int dueClash; int deferredSince }`.

**Step (a pure static method, `EnemyTrickle.Step(schedule, state, tick, enemyLanes) -> List<Arrival>`), called from `AdvanceCombatTick` at the clash boundary:** after `TickCount++`, after cooldown ticks and the mirrored AI cast, and BEFORE `ResolveTurnAndAdvance` (so an arrival fights in the clash it arrives for).
1. If `NextWave` is a wave with `clash == tick`: every arrival of it becomes a PendingArrival (in authored order), `NextWave++`.
2. Walk the pending list in order (deferred ones first, then new ones). For each: pick the lane = the first lane in its `lanePreference` (default order Front, Middle, Back) where `LaneState.HasRoomFor(card)` (the free-slot rule: `SlotWeight <= FreeSlots`). If one is found, the unit arrives there; if none, the arrival is **deferred** to the next clash. After `MaxDeferClashes` (data, default 3) a deferred arrival is dropped (and logged), so a board that never frees a slot cannot stall the machine.
3. An arrival is a new `BattleController.ArriveEnemyUnit(card, lane)` (NOT `TryPlayCard`: no Resource check, **no Resource cost**, no hand): it builds a `BattleCardInstance` with the lane bonuses (D2), no hooks (D3), then raises `OnEnemyArrival` for the presentation.
- **Determinism:** no RNG, no clock; the result depends only on (schedule, tick, lane occupancy). The same match replays identically.
- **Invariants (tested):** an arrival never lands in a full lane; the enemy never has more than 3 slots per lane; the number of arrivals per match is at most the schedule's total; a flag-off or schedule-less stage runs exactly as today (the step returns an empty list).
- **Adaptive-HP snapshot:** taken before combat, unchanged. Under D1 = B the dry run does not apply the schedule (its controller has no schedule set), so `Compute` returns exactly today's HP; the live match sets the schedule after `ApplyAdaptiveEnemyHp`. Under D1 = A the snapshot gains `TrickleStageId` and the dry run installs the same schedule; every adaptive test and the VS maths then re-run.
- **Replay / attestation:** arrivals are derived, so no new action kind. The transcript needs ONE optional field (`TrickleStageId`, written only when a schedule is active, like the skill-level fields) so a replay installs the same schedule; flag-off transcripts stay byte-identical. Runtime and the pure CloudCode mirror both change (two serializers, two transcript types, two canonical texts).

## 2. One global Health multiplier

- **Source of truth:** `Card.Health` today is a stored `{ get; private set; }` set in `ComputeStats` (authored value clamped to the rarity range `hpMin..hpMax`). New: keep the authored value as `BaseHealth`; `Card.Health` returns the derived value. **Derived Health = roundHalfUp(BaseHealth x M) = floor(BaseHealth x M + 0.5)**, M from `Config/battle_tuning.json` (`healthMultiplier`, 2.5 the BS candidate, 2 to 3 pending VS), default 1.0 behind a release flag (flag off = M 1 = every number as today).
- **Evolution** (`EvolutionStatBonus`): the +1 to the weaker axis and the `StatMax = 12` cap work on BASE stats; the card copy (`WithStatBonus`) adds to the base, then the multiplier applies. Must NOT read the derived Health for the weaker-axis test.
- **One choke point, five readers:** collection tile (`CollectionPresenter*`, `CardTileCompositionV1`), formation preview (`DeckBuilderPresenter*`, `DeckFormationLogic`, `DeckInfoStats`), battle (`BattleCardInstance` ctor: `MaxHealth = definition.Health + laneHealthBonus`), card detail (`CardFaceKitV2`), plus pack-open / bazaar / evolution popup / tactical puzzles. All already read `Card.Health`, so only the getter changes; the digits must still fit the stat plate (a 12 becomes 30: check the plate width and font fit, a frame is needed).
- **Not multiplied:** Avatar HP (own table), spell magnitudes (D5), skill scalars (D5).
- **Rounding facts to test:** M = 2.5 gives x.5 for odd base values (1 -> 3, 3 -> 8, 5 -> 13, 7 -> 18): round half UP, never banker's rounding (`Mathf.RoundToInt` is banker's: do not use it).

## 3. Everything that would change

**Data files**
- `Config/stage_enemy_hp_scale.json` (per-stage retune of the Avatar HP): re-measure; likely mostly neutral once adaptive HP is on, but flag-off campaign uses it.
- `Config/stage_target_ticks.json` (+ the hard-coded fallback in `AdaptiveEnemyHp.HardCodedTarget`): targets move if the fights get longer or shorter (VS decides).
- New: `Config/enemy_trickle.json`, `Config/battle_tuning.json`, `Resources/Config/release_flags.json` (two new flags).
- `Resources/Data/card_data.json`: unchanged (authored base values stay), but its hpMin/hpMax validation applies to BASE.
- `Resources/Data/BattleRuleset/battle_ruleset_lock.json`: regenerate (CU) after the r6 bump.

**Code and constants**
- `Battle/BattleController.cs` (trickle state, `ArriveEnemyUnit`, `AdvanceCombatTick` step, `StartMatch` reset), new `Battle/EnemyTrickle.cs` (pure), `Cards/Card.cs` (`BaseHealth`, derived `Health`, `WithStatBonus`), `Cards/EvolutionStatBonus.cs` (base-stat logic), `Battle/BattleCardInstance.cs` (reads derived), `Battle/LaneBattleResolver.cs` (no change expected: it reads instance Health).
- `Battle/AdaptiveEnemyHp.cs`: probe / calibration inherit the multiplier through `Card.Health`; constants to re-validate: `ProbeEnemyHp` 100000, `ProbeClashes` 8, `CeilMultiplier` 30, floor = tier HP, fallback scale 3.0 / 5.0, `StrikeCapPerSide`, factor clamp 0.5..2.0.
- `AI/AIOpponentScaling.cs` (tier HP ratios 0.85..1.5 of the player's Avatar HP), `Save`-side Avatar HP tables (`PlayerEmpireData`): unchanged but re-checked against longer or shorter fights.
- Constants that interact: `LaneBattleResolver` siege fraction 0.06, `AvatarDamageMultiplier` 4, `BattleRules` caps (classic 12 / adaptive 28, overtime 7 / 18, late 10 / 24), `ReinforcementTicks {4, 8}`, `MiddleLaneHealthBonus` 1, `FormationSynergy` bonuses, `SpellEffect` magnitudes in the `AvatarSpell` catalog, `Config/card_skills.json` scalars.
- `Battle/Attestation/BattleReplayTranscript.cs`, `...Serializer.cs`, `BattleTranscriptRecorder.cs`, `BattleReplayRunner.cs` and the CloudCode mirror (`Core/AttestationCoreTypes.cs`, `Core/PureReplayTranscriptSerializer.cs`); `BattleRulesetIdentity.cs` (`Revision = 6`, `CombatCodePaths` += `EnemyTrickle.cs`, `Config/enemy_trickle.json`, `Config/battle_tuning.json`; `CardContent` hashes derived Health, so the fingerprint moves with M).
- Backend: the BE `RulesetVersion` row must become `MOS-1.1/battle-replay-0.7.1/r6` in the same release.
- UI: stat plates (`CardFaceKitV2`, `CardTileCompositionV1`, `DeckInfoStats`) for 2-digit Health; battle presentation hook for `OnEnemyArrival` (FR).

**Tests that change or need new cases** (36 test files read Health; these are the ones that assert numbers or lengths)
- Simulation / balance (re-baseline, run only through CU): `BalanceSimulationTests`, `MirroredAiSimulationMatrixTests`, `Chapter1CombatBalanceAuditTests`, `CampaignAfMirroredAiSpellSmokeTests`, `CampaignAfMirroredAiSpellWinnabilityTests`, `StageWinRateMeasurementTests`, `CombinedSixMonthEconomySimulationTests`, `EvolutionAnalysisSimulationTests`.
- Adaptive: `AdaptiveEnemyHpTests`, `AdaptiveStageWinTests` (97 percent), `AdaptiveReplayPinTests`, `BuildingEffectsTests` is unaffected.
- Tutorial (fixed enemy hand and fixed Health): `FirstSessionTutorialTests`, `GuidedTutorialTests`, `HomePageTutorialRewardGuardTests`, the Tutorial result-overlay tests: the scripted encounter must stay winnable and teachable; decide whether the tutorial is exempt from M (recommended: M applies, the authored tutorial cards are re-tuned, or the tutorial runs M = 1 by a flag in its own start path).
- Battle logic / cards: `BattleLogicTests`, `EvolutionStatBonusTests`, `CardSkillCatalogTests` (fixture Health), `CardSkillReplayTests`, `BattleCr24Tests` and the other tests that hard-code unit Health.
- Replay / attestation: `BattleAttestationTests`, `BattleAttestationCoreTests`, `EvolutionReplayAgreementTests`, `EvolutionPureMirrorTests`, `BattleRulesetGuardTests` (new fingerprint paths, r6, lock), plus NEW round-trip tests for the trickle field.
- Card display: tests that assert stat-plate text or layout (`CardFaceKit*`, `CardTile*`, collection and deck-builder layout tests): 2-digit Health.

## 4. What is testable as a pure method (project rule 6: real logic in plain methods)

- `EnemyTrickle.Validate(schedule, isBoss, cardExists)` and `EnemyTrickle.Step(schedule, state, tick, lanes)` (lane choice, free-slot rule, deferral and drop, determinism: same inputs same output; no RNG): **pure**, EditMode relationship tests (no arrival into a full lane; deferred arrival lands when a slot frees; non-boss at most one wave; bosses at most two; empty schedule returns empty).
- `HealthMultiplier.Apply(base, M)` (round half up, M = 1 identity, monotone in base and in M, 2.5 table 1..12) and `Card.Health` / `WithStatBonus` / `EvolutionStatBonus` base-stat logic: **pure**.
- Transcript canonical text, wire blob (runtime and pure mirror): **pure**, byte-identical flag-off test.
- `BattleController.ArriveEnemyUnit` (no Resource change, lane bonus applied, no hook): testable in EditMode by driving the controller (the pattern of `AdvanceCombatTick`).
- **Not pure / needs a frame or a run:** the arrival presentation, the stat-plate fit for 2-digit Health, the balance outcomes (win rate, length, the 97 percent gate, stalls): CU simulation runs only.
