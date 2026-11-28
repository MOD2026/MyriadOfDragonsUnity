using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2595 pre-build gate: the frozen Battle V2 gates at the current integration HEAD through the real configuration path (the P2550 frozen cells, 100 seeds per stage, standard and minimum saver), compared with the P2550 numbers. Test code only.</summary>
    public partial class BattleRedesignV2Tests
    {
        [Test, Explicit("P2595"), Timeout(3500000)] public void P2595_Ch1() { Run50(1, new[] { 1, 5 }, new[] { 0 }); }
        [Test, Explicit("P2595"), Timeout(3500000)] public void P2595_Ch2() { Run50(2, new[] { 1, 6 }, new[] { 0 }); }
        [Test, Explicit("P2595"), Timeout(3500000)] public void P2595_Ch3() { Run50(3, new[] { 1, 6 }, new[] { 0 }); }
        [Test, Explicit("P2595"), Timeout(3500000)] public void P2595_Ch4() { Run50(4, new[] { 1, 6 }, new[] { 0 }); }

        private static List<R50> L95(string path, int ch)
        {
            var rows = new List<R50>(); if (!File.Exists(path)) return rows;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split('\t');
                rows.Add(new R50 { Cap = f[0], Stage = f[1], Ch = ch, Band = f[2], Style = f[3], Won = f[4] == "1", Draw = f[5] == "1", InWin = f[6] == "1", Clashes = int.Parse(f[7]), Both = int.Parse(f[8]), Contact = int.Parse(f[9]), EmptySiege = int.Parse(f[10]), Hp = int.Parse(f[11]), TierHp = int.Parse(f[12]), FinalSiege = f[13] == "1", Bound = f[14] == "1", HpShare = double.Parse(f[15], CultureInfo.InvariantCulture), ClashesLost = int.Parse(f[16]), CardsLost = int.Parse(f[17]) });
            }
            return rows;
        }

        private static M99 Meas95(List<R50> g) => Meas99(g.Select(r => new R99 { Won = r.Won, Draw = r.Draw, InWin = r.InWin, Clashes = r.Clashes, Both = r.Both, Contact = r.Contact, EmptySiege = r.EmptySiege, FinalSiege = r.FinalSiege, Bound = r.Bound, MeanEnemy = 0 }).ToList());

        [Test, Explicit("P2595"), Timeout(600000)]
        public void P2595_Report()
        {
            var sb = new StringBuilder("# P2595 - pre-build gate: the frozen Battle V2 gates at the current integration HEAD (in-engine, real configuration path)" + Environment.NewLine + Environment.NewLine);
            sb.AppendLine("Method as P2550 / P2499: BattleV2Config.ApplyForMatch(stageId), real dry run with the file target and sponge cap, real controller fights, 100 seeds per stage and formation, no hooks; books ch1 Novice, ch2 Veteran, ch3 Master, ch4 Titan. spend = standard; minsave = top 5 (ch2) / 7 (ch3, ch4) by Attack+Health; ch1 minimum saver = standard (N = 5), so ch1 shows the standard row and the 3-card stress as a diagnostic. Gates: normal win >=95 std / >=90 minsave, window >=60, contact >=55, watchable >=60, empty siege <=20, final siege <=25, cap binding <=25; boss win >=90 / >=85, window >=70, contact >=65, watchable >=70, empty siege <=15, final siege <=35, cap binding <=25; draws 0.").AppendLine();
            sb.AppendLine("| chapter | band | formation | fights | win | window | contact | watchable | empty siege | final siege | cap binding | draws | verdict | drift vs P2550 (points: win / window / contact / watchable / final siege / cap) |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            int failCount = 0, cells = 0; var drift = new List<string>();
            foreach (int ch in new[] { 1, 2, 3, 4 })
            {
                var now = L95(T50("frozen", ch), ch); var basel = L95(D99("p2595_base/frozen_ch" + ch + ".tsv"), ch);
                foreach (bool boss in new[] { false, true })
                {
                    if (ch == 4 && boss) continue; string b = B99(ch, boss);
                    foreach (string style in new[] { "spend", "minsave", "save3" })
                    {
                        var g = now.Where(r => r.Band == b && r.Style == style).ToList(); if (g.Count == 0) continue;
                        M99 m = Meas95(g); var bg = basel.Where(r => r.Band == b && r.Style == style).ToList(); M99 o = bg.Count == 0 ? null : Meas95(bg);
                        string v = style == "save3" ? "diagnostic" : Gate99(m, boss, style); if (style != "save3") { cells++; if (v != "PASS") failCount++; }
                        string dr = o == null ? "(no baseline)" : $"{m.Win - o.Win:+0.0;-0.0;0.0} / {m.Inside - o.Inside:+0.0;-0.0;0.0} / {m.Contact - o.Contact:+0.0;-0.0;0.0} / {m.Watch - o.Watch:+0.0;-0.0;0.0} / {m.Final - o.Final:+0.0;-0.0;0.0} / {m.Bind - o.Bind:+0.0;-0.0;0.0}";
                        if (o != null && (Math.Abs(m.Win - o.Win) > 0.001 || Math.Abs(m.Inside - o.Inside) > 0.001 || Math.Abs(m.Contact - o.Contact) > 0.001 || Math.Abs(m.Watch - o.Watch) > 0.001 || Math.Abs(m.Final - o.Final) > 0.001 || Math.Abs(m.Bind - o.Bind) > 0.001)) drift.Add($"ch{ch} {(boss ? "boss" : "normal")} {style}");
                        sb.AppendLine($"| {ch} | {(boss ? "boss" : "normal")} | {style} | {m.N} | {F99(m.Win, "0.0")}% | {F99(m.Inside, "0.0")}% | {F99(m.Contact, "0.0")}% | {F99(m.Watch, "0.0")}% | {F99(m.Empty, "0.0")}% | {F99(m.Final, "0.0")}% | {F99(m.Bind, "0.0")}% | {m.Draws} | {v} | {dr} |");
                    }
                }
            }
            sb.AppendLine().AppendLine($"Gated cells: {cells}; failing: {failCount}. Cells whose numbers differ from P2550 at all: {(drift.Count == 0 ? "none (every compared metric identical to the P2550 rows)" : string.Join("; ", drift))}.");
            File.WriteAllText(D99("P2595_PRE_BUILD_GATE_2026-11-26.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
