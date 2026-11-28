namespace MyriadOfDragons.Season
{
    public enum DailyLoginQuestClaimStatus
    {
        Applied,
        AlreadyClaimed,
        NotComplete,
        InvalidProfile,
        /// <summary>Legacy refuse while reward magnitudes were OPEN — kept for old call sites.</summary>
        OpenValuesNotLocked,
    }

    public sealed class DailyLoginQuestClaimResult
    {
        public DailyLoginQuestClaimStatus Status;
        public string Message;
        public int SlotIndex;
        public int GoldGranted;
        public int MaterialsGranted;
        public int StaminaGranted;
        public int EventMedalsGranted;
        public int PassSeasonXpGranted;
        public int GemsGranted;
    }

    /// <summary>
    /// Daily Login + Daily Quests — LOCKED 2026-08-24 structure
    /// (docs/LOCKED_DECISIONS_REGISTER.md). Streak pauses (does not reset). 3 quests / UTC day.
    /// Claim routing lives in <see cref="DailyLoginQuestsService"/>.
    /// </summary>
    public static class DailyLoginQuestsOpenValues
    {
        public const string RegisterCitation =
            "docs/LOCKED_DECISIONS_REGISTER.md — Daily Login + Daily Quests (LOCKED 2026-08-24, structure only)";

        /// <summary>Locked player-facing streak rule — matches Daily Login Quests Screen V1 copy.</summary>
        public const string StreakPausedCopy = "PAUSED — STREAK NOT RESET";

        /// <summary>Locked: 3 daily quests per UTC day.</summary>
        public const int DailyQuestSlots = DailyLoginQuestsService.QuestSlotCount;

        /// <summary>Visual login wells from the V1 shell — streak length is not a locked number.</summary>
        public const int ShellLoginWellCount = DailyLoginQuestsService.LoginWellCount;

        /// <summary>Phase-1 bounded login gold at tier 0 (service owns the full tier table).</summary>
        public static readonly int? LoginRewardAmount = DailyLoginQuestsService.LoginDay(0).Gold;

        /// <summary>Phase-1 bounded quest gold grant.</summary>
        public static readonly int? QuestRewardAmount = DailyLoginQuestsService.QuestGold;

        public static bool AreRewardsConfigured => LoginRewardAmount.HasValue && QuestRewardAmount.HasValue;

        public static string RuntimePlaceholder => "[runtime]";

        public static string StatusNote =>
            "Daily Login / Quests live (streak pauses and is not reset; 3 quests/UTC day; " +
            "Empire/Avatar-side rewards only). " + RegisterCitation;

        /// <summary>MS-45 N-25: whether a Daily Login claim can be made in this build. False in a real build (release gate D3: no device-clock credit until a
        /// server-validated claim exists), so Home neither auto-opens Quests for it nor counts it in the rail badge.</summary>
        public static bool LoginClaimAvailable
#if MOD_DEMO_DATA
            => true;
#else
            => MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin);
#endif

        public static DailyLoginQuestClaimResult TryClaimLogin(int wellIndex)
        {
#if MOD_DEMO_DATA
            return DailyLoginQuestsService.ClaimLogin(
                MyriadOfDragons.Data.SaveManager.SaveData,
                System.DateTime.UtcNow);
#else
            // Release gate D3: the claim must not validate on the device clock. Until a server-validated claim (UTC server day key) exists the claim
            // is deferred only while the server daily-login route is enabled. The closed test deliberately runs that route off and uses the
            // existing on-device date/streak state.
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin))
                return DailyLoginQuestsService.ClaimLogin(MyriadOfDragons.Data.SaveManager.SaveData, System.DateTime.UtcNow);
            return new DailyLoginQuestClaimResult
            {
                Status = DailyLoginQuestClaimStatus.NotComplete,
                SlotIndex = wellIndex,
                Message = MyriadOfDragons.UI.ServiceStatusCopy.Unavailable,
            };
#endif
        }

        /// <summary>MT-24: the Quests screen's Daily Login claim. The review build keeps the local demo claim; a real build asks the server (<see cref="DailyLoginClaimFlow"/>): the UTC day is the server's, so a device-clock change cannot claim twice.</summary>
        public static async System.Threading.Tasks.Task<DailyLoginQuestClaimResult> TryClaimLoginAsync(int wellIndex)
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) return TryClaimLogin(wellIndex);
            DailyLoginQuestClaimResult r = await DailyLoginClaimFlow.ClaimAsync(DailyLoginServices.Gateway(), MyriadOfDragons.Data.SaveManager.SaveData);
            if (r.Status == DailyLoginQuestClaimStatus.NotComplete) r.SlotIndex = wellIndex;
            return r;
        }

        /// <summary>CR-193: quest claims share the login release gate (no device-clock credit in a real build), so the Home badge must not count them either.</summary>
        public static bool QuestClaimAvailable
#if MOD_DEMO_DATA
            => true;
#else
            => MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin);
#endif

        public static DailyLoginQuestClaimResult TryClaimQuest(int questIndex)
        {
#if MOD_DEMO_DATA
            return DailyLoginQuestsService.ClaimQuest(MyriadOfDragons.Data.SaveManager.SaveData, questIndex, System.DateTime.UtcNow);
#else
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled || !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin))
                return DailyLoginQuestsService.ClaimQuest(MyriadOfDragons.Data.SaveManager.SaveData, questIndex, System.DateTime.UtcNow);
            return new DailyLoginQuestClaimResult { Status = DailyLoginQuestClaimStatus.NotComplete, SlotIndex = questIndex, Message = MyriadOfDragons.UI.ServiceStatusCopy.Unavailable };
#endif
        }
    }
}
