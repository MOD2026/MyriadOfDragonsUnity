# Adaptive enemy HP - implementation spec for CR (P1642)

Author: VS. Status: proposal built on measurements; nothing here is shipped. All measurements come from the simulation harness in `Assets/Tests/Editor/BattleRedesign*.cs` (branch `vs/battle-sim-v2`), which drives the real `BattleController` and `LaneBattleResolver`. Evidence files: `BATTLE_REDESIGN_P1623_2026-11-17.md` (method), `BATTLE_REDESIGN_P1631_2026-11-17.md` + `_DATA.csv` (estimator), `BATTLE_REDESIGN_P1642_VALIDATION_SINGLE_PASS_2026-11-17.md` (this spec's algorithm, 45 cells x 30 seeds), `BATTLE_REDESIGN_P1642_VALIDATION_2026-11-17.md` (3-pass variant, not recommended).

Goal: at the moment the player presses Battle, set the enemy Avatar's max HP so that the fight lasts about a per-stage target number of clashes, whatever deck the player brought. Enemy-only HP scaling; player HP, unit stats and spells are untouched.

## 0. What has to exist first (hard prerequisites)

1. **Raised cap and ramp (simulation numbers, must be real constants):** hard cap 28 clashes (today `BattleController.MaxCombatTicks` = 12 and `PureBattleAttestationVerifier.MaxCombatTicks` = 12), overtime x1.5 and the exposed-Avatar siege from clash 18, late overtime x2 from clash 24. In the harness these are done by giving the resolver a shifted tick; CR needs real, separate constants (the resolver has one start tick for both overtime and siege today).
2. **Empty-board siege (section 7).** Without it, the length control misbehaves on any battle where both armies die early (see the stall finding). It is a resolver change: when neither side has a living unit, the siege and overtime multiplier start at once.
3. **Explicit shuffle seed (section 4).** The player's deck shuffle must be reproducible from a seed stored with the match.
4. **A boss flag on `CampaignStageData`.** There is none today (the targets below need it; my test treated 1-12, 2-21 and 3-30 as bosses).

## 1. Frozen snapshot (taken once, when Battle is pressed, formation locked)

Everything the dry run reads is copied into one immutable value; the dry run never touches live objects.

| field | source |
|---|---|
| `stageId`, `chapter`, `targetTicks` (section 3), `isBoss` | stage data |
| `tierHp` | `SoloAIScalingSystem` enemy HP with the stage hpScale forced to 1.0 (player starting HP x tier ratio) |
| `fallbackHp` | `tierHp` x chapter scale (chapter 1 = 3.0, chapters 2 and 3 = 5.0); the value used when the dry run cannot be trusted |
| `playerDeckOrder` | the player's deck card ids in the order the live match shuffled them |
| `shuffleSeed`, `matchRngSeed` | the two seeds the live match was started with (section 4) |
| `playerPlacements` | ordered list of (card id, lane) actually placed at lock-in; the dry run replays these with `TryPlayCard` (the harness uses `AutoFormation.Deploy`; CR must replay the player's real placements) |
| `handAfterLockIn`, `resourceAfterLockIn` | for reinforcement at clashes 4 and 8 |
| `playerAvatarHp`, `avatarLevel`, `resourceCap`, `turn1Resource`, `enemyResourceCap`, `enemyTurn1Resource` | match economy |
| `equippedSpellIds` | the player's loadout; `enemyTier` and the enemy spellbook |
| `enemyDeck` (ordered ids) | stage data |
| `rulesVersion` | a constant bumped whenever battle rules change, so a stale cache is never reused |

## 2. The algorithm

Inputs: the snapshot. Output: `enemyMaxHp` (int) and a diagnostic record (path taken, output, dry-run ticks, factor).

**Step 1 - probe (measure the deck's damage output).** Run a dry battle from the snapshot with: enemy Avatar HP = 100000, siege OFF (`ExposedAvatarSiegeFraction` = 0 for the run), cap 8 clashes, spells ON, reinforcement ON (windows after clashes 4 and 8), the player played by the scripted policy below, the enemy by the shipped mirrored AI seeded with `matchRngSeed`.
`output = (100000 - enemyAvatarHpAtEnd) / clashesPlayed` (damage to the enemy Avatar per clash).

**Step 2 - first guess.** `hp0 = clamp(round(targetTicks x output), floor, ceil)` with `floor = tierHp` (hpScale 1.0) and `ceil = 30 x tierHp`.
(Closed-form alternative for a pre-check or when the probe cannot run: `est = 0.528 S + 3.235 O + 0.605 H` from `BATTLE_REDESIGN_P1631_2026-11-17.md`; mean error 13% against the probe, worst battle 171%, so it is only a fallback.)

**Step 3 - calibration run.** Run ONE full dry battle from the snapshot with enemy Avatar HP = `hp0`, full rules (cap 28, overtime from 18, late overtime from 24, siege on, spells on, reinforcement on), same policies and seeds. Let `A` = clashes it lasted.

**Step 4 - correction.** `factor = clamp(targetTicks / A, 0.5, 2.0)`; `enemyMaxHp = clamp(round(hp0 x factor), floor, ceil)`. One pass only (section 8 explains why not more).

**Dry-run player policy (must be deterministic):** each clash, cast the best ready spell the harness's `HumanLikePolicy` would (highest value ready spell, one cast per clash, no cast before the first spell can land); at clashes 4 and 8 reinforce with the strongest affordable card (Attack + Health) into the first lane with room. The enemy casts through the shipped AI gate (45% per ready spell, 10% AvatarStrike commitment) seeded by `matchRngSeed`. Same policies in the probe and the calibration run.

**Fallback to `fallbackHp` (and log the reason) when:** the player deck or the enemy deck is empty; the probe throws or does not start; no unit was deployed on either side; (CHANGED by CR-1988 P2105: `output <= 0` is no longer a fallback: a probe that measured no Avatar damage in at least 3 clashes takes the floor as its first guess and the calibration battle decides, `NoDamageProbeOutput = 1`); the probe ended before clash 3 (player wiped); the calibration battle did not start; (CHANGED by CR-1988 P2075/P2078, see the next paragraph) the player LOST the calibration battle. Any exception inside the dry run also falls back and must restore all statics (section 6).

**A LOST calibration battle (CR-1988, P2075/P2078/P2098; `AdaptiveEnemyHp.cs`):** the first guess `hp0` was already too strong for this player, so the real enemy is EASIER, not the generic fallback, and it is CAPPED. `enemyMaxHp = max(floor, min(fallbackHp, round(hp0 x LostRunFactor), round(LostRunCapFactor x tierHp)))` with `LostRunFactor = 0.5` (line 23), `LostRunCapFactor = 1.5` (line 25), `floor = max(50, tierHp)` (line 181), `hp0` from line 182; the branch is lines 188-194 (the formula on line 192). The three upper bounds are taken first and the floor LAST, so the result is never below the floor even when 1.5 x tierHp is below it (a tier HP under 34). `tierHp` is the same quantity for every chapter (the player's starting Avatar HP x the stage's tier ratio: 170 on chapter 1; chapters 2 and 3 use their own ratio), so the cap is 1.5 x that stage's own tier HP. It still records `UsedFallback = true`, the path `fallback` and the reason "player lost the calibration battle: easier enemy". The other fallbacks (empty deck, exception; `output <= 0` is no longer one, see above) are unchanged and still return exactly `fallbackHp`; a won dry run is unchanged.
Not a fallback but logged: the calibration battle hit the cap (A = 28) or showed a stall of 3+ clashes. In both cases still apply the clamped correction.

## 3. Target ticks and stars

| stage | target T (clashes) | 3 stars if clashes <= | 2 stars if clashes <= |
|---|---|---|---|
| 1-3 | 9 (BS: 8-10) | T+1 = 10 | T+3 = 12 |
| other chapter 1 | 11 (BS: 10-12) | 12 | 14 |
| chapter 2 | 15 (BS: 14-16) | 16 | 18 |
| chapter 3 | 19 (BS: 18-20) | 20 | 22 |
| boss (last stage of a chapter) | 22 (BS: 20-24) | 23 | 25 |
| hard cap | 28 | | |

A star requires a win. The stars are judged on the real fight, whose length also depends on how the human plays (section 8).

## 4. Determinism and re-roll protection

- **Same snapshot, same HP.** Every random draw in the dry run comes from the two seeds in the snapshot (`shuffleSeed` for deck order, `matchRngSeed` for the AI cast gate); there is no `Guid`, `Time` or `UnityEngine.Random` in the path. Measured: the algorithm run twice on the same snapshot returned identical HP in every check (6 of 6 cells, plus the whole run reproduces).
- **The seeds are fixed when the match is created, before the player sees a hand.** `PlayerBattleState` today shuffles from a static test seed or a fresh `Guid`; CR adds an explicit `shuffleSeed` constructor parameter and stores it (and `MatchRngSeed`, which `StartMatch(rngSeed)` already takes) in the match. A fresh seed pair is drawn per attempt (a retry after a loss is a new match, legitimately a new hand).
- **No re-roll by reordering.** The snapshot is taken at the instant Battle is pressed and is immutable; after that the formation cannot change, and the dry run result is computed once and stored in the match (not recomputed on pause, resume, or UI re-entry). Changing the formation BEFORE pressing Battle legitimately changes the output (the board is different) but cannot re-roll anything: the seeds do not depend on the formation, so for a given formation the answer is always the same. Quitting to the formation screen and pressing Battle again gives the same HP for the same formation.
- **Known exploit to accept or close:** a player who deliberately fields a weak formation gets a weaker-calibrated (lower HP) enemy, and then fights with that same weak formation, so there is no free advantage; but holding strong cards in hand for the clash 4 / 8 reinforcement is modelled (the dry run reinforces the same way), so it is not an exploit either. Not modelled: a human who plays spells much better or worse than the scripted policy (section 8).

## 5. Cost

Measured in the EditMode harness (Mono, desktop editor), for the whole adaptive step (probe of 8 clashes + one full calibration battle, including creating and destroying the controller objects): mean 1.1 ms, worst 3 ms per battle over 45 cells x 30 seeds. A mobile device may be several times slower; I did not measure it. Budget: well under 50 ms even at 10x.
It is a plain pure method: no coroutines, no UI, no waiting. It needs a `BattleController` instance (a `MonoBehaviour`), created with `AddComponent` on a temporary GameObject and removed with `DestroyImmediate`, exactly as the EditMode tests do, so EditMode can test it. Run it synchronously on the main thread while the battle-loading screen is up.

## 6. Static state the dry run must not leak (this is what will bite)

The harness relies on, and CR must save and restore (try/finally) around the dry run: `PlayerBattleState` shuffle seed override, `LaneBattleResolver.ExposedAvatarSiegeFraction` (set to 0 for the probe) and `ExposedAvatarSiegeEnabled`, the AI spell-cast seed override, and any other static the new dry run sets. A test (section 9) must assert the statics are unchanged after a dry run, including after an exception. The live `BattleController` must be a different instance from the dry-run one.

## 7. The stall finding (open items resolved or not)

- **Stage 1-4 under AUTO, starter deck (P1610):** 54% of battles stalled at every hpScale: both boards are wiped by clash 3 or 4 and nothing happens until the siege. Cause: AUTO spreads the starter units 2/2/1 against three single enemy units and everything trades down. Independent of enemy HP, so adaptive HP cannot fix it.
- **The 11.7% cell (stage 1-6, mid deck), swarm decks (stage 1-6 swarm 35%, 3-1 swarm 15%, the other swarm cells 3.3-10%) (P1631/P1642):** a different mechanism. With the enemy HP scaled up the fight runs long, then both armies die late (the first clash after which both boards are empty averages 10.6 for 1-6 mid, 12.4 for 1-6 swarm, 14.9 for 3-1 swarm), and the arena is empty until the siege at clash 18. In the stalled battles the player had no affordable card in hand (0 of 52, 1 of 125, 0 of 51 stalled clashes), so reinforcement cannot rescue it, and only 1 of 52 / 0 of 125 / 0 of 51 stalled clashes fell on clash 4 or 8.
- **Fix tested:** the empty-board ramp (when neither side has a living unit, the resolver is handed the overtime start tick so the siege starts that clash). Result in the same cells: stalls 11.7% -> 0%, 35% -> 0%, 15% -> 0%, and the battle gets 0.8 to 2.0 clashes shorter (1-6 mid 18.7 -> 17.9, 1-6 swarm 20.4 -> 18.4, 3-1 swarm 19.5 -> 18.8); wins stay 100%. See `BATTLE_REDESIGN_P1642_VALIDATION_2026-11-17.md` section A. This is the resolver change in section 0.2; the dry run must include it.
- **Still open:** the same ramp tested on stage 1-4 (the early-wipe stall) was not run. The ramp does not stop the boards emptying early; it only shortens the wait.

## 8. What the measurements say about accuracy

Single-pass algorithm, 9 stages x 5 decks (starter, mid, strong, owner39 = level 39 with 1xR3 4xR4 4xR5 1xR6, swarm = 5xR1 5xR2), 30 seeds per cell, clamp floor = tier HP:

| measure | result |
|---|---|
| real fight played by the same policy as the dry run | mean error from target 0.55 clashes; 97.1% of battles within +-2 of target; 3-star 97.7%; win 100%; stall 1.0% |
| real fight played by a different caster (AI-gated instead of human-like) | mean error 1.20 clashes; 3-star falls to 73.9% (worst cells: 1-6 strong 3.3%, 1-3 starter 13.3%, 3-15 swarm 23.3%) |
| by deck | starter/mid/strong/owner39: within +-2 in 97-100% of battles; swarm: 91.5%, stall 4.1% (the stall mechanism above) |

- **Why one pass:** a three-pass variant (re-run the dry battle after each correction, stop within 1 clash of target) landed exactly on target on average but halved the 3-star share in some cells (stage 1-6 starter 3-star 100% -> 63%), because the 3-star line is target+1 and the battle length has about +-1 of noise, so a fight centred on the target puts half of them over the line. One pass lands about 0.5 clashes under the target on average, which is what makes 3 stars achievable. If CR wants iteration, aim at target-1, not target (untested).
- **Policy drift is the main residual risk.** A real player who casts spells very differently from the scripted policy changes the length by about 1.2 clashes on average and by 4 to 9 clashes in the worst cells. The star thresholds should be read with that in mind; the dry-run policy should be the one that best matches real players (decision for the owner and BS).
- **Not measured:** real device speed; the owner's actual level-39 deck (I used a constructed look-alike); manual formations other than AUTO; chapters 4+; the boss stages of chapters 1 and 2 as real bosses (no flag; 1-12, 2-21 and 3-30 were used).

## 9. Assertions CR must write (relationships, not magnitudes)

1. **Determinism:** calling the algorithm twice on an identical snapshot returns the same `enemyMaxHp`.
2. **Seed independence from formation order:** two snapshots that differ only in the order the placements were made but produce the same final board give the same `enemyMaxHp`.
3. **No leakage:** every static listed in section 6 has the same value before and after a dry run, including when the dry run throws (inject a failure).
4. **Live instance untouched:** the live `BattleController`'s state (turn, tick, both Avatar HPs, hands, resources) is identical before and after the dry run.
5. **Monotone in the target:** for one snapshot, `enemyMaxHp(T=16) >= enemyMaxHp(T=12)` and `enemyMaxHp(T=20) >= enemyMaxHp(T=16)`.
6. **Monotone in deck strength:** a snapshot with every player unit's attack increased gets an `enemyMaxHp` that is not smaller.
7. **Clamps:** the result is always between `tierHp` and `30 x tierHp`, never below `max(50, ...)`; and `factor` is always within [0.5, 2.0].
8. **Fallback:** an empty player deck, an empty enemy deck, and a thrown exception each return exactly `fallbackHp`; a probe output of zero or less is NOT a fallback any more (first guess = the floor, then the calibration battle; tests `NonPositiveProbeOutput_*`) and record a reason; none throws to the caller. A snapshot whose player LOSES the calibration battle returns `max(floor, min(fallbackHp, round(hp0 x 0.5), round(1.5 x tierHp)))` (never below the floor, never above 1.5 x tierHp unless the floor is higher) and records the reason (CR-1988 P2078; tests `LostDryRun_*`, `NonPositiveProbeOutput_KeepsTheOldFallback_ExactlyAsToday`).
9. **Cost:** the pure method completes for a 10-card deck in well under 100 ms in EditMode (a loose bound, not a magnitude check on the HP).
10. **Length lands near target (relationship over a sample):** over 20 seeded snapshots per deck tier, the mean clashes of the real battle (the calibration policy) is within 2 of `targetTicks` and the share of battles that win is at least 97%.
11. **Stars:** a win in `targetTicks + 1` clashes or fewer awards 3 stars, in `targetTicks + 3` or fewer 2 stars, otherwise 1; a loss awards 0.
12. **Empty-board ramp (resolver change):** with both boards empty and the siege enabled, the first clash after the boards empty deals siege damage to both Avatars (not only from clash 18); with a living unit on either side it does not.
