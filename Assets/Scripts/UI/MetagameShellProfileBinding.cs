using MyriadOfDragons.Data;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Read-only profile chrome for metagame art shells. Does not invent claim/reward truth —
    /// OpenValues still own mutation refuse until amounts/backends lock.
    /// </summary>
    public static class MetagameShellProfileBinding
    {
        public static string OpenAmountLabel => StringTable.T("metagameshellprofilebinding.open", "OPEN");
        public const string EmptyBackendLabel = "—";

        public static PlayerProfile ProfileOrNull => SaveManager.SaveData ?? SaveSystem.CurrentProfile;

        /// <summary>The name shown to the player. The saved default "Sovereign" is an NPC, so it (or an empty name) shows as "Commander" - display only; the
        /// frozen PlayerProfile is not touched. The ONE helper every screen uses.</summary>
        public static string DisplayNameFor(string savedName)
        {
            if (string.IsNullOrWhiteSpace(savedName)) return "Commander";
            string trimmed = savedName.Trim();
            return string.Equals(trimmed, "Sovereign", System.StringComparison.OrdinalIgnoreCase) ? "Commander" : trimmed;
        }

        public static string PlayerDisplayName()
        {
            PlayerProfile profile = ProfileOrNull;
            return DisplayNameFor(profile?.playerName);
        }

        public static string GuildContributionLine()
        {
            PlayerProfile profile = ProfileOrNull;
            int gc = profile == null
                ? 0
                : CurrencyManager.GetBalance(profile, CurrencyType.GuildContribution);
            return $"Guild Contribution {gc}";
        }

        public static string UtcDayKeyLine() => StringTable.T("metagameshellprofilebinding.resets_at_the_next_utc_day", "Resets at the next UTC day");

        public static string SelfIdentityLine() => $"You: {PlayerDisplayName()}";

        public static string PassSeasonXpLine()
        {
            PlayerProfile profile = ProfileOrNull;
            int xp = profile?.passSeasonXp ?? 0;
            return $"Season XP {xp:N0}";
        }

        /// <summary>Phase-1 display until tier curve locks — shows earned XP, not a template token.</summary>
        public static string PassTierProgressLine()
        {
            PlayerProfile profile = ProfileOrNull;
            int xp = profile?.passSeasonXp ?? 0;
            if (BattlePassOpenValues.SeasonXpPerTier is int perTier && perTier > 0)
            {
                // CR-573: the XP inside the current tier (410 per tier, 8 tiers); the whole pass shows its total
                if (xp >= perTier * BattlePassOpenValues.ShellTierWellCount) return $"{xp:N0} XP";
                return $"{xp % perTier:N0} / {perTier:N0} XP";
            }
            return $"{xp:N0} XP earned";
        }
    }
}
