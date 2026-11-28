# BS-21 — starter evolution candidates

Date: 2026-10-13. **PROPOSED — simulation input only.** D125 adopts the benefit framework for evaluation, not these values. No runtime, Save, economy, commerce, skill, asset or contract change is authorized. Tests/simulations: NOT RUN (owner order); this document does not authorize a run.

## Source and interpretation

- `handover/CC12_DECISIONS_CLEARED_2026-10-07.md`, D125: one bounded benefit per step; existing steps 0–3; no changed Resource costs, targeting, triggers or new skills.
- `Assets/Resources/Data/card_data.json`: exact definition IDs, authored ATK/HP, class and element.
- `Assets/Scripts/Cards/CardDatabase.cs`, LoadCards; `Assets/Scripts/Cards/Card.cs`, FromData/ComputeStats: production definition construction and rarity-based Resource cost. These starter costs are 1–3, not 0–3 in this source.
- `Assets/Scripts/Cards/CardSkills.cs`, TagFor/FormationSynergy.Calculate: tags derive from class/element and grant squad synergy. DivineHeal/VenomStrike names are NOT evidence of independent per-card heal/poison skills.
- `Assets/Scripts/Battle/BattleController.cs`, ApplyOnPlayClassHook: Strategist draws on play; Perfect draws when played in Back. CardClass.Perfect remains distinct from evolution.

The requested short names are resolved below to exact catalogue definitions. Goblin = `goblin_caster` (the current tutorial Goblin); Undead = `undead_soldier`. The catalogue also contains Goblin Shaman/Witch and Undead Pirate: those are excluded. The complete thirteen-card starter-membership list was not independently located; these two family disambiguations are explicit simulation assumptions, not newly approved starter grants.

All candidates use the permitted stat alternative because there is no independently authored per-card skill parameter in this data to safely change. This does not prove stat changes are safe. Step 3 is a stat alternative, not a new terminal skill or level ceiling.

## Machine-readable candidate semantics

`change_type` = ATK_DELTA or HP_DELTA; `value` = incremental integer addition at that step. Every value below is **PROPOSED**. At evolution e, sum rows for that ID with step <= e once, starting from its normal production-computed definition stats. Do not re-add deltas on refresh/replay; do not add the proposed terminal total again. Apply existing lane, synergy and other combat modifiers through their existing paths afterward. No shared CardDatabase definition mutation: simulate isolated copies/state. No values are player-facing authority.

| card_id | step | change_type | value | status |
|---|---:|---|---:|---|
| warrior | 1 | HP_DELTA | 1 | PROPOSED |
| warrior | 2 | ATK_DELTA | 1 | PROPOSED |
| warrior | 3 | HP_DELTA | 1 | PROPOSED |
| novice_knight | 1 | HP_DELTA | 1 | PROPOSED |
| novice_knight | 2 | ATK_DELTA | 1 | PROPOSED |
| novice_knight | 3 | HP_DELTA | 1 | PROPOSED |
| goblin_caster | 1 | HP_DELTA | 1 | PROPOSED |
| goblin_caster | 2 | ATK_DELTA | 1 | PROPOSED |
| goblin_caster | 3 | HP_DELTA | 1 | PROPOSED |
| cleric | 1 | HP_DELTA | 1 | PROPOSED |
| cleric | 2 | ATK_DELTA | 1 | PROPOSED |
| cleric | 3 | HP_DELTA | 1 | PROPOSED |
| archer_elf | 1 | HP_DELTA | 1 | PROPOSED |
| archer_elf | 2 | HP_DELTA | 1 | PROPOSED |
| archer_elf | 3 | ATK_DELTA | 1 | PROPOSED |
| fox | 1 | HP_DELTA | 1 | PROPOSED |
| fox | 2 | HP_DELTA | 1 | PROPOSED |
| fox | 3 | ATK_DELTA | 1 | PROPOSED |
| bunny | 1 | HP_DELTA | 1 | PROPOSED |
| bunny | 2 | ATK_DELTA | 1 | PROPOSED |
| bunny | 3 | HP_DELTA | 1 | PROPOSED |
| forest | 1 | HP_DELTA | 1 | PROPOSED |
| forest | 2 | HP_DELTA | 1 | PROPOSED |
| forest | 3 | ATK_DELTA | 1 | PROPOSED |
| tribal_warrior | 1 | HP_DELTA | 1 | PROPOSED |
| tribal_warrior | 2 | ATK_DELTA | 1 | PROPOSED |
| tribal_warrior | 3 | HP_DELTA | 1 | PROPOSED |
| undead_soldier | 1 | ATK_DELTA | 1 | PROPOSED |
| undead_soldier | 2 | HP_DELTA | 1 | PROPOSED |
| undead_soldier | 3 | HP_DELTA | 1 | PROPOSED |
| zombified_captain | 1 | HP_DELTA | 1 | PROPOSED |
| zombified_captain | 2 | ATK_DELTA | 1 | PROPOSED |
| zombified_captain | 3 | HP_DELTA | 1 | PROPOSED |
| cursed_soldier | 1 | HP_DELTA | 1 | PROPOSED |
| cursed_soldier | 2 | ATK_DELTA | 1 | PROPOSED |
| cursed_soldier | 3 | HP_DELTA | 1 | PROPOSED |
| corrupted_warrior | 1 | HP_DELTA | 1 | PROPOSED |
| corrupted_warrior | 2 | ATK_DELTA | 1 | PROPOSED |
| corrupted_warrior | 3 | HP_DELTA | 1 | PROPOSED |

## Baseline and dominance review

Baseline values below are read from production data/rules, not proposals. Terminal stats are arithmetic consequences of PROPOSED rows, not simulation output. Rarity and slot weight remain unchanged.

| ID / catalogue name | Base ATK/HP | Resource | Existing class/tag | Proposed Step-3 ATK/HP | Dominance risk to test |
|---|---|---:|---|---|---|
| warrior / Spartan warrior | 4/3 | 3 | Warrior / DivineHeal | 5/5 | Elevated: damage breakpoint plus longer survival; Front and pair/trio stacking. |
| novice_knight / Novice Knight | 2/2 | 2 | Knight / AegisGuard | 3/4 | High: doubled base HP at unchanged cost; verify actual Knight targeting behavior, Middle bonus and synergy. |
| goblin_caster / Goblin Caster | 2/2 | 2 | Strategist / TacticalCommand | 3/4 | High: cheap draw hook retained; Back survival adds Energy indirectly. No draw-count increase. |
| cleric / Cleric | 3/3 | 3 | Knight / AegisGuard | 4/5 | Elevated: durable defensive body and synergy; no invented healing skill. |
| archer_elf / Elf archer | 5/4 | 3 | Warrior / DivineHeal | 6/6 | High: already strong one-slot baseline; competes with higher-rarity bodies without their space penalty. |
| fox / Fox charmer | 5/4 | 3 | Warrior / VenomStrike | 6/6 | High: strong baseline and different synergy affinity; no invented poison damage. |
| bunny / Moon bunny keeper | 2/2 | 2 | Perfect / TitanSlayer | 3/4 | High: flexible class behavior and Back draw retained; never equate class with terminal evolution. |
| forest / Forest keeper | 4/4 | 3 | Strategist / TacticalCommand | 5/6 | High: strong body plus draw; survival/Back Energy interaction can compound. |
| tribal_warrior / Tribal Warrior | 3/2 | 1 | Warrior / DivineHeal | 4/4 | Very high: inexpensive one-slot body becomes durable; test lower-rarity oversupply and domination of costlier options. |
| undead_soldier / Undead Soldier | 1/1 | 1 | Knight / AegisGuard | 2/3 | Very high: large relative gains at minimum cost; early ATK step can alter tutorial/enemy breakpoints. |
| zombified_captain / Zombified Captain | 2/2 | 2 | Knight / AegisGuard | 3/4 | High: same stat path as Novice but identity/element interactions still require separate tests. |
| cursed_soldier / Cursed Soldier | 3/2 | 1 | Warrior / DivineHeal | 4/4 | Very high: identical current class/tag/stat pattern to Tribal; no fabricated distinguishing skill. |
| corrupted_warrior / Corrupted Warrior | 3/2 | 1 | Warrior / DivineHeal | 4/4 | Very high: same concern; equal mechanics legitimately produce equal candidate rows. |

HP-heavy sequencing delays ATK increases for already powerful/draw-enabled bodies; it is a hypothesis, not a safety claim. Additional Back survival can be as consequential as direct damage. Some low-cost candidates may fail evaluation; the packet must not be treated as an instruction that every row must ship.

## Required production simulation outputs (future authorized run)

- Compare each isolated card at base and each cumulative step using identical stages, decks, seeds and policies; also mixed-evolution and fully evolved squads.
- Stage win/loss rates, victory/defeat clash distributions, clash-cap outcomes, lane damage and hits-to-kill breakpoints.
- Survival by lane, Back Energy generation, actual spell casts, reinforcement availability/use and class draw counts.
- Attack/HP efficiency per Resource and per occupied slot; displacement of existing higher-cost/higher-rarity cards and recurring dominant selections.
- Pair/trio and cross-tag stacking, multiple candidate bodies, enemy use of the same definitions, tutorial outcome changes and F2P-accessible versus developed collections.
- Assert unchanged Resource cost, slot weight, skill triggers/targets, rarity, class, deck rules and reward settlement. Reset modifiers between runs; no shared-definition contamination or repeated delta application.
- Report baseline and candidate results separately, policy limitations and sample uncertainty. No invented pass thresholds; Product/Combat approves the decision envelope before locking benefits.

Per-definition versus per-instance progression remains an implementation dependency under D125. These tables specify a scenario's assigned evolution state only; they do not define a migration, alter copy consumption, change Permit cadence, or dispatch implementation.
