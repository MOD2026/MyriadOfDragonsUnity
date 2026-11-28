using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Season
{
    /// <summary>
    /// Daily Login + Daily Quests — LOCKED 2026-08-24 structure
    /// (docs/LOCKED_DECISIONS_REGISTER.md). Streak pauses (never resets). UTC day keys.
    /// Empire/Avatar-side rewards only; no cards/packs/Evolution/Forge-Dust/Permits/Market Credits.
    /// </summary>
    public static class DailyLoginQuestsService
    {
        /// <summary>Phase-1: no live event-ledger helper yet — medals stay 0 until one lands.
        /// Same gate MemoryExpeditionService / SoloCollectionCircuit use. LoginEventMedals stays
        /// declared so activation is a one-line flip; existing profile.eventMedals balances are
        /// deliberately left alone (owner decides zero vs grandfather).</summary>
        public static bool EventLedgerActive => false;

        public const int QuestSlotCount = 3;
        public const int LoginWellCount = 7;      // CR-252: a 7-day cycle (UX73: Day 7 is the laurel chest); tier = day in cycle (0..6)

        /// <summary>CR-287: each day of the 7-day cycle grants ONE reward (the chest day grants three existing grants together). Values are the owner decision of 2026-10-19; Event Medals stay gated by <see cref="EventLedgerActive"/>.</summary>
        public enum LoginRewardKind { Gold, Materials, Stamina, PassXp, Chest }

        public readonly struct LoginDayReward
        {
            public readonly LoginRewardKind Kind; public readonly int Gold, Materials, Stamina, PassXp, Gems;
            public LoginDayReward(LoginRewardKind kind, int gold, int materials, int stamina, int passXp, int gems = 0) { Kind = kind; Gold = gold; Materials = materials; Stamina = stamina; PassXp = passXp; Gems = gems; }
        }

        private static readonly LoginDayReward[] LoginTable =
        {
            new LoginDayReward(LoginRewardKind.Gold, 150, 0, 0, 0, 5),
            new LoginDayReward(LoginRewardKind.Materials, 0, 200, 0, 0, 5),
            new LoginDayReward(LoginRewardKind.Stamina, 0, 0, 15, 0, 5),
            new LoginDayReward(LoginRewardKind.Gold, 150, 0, 0, 0, 5),
            new LoginDayReward(LoginRewardKind.PassXp, 0, 0, 0, 60, 5),
            new LoginDayReward(LoginRewardKind.Materials, 0, 200, 0, 0, 5),
            new LoginDayReward(LoginRewardKind.Chest, 300, 200, 10, 0, 5),      // the supply chest
        };

        /// <summary>The reward of a day in the cycle (tier 0..6).</summary>
        public static LoginDayReward LoginDay(int tier) => LoginTable[((tier % LoginWellCount) + LoginWellCount) % LoginWellCount];

        public static int LoginCycleMaterials() { int t = 0; foreach (LoginDayReward d in LoginTable) t += d.Materials; return t; }
        public static int GemBonusForStreakDay(int day) => day == 7 || day == 14 || day == 21 || day == 28 ? 50 : 0;
        public const int LoginEventMedals = 1;
        
        public const int QuestGold = 25;
        public const int QuestMaterials = 100;          // D397 / CR-137: per daily quest (3 a day), was 2
        public const int QuestStamina = 3;
        public const int QuestGems = 4;
        public const int QuestPassSeasonXp = 10;
        public static int QuestGoldForClaim(PlayerProfile profile)
        {
            int bonusPercent = MyriadOfDragons.Empire.AcademyResearchSandbox.QuestGoldBonusPercent(profile == null ? null : profile.research);
            int bonus = bonusPercent > 0 ? Math.Max(1, QuestGold * bonusPercent / 100) : 0;
            return QuestGold + bonus;
        }

        public static string UtcDayKey(DateTime utcNow) => utcNow.ToUniversalTime().Date.ToString("yyyy-MM-dd");

        public static DateTime ParseUtcDayKey(string dayKey)
        {
            if (string.IsNullOrEmpty(dayKey)) return DateTime.MinValue.Date;
            if (DateTime.TryParse(dayKey, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out DateTime parsed))
                return parsed.Date;
            return DateTime.MinValue.Date;
        }

        public static void EnsureQuestDay(PlayerProfile profile, DateTime utcNow)
        {
            if (profile == null) return;
            string today = UtcDayKey(utcNow);
            if (profile.dailyQuestUtcDate == today) return;

            profile.dailyQuestUtcDate = today;
            profile.dailyQuestCompletionMask = 0;
            // Snapshot match/win counters so "play/win" quests measure progress within this UTC day.
            profile.dailyQuestGenerationId = PackProgressSnapshot(profile.totalMatches, profile.totalWins);
        }

        public static bool IsLoginClaimedToday(PlayerProfile profile, DateTime utcNow)
        {
            if (profile == null) return false;
            string today = UtcDayKey(utcNow);
            return !string.IsNullOrEmpty(profile.lastLoginClaimUtcDate)
                   && string.CompareOrdinal(profile.lastLoginClaimUtcDate, today) >= 0;
        }

        /// <summary>True when the last claim was before yesterday UTC — streak is paused (index kept).</summary>
        public static bool IsStreakPaused(PlayerProfile profile, DateTime utcNow)
        {
            if (profile == null || string.IsNullOrEmpty(profile.lastLoginClaimUtcDate)) return false;
            DateTime last = ParseUtcDayKey(profile.lastLoginClaimUtcDate);
            DateTime today = utcNow.ToUniversalTime().Date;
            if (last >= today) return false; // claimed today (or clock skew into future stamp)
            return last < today.AddDays(-1);
        }

        public static string StatusCopy(PlayerProfile profile, DateTime utcNow)
        {
            if (IsLoginClaimedToday(profile, utcNow))
                return "CLAIMED TODAY";
            if (IsStreakPaused(profile, utcNow))
                return DailyLoginQuestsOpenValues.StreakPausedCopy;
            if (string.IsNullOrEmpty(profile?.lastLoginClaimUtcDate))
                return "READY — STREAK STARTS ON CLAIM";
            return "READY — STREAK ACTIVE";
        }

        public static int CurrentLoginTier(PlayerProfile profile)
        {
            if (profile == null) return 0;
            int index = Math.Max(0, profile.loginStreakIndex);
            return index % LoginWellCount;
        }

        public static DailyLoginQuestClaimResult ClaimLogin(PlayerProfile profile, DateTime utcNow, bool persist = true)
        {
            if (profile == null)
            {
                return Refuse(-1, DailyLoginQuestClaimStatus.InvalidProfile, "No profile.");
            }

            string today = UtcDayKey(utcNow);
            DateTime todayDate = utcNow.ToUniversalTime().Date;

            MyriadOfDragons.Metagame.LocalSandboxState sandboxState = null;
            if (persist && MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
            {
                sandboxState = MyriadOfDragons.Metagame.LocalSandboxState.Load();
                if (sandboxState.HasDailyLoginClaim(today))
                    return Refuse(CurrentLoginTier(profile), DailyLoginQuestClaimStatus.AlreadyClaimed, "Already claimed for this UTC day.");
            }

            // No clock-manipulation double-claims: refuse if today is at or before the last claim day.
            if (!string.IsNullOrEmpty(profile.lastLoginClaimUtcDate)
                && string.CompareOrdinal(today, profile.lastLoginClaimUtcDate) <= 0)
            {
                return Refuse(CurrentLoginTier(profile), DailyLoginQuestClaimStatus.AlreadyClaimed,
                    "Already claimed for this UTC day (or clock is behind last claim).");
            }

            int tier = CurrentLoginTier(profile);
            GrantLoginRewards(profile, tier);
            profile.lastLoginClaimUtcDate = today;
            // Pause = do not reset index on a gap; always advance after a successful claim.
            profile.loginStreakIndex = Math.Max(0, profile.loginStreakIndex) + 1;

            EnsureQuestDay(profile, utcNow);
            if (persist) SaveManager.Save();
            if (sandboxState != null) sandboxState.RecordDailyLoginClaim(today);

            return new DailyLoginQuestClaimResult
            {
                Status = DailyLoginQuestClaimStatus.Applied,
                SlotIndex = tier,
                Message = $"Login claimed (Day {tier + 1}). Streak index {profile.loginStreakIndex}.",
                GoldGranted = LoginDay(tier).Gold,
                MaterialsGranted = LoginDay(tier).Materials,
                StaminaGranted = LoginDay(tier).Stamina,
                EventMedalsGranted = EventLedgerActive ? LoginEventMedals : 0,
                PassSeasonXpGranted = LoginDay(tier).PassXp,
                GemsGranted = LoginDay(tier).Gems + GemBonusForStreakDay(profile.loginStreakIndex),
            };
        }

        public static DailyLoginQuestDefinition GetQuest(PlayerProfile profile, int questIndex, DateTime utcNow)
        {
            EnsureQuestDay(profile, utcNow);
            int slot = ((questIndex % QuestSlotCount) + QuestSlotCount) % QuestSlotCount;
            int gen = profile?.dailyQuestGenerationId ?? 0;
            // MS-45 N-05: all three slots rotate through the play/win pool by UTC day (the login claim has its own track, so slot 0 no longer
            // duplicates it). Offsets 0, 1, 2 over the four pool rows are always three different quests.
            int dayHash = StableDayHash(profile?.dailyQuestUtcDate ?? UtcDayKey(utcNow));
            int poolIndex = 1 + ((dayHash + slot) % (QuestPool.Length - 1));
            DailyLoginQuestDefinition def = QuestPool[poolIndex];
            UnpackProgressSnapshot(gen, out int matchesAtRoll, out int winsAtRoll);
            int progress = def.Kind switch
            {
                DailyLoginQuestKind.ClaimLogin => IsLoginClaimedToday(profile, utcNow) ? 1 : 0,
                DailyLoginQuestKind.PlayMatches => Math.Max(0, (profile?.totalMatches ?? 0) - matchesAtRoll),
                DailyLoginQuestKind.WinMatches => Math.Max(0, (profile?.totalWins ?? 0) - winsAtRoll),
                _ => 0,
            };
            bool claimed = profile != null && (profile.dailyQuestCompletionMask & (1 << slot)) != 0;
            return new DailyLoginQuestDefinition
            {
                SlotIndex = slot,
                Kind = def.Kind,
                Title = def.Title,
                Subtitle = def.Subtitle,
                RewardSummary = def.RewardSummary,
                Target = def.Target,
                Progress = Math.Min(progress, def.Target),
                IsComplete = progress >= def.Target,
                IsClaimed = claimed,
            };
        }

        public static DailyLoginQuestClaimResult ClaimQuest(PlayerProfile profile, int questIndex, DateTime utcNow, bool persist = true)
        {
            if (profile == null)
                return Refuse(questIndex, DailyLoginQuestClaimStatus.InvalidProfile, "No profile.");

            EnsureQuestDay(profile, utcNow);
            int slot = ((questIndex % QuestSlotCount) + QuestSlotCount) % QuestSlotCount;
            if ((profile.dailyQuestCompletionMask & (1 << slot)) != 0)
            {
                return Refuse(slot, DailyLoginQuestClaimStatus.AlreadyClaimed, "Quest already claimed today.");
            }

            DailyLoginQuestDefinition quest = GetQuest(profile, slot, utcNow);
            if (!quest.IsComplete)
            {
                return Refuse(slot, DailyLoginQuestClaimStatus.NotComplete,
                    $"Quest incomplete ({quest.Progress}/{quest.Target}).");
            }

            GrantQuestRewards(profile);
            profile.dailyQuestCompletionMask |= (1 << slot);
            if (persist) SaveManager.Save();

            return new DailyLoginQuestClaimResult
            {
                Status = DailyLoginQuestClaimStatus.Applied,
                SlotIndex = slot,
                Message = $"Quest claimed: {quest.Title}.",
                GoldGranted = QuestGoldForClaim(profile),
                MaterialsGranted = QuestMaterials,
                StaminaGranted = QuestStamina,
                PassSeasonXpGranted = QuestPassSeasonXp,
                GemsGranted = QuestGems,
            };
        }

        private static void GrantLoginRewards(PlayerProfile profile, int tier)
        {
            LoginDayReward day = LoginDay(tier);
            if (day.Gold > 0) CurrencyManager.AddCurrency(profile, CurrencyType.Gold, day.Gold, persist: false);
            if (day.Materials > 0) profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(profile, day.Materials);      // CR-1772
            if (day.Stamina > 0) CurrencyManager.RestoreStamina(profile, day.Stamina, persist: false);
            // Forward-declared LoginEventMedals stays; gate zeroes at mint time until a trusted
            // server ledger exists. Do NOT touch medals already on the profile.
            if (EventLedgerActive)
                CurrencyManager.AddCurrency(profile, CurrencyType.EventMedal, LoginEventMedals, persist: false);
            if (day.PassXp > 0) { BattlePassSeason.EnsureCurrent(profile); profile.passSeasonXp = Math.Max(0, profile.passSeasonXp) + day.PassXp; }      // CR-573: the day-5 login XP (60), into this season
            int gems = day.Gems + GemBonusForStreakDay(profile.loginStreakIndex + 1);
            if (gems > 0) CurrencyManager.AddCurrency(profile, CurrencyType.Gems, gems, persist: false);
        }

        private static void GrantQuestRewards(PlayerProfile profile)
        {
            CurrencyManager.AddCurrency(profile, CurrencyType.Gold, QuestGoldForClaim(profile), persist: false);
            profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(profile, QuestMaterials);      // CR-1772
            CurrencyManager.RestoreStamina(profile, QuestStamina, persist: false);
            BattlePassSeason.EnsureCurrent(profile); profile.passSeasonXp = Math.Max(0, profile.passSeasonXp) + QuestPassSeasonXp;      // CR-573: 10 XP per quest, into this season
            CurrencyManager.AddCurrency(profile, CurrencyType.Gems, QuestGems, persist: false);
        }

        private static DailyLoginQuestClaimResult Refuse(int slot, DailyLoginQuestClaimStatus status, string message) =>
            new DailyLoginQuestClaimResult { Status = status, SlotIndex = slot, Message = message };

        private static int PackProgressSnapshot(int matches, int wins) =>
            (Math.Max(0, matches) * 10000) + Math.Min(9999, Math.Max(0, wins));

        private static void UnpackProgressSnapshot(int packed, out int matches, out int wins)
        {
            matches = packed / 10000;
            wins = packed % 10000;
        }

        private static int StableDayHash(string dayKey)
        {
            if (string.IsNullOrEmpty(dayKey)) return 0;
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < dayKey.Length; i++)
                    hash = hash * 31 + dayKey[i];
                return Math.Abs(hash);
            }
        }

        private static readonly DailyLoginQuestDefinition[] QuestPool =
        {
            new DailyLoginQuestDefinition { Kind = DailyLoginQuestKind.ClaimLogin, Title = "Claim today's login", Target = 1 },
            new DailyLoginQuestDefinition { Kind = DailyLoginQuestKind.PlayMatches, Title = "Play 1 battle", Subtitle = "Complete a battle", RewardSummary = "+25 Gold", Target = 1 },
            new DailyLoginQuestDefinition { Kind = DailyLoginQuestKind.WinMatches, Title = "Win 1 battle", Subtitle = "Claim victory", RewardSummary = "+25 Gold", Target = 1 },
            new DailyLoginQuestDefinition { Kind = DailyLoginQuestKind.PlayMatches, Title = "Play 2 battles", Subtitle = "Complete two battles", RewardSummary = "+25 Gold", Target = 2 },
            new DailyLoginQuestDefinition { Kind = DailyLoginQuestKind.WinMatches, Title = "Win 2 battles", Subtitle = "Claim two victories", RewardSummary = "+25 Gold", Target = 2 },
        };
    }

    public enum DailyLoginQuestKind
    {
        ClaimLogin,
        PlayMatches,
        WinMatches,
    }

    public sealed class DailyLoginQuestDefinition
    {
        public int SlotIndex;
        public DailyLoginQuestKind Kind;
        public string Title;
        public string Subtitle;
        public string RewardSummary;
        public int Target;
        public int Progress;
        public bool IsComplete;
        public bool IsClaimed;
    }
}
