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
    /// <summary>P1865 (damage/HP ratio sweep with fixed-point damage), P1853 (BS P1848 skill totals) and P1856 (policy risk of the adaptive HP dry run). Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static double Pctl(List<int> v, double p)
        {
            if (v.Count == 0) return 0;
            List<int> s = v.OrderBy(x => x).ToList(); double idx = p * (s.Count - 1); int lo = (int)Math.Floor(idx), hi = (int)Math.Ceiling(idx);
            return s[lo] + (s[hi] - s[lo]) * (idx - lo);
        }

        private static readonly (string name, double frac, double hp, double overkill)[] P1865Settings =
        {
            ("baseline 1.0", 0, 1.0, 1.0),
            ("ratio 0.5 damage only", 0.5, 1.0, 1.0), ("ratio 0.33 damage only", 0.33, 1.0, 1.0), ("ratio 0.25 damage only", 0.25, 1.0, 1.0), ("ratio 0.2 damage only", 0.2, 1.0, 1.0), ("ratio 0.15 damage only", 0.15, 1.0, 1.0), ("ratio 0.11 damage only", 0.11, 1.0, 1.0),
            ("ratio 0.5 HP only (HP x2)", 0, 2.0, 1.0), ("ratio 0.33 HP only (HP x3)", 0, 3.0, 1.0), ("ratio 0.25 HP only (HP x4)", 0, 4.0, 1.0), ("ratio 0.2 HP only (HP x5)", 0, 5.0, 1.0), ("ratio 0.15 HP only (HP x6.7)", 0, 6.67, 1.0), ("ratio 0.11 HP only (HP x9)", 0, 9.0, 1.0),
            ("pair tutorial HP 1.5 / dmg 0.75", 0.75, 1.5, 1.0), ("pair ch1 HP 2.5 / dmg 0.50", 0.50, 2.5, 1.0), ("pair ch2 HP 3.0 / dmg 0.45", 0.45, 3.0, 1.0), ("pair ch3 HP 3.5 / dmg 0.40", 0.40, 3.5, 1.0),
            ("pair tutorial, overkill 0.0", 0.75, 1.5, 0.0), ("pair ch1, overkill 0.0", 0.50, 2.5, 0.0), ("pair ch2, overkill 0.0", 0.45, 3.0, 0.0), ("pair ch3, overkill 0.0", 0.40, 3.5, 0.0),
        };

        private const string P1865Header = "| board | setting | adaptive | clashes | seconds | both-sides-alive clashes (share) | unit survival median / p10 (clashes) | stall | cap hits | Avatar HP lost to overflow / to siege | survivors p / e | 3-star | win |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|";

        private static string P1865Row(string board, string setting, bool adaptive, PCell c) =>
            $"| {board} | {setting} | {(adaptive ? "on" : "off")} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {F1(c.Avg(c.Watchable))} ({Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)}) | {F1(Pctl(c.Life, 0.5))} / {F1(Pctl(c.Life, 0.1))} | {Pc(c.Avg(c.Stalled))} | {Pc(c.Avg(c.CapHits))} | {F1(c.Avg(c.Overflow))} / {F1(c.Avg(c.Siege))} | {F1(c.Avg(c.UnitsEnd))} / {F1(c.Avg(c.EnemyUnitsEnd))} | {Pc(c.Avg(c.Stars3))} | {Pc(c.Win)} |";

        [Test, Explicit("P1865")]
        public void P1865_LethalityRatioSweep()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 24;
            var sb = new StringBuilder("# P1865 - damage/HP ratio sweep with fixed-point damage (replaces the P1852 grid), " + seeds + " seeds per cell\n\n");
            sb.AppendLine("Boards: the BS P1832 authored boards only (chapter 1 five units, chapter 2 seven, chapter 3 nine; Resource 999 enemy, one board, no second wave); player = the P1829 representative deck and levels (skills at their BS gates, BS v7 scalars, which do nothing here as the deck is not archetype-heavy). Lethality is applied to BOTH sides. **Damage**: fixed-point - every clash a unit hits for floor(base damage x ratio + the remainder carried from earlier clashes), so a unit with 2 damage at ratio 0.25 hits for 0 in three clashes and 2 in the fourth (damage can be 0 in a clash; the overflow and siege damage use the same Attack). **HP only**: every unit's Max HP times 1/ratio (damage unchanged), the equivalent ratio. **Pairs** (BS P1846 / P1865): HP multiplier and damage multiplier together, fractional damage. **Overkill 0.0**: when both boards still have a living unit, the Avatar damage that clash (the overflow of kills) is refunded; 1.0 = as shipped. Survival = the clashes a unit stays alive from its first clash (all units of both sides, reinforcements included; units alive at the end count to the last clash). Overflow = Avatar HP lost in clashes where both sides had a unit; siege = Avatar HP lost in clashes where one board was empty. Adaptive = harness re-implementation of the real algorithm (target = the real target of stage 1-6 / 2-10 / 3-1); fixed = the stage tier HP. Cap hit = a battle reaching clash 28 without a KO. Stars are computed against the same target.\n");
            sb.AppendLine(P1865Header);
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            try
            {
                var matched = new (int ch, string stage, int lo, int hi, int n)[] { (1, "1-6", 1, 2, 5), (2, "2-10", 2, 3, 7), (3, "3-1", 3, 4, 9) };
                foreach (var chp in matched)
                    foreach (var st in P1865Settings)
                        foreach (bool adaptive in new[] { true, false })
                        {
                            PCell c = P1829Board(pool, (chp.ch, chp.stage, chp.lo, chp.hi), chp.n, false, adaptive, false, seeds, P1829Levels(chp.ch, byId), null, 1, 1.0, false, 0, 0, st.hp, st.frac, st.overkill);
                            sb.AppendLine(P1865Row($"ch{chp.ch} / {chp.n} units", st.name, adaptive, c));
                        }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            sb.AppendLine("\n## Reinforcement windows in production code\n\n`Assets/Scripts/Battle/BattleController.cs:191` `public static readonly int[] ReinforcementTicks = { 4, 8 };`, `:196-197` `IsReinforcementWindowOpen => Phase == BattlePhase.Combat && Array.IndexOf(ReinforcementTicks, TickCount) >= 0`, and `:807` `TryDeployReinforcement` returns false unless the window is open. The UI reads the same array (`BattleFormationV3Layout.cs:113`).");
            File.WriteAllText(DocPath("LETHALITY_RATIO_SWEEP_P1865_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ P1853: BS P1848 skill totals
        [Test, Explicit("P1853")]
        public void P1853_SkillTotals()
        {
            List<Card> pool = LoadPool();
            const int seeds = 24;
            var sb = new StringBuilder("# P1853 - BS P1848 skill totals per battle, L1 vs L5 (" + seeds + " seeds per cell)\n\n");
            sb.AppendLine("Totals per battle for L1..L5 (BS P1848): Hex 6/12/18/24/30 over 6 activations, Mend 6/12/18/24/30 over 6, Shield 6/12/18/24/30 over 6, Ash 4/8/12/16/20 over 4 activations (a heal of 1..5 at clash start while the unit is below 50% of its own HP), Strategist Resource 3/6/9/12/15 over 3 reinforcement windows (1..5 each, never above the Resource cap, which is set to 20 with a starting Resource of 12 for the player, and the player windows are clashes 4, 8 and 12), Perfect Energy 20/30/40/50/60 over 5 activations (4/6/8/10/12 each, one per clash while a skilled Perfect unit stands in the Back lane, never above Energy 100). Implemented in test code: per-activation magnitudes 1..5 (Perfect 4..12) in the scalar table; for Hex, Mend and Shield the trigger flag is reset after each firing until the battle's activation budget of 6 is spent (units that would fire beyond the budget are marked used before the clash); Ash heals through a harness heal with a budget of 4 (the shipped survive-once trigger of Ash stays and is not counted); the Strategist and Perfect gains are paid per window / per clash instead of per play. The activation counts include the other archetypes' level-1 skills on the filler cards of the deck. Authored P1832 boards only (chapter 1 five units, chapter 2 seven, chapter 3 nine), enemy Resource 999, one board. Deck: archetype-heavy (up to 10 cards of the archetype from the chapter band R1-R3 / R2-R4 / R3-R5), tested skill on every card of the archetype, card level 100. Two lethality settings: **as shipped** and **the BS chapter pair** (ch1 HP 2.5 / dmg 0.50, ch2 3.0 / 0.45, ch3 3.5 / 0.40, fixed-point damage). Survival = median clashes a unit stays alive; extra deployed = player units on the board at lock-in plus reinforcements (average per battle).\n");
            sb.AppendLine("| chapter | lethality | archetype | adaptive | skill | win | 3-star | survivors p / e | survival median (clashes) | Avatar HP left | activations / battle | Resource gained avg / max | Energy gained avg / max | units deployed + reinforced | clashes |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = SkillTable().ToDictionary(kv => kv.Key, kv => (int[])kv.Value.Clone());
            var strategistRows = new List<string>();
            try
            {
                Dictionary<string, int[]> t = SkillTable();
                t["HexSparkDamage"] = new[] { 1, 2, 3, 4, 5 }; t["ShieldDiscipline"] = new[] { 1, 2, 3, 4, 5 }; t["BattleMend"] = new[] { 1, 2, 3, 4, 5 }; t["AshRebirth"] = new[] { 1, 2, 3, 4, 5 };
                t["StrategistDraw"] = new[] { 1, 1, 1, 1, 1 }; t["PerfectBackDraw"] = new[] { 1, 1, 1, 1, 1 };
                int[] strat = { 1, 2, 3, 4, 5 }, perf = { 4, 6, 8, 10, 12 };
                var rows = new (int ch, string stage, int lo, int hi, int n, double frac, double hp)[] { (1, "1-6", 1, 2, 5, 0.50, 2.5), (2, "2-10", 2, 3, 7, 0.45, 3.0), (3, "3-1", 3, 4, 9, 0.40, 3.5) };
                foreach (var rw in rows)
                    foreach (bool pair in new[] { false, true })
                        foreach (string arch in SkillArchetypes)
                            foreach (bool adaptive in new[] { true, false })
                            {
                                var cells = new Dictionary<int, PCell>();
                                foreach (int k in new[] { 1, 5 })
                                {
                                    PCell c = P1829Board(pool, (rw.ch, rw.stage, rw.lo, rw.hi), rw.n, false, adaptive, false, seeds, null, arch, k, 1.0, true, 3, 0, pair ? rw.hp : 1.0, pair ? rw.frac : 0, 1.0, arch == "StrategistDraw", new[] { 4, 8, 12 }, strat, perf);
                                    cells[k] = c;
                                    sb.AppendLine($"| {rw.ch} | {(pair ? "BS pair" : "as shipped")} | {arch} | {(adaptive ? "on" : "off")} | L{k} | {Pc(c.Win)} | {Pc(c.Avg(c.Stars3))} | {F1(c.Avg(c.UnitsEnd))} / {F1(c.Avg(c.EnemyUnitsEnd))} | {F1(Pctl(c.Life, 0.5))} | {Pc(c.Avg(c.AvatarFrac))} | {F1(c.Avg(c.Act))} | {F1(c.Avg(c.StratSum))} / {c.StratMax} | {F1(c.Avg(c.PerfSum))} / {c.PerfMax} | {F1(c.Avg(c.Extra))} | {F1(c.Avg(c.Clashes))} |");
                                }

                                if (arch == "StrategistDraw")
                                    strategistRows.Add($"| {rw.ch} | {(pair ? "BS pair" : "as shipped")} | {(adaptive ? "on" : "off")} | {F1(cells[1].Avg(cells[1].Extra))} -> {F1(cells[5].Avg(cells[5].Extra))} ({cells[5].Avg(cells[5].Extra) - cells[1].Avg(cells[1].Extra):+0.00;-0.00}) | {Pc(cells[1].Win)} -> {Pc(cells[5].Win)} ({100 * (cells[5].Win - cells[1].Win):+0.0;-0.0}) | {F1(cells[1].Avg(cells[1].StratSum))} -> {F1(cells[5].Avg(cells[5].StratSum))} |");
                            }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            sb.AppendLine("\n## Strategist (highest-risk skill): extra units and win rate, L1 -> L5\n\n| chapter | lethality | adaptive | units deployed + reinforced (L1 -> L5, delta) | win (L1 -> L5, delta points) | Resource gained per battle (L1 -> L5) |\n|---|---|---|---|---|---|");
            foreach (string r in strategistRows) sb.AppendLine(r);
            File.WriteAllText(DocPath("SKILL_TOTALS_P1853_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ P1856: policy risk of the adaptive HP dry run
        [Test, Explicit("P1856")]
        public void P1856_PolicyRisk()
        {
            List<Card> pool = LoadPool();
            const int seeds = 30;
            var stages = new (string id, int ch, bool boss)[] { ("1-4", 1, false), ("1-8", 1, false), ("2-10", 2, false), ("3-30", 3, true) };
            var sb = new StringBuilder("# P1856 - policy risk of the adaptive HP dry run (" + seeds + " seeds per cell)\n\n");
            sb.AppendLine("Production setup per stage: the stage's real enemy deck, enemy deployed by `SimpleAIOpponent`, the enemy Avatar HP = the real `AdaptiveEnemyHp.Compute` of a captured snapshot (the dry run replays the player's real formation and then plays a player who **casts spells and reinforces**: `Reinforce` at clashes 4 and 8 and the HumanLike caster, the same assumption as `ApplyPlayerPolicy` in cr-1733; this worktree has the earlier equivalent code in `AdaptiveEnemyHp.Run`, `2d1f6f02e` is not merged). The final battle then uses that HP with three player policies: **casts and reinforces**, **reinforces only** (no spells), **neither** (no spells, no reinforcement). Chapter 1 stages: the starter squad (AUTO, production), chapter 2 and 3: the P1631 mid deck at the chapter profile; formation AUTO; cap 28; adaptive rules on; the target is `AdaptiveEnemyHp.TargetTicks`; stars 3 / 2 / 1 at target+1 / +3 / more, 0 for a loss.\n");
            sb.AppendLine("| stage | target | policy | win | clashes avg | clashes median | stars avg | 3-star | 2+ star | within +-2 of target | cap hits |\n|---|---|---|---|---|---|---|---|---|---|---|");
            BattleRules.SetAdaptiveLength(true);
            try
            {
                foreach (var st in stages)
                {
                    ProfileConfig profile = st.ch == 1 ? new ProfileConfig { Label = "A1/C1", AvatarLevel = 1, CastleLevel = 1, Tier = AIDifficultyTier.Novice } : P1631Profile("starter", st.ch);
                    var empire = new PlayerEmpireData(); empire.SetLevelsForTesting(profile.AvatarLevel, profile.CastleLevel, barracksLevel: 25); empire.InitializeTCGModifiers();
                    CampaignStageData stage = CampaignMapPresenter.GetStageForTests(st.id);
                    Func<List<Card>, System.Random, List<Card>> deck = st.ch == 1 ? (p, r) => DeckOf(p, StarterDeckIds) : P1631Deck("mid", st.ch);
                    int target = AdaptiveEnemyHp.TargetTicks(st.id, st.boss);
                    var cells = new Dictionary<string, (int n, int wins, List<int> clashes, int stars, int s3, int s2, int w2, int caps)>();
                    foreach (string pol in new[] { "casts and reinforces", "reinforces only", "neither" }) cells[pol] = (0, 0, new List<int>(), 0, 0, 0, 0, 0);
                    foreach (int seed in BattleRedesignScenarioRunner.Seeds(seeds))
                    {
                        MatchSetup Setup(int hp, bool capture) => new MatchSetup { PlayerDeck = deck, EnemyDeck = (p, r) => DeckOf(p, stage.enemyDeckCardIds), PlayerAvatarHp = empire.StartingAvatarHealth, EnemyAvatarHp = hp, PlayerFormation = 1, EnemySkillLevel = st.ch, CaptureSnapshot = capture, StageId = st.id, IsBoss = st.boss };
                        var (cpk, cek) = P1631Knobs(st.id, st.ch, 1, false);
                        MatchRecord cap = BattleRedesignScenarioRunner.PlayOne(pool, profile, cpk, cek, seed, NewController, Dispose, Setup(100000, true));
                        if (cap?.Snapshot == null) continue;
                        int hp = AdaptiveEnemyHp.Compute(cap.Snapshot).EnemyMaxHp;
                        foreach (string pol in cells.Keys.ToList())
                        {
                            var (pk, ek) = P1631Knobs(st.id, st.ch, 28, false); pk.EmptyBoardRamp = true;
                            if (pol != "casts and reinforces") pk.Policy = CasterPolicy.None;
                            if (pol == "neither") pk.ReinforcementWindows = new int[0];
                            MatchRecord r = BattleRedesignScenarioRunner.PlayOne(pool, profile, pk, ek, seed, NewController, Dispose, Setup(hp, false));
                            if (r == null) continue;
                            var c = cells[pol]; c.n++; if (r.PlayerWon) c.wins++; c.clashes.Add(r.Ticks);
                            int stars = AdaptiveEnemyHp.Stars(r.PlayerWon, r.Ticks, target); c.stars += stars; if (stars >= 3) c.s3++; if (stars >= 2) c.s2++;
                            if (Math.Abs(r.Ticks - target) <= 2) c.w2++;
                            if (r.Ticks >= BattleRules.AdaptiveHardCap && r.End != EndKind.Ko) c.caps++;
                            cells[pol] = c;
                        }
                    }

                    foreach (var kv in cells)
                    {
                        var c = kv.Value; double n = Math.Max(1, c.n);
                        sb.AppendLine($"| {st.id}{(st.boss ? " boss" : "")} | {target} | {kv.Key} | {Pc(c.wins / n)} | {F1(c.clashes.Count == 0 ? 0 : c.clashes.Average())} | {F1(Pctl(c.clashes, 0.5))} | {F1(c.stars / n)} | {Pc(c.s3 / n)} | {Pc(c.s2 / n)} | {Pc(c.w2 / n)} | {Pc(c.caps / n)} |");
                    }
                }
            }
            finally { BattleRules.SetAdaptiveLength(false); }

            File.WriteAllText(DocPath("POLICY_RISK_P1856_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
