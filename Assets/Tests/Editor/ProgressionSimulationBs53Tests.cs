using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-132: written, NOT run. The BS-53 cohorts on the in-engine progression simulation. Assertions are relationships; the numbers go to docs/PROGRESSION_SIMULATION_BS53_2026-10-15.md when WriteTheReport runs
    /// (powershell -File tools/run_editmode_tests.ps1 -TestFilter "MyriadOfDragons.Tests.ProgressionSimulationBs53Tests").
    /// </summary>
    public class ProgressionSimulationBs53Tests
    {
        [TearDown]
        public void TearDown() => EmpireConstructionTimer.ClearTestClock();

        private static ProgressionSimulationBs53.Cohort Cohort(string startsWith) => ProgressionSimulationBs53.Cohorts.First(c => c.Name.StartsWith(startsWith));

        // ---------------------------------------------------------------- the carryover bank
        [Test]
        public void TheBank_IssuesThreeADay_HoldsAtMost21_AndLosesTheOldestFirst()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            for (int d = 0; d < 10; d++) bank.IssueDaily(d);
            Assert.LessOrEqual(bank.Available(9), ProgressionSimulationBs53.TrialBank.Cap);
            Assert.AreEqual(3 * ProgressionSimulationBs53.TrialBank.ValidDays, bank.Available(9), "7 days x 3 = 21: nothing older is valid");
        }

        [Test]
        public void ATrial_IsValidForSevenUtcDays_ThenExpires()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            bank.IssueDaily(0);
            Assert.AreEqual(3, bank.Available(6), "day 0 + 6 is the last valid day");
            Assert.AreEqual(0, bank.Available(7), "day 7: expired");
        }

        [Test]
        public void AtMostSixAreClaimedADay_OldestFirst()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            bank.IssueDaily(0); bank.IssueDaily(1); bank.IssueDaily(2);              // 9 trials
            Assert.AreEqual(6, bank.Claim(2, 20), "the daily claim limit");
            Assert.AreEqual(3, bank.Available(2));
            bank.IssueDaily(6);                                                      // day 6: the day-0 trials were already claimed, day 1 trials were claimed; 3 left are from day 2
            Assert.AreEqual(6, bank.Available(6));
            Assert.AreEqual(6, bank.Available(8), "day 8: the day-2 trials are still valid (2 + 6) next to the day-6 ones");
            Assert.AreEqual(3, bank.Available(9), "day 9: only the day-6 trials are left");
        }

        // ---------------------------------------------------------------- CR-133: UTC edge cases of the bank
        // Rule used (lives in TrialBank.IssueAtUtc / ClaimAt): the highest UTC day seen. Production has no bank; its Circuit only guards CLAIMS against a clock moved back (SoloCollectionCircuit.EnsureCurrentDay, highWaterDayKeyUtc).
        private static readonly DateTime D0 = new DateTime(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);

        [Test]
        public void ACharge_ExpiresExactlySevenUtcDaysAfterIssue_NotBefore_NotAfter()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            Assert.AreEqual(3, bank.IssueAtUtc(D0));
            DateTime lastValid = new DateTime(2026, 3, 8, 23, 59, 59, DateTimeKind.Utc);      // issue day 2 March + 6 = 8 March, one second before midnight
            DateTime expired = new DateTime(2026, 3, 9, 0, 0, 0, DateTimeKind.Utc);           // 00:00 on the 7th UTC day after issue
            Assert.AreEqual(3, bank.AvailableAt(lastValid), "still valid at 23:59:59 on issue day + 6");
            Assert.AreEqual(0, bank.AvailableAt(expired), "gone at 00:00:00 on issue day + 7");
        }

        [Test]
        public void LoggingInAt2359ThenAt0001_GetsOneNewAllotment_NotTwo()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            Assert.AreEqual(3, bank.IssueAtUtc(new DateTime(2026, 3, 2, 23, 59, 0, DateTimeKind.Utc)), "the 2 March allotment");
            Assert.AreEqual(0, bank.IssueAtUtc(new DateTime(2026, 3, 2, 23, 59, 30, DateTimeKind.Utc)), "same UTC day again: nothing");
            Assert.AreEqual(3, bank.IssueAtUtc(new DateTime(2026, 3, 3, 0, 1, 0, DateTimeKind.Utc)), "00:01 on the 3rd: exactly one new allotment (3 trials), not two");
            Assert.AreEqual(0, bank.IssueAtUtc(new DateTime(2026, 3, 3, 0, 2, 0, DateTimeKind.Utc)));
            Assert.AreEqual(6, bank.AvailableAt(new DateTime(2026, 3, 3, 0, 2, 0, DateTimeKind.Utc)));
        }

        [Test]
        public void ADeviceClockMovedBack_NeverMintsOrClaims()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            bank.IssueAtUtc(D0);
            bank.IssueAtUtc(D0.AddDays(3));
            int before = bank.Count;
            DateTime back = D0.AddDays(1);
            Assert.AreEqual(0, bank.IssueAtUtc(back), "an earlier day mints nothing");
            Assert.AreEqual(before, bank.Count);
            Assert.AreEqual(0, bank.ClaimAt(back, 6), "and cannot claim");
            Assert.AreEqual(before, bank.Count, "nothing was spent");
            Assert.AreEqual(0, bank.IssueAtUtc(D0.AddDays(3)), "coming back to the day already seen mints nothing either");
            Assert.AreEqual(3, bank.IssueAtUtc(D0.AddDays(4)), "the next real day mints its allotment");
            Assert.AreEqual(D0.AddDays(4).Date, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(bank.HighWaterDay));
        }

        [Test]
        public void AfterALongAbsence_OnlyTheStillValidAllotmentsAreMinted()
        {
            var bank = new ProgressionSimulationBs53.TrialBank();
            bank.IssueAtUtc(D0);
            int minted = bank.IssueAtUtc(D0.AddDays(30));
            Assert.LessOrEqual(bank.AvailableAt(D0.AddDays(30)), ProgressionSimulationBs53.TrialBank.Cap);
            Assert.AreEqual(3 * ProgressionSimulationBs53.TrialBank.ValidDays, bank.AvailableAt(D0.AddDays(30)), "the last 7 UTC days are valid: 21");
            Assert.Greater(minted, 0);
        }

        // ---------------------------------------------------------------- CR-133: the new missed-day cohorts
        [Test]
        public void WeekendOnlyPlay_ClaimsMoreWithCarryover_ThanWithout_AndNeverMoreThanIssued()
        {
            var carry = Run("weekend-only", ProgressionSimulationBs53.RuleSet.Bs53());
            var none = Run("weekend-only", ProgressionSimulationBs53.RuleSet.Bs53NoCarryover());
            Assert.Greater(carry.TrialsClaimed, none.TrialsClaimed);
            Assert.LessOrEqual(carry.TrialsClaimed, 3 * ProgressionSimulation.Days);
            Assert.AreEqual(carry.AbsentDays, none.AbsentDays, "the same attendance");
        }

        [Test]
        public void ASevenDayAbsence_LosesTheOldestCharges_AndTheRunStillAddsUp()
        {
            var r = Run("7-day absence", ProgressionSimulationBs53.RuleSet.Bs53());
            Assert.AreEqual(7, r.AbsentDays);
            Assert.LessOrEqual(r.TrialsClaimed, 3 * ProgressionSimulation.Days - 0);
            Assert.AreEqual(r.Base.MaterialsEarned, r.BySource.Values.Sum());
        }

        // ---------------------------------------------------------------- CR-133: stamina sensitivity
        private static readonly List<ProgressionSimulationBs53.StaminaRow> Sensitivity = new List<ProgressionSimulationBs53.StaminaRow>();
        private static List<ProgressionSimulationBs53.StaminaRow> Rows()
        {
            if (Sensitivity.Count == 0) Sensitivity.AddRange(ProgressionSimulationBs53.StaminaSensitivity());
            return Sensitivity;
        }

        private static ProgressionSimulationBs53.StaminaRow Row(string policyStartsWith, int expeditionMaterials) =>
            Rows().First(r => r.Policy.Name.StartsWith(policyStartsWith) && r.ExpeditionMaterials == expeditionMaterials);

        [Test]
        public void NoPotions_CostNoGems_AndMorePotionsCostMoreGems_OnlyFromGemsEarned()
        {
            Assert.AreEqual(0, Row("none", 200).Result.GemsSpent);
            Assert.AreEqual(0, Row("none", 200).Result.PotionsBought);
            Assert.LessOrEqual(Row("none", 200).Result.GemsSpent, Row("low", 200).Result.GemsSpent);
            Assert.LessOrEqual(Row("low", 200).Result.GemsSpent, Row("average", 200).Result.GemsSpent);
            Assert.LessOrEqual(Row("average", 200).Result.GemsSpent, Row("maximum", 200).Result.GemsSpent);
            Assert.Greater(Row("low", 200).Result.PotionsBought, 0, "Stamina does run low, so a potion is actually bought");
            Assert.Greater(Row("maximum", 200).Result.PotionsBought, 0);
            foreach (var r in Rows()) Assert.LessOrEqual(r.Result.GemsSpent, r.Result.GemsEarned, "no Gems are bought or granted: spending never passes what the run earned (" + r.Policy.Name + ")");
        }

        [Test]
        public void MoreStamina_NeverMeansLessCampaignPlusExpeditionMaterials()
        {
            foreach (int m in ProgressionSimulationBs53.ExpeditionMaterialCases)
            {
                long Sum(string policy) => Row(policy, m).Result.BySource["expedition"] + Row(policy, m).Result.BySource["campaign"];
                Assert.LessOrEqual(Sum("none"), Sum("low"), "claim " + m);
                Assert.LessOrEqual(Sum("low"), Sum("average"), "claim " + m);
                Assert.LessOrEqual(Sum("average"), Sum("maximum"), "claim " + m);
            }
        }

        [Test]
        public void ABiggerClaim_NeverMeansLessExpeditionMaterials_ForTheSamePotionUse()
        {
            foreach (var p in ProgressionSimulationBs53.PotionPolicies)
            {
                string name = p.Name.Substring(0, p.Name.IndexOf(' ') > 0 ? p.Name.IndexOf(' ') : p.Name.Length);
                Assert.LessOrEqual(Row(name, 200).Result.BySource["expedition"], Row(name, 400).Result.BySource["expedition"]);
                Assert.LessOrEqual(Row(name, 400).Result.BySource["expedition"], Row(name, 700).Result.BySource["expedition"]);
            }
        }

        [Test]
        public void BuyingStamina_NeverMakesTheCastleLater()
        {
            foreach (int m in ProgressionSimulationBs53.ExpeditionMaterialCases)
                foreach (int mark in new[] { 20, 29 })
                {
                    var none = Row("none", m).Result.Base.DayCastleReached; var max = Row("maximum", m).Result.Base.DayCastleReached;
                    if (none.TryGetValue(mark, out int dn)) Assert.IsTrue(max.TryGetValue(mark, out int dm) && dm <= dn, "Castle " + mark + " with maximum potions is reached no later (claim " + m + ")");
                }
        }

        // ---------------------------------------------------------------- CR-149: the potion ladder works in a non-demo build, per cohort
        private static List<ProgressionSimulationBs53.CohortStaminaRow> _byCohort;
        private static List<ProgressionSimulationBs53.CohortStaminaRow> ByCohort() => _byCohort ?? (_byCohort = ProgressionSimulationBs53.StaminaByCohort());
        private static ProgressionSimulationBs53.CohortStaminaRow CRow(string cohortPrefix, string policyPrefix) =>
            ByCohort().First(r => r.Cohort.Name.StartsWith(cohortPrefix) && r.Policy.Name.StartsWith(policyPrefix));

        [Test]
        public void ThePotionLadder_IsAvailableToTheSimulation_EvenThoughTheRealShopIsServerTimeGated()
        {
            var p = new MyriadOfDragons.Save.PlayerProfile();
            Assert.IsTrue(ProgressionSimulationBs53.NextPotionGemCost(p, 1_000_000_000L, out int first));
            Assert.AreEqual(MyriadOfDragons.Save.ShopStaminaCatalog.GemCosts[0], first);
            MyriadOfDragons.Save.ShopStaminaCatalog.RecordSuccessfulPurchase(p, 1_000_000_000L);
            Assert.IsTrue(ProgressionSimulationBs53.NextPotionGemCost(p, 1_000_000_000L, out int second));
            Assert.Greater(second, first, "the ladder escalates");
            for (int i = 0; i < 5; i++) MyriadOfDragons.Save.ShopStaminaCatalog.RecordSuccessfulPurchase(p, 1_000_000_000L);
            Assert.IsFalse(ProgressionSimulationBs53.NextPotionGemCost(p, 1_000_000_000L, out _), "four a rolling day at most");
            Assert.IsTrue(ProgressionSimulationBs53.NextPotionGemCost(p, 1_000_000_000L + MyriadOfDragons.Save.ShopStaminaCatalog.RollingWindowTicks, out int again));
            Assert.AreEqual(MyriadOfDragons.Save.ShopStaminaCatalog.GemCosts[0], again, "a new window starts at the first step");
        }

        [Test]
        public void EveryProfile_BuysPotionsWhenTheAllowanceIsOn_AndNeverWhenItIsOff_PerCohort()
        {
            foreach (string c in ProgressionSimulationBs53.StaminaCohortPrefixes)
            {
                Assert.AreEqual(0, CRow(c, "none").Result.PotionsBought, c);
                Assert.Greater(CRow(c, "average").Result.PotionsBought, 0, c + ": the simulated player really buys");
                Assert.GreaterOrEqual(CRow(c, "maximum").Result.PotionsBought, CRow(c, "average").Result.PotionsBought, c);
                Assert.LessOrEqual(CRow(c, "maximum").Result.GemsSpent, CRow(c, "maximum").Result.GemsEarned, c + ": only earned Gems");
                Assert.LessOrEqual(CRow(c, "average").Result.Base.StaminaBlockedDays, CRow(c, "none").Result.Base.StaminaBlockedDays, c + ": potions never add Stamina-blocked days");
            }
        }

        [Test]
        public void MorePotions_NeverMakeAnyProfilesCastleLater_PerCohort()
        {
            foreach (string c in ProgressionSimulationBs53.StaminaCohortPrefixes)
                foreach (int mark in new[] { 20, 29, 30 })
                {
                    var none = CRow(c, "none").Result.Base.DayCastleReached; var avg = CRow(c, "average").Result.Base.DayCastleReached; var max = CRow(c, "maximum").Result.Base.DayCastleReached;
                    if (none.TryGetValue(mark, out int dn)) { Assert.IsTrue(avg.TryGetValue(mark, out int da) && da <= dn, c + " average, Castle " + mark); if (avg.TryGetValue(mark, out int da2)) Assert.IsTrue(max.TryGetValue(mark, out int dm) && dm <= da2, c + " maximum, Castle " + mark); }
                }
        }

        // ---------------------------------------------------------------- the runs
        private static ProgressionSimulationBs53.Result Run(string cohort, ProgressionSimulationBs53.RuleSet rules) => ProgressionSimulationBs53.Run(Cohort(cohort), rules);

        [Test]
        public void ARun_IsDeterministic_AndTheSourcesAddUpToTheMaterialsEarned()
        {
            var a = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Bs53());
            var b = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Bs53());
            Assert.AreEqual(a.Base.MaterialsEarned, b.Base.MaterialsEarned);
            Assert.AreEqual(a.Base.LevelsAt[180][0], b.Base.LevelsAt[180][0]);
            Assert.AreEqual(a.Base.MaterialsEarned, a.BySource.Values.Sum(), "every Material is attributed to a source");
            Assert.LessOrEqual(a.Base.MaterialsSpent, a.Base.MaterialsEarned);
        }

        [Test]
        public void PerfectAttendance_ClaimsExactlyTheDailyThree_WithOrWithoutCarryover()
        {
            var carry = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Bs53());
            var none = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Bs53NoCarryover());
            Assert.AreEqual(3 * ProgressionSimulation.Days, carry.TrialsClaimed);
            Assert.AreEqual(carry.TrialsClaimed, none.TrialsClaimed, "no misses: carryover adds nothing");
            Assert.AreEqual(0, carry.AbsentDays);
        }

        [Test]
        public void Misses_AreRecovered_ByCarryover_ButNeverBeyondTheDailyIssue()
        {
            var carry = Run("regular, misses 2", ProgressionSimulationBs53.RuleSet.Bs53());
            var none = Run("regular, misses 2", ProgressionSimulationBs53.RuleSet.Bs53NoCarryover());
            Assert.Greater(carry.TrialsClaimed, none.TrialsClaimed, "carryover claims trials the missed days left behind");
            Assert.LessOrEqual(carry.TrialsClaimed, 3 * ProgressionSimulation.Days, "never more than were issued");
            Assert.Greater(carry.AbsentDays, 0);
            Assert.GreaterOrEqual(carry.CircuitMaterials, none.CircuitMaterials);
        }

        [Test]
        public void TheDailyOnlyControl_NeverCarriesOver()
        {
            var control = Run("daily-only control", ProgressionSimulationBs53.RuleSet.Bs53());
            var none = Run("regular, misses 2", ProgressionSimulationBs53.RuleSet.Bs53NoCarryover());
            Assert.AreEqual(none.TrialsClaimed, control.TrialsClaimed, "same attendance, no carryover: the same trials");
            Assert.AreEqual(3 * (ProgressionSimulation.Days - control.AbsentDays), control.TrialsClaimed);
        }

        [Test]
        public void TheCasualCohort_ClaimsTwoADayAtMost()
        {
            var casual = Run("casual", ProgressionSimulationBs53.RuleSet.Bs53());
            Assert.LessOrEqual(casual.TrialsClaimed, 2 * ProgressionSimulation.Days);
        }

        [Test]
        public void TheCircuitNeverPaysPastItsCeiling()
        {
            foreach (var rules in new[] { ProgressionSimulationBs53.RuleSet.Current(), ProgressionSimulationBs53.RuleSet.Bs53() })
            {
                var r = Run("regular, misses 1", rules);
                Assert.LessOrEqual(r.CircuitMaterials, (long)rules.Circuit.MaxMaterialsPerDay * ProgressionSimulation.Days, rules.Label);
            }
        }

        [Test]
        public void TheLevelsNeverGoBackwards_AndTheFloorsAreRespected_UnderEveryRuleSet()
        {
            foreach (var rules in new[] { ProgressionSimulationBs53.RuleSet.Current(), ProgressionSimulationBs53.RuleSet.Bs53() })
            {
                var r = Run("regular, misses 2", rules);
                int last = 0;
                foreach (int d in ProgressionSimulation.ReportDays)
                {
                    int[] l = r.Base.LevelsAt[d];
                    Assert.GreaterOrEqual(l[0], last, rules.Label + " day " + d); last = l[0];
                    Assert.GreaterOrEqual(l[0], PlayerEmpireData.MinimumCastleForGateLevel(l[2]), "Gate floor, day " + d);
                }
            }
        }

        [Test]
        public void ThePackage_NowMatchesProduction_ExceptExpedition()
        {
            // CR-137 put package C (login 100, quests 100 x 3, campaign 50, Circuit 800) into production, so against the "current rules" the BS-53 package differs only in Expedition / Frontier (700 vs 200).
            var cur = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Current());
            var pkg = Run("regular, perfect", ProgressionSimulationBs53.RuleSet.Bs53());
            Assert.AreEqual(cur.BySource["login"], pkg.BySource["login"]);
            Assert.AreEqual(cur.BySource["quests"], pkg.BySource["quests"]);
            // Campaign Materials are NOT equal and never were meant to be (CR-151, measured): every chapter 2-18 first clear pays the locked 50 in production AND in the package (no stage pays less), but the package's bigger Expedition /
            // Frontier income lifts the Castle and the Gate sooner, which opens more campaign stages, so it clears MORE of them in the same 180 days. The old assert compared 27,250 with 28,750: thirty more stages at 50.
            // The relationship (CR-153): the extra stages explain the extra Materials exactly.
            int curStages = cur.StagesClearedAtEnd, pkgStages = pkg.StagesClearedAtEnd;
            long curCampaign = cur.BySource["campaign"], pkgCampaign = pkg.BySource["campaign"];
            Debug.Log("[CR157] campaign Materials current " + curCampaign + " / package " + pkgCampaign + "; stages cleared current " + curStages + " / package " + pkgStages);
            Assert.GreaterOrEqual(pkgStages, curStages, "more income never clears fewer stages");
            Assert.GreaterOrEqual(pkgCampaign, curCampaign, "more income never pays fewer campaign Materials");
            Assert.AreEqual(0, (pkgCampaign - curCampaign) % 50, "the difference is whole stages at the same per-stage reward");
            Assert.AreEqual(pkgStages - curStages, (pkgCampaign - curCampaign) / 50, "package stages - current stages == (package campaign - current campaign) / 50 (cleared: " + curStages + " vs " + pkgStages + ")");
            Assert.AreEqual(cur.CircuitMaterials, pkg.CircuitMaterials, "perfect attendance: carryover adds nothing");
            Assert.Greater(pkg.BySource["expedition"], cur.BySource["expedition"]);
        }

        // ---------------------------------------------------------------- CR-135: option C
        private static readonly List<ProgressionSimulationBs53.Result> OptionCRuns = new List<ProgressionSimulationBs53.Result>();
        private static List<ProgressionSimulationBs53.Result> CRuns()
        {
            if (OptionCRuns.Count == 0) OptionCRuns.AddRange(ProgressionSimulationBs53.OptionCRuns());
            return OptionCRuns;
        }

        private static ProgressionSimulationBs53.Result CRun(string ruleStartsWith, string cohortStartsWith) =>
            CRuns().First(r => r.Rules.Label.StartsWith("option " + ruleStartsWith) && r.Cohort.Name.StartsWith(cohortStartsWith));

        [Test]
        public void OptionC_RunsFiveCohortsUnderThreeRuleSets()
        {
            Assert.AreEqual(15, CRuns().Count);
            foreach (var r in CRuns()) Assert.AreEqual(r.Base.MaterialsEarned, r.BySource.Values.Sum(), r.Rules.Label + " / " + r.Cohort.Name);
        }

        [Test]
        public void TheVariants_PayAtLeastAsMuchAsC_WhereTheyRaiseAValue()
        {
            var c = CRun("C", "regular, perfect"); // "option C" also prefixes C2 and C3: take the exact one below
            c = CRuns().First(r => r.Rules.Label == "option C" && r.Cohort.Name.StartsWith("regular, perfect"));
            var c2 = CRuns().First(r => r.Rules.Label.StartsWith("option C2") && r.Cohort.Name.StartsWith("regular, perfect"));
            var c3 = CRuns().First(r => r.Rules.Label.StartsWith("option C3") && r.Cohort.Name.StartsWith("regular, perfect"));
            Assert.Greater(c2.CircuitMaterials, c.CircuitMaterials, "C2 raises the Circuit");
            Assert.AreEqual(c.BySource["login"], c2.BySource["login"], "C2 changes only the Circuit");
            Assert.Greater(c3.BySource["login"], c.BySource["login"], "C3 raises login");
            Assert.GreaterOrEqual(c3.BySource["campaign"], c.BySource["campaign"], "and the late campaign");
            Assert.AreEqual(c.CircuitMaterials, c3.CircuitMaterials, "C3 leaves the Circuit alone");
        }

        [Test]
        public void OptionC_ExpeditionPaysTheUnchangedBase_AndNoCohortGoesBackwards()
        {
            foreach (var r in CRuns())
            {
                Assert.AreEqual(200, r.Rules.ExpeditionMaterialsPerClear.Value, r.Rules.Label);
                int last = 0;
                foreach (int d in ProgressionSimulationBs53.OptionCDays) { int castle = r.Base.LevelsAt[d][0]; Assert.GreaterOrEqual(castle, last); last = castle; }
                if (r.DayAllAt30 > 0) { Assert.LessOrEqual(r.DayAllAt30, ProgressionSimulation.Days); Assert.IsTrue(r.Base.DayCastleReached.ContainsKey(30)); }
            }
        }

        // ---------------------------------------------------------------- the report
        [Test]
        public void WriteTheReport()
        {
            var results = new List<ProgressionSimulationBs53.Result>();
            foreach (ProgressionSimulationBs53.Cohort c in ProgressionSimulationBs53.Cohorts)
            {
                results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Current()));
                results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Bs53()));
                results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Bs53NoCarryover()));
            }
            string text = ProgressionSimulationBs53.Render(results, Rows(), CRuns());
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "docs", "PROGRESSION_SIMULATION_BS53_2026-10-15.md");
            File.WriteAllText(path, text);
            foreach (ProgressionSimulationBs53.Cohort c in ProgressionSimulationBs53.Cohorts) StringAssert.Contains("## " + c.Name, text);
            StringAssert.Contains("## Side by side", text);
            StringAssert.Contains("## Stamina sensitivity", text);
            StringAssert.Contains("## Option C", text);
        }
    }
}
