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
    /// <summary>P1829: the full enemy-board matrix with representative player decks and levels, cap hits, the tutorial with reserve options and the tutorial energy setter, and the skill sweep. Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static (int lo, int hi) P1829Band(int ch) => ch == 1 ? (1, 3) : ch == 2 ? (2, 4) : (3, 5);
        private static (int lo, int hi) P1829Levels(int ch) => ch == 1 ? (1, 5) : ch == 2 ? (5, 12) : (10, 20);

        private static int P1829SkillFromLevel(int rarity, int level)
        {
            int[] g = rarity <= 2 ? new[] { 2, 4, 8, 14, 20 } : rarity <= 4 ? new[] { 3, 5, 10, 16, 24 } : rarity <= 6 ? new[] { 4, 6, 12, 18, 28 } : new[] { 5, 8, 14, 20, 32 };
            int s = 0; foreach (int x in g) if (level >= x) s++;
            return Math.Max(1, s);
        }

        private static int P1829Hash(string id) { int h = 17; foreach (char ch in id) h = h * 31 + ch; return Math.Abs(h); }

        /// <summary>Representative player: 10 random cards of the chapter band, each with a level in the chapter range (deterministic by card id) and the skill level the BS P1819 gates give at that level.</summary>
        private static Func<string, (int, int)> P1829Levels(int ch, Dictionary<string, Card> byId)
        {
            var (lo, hi) = P1829Levels(ch);
            return id => { int lv = lo + P1829Hash(id) % (hi - lo + 1); int rarity = byId.TryGetValue(id, out Card c) ? c.Rarity : 3; return (lv, P1829SkillFromLevel(rarity, lv)); };
        }

        private static int Scale(int v, double m) => Math.Max(1, (int)Math.Floor(v * m + 0.5));

        private static Dictionary<string, int[]> ApplyScaledScalars(double m)
        {
            Dictionary<string, int[]> t = SkillTable();
            var saved = t.ToDictionary(kv => kv.Key, kv => (int[])kv.Value.Clone());
            t["HexSparkDamage"] = BsSkillScalar.Select(v => Scale(v, m)).ToArray();
            t["ShieldDiscipline"] = BsSkillScalar.Select(v => Scale(v, m)).ToArray();
            t["BattleMend"] = BsSkillScalar.Select(v => Scale(v, m)).ToArray();
            t["AshRebirth"] = BsAshScalar.Select(v => Scale(v, m)).ToArray();
            t["StrategistDraw"] = new[] { 1, 1, 1, 1, 1 }; t["PerfectBackDraw"] = new[] { 1, 1, 1, 1, 1 };
            return saved;
        }

        private PCell P1829Board(List<Card> pool, (int ch, string stage, int lo, int hi) chp, int n, bool wave, bool adaptive, bool enemyNormal, int seeds, Func<string, (int, int)> levels, string arch, int skillOnArch, double mult, bool heavyArchDeck, int skillMode = 0, double atkScale = 0, double hpMult = 1.0, double fracDmg = 0, double overkill = 1.0, bool bsEconomy = false, int[] windows = null, int[] stratGain = null, int[] perfGain = null, Action<MatchSetup> tweak = null, ProfileConfig profileOverride = null, Action<ScenarioKnobs, ScenarioKnobs> knobTweak = null)
        {
            ProfileConfig profile = profileOverride ?? P1631Profile("starter", chp.ch);
            var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
            int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, chp.stage);
            var (blo, bhi) = P1829Band(chp.ch);
            List<Card> playerBand = pool.Where(c => !c.Retired && c.Rarity >= blo && c.Rarity <= bhi).OrderBy(c => c.Id).ToList();
            List<Card> enemyBand = pool.Where(c => !c.Retired && c.Rarity >= chp.lo && c.Rarity <= chp.hi).OrderBy(c => c.Id).ToList();
            List<Card> archCards = arch == null ? new List<Card>() : playerBand.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
            if (arch != null && archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (blo + bhi) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
            int[] strat = stratGain ?? BsStrategistResource.Select(v => Scale(v, mult)).ToArray(), perf = perfGain ?? BsPerfectEnergy.Select(v => Scale(v, mult)).ToArray();
            var t = new MatchSetup
            {
                PlayerDeck = (p, r) => { var ch = heavyArchDeck ? archCards.OrderBy(_ => r.Next()).Take(10).ToList() : new List<Card>(); ch.AddRange(playerBand.Where(c => !ch.Contains(c)).OrderBy(_ => r.Next()).Take(10 - ch.Count)); return ch; },
                EnemyDeck = (p, r) => AuthoredBoard(enemyBand, chp.ch, n, 1),
                PlayerAvatarHp = empire.StartingAvatarHealth, PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 3, EnemySlotCap = 3, EnemyUnitCount = n, EnemyNormalResource = enemyNormal, EnemySkillLevel = chp.ch,
                PlayerCardLevels = arch == null ? levels : id => CardSkillCatalog.ArchetypeOf(id) == arch ? (100, skillOnArch) : (100, 1),
                StrategistResourceGain = strat, PerfectEnergyGain = perf, SkillMode = skillMode, ActivationCap = 4, ActivationBudget = 6, AshActivations = 4, StrategistWindows = 3, PerfectActivations = 5, PlayerResourceCapOverride = bsEconomy ? 20 : 0, PlayerResourceStartOverride = bsEconomy ? 12 : 0,
            };
            if (wave) { t.WaveCount = 1; t.WaveDeck = (p, r) => AuthoredBoard(enemyBand, chp.ch, n, 2); }
            tweak?.Invoke(t);
            Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> kn0 = LeverKnobs(chp.stage, chp.ch, new Lever { Name = "x", AtkScale = atkScale, HpMult = hpMult, FracDmg = fracDmg, Overkill = overkill, Windows = windows });
            Func<int, bool, (ScenarioKnobs, ScenarioKnobs)> kn = (cap, ns) => { var (kp, ke) = kn0(cap, ns); knobTweak?.Invoke(kp, ke); return (kp, ke); };
            int target = AdaptiveEnemyHp.TargetTicks(chp.stage, false);
            if (adaptive) return RunCell("", pool, profile, chp.stage, chp.ch, false, t, kn, seeds, tierHp);
            var cell = new PCell();
            foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
            {
                MatchSetup fin = t.Clone(); fin.EnemyAvatarHp = tierHp;
                var (pk, ek) = kn(28, false);
                MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, fin);
                if (r != null) Accumulate(cell, r, tierHp, false, target);
            }

            return cell;
        }

        private static string P1829Row(string label, PCell c) =>
            $"| {label} | {c.N} | {F1(c.Avg(c.EDeployed))} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {F1(c.Avg(c.Watchable))} ({Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)}) | {F1(c.Avg(c.EmptyBoard))} | {Pc(c.Win)} | {Pc(c.Avg(c.Stars3))} | {Pc(c.Avg(c.Stars2))} | {Pc(c.Avg(c.CapHits))} | {F1(c.Avg(c.UnitsEnd))} / {F1(c.Avg(c.EnemyUnitsEnd))} |";

        private const string P1829Header = "| cell | battles | enemy units deployed | avg clashes | avg seconds | watchable clashes (share) | idle-siege clashes | win | 3-star | 2+ star | cap hits | units alive at end (player / enemy) |\n|---|---|---|---|---|---|---|---|---|---|---|---|";

        // ------------------------------------------------------------------ (1)-(3) the full matrix
        [Test, Explicit("P1829")]
        public void P1829_A_EnemyBoardMatrix()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 24;
            var sb = new StringBuilder("# P1829 A - enemy boards, representative player, " + seeds + " seeds per cell\n\n");
            sb.AppendLine("Player strength per chapter: 10 random cards of the band **chapter 1 R1-R3 with card levels 1-5, chapter 2 R2-R4 at levels 5-12, chapter 3 R3-R5 at levels 10-20** (level per card = a fixed function of the card id inside the range); the skill level of each card follows the BS P1819 gates (R1-R2 2/4/8/14/20, R3-R4 3/5/10/16/24, R5-R6 4/6/12/18/28) at that level, with the BS v7 scalars. Card level has no effect on unit stats in `BattleCardInstance` (it only gates the skill), so these levels act only through skills. Formation: capped production AUTO; chapter profiles as P1631. Enemy boards: 5 / 7 / 9 units of the chapter band at stats R1-R2 / R2-R3 / R3-R4 (weight-1 cards so 9 fit three lanes of three), authored and ordered by rarity then id (wave 2 = the next N different cards). Enemy economy two ways: **Resource 999** (the whole board deploys) and **normal Resource rules** (the enemy opening hand is the same cards but it pays like the player, so the board is limited). Adaptive = harness re-implementation of the real algorithm (target = `AdaptiveEnemyHp.TargetTicks` of 1-6 / 2-10 / 3-1); fixed = the stage tier HP. Cap hit = a battle that reaches clash 28 without a KO.\n");
            try
            {
                BattleRules.SetAdaptiveLength(true); ReleaseFlags.SetCardSkillsForTests(true);
                Dictionary<string, int[]> saved = ApplyBsScalars();
                try
                {
                    foreach (var chp in EnemyBoardChapters)
                    {
                        sb.AppendLine("## Chapter " + chp.ch).AppendLine().AppendLine(P1829Header);
                        Func<string, (int, int)> lv = P1829Levels(chp.ch, byId);
                        foreach (bool normal in new[] { false, true })
                            foreach (int n in new[] { 5, 7, 9 })
                                foreach (bool wave in new[] { false, true })
                                    foreach (bool adaptive in new[] { true, false })
                                    {
                                        PCell c = P1829Board(pool, chp, n, wave, adaptive, normal, seeds, lv, null, 1, 1.0, false);
                                        sb.AppendLine(P1829Row($"{n} units / {(wave ? "2-wave" : "1 board")} / {(adaptive ? "adaptive" : "fixed HP")} / enemy {(normal ? "normal Resource" : "Resource 999")}", c));
                                    }

                        sb.AppendLine();
                    }
                }
                finally { RestoreScalars(saved); }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            File.WriteAllText(DocPath("ENEMY_BOARD_MATRIX_P1829_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ (4) cap hits at the 21 and 24 clash targets
        [Test, Explicit("P1829")]
        public void P1829_B_CapHits()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 48;
            var sb = new StringBuilder("# P1829 B - cap hits against MaxCombatTicks 28 with adaptive HP on, " + seeds + " seeds per cell\n\n");
            sb.AppendLine("Chapter-3 stages 3-27 (real enemy deck) and 3-30 (boss deck), 9v9 board, capped production AUTO both sides, the chapter-3 representative player (R3-R5, levels 10-20, BS gates), adaptive HP re-calibrated at an explicit target of 21 and of 24 clashes. A cap hit = the battle reaches clash 28 without a KO. `AdaptiveHardCap` = 28 (read from `BattleRules`).\n");
            sb.AppendLine("| stage | target | battles | cap hits | avg clashes | within +-2 of target | fallbacks | player win | stall |\n|---|---|---|---|---|---|---|---|---|");
            try
            {
                BattleRules.SetAdaptiveLength(true); ReleaseFlags.SetCardSkillsForTests(true);
                Dictionary<string, int[]> saved = ApplyBsScalars();
                try
                {
                    ProfileConfig profile = P1631Profile("starter", 3);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    var (blo, bhi) = P1829Band(3);
                    List<Card> band = pool.Where(c => !c.Retired && c.Rarity >= blo && c.Rarity <= bhi).OrderBy(c => c.Id).ToList();
                    Func<string, (int, int)> lv = P1829Levels(3, byId);
                    foreach (string id in new[] { "3-27", "3-30" })
                        foreach (int target in new[] { 21, 24 })
                        {
                            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                            int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, id);
                            var t = new MatchSetup
                            {
                                PlayerDeck = (p, r) => band.OrderBy(_ => r.Next()).Take(10).ToList(), EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds),
                                PlayerAvatarHp = empire.StartingAvatarHealth, PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 3, EnemySlotCap = 3, EnemySkillLevel = 3,
                                PlayerCardLevels = lv, StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy,
                            };
                            PCell c = RunCell("", pool, profile, id, 3, id == "3-30", t, LeverKnobs(id, 3, new Lever { Name = "x" }), seeds, tierHp, target);
                            sb.AppendLine($"| {id} | {target} | {c.N} | {c.CapHits} ({Pc(c.Avg(c.CapHits))}) | {F1(c.Avg(c.Clashes))} | {Pc(c.Avg(c.Within2))} | {c.Fallbacks} | {Pc(c.Win)} | {Pc(c.Avg(c.Stalled))} |");
                        }
                }
                finally { RestoreScalars(saved); }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            File.WriteAllText(DocPath("CAP_HITS_P1829_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ (5) tutorial
        [Test, Explicit("P1829")]
        public void P1829_C_Tutorial()
        {
            List<Card> pool = LoadPool();
            var sb = new StringBuilder("# P1829 C - tutorial 3v3 with reserve options and the tutorial Energy setter\n\n");
            sb.AppendLine("**Is the setter active in the tutorial?** `BattleController.SetEnergyForTutorial` (BattleController.cs:136-142) is called from exactly one place, `GameBootstrap.OnTutorialContinuePressed` at step `FirstCombatResult`, and grants 30 Energy (`tutorialSpellLessonEnergy`, Firestorm's cost). It SETS (not adds) the Energy and only in the scripted first-time tutorial match (`IsTutorialMatch`); normal campaign stages 1-1..1-3 never call it. In this harness 'setter on' = the player's Energy is set to 30 after clash 1; 'setter off' = natural accrual (+18 a clash, +2 per living Back-lane card from 0). The setter matters only where the player can cast: the draft's 1-2 (one cast, Firestorm, from clash 4); 1-1 and 1-3 have no player spell, so on/off is identical there and run once.\n");
            sb.AppendLine("Fixtures: Avatar Lv1 / Castle 1 profile, 1 slot per lane, capped AUTO. Player warrior, bunny, forest (+ reserve in 1-3). Enemy 1-1 warrior, fox, forest; 1-2 archer_elf, drain, fox; 1-3 cyclops, pandora, archer_elf. Fixed enemy Avatar HP found by bisection on the mean clashes (target 5 for 1-1, 6 for 1-2 and 1-3). Shipped reinforcement windows at clash 4 and 8 (leftover Resource). 60 seeds per step. 'reserve shown' = battles in which the reserve card was deployed at a window.\n");
            sb.AppendLine("| stage | reserve | setter | fixed enemy Avatar HP found | player win | avg clashes | avg seconds | watchable share | units alive at end (player / enemy) | reserve deployed |\n|---|---|---|---|---|---|---|---|---|---|");
            ProfileConfig tp = new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice };
            var tEmpire = new PlayerEmpireData(); tEmpire.SetLevelsForTesting(1, 1, barracksLevel: 25); tEmpire.InitializeTCGModifiers();
            var fixtures = new List<(string id, string[] enemy, int target, string reserve, bool spell, bool setter)>
            {
                ("1-1", new[] { "warrior", "fox", "forest" }, 5, "none", false, false),
                ("1-2", new[] { "archer_elf", "drain", "fox" }, 6, "none", true, false), ("1-2", new[] { "archer_elf", "drain", "fox" }, 6, "none", true, true),
            };
            foreach (string reserve in new[] { "none", "butcher", "novice_knight" })
                fixtures.Add(("1-3", new[] { "cyclops", "pandora", "archer_elf" }, 6, reserve, false, false));
            foreach (var f in fixtures)
            {
                string[] pdeck = f.reserve == "none" ? new[] { "warrior", "bunny", "forest" } : new[] { "warrior", "bunny", "forest", f.reserve };
                Func<int, (PCell, double, int)> Probe = hp =>
                {
                    var cell = new PCell(); double sumTicks = 0; int reserveDeployed = 0;
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(60))
                    {
                        var setup = new MatchSetup
                        {
                            PlayerDeck = (p, r) => DeckOf(p, pdeck), EnemyDeck = (p, r) => DeckOf(p, f.enemy), PlayerAvatarHp = tEmpire.StartingAvatarHealth, EnemyAvatarHp = hp,
                            PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 1, EnemySlotCap = 1, EnemySkillLevel = 1,
                        };
                        var (pk, ek) = P1631Knobs("1-1", 1, 28, false); pk.EmptyBoardRamp = true; ek.Policy = CasterPolicy.None;
                        pk.ReinforcementWindows = new[] { 4, 8 };
                        if (!f.spell) pk.Policy = CasterPolicy.None; else { pk.EarliestCastCompleted = 3; pk.MaxCastsPerBattle = 1; }
                        if (f.setter) pk.TutorialEnergyAfterClash1 = 30;
                        MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, tp, pk, ek, seed, NewController, Dispose, setup);
                        if (r2 == null) continue;
                        Accumulate(cell, r2, hp, false, f.target); sumTicks += r2.Ticks; if (r2.Reinforcements > 0) reserveDeployed++;
                    }

                    return (cell, cell.N == 0 ? 0 : sumTicks / cell.N, reserveDeployed);
                };
                int lo = 1, hi = 20000;
                while (lo < hi) { int mid = (lo + hi) / 2; if (Probe(mid).Item2 < f.target) lo = mid + 1; else hi = mid; }
                var (best, _, rd) = Probe(lo);
                sb.AppendLine($"| {f.id} | {f.reserve} | {(f.spell ? (f.setter ? "on (30 after clash 1)" : "off") : "n/a (no player spell)")} | {lo}{(lo >= 20000 ? " (bisection hit the ceiling: no HP gives the target)" : "")} | {Pc(best.Win)} | {F1(best.Avg(best.Clashes))} | {F1(best.Avg(best.Seconds))} s | {Pc(best.Clashes <= 0 ? 0 : best.Watchable / best.Clashes)} | {F1(best.Avg(best.UnitsEnd))} / {F1(best.Avg(best.EnemyUnitsEnd))} | {rd} of {best.N} |");
            }

            File.WriteAllText(DocPath("TUTORIAL_FIXTURES_P1829_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ (6) skill sweep
        [Test, Explicit("P1829")]
        public void P1829_D_SkillSweep()
        {
            List<Card> pool = LoadPool();
            const int seeds = 24, mseeds = 40;
            var sb = new StringBuilder("# P1829 D - skill L1 vs L5, all six archetypes, scalar multipliers 0.5 / 1.0 / 1.5 / 2.0\n\n");
            sb.AppendLine("Scalar table = BS v7 (Hex, Shield, Mend 1/2/3/5/7; Ash 1/2/3/4/6; Strategist Resource gain 1/2/3/5/7; Perfect Energy gain 2/4/6/9/12) times the multiplier, round half up, minimum 1 (at L1 the 0.5 and 1.0 multipliers both give 1: the sweep is degenerate at low levels, as BS noted). Deck: archetype-heavy (up to 10 cards of the archetype from the chapter band R1-R3 / R2-R4 / R3-R5), tested skill on every card of the archetype, card level 100, all other cards skill 1. Part 1 = enemy boards of 5 and 9 units (Resource 999, 1 board), fixed authored HP, " + seeds + " seeds. Part 2 = adaptive HP on the 5-unit board at multipliers 1.0 and 2.0. Part 3 = mirror (equal Avatar HP and economy, random same-kind opponent at skill 1, chapter-2 band), " + mseeds + " seeds per kind. Delta = skill 5 minus skill 1 in win-rate points; 3-star delta in points.\n");
            var mult = new[] { 0.5, 1.0, 1.5, 2.0 };
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            try
            {
                sb.AppendLine("## Part 1 - fixed authored HP on enemy boards\n").AppendLine("| chapter | enemy units | archetype | multiplier | win L1 / L5 | delta win | 3-star L1 / L5 | units alive at end L1 / L5 | avg clashes L1 / L5 |\n|---|---|---|---|---|---|---|---|---|");
                foreach (var chp in EnemyBoardChapters)
                    foreach (int n in new[] { 5, 9 })
                        foreach (string arch in SkillArchetypes)
                            foreach (double m in mult)
                            {
                                Dictionary<string, int[]> saved = ApplyScaledScalars(m);
                                try
                                {
                                    PCell a = P1829Board(pool, chp, n, false, false, false, seeds, null, arch, 1, m, true), b = P1829Board(pool, chp, n, false, false, false, seeds, null, arch, 5, m, true);
                                    sb.AppendLine($"| {chp.ch} | {n} | {arch} | {m:0.0} | {Pc(a.Win)} / {Pc(b.Win)} | {100 * (b.Win - a.Win):+0.0;-0.0} | {Pc(a.Avg(a.Stars3))} / {Pc(b.Avg(b.Stars3))} | {F1(a.Avg(a.UnitsEnd))} / {F1(b.Avg(b.UnitsEnd))} | {F1(a.Avg(a.Clashes))} / {F1(b.Avg(b.Clashes))} |");
                                }
                                finally { RestoreScalars(saved); }
                            }

                sb.AppendLine().AppendLine("## Part 2 - adaptive HP on the 5-unit board\n").AppendLine("| chapter | archetype | multiplier | win L1 / L5 | 3-star L1 / L5 (delta points) | units alive at end L1 / L5 | avg clashes L1 / L5 |\n|---|---|---|---|---|---|---|");
                foreach (var chp in EnemyBoardChapters)
                    foreach (string arch in SkillArchetypes)
                        foreach (double m in new[] { 1.0, 2.0 })
                        {
                            Dictionary<string, int[]> saved = ApplyScaledScalars(m);
                            try
                            {
                                PCell a = P1829Board(pool, chp, 5, false, true, false, seeds, null, arch, 1, m, true), b = P1829Board(pool, chp, 5, false, true, false, seeds, null, arch, 5, m, true);
                                sb.AppendLine($"| {chp.ch} | {arch} | {m:0.0} | {Pc(a.Win)} / {Pc(b.Win)} | {Pc(a.Avg(a.Stars3))} / {Pc(b.Avg(b.Stars3))} ({100 * (b.Avg(b.Stars3) - a.Avg(a.Stars3)):+0.0;-0.0}) | {F1(a.Avg(a.UnitsEnd))} / {F1(b.Avg(b.UnitsEnd))} | {F1(a.Avg(a.Clashes))} / {F1(b.Avg(b.Clashes))} |");
                            }
                            finally { RestoreScalars(saved); }
                        }

                sb.AppendLine().AppendLine("## Part 3 - mirror\n").AppendLine("| archetype | multiplier | win L1 | win L5 | delta (points) | in +8..+15 |\n|---|---|---|---|---|---|");
                ProfileConfig mp = P1631Profile("starter", 2);
                var mEmpire = new PlayerEmpireData(); mEmpire.SetLevelsForTesting(mp.AvatarLevel, mp.CastleLevel, barracksLevel: 25); mEmpire.InitializeTCGModifiers();
                var kinds = new[] { (1, 3), (2, 4), (4, 5) };
                foreach (string arch in SkillArchetypes)
                    foreach (double m in mult)
                    {
                        Dictionary<string, int[]> saved = ApplyScaledScalars(m);
                        try
                        {
                            int[] strat = BsStrategistResource.Select(v => Scale(v, m)).ToArray(), perf = BsPerfectEnergy.Select(v => Scale(v, m)).ToArray();
                            double[] w = new double[2]; int[] nn = new int[2];
                            for (int ki = 0; ki < 2; ki++)
                            {
                                int level = ki == 0 ? 1 : 5;
                                foreach (var kd in kinds)
                                {
                                    List<Card> range = pool.Where(c => !c.Retired && c.Rarity >= kd.Item1 && c.Rarity <= kd.Item2).ToList();
                                    List<Card> archCards = range.Where(c => CardSkillCatalog.ArchetypeOf(c.Id) == arch).ToList();
                                    if (archCards.Count < 3) archCards = pool.Where(c => !c.Retired && CardSkillCatalog.ArchetypeOf(c.Id) == arch).OrderBy(c => Math.Abs(c.Rarity - (kd.Item1 + kd.Item2) / 2.0)).Take(Math.Max(3, archCards.Count)).ToList();
                                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(mseeds))
                                    {
                                        var setup = new MatchSetup
                                        {
                                            PlayerDeck = (p, r) => { var ch = archCards.OrderBy(_ => r.Next()).Take(10).ToList(); ch.AddRange(range.Where(c => !archCards.Contains(c) && !ch.Contains(c)).OrderBy(_ => r.Next()).Take(10 - ch.Count)); return ch; },
                                            EnemyDeck = (p, r) => range.OrderBy(_ => r.Next()).Take(10).ToList(), PlayerAvatarHp = mEmpire.StartingAvatarHealth, EnemyAvatarHp = mEmpire.StartingAvatarHealth, SymmetricDeploy = true, PlayerFormation = 0,
                                            PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), EnemySkillLevel = 1, StrategistResourceGain = strat, PerfectEnergyGain = perf,
                                        };
                                        var (pk, ek) = P1631Knobs("2-10", 2, 28, false); pk.EmptyBoardRamp = true;
                                        MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, mp, pk, ek, seed, NewController, Dispose, setup);
                                        if (r2 == null) continue;
                                        nn[ki]++; if (r2.PlayerWon) w[ki]++;
                                    }
                                }
                            }

                            double w1 = w[0] / Math.Max(1, nn[0]), w5 = w[1] / Math.Max(1, nn[1]), d = w5 - w1;
                            sb.AppendLine($"| {arch} | {m:0.0} | {Pc(w1)} | {Pc(w5)} | {100 * d:+0.0;-0.0} | {(d >= 0.08 && d <= 0.15 ? "YES" : d > 0.15 ? "over 15" : "under 8")} |");
                        }
                        finally { RestoreScalars(saved); }
                    }
            }
            finally { ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            File.WriteAllText(DocPath("SKILL_SWEEP_P1829_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
