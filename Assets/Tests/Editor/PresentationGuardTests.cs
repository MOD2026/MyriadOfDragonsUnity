using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-454: a failing step must complete a presentation routine through its fault handler, and no runtime code may read the pixels of an imported texture without a guard. Written without a Unity run (cr-440 has no Library): NOT compiled or run here.</summary>
    public class PresentationGuardTests
    {
        private static IEnumerator Steps(List<string> log, int throwAt)
        {
            for (int i = 0; i < 4; i++)
            {
                if (i == throwAt) throw new InvalidOperationException("boom");
                log.Add("step" + i);
                yield return null;
            }
        }

        private static int Drain(IEnumerator e) { int n = 0; while (e.MoveNext()) n++; return n; }

        [Test]
        public void AThrowingStep_RunsTheFaultHandlerOnce_AndEndsTheRoutine()
        {
            var log = new List<string>(); int faults = 0;
            LogAssert.Expect(LogType.Error, new Regex("presentation routine 'hit'"));
            int yielded = Drain(PresentationGuard.Run(Steps(log, 2), "hit", () => faults++));
            Assert.AreEqual(1, faults, "the unit is put back / finished exactly once");
            CollectionAssert.AreEqual(new[] { "step0", "step1" }, log, "what ran before the fault stays done");
            Assert.AreEqual(2, yielded);
        }

        [Test]
        public void ARoutineThatDoesNotThrow_PassesEveryYieldThrough_WithoutTheFaultHandler()
        {
            var log = new List<string>(); int faults = 0;
            Assert.AreEqual(4, Drain(PresentationGuard.Run(Steps(log, -1), "lunge", () => faults++)));
            Assert.AreEqual(0, faults);
        }

        [Test]
        public void AFailingFaultHandler_DoesNotEscape_AndANullRoutineIsANoOp()
        {
            LogAssert.Expect(LogType.Error, new Regex("presentation routine 'shake'"));
            LogAssert.Expect(LogType.Error, new Regex("fault handler of 'shake'"));
            Assert.DoesNotThrow(() => Drain(PresentationGuard.Run(Steps(new List<string>(), 0), "shake", () => throw new Exception("again"))));
            Assert.AreEqual(0, Drain(PresentationGuard.Run(null, "none", null)));
        }

        // ------------------------------------------------------------------ CR-454: pixel reads of imported (non-readable) textures
        // Every runtime file that reads pixels directly must be listed here with the reason it is safe; a new file that does the same fails this test until someone reviews it.
        private static readonly Dictionary<string, string> ReviewedPixelReaders = new Dictionary<string, string>
        {
            { "Frontier/Cc10FrontierBoards.cs", "GetPixel inside try/catch (Exception): an unreadable plate keeps the default colour" },
            { "UI/SpriteStrip.cs", "isReadable check first, then try/catch (Exception)" },
            { "UI/StandeeVisual.cs", "try/catch (Exception), failures cached in NoSilhouette, flash falls back to a tint" },
            { "UI/CastleImpostorTool.cs", "tool: reads its own RenderTexture copies" },
            { "UI/DailyLoginQuestsPresenter.Kit.cs", "reads a RenderTexture copy (Graphics.Blit first)" },
            { "UI/EmpireBuildingDetailPresenter.cs", "reads a RenderTexture copy (Graphics.Blit first)" },
            { "UI/EmpireWorldPilot.cs", "reads its own RenderTexture captures" },
            { "UI/EmpireWorldPilotLit.cs", "reads a RenderTexture copy (Graphics.Blit first)" },
            { "WorldMap/WorldMapRealmView.cs", "reads a RenderTexture copy (Graphics.Blit first)" },
        };

        [Test]
        public void EveryRuntimePixelRead_IsAReviewedOne()
        {
            var direct = new Regex(@"\.(GetPixels32?|GetPixel|GetRawTextureData|GetPixelData)\s*[<(]");
            string root = Path.Combine(Application.dataPath, "Scripts");
            var unreviewed = new List<string>();
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(root.Length + 1).Replace('\\', '/');
                if (rel.Contains("Editor/") || rel.Contains("Editor\\")) continue;      // editor-only assemblies read at edit time
                if (!direct.IsMatch(File.ReadAllText(file))) continue;
                if (!ReviewedPixelReaders.ContainsKey(rel)) unreviewed.Add(rel);
            }
            Assert.IsEmpty(unreviewed, "new runtime pixel reads must be made safe for a non-readable texture (blit to a RenderTexture, or isReadable + try/catch Exception) and listed in ReviewedPixelReaders: " + string.Join(", ", unreviewed));
        }

        [Test]
        public void FeatherTexture_OfANonReadableSheet_ReturnsTheSourceInsteadOfThrowing()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            tex.Apply(false, true);
            try { Assert.AreSame(tex, SpriteStrip.FeatherTexture(tex, 2)); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }
}
