using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using MyriadOfDragons.Battle;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2527b: the shipped War Room puzzle JSON replayed through the real verifier (CheckEnvelope), one line per puzzle.</summary>
    public class TacticalPuzzleBetaContentTests
    {
        [Test]
        public void ShippedPuzzles_EveryEnvelopeHolds_AndEveryPuzzleIsListed()
        {
            MyriadOfDragons.Cards.CardDatabase.ResetForTests();
            var host = new UnityEngine.GameObject("PuzzleBetaCardDatabase");
            try {
            host.AddComponent<MyriadOfDragons.Cards.CardDatabase>().Initialize();
            TacticalPuzzleLibrary.ClearPuzzlesForTests();
            TacticalPuzzleLibrary.ResetCacheForTests();
            var sb = new StringBuilder();
            int bad = 0;
            IReadOnlyList<TacticalPuzzleDefinition> all = TacticalPuzzleLibrary.AvailablePuzzles();
            foreach (TacticalPuzzleDefinition def in all)
            {
                List<TacticalPuzzleEnvelopeMismatch> m = TacticalPuzzleAuthoring.CheckEnvelope(def);
                sb.AppendLine("[PUZZLECHECK] " + def.PuzzleId + " : " + (m.Count == 0 ? "envelope OK" : "MISMATCH"));
                sb.AppendLine("    SOLVER: " + TacticalPuzzleSolver.DescribeSolutionSpace(def));
                foreach (var s2 in TacticalPuzzleSolver.FindAllSolutions(def)) sb.AppendLine("      line: " + s2);
                foreach (var x in m) { bad++; sb.AppendLine("    #" + x.ExpectationIndex + " " + x.Description + " expected=" + x.Expected + " actual=" + x.Actual + " | " + x.Detail); }
            }
            sb.AppendLine("[PUZZLECHECK] listed=" + all.Count);
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "puzzlecheck.txt"), sb.ToString());
            UnityEngine.Debug.Log(sb.ToString());
            Assert.AreEqual(0, bad, sb.ToString());
            Assert.GreaterOrEqual(all.Count, 4);
            } finally { UnityEngine.Object.DestroyImmediate(host); MyriadOfDragons.Cards.CardDatabase.ResetForTests(); TacticalPuzzleLibrary.ResetCacheForTests(); }
        }
    }
}
