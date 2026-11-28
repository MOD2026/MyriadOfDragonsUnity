using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-53 (D84): the neutral age screen's rule. The player enters a month and year of birth with no pre-filled value; only the resulting BAND is stored
    /// (never the date), in PlayerPrefs (no PlayerProfile / Save change). Under <see cref="MinimumAge"/> (a working default; the final threshold is the owner's / legal's
    /// external check) gets NO chat, guild chat, DMs or friends. The device clock is used only to compute the age from what the player typed; nothing economic depends on it.</summary>
    public static class AgeGate
    {
        public const int MinimumAge = 13;
        public const string PrefKey = "myriad.age_band";
        private const string Under = "under", Over = "ok";

        /// <summary>MS-60: the ONE place that decides whether the age screen is shown: DEMO (MOD_DEMO_DATA) builds skip it; real builds keep it until the login decision (BS-16).</summary>
        public static bool RequiresAgeScreen
        {
            get
            {
#if MOD_DEMO_DATA
                return false;
#else
                return true;
#endif
            }
        }

        public static bool HasAnswered => PlayerPrefs.HasKey(PrefKey);
        public static bool IsUnder13 => PlayerPrefs.GetString(PrefKey, string.Empty) == Under;
        /// <summary>Chat, guild chat, DMs and friends are open only after an answer of at least the minimum age. (An unanswered gate counts as closed in a build that asks.)</summary>
        public static bool SocialAllowed => HasAnswered && !IsUnder13;

        /// <summary>COMPLIANCE: every purchase entry (the IAP screens) calls this. False for under the minimum age AND for a player who never gave a date of birth (they are sent to Create Account first).</summary>
        public static bool CanPurchase() => MyriadOfDragons.Account.PurchaseGate.Evaluate(HasAnswered, IsUnder13) == MyriadOfDragons.Account.PurchaseDecision.Allowed;

        public static MyriadOfDragons.Account.PurchaseDecision PurchaseDecisionNow() => MyriadOfDragons.Account.PurchaseGate.Evaluate(HasAnswered, IsUnder13);

        /// <summary>The age in whole years for a birth month (1-12) and year, at <paramref name="nowUtc"/>; -1 when the input is not a plausible date.</summary>
        private const string HighWaterKey = "age_gate_clock_high_water_ticks";

        /// <summary>CR-248: the time the gate uses. No server time exists before login, so the device clock is only trusted not to go BACKWARDS: the highest UTC ever seen is kept, and the gate never uses an earlier
        /// time (setting the clock back no longer makes a player younger). A server time source replaces this when one exists.</summary>
        public static DateTime TrustedNowUtc()
        {
            DateTime now = DateTime.UtcNow;
            try
            {
                long seen = long.Parse(PlayerPrefs.GetString(HighWaterKey, "0"));
                if (seen > now.Ticks) now = new DateTime(seen, DateTimeKind.Utc);
                else { PlayerPrefs.SetString(HighWaterKey, now.Ticks.ToString()); PlayerPrefs.Save(); }
            }
            catch (Exception) { }
            return now;
        }

        public static int AgeFor(int month, int year, DateTime nowUtc)
        {
            if (month < 1 || month > 12 || year < 1900 || year > nowUtc.Year) return -1;
            if (year == nowUtc.Year && month > nowUtc.Month) return -1; // born in the future
            int age = nowUtc.Year - year - (nowUtc.Month < month ? 1 : 0);
            return age < 0 ? -1 : age;
        }

        /// <summary>Records the band for the answer. False (nothing stored) when the date is not plausible. Once answered the band is kept; a later call does not overwrite it.</summary>
        public static bool TryAnswer(int month, int year, DateTime nowUtc)
        {
            int age = AgeFor(month, year, nowUtc);
            if (age < 0) return false;
            if (!HasAnswered)
            {
                PlayerPrefs.SetString(PrefKey, age < MinimumAge ? Under : Over);
                PlayerPrefs.Save();
            }
            return true;
        }

        public static void ClearForTests() { PlayerPrefs.DeleteKey(PrefKey); }
    }
}
