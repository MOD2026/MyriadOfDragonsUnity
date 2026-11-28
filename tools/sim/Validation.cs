using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;

public static class Validation
{
    public static int Run()
    {
        var results = new List<ProgressionSimulationBs53.Result>();
        foreach (var c in ProgressionSimulationBs53.Cohorts)
        {
            results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Current()));
            results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Bs53()));
            results.Add(ProgressionSimulationBs53.Run(c, ProgressionSimulationBs53.RuleSet.Bs53NoCarryover()));
        }
        string mine = ProgressionSimulationBs53.Render(results);
        File.WriteAllText(Path.Combine(Program.RepoRoot, "artifacts", "sim", "bs53_cohorts.md"), mine);
        string doc = File.ReadAllText(Path.Combine(Program.RepoRoot, "docs", "PROGRESSION_SIMULATION_BS53_2026-10-15.md"));
        string[] a = mine.Replace("\r\n", "\n").Split('\n'), b = doc.Replace("\r\n", "\n").Split('\n');
        int same = 0, diff = 0, n = Math.Min(a.Length, b.Length), firstDiff = -1;
        for (int i = 0; i < n; i++) { if (b[i].StartsWith("## Side by side")) break; if (a[i] == b[i]) same++; else { diff++; if (firstDiff < 0) firstDiff = i; } }
        Console.WriteLine("BS-53 cohort sections: " + same + " lines identical, " + diff + " different (first difference at line " + (firstDiff + 1) + ")");
        if (firstDiff >= 0) { Console.WriteLine("mine: " + a[firstDiff]); Console.WriteLine("doc : " + b[firstDiff]); }
        return diff == 0 ? 0 : 1;
    }
}
