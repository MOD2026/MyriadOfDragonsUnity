using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Data-backed approved skill/research icon mapping. A later icon swap only changes the JSON or PNGs.</summary>
    public static class SkillResearchIconMappings
    {
        [System.Serializable] private sealed class Entry { public string key; public string icon; }
        [System.Serializable] private sealed class Data { public Entry[] archetypes; public Entry[] branches; public Entry[] research; }
        private static Data _data;

        private static Data Load()
        {
            if (_data != null) return _data;
            TextAsset asset = Resources.Load<TextAsset>("Config/skill_research_icons");
              if (asset == null) return _data = new Data { archetypes = new Entry[0], branches = new Entry[0], research = new Entry[0] };
              try { return _data = JsonUtility.FromJson<Data>(asset.text) ?? new Data { archetypes = new Entry[0], branches = new Entry[0], research = new Entry[0] }; }
              catch (System.Exception) { return _data = new Data { archetypes = new Entry[0], branches = new Entry[0], research = new Entry[0] }; }
        }

        private static string Find(Entry[] entries, string key)
        {
            if (entries == null || string.IsNullOrEmpty(key)) return string.Empty;
            foreach (Entry entry in entries) if (entry != null && entry.key == key) return entry.icon ?? string.Empty;
            return string.Empty;
        }

        public static string ArchetypeIconName(string archetype) => Find(Load().archetypes, archetype);
        public static string ResearchBranchIconName(string branch) => Find(Load().branches, branch);
        public static string ResearchNodeIconName(string nodeId) => Find(Load().research, nodeId);
    }
}
