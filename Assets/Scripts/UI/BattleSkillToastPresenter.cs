using System;

namespace MyriadOfDragons.UI
{
    /// <summary>Pure localization and formatting for battle skill activation text. No art or Unity objects.</summary>
    public static class BattleSkillToastPresenter
    {
        public static string ArchetypeKey(string archetype)
        {
            if (string.IsNullOrEmpty(archetype)) return string.Empty;
            string key = CardProgressionKey(archetype);
            return "battle.skill." + key + ".toast";
        }

        private static string CardProgressionKey(string archetype)
        {
            var result = new System.Text.StringBuilder(archetype.Length + 8);
            for (int i = 0; i < archetype.Length; i++)
            {
                char ch = archetype[i];
                if (char.IsUpper(ch) && i > 0) result.Append('_');
                result.Append(char.ToLowerInvariant(ch));
            }
            return result.ToString();
        }

        public static string Build(string archetype, int value, int usesRemaining, Func<string, string, string> localize)
        {
            string key = ArchetypeKey(archetype);
            if (string.IsNullOrEmpty(key) || localize == null) return string.Empty;
            string fallback = archetype + " activates (" + value + ")";
            string text = localize(key, fallback);
            text = text.Replace("{value}", value.ToString());
            text = text.Replace("{uses}", usesRemaining < 0 ? string.Empty : usesRemaining.ToString());
            return usesRemaining < 0 || text.Contains(usesRemaining.ToString()) ? text : text + "  Uses remaining: " + usesRemaining;
        }

        public static string Localized(string archetype, int value, int usesRemaining)
            => Build(archetype, value, usesRemaining, (key, fallback) => StringTable.T(key, fallback));

        public static string LastStandBanner() => StringTable.T("battle.last_stand.banner", "LAST STAND");
        public static string ReinforcementBadge() => StringTable.T("battle.reinforcement.badge", "REINFORCEMENT");
    }
}
