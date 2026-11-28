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
    /// <summary>P2605: the in-engine 100-seed run per difficulty (D1-D3) with the real card stats: the starter deck and a strong deck, played by the greedy test bot through EmpireDefenseCore.Step only. Writes docs/P2605_EMPIRE_DEFENSE_SIM_2026-11-26.md.</summary>
    public class EmpireDefenseSimulationTests
    {
        private static string[] Starter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        [Test, Explicit("P2605"), Timeout(900000)]
        public void P2605_HundredSeedRunsPerDifficulty()
        {
            var go = new GameObject("EmpireDefenseSimDb");
            try
            {
                go.AddComponent<CardDatabase>().Initialize(); var pool = CardDatabase.Instance.AllCards.Where(c => !c.Retired).ToList(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
                Func<string, EmpireCardStat> enemy = id => { Card c = byId[id]; return new EmpireCardStat(c.Id, c.Attack, c.Health, c.ResourceCost); };
                Func<Card, EmpireCardStat> stat = c => new EmpireCardStat(c.Id, c.Attack, c.Health, c.ResourceCost);
                var starter = Starter.Select(id => stat(byId[id])).ToList();
                var strong = pool.Where(c => c.Rarity <= 4).OrderByDescending(c => c.Attack).ThenByDescending(c => c.Health).ThenBy(c => c.Id).Take(10).Select(stat).ToList();
                var cfg = EmpireDefenseConfig.Default();
                var sb = new StringBuilder("# P2605 - Empire Defense in-engine simulation (100 seeds per difficulty)" + Environment.NewLine + Environment.NewLine);
                sb.AppendLine("Core: Assets/Scripts/EmpireDefense (EmpireDefenseConfig + EmpireDefenseCore); real card stats (Attack, battle Health, Resource cost); seeds 1000-1099; player = the greedy test bot (every 0.25 s: highest-Attack affordable hand card on the lane with the fewest towers, ties most enemies then Back>Middle>Front, pad 1 before pad 0), nothing else. Enemy cards: " + string.Join(", ", new[] { "mountain_harpy", "butcher", "cursed_soldier", "ogre", "minotaur", "cyclops" }.Select(i => { var e = enemy(i); return $"{i} {e.Attack}/{e.Health}"; })) + " (Attack/Health).").AppendLine();
                sb.AppendLine().AppendLine("Starter deck: " + string.Join(", ", starter.Select(c => $"{c.Id} {c.Attack}/{c.Health} cost {c.Cost}"))).AppendLine();
                sb.AppendLine("Strong deck (the ten non-retired cards of rarity <= 4 with the highest Attack, then Health): " + string.Join(", ", strong.Select(c => $"{c.Id} {c.Attack}/{c.Health} cost {c.Cost}"))).AppendLine();
                foreach (bool survive in new[] { false, true })
                { cfg.TimeoutWinsIfIntegrityRemains = survive; sb.AppendLine().AppendLine(survive ? "### Reading B: reaching the 90 s timer with Integrity > 0 also wins" : "### Reading A (spec section 1): won only when every enemy is dead or leaked; the timer ending first is a loss").AppendLine();
                sb.AppendLine("| difficulty | deck | clear rate | Integrity left (mean / median / min, all runs) | Integrity left among clears (mean) | runs at or above the design target | leaks per run (normal / heavy / boss) | towers lost per run | enemies killed per run | enemies still alive at the end (mean) | timer losses | verdict |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (var (label, deck) in new[] { ("starter", starter), ("strong", strong) })
                    for (int d = 0; d < 3; d++)
                    {
                        var runs = Enumerable.Range(1000, 100).Select(seed => EmpireDefenseTestBot.Play(cfg, d, deck, enemy, seed)).ToList();
                        int clears = runs.Count(r => r.Outcome == EmpireDefenseOutcome.Won); var ints = runs.Select(r => r.Integrity).OrderBy(x => x).ToList(); var cl = runs.Where(r => r.Outcome == EmpireDefenseOutcome.Won).ToList();
                        int target = cfg.Difficulties[d].IntegrityTarget; int timer = runs.Count(r => r.Outcome == EmpireDefenseOutcome.Lost && r.Integrity > 0);
                        string verdict = d == 0 && label == "starter" ? (clears >= 90 ? "PASS (D1 starter >= 90%)" : "FAIL (D1 starter >= 90%)") : "-";
                        sb.AppendLine($"| D{d + 1} | {label} | {clears}% | {ints.Average():0.0} / {ints[ints.Count / 2]} / {ints[0]} | {(cl.Count == 0 ? "-" : cl.Average(r => r.Integrity).ToString("0.0", CultureInfo.InvariantCulture))} | {runs.Count(r => r.Integrity >= target && r.Outcome == EmpireDefenseOutcome.Won)}% (target >= {target}) | {runs.Average(r => r.LeaksNormal):0.0} / {runs.Average(r => r.LeaksHeavy):0.0} / {runs.Average(r => r.LeaksBoss):0.0} | {runs.Average(r => r.TowersLost):0.0} | {runs.Average(r => r.EnemiesKilled):0.0} | {runs.Average(r => r.EnemiesAliveAtEnd):0.0} | {timer} | {verdict} |");
                    }
                }
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "..", "docs"));
                File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "P2605_EMPIRE_DEFENSE_SIM_2026-11-26.md")), sb.ToString(), new UTF8Encoding(false));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
