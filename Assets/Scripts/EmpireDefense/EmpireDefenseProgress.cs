using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using UnityEngine;

namespace MyriadOfDragons.EmpireDefense
{
    /// <summary>P2606: first clears and the application of a finished run's reward. Plain logic over <see cref="EmpireDefenseCore.RewardFor"/> (which only returns DATA). First clears are remembered in their OWN sidecar file
    /// (empire_defense.json via ActiveSlotPaths, like StageStarsStore): PlayerProfile is frozen. Gold goes through CurrencyManager, Materials into the existing constructionMaterials balance; Gems are 0 by decision.</summary>
    public static class EmpireDefenseProgress
    {
        [Serializable] private class FileData { public List<string> cleared = new List<string>(); }

        /// <summary>Test seam: a file path to use instead of the active slot's empire_defense.json.</summary>
        public static string PathOverrideForTests;
        private static string PathFile => PathOverrideForTests ?? ActiveSlotPaths.FileIn("empire_defense.json");

        private static FileData Load()
        {
            try { if (File.Exists(PathFile)) { var d = JsonUtility.FromJson<FileData>(File.ReadAllText(PathFile)); if (d != null && d.cleared != null) return d; } }
            catch (Exception) { }
            return new FileData();
        }

        public static bool IsCleared(int difficulty) => Load().cleared.Contains("D" + (difficulty + 1));

        private static void MarkCleared(int difficulty)
        {
            FileData d = Load(); string id = "D" + (difficulty + 1); if (d.cleared.Contains(id)) return; d.cleared.Add(id);
            try { string dir = Path.GetDirectoryName(PathFile); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir); File.WriteAllText(PathFile, JsonUtility.ToJson(d)); } catch (Exception) { }
        }

        /// <summary>Applies the reward of a finished run to the profile (Gold, Materials, Gems) and records the clear; returns what was granted (empty for a repeat clear, a loss or a run still going). Does not save the profile: the caller does.</summary>
        public static EmpireDefenseReward Apply(PlayerProfile profile, EmpireDefenseConfig cfg, int difficulty, EmpireDefenseOutcome outcome)
        {
            if (profile == null || cfg == null || outcome != EmpireDefenseOutcome.Won) return default;
            EmpireDefenseReward reward = EmpireDefenseCore.RewardFor(cfg, difficulty, outcome, IsCleared(difficulty));
            if (!reward.IsEmpty)
            {
                if (reward.Gold > 0) CurrencyManager.AddCurrency(profile, CurrencyType.Gold, reward.Gold, false);
                if (reward.Gems > 0) CurrencyManager.AddCurrency(profile, CurrencyType.Gems, reward.Gems, false);
                if (reward.Materials > 0) profile.constructionMaterials += reward.Materials;
            }
            MarkCleared(difficulty);
            return reward;
        }
    }

    /// <summary>P2606: the saved 10-card battle deck as core card stats, and the enemy cards from the card data. Plain lookups; the core never touches the card database.</summary>
    public static class EmpireDefenseDeck
    {
        public const int DeckSize = 10;
        public static readonly string[] StarterIds = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        /// <summary>The profile's saved battle deck (activeDeckCardIds) resolved through <paramref name="lookup"/>; unknown ids are skipped. A deck shorter than ten is repeated up to ten (the core needs a draw pile), an empty one stays empty.</summary>
        public static List<EmpireCardStat> BuildDeck(PlayerProfile profile, Func<string, Card> lookup)
        {
            var deck = new List<EmpireCardStat>(); var seen = new HashSet<string>();
            if (profile != null && profile.activeDeckCardIds != null)
                foreach (string id in profile.activeDeckCardIds)
                {
                    if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    Card c = lookup(id); if (c != null) deck.Add(Stat(c));
                }
            if (deck.Count == 0) foreach (string id in StarterIds) { Card c = lookup(id); if (c != null) deck.Add(Stat(c)); }      // a saved deck with no known card (a legacy id list): the approved starter ten
            int distinct = deck.Count;
            for (int i = 0; distinct > 0 && deck.Count < DeckSize; i++) deck.Add(deck[i % distinct]);
            return deck;
        }

        public static EmpireCardStat Stat(Card c) => new EmpireCardStat(c.Id, c.Attack, c.Health, c.ResourceCost);

        public static Func<string, EmpireCardStat> EnemyLookup(Func<string, Card> lookup) => id => { Card c = lookup(id); return c != null ? Stat(c) : new EmpireCardStat(id, 1, 1, 1); };
    }
}
