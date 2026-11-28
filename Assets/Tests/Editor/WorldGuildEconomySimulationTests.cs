using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Empire;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-27: the six-month cohort economy with the World Map hotspot marches, Guild donations and the Guild Store added (numbers from the register 2026-10-19, candidates). In-engine only: it drives the real Castle / Barracks /
    /// Gate construction, costs, timers and the campaign through <see cref="ProgressionSimulationBs53"/>. Writes artifacts/sim/world_guild.md. Asserts relationships (percent of baseline, sooner-than-baseline, pays vs earns), not magnitudes.</summary>
    public class WorldGuildEconomySimulationTests
    {
        private static readonly string[] CohortPrefixes = { "regular, perfect", "regular, misses 2", "casual", "weekend-only" };
        private const int Days = 180, Horizon = 360;      // the faucet figures are over 180 days; days to level 30 are measured over 360 so a building that arrives after day 180 still has a day
        private static readonly Dictionary<string, ProgressionSimulationBs53.Result> BaselineCache = new Dictionary<string, ProgressionSimulationBs53.Result>();

        private static ProgressionSimulationBs53.Cohort Cohort(string prefix) => ProgressionSimulationBs53.Cohorts.First(c => c.Name.StartsWith(prefix));

        private static ProgressionSimulationBs53.Result Run(ProgressionSimulationBs53.Cohort c, WorldGuildEconomy.Rules wg, int days = Days)
        {
            string key = c.Name + "|" + days;
            if (wg == null && BaselineCache.TryGetValue(key, out ProgressionSimulationBs53.Result cached)) return cached;
            ProgressionSimulationBs53.RuleSet rs = ProgressionSimulationBs53.RuleSet.Current();
            rs.WorldGuild = wg;
            ProgressionSimulationBs53.Result res = ProgressionSimulationBs53.Run(c, rs, null, days);
            if (wg == null) BaselineCache[key] = res;
            return res;
        }

        /// <summary>The candidate numbers with the Gold and Materials per march and the donation amounts scaled (1.0 = the register as written).</summary>
        public static WorldGuildEconomy.Rules Scaled(WorldGuildEconomy.DonationMode mode, double goldScale, double donationScale, string label, double materialsScale = 1.0, bool worldMap = true, bool store = true, int potions = 2, int goldBundles = 1, int matBundles = 1)
        {
            WorldGuildEconomy.Rules r = Candidate(mode);
            r.Label = label; r.WorldMap = worldMap; r.GuildStore = store; r.PotionsPerWeek = potions; r.GoldBundlesPerWeek = goldBundles; r.MaterialsBundlesPerWeek = matBundles;
            r.MarchGoldByTier = WorldGuildEconomy.MarchGold.Select(g => (int)Math.Round(g * goldScale / 5.0) * 5).ToArray();
            r.MarchMaterialsByTier = WorldGuildEconomy.MarchMaterials.Select(m => materialsScale <= 0 ? 0 : Math.Max(1, (int)Math.Round(m * materialsScale))).ToArray();
            if (donationScale <= 0) r.Donation = WorldGuildEconomy.DonationMode.None;
            r.DonationAmounts = WorldGuildEconomy.DonationGold.Select(g => (int)Math.Round(g * donationScale / 10.0) * 10).ToArray();
            return r;
        }

        // ---------------------------------------------------------------- the settings (the register's candidates, then any proposed change)
        public static WorldGuildEconomy.Rules Candidate(WorldGuildEconomy.DonationMode mode) => new WorldGuildEconomy.Rules { Label = "candidate, " + mode, Donation = mode };

        /// <summary>The numbers after the smallest change this simulation asks for (empty while the candidate passes).</summary>
        public static WorldGuildEconomy.Rules Proposed(WorldGuildEconomy.DonationMode mode) => WorldGuildEconomy.Proposal(mode);

        // ---------------------------------------------------------------- measures
        public sealed class Row
        {
            public string Cohort; public string Mode;
            public double BaseGoldDay, BaseMatDay;
            public double WorldGoldDay, WorldMatDay, StoreGoldDay, StoreMatDay, DonatedDay;
            public double WorldGoldPct, WorldMatPct, AddedGoldPct, AddedMatPct, NetGoldDay, NetGoldPct;
            public int[] DaysBefore = new int[3], DaysAfter = new int[3];
            public int[] LevelsBefore = new int[3], LevelsAfter = new int[3];
            public long Earned, Paid;      // Gold the extras earned (marches + store) against Gold donated
            public ProgressionSimulationBs53.Result After;
        }

        public static Row Measure(ProgressionSimulationBs53.Cohort c, WorldGuildEconomy.Rules wg)
        {
            ProgressionSimulationBs53.Result before = Run(c, null), after = Run(c, wg);
            ProgressionSimulationBs53.Result beforeLong = Run(c, null, Horizon), afterLong = Run(c, wg, Horizon);
            var row = new Row { Cohort = c.Name, Mode = wg.Donation.ToString(), After = after };
            row.BaseGoldDay = before.Base.GoldEarned / (double)Days; row.BaseMatDay = before.Base.MaterialsEarned / (double)Days;
            row.WorldGoldDay = after.WorldGold / (double)Days; row.WorldMatDay = after.WorldMaterials / (double)Days;
            row.StoreGoldDay = after.StoreGold / (double)Days; row.StoreMatDay = after.StoreMaterials / (double)Days;
            row.DonatedDay = after.DonatedGold / (double)Days;
            row.WorldGoldPct = 100.0 * row.WorldGoldDay / row.BaseGoldDay; row.WorldMatPct = 100.0 * row.WorldMatDay / row.BaseMatDay;
            row.AddedGoldPct = 100.0 * (row.WorldGoldDay + row.StoreGoldDay) / row.BaseGoldDay; row.AddedMatPct = 100.0 * (row.WorldMatDay + row.StoreMatDay) / row.BaseMatDay;
            row.NetGoldDay = row.WorldGoldDay + row.StoreGoldDay - row.DonatedDay; row.NetGoldPct = 100.0 * row.NetGoldDay / row.BaseGoldDay;
            row.DaysBefore = new[] { beforeLong.DayCastle30, beforeLong.DayBarracks30, beforeLong.DayGate30 };
            row.DaysAfter = new[] { afterLong.DayCastle30, afterLong.DayBarracks30, afterLong.DayGate30 };
            row.LevelsBefore = before.Base.LevelsAt.TryGetValue(Days, out int[] lb) ? lb : new int[3];
            row.LevelsAfter = after.Base.LevelsAt.TryGetValue(Days, out int[] la) ? la : new int[3];
            row.Earned = after.WorldGold + after.StoreGold; row.Paid = after.DonatedGold;
            return row;
        }

        /// <summary>True when the building reached 30 in <paramref name="after"/> more than 8 percent sooner than in <paramref name="before"/>. A building that only reaches 30 with the new faucets (never in the baseline) counts as sooner.</summary>
        public static bool ReachedMoreThanEightPercentSooner(int before, int after)
        {
            if (after <= 0) return false;
            if (before <= 0) return true;
            return after < before * 0.92;
        }

        public static string Pct(double v) => v.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        private static string N(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
        private static string D(int day, int level) => day > 0 ? day.ToString(CultureInfo.InvariantCulture) : ">" + Horizon;

        // ---------------------------------------------------------------- the report
        public static string Render(IList<Row> rows, string heading)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## " + heading);
            sb.AppendLine();
            sb.AppendLine("Per day = total over 180 calendar days / 180 (an absent day earns nothing). Baseline = the same cohort without the new faucets. Added = World Map marches + Guild Store bundles. Net = added Gold minus Gold donated.");
            sb.AppendLine();
            sb.AppendLine("| Cohort | Donations | Baseline Gold/day | World Gold/day (% base) | World Materials/day (% base) | Store Gold + Materials/day | Donated/day | Net Gold/day (% base) | Castle / Barracks / Gate 30: before | after |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (Row r in rows)
                sb.AppendLine("| " + r.Cohort + " | " + r.Mode + " | " + N(r.BaseGoldDay) + " | " + N(r.WorldGoldDay) + " (" + Pct(r.WorldGoldPct) + ") | " + N(r.WorldMatDay) + " (" + Pct(r.WorldMatPct) + ") | " + N(r.StoreGoldDay) + " + " + N(r.StoreMatDay)
                    + " | " + N(r.DonatedDay) + " | " + N(r.NetGoldDay) + " (" + Pct(r.NetGoldPct) + ") | "
                    + D(r.DaysBefore[0], r.LevelsBefore[0]) + " / " + D(r.DaysBefore[1], r.LevelsBefore[1]) + " / " + D(r.DaysBefore[2], r.LevelsBefore[2]) + " | "
                    + D(r.DaysAfter[0], r.LevelsAfter[0]) + " / " + D(r.DaysAfter[1], r.LevelsAfter[1]) + " / " + D(r.DaysAfter[2], r.LevelsAfter[2]) + " |");
            sb.AppendLine();
            sb.AppendLine("| Cohort | Donations | Materials baseline/day | Added Gold % | Added Materials % | Gold earned by extras | Gold donated | Contribution earned / spent | Skipped donations | Potions, Gold bundles, Materials bundles |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (Row r in rows)
                sb.AppendLine("| " + r.Cohort + " | " + r.Mode + " | " + N(r.BaseMatDay) + " | " + Pct(r.AddedGoldPct) + " | " + Pct(r.AddedMatPct) + " | " + N(r.Earned) + " | " + N(r.Paid) + " | " + N(r.After.ContributionEarned) + " / " + N(r.After.ContributionSpent)
                    + " | " + r.After.DonationsSkipped + " | " + r.After.StorePotions + ", " + r.After.StoreGoldBundles + ", " + r.After.StoreMaterialsBundles + " |");
            sb.AppendLine();
            return sb.ToString();
        }

        public static string RuleLines(IList<Row> rows)
        {
            var sb = new StringBuilder();
            foreach (Row r in rows)
            {
                bool faucet = r.WorldGoldPct <= 15.0 && r.WorldMatPct <= 15.0;
                string[] names = { "Castle", "Barracks", "Gate" };
                var sooner = new List<string>();
                for (int i = 0; i < 3; i++) if (ReachedMoreThanEightPercentSooner(r.DaysBefore[i], r.DaysAfter[i])) sooner.Add(names[i] + " " + D(r.DaysBefore[i], r.LevelsBefore[i]) + " to " + D(r.DaysAfter[i], r.LevelsAfter[i]));
                bool weekend = !r.Cohort.StartsWith("weekend-only") || r.Paid <= r.Earned;
                sb.AppendLine("- " + r.Cohort + " / " + r.Mode + ": world-map faucet at most 15 percent of baseline per day: **" + (faucet ? "PASS" : "FAIL") + "** (Gold " + Pct(r.WorldGoldPct) + ", Materials " + Pct(r.WorldMatPct)
                    + "); no building more than 8 percent sooner: **" + (sooner.Count == 0 ? "PASS" : "FAIL") + "**" + (sooner.Count == 0 ? string.Empty : " (" + string.Join("; ", sooner) + ")")
                    + (r.Cohort.StartsWith("weekend-only") ? "; weekend-only pays no more than it earns: **" + (weekend ? "PASS" : "FAIL") + "** (pays " + N(r.Paid) + ", earns " + N(r.Earned) + ")" : string.Empty));
            }
            return sb.ToString();
        }

        private static List<Row> AllRows(Func<WorldGuildEconomy.DonationMode, WorldGuildEconomy.Rules> rules)
        {
            var rows = new List<Row>();
            foreach (string prefix in CohortPrefixes)
                foreach (WorldGuildEconomy.DonationMode mode in new[] { WorldGuildEconomy.DonationMode.Active, WorldGuildEconomy.DonationMode.HalfActive })
                    rows.Add(Measure(Cohort(prefix), rules(mode)));
            return rows;
        }

        public sealed class Variant { public string Label; public double GoldScale, MaterialsScale = 1.0, DonationScale; public bool WorldMap = true, Store = true; public int Potions = 2, GoldBundles = 1, MatBundles = 1; }

        [Test]
        public void WriteTheWorldMapAndGuildReport()
        {
            List<Row> candidate = AllRows(Candidate);
            List<Row> proposal = AllRows(Proposed);
            var text = new StringBuilder();
            text.AppendLine("# World Map hotspots and Guild economy simulation (MT-27)");
            text.AppendLine();
            text.AppendLine("Generated in-engine by WorldGuildEconomySimulationTests (real Castle / Barracks / Gate construction, costs, timers, campaign, login, quests, Circuit and Expedition services). Faucet and donation figures: 180 days; days to level 30: 360 days. Numbers: register 2026-10-19 (candidates). Avatar level = 1 + wins; NPC tier I from the start, II at Avatar 10, III at 20, IV at 30; 4 marches a day; Event Medals 0 (the event ledger is off). Donations come out of the Gold left after the day upgrades.");
            text.AppendLine("Guild Store bundle SIZES are not in the register: assumed Gold bundle " + N(WorldGuildEconomy.GoldBundleGold) + " Gold, Materials bundle " + N(WorldGuildEconomy.MaterialsBundleMaterials) + " Materials; Energy Potion = the shop 50 Stamina.");
            text.AppendLine();
            text.Append(Render(candidate, "A. The register as written (candidate)"));
            text.AppendLine("### Rules on the candidate");
            text.AppendLine();
            text.Append(RuleLines(candidate));
            text.AppendLine();
            text.Append(Render(proposal, "B. Proposal (smallest change that passes every rule)"));
            text.AppendLine("### Rules on the proposal");
            text.AppendLine();
            text.Append(RuleLines(proposal));
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            Directory.CreateDirectory(Path.Combine(root, "artifacts", "sim"));
            File.WriteAllText(Path.Combine(root, "artifacts", "sim", "world_guild.md"), text.ToString());
            Assert.Greater(candidate.Count, 0);
        }

        // ---------------------------------------------------------------- the PASS rules, on the proposal (relationships, not magnitudes)
        [Test]
        public void TheProposal_WorldMapFaucetStaysUnderFifteenPercentOfEachCohortsBaseline()
        {
            foreach (Row r in AllRows(Proposed))
            {
                Assert.LessOrEqual(r.WorldGoldPct, 15.0, r.Cohort + " / " + r.Mode + ": Gold");
                Assert.LessOrEqual(r.WorldMatPct, 15.0, r.Cohort + " / " + r.Mode + ": Materials");
                Assert.Greater(r.WorldGoldDay, 0, "the faucet exists");
            }
        }

        [Test]
        public void TheProposal_NoCohortReachesCastleBarracksOrGate30MoreThanEightPercentSooner()
        {
            foreach (Row r in AllRows(Proposed))
                for (int i = 0; i < 3; i++)
                    Assert.IsFalse(ReachedMoreThanEightPercentSooner(r.DaysBefore[i], r.DaysAfter[i]), r.Cohort + " / " + r.Mode + " building " + i + ": " + r.DaysBefore[i] + " to " + r.DaysAfter[i]);
        }

        [Test]
        public void TheProposal_AWeekendOnlyPlayerDoesNotPayMoreThanTheExtrasEarn()
        {
            foreach (WorldGuildEconomy.DonationMode mode in new[] { WorldGuildEconomy.DonationMode.Active, WorldGuildEconomy.DonationMode.HalfActive })
            {
                Row r = Measure(Cohort("weekend-only"), Proposed(mode));
                Assert.LessOrEqual(r.Paid, r.Earned, mode + ": pays " + r.Paid + ", earns " + r.Earned);
            }
        }

        [Test]
        public void TheProposal_TheGuildStoreIsNeverAGoldLoop_AndHalfActiveDonatesLessThanActive()
        {
            WorldGuildEconomy.Rules p = Proposed(WorldGuildEconomy.DonationMode.Active);
            double goldDonatedPerContribution = p.DonationAmounts.Sum() / (double)WorldGuildEconomy.ActiveDailyContribution();
            Assert.Less(WorldGuildEconomy.GoldBundleGold, WorldGuildEconomy.GoldBundleCost * goldDonatedPerContribution, "a Gold bundle returns less Gold than the Gold donated to earn its Contribution");
            ProgressionSimulationBs53.Cohort c = Cohort("regular, perfect");
            Assert.Less(Run(c, Proposed(WorldGuildEconomy.DonationMode.HalfActive)).DonatedGold, Run(c, Proposed(WorldGuildEconomy.DonationMode.Active)).DonatedGold);
        }

        [Test]
        public void ThePlainFunctions_FollowTheRegister()
        {
            Assert.AreEqual(0, WorldGuildEconomy.TierIndex(1));
            Assert.AreEqual(1, WorldGuildEconomy.TierIndex(10));
            Assert.AreEqual(2, WorldGuildEconomy.TierIndex(25));
            Assert.AreEqual(3, WorldGuildEconomy.TierIndex(30));
            Assert.AreEqual(4800, WorldGuildEconomy.DailyMarchGold(30), "tier IV: 4 x 1,200");
            Assert.AreEqual(320, WorldGuildEconomy.DailyMarchMaterials(30));
            Assert.AreEqual(5000, WorldGuildEconomy.ActiveDailyDonationGold());
            Assert.AreEqual(85, WorldGuildEconomy.ActiveDailyContribution());
            Assert.IsTrue(WorldGuildEconomy.DonatesToday(WorldGuildEconomy.DonationMode.Active, 3));
            Assert.AreNotEqual(WorldGuildEconomy.DonatesToday(WorldGuildEconomy.DonationMode.HalfActive, 2), WorldGuildEconomy.DonatesToday(WorldGuildEconomy.DonationMode.HalfActive, 3));
            Assert.IsFalse(WorldGuildEconomy.DonatesToday(WorldGuildEconomy.DonationMode.None, 0));
        }
    }
}
