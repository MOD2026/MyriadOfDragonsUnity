# Ruleset r6: test-first skeleton (signatures and test names only, no code)

Author: CR. Companion of `RULESET_R6_ENEMY_TRICKLE_AND_HP_MULTIPLIER_DESIGN_2026-11-18.md`. Status: SKELETON ONLY. Implementation does not start until VS and BS lock the numbers (global M, trickle schedule, enemy boards, skill totals).
Decisions in force (CC14, P1932): D1 = A (the adaptive dry run plays the arrivals; the schedule is part of the snapshot), D2 lane bonuses yes, D3 no hooks and no synergy recompute, D4 Evolution +1 on the BASE then multiply (lane and synergy flat), D5 spells and skills re-sized by BS, tutorial: M applies and its authored cards are re-tuned.
Rule: real logic in plain static methods (EditMode-testable); MonoBehaviours only supply timing. Order of work: write the tests below RED, then the methods, then the wiring.

## A. Enemy trickle (namespace `MyriadOfDragons.Battle`, new file `EnemyTrickle.cs`)

**Types (plain data)**
- `TrickleArrivalDef { string CardId; Lane[] LanePreference; }`
- `TrickleWaveDef { int Clash; TrickleArrivalDef[] Arrivals; }`
- `TrickleSchedule { string StageId; TrickleWaveDef[] Waves; }`
- `PendingArrival { Card Card; Lane[] Preference; int DueClash; }`
- `TrickleState { int NextWave; List<PendingArrival> Deferred; int Applied; int Dropped; }`
- `TrickleArrival { Card Card; Lane Lane; }` (one step's output)

**Pure methods (`public static class EnemyTrickle`)**
- `TrickleSchedule Parse(string json)`: null, empty or malformed text gives an empty schedule, never throws.
- `TrickleSchedule ForStage(string stageId)`: loads `Config/enemy_trickle.json` once; a missing file or an unlisted stage gives an empty schedule (= today).
- `IReadOnlyList<string> Validate(TrickleSchedule s, bool isBoss, int hardCap, Func<string, bool> cardExists)`: the list of problems, empty = valid.
- `TrickleState NewState()`.
- `IReadOnlyList<TrickleArrival> Step(TrickleSchedule s, TrickleState st, int tick, Func<string, Card> resolveCard, Func<Lane, Card, bool> hasRoom, int maxDeferClashes)`: one clash boundary; mutates only `st`.
- `int TotalArrivals(TrickleSchedule s)`.
- constants: `MaxArrivalsPerWave = 3`, `DefaultMaxDeferClashes = 3`, `MaxWavesNonBoss = 1`, `MaxWavesBoss = 2`.

**Controller surface (thin, testable by driving the controller like `AdvanceCombatTick`)**
- `BattleController.SetTrickleSchedule(TrickleSchedule s)` (reset in `StartMatch`), `TrickleSchedule`, `TrickleApplied`, `TrickleDropped`.
- `BattleCardInstance ArriveEnemyUnit(Card card, Lane lane)`: no Resource check or cost, lane bonuses, no class hook, no synergy recompute; raises `event Action<BattleCardInstance, Lane> OnEnemyArrival`.
- `AdvanceCombatTick`: after `TickCount++`, cooldowns and the mirrored AI cast, BEFORE `ResolveTurnAndAdvance`, calls `EnemyTrickle.Step` and `ArriveEnemyUnit` for each result.

**Adaptive (D1 = A) and replay surface**
- `AdaptiveEnemyHp.Snapshot.TrickleStageId` (readonly, captured from `live.TrickleSchedule.StageId`); `Capture` fills it; the dry run `Run` installs `EnemyTrickle.ForStage(s.TrickleStageId)` on its temporary controller (live and dry run play the same arrivals).
- `BattleReplayTranscript.TrickleStageId` (optional, written only when a schedule is active) in the canonical text, the wire blob and the pure CloudCode mirror (`PureReplayTranscript` + its serializer); `BattleReplayRunner` installs the schedule; `BattleTranscriptRecorder` records it.

**Test names (`EnemyTrickleTests`, pure)**
- `Parse_MissingOrMalformedJson_IsAnEmptySchedule`
- `ForStage_UnlistedStageOrMissingFile_IsEmpty`
- `Validate_NonBossStage_AtMostOneWave`
- `Validate_Boss_AtMostTwoWaves`
- `Validate_ClashesStrictlyIncreasing_AndInsideTheCap`
- `Validate_MoreThanThreeArrivalsInAWave_IsReported`
- `Validate_UnknownCardId_IsReported`
- `Step_EmptySchedule_ReturnsNothing_AndLeavesTheStateAlone`
- `Step_WaveDueAtItsClash_ArrivesInAuthoredOrder`
- `Step_WaveBeforeOrAfterItsClash_ArrivesNothing`
- `Step_TakesTheFirstPreferredLaneWithRoom`
- `Step_WithoutAPreference_UsesFrontMiddleBackOrder`
- `Step_NeverPlacesIntoAFullLane`
- `Step_ATwoSlotCardNeedsTwoFreeSlots`
- `Step_NoRoomAnywhere_DefersToTheNextClash`
- `Step_DeferredArrival_LandsAsSoonAsASlotFrees_BeforeNewOnes`
- `Step_DeferredPastTheLimit_IsDroppedAndCounted`
- `Step_IsDeterministic_SameInputsGiveTheSameOutput_OverManyRuns`
- `Step_TotalArrivalsNeverExceedTheSchedule`
- `Step_SecondWaveIsOnlyPossibleWhenTheScheduleHasTwoWaves`

**Test names (`BattleTrickleControllerTests`, drives a controller)**
- `ArriveEnemyUnit_CostsNoResource`
- `ArriveEnemyUnit_AppliesTheLaneBonuses`
- `ArriveEnemyUnit_RunsNoClassHook_AndDoesNotRecomputeSynergy`
- `ArriveEnemyUnit_RaisesOnEnemyArrival`
- `AdvanceCombatTick_AnArrivalFightsInTheClashItArrivesFor`
- `AdvanceCombatTick_WithoutASchedule_IsIdenticalToToday` (same ledger as a controller with no schedule set)
- `StartMatch_ResetsTheTrickleState`
- `ABoardThatNeverFreesASlot_DoesNotStallTheMatch`

**Test names (adaptive, D1 = A)**
- `Snapshot_CarriesTheTrickleStageId`
- `DryRun_PlaysTheSameArrivalsAsTheLiveMatch` (same arrival ticks and lanes)
- `Compute_WithASchedule_IsDeterministic`
- `Snapshot_IsNotChangedByTheArrivalsOfTheLiveMatch` (frozen at lock-in)
- `Compute_WithASchedule_StaysInsideTheTierBand`
- the existing `AdaptiveEnemyHpTests`, `AdaptiveReplayPinTests`, `AdaptiveStageWinTests` re-run unchanged (flag-off, no schedule = today)

**Test names (replay and attestation)**
- `Transcript_WithoutASchedule_IsByteIdenticalToToday` (canonical text, wire blob)
- `Transcript_WithASchedule_RoundTripsRuntimeAndPure_AndTheHashMatches`
- `Replay_WithASchedule_ReproducesTheRecordedMatch`
- `Replay_RefusesAScheduleMismatch` (recorded schedule id vs the configured one)
- `Ruleset_IsR6_AndTheFingerprintCoversEnemyTrickleFiles` (`BattleRulesetGuardTests` additions)

**Test names (data)**
- `EnemyTrickleJson_EveryStage_IsValid_ForItsBossFlag_AndItsCardsExist` (reads `Config/enemy_trickle.json` and the stage list)

## B. Health choke point (namespace `MyriadOfDragons.Cards`, new file `HealthMultiplier.cs`; `Card.cs`)

**Pure methods (`public static class HealthMultiplier`)**
- `int Apply(int baseHealth, float multiplier)`: `floor(baseHealth * multiplier + 0.5)`, never below 1 for a positive base, 0 or less stays 0, no banker's rounding.
- `float Multiplier { get; }`: 1.0 with the flag off; with it on, `healthMultiplier` from `Config/battle_tuning.json` (fallback 1.0), clamped to a sane range (0.5 to 10).
- `int Apply(int baseHealth)`: the same with the configured multiplier.
- `SetForTests(float? m)` and `ResetForTests()`.

**`Card` changes**
- `int BaseHealth { get; private set; }` (the authored value, the rarity hpMin..hpMax validation applies to it); `int Health => HealthMultiplier.Apply(BaseHealth)`.
- `Card.WithStatBonus(attackBonus, healthBonus)` adds to `BaseHealth`.
- `EvolutionStatBonus.BonusFor(baseAttack, baseHealth, step)` is called with BASE values; `Adjusted(card, step)` and `Apply(card, step)` read `BaseHealth` (the weaker-axis test and the `StatMax = 12` cap work on the base).
- `BattleCardInstance`: `MaxHealth = definition.Health + laneHealthBonus` (derived plus the flat lane bonus); no other change. Avatar HP is not touched.

**Test names (`HealthMultiplierTests`, pure)**
- `Apply_MultiplierOne_IsTheIdentity_ForEveryBaseFrom1To12`
- `Apply_AtTwoPointFive_RoundsHalfUp` (1 to 3, 2 to 5, 3 to 8, 4 to 10, 5 to 13, 6 to 15, 7 to 18, 8 to 20, 9 to 23, 10 to 25, 11 to 28, 12 to 30)
- `Apply_IsMonotoneInTheBase_AndInTheMultiplier`
- `Apply_NeverBelowOne_ForAPositiveBase`
- `Apply_DoesNotUseBankersRounding` (the odd bases at 2.5 all round UP)
- `Multiplier_FlagOff_IsOne`
- `Multiplier_FlagOn_ReadsTheConfig_AndFallsBackToOneWhenTheFileIsMissing`
- `Multiplier_IsClampedToTheSaneRange`

**Test names (`CardHealthTests`)**
- `BaseHealth_IsTheAuthoredValue_ForEveryCardInTheDatabase`
- `Health_IsDerivedFromTheBase_ForEveryCard`
- `WithStatBonus_AddsToTheBase_ThenTheMultiplierApplies`
- `EvolutionStatBonus_WeakerAxisTest_UsesTheBase_NotTheDerivedHealth`
- `EvolutionStatBonus_StatMaxCap_AppliesToTheBase`
- `BattleCardInstance_MaxHealth_IsTheDerivedHealthPlusTheFlatLaneBonus`
- `FormationSynergyHealthBonus_StaysFlat`
- `AvatarHealth_IsNotMultiplied`
- `SpellAndSkillMagnitudes_AreNotMultiplied_ByTheHealthMultiplier` (until BS re-sizes them)
- `CardContentFingerprint_MovesWithTheMultiplier` (`BattleRulesetIdentity.CardContent` hashes the derived Health)
- `AllReaders_ShowTheSameDerivedHealth` (the pure view-model builders behind the collection tile, formation preview, card detail and battle plate agree)
- `TheTutorialEncounter_StaysWinnable_WithTheMultiplierAndTheRetunedCards` (simulation: a CU run, not pure)

## C. What stays a CU run and what needs a frame (not pure)
- Balance outcomes: the 97 percent gate, win and length distributions, stalls (`BalanceSimulationTests`, `MirroredAiSimulationMatrixTests`, `Chapter1CombatBalanceAuditTests`, `StageWinRateMeasurementTests`, `AdaptiveStageWinTests`).
- Presentation: the arrival effect (`OnEnemyArrival`, FR), 2-digit Health on the stat plates.

## D. Implementation order once numbers are locked
1. `HealthMultiplier` + `Card` tests (RED), then the code; `EvolutionStatBonus` on the base.
2. `EnemyTrickle` pure tests (RED), then the methods.
3. Controller surface and the `AdvanceCombatTick` hook; controller tests.
4. Snapshot and dry run (D1 = A); transcript, recorder, runner, pure mirror; replay tests.
5. Data: `Config/enemy_trickle.json`, `Config/battle_tuning.json`, flags; bump `Revision = 6`; `CombatCodePaths` additions; CU regenerates the lock; BE row to r6.

## F. RETARGET rule in LaneBattleResolver (feasibility, read-only; CR answer to P1940 / P1981)

Rule evaluated: an attacker whose lane has no living enemy unit first hits the NEAREST living enemy unit in another lane (Front, Middle, Back order); only the damage left after that reaches the Avatar. Variants: R100 (all leftover after the retarget goes to the Avatar) and R50 (half of the leftover goes to the Avatar).

**Where the free siege is today (`LaneBattleResolver.cs`)**
- Lane attack: `ResolveLaneClash` lines 60-61 sum `AliveCards.Sum(c => c.Attack)` per lane; lines 69-70 add the 25 percent elemental bonus to the LANE total.
- Lane damage and overflow: lines 79-80 call `ApplyDamageToLane` (207-230), which spends damage on taunts first, then the rest in slot order; it returns the leftover ONLY when the lane has no living card after the damage (lines 228-229). An empty lane (never filled, or already cleared) therefore returns the whole attack of the opposing lane.
- Prune: lines 142-143 remove dead cards (by the time `ResolveTurn` sees the result a cleared lane is empty).
- Avatar: `ResolveTurn` lines 509-516 add each lane's `OverflowToA/B`, line 517 takes `AvatarDamageMultiplierForTick` (4, 6 in overtime, 8 late), lines 524-529 add siege and subtract from the Avatar.
- Siege: `SiegeDamageFor` lines 477-493 (needs `!side.HasLivingCards`).

**Where it would go.** Not inside `ResolveLaneClash` (it sees two lanes only; the target is in ANOTHER lane). In `ResolveTurn`, after the lane loop (line 516) and before the multiplier (line 517): a pure static that applies each lane's leftover to the nearest living defender (first lane in Front, Middle, Back order other than the attacking lane that has a living card; inside the lane taunts first, then slot order, i.e. the logic of `ApplyDamageToLane` factored into a shared `SpendDamage`) and returns what is still left.

**Interaction with the lane Attack sum (lines 60-61).** None: the sum and the elemental bonus are unchanged. The retarget acts only on the number `ApplyDamageToLane` already returns, so a lane's whole Attack is still one lump. Consequence: the retarget is lane-granular (the lump goes to ONE unit first), not unit-granular; a unit-granular rule would need the sum split per unit and is a bigger change (not recommended).

**Overflow multiplier (line 517).** The leftover spent on a unit is card scale (no multiplier). Only what reaches the Avatar takes the x4 / x6 / x8. R100: `(leftover - spent) * multiplier`. R50: `ceil((leftover - spent) / 2) * multiplier` (round half up, stated in a test). Overtime keeps its meaning. `LaneClashResult.OverflowToA/B` would keep meaning "leftover that left the lane"; new fields `RetargetedToA/B` (damage spent on units) let `CombatFeedFormatter`, `CombatResolutionEventMapper`, `BattleMotionPlan` and `BattleController` (all read `OverflowTo*`) say "hit the Middle lane instead of the Avatar". Additive only; nothing changes for them while the rule is off.

**Simultaneity and order.** Both sides' lane damage is applied and pruned before the retarget runs, so it reads the post-clash board. Lane order Front, Middle, Back inside one side is deterministic (a Front leftover that kills the nearest unit changes the target of the Middle leftover, by design). Side A's leftovers land on side B's board and the reverse, so neither side's retarget changes the other's target list: no first-mover advantage (same rule as `TriggerOrderFairnessTests`). A unit killed by the retarget still counted its Attack this clash (the sums were taken earlier).

**Empty board and siege.** If the defender has no living card anywhere there is no target, so the full leftover reaches the Avatar exactly as today and `SiegeDamageFor` is unchanged (it keys on `HasLivingCards`). The retarget changes only boards with a unit in some other lane: it removes the "one survivor in an empty lane wins" pattern but leaves the dead-position stalemate breaker alone.

**Replay determinism and the fingerprint.** Pure integer logic, no randomness, no clock: replay-safe. It is a combat rule, so it changes outcomes: `LaneBattleResolver.cs` is already in `CombatCodePaths` (the fingerprint moves with the edit), so it is a ruleset bump (r6, together with the Health multiplier if both ship) and the mode must be a ruleset constant in `BattleRules`, NOT a runtime flag a client can flip (a flag would let one transcript replay two ways). If the CloudCode verifier has its own lane-damage mirror it needs the same change or it disagrees; to be checked with VS.

**Tests that change.** Rule off = today, so the default stays green. Tests that build an undefended lane and assert Avatar damage must pin the mode Off or expect the new result: `BattleLogicTests` (9 `ResolveLaneClash` calls plus overflow cases), `ExposedAvatarSiegeTests`, `CombatLedgerTests`, `CombatTickFeedTests`, `CardTriggerAbilityTests`, `TriggerOrderFairnessTests`, `CombatResolutionEventMapperTests`, `BattleMotionTests`, `SpellCatalogPhase3Tests`, `EvolutionAnalysisSimulationTests`. Every balance simulation (`BalanceSimulationTests`, `MirroredAiSimulationMatrixTests`, `Chapter1CombatBalanceAuditTests`, `StageWinRateMeasurementTests`, `AdaptiveStageWinTests`) and the adaptive calibration (the probe against 100000 enemy HP, siege off, would now retarget into the enemy board) must be re-measured by CU.

**Pure signature.** New file `LaneRetarget.cs`: `public static class LaneRetarget { public enum Mode { Off, R100, R50 } public static int SpendOnNearestOtherLane(PlayerBattleState defender, Lane fromLane, int leftover, out Lane? hitLane, out int spent); public static int AvatarShare(int leftoverAfterRetarget, Mode mode); }`. `ResolveTurn` calls it.

**Test names (`LaneRetargetTests`, pure)**
- `Off_LeavesTheOverflowExactlyAsToday`
- `EmptyLane_LeftoverHitsTheNearestLivingUnit_FrontBeforeMiddleBeforeBack`
- `NearestIsInAnotherLane_NeverTheSameLane`
- `Taunt_InTheTargetLane_AbsorbsFirst`
- `LeftoverBeyondTheUnit_ReachesTheAvatar_WithTheMultiplier` (R100)
- `R50_HalvesWhatReachesTheAvatar_RoundingUp`
- `NoLivingUnitAnywhere_FullLeftoverReachesTheAvatar_AndSiegeIsUnchanged`
- `OvertimeMultiplier_AppliesOnlyToTheAvatarShare`
- `BothSidesRetargetFromTheSamePostClashBoard_NoFirstMover`
- `TwoLeftoversInOneTurn_FrontThenMiddle_ChangeTheNextTarget`
- `Deterministic_SameBoardSameResult_OverManyRuns`
- `TheLaneAttackSum_AndTheElementalBonus_AreUnchanged`
- `Ruleset_RetargetMode_IsPartOfTheFingerprint_AndNotAFlag`
- CU simulation: `OneSurvivorInAnEmptyLane_NoLongerDecidesTheMatch` (win rate by survivor count is no longer bimodal).

**Effort.** 10 to 14 hours: pure method and `ResolveTurn` wiring 3 to 4 h; result fields and the four readers 2 h; pinning and fixing the existing tests 3 to 4 h; replay and mirror check 1 to 2 h; fingerprint and ruleset (shared with r6) 1 h. Plus CU re-measurement of every balance gate (not CR hours). Risk: HIGH on balance (every threshold, the 97 percent win limit and the adaptive calibration are tuned against the free siege). Recommendation: decide AFTER the r6 numbers (M 2.5, trickle) have been measured, because M and the trickle already change how often an empty lane happens.
