using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Cards;
using MyriadOfDragons.EmpireDefense;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2610: Empire Defense tuning sweep. The grid is read from p2610_grid.txt (one line per config: label|duration|towerHpMult|enemyAttackIntervalSeconds|enemyAttackMult|waveHpScale|towerIntervalSeconds|d1Scale|d2Scale|d3Scale), so a sweep needs no recompile. Two bots: the greedy bot of P2605 and a smarter one (highest-Attack affordable card placed where the nearest living enemy is).</summary>
    public class EmpireDefenseTuningTests
    {
        private static readonly string[] Starter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        /// <summary>The smarter bot: every decision round, take the nearest living enemy to the Castle (smallest x) among lanes that still have an empty pad; place the highest-Attack affordable card on the pad of that lane that has the enemy in range (pad 1 first); with no enemy alive, fill the lane with the fewest towers (Back first).</summary>
        public static List<EmpireDefensePlace> DecideSmart(EmpireDefenseCore core)
        {
            var list = new List<EmpireDefensePlace>(); var cfg = core.Config;
            int hand = -1;
            for (int i = 0; i < core.Hand.Count; i++)
            {
                if (core.Hand[i].Cost > core.Resource) continue;
                if (hand < 0 || core.Hand[i].Attack > core.Hand[hand].Attack || (core.Hand[i].Attack == core.Hand[hand].Attack && core.Hand[i].Health > core.Hand[hand].Health)) hand = i;
            }
            if (hand < 0) return list;
            EmpireDefenseEnemy target = null;
            foreach (var e in core.Enemies) { if (e.Hp <= 0 || e.Leaked) continue; if (!(core.PadEmpty(e.Lane, 0) || core.PadEmpty(e.Lane, 1))) continue; if (target == null || e.X < target.X) target = e; }
            int lane = -1, pad = -1;
            if (target != null)
            {
                lane = target.Lane; double bestD = double.MaxValue;
                for (int p = cfg.PadsPerLane - 1; p >= 0; p--)
                {
                    if (!core.PadEmpty(lane, p)) continue;
                    double range = cfg.RangeSegmentsByLane[lane] * cfg.SegmentLength, d = Math.Abs(target.X - cfg.PadPositions[p]); double score = d <= range ? 0 : d - range;
                    if (score < bestD) { bestD = score; pad = p; }
                }
            }
            else
            {
                int bestTowers = 99;
                for (int l = cfg.LaneCount - 1; l >= 0; l--)
                {
                    int towers = 0, free = -1; for (int p = cfg.PadsPerLane - 1; p >= 0; p--) { if (core.PadEmpty(l, p)) { if (free < 0) free = p; } else towers++; }
                    if (free >= 0 && towers < bestTowers) { bestTowers = towers; lane = l; pad = free; }
                }
            }
            if (lane >= 0 && pad >= 0) list.Add(new EmpireDefensePlace(hand, lane, pad));
            return list;
        }

        public static EmpireDefenseCore PlaySmart(EmpireDefenseConfig cfg, int difficulty, IReadOnlyList<EmpireCardStat> deck, Func<string, EmpireCardStat> enemies, int seed)
        {
            var core = new EmpireDefenseCore(cfg, difficulty, deck, enemies, seed); int guard = 0;
            while (core.Outcome == EmpireDefenseOutcome.Running && guard++ < 4000)
            {
                for (int k = 0; k < 6; k++) { var acts = DecideSmart(core); if (acts.Count == 0) break; core.Step(0f, acts); }
                core.Step(0.25f);
            }
            return core;
        }

        private static EmpireDefenseConfig Build(string[] f)
        {
            var cfg = EmpireDefenseConfig.Default();
            cfg.DurationSeconds = float.Parse(f[1], CultureInfo.InvariantCulture); cfg.TowerHealthMultiplier = float.Parse(f[2], CultureInfo.InvariantCulture); cfg.EnemyAttackIntervalSeconds = float.Parse(f[3], CultureInfo.InvariantCulture);
            cfg.EnemyAttackMultiplier = float.Parse(f[4], CultureInfo.InvariantCulture); float scale = float.Parse(f[5], CultureInfo.InvariantCulture); if (f.Length > 6) cfg.TowerAttackIntervalSeconds = float.Parse(f[6], CultureInfo.InvariantCulture);
            for (int k = 0; k < cfg.Difficulties.Count; k++) { float dScale = scale * (f.Length > 7 + k ? float.Parse(f[7 + k], CultureInfo.InvariantCulture) : 1f); for (int i = 0; i < cfg.Difficulties[k].WaveHpMultipliers.Length; i++) cfg.Difficulties[k].WaveHpMultipliers[i] *= dScale; }
            return cfg;
        }

        [Test, Explicit("P2610"), Timeout(900000)]
        public void P2610_Sweep()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")); string gridPath = Path.Combine(root, "p2610_grid.txt"); string name = File.Exists(Path.Combine(root, "p2610_name.txt")) ? File.ReadAllText(Path.Combine(root, "p2610_name.txt")).Trim() : "sweep";
            var grid = File.ReadAllLines(gridPath).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")).Select(l => l.Split('|')).ToList();
            bool bots = File.Exists(Path.Combine(root, "p2610_bots2.txt"));
            var go = new GameObject("EmpireDefenseTuneDb");
            try
            {
                go.AddComponent<CardDatabase>().Initialize(); var pool = CardDatabase.Instance.AllCards.Where(c => !c.Retired).ToList(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
                Func<string, EmpireCardStat> enemy = id => { Card c = byId[id]; return new EmpireCardStat(c.Id, c.Attack, c.Health, c.ResourceCost); };
                Func<Card, EmpireCardStat> stat = c => new EmpireCardStat(c.Id, c.Attack, c.Health, c.ResourceCost);
                var starter = Starter.Select(id => stat(byId[id])).ToList();
                var strong = pool.Where(c => c.Rarity <= 4).OrderByDescending(c => c.Attack).ThenByDescending(c => c.Health).ThenBy(c => c.Id).Take(10).Select(stat).ToList();
                var sb = new StringBuilder("# P2610 sweep: " + name + Environment.NewLine + Environment.NewLine);
                sb.AppendLine("| config (duration s / tower HP x / enemy interval s / enemy ATK x / wave HP scale / tower interval s) | bot | deck | D | clear | mean leaks (normal/heavy/boss) | mean Integrity left (median) | towers lost | alive at end |").AppendLine("|---|---|---|---|---|---|---|---|---|");
                foreach (string[] f in grid)
                {
                    var cfg = Build(f);
                    foreach (int botKind in bots ? new[] { 0, 1 } : new[] { 0 })
                        foreach (var (label, deck) in new[] { ("starter", starter), ("strong", strong) })
                            for (int d = 0; d < 3; d++)
                            {
                                var runs = Enumerable.Range(1000, 100).Select(seed => botKind == 0 ? EmpireDefenseTestBot.Play(cfg, d, deck, enemy, seed) : PlaySmart(cfg, d, deck, enemy, seed)).ToList();
                                var ints = runs.Select(r => r.Integrity).OrderBy(x => x).ToList(); int clears = runs.Count(r => r.Outcome == EmpireDefenseOutcome.Won);
                                sb.AppendLine($"| {f[0]} ({string.Join(" / ", f.Skip(1))}) | {(botKind == 0 ? "greedy" : "smart")} | {label} | D{d + 1} | {clears}% | {runs.Average(r => r.LeaksNormal):0.0} / {runs.Average(r => r.LeaksHeavy):0.0} / {runs.Average(r => r.LeaksBoss):0.0} | {ints.Average():0.0} ({ints[ints.Count / 2]}) | {runs.Average(r => r.TowersLost):0.0} | {runs.Average(r => r.EnemiesAliveAtEnd):0.0} |");
                            }
                }
                Directory.CreateDirectory(Path.Combine(root, "docs", "p2610_out"));
                File.WriteAllText(Path.Combine(root, "docs", "p2610_out", name + ".md"), sb.ToString(), new UTF8Encoding(false));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
