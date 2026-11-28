using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.AI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2069 (candidate X: +2 arrivals at clashes 5 and 9 on stages 1-7..1-12) and P2071 (hybrid d / e on 1-8, and three failed-dry-run fallbacks). Starter squad of P2044, enemy casts with the AI gate (uncapped, from clash 3). Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static bool P2071GameBeta;   // amended P2071: the merged game code applies HP x2.5 and the spell scaling itself (HealthMultiplier, AvatarSpell), so the harness knobs stay neutral and the card skills flag is on with level-1 starter cards
        private static readonly string[] P2044Starter = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        // mode: 'd' = the file (+2 before clash 4 and 8), 'e' = +1 and +1 (first id of each group), 'x' = the groups of the file one clash later (5 and 9)
        private PCell P2071Cell(List<Card> pool, ProfileConfig profile, int l1, int n, char mode, int seeds, int fallbackMode)
        {
            string id = "1-" + n; CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id); bool boss = n == 12;
            int tierHp = SoloAIScalingSystem.TierHpForStage(l1, id); int target = P2037Targets.TryGetValue(id, out int tg) ? tg : AdaptiveEnemyHp.TargetTicks(id, boss);
            var t = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, P2044Starter), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = l1, PlayerFormation = 1, EnemySkillLevel = 1 };
            if (P2037Trickle.TryGetValue(id, out var arr))
                t.EnemyTrickleById = arr.Select(a => (mode == 'x' ? a.clash + 1 : a.clash, mode == 'e' ? a.ids.Take(1).ToArray() : a.ids)).ToList();
            Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> kn = (cap, ns) =>
            {
                var (pk, ek) = P1631Knobs(id, 1, cap, ns); pk.EmptyBoardRamp = true;
                ek.LoadoutIds = null; ek.Policy = CasterPolicy.AiGated; ek.MaxCastsPerBattle = int.MaxValue; ek.EarliestCastCompleted = 3;
                if (!P2071GameBeta)
                {
                    foreach (ScenarioKnobs k in new[] { pk, ek }) k.HpPostMultiplier = 2.5;
                    pk.SpellMagnitudes = new Dictionary<string, int> { { "firestorm", 10 }, { "mend", 10 } }; ek.SpellMagnitudes = new Dictionary<string, int>(P1933Spells);
                }

                return (pk, ek);
            };
            if (P2071GameBeta) t.PlayerCardLevels = cid => (1, 1);
            return RunCell("", pool, profile, id, 1, boss, t, kn, seeds, tierHp, target, fallbackMode);
        }

        private static string P2071Line(string label, PCell c) =>
            $"| {label} | {Pc(c.Win)} | {Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {c.Fallbacks} of {c.N} |";

        [Test, Explicit("P2069")]
        public void P2069_CandidateX()
        {
            List<Card> pool = LoadPool();
            var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame };
            GameBootstrap.SeedIfNewProfileForTests(np); np.ApplyDataToEmpire();
            int l1 = np.Empire.StartingAvatarHealth;
            var profile = new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var sb = new StringBuilder("# P2069 - candidate X (+2 arrivals at clashes 5 and 9 on stages 1-7 to 1-12) against +1/+1 at clashes 4 and 8\n\n");
            sb.AppendLine("Starter squad exactly as P2044 (fresh profile, player Avatar HP " + l1 + ", AUTO formation, reinforce at 4 and 8, HumanLike casts), HP x2.5, spells x2.5, enemy casts with the AI gate uncapped from clash 3, adaptive HP (harness re-implementation, fallback 3 x tier HP), 12 seeds per stage (1000 + 17 i). **X**: stages 1-1 to 1-6 as the file (+2 before clash 4, +2 before clash 8), stages 1-7 to 1-12 the same two groups of 2 before clashes 5 and 9 (5 start units, nine in total). **e**: +1 before clash 4 and +1 before clash 8 on all 12 stages. Columns: win, both-sides-alive share, mean clashes, seconds, dry runs lost.\n");
            var results = new Dictionary<char, List<(int n, PCell c)>>();
            BattleRules.SetAdaptiveLength(true); BattleRedesignScenarioRunner.SeedStride = 17;
            try
            {
                foreach (char v in new[] { 'x', 'e' })
                {
                    results[v] = new List<(int, PCell)>();
                    sb.AppendLine(v == 'x' ? "## Variant X (stages 1-1 to 1-6 at 4/8, stages 1-7 to 1-12 at 5/9)\n" : "## Variant e (+1/+1 at clashes 4 and 8, all stages)\n");
                    sb.AppendLine("| stage | win | both-sides-alive share | clashes | seconds | dry runs lost |\n|---|---|---|---|---|---|");
                    for (int n = 1; n <= 12; n++)
                    {
                        char mode = v == 'x' ? (n >= 7 ? 'x' : 'd') : 'e';
                        PCell c = P2071Cell(pool, profile, l1, n, mode, 12, 0);
                        results[v].Add((n, c)); sb.AppendLine(P2071Line("1-" + n, c));
                    }

                    var late = results[v].Where(r => r.n >= 7).ToList();
                    var worstWin = results[v].OrderBy(r => r.c.Win).First(); var worstBoth = results[v].OrderBy(r => r.c.Clashes <= 0 ? 0 : r.c.Watchable / r.c.Clashes).First();
                    sb.AppendLine($"\nWorst single stage: lowest win 1-{worstWin.n} at {Pc(worstWin.c.Win)}; lowest both-alive 1-{worstBoth.n} at {Pc(worstBoth.c.Clashes <= 0 ? 0 : worstBoth.c.Watchable / worstBoth.c.Clashes)}. Mean win 1-7 to 1-12 {Pc(late.Average(r => r.c.Win))}, mean both-alive {Pc(late.Average(r => r.c.Clashes <= 0 ? 0 : r.c.Watchable / r.c.Clashes))}.");
                    var failWin = late.Where(r => r.c.Win < 0.9).Select(r => $"1-{r.n} {Pc(r.c.Win)} ({100 * (0.9 - r.c.Win):0.0} points under 90%)").ToList();
                    var failBoth = late.Where(r => (r.c.Clashes <= 0 ? 0 : r.c.Watchable / r.c.Clashes) < 0.25).Select(r => $"1-{r.n} {Pc(r.c.Clashes <= 0 ? 0 : r.c.Watchable / r.c.Clashes)} ({100 * (0.25 - (r.c.Clashes <= 0 ? 0 : r.c.Watchable / r.c.Clashes)):0.0} points under 25%)").ToList();
                    sb.AppendLine($"Acceptance on 1-7 to 1-12 (win >= 90%, both-alive >= 25%): wins failing: {(failWin.Count == 0 ? "none" : string.Join("; ", failWin))}; both-alive failing: {(failBoth.Count == 0 ? "none" : string.Join("; ", failBoth))}.\n");
                }
            }
            finally { BattleRedesignScenarioRunner.SeedStride = 1; BattleRules.SetAdaptiveLength(false); }

            File.WriteAllText(DocPath("CANDIDATE_X_P2069_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        [Test, Explicit("P2071")]
        public void P2071_HybridAndFallbacks() { P2071GameBeta = false; P2071Body("HYBRID_AND_FALLBACKS_P2071_2026-11-18.md", "# P2071 - hybrid (d everywhere, e on 1-8) and three failed-dry-run fallbacks, 40 seeds (1000 + 17 i)"); }

        [Test, Explicit("P2071")]
        public void P2071_SkillsV2()
        {
            P2071GameBeta = true; ReleaseFlags.SetCardSkillsForTests(true);
            try { P2071Body("HYBRID_AND_FALLBACKS_P2071_SKILLSV2_2026-11-18.md", "# P2071 amended - hybrid and fallbacks on the merged tree (cr-1988 skills v2, card_skills ON, HP x2.5 and spell scaling from the game code)"); }
            finally { P2071GameBeta = false; ReleaseFlags.SetCardSkillsForTests(null); }
        }

        private void P2071Body(string docFile, string title)
        {
            List<Card> pool = LoadPool();
            var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame };
            GameBootstrap.SeedIfNewProfileForTests(np); np.ApplyDataToEmpire();
            int l1 = np.Empire.StartingAvatarHealth;
            var profile = new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var sb = new StringBuilder("# P2071 - hybrid (d everywhere, e on 1-8) and three failed-dry-run fallbacks, 40 seeds (1000 + 17 i)\n\n");
            sb.AppendLine("Harness as the P2044 / P2069 runs (starter squad, HP x2.5, spells x2.5, AI-gate enemy casts uncapped from clash 3, adaptive HP re-implementation). **d** = +2 before clash 4 and +2 before clash 8 (the file); **e** = +1 and +1. Fallbacks used when the dry run is lost (the calibration battle lost): **(a)** 3 x tier HP (today), **(b)** 1.0 x tier HP (BS P2048), **(c)** max(floor, round(hp0 x 0.5)) (CR P2049) with floor = the tier HP and hp0 = the first estimate target x probe output clamped to [floor, 30 x floor], as `AdaptiveEnemyHp.Compute` does.\n");
            var all = new List<(string who, int n, PCell c)>();
            BattleRules.SetAdaptiveLength(true); BattleRedesignScenarioRunner.SeedStride = 17;
            try
            {
                sb.AppendLine("## 1. Hybrid: d on 1-6, 1-7, 1-9 to 1-12, e on 1-8\n\n| stage | win | both-sides-alive share | clashes | seconds | dry runs lost |\n|---|---|---|---|---|---|");
                for (int n = 6; n <= 12; n++)
                {
                    PCell c = P2071Cell(pool, profile, l1, n, n == 8 ? 'e' : 'd', 40, 0);
                    sb.AppendLine(P2071Line("1-" + n + (n == 8 ? " (e)" : " (d)"), c)); all.Add(("hybrid", n, c));
                }

                sb.AppendLine("\n## 2. Fallbacks under d, stages 1-8 to 1-12\n\n| stage / fallback | win | both-sides-alive share | clashes | seconds | dry runs lost |\n|---|---|---|---|---|---|");
                var names = new[] { "(a) 3 x tier HP", "(b) 1.0 x tier HP", "(c) max(floor, 0.5 x hp0)" };
                for (int n = 8; n <= 12; n++)
                    for (int fm = 0; fm < 3; fm++)
                    {
                        PCell c = P2071Cell(pool, profile, l1, n, 'd', 40, fm);
                        sb.AppendLine(P2071Line($"1-{n} {names[fm]}", c)); all.Add((names[fm], n, c));
                    }
            }
            finally { BattleRedesignScenarioRunner.SeedStride = 1; BattleRules.SetAdaptiveLength(false); }

            sb.AppendLine("\n## 3. Acceptance (win >= 90% and both-alive >= 25%)\n");
            foreach (string who in all.Select(a => a.who).Distinct())
            {
                var fails = all.Where(a => a.who == who && (a.c.Win < 0.9 || (a.c.Clashes <= 0 ? 0 : a.c.Watchable / a.c.Clashes) < 0.25)).Select(a => $"1-{a.n} (win {Pc(a.c.Win)}, both-alive {Pc(a.c.Clashes <= 0 ? 0 : a.c.Watchable / a.c.Clashes)})").ToList();
                sb.AppendLine($"- {who}: " + (fails.Count == 0 ? "every listed stage passes" : "fails " + string.Join(", ", fails)));
            }

            File.WriteAllText(DocPath(docFile), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
