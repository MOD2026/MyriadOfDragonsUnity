using System;

namespace MyriadOfDragons.Save
{
    /// <summary>
    /// CR-1800: the beta XP multiplier and the XP DAILY CAPS, pure and data driven (Config/card_xp_sources.json: dailyAccountXpCap for all XP sources together, burnXpDailyCap for duplicate burn XP alone; 0 = no cap, the production value until BS/VS set it). The multiplier (release flag
    /// beta_xp_multiplier, 1 to 100, default 1) multiplies each source BEFORE the caps. The counters are per UTC day on the collection wallet (xpCapDay, xpCapAccountToday, xpCapBurnToday) and start over at UTC midnight. A grant is clipped to what the caps leave; nothing here changes a counter of the 8 wins or the daily training.
    /// </summary>
    public static class CardXpCapRules
    {
        public static int Multiplier => MyriadOfDragons.Metagame.ReleaseFlags.BetaXpMultiplier;

        /// <summary>The XP of a source after the beta multiplier (overflow-safe).</summary>
        public static int Multiplied(int xp) => (int)Math.Min(int.MaxValue, (long)Math.Max(0, xp) * Multiplier);

        private static void Roll(CollectionMaterialWallet w, DateTime nowUtc)
        {
            string day = CardXpSourceRules.DayKey(nowUtc);
            if (w.xpCapDay != day) { w.xpCapDay = day; w.xpCapAccountToday = 0; w.xpCapBurnToday = 0; }
        }

        /// <summary>The XP the caps still allow today for a source (int.MaxValue when no cap applies).</summary>
        public static int Remaining(CollectionMaterialWallet w, bool burn, DateTime nowUtc)
        {
            int account = CardXpSourceRules.DailyAccountXpCap, burnCap = CardXpSourceRules.BurnXpDailyCap;
            if (w == null) return int.MaxValue;
            string day = CardXpSourceRules.DayKey(nowUtc);
            int usedAccount = w.xpCapDay == day ? w.xpCapAccountToday : 0, usedBurn = w.xpCapDay == day ? w.xpCapBurnToday : 0;
            int left = account > 0 ? Math.Max(0, account - usedAccount) : int.MaxValue;
            if (burn && burnCap > 0) left = Math.Min(left, Math.Max(0, burnCap - usedBurn));
            return left;
        }

        /// <summary>Grants up to <paramref name="wanted"/> XP under the caps and records it: returns what was allowed (0 when a cap is reached). A non-positive request grants nothing.</summary>
        public static int Grant(CollectionMaterialWallet w, bool burn, int wanted, DateTime nowUtc)
        {
            if (wanted <= 0) return 0;
            if (w == null) return wanted;
            Roll(w, nowUtc);
            int allowed = Math.Min(wanted, Remaining(w, burn, nowUtc));
            if (allowed <= 0) return 0;
            w.xpCapAccountToday += allowed; if (burn) w.xpCapBurnToday += allowed;
            return allowed;
        }
    }
}
