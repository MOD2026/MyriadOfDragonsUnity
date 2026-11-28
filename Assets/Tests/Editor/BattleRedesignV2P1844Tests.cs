using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P1844 (BS P1832 authored boards, second pass) and P1839 (recurring skill metrics, with and without a cap of 4 activations). Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static readonly Dictionary<string, string[]> P1832Boards = new Dictionary<string, string[]>
        {
            { "1|5|1", new[] { "novice_knight", "goblin_caster", "eastern_sorcerer", "werewolf", "undead_pirate" } },
            { "1|5|2", new[] { "wood_wizard", "zombified_captain", "goblin_caster", "fire_worm", "werewolf" } },
            { "2|7|1", new[] { "goblin_shaman", "cleric", "iron_dragon", "forest", "archer_elf", "fox", "warrior" } },
            { "2|7|2", new[] { "goblin_shaman", "cleric", "iron_dragon", "owl_keeper", "archer_elf", "fox", "werewolf" } },
            { "3|9|1", new[] { "forest", "drain", "ladyinlake", "shaman", "cyclops", "minotaur", "griffin", "persian_assassin", "screaming_knight" } },
            { "3|9|2", new[] { "pandora", "druid", "goblin_witch", "elven_high_lord", "protector", "archer_elf", "fox", "barbarian", "centaur" } },
        };

        private static void SetP1832Overrides() { EnemyBoardAuthoredOverrides.Clear(); foreach (var kv in P1832Boards) EnemyBoardAuthoredOverrides[kv.Key] = kv.Value; }

        [Test, Explicit("P1844")]
        public void P1844_AuthoredBoardsSecondPass()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 24;
            var sb = new StringBuilder("# P1844 - BS P1832 authored boards, second pass (" + seeds + " seeds per cell)\n\n");
            sb.AppendLine("## Verification against card_data.json\n\n| board | cards (rarity attack/health) | missing | rarity 5+ |\n|---|---|---|---|");
            foreach (var kv in P1832Boards)
            {
                var parts = kv.Value.Select(id => byId.TryGetValue(id, out Card c) ? $"{id} R{c.Rarity} {c.Attack}/{c.Health}" : id + " MISSING").ToList();
                sb.AppendLine($"| {kv.Key} | {string.Join(", ", parts)} | {(kv.Value.Any(id => !byId.ContainsKey(id)) ? string.Join(", ", kv.Value.Where(id => !byId.ContainsKey(id))) : "none")} | {(kv.Value.Any(id => byId.TryGetValue(id, out Card c) && c.Rarity >= 5) ? string.Join(", ", kv.Value.Where(id => byId.TryGetValue(id, out Card c) && c.Rarity >= 5)) : "none")} |");
            }

            sb.AppendLine("\nPlayer: the P1829 representative deck (chapter 1 R1-R3 levels 1-5, chapter 2 R2-R4 levels 5-12, chapter 3 R3-R5 levels 10-20; BS gates; BS v7 scalars). Boss stages 1-12, 2-21, 3-30 are run with one board and with the authored second wave (wave 2 = the `|2` board); non-boss stages 1-6, 2-10, 3-1 have one board only. Targets = the real stage targets. Enemy Resource 999 (the earlier test showed normal Resource is non-binding). Adaptive = harness re-implementation; fixed = the stage tier HP.\n");
            sb.AppendLine(P1829Header);
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            try
            {
                var rows = new (int ch, string stage, int lo, int hi, int n, bool boss)[]
                {
                    (1, "1-6", 1, 2, 5, false), (1, "1-12", 1, 2, 5, true), (2, "2-10", 2, 3, 7, false), (2, "2-21", 2, 3, 7, true), (3, "3-1", 3, 4, 9, false), (3, "3-30", 3, 4, 9, true),
                };
                foreach (var rw in rows)
                {
                    Func<string, (int, int)> lv = P1829Levels(rw.ch, byId);
                    foreach (bool wave in rw.boss ? new[] { false, true } : new[] { false })
                        foreach (bool adaptive in new[] { true, false })
                        {
                            PCell c = P1829Board(pool, (rw.ch, rw.stage, rw.lo, rw.hi), rw.n, wave, adaptive, false, seeds, lv, null, 1, 1.0, false);
                            sb.AppendLine(P1829Row($"{rw.stage}{(rw.boss ? " boss" : "")} / {rw.n} units / {(wave ? "2-wave" : "1 board")} / {(adaptive ? "adaptive" : "fixed HP")}", c));
                        }
                }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            File.WriteAllText(DocPath("AUTHORED_BOARDS_P1844_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }

        [Test, Explicit("P1839")]
        public void P1839_RecurringSkillMetrics()
        {
            List<Card> pool = LoadPool();
            const int seeds = 24;
            var sb = new StringBuilder("# P1839 - skill activations, effect and stalls with and without a cap of 4 (" + seeds + " seeds per cell)\n\n");
            sb.AppendLine("Boards: the BS P1832 authored boards (chapter 1: 5 units, 1-6; chapter 2: 7 units, 2-10; chapter 3: 9 units, 3-1), enemy Resource 999, one board. Player: archetype-heavy deck (up to 10 cards of the archetype from the chapter band R1-R3 / R2-R4 / R3-R5), skill L1 or L5 on every card of the archetype, card level 100; BS v7 scalars.\n");
            sb.AppendLine("Modes: **once** = as shipped / BS v7 (a unit trigger fires once per unit and battle; Strategist Resource and Perfect Energy gain once per battle). **recurring, uncapped** = the trigger flag of each skilled unit is reset after every clash it fired in (test-side emulation through the `HasUsedTrigger` setter), the Strategist gain is paid on every Strategist-archetype play and the Perfect gain for every Perfect-archetype unit that stands in the Back lane, Ash additionally heals `magnitude` HP at each clash start while the unit is below 50% of its max HP (BS recurring Ash). **recurring, cap 4** = the same with at most 4 activations per unit (per battle for the two gains and for Ash heals per unit). Only the player has recurring skills; the enemy keeps its chapter skill as shipped.\n");
            sb.AppendLine("Definitions: stall = a battle with a run of >= 3 consecutive clashes without damage (target under 5%); activations = trigger firings per battle (flag transitions) plus Ash heals; effect = activations x magnitude (a NOMINAL figure: damage dealt, damage prevented, HP healed or HP kept, not clipped to what the target could absorb); Resource and Energy gained are the real gains after the cap. Skill-caused draws: 0 by construction in every cell (the two draw archetypes' draw count is set to the neutral 1 and replaced by the gains; the class draw hook is unchanged), so no cell can draw extra cards from a skill.\n");
            sb.AppendLine("| chapter | archetype | mode | skill | adaptive | clashes | seconds | win | 3-star | stall rate | activations / battle | nominal effect / battle | Resource gained avg / max | Energy gained avg / max |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            SetP1832Overrides();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            try
            {
                var rows = new (int ch, string stage, int lo, int hi, int n)[] { (1, "1-6", 1, 2, 5), (2, "2-10", 2, 3, 7), (3, "3-1", 3, 4, 9) };
                foreach (var rw in rows)
                    foreach (string arch in SkillArchetypes)
                        foreach (int mode in new[] { 0, 1, 2 })
                            foreach (int k in new[] { 1, 5 })
                                foreach (bool adaptive in new[] { true, false })
                                {
                                    PCell c = P1829Board(pool, (rw.ch, rw.stage, rw.lo, rw.hi), rw.n, false, adaptive, false, seeds, null, arch, k, 1.0, true, mode);
                                    string modeName = mode == 0 ? "once (BS v7)" : mode == 1 ? "recurring, uncapped" : "recurring, cap 4";
                                    sb.AppendLine($"| {rw.ch} | {arch} | {modeName} | L{k} | {(adaptive ? "on" : "off")} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {Pc(c.Win)} | {Pc(c.Avg(c.Stars3))} | {Pc(c.Avg(c.Stalled))} | {F1(c.Avg(c.Act))} | {F1(c.Avg(c.Effect))} | {F1(c.Avg(c.StratSum))} / {c.StratMax} | {F1(c.Avg(c.PerfSum))} / {c.PerfMax} |");
                                }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); EnemyBoardAuthoredOverrides.Clear(); }

            File.WriteAllText(DocPath("RECURRING_SKILL_METRICS_P1839_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
