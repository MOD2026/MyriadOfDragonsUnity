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
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P1815: enemy-board harness (5 / 7 / 9 enemy units at chapter 1-3 stats, optional 2-wave, adaptive HP on and off, skill 1 vs 5). Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        // chapter stat bands keep every enemy unit at slot weight 1 (rarity 5+ takes two slots) so 9 units fit three lanes of three
        private static readonly (int ch, string stage, int lo, int hi)[] EnemyBoardChapters = { (1, "1-6", 1, 2), (2, "2-10", 2, 3), (3, "3-1", 3, 4) };

        /// <summary>Authored enemy boards, no shuffle: BS lists override by key "chapter|units|wave" (card ids); otherwise wave 1 = the first N cards of the chapter band ordered by rarity then id, wave 2 = the NEXT N different cards (wrapping), so the second wave is a different authored board and not a reshuffled copy.</summary>
        public static readonly Dictionary<string, string[]> EnemyBoardAuthoredOverrides = new Dictionary<string, string[]>();

        private static List<Card> AuthoredBoard(List<Card> band, int ch, int count, int wave)
        {
            if (EnemyBoardAuthoredOverrides.TryGetValue(ch + "|" + count + "|" + wave, out string[] ids))
                return ids.Select(id => band.FirstOrDefault(c => c.Id == id) ?? CardDatabase.Instance.AllCards.First(c => c.Id == id)).ToList();
            List<Card> ordered = band.OrderBy(x => x.Rarity).ThenBy(x => x.Id).ToList();
            int start = wave == 1 ? 0 : count % ordered.Count;
            var list = new List<Card>();
            for (int i = 0; i < Math.Max(count, wave == 1 ? 10 : count); i++) list.Add(ordered[(start + i) % ordered.Count]);
            return list;
        }

        private List<PCell> RunEnemyBoardMatrix(List<Card> pool, int[] counts, bool[] waves, int[] skills, string arch, int seeds)
        {
            var cells = new List<PCell>();
            Dictionary<string, int[]> saved = null;
            try
            {
                saved = ApplyBsScalars(); ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
                foreach (var chp in EnemyBoardChapters)
                {
                    ProfileConfig profile = P1631Profile("starter", chp.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, chp.stage);
                    List<Card> band = pool.Where(c => !c.Retired && c.Rarity >= chp.lo && c.Rarity <= chp.hi).OrderBy(c => c.Id).ToList();
                    List<Card> archCards = band.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                    foreach (int n in counts)
                        foreach (bool wave in waves)
                            foreach (bool adaptive in new[] { true, false })
                                foreach (int k in skills)
                                {
                                    int level = k, count = n;
                                    var t = new MatchSetup
                                    {
                                        PlayerDeck = (p, r) => { var ch = archCards.OrderBy(_ => r.Next()).Take(10).ToList(); ch.AddRange(band.Where(c => !ch.Contains(c)).OrderBy(_ => r.Next()).Take(10 - ch.Count)); return ch; },
                                        EnemyDeck = (p, r) => AuthoredBoard(band, chp.ch, count, 1),
                                        PlayerAvatarHp = empire.StartingAvatarHealth, PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 3, EnemySlotCap = 3, EnemyUnitCount = count, EnemySkillLevel = chp.ch,
                                        PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy,
                                    };
                                    if (wave) { t.WaveCount = 1; t.WaveDeck = (p, r) => AuthoredBoard(band, chp.ch, count, 2); }
                                    Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> kn = LeverKnobs(chp.stage, chp.ch, new Lever { Name = "x" });
                                    int target = AdaptiveEnemyHp.TargetTicks(chp.stage, false);
                                    PCell cell;
                                    if (adaptive) cell = RunCell("", pool, profile, chp.stage, chp.ch, false, t, kn, seeds, tierHp);
                                    else
                                    {
                                        cell = new PCell();
                                        foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                                        {
                                            MatchSetup fin = t.Clone(); fin.EnemyAvatarHp = tierHp;
                                            var (pk, ek) = kn(28, false);
                                            MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, fin);
                                            if (r != null) Accumulate(cell, r, tierHp, false, target);
                                        }
                                    }

                                    cell.Name = $"ch{chp.ch} / {n} units / {(wave ? "2-wave" : "1 board")} / {(adaptive ? "adaptive" : "fixed HP")} / skill {k}";
                                    cells.Add(cell);
                                }
                }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            return cells;
        }

        private static string EnemyBoardTable(List<PCell> cells)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| cell | battles | enemy units deployed | avg clashes | avg seconds (3.5 s per active lane) | watchable clashes (both sides alive) | idle-siege clashes | win | 3-star | 2+ star | units alive at end (player / enemy) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (PCell c in cells)
                sb.AppendLine($"| {c.Name} | {c.N} | {F1(c.Avg(c.EDeployed))} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {F1(c.Avg(c.Watchable))} ({Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)}) | {F1(c.Avg(c.EmptyBoard))} | {Pc(c.Win)} | {Pc(c.Avg(c.Stars3))} | {Pc(c.Avg(c.Stars2))} | {F1(c.Avg(c.UnitsEnd))} / {F1(c.Avg(c.EnemyUnitsEnd))} |");
            return sb.ToString();
        }

        /// <summary>Smoke run of the harness (few seeds). Writes docs/ENEMY_BOARD_HARNESS_SMOKE_P1815.md; these are harness checks, not results.</summary>
        [Test]
        public void P1815_EnemyBoardHarnessSmoke()
        {
            List<Card> pool = LoadPool();
            List<PCell> cells = RunEnemyBoardMatrix(pool, new[] { 5, 9 }, new[] { false, true }, new[] { 1, 5 }, "StrategistDraw", 4);
            Assert.That(cells.All(c => c.N > 0), "every cell ran battles");
            File.WriteAllText(DocPath("ENEMY_BOARD_HARNESS_SMOKE_P1815.md"), "# P1815 smoke run (4 seeds, harness check only, NOT results)\n\n" + EnemyBoardTable(cells), new UTF8Encoding(false));
        }

        /// <summary>The full matrix: held until the BS scenario list arrives. Run explicitly.</summary>
        [Test, Explicit("P1815: run only after the BS scenario list is fixed")]
        public void P1815_EnemyBoardFullMatrix()
        {
            List<Card> pool = LoadPool();
            var sb = new StringBuilder("# P1815 enemy boards (full matrix)\n\n");
            foreach (string arch in new[] { "StrategistDraw", "ShieldDiscipline", "BattleMend" })
                sb.AppendLine("## " + arch).AppendLine().AppendLine(EnemyBoardTable(RunEnemyBoardMatrix(pool, new[] { 5, 7, 9 }, new[] { false, true }, new[] { 1, 5 }, arch, 24)));
            File.WriteAllText(DocPath("ENEMY_BOARD_MATRIX_P1815.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
