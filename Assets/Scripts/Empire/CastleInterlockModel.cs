using System.Collections.Generic;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-117: the Castle / Gate / building / campaign interlock as PLAIN logic (the C# twin of tools/interlock_campaign_check.py). It runs every upgrade and stage clear that is currently allowed until nothing more is
    /// allowed; every condition is a monotone threshold (a level or a clear never becomes un-reached), so the fixpoint is exactly the set of reachable states. If the Castle (or the campaign) stops before the end, the result
    /// names the first blocker. It changes no rule: the rules are inputs (the BS-43b table, the real Gate / Barracks Castle ladders, the real per-chapter Gate requirement and the real chapter stage counts).
    /// </summary>
    public static class CastleInterlockModel
    {
        public static readonly string[] Ladder = { "Barracks", "Storage", "TG", "Quarry", "Gate", "Academy", "Embassy", "Tree", "Prison" };

        public sealed class Inputs
        {
            /// <summary>Castle target (2-30) to (building, level it needs).</summary>
            public Dictionary<int, KeyValuePair<string, int>> CastleNeeds = new Dictionary<int, KeyValuePair<string, int>>();
            public System.Func<int, int> MinCastleForGate, MinCastleForBarracks;          // the real ladders (0 when the target is not a milestone)
            public System.Func<int, int> GateForChapter;                                     // chapter 1-18 to the Gate level it needs (chapter 1 is never gated)
            public int[] StagesPerChapter;                                                   // index 0 = chapter 1
        }

        public sealed class Result
        {
            public int Castle, Gate, StagesCleared, StagesTotal;
            public Dictionary<string, int> Levels = new Dictionary<string, int>();
            public readonly Dictionary<int, int> StagesClearedWhenCastleReached = new Dictionary<int, int>();
            public readonly Dictionary<int, int> GateWhenCastleReached = new Dictionary<int, int>();
            public string FirstBlocker;                                                      // null = no deadlock
            public bool Deadlock => FirstBlocker != null;
        }

        private static int Milestone(System.Func<int, int> ladder, int target, int maxKey)
        {
            int best = 0;                                                                    // the value of the largest milestone key <= target (the checker's ms())
            for (int k = 1; k <= maxKey && k <= target; k++) { int v = ladder(k); if (v > 0) best = v; }
            return best;
        }

        public static Result Run(Inputs inp)
        {
            var lv = new Dictionary<string, int>();
            foreach (string b in Ladder) lv[b] = 0;
            lv["Barracks"] = lv["Gate"] = lv["Academy"] = lv["Embassy"] = 1;
            int castle = 1, cleared = 0, total = 0;
            foreach (int n in inp.StagesPerChapter) total += n;
            var res = new Result { StagesTotal = total };

            bool Cleared(int chapter, int stage) { int idx = 0; for (int c = 1; c < chapter; c++) idx += inp.StagesPerChapter[c - 1]; return idx + stage - 1 < cleared; }
            string Block(string b, int t)
            {
                if (b == "Gate") { int need = Milestone(inp.MinCastleForGate, t, 30); return need > castle ? "Castle " + need : null; }
                if (b == "Barracks") { int need = Milestone(inp.MinCastleForBarracks, t, 30); return need > castle ? "Castle " + need : null; }
                if (t > castle) return "Castle " + t + " (same tier: level <= Castle)";
                if (b == "Storage" && !(castle >= 3 && Cleared(1, 3))) return "Castle 3 + stage 1-3";
                if (b == "Quarry" && !(castle >= 2 && Cleared(1, 1))) return "Castle 2 + stage 1-1";
                if (b == "TG" && !(lv["Barracks"] >= 5 && Cleared(1, 6))) return "Barracks 5 + stage 1-6";
                if (b == "Tree" && !Cleared(1, inp.StagesPerChapter[0])) return "Chapter 1 clear";
                if (b == "Prison" && !(lv["Gate"] >= 3 && Cleared(2, 3))) return "Gate 3 + stage 2-3";
                return null;
            }

            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (string b in Ladder)
                    while (lv[b] < 30 && Block(b, lv[b] + 1) == null) { lv[b]++; changed = true; }
                int next = castle + 1;
                if (next <= 30 && inp.CastleNeeds.TryGetValue(next, out KeyValuePair<string, int> need) && lv[need.Key] >= need.Value)
                {
                    castle = next; changed = true; res.StagesClearedWhenCastleReached[next] = cleared; res.GateWhenCastleReached[next] = lv["Gate"];
                }
                while (cleared < total)
                {
                    int chapter = 1, left = cleared;
                    while (left >= inp.StagesPerChapter[chapter - 1]) { left -= inp.StagesPerChapter[chapter - 1]; chapter++; }
                    if (chapter > 1 && lv["Gate"] < inp.GateForChapter(chapter)) break;
                    cleared++; changed = true;
                }
            }

            res.Castle = castle; res.Gate = lv["Gate"]; res.StagesCleared = cleared; res.Levels = lv;
            if (castle < 30)
            {
                KeyValuePair<string, int> need = inp.CastleNeeds[castle + 1];
                res.FirstBlocker = "Castle " + (castle + 1) + " needs " + need.Key + " " + need.Value + "; " + need.Key + " is at " + lv[need.Key] + ", blocked by: " + Block(need.Key, lv[need.Key] + 1);
            }
            else if (cleared < total)
            {
                int chapter = 1, left = cleared;
                while (left >= inp.StagesPerChapter[chapter - 1]) { left -= inp.StagesPerChapter[chapter - 1]; chapter++; }
                res.FirstBlocker = "stage " + chapter + "-" + (left + 1) + " needs Gate " + inp.GateForChapter(chapter) + "; Gate is " + lv["Gate"] + ", blocked by: " + Block("Gate", lv["Gate"] + 1);
            }
            else foreach (string b in Ladder) if (lv[b] < 30) { res.FirstBlocker = b + " stops at " + lv[b] + ": " + Block(b, lv[b] + 1); break; }
            return res;
        }
    }
}
