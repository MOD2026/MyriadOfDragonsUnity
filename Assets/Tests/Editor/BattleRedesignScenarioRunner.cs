using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P1413 / P1421 / P1423 / P1428 balance harness for the spell / HP / resistance redesign. TEST PROJECT ONLY: no shipped combat code or data changes.
    ///
    /// ARCHITECTURE. Every battle is set up through the real BattleController (StartMatch, formation, ConfirmFormation) and every clash is resolved by the
    /// REAL LaneBattleResolver through <c>BattleController.ResolveTurnAndAdvance(tick)</c>. The only thing the harness owns is the TICK LOOP: it replaces
    /// <c>AdvanceCombatTick</c> because that method hard-codes <c>MaxCombatTicks</c> (a const, 12), the Energy income and the per-tick cast guards, none of which can be
    /// varied from outside. The loop, in the two orders it supports:
    ///   native order  (<see cref="ScenarioKnobs.Bs33Order"/> = false): accrue Energy, decrement cooldowns, clash, then the cast phase; this is AdvanceCombatTick's order.
    ///   BS33 order    (true): cast phase, clash, decrement cooldowns, accrue Energy, reinforcement window (docs/BS33 section C).
    /// Casting calls <c>AvatarSpell.Cast</c> directly (cost and cooldown are paid by the harness), so the controller's own Energy, cast log and cast guards are not used.
    /// The fidelity of this loop is checked against the controller itself (BattleRedesignV2Tests.CustomTickLoop_MatchesTheControllerWhenNobodyCasts).
    ///
    /// WHAT EACH KNOB REALLY DOES
    ///  - MaxTicks: the tick at which an undecided battle ends and is settled on Avatar HP fraction (the same rule as the controller). The resolver's overtime
    ///    and siege multipliers are tick-based consts (overtime from 7, late overtime from 10) and keep escalating past 12, which matters a lot at 24.
    ///  - HpMultiplier / HpBonusByRarity+HpCap: BuffMaxHealth on every deployed unit (formation and reinforcement).
    ///  - ResistanceOf(card): integer, subtracted from each spell-damage instance (min 0), modelled by a temporary Shield of min(resistance, damage) on the
    ///    defending unit for that cast. Exact for the spell-damage effects, and nothing else.
    ///  - CooldownById / CooldownDelta: AvatarSpell copies with other CooldownTicks.   SpellsCostEnergy=false: copies with cost 0.
    ///  - SlotCount, LoadoutIds, MaxCastsPerBattle, AvatarStrikeCapPerSide, AvatarStrikeMinTick, EarliestCastCompleted.
    ///  - Energy: a harness ledger (start / base per tick / per living Back card / cap), never the controller's Energy.
    ///  - Reinforcement: at the listed window ticks (never on the final tick) each side deploys hand cards it can pay for in Energy, best (Attack+Health) first;
    ///    Resource is topped up so Energy is the only price; the controller's synergy re-buff for reinforcements is not applied.
    ///  - Policy: None, AiGated (AISpellCaster candidates + the 45% gate + one AvatarStrike commitment roll) or HumanLike (best ready spell every tick).
    /// </summary>
    public enum CasterPolicy { None, AiGated, HumanLike, HumanHalf, GreedyBook }

    public sealed class ScenarioKnobs
    {
        public string Name = "baseline";
        public int MaxTicks = BattleController.MaxCombatTicks;
        public bool Bs33Order;
        public CasterPolicy Policy = CasterPolicy.AiGated;

        public double HpMultiplier = 1.0;
        public int[] HpBonusByRarity;            // index = rarity 1..7
        public int HpCap = 12;
        public double HpPostMultiplier = 1.0;    // P1467: applied AFTER the rarity bonus (and cap), rounded half away from zero

        public Func<Card, int> ResistanceOf;     // null = none

        public int CooldownDelta;
        public Dictionary<string, int> CooldownById;
        public bool SpellsCostEnergy = true;
        public int SlotCount;                    // 0 = leave the tier loadout as is
        public string[] LoadoutIds;              // null = tier loadout; empty = no spells
        public int MaxCastsPerBattle = int.MaxValue;
        public int AvatarStrikeCapPerSide = int.MaxValue;
        public int AvatarStrikeMinTick = BattleController.MinimumCombatTickForAvatarStrike;   // in COMPLETED clashes (the controller's TickCount when it casts)
        public int EarliestCastCompleted;        // no cast before this many completed clashes (Chapter 1 AI: 'not before tick 4' = 3)

        public int EnergyBasePerTick = 18;
        public int EnergyPerLivingBackCard = BattleController.BackLaneEnergyPerCard;
        public int EnergyCap = 100;
        public int EnergyStart;
        public string ForcedSpellId; public int ForcedAtCompleted = -1;   // P1969: force-cast this player spell after this many completed clashes (ignores Energy and cooldown); the lane is chosen by the harness
        public Dictionary<string, int> SpellMagnitudes;   // P1954: spell id -> magnitude override for this side's spellbook
        public double FracDamage;                  // P1865: 0 = off; 0 < x < 1 = fixed-point damage scale: each clash a unit hits for floor(base x + remainder), the remainder carries to the next clash (damage may be 0 in a clash)
        public double OverkillFactor = 1.0;        // P1865: share of the overflow damage that reaches an Avatar when both boards still have a living unit (1.0 = as shipped, 0.0 = overflow is refunded)
        public double AtkScale;                    // P1845: 0 or >= 1 = off; 0 < x < 1 = every unit's Attack is multiplied by x at deploy (round half up, minimum 1): the unit-vs-unit damage scale (the siege damage scales with it)
        public int TutorialEnergyAfterClash1 = -1;   // P1829: >= 0 = the tutorial setter: after clash 1 the player Energy is SET to this value (BattleController.SetEnergyForTutorial; GameBootstrap grants 30 at the scripted step)

        public double AvatarHpMultiplier = 1.0;   // P1459: scales both Avatars' starting HP
        public int LateOvertimeAt;                 // P1545: >0 = real tick at which late overtime x2 starts (overtime still starts at 7+TickShift); the resolver tick in between is capped at 9
        public bool ShippedResourceReinforcement;  // P1545: shipped windows - PLAYER ONLY, costs real leftover Resource, no Energy price, no Resource padding
        public bool EmptyBoardRamp;                // P1642: when neither side has a living unit, the resolver is given at least the overtime start tick (so the exposed-Avatar siege starts at once)
        public int AtkDelta;                       // P1552: flat attack added to every unit at deploy
        public double AtkMultiplier = 1.0;         // P1552: attack x m (rounded half up) added at deploy
        public double ChipLeak;                    // P1552: share of a lane's attack that also hits the enemy Avatar when the opposing lane is occupied (harness-side lever)
        public int HpPostCap;                      // P1545: >0 = HpPostMultiplier result capped at max(base HP, HpPostCap)
        public int TickShift;                      // P1459: the resolver is given tick-TickShift, so overtime (7/10) and siege (7) start TickShift ticks later
        public float SiegeFraction = -1f;          // P1459: <0 = leave the resolver default (0.06); else static ExposedAvatarSiegeFraction for the battle

        public int[] ReinforcementEnergyCostByRarity;   // index = rarity 1..7; null = no reinforcement
        public int[] ReinforcementWindows = new int[0];
        public int ReinforcementsPerWindow = int.MaxValue;

        public ScenarioKnobs Clone(string name)
        {
            var c = (ScenarioKnobs)MemberwiseClone();
            c.Name = name;
            return c;
        }

        public int AtkDeltaFor(Card card)
        {
            int d = AtkDelta;
            if (AtkMultiplier > 1.0) d += (int)Math.Round(card.Attack * AtkMultiplier, MidpointRounding.AwayFromZero) - card.Attack;
            return d;
        }

        public int HpDeltaFor(Card card)
        {
            int baseHp = card.Health;
            int target = baseHp;
            if (HpBonusByRarity != null)
            {
                int r = Math.Max(0, Math.Min(HpBonusByRarity.Length - 1, card.Rarity));
                target = Math.Min(Math.Max(baseHp, HpCap), baseHp + HpBonusByRarity[r]);
            }
            else if (HpMultiplier > 1.0)
            {
                target = (int)Math.Round(baseHp * HpMultiplier, MidpointRounding.AwayFromZero);
            }

            if (HpPostMultiplier > 1.0)
            {
                target = (int)Math.Round(target * HpPostMultiplier, MidpointRounding.AwayFromZero);
                if (HpPostCap > 0) target = Math.Min(target, Math.Max(baseHp, HpPostCap));
            }

            return Math.Max(0, target - baseHp);
        }
    }

    public sealed class ProfileConfig
    {
        public string Label;
        public int AvatarLevel;
        public int CastleLevel;
        public AIDifficultyTier Tier;
    }

    public sealed class MatchSetup
    {
        public Func<List<Card>, System.Random, List<Card>> PlayerDeck;
        public Func<List<Card>, System.Random, List<Card>> EnemyDeck;
        public int? PlayerAvatarHp, EnemyAvatarHp;
        public int? PlayerCarryHp, EnemyCarryHp;   // P1489: Avatar HP carried in from the previous wave (MaxAvatarHealth stays the original)
        public int? ShuffleSeed;                   // P1489: shuffle seed override (same decks, new deal)
        public Func<string, (int cardLevel, int skillLevel)> PlayerCardLevels;   // P1776: the card level and skill level of each player card (set on the controller before any card is played)
        public int EnemySkillLevel;                                              // P1776: the enemy's skill level (its chapter, 1-3)
        public bool CaptureSnapshot; public string StageId; public bool IsBoss;  // P1776: capture the real AdaptiveEnemyHp snapshot after the player formation, before the enemy deploys
        public int PlayerFormation;               // P1597: 0 = DeployWholeSquad (front first), 1 = production AutoFormation.Deploy, 2 = strongest affordable card in the Back lane first, then the rest front first
        public bool SymmetricDeploy;              // P1474b: the enemy is deployed with the SAME routine as the player (DeployWholeSquad) instead of SimpleAIOpponent
        public int PlayerSlotCap, EnemySlotCap;     // P1798: slots per lane (0 = the shipped 3); 1/2/3 = Avatar Lv1/Lv2/Lv3 staged board
        public bool StagedDeploy;                   // P1798: both sides deploy with the production AUTO rule but honouring the slot caps (formation 4 for the player)
        public int[] StrategistResourceGain;        // P1798: Resource gained on the first Strategist-archetype play of the battle, by skill level 1..5
        public int[] PerfectEnergyGain;             // P1798: Energy gained when a PerfectBackDraw-archetype unit first stands in the Back lane, by skill level 1..5
        public Func<List<Card>, System.Random, List<Card>> WaveDeck; public int WaveCount;   // P1804: extra enemy boards deployed once the previous board is wiped
        public bool EnemyNormalResource;            // P1829: with EnemyUnitCount, keep the enemy Resource as the economy gives it (limited like the player) instead of 999
        public int SkillMode;                       // P1839: 0 = the skills as shipped / BS v7 (once per battle or once per unit); 1 = recurring, uncapped; 2 = recurring, at most ActivationCap activations (per unit; for the Resource and Energy gains per battle)
        public int ActivationCap = 4;
        public int PlayerResourceCapOverride, PlayerResourceStartOverride;   // P1853: BS model of the player economy (cap 20, start 12); 0 = the profile economy
        public bool OnePerClash;                    // P1936: with SkillMode 3, at most one Hex / Mend trigger fires in any one clash (the budget is spent on different clashes)
        public int ActivationBudget, AshActivations, StrategistWindows, PerfectActivations;   // P1853: SkillMode 3 = BS P1848 totals per battle (budgets of trigger firings, Ash heals, Strategist windows, Perfect clashes)
        public List<(int tick, int count)> EnemyTrickle;   // P1869: after the opening board, `count` more units of the enemy deck (in order, after the first EnemyUnitCount) are deployed before clash `tick`
        public List<(int tick, string[] ids)> EnemyTrickleById;   // P2037: explicit arrivals by card id (not taken from the enemy deck)
        public string TrickleStageId;                // P2088: set on the live controller only so a captured snapshot carries it (the real Compute replays the schedule of Config/enemy_trickle.json); the harness arrivals (EnemyTrickleById) are separate
        public bool UseGameHooks;                    // P2089: before each clash call the game's own per-clash hooks that this harness otherwise bypasses (TickCount, ApplySkillsV2PoolEffects, ApplyEnemyTrickle) and fold the Perfect Energy into the harness Energy
        public int EnemyUnitCount;                  // P1815: the enemy opening hand is its first N deck cards and its Resource is 999, so the board holds N units (subject to the slot cap and slot weight)
        public MatchSetup Clone() => (MatchSetup)MemberwiseClone();
        public bool FreeFormation;                 // P1474: both sides get enough Resource to deploy their whole dealt hand (isolates card quality from Resource cost)
    }

    public sealed class CastEvent
    {
        public bool Player;
        public int Tick;                    // completed clashes when the spell was cast
        public string SpellId;
        public SpellEffect Effect;
        public int UnitHp, AvatarHp, UnitsKilled, ResistancePrevented, UnitsBefore;
    }

    public enum EndKind { Ko, CapHealthWin, CapDraw, BothKo }

    public sealed class MatchRecord
    {
        public int Seed;
        public int Ticks;
        public int PlayerCasts, EnemyCasts;
        public EndKind End;
        public bool PlayerWon, EnemyWon;           // by KO or on Avatar HP at the cap
        public int SpellUnitHp, ClashUnitHp, SpellAvatarHp, ClashAvatarHp;
        public int FirstUnitDeathTick;
        public int Reinforcements;
        public int ResistancePrevented;
        public int PlayerStrikes, EnemyStrikes;
        public int WinnerTick;                      // tick of a KO win, else 0
        public List<CastEvent> Casts = new List<CastEvent>();
        public int[] ReinforcementsByRarity = new int[8];
        public int[] ReinforcementEnergyByRarity = new int[8];
        public int EnergyCappedTicks;
        public int PlayerAvatarEnd, EnemyAvatarEnd, PlayerAvatarMax, EnemyAvatarMax;
        public int PlayerDeployed, EnemyDeployed, PlayerPower, EnemyPower;   // at lock-in, after HP boosts: unit count and sum of Attack + current Health
        public bool BothWipedAfterClash1;
        public int[] PlayerLaneUnits = new int[3];
        public AdaptiveEnemyHp.Snapshot Snapshot; public int MaxPlayerHand, HandAfterFormation;   // P1776
        public double[] Feat = new double[0];          // P1631: lock-in features (see FeatNames)
        public string PlayerFormationText = "";          // P1480: after clash 1 neither side has a living unit
        public int ResPlayerStart, ResEnemyStart, ResEnemyCap, ResPlayerAfterDeploy, ResEnemyAfterDeploy;   // P1845: Resource of both sides before and after the opening deployment
        public int PlayerUnitHpLost, EnemyUnitHpLost, PlayerStartHp, EnemyStartHp, BothEmptyClashes;   // P1872 (AD metrics)
        public int OverflowAvatarHp, SiegeAvatarHp; public List<int> UnitLifetimes = new List<int>(); public int AshHealsDone, ExtraDeployed;   // P1865
        public bool ForcedDone; public int ForcedKilled, ForcedHpRemoved, ForcedHealed, ForcedAtkAdded, ForcedAvatar, ForcedLaneUnits; public bool ForcedWholeLane;   // P1969
        public Dictionary<string, int[]> V2 = new Dictionary<string, int[]>();   // P2089: skills v2 archetype -> [player activations used, enemy activations used, player units, enemy units] over all units of the battle
        public int SkillActivations, SkillEffect, StrategistGain, PerfectGain;   // P1839: activations of the player skills, nominal effect (activations x magnitude), Resource and Energy actually gained
        public double[] LaneDmgToPlayer = new double[3], LaneDmgToEnemy = new double[3];   // P2404b: unit HP lost per lane summed over the clashes (Front, Middle, Back)
        public int ActiveLaneSum, ActiveLaneSumMin1, Watchable, EmptyBoardClashes, PlayerUnitsEnd, EnemyUnitsEnd, WavesDeployed;   // P1798: per-clash presentation counters
        public int StallTicks, LongestStall;       // ticks with zero unit and Avatar damage; longest consecutive run
    }

    public sealed class ScenarioMetrics
    {
        public string Label, Profile;
        public int Battles;
        public double CastsPerSidePerBattle, PlayerCastsPerBattle, EnemyCastsPerBattle;
        public int MaxCastsOneSideOneBattle;
        public double AverageTicks, MedianTicks;
        public double KoRate, CapRate;               // battles ended by an Avatar dying / at the cap
        public double TrueDrawRate;                  // BothKo + CapDraw
        public double PlayerWinRate, EnemyWinRate;   // KO or cap-on-HP
        public double SpellShareOfUnitDamage, SpellShareOfAvatarDamage;
        public double AverageClashesBeforeFirstUnitDeath, BattlesWithAUnitDeathRate;
        public double AverageReinforcementsPerBattle, AverageResistancePrevented;
        public double AverageSpellUnitHp, AverageClashUnitHp;
        public double AverageVictoryTick;            // mean WinnerTick over KO wins by the player
        public double StallRate, AverageStallTicks, P10Ticks, P90Ticks;   // StallRate = battles with a run of >=3 zero-damage ticks

        public static ScenarioMetrics From(string label, string profile, IReadOnlyList<MatchRecord> records)
        {
            int n = records.Count;
            var m = new ScenarioMetrics { Label = label, Profile = profile, Battles = n };
            if (n == 0) return m;
            m.PlayerCastsPerBattle = records.Average(r => (double)r.PlayerCasts);
            m.EnemyCastsPerBattle = records.Average(r => (double)r.EnemyCasts);
            m.CastsPerSidePerBattle = (m.PlayerCastsPerBattle + m.EnemyCastsPerBattle) / 2.0;
            m.MaxCastsOneSideOneBattle = records.Max(r => Math.Max(r.PlayerCasts, r.EnemyCasts));
            m.AverageTicks = records.Average(r => (double)r.Ticks);
            List<int> sorted = records.Select(r => r.Ticks).OrderBy(t => t).ToList();
            m.MedianTicks = sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2.0;
            m.KoRate = records.Count(r => r.End == EndKind.Ko || r.End == EndKind.BothKo) / (double)n;
            m.CapRate = records.Count(r => r.End == EndKind.CapHealthWin || r.End == EndKind.CapDraw) / (double)n;
            m.TrueDrawRate = records.Count(r => r.End == EndKind.BothKo || r.End == EndKind.CapDraw) / (double)n;
            m.PlayerWinRate = records.Count(r => r.PlayerWon) / (double)n;
            m.EnemyWinRate = records.Count(r => r.EnemyWon) / (double)n;
            double su = records.Sum(r => (double)r.SpellUnitHp), cu = records.Sum(r => (double)r.ClashUnitHp);
            double sa = records.Sum(r => (double)r.SpellAvatarHp), ca = records.Sum(r => (double)r.ClashAvatarHp);
            m.SpellShareOfUnitDamage = su + cu > 0 ? su / (su + cu) : 0;
            m.SpellShareOfAvatarDamage = sa + ca > 0 ? sa / (sa + ca) : 0;
            m.AverageSpellUnitHp = su / n;
            m.AverageClashUnitHp = cu / n;
            List<MatchRecord> withDeath = records.Where(r => r.FirstUnitDeathTick > 0).ToList();
            m.BattlesWithAUnitDeathRate = withDeath.Count / (double)n;
            m.AverageClashesBeforeFirstUnitDeath = withDeath.Count == 0 ? 0 : withDeath.Average(r => (double)r.FirstUnitDeathTick);
            m.AverageReinforcementsPerBattle = records.Average(r => (double)r.Reinforcements);
            m.AverageResistancePrevented = records.Average(r => (double)r.ResistancePrevented);
            List<MatchRecord> koWins = records.Where(r => r.PlayerWon && r.End == EndKind.Ko).ToList();
            m.AverageVictoryTick = koWins.Count == 0 ? 0 : koWins.Average(r => (double)r.WinnerTick);
            m.StallRate = records.Count(r => r.LongestStall >= 3) / (double)n;
            m.AverageStallTicks = records.Average(r => (double)r.StallTicks);
            m.P10Ticks = sorted[(int)Math.Floor((sorted.Count - 1) * 0.10)];
            m.P90Ticks = sorted[(int)Math.Floor((sorted.Count - 1) * 0.90)];
            return m;
        }
    }

    /// <summary>AvatarSpell copy with the harness's cost / cooldown whose Cast measures itself and applies the integer resistance of the DEFENDING side.</summary>
    internal sealed class ScenarioSpell : AvatarSpell
    {
        private readonly Func<Card, int> _defenderResistance;
        private readonly Action<int, int, int, int, int> _onCast;     // unit HP removed, avatar HP removed, units killed, resistance prevented, units alive before

        public ScenarioSpell(AvatarSpell source, int energyCost, int cooldownTicks, Func<Card, int> defenderResistance, Action<int, int, int, int, int> onCast)
            : base(source.EnglishName, source.EnglishDescription, energyCost, Math.Max(0, cooldownTicks), source.Effect, source.Magnitude,
                source.Id, source.School, source.SecondaryMagnitude)
        {
            _defenderResistance = defenderResistance;
            _onCast = onCast;
        }

        public static bool IsDamage(SpellEffect e) => e == SpellEffect.LaneDamage || e == SpellEffect.CrossLaneDamage || e == SpellEffect.AllLaneDamage;

        public static IEnumerable<(Lane lane, int magnitude)> DamagedLanes(SpellEffect effect, int magnitude, int secondary, PlayerBattleState opponent, Lane target)
        {
            switch (effect)
            {
                case SpellEffect.LaneDamage:
                    yield return (target, magnitude);
                    break;
                case SpellEffect.CrossLaneDamage:
                    yield return (target, magnitude);
                    foreach (Lane adjacent in RepositionRules.AdjacentLanes(target)) yield return (adjacent, secondary);
                    break;
                case SpellEffect.AllLaneDamage:
                    foreach (Lane lane in opponent.Lanes.Keys.ToList()) yield return (lane, magnitude);
                    break;
            }
        }

        public override int Cast(PlayerBattleState caster, PlayerBattleState opponent, Lane targetLane,
            RepositionTarget repositionTarget = null, BattleCardInstance silenceTarget = null)
        {
            var before = new Dictionary<BattleCardInstance, int>();
            foreach (LaneState lane in opponent.Lanes.Values)
                foreach (BattleCardInstance c in lane.Cards)
                    if (c != null && c.IsAlive) before[c] = c.CurrentHealth;

            int prevented = 0;
            var restore = new List<(BattleCardInstance unit, int shield)>();
            if (_defenderResistance != null && IsDamage(Effect))
            {
                foreach ((Lane lane, int magnitude) in DamagedLanes(Effect, Magnitude, SecondaryMagnitude, opponent, targetLane))
                {
                    foreach (BattleCardInstance unit in opponent.Lanes[lane].Cards.Where(c => c.IsAlive).ToList())
                    {
                        int resisted = Math.Min(Math.Max(0, _defenderResistance(unit.Definition)), magnitude);
                        if (resisted <= 0) continue;
                        restore.Add((unit, unit.Shield));
                        unit.ApplyShield(resisted);
                        prevented += resisted;
                    }
                }
            }

            int avatar = base.Cast(caster, opponent, targetLane, repositionTarget, silenceTarget);

            foreach ((BattleCardInstance unit, int shield) in restore)
            {
                unit.ClearShield();
                if (shield > 0) unit.ApplyShield(shield);
            }

            int unitHp = 0, killed = 0;
            foreach (KeyValuePair<BattleCardInstance, int> kv in before)
            {
                bool alive = kv.Key.IsAlive;
                unitHp += Math.Max(0, kv.Value - (alive ? kv.Key.CurrentHealth : 0));
                if (!alive) killed++;
            }

            _onCast?.Invoke(unitHp, avatar, killed, prevented, before.Count);
            return avatar;
        }
    }

    public static class BattleRedesignScenarioRunner
    {
        public static readonly string[] FeatNames = { "pF_atk", "pF_hp", "pF_n", "pM_atk", "pM_hp", "pM_n", "pB_atk", "pB_hp", "pB_n", "eF_atk", "eF_hp", "eF_n", "eM_atk", "eM_hp", "eM_n", "eB_atk", "eB_hp", "eB_n", "hand_atk_aff", "hand_n", "resource", "p_r5" };

        public static readonly ProfileConfig[] DefaultProfiles =
        {
            new ProfileConfig { Label = "Avatar10/Castle10 (Novice)", AvatarLevel = 10, CastleLevel = 10, Tier = AIDifficultyTier.Novice },
            new ProfileConfig { Label = "Avatar25/Castle15 (Apprentice)", AvatarLevel = 25, CastleLevel = 15, Tier = AIDifficultyTier.Apprentice },
        };

        private const double AvatarStrikeCommitProbability = 0.10;
        private const double NonStrikeGateProbability = 0.45;

        public static ScenarioKnobs Baseline() => new ScenarioKnobs { Name = "baseline (today's rules)" };

        // ------------------------------------------------------------------ loadouts
        private static List<AvatarSpell> SharedLoadout(ProfileConfig profile, ScenarioKnobs k)
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            if (k.LoadoutIds != null) return k.LoadoutIds.Select(id => catalog.FirstOrDefault(s => s.Id == id)).Where(s => s != null).ToList();

            List<AvatarSpell> baseLoadout = AIEnemySpellbookResolver.ResolveSpellbook(profile.Tier);
            if (k.SlotCount <= 0) return baseLoadout;
            var result = baseLoadout.Take(k.SlotCount).ToList();
            if (result.Count < k.SlotCount)
                foreach (AvatarSpell s in AvatarSpell.CreatePhase1Catalog())
                {
                    if (result.Count >= k.SlotCount) break;
                    if (result.Any(r => r.Id == s.Id)) continue;
                    result.Add(s);
                }

            return result;
        }

        private static List<AvatarSpell> BuildBook(List<AvatarSpell> loadout, ScenarioKnobs own, ScenarioKnobs defender, Action<int, int, int, int, int> onCast)
        {
            var book = new List<AvatarSpell>();
            foreach (AvatarSpell s in loadout)
            {
                int cooldown = own.CooldownById != null && s.Id != null && own.CooldownById.TryGetValue(s.Id, out int fixedCd) ? fixedCd : s.CooldownTicks + own.CooldownDelta;
                AvatarSpell src = own.SpellMagnitudes != null && s.Id != null && own.SpellMagnitudes.TryGetValue(s.Id, out int mag) ? new AvatarSpell(s.EnglishName, s.EnglishDescription, s.EnergyCost, s.CooldownTicks, s.Effect, mag, s.Id, s.School, s.SecondaryMagnitude) : s;
                book.Add(new ScenarioSpell(src, own.SpellsCostEnergy ? s.EnergyCost : 0, cooldown, defender.ResistanceOf, onCast));
            }

            return book;
        }

        // ------------------------------------------------------------------ one battle
        public static MatchRecord PlayOne(List<Card> pool, ProfileConfig profile, ScenarioKnobs playerKnobs, ScenarioKnobs enemyKnobs, int seed,
            Func<BattleController> createController, Action<BattleController> dispose, MatchSetup setup = null,
            Action<int, BattleController, TurnResolutionResult, MatchRecord> onTick = null)
        {
            var empire = new PlayerEmpireData();
            empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25);
            empire.InitializeTCGModifiers();
            var playerEconomy = new BattleController.MatchEconomy(setup != null && setup.PlayerResourceCapOverride > 0 ? setup.PlayerResourceCapOverride : empire.ResourceCap, setup != null && setup.PlayerResourceStartOverride > 0 ? setup.PlayerResourceStartOverride : empire.Turn1Resource, (int)Math.Round((setup?.PlayerAvatarHp ?? empire.StartingAvatarHealth) * playerKnobs.AvatarHpMultiplier));
            var enemyEconomy = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, (int)Math.Round((setup?.EnemyAvatarHp ?? empire.StartingAvatarHealth) * enemyKnobs.AvatarHpMultiplier));

            var deckRng = new System.Random(seed);
            List<Card> playerDeck = setup?.PlayerDeck != null ? setup.PlayerDeck(pool, deckRng) : pool.OrderBy(_ => deckRng.Next()).Take(empire.DeckSlotCount).ToList();
            List<Card> enemyDeck = setup?.EnemyDeck != null ? setup.EnemyDeck(pool, deckRng) : pool.OrderBy(_ => deckRng.Next()).Take(empire.DeckSlotCount).ToList();

            PlayerBattleState.SetShuffleSeedForTests(setup?.ShuffleSeed ?? seed);
            var rec = new MatchRecord { Seed = seed };
            if (playerKnobs.SiegeFraction >= 0f) LaneBattleResolver.ExposedAvatarSiegeFraction = playerKnobs.SiegeFraction;
            BattleController c = createController();
            int stallRun = 0;
            try
            {
                List<AvatarSpell> loadoutP = SharedLoadout(profile, playerKnobs);
                List<AvatarSpell> loadoutE = SharedLoadout(profile, enemyKnobs);
                Action<int, int, int, int, int> playerOnEnemy = (u, a, kill, res, nb) => OnCast(rec, true, u, a, kill, res, nb);
                Action<int, int, int, int, int> enemyOnPlayer = (u, a, kill, res, nb) => OnCast(rec, false, u, a, kill, res, nb);

                c.StartMatch(playerDeck, enemyDeck, playerEconomy, enemyEconomy, profile.AvatarLevel, unlockedStageIds: null,
                    equippedSpellIds: loadoutP.Select(s => s.Id).ToList(), enemyTier: profile.Tier, rngSeed: seed, shuffleSeed: setup?.ShuffleSeed ?? seed);
                if (setup != null && !string.IsNullOrEmpty(setup.TrickleStageId)) c.SetTrickleSchedule(EnemyTrickle.ForStage(setup.TrickleStageId));
                _pSide = c.PlayerState; _eSide = c.EnemyState; _pCap = setup != null && setup.PlayerSlotCap > 0 ? setup.PlayerSlotCap : 3; _eCap = setup != null && setup.EnemySlotCap > 0 ? setup.EnemySlotCap : 3;
                if (setup?.PlayerCardLevels != null)
                {
                    var inner = setup.PlayerCardLevels; int stratCount = 0;
                    c.PlayerCardLevels = id =>
                    {
                        var t = inner(id);
                        if (setup.SkillMode != 3 && setup.StrategistResourceGain != null && MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(id) == MyriadOfDragons.Cards.CardSkillCatalog.StrategistDraw && (stratCount == 0 || setup.SkillMode == 1 || (setup.SkillMode == 2 && stratCount < setup.ActivationCap)))
                        {
                            stratCount++;
                            int sk = Math.Max(1, Math.Min(5, t.skillLevel)); int before = c.PlayerState.Resource;
                            c.PlayerState.Resource = Math.Min(c.PlayerState.ResourceCap, c.PlayerState.Resource + setup.StrategistResourceGain[sk - 1]);
                            rec.StrategistGain += c.PlayerState.Resource - before;
                        }

                        return t;
                    };
                }
                if (setup != null && setup.EnemySkillLevel > 0) c.EnemySkillLevel = setup.EnemySkillLevel;
                if (setup?.PlayerCarryHp != null) c.PlayerState.AvatarHealth = setup.PlayerCarryHp.Value;
                if (setup?.EnemyCarryHp != null) c.EnemyState.AvatarHealth = setup.EnemyCarryHp.Value;
                rec.PlayerAvatarMax = c.PlayerState.MaxAvatarHealth; rec.EnemyAvatarMax = c.EnemyState.MaxAvatarHealth;
                c.Spellbook.Clear();
                c.Spellbook.AddRange(BuildBook(loadoutP, playerKnobs, enemyKnobs, playerOnEnemy));
                c.SetEnemySpellbookForTests(BuildBook(loadoutE, enemyKnobs, playerKnobs, enemyOnPlayer));

                c.DealFormationHand(c.PlayerState);
                c.DealFormationHand(c.EnemyState);
                if (setup != null && setup.EnemyUnitCount > 0) { c.EnemyState.Hand.Clear(); c.EnemyState.Hand.AddRange(enemyDeck.Take(setup.EnemyUnitCount)); if (!setup.EnemyNormalResource) c.EnemyState.Resource = 999; }   // P1815: a forced enemy board size
                if (setup != null && setup.FreeFormation) { c.PlayerState.Resource = 999; c.EnemyState.Resource = 999; }
                int formation = setup?.PlayerFormation ?? 0;
                if (formation == 5)
                {   // P2404b: a player who SAVES: at most three cards (the three most expensive affordable), one per lane front first; the rest of the Resource is kept for the reinforcement windows
                    int placedSaver = 0;
                    foreach (Lane sl in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        if (placedSaver >= 3) break;
                        Card pick = c.PlayerState.Hand.Where(h => h.ResourceCost <= c.PlayerState.Resource && Fits(c.PlayerState, sl, h)).OrderByDescending(h => h.ResourceCost).ThenByDescending(h => h.Attack).FirstOrDefault();
                        if (pick != null && c.TryPlayCard(c.PlayerState, pick, sl)) placedSaver++;
                    }
                }
                else if (formation == 6)
                {   // P2445: MINIMUM SAVER: the top MinSaverN cards of the dealt hand by Attack + Health (ties by id) go through the production AutoFormation; every other card stays in hand for the windows
                    List<Card> all = c.PlayerState.Hand.ToList();
                    List<Card> top = all.OrderByDescending(h => h.Attack + h.Health).ThenBy(h => h.Id).Take(MinSaverN).ToList();
                    c.PlayerState.Hand.Clear(); c.PlayerState.Hand.AddRange(top);
                    AutoFormation.Deploy(c, c.PlayerState);
                    List<Card> unplayed = c.PlayerState.Hand.ToList();
                    var remaining = new List<Card>(all); foreach (Card t in top) remaining.Remove(t); remaining.AddRange(unplayed);
                    c.PlayerState.Hand.Clear(); c.PlayerState.Hand.AddRange(remaining);
                }
                else if (formation == 4) AutoDeployCapped(c, c.PlayerState);
                else if (formation == 3) RandomDeploy(c, c.PlayerState, new System.Random(seed + 17));
                else if (formation == 1) AutoFormation.Deploy(c, c.PlayerState);
                else
                {
                    if (formation == 2)
                    {
                        Card first = c.PlayerState.Hand.Where(h => h.ResourceCost <= c.PlayerState.Resource && Fits(c.PlayerState, Lane.Back, h)).OrderByDescending(h => h.Attack + h.Health).FirstOrDefault();
                        if (first != null) c.TryPlayCard(c.PlayerState, first, Lane.Back);
                    }

                    DeployWholeSquad(c, c.PlayerState);
                }
                if (setup != null && setup.CaptureSnapshot)
                    rec.Snapshot = AdaptiveEnemyHp.Capture(c, setup.StageId, setup.IsBoss, playerDeck, enemyDeck, playerEconomy, enemyEconomy, profile.AvatarLevel, null, loadoutP.Select(x => x.Id).ToList(), profile.Tier, AIArchetype.Balanced);
                rec.HandAfterFormation = c.PlayerState.Hand.Count; rec.MaxPlayerHand = rec.HandAfterFormation;
                rec.ResPlayerStart = c.PlayerState.Resource; rec.ResEnemyStart = c.EnemyState.Resource; rec.ResEnemyCap = c.EnemyState.ResourceCap;
                if (setup != null && setup.StagedDeploy) AutoDeployCapped(c, c.EnemyState); else if (setup != null && setup.SymmetricDeploy) DeployWholeSquad(c, c.EnemyState); else SimpleAIOpponent.TakeTurn(c, AIArchetype.Balanced);
                rec.ResPlayerAfterDeploy = c.PlayerState.Resource; rec.ResEnemyAfterDeploy = c.EnemyState.Resource;
                if (!c.ConfirmFormation()) return null;

                int deployed = BoostSide(c.PlayerState, playerKnobs) + BoostSide(c.EnemyState, enemyKnobs);
                {
                    var f = new List<double>();
                    foreach (PlayerBattleState sd in new[] { c.PlayerState, c.EnemyState })
                    {
                        foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back })
                        {
                            var us = sd.Lanes[l].Cards.Where(u => u != null && u.IsAlive).ToList();
                            f.Add(us.Sum(u => u.Attack)); f.Add(us.Sum(u => u.CurrentHealth)); f.Add(us.Count);
                        }
                    }

                    f.Add(c.PlayerState.Hand.Where(h => h.ResourceCost <= c.PlayerState.Resource).Sum(h => h.Attack));
                    f.Add(c.PlayerState.Hand.Count); f.Add(c.PlayerState.Resource);
                    f.Add(c.PlayerState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.Definition.Rarity >= 5)));
                    rec.Feat = f.ToArray();
                }

                rec.PlayerLaneUnits = new[] { c.PlayerState.Lanes[Lane.Front].Cards.Count, c.PlayerState.Lanes[Lane.Middle].Cards.Count, c.PlayerState.Lanes[Lane.Back].Cards.Count };
                rec.PlayerFormationText = string.Join(" | ", new[] { Lane.Front, Lane.Middle, Lane.Back }.Select(l => l + ": " + string.Join(", ", c.PlayerState.Lanes[l].Cards.Select(u => u.Definition.DisplayName))));
                foreach (bool isPlayer in new[] { true, false })
                    foreach (LaneState lane in (isPlayer ? c.PlayerState : c.EnemyState).Lanes.Values)
                        foreach (BattleCardInstance u in lane.Cards)
                        {
                            if (u == null) continue;
                            if (isPlayer) { rec.PlayerDeployed++; rec.PlayerPower += u.Definition.Attack + u.CurrentHealth; }
                            else { rec.EnemyDeployed++; rec.EnemyPower += u.Definition.Attack + u.CurrentHealth; }
                        }
                int pEnergy = playerKnobs.EnergyStart, eEnergy = enemyKnobs.EnergyStart;
                var perfCredited = new HashSet<BattleCardInstance>(); int perfCount = 0;
                var skillUnits = new List<BattleCardInstance>(); var skillAct = new Dictionary<BattleCardInstance, int>(); var skillDone = new HashSet<BattleCardInstance>(); var ashHeals = new Dictionary<BattleCardInstance, int>();
                void PerfectGain()
                {
                    if (setup?.PerfectEnergyGain == null || setup.PlayerCardLevels == null || setup.SkillMode == 3) return;
                    foreach (BattleCardInstance u in c.PlayerState.Lanes[Lane.Back].Cards)
                        if (u != null && u.Definition.Class == CardClass.Perfect && MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(u.Definition.Id) == MyriadOfDragons.Cards.CardSkillCatalog.PerfectBackDraw && !perfCredited.Contains(u))
                        {
                            perfCredited.Add(u);
                            if (!(perfCount == 0 || setup.SkillMode == 1 || (setup.SkillMode == 2 && perfCount < setup.ActivationCap))) continue;
                            perfCount++;
                            int before = pEnergy;
                            pEnergy = Math.Min(playerKnobs.EnergyCap, pEnergy + setup.PerfectEnergyGain[Math.Max(1, Math.Min(5, setup.PlayerCardLevels(u.Definition.Id).skillLevel)) - 1]);
                            rec.PerfectGain += pEnergy - before;
                        }
                }

                PerfectGain();
                int wavesLeft = setup != null ? setup.WaveCount : 0;
                var fracState = new Dictionary<BattleCardInstance, double>(); var fracBase = new Dictionary<BattleCardInstance, int>();
                var lifeBirth = new Dictionary<BattleCardInstance, int>(); var lifeDeath = new Dictionary<BattleCardInstance, int>();
                int stratWindowsDone = 0, perfActsDone = 0, trickleTaken = 0; var tempMarked = new List<BattleCardInstance>();
                var gate = new System.Random(unchecked(seed * 7919 + 13));
                bool pStrikeDecided = false, pStrikeOk = false, eStrikeDecided = false, eStrikeOk = false;
                bool playerFirst = (seed & 1) == 0;
                int cap = Math.Max(1, playerKnobs.MaxTicks);
                bool ended = false;

                for (int tick = 1; tick <= cap && !ended; tick++)
                {
                    if (playerKnobs.Bs33Order)
                    {
                        // BS33 step 1-2: the spell phase, against the pre-clash board. 'completed clashes' = tick - 1.
                        CastPhase(c, tick - 1, playerFirst, playerKnobs, enemyKnobs, rec, gate, ref pEnergy, ref eEnergy,
                            ref pStrikeDecided, ref pStrikeOk, ref eStrikeDecided, ref eStrikeOk);
                        NoteFirstDeath(rec, deployed, c, tick);
                        if (c.PlayerState.IsDefeated || c.EnemyState.IsDefeated) { FinishDeath(c, rec, tick); ended = true; break; }
                    }
                    else
                    {
                        Accrue(c.PlayerState, playerKnobs, ref pEnergy, rec);
                        Accrue(c.EnemyState, enemyKnobs, ref eEnergy, null);
                        TickCooldowns(c);
                    }

                    int leakToEnemy = 0, leakToPlayer = 0;
                    if (playerKnobs.ChipLeak > 0 || enemyKnobs.ChipLeak > 0)
                        foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                        {
                            LaneState pl = c.PlayerState.Lanes[lane], el = c.EnemyState.Lanes[lane];
                            bool pLive = pl.Cards.Any(u => u != null && u.IsAlive), eLive = el.Cards.Any(u => u != null && u.IsAlive);
                            if (pLive && eLive)
                            {
                                leakToEnemy += (int)Math.Round(pl.Cards.Where(u => u != null && u.IsAlive).Sum(u => u.Attack) * playerKnobs.ChipLeak, MidpointRounding.AwayFromZero);
                                leakToPlayer += (int)Math.Round(el.Cards.Where(u => u != null && u.IsAlive).Sum(u => u.Attack) * enemyKnobs.ChipLeak, MidpointRounding.AwayFromZero);
                            }
                        }

                    if (setup != null && setup.UseGameHooks)
                    {
                        TickCountProperty.SetValue(c, tick, null);
                        int e0 = c.Energy, ee0 = c.EnemyEnergy;
                        PoolEffectsMethod.Invoke(c, null);
                        pEnergy = Math.Min(playerKnobs.EnergyCap, pEnergy + Math.Max(0, c.Energy - e0)); eEnergy = Math.Min(enemyKnobs.EnergyCap, eEnergy + Math.Max(0, c.EnemyEnergy - ee0));
                        EnemyTrickleMethod.Invoke(c, null);
                    }

                    if (setup != null && setup.EnemyTrickleById != null)
                        foreach (var tr in setup.EnemyTrickleById)
                            if (tr.tick == tick)
                            {
                                c.EnemyState.Hand.Clear(); c.EnemyState.Hand.AddRange(tr.ids.Select(id => pool.First(x => x.Id == id))); c.EnemyState.Resource = 999;
                                AutoDeployCapped(c, c.EnemyState); c.EnemyState.Hand.Clear();
                                BoostNew(c.EnemyState, enemyKnobs, lifeBirth);
                            }

                    if (setup != null && setup.EnemyTrickle != null)
                        foreach (var tr in setup.EnemyTrickle)
                            if (tr.tick == tick)
                            {
                                c.EnemyState.Hand.Clear(); c.EnemyState.Hand.AddRange(enemyDeck.Skip(trickleTaken + setup.EnemyUnitCount).Take(tr.count)); trickleTaken += tr.count; c.EnemyState.Resource = 999;
                                AutoDeployCapped(c, c.EnemyState); c.EnemyState.Hand.Clear();
                                BoostNew(c.EnemyState, enemyKnobs, lifeBirth);
                            }

                    if (wavesLeft > 0 && setup.WaveDeck != null && AliveCount(c.EnemyState) == 0 && !c.EnemyState.IsDefeated)
                    {
                        wavesLeft--; rec.WavesDeployed++;
                        List<Card> wave = setup.WaveDeck(pool, new System.Random(seed * 31 + rec.WavesDeployed));
                        c.EnemyState.Hand.Clear(); c.EnemyState.Hand.AddRange(wave); c.EnemyState.Resource = 999;
                        AutoDeployCapped(c, c.EnemyState);
                        c.EnemyState.Hand.Clear();
                        BoostSide(c.EnemyState, enemyKnobs);
                    }

                    bool bothAlive = false; int pAvBefore = c.PlayerState.AvatarHealth, eAvBefore = c.EnemyState.AvatarHealth;
                    {
                        int pa = AliveCount(c.PlayerState), ea = AliveCount(c.EnemyState), act = 0;
                        foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back })
                            if (c.PlayerState.Lanes[l].Cards.Any(u => u != null && u.IsAlive) || c.EnemyState.Lanes[l].Cards.Any(u => u != null && u.IsAlive)) act++;
                        rec.ActiveLaneSum += act; rec.ActiveLaneSumMin1 += Math.Max(1, act);
                        if (pa > 0 && ea > 0) { rec.Watchable++; bothAlive = true; } else rec.EmptyBoardClashes++;
                        if (pa == 0 && ea == 0) rec.BothEmptyClashes++;
                    }

                    PerfectGain();
                    foreach (LaneState sl in c.PlayerState.Lanes.Values)
                        foreach (BattleCardInstance u in sl.Cards)
                            if (u != null && u.Ability != CardTriggerAbility.None && !skillUnits.Contains(u)) skillUnits.Add(u);
                    if (setup != null && setup.SkillMode > 0)
                        foreach (BattleCardInstance u in skillUnits)
                        {
                            if (u.Ability != CardTriggerAbility.AshRebirth || !u.IsAlive || u.CurrentHealth * 2 >= u.MaxHealth) continue;
                            ashHeals.TryGetValue(u, out int hn);
                            if (setup.SkillMode == 2 && hn >= setup.ActivationCap) continue;
                            if (setup.SkillMode == 3 && rec.AshHealsDone >= setup.AshActivations) continue;
                            rec.AshHealsDone++;
                            ashHeals[u] = hn + 1; u.Heal(u.AbilityMagnitude); rec.SkillActivations++; rec.SkillEffect += u.AbilityMagnitude;
                        }

                    foreach (PlayerBattleState sd in new[] { c.PlayerState, c.EnemyState })
                        foreach (LaneState ls in sd.Lanes.Values)
                            foreach (BattleCardInstance u in ls.Cards)
                            {
                                if (u == null || !u.IsAlive) continue;
                                if (!lifeBirth.ContainsKey(u)) { lifeBirth[u] = tick; if (sd == c.PlayerState) rec.PlayerStartHp += u.MaxHealth; else rec.EnemyStartHp += u.MaxHealth; }
                                ScenarioKnobs ku = sd == c.PlayerState ? playerKnobs : enemyKnobs;
                                if (ku.FracDamage > 0 && ku.FracDamage < 1)
                                {
                                    if (!fracBase.ContainsKey(u)) { fracBase[u] = u.Attack; fracState[u] = 0; }
                                    double raw = fracBase[u] * ku.FracDamage + fracState[u]; int eff = (int)Math.Floor(raw + 1e-9);
                                    fracState[u] = raw - eff; AttackProperty.SetValue(u, eff, null);
                                }
                            }

                    if (setup != null && setup.SkillMode == 3)
                    {
                        int remaining = Math.Max(0, setup.ActivationBudget - rec.SkillActivations);
                        int idx = 0;
                        // a Hex trigger is consumed even when its lane has no living enemy: let the units that face a living enemy use the budget first
                        Func<BattleCardInstance, int> faces = u => { foreach (Lane fl in new[] { Lane.Front, Lane.Middle, Lane.Back }) if (c.PlayerState.Lanes[fl].Cards.Contains(u)) { BattleCardInstance firstEnemy = c.EnemyState.Lanes[fl].Cards.FirstOrDefault(e => e != null && e.IsAlive); int laneAtk = c.PlayerState.Lanes[fl].Cards.Where(e => e != null && e.IsAlive).Sum(e => e.Attack); return firstEnemy != null && firstEnemy.CurrentHealth + firstEnemy.Shield > laneAtk ? 0 : 1; } return 1; };
                        foreach (BattleCardInstance u in skillUnits.OrderBy(x => x.Ability == CardTriggerAbility.HexSpark ? faces(x) : 0))
                        {
                            if (!u.IsAlive || u.HasUsedTrigger || u.Ability == CardTriggerAbility.AshRebirth) continue;
                            int allowed = setup.OnePerClash && (u.Ability == CardTriggerAbility.HexSpark || u.Ability == CardTriggerAbility.BattleMend) ? Math.Min(remaining, 1) : remaining;
                            if (idx++ >= allowed) { u.MarkTriggerUsed(); if (idx - 1 < remaining) tempMarked.Add(u); else skillDone.Add(u); }
                        }

                        if (perfActsDone < setup.PerfectActivations && setup.PerfectEnergyGain != null && setup.PlayerCardLevels != null)
                        {
                            BattleCardInstance pu = c.PlayerState.Lanes[Lane.Back].Cards.FirstOrDefault(u => u != null && u.IsAlive && u.Definition.Class == CardClass.Perfect && MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(u.Definition.Id) == MyriadOfDragons.Cards.CardSkillCatalog.PerfectBackDraw);
                            if (pu != null)
                            {
                                perfActsDone++; int before = pEnergy;
                                pEnergy = Math.Min(playerKnobs.EnergyCap, pEnergy + setup.PerfectEnergyGain[Math.Max(1, Math.Min(5, setup.PlayerCardLevels(pu.Definition.Id).skillLevel)) - 1]);
                                rec.PerfectGain += pEnergy - before; rec.SkillActivations++;
                            }
                        }
                    }

                    Dictionary<BattleCardInstance, int> pre = SnapshotLiving(c);
                    var preLane = new Dictionary<BattleCardInstance, (bool player, int lane)>();
                    foreach (Lane pl2 in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        foreach (BattleCardInstance u2 in c.PlayerState.Lanes[pl2].Cards) if (u2 != null) preLane[u2] = (true, (int)pl2);
                        foreach (BattleCardInstance u2 in c.EnemyState.Lanes[pl2].Cards) if (u2 != null) preLane[u2] = (false, (int)pl2);
                    }
                    TurnResolutionResult last = c.ResolveTurnAndAdvance(playerKnobs.EmptyBoardRamp && SnapshotLiving(c).Count == 0 ? Math.Max(ResolverTick(tick, playerKnobs), LaneBattleResolver.OvertimeStartTick) : ResolverTick(tick, playerKnobs));
                    rec.Ticks = tick;
                    foreach (var kv in pre) { int d = kv.Value - Math.Max(0, kv.Key.CurrentHealth); if (d <= 0) continue; if (kv.Key.IsPlayerOwned) rec.PlayerUnitHpLost += d; else rec.EnemyUnitHpLost += d; }
                    {
                        int lostP = pAvBefore - c.PlayerState.AvatarHealth, lostE = eAvBefore - c.EnemyState.AvatarHealth;
                        if (bothAlive)
                        {
                            rec.OverflowAvatarHp += Math.Max(0, lostP) + Math.Max(0, lostE);
                            if (playerKnobs.OverkillFactor < 1.0)
                            {
                                if (lostP > 0) c.PlayerState.AvatarHealth = pAvBefore - (int)Math.Round(lostP * playerKnobs.OverkillFactor, MidpointRounding.AwayFromZero);
                                if (lostE > 0) c.EnemyState.AvatarHealth = eAvBefore - (int)Math.Round(lostE * playerKnobs.OverkillFactor, MidpointRounding.AwayFromZero);
                            }
                        }
                        else rec.SiegeAvatarHp += Math.Max(0, lostP) + Math.Max(0, lostE);
                        foreach (BattleCardInstance u in lifeBirth.Keys) if (!u.IsAlive && !lifeDeath.ContainsKey(u)) lifeDeath[u] = tick;
                    }

                    foreach (BattleCardInstance u in tempMarked) if (u.IsAlive) UsedTriggerProperty.SetValue(u, false, null);
                    tempMarked.Clear();
                    foreach (BattleCardInstance u in skillUnits)
                    {
                        if (!u.HasUsedTrigger || skillDone.Contains(u)) continue;
                        rec.SkillActivations++; rec.SkillEffect += u.AbilityMagnitude;
                        skillAct.TryGetValue(u, out int an); an++; skillAct[u] = an;
                        bool again = setup != null && (setup.SkillMode == 1 || (setup.SkillMode == 2 && an < setup.ActivationCap) || (setup.SkillMode == 3 && u.Ability != CardTriggerAbility.AshRebirth && rec.SkillActivations < setup.ActivationBudget)) && u.IsAlive;
                        if (again) UsedTriggerProperty.SetValue(u, false, null); else skillDone.Add(u);
                    }

                    rec.MaxPlayerHand = Math.Max(rec.MaxPlayerHand, c.PlayerState.Hand.Count);
                    if (leakToEnemy > 0) c.EnemyState.AvatarHealth = Math.Max(0, c.EnemyState.AvatarHealth - leakToEnemy);
                    if (leakToPlayer > 0) c.PlayerState.AvatarHealth = Math.Max(0, c.PlayerState.AvatarHealth - leakToPlayer);
                    if (tick == 1) rec.BothWipedAfterClash1 = SnapshotLiving(c).Count == 0;
                    if (tick == 1 && playerKnobs.TutorialEnergyAfterClash1 >= 0) pEnergy = Math.Min(playerKnobs.EnergyCap, playerKnobs.TutorialEnergyAfterClash1);
                    rec.ClashUnitHp += LossSince(pre);
                    foreach (KeyValuePair<BattleCardInstance, int> pk2 in pre)
                    {
                        int lost2 = Math.Max(0, pk2.Value - (pk2.Key.IsAlive ? pk2.Key.CurrentHealth : 0));
                        if (lost2 > 0 && preLane.TryGetValue(pk2.Key, out var where2)) { if (where2.player) rec.LaneDmgToPlayer[where2.lane] += lost2; else rec.LaneDmgToEnemy[where2.lane] += lost2; }
                    }
                    rec.ClashAvatarHp += last.DamageDealtToSideA + last.DamageDealtToSideB + leakToEnemy + leakToPlayer;
                    if (last.DamageDealtToSideA + last.DamageDealtToSideB + leakToEnemy + leakToPlayer == 0 && LossSince(pre) == 0) { rec.StallTicks++; stallRun++; rec.LongestStall = Math.Max(rec.LongestStall, stallRun); }
                    else stallRun = 0;
                    NoteFirstDeath(rec, deployed, c, tick);
                    onTick?.Invoke(tick, c, last, rec);

                    if (c.PlayerState.IsDefeated || c.EnemyState.IsDefeated) { FinishDeath(c, rec, tick); ended = true; break; }
                    if (tick >= cap) break;

                    if (playerKnobs.Bs33Order)
                    {
                        TickCooldowns(c);
                        Accrue(c.PlayerState, playerKnobs, ref pEnergy, rec);
                        Accrue(c.EnemyState, enemyKnobs, ref eEnergy, null);
                    }

                    if (Array.IndexOf(playerKnobs.ReinforcementWindows, tick) >= 0)
                    {
                        if (setup != null && setup.SkillMode == 3 && stratWindowsDone < setup.StrategistWindows && setup.StrategistResourceGain != null && setup.PlayerCardLevels != null)
                        {
                            BattleCardInstance su = c.PlayerState.Lanes.Values.SelectMany(l => l.Cards).FirstOrDefault(u => u != null && u.IsAlive && MyriadOfDragons.Cards.CardSkillCatalog.ArchetypeOf(u.Definition.Id) == MyriadOfDragons.Cards.CardSkillCatalog.StrategistDraw);
                            if (su != null)
                            {
                                stratWindowsDone++; int before = c.PlayerState.Resource;
                                c.PlayerState.Resource = Math.Min(c.PlayerState.ResourceCap, c.PlayerState.Resource + setup.StrategistResourceGain[Math.Max(1, Math.Min(5, setup.PlayerCardLevels(su.Definition.Id).skillLevel)) - 1]);
                                rec.StrategistGain += c.PlayerState.Resource - before; rec.SkillActivations++;
                            }
                        }

                        deployed += Reinforce(c, true, playerKnobs, rec, ref pEnergy);
                        PerfectGain();
                        deployed += Reinforce(c, false, enemyKnobs, rec, ref eEnergy);
                    }

                    if (!playerKnobs.Bs33Order)
                    {
                        if (playerKnobs.ForcedSpellId != null && tick == playerKnobs.ForcedAtCompleted && !rec.ForcedDone) ForceCast(c, playerKnobs, rec);
                        CastPhase(c, tick, playerFirst, playerKnobs, enemyKnobs, rec, gate, ref pEnergy, ref eEnergy,
                            ref pStrikeDecided, ref pStrikeOk, ref eStrikeDecided, ref eStrikeOk);
                        NoteFirstDeath(rec, deployed, c, tick);
                        if (c.PlayerState.IsDefeated || c.EnemyState.IsDefeated) { FinishDeath(c, rec, tick); ended = true; break; }
                    }
                }

                if (!ended)
                {
                    float pf = c.PlayerState.MaxAvatarHealth > 0 ? (float)c.PlayerState.AvatarHealth / c.PlayerState.MaxAvatarHealth : 0f;
                    float ef = c.EnemyState.MaxAvatarHealth > 0 ? (float)c.EnemyState.AvatarHealth / c.EnemyState.MaxAvatarHealth : 0f;
                    if (Math.Abs(pf - ef) < 1e-6f) rec.End = EndKind.CapDraw;
                    else { rec.End = EndKind.CapHealthWin; rec.PlayerWon = pf > ef; rec.EnemyWon = ef > pf; }
                }

                rec.PlayerAvatarEnd = c.PlayerState.AvatarHealth;
                rec.EnemyAvatarEnd = c.EnemyState.AvatarHealth;
                foreach (BattleCardInstance u in lifeBirth.Keys)
                    if (u.SkillsV2)
                    {
                        if (!rec.V2.TryGetValue(u.SkillV2Archetype, out int[] v2)) rec.V2[u.SkillV2Archetype] = v2 = new int[4];
                        if (u.IsPlayerOwned) { v2[0] += u.SkillV2Budget.Used; v2[2]++; } else { v2[1] += u.SkillV2Budget.Used; v2[3]++; }
                    }

                foreach (var kv in lifeBirth) rec.UnitLifetimes.Add((lifeDeath.TryGetValue(kv.Key, out int dt) ? dt : rec.Ticks) - kv.Value + 1);
                rec.PlayerUnitsEnd = AliveCount(c.PlayerState); rec.EnemyUnitsEnd = AliveCount(c.EnemyState);
                return rec;
            }
            finally
            {
                _pSide = null; _eSide = null; _pCap = 3; _eCap = 3;
                PlayerBattleState.ClearShuffleSeedForTests();
                LaneBattleResolver.ResetRulesToDefault();
                dispose(c);
            }
        }

        private static void OnCast(MatchRecord rec, bool player, int unitHp, int avatarHp, int killed, int prevented, int unitsBefore)
        {
            rec.SpellUnitHp += unitHp;
            rec.SpellAvatarHp += avatarHp;
            rec.ResistancePrevented += prevented;
            rec.Casts.Add(new CastEvent { Player = player, UnitHp = unitHp, AvatarHp = avatarHp, UnitsKilled = killed, ResistancePrevented = prevented, UnitsBefore = unitsBefore });
        }

        private static void FinishDeath(BattleController c, MatchRecord rec, int tick)
        {
            bool p = c.PlayerState.IsDefeated, e = c.EnemyState.IsDefeated;
            rec.Ticks = Math.Max(rec.Ticks, tick);
            rec.PlayerAvatarEnd = c.PlayerState.AvatarHealth;
            rec.EnemyAvatarEnd = c.EnemyState.AvatarHealth;
            if (p && e) { rec.End = EndKind.BothKo; return; }
            rec.End = EndKind.Ko;
            rec.PlayerWon = e;
            rec.EnemyWon = p;
            rec.WinnerTick = tick;
        }

        // ------------------------------------------------------------------ energy / cooldown
        private static void Accrue(PlayerBattleState side, ScenarioKnobs k, ref int energy, MatchRecord countCapped)
        {
            int back = side.Lanes[Lane.Back].Cards.Count(u => u.IsAlive) * k.EnergyPerLivingBackCard;
            if (energy >= k.EnergyCap && countCapped != null) countCapped.EnergyCappedTicks++;
            energy = Math.Min(k.EnergyCap, energy + k.EnergyBasePerTick + back);
        }

        private static void TickCooldowns(BattleController c)
        {
            foreach (AvatarSpell s in c.Spellbook) s.TickCooldown();
            foreach (AvatarSpell s in c.EnemySpellbook) s.TickCooldown();
        }

        // ------------------------------------------------------------------ casting
        private static void CastPhase(BattleController c, int completed, bool playerFirst, ScenarioKnobs pk, ScenarioKnobs ek, MatchRecord rec, System.Random gate,
            ref int pEnergy, ref int eEnergy, ref bool pStrikeDecided, ref bool pStrikeOk, ref bool eStrikeDecided, ref bool eStrikeOk)
        {
            if (playerFirst)
            {
                TryCast(c, true, completed, pk, ek, rec, gate, ref pEnergy, ref pStrikeDecided, ref pStrikeOk);
                if (!c.EnemyState.IsDefeated && !c.PlayerState.IsDefeated)
                    TryCast(c, false, completed, ek, pk, rec, gate, ref eEnergy, ref eStrikeDecided, ref eStrikeOk);
            }
            else
            {
                TryCast(c, false, completed, ek, pk, rec, gate, ref eEnergy, ref eStrikeDecided, ref eStrikeOk);
                if (!c.EnemyState.IsDefeated && !c.PlayerState.IsDefeated)
                    TryCast(c, true, completed, pk, ek, rec, gate, ref pEnergy, ref pStrikeDecided, ref pStrikeOk);
            }
        }

        private static void TryCast(BattleController c, bool player, int completed, ScenarioKnobs own, ScenarioKnobs defender, MatchRecord rec, System.Random gate,
            ref int energy, ref bool strikeDecided, ref bool strikeOk)
        {
            if (own.Policy == CasterPolicy.None) return;
            int casts = player ? rec.PlayerCasts : rec.EnemyCasts;
            if (casts >= own.MaxCastsPerBattle || completed < own.EarliestCastCompleted) return;

            List<AvatarSpell> book = player ? c.Spellbook : c.EnemySpellbook;
            PlayerBattleState self = player ? c.PlayerState : c.EnemyState;
            PlayerBattleState other = player ? c.EnemyState : c.PlayerState;
            int strikes = player ? rec.PlayerStrikes : rec.EnemyStrikes;
            int idx; Lane lane; RepositionTarget repo = null;

            if (own.Policy == CasterPolicy.HumanHalf && gate.NextDouble() >= 0.5) return;
            if (own.Policy == CasterPolicy.HumanLike || own.Policy == CasterPolicy.HumanHalf)
            {
                if (!BattleRedesignPolicies.SelectHumanLike(book, energy, completed, self, other, own, defender, strikes, out idx, out lane)) return;
            }
            else if (own.Policy == CasterPolicy.GreedyBook)
            {   // P2400: the worst case: every clash cast the FIRST spell of the book that is off cooldown and affordable (an Avatar strike only from AvatarStrikeMinTick); one cast per side per clash (this method is called once per side per clash)
                idx = -1; lane = Lane.Front;
                for (int bi = 0; bi < book.Count; bi++)
                {
                    AvatarSpell cand = book[bi];
                    if (!cand.IsOffCooldown || cand.EnergyCost > energy) continue;
                    if (cand.Effect == SpellEffect.AvatarStrike && (completed < own.AvatarStrikeMinTick || strikes >= own.AvatarStrikeCapPerSide)) continue;
                    idx = bi; break;
                }

                if (idx < 0) return;
            }
            else
            {
                if (!AISpellCaster.TrySelectCast(book, energy, completed, self, other, out idx, out lane, out repo)) return;
                AvatarSpell chosen = book[idx];
                if (chosen.Effect == SpellEffect.AvatarStrike && (completed < own.AvatarStrikeMinTick || strikes >= own.AvatarStrikeCapPerSide)) return;
                bool pass;
                if (chosen.Effect == SpellEffect.AvatarStrike)
                {
                    if (!strikeDecided) { strikeDecided = true; strikeOk = gate.NextDouble() < AvatarStrikeCommitProbability; }
                    pass = strikeOk;
                }
                else pass = gate.NextDouble() < NonStrikeGateProbability;
                if (!pass) return;
            }

            AvatarSpell spell = book[idx];
            int castsBefore = rec.Casts.Count;
            spell.PutOnCooldown();
            energy -= spell.EnergyCost;
            spell.Cast(self, other, lane, repo);
            if (rec.Casts.Count > castsBefore)
            {
                CastEvent e = rec.Casts[rec.Casts.Count - 1];
                e.Player = player; e.Tick = completed; e.SpellId = spell.Id; e.Effect = spell.Effect;
            }

            if (player) { rec.PlayerCasts++; if (spell.Effect == SpellEffect.AvatarStrike) rec.PlayerStrikes++; }
            else { rec.EnemyCasts++; if (spell.Effect == SpellEffect.AvatarStrike) rec.EnemyStrikes++; }
        }

        // ------------------------------------------------------------------ units
        private static readonly System.Reflection.PropertyInfo TickCountProperty = typeof(BattleController).GetProperty("TickCount");
        private static readonly System.Reflection.MethodInfo PoolEffectsMethod = typeof(BattleController).GetMethod("ApplySkillsV2PoolEffects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        private static readonly System.Reflection.MethodInfo EnemyTrickleMethod = typeof(BattleController).GetMethod("ApplyEnemyTrickle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        private static readonly System.Reflection.PropertyInfo UsedTriggerProperty = typeof(BattleCardInstance).GetProperty("HasUsedTrigger");
        private static PlayerBattleState _pSide, _eSide; private static int _pCap = 3, _eCap = 3;
        internal static int CapOf(PlayerBattleState side) => side == _pSide ? _pCap : side == _eSide ? _eCap : 3;
        internal static bool Fits(PlayerBattleState side, Lane lane, Card card) => side.Lanes[lane].HasRoomFor(card) && side.Lanes[lane].SlotsUsed + card.SlotWeight <= CapOf(side);

        /// <summary>The production AutoFormation.Deploy rule, honouring the slot caps (identical to production at cap 3).</summary>
        public static void AutoDeployCapped(BattleController controller, PlayerBattleState side)
        {
            bool deployed;
            do
            {
                deployed = false;
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                {
                    Card candidate = side.Hand.Where(c => c.ResourceCost <= side.Resource && Fits(side, lane, c)).OrderBy(c => c.SlotWeight).ThenByDescending(c => c.ResourceCost).ThenByDescending(c => c.Attack).ThenBy(c => c.Id).FirstOrDefault();
                    if (candidate != null && controller.TryPlayCard(side, candidate, lane)) deployed = true;
                }
            } while (deployed);
        }

        private static int AliveCount(PlayerBattleState side) => side.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive));

        private static int LiveHp(PlayerBattleState s) => s.Lanes.Values.Sum(l => l.Cards.Where(u => u != null && u.IsAlive).Sum(u => u.CurrentHealth));
        private static int LiveAtk(PlayerBattleState s) => s.Lanes.Values.Sum(l => l.Cards.Where(u => u != null && u.IsAlive).Sum(u => u.Attack));

        private static void ForceCast(BattleController c, ScenarioKnobs k, MatchRecord rec)
        {
            AvatarSpell spell = c.Spellbook.FirstOrDefault(x => x.Id == k.ForcedSpellId);
            if (spell == null) return;
            PlayerBattleState self = c.PlayerState, other = c.EnemyState;
            Lane lane = Lane.Front;
            switch (spell.Effect)
            {
                case SpellEffect.LaneDamage: case SpellEffect.CrossLaneDamage: case SpellEffect.AllLaneDamage:
                    lane = new[] { Lane.Front, Lane.Middle, Lane.Back }.OrderByDescending(l => other.Lanes[l].Cards.Count(u => u != null && u.IsAlive)).ThenByDescending(l => other.Lanes[l].Cards.Where(u => u != null && u.IsAlive).Sum(u => u.CurrentHealth)).First();
                    break;
                case SpellEffect.LaneHeal:
                    lane = new[] { Lane.Front, Lane.Middle, Lane.Back }.OrderByDescending(l => self.Lanes[l].Cards.Where(u => u != null && u.IsAlive).Sum(u => u.MaxHealth - u.CurrentHealth)).ThenByDescending(l => self.Lanes[l].Cards.Count(u => u != null && u.IsAlive)).First();
                    break;
                case SpellEffect.LaneAttackBuff:
                    lane = new[] { Lane.Front, Lane.Middle, Lane.Back }.OrderByDescending(l => self.Lanes[l].Cards.Count(u => u != null && u.IsAlive)).First();
                    break;
            }

            int laneUnits = (spell.Effect == SpellEffect.LaneDamage ? other : self).Lanes[lane].Cards.Count(u => u != null && u.IsAlive);
            int eUnitsBefore = AliveCount(other), eHpBefore = LiveHp(other), pHpBefore = LiveHp(self), pAtkBefore = LiveAtk(self), avBefore = other.AvatarHealth;
            spell.Cast(self, other, lane, null);
            rec.ForcedDone = true; rec.ForcedLaneUnits = laneUnits;
            rec.ForcedKilled = eUnitsBefore - AliveCount(other);
            rec.ForcedHpRemoved = Math.Max(0, eHpBefore - LiveHp(other));
            rec.ForcedHealed = Math.Max(0, LiveHp(self) - pHpBefore);
            rec.ForcedAtkAdded = Math.Max(0, LiveAtk(self) - pAtkBefore);
            rec.ForcedAvatar = Math.Max(0, avBefore - other.AvatarHealth);
            rec.ForcedWholeLane = spell.Effect == SpellEffect.LaneDamage && laneUnits > 0 && rec.ForcedKilled >= laneUnits;
        }

        private static void ScaleAttack(BattleCardInstance unit, ScenarioKnobs k)
        {
            if (k.AtkScale <= 0 || k.AtkScale >= 1) return;
            int scaled = Math.Max(1, (int)Math.Floor(unit.Attack * k.AtkScale + 0.5));
            AttackProperty.SetValue(unit, scaled, null);
        }

        private static readonly System.Reflection.PropertyInfo AttackProperty = typeof(BattleCardInstance).GetProperty("Attack");

        private static void BoostNew(PlayerBattleState side, ScenarioKnobs k, Dictionary<BattleCardInstance, int> seen)
        {
            foreach (LaneState lane in side.Lanes.Values)
                foreach (BattleCardInstance unit in lane.Cards)
                {
                    if (unit == null || seen.ContainsKey(unit)) continue;
                    int delta = k.HpDeltaFor(unit.Definition); if (delta > 0) unit.BuffMaxHealth(delta);
                    int ad = k.AtkDeltaFor(unit.Definition); if (ad > 0) unit.BuffAttack(ad);
                    ScaleAttack(unit, k);
                }
        }

        private static int BoostSide(PlayerBattleState side, ScenarioKnobs k)
        {
            int count = 0;
            foreach (LaneState lane in side.Lanes.Values)
                foreach (BattleCardInstance unit in lane.Cards)
                {
                    if (unit == null) continue;
                    count++;
                    int delta = k.HpDeltaFor(unit.Definition);
                    if (delta > 0) unit.BuffMaxHealth(delta);
                    int ad = k.AtkDeltaFor(unit.Definition);
                    if (ad > 0) unit.BuffAttack(ad);
                    ScaleAttack(unit, k);
                }

            return count;
        }

        private static Dictionary<BattleCardInstance, int> SnapshotLiving(BattleController c)
        {
            var map = new Dictionary<BattleCardInstance, int>();
            foreach (PlayerBattleState side in new[] { c.PlayerState, c.EnemyState })
                foreach (LaneState lane in side.Lanes.Values)
                    foreach (BattleCardInstance u in lane.Cards)
                        if (u != null && u.IsAlive) map[u] = u.CurrentHealth;
            return map;
        }

        private static int LossSince(Dictionary<BattleCardInstance, int> pre)
        {
            int loss = 0;
            foreach (KeyValuePair<BattleCardInstance, int> kv in pre)
                loss += Math.Max(0, kv.Value - (kv.Key.IsAlive ? kv.Key.CurrentHealth : 0));
            return loss;
        }

        private static void NoteFirstDeath(MatchRecord rec, int deployed, BattleController c, int tick)
        {
            if (rec.FirstUnitDeathTick > 0) return;
            int living = 0;
            foreach (PlayerBattleState side in new[] { c.PlayerState, c.EnemyState })
                foreach (LaneState lane in side.Lanes.Values)
                    living += lane.Cards.Count(u => u != null && u.IsAlive);
            if (living < deployed) rec.FirstUnitDeathTick = Math.Max(1, tick);
        }

        internal static int ResolverTick(int tick, ScenarioKnobs k)
        {
            int t = Math.Max(1, tick - k.TickShift);
            if (k.LateOvertimeAt > 0)
            {
                if (tick >= k.LateOvertimeAt) t = LaneBattleResolver.LateOvertimeStartTick + (tick - k.LateOvertimeAt);
                else t = Math.Min(t, LaneBattleResolver.LateOvertimeStartTick - 1);
            }

            return t;
        }

        private static int Reinforce(BattleController c, bool player, ScenarioKnobs k, MatchRecord rec, ref int energy)
        {
            PlayerBattleState side = player ? c.PlayerState : c.EnemyState;
            int deployed = 0;
            if (k.ShippedResourceReinforcement)
            {
                if (!player) return 0;
                while (true)
                {
                    Card best = null; Lane? spot = null;
                    foreach (Card card in side.Hand.OrderByDescending(h => h.Attack + h.Health))
                    {
                        if (card.ResourceCost > side.Resource) continue;
                        foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back })
                            if (Fits(side, l, card)) { spot = l; break; }
                        if (spot != null) { best = card; break; }
                    }

                    if (best == null || !c.TryPlayCard(side, best, spot.Value)) break;
                    BattleCardInstance added = side.Lanes[spot.Value].Cards[^1];
                    int d = k.HpDeltaFor(added.Definition);
                    if (d > 0) added.BuffMaxHealth(d);
                    int ad2 = k.AtkDeltaFor(added.Definition);
                    if (ad2 > 0) added.BuffAttack(ad2);
                    ScaleAttack(added, k);
                    rec.Reinforcements++;
                    int ri2 = Math.Max(0, Math.Min(7, best.Rarity));
                    rec.ReinforcementsByRarity[ri2]++;
                    deployed++;
                }

                return deployed;
            }

            if (k.ReinforcementEnergyCostByRarity == null) return 0;
            for (int n = 0; n < k.ReinforcementsPerWindow; n++)
            {
                Card pick = null; int cost = 0;
                foreach (Card card in side.Hand.OrderByDescending(h => h.Attack + h.Health))
                {
                    int r = Math.Max(0, Math.Min(k.ReinforcementEnergyCostByRarity.Length - 1, card.Rarity));
                    int price = k.ReinforcementEnergyCostByRarity[r];
                    if (price > energy) continue;
                    pick = card; cost = price; break;
                }

                if (pick == null) break;
                side.Resource = Math.Max(side.Resource, pick.ResourceCost);
                Lane? lane = null;
                foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (Fits(side, l, pick)) { lane = l; break; }
                if (lane == null) break;
                if (!c.TryPlayCard(side, pick, lane.Value)) break;

                BattleCardInstance added = side.Lanes[lane.Value].Cards[^1];
                int delta = k.HpDeltaFor(added.Definition);
                if (delta > 0) added.BuffMaxHealth(delta);
                int ad3 = k.AtkDeltaFor(added.Definition);
                if (ad3 > 0) added.BuffAttack(ad3);
                ScaleAttack(added, k);
                energy -= cost;
                rec.Reinforcements++;
                int ri = Math.Max(0, Math.Min(7, pick.Rarity));
                rec.ReinforcementsByRarity[ri]++;
                rec.ReinforcementEnergyByRarity[ri] += cost;
                deployed++;
            }

            return deployed;
        }

        public static void RandomDeploy(BattleController controller, PlayerBattleState side, System.Random rng)
        {
            while (true)
            {
                var options = new List<(Card card, Lane lane)>();
                foreach (Card card in side.Hand.Where(h => h.ResourceCost <= side.Resource))
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                        if (Fits(side, lane, card)) options.Add((card, lane));
                if (options.Count == 0) return;
                var pick = options[rng.Next(options.Count)];
                if (!controller.TryPlayCard(side, pick.card, pick.lane)) return;
            }
        }

        public static void DeployWholeSquad(BattleController controller, PlayerBattleState side)
        {
            bool placed = true;
            while (placed)
            {
                placed = false;
                foreach (Card card in side.Hand.OrderByDescending(h => h.Attack + h.Health).ToList())
                {
                    if (card.ResourceCost > side.Resource) continue;
                    foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    {
                        if (!Fits(side, lane, card)) continue;
                        if (controller.TryPlayCard(side, card, lane)) { placed = true; break; }
                    }

                    if (placed) break;
                }
            }
        }

        // ------------------------------------------------------------------ many battles
        public static List<MatchRecord> Run(List<Card> pool, ProfileConfig profile, ScenarioKnobs playerKnobs, ScenarioKnobs enemyKnobs,
            IReadOnlyList<int> seeds, Func<BattleController> createController, Action<BattleController> dispose, MatchSetup setup = null)
        {
            var records = new List<MatchRecord>(seeds.Count);
            foreach (int seed in seeds)
            {
                MatchRecord r = PlayOne(pool, profile, playerKnobs, enemyKnobs, seed, createController, dispose, setup);
                if (r != null) records.Add(r);
            }

            return records;
        }

        public static int SeedStride = 1;   // P2044: 17 reproduces the seeds 1000 + 17 i of AdaptiveStageWinTests
        public static int MinSaverN = 5;      // P2445
        public static IReadOnlyList<int> Seeds(int count, int start = 1000) => Enumerable.Range(0, count).Select(i => start + i * SeedStride).ToList();

        // ------------------------------------------------------------------ report helpers
        public static string F(double v, string fmt = "0.00") => v.ToString(fmt, CultureInfo.InvariantCulture);
        public static string Pct(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

        public static string MarkdownHeader() =>
            "| scenario | profile | battles | casts/side (P/E) | ticks avg/median | KO / cap | true draw | P win | E win | spell share unit/avatar | clashes to 1st unit death | victory tick |\n" +
            "|---|---|---|---|---|---|---|---|---|---|---|---|\n";

        public static string MarkdownRow(ScenarioMetrics m) =>
            $"| {m.Label} | {m.Profile} | {m.Battles} | {F(m.CastsPerSidePerBattle)} ({F(m.PlayerCastsPerBattle)}/{F(m.EnemyCastsPerBattle)}) | {F(m.AverageTicks)} / {F(m.MedianTicks, "0.#")} | " +
            $"{Pct(m.KoRate)} / {Pct(m.CapRate)} | {Pct(m.TrueDrawRate)} | {Pct(m.PlayerWinRate)} | {Pct(m.EnemyWinRate)} | {Pct(m.SpellShareOfUnitDamage)} / {Pct(m.SpellShareOfAvatarDamage)} | " +
            $"{F(m.AverageClashesBeforeFirstUnitDeath)} ({F(m.BattlesWithAUnitDeathRate * 100, "0")}% had one) | {F(m.AverageVictoryTick)} |\n";
    }
}
