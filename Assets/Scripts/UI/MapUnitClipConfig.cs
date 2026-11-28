using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class MapUnitClipEntry
    {
        public string unit;
        public string march;
        public string run;
        public string[] idle;
        public string[] work;
    }

    [Serializable]
    public sealed class MapUnitClipFile { public MapUnitClipEntry[] entries; }

    internal static class MapUnitClipConfig
    {
        private static readonly Dictionary<string, MapUnitClipEntry> Entries = new Dictionary<string, MapUnitClipEntry>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;

        public static string ClipFor(string unit, string state, string tokenId, bool sprinting)
        {
            EnsureLoaded();
            if (!Entries.TryGetValue(Normalize(unit), out MapUnitClipEntry entry) || entry == null) return null;
            if (state == "march") return sprinting && !string.IsNullOrEmpty(entry.run) ? entry.run : entry.march;
            string[] pool = state == "work" ? entry.work : entry.idle;
            if (pool == null || pool.Length == 0) return null;
            int index = (tokenId ?? string.Empty).GetHashCode() & 0x7fffffff;
            return pool[index % pool.Length];
        }

        public static float Offset(string tokenId)
        {
            int hash = (tokenId ?? string.Empty).GetHashCode() & 0x7fffffff;
            return (hash % 1000) / 1000f;
        }

        public static string FigureFor(string unit)
        {
            switch (Normalize(unit))
            {
                case "infantry": return "warrior";
                case "archer": return "archer_elf";
                case "mage": return "fire_mage";
                case "worker": return "villager";
                case "merchant": return "merchant";
                case "scout": return "hooded_rogue";
                case "guard": return "guardian";
                default: return null;
            }
        }

        public static string Normalize(string unit)
        {
            string key = (unit ?? string.Empty).Trim().ToLowerInvariant();
            return key == "spear" || key == "soldier" ? "infantry" : key;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>("Config/map_unit_clips_units");
            if (asset == null) return;
            try
            {
                string json = asset.text == null ? string.Empty : asset.text.Trim();
                if (json.StartsWith("[", StringComparison.Ordinal)) json = "{\"entries\":" + json + "}";
                MapUnitClipFile file = JsonUtility.FromJson<MapUnitClipFile>(json);
                if (file == null || file.entries == null) return;
                foreach (MapUnitClipEntry entry in file.entries)
                    if (entry != null && !string.IsNullOrEmpty(entry.unit) && !Entries.ContainsKey(Normalize(entry.unit))) Entries.Add(Normalize(entry.unit), entry);
            }
            catch (Exception) { }
        }
    }
}
