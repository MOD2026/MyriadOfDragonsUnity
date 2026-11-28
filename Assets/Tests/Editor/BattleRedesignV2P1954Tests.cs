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
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P1954: BS P1933 scaled spell values (damage, heal) with the Attack buffs and Avatar strikes unchanged, at unit HP x2.5 on the tuned boards. Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        private static readonly Dictionary<string, int> P1933Spells = new Dictionary<string, int>
        {
            { "firestorm", 10 }, { "mend", 10 }, { "cinder_lash", 5 }, { "ember_wave", 8 }, { "fault_line", 13 }, { "vital_spark", 5 }, { "renewal", 15 }, { "tempest_brand", 8 },
        };

        [Test, Explicit("P1954")]
        public void P1954_SpellValues()
        {
            List<Card> pool = LoadPool(); var byId = pool.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            const int seeds = 40;
            var sb = new StringBuilder("# P1954 - BS P1933 scaled spell values at unit HP x2.5 (" + seeds + " seeds per cell)\n\n");
            sb.AppendLine("Spell values (old -> BS P1933): Firestorm 4 -> 10, Mend 4 -> 10, Cinder Lash 2 -> 5, Ember Wave 3 -> 8, Fault Line 5 -> 13, Vital Spark 2 -> 5, Renewal 6 -> 15, Tempest Brand 3 -> 8; the Attack buffs (War Cry +2, Rallying Gale +1, Banner of Ashes +3) and the Avatar strikes (Divine Bolt 100, Sun Lance 75, Stone Judgment 120) are unchanged. The player equips ALL fourteen of these spells (Firestorm, Mend, Cinder Lash, Ember Wave, Fault Line, Vital Spark, Renewal, Tempest Brand, War Cry, Rallying Gale, Banner of Ashes, Divine Bolt, Sun Lance, Stone Judgment) and casts with the harness HumanLike policy (best affordable, Energy +18 a clash, spell cooldowns as shipped); the enemy casts its tier loadout with the AI gate. Variants: **A** old values, unit HP x1.0; **B** old values, HP x2.5 (spells unscaled); **C** BS values for the PLAYER only, HP x2.5; **D** BS values on BOTH sides, HP x2.5. Boards: the P1918 tuned boards (chapter 1 5 units + 2 at clashes 4 and 8, chapter 2 nine units, chapter 3 5 units + 2 + 2 at clashes 4 and 8); the P1829 representative player and levels; adaptive on and off. A spell kills a whole lane when it is a damage spell and every unit alive in the targeted lane dies.\n");
            sb.AppendLine("| chapter | variant | adaptive | win | both-sides-alive share | clashes | seconds | player casts / battle | units killed by the FIRST player spell | unit HP removed by the first spell |\n|---|---|---|---|---|---|---|---|---|---|");
            var boards = new (int ch, string stage, int lo, int hi, int initial, string[] ids, (int, int)[] arrivals)[]
            {
                (1, "1-6", 1, 2, 5, new[] { "undead_pirate", "werewolf", "wood_wizard", "butcher", "corrupted_warrior", "cursed_soldier", "fire_worm", "tribal_warrior", "bunny" }, new[] { (4, 2), (8, 2) }),
                (2, "2-10", 2, 3, 9, new[] { "elven_high_lord", "forest", "goblin_witch", "ogre", "owl_keeper", "succubus", "undead_pirate", "warrior", "werewolf" }, null),
                (3, "3-1", 3, 4, 5, new[] { "persian_assassin", "screaming_knight", "castle_lady", "crimson_sorceress", "cyclops", "dark_elf_witch", "forest_fairy", "barbarian", "centaur" }, new[] { (4, 2), (8, 2) }),
            };
            var variants = new (string name, double hp, bool scalePlayer, bool scaleEnemy)[] { ("A old, HP x1.0", 1.0, false, false), ("B old, HP x2.5", 2.5, false, false), ("C scaled player, HP x2.5", 2.5, true, false), ("D scaled both, HP x2.5", 2.5, true, true) };
            string[] loadout = { "firestorm", "mend", "cinder_lash", "ember_wave", "fault_line", "vital_spark", "renewal", "tempest_brand", "war_cry", "rallying_gale", "banner_of_ashes", "divine_bolt", "sun_lance", "stone_judgment" };
            var perSpell = new List<(int ch, string variant, PCell cell)>();
            ReleaseFlags.SetCardSkillsForTests(true); BattleRules.SetAdaptiveLength(true);
            Dictionary<string, int[]> saved = ApplyBsScalars();
            try
            {
                foreach (var bd in boards)
                    foreach (var v in variants)
                        foreach (bool adaptive in new[] { true, false })
                        {
                            PCell c = P1829Board(pool, (bd.ch, bd.stage, bd.lo, bd.hi), bd.initial, false, adaptive, false, seeds, P1829Levels(bd.ch, byId), null, 1, 1.0, false, 0, 0, v.hp, 0, 1.0, false, null, null, null,
                                t => { t.EnemyDeck = (p, r) => DeckOf(p, bd.ids); if (bd.arrivals != null) t.EnemyTrickle = bd.arrivals.ToList(); }, null,
                                (pk, ek) =>
                                {
                                    pk.LoadoutIds = loadout; pk.Policy = CasterPolicy.HumanLike;
                                    if (v.scalePlayer) pk.SpellMagnitudes = new Dictionary<string, int>(P1933Spells);
                                    if (v.scaleEnemy) ek.SpellMagnitudes = new Dictionary<string, int>(P1933Spells);
                                });
                            double firstN = c.SpellStats.Values.Sum(s => s[4]), firstKilled = c.SpellStats.Values.Sum(s => s[5]), firstHp = c.SpellStats.Values.Sum(s => s[6]);
                            sb.AppendLine($"| {bd.ch} | {v.name} | {(adaptive ? "on" : "off")} | {Pc(c.Win)} | {Pc(c.Clashes <= 0 ? 0 : c.Watchable / c.Clashes)} | {F1(c.Avg(c.Clashes))} | {F1(c.Avg(c.Seconds))} | {F1(c.Avg(c.Casts))} | {(firstN <= 0 ? "-" : (firstKilled / firstN).ToString("0.00"))} | {(firstN <= 0 ? "-" : F1(firstHp / firstN))} |");
                            if (adaptive) perSpell.Add((bd.ch, v.name, c));
                        }
            }
            finally { RestoreScalars(saved); ReleaseFlags.SetCardSkillsForTests(null); BattleRules.SetAdaptiveLength(false); }

            sb.AppendLine("\n## Per spell (adaptive on, player casts): casts per battle, units killed per cast, share of damage casts that killed every unit of the targeted lane, unit HP removed per cast, and how often it was the FIRST cast\n");
            sb.AppendLine("| chapter | variant | spell | casts / battle | units killed per cast | whole-lane kills (share of casts) | unit HP removed per cast | first spell in (share of battles) | flag |\n|---|---|---|---|---|---|---|---|---|");
            foreach (var (ch, variant, cell) in perSpell)
                foreach (var kv in cell.SpellStats.OrderByDescending(k => k.Value[0]))
                {
                    double[] st = kv.Value;
                    bool dmg = kv.Key == "firestorm" || kv.Key == "cinder_lash" || kv.Key == "ember_wave" || kv.Key == "fault_line" || kv.Key == "tempest_brand";
                    sb.AppendLine($"| {ch} | {variant} | {kv.Key} | {st[0] / Math.Max(1, cell.N):0.00} | {st[1] / Math.Max(1, st[0]):0.00} | {Pc(st[2] / Math.Max(1, st[0]))} | {st[3] / Math.Max(1, st[0]):0.0} | {Pc(st[4] / Math.Max(1, cell.N))} | {(dmg && st[2] / Math.Max(1, st[0]) > 0.25 ? "KILLS A WHOLE LANE in over 25% of casts" : dmg && st[2] > 0 ? "kills a whole lane sometimes" : "")} |");
                }

            File.WriteAllText(DocPath("SPELL_VALUES_P1954_2026-11-18.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
