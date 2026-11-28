using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P1798 (skill power, staged board, real wins per day) and P1804 (three-minute levers). Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static readonly int[] BsSkillScalar = { 1, 2, 3, 5, 7 };
        private static readonly int[] BsStrategistResource = { 1, 2, 3, 5, 7 };
        private static readonly int[] BsPerfectEnergy = { 2, 4, 6, 9, 12 };
        private static readonly int[] BsAshScalar = { 1, 2, 3, 4, 6 };

        private static Dictionary<string, int[]> SkillTable()
        {
            CardSkillCatalog.Scalar("HexSparkDamage", 1);
            FieldInfo f = typeof(CardSkillCatalog).GetField("_scalars", BindingFlags.NonPublic | BindingFlags.Static);
            return (Dictionary<string, int[]>)f.GetValue(null);
        }

        private static Dictionary<string, int[]> ApplyBsScalars()
        {
            Dictionary<string, int[]> t = SkillTable();
            var saved = t.ToDictionary(kv => kv.Key, kv => (int[])kv.Value.Clone());
            t["HexSparkDamage"] = (int[])BsSkillScalar.Clone();
            t["ShieldDiscipline"] = (int[])BsSkillScalar.Clone();
            t["BattleMend"] = (int[])BsSkillScalar.Clone();
            t["AshRebirth"] = (int[])BsAshScalar.Clone();
            t["StrategistDraw"] = new[] { 1, 1, 1, 1, 1 };     // the draw skills are replaced by the Resource / Energy gain implemented in the harness: neutralise the game's draw count
            t["PerfectBackDraw"] = new[] { 1, 1, 1, 1, 1 };
            return saved;
        }

        private static void RestoreScalars(Dictionary<string, int[]> saved)
        {
            if (saved == null) return;
            Dictionary<string, int[]> t = SkillTable();
            foreach (var kv in saved) t[kv.Key] = kv.Value;
        }

        private sealed class PCell
        {
            public string Name; public int N, Wins, Stalled, Within2, Fallbacks, Stars3, Stars2, CapHits; public double Act, Effect, StratSum, PerfSum; public int StratMax, PerfMax; public List<int> Life = new List<int>(); public double Casts; public Dictionary<string, double[]> SpellStats = new Dictionary<string, double[]>(); public Dictionary<string, double[]> V2 = new Dictionary<string, double[]>(); public double Overflow, Siege, Extra; public double UnitHpLost, StartHp, BothEmpty, UnitDmgShareNum, UnitDmgShareDen, PerClashLossNum;
            public double Clashes, Seconds, Watchable, EmptyBoard, Hp, PDeployed, EDeployed, UnitsEnd, AvatarFrac, EnemyUnitsEnd;
            public double Win => N == 0 ? 0 : (double)Wins / N;
            public double Avg(double v) => N == 0 ? 0 : v / N;
        }

        private static string Pc(double v) => (100.0 * v).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        private static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static double Ci95(double p1, int n1, double p2, int n2) => 1.96 * Math.Sqrt(p1 * (1 - p1) / Math.Max(1, n1) + p2 * (1 - p2) / Math.Max(1, n2));

        private (int hp, bool fallback) Calib(List<Card> pool, ProfileConfig profile, int ch, MatchSetup template, int seed, int target, int tierHp, Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> knobs, int fallbackMode = 0)
        {
            int fallbackHp = tierHp * (ch <= 1 ? 3 : 5);
            int ceil = tierHp * 30;
            MatchSetup probe = template.Clone(); probe.EnemyAvatarHp = 100000; probe.CaptureSnapshot = false;
            var (pk, ek) = knobs(8, true);
            MatchRecord pr = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, probe);
            if (pr == null || pr.PlayerDeployed + pr.EnemyDeployed == 0) return (fallbackHp, true);
            double output = (pr.EnemyAvatarMax - pr.EnemyAvatarEnd) / (double)Math.Max(1, pr.Ticks);
            if (output <= 0 || pr.Ticks < 3) return (fallbackHp, true);
            int hp0 = Math.Max(tierHp, Math.Min(ceil, (int)Math.Round(target * output)));
            var (rk, re) = knobs(28, false);
            MatchSetup dry = template.Clone(); dry.EnemyAvatarHp = hp0; dry.CaptureSnapshot = false;
            MatchRecord run = BattleRedesignScenarioRunner.PlayOne(pool, profile, rk, re, seed, NewController, Dispose, dry);
            if (run == null) return (fallbackHp, true);
            if (!run.PlayerWon) return (fallbackMode == 1 ? tierHp : fallbackMode == 2 ? Math.Max(tierHp, (int)Math.Round(hp0 * 0.5)) : fallbackHp, true);   // P2071: 0 = 3 x tier HP (today), 1 = 1.0 x tier HP (BS P2048), 2 = max(floor, round(hp0 x 0.5)) (CR P2049)
            double fct = Math.Max(0.5, Math.Min(2.0, target / (double)Math.Max(1, run.Ticks)));
            return (Math.Max(tierHp, Math.Min(ceil, (int)Math.Round(hp0 * fct))), false);
        }

        private void Accumulate(PCell cell, MatchRecord r, int hp, bool fb, int target)
        {
            cell.N++; if (r.PlayerWon) cell.Wins++;
            cell.Clashes += r.Ticks; cell.Seconds += 3.5 * r.ActiveLaneSumMin1; cell.Watchable += r.Watchable; cell.EmptyBoard += r.EmptyBoardClashes;
            cell.Hp += hp; if (fb) cell.Fallbacks++;
            cell.PDeployed += r.PlayerDeployed; cell.EDeployed += r.EnemyDeployed;
            cell.UnitsEnd += r.PlayerUnitsEnd; cell.EnemyUnitsEnd += r.EnemyUnitsEnd;
            cell.AvatarFrac += r.PlayerAvatarMax > 0 ? r.PlayerAvatarEnd / (double)r.PlayerAvatarMax : 0;
            if (Math.Abs(r.Ticks - target) <= 2) cell.Within2++;
            if (r.LongestStall >= 3) cell.Stalled++;
            cell.Act += r.SkillActivations; cell.Effect += r.SkillEffect; cell.StratSum += r.StrategistGain; cell.PerfSum += r.PerfectGain; cell.StratMax = Math.Max(cell.StratMax, r.StrategistGain); cell.PerfMax = Math.Max(cell.PerfMax, r.PerfectGain);
            cell.UnitHpLost += r.PlayerUnitHpLost + r.EnemyUnitHpLost; cell.StartHp += r.PlayerStartHp + r.EnemyStartHp; cell.BothEmpty += r.BothEmptyClashes; cell.UnitDmgShareNum += r.PlayerUnitHpLost + r.EnemyUnitHpLost; cell.UnitDmgShareDen += r.PlayerUnitHpLost + r.EnemyUnitHpLost + r.OverflowAvatarHp + r.SiegeAvatarHp; cell.PerClashLossNum += r.Ticks <= 0 || r.PlayerStartHp + r.EnemyStartHp <= 0 ? 0 : (r.PlayerUnitHpLost + r.EnemyUnitHpLost) / (double)r.Ticks / (r.PlayerStartHp + r.EnemyStartHp);
            cell.Casts += r.PlayerCasts;
            foreach (var kv in r.V2) { if (!cell.V2.TryGetValue(kv.Key, out double[] a4)) cell.V2[kv.Key] = a4 = new double[4]; for (int i = 0; i < 4; i++) a4[i] += kv.Value[i]; }
            bool firstSeen = false;
            foreach (CastEvent ce in r.Casts)
            {
                if (!ce.Player || ce.SpellId == null) continue;
                if (!cell.SpellStats.TryGetValue(ce.SpellId, out double[] st)) cell.SpellStats[ce.SpellId] = st = new double[7];
                st[0]++; st[1] += ce.UnitsKilled; st[3] += ce.UnitHp;
                if (ScenarioSpell.IsDamage(ce.Effect) && ce.UnitsBefore > 0 && ce.UnitsKilled >= ce.UnitsBefore) st[2]++;
                if (!firstSeen) { firstSeen = true; st[4]++; st[5] += ce.UnitsKilled; st[6] += ce.UnitHp; }
            }

            cell.Life.AddRange(r.UnitLifetimes); cell.Overflow += r.OverflowAvatarHp; cell.Siege += r.SiegeAvatarHp; cell.Extra += r.PlayerDeployed + r.Reinforcements;
            if (r.Ticks >= BattleRules.AdaptiveHardCap && r.End != EndKind.Ko && r.End != EndKind.BothKo) cell.CapHits++;
            int stars = AdaptiveEnemyHp.Stars(r.PlayerWon, r.Ticks, target);
            if (stars >= 3) cell.Stars3++; if (stars >= 2) cell.Stars2++;
        }

        // ------------------------------------------------------------------ P1798 part 1: skill power
        [Test]
        public void P1798_WritesTheSkillPowerReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 24, mseeds = 60;
            var kinds = new (string name, int lo, int hi)[] { ("starter (R1-R3)", 1, 3), ("mid (R2-R4)", 2, 4), ("strong (R4-R5)", 4, 5) };
            var stages = new (string id, int ch, bool boss, int kind)[] { ("1-6", 1, false, 0), ("2-10", 2, false, 1), ("3-30", 3, true, 2) };
            // cells: key = stage|arch|skill
            var adaptive = new Dictionary<string, PCell>(); var fixedHp = new Dictionary<string, PCell>();
            var noX = new Dictionary<string, (int w, int n)>();
            var mirror = new Dictionary<string, (int w, int n, double ticks)>();
            Dictionary<string, int[]> saved = null;
            try
            {
                saved = ApplyBsScalars();
                ReleaseFlags.SetCardSkillsForTests(true);
                BattleRules.SetAdaptiveLength(true);
                foreach (var st in stages)
                {
                    ProfileConfig profile = P1631Profile("starter", st.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    CampaignStageData stage = CampaignMapPresenter.GetStageForTests(st.id);
                    Func<List<Card>, System.Random, List<Card>> enemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds);
                    var kind = kinds[st.kind];
                    List<Card> range = pool.Where(c => !c.Retired && c.Rarity >= kind.lo && c.Rarity <= kind.hi).ToList();
                    int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, st.id);
                    foreach (string arch in SkillArchetypes)
                    {
                        List<Card> archCards = range.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                        if (archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (kind.lo + kind.hi) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
                        Func<List<Card>, System.Random, List<Card>> archDeck = (p, r) =>
                        {
                            var chosen = archCards.OrderBy(_ => r.Next()).Take(10).ToList();
                            chosen.AddRange(range.Where(c => !archCards.Contains(c) && !chosen.Contains(c)).OrderBy(_ => r.Next()).Take(10 - chosen.Count));
                            return chosen;
                        };
                        foreach (int k in new[] { 1, 5 })
                        {
                            string key = st.id + "|" + arch + "|" + k;
                            var ad = new PCell { Name = key }; var fx = new PCell { Name = key };
                            int level = k;
                            MatchSetup Setup(int hp, bool capture) => new MatchSetup
                            {
                                PlayerDeck = archDeck, EnemyDeck = enemyDeck, PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = 1,
                                PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), EnemySkillLevel = st.ch, CaptureSnapshot = capture, StageId = st.id, IsBoss = st.boss,
                                StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy,
                            };
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                            {
                                var (ppk, pek) = P1631Knobs(st.id, st.ch, 1, false);
                                MatchRecord cap = BattleRedesignScenarioRunner.PlayOne(pool, profile, ppk, pek, seed, NewController, Dispose, Setup(100000, true));
                                if (cap?.Snapshot == null) continue;
                                AdaptiveEnemyHp.Result res = AdaptiveEnemyHp.Compute(cap.Snapshot);
                                var (a1, a2) = P1631Knobs(st.id, st.ch, 28, false); a1.EmptyBoardRamp = true;
                                MatchRecord r1 = BattleRedesignScenarioRunner.PlayOne(pool, profile, a1, a2, seed, NewController, Dispose, Setup(res.EnemyMaxHp, false));
                                if (r1 != null) Accumulate(ad, r1, res.EnemyMaxHp, res.UsedFallback, cap.Snapshot.TargetTicks);
                                var (b1, b2) = P1631Knobs(st.id, st.ch, 28, false); b1.EmptyBoardRamp = true;
                                MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, profile, b1, b2, seed, NewController, Dispose, Setup(tierHp, false));
                                if (r2 != null) Accumulate(fx, r2, tierHp, false, cap.Snapshot.TargetTicks);
                            }

                            adaptive[key] = ad; fixedHp[key] = fx;
                        }

                        // mandatory test (fixed authored HP, every card at skill 5): a deck without the archetype vs the average deck
                        Func<List<Card>, System.Random, List<Card>> noDeck = (p, r) => range.Where(c => !archCards.Contains(c)).OrderBy(_ => r.Next()).Take(10).ToList();
                        Func<List<Card>, System.Random, List<Card>> avgDeck = (p, r) => range.OrderBy(_ => r.Next()).Take(10).ToList();
                        int wNo = 0, nNo = 0, wAv = 0, nAv = 0;
                        foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                        {
                            foreach (bool no in new[] { true, false })
                            {
                                var (q1, q2) = P1631Knobs(st.id, st.ch, 28, false); q1.EmptyBoardRamp = true;
                                var su = new MatchSetup { PlayerDeck = no ? noDeck : avgDeck, EnemyDeck = enemyDeck, PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = tierHp, PlayerFormation = 1, PlayerCardLevels = id => (100, 5), EnemySkillLevel = st.ch, StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy };
                                MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, q1, q2, seed, NewController, Dispose, su);
                                if (r == null) continue;
                                if (no) { nNo++; if (r.PlayerWon) wNo++; } else { nAv++; if (r.PlayerWon) wAv++; }
                            }
                        }

                        noX[st.id + "|" + arch + "|avg"] = (wAv, nAv);
                        noX[st.id + "|" + arch] = (wNo, nNo);
                    }
                }

                // mirror power test: tested deck (archetype-heavy, skill k on the archetype) vs a RANDOM deck of the same kind, all skill 1, equal Avatar HP and economy, chapter-2 band
                ProfileConfig mp = P1631Profile("starter", 2);
                var mEmpire = new PlayerEmpireData(); mEmpire.SetLevelsForTesting(mp.AvatarLevel, mp.CastleLevel, barracksLevel: 25); mEmpire.InitializeTCGModifiers();
                foreach (var kind in kinds)
                {
                    List<Card> range = pool.Where(c => !c.Retired && c.Rarity >= kind.lo && c.Rarity <= kind.hi).ToList();
                    foreach (string arch in SkillArchetypes)
                    {
                        List<Card> archCards = range.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                        if (archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (kind.lo + kind.hi) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
                        foreach (int k in new[] { 1, 3, 5 })
                        {
                            int level = k, wins = 0, n = 0; double ticks = 0;
                            foreach (int seed in BattleRedesignScenarioRunner.Seeds(mseeds))
                            {
                                var setup = new MatchSetup
                                {
                                    PlayerDeck = (p, r) => { var ch = archCards.OrderBy(_ => r.Next()).Take(10).ToList(); ch.AddRange(range.Where(c => !archCards.Contains(c) && !ch.Contains(c)).OrderBy(_ => r.Next()).Take(10 - ch.Count)); return ch; },
                                    EnemyDeck = (p, r) => range.OrderBy(_ => r.Next()).Take(10).ToList(),
                                    PlayerAvatarHp = mEmpire.StartingAvatarHealth, EnemyAvatarHp = mEmpire.StartingAvatarHealth, SymmetricDeploy = true, PlayerFormation = 0,
                                    PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), EnemySkillLevel = 1,
                                    StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy,
                                };
                                var (pk, ek) = P1631Knobs("2-10", 2, 28, false); pk.EmptyBoardRamp = true;
                                MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, mp, pk, ek, seed, NewController, Dispose, setup);
                                if (r2 == null) continue;
                                n++; ticks += r2.Ticks; if (r2.PlayerWon) wins++;
                            }

                            mirror[kind.name + "|" + arch + "|" + k] = (wins, n, ticks);
                        }
                    }
                }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            var doc = new StringBuilder();
            doc.AppendLine("# P1798 part 1 - skill power with BS draft v7 scalars");
            doc.AppendLine();
            doc.AppendLine("Generated by `BattleRedesignV2Tests.P1798_WritesTheSkillPowerReport` (test code only, branch `vs/battle-sim-v2`). Real `BattleController`, `LaneBattleResolver`, `CardSkillCatalog` and the real `AdaptiveEnemyHp.Compute`; `ReleaseFlags.SetCardSkillsForTests(true)`.");
            doc.AppendLine();
            doc.AppendLine("**What the TEST harness does (cr-1733 has none of this):** the scalar table is overwritten in memory (reflection on `CardSkillCatalog._scalars`, restored afterwards): Hex, Shield, Mend = 1/2/3/5/7; Ash = 1/2/3/4/6; the two draw archetypes are set to draw 1 (neutral) and replaced by gains coded in `BattleRedesignScenarioRunner`: **Strategist** - on the FIRST play of a StrategistDraw-archetype card per battle the player's Resource rises by 1/2/3/5/7 (skill level of that card; capped at the Resource cap; applied right after the card is paid for, so it can fund the next deployment at the formation); **Perfect** - the first time a PerfectBackDraw-archetype unit stands in the Back lane (at the formation or at a reinforcement window) the player's Energy rises by 2/4/6/9/12. Card level 100 on every card, so the card level never caps a skill. Enemy skill level = its chapter (1-3).");
            doc.AppendLine();
            doc.AppendLine("Decks: 10 cards carrying as many cards of the tested archetype as the rarity kind has (up to 10), the rest fillers of other archetypes; the tested skill level (1 or 5) on every card of that archetype, every other card at skill 1. Kind per chapter: stage 1-6 starter (R1-R3), 2-10 mid (R2-R4), 3-30 strong (R4-R5). Formation = production AUTO. " + seeds + " seeds per cell. (a) adaptive = the real `AdaptiveEnemyHp.Compute` HP recomputed for each skill level; (b) FIXED = the stage's authored tier HP (`SoloAIScalingSystem.TierHpForStage`), the same at skill 1 and 5.");
            doc.AppendLine();
            foreach (var view in new[] { ("(a) ADAPTIVE enemy HP", adaptive), ("(b) FIXED authored enemy HP", fixedHp) })
            {
                doc.AppendLine("## " + view.Item1);
                doc.AppendLine();
                doc.AppendLine("| stage | archetype | win skill 1 | win skill 5 | delta (points, 95% CI) | units alive at end 1 / 5 | Avatar HP left 1 / 5 | 3-star rate 1 / 5 | 2+ star rate 1 / 5 | avg clashes 1 / 5 |");
                doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
                foreach (var st in stages)
                    foreach (string arch in SkillArchetypes)
                    {
                        PCell c1 = view.Item2[st.id + "|" + arch + "|1"], c5 = view.Item2[st.id + "|" + arch + "|5"];
                        double d = c5.Win - c1.Win;
                        doc.AppendLine($"| {st.id} | {arch} | {Pc(c1.Win)} | {Pc(c5.Win)} | {100 * d:+0.0;-0.0} (+-{100 * Ci95(c1.Win, c1.N, c5.Win, c5.N):0.0}) | {F1(c1.Avg(c1.UnitsEnd))} / {F1(c5.Avg(c5.UnitsEnd))} | {Pc(c1.Avg(c1.AvatarFrac))} / {Pc(c5.Avg(c5.AvatarFrac))} | {Pc(c1.Avg(c1.Stars3))} / {Pc(c5.Avg(c5.Stars3))} | {Pc(c1.Avg(c1.Stars2))} / {Pc(c5.Avg(c5.Stars2))} | {F1(c1.Avg(c1.Clashes))} / {F1(c5.Avg(c5.Clashes))} |");
                    }

                doc.AppendLine();
                doc.AppendLine("Pooled over the six archetypes: " + string.Join("; ", stages.Select(st =>
                {
                    double w1 = SkillArchetypes.Average(a => view.Item2[st.id + "|" + a + "|1"].Win), w5 = SkillArchetypes.Average(a => view.Item2[st.id + "|" + a + "|5"].Win);
                    double s1 = SkillArchetypes.Average(a => view.Item2[st.id + "|" + a + "|1"].Avg(view.Item2[st.id + "|" + a + "|1"].Stars3)), s5 = SkillArchetypes.Average(a => view.Item2[st.id + "|" + a + "|5"].Avg(view.Item2[st.id + "|" + a + "|5"].Stars3));
                    return $"{st.id}: win {Pc(w1)} -> {Pc(w5)} ({100 * (w5 - w1):+0.0;-0.0} points), 3-star {Pc(s1)} -> {Pc(s5)} ({100 * (s5 - s1):+0.0;-0.0} points)";
                })) + ".");
                doc.AppendLine();
            }

            doc.AppendLine("## (c) Mirror tests (equal economy, equal Avatar HP, random same-kind opponent at skill 1)");
            doc.AppendLine();
            doc.AppendLine("Chapter-2 band (Avatar 35 / Castle 7), cap 28, " + mseeds + " seeds per kind and skill. 50% = equal power.");
            doc.AppendLine();
            doc.AppendLine("| archetype | skill 1 | skill 3 | skill 5 | delta 5 - 1 (95% CI) | delta by kind (starter / mid / strong) | avg clashes 1 / 5 | within +8..+15 |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|");
            var mirrorPass = new Dictionary<string, bool>();
            foreach (string arch in SkillArchetypes)
            {
                double W(int k) { int w = 0, n = 0; foreach (var kd in kinds) { var m = mirror[kd.name + "|" + arch + "|" + k]; w += m.w; n += m.n; } return n == 0 ? 0 : (double)w / n; }
                int N(int k) => kinds.Sum(kd => mirror[kd.name + "|" + arch + "|" + k].n);
                double T(int k) { double t = 0; int n = 0; foreach (var kd in kinds) { var m = mirror[kd.name + "|" + arch + "|" + k]; t += m.ticks; n += m.n; } return n == 0 ? 0 : t / n; }
                double d = W(5) - W(1); bool inBand = d >= 0.08 && d <= 0.15; mirrorPass[arch] = inBand;
                string byKind = string.Join(" / ", kinds.Select(kd => { var a = mirror[kd.name + "|" + arch + "|1"]; var b = mirror[kd.name + "|" + arch + "|5"]; return (100.0 * (b.w / (double)Math.Max(1, b.n) - a.w / (double)Math.Max(1, a.n))).ToString("+0;-0"); }));
                doc.AppendLine($"| {arch} | {Pc(W(1))} | {Pc(W(3))} | {Pc(W(5))} | {100 * d:+0.0;-0.0} points (+-{100 * Ci95(W(1), N(1), W(5), N(5)):0.0}) | {byKind} | {F1(T(1))} / {F1(T(5))} | {(inBand ? "YES" : d > 0.15 ? "NO, over 15" : "NO, under 8")} |");
            }

            doc.AppendLine();
            doc.AppendLine("## (d) No archetype mandatory (fixed authored HP, all cards at skill 5; deck WITHOUT the archetype vs the average deck of the kind)");
            doc.AppendLine();
            doc.AppendLine("| stage | archetype | without the archetype | average deck | ratio | passes (>= 90%) |");
            doc.AppendLine("|---|---|---|---|---|---|");
            foreach (var st in stages)
                foreach (string arch in SkillArchetypes)
                {
                    var no = noX[st.id + "|" + arch]; var av = noX[st.id + "|" + arch + "|avg"];
                    double a = no.n == 0 ? 0 : (double)no.w / no.n, b = av.n == 0 ? 0 : (double)av.w / av.n; double ratio = b <= 0 ? 1 : a / b;
                    doc.AppendLine($"| {st.id} | {arch} | {Pc(a)} | {Pc(b)} | {Pc(ratio)} | {(ratio >= 0.9 ? "PASS" : "FAIL")} |");
                }

            doc.AppendLine();
            doc.AppendLine("## Verdicts");
            doc.AppendLine();
            doc.AppendLine("Mirror delta inside +8..+15: " + string.Join(", ", SkillArchetypes.Select(a => a + " " + (mirrorPass[a] ? "YES" : "NO"))) + ".");
            File.WriteAllText(DocPath("SKILL_POWER_P1798_2026-11-18.md"), doc.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ shared lever machinery (P1798 part 2 and P1804)
        private sealed class Lever
        {
            public string Name; public double AtkScale, FracDmg; public double Overkill = 1.0; public double HpMult = 1.0; public int[] Windows; public bool Cadence; public int Waves;
        }

        private static readonly Lever[] NoLever = { new Lever { Name = "today (shipped)" } };

        private Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> LeverKnobs(string id, int ch, Lever lv)
        {
            return (cap, noSiege) =>
            {
                var (pk, ek) = P1631Knobs(id, ch, cap, noSiege);
                pk.EmptyBoardRamp = true;
                foreach (ScenarioKnobs k in new[] { pk, ek })
                {
                    if (lv.HpMult > 1.0) k.HpPostMultiplier = lv.HpMult;
                    if (lv.AtkScale > 0 && lv.AtkScale < 1) k.AtkScale = lv.AtkScale;
                    if (lv.FracDmg > 0 && lv.FracDmg < 1) k.FracDamage = lv.FracDmg;
                    if (lv.Overkill < 1.0) k.OverkillFactor = lv.Overkill;
                    if (lv.Windows != null) k.ReinforcementWindows = lv.Windows;
                    if (lv.Cadence) { k.EarliestCastCompleted = 3; k.MaxCastsPerBattle = 6; }
                }

                return (pk, ek);
            };
        }

        private PCell RunCell(string name, List<Card> pool, ProfileConfig profile, string id, int ch, bool boss, MatchSetup template, Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> knobs, int seeds, int tierHp, int targetOverride = 0, int fallbackMode = 0)
        {
            var cell = new PCell { Name = name };
            int target = targetOverride > 0 ? targetOverride : AdaptiveEnemyHp.TargetTicks(id, boss);
            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
            {
                var (hp, fb) = Calib(pool, profile, ch, template, seed, target, tierHp, knobs, fallbackMode);
                MatchSetup fin = template.Clone(); fin.EnemyAvatarHp = hp;
                var (pk, ek) = knobs(28, false);
                MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, fin);
                if (r != null) Accumulate(cell, r, hp, fb, target);
            }

            return cell;
        }

        private MatchSetup StagedTemplate(string id, int ch, int cap, int enemyCap, Lever lv, PlayerEmpireData empire, Func<List<Card>, System.Random, List<Card>> playerDeck)
        {
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
            var t = new MatchSetup
            {
                PlayerDeck = playerDeck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, PlayerFormation = 4, StagedDeploy = true,
                PlayerSlotCap = cap, EnemySlotCap = enemyCap, EnemySkillLevel = ch,
            };
            if (lv != null && lv.Waves > 0) { t.WaveCount = lv.Waves; t.WaveDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds).OrderBy(_ => r.Next()).ToList(); }
            return t;
        }

        private static string CellRow(PCell c, int target)
        {
            double sec = c.Avg(c.Seconds), cl = c.Avg(c.Clashes);
            return $"{F1(cl)} | {F1(sec)} s | {F1(c.Avg(c.Watchable))} ({Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)}) | {F1(c.Avg(c.EmptyBoard))} | {Pc(c.Win)} | {Pc(c.Avg(c.Stalled))} | {Pc(c.Avg(c.Within2))} | {c.Fallbacks} | {F1(c.Avg(c.Hp))}";
        }

        // ------------------------------------------------------------------ P1798 part 2: staged board
        [Test]
        public void P1798_WritesTheStagedBoardReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 20;
            var stages = new (string id, int ch, bool boss)[] { ("1-1", 1, false), ("1-2", 1, false), ("1-3", 1, false), ("1-6", 1, false), ("2-10", 2, false) };
            var boards = new (string name, int cap)[] { ("3v3 (Avatar Lv1: 1 slot per lane)", 1), ("6v6 (Lv2: 2 slots)", 2), ("9v9 (Lv3: 3 slots = today)", 3) };
            var cells = new List<(string stage, string board, PCell cell, int target)>();
            try
            {
                BattleRules.SetAdaptiveLength(true);
                foreach (var st in stages)
                {
                    ProfileConfig profile = P1631Profile("starter", st.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, st.id);
                    Func<List<Card>, System.Random, List<Card>> deck = st.ch == 1 ? P1631Deck("starter", 1) : P1631Deck("mid", st.ch);
                    foreach (var b in boards)
                    {
                        MatchSetup t = StagedTemplate(st.id, st.ch, b.cap, b.cap, null, empire, deck);
                        PCell c = RunCell(st.id + "|" + b.name, pool, profile, st.id, st.ch, st.boss, t, LeverKnobs(st.id, st.ch, NoLever[0]), seeds, tierHp);
                        cells.Add((st.id, b.name, c, AdaptiveEnemyHp.TargetTicks(st.id, st.boss)));
                    }
                }
            }
            finally { BattleRules.SetAdaptiveLength(false); }

            var doc = new StringBuilder();
            doc.AppendLine("# P1798 part 2 - staged board (Avatar Lv1 = 3 slots, Lv2 = 6, Lv3 = 9)");
            doc.AppendLine();
            doc.AppendLine("Generated by `BattleRedesignV2Tests.P1798_WritesTheStagedBoardReport` (test code only). Slot cap per lane 1 / 2 / 3 applied to BOTH sides by the harness (`MatchSetup.PlayerSlotCap` / `EnemySlotCap`, a rarity 5+ card takes two slots as in the game, so it cannot stand on a 1-slot lane). Both sides deploy with the production AUTO rule honouring the cap (`AutoDeployCapped`, identical to `AutoFormation.Deploy` at cap 3), enemy deck = the stage's authored deck, so the enemy is deployed by AUTO and not by `SimpleAIOpponent`. Player deck: starter (R1-R3) in chapter 1, mid in chapter 2; chapter profiles as P1631 (Avatar 7 / Castle 3 for chapter 1, 35 / 7 for chapter 2; Resource at Avatar Lv1 would be lower: not modelled). Adaptive enemy HP = the same algorithm as the real one (probe 8 clashes at 100000 HP with the siege off, one calibration battle, one correction, floor = tier HP) re-implemented in the harness because the real `Compute` replays with `AutoFormation` and ignores the caps. Target clashes = `AdaptiveEnemyHp.TargetTicks`. Seconds = 3.5 s x (lanes that hold a living unit of either side, at least 1) summed over the clashes. Watchable = clashes where BOTH sides have a living unit at the start of the clash. " + seeds + " seeds per cell.");
            doc.AppendLine();
            doc.AppendLine("| stage | board | target clashes | player / enemy units deployed | avg clashes | avg seconds | watchable clashes (share) | empty-board clashes | player win | stall (>= 3 idle clashes) | within +-2 of target | fallbacks | avg enemy HP |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var c in cells)
                doc.AppendLine($"| {c.stage} | {c.board} | {c.target} | {F1(c.cell.Avg(c.cell.PDeployed))} / {F1(c.cell.Avg(c.cell.EDeployed))} | {CellRow(c.cell, c.target)} |");
            File.WriteAllText(DocPath("STAGED_BOARD_P1798_2026-11-18.md"), doc.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ P1798 part 3: wins per day and XP (arithmetic from code constants)
        [Test]
        public void P1798_WritesTheWinsPerDayReport()
        {
            var doc = new StringBuilder();
            doc.AppendLine("# P1798 part 3 - real wins per day and best-card XP");
            doc.AppendLine();
            doc.AppendLine("Constants read from code (no simulation): `GameBootstrap.CampaignStaminaCostPerAttempt = 1` (launch AND retry); `StaminaRegen.IntervalMinutes = 180` (+1 per 180 min = 8 per day, offline too, only below the cap); start stamina 100 = max (`PlayerProfile.stamina`, `maxStamina`; Academy research CS-01/CS-03 can add up to +10 cap); `DailyLoginQuestsService`: login table day 3 +15 Stamina, day 7 supply chest +10, other days 0 (mean (15 + 10) / 7 = 3.57 a day), `QuestStamina = 3` per daily quest x 3 quests = 9 a day; Expedition costs 10 Stamina per clear (`EmpireExpeditionOpenValues.StaminaCostPerClear`); Gems-for-Stamina potions are paid.");
            doc.AppendLine();
            double regen = 8.0, quests = 9.0, login = (15 + 10) / 7.0, income = regen + quests + login;
            doc.AppendLine($"Sustained Stamina income = {regen:0.0} regen + {quests:0.0} quests + {login:0.00} login = **{income:0.0} a day** (plus the opening stock of 100, which lasts days, not weeks).");
            doc.AppendLine();
            doc.AppendLine("| expedition clears a day (10 Stamina each) | Stamina left for campaign battles | battles a day (sustained) | wins a day at 100% win rate | wins a day at 85% win rate (retries cost a battle) | XP-paying wins (first 8) |");
            doc.AppendLine("|---|---|---|---|---|---|");
            foreach (int e in new[] { 0, 1, 2 })
            {
                double left = Math.Max(0, income - 10 * e);
                double w85 = left * 0.85;
                doc.AppendLine($"| {e} | {left:0.0} | {left:0.0} | {Math.Min(8, left):0.0} (of {left:0.0} possible) | {Math.Min(8, w85):0.0} (of {w85:0.0}) | {Math.Min(8, left):0.0} / {Math.Min(8, w85):0.0} |");
            }

            doc.AppendLine();
            doc.AppendLine("Reading: with no expedition the player can fight about 20 battles a day, so the 8-win XP cap, not Stamina, is the limit; with one expedition (10 Stamina) 10.6 battles remain, still enough for 8 wins at a normal win rate; with two expeditions a day about 0.6 battles remain: the campaign stalls. In the first days the 100 stock hides all of this.");
            doc.AppendLine();
            doc.AppendLine("### Best-card XP per day (cumulative XP to level L = 50 x L x (L - 1): Lv15 10,500; Lv25 30,000; Lv42 86,100)");
            doc.AppendLine();
            doc.AppendLine("Win XP is 5 per FIELDED card per win, first 8 wins a day (`card_xp_sources.json` rule as stated by BS). So ONE card earns 5 x 8 = 40 XP a day from battles, not 400: BS's 400 is the sum over the 10 fielded cards (5 x 8 x 10). Training: one action = 20 Gold -> 100 XP on a chosen card (P1736 model); the number of actions a day is limited by Gold and by the Barracks queue (VS measured 0.2-0.5 effective actions a day over 180 days because Gold went to construction first).");
            doc.AppendLine();
            doc.AppendLine("| XP source | best card XP a day | days to Lv15 | days to Lv25 | days to Lv42 |");
            doc.AppendLine("|---|---|---|---|---|");
            var rows = new (string, double)[]
            {
                ("BS draft v7 (500 a day)", 500), ("ceiling: 8 wins x 5 + 1 training action (100) every day", 140), ("VS measured, high end (85 a day)", 85), ("VS measured, low end (58 a day)", 58),
                ("ceiling x 4 beta multiplier (all XP)", 560), ("VS high end x 4", 340), ("VS low end x 4", 232), ("ceiling x 8 test multiplier", 1120),
            };
            foreach (var (n, xp) in rows)
                doc.AppendLine($"| {n} | {xp:0} | {10500 / xp:0.0} | {30000 / xp:0.0} | {86100 / xp:0.0} |");
            doc.AppendLine();
            doc.AppendLine("BS's 500 XP a day overstates the best card by 3.6x against the no-gold-limit ceiling (140) and 6-9x against the measured 58-85. Even the 4x beta multiplier on the measured range (232-340) gives Lv15 in 31-45 days, Lv25 in 88-129 days, Lv42 in 253-371 days.");
            File.WriteAllText(DocPath("WINS_PER_DAY_P1798_2026-11-18.md"), doc.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ P1804: three-minute levers
        [Test]
        public void P1804_WritesTheLeverReport()
        {
            List<Card> pool = LoadPool();
            const int seeds = 16;
            var stages = new (string id, int ch, bool boss)[] { ("1-6", 1, false), ("2-10", 2, false), ("3-1", 3, false), ("3-30", 3, true), ("1-12", 1, true), ("2-21", 2, true) };
            var levers = new[]
            {
                new Lever { Name = "today (shipped)" },
                new Lever { Name = "HP x1.5", HpMult = 1.5 }, new Lever { Name = "HP x2.0", HpMult = 2.0 },
                new Lever { Name = "windows 4,8,12,16,20,24", Windows = new[] { 4, 8, 12, 16, 20, 24 } },
                new Lever { Name = "cadence (first cast after clash 3, 6 casts a side)", Cadence = true },
                new Lever { Name = "2-wave (second enemy board after the first is wiped)", Waves = 1 },
                new Lever { Name = "HP x2.0 + windows + cadence", HpMult = 2.0, Windows = new[] { 4, 8, 12, 16, 20, 24 }, Cadence = true },
                new Lever { Name = "HP x1.5 + windows + cadence + 2-wave", HpMult = 1.5, Windows = new[] { 4, 8, 12, 16, 20, 24 }, Cadence = true, Waves = 1 },
            };
            var cells = new List<(string stage, string lever, PCell cell, int target)>();
            try
            {
                BattleRules.SetAdaptiveLength(true);
                foreach (var st in stages)
                {
                    ProfileConfig profile = P1631Profile("starter", st.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, st.id);
                    Func<List<Card>, System.Random, List<Card>> deck = st.ch == 1 ? P1631Deck("starter", 1) : P1631Deck("mid", st.ch);
                    foreach (Lever lv in levers)
                    {
                        MatchSetup t = StagedTemplate(st.id, st.ch, 3, 3, lv, empire, deck);
                        PCell c = RunCell(st.id + "|" + lv.Name, pool, profile, st.id, st.ch, st.boss, t, LeverKnobs(st.id, st.ch, lv), seeds, tierHp);
                        cells.Add((st.id + (st.boss ? " (boss)" : ""), lv.Name, c, AdaptiveEnemyHp.TargetTicks(st.id, st.boss)));
                    }
                }
            }
            finally { BattleRules.SetAdaptiveLength(false); }

            var doc = new StringBuilder();
            doc.AppendLine("# P1804 - BS draft v8 levers on the 9v9 board");
            doc.AppendLine();
            doc.AppendLine("Generated by `BattleRedesignV2Tests.P1804_WritesTheLeverReport` (test code only). 9v9 = slot cap 3 on both sides, both deployed with the capped production AUTO rule, enemy = the stage's authored deck, player deck starter (chapter 1) or mid (chapters 2-3), chapter profiles as P1631. Levers: HP multiplier = both sides' unit HP in battle (rounded half up, `HpPostMultiplier`); windows = the player's shipped Resource reinforcement (leftover Resource, player only, as shipped) offered at the listed clashes instead of 4 and 8; cadence = no cast before 3 completed clashes and at most 6 casts a side (`EarliestCastCompleted`, `MaxCastsPerBattle`); 2-wave = when the enemy board has no living unit and its Avatar stands, a second board (the same authored deck reshuffled, Resource 999, capped AUTO, same unit HP lever) is deployed before the clash. Adaptive enemy HP is re-calibrated for every lever (probe, one dry run, one correction, floor = tier HP). Seconds = 3.5 x active lanes per clash (a lane with a living unit of either side, at least 1 per clash). Watchable = both sides have a living unit when the clash starts. " + seeds + " seeds per cell.");
            doc.AppendLine();
            doc.AppendLine("| stage | lever | target | avg clashes | avg seconds | watchable clashes (share) | empty-board clashes | player win | stall | within +-2 of target | fallbacks | avg enemy HP |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var c in cells) doc.AppendLine($"| {c.stage} | {c.lever} | {c.target} | {CellRow(c.cell, c.target)} |");

            // tutorial 3v3 at fixed HP chosen so the target is 5-6 clashes
            doc.AppendLine();
            doc.AppendLine("## Tutorial 3v3 (BS draft: player warrior, bunny, forest; fixed authored HP)");
            doc.AppendLine();
            doc.AppendLine("Avatar Lv1 / Castle 1 profile, 1 slot per lane, no adaptive HP: the enemy Avatar HP is found by bisection so the mean battle is the target clash count (1-1 target 5, 1-2 and 1-3 target 6); enemy 1-1 warrior, fox, forest; 1-2 archer_elf, drain, fox; 1-3 cyclops, pandora, archer_elf. 1-1: no spells; 1-2: the player may cast from clash 4 (cadence lever), 1 cast; 1-3: no spells, no reserve card exists in a 3-card deck so the clash-4 reinforcement of the draft cannot be shown. Both sides AUTO capped. 60 seeds per bisection step.");
            doc.AppendLine();
            doc.AppendLine("| stage | enemy deck | fixed enemy Avatar HP found | player win | avg clashes | avg seconds | watchable share | empty-board clashes | units alive at end (player / enemy) | Avatar HP left (player) |");
            doc.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig tp = new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var tEmpire = new PlayerEmpireData(); tEmpire.SetLevelsForTesting(1, 1, barracksLevel: 25); tEmpire.InitializeTCGModifiers();
            var tut = new (string id, string[] enemy, int target, bool playerSpell)[]
            {
                ("1-1", new[] { "warrior", "fox", "forest" }, 5, false), ("1-2", new[] { "archer_elf", "drain", "fox" }, 6, true), ("1-3", new[] { "cyclops", "pandora", "archer_elf" }, 6, false),
            };
            foreach (var tt in tut)
            {
                Func<int, (PCell, double)> Probe = hp =>
                {
                    var cell = new PCell(); double sumTicks = 0;
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(60))
                    {
                        var setup = new MatchSetup
                        {
                            PlayerDeck = (p, r) => DeckOf(p, new[] { "warrior", "bunny", "forest" }), EnemyDeck = (p, r) => DeckOf(p, tt.enemy), PlayerAvatarHp = tEmpire.StartingAvatarHealth, EnemyAvatarHp = hp,
                            PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 1, EnemySlotCap = 1, EnemySkillLevel = 1,
                        };
                        var (pk, ek) = P1631Knobs("1-1", 1, 28, false); pk.EmptyBoardRamp = true; ek.Policy = CasterPolicy.None;
                        pk.ReinforcementWindows = new int[0];
                        if (!tt.playerSpell) pk.Policy = CasterPolicy.None; else { pk.EarliestCastCompleted = 3; pk.MaxCastsPerBattle = 1; }
                        MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, tp, pk, ek, seed, NewController, Dispose, setup);
                        if (r2 != null) { Accumulate(cell, r2, hp, false, tt.target); sumTicks += r2.Ticks; }
                    }

                    return (cell, cell.N == 0 ? 0 : sumTicks / cell.N);
                };
                int lo = 1, hi = 20000;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    double avg = Probe(mid).Item2;
                    if (avg < tt.target) lo = mid + 1; else hi = mid;
                }

                var (best, _) = Probe(lo);
                doc.AppendLine($"| {tt.id} | {string.Join(", ", tt.enemy)} | {lo} | {Pc(best.Win)} | {F1(best.Avg(best.Clashes))} | {F1(best.Avg(best.Seconds))} s | {Pc(best.Clashes <= 0 ? 0 : best.Watchable / best.Clashes)} | {F1(best.Avg(best.EmptyBoard))} | {F1(best.Avg(best.UnitsEnd))} / {F1(best.Avg(best.EnemyUnitsEnd))} | {Pc(best.Avg(best.AvatarFrac))} |");
            }

            File.WriteAllText(DocPath("THREE_MINUTE_LEVERS_P1804_2026-11-18.md"), doc.ToString(), new UTF8Encoding(false));
        }
    }
}
