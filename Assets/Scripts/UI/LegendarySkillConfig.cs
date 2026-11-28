using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class LegendarySkillEntry
    {
        public string cardId;
        public string clipPath;
        public int impactMs;
        public string spellId;
    }

    [Serializable]
    public sealed class LegendarySkillFile
    {
        public LegendarySkillEntry[] entries;
    }

    internal static class LegendarySkillConfig
    {
        private static LegendarySkillEntry[] _entries;
        private static bool _loaded;

        public static LegendarySkillEntry Find(string cardId, string spellId)
        {
            EnsureLoaded();
            if (_entries == null) return null;
            foreach (LegendarySkillEntry entry in _entries)
                if (entry != null && (string.Equals(entry.cardId, cardId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.spellId, spellId, StringComparison.OrdinalIgnoreCase))) return entry;
            return null;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>("Config/legendary_skills");
            if (asset == null) { _entries = Array.Empty<LegendarySkillEntry>(); return; }
            try { _entries = JsonUtility.FromJson<LegendarySkillFile>(asset.text)?.entries ?? Array.Empty<LegendarySkillEntry>(); }
            catch (Exception) { _entries = Array.Empty<LegendarySkillEntry>(); }
        }
    }

    public static class LegendarySkillDamage
    {
        public static int DisplayedDamage(int appliedDamage) => Math.Max(0, appliedDamage);
    }
}
