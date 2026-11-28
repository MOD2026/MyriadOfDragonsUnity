using System;
using UnityEngine;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class SpellCastMapEntry
    {
        public string spell;
        public string school;
        public string charge;
        public string release;
        public string finisher;
    }

    [Serializable]
    public sealed class SpellCastMapFile
    {
        public SpellCastMapEntry[] entries;
    }

    internal static class SpellCastMapConfig
    {
        private static SpellCastMapEntry[] _entries;
        private static bool _loaded;

        public static SpellCastMapEntry Find(string spell)
        {
            EnsureLoaded();
            if (_entries == null) return null;
            foreach (SpellCastMapEntry entry in _entries)
                if (entry != null && string.Equals(entry.spell, spell, StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>("Config/spell_cast_map");
            if (asset == null) { _entries = Array.Empty<SpellCastMapEntry>(); return; }
            try
            {
                string json = asset.text == null ? string.Empty : asset.text.Trim();
                if (json.StartsWith("[", StringComparison.Ordinal)) json = "{\"entries\":" + json + "}";
                _entries = JsonUtility.FromJson<SpellCastMapFile>(json)?.entries ?? Array.Empty<SpellCastMapEntry>();
            }
            catch (Exception) { _entries = Array.Empty<SpellCastMapEntry>(); }
        }
    }

    internal static class BattleEntranceClips
    {
        public static string For(CardClass cardClass)
        {
            switch (cardClass)
            {
                case CardClass.Knight: return "clip_hard_landing";
                case CardClass.Strategist: return "clip_pointing_forward";
                case CardClass.Perfect: return "clip_strong_gesture";
                default: return "clip_beckoning";
            }
        }
    }
}
