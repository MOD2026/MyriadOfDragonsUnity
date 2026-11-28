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
    /// CR-132: the BS-53 cohorts on top of the CR-127 progression simulation. Same real code underneath (two-slot construction service, real costs, timers, interlock, Gate floors, campaign stages, login and quest services);
    /// the only overrides are the BS-53 package values below, applied as DOCUMENTED additions on top of what the real services grant, because those values are consts in production:
    /// Circuit Materials per trial 800 (ceiling = 6 x 800), Expedition / Frontier Materials per clear 700, login 100, quests 100 each, and campaign chapters 2-18 pay 50 Materials per first-clear stage (chapter 1 keeps its data).
    /// The Circuit CARRYOVER (<see cref="TrialBank"/>): each UTC day issues 3 trials; a trial is valid for 7 UTC days (issue day + 6); the bank holds at most 21; at most 6 are claimed on one day, oldest first.
    /// A day the player is absent still issues its trials, and nothing else happens (no login, no wins, no Circuit, no building management). No production constant is changed.
    /// </summary>
    public static class ProgressionSimulationBs53
    {
        // ------------------------------------------------------------------ the carryover bank
        public sealed class TrialBank
        {
            public const int ValidDays = 7, Cap = 21, DailyIssue = 3, MaxClaimPerDay = 6;
            private readonly List<int> _issued = new List<int>();         // issue day of each banked trial, oldest first
            public int Count => _issued.Count;

            // ---- CR-133: the same bank driven by real UTC times. LAST-SEEN RULE (lives HERE, in this simulation model): the highest UTC day the bank has seen. A time on an earlier day (a device clock moved back)
            // mints nothing and claims nothing; a second look on the same day mints nothing. Production has no bank today; its Circuit has the equivalent guard for claims only
            // (SoloCollectionCircuit.EnsureCurrentDay: a day key below progress.highWaterDayKeyUtc invalidates the claim), which is the rule this mirrors.
            private int _highWater = int.MinValue;
            private static readonly DateTime Epoch = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            public static int DayNumber(DateTime nowUtc) => (int)(nowUtc.ToUniversalTime().Date - Epoch).TotalDays;
            public int HighWaterDay => _highWater;

            /// <summary>Mints the daily allotment for every UTC day since the last one seen (only days whose trials are still valid matter). Returns how many trials were minted.</summary>
            public int IssueAtUtc(DateTime nowUtc)
            {
                int day = DayNumber(nowUtc);
                if (day <= _highWater) return 0;                              // same day again, or the clock moved back: nothing is minted
                int before = Count;
                int from = _highWater == int.MinValue ? day : Math.Max(_highWater + 1, day - (ValidDays - 1));
                for (int d = from; d <= day; d++) IssueDaily(d);
                _highWater = day;
                return Math.Max(0, Count - before);
            }

            public int AvailableAt(DateTime nowUtc) => DayNumber(nowUtc) < _highWater ? 0 : Available(DayNumber(nowUtc));

            public int ClaimAt(DateTime nowUtc, int want) => DayNumber(nowUtc) < _highWater ? 0 : Claim(DayNumber(nowUtc), want);

            private void Expire(int day) { _issued.RemoveAll(i => day - i >= ValidDays); }

            public void IssueDaily(int day)
            {
                Expire(day);
                for (int i = 0; i < DailyIssue; i++) _issued.Add(day);
                while (_issued.Count > Cap) _issued.RemoveAt(0);          // over the cap: the oldest is lost
            }

            public int Available(int day) { Expire(day); return _issued.Count; }

            /// <summary>Claims up to <paramref name="want"/> trials (never more than <see cref="MaxClaimPerDay"/>), oldest first; returns how many were claimed.</summary>
            public int Claim(int day, int want)
            {
                Expire(day);
                int n = Math.Max(0, Math.Min(Math.Min(want, MaxClaimPerDay), _issued.Count));
                _issued.RemoveRange(0, n);
                return n;
            }
        }

        // ------------------------------------------------------------------ rule sets
        public sealed class RuleSet
        {
            public string Label;
            public ProgressionSimulation.CircuitRule Circuit;
            public int? ExpeditionMaterialsPerClear, LoginMaterials, QuestMaterials, CampaignLateStageMaterials;
            public bool Carryover;
            /// <summary>MT-27: the World Map hotspot marches, Guild donations and Guild Store (null = off, the baseline).</summary>
            public WorldGuildEconomy.Rules WorldGuild;

            /// <summary>Production right now: Circuit 1,200 x 3 (ceiling 3,600), no carryover.</summary>
            public static RuleSet Current() => new RuleSet { Label = "current rules", Circuit = ProgressionSimulation.CircuitRule.Production() };

            private static RuleSet Package(bool carryover)
            {
                ProgressionSimulation.CircuitRule c = ProgressionSimulation.CircuitRule.Production();
                c.MaterialsPerTrial = 800;
                c.MaxMaterialsPerDay = (carryover ? TrialBank.MaxClaimPerDay : TrialBank.DailyIssue) * 800;          // the ceiling follows the trials a day can hold (stated assumption)
                return new RuleSet
                {
                    Label = carryover ? "BS-53 package + carryover" : "BS-53 package, no carryover", Circuit = c, Carryover = carryover,
                    ExpeditionMaterialsPerClear = 700, LoginMaterials = 100, QuestMaterials = 100, CampaignLateStageMaterials = 50,
                };
            }

            public static RuleSet Bs53() => Package(true);

            /// <summary>CR-135 option C: Circuit 800 x 3 (carryover, ceiling 6 x 800), login 100, quests 100 x 3, campaign chapters 2-18 = 50 per first-clear stage, Expedition / Frontier 200 (unchanged).</summary>
            public static RuleSet OptionC() => Variant("C", 800, 100, 50, 200);
            /// <summary>C2 = C with the Circuit at 1,000 per trial.</summary>
            public static RuleSet OptionC2() => Variant("C2 (Circuit 1,000)", 1000, 100, 50, 200);
            /// <summary>C3 = C with login 150 and campaign 75.</summary>
            public static RuleSet OptionC3() => Variant("C3 (login 150, campaign 75)", 800, 150, 75, 200);

            private static RuleSet Variant(string label, int circuitPerTrial, int login, int campaignLate, int expedition)
            {
                RuleSet r = Package(true);
                r.Label = "option " + label;
                r.Circuit.MaterialsPerTrial = circuitPerTrial;
                r.Circuit.MaxMaterialsPerDay = TrialBank.MaxClaimPerDay * circuitPerTrial;
                r.LoginMaterials = login; r.QuestMaterials = 100; r.CampaignLateStageMaterials = campaignLate; r.ExpeditionMaterialsPerClear = expedition;
                return r;
            }
            public static RuleSet Bs53NoCarryover() => Package(false);
        }

        // ------------------------------------------------------------------ cohorts
        public sealed class Cohort
        {
            public string Name; public int CircuitClears, Wins; public bool UsesCarryover = true; public Func<int, bool> Plays;
        }

        public static readonly string[] SourceNames = { "campaign", "expedition", "circuit", "login", "quests" };

        public static bool PerfectAttendance(int day) => true;
        public static bool MissesTwoDaysAWeek(int day) => day % 7 != 5 && day % 7 != 6;
        public static bool WeekendOnly(int day) => day % 7 == 5 || day % 7 == 6;
        public static bool AbsentOneWeekThenReturn(int day) => day < 60 || day > 66;
        public static bool MissesOneWeekAMonth(int day) { int d = day % 30; return d < 21 || d > 27; }

        public static readonly Cohort[] Cohorts =
        {
            new Cohort { Name = "regular, perfect attendance", CircuitClears = 3, Wins = 8, Plays = PerfectAttendance },
            new Cohort { Name = "regular, misses 2 days a week", CircuitClears = 3, Wins = 8, Plays = MissesTwoDaysAWeek },
            new Cohort { Name = "regular, misses 1 full week a month", CircuitClears = 3, Wins = 8, Plays = MissesOneWeekAMonth },
            new Cohort { Name = "daily-only control (misses 2 days a week, no carryover)", CircuitClears = 3, Wins = 8, UsesCarryover = false, Plays = MissesTwoDaysAWeek },
            new Cohort { Name = "casual (2 trials a day)", CircuitClears = 2, Wins = 3, Plays = PerfectAttendance },
            new Cohort { Name = "heavy (20 wins a day)", CircuitClears = 3, Wins = 20, Plays = PerfectAttendance },
            new Cohort { Name = "weekend-only play", CircuitClears = 3, Wins = 8, Plays = WeekendOnly },
            new Cohort { Name = "7-day absence then return", CircuitClears = 3, Wins = 8, Plays = AbsentOneWeekThenReturn },
        };

        // ------------------------------------------------------------------ one day of Circuit under a rule (up to 6 trials; mirrors SoloCollectionCircuit's grant, ceiling and streak logic)
        public static void CircuitDayN(ProgressionSimulation.CircuitRule r, ProgressionSimulation.CircuitState s, int day, int clears, out int gold, out int materials)
        {
            gold = 0; materials = 0;
            clears = Math.Max(0, Math.Min(TrialBank.MaxClaimPerDay, clears));
            if (clears == 0) return;
            int g = 0, m = 0;
            void Grant(int addGold, int addMaterials)
            {
                g += Math.Min(Math.Max(0, addGold), Math.Max(0, r.MaxGoldPerDay - g));
                m += Math.Min(Math.Max(0, addMaterials), Math.Max(0, r.MaxMaterialsPerDay - m));
            }
            for (int i = 0; i < clears; i++) Grant(r.GoldPerTrial, r.MaterialsPerTrial);
            if (clears >= 3)
            {
                Grant(r.GoldAllThree, 0);
                if (s.LastDay == day - 1) s.Streak++; else { s.Streak = 1; s.BonusClaimed = false; }
                s.LastDay = day;
                if (!s.BonusClaimed && s.Streak >= r.CycleDays) { s.BonusClaimed = true; Grant(r.CycleGold, r.CycleMaterials); }
            }
            gold = g; materials = m;
        }

        // ------------------------------------------------------------------ the run
        public sealed class Result
        {
            public Cohort Cohort; public RuleSet Rules; public ProgressionSimulation.Result Base;
            public readonly Dictionary<string, long> BySource = new Dictionary<string, long>();
            public int AbsentDays, TrialsClaimed, TrialsExpired, PotionsBought, DayAllAt30;
            /// <summary>The day each building first reached level 30 (0 = not within the window).</summary>
            public int DayCastle30, DayBarracks30, DayGate30;
            /// <summary>MT-27 ledger: World Map and Guild Store income, Gold donated, Contribution earned and spent, store purchases.</summary>
            public long WorldGold, WorldMaterials, StoreGold, StoreMaterials, DonatedGold, ContributionEarned, ContributionSpent, StoreStamina;
            public int WorldDays, DonationsSkipped, StorePotions, StoreGoldBundles, StoreMaterialsBundles;
            /// <summary>CR-157: campaign stages cleared by the end of the 180 days (StagesAt only reports days 30-150).</summary>
            public int StagesClearedAtEnd;
            public long GemsSpent, GemsEarned;
            public long CircuitMaterials => BySource["circuit"];
            public double CircuitShare { get { long all = 0; foreach (long v in BySource.Values) all += v; return all > 0 ? (double)CircuitMaterials / all : 0; } }
        }

        public static ProgressionSimulation.Cohort BaseCohort(Cohort c) => new ProgressionSimulation.Cohort { Name = c.Name, CircuitClears = c.CircuitClears, Wins = c.Wins };

        public static Result Run(Cohort cohort, RuleSet rules) => Run(cohort, rules, null);

        /// <summary>
        /// CR-134: <paramref name="potions"/> = how a stamina-spending player buys Energy Potions. He buys when his Stamina is below <see cref="LowStamina"/> (less than the next session: one campaign win plus one Expedition clear costs
        /// about that much), when the policy's day / week allowance is not used up, the real ladder (<see cref="ShopStaminaCatalog"/>, 30 / 60 / 120 / 240 Gems, 4 per rolling 24 h) allows it, and his Gem balance covers the price.
        /// The Gems are only the ones he earned from the real sources in this run (campaign first clears); no Gems are bought and none are granted.
        /// </summary>
        public const int LowStamina = 10;

        /// <summary>
        /// CR-149: the real shop ladder (30 / 60 / 120 / 240 Gems, 4 per rolling 24 h) without the real shop's server-time gate. <c>ShopStaminaCatalog.TryGetNextGemCost</c> returns false in every non-demo build ("Stamina refill timing is
        /// unavailable until server time is connected"), so the simulated player never bought a potion and the whole stamina table was invalid (potions = 0). This applies the same rule on the same profile fields (the catalog's own
        /// RefreshRollingWindow and purchase counter), with the simulation's day clock as the time. Nothing in production changes.
        /// </summary>
        public static bool NextPotionGemCost(PlayerProfile profile, long nowUtcTicks, out int gemCost)
        {
            gemCost = 0;
            if (profile == null) return false;
            ShopStaminaCatalog.RefreshRollingWindow(profile, nowUtcTicks);
            int index = profile.staminaShopPurchasesInWindow;
            if (index >= ShopStaminaCatalog.MaxPurchasesPerRollingDay || index >= ShopStaminaCatalog.GemCosts.Length) return false;
            gemCost = ShopStaminaCatalog.GemCosts[index];
            return true;
        }

        public static Result Run(Cohort cohort, RuleSet rules, PotionPolicy potions) => Run(cohort, rules, potions, ProgressionSimulation.Days);

        /// <summary>The same run over a longer window (up to <see cref="ProgressionSimulation.MaxHorizonDays"/>), so a building that reaches level 30 after day 180 still has a day to compare.</summary>
        public static Result Run(Cohort cohort, RuleSet rules, PotionPolicy potions, int Days)
        {
            var res = new Result { Cohort = cohort, Rules = rules, Base = new ProgressionSimulation.Result { Cohort = BaseCohort(cohort), Rule = rules.Circuit } };
            ProgressionSimulation.Result b = res.Base;
            foreach (string reason in ProgressionSimulation.Reasons) b.IdleDays[reason] = 0;
            foreach (string s in SourceNames) res.BySource[s] = 0;
            if (rules.WorldGuild != null) { res.BySource["worldmap"] = 0; res.BySource["guildstore"] = 0; }
            WorldGuildEconomy.Rules wg = rules.WorldGuild;
            int presentDays = 0, storeWeek = -1, storePotionsWk = 0, storeGoldWk = 0, storeMatWk = 0;
            long contribution = 0;
            long startMs = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
            DateTime startUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var profile = new PlayerProfile();
            var circuit = new ProgressionSimulation.CircuitState();
            var bank = new TrialBank();
            var boughtByWeek = new Dictionary<int, int>();
            bool carry = rules.Carryover && cohort.UsesCarryover;
            IReadOnlyList<CampaignStageData> stages = CampaignMapPresenter.GetAllStagesForTests();
            int cleared = 0, projectCounter = 0, idleStretch = 0;
            try
            {
                for (int day = 0; day < Days; day++)
                {
                    DateTime now = startUtc.AddDays(day);
                    if (carry) bank.IssueDaily(day);
                    if (!cohort.Plays(day)) { res.AbsentDays++; AfterDay(res, profile, day, cleared, stages, ref idleStretch, false); continue; }

                    long dayGoldIn = 0, dayMatIn = 0;
                    int presentIndex = presentDays++;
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
                    int boughtToday = 0;
                    void BuyIfLow()
                    {
                        if (potions == null) return;
                        while (profile.stamina < LowStamina && boughtToday < potions.DailyMax
                               && (potions.WeeklyMax <= 0 || (boughtByWeek.TryGetValue(day / 7, out int wk) ? wk : 0) < potions.WeeklyMax)
                               && NextPotionGemCost(profile, now.Ticks, out int gemCost)
                               && profile.gems >= gemCost)
                        {
                            profile.gems -= gemCost;
                            CurrencyManager.RestoreStamina(profile, ShopStaminaCatalog.StaminaGrantPerPotion, persist: false);
                            ShopStaminaCatalog.RecordSuccessfulPurchase(profile, now.Ticks);
                            res.GemsSpent += gemCost; res.PotionsBought++; boughtToday++;
                            boughtByWeek[day / 7] = (boughtByWeek.TryGetValue(day / 7, out int w2) ? w2 : 0) + 1;
                        }
                    }
                    BuyIfLow();
                    bool stageBlocked = false, staminaBlocked = false;
                    for (int w = 0; w < cohort.Wins; w++)
                    {
                        profile.totalMatches++; profile.totalWins++;
                        if (cleared >= stages.Count) continue;
                        CampaignStageData next = stages[cleared];
                        int chapter = ProgressionSimulation.ChapterOf(next.stageId);
                        if (!PlayerEmpireData.IsCampaignChapterAllowedByGate(profile.gateLevel, chapter)) { stageBlocked = true; continue; }
                        if (profile.stamina < GameBootstrap.CampaignStaminaCostPerAttempt) { staminaBlocked = true; continue; }
                        profile.stamina -= GameBootstrap.CampaignStaminaCostPerAttempt;
                        int mat = chapter >= 2 && rules.CampaignLateStageMaterials.HasValue ? rules.CampaignLateStageMaterials.Value : next.materialsReward;
                        Income("campaign", () => { profile.gold += next.goldReward; profile.gems += next.gemReward; profile.constructionMaterials += mat; });
                        res.GemsEarned += next.gemReward;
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

                    int trials = carry ? bank.Claim(day, cohort.CircuitClears >= 3 ? TrialBank.MaxClaimPerDay : cohort.CircuitClears) : Math.Min(cohort.CircuitClears, TrialBank.DailyIssue);
                    res.TrialsClaimed += trials;
                    CircuitDayN(rules.Circuit, circuit, day, trials, out int cg, out int cm);
                    Income("circuit", () => { profile.gold += cg; profile.constructionMaterials += cm; });

                    int clears = EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value / EmpireExpeditionOpenValues.BaseGoldPerClear.Value;
                    int staminaPer = EmpireExpeditionOpenValues.StaminaCostPerClear.Value;
                    int expMat = rules.ExpeditionMaterialsPerClear ?? EmpireExpeditionOpenValues.BaseMaterialsPerClear.Value;
                    for (int k = 0; k < clears; k++)
                    {
                        if (profile.stamina < staminaPer) BuyIfLow();
                        if (profile.stamina < staminaPer) break;
                        profile.stamina -= staminaPer;
                        Income("expedition", () => { profile.gold += EmpireExpeditionOpenValues.BaseGoldPerClear.Value; profile.constructionMaterials += expMat; });
                    }
                    if (wg != null)
                    {
                        if (wg.WorldMap)
                        {
                            int tier = WorldGuildEconomy.TierIndex(1 + profile.totalWins);      // Avatar level = 1 + wins (one level a win)
                            int wgGold = wg.MarchGoldByTier[tier] * WorldGuildEconomy.MarchesPerDay, wgMat = wg.MarchMaterialsByTier[tier] * WorldGuildEconomy.MarchesPerDay;
                            Income("worldmap", () => { profile.gold += wgGold; profile.constructionMaterials += wgMat; });
                            res.WorldGold += wgGold; res.WorldMaterials += wgMat; res.WorldDays++;
                        }
                        if (wg.GuildStore)
                        {
                            if (day / 7 != storeWeek) { storeWeek = day / 7; storePotionsWk = storeGoldWk = storeMatWk = 0; }
                            while (storePotionsWk < wg.PotionsPerWeek && contribution >= WorldGuildEconomy.EnergyPotionCost)
                            {
                                contribution -= WorldGuildEconomy.EnergyPotionCost; res.ContributionSpent += WorldGuildEconomy.EnergyPotionCost; storePotionsWk++; res.StorePotions++;
                                CurrencyManager.RestoreStamina(profile, ShopStaminaCatalog.StaminaGrantPerPotion, persist: false); res.StoreStamina += ShopStaminaCatalog.StaminaGrantPerPotion;
                            }
                            if (storeGoldWk < wg.GoldBundlesPerWeek && contribution >= WorldGuildEconomy.GoldBundleCost)
                            {
                                contribution -= WorldGuildEconomy.GoldBundleCost; res.ContributionSpent += WorldGuildEconomy.GoldBundleCost; storeGoldWk++; res.StoreGoldBundles++;
                                int bundle = wg.GoldBundleSize; Income("guildstore", () => profile.gold += bundle); res.StoreGold += bundle;
                            }
                            if (storeMatWk < wg.MaterialsBundlesPerWeek && contribution >= WorldGuildEconomy.MaterialsBundleCost)
                            {
                                contribution -= WorldGuildEconomy.MaterialsBundleCost; res.ContributionSpent += WorldGuildEconomy.MaterialsBundleCost; storeMatWk++; res.StoreMaterialsBundles++;
                                int bundle = wg.MaterialsBundleSize; Income("guildstore", () => profile.constructionMaterials += bundle); res.StoreMaterials += bundle;
                            }
                        }
                    }
                    b.GoldEarned += dayGoldIn; b.MaterialsEarned += dayMatIn;
                    b.DailyGold[day] = (int)dayGoldIn; b.DailyMaterials[day] = (int)dayMatIn;

                    ProgressionSimulation.Manage(profile, b, day, ref projectCounter, null);
                    ProgressionSimulation.SetClock(startMs + day * 86_400_000L + 43_200_000L);
                    ProgressionSimulation.Manage(profile, b, day, ref projectCounter, null);
                    // MT-27: Guild donations come out of the Gold left AFTER the day's upgrades (a donation never outbids a building)
                    if (wg != null && WorldGuildEconomy.DonatesToday(wg.Donation, presentIndex))
                        for (int di = 0; di < wg.DonationAmounts.Length; di++)
                        {
                            if (profile.gold < wg.DonationAmounts[di]) { res.DonationsSkipped++; continue; }
                            profile.gold -= wg.DonationAmounts[di]; res.DonatedGold += wg.DonationAmounts[di];
                            contribution += WorldGuildEconomy.DonationContribution[di]; res.ContributionEarned += WorldGuildEconomy.DonationContribution[di];
                        }
                    AfterDay(res, profile, day, cleared, stages, ref idleStretch, true);
                }
            }
            finally { EmpireConstructionTimer.ClearTestClock(); }
            ProgressionSimulation.FinishAfford(b);
            res.StagesClearedAtEnd = cleared;
            return res;
        }

        private static void AfterDay(Result res, PlayerProfile profile, int day, int cleared, IReadOnlyList<CampaignStageData> stages, ref int idleStretch, bool present)
        {
            ProgressionSimulation.Result b = res.Base;
            if (present)
            {
                bool idle = ProgressionSimulation.ClassifyIdle(profile, b);
                if (idle) { b.IdleSlotDays++; idleStretch++; b.LongestIdleStretch = Math.Max(b.LongestIdleStretch, idleStretch); } else idleStretch = 0;
            }
            for (int c = 1; c <= 30; c++)
                if (profile.castleLevel >= c && !b.DayCastleReached.ContainsKey(c)) b.DayCastleReached[c] = day + 1;
            if (res.DayCastle30 == 0 && profile.castleLevel >= 30) res.DayCastle30 = day + 1;
            if (res.DayBarracks30 == 0 && profile.barracksLevel >= 30) res.DayBarracks30 = day + 1;
            if (res.DayGate30 == 0 && profile.gateLevel >= 30) res.DayGate30 = day + 1;
            if (res.DayAllAt30 == 0 && profile.castleLevel >= 30 && profile.barracksLevel >= 30 && profile.gateLevel >= 30) res.DayAllAt30 = day + 1;
            int d1 = day + 1;
            if (Array.IndexOf(ProgressionSimulation.ReportDays, d1) >= 0)
            {
                b.LevelsAt[d1] = new[] { profile.castleLevel, profile.barracksLevel, profile.gateLevel };
                b.CumAt[d1] = new[] { b.GoldEarned, b.GoldSpent, b.MaterialsEarned, b.MaterialsSpent };
            }
            if (Array.IndexOf(ProgressionSimulation.StageReportDays, d1) >= 0) b.StagesAt[d1] = new[] { cleared, ProgressionSimulation.StagesOpenByGate(stages, profile.gateLevel) };
        }

        // ------------------------------------------------------------------ report
        private static string N(double v) => v.ToString("N0", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- CR-133: stamina sensitivity
        public sealed class PotionPolicy { public string Name; public int DailyMax, WeeklyMax; }

        /// <summary>None, low (one a week), average (one a day), maximum (up to the ladder's 4 a day). Each buys only when Stamina is low (see <see cref="LowStamina"/>).</summary>
        public static readonly PotionPolicy[] PotionPolicies =
        {
            new PotionPolicy { Name = "none", DailyMax = 0 },
            new PotionPolicy { Name = "low (1 a week)", DailyMax = 1, WeeklyMax = 1 },
            new PotionPolicy { Name = "average (1 a day)", DailyMax = 1 },
            new PotionPolicy { Name = "maximum (up to " + ShopStaminaCatalog.MaxPurchasesPerRollingDay + " a day)", DailyMax = ShopStaminaCatalog.MaxPurchasesPerRollingDay },
        };

        public static readonly int[] ExpeditionMaterialCases = { 200, 400, 700 };

        public sealed class StaminaRow
        {
            public PotionPolicy Policy; public int ExpeditionMaterials; public Result Result;
            public double ExpeditionPerDay => Result.BySource["expedition"] / (double)Math.Max(1, ProgressionSimulation.Days - Result.AbsentDays);
            public double CampaignPerDay => Result.BySource["campaign"] / (double)Math.Max(1, ProgressionSimulation.Days - Result.AbsentDays);
        }

        public static RuleSet Bs53WithExpedition(int materialsPerClaim)
        {
            RuleSet r = RuleSet.Bs53(); r.ExpeditionMaterialsPerClear = materialsPerClaim; r.Label = "BS-53 package, Expedition/Frontier " + materialsPerClaim + " per claim";
            return r;
        }

        public static List<StaminaRow> StaminaSensitivity()
        {
            var rows = new List<StaminaRow>();
            Cohort regular = Cohorts[0];
            foreach (PotionPolicy p in PotionPolicies)
                foreach (int m in ExpeditionMaterialCases)
                    rows.Add(new StaminaRow { Policy = p, ExpeditionMaterials = m, Result = Run(regular, Bs53WithExpedition(m), p) });
            return rows;
        }

        // ---------------------------------------------------------------- CR-149: the same table per cohort
        public sealed class CohortStaminaRow { public Cohort Cohort; public PotionPolicy Policy; public Result Result; }
        public static readonly string[] StaminaCohortPrefixes = { "regular, perfect", "casual", "weekend-only" };
        /// <summary>Three stamina policies (none, average = one a day, maximum = the ladder's four) for the regular, casual and weekend-only profiles, at the production Expedition claim (200).</summary>
        public static List<CohortStaminaRow> StaminaByCohort()
        {
            var rows = new List<CohortStaminaRow>();
            RuleSet rules = Bs53WithExpedition(200);
            foreach (string prefix in StaminaCohortPrefixes)
            {
                Cohort c = null; foreach (Cohort k in Cohorts) if (k.Name.StartsWith(prefix)) { c = k; break; }
                foreach (PotionPolicy p in PotionPolicies)
                {
                    if (p.DailyMax != 0 && p.WeeklyMax != 0) continue;       // not the one-a-week policy: none, average, maximum
                    rows.Add(new CohortStaminaRow { Cohort = c, Policy = p, Result = Run(c, rules, p) });
                }
            }
            return rows;
        }

        public static string RenderStaminaByCohort(IList<CohortStaminaRow> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Stamina policies by profile (CR-149): Castle 20 / 29 / 30");
            sb.AppendLine();
            sb.AppendLine("The simulated player buys Energy Potions by the real ladder (the catalog's server-time gate is bypassed in the simulation only: it made every earlier run buy nothing). BS-53 package with carryover, Expedition / Frontier 200 per claim, 180 days, Gems only from campaign first clears. No constant changes.");
            sb.AppendLine();
            sb.AppendLine("| Profile | Potion use | Potions | Gems earned | Gems spent | Days a win was lost to Stamina | Castle 20 | Castle 29 | Castle 30 |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|");
            foreach (CohortStaminaRow r in rows)
            {
                string Day(int c) => r.Result.Base.DayCastleReached.TryGetValue(c, out int dd) ? dd.ToString() : "never";
                sb.AppendLine("| " + r.Cohort.Name + " | " + r.Policy.Name + " | " + r.Result.PotionsBought + " | " + N(r.Result.GemsEarned) + " | " + N(r.Result.GemsSpent) + " | " + r.Result.Base.StaminaBlockedDays + " | " + Day(20) + " | " + Day(29) + " | " + Day(30) + " |");
            }
            sb.AppendLine();
            return sb.ToString();
        }

        private static List<CohortStaminaRow> _cohortRows;

        public static string RenderStamina(IList<StaminaRow> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Stamina sensitivity (CR-133, policy fixed in CR-134): regular cohort, perfect attendance, BS-53 package with carryover");
            sb.AppendLine();
            sb.AppendLine("Energy Potion: +" + ShopStaminaCatalog.StaminaGrantPerPotion + " Stamina, Gem ladder " + string.Join(" / ", ShopStaminaCatalog.GemCosts) + ", at most " + ShopStaminaCatalog.MaxPurchasesPerRollingDay + " per rolling 24 h (the real catalog). A potion is bought when Stamina is below " + LowStamina +
                " (less than the next session needs), inside the policy's allowance, and only from the Gems the player earned in the run (campaign first clears); no Gems are bought.");
            sb.AppendLine();
            sb.AppendLine("| Potion use | Expedition / Frontier per claim | Potions | Gems earned | Gems spent | Expedition Materials / day | Campaign Materials / day | Extra campaign + Expedition Materials / day vs no potions | Castle 20 | Castle 29 | Castle at day 180 |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
            foreach (StaminaRow r in rows)
            {
                StaminaRow baseline = null;
                foreach (StaminaRow o in rows) if (o.Policy.DailyMax == 0 && o.ExpeditionMaterials == r.ExpeditionMaterials) { baseline = o; break; }
                double extra = baseline == null ? 0 : (r.ExpeditionPerDay + r.CampaignPerDay) - (baseline.ExpeditionPerDay + baseline.CampaignPerDay);
                string Day(int c) => r.Result.Base.DayCastleReached.TryGetValue(c, out int dd) ? dd.ToString() : "never";
                sb.AppendLine("| " + r.Policy.Name + " | " + r.ExpeditionMaterials + " | " + r.Result.PotionsBought + " | " + N(r.Result.GemsEarned) + " | " + N(r.Result.GemsSpent) + " | " + r.ExpeditionPerDay.ToString("N0", CultureInfo.InvariantCulture) + " | " + r.CampaignPerDay.ToString("N0", CultureInfo.InvariantCulture) + " | " +
                    (extra >= 0 ? "+" : "") + extra.ToString("N0", CultureInfo.InvariantCulture) + " | " + Day(20) + " | " + Day(29) + " | " + r.Result.Base.LevelsAt[ProgressionSimulation.Days][0] + " |");
            }
            sb.AppendLine();
            return sb.ToString();
        }

        // ---------------------------------------------------------------- CR-135: option C and its variants
        public static readonly string[] OptionCCohortPrefixes = { "regular, perfect", "heavy", "casual", "regular, misses 2", "weekend-only" };
        public static readonly int[] OptionCDays = { 30, 60, 90, 120, 150, 180 };

        public static List<Result> OptionCRuns()
        {
            var runs = new List<Result>();
            foreach (RuleSet rs in new[] { RuleSet.OptionC(), RuleSet.OptionC2(), RuleSet.OptionC3() })
                foreach (string prefix in OptionCCohortPrefixes)
                    foreach (Cohort c in Cohorts) if (c.Name.StartsWith(prefix)) { runs.Add(Run(c, rs)); break; }
            return runs;
        }

        public static string RenderOptionC(IList<Result> runs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Option C");
            sb.AppendLine();
            sb.AppendLine("C = Circuit 800 x 3 with carryover (ceiling 6 x 800), login 100, quests 100 x 3, campaign chapters 2-18 = 50 per first-clear stage, Expedition / Frontier 200 (unchanged). C2 = C with the Circuit at 1,000. C3 = C with login 150 and campaign 75. Cohorts: regular, heavy, casual, 2-days-missed, weekend-only; 180 days. A documented override on the real code, as above; no production constant changes.");
            sb.AppendLine();
            foreach (Result r in runs)
            {
                ProgressionSimulation.Result b = r.Base;
                sb.AppendLine("### " + r.Rules.Label + " / " + r.Cohort.Name);
                sb.AppendLine();
                sb.AppendLine("| Day | " + string.Join(" | ", Array.ConvertAll(OptionCDays, d => d.ToString())) + " |");
                sb.AppendLine("|---|" + string.Concat(Array.ConvertAll(OptionCDays, d => "---|")));
                var row = new List<string>();
                foreach (int d in OptionCDays) { int[] l = b.LevelsAt[d]; row.Add(l[0] + " / " + l[1] + " / " + l[2]); }
                sb.AppendLine("| Castle / Barracks / Gate | " + string.Join(" | ", row) + " |");
                sb.AppendLine();
                string Day(int c) => b.DayCastleReached.TryGetValue(c, out int dd) ? "day " + dd : "not reached";
                long all = 0; foreach (long v in r.BySource.Values) all += v;
                sb.AppendLine("Castle 20: " + Day(20) + ". Castle 29: " + Day(29) + ". Castle 30: " + Day(30) + ". Castle + Barracks + Gate all at 30: " + (r.DayAllAt30 > 0 ? "day " + r.DayAllAt30 : "not reached in 180 days") + ".");
                sb.AppendLine();
                sb.AppendLine("Materials by source: " + string.Join(", ", Array.ConvertAll(SourceNames, s => s + " " + N(r.BySource[s]))) + ". Total " + N(all) + ". Circuit share " + (r.CircuitShare * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%. Materials-blocked days: " + b.IdleDays["materials"] + " (gold " + b.IdleDays["gold"] + ", timer " + b.IdleDays["timer"] + ", interlock " + b.IdleDays["interlock"] + ", gate-castle floor " + b.IdleDays["gate-castle floor"] + "; absent " + r.AbsentDays + ").");
                sb.AppendLine();
            }
            sb.AppendLine("### Side by side");
            sb.AppendLine();
            sb.AppendLine("| Rule set | Cohort | Castle 20 | Castle 29 | Castle 30 | All three at 30 | Materials earned | Circuit share | Materials-blocked days |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|");
            foreach (Result r in runs)
            {
                string Day(int c) => r.Base.DayCastleReached.TryGetValue(c, out int dd) ? dd.ToString() : "never";
                long all = 0; foreach (long v in r.BySource.Values) all += v;
                sb.AppendLine("| " + r.Rules.Label + " | " + r.Cohort.Name + " | " + Day(20) + " | " + Day(29) + " | " + Day(30) + " | " + (r.DayAllAt30 > 0 ? r.DayAllAt30.ToString() : "never") + " | " + N(all) + " | " + (r.CircuitShare * 100).ToString("0.0", CultureInfo.InvariantCulture) + "% | " + r.Base.IdleDays["materials"] + " |");
            }
            sb.AppendLine();
            return sb.ToString();
        }

        public static string Render(IList<Result> results, IList<StaminaRow> stamina, IList<Result> optionC)
        {
            string text = Render(results, stamina);
            return optionC == null || optionC.Count == 0 ? text : text + RenderOptionC(optionC);
        }

        public static string Render(IList<Result> results, IList<StaminaRow> stamina)
        {
            string text = Render(results);
            if (stamina == null || stamina.Count == 0) return text;
            if (_cohortRows == null) _cohortRows = StaminaByCohort();
            return text + RenderStamina(stamina) + RenderStaminaByCohort(_cohortRows);
        }

        public static string Render(IList<Result> results)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Progression simulation, BS-53 cohorts (CR-132), generated by ProgressionSimulationBs53Tests");
            sb.AppendLine();
            sb.AppendLine("Generated in-engine (real two-slot construction service, costs, timers, interlock, Gate floors, campaign stages, login and quest services; only Castle / Barracks / Gate upgrade; 180 days; two sessions a day; campaign first, then Expedition for Stamina; no passive Stamina). Regenerate with `ProgressionSimulationBs53Tests.WriteTheReport`.");
            sb.AppendLine("Rule sets: **current rules** (Circuit 1,200 x 3, ceiling 3,600, no carryover); **BS-53 package** as a documented override (Circuit 800, Expedition / Frontier 700, login 100, quests 100 x 3, campaign chapters 2-18 = 50 per first-clear stage) with carryover (a trial is valid 7 UTC days, bank cap 21, at most 6 a day, oldest first; the Circuit ceiling is 6 x 800); and the same package without carryover.");
            sb.AppendLine("A missed day issues its Circuit trials but nothing else happens. Cohorts that play 3 trials claim up to 6 a day when the bank has them; the casual cohort claims 2.");
            sb.AppendLine();
            foreach (Result r in results)
            {
                ProgressionSimulation.Result b = r.Base;
                sb.AppendLine("## " + r.Cohort.Name + " / " + r.Rules.Label);
                sb.AppendLine();
                sb.AppendLine("| Day | " + string.Join(" | ", Array.ConvertAll(ProgressionSimulation.ReportDays, d => d.ToString())) + " |");
                sb.AppendLine("|---|" + string.Concat(Array.ConvertAll(ProgressionSimulation.ReportDays, d => "---|")));
                var row = new List<string>();
                foreach (int d in ProgressionSimulation.ReportDays) { int[] l = b.LevelsAt[d]; row.Add(l[0] + " / " + l[1] + " / " + l[2]); }
                sb.AppendLine("| Castle / Barracks / Gate | " + string.Join(" | ", row) + " |");
                sb.AppendLine();
                string Day(int c) => b.DayCastleReached.TryGetValue(c, out int dd) ? "day " + dd : "not reached";
                sb.AppendLine("Castle 20: " + Day(20) + ". Castle 29: " + Day(29) + ". Castle 30: " + Day(30) + ".");
                sb.AppendLine();
                long all = 0; foreach (long v in r.BySource.Values) all += v;
                sb.AppendLine("Cumulative Materials earned by source (180 days): " + string.Join(", ", Array.ConvertAll(SourceNames, s => s + " " + N(r.BySource[s]))) + ". Total " + N(all) + ". Circuit share " + (r.CircuitShare * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%. Spent " + N(b.MaterialsSpent) + ". Gold earned " + N(b.GoldEarned) + ", spent " + N(b.GoldSpent) + ".");
                sb.AppendLine();
                sb.AppendLine("Circuit trials claimed: " + r.TrialsClaimed + ". Days absent: " + r.AbsentDays + ".");
                sb.AppendLine();
                sb.AppendLine("Blocked days (a slot sat free at the end of a day the player was present; a day can have several causes): " +
                    string.Join(", ", Array.ConvertAll(ProgressionSimulation.Reasons, k => k + " " + b.IdleDays[k])) + "; absent " + r.AbsentDays + "; a win lost to the Gate " + b.StageBlockedDays + "; to Stamina " + b.StaminaBlockedDays + ". Idle slot days " + b.IdleSlotDays + ", longest stretch " + b.LongestIdleStretch + " days.");
                sb.AppendLine();
            }
            AppendComparison(sb, results);
            return sb.ToString();
        }

        private static void AppendComparison(StringBuilder sb, IList<Result> results)
        {
            sb.AppendLine("## Side by side");
            sb.AppendLine();
            sb.AppendLine("| Cohort | Rule set | Castle 20 | Castle 29 | Castle at day 180 | Materials earned | Circuit share |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|");
            foreach (Result r in results)
            {
                string Day(int c) => r.Base.DayCastleReached.TryGetValue(c, out int dd) ? dd.ToString() : "never";
                long all = 0; foreach (long v in r.BySource.Values) all += v;
                sb.AppendLine("| " + r.Cohort.Name + " | " + r.Rules.Label + " | " + Day(20) + " | " + Day(29) + " | " + r.Base.LevelsAt[ProgressionSimulation.Days][0] + " | " + N(all) + " | " + (r.CircuitShare * 100).ToString("0.0", CultureInfo.InvariantCulture) + "% |");
            }
            sb.AppendLine();
        }
    }
}
