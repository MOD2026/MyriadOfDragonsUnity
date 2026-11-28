using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2630: sweep of per-stage DATA variants (beta_stage_data.json row, battle_v2_chapters.json stage rule) in memory, through the P2618 harness. A grid line (p2630_grid.txt): label|stages (csv)|enemySkillLevel (-1 keep)|enemy damage multiplier (0 keep)|startUnits (-1 keep)|refillClashes (csv, - keep)|player (pace | fresh)|offsets (csv)|seeds|watch (csv of stages measured unchanged)
    /// The shipped files are not touched here: variants are applied with BetaStageData.SetForTests and BattleV2Config.SetFileTextForTests. Writes docs/p2630_out/&lt;name&gt;.md. Test code only.
    /// </summary>
    public class StageDataSweepP2630Tests : BattleSkillsAndFullBattleP2618Tests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly CultureInfo F = CultureInfo.InvariantCulture;
        private static readonly Func<Card, Lane[]> Prefs = card => card.Id == "warrior" || card.Id == "novice_knight" ? new[] { Lane.Front, Lane.Middle, Lane.Back } : card.Id == "goblin_caster" || card.Id == "archer_elf" ? new[] { Lane.Back, Lane.Middle, Lane.Front } : new[] { Lane.Middle, Lane.Front, Lane.Back };

        private static BattleV2Config.StageRuleJson Clone(BattleV2Config.StageRuleJson r) => new BattleV2Config.StageRuleJson { upToStage = r.upToStage, enemyUnitDamageMultiplier = r.enemyUnitDamageMultiplier, startUnits = r.startUnits, refillClashes = (int[])r.refillClashes.Clone() };

        /// <summary>Gives stage number n its own rule (splitting the rule that contains it) and returns it.</summary>
        private static BattleV2Config.StageRuleJson OwnRule(BattleV2Config.BandJson band, int n)
        {
            var list = new List<BattleV2Config.StageRuleJson>(); int lo = 1; BattleV2Config.StageRuleJson own = null;
            foreach (var r in band.stages)
            {
                if (own == null && lo <= n && n <= r.upToStage)
                {
                    if (n > lo) { var before = Clone(r); before.upToStage = n - 1; list.Add(before); }
                    own = Clone(r); own.upToStage = n; list.Add(own);
                    if (n < r.upToStage) list.Add(Clone(r));
                }
                else list.Add(Clone(r));
                lo = r.upToStage + 1;
            }
            band.stages = list.ToArray(); return own;
        }

        private void Apply(string[] stages, int skill, float dmg, int start, int[] refill, int cap, string baseBeta, string baseBands)
        {
            BetaStageDataFile bf = JsonUtility.FromJson<BetaStageDataFile>(baseBeta); BattleV2Config.FileJson bands = JsonUtility.FromJson<BattleV2Config.FileJson>(baseBands);
            foreach (string id in stages)
            {
                int ch = int.Parse(id.Substring(0, id.IndexOf('-'))), n = int.Parse(id.Substring(id.IndexOf('-') + 1));
                if (skill >= 0) foreach (var row in bf.stages) if (row.stageId == id) row.enemySkillLevel = skill;
                if (dmg > 0 || start >= 0 || refill != null)
                {
                    var band = bands.bands.First(b => b.chapter == ch && !b.boss); var rule = OwnRule(band, n);
                    if (dmg > 0) rule.enemyUnitDamageMultiplier = dmg; if (start >= 0) rule.startUnits = start; if (refill != null) rule.refillClashes = refill;
                }
            }
            if (cap > 0) { int ch0 = int.Parse(stages[0].Substring(0, stages[0].IndexOf('-'))); bands.bands.First(b => b.chapter == ch0 && !b.boss).spongeCapMultiple = cap; }      // MEASUREMENT ONLY: the sponge cap is frozen; this shows what a lower one would do
            BetaStageData.SetForTests(JsonUtility.ToJson(bf)); BattleV2Config.SetFileTextForTests(JsonUtility.ToJson(bands));
            var problems = BattleV2Config.Validate(bands); Assert.IsEmpty(problems, "variant is a valid band file: " + string.Join("; ", problems));
        }

        [Test, Explicit("P2630"), Timeout(3000000)]
        public void P2630_Sweep()
        {
            string gridPath = Path.Combine(Root, "p2630_grid.txt"), name = File.ReadAllText(Path.Combine(Root, "p2630_name.txt")).Trim();
            string baseBeta = Resources.Load<TextAsset>("Config/beta_stage_data").text, baseBands = Resources.Load<TextAsset>("Config/battle_v2_chapters").text;
            // JsonUtility cannot read a row's missing enemySkillLevel as "absent": mark absent rows -1 like BetaStageData.Parse does, then write them back
            BetaStageDataFile parsed = BetaStageData.Parse(baseBeta); baseBeta = JsonUtility.ToJson(parsed);
            var all = parsed.stages.Select(s => s.stageId).ToList();
            var sb = new StringBuilder("# P2630 sweep: " + name + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("| variant | stage | player level offset | win | median / mean / max clashes | stars 1 / 2 / 3 (of wins) | median Avatar HP left (wins) | median enemy Avatar HP |").AppendLine("|---|---|---|---|---|---|---|---|");
            try
            {
                foreach (string line in File.ReadAllLines(gridPath).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")))
                {
                    string[] f = line.Split('|'); string label = f[0]; string[] stages = f[1].Split(',');
                    int skill = int.Parse(f[2], F); float dmg = float.Parse(f[3], F); int start = int.Parse(f[4], F); int[] refill = f[5] == "-" ? null : f[5].Split(',').Select(x => int.Parse(x, F)).ToArray();
                    bool fresh = f[6] == "fresh"; int[] offsets = f[7].Split(',').Select(x => int.Parse(x, F)).ToArray(); int seeds = int.Parse(f[8], F); string[] watch = f.Length > 9 && f[9].Length > 0 ? f[9].Split(',') : new string[0]; int cap = f.Length > 10 ? int.Parse(f[10], F) : 0;
                    Apply(stages, skill, dmg, start, refill, cap, baseBeta, baseBands);
                    foreach (int off in offsets)
                        foreach (string id in stages.Concat(watch))
                        {
                            int idx = all.IndexOf(id) + 1; var (lvl0, cl, sl) = BetaStageBalanceP2622Tests.Pace(idx); int lvl = fresh ? 1 : Math.Max(1, lvl0 + off); if (fresh) { cl = 1; sl = 1; }
                            var ms = new List<Match>();
                            for (int seed = 1; seed <= seeds; seed++) ms.Add(PlayMatch(id, seed, StarterDeck, StarterDeck, Prefs, _ => (cl, sl), false, lvl, lvl, lvl));
                            var w = ms.Where(m => m.Result.IsVictory).ToList(); var cls = ms.Select(m => m.Clashes).OrderBy(x => x).ToList();
                            double medHp = w.Count == 0 ? 0 : Med(w.Select(m => 100.0 * m.PlayerHp / Math.Max(1, m.PlayerMax)));
                            sb.AppendLine($"| {label}{(watch.Contains(id) ? " (watch)" : "")} | {id} | {(fresh ? "fresh L1" : off.ToString("+0;-0;0", F))} | {100 * w.Count / seeds}% ({w.Count}/{seeds}) | {Med(cls.Select(x => (double)x)).ToString("0.#", F)} / {cls.Average().ToString("0.#", F)} / {cls.Last()} | {w.Count(m => m.Stars == 1)} / {w.Count(m => m.Stars == 2)} / {w.Count(m => m.Stars == 3)} | {medHp.ToString("0", F)}% | {Med(ms.Select(m => (double)m.EnemyMax)).ToString("0", F)} |");
                        }
                }
            }
            finally { BetaStageData.ResetForTests(); BattleV2Config.ResetCacheForTests(); }
            Directory.CreateDirectory(Path.Combine(Root, "docs", "p2630_out")); File.WriteAllText(Path.Combine(Root, "docs", "p2630_out", name + ".md"), sb.ToString(), new UTF8Encoding(false));
        }

        private static double Med(IEnumerable<double> v) { var a = v.OrderBy(x => x).ToList(); return a.Count == 0 ? 0 : a.Count % 2 == 1 ? a[a.Count / 2] : (a[a.Count / 2 - 1] + a[a.Count / 2]) / 2; }
    }
}
