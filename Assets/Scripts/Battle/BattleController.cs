using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.AI;
using MyriadOfDragons.Cards;
using UnityEngine;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// Which stage of a match is running. Added 2026-08-05 to replace turn-by-turn manual card
    /// loading, which was the main source of play fatigue: you deployed a couple of cards, hit
    /// End Turn, and repeated that a dozen times. Now the whole squad goes down once, up front,
    /// and the fight plays itself out while you respond with Avatar spells.
    /// </summary>
    public enum BattlePhase
    {
        /// <summary>Deploying the squad. Nothing clashes yet; cards can be freely placed.</summary>
        Formation,

        /// <summary>Formation is locked. Lanes clash automatically each tick; the player's only
        /// input is casting Avatar spells.</summary>
        Combat,

        /// <summary>One Avatar has reached 0 Health.</summary>
        Resolved,
    }

    /// <summary>
    /// Everything about how one match ended, in one immutable value - the payload of
    /// BattleController.OnMatchCompleted. Top-level (not nested in BattleController) since this
    /// is meant to be the primary integration point a non-battle system reads, and a bare
    /// MyriadOfDragons.Battle.MatchResult is a cleaner reference for that than a nested type.
    ///
    /// Reports remaining HP alongside each side's maximum, not remaining alone - a raw number
    /// means nothing without it: Avatar HP pools scale with Empire progression (100 to 540+, see
    /// PlayerEmpireData), so "40 HP remaining" describes a near-death Avatar at the starting
    /// profile and a comfortable lead at the max one. PlayerHealthFraction/EnemyHealthFraction
    /// are provided for the common case that only cares about the proportion.
    /// </summary>
    public readonly struct MatchResult
    {
        public readonly bool IsVictory;

        /// <summary>How many combat ticks the match ran for - named Ticks, not Turns, to match
        /// this game's own vocabulary (BattleController.TickCount, the "Clash N/12" HUD text).
        /// There is no turn-by-turn play here; combat auto-advances on a timer, so "turns" would
        /// describe a mechanic this game doesn't have.</summary>
        public readonly int TicksTaken;

        public readonly int PlayerHealthRemaining;
        public readonly int PlayerMaxHealth;
        public readonly int EnemyHealthRemaining;
        public readonly int EnemyMaxHealth;

        /// <summary>
        /// Human-readable explanation of how the match ended - the same text
        /// BattleController.OutcomeReason already carries, included here so a consumer of this
        /// event doesn't also need a live reference back into BattleController to explain the
        /// result.
        ///
        /// Empty for a straightforward knockout (an Avatar hitting 0 HP mid-combat) - that is the
        /// existing, intentional behaviour of OutcomeReason itself, not something new introduced
        /// by this struct: it is only ever populated for a tick-cap decision, where the reason
        /// genuinely needs explaining (nobody actually fell). GameBootstrap's own result screen
        /// already supplies a generic "VICTORY/DEFEAT" fallback when this is empty; a consumer
        /// of this event should do the same rather than assume it is always populated.
        /// </summary>
        public readonly string OutcomeReason;

        public MatchResult(bool isVictory, int ticksTaken, int playerHealthRemaining, int playerMaxHealth,
            int enemyHealthRemaining, int enemyMaxHealth, string outcomeReason)
        {
            IsVictory = isVictory;
            TicksTaken = ticksTaken;
            PlayerHealthRemaining = playerHealthRemaining;
            PlayerMaxHealth = playerMaxHealth;
            EnemyHealthRemaining = enemyHealthRemaining;
            EnemyMaxHealth = enemyMaxHealth;
            OutcomeReason = outcomeReason ?? string.Empty;
        }

        public float PlayerHealthFraction => PlayerMaxHealth > 0 ? (float)PlayerHealthRemaining / PlayerMaxHealth : 0f;
        public float EnemyHealthFraction => EnemyMaxHealth > 0 ? (float)EnemyHealthRemaining / EnemyMaxHealth : 0f;
    }

    /// <summary>
    /// Orchestrates one match: setup, the Formation -> Combat -> Resolved phase flow, playing
    /// cards, spell casting, and triggering resolution. No UI or AI here - a scene wires a UI
    /// layer and an opponent-decision source on top of this.
    /// </summary>
    public class BattleController : MonoBehaviour
    {
        private readonly List<BattleDeploymentRecord> _playerDeployments =
            new List<BattleDeploymentRecord>();

        /// <summary>
        /// Every unit the PLAYER deployed this match, in order, with the tick it landed on.
        ///
        /// Exists for the Solo Circuit's Formation Trial, which must judge what was deployed over
        /// the whole battle rather than what survived it. Deliberately append-only and never
        /// cleared mid-match - see the note in TryPlayCard.
        /// </summary>
        public IReadOnlyList<BattleDeploymentRecord> PlayerDeployments => _playerDeployments;

        public PlayerBattleState PlayerState { get; private set; }
        public PlayerBattleState EnemyState { get; private set; }

        public BattlePhase Phase { get; private set; } = BattlePhase.Formation;

        /// <summary>True once a LIVE fight was abandoned (the player left Battle mid-Combat). A new
        /// member, not a change to Phase/MatchResult/OnMatchCompleted: an abandoned fight is not a
        /// win or a loss, so it must never advance, cast, or report a result - even if a stale timer
        /// or late callback still holds a reference to this controller. Cleared by StartMatch.</summary>
        public bool IsAbandoned { get; private set; }

        /// <summary>Marks a live Combat as abandoned. Idempotent, and a no-op outside Combat
        /// (Formation has no ticks to stop; Resolved already reported its one result).</summary>
        public void AbandonMatch()
        {
            if (Phase == BattlePhase.Combat) IsAbandoned = true;
        }

        /// <summary>
        /// Player's spell energy during Combat. Accrues per *tick* rather than per frame - the
        /// obvious per-frame version (`energy += rate * Time.deltaTime` rounded to int) rounds
        /// a 5/sec rate to 0 every single frame at 60fps and never accrues anything at all, and
        /// a float timer couldn't be exercised by the EditMode test suite either way.
        /// </summary>
        public int Energy { get; private set; }
        public int EnemyEnergy { get; private set; }
        public int MaxEnergy { get; private set; } = 100;
        public int EnergyPerTick { get; private set; } = 18;

        /// <summary>
        /// Tutorial-only: directly sets Energy for the scripted Chapter 1 spell lesson, which
        /// must let the player cast the one approved spell right after the first combat exchange
        /// rather than waiting through several real ticks to accrue enough naturally. Not called
        /// from any normal-match code path - GameBootstrap gates every call site on
        /// IsTutorialMatch. Does not touch MaxEnergy, EnergyPerTick, or any other rule.
        /// </summary>
        public void SetEnergyForTests(int energy) { if (BattleRules.V2Rules) return; Energy = Math.Min(MaxEnergy, Math.Max(0, energy)); }      // P2411 / P2433: a TEST hook only (no game code calls it: the tutorial grant is gone); neutral under the V2 rules (spells cost no Energy there)

        /// <summary>EditMode-only hook for AI spell tests.</summary>
        public void SetEnemyEnergyForTests(int energy) => EnemyEnergy = Math.Min(MaxEnergy, Math.Max(0, energy));

        /// <summary>
        /// Energy each living Back-lane card adds per clash.
        ///
        /// The Back lane previously did nothing at all: Front grants +1 Attack, Middle grants +1
        /// Health, and Back granted neither - only a niche draw hook for Strategist and Perfect.
        /// It existed as overflow space. This gives it the "engine" role without inventing a
        /// second economy: Back cards still fight like any others, they simply trade a stat
        /// bonus for spell tempo. Three of them take regen from 18 to 24, which is a real
        /// difference without being able to run away with a match.
        /// </summary>
        public const int BackLaneEnergyPerCard = 2;

        /// <summary>P2413 (Battle V2): the Resource a side gains at the end of a clash: BackLaneResourcePerClash while at least one of its Back-lane cards is alive (a total per side), else 0. Always 0 outside V2.</summary>
        public static float BackLaneResourceIncome(PlayerBattleState side) =>
            BattleRules.V2Rules && side != null && side.Lanes[Lane.Back].Cards.Any(c => c.IsAlive) ? BattleRules.BackLaneResourcePerClash : 0f;
        /// <summary>HUD data (no UI): the Back-lane Resource income each side is earning per clash right now, and each side's exact Resource (the whole part is what deployments read).</summary>
        public float PlayerBackLaneIncome => BackLaneResourceIncome(PlayerState);
        public float EnemyBackLaneIncome => BackLaneResourceIncome(EnemyState);
        public double PlayerResourceExact => PlayerState != null ? PlayerState.ResourceExact : 0.0;
        public double EnemyResourceExact => EnemyState != null ? EnemyState.ResourceExact : 0.0;

        public static int BackLaneEnergy(PlayerBattleState side) =>
            side.Lanes[Lane.Back].Cards.Count(c => c.IsAlive) * BackLaneEnergyPerCard;

        /// <summary>How many combat ticks have resolved. Drives spell cooldowns.</summary>
        public int TickCount { get; private set; }

        /// <summary>
        /// Hard cap on combat length. Without this a match can hang forever: once both squads
        /// wipe each other out, every lane is empty, total Attack on both sides is 0, and no
        /// further damage is possible - the fight simply never ends. That exact state was hit in
        /// play ("all the cards went missing... the health does not move"), with both boards
        /// empty at Clash 7 and both Avatars stuck above half HP.
        /// </summary>
        public static int MaxCombatTicks => BattleRules.HardCap;      // CR-1650: 12, or 28 with the adaptive-length profile (flag adaptive_enemy_hp)

        /// <summary>
        /// SPELL_CATALOG_v1.md §2 "Direct-strike safety rule": an AvatarStrike spell cannot be
        /// cast before combat tick/clash 3 - it prevents a direct spell from ending an early fight
        /// before lane counterplay exists. Applies uniformly to every AvatarStrike spell (Divine
        /// Bolt included, not just the later-added Sun Lance/Stone Judgment) and to both the
        /// player and the mirrored PvE cast path, since the catalog's own AI policy section
        /// states the AI gets "the same...tick-3 direct-strike gate as the player" once it casts.
        /// </summary>
        public const int MinimumCombatTickForAvatarStrike = 3;

        /// <summary>
        /// Ticks on which the reinforcement window opens. Cards left in hand after formation -
        /// and leftover Resource - had no use whatsoever once the fight began; these windows are
        /// what give both of them a purpose. Deliberately gated to specific ticks rather than
        /// always-open: a player who can top up a lane every single tick can chump-block
        /// indefinitely, which is the stalling problem the round cap exists to prevent.
        /// </summary>
        public static int[] ReinforcementTicks => BattleRules.ReinforcementTicks;      // P2410: 4 and 8 (tutorial, classic) or 4, 12, 20, 28, 36 (Battle V2)

        /// <summary>CR-78: true once the player has cast this combat tick (the per-tick cast limit), so the UI can say why a second cast is refused.</summary>
        public bool PlayerCastThisTick => TickCount == _lastSuccessfulPlayerCastTick;

        public bool IsReinforcementWindowOpen =>
            Phase == BattlePhase.Combat && System.Array.IndexOf(ReinforcementTicks, TickCount) >= 0;

        /// <summary>Set when a match ends on the tick cap rather than by an Avatar dying, so the
        /// result screen can explain *why* it ended.</summary>
        public string OutcomeReason { get; private set; } = string.Empty;

        public List<AvatarSpell> Spellbook { get; private set; } = new List<AvatarSpell>();
        public List<AvatarSpell> EnemySpellbook { get; private set; } = new List<AvatarSpell>();

        /// <summary>
        /// Mirrored enemy spell casting (Option B) — PvE production only.
        /// Defaults false on every StartMatch so EditMode isolation / balance sims never get surprise casts.
        /// Production enables via <see cref="EnableMirroredEnemySpellsForPvE"/> after StartMatch.
        /// </summary>
        public bool MirroredEnemySpellsEnabled { get; private set; }

        /// <summary>Production (Option B): enable mirrored enemy spells for normal/Campaign PvE. Not used by tutorial.</summary>
        public void EnableMirroredEnemySpellsForPvE() => MirroredEnemySpellsEnabled = true;

        /// <summary>CR-1988 (r6): the tutorial exception. The enemy Firestorm of Campaign stages 1-1..1-3 keeps its authored 4 damage on units (every other spell damage, heal and shield is multiplied like card Health). Replaces only the enemy's Firestorm entries; the player's spells are never touched.</summary>
        public void UseUnscaledEnemyFirestorm()
        {
            for (int i = 0; i < EnemySpellbook.Count; i++)
                if (EnemySpellbook[i] != null && EnemySpellbook[i].EnglishName == "Firestorm" && !EnemySpellbook[i].UnitEffectUnscaled) EnemySpellbook[i] = EnemySpellbook[i].AsUnscaledUnitEffect();
        }

        // ---------- CR-1988 (r6): the enemy trickle ----------

        /// <summary>The enemy reinforcement schedule of this match (empty = none = today). Set after StartMatch; StartMatch clears it.</summary>
        public TrickleSchedule TrickleSchedule { get; private set; } = new TrickleSchedule();
        private TrickleState _trickleState = EnemyTrickle.NewState();
        public int TrickleApplied => _trickleState.Applied;
        public int TrickleDropped => _trickleState.Dropped;
        /// <summary>How an arrival's card id becomes a Card (default: the CardDatabase; tests and the replay runner may set their own).</summary>
        public Func<string, Card> TrickleCardResolver { get; set; }
        /// <summary>Raised after an enemy unit arrives mid-fight (presentation: the arrival effect). Never changes a rule.</summary>
        public event Action<BattleCardInstance, Lane> OnEnemyArrival;

        public void SetTrickleSchedule(TrickleSchedule schedule) { TrickleSchedule = schedule ?? new TrickleSchedule(); _trickleState = EnemyTrickle.NewState(); }

        /// <summary>An enemy unit joins the board mid-fight: no Resource check or cost, the lane bonuses of a normal play, the enemy skill level; NO class hook (nothing is drawn or gained) and NO synergy recompute (D3).</summary>
        public BattleCardInstance ArriveEnemyUnit(Card card, Lane lane)
        {
            if (card == null || !EnemyState.Lanes[lane].HasRoomFor(card)) return null;
            int attackBonus = lane == Lane.Front ? FrontLaneAttackBonus : 0;
            int healthBonus = lane == Lane.Middle ? MiddleLaneHealthBonus : 0;
            (int enemyCardLevel, int enemySkill) = EnemyUnitLevels();
            var instance = new BattleCardInstance(card, false, attackBonus, healthBonus, enemyCardLevel, enemySkill);
            EnemyState.Lanes[lane].Cards.Add(instance);
            OnEnemyArrival?.Invoke(instance, lane);
            return instance;
        }

        /// <summary>Skills V2 pool effects at the start of a clash: the Strategist Resource at an OPEN reinforcement window (both sides) and the Perfect Energy (both sides, capped at 100). No-ops with the card_skills flag off (no unit carries a skills V2 budget).</summary>
        private void ApplySkillsV2PoolEffects()
        {
            if (!MyriadOfDragons.Cards.CardSkillCatalog.Enabled) return;
            if (System.Array.IndexOf(ReinforcementTicks, TickCount) >= 0)
            {
                SkillsV2Effects.ApplyStrategistWindow(PlayerState, TickCount); SkillsV2Effects.ApplyStrategistWindow(EnemyState, TickCount);
            }
            if (BattleRules.V2Rules)
            {
                // P2422 (BS P2419): under Battle V2 the Perfect skill grants +2 Resource per valid trigger, at most +2 per side per battle (a per-side counter, new each battle), never above the Resource cap
                SkillsV2Effects.PerfectResourceGrant(PlayerState, SkillsV2Effects.PerfectTriggers(PlayerState));
                SkillsV2Effects.PerfectResourceGrant(EnemyState, SkillsV2Effects.PerfectTriggers(EnemyState));
                return;      // P2411: no Energy pool under Battle V2
            }
            Energy = SkillsV2Effects.AddCapped(Energy, SkillsV2Effects.PerfectEnergyGain(PlayerState), MaxEnergy);
            EnemyEnergy = SkillsV2Effects.AddCapped(EnemyEnergy, SkillsV2Effects.PerfectEnergyGain(EnemyState), MaxEnergy);
        }

        private void ApplyEnemyTrickle()
        {
            if (TrickleSchedule == null || (TrickleSchedule.IsEmpty && _trickleState.Deferred.Count == 0)) return;
            Func<string, Card> resolve = TrickleCardResolver ?? (id => CardDatabase.Instance != null ? CardDatabase.Instance.GetCard(id) : null);
            foreach (TrickleArrival a in EnemyTrickle.Step(TrickleSchedule, _trickleState, TickCount, resolve, (lane, slots) => EnemyState.Lanes[lane].FreeSlots >= slots, EnemyTrickle.DefaultMaxDeferClashes, !EnemyState.HasLivingCards))
                ArriveEnemyUnit(a.Card, a.Lane);
        }

        /// <summary>The stage ids whose enemy Firestorm is not multiplied.</summary>
        public static bool IsUnscaledFirestormStage(string stageId) => stageId == "1-1" || stageId == "1-2" || stageId == "1-3";

        /// <summary>EditMode-only: opt in/out for AI spell unit tests. Never call from production.</summary>
        public void SetMirroredEnemySpellsEnabledForTests(bool enabled) => MirroredEnemySpellsEnabled = enabled;

        /// <summary>AI Spell Cast Probability Gate (LOCKED 2026-08-24): "match-seeded RNG,
        /// reproducible." The seed actually used this match - either the caller's own StartMatch
        /// rngSeed, or (when omitted) one generated fresh here and exposed so a caller that wants
        /// reproducibility can still record and replay it.</summary>
        public int MatchRngSeed { get; private set; }

        /// <summary>CR-1700: card id to (card level, skill level) for the player's cards; null = not supplied (every skill at its base). Set by the match owner (GameBootstrap) from the save; read only when the card_skills flag is on.</summary>
        public Func<string, (int cardLevel, int skillLevel)> PlayerCardLevels;
        /// <summary>CR-1711: the skill level of the enemy's cards (its chapter, 1-3); its skills are always unlocked. 0 = not supplied (skill level 1).</summary>
        public int EnemySkillLevel;

        /// <summary>
        /// CR-1988 (P2136): the card level and skill level an ENEMY unit is built with. Never gated (card level 0 = not supplied) at the stage's skill level; with skills ON and the stage level 0 the unit is built at card level 1, below every unlock level, so it has NO skill (trickle arrivals included).
        /// With the card_skills flag off the level means nothing and the unit is built as before.
        /// </summary>
        private (int cardLevel, int skillLevel) EnemyUnitLevels() => MyriadOfDragons.Cards.CardSkillCatalog.Enabled && EnemySkillLevel <= 0 ? (1, 1) : (0, System.Math.Max(1, EnemySkillLevel));

        /// <summary>CR-1650: the seed the PLAYER deck was shuffled with (the enemy deck uses a seed derived from it). Fixed when the match is created, before any hand is seen.</summary>
        public int MatchShuffleSeed { get; private set; }

        public readonly struct Placement { public readonly string CardId; public readonly Lane Lane; public readonly bool Player; public Placement(string cardId, Lane lane, bool player) { CardId = cardId; Lane = lane; Player = player; } }
        private readonly List<Placement> _placements = new List<Placement>();
        /// <summary>CR-1650: every card placed during Formation, both sides, in the order it was placed (a recalled card is removed again): what an adaptive dry run replays.</summary>
        public IReadOnlyList<Placement> FormationPlacements => _placements;

        /// <summary>The AI's own real difficulty tier for this match, as passed to StartMatch's
        /// enemyTier parameter. Null for legacy callers that don't supply one (mirrored-loadout
        /// mode) - drives the tier-specific cast gate below.</summary>
        public AIDifficultyTier? EnemyDifficultyTier { get; private set; }

        private System.Random _aiSpellCastRng;

        /// <summary>EditMode-only sticky seed. Null in production, always - when it is null this
        /// type behaves exactly as before. Set by SetAiSpellCastRngSeedForTests so the pinned seed
        /// SURVIVES later StartMatch calls on this same controller: StartMatch otherwise rebuilds
        /// _aiSpellCastRng from a fresh Guid every call, so a test that replays matches (Play Again,
        /// a stage-by-stage unlock chain) silently went non-deterministic after the first match.
        /// Two separate per-file test-side pin passes each missed a code path before this existed;
        /// keeping the invariant here means a new call site cannot reintroduce the flake.</summary>
        private int? _aiSpellCastSeedOverrideForTests;

        /// <summary>AI Spell Cast Probability Gate (LOCKED 2026-08-24): "roll once (match-seeded
        /// RNG, reproducible) - 40% cast, 60% deliberate pass... no roll if no valid candidate."
        /// Only AISpellCaster.TryCastDuringCombatTick calls this, and only after it already has a
        /// legal candidate - §5's own tactical clauses still gate WHETHER a cast is a legal
        /// candidate at all (quality); this gates whether a legal candidate is actually taken
        /// (frequency). Applies to all 5 AIDifficultyTier bands equally - HP/Resource scaling
        /// stays the only difficulty lever, cast frequency is not a second hidden tier multiplier.</summary>
        /// <summary>Tier-specific gates (LOCKED 2026-08-24, GPT's "structural, not a single bad
        /// percentage" call): a flat 40% or 60% couldn't satisfy all 3 measured tiers at once -
        /// Apprentice stayed below the cast floor even at 60% (its stage-authored spell pool has
        /// fewer legal opportunities, so it needs a higher opportunity-USE rate to reach the same
        /// ordinary activity), while Novice/VeteranPlus were already too strong at 60%. Master/
        /// Titan retain the original 40% - never separately measured by the matrix (VeteranPlus
        /// stands in for Veteran specifically), so left unchanged pending real measurement rather
        /// than guessed. No tier supplied (legacy/mirrored-loadout callers) keeps the original flat
        /// 40%, unchanged, matching "every pre-existing caller keeps old behaviour."</summary>
        public bool RollAiSpellCastProbabilityGate()
        {
            if (_forceAiSpellCastGateAlwaysPassForTests) return true;
            double roll = _aiSpellCastRng.NextDouble();
            if (_forceAiSpellCastGateAlwaysFailForTests) return false; // still draws above - see SetForceAiSpellCastGateAlwaysFailForTests.
            return roll < NonAvatarStrikeGateProbability(EnemyDifficultyTier);
        }

        private bool _forceAiSpellCastGateAlwaysPassForTests;
        private bool _forceAiSpellCastGateAlwaysFailForTests;
        private bool _shadowModeSuppressEnemySpellEffectForTests;

        /// <summary>EditMode-only test seam (diagnose-before-tune, LOCKED 2026-08-25): forces the
        /// ordinary-spell probability gate to always FAIL - the "AI decision loop active but
        /// casting forcibly disabled" control condition (distinct from EnableMirroredEnemySpellsForPvE
        /// simply not being called at all, which skips the decision loop and RNG draw entirely).
        /// Still draws from _aiSpellCastRng exactly as a real roll would, so this isolates "does
        /// merely running the decision loop + consuming a roll (without ever actually casting)
        /// perturb anything" from "does having spells enabled at all perturb anything." Defaults
        /// to false; a real match never sets this.</summary>
        public void SetForceAiSpellCastGateAlwaysFailForTests(bool forceAlwaysFail) =>
            _forceAiSpellCastGateAlwaysFailForTests = forceAlwaysFail;

        /// <summary>EditMode-only test seam (diagnose-before-tune, LOCKED 2026-08-25): forces the
        /// ordinary-spell probability gate above to always pass, for measuring the theoretical
        /// ceiling at 100% ordinary-spell roll - candidate availability/cooldown/energy/target
        /// constraints still apply exactly as in a real match (this only removes the frequency
        /// roll, not the §5 tactical candidacy checks). Does not affect
        /// RollAvatarStrikeCommitmentGate - AvatarStrike opportunity counting is unaffected.
        /// Defaults to false; a real match never sets this.</summary>
        public void SetForceAiSpellCastGateAlwaysPassForTests(bool forceAlwaysPass) =>
            _forceAiSpellCastGateAlwaysPassForTests = forceAlwaysPass;

        /// <summary>EditMode-only test seam (diagnose-before-tune, shadow/no-op control per GPT's
        /// any-cast root-cause protocol): when set, TryCastEnemySpell runs its entire real path
        /// unchanged - candidate selection, gate roll, Energy spend, cooldown, and the
        /// SpellCastLog entry all happen exactly as a real cast would - EXCEPT the call into
        /// spell.Cast(...) that actually resolves the battlefield effect (lane damage/heal/buff/
        /// reposition/silence) is skipped. Deliberately NOT a pre-recorded trace replay: the AI's
        /// own live decision loop keeps running every tick against whatever state actually exists,
        /// so if the AI selects a different spell/lane on a later tick than an unsuppressed run
        /// would have (because the earlier suppressed effect never happened), that is real,
        /// expected data - the diagnostic compares this run's own ticks against baseline, not
        /// against another run's exact cast trace. Isolates "is the observed tick elongation the
        /// spell's genuine gameplay effect" from "is it something in the AI's own cast-selection/
        /// bookkeeping mechanics" (GPT's explicit distinction - a forced-no-cast control changes
        /// the cast SCHEDULE arbitrarily and would confound the two; this does not, since a legal
        /// cast is still genuinely selected and its energy/cooldown bookkeeping still genuinely
        /// mutates). Defaults to false; a real match never sets this.</summary>
        public void SetShadowModeSuppressEnemySpellEffectForTests(bool suppressEffect) =>
            _shadowModeSuppressEnemySpellEffectForTests = suppressEffect;

        /// <summary>EditMode-only test seam (spell-removal ablation, LOCKED, grew out of facfe8a's
        /// real bug: passing StartMatch a null enemyTier to make equippedSpellIds resolve for the
        /// enemy also nulls EnemyDifficultyTier, which silently changes the AI's own cast-
        /// probability gate to the tier-agnostic default instead of the real tier's - a second,
        /// separate confound on top of the one being fixed). Call StartMatch with the REAL
        /// enemyTier (so EnemyDifficultyTier/gate probability stay genuine), then call this to
        /// overwrite EnemySpellbook with a custom loadout (e.g. "real tier loadout minus one
        /// spell") - the tier's own frequency/behavior stays authentic, only the spell list
        /// changes. A real match never calls this.</summary>
        public void SetEnemySpellbookForTests(List<AvatarSpell> spellbook) => EnemySpellbook = spellbook;

        private static double NonAvatarStrikeGateProbability(AIDifficultyTier? tier) => tier switch
        {
            AIDifficultyTier.Novice => 0.45,
            AIDifficultyTier.Apprentice => 0.85,
            AIDifficultyTier.Veteran => 0.45,
            AIDifficultyTier.Master => 0.40,
            AIDifficultyTier.Titan => 0.40,
            _ => 0.40,
        };

        private bool _avatarStrikeCommitmentDecided;
        private bool _avatarStrikeCommitmentAllowed;

        /// <summary>AvatarStrike Once-Per-Match Commitment Throttle (LOCKED 2026-08-24, amends the
        /// gate above): AvatarStrike gets its own roll that REPLACES (does not stack with) the
        /// general 40/60 gate. Exactly one 10% commitment roll per match, taken the first time an
        /// AvatarStrike candidate is legal. Success = cast it. Failure = AvatarStrike stays
        /// disabled for the AI for the rest of the match - this method caches and returns that same
        /// decision on every later call this match rather than rolling again, so a fresh roll never
        /// approaches certainty over many ticks (GPT's own reasoning for why a once-per-match
        /// commitment is the real restraint, not a per-tick 10% chance).</summary>
        public bool RollAvatarStrikeCommitmentGate()
        {
            if (_avatarStrikeCommitmentDecided) return _avatarStrikeCommitmentAllowed;
            _avatarStrikeCommitmentDecided = true;
            if (_forceAiSpellCastGateAlwaysPassForTests) { _avatarStrikeCommitmentAllowed = true; return true; }
            double roll = _aiSpellCastRng.NextDouble();
            _avatarStrikeCommitmentAllowed = !_forceAiSpellCastGateAlwaysFailForTests && roll < 0.10;
            return _avatarStrikeCommitmentAllowed;
        }

        /// <summary>EditMode-only: re-seeds the probability gate's own RNG stream after StartMatch,
        /// for a test that needs a fully reproducible match (deck-shuffle seed alone does not pin
        /// this - it's an independent stream, matching the lock's "match-seeded... reproducible"
        /// intent for a caller that actually wants to replay one specific match). Never call from
        /// production - a real match's AI cast pattern should stay unpredictable.
        /// STICKY as of 2026-08-25: this also installs the seed as this controller's override, so it
        /// survives later StartMatch calls (Play Again, a stage-by-stage unlock chain) instead of
        /// pinning only the current match. Call ClearAiSpellCastRngSeedOverrideForTests to undo.</summary>
        public void SetAiSpellCastRngSeedForTests(int seed)
        {
            _aiSpellCastSeedOverrideForTests = seed;
            MatchRngSeed = seed;
            _aiSpellCastRng = new System.Random(seed);
            _avatarStrikeCommitmentDecided = false;
            _avatarStrikeCommitmentAllowed = false;
        }

        /// <summary>EditMode-only: drops the sticky seed set by SetAiSpellCastRngSeedForTests so
        /// later matches on this controller go back to fresh per-match randomness. Only needed by a
        /// test that deliberately wants unpredictability after pinning.</summary>
        public void ClearAiSpellCastRngSeedOverrideForTests() => _aiSpellCastSeedOverrideForTests = null;

        private readonly List<CombatTickRecord> _combatLedger = new List<CombatTickRecord>();

        /// <summary>Read-only, chronological record of every combat tick actually resolved this
        /// match - data foundation for a future hardcore combat-log UI, not a UI feature itself.
        /// Cleared by StartMatch, appended to once per AdvanceCombatTick call that resolves
        /// (never for a call outside Combat, which resolves nothing).</summary>
        public IReadOnlyList<CombatTickRecord> CombatLedger => _combatLedger;

        private readonly List<SpellCastRecord> _spellCastLog = new List<SpellCastRecord>();
        /// <summary>P2420: the per-battle measurement record for VS (clashes, watchable share, siege clashes, casts per spell, Avatar HP left, Resource at each window, damage per clash by lane and Avatar damage by kind). An observer only.</summary>
        public BattleMetrics Metrics { get; } = new BattleMetrics();

        /// <summary>Combat Tick Feed data (2026-08-22): read-only, chronological record of every
        /// spell actually cast this match (player or AI - the AI never casts today per MOS §6/§20,
        /// but this does not assume that stays true). Cleared by StartMatch, appended to only on a
        /// successful TryCastSpell - a rejected cast changes nothing and logs nothing.</summary>
        public IReadOnlyList<SpellCastRecord> SpellCastLog => _spellCastLog;

        /// <summary>Full 36-Spell Catalogue Diagnosis (LOCKED 2026-08-24): "max 1 successful cast
        /// per side per combat tick (player path currently has no equivalent guard to AI's -
        /// needs adding)". The AI already gets this for free structurally - AISpellCaster.
        /// TryCastDuringCombatTick is invoked at most once per AdvanceCombatTick and returns after
        /// its first successful cast - but the player path (TryCastSpell, driven by UI taps, not
        /// one call per tick) had no equivalent limit: nothing stopped tapping two different
        /// off-cooldown, affordable spells inside the same tick. -1 is never a valid TickCount (it
        /// starts at 0 pre-combat, increments to 1+ once real ticks resolve), so it always allows
        /// the very first cast of a match.</summary>
        private int _lastSuccessfulPlayerCastTick = -1;
        private int _lastSuccessfulEnemyCastTick = -1;

        public event Action<TurnResolutionResult> OnTurnResolved;
        public event Action<bool> OnMatchEnded; // argument: true if the player won

        /// <summary>
        /// Fires once, at the same moment OnMatchEnded does (a battle either resolves by a
        /// knockout or the tick cap - there is no other way out), carrying every fact about how
        /// it ended in one struct instead of a bare bool. Built for the battle/metagame split
        /// (2026-08-06): this is meant to be the seam a non-battle system (campaign map, rewards)
        /// consumes, without needing to reach into BattleController's live PlayerState/EnemyState
        /// at all.
        ///
        /// Deliberately does NOT include a reward amount (gold, XP, or otherwise). There is no
        /// economy in this project yet to source one from (see docs/Mechanics_Gap_Analysis.md,
        /// "Economy / items: STUB") - inventing a number here would mean the battle layer making
        /// a metagame balance decision it has no basis for. MatchResult reports what happened;
        /// deciding what that's worth belongs entirely to whichever system consumes this event.
        ///
        /// Fires at resolution, not on a later "return to city" UI action - it describes a battle
        /// fact (the match ended), which is true the moment it happens, not whenever a player
        /// later dismisses a results screen. A UI button re-firing a battle-logic event on click
        /// would be backwards: the event already carries everything a listener needs, so it can
        /// react immediately (e.g. computing a reward in the background) independent of when the
        /// player chooses to leave the screen. See GameBootstrap's "Return to City" button, which
        /// only hides the battle canvas locally and does not touch this event at all.
        /// </summary>
        public event Action<MatchResult> OnMatchCompleted;

        // Not private any more (Windstep/Seismic Swap, GPT spec LOCKED 2026-08-25): a unit that
        // changes lanes needs these same two numbers to recompute its lane bonus - see
        // RepositionRules.LaneAttackBonusFor/LaneHealthBonusFor, the only other reader.
        public const int FrontLaneAttackBonus = 1; // Part II §2.3
        public const int MiddleLaneHealthBonus = 1; // Part II §2.3

        // Hardcore-CCG rework (Part II §2.2): 1 card/turn from a small deck was too high-
        // variance to make Strategist/tutoring synergies reliable - Marvel Snap's 75%-of-deck-
        // seen consistency at a 12-card/6-turn ratio doesn't hold without this.
        private const int DrawsPerTurn = 2;

        /// <summary>
        /// Lets each side's match economy scale with its Empire progression (see
        /// PlayerEmpireData) instead of a single hardcoded value shared by everyone - a level-1
        /// and a leveled-up player should not play with the same resource cap or HP pool.
        /// A struct (not more StartMatch parameters) specifically so adding another per-side
        /// economy value later doesn't mean touching every StartMatch call site again.
        /// </summary>
        public readonly struct MatchEconomy
        {
            public readonly int ResourceCap;
            public readonly int Turn1Resource;
            public readonly int StartingAvatarHealth;

            public MatchEconomy(int resourceCap, int turn1Resource, int startingAvatarHealth)
            {
                ResourceCap = resourceCap;
                Turn1Resource = turn1Resource;
                StartingAvatarHealth = startingAvatarHealth;
            }
        }

        /// <summary>
        /// Spell-Book Acquisition + Ownership Sync (LOCKED 2026-08-24): battle start is real-only/
        /// validation-only for spell ownership - it NEVER mutates PlayerProfile (StartMatch takes
        /// no PlayerProfile at all, only the plain values it needs). The real flow is now
        /// ownedSpellIds -> equippedSpellIds (a subset, chosen by SpellLoadoutAutoEquip today since
        /// no manual-loadout UI exists yet - see that class's own doc comment) -> catalogue
        /// resolution, computed by the caller and handed in as equippedSpellIds; this method only
        /// resolves those ids into real AvatarSpell instances.
        ///
        /// avatarLevel/unlockedStageIds/equippedSpellIds all default to "fresh player, no chosen
        /// loadout" so every existing caller that doesn't pass real progress - every EditMode test,
        /// the scripted tutorial encounter which must stay on its fixed spell-lesson target - gets
        /// exactly the same spellbook as before: SpellLoadoutAutoEquip.AutoEquip(avatarLevel,
        /// unlockedStageIds) resolves those defaults to precisely the starter four, same order as
        /// CreateDefaultSpellbook() always returned. Only a caller that explicitly supplies a
        /// non-empty equippedSpellIds (see GameBootstrap.StartNewMatch, reading the real profile's
        /// equippedSpellIds) gets the new ownership-driven loadout.
        ///
        /// enemyTier: the AI's own real difficulty tier (SoloAIScalingSystem.AIDifficultyTier).
        /// When supplied, EnemySpellbook comes from AIEnemySpellbookResolver - a stage/archetype-
        /// authored loadout keyed on that tier - instead of mirroring the player's own
        /// equippedSpellIds/progression. Defaults to null so every existing caller keeps the old
        /// mirrored behaviour exactly.
        ///
        /// rngSeed: AI Spell Cast Probability Gate (LOCKED 2026-08-24)'s "match-seeded RNG,
        /// reproducible." When omitted, a fresh seed is generated and exposed via MatchRngSeed so a
        /// caller that wants reproducibility (e.g. a balance-simulation harness) can still record
        /// and replay the exact match it just ran.
        /// </summary>
        public void StartMatch(List<Card> playerDeck, List<Card> enemyDeck,
            MatchEconomy playerEconomy, MatchEconomy enemyEconomy,
            int avatarLevel = 1, IReadOnlyCollection<string> unlockedStageIds = null,
            IReadOnlyList<string> equippedSpellIds = null, AIDifficultyTier? enemyTier = null,
            int? rngSeed = null, int? shuffleSeed = null)
        {
            // CR-1650: the deck shuffles come from an explicit seed stored with the match (a fresh one when none is given), so an adaptive dry run can rebuild the exact same draw order
            MatchShuffleSeed = shuffleSeed ?? System.Guid.NewGuid().GetHashCode();
            PlayerState = new PlayerBattleState(playerDeck,
                playerEconomy.ResourceCap, playerEconomy.Turn1Resource, playerEconomy.StartingAvatarHealth, MatchShuffleSeed);
            EnemyState = new PlayerBattleState(enemyDeck,
                enemyEconomy.ResourceCap, enemyEconomy.Turn1Resource, enemyEconomy.StartingAvatarHealth, unchecked(MatchShuffleSeed * 31 + 17));
            _placements.Clear();

            // Explicit rngSeed wins; then any EditMode sticky test seed; otherwise a fresh Guid
            // exactly as before. Production never sets the override, so behaviour is unchanged.
            MatchRngSeed = rngSeed ?? _aiSpellCastSeedOverrideForTests ?? System.Guid.NewGuid().GetHashCode();
            _aiSpellCastRng = new System.Random(MatchRngSeed);
            _avatarStrikeCommitmentDecided = false;
            _avatarStrikeCommitmentAllowed = false;

            // Cleared per match, not per tick: the Formation Trial judges the WHOLE battle, and a
            // log carried over from the previous match would fail the next one for units the
            // player never deployed in it.
            _playerDeployments.Clear();

            Phase = BattlePhase.Formation;
            MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.FormationOpen);
            IsAbandoned = false;
            TickCount = 0;
            Energy = 0;
            EnemyEnergy = 0;
            Spellbook = ResolveMatchSpellbook(equippedSpellIds, avatarLevel, unlockedStageIds);
            // Closes the "AI mirrors the player's own loadout" gap (see
            // AIEnemySpellbookResolver's own doc comment for the real design behind this): when a
            // caller supplies the AI's own real difficulty tier, the enemy gets a tier-authored
            // loadout instead of reading the player's equippedSpellIds/progression. enemyTier
            // defaults to null so every pre-existing caller (every test, the scripted tutorial)
            // keeps the exact old mirrored behaviour unchanged.
            EnemySpellbook = enemyTier.HasValue
                ? AIEnemySpellbookResolver.ResolveSpellbook(enemyTier.Value)
                : ResolveMatchSpellbook(equippedSpellIds, avatarLevel, unlockedStageIds);
            EnemyDifficultyTier = enemyTier;
            MirroredEnemySpellsEnabled = false;
            TrickleSchedule = new TrickleSchedule(); _trickleState = EnemyTrickle.NewState();      // CR-1988
            _combatLedger.Clear();
            _spellCastLog.Clear();
            Metrics.BeginMatch(BattleRules.ReinforcementTicks, MaxCombatTicks);      // P2420
            EndedBySiege = false; EndedByFinalSiege = false;
            _lastSuccessfulPlayerCastTick = -1;
            _lastSuccessfulEnemyCastTick = -1;

            BeginTurn();
        }

        /// <summary>ownedSpellIds -> equippedSpellIds (subset) -> catalogue resolution, the
        /// second half of that pipeline. equippedSpellIds is resolved against the full catalog
        /// (19 as of Wave 2, AvatarSpell.CreateCatalog) by id (AvatarSpell.Id, not display Name);
        /// an id that doesn't resolve is skipped rather than crashing the match over a stale/
        /// corrupt saved id. Falls back to the old avatarLevel/unlockedStageIds-driven
        /// SpellLoadoutAutoEquip path when no non-empty equippedSpellIds is supplied, preserving
        /// every pre-existing caller's exact behaviour.</summary>
        private static List<AvatarSpell> ResolveMatchSpellbook(
            IReadOnlyList<string> equippedSpellIds, int avatarLevel, IReadOnlyCollection<string> unlockedStageIds)
        {
            if (equippedSpellIds != null && equippedSpellIds.Count > 0)
            {
                List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
                var resolved = new List<AvatarSpell>();
                foreach (string id in equippedSpellIds)
                {
                    AvatarSpell spell = catalog.FirstOrDefault(s => s.Id == id);
                    if (spell != null) resolved.Add(spell);
                }
                if (resolved.Count > 0) return resolved;
            }

            return SpellLoadoutAutoEquip.AutoEquipEngineDefault(avatarLevel, unlockedStageIds);      // P2385: the engine default is unchanged; the profile's 1-slot rule is applied by GameBootstrap before the match starts
        }

        public void BeginTurn()
        {
            for (int i = 0; i < DrawsPerTurn; i++)
            {
                PlayerState.DrawCard();
                EnemyState.DrawCard();
            }
            PlayerState.GainResourceForTurn();
            EnemyState.GainResourceForTurn();
        }

        // ---------- Formation phase ----------

        /// <summary>
        /// Deals the whole formation hand at once, so the squad can be built in a single sitting
        /// instead of two cards per turn over a dozen turns. Drawn up to the number of board
        /// slots that exist (3 lanes x MaxSlots), since nothing beyond that can be deployed
        /// anyway - a bigger hand would just be cards you cannot use.
        /// </summary>
        public void DealFormationHand(PlayerBattleState side)
        {
            int boardCapacity = 3 * LaneState.MaxSlots;
            while (side.Hand.Count < boardCapacity && side.DrawPile.Count > 0)
            {
                side.DrawCard();
            }
        }

        /// <summary>
        /// Locks the formation in and starts automated combat. Returns false if the player has
        /// deployed nothing at all - starting a fight with an empty board is never an intended
        /// action, only an accidental one.
        /// </summary>
        public bool ConfirmFormation()
        {
            if (Phase != BattlePhase.Formation) return false;

            bool anyDeployed = PlayerState.Lanes.Values.Any(l => l.Cards.Count > 0);
            if (!anyDeployed) return false;

            // Formation synergy is resolved once, here, rather than continuously: the squad is
            // locked from this moment on, so the bonus can't drift, and applying it at lock-in
            // means a unit that dies mid-fight doesn't retroactively weaken its surviving
            // squadmates (which would make the bonus feel like it was being taken away).
            PlayerSynergy = ApplySynergy(PlayerState);
            EnemySynergy = ApplySynergy(EnemyState);

            Phase = BattlePhase.Combat;
            MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.FormationConfirm);
            return true;
        }

        /// <summary>The formation bonus each side earned when its squad locked in - exposed so
        /// the HUD can show the player what their composition actually bought them.</summary>
        public SynergyBonus PlayerSynergy { get; private set; } = SynergyBonus.None;
        public SynergyBonus EnemySynergy { get; private set; } = SynergyBonus.None;

        private static SynergyBonus ApplySynergy(PlayerBattleState side)
        {
            List<Card> deployed = side.Lanes.Values
                .SelectMany(l => l.Cards)
                .Select(c => c.Definition)
                .ToList();

            SynergyBonus bonus = FormationSynergy.Calculate(deployed);
            if (!bonus.HasAny) return bonus;

            foreach (BattleCardInstance unit in side.Lanes.Values.SelectMany(l => l.Cards))
            {
                unit.BuffAttack(bonus.AttackBonus);
                unit.BuffMaxHealth(bonus.HealthBonus);
            }

            return bonus;
        }

        /// <summary>
        /// Takes a card back out of a lane during Formation, refunding its Resource and putting
        /// the card back in hand.
        ///
        /// Required by the lane picker: a deployment UI you can't undo isn't a picker, it's a
        /// one-way commit, and the whole point of choosing a lane's three cards together is
        /// being able to swap one out while comparing them. Formation only - once combat starts
        /// the squad is locked, which is what makes the reinforcement windows meaningful.
        /// </summary>
        public bool TryRecallCard(Lane lane, int slotIndex)
        {
            if (Phase != BattlePhase.Formation) return false;

            LaneState laneState = PlayerState.Lanes[lane];
            if (slotIndex < 0 || slotIndex >= laneState.Cards.Count) return false;

            BattleCardInstance instance = laneState.Cards[slotIndex];
            laneState.Cards.RemoveAt(slotIndex);

            // Refund from the definition's cost, not the instance's live stats - lane bonuses
            // change Attack/Health but never what the card cost to play.
            PlayerState.Resource = Math.Min(PlayerState.ResourceCap,
                PlayerState.Resource + instance.Definition.ResourceCost);
            PlayerState.Hand.Add(instance.Definition);
            for (int pi = _placements.Count - 1; pi >= 0; pi--) if (_placements[pi].Player && _placements[pi].Lane == lane && _placements[pi].CardId == instance.Definition.Id) { _placements.RemoveAt(pi); break; }      // CR-1650

            // Note: an on-play class hook that already fired (Strategist's draw) is deliberately
            // NOT undone. Un-drawing a card would mean deciding which card to put back and in
            // what order, and a player who recalls a Strategist to try a different lane hasn't
            // done anything abusive - the draw was earned by the play.
            return true;
        }

        // ---------- Combat phase ----------

        /// <summary>
        /// Advances combat by one tick: energy accrues, spell cooldowns count down, and both
        /// sides' lanes clash. This is the whole combat loop, exposed as a plain method rather
        /// than being driven from inside Update() so the EditMode test suite can step a battle
        /// deterministically - a real fight can be simulated tick by tick with no Play Mode.
        /// The scene layer just calls this on a timer.
        /// </summary>
        public TurnResolutionResult AdvanceCombatTick()
        {
            if (Phase != BattlePhase.Combat || IsAbandoned) return default;

            TickCount++;
            if (TickCount == 1) MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.BattleStart);
            ApplySkillsV2PoolEffects();      // CR-1988 (P1991 S6, S7): Strategist at an open window, Perfect each clash (card_skills flag on)
            if (IsReinforcementWindowOpen) Metrics.WindowOpened(TickCount, PlayerState.Resource, EnemyState.Resource);      // P2420: each side's Resource at the window
            if (!BattleRules.V2Rules)      // P2411: the Energy pool (and the Back lane's Energy) does not run under Battle V2; the Back lane's Resource rule is phase C3
            {
                Energy = Math.Min(MaxEnergy, Energy + EnergyPerTick + BackLaneEnergy(PlayerState));
                EnemyEnergy = Math.Min(MaxEnergy, EnemyEnergy + EnergyPerTick + BackLaneEnergy(EnemyState));
            }
            foreach (AvatarSpell spell in Spellbook)
            {
                spell.TickCooldown();
            }

            foreach (AvatarSpell spell in EnemySpellbook)
            {
                spell.TickCooldown();
            }

            if (MirroredEnemySpellsEnabled)
                AISpellCaster.TryCastDuringCombatTick(this);

            // CR-78 B1: an enemy spell that killed the player's Avatar has already set Resolved and raised the match end once; resolving the lanes now would raise it a second time.
            if (Phase != BattlePhase.Combat)
                return new TurnResolutionResult { LaneResults = new List<LaneClashResult>(), SideADefeated = PlayerState.IsDefeated, SideBDefeated = EnemyState.IsDefeated };

            ApplyEnemyTrickle();      // CR-1988 (r6): the enemy reinforcements due at this clash fight in it

            TurnResolutionResult result = ResolveTurnAndAdvance(TickCount);
            if (BattleRules.V2Rules && Phase == BattlePhase.Combat)      // P2413: the Back lane's Resource at the END of the clash (after this clash's deaths), a total per side, never above the Resource cap
            {
                PlayerState.AddResourceIncome(BackLaneResourceIncome(PlayerState));
                EnemyState.AddResourceIncome(BackLaneResourceIncome(EnemyState));
            }
            if (result.LaneResults != null && result.LaneResults.Count > 0) MyriadOfDragons.Metagame.FunnelTelemetryServices.Record(MyriadOfDragons.Metagame.FunnelSteps.FirstClashResolved);

            // One ledger entry per actually-resolved tick - AvatarHealth on both sides is already
            // post-damage here, since LaneBattleResolver.ResolveTurn (called inside
            // ResolveTurnAndAdvance above) mutates it before returning.
            _combatLedger.Add(new CombatTickRecord(
                tickNumber: TickCount,
                damageToPlayerAvatar: result.DamageDealtToSideA,
                damageToEnemyAvatar: result.DamageDealtToSideB,
                playerAvatarHealthAfter: PlayerState.AvatarHealth,
                enemyAvatarHealthAfter: EnemyState.AvatarHealth,
                laneResults: new List<LaneClashResult>(result.LaneResults),
                siegeDamageToPlayerAvatar: result.SiegeDamageToSideA,
                siegeDamageToEnemyAvatar: result.SiegeDamageToSideB));

            // Tick cap - see MaxCombatTicks. Checked after resolution so a killing blow on the
            // final tick still counts as a real win rather than being downgraded to a decision.
            if (Phase == BattlePhase.Combat && TickCount >= MaxCombatTicks)
            {
                if (BattleRules.V2) ResolveFinalSiege();      // P-siege (BS): under the V2 geometry the cap is the FINAL SIEGE RESOLUTION: no battle ends as a draw because it reached clash 40
                else ResolveOnTickCap();      // classic and tutorial geometry: the health-fraction rule, DRAW and the texts as before
            }

            return result;
        }

        /// <summary>
        /// Decides a match that reached the tick cap, on remaining Avatar Health as a *fraction*
        /// of each side's maximum. Comparing raw HP would hand the win to whoever simply started
        /// with a bigger pool, which the AI often does at higher difficulty tiers - proportion is
        /// the only fair comparison when the two sides' maximums differ by design.
        /// </summary>
        // ---------------- Battle V2: the siege is the clock (BS, final) ----------------

        /// <summary>The two texts of a battle decided by the siege (the English defaults; en.json carries the keys). Used ONLY when the deciding damage was siege: an ordinary knockout, a unit or a spell win keeps its normal text.</summary>
        public static string SiegeVictoryText => MyriadOfDragons.UI.StringTable.T("battle.v2.siege_victory", "Victory - You survived the siege.");
        public static string SiegeDefeatText => MyriadOfDragons.UI.StringTable.T("battle.v2.siege_defeat", "Defeat - Your Avatar was overwhelmed by the siege.");

        /// <summary>True when the battle ended on the siege (a knockout that the siege made, or the final resolution at the cap). V2 only.</summary>
        public bool EndedBySiege { get; private set; }
        /// <summary>True when the battle ended at the cap through the final siege resolution (clash 40).</summary>
        public bool EndedByFinalSiege { get; private set; }

        private static float Fraction(int hp, int max) => max > 0 ? (float)hp / max : 0f;

        /// <summary>Plain, testable: whether the siege decided a fall this clash: the Avatar would still have stood had it taken only the non-siege damage of the clash.</summary>
        public static bool SiegeWasNeeded(int hpBeforeClash, int totalDamage, int siegeDamage) => siegeDamage > 0 && hpBeforeClash - (totalDamage - siegeDamage) > 0;

        /// <summary>Plain, testable: who wins when BOTH Avatars fall in the same resolution: the higher HP fraction (HP / max HP) measured BEFORE it; an exact tie (cross-multiplied, no float) is decided by the existing pinned combat seed, deterministically. Never a draw.</summary>
        public static bool SiegeWinnerIsPlayer(int playerHp, int playerMax, int enemyHp, int enemyMax, int seed, out bool tieBroken)
        {
            long left = (long)Mathf.Max(0, playerHp) * Mathf.Max(1, enemyMax), right = (long)Mathf.Max(0, enemyHp) * Mathf.Max(1, playerMax);
            tieBroken = left == right;
            if (!tieBroken) return left > right;
            return new System.Random(seed).Next(2) == 0;      // a pure function of the seed the match already carries: no new randomness
        }

        /// <summary>
        /// The clash-40 order, explicit (called from AdvanceCombatTick only, after the cap clash has resolved): 1) the last legal heal already happened (spells are cast between clashes: Mend and Renewal stay legal during the siege), 2) the normal damage of clash 40
        /// has been applied (units, overflow and the empty-board siege, in ResolveTurnAndAdvance), 3) HERE the final siege resolution applies: the siege is at 100% and would overwhelm both Avatars; the winner (the higher HP fraction measured BEFORE this resolution, step 2's result; an exact tie by the pinned
        /// combat seed) KEEPS its Avatar HP, only the loser falls to 0. So no battle survives the cap and none is a draw. A heal can delay a fall or change the winner; it cannot prevent this resolution.
        /// </summary>
        public void ResolveFinalSiege()
        {
            if (Phase != BattlePhase.Combat) return;
            int playerHp = PlayerState.AvatarHealth, enemyHp = EnemyState.AvatarHealth;
            bool playerWon = SiegeWinnerIsPlayer(playerHp, PlayerState.MaxAvatarHealth, enemyHp, EnemyState.MaxAvatarHealth, MatchRngSeed, out _);
            // BS decision: the WINNER keeps its pre-siege Avatar HP; only the LOSER falls to 0 (the siege at 100% takes the loser's whole remaining Avatar)
            if (playerWon) EnemyState.AvatarHealth = 0; else PlayerState.AvatarHealth = 0;
            Metrics.AddFinalSiege(playerWon ? 0 : playerHp, playerWon ? enemyHp : 0);      // the loser's siege damage only: the damage by kind still adds up to the HP lost
            EndedBySiege = true; EndedByFinalSiege = true;
            OutcomeReason = playerWon ? SiegeVictoryText : SiegeDefeatText;
            Phase = BattlePhase.Resolved;
            RaiseMatchEnded(playerWon);
        }

        private void ResolveOnTickCap()
        {
            float playerFraction = PlayerState.MaxAvatarHealth > 0
                ? (float)PlayerState.AvatarHealth / PlayerState.MaxAvatarHealth : 0f;
            float enemyFraction = EnemyState.MaxAvatarHealth > 0
                ? (float)EnemyState.AvatarHealth / EnemyState.MaxAvatarHealth : 0f;

            Phase = BattlePhase.Resolved;

            if (Mathf.Approximately(playerFraction, enemyFraction))
            {
                // A draw is reported as a loss for progression purposes but named honestly, so
                // the result screen never claims a victory the player didn't earn.
                OutcomeReason = $"DRAW after {MaxCombatTicks} clashes - both Avatars at " +
                                $"{playerFraction * 100f:F0}% Health.";
                RaiseMatchEnded(false);
                return;
            }

            bool playerWon = playerFraction > enemyFraction;
            OutcomeReason = playerWon
                ? $"VICTORY on Health after {MaxCombatTicks} clashes - {playerFraction * 100f:F0}% vs {enemyFraction * 100f:F0}%."
                : $"DEFEAT on Health after {MaxCombatTicks} clashes - {playerFraction * 100f:F0}% vs {enemyFraction * 100f:F0}%.";
            RaiseMatchEnded(playerWon);
        }

        /// <summary>
        /// Single point that fires both match-end events - keeps OnMatchEnded and
        /// OnMatchCompleted from being able to drift out of sync (e.g. one call site remembering
        /// to fire the new event and another forgetting), since every resolution path already had
        /// its own OnMatchEnded?.Invoke(...) before OnMatchCompleted existed.
        /// </summary>
        private void RaiseMatchEnded(bool playerWon)
        {
            Metrics.Finish(playerWon, OutcomeReason, this);      // P2420
            OnMatchEnded?.Invoke(playerWon);
            OnMatchCompleted?.Invoke(new MatchResult(
                isVictory: playerWon,
                ticksTaken: TickCount,
                playerHealthRemaining: PlayerState.AvatarHealth,
                playerMaxHealth: PlayerState.MaxAvatarHealth,
                enemyHealthRemaining: EnemyState.AvatarHealth,
                enemyMaxHealth: EnemyState.MaxAvatarHealth,
                outcomeReason: OutcomeReason));
        }

        /// <summary>
        /// Deploys a card from hand into a lane mid-combat, during a reinforcement window.
        /// Costs Resource (not Energy) deliberately: leftover Resource had no post-formation use
        /// at all, and keeping the two economies separate means reinforcing never competes with
        /// casting for the same pool.
        /// </summary>
        public bool TryDeployReinforcement(Card card, Lane lane)
        {
            if (IsAbandoned || !IsReinforcementWindowOpen) return false;
            if (!PlayerState.Hand.Contains(card)) return false;
            if (card.ResourceCost > PlayerState.Resource) return false;
            if (!PlayerState.Lanes[lane].HasRoomFor(card)) return false;

            // Reuses TryPlayCard so reinforcements get the same lane bonuses and on-play class
            // hooks as a formation deployment - a Knight reinforcing into Middle should still
            // taunt and still get its +1 Health.
            bool played = TryPlayCard(PlayerState, card, lane);
            if (!played) return false;

            // Formation synergy is recalculated so a reinforcement can complete a pair or trio.
            // Only the *new* unit is buffed - the squad already standing had its bonus applied at
            // lock-in, and re-buffing them would stack the same bonus repeatedly every window.
            SynergyBonus current = FormationSynergy.Calculate(
                PlayerState.Lanes.Values.SelectMany(l => l.Cards).Select(c => c.Definition));
            BattleCardInstance deployed = PlayerState.Lanes[lane].Cards[^1];
            deployed.BuffAttack(current.AttackBonus);
            deployed.BuffMaxHealth(current.HealthBonus);
            PlayerSynergy = current;

            return true;
        }

        /// <summary>
        /// Casts a spell from the Spellbook at `targetLane`. Owns the affordability rules
        /// (energy, cooldown, phase) so AvatarSpell.Cast can stay a pure effect. Returns false
        /// with nothing changed if the cast isn't legal.
        /// </summary>
        public bool TryCastSpell(int spellIndex, Lane targetLane, out int avatarDamageDealt,
            RepositionTarget repositionTarget = null, BattleCardInstance silenceTarget = null)
        {
            avatarDamageDealt = 0;

            if (Phase != BattlePhase.Combat || IsAbandoned) return false;
            if (spellIndex < 0 || spellIndex >= Spellbook.Count) return false;

            AvatarSpell spell = Spellbook[spellIndex];
            if (!spell.IsOffCooldown) return false;
            if (BattleRules.V2Rules)
            {
                // P2411: cooldown-only: never Energy; the first cast is after clash 1; one Avatar strike per side per battle (the 75% damage cap is applied inside the strike)
                if (TickCount < BattleRules.V2FirstCastClash) return false;
                if (spell.Effect == SpellEffect.AvatarStrike && PlayerState.AvatarStrikesCast >= BattleRules.V2MaxStrikesPerSide) return false;
            }
            else if (spell.EnergyCost > Energy) return false;
            if (spell.Effect == SpellEffect.AvatarStrike && TickCount < MinimumCombatTickForAvatarStrike) return false;
            // Catalogue diagnosis lock: max 1 successful cast per side per combat tick.
            if (TickCount == _lastSuccessfulPlayerCastTick) return false;
            // Reposition targeting legality (GPT spec, LOCKED 2026-08-25): checked here, before
            // Energy is spent - AvatarSpell.Cast's own Reposition case re-checks and no-ops on an
            // illegal target too, but that would still burn Energy/cooldown for nothing. Rejecting
            // early keeps an illegal Reposition attempt free, the same as every other spell's
            // early-return checks above.
            if (spell.Effect == SpellEffect.Reposition && !IsLegalRepositionTarget(PlayerState, repositionTarget))
                return false;
            // Silence targeting legality (Suppressible Triggered-Ability Package, LOCKED
            // 2026-08-25, register commit 2b54084): same "reject before paying the cost" reasoning
            // as Reposition above - the target must be a real, living, deployed enemy unit.
            if (spell.Effect == SpellEffect.Silence && !IsLegalSilenceTarget(EnemyState, silenceTarget))
                return false;

            int energyBeforeCast = Energy;
            int cooldownBeforeCast = spell.CooldownRemaining;
            Dictionary<BattleCardInstance, int> targetHealthBefore = SnapshotLivingHealth(EnemyState);
            if (!BattleRules.V2Rules) Energy -= spell.EnergyCost;
            spell.PutOnCooldown();
            try
            {
                avatarDamageDealt = spell.Cast(PlayerState, EnemyState, targetLane, repositionTarget, silenceTarget);
            }
            catch
            {
                // Energy and cooldown are paid BEFORE Cast runs, so a throw part-way through would
                // otherwise charge the player in full for a spell that never resolved. Put both back,
                // then let the exception propagate unchanged.
                // LIMIT, stated rather than implied: this cannot undo effects Cast had already
                // applied to lane state before it threw. It restores the COST only.
                Energy = energyBeforeCast;
                spell.RollbackCooldown(cooldownBeforeCast);
                throw;
            }

            _lastSuccessfulPlayerCastTick = TickCount;

            // Combat Tick Feed data (2026-08-22): logged only once the cast is confirmed legal
            // and has actually happened - never for a rejected attempt (see the early returns
            // above, none of which reach this line).
            _spellCastLog.Add(new SpellCastRecord(TickCount, spell.Name, targetLane, avatarDamageDealt, castByPlayer: true, targetDamage: DamageSince(targetHealthBefore, EnemyState)));
            Metrics.SpellAvatarDamage(true, avatarDamageDealt);      // P2420

            // A spell that kills the enemy Avatar outright must end the match immediately, not
            // leave it running until the next tick happens to notice.
            if (EnemyState.IsDefeated)
            {
                Phase = BattlePhase.Resolved;
                RaiseMatchEnded(true);
            }

            return true;
        }

        private static Dictionary<BattleCardInstance, int> SnapshotLivingHealth(PlayerBattleState state)
        {
            return state.Lanes.Values.SelectMany(lane => lane.Cards).Where(card => card != null && card.IsAlive)
                .ToDictionary(card => card, card => card.CurrentHealth);
        }

        private static IReadOnlyList<SpellTargetDamage> DamageSince(Dictionary<BattleCardInstance, int> before, PlayerBattleState state)
        {
            var result = new List<SpellTargetDamage>();
            foreach (KeyValuePair<Lane, LaneState> lane in state.Lanes)
            foreach (BattleCardInstance card in lane.Value.Cards)
            {
                if (!before.TryGetValue(card, out int healthBefore)) continue;
                int amount = Mathf.Max(0, healthBefore - card.CurrentHealth);
                if (amount > 0) result.Add(new SpellTargetDamage(card.Definition.Id, lane.Key, amount));
            }
            return result;
        }

        /// <summary>Mirrored PvE spell cast — same energy/cooldown rules as the player path.</summary>
        public bool TryCastEnemySpell(int spellIndex, Lane targetLane, out int avatarDamageDealt,
            RepositionTarget repositionTarget = null, BattleCardInstance silenceTarget = null)
        {
            avatarDamageDealt = 0;

            if (Phase != BattlePhase.Combat) return false;
            if (spellIndex < 0 || spellIndex >= EnemySpellbook.Count) return false;

            AvatarSpell spell = EnemySpellbook[spellIndex];
            if (!spell.IsOffCooldown) return false;
            if (BattleRules.V2Rules)
            {
                if (TickCount < BattleRules.V2FirstCastClash) return false;      // P2411: the mirrored enemy follows the same rules as the player
                if (spell.Effect == SpellEffect.AvatarStrike && EnemyState.AvatarStrikesCast >= BattleRules.V2MaxStrikesPerSide) return false;
            }
            else if (spell.EnergyCost > EnemyEnergy) return false;
            if (spell.Effect == SpellEffect.AvatarStrike && TickCount < MinimumCombatTickForAvatarStrike) return false;
            // Catalogue diagnosis lock: max 1 successful cast per side per combat tick. Already
            // structurally true via AISpellCaster's own call-once-per-tick pattern, but an explicit
            // guard here makes both cast paths symmetric and keeps that true even if a future
            // caller ever invokes this outside AISpellCaster's single per-tick call.
            if (TickCount == _lastSuccessfulEnemyCastTick) return false;
            if (spell.Effect == SpellEffect.Reposition && !IsLegalRepositionTarget(EnemyState, repositionTarget))
                return false;
            if (spell.Effect == SpellEffect.Silence && !IsLegalSilenceTarget(PlayerState, silenceTarget))
                return false;

            int energyBeforeCast = EnemyEnergy;
            int cooldownBeforeCast = spell.CooldownRemaining;
            if (!BattleRules.V2Rules) EnemyEnergy -= spell.EnergyCost;
            spell.PutOnCooldown();
            try
            {
                avatarDamageDealt = _shadowModeSuppressEnemySpellEffectForTests
                    ? 0
                    : spell.Cast(EnemyState, PlayerState, targetLane, repositionTarget, silenceTarget);
            }
            catch
            {
                // Mirrored PvE path: same cost-before-effect ordering, same rollback. Keeping the
                // two cast paths symmetric is the point of the mirrored-AI lock.
                EnemyEnergy = energyBeforeCast;
                spell.RollbackCooldown(cooldownBeforeCast);
                throw;
            }

            _lastSuccessfulEnemyCastTick = TickCount;

            _spellCastLog.Add(new SpellCastRecord(TickCount, spell.Name, targetLane, avatarDamageDealt, castByPlayer: false));
            Metrics.SpellAvatarDamage(false, avatarDamageDealt);      // P2420

            if (PlayerState.IsDefeated)
            {
                Phase = BattlePhase.Resolved;
                RaiseMatchEnded(false);
            }

            return true;
        }

        /// <summary>Shared by both cast paths: a Reposition attempt with no target, or a target
        /// RepositionRules itself would reject, must never spend Energy/cooldown for nothing.
        /// AvatarSpell.Cast's own Reposition case re-checks the same legality (it has no other
        /// caller than these two methods, but stays defensive rather than trusting this gate
        /// alone) - this is the "reject before paying the cost" half of that contract.</summary>
        private static bool IsLegalRepositionTarget(PlayerBattleState side, RepositionTarget target)
        {
            if (target == null) return false;
            return target.UnitB == null
                ? RepositionRules.IsLegalWindstep(side, target.UnitA, target.DestinationLaneForA)
                : RepositionRules.IsLegalSeismicSwap(side, target.UnitA, target.UnitB);
        }

        /// <summary>Suppressible Triggered-Ability Package (LOCKED 2026-08-25, register commit
        /// 2b54084): Silence "targets one deployed non-Avatar unit" - `side` is always the
        /// TARGET's own side (the enemy from the caster's perspective), never the caster's.</summary>
        private static bool IsLegalSilenceTarget(PlayerBattleState side, BattleCardInstance target)
        {
            if (target == null || !target.IsAlive) return false;
            return side.Lanes.Values.Any(lane => lane.Cards.Contains(target));
        }

        /// <summary>
        /// Attempts to play a card from `side`'s hand into `lane`. Returns false (no state
        /// changed) if the card isn't in hand, the resource cost can't be paid, or the lane is
        /// full - callers should treat false as "input rejected," not an error.
        /// </summary>
        public bool TryPlayCard(PlayerBattleState side, Card card, Lane lane)
        {
            if (!side.Hand.Contains(card)) return false;
            if (card.ResourceCost > side.Resource) return false;
            if (!side.Lanes[lane].HasRoomFor(card)) return false;

            side.Resource -= card.ResourceCost;
            side.Hand.Remove(card);

            int attackBonus = lane == Lane.Front ? FrontLaneAttackBonus : 0;
            int healthBonus = lane == Lane.Middle ? MiddleLaneHealthBonus : 0;
            // CR-1700: the card's level and skill level: the player's from PlayerCardLevels (null = not supplied), the enemy's at skill level 1 and its stage level
            int cardLevel = 0, skillLevel = 1;
            if (side == PlayerState) { if (PlayerCardLevels != null) (cardLevel, skillLevel) = PlayerCardLevels(card.Id); }
            else { (cardLevel, skillLevel) = EnemyUnitLevels(); }      // CR-1711: the enemy's skill is never gated (card level not supplied) and runs at its chapter's skill level
            var instance = new BattleCardInstance(card, side == PlayerState, attackBonus, healthBonus, cardLevel, skillLevel);

            side.Lanes[lane].Cards.Add(instance);

            ApplyOnPlayClassHook(side, card, lane, cardLevel, skillLevel);

            // Formation-restriction tracking (Solo Circuit). Recorded HERE rather than in
            // TryDeployReinforcement because this is the single choke point both paths pass
            // through - the initial formation lock-in AND every later reinforcement. Hooking the
            // reinforcement method alone would have missed the starting board entirely, which is
            // most of what a formation restriction is about.
            //
            // Player side only: `side` is also EnemyState on the AI's plays, and counting those
            // would break every restriction the moment the opponent deployed.
            //
            // This is an APPEND-ONLY LOG, never derived from the live board. A unit that is
            // deployed and later dies or is recalled vanishes from Lanes, so a board snapshot
            // would silently under-count and pass a player who broke a cumulative rule.
            if (side == PlayerState)
                _playerDeployments.Add(new BattleDeploymentRecord(lane, TickCount, card.ResourceCost));
            if (Phase == BattlePhase.Formation) _placements.Add(new Placement(card.Id, lane, side == PlayerState));      // CR-1650

            return true;
        }

        /// <summary>
        /// Resolves the current board state (both sides' committed lane plays clash), fires
        /// <see cref="OnTurnResolved"/>, and either ends the match or advances to the next turn.
        /// </summary>
        public TurnResolutionResult ResolveTurnAndAdvance(int tickNumber = 1)
        {
            // CR-1650: the empty-board ramp (adaptive-length profile only): neither side has a living unit, so the siege and overtime begin at this clash
            tickNumber = BattleRules.ResolverTick(tickNumber, !PlayerState.HasLivingCards && !EnemyState.HasLivingCards);
            int playerHpBeforeClash = PlayerState.AvatarHealth, enemyHpBeforeClash = EnemyState.AvatarHealth;      // the fractions "before" the damage of this clash (V2: the winner of a same-clash double fall)
            BattleMetrics.BoardSnapshot metricsPlayerBefore = BattleMetrics.BoardSnapshot.Of(PlayerState), metricsEnemyBefore = BattleMetrics.BoardSnapshot.Of(EnemyState);      // P2420
            TurnResolutionResult result = LaneBattleResolver.ResolveTurn(PlayerState, EnemyState, tickNumber);
            Metrics.ClashResolved(TickCount, metricsPlayerBefore, metricsEnemyBefore, result);      // P2420: recorded before the match-end handling below, so the lethal clash is in the record the end event reads
            OnTurnResolved?.Invoke(result);

            if (result.SideADefeated || result.SideBDefeated)
            {
                bool playerWon = result.SideBDefeated && !result.SideADefeated;
                if (BattleRules.V2)
                {
                    bool bothFell = result.SideADefeated && result.SideBDefeated;
                    if (bothFell) playerWon = SiegeWinnerIsPlayer(playerHpBeforeClash, PlayerState.MaxAvatarHealth, enemyHpBeforeClash, EnemyState.MaxAvatarHealth, MatchRngSeed, out _);      // never a draw under V2: the higher fraction BEFORE this resolution, then the seed
                    bool siegeDecided = (result.SideADefeated && SiegeWasNeeded(playerHpBeforeClash, result.DamageDealtToSideA, result.SiegeDamageToSideA))
                                     || (result.SideBDefeated && SiegeWasNeeded(enemyHpBeforeClash, result.DamageDealtToSideB, result.SiegeDamageToSideB));
                    if (siegeDecided) { EndedBySiege = true; OutcomeReason = playerWon ? SiegeVictoryText : SiegeDefeatText; }
                    else if (bothFell)
                        OutcomeReason = (playerWon ? "VICTORY" : "DEFEAT") + $" on Health at the final blow - {Fraction(playerHpBeforeClash, PlayerState.MaxAvatarHealth) * 100f:F0}% vs {Fraction(enemyHpBeforeClash, EnemyState.MaxAvatarHealth) * 100f:F0}%.";
                }
                Phase = BattlePhase.Resolved;
                RaiseMatchEnded(playerWon);
            }
            else if (Phase != BattlePhase.Combat)
            {
                // Drawing and resource gain belong to the old turn-by-turn flow only. Once
                // combat is running the squad is locked, so refilling a hand nobody can play
                // from - and topping up resource nobody can spend - would just be dead work.
                BeginTurn();
            }

            return result;
        }

        /// <summary>
        /// Strategist's on-play draw always fires, regardless of lane. Perfect no longer pays
        /// a flat cost tax (hardcore-CCG rework, Part II §3.2) - instead it dynamically adopts
        /// whichever lane's specialist behavior applies: Front/Middle stat bonuses already
        /// apply to every card equally (see TryPlayCard), so the only *new* behavior Perfect
        /// needs here is Strategist's draw hook when played specifically into the Back lane.
        /// </summary>
        private void ApplyOnPlayClassHook(PlayerBattleState side, Card card, Lane lane, int cardLevel = 0, int skillLevel = 1)
        {
            bool triggersDraw = card.Class == CardClass.Strategist
                || (card.Class == CardClass.Perfect && lane == Lane.Back);

            if (triggersDraw)
            {
                // CR-1705: with the card_skills flag on a card of the StrategistDraw / PerfectBackDraw archetype draws its scalar (1,1,1,2,2 by skill level); a locked skill, any other archetype and the flag off draw 1, exactly as before
                int draws = 1;
                if (MyriadOfDragons.Cards.CardSkillCatalog.Enabled)
                {
                    string arch = MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(card.Id);
                    bool drawArch = (card.Class == CardClass.Strategist && arch == MyriadOfDragons.Cards.CardSkillCatalog.StrategistDraw) || (card.Class == CardClass.Perfect && arch == MyriadOfDragons.Cards.CardSkillCatalog.PerfectBackDraw);
                    if (drawArch) { (bool on, int m) = MyriadOfDragons.Cards.CardSkillCatalog.Lookup(card.Id, cardLevel, skillLevel, true); if (on) draws = 0; }      // CR-1988 (P1991 S6, S7): skills V2 replaces the draw by Resource (Strategist) and Energy (Perfect); a locked skill and any other card draw 1 as before
                }
                for (int d = 0; d < draws; d++) side.DrawCard();
            }
        }
    }
}
