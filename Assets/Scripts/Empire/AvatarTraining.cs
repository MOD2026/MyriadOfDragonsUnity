using System;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// P2425 (owner + BS P2390 / P2392 / P2394, FINAL): the Avatar levels by a TIMER, not by wins. One active training timer, stored as research-style items in
    /// <c>profile.research.items</c> (itemId <see cref="ItemId"/> and its companions); NO new PlayerProfile / SaveSystem field. Every value is a non-negative int, so the
    /// existing research normalisation keeps it: the start time is stored in unix MINUTES, the cut and the per-day counter in seconds, the UTC day as a day number.
    /// The timer runs offline (it is compared with the clock the moment it is read). The cap is 100; there is no Paragon. The step into level L takes a FORMULA of hours (see DurationSeconds). A win grants Training XP (1 XP = 1 minute off the active timer). The Limit Break at level 60 is defined by BS but NOT built: training stops at 60 with a lock state.
    /// Plain static logic with the clock passed in, so every rule is testable in EditMode.
    /// </summary>
    public static class AvatarTraining
    {
        public const string ItemId = "AVATAR_TRAIN";                  // completedRank = start time, unix minutes; 0 = no timer
        public const string CutItemId = "AVATAR_TRAIN_CUT";           // seconds the win reductions have cut from THIS timer
        public const string XpDayItemId = "AVATAR_TRAIN_XPDAY";       // the UTC day number the daily XP counter below belongs to
        public const string XpTodayItemId = "AVATAR_TRAIN_XPTODAY";   // Training XP granted by wins on that UTC day
        public const string LastDoneDayItemId = "AVATAR_TRAIN_LASTDAY";        // the UTC day number of the last completed level

        public const int LimitBreakLevel = 60;         // training stops here until the Limit Break exists (defined by BS, not built: a lock state)
        public const int HardCap = 100;
        public const int OneLevelPerDayThrough = 30;   // one completed level per UTC day while the target level is at most this
        public const int WinXp = 30, XpPerDay = 120, SecondsPerXp = 60;      // a win = 30 XP, at most 120 XP per UTC day, 1 XP = 1 minute off the ACTIVE timer
        public const int FloorPercentOfOriginal = 25;  // the timer's length never drops below this share of its original length
        private const long MsPerDay = 86_400_000L;

        public enum StartStatus { Ok, AtCap, AlreadyTraining, DailyLimit, LimitBreakRequired }

        public readonly struct CollectResult
        {
            public readonly bool Done; public readonly int NewLevel, Gold;
            public CollectResult(bool done, int newLevel, int gold) { Done = done; NewLevel = newLevel; Gold = gold; }
        }

        /// <summary>The level the AI scaling, the tier bonuses and the slot gates read: the COMPLETED level (cap 100, no Paragon).</summary>
        public static int EffectiveLevel(int avatarLevel) => Math.Max(1, Math.Min(avatarLevel, HardCap));

        /// <summary>Hours of the step INTO level L: for L up to 60 round(6 x 1.0794^(L-2)) capped at 504; above 60 round(504 x 1.02^(L-60)). Level 2 = 6 h, 10 = 11 h, 20 = 24 h, 30 = 51 h, 40 = 109 h, 50 = 235 h, 60 = 504 h, 70 = 614 h, 100 = 1,112 h.</summary>
        public static int DurationHours(int targetLevel)
        {
            if (targetLevel < 2 || targetLevel > HardCap) return 0;
            double hours = targetLevel <= LimitBreakLevel ? Math.Min(504.0, 6.0 * Math.Pow(1.0794, targetLevel - 2)) : 504.0 * Math.Pow(1.02, targetLevel - LimitBreakLevel);
            return (int)Math.Round(hours, MidpointRounding.AwayFromZero);
        }

        /// <summary>Seconds of the timer that takes the Avatar TO <paramref name="targetLevel"/>; 0 for a level that cannot be trained (below 2 or above the cap).</summary>
        public static long DurationSeconds(int targetLevel) => DurationHours(targetLevel) * 3600L;

        public static long UtcDay(long nowUtcMs) => nowUtcMs / MsPerDay;

        public static bool IsTraining(PlayerProfile profile) => profile != null && Read(profile, ItemId) > 0;
        public static int TargetLevel(PlayerProfile profile) => (profile != null ? Math.Max(1, profile.avatarLevel) : 1) + 1;
        public static long OriginalSeconds(PlayerProfile profile) => DurationSeconds(TargetLevel(profile));
        public static long CutSeconds(PlayerProfile profile) => Read(profile, CutItemId);
        public static long TotalSeconds(PlayerProfile profile) => Math.Max(0L, OriginalSeconds(profile) - CutSeconds(profile));

        public static long RemainingSeconds(PlayerProfile profile, long nowUtcMs)
        {
            if (!IsTraining(profile)) return 0;
            long endSeconds = Read(profile, ItemId) * 60L + TotalSeconds(profile);
            return Math.Max(0L, endSeconds - nowUtcMs / 1000L);
        }

        public static bool IsReady(PlayerProfile profile, long nowUtcMs) => IsTraining(profile) && RemainingSeconds(profile, nowUtcMs) == 0;

        /// <summary>A finished timer can be collected now: not before the clock, and (through level 30) not a second level on the same UTC day.</summary>
        public static bool CanCollectNow(PlayerProfile profile, long nowUtcMs) =>
            IsReady(profile, nowUtcMs) && profile.avatarLevel < HardCap && !(TargetLevel(profile) <= OneLevelPerDayThrough && Read(profile, LastDoneDayItemId) == UtcDay(nowUtcMs));

        public static StartStatus CanStart(PlayerProfile profile, long nowUtcMs)
        {
            if (profile == null || profile.avatarLevel >= HardCap) return StartStatus.AtCap;
            if (IsTraining(profile)) return StartStatus.AlreadyTraining;
            if (profile.avatarLevel >= LimitBreakLevel) return StartStatus.LimitBreakRequired;      // BS defines the Limit Break at 60; it is not built: a clear lock state, no timer
            if (TargetLevel(profile) <= OneLevelPerDayThrough && Read(profile, LastDoneDayItemId) == UtcDay(nowUtcMs)) return StartStatus.DailyLimit;
            return StartStatus.Ok;
        }

        public static bool Start(PlayerProfile profile, long nowUtcMs)
        {
            if (CanStart(profile, nowUtcMs) != StartStatus.Ok) return false;
            Write(profile, ItemId, (int)Math.Max(1L, nowUtcMs / 60000L));
            Write(profile, CutItemId, 0);
            return true;
        }

        /// <summary>A win grants 30 Training XP, at most 120 XP per UTC day; 1 XP takes 1 minute off the ACTIVE timer, never below 25% of its original length. A loss (or no active timer) grants nothing and uses none of the day's XP. Returns the XP applied.</summary>
        public static int ApplyWin(PlayerProfile profile, long nowUtcMs)
        {
            if (!IsTraining(profile)) return 0;
            long today = UtcDay(nowUtcMs);
            if (Read(profile, XpDayItemId) != today) { Write(profile, XpDayItemId, (int)today); Write(profile, XpTodayItemId, 0); }
            long original = OriginalSeconds(profile);
            long floorSeconds = (original * FloorPercentOfOriginal + 99) / 100;      // 25% rounded up
            long roomSeconds = Math.Max(0L, original - floorSeconds - CutSeconds(profile));
            long dayRoomXp = Math.Max(0L, XpPerDay - (long)Read(profile, XpTodayItemId));
            int xp = (int)Math.Min(WinXp, Math.Min(roomSeconds / SecondsPerXp, dayRoomXp));
            if (xp <= 0) return 0;
            Write(profile, CutItemId, (int)CutSeconds(profile) + xp * SecondsPerXp);
            Write(profile, XpTodayItemId, Read(profile, XpTodayItemId) + xp);
            return xp;
        }

        /// <summary>Completes a finished timer: level +1 (Empire and the profile level), the 100 Gold at levels 2-4, the spell ownership sync. The caller saves the profile and shows the level-up popup.</summary>
        public static CollectResult Collect(PlayerProfile profile, long nowUtcMs)
        {
            if (!CanCollectNow(profile, nowUtcMs)) return new CollectResult(false, profile != null ? profile.avatarLevel : 0, 0);      // not finished, or one level per UTC day: it waits for tomorrow
            int target = TargetLevel(profile);
            long today = UtcDay(nowUtcMs);
            Write(profile, ItemId, 0); Write(profile, CutItemId, 0); Write(profile, LastDoneDayItemId, (int)today);
            PlayerEmpireData empire = profile.Empire;
            empire.SetLevels(target, empire.CastleLevel, empire.BarracksLevel, empire.GateLevel);
            profile.avatarLevel = target;
            empire.InitializeTCGModifiers();
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            int gold = LevelProgress.GoldFor(target);
            if (gold > 0) CurrencyManager.AddCurrency(profile, CurrencyType.Gold, gold, persist: false);
            return new CollectResult(true, target, gold);
        }

        private static int Read(PlayerProfile profile, string id)
        {
            if (profile?.research?.items == null) return 0;
            foreach (ResearchItemProgress item in profile.research.items) if (item != null && item.itemId == id) return Math.Max(0, item.completedRank);
            return 0;
        }

        private static void Write(PlayerProfile profile, string id, int value)
        {
            profile.research ??= new ResearchProfileState();
            profile.research.items ??= new System.Collections.Generic.List<ResearchItemProgress>();
            foreach (ResearchItemProgress item in profile.research.items) if (item != null && item.itemId == id) { item.completedRank = Math.Max(0, value); return; }
            profile.research.items.Add(new ResearchItemProgress { itemId = id, completedRank = Math.Max(0, value) });
        }
    }
}
