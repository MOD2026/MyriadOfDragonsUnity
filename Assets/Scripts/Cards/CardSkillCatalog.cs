using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// CR-1700 / CR-1702 / CR-1705: the data-driven card skill catalog (Config/card_skills.json, all 85 cards) and the pure lookup (cardId, cardLevel, skillLevel) -> (active, magnitude). NO number lives in code: the per-archetype scalar by skill level, each card's
    /// unlock card level (cardLevel runs to 100) and the upgrade costs are all data, so BS can rescale without a code change. Behind the card_skills release flag: OFF = only the four named abilities exist (goblin_caster, cleric, novice_knight, phoenix) at the old fixed
    /// magnitude 1, exactly as before. ON = every card has its archetype: locked below its unlock card level, otherwise the magnitude of its skill level capped by what its card level allows (the milestone table). A cardLevel of 0 means "not supplied" (puzzles, tests, tutorial): the unlock gate is skipped.
    /// A missing or unreadable file leaves the catalog empty (no skills with the flag on, nothing changes with it off); it never throws.
    /// </summary>
    public static class CardSkillCatalog
    {
        public const string Resource = "Config/card_skills";
        public const int MinSkillLevel = 1, MaxSkillLevel = 5;
        public const string HexSpark = "HexSparkDamage", Shield = "ShieldDiscipline", Mend = "BattleMend", StrategistDraw = "StrategistDraw", PerfectBackDraw = "PerfectBackDraw", AshRebirth = "AshRebirth";

        [Serializable] private sealed class ArchetypeRow { public string id, unit; public int[] magnitudes; }
        [Serializable] private sealed class CardRow { public string id, archetype; public int rarity; }
        [Serializable] private sealed class MilestoneRow { public int[] rarities, cardLevels; }
        [Serializable] private sealed class CostRow { public int toLevel, gold; }
        [Serializable] private sealed class FileData { public ArchetypeRow[] archetypes; public CardRow[] cards; public MilestoneRow[] skillLevelMilestones; public CostRow[] skillLevelUpgradeCost; }

        private static Dictionary<string, int[]> _scalars; private static Dictionary<string, (string archetype, int unlock, int rarity)> _cards; private static Dictionary<int, int> _costs; private static Dictionary<int, int[]> _milestones;

        private static void Ensure()
        {
            if (_cards != null) return;
            _scalars = new Dictionary<string, int[]>(); _cards = new Dictionary<string, (string, int, int)>(); _costs = new Dictionary<int, int>(); _milestones = new Dictionary<int, int[]>();
            try
            {
                TextAsset ta = Resources.Load<TextAsset>(Resource);
                FileData f = ta != null ? JsonUtility.FromJson<FileData>(ta.text) : null;
                if (f == null) return;
                if (f.archetypes != null) foreach (ArchetypeRow a in f.archetypes) if (a != null && !string.IsNullOrEmpty(a.id) && a.magnitudes != null && a.magnitudes.Length == MaxSkillLevel) _scalars[a.id] = a.magnitudes;
                if (f.cards != null) foreach (CardRow c in f.cards) if (c != null && !string.IsNullOrEmpty(c.id) && _scalars.ContainsKey(c.archetype ?? "")) _cards[c.id] = (c.archetype, 1, c.rarity);
                if (f.skillLevelMilestones != null) foreach (MilestoneRow m in f.skillLevelMilestones) if (m != null && m.rarities != null && m.cardLevels != null && m.cardLevels.Length == MaxSkillLevel) foreach (int r in m.rarities) _milestones[r] = m.cardLevels;
                if (f.skillLevelUpgradeCost != null) foreach (CostRow r in f.skillLevelUpgradeCost) if (r != null && r.toLevel >= 2 && r.toLevel <= MaxSkillLevel) _costs[r.toLevel] = Math.Max(0, r.gold);
                foreach (string id in new List<string>(_cards.Keys)) { var c = _cards[id]; _cards[id] = (c.archetype, _milestones.TryGetValue(c.rarity, out int[] ms) ? Math.Max(1, ms[0]) : 1, c.rarity); }      // the unlock is skill level 1's gate of the card's rarity band
            }
            catch (Exception) { _scalars.Clear(); _cards.Clear(); _milestones.Clear(); }
        }

        /// <summary>The release flag (Config/release_flags.json card_skills).</summary>
        public static bool Enabled => MyriadOfDragons.Metagame.ReleaseFlags.CardSkillsEnabled;

        public static int ClampSkillLevel(int skillLevel) => Math.Max(MinSkillLevel, Math.Min(MaxSkillLevel, skillLevel));

        /// <summary>The ids that have a skill in the data file.</summary>
        public static IReadOnlyCollection<string> CardIds { get { Ensure(); return _cards.Keys; } }

        /// <summary>The archetype of a card ("" when it has none).</summary>
        public static string ArchetypeOf(string cardId) { Ensure(); return !string.IsNullOrEmpty(cardId) && _cards.TryGetValue(cardId, out var c) ? c.archetype : ""; }

        /// <summary>The card level a card's skill unlocks at (0 when it has none).</summary>
        public static int UnlockCardLevel(string cardId) { Ensure(); return !string.IsNullOrEmpty(cardId) && _cards.TryGetValue(cardId, out var c) ? c.unlock : 0; }

        /// <summary>The card level needed for a skill level 1-5 on a card (its rarity pair's milestone); 0 when the card or its table is unknown.</summary>
        public static int MilestoneCardLevel(string cardId, int skillLevel)
        {
            Ensure();
            if (string.IsNullOrEmpty(cardId) || !_cards.TryGetValue(cardId, out var c) || !_milestones.TryGetValue(c.rarity, out int[] m)) return 0;
            return m[ClampSkillLevel(skillLevel) - 1];
        }

        /// <summary>The highest skill level a card level allows (a player's skill level is capped by the card level): the number of milestones reached, at least 1. Without a milestone table, 5.</summary>
        public static int SkillCapAt(string cardId, int cardLevel)
        {
            Ensure();
            if (string.IsNullOrEmpty(cardId) || !_cards.TryGetValue(cardId, out var c) || !_milestones.TryGetValue(c.rarity, out int[] m)) return MaxSkillLevel;
            int cap = 0; for (int i = 0; i < m.Length; i++) if (cardLevel >= m[i]) cap = i + 1;
            return Math.Max(1, cap);
        }

        /// <summary>The scalar of an archetype at a skill level (clamped 1-5); 0 for an unknown archetype.</summary>
        public static int Scalar(string archetype, int skillLevel) { Ensure(); return archetype != null && _scalars.TryGetValue(archetype, out int[] m) ? m[ClampSkillLevel(skillLevel) - 1] : 0; }

        /// <summary>The Gold cost to reach a skill level (2-5) from the data; null when the data defines none. Skill-ups are Gold only.</summary>
        public static int? UpgradeCost(int toSkillLevel) { Ensure(); return _costs.TryGetValue(toSkillLevel, out int c) ? c : (int?)null; }

        /// <summary>The flag-aware lookup used in battle.</summary>
        public static (bool active, int magnitude) Lookup(string cardId, int cardLevel, int skillLevel) => Lookup(cardId, cardLevel, skillLevel, Enabled);

        /// <summary>The pure lookup. Flag off: only the four named abilities, (true, 1). Flag on: a card outside the data has no skill (false, 0); locked below its unlock card level (false, 0); otherwise (true, the scalar of its skill level).</summary>
        public static (bool active, int magnitude) Lookup(string cardId, int cardLevel, int skillLevel, bool enabled)
        {
            Ensure();
            if (!enabled) return MyriadOfDragons.Battle.CardTriggerAbilities.For(cardId) != MyriadOfDragons.Battle.CardTriggerAbility.None ? (true, 1) : (false, 0);
            if (string.IsNullOrEmpty(cardId) || !_cards.TryGetValue(cardId, out var c)) return (false, 0);
            if (cardLevel > 0 && cardLevel < c.unlock) return (false, 0);
            int effective = cardLevel > 0 ? Math.Min(ClampSkillLevel(skillLevel), SkillCapAt(cardId, cardLevel)) : ClampSkillLevel(skillLevel);      // CR-1711: the card level caps the skill level
            return (true, Scalar(c.archetype, effective));
        }
    }
}
