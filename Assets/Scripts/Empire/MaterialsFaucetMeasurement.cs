using System;
using System.Collections.Generic;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-121 (READ-ONLY measurement, changes no value): how many Construction Materials the game can grant, by source, computed from the real code and data (the 513 campaign stages as built, the real Expedition / Frontier /
    /// Circuit / daily-login / loyalty constants, and the real services where a rule is stateful), and what the Materials ladder costs. docs/MATERIALS_FAUCET_MEASURED_2026-10-15.md lists the file:line of each source.
    /// </summary>
    public static class MaterialsFaucetMeasurement
    {
        // ------------------------------------------------------------------ (1) Campaign
        public struct CampaignTotals
        {
            public int Stages, StagesWithMaterials, Total;
            public int[] PerChapter;        // index 0 = chapter 1
        }

        /// <summary>The Materials of every campaign stage, from the stage data itself. Only a FIRST clear grants it (HomePagePresenter.ApplyFirstClearRewards); a replay grants nothing (BattleResultRewards.Replay).</summary>
        public static CampaignTotals MeasureCampaign()
        {
            var t = new CampaignTotals { PerChapter = new int[18] };
            foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests())
            {
                t.Stages++;
                if (s.materialsReward > 0) t.StagesWithMaterials++;
                t.Total += s.materialsReward;
                int dash = s.stageId.IndexOf('-');
                if (dash > 0 && int.TryParse(s.stageId.Substring(0, dash), out int chapter) && chapter >= 1 && chapter <= 18) t.PerChapter[chapter - 1] += s.materialsReward;
            }
            return t;
        }

        // ------------------------------------------------------------------ (2)(3) Expedition and Frontier missions: one shared daily Gold cap
        /// <summary>Clears per day the shared 900 Gold cap allows (Empire Expedition AND Frontier missions draw on it together; the server enforces it at claim).</summary>
        public static int ClearsPerDayCap => EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value / EmpireExpeditionOpenValues.BaseGoldPerClear.Value;
        public static int MaterialsPerClear => EmpireExpeditionOpenValues.BaseMaterialsPerClear.Value;
        public static int StaminaPerClear => EmpireExpeditionOpenValues.StaminaCostPerClear.Value;
        public static int ExpeditionMaterialsPerDayCap => ClearsPerDayCap * MaterialsPerClear;

        /// <summary>The Frontier mission rows (Cc10Rules): the sum of the daily limits, the Materials per mission and what the Gold cap leaves.</summary>
        public static int FrontierMissionDailyLimitSum() { int n = 0; foreach (Cc10Rules.MissionRule r in Cc10Rules.MissionRules) n += r.DailyLimit; return n; }
        public static int FrontierMaterialsPerMission => Cc10Rules.MissionMaterialReward;
        public static int FrontierMaterialsPerDayIfOnlyTheLimitsApplied => FrontierMissionDailyLimitSum() * FrontierMaterialsPerMission;
        public static int FrontierMaterialsPerDayWithTheSharedGoldCap => Math.Min(FrontierMissionDailyLimitSum(), Cc10Rules.GoldCapPerUtcDay / Cc10Rules.MissionGoldReward) * FrontierMaterialsPerMission;

        // ------------------------------------------------------------------ (4) other grants
        public const int CircuitTrialsPerDay = 3;
        public static int CircuitMaterialsPerDay => CircuitTrialsPerDay * SoloCollectionCircuit.MaterialsPerTrialClear;
        public static int LoginMaterialsPerCycle() => DailyLoginQuestsService.LoginCycleMaterials();     // CR-137: flat per login
        public static int QuestMaterialsPerDay => DailyLoginQuestsService.QuestSlotCount * DailyLoginQuestsService.QuestMaterials;

        /// <summary>Loyalty milestones pay Materials once each (needs Gem spend: a paid route).</summary>
        public static int LoyaltyMaterialsTotal() { int n = 0; foreach (ShopLoyaltyService.LoyaltyMilestone m in ShopLoyaltyService.Milestones) n += ShopLoyaltyService.MaterialsRewardFor(m.Points); return n; }

        // ------------------------------------------------------------------ (5) sinks
        public static int LadderCostOneBuilding => EmpireMaterialsLadder.TotalMaterialsToMax(1);
        public static int LadderCostCastleBarracksGate => 3 * LadderCostOneBuilding;
        public static int LadderCostAllTenLadderBuildings => 10 * LadderCostOneBuilding;

        // ------------------------------------------------------------------ the regular player
        public const int WinsPerDay = 8;

        public struct Day
        {
            public int DayNumber;
            public int CampaignCum, ExpeditionCum, CircuitCum, LoginCum, QuestCum;
            public int Stamina, CampaignStagesCleared;
            public int Total => CampaignCum + ExpeditionCum + CircuitCum + LoginCum + QuestCum;
        }

        /// <summary>
        /// A regular player, one deterministic policy, played day after day from a fresh profile (100 Stamina, the profile default):
        /// login claim, WinsPerDay campaign wins in stage order (each costs <see cref="GameBootstrap.CampaignStaminaCostPerAttempt"/> Stamina and grants that stage's Materials on first clear),
        /// the three daily quests, the three Circuit trials, then as many Expedition / Frontier clears as the shared cap and the Stamina left allow.
        /// ASSUMPTIONS (not in the code): the campaign Gate / Castle gates do not slow the player (an upper bound for the campaign); no Stamina regenerates over time (the code has none; only the login and quest claims
        /// restore it); once the campaign is finished the wins cost no Stamina; every quest is completed by the daily wins; no Shop Stamina purchases.
        /// Stateful rules (login tier, quest claims, Circuit cap and cycle bonus, Stamina clamp) are the real services.
        /// </summary>
        public static List<Day> SimulateRegularPlayer(int days, DateTime startUtc)
        {
            if (startUtc.Kind != DateTimeKind.Utc) startUtc = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
            var rows = new List<Day>(days);
            var profile = new PlayerProfile();                       // stamina 100 / max 100, as shipped
            var circuit = new SoloCircuitProgress();
            IReadOnlyList<CampaignStageData> stages = CampaignMapPresenter.GetAllStagesForTests();
            int cleared = 0, campaign = 0, expedition = 0, circuitCum = 0, login = 0, quests = 0;
            SoloCircuitTrial[] trials = { SoloCircuitTrial.Formation, SoloCircuitTrial.Collection, SoloCircuitTrial.TacticalBrief };

            for (int d = 0; d < days; d++)
            {
                DateTime now = startUtc.AddDays(d);

                DailyLoginQuestClaimResult l = DailyLoginQuestsService.ClaimLogin(profile, now, persist: false);
                if (l.Status == DailyLoginQuestClaimStatus.Applied) login += l.MaterialsGranted;

                for (int w = 0; w < WinsPerDay; w++)
                {
                    if (cleared < stages.Count)
                    {
                        if (!CurrencyManager.SpendStamina(profile, GameBootstrap.CampaignStaminaCostPerAttempt, persist: false)) break;
                        campaign += stages[cleared].materialsReward; cleared++;
                    }
                    profile.totalMatches++; profile.totalWins++;
                }

                for (int slot = 0; slot < DailyLoginQuestsService.QuestSlotCount; slot++)
                {
                    DailyLoginQuestClaimResult q = DailyLoginQuestsService.ClaimQuest(profile, slot, now, persist: false);
                    if (q.Status == DailyLoginQuestClaimStatus.Applied) quests += q.MaterialsGranted;
                }

                foreach (SoloCircuitTrial trial in trials)
                {
                    SoloCircuitClearResult c = SoloCollectionCircuit.RecordClear(circuit, trial, now);
                    if (c.Cleared) circuitCum += c.MaterialsGranted + SoloCollectionCircuit.ClaimTrialMaterials(circuit, trial, now).MaterialsGranted;      // CR-569: the simulated player also claims the trial's receipt
                }

                for (int k = 0; k < ClearsPerDayCap; k++)
                {
                    if (!CurrencyManager.SpendStamina(profile, StaminaPerClear, persist: false)) break;
                    expedition += MaterialsPerClear;
                }

                rows.Add(new Day { DayNumber = d + 1, CampaignCum = campaign, ExpeditionCum = expedition, CircuitCum = circuitCum, LoginCum = login, QuestCum = quests, Stamina = profile.stamina, CampaignStagesCleared = cleared });
            }
            return rows;
        }
    }
}
