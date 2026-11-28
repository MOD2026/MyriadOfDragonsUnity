using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>CR-269: which Avatar achievement medals are earned. The flags live in their own small file (achievements.json), NOT in PlayerProfile, and only ever go from unearned to earned.
    /// Each flag comes from real data: first win (any campaign win), first evolution (any card with an evolution step), guild joined (a guild id is set), chapter cleared (every stage of a chapter claimed),
    /// 7-day login (a full 7-day login cycle completed). <see cref="Refresh"/> reads the profile and marks what is earned; event sites may also call <see cref="Mark"/> the moment it happens.</summary>
    public static class AchievementFlags
    {
        public enum Medal { FirstWin, FirstEvolve, GuildJoined, ChapterCleared, Login7 }

        [Serializable] private class FileData { public List<string> earned = new List<string>(); }

        private static string PathFile => ActiveSlotPaths.FileIn("achievements.json");

        /// <summary>Capture/test seam: when set, flags are kept in memory only.</summary>
        public static HashSet<string> MemoryOverride;

        private static FileData Load()
        {
            try { if (File.Exists(PathFile)) { var d = JsonUtility.FromJson<FileData>(File.ReadAllText(PathFile)); if (d != null && d.earned != null) return d; } }
            catch (Exception) { }
            return new FileData();
        }

        public static bool Has(Medal m)
        {
            if (MemoryOverride != null) return MemoryOverride.Contains(m.ToString());
            return Load().earned.Contains(m.ToString());
        }

        public static void Mark(Medal m)
        {
            if (Has(m)) return;
            if (MemoryOverride != null) { MemoryOverride.Add(m.ToString()); return; }
            try
            {
                FileData d = Load(); d.earned.Add(m.ToString());
                Directory.CreateDirectory(ActiveSlotPaths.ActiveSlotDirectory());
                File.WriteAllText(PathFile, JsonUtility.ToJson(d));
            }
            catch (Exception) { }
        }

        /// <summary>The chapter a stage id belongs to ("1-4" is chapter "1"); ids without a dash are their own group.</summary>
        public static string ChapterOf(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return string.Empty;
            int i = stageId.IndexOf('-');
            return i > 0 ? stageId.Substring(0, i) : stageId;
        }

        /// <summary>True when every stage of some chapter is in the claimed list.</summary>
        public static bool AnyChapterCleared(IEnumerable<string> allStageIds, ICollection<string> claimed)
        {
            if (allStageIds == null || claimed == null || claimed.Count == 0) return false;
            var total = new Dictionary<string, int>(); var done = new Dictionary<string, int>();
            foreach (string id in allStageIds)
            {
                string c = ChapterOf(id); total.TryGetValue(c, out int t); total[c] = t + 1;
                if (claimed.Contains(id)) { done.TryGetValue(c, out int d); done[c] = d + 1; }
            }
            foreach (var kv in total) if (kv.Value > 0 && done.TryGetValue(kv.Key, out int n) && n >= kv.Value) return true;
            return false;
        }

        public static bool LoginCycleDone(PlayerProfile p, int cycleLength) => p != null && p.loginStreakIndex >= cycleLength;

        public static bool AnyCardEvolved(PlayerProfile p)
        {
            if (p == null || p.cardProgression == null) return false;
            foreach (CardProgressionRecord r in p.cardProgression) if (r != null && r.evolutionStep > 0) return true;
            return false;
        }

        /// <summary>Marks every medal the profile and the guild/chapter data prove. Never un-earns.</summary>
        public static void Refresh(PlayerProfile p, IEnumerable<string> allStageIds, bool guildJoined, int loginCycleLength)
        {
            if (p != null && p.claimedStageRewardIds != null && p.claimedStageRewardIds.Count > 0) Mark(Medal.FirstWin);
            if (AnyCardEvolved(p)) Mark(Medal.FirstEvolve);
            if (guildJoined) Mark(Medal.GuildJoined);
            if (p != null && AnyChapterCleared(allStageIds, p.claimedStageRewardIds)) Mark(Medal.ChapterCleared);
            if (LoginCycleDone(p, loginCycleLength)) Mark(Medal.Login7);
        }

        /// <summary>The Avatar tier from the level: one tier per five levels, 0..5 (level 30 and above is tier 5).</summary>
        public static int TierOf(int avatarLevel) => Mathf.Clamp(avatarLevel / 5, 0, 5);
    }
}
