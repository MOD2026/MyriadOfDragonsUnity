using System.Linq;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// CR-1988 (P1991 S6, S7): the two skills V2 effects that act on a side's pools rather than on units: Strategist (Resource at an open reinforcement window) and Perfect (Energy each clash while a Back-lane card with the skill lives).
    /// Plain static methods over the board (no timing): the controller calls them at the right moment. Each spends the unit's own <see cref="SkillBudget"/> (once per clash, per battle); nothing here calls another skill (no recursion).
    /// </summary>
    public static class SkillsV2Effects
    {
        public const int EnergyCap = 100;

        /// <summary>
        /// Strategist: at an OPEN reinforcement window each living unit with the Strategist skill (and activations left) gives the side Resource equal to its per-activation amount, never above the Resource cap. Returns the Resource actually gained.
        /// </summary>
        public static int ApplyStrategistWindow(PlayerBattleState side, int clash)
        {
            if (side == null) return 0;
            int gained = 0;
            foreach (LaneState lane in side.Lanes.Values)
                foreach (BattleCardInstance unit in lane.Cards)
                {
                    if (!unit.IsAlive || !unit.SkillsV2 || unit.SkillV2Archetype != CardSkillsV2.Strategist) continue;
                    if (side.Resource >= side.ResourceCap) break;
                    if (!unit.SkillV2Budget.TrySpend(unit.ClashIndex)) continue;
                    int room = side.ResourceCap - side.Resource, add = System.Math.Min(room, unit.SkillV2PerActivation);
                    side.Resource += add; gained += add;
                }
            return gained;
        }

        /// <summary>
        /// Perfect: each living Back-lane unit with the Perfect skill gives its per-activation amount of Energy this clash (at most 12 clashes per unit, once per clash). Returns the Energy to add (the caller caps the pool at <see cref="EnergyCap"/>).
        /// </summary>
        /// <summary>P2422 (Battle V2): how many Perfect triggers are valid this clash (the same units, budget and once-per-clash rule as <see cref="PerfectEnergyGain"/>); each one spends its activation. The amount is not read here.</summary>
        public static int PerfectTriggers(PlayerBattleState side)
        {
            if (side == null) return 0;
            int triggers = 0;
            foreach (BattleCardInstance unit in side.Lanes[Lane.Back].Cards)
            {
                if (!unit.IsAlive || !unit.SkillsV2 || unit.SkillV2Archetype != CardSkillsV2.Perfect) continue;
                if (unit.SkillV2Budget.TrySpend(unit.ClashIndex)) triggers++;
            }
            return triggers;
        }

        /// <summary>P2422 (Battle V2): the Resource a side's Perfect triggers grant now: V2PerfectResourcePerTrigger each, never past the per-side-per-battle total already granted, never above the Resource cap. No recursion: it reads no Resource-based trigger.</summary>
        public static int PerfectResourceGrant(PlayerBattleState side, int triggers)
        {
            if (side == null || triggers <= 0) return 0;
            int room = BattleRules.V2PerfectResourcePerSidePerBattle - side.PerfectResourceGranted;
            if (room <= 0) return 0;
            int added = side.AddResourceCapped(System.Math.Min(room, triggers * BattleRules.V2PerfectResourcePerTrigger));
            side.PerfectResourceGranted += added;
            return added;
        }

        public static int PerfectEnergyGain(PlayerBattleState side)
        {
            if (side == null) return 0;
            int gain = 0;
            foreach (BattleCardInstance unit in side.Lanes[Lane.Back].Cards)
            {
                if (!unit.IsAlive || !unit.SkillsV2 || unit.SkillV2Archetype != CardSkillsV2.Perfect) continue;
                if (unit.SkillV2Budget.TrySpend(unit.ClashIndex)) gain += unit.SkillV2PerActivation;
            }
            return gain;
        }

        /// <summary>The pool after adding a gain, capped.</summary>
        public static int AddCapped(int pool, int gain, int cap) => System.Math.Min(cap, pool + System.Math.Max(0, gain));
    }
}
