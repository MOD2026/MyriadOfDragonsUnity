# Skills V2: step plan with test names (CR answer to P1991)

Status: PLAN ONLY (no code yet). Inputs: `card_skills.json` (six archetypes, rarity bands, milestones), BS P1927 totals per battle for skill level 1 to 5, the rules of CC14 P1991. All numbers below are BS's; none is designed here. Behind the existing `card_skills` flag (default false = the four abilities keep today's fixed magnitude 1; flag on = skills V2).

## Totals per battle (BS P1927) and what a code activation therefore is

| Archetype | L1 / L2 / L3 / L4 / L5 total per battle | Activations per battle | Per activation (total / activations) | Trigger |
|---|---|---|---|---|
| Hex (HexSparkDamage) | 6 / 9 / 12 / 18 / 24 | 3, on different eligible clashes after clash 1 | 2 / 3 / 4 / 6 / 8 damage to an opposing unit in the lane | a clash after the first where the unit is alive and an opposing unit lives in its lane |
| Mend (BattleMend) | 6 / 9 / 12 / 18 / 24 | 3 | 2 / 3 / 4 / 6 / 8 HP to the most wounded ally in the lane | a clash where a friendly unit of the lane was damaged |
| Shield (ShieldDiscipline) | 2 / 4 / 6 / 8 / 10 | 2 | 1 / 2 / 3 / 4 / 5 reduction of an incoming hit | a hit taken |
| Ash (AshRebirth) | 4 / 8 / 12 / 16 / 24 | 4 | 1 / 2 / 3 / 4 / 6 | own HP below 50 percent at clash start, once per clash |
| Strategist (StrategistDraw) | 2 / 4 / 6 / 8 / 10 (BS P2073) | 2: the two open reinforcement windows, clashes 4 and 8 (no clash-12 window) | Resource +1 / +2 / +3 / +4 / +5 at each open window | a window opens; never above the Resource cap; the budget is PER UNIT (each Strategist card has its own two activations) |
| Perfect (PerfectEnergy) | max over 12 clashes | up to 12 | Energy +1 / +2 / +3 / +4 / +5 per clash | a Back-lane card with the skill lives; never above Energy 100 |

(The per-activation values are the totals divided by the activations; the data stores BOTH the totals and the activation counts so BS can retune the totals without a code change, and a test fails if a total is not divisible by its activations.)
Rules in force (CC14): once per clash per archetype, no recursion (a skill effect never triggers another skill), the caps reset at battle start, the same for an evolved card, enemy cards use the stage's skill level. The Health multiplier M applies to HP only; skill magnitudes are BS-sized and NOT multiplied.

## Steps (each ends with a compile gate and a commit; tests are written first in each step)

**S1. Data and pure budget (no gameplay yet).** `card_skills.json` gains a `v2` block per archetype: `activations`, `totals[5]`, `trigger` text; `CardSkillsV2.cs` (pure, namespace `MyriadOfDragons.Cards`): `PerActivation(archetype, level)`, `Activations(archetype)`, `TotalFor(archetype, level)`, a small `SkillBudget` (used count, last clash used) and `CanActivate(budget, clash)`.
Tests (`CardSkillsV2DataTests`, `SkillBudgetTests`): `V2Block_ExistsForAllSixArchetypes`; `Totals_MatchBsP1927_ForEveryLevel`; `Totals_AreDivisibleByTheirActivations`; `PerActivation_IsTotalOverActivations`; `Totals_AreMonotoneInTheLevel`; `Budget_NeverExceedsTheActivationCount`; `Budget_OncePerClashPerArchetype`; `Budget_ResetsAtBattleStart`; `Budget_SameForAnEvolvedCard`.

**S2. Hex.** Replace the one-shot first-clash Hex with up to 3 activations on later clashes (not the first), on different clashes, damage `PerActivation(Hex, level)` to the first living opposing unit.
Tests (`HexSkillV2Tests`): `Hex_FirstClash_DoesNotActivate`; `Hex_ActivatesOnThreeDifferentLaterClashes_ThenStops`; `Hex_SkipsAClashWithNoOpposingUnit_WithoutSpendingAnActivation`; `Hex_Damage_IsPerActivation_ForEachLevel`; `Hex_TotalPerBattle_EqualsTheTable_WhenAllThreeHit` (6/9/12/18/24); `Hex_NoRecursion_ADeathCausedByHex_TriggersNoOtherSkill`; `Hex_Simultaneous_BothSidesPlannedFromTheSameSnapshot` (keeps the trigger-order fairness rule).

**S3. Mend.** Up to 3 activations: heal the most wounded ally in the lane after a clash where an ally was damaged.
Tests (`MendSkillV2Tests`): `Mend_HealsTheMostWoundedAllyInTheLane`; `Mend_NeverAboveMaxHealth`; `Mend_NoDamagedAlly_NoActivationSpent`; `Mend_StopsAfterThreeActivations`; `Mend_PerActivationAndTotal_MatchTheTable`; `Mend_OncePerClash`.

**S4. Shield.** Up to 2 activations: reduce an incoming hit by `PerActivation` (floored at 0).
Tests (`ShieldSkillV2Tests`): `Shield_ReducesTheFirstTwoHitsOnly`; `Shield_FlooredAtZero`; `Shield_PerActivation_ForEachLevel`; `Shield_OnePerClash_EvenWithTwoHitsInOneClash`; `Shield_DoesNotStackWithTheSpellShield` (spell Shield is separate).

**S5. Ash.** Up to 4 activations: at clash start with own HP below 50 percent, once per clash; the effect value per `PerActivation` (the existing AshRebirth semantic is kept: the unit survives lethal damage at that many HP; BS to confirm this reading before S5 is coded, it is the only archetype whose effect shape is not stated in the totals).
Tests (`AshSkillV2Tests`): `Ash_OnlyBelowHalfHealthAtClashStart`; `Ash_OncePerClash`; `Ash_StopsAfterFourActivations`; `Ash_PerActivation_ForEachLevel`; `Ash_NoRecursion_AshDoesNotRetriggerItself`.

**S6. Strategist.** Replace draw-on-play with Resource +`PerActivation` at each of the two open reinforcement windows (clashes 4 and 8) while the unit lives, never above the Resource cap; two activations per unit (BS P2073), no third window.
Tests (`StrategistSkillV2Tests`): `Strategist_GainsResourceAtEachOpenWindow_Max2`; `Strategist_NeverAboveTheResourceCap`; `Strategist_DeadUnit_GainsNothing`; `Strategist_PerWindowAndTotal_MatchTheTable` (2/4/6/8/10); `Strategist_TotalOverABattle_NeverExceedsTwoTimesThePerWindowValue`; `Strategist_TheControllerGivesResourceOnlyAtTheOpenWindows_AndAtNoOtherClash`; `Strategist_NoLongerDrawsOnPlay` (flag on); `Strategist_FlagOff_KeepsTheOldDraw`.

**S7. Perfect.** Energy +`PerActivation` per clash while a Back-lane card with the skill lives, at most 12 clashes, never above Energy 100.
Tests (`PerfectSkillV2Tests`): `Perfect_GainsEnergyEachClashWhileABackCardLives`; `Perfect_StopsAfterTwelveClashes`; `Perfect_NeverAboveEnergy100`; `Perfect_OnlyFromTheBackLane`; `Perfect_TwoCards_StillOncePerClashPerArchetype`.

**S8. Enemy cards and levels.** Enemy cards use the stage's skill level (`EnemySkillLevel`, already carried by the controller and recorded in the transcript with the flag); the player's from `PlayerCardLevels`.
Tests (`SkillLevelSourceV2Tests`): `EnemyCards_UseTheStageSkillLevel`; `PlayerCards_UseTheirOwnLevels_AndAnEvolvedCardTheSame`; `LockedSkill_BelowTheUnlockLevel_DoesNothing`; `FlagOff_EveryAbilityKeepsMagnitudeOne`.

**S9. Replay, ruleset, adaptive.** The activations are pure functions of the transcript (levels are already in it), so no new transcript field; `CardSkillsV2.cs` and the `v2` block join `CombatCodePaths`; the adaptive dry run already plays the same controller, so it needs no change. If r6 has already been locked and released before this lands, this is r7 (decision for CC14).
Tests (`SkillsV2ReplayTests`): `Replay_WithSkillsV2_ReproducesTheRecordedMatch`; `Replay_FlagMismatch_IsRefused` (existing rule); `Pure_And_Runtime_Agree_OnTheSkillBudget`; `Ruleset_FingerprintCoversTheV2Files` (guard test list).

**S10. Balance gates (CU, not CR):** the 97 percent win gate, `MirroredAiSimulationMatrixTests`, `Chapter1CombatBalanceAuditTests`, `AdaptiveStageWinTests` re-measured with the flag on; the adaptive probe assumes the skills run in the dry run (they do, same controller).

## Questions only BS or CC14 can answer (none blocks S1)
1. Ash: confirm the effect shape (survive lethal at N HP, as today) and that "own HP below 50 percent" uses the unit's current over max HP after the Health multiplier.
2. Hex: "different eligible clashes after clash 1": confirm a clash with no opposing unit is not eligible and does not spend an activation (this plan assumes so).
3. r6 or r7 for this change (S9).

## Effort (CR hours, tests included, no Unity runs)
S1 3 to 4, S2 3 to 4, S3 2 to 3, S4 2, S5 2 to 3, S6 3, S7 2 to 3, S8 1 to 2, S9 2 to 3: about 20 to 27 hours; CU balance runs not included.
