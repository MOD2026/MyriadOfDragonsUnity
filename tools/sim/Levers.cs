using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Season;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;

/// <summary>
/// CR-200 (3): a copy of <c>ProgressionSimulationBs53.Run</c> (the real loop, line for line) with four extra levers and nothing else changed:
/// free Stamina per day on top of what login + quests grant, the number of Expedition clears a day, the Materials a first-clear campaign stage pays (chapter 2 on, or every chapter), and the day each building reaches each tier.
/// Costs and timers are scaled through <see cref="SimHooks"/> (patched copies of the quote and the construction rules). With every lever at its default the result must equal the real Run (checked in Decisions.Validate).
/// </summary>
public static class Levers
{
    public sealed class Opt
    {
        public int ExtraStaminaPerDay;
        public int? ExpeditionClears;
        public int? CampaignMaterialsChapter2On;
        public int? CampaignMaterialsAllChapters;
    }

    public sealed class Out
    {
        public ProgressionSimulationBs53.Result R;
        public long Attempts, ExpeditionClears, StaminaFree;
        public readonly Dictionary<string, Dictionary<int, int>> DayTier = new Dictionary<string, Dictionary<int, int>> { { "Castle", new Dictionary<int, int>() }, { "Barracks", new Dictionary<int, int>() }, { "Gate", new Dictionary<int, int>() } };
        public readonly Dictionary<int, int[]> LevelsAt = new Dictionary<int, int[]>();
        public int CampaignMaterialsTotal;
        /// <summary>For every campaign stage cleared (index = stages cleared before it): the day it was cleared and the Avatar level the fight was played at (1 + wins before it).</summary>
        public readonly List<(int day, int level, int castle)> StageClears = new List<(int, int, int)>();
    }

    public static readonly int[] Tiers = { 5, 10, 15, 20, 25, 30 };
    public static readonly int[] PaceDays = { 7, 30, 90, 180 };

    public static Out Run(ProgressionSimulationBs53.Cohort cohort, ProgressionSimulationBs53.RuleSet rules, Opt opt)
    {
        const int Days = ProgressionSimulation.Days;
        var o = new Out();
        var res = new ProgressionSimulationBs53.Result { Cohort = cohort, Rules = rules, Base = new ProgressionSimulation.Result { Cohort = ProgressionSimulationBs53.BaseCohort(cohort), Rule = rules.Circuit } };
        o.R = res;
        ProgressionSimulation.Result b = res.Base;
        foreach (string reason in ProgressionSimulation.Reasons) b.IdleDays[reason] = 0;
        foreach (string s in ProgressionSimulationBs53.SourceNames) res.BySource[s] = 0;
        long startMs = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        DateTime startUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var profile = new PlayerProfile();
        var circuit = new ProgressionSimulation.CircuitState();
        var bank = new ProgressionSimulationBs53.TrialBank();
        bool carry = rules.Carryover && cohort.UsesCarryover;
        IReadOnlyList<CampaignStageData> stages = CampaignMapPresenter.GetAllStagesForTests();
        int cleared = 0, projectCounter = 0, idleStretch = 0;
        try
        {
            for (int day = 0; day < Days; day++)
            {
                DateTime now = startUtc.AddDays(day);
                if (carry) bank.IssueDaily(day);
                if (!cohort.Plays(day)) { res.AbsentDays++; After(o, res, profile, day, cleared, stages, ref idleStretch, false); continue; }

                long dayGoldIn = 0, dayMatIn = 0;
                void Income(string source, Action grant)
                {
                    long g0 = profile.gold, m0 = profile.constructionMaterials;
                    grant();
                    dayGoldIn += profile.gold - g0; long dm = profile.constructionMaterials - m0; dayMatIn += dm; res.BySource[source] += dm;
                }

                ProgressionSimulation.SetClock(startMs + day * 86_400_000L);
                ProgressionSimulation.Manage(profile, b, day, ref projectCounter, null);

                Income("login", () =>
                {
                    DailyLoginQuestClaimResult l = DailyLoginQuestsService.ClaimLogin(profile, now, persist: false);
                    if (l.Status == DailyLoginQuestClaimStatus.Applied && rules.LoginMaterials.HasValue) profile.constructionMaterials += rules.LoginMaterials.Value - l.MaterialsGranted;
                });
                bool stageBlocked = false, staminaBlocked = false;
                // the lever: free Stamina on top of login + quests, granted with the login (a present day)
                if (opt.ExtraStaminaPerDay > 0) { int before = profile.stamina; CurrencyManager.RestoreStamina(profile, opt.ExtraStaminaPerDay, persist: false); o.StaminaFree += profile.stamina - before; }
                for (int w = 0; w < cohort.Wins; w++)
                {
                    profile.totalMatches++; profile.totalWins++;
                    if (cleared >= stages.Count) continue;
                    CampaignStageData next = stages[cleared];
                    int chapter = ProgressionSimulation.ChapterOf(next.stageId);
                    if (!PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter)) { stageBlocked = true; continue; }
                    if (profile.stamina < GameBootstrap.CampaignStaminaCostPerAttempt) { staminaBlocked = true; continue; }
                    profile.stamina -= GameBootstrap.CampaignStaminaCostPerAttempt; o.Attempts++;
                    int mat = chapter >= 2 && rules.CampaignLateStageMaterials.HasValue ? rules.CampaignLateStageMaterials.Value : next.materialsReward;
                    if (chapter >= 2 && opt.CampaignMaterialsChapter2On.HasValue) mat = opt.CampaignMaterialsChapter2On.Value;
                    if (opt.CampaignMaterialsAllChapters.HasValue) mat = opt.CampaignMaterialsAllChapters.Value;
                    o.CampaignMaterialsTotal += mat;
                    Income("campaign", () => { profile.gold += next.goldReward; profile.gems += next.gemReward; profile.constructionMaterials += mat; });
                    res.GemsEarned += next.gemReward;
                    o.StageClears.Add((day + 1, (int)Math.Min(int.MaxValue, 1 + profile.totalWins - 1), profile.castleLevel));
                    cleared++;
                }
                if (stageBlocked) b.StageBlockedDays++;
                if (staminaBlocked) b.StaminaBlockedDays++;
                for (int slot = 0; slot < DailyLoginQuestsService.QuestSlotCount; slot++)
                {
                    int s2 = slot;
                    Income("quests", () =>
                    {
                        DailyLoginQuestClaimResult q = DailyLoginQuestsService.ClaimQuest(profile, s2, now, persist: false);
                        if (q.Status == DailyLoginQuestClaimStatus.Applied && rules.QuestMaterials.HasValue) profile.constructionMaterials += rules.QuestMaterials.Value - q.MaterialsGranted;
                    });
                }

                int trials = carry ? bank.Claim(day, cohort.CircuitClears >= 3 ? ProgressionSimulationBs53.TrialBank.MaxClaimPerDay : cohort.CircuitClears) : Math.Min(cohort.CircuitClears, ProgressionSimulationBs53.TrialBank.DailyIssue);
                res.TrialsClaimed += trials;
                ProgressionSimulationBs53.CircuitDayN(rules.Circuit, circuit, day, trials, out int cg, out int cm);
                Income("circuit", () => { profile.gold += cg; profile.constructionMaterials += cm; });

                int clears = EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value / EmpireExpeditionOpenValues.BaseGoldPerClear.Value;
                if (opt.ExpeditionClears.HasValue) clears = Math.Min(clears, opt.ExpeditionClears.Value);
                int staminaPer = EmpireExpeditionOpenValues.StaminaCostPerClear.Value;
                int expMat = rules.ExpeditionMaterialsPerClear ?? EmpireExpeditionOpenValues.BaseMaterialsPerClear.Value;
                for (int k = 0; k < clears; k++)
                {
                    if (profile.stamina < staminaPer) break;
                    profile.stamina -= staminaPer; o.ExpeditionClears++;
                    Income("expedition", () => { profile.gold += EmpireExpeditionOpenValues.BaseGoldPerClear.Value; profile.constructionMaterials += expMat; });
                }
                b.GoldEarned += dayGoldIn; b.MaterialsEarned += dayMatIn;
                b.DailyGold[day] = (int)dayGoldIn; b.DailyMaterials[day] = (int)dayMatIn;

                ProgressionSimulation.Manage(profile, b, day, ref projectCounter, null);
                ProgressionSimulation.SetClock(startMs + day * 86_400_000L + 43_200_000L);
                ProgressionSimulation.Manage(profile, b, day, ref projectCounter, null);
                After(o, res, profile, day, cleared, stages, ref idleStretch, true);
            }
        }
        finally { EmpireConstructionTimer.ClearTestClock(); }
        ProgressionSimulation.FinishAfford(b);
        res.StagesClearedAtEnd = cleared;
        return o;
    }

    private static void After(Out o, ProgressionSimulationBs53.Result res, PlayerProfile profile, int day, int cleared, IReadOnlyList<CampaignStageData> stages, ref int idleStretch, bool present)
    {
        ProgressionSimulation.Result b = res.Base;
        if (present)
        {
            bool idle = ProgressionSimulation.ClassifyIdle(profile, b);
            if (idle) { b.IdleSlotDays++; idleStretch++; b.LongestIdleStretch = Math.Max(b.LongestIdleStretch, idleStretch); } else idleStretch = 0;
        }
        for (int c = 1; c <= 30; c++) if (profile.castleLevel >= c && !b.DayCastleReached.ContainsKey(c)) b.DayCastleReached[c] = day + 1;
        foreach (int t in Tiers)
        {
            if (profile.castleLevel >= t && !o.DayTier["Castle"].ContainsKey(t)) o.DayTier["Castle"][t] = day + 1;
            if (profile.barracksLevel >= t && !o.DayTier["Barracks"].ContainsKey(t)) o.DayTier["Barracks"][t] = day + 1;
            if (profile.gateLevel >= t && !o.DayTier["Gate"].ContainsKey(t)) o.DayTier["Gate"][t] = day + 1;
        }
        if (res.DayAllAt30 == 0 && profile.castleLevel >= 30 && profile.barracksLevel >= 30 && profile.gateLevel >= 30) res.DayAllAt30 = day + 1;
        int d1 = day + 1;
        if (Array.IndexOf(Levers.PaceDays, d1) >= 0) o.LevelsAt[d1] = new[] { profile.castleLevel, profile.barracksLevel, profile.gateLevel };
        if (Array.IndexOf(ProgressionSimulation.ReportDays, d1) >= 0)
        {
            b.LevelsAt[d1] = new[] { profile.castleLevel, profile.barracksLevel, profile.gateLevel };
            b.CumAt[d1] = new[] { b.GoldEarned, b.GoldSpent, b.MaterialsEarned, b.MaterialsSpent };
        }
    }
}
