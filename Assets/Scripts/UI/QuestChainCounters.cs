using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Device-only progress counters for quest-chain actions that are not part of the frozen save schema.</summary>
    public static class QuestChainCounters
    {
        private const string KeyPrefix = "mod.questchain.";

        public static void Increment(string trigger)
        {
            string key = KeyFor(trigger);
            if (key == null) return;
            PlayerPrefs.SetInt(key, Get(trigger) + 1);
            PlayerPrefs.Save();
        }

        public static int Get(string trigger)
        {
            string key = KeyFor(trigger);
            return key == null ? 0 : PlayerPrefs.GetInt(key, 0);
        }

        private static string KeyFor(string trigger)
        {
            switch (trigger ?? string.Empty)
            {
                case "save_formation": return KeyPrefix + "save_formation";
                case "play_battle": return KeyPrefix + "play_battle";
                case "open_shop": return KeyPrefix + "open_shop";
                default: return null;
            }
        }
    }
}
