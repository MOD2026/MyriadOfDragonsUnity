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
    /// <summary>P1845: real stages 1-1..1-3 through the production setup, the Resource question, and the lethality sweep. Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        // ------------------------------------------------------------------ (1) real stages 1-1, 1-2, 1-3
        [Test, Explicit("P1845")]
        public void P1845_A_RealStages()
        {
            List<Card> pool = LoadPool();
            var np = new PlayerProfile { LoadStatus = SaveLoadStatus.NewGame };
            GameBootstrap.SeedIfNewProfileForTests(np); np.ApplyDataToEmpire();
            int l1 = np.Empire.StartingAvatarHealth; int ar = np.Data.avatarLevel, cs = np.Data.castleLevel;
            var probe = new PlayerEmpireData(); probe.SetLevelsForTesting(ar, cs, barracksLevel: 25); probe.InitializeTCGModifiers();
            var profile = new ProfileConfig { Label = "A" + ar + "/C" + cs, AvatarLevel = ar, CastleLevel = cs, Tier = AIDifficultyTier.Novice };
            var sb = new StringBuilder("# P1845 (1) - the REAL stages 1-1, 1-2, 1-3 through the production setup\n\n");
            sb.AppendLine($"Production setup: a new profile as `GameBootstrap` seeds it (Avatar level {ar}, Castle level {cs}), player Avatar HP {l1}, Resource cap {probe.ResourceCap}, turn-1 Resource {probe.Turn1Resource}; the production starter squad ({string.Join(", ", StarterDeckIds)}) deployed by the production `AutoFormation.Deploy` (AUTO); the enemy deck is the stage's own `enemyDeckCardIds` from `CampaignMapPresenter` (1-1 giant_worms, mountain_harpy, snake_archer; 1-2 fire_worm, butcher, cursed_soldier; 1-3 ogre, werewolf, wood_wizard) deployed by `SimpleAIOpponent`; the enemy Avatar HP is `SoloAIScalingSystem.TierHpForStage`; adaptive HP OFF (shipped cap 12, shipped overtime); the player equips firestorm, mend, war_cry and casts like a player (HumanLike); the enemy spell is none / vital_spark / cinder_lash (AiGated, one cast from clash 4) as P1566. 100 seeds per cell.\n");
            sb.AppendLine("Variants isolate why the BS fixture loses: **V0** = production; **V1** = V0 with the 1-slot-per-lane cap on both sides; **V2** = V0 but the player has only the three BS cards (warrior, bunny, forest); **V3** = the BS fixture (those three cards vs the BS enemy deck, 1 slot per lane, no spells) at the real enemy HP.\n");
            sb.AppendLine("| stage | variant | player win | avg clashes | units deployed player / enemy | player Avatar HP end / start | enemy Avatar HP end / start | enemy HP used |\n|---|---|---|---|---|---|---|---|");
            var bs = new Dictionary<string, string[]> { { "1-1", new[] { "warrior", "fox", "forest" } }, { "1-2", new[] { "archer_elf", "drain", "fox" } }, { "1-3", new[] { "cyclops", "pandora", "archer_elf" } } };
            foreach (string id in new[] { "1-1", "1-2", "1-3" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(id);
                int eHp = SoloAIScalingSystem.TierHpForStage(l1, id);
                string[] enemySpell = id == "1-1" ? new string[0] : id == "1-2" ? new[] { "vital_spark" } : new[] { "cinder_lash" };
                foreach (string variant in new[] { "V0 production", "V1 slot cap 1", "V2 three player cards", "V3 BS fixture" })
                {
                    var setup = new MatchSetup { PlayerDeck = (p, r) => DeckOf(p, variant.StartsWith("V2") || variant.StartsWith("V3") ? new[] { "warrior", "bunny", "forest" } : StarterDeckIds), EnemyDeck = (p, r) => DeckOf(p, variant.StartsWith("V3") ? bs[id] : stage.enemyDeckCardIds), PlayerAvatarHp = l1, EnemyAvatarHp = eHp, PlayerFormation = variant.StartsWith("V0") || variant.StartsWith("V2") ? 1 : 4, EnemySkillLevel = 1 };
                    if (variant.StartsWith("V1") || variant.StartsWith("V3")) { setup.StagedDeploy = true; setup.PlayerSlotCap = 1; setup.EnemySlotCap = 1; }
                    ScenarioKnobs pk = Ch1Shipped(variant.StartsWith("V3") ? CasterPolicy.None : CasterPolicy.HumanLike, new[] { "firestorm", "mend", "war_cry" }, false);
                    ScenarioKnobs ek = Ch1Shipped(enemySpell.Length == 0 || variant.StartsWith("V3") ? CasterPolicy.None : CasterPolicy.AiGated, enemySpell, true);
                    List<MatchRecord> rs = Records(pool, profile, pk, ek, setup, 100);
                    double n = Math.Max(1, rs.Count);
                    sb.AppendLine($"| {id} | {variant} | {Pc(rs.Count(r => r.PlayerWon) / n)} | {F1(rs.Average(r => r.Ticks))} | {F1(rs.Average(r => r.PlayerDeployed))} / {F1(rs.Average(r => r.EnemyDeployed))} | {F1(rs.Average(r => r.PlayerAvatarEnd))} / {rs[0].PlayerAvatarMax} | {F1(rs.Average(r => r.EnemyAvatarEnd))} / {rs[0].EnemyAvatarMax} | {eHp} |");
                }
            }

            File.WriteAllText(DocPath("REAL_STAGES_P1845_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ (2) Resource at each clash
        [Test, Explicit("P1845")]
        public void P1845_B_Resource()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            var sb = new StringBuilder("# P1845 (2) - why enemy normal Resource gave the same numbers as Resource 999\n\n");
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            try
            {
                sb.AppendLine("Board: the P1832 authored boards, chapter 1 (5 units), 2 (7 units), 3 (9 units); fixed authored HP; the P1829 representative player. `Resource` = the field of `PlayerBattleState`; the controller refills it only through `GainResourceForTurn` (not called by the harness's clash loop), so any change during the battle comes from deployments.\n");
                sb.AppendLine("## Opening Resource (mean of 24 seeds)\n\n| chapter | profile | Resource cap | turn-1 Resource | enemy mode | player Resource before / after deploy | enemy Resource before / after deploy | enemy units deployed |\n|---|---|---|---|---|---|---|---|");
                var chs = new (int ch, string stage, int lo, int hi, int n)[] { (1, "1-6", 1, 2, 5), (2, "2-10", 2, 3, 7), (3, "3-1", 3, 4, 9) };
                foreach (var rw in chs)
                {
                    ProfileConfig profile = P1631Profile("starter", rw.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    int tierHp = SoloAIScalingSystem.TierHpForStage(empire.StartingAvatarHealth, rw.stage);
                    var (blo, bhi) = P1829Band(rw.ch);
                    List<Card> playerBand = pool.Where(c => !c.Retired && c.Rarity >= blo && c.Rarity <= bhi).OrderBy(c => c.Id).ToList();
                    List<Card> enemyBand = pool.Where(c => !c.Retired && c.Rarity >= rw.lo && c.Rarity <= rw.hi).OrderBy(c => c.Id).ToList();
                    foreach (bool normal in new[] { false, true })
                    {
                        var recs = new List<MatchRecord>();
                        var lines = new List<string>();
                        int seedIndex = 0;
                        foreach (int seed in BattleRedesignScenarioRunner.Seeds(24))
                        {
                            seedIndex++; int count = rw.n;
                            var t = new MatchSetup
                            {
                                PlayerDeck = (p, r) => playerBand.OrderBy(_ => r.Next()).Take(10).ToList(), EnemyDeck = (p, r) => AuthoredBoard(enemyBand, rw.ch, count, 1),
                                PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = tierHp, PlayerFormation = 4, StagedDeploy = true, PlayerSlotCap = 3, EnemySlotCap = 3, EnemyUnitCount = count, EnemyNormalResource = normal, EnemySkillLevel = rw.ch,
                                PlayerCardLevels = P1829Levels(rw.ch, byId), StrategistResourceGain = BsStrategistResource, PerfectEnergyGain = BsPerfectEnergy,
                            };
                            var (pk, ek) = LeverKnobs(rw.stage, rw.ch, new Lever { Name = "x" })(28, false);
                            Action<int, BattleController, TurnResolutionResult, MatchRecord> log = null;
                            if (seedIndex <= 2) log = (tick, c, res, rec) => lines.Add($"seed {seed} clash {tick}: player Resource {c.PlayerState.Resource}, enemy Resource {c.EnemyState.Resource}, enemy units alive {c.EnemyState.Lanes.Values.Sum(l => l.Cards.Count(u => u != null && u.IsAlive))}");
                            MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, t, log);
                            if (r2 != null) recs.Add(r2);
                        }

                        double n2 = Math.Max(1, recs.Count);
                        sb.AppendLine($"| {rw.ch} | {profile.Label} | {recs[0].ResEnemyCap} | {empire.Turn1Resource} | {(normal ? "normal Resource" : "Resource 999")} | {F1(recs.Average(r => r.ResPlayerStart))} / {F1(recs.Average(r => r.ResPlayerAfterDeploy))} | {F1(recs.Average(r => r.ResEnemyStart))} / {F1(recs.Average(r => r.ResEnemyAfterDeploy))} | {F1(recs.Average(r => r.EnemyDeployed))} |");
                        if (rw.ch == 2) { sb.AppendLine().AppendLine($"Per-clash Resource, chapter 2, enemy {(normal ? "normal Resource" : "Resource 999")}:").AppendLine("```"); foreach (string l in lines.Take(30)) sb.AppendLine(l); sb.AppendLine("```").AppendLine(); }
                    }
                }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            File.WriteAllText(DocPath("RESOURCE_TRACE_P1845_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ (3)+(4) lethality sweep
        private static readonly (string name, double atk, double hp)[] LethalitySettings =
        {
            ("damage x1.0", 0, 1.0), ("damage x0.7", 0.7, 1.0), ("damage x0.5", 0.5, 1.0), ("damage x0.35", 0.35, 1.0), ("damage x0.25", 0.25, 1.0),
            ("unit HP x1.5", 0, 1.5), ("unit HP x2", 0, 2.0), ("unit HP x3", 0, 3.0), ("unit HP x4", 0, 4.0),
        };

        [Test, Explicit("P1845")]
        public void P1845_C_LethalitySweep()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 24, sseeds = 16, mseeds = 40;
            var sb = new StringBuilder("# P1845 (3)+(4) - lethality sweep on the 5 / 7 / 9 unit boards\n\n");
            sb.AppendLine("Lethality lever, applied to BOTH sides' units at deploy and reinforcement: **damage xK** = every unit Attack times K, rounded half up, minimum 1 (so at x0.25 an Attack of 2 to 4 becomes 1, 5 to 6 becomes 1 or 2, 7 becomes 2: the integer floor limits what a damage scale can do, which is why the HP scale is the cleaner version); **unit HP xK** = every unit Max HP times K (`HpPostMultiplier`). Avatar HP and siege rules unchanged (the siege damage uses the same Attack). Boards: authored enemy boards of 5 / 7 / 9 units at chapter 1 / 2 / 3 stats (the BS P1832 boards where they exist for that chapter and count, otherwise the rarity-ordered authored default), Resource 999 (the normal-Resource mode was identical), no second wave. Player: the P1829 representative deck and levels. Adaptive = harness re-implementation of the real algorithm, target = the real target of stage 1-6 / 2-10 / 3-1; fixed = the stage tier HP. " + seeds + " seeds per board cell, " + sseeds + " per skill cell, " + mseeds + " per kind in the mirror.\n");
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            var hexMend = new List<string>();
            try
            {
                var chs = new (int ch, string stage, int lo, int hi)[] { (1, "1-6", 1, 2), (2, "2-10", 2, 3), (3, "3-1", 3, 4) };
                sb.AppendLine("## Part 1 - boards\n\n| chapter | enemy units | lethality | adaptive | clashes | seconds | watchable clashes (share) | idle-siege clashes | win | units alive at end (player / enemy) | player Avatar HP left |\n|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (var chp in chs)
                    foreach (int n in new[] { 5, 7, 9 })
                        foreach (var st in LethalitySettings)
                            foreach (bool adaptive in new[] { true, false })
                            {
                                PCell c = P1829Board(pool, chp, n, false, adaptive, false, seeds, P1829Levels(chp.ch, byId), null, 1, 1.0, false, 0, st.atk, st.hp);
                                sb.AppendLine($"| {chp.ch} | {n} | {st.name} | {(adaptive ? "on" : "off")} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {F1(c.Avg(c.Watchable))} ({Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)}) | {F1(c.Avg(c.EmptyBoard))} | {Pc(c.Win)} | {F1(c.Avg(c.UnitsEnd))} / {F1(c.Avg(c.EnemyUnitsEnd))} | {Pc(c.Avg(c.AvatarFrac))} |");
                            }

                sb.AppendLine("\n## Part 2 - skill L1 vs L5 at multiplier 1.0 (matched boards: chapter 1 with 5, chapter 2 with 7, chapter 3 with 9 units)\n\n| chapter | archetype | lethality | adaptive | win L1 / L5 | win delta (points) | survivors L1 / L5 | 3-star L1 / L5 | Avatar HP left L1 / L5 | clashes L1 / L5 |\n|---|---|---|---|---|---|---|---|---|---|");
                var matched = new (int ch, string stage, int lo, int hi, int n)[] { (1, "1-6", 1, 2, 5), (2, "2-10", 2, 3, 7), (3, "3-1", 3, 4, 9) };
                foreach (var chp in matched)
                    foreach (string arch in SkillArchetypes)
                        foreach (var st in LethalitySettings)
                            foreach (bool adaptive in new[] { true, false })
                            {
                                PCell a = P1829Board(pool, (chp.ch, chp.stage, chp.lo, chp.hi), chp.n, false, adaptive, false, sseeds, null, arch, 1, 1.0, true, 0, st.atk, st.hp);
                                PCell b = P1829Board(pool, (chp.ch, chp.stage, chp.lo, chp.hi), chp.n, false, adaptive, false, sseeds, null, arch, 5, 1.0, true, 0, st.atk, st.hp);
                                sb.AppendLine($"| {chp.ch} | {arch} | {st.name} | {(adaptive ? "on" : "off")} | {Pc(a.Win)} / {Pc(b.Win)} | {100 * (b.Win - a.Win):+0.0;-0.0} | {F1(a.Avg(a.UnitsEnd))} / {F1(b.Avg(b.UnitsEnd))} | {Pc(a.Avg(a.Stars3))} / {Pc(b.Avg(b.Stars3))} | {Pc(a.Avg(a.AvatarFrac))} / {Pc(b.Avg(b.AvatarFrac))} | {F1(a.Avg(a.Clashes))} / {F1(b.Avg(b.Clashes))} |");
                                if (arch == "HexSparkDamage" || arch == "BattleMend")
                                    hexMend.Add($"{arch}|{chp.ch}|{st.name}|{(adaptive ? "on" : "off")}|{100 * (b.Win - a.Win):+0.0;-0.0}|{b.Avg(b.UnitsEnd) - a.Avg(a.UnitsEnd):+0.00;-0.00}|{100 * (b.Avg(b.AvatarFrac) - a.Avg(a.AvatarFrac)):+0.0;-0.0}|{100 * (b.Avg(b.Stars3) - a.Avg(a.Stars3)):+0.0;-0.0}|{b.Avg(b.Clashes) - a.Avg(a.Clashes):+0.00;-0.00}");
                            }

                sb.AppendLine("\n## Part 3 - mirror (equal Avatar HP and economy, random same-kind opponent at skill 1, chapter-2 band), Hex and Mend\n\n| archetype | lethality | win L1 | win L5 | delta (points) |\n|---|---|---|---|---|");
                ProfileConfig mp = P1631Profile("starter", 2);
                var mEmpire = new PlayerEmpireData(); mEmpire.SetLevelsForTesting(mp.AvatarLevel, mp.CastleLevel, barracksLevel: 25); mEmpire.InitializeTCGModifiers();
                var kinds = new[] { (1, 3), (2, 4), (4, 5) };
                foreach (string arch in new[] { "HexSparkDamage", "BattleMend" })
                    foreach (var st in LethalitySettings)
                    {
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
                                        PlayerCardLevels = id => (100, CardSkillCatalog.ArchetypeOf(id) == arch ? level : 1), EnemySkillLevel = 1,
                                    };
                                    var (pk, ek) = P1631Knobs("2-10", 2, 28, false); pk.EmptyBoardRamp = true;
                                    foreach (ScenarioKnobs k in new[] { pk, ek }) { if (st.atk > 0) k.AtkScale = st.atk; if (st.hp > 1.0) k.HpPostMultiplier = st.hp; }
                                    MatchRecord r2 = BattleRedesignScenarioRunner.PlayOne(pool, mp, pk, ek, seed, NewController, Dispose, setup);
                                    if (r2 == null) continue;
                                    nn[ki]++; if (r2.PlayerWon) w[ki]++;
                                }
                            }
                        }

                        double w1 = w[0] / Math.Max(1, nn[0]), w5 = w[1] / Math.Max(1, nn[1]);
                        sb.AppendLine($"| {arch} | {st.name} | {Pc(w1)} | {Pc(w5)} | {100 * (w5 - w1):+0.0;-0.0} |");
                    }

                sb.AppendLine("\n## Part 4 - do Hex and Mend move? (skill 5 minus skill 1, from Part 2; blank rows removed)\n\n| archetype | chapter | lethality | adaptive | win delta (points) | survivor delta | Avatar HP left delta (points) | 3-star delta (points) | clash delta |\n|---|---|---|---|---|---|---|---|---|");
                foreach (string h in hexMend) sb.AppendLine("| " + h.Replace("|", " | ") + " |");
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            File.WriteAllText(DocPath("LETHALITY_SWEEP_P1845_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
