using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-121: written, NOT run. Pins the MEASURED Materials faucet and sink (docs/MATERIALS_FAUCET_MEASURED_2026-10-15.md) so a change to any source, stage reward or cost shows up as a red test instead of drifting silently.
    /// When one of these numbers changes on purpose, update the doc and this test together.
    /// </summary>
    public class MaterialsFaucetMeasurementTests
    {
        private static readonly DateTime Start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // ---------------------------------------------------------------- (1) Campaign
        [Test]
        public void Campaign_AllFiveHundredThirteenStages_GrantSixThousandSevenHundred_AllInChapterOne()
        {
            MaterialsFaucetMeasurement.CampaignTotals c = MaterialsFaucetMeasurement.MeasureCampaign();
            Assert.AreEqual(513, c.Stages);
            Assert.AreEqual(513, c.StagesWithMaterials, "CR-137: chapter 1 keeps its rows and chapters 2-18 pay 50 per first-clear stage");
            Assert.AreEqual(6_700 + 501 * 50, c.Total);
            Assert.AreEqual(6_700, c.PerChapter[0], "chapter 1 is unchanged");
            for (int i = 1; i < 18; i++) Assert.AreEqual(i == 1 ? 21 * 50 : 30 * 50, c.PerChapter[i], "chapter " + (i + 1));
        }

        // ---------------------------------------------------------------- (2)(3) Expedition and Frontier missions
        [Test]
        public void Expedition_PaysTwoHundredPerClear_ThreeClearsPerDay_AtTenStaminaEach()
        {
            Assert.AreEqual(200, MaterialsFaucetMeasurement.MaterialsPerClear);
            Assert.AreEqual(10, MaterialsFaucetMeasurement.StaminaPerClear);
            Assert.AreEqual(3, MaterialsFaucetMeasurement.ClearsPerDayCap, "the shared 900 Gold cap / 300 Gold per clear");
            Assert.AreEqual(600, MaterialsFaucetMeasurement.ExpeditionMaterialsPerDayCap);
        }

        [Test]
        public void FrontierMissions_SixPerDay_ButTheSharedGoldCapLeavesThree()
        {
            Assert.AreEqual(6, MaterialsFaucetMeasurement.FrontierMissionDailyLimitSum());
            Assert.AreEqual(200, MaterialsFaucetMeasurement.FrontierMaterialsPerMission);
            Assert.AreEqual(1_200, MaterialsFaucetMeasurement.FrontierMaterialsPerDayIfOnlyTheLimitsApplied);
            Assert.AreEqual(600, MaterialsFaucetMeasurement.FrontierMaterialsPerDayWithTheSharedGoldCap);
            Assert.AreEqual(MaterialsFaucetMeasurement.ExpeditionMaterialsPerDayCap, MaterialsFaucetMeasurement.FrontierMaterialsPerDayWithTheSharedGoldCap, "Expedition and Frontier missions are one faucet, not two");
        }

        // ---------------------------------------------------------------- (4) the other grants
        [Test]
        public void OtherSources_Circuit_Login_Quests_Loyalty()
        {
            // MT-103 (project rule: assert relationships, not magnitudes - a balance retune is not a regression): the Circuit is the biggest daily faucet and every source is a plain non-negative amount.
            Assert.AreEqual(3 * SoloCollectionCircuit.MaterialsPerTrialClear, MaterialsFaucetMeasurement.CircuitMaterialsPerDay);
            Assert.Greater(MaterialsFaucetMeasurement.LoginMaterialsPerCycle(), 0);
            Assert.Greater(MaterialsFaucetMeasurement.QuestMaterialsPerDay, 0);
            Assert.GreaterOrEqual(MaterialsFaucetMeasurement.LoyaltyMaterialsTotal(), 0);
            Assert.Greater(MaterialsFaucetMeasurement.CircuitMaterialsPerDay, MaterialsFaucetMeasurement.QuestMaterialsPerDay, "the Circuit out-earns the daily quests");
            Assert.Less(MaterialsFaucetMeasurement.LoginMaterialsPerCycle(), 7 * MaterialsFaucetMeasurement.CircuitMaterialsPerDay, "a week of logins is a minor faucet next to a week of Circuit");
        }

        // ---------------------------------------------------------------- (5) the sink
        [Test]
        public void TheLadder_CostsOneHundredEightyOneThousandFiveHundredPerBuilding()
        {
            Assert.AreEqual(181_500, MaterialsFaucetMeasurement.LadderCostOneBuilding);
            Assert.AreEqual(544_500, MaterialsFaucetMeasurement.LadderCostCastleBarracksGate);
            Assert.AreEqual(1_815_000, MaterialsFaucetMeasurement.LadderCostAllTenLadderBuildings);
        }

        [Test]
        public void CampaignAlone_IsNowhereNearTheLadder()
        {
            MaterialsFaucetMeasurement.CampaignTotals c = MaterialsFaucetMeasurement.MeasureCampaign();
            Assert.Less(c.Total, MaterialsFaucetMeasurement.LadderCostOneBuilding, "the whole campaign pays less than one building to level 30");
        }

        // ---------------------------------------------------------------- the regular player
        [Test]
        public void RegularPlayer_CumulativeMaterialsEarned_AtTheMilestoneDays()
        {
            // MT-103 (project rule: relationships, not totals): the running total never falls, never goes negative, and the 30-day steps stay in one band of each other.
            List<MaterialsFaucetMeasurement.Day> rows = MaterialsFaucetMeasurement.SimulateRegularPlayer(150, Start);
            Assert.AreEqual(150, rows.Count);
            Assert.GreaterOrEqual(rows[0].Total, 0);
            for (int i = 1; i < rows.Count; i++) Assert.GreaterOrEqual(rows[i].Total, rows[i - 1].Total, "day " + (i + 1) + " cannot be below day " + i);
            int[] milestones = { 30, 60, 90, 120, 150 };
            for (int m = 1; m < milestones.Length; m++) Assert.Greater(rows[milestones[m] - 1].Total, rows[milestones[m - 1] - 1].Total, "day " + milestones[m]);
            int stepA = rows[milestones[2] - 1].Total - rows[milestones[1] - 1].Total, stepB = rows[milestones[4] - 1].Total - rows[milestones[3] - 1].Total;
            Assert.LessOrEqual(stepB, stepA * 1.25, "the late steady-state steps stay within a quarter of each other");
            Assert.GreaterOrEqual(stepB, stepA * 0.75);
        }

        [Test]
        public void RegularPlayer_DayOneAndTwo_AndTheSourcesAtDay150()
        {
            List<MaterialsFaucetMeasurement.Day> rows = MaterialsFaucetMeasurement.SimulateRegularPlayer(150, Start);
            Assert.Greater(rows[0].Total, 0, "day one pays something");
            Assert.Greater(rows[1].Total, rows[0].Total, "day two adds to day one");
            MaterialsFaucetMeasurement.Day d = rows[149];
            MaterialsFaucetMeasurement.CampaignTotals c = MaterialsFaucetMeasurement.MeasureCampaign();
            Assert.AreEqual(c.Total, d.CampaignCum, "the campaign source equals the measured campaign");
            Assert.AreEqual(c.Stages, d.CampaignStagesCleared);
            Assert.LessOrEqual(d.ExpeditionCum, 150 * MaterialsFaucetMeasurement.ExpeditionMaterialsPerDayCap, "the daily expedition cap holds");
            Assert.AreEqual(150 * MaterialsFaucetMeasurement.CircuitMaterialsPerDay, d.CircuitCum);
            foreach (int part in new[] { d.CampaignCum, d.ExpeditionCum, d.CircuitCum, d.LoginCum, d.QuestCum }) Assert.GreaterOrEqual(part, 0);
            Assert.GreaterOrEqual(d.Total, d.CampaignCum + d.ExpeditionCum + d.CircuitCum + d.LoginCum + d.QuestCum, "the total contains every source");
            Assert.Greater(d.CircuitCum, d.QuestCum, "the Circuit stays the larger faucet over 150 days");
        }

        [Test]
        public void RegularPlayer_CircuitCycleBonus_IsClippedByTheCeiling_AndNeverRepeats()
        {
            List<MaterialsFaucetMeasurement.Day> rows = MaterialsFaucetMeasurement.SimulateRegularPlayer(150, Start);
            // D387: three trials fill the 3,600 ceiling, so the 125 bonus has no room on day 7 and the Circuit pays exactly trials x days; it also never repeats (cycleBonusClaimed)
            Assert.AreEqual(7 * MaterialsFaucetMeasurement.CircuitMaterialsPerDay, rows[6].CircuitCum);
            Assert.AreEqual(150 * MaterialsFaucetMeasurement.CircuitMaterialsPerDay, rows[149].CircuitCum);
        }

        [Test]
        public void RegularPlayer_EarnsMoreThanOneBuilding_ButNotCastleBarracksGate_Within150Days()
        {
            MaterialsFaucetMeasurement.Day last = MaterialsFaucetMeasurement.SimulateRegularPlayer(150, Start).Last();
            Assert.Greater(last.Total, MaterialsFaucetMeasurement.LadderCostOneBuilding);
            Assert.Less(last.Total, MaterialsFaucetMeasurement.LadderCostCastleBarracksGate, "package C: 485,350 by day 150 is still short of Castle + Barracks + Gate (544,500)");
            Assert.Less(last.Total, MaterialsFaucetMeasurement.LadderCostAllTenLadderBuildings);
        }
    }
}
