using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-127: the in-engine progression simulation. It drives the REAL code day by day: <see cref="EmpireConstructionService"/> with two construction slots, the real Castle / Barracks / Gate Gold and Materials costs
    /// (<see cref="EmpireUpgradeQuote"/>), the real timers (<see cref="EmpireConstructionTimer"/>), the real interlock and Gate floors (<see cref="EmpireInterlockRules"/>, <c>MinimumCastleForGateLevel</c>, the per-chapter Gate table),
    /// the real campaign stages (Gold, Materials, Gems, chapter Gate, 1 Stamina per attempt), the real daily login and quest services, and the Expedition / Frontier constants. Stamina is as implemented (no passive regeneration).
    /// Only Castle, Barracks and Gate upgrade (the beta build). No production value is changed.
    ///
    /// THE ONE DOCUMENTED OVERRIDE: the Circuit's pay and ceiling are <c>const</c>s in <see cref="SoloCollectionCircuit"/>, so a "what if it were 50 / 275" run cannot change them. The Circuit step therefore goes through
    /// <see cref="CircuitRule"/> / <see cref="CircuitDay"/>, a small mirror of <c>SoloCollectionCircuit.RecordClear</c> (per-trial grant clipped to the daily ceiling, the all-three Gold bonus, the once-per-streak 7-day bonus).
    /// <c>ProgressionSimulationTests</c> asserts that, with the production constants, the mirror pays exactly what the real <c>RecordClear</c> pays, so it cannot drift.
    ///
    /// PLAYER MODEL (assumptions, not code): two sessions a day (start and +12 h). At each session the player collects finished builds and starts the cheapest startable upgrade into every free slot; the daily activities
    /// (login claim, campaign wins in stage order, quests, Circuit clears, Expedition / Frontier clears with the Stamina left) run at the first session. Campaign first, then Expedition, for Stamina. Wins past the end of the
    /// reachable campaign cost no Stamina and pay nothing. No Shop Stamina, no spending of Gems.
    /// </summary>
    public static class ProgressionSimulation
    {
        public const int Days = 180;
        /// <summary>The longest window a longer-horizon run may use (MT-27: days to level 30 beyond day 180).</summary>
        public const int MaxHorizonDays = 400;
        public const int SessionsPerDay = 2;
        public static readonly int[] ReportDays = { 7, 14, 30, 60, 90, 120, 150, 180 };
        public static readonly int[] StageReportDays = { 30, 60, 90, 120, 150 };
        public static readonly int[] CastleMarks = { 5, 10, 15, 20, 25, 29, 30 };
        public const int IncomeWindowDays = 14;

        public sealed class Cohort
        {
            public string Name; public int CircuitClears; public int Wins;
        }

        public static readonly Cohort[] Cohorts =
        {
            new Cohort { Name = "casual", CircuitClears = 2, Wins = 3 },
            new Cohort { Name = "regular", CircuitClears = 3, Wins = 8 },
            new Cohort { Name = "heavy", CircuitClears = 3, Wins = 20 },
            new Cohort { Name = "no-circuit", CircuitClears = 0, Wins = 8 },
        };

        // ------------------------------------------------------------------ the Circuit (documented override)
        public sealed class CircuitRule
        {
            public string Label;
            public int GoldPerTrial, MaterialsPerTrial, GoldAllThree, MaxGoldPerDay, MaxMaterialsPerDay, CycleGold, CycleMaterials, CycleDays;

            /// <summary>The values in production right now (<see cref="SoloCollectionCircuit"/>).</summary>
            public static CircuitRule Production() => new CircuitRule
            {
                Label = "current (production constants)",
                GoldPerTrial = SoloCollectionCircuit.GoldPerTrialClear, MaterialsPerTrial = SoloCollectionCircuit.MaterialsPerTrialClear,
                GoldAllThree = SoloCollectionCircuit.GoldForAllThreeSameDay, MaxGoldPerDay = SoloCollectionCircuit.MaxGoldPerDay, MaxMaterialsPerDay = SoloCollectionCircuit.MaxMaterialsPerDay,
                CycleGold = SoloCollectionCircuit.GoldForSevenCircuitCycle, CycleMaterials = SoloCollectionCircuit.MaterialsForSevenCircuitCycle, CycleDays = SoloCollectionCircuit.CircuitsRequiredForCycleBonus,
            };

            /// <summary>The numbers before D387: 50 Materials per trial, a 275 ceiling.</summary>
            public static CircuitRule BeforeD387()
            {
                CircuitRule r = Production();
                r.Label = "before D387 (50 per trial, 275 a day)"; r.MaterialsPerTrial = 50; r.MaxMaterialsPerDay = 275;
                return r;
            }

            /// <summary>The D387 numbers stated outright (1,200 / 3,600), independent of what production holds.</summary>
            public static CircuitRule D387()
            {
                CircuitRule r = Production();
                r.Label = "D387 (1,200 per trial, 3,600 a day)"; r.MaterialsPerTrial = 1200; r.MaxMaterialsPerDay = 3600;
                return r;
            }
        }

        public sealed class CircuitState
        {
            public int Streak; public bool BonusClaimed; public int LastDay = -10;
        }

        /// <summary>One day of Circuit clears under a rule. Mirrors SoloCollectionCircuit.RecordClear / GrantCapped.</summary>
        public static void CircuitDay(CircuitRule r, CircuitState s, int day, int clears, out int gold, out int materials)
        {
            gold = 0; materials = 0;
            clears = Math.Max(0, Math.Min(3, clears));
            if (clears == 0) return;
            int g = 0, m = 0;
            void Grant(int addGold, int addMaterials)
            {
                int gp = Math.Min(Math.Max(0, addGold), Math.Max(0, r.MaxGoldPerDay - g)); g += gp;
                int mp = Math.Min(Math.Max(0, addMaterials), Math.Max(0, r.MaxMaterialsPerDay - m)); m += mp;
            }
            for (int i = 0; i < clears; i++) Grant(r.GoldPerTrial, r.MaterialsPerTrial);
            if (clears == 3)
            {
                Grant(r.GoldAllThree, 0);
                if (s.LastDay == day - 1) s.Streak++;
                else { s.Streak = 1; s.BonusClaimed = false; }
                s.LastDay = day;
                if (!s.BonusClaimed && s.Streak >= r.CycleDays) { s.BonusClaimed = true; Grant(r.CycleGold, r.CycleMaterials); }
            }
            gold = g; materials = m;
        }

        // ------------------------------------------------------------------ results
        public sealed class Result
        {
            public Cohort Cohort; public CircuitRule Rule;
            public readonly Dictionary<int, int[]> LevelsAt = new Dictionary<int, int[]>();                 // day -> castle, barracks, gate
            public readonly Dictionary<int, int> DayCastleReached = new Dictionary<int, int>();             // castle level -> day (1-based), only levels reached
            public long GoldEarned, GoldSpent, MaterialsEarned, MaterialsSpent;
            public readonly Dictionary<int, long[]> CumAt = new Dictionary<int, long[]>();                  // day -> goldEarned, goldSpent, matEarned, matSpent
            public readonly Dictionary<string, int> IdleDays = new Dictionary<string, int>();
            public int IdleSlotDays, LongestIdleStretch, LongestBuildSeconds;
            public readonly Dictionary<int, int[]> StagesAt = new Dictionary<int, int[]>();                 // day -> cleared, open by the Gate
            public readonly List<CastleAfford> Afford = new List<CastleAfford>();
            public readonly int[] DailyGold = new int[MaxHorizonDays], DailyMaterials = new int[MaxHorizonDays];
            public int StaminaBlockedDays, StageBlockedDays;
        }

        public sealed class CastleAfford
        {
            public int Level, StartDay, GoldCost, MaterialsCost;
            public double GoldIncomePerDay, MaterialsIncomePerDay, DaysToAfford;
        }

        internal static readonly string[] Reasons = { "materials", "gold", "timer", "interlock", "gate-castle floor" };

        public static Result Run(Cohort cohort, CircuitRule rule)
        {
            var res = new Result { Cohort = cohort, Rule = rule };
            foreach (string reason in Reasons) res.IdleDays[reason] = 0;
            long startMs = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
            DateTime startUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var profile = new PlayerProfile();
            var circuit = new CircuitState();
            IReadOnlyList<CampaignStageData> stages = CampaignMapPresenter.GetAllStagesForTests();
            int cleared = 0, projectCounter = 0, idleStretch = 0;
            try
            {
                for (int day = 0; day < Days; day++)
                {
                    DateTime now = startUtc.AddDays(day);
                    long dayGoldIn = 0, dayMatIn = 0;

                    void Income(Action grant)
                    {
                        long g0 = profile.gold, m0 = profile.constructionMaterials;
                        grant();
                        dayGoldIn += profile.gold - g0; dayMatIn += profile.constructionMaterials - m0;
                    }

                    // session 1: collect and start, then the day's activities, then start again with the new income
                    SetClock(startMs + day * 86_400_000L);
                    Manage(profile, res, day, ref projectCounter, null);

                    Income(() => DailyLoginQuestsService.ClaimLogin(profile, now, persist: false));
                    bool stageBlocked = false, staminaBlocked = false;
                    for (int w = 0; w < cohort.Wins; w++)
                    {
                        profile.totalMatches++; profile.totalWins++;
                        if (cleared >= stages.Count) continue;                                        // the whole campaign is cleared: wins pay nothing and cost nothing
                        CampaignStageData next = stages[cleared];
                        int chapter = ChapterOf(next.stageId);
                        if (!PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter)) { stageBlocked = true; continue; }
                        if (profile.stamina < GameBootstrap.CampaignStaminaCostPerAttempt) { staminaBlocked = true; continue; }
                        profile.stamina -= GameBootstrap.CampaignStaminaCostPerAttempt;
                        long g1 = profile.gold, m1 = profile.constructionMaterials;
                        profile.gold += next.goldReward; profile.gems += next.gemReward; profile.constructionMaterials += next.materialsReward;
                        dayGoldIn += profile.gold - g1; dayMatIn += profile.constructionMaterials - m1;
                        cleared++;
                    }
                    if (stageBlocked) res.StageBlockedDays++;
                    if (staminaBlocked) res.StaminaBlockedDays++;
                    for (int slot = 0; slot < DailyLoginQuestsService.QuestSlotCount; slot++)
                        Income(() => DailyLoginQuestsService.ClaimQuest(profile, slot, now, persist: false));
                    CircuitDay(rule, circuit, day, cohort.CircuitClears, out int cg, out int cm);
                    Income(() => { profile.gold += cg; profile.constructionMaterials += cm; });
                    int clears = EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value / EmpireExpeditionOpenValues.BaseGoldPerClear.Value;
                    int staminaPer = EmpireExpeditionOpenValues.StaminaCostPerClear.Value;
                    for (int k = 0; k < clears && profile.stamina >= staminaPer; k++)
                    {
                        profile.stamina -= staminaPer;
                        Income(() => { profile.gold += EmpireExpeditionOpenValues.BaseGoldPerClear.Value; profile.constructionMaterials += EmpireExpeditionOpenValues.BaseMaterialsPerClear.Value; });
                    }
                    res.GoldEarned += dayGoldIn; res.MaterialsEarned += dayMatIn;
                    res.DailyGold[day] = (int)dayGoldIn; res.DailyMaterials[day] = (int)dayMatIn;

                    Manage(profile, res, day, ref projectCounter, null);
                    // session 2, twelve hours later
                    SetClock(startMs + day * 86_400_000L + 43_200_000L);
                    Manage(profile, res, day, ref projectCounter, null);

                    // idle accounting at the end of the day
                    bool idle = ClassifyIdle(profile, res);
                    if (idle) { res.IdleSlotDays++; idleStretch++; res.LongestIdleStretch = Math.Max(res.LongestIdleStretch, idleStretch); }
                    else idleStretch = 0;

                    for (int c = 1; c <= 30; c++)
                        if (profile.castleLevel >= c && !res.DayCastleReached.ContainsKey(c)) res.DayCastleReached[c] = day + 1;
                    int d1 = day + 1;
                    if (Array.IndexOf(ReportDays, d1) >= 0)
                    {
                        res.LevelsAt[d1] = new[] { profile.castleLevel, profile.barracksLevel, profile.gateLevel };
                        res.CumAt[d1] = new[] { res.GoldEarned, res.GoldSpent, res.MaterialsEarned, res.MaterialsSpent };
                    }
                    if (Array.IndexOf(StageReportDays, d1) >= 0) res.StagesAt[d1] = new[] { cleared, StagesOpenByGate(stages, profile.gateLevel) };
                }
            }
            finally { EmpireConstructionTimer.ClearTestClock(); }
            FinishAfford(res);
            return res;
        }

        internal static void SetClock(long ms) => EmpireConstructionTimer.UtcNowMsOverrideForTests = ms;

        internal static int ChapterOf(string stageId)
        {
            int dash = stageId.IndexOf('-');
            return dash > 0 && int.TryParse(stageId.Substring(0, dash), out int c) ? c : 1;
        }

        /// <summary>How many stages the current Gate level reaches (every stage of every chapter it allows).</summary>
        public static int StagesOpenByGate(IReadOnlyList<CampaignStageData> stages, int gateLevel)
        {
            int n = 0;
            foreach (CampaignStageData s in stages) if (PlayerEmpireData.IsCampaignChapterAllowedByGate(gateLevel, ChapterOf(s.stageId))) n++;
            return n;
        }

        private static readonly EmpireBuildingId[] BetaBuildings = { EmpireBuildingId.Castle, EmpireBuildingId.Barracks, EmpireBuildingId.Gate };

        /// <summary>Collect every finished build, then start the cheapest startable upgrade into each free slot (real service, real costs).</summary>
        internal static void Manage(PlayerProfile profile, Result res, int day, ref int projectCounter, object unused)
        {
            EmpireConstructionService.AdvanceIfDue(profile);
            for (int guard = 0; guard < 4; guard++)
            {
                EmpireConstructionState ready = EmpireConstructionSlots.FirstReady(profile);
                if (ready == null) break;
                EmpireConstructionService.TryClaimComplete(profile, ready.projectId);
            }
            for (int guard = 0; guard < EmpireConstructionSlots.MaxSlots; guard++)
            {
                if (EmpireConstructionSlots.FreeSlotIndex(EmpireConstructionSlots.OfProfile(profile)) < 0) break;
                EmpireUpgradeQuote best = default; bool found = false; long bestCost = long.MaxValue;
                foreach (EmpireBuildingId id in BetaBuildings)
                {
                    EmpireUpgradeQuote q = EmpireUpgradeQuote.For(profile, id);
                    if (!q.Startable) continue;
                    long cost = (long)q.GoldCost + q.MaterialsCost;
                    if (cost < bestCost) { best = q; bestCost = cost; found = true; }
                }
                if (!found) break;
                int goldBefore = profile.gold, matBefore = profile.constructionMaterials;
                if (best.Building == EmpireBuildingId.Castle) RememberAfford(profile, res, best, day);
                if (!EmpireConstructionService.TryStart(profile, best.Building, "sim" + (++projectCounter), out string error)) break;
                res.GoldSpent += goldBefore - profile.gold; res.MaterialsSpent += matBefore - profile.constructionMaterials;
                res.LongestBuildSeconds = Math.Max(res.LongestBuildSeconds, best.DurationSeconds);
            }
        }

        private static void RememberAfford(PlayerProfile profile, Result res, EmpireUpgradeQuote q, int day)
        {
            var a = new CastleAfford { Level = q.TargetLevel, StartDay = day + 1, GoldCost = q.GoldCost, MaterialsCost = q.MaterialsCost };
            int from = Math.Max(0, day - IncomeWindowDays), n = Math.Max(1, day - from);
            long g = 0, m = 0;
            for (int d = from; d < day; d++) { g += res.DailyGold[d]; m += res.DailyMaterials[d]; }
            a.GoldIncomePerDay = (double)g / n; a.MaterialsIncomePerDay = (double)m / n;
            res.Afford.Add(a);
        }

        internal static void FinishAfford(Result res)
        {
            foreach (CastleAfford a in res.Afford)
            {
                double dg = a.GoldIncomePerDay > 0 ? a.GoldCost / a.GoldIncomePerDay : (a.GoldCost > 0 ? double.PositiveInfinity : 0);
                double dm = a.MaterialsIncomePerDay > 0 ? a.MaterialsCost / a.MaterialsIncomePerDay : (a.MaterialsCost > 0 ? double.PositiveInfinity : 0);
                a.DaysToAfford = Math.Max(dg, dm);
            }
        }

        /// <summary>True when a slot sat free at the end of the day with something still to build; counts the reasons that applied to the unfinished buildings.</summary>
        internal static bool ClassifyIdle(PlayerProfile profile, Result res)
        {
            if (EmpireConstructionSlots.FreeSlotIndex(EmpireConstructionSlots.OfProfile(profile)) < 0) return false;
            var seen = new HashSet<string>();
            foreach (EmpireBuildingId id in BetaBuildings)
            {
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(profile, id);
                switch (q.Block)
                {
                    case EmpireUpgradeBlock.NeedMaterials: seen.Add("materials"); break;
                    case EmpireUpgradeBlock.NeedGold: seen.Add("gold"); break;
                    case EmpireUpgradeBlock.ProjectActive: seen.Add("timer"); break;
                    case EmpireUpgradeBlock.RequirementNotMet: seen.Add("interlock"); break;
                    case EmpireUpgradeBlock.CastlePrerequisite: seen.Add(id == EmpireBuildingId.Castle ? "interlock" : "gate-castle floor"); break;
                }
            }
            if (seen.Count == 0) return false;                                                         // everything is at its maximum
            foreach (string r in seen) res.IdleDays[r]++;
            return true;
        }

        // ------------------------------------------------------------------ report
        private static string N(double v) => v.ToString("N0", CultureInfo.InvariantCulture);

        public static string Render(IList<Result> current, IList<Result> before)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Progression simulation (CR-127), generated by ProgressionSimulationTests");
            sb.AppendLine();
            sb.AppendLine("Generated in-engine by `ProgressionSimulation.Run` (real EmpireConstructionService with two slots, real costs and timers, real interlock and Gate floors, real campaign stages, real login and quest services; only Castle / Barracks / Gate upgrade). Regenerate by running `ProgressionSimulationTests.WriteTheReport`.");
            sb.AppendLine("Player model: " + Days + " days, " + SessionsPerDay + " sessions a day, cheapest startable upgrade into every free slot, campaign wins then Expedition for Stamina (no passive regeneration, no Shop Stamina), income window for days-to-afford = " + IncomeWindowDays + " days (gross).");
            sb.AppendLine("Circuit rule for the main tables: " + (current.Count > 0 ? current[0].Rule.Label : "n/a") + ". The before/after section reruns the same cohorts with " + (before.Count > 0 ? before[0].Rule.Label : "n/a") + ".");
            sb.AppendLine();
            AppendTables(sb, current);
            if (before.Count > 0)
            {
                sb.AppendLine("## Before / after the Circuit change");
                sb.AppendLine();
                sb.AppendLine("| Cohort | Circuit rule | Castle day 20 | Castle day 29 | Castle day 30 | Castle at day 180 | Materials earned | Gold earned |");
                sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|");
                for (int i = 0; i < current.Count && i < before.Count; i++)
                {
                    AppendCompareRow(sb, before[i]); AppendCompareRow(sb, current[i]);
                }
                sb.AppendLine();
            }
            sb.AppendLine("## Verdict against the targets");
            sb.AppendLine();
            sb.AppendLine("| Cohort | Castle 20 by day 30-60 | Castle 29 by day 120-180 | Longest idle stretch <= longest build | Days-to-afford steps <= 2x | Faucet:sink days 30-120 (Gold / Materials) 1.1-1.3 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (Result r in current) sb.AppendLine(VerdictRow(r));
            sb.AppendLine();
            sb.AppendLine("Read each cell as a measurement of the model above, not as a promise: the assumptions (two sessions a day, campaign first, no Stamina purchases) are listed at the top.");
            return sb.ToString();
        }

        private static void AppendCompareRow(StringBuilder sb, Result r)
        {
            string Day(int c) => r.DayCastleReached.TryGetValue(c, out int d) ? d.ToString() : "never";
            sb.AppendLine("| " + r.Cohort.Name + " | " + r.Rule.Label + " | " + Day(20) + " | " + Day(29) + " | " + Day(30) + " | " + r.LevelsAt[Days][0] + " | " + N(r.MaterialsEarned) + " | " + N(r.GoldEarned) + " |");
        }

        private static void AppendTables(StringBuilder sb, IList<Result> results)
        {
            foreach (Result r in results)
            {
                sb.AppendLine("## Cohort: " + r.Cohort.Name + " (" + r.Cohort.CircuitClears + " Circuit clears, " + r.Cohort.Wins + " campaign wins a day)");
                sb.AppendLine();
                sb.AppendLine("Levels (Castle / Barracks / Gate):");
                sb.AppendLine();
                sb.AppendLine("| Day | " + string.Join(" | ", Array.ConvertAll(ReportDays, d => d.ToString())) + " |");
                sb.AppendLine("|---|" + string.Concat(Array.ConvertAll(ReportDays, d => "---|")));
                var row = new List<string>();
                foreach (int d in ReportDays) { int[] l = r.LevelsAt[d]; row.Add(l[0] + " / " + l[1] + " / " + l[2]); }
                sb.AppendLine("| levels | " + string.Join(" | ", row) + " |");
                sb.AppendLine();
                var marks = new List<string>();
                foreach (int c in CastleMarks) marks.Add("Castle " + c + ": " + (r.DayCastleReached.TryGetValue(c, out int dd) ? "day " + dd : "not reached"));
                sb.AppendLine("Day Castle reaches: " + string.Join("; ", marks) + ".");
                sb.AppendLine();
                sb.AppendLine("Cumulative earned vs spent:");
                sb.AppendLine();
                sb.AppendLine("| Day | Gold earned | Gold spent | Materials earned | Materials spent |");
                sb.AppendLine("|---:|---:|---:|---:|---:|");
                foreach (int d in ReportDays) { long[] c = r.CumAt[d]; sb.AppendLine("| " + d + " | " + N(c[0]) + " | " + N(c[1]) + " | " + N(c[2]) + " | " + N(c[3]) + " |"); }
                sb.AppendLine();
                sb.AppendLine("Days-to-afford each Castle level at the moment it was started (cost / trailing " + IncomeWindowDays + "-day gross income; the larger of Gold and Materials):");
                sb.AppendLine();
                sb.AppendLine("| Castle target | Started day | Gold cost | Materials cost | Gold / day | Materials / day | Days to afford |");
                sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
                foreach (CastleAfford a in r.Afford)
                    sb.AppendLine("| " + a.Level + " | " + a.StartDay + " | " + N(a.GoldCost) + " | " + N(a.MaterialsCost) + " | " + N(a.GoldIncomePerDay) + " | " + N(a.MaterialsIncomePerDay) + " | " + (double.IsInfinity(a.DaysToAfford) ? "no income" : a.DaysToAfford.ToString("0.0", CultureInfo.InvariantCulture)) + " |");
                sb.AppendLine();
                sb.AppendLine("Idle days (a construction slot sat free at the end of the day with something left to build; a day can have several reasons): " +
                    string.Join(", ", Array.ConvertAll(Reasons, k => k + " " + r.IdleDays[k])) + ". Idle slot days in all: " + r.IdleSlotDays + ", longest unbroken stretch: " + r.LongestIdleStretch + " days. Longest single build: " + (r.LongestBuildSeconds / 86400.0).ToString("0.0", CultureInfo.InvariantCulture) + " days. Days a win was lost to the Gate: " + r.StageBlockedDays + "; to Stamina: " + r.StaminaBlockedDays + ".");
                sb.AppendLine();
                sb.AppendLine("Campaign stages (cleared / open under the current Gate):");
                sb.AppendLine();
                sb.AppendLine("| Day | " + string.Join(" | ", Array.ConvertAll(StageReportDays, d => d.ToString())) + " |");
                sb.AppendLine("|---|" + string.Concat(Array.ConvertAll(StageReportDays, d => "---|")));
                var srow = new List<string>();
                foreach (int d in StageReportDays) { int[] s = r.StagesAt[d]; srow.Add(s[0] + " / " + s[1]); }
                sb.AppendLine("| stages | " + string.Join(" | ", srow) + " |");
                sb.AppendLine();
            }
        }

        public static double LargestAffordStep(Result r)
        {
            double worst = 1;
            for (int i = 1; i < r.Afford.Count; i++)
            {
                double a = r.Afford[i - 1].DaysToAfford, b = r.Afford[i].DaysToAfford;
                if (a > 0.0001 && !double.IsInfinity(a) && !double.IsInfinity(b)) worst = Math.Max(worst, b / a);
            }
            return worst;
        }

        public static double FaucetToSink(Result r, bool materials, int fromDay, int toDay)
        {
            if (!r.CumAt.ContainsKey(fromDay) || !r.CumAt.ContainsKey(toDay)) return 0;
            long[] a = r.CumAt[fromDay], b = r.CumAt[toDay];
            double earned = materials ? b[2] - a[2] : b[0] - a[0], spent = materials ? b[3] - a[3] : b[1] - a[1];
            return spent > 0 ? earned / spent : double.PositiveInfinity;
        }

        private static string VerdictRow(Result r)
        {
            string Mark(bool ok) => ok ? "yes" : "NO";
            r.DayCastleReached.TryGetValue(20, out int c20); r.DayCastleReached.TryGetValue(29, out int c29);
            bool a = c20 >= 30 && c20 <= 60, b = c29 >= 120 && c29 <= 180;
            bool idleOk = r.LongestIdleStretch * 86400.0 <= Math.Max(1, r.LongestBuildSeconds);
            double step = LargestAffordStep(r);
            double fg = FaucetToSink(r, false, 30, 120), fm = FaucetToSink(r, true, 30, 120);
            string Ratio(double v) => double.IsInfinity(v) ? "inf" : v.ToString("0.00", CultureInfo.InvariantCulture);
            return "| " + r.Cohort.Name + " | " + Mark(a) + " (" + (c20 == 0 ? "never" : "day " + c20) + ") | " + Mark(b) + " (" + (c29 == 0 ? "never" : "day " + c29) + ") | " + Mark(idleOk) + " (" + r.LongestIdleStretch + " d vs " + (r.LongestBuildSeconds / 86400.0).ToString("0.0", CultureInfo.InvariantCulture) + " d) | " +
                Mark(step <= 2.0) + " (largest " + Ratio(step) + "x) | " + Ratio(fg) + " / " + Ratio(fm) + " |";
        }
    }
}
