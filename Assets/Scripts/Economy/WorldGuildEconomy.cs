using System;

namespace MyriadOfDragons.Economy
{
    /// <summary>The numbers for the two new faucets and sinks (register 2026-10-19, "GUILD AND WORLD MAP NUMBERS", candidates to be confirmed by simulation): World Map hotspot marches, Guild donations and the Guild Store. Plain
    /// data and pure functions; nothing here touches a profile. The cohort simulation (ProgressionSimulationBs53) drives it in-engine.</summary>
    public static class WorldGuildEconomy
    {
        // ---- World Map hotspots: per successful march, by the player's NPC tier (I from the start, II at Avatar 10, III at 20, IV at 30)
        public static readonly int[] TierFromAvatarLevel = { 1, 10, 20, 30 };
        public static readonly int[] MarchGold = { 300, 500, 800, 1200 };
        public static readonly int[] MarchMaterials = { 15, 30, 50, 80 };
        public static readonly int[] MarchMinutes = { 5, 15, 30, 45 };
        /// <summary>About 4 marches a day: the Frontier Action pool (10 per march) is the only limiter.</summary>
        public const int MarchesPerDay = 4;
        /// <summary>Event Medals only while the event ledger is active, at most 3 a week at tiers III and IV. Off while DailyLoginQuestsService.EventLedgerActive is false.</summary>
        public const int EventMedalsPerWeekCap = 3;

        /// <summary>0 to 3 (tier I to IV) for an Avatar level.</summary>
        public static int TierIndex(int avatarLevel)
        {
            int tier = 0;
            for (int i = 0; i < TierFromAvatarLevel.Length; i++) if (avatarLevel >= TierFromAvatarLevel[i]) tier = i;
            return tier;
        }

        public static int DailyMarchGold(int avatarLevel, int marches = MarchesPerDay) => MarchGold[TierIndex(avatarLevel)] * marches;
        public static int DailyMarchMaterials(int avatarLevel, int marches = MarchesPerDay) => MarchMaterials[TierIndex(avatarLevel)] * marches;

        // ---- Guild donations: three a day (Gold), personal Contribution, 30-member cap
        public static readonly int[] DonationGold = { 500, 1500, 3000 };
        public static readonly int[] DonationContribution = { 10, 25, 50 };
        public static int ActiveDailyDonationGold() { int t = 0; foreach (int g in DonationGold) t += g; return t; }
        public static int ActiveDailyContribution() { int t = 0; foreach (int c in DonationContribution) t += c; return t; }

        // ---- Guild Store, paid in Contribution
        public const int EnergyPotionCost = 120, EnergyPotionPerWeek = 2;
        public const int GoldBundleCost = 160, GoldBundlePerWeek = 1;
        public const int MaterialsBundleCost = 160, MaterialsBundlePerWeek = 1;
        /// <summary>The register gives the bundle PRICES but not their size. These are the simulation's stated assumptions (see docs/WORLD_GUILD_ECONOMY_SIM): a Gold bundle returns less Gold than the Gold donated to earn its Contribution, so the
        /// store can never be a Gold loop; the Materials bundle is a small convenience.</summary>
        public const int GoldBundleGold = 5000, MaterialsBundleMaterials = 300;

        /// <summary>Gold donated to earn one Contribution at the active rate (5,000 Gold for 85 Contribution).</summary>
        public static double GoldPerContribution => (double)ActiveDailyDonationGold() / ActiveDailyContribution();

        public enum DonationMode { None, Active, HalfActive }

        /// <summary>One simulation setting. WorldMap off and Donation None is the baseline.</summary>
        public sealed class Rules
        {
            public string Label = "world map + guild";
            public bool WorldMap = true;
            public DonationMode Donation = DonationMode.Active;
            public bool GuildStore = true;
            public int GoldBundleSize = GoldBundleGold, MaterialsBundleSize = MaterialsBundleMaterials;
            public int PotionsPerWeek = EnergyPotionPerWeek, GoldBundlesPerWeek = GoldBundlePerWeek, MaterialsBundlesPerWeek = MaterialsBundlePerWeek;
            public int[] DonationAmounts = DonationGold;
            public int[] MarchGoldByTier = MarchGold, MarchMaterialsByTier = MarchMaterials;

            public Rules Clone() => (Rules)MemberwiseClone();
        }

        /// <summary>MT-27 PROPOSAL: the smallest change to the register's candidates that passes every simulation rule (docs/WORLD_GUILD_ECONOMY_SIM_2026-10-19.md). Gold per march 135 / 225 / 360 / 540 (the candidate x0.45: the weakest cohort
        /// must keep the faucet at 15 percent of its own baseline), Materials per march 8 / 15 / 25 / 40 (x0.50: above about x0.55 the casual cohort reaches Barracks and Gate more than 8 percent sooner), donations 450 / 1,300 / 2,500 Gold
        /// (a weekend-only player must not pay more than the extras earn), Contribution per donation unchanged, and NO Energy Potion in the Guild Store (a Stamina faucet: even 1 a week lets the Stamina-starved cohorts reach Barracks
        /// and Gate 8 to 12 percent sooner). Gold bundle, Materials bundle, writ and cosmetics stay.</summary>
        public static Rules Proposal(DonationMode mode) => new Rules
        {
            Label = "proposal, " + mode, Donation = mode,
            MarchGoldByTier = new[] { 135, 225, 360, 540 }, MarchMaterialsByTier = new[] { 8, 15, 25, 40 },
            DonationAmounts = new[] { 450, 1300, 2500 }, PotionsPerWeek = 0,
        };

        /// <summary>Does a donation happen on this present day? Active: every present day; half-active: every other present day.</summary>
        public static bool DonatesToday(DonationMode mode, int presentDayIndex)
            => mode == DonationMode.Active || (mode == DonationMode.HalfActive && presentDayIndex % 2 == 0);
    }
}
