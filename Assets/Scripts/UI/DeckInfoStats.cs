using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.UI
{
    /// <summary>Pure data for the Lineup Deck Info panel. It deliberately contains no uGUI state.</summary>
    public static class DeckInfoStats
    {
        public readonly struct CardEntry
        {
            public readonly int Cost, Attack, Health;
            public readonly CardElement Element;
            public readonly CardClass Class;
            public readonly SkillTag Family;
            public readonly Lane? Placement;

            public CardEntry(int cost, int attack, int health, CardElement element, CardClass @class, SkillTag family, Lane? placement = null)
            { Cost = cost; Attack = attack; Health = health; Element = element; Class = @class; Family = family; Placement = placement; }
        }

        public readonly struct LaneTotals
        {
            public readonly int Attack, Health, Energy;
            public LaneTotals(int attack, int health, int energy) { Attack = attack; Health = health; Energy = energy; }
        }

        public readonly struct SynergyLine
        {
            public readonly SkillTag Family;
            public readonly int Count, AttackBonus, HealthBonus;
            public readonly bool Active;
            public SynergyLine(SkillTag family, int count, int attackBonus, int healthBonus, bool active)
            { Family = family; Count = count; AttackBonus = attackBonus; HealthBonus = healthBonus; Active = active; }
        }

        public sealed class Result
        {
            public int Count, Capacity;
            public int[] Costs = new int[7];
            public float AverageCost;
            public readonly Dictionary<CardElement, int> Elements = new Dictionary<CardElement, int>();
            public readonly Dictionary<CardClass, int> Classes = new Dictionary<CardClass, int>();
            public readonly List<SynergyLine> Synergies = new List<SynergyLine>();
            public readonly List<SynergyLine> NearCompletions = new List<SynergyLine>();
            public readonly Dictionary<Lane, LaneTotals> Lanes = new Dictionary<Lane, LaneTotals>();
            /// <summary>End-of-formation totals: the three lanes (with their lane bonuses) plus every active synergy's squad bonus; Energy is what the Back lane feeds per clash.</summary>
            public int TotalAttack, TotalHealth, TotalEnergy;
            public bool IsValid => Count == Capacity;
            public string Validity => Count + " / " + Capacity;
        }

        public static Result Build(IEnumerable<CardEntry> cards, int capacity = 10)
        {
            List<CardEntry> list = cards == null ? new List<CardEntry>() : cards.Where(c => true).Take(Math.Max(0, capacity)).ToList();
            Result r = new Result { Count = list.Count, Capacity = Math.Max(0, capacity) };
            foreach (CardElement e in Enum.GetValues(typeof(CardElement))) r.Elements[e] = 0;
            foreach (CardClass c in Enum.GetValues(typeof(CardClass))) r.Classes[c] = 0;
            foreach (CardEntry c in list)
            {
                r.Costs[Math.Min(6, Math.Max(1, c.Cost))]++;
                r.AverageCost += c.Cost;
                r.Elements[c.Element]++;
                r.Classes[c.Class]++;
            }
            if (list.Count > 0) r.AverageCost /= list.Count;

            foreach (IGrouping<SkillTag, CardEntry> g in list.Where(c => c.Family != SkillTag.None).GroupBy(c => c.Family).OrderByDescending(g => g.Count()))
            {
                int n = g.Count();
                int atk = n >= 3 ? 2 : n == 2 ? 1 : 0;
                int hp = n >= 3 ? 1 : 0;
                if (n >= 2) r.Synergies.Add(new SynergyLine(g.Key, n, atk, hp, true));
                else if (r.NearCompletions.Count < 2) r.NearCompletions.Add(new SynergyLine(g.Key, n, 1, 0, false));
            }

            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
            {
                List<CardEntry> placed = list.Where(c => c.Placement == lane).ToList();
                int attack = placed.Sum(c => c.Attack) + (lane == Lane.Front ? placed.Count : 0);
                int health = placed.Sum(c => c.Health) + (lane == Lane.Middle ? placed.Count : 0);
                int energy = lane == Lane.Back && placed.Count > 0 ? (int)BattleRules.BackLaneResourcePerClash : 0;
                r.Lanes[lane] = new LaneTotals(attack, health, energy);
            }
            foreach (LaneTotals lt in r.Lanes.Values) { r.TotalAttack += lt.Attack; r.TotalHealth += lt.Health; r.TotalEnergy += lt.Energy; }
            foreach (SynergyLine sy in r.Synergies) { r.TotalAttack += sy.AttackBonus; r.TotalHealth += sy.HealthBonus; }
            return r;
        }
    }
}
