using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Metagame
{
    /// <summary>Pure read-only diagnostics for the current deck and the existing AUTO result.</summary>
    public static class DeckInsights
    {
        public const int MaxCost = 10;
        public readonly struct CostHistogram
        {
            public readonly int[] Counts;
            public readonly double AverageCost;
            public readonly int HighestCost;
            public readonly int CountAtHighestCost;
            public readonly int EnergyCap;

            public CostHistogram(int[] counts, double averageCost, int highestCost, int countAtHighestCost, int energyCap)
            {
                Counts = counts;
                AverageCost = averageCost;
                HighestCost = highestCost;
                CountAtHighestCost = countAtHighestCost;
                EnergyCap = energyCap;
            }
        }

        public readonly struct BonusStatus
        {
            public readonly SkillTag Bonus;
            public readonly int CurrentCount;
            public readonly int Tier;
            public readonly bool Active;
            public readonly bool NearComplete;

            public BonusStatus(SkillTag bonus, int currentCount, int tier, bool active, bool nearComplete)
            {
                Bonus = bonus;
                CurrentCount = currentCount;
                Tier = tier;
                Active = active;
                NearComplete = nearComplete;
            }
        }

        public readonly struct AutoReason
        {
            public readonly string Key;
            public readonly string[] Args;

            public AutoReason(string key, params string[] args)
            {
                Key = key;
                Args = args ?? Array.Empty<string>();
            }
        }

        public sealed class Result
        {
            public CostHistogram Histogram { get; }
            public IReadOnlyList<BonusStatus> ActiveBonuses { get; }
            public IReadOnlyList<AutoReason> AutoReasons { get; }

            public Result(CostHistogram histogram, IReadOnlyList<BonusStatus> activeBonuses, IReadOnlyList<AutoReason> autoReasons)
            {
                Histogram = histogram;
                ActiveBonuses = activeBonuses;
                AutoReasons = autoReasons;
            }
        }

        public static Result Analyze(IReadOnlyList<string> deckCardIds, IReadOnlyList<DeckCardData> ownedCards, int energyCap)
        {
            var byId = (ownedCards ?? Array.Empty<DeckCardData>())
                .Where(c => c != null && !string.IsNullOrEmpty(c.id))
                .GroupBy(c => c.id)
                .ToDictionary(g => g.Key, g => g.First());
            var deck = (deckCardIds ?? Array.Empty<string>())
                .Where(id => id != null && byId.ContainsKey(id))
                .Select(id => byId[id])
                .ToList();
            CostHistogram histogram = BuildHistogram(deck, energyCap);
            List<BonusStatus> bonuses = BuildBonuses(deck);
            List<DeckCardData> auto = DeckBuilderSpec.AutoFill(ownedCards, DeckBuilderSpec.DeckSize);
            List<BonusStatus> autoBonuses = BuildBonuses(auto);
            var reasons = new List<AutoReason>(3);
            if (auto.Count > 0)
                reasons.Add(new AutoReason("deckinsights.reason_owned", auto.Count.ToString()));
            BonusStatus activated = autoBonuses.FirstOrDefault(b => b.Active);
            if (activated.Active)
                reasons.Add(new AutoReason("deckinsights.reason_bonus", FormationSynergy.TagLabel(activated.Bonus)));
            if (auto.Count > 0)
            {
                CostHistogram autoHistogram = BuildHistogram(auto, energyCap);
                reasons.Add(new AutoReason("deckinsights.reason_curve", autoHistogram.AverageCost.ToString("0.##"), autoHistogram.HighestCost.ToString()));
            }
            return new Result(histogram, bonuses, reasons);
        }

        private static CostHistogram BuildHistogram(IReadOnlyList<DeckCardData> cards, int energyCap)
        {
            var counts = new int[MaxCost + 1];
            int sum = 0;
            int highest = 0;
            foreach (DeckCardData card in cards ?? Array.Empty<DeckCardData>())
            {
                if (card == null) continue;
                int cost = Math.Max(0, Math.Min(MaxCost, card.cost));
                counts[cost]++;
                sum += card.cost;
                highest = Math.Max(highest, card.cost);
            }
            int highestIndex = Math.Min(MaxCost, highest);
            return new CostHistogram(counts, cards == null || cards.Count == 0 ? 0d : (double)sum / cards.Count,
                highest, counts[highestIndex], energyCap);
        }

        private static List<BonusStatus> BuildBonuses(IReadOnlyList<DeckCardData> deck)
        {
            var counts = new Dictionary<SkillTag, int>();
            foreach (DeckCardData card in deck ?? Array.Empty<DeckCardData>())
            {
                if (card == null) continue;
                SkillTag tag = TagFor(card);
                if (tag != SkillTag.None) counts[tag] = counts.TryGetValue(tag, out int count) ? count + 1 : 1;
            }
            var result = new List<BonusStatus>();
            int nearCompleteRows = 0;
            foreach (SkillTag tag in Enum.GetValues(typeof(SkillTag)))
            {
                if (tag == SkillTag.None) continue;
                counts.TryGetValue(tag, out int count);
                int tier = count >= 3 ? 2 : count == 2 ? 1 : 0;
                bool near = (count == 1 || count == 2) && nearCompleteRows < 2;
                if (near) nearCompleteRows++;
                result.Add(new BonusStatus(tag, count, tier, tier >= 1, near));
            }
            return result;
        }

        private static SkillTag TagFor(DeckCardData card)
        {
            CardClass cardClass;
            if (!Enum.TryParse(card.archetype, true, out cardClass)) cardClass = CardClass.Warrior;
            return FormationSynergy.TagFor(cardClass, card.element);
        }
    }
}
