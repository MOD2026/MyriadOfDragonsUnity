using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2622: measured balance of the tutorial and all 63 beta stages through the P2618 harness (real BattleController, V2 rules, BattleV2Config.ApplyForMatch, AdaptiveEnemyHp, the dry-run player policy). Test code only: no balance number changes. Rows go to docs/p2622_rows/*.tsv; the report is built from them by P2622_Report.</summary>
    public class BetaStageBalanceP2622Tests : BattleSkillsAndFullBattleP2618Tests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string Rows => Path.Combine(Root, "docs", "p2622_rows");
        private static readonly CultureInfo F = CultureInfo.InvariantCulture;

        /// <summary>The pacing assumption (stated in the report): stage number i of 63 in file order gives Castle = Avatar = Barracks = 2 + floor(0.4 i); the starter deck at card level i and skill level min(5, 1 + i / 16).</summary>
        public static (int level, int cardLevel, int skillLevel) Pace(int i) => (2 + (int)Math.Floor(0.4 * i), i, Math.Min(5, 1 + i / 16));

        private static readonly Func<Card, Lane[]> Prefs = card => card.Id == "warrior" || card.Id == "novice_knight" ? new[] { Lane.Front, Lane.Middle, Lane.Back } : card.Id == "goblin_caster" || card.Id == "archer_elf" ? new[] { Lane.Back, Lane.Middle, Lane.Front } : new[] { Lane.Middle, Lane.Front, Lane.Back };

        private void Stages(string tag, string prefix, int seeds)
        {
            Directory.CreateDirectory(Rows); var all = BetaStageData.Current.stages.Select(s => s.stageId).ToList(); var sb = new StringBuilder();
            foreach (string id in all.Where(s => s.StartsWith(prefix)))
            {
                int idx = all.IndexOf(id) + 1; var (lvl, cl, sl) = Pace(idx);
                for (int seed = 1; seed <= seeds; seed++)
                {
                    Match m = PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (cl, sl), false, lvl, lvl, lvl);
                    sb.AppendLine(string.Join("\t", id, idx, lvl, seed, m.Boss ? 1 : 0, m.Result.IsVictory ? 1 : 0, m.Clashes, m.Stars, m.PlayerHp, m.PlayerMax, m.EnemyMax, m.ClashesLost, m.CardsLost, m.CompletedFired));
                }
            }
            File.WriteAllText(Path.Combine(Rows, tag + ".tsv"), sb.ToString(), new UTF8Encoding(false));
        }

        [Test, Explicit("P2622"), Timeout(3000000)] public void P2622_Ch1() { Stages("ch1", "1-", 40); }
        [Test, Explicit("P2622"), Timeout(3000000)] public void P2622_Ch2() { Stages("ch2", "2-", 40); }
        [Test, Explicit("P2622"), Timeout(3000000)] public void P2622_Ch3() { Stages("ch3", "3-", 40); }

        [Test, Explicit("P2622"), Timeout(3000000)]
        public void P2622_Tutorial()
        {
            Directory.CreateDirectory(Rows); var sb = new StringBuilder();
            foreach (string id in new[] { "1-1", "1-2", "1-3" })      // (a) the campaign path, starter deck, card level 1, Avatar 1 / Castle 1
                for (int seed = 1; seed <= 60; seed++) { Match m = PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (1, 1), false, 1, 1, 1); sb.AppendLine(string.Join("\t", "camp", id, seed, m.Result.IsVictory ? 1 : 0, m.Clashes, m.Stars, m.PlayerHp, m.PlayerMax, m.CompletedFired, 0, 0)); }
            var empire = new PlayerEmpireData(); empire.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); empire.InitializeTCGModifiers();
            var eco = new BattleController.MatchEconomy(empire.ResourceCap, empire.Turn1Resource, empire.StartingAvatarHealth);
            foreach (string id in new[] { "1-1", "1-2", "1-3" })      // (b) the three tutorial boards: shipped seed + 17 i, both policies
                foreach (var policy in new[] { TutorialEncounterRunner.PlayerPolicy.Guided, TutorialEncounterRunner.PlayerPolicy.NoCast })
                {
                    TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(id, CardDatabase.Instance.GetCard);
                    for (int i = 0; i < 60; i++)
                    {
                        var go = new GameObject("TutCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go);
                        BattleController c = go.AddComponent<BattleController>();
                        TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.PlayToEnd(c, plan.WithSeed(plan.Seed + i * 17), eco, policy);
                        sb.AppendLine(string.Join("\t", "board" + policy, id, i, o.Won ? 1 : 0, o.Clashes, 0, o.PlayerHpLeft, 0, 1, plan.ExpectedClashesMin, plan.ExpectedClashesMax));
                    }
                }
            File.WriteAllText(Path.Combine(Rows, "tutorial.tsv"), sb.ToString(), new UTF8Encoding(false));
        }

        private static double Med(IEnumerable<double> v) { var a = v.OrderBy(x => x).ToList(); return a.Count == 0 ? 0 : a.Count % 2 == 1 ? a[a.Count / 2] : (a[a.Count / 2 - 1] + a[a.Count / 2]) / 2; }
        private static string Lst(IEnumerable<string> v) { var a = v.ToList(); return a.Count == 0 ? "none" : string.Join(", ", a); }

        [Test, Explicit("P2622"), Timeout(600000)]
        public void P2622_Report()
        {
            var sb = new StringBuilder("# P2622 - balance of the tutorial and all 63 beta stages (in-engine, real BattleController path)" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("Method: P2618 harness; Battle V2 rules, BattleV2Config.ApplyForMatch(stage), real adaptive enemy HP, real enemy trickle, AdvanceCombatTick, the real dry-run player policy between clashes (reinforce at windows, best ready spell), card_skills ON. Player = the P2044 starter deck auto-placed (lane preference by role). 40 seeds per stage (60 for the tutorial). Stars by StageStars.Evaluate (V2 table); clashes lost / cards lost counted as GameBootstrap.ShowClashEffects. No balance number was changed.");
            sb.AppendLine().AppendLine("**Pacing assumption (mine; no per-stage level table exists in the data):** stage number i of 63 in file order (1-1 = 1 ... 3-30 = 63): Castle = Avatar = Barracks level 2 + floor(0.4 i) (2 at 1-1, 10 at 1-20, 27 at 3-30); the starter deck only, card level i, skill level min(5, 1 + i/16). Anchored loosely on docs/PROGRESSION_SIMULATION_2026-10-15.md (Castle 5 by day 3, 10 by day 5, 15 by day 20, 25 by day 106). A real player may be ahead of or behind this.").AppendLine();
            string tp = Path.Combine(Rows, "tutorial.tsv");
            if (File.Exists(tp))
            {
                sb.AppendLine("## (1) Tutorial (60 seeds each; Avatar 1 / Castle 1, starter deck, card level 1)").AppendLine().AppendLine("| run | stage | wins | clashes min / median / max | expected clashes | outside expected range | Avatar HP left, median | verdict |").AppendLine("|---|---|---|---|---|---|---|---|");
                var rows = File.ReadAllLines(tp).Select(l => l.Split('\t')).ToList();
                foreach (var g in rows.GroupBy(r => r[0] + "|" + r[1]))
                {
                    var l = g.ToList(); bool camp = l[0][0] == "camp"; int n = l.Count, wins = l.Count(r => r[3] == "1"); var cl = l.Select(r => int.Parse(r[4])).OrderBy(x => x).ToList(); double med = Med(cl.Select(x => (double)x));
                    int emin = camp ? 0 : int.Parse(l[0][9]), emax = camp ? 0 : int.Parse(l[0][10]), outside = camp ? 0 : cl.Count(c => c < emin || c > emax);
                    string v = wins < n ? "LOSES " + (n - wins) + " of " + n : med > 12 ? "DRAGS" : "OK";
                    double hp = Med(l.Select(r => camp ? double.Parse(r[6], F) * 100.0 / Math.Max(1, double.Parse(r[7], F)) : double.Parse(r[6], F)));
                    sb.AppendLine($"| {(camp ? "campaign path (V2 band)" : "tutorial board, " + l[0][0].Substring(5).ToLower() + " policy")} | {l[0][1]} | {wins}/{n} | {cl.First()} / {med.ToString("0.#", F)} / {cl.Last()} | {(camp ? "-" : emin + "-" + emax)} | {(camp ? "-" : outside + "/" + n)} | {hp.ToString("0", F)}{(camp ? "%" : " HP")} | {v} |");
                }
            }
            sb.AppendLine().AppendLine("## (2) All 63 stages (40 seeds each)").AppendLine().AppendLine("| stage | boss | Castle/Avatar | win rate | median clashes | stars 1 / 2 / 3 (of wins) | median Avatar HP left (wins) | flags |").AppendLine("|---|---|---|---|---|---|---|---|");
            var data = new List<string[]>(); foreach (string t in new[] { "ch1", "ch2", "ch3" }) { string p = Path.Combine(Rows, t + ".tsv"); if (File.Exists(p)) data.AddRange(File.ReadAllLines(p).Select(l => l.Split('\t'))); }
            var order = BetaStageData.Current.stages.Select(s => s.stageId).ToList(); var summ = new List<(string id, bool boss, double win, double medClash, double hpMed, int s3, int wins)>(); int bad = 0;
            foreach (string id in order)
            {
                var l = data.Where(r => r[0] == id).ToList(); if (l.Count == 0) continue; int n = l.Count, wins = l.Count(r => r[5] == "1"); bool boss = l[0][4] == "1"; var w = l.Where(r => r[5] == "1").ToList();
                int s1 = w.Count(r => r[7] == "1"), s2 = w.Count(r => r[7] == "2"), s3 = w.Count(r => r[7] == "3"); double medC = Med(l.Select(r => double.Parse(r[6], F))), hp = Med(w.Select(r => double.Parse(r[8], F) * 100.0 / Math.Max(1, double.Parse(r[9], F)))), wr = 100.0 * wins / n;
                var fl = new List<string>(); if (!boss && wr < 70) fl.Add("WIN<70% (normal)"); if (wr >= 100 && s3 == wins) fl.Add("100% WIN, ALWAYS 3 STARS"); if (boss && wr < 40) fl.Add("BOSS<40%"); if (!boss && medC >= 40) fl.Add("MEDIAN AT CAP 40 (normal)");
                if (l.Any(r => r[13] != "1")) { fl.Add("OnMatchCompleted != 1"); bad++; }
                summ.Add((id, boss, wr, medC, hp, s3, wins));
                sb.AppendLine($"| {id} | {(boss ? "boss" : "")} | {l[0][2]} | {wr.ToString("0", F)}% ({wins}/{n}) | {medC.ToString("0.#", F)} | {s1} / {s2} / {s3} | {hp.ToString("0", F)}% | {string.Join("; ", fl)} |");
            }
            sb.AppendLine().AppendLine("## Flags");
            sb.AppendLine("- Normal stages with win rate < 70%: " + Lst(summ.Where(s => !s.boss && s.win < 70).Select(s => $"{s.id} {s.win:0}%")));
            sb.AppendLine("- Stages won 100% with 3 stars every time (no challenge): " + Lst(summ.Where(s => s.win >= 100 && s.s3 == s.wins).Select(s => s.id)));
            sb.AppendLine("- Bosses under 40%: " + Lst(summ.Where(s => s.boss && s.win < 40).Select(s => $"{s.id} {s.win:0}%")));
            sb.AppendLine("- Normal stages whose median clash count is at the 40 cap: " + Lst(summ.Where(s => !s.boss && s.medClash >= 40).Select(s => s.id)));
            sb.AppendLine("- Stages with an OnMatchCompleted count other than 1: " + (bad == 0 ? "none" : bad.ToString()));
            var jumps = summ.Zip(summ.Skip(1), (a, b) => (from: a.id, to: b.id, dWin: b.win - a.win, dClash: b.medClash - a.medClash, dHp: b.hpMed - a.hpMed)).ToList();
            sb.AppendLine("- Biggest difficulty jumps between neighbours (file order), by win-rate fall: " + Lst(jumps.OrderBy(j => j.dWin).Take(5).Select(j => $"{j.from}->{j.to} win {j.dWin:+0;-0;0} points, median clashes {j.dClash:+0.#;-0.#;0}, median HP left {j.dHp:+0;-0;0} points")));
            sb.AppendLine("- Biggest jumps by median Avatar HP left (wins), largest fall: " + Lst(jumps.OrderBy(j => j.dHp).Take(3).Select(j => $"{j.from}->{j.to} {j.dHp:+0;-0;0} points")));
            sb.AppendLine().AppendLine($"Totals: {data.Count} stage matches over {summ.Count} stages.");
            File.WriteAllText(Path.Combine(Root, "docs", "P2622_BETA_STAGE_BALANCE_2026-11-26.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
