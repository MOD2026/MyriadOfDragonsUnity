using System.IO;
using MyriadOfDragons.Showcase;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-422: the 3D showcase builds without exceptions on an empty (or missing) Pilot3D folder and says so; the orientation rule turns exactly the characters.</summary>
    public class ShowcaseModeTests
    {
        [TearDown] public void TearDown() { ShowcaseMode.Close(); }

        [Test]
        public void AnEmptyPilot3DFolder_BuildsWithoutExceptions_AndShowsNoModelsFound()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ShowcaseEmpty_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                ShowcaseMode s = null;
                Assert.DoesNotThrow(() => s = ShowcaseMode.Open(dir, hideGame: false));
                Assert.IsNotNull(s);
                Assert.AreEqual(0, s.ModelCountForTests);
                StringAssert.Contains(ShowcaseMode.NoModelsText, s.HudTextForTests);
                Assert.IsNotNull(s.CameraForTests, "the orbit camera exists");
            }
            finally { ShowcaseMode.Close(); Directory.Delete(dir, true); }
        }

        [Test]
        public void AMissingPilot3DFolder_AlsoShowsNoModelsFound()
        {
            ShowcaseMode s = null;
            Assert.DoesNotThrow(() => s = ShowcaseMode.Open(Path.Combine(Path.GetTempPath(), "ShowcaseMissing_" + System.Guid.NewGuid().ToString("N")), hideGame: false));
            StringAssert.Contains(ShowcaseMode.NoModelsText, s.HudTextForTests);
        }

        [Test]
        public void OnlyTheCharacters_AreTurnedUpright()
        {
            foreach (string c in new[] { "Thaleia_hero", "Kaelen_hero", "Sovereign_hero.glb", "Rusk", "Ione_hero", "Gorn_hero" })
                Assert.AreEqual(Quaternion.Euler(-90f, 0f, 0f), ShowcaseMode.UprightRotation(c), c);
            foreach (string b in new[] { "Castle_S1_hero", "Well", "TreeAutumn", "Barracks_tencent_v31_multiview_hero" })
                Assert.AreEqual(Quaternion.identity, ShowcaseMode.UprightRotation(b), b);
        }

        [Test]
        public void TheCastleStages_ComeFirst_InOrder_AndAreLabelledByStage()
        {
            string[] ordered = ShowcaseMode.OrderFiles(new[] { "Well.glb", "Castle_S3_hero.glb", "Barracks_T1_hero.glb", "Castle_tencent_v31_hero.glb", "Castle_S1_hero.glb", "Castle_S4_hero.glb", "Castle_S2_hero.glb", "Castle_tencent_v31_multiview_hero.glb" });
            for (int i = 0; i < 5; i++) Assert.AreEqual(i + 1, ShowcaseMode.StageOf(System.IO.Path.GetFileNameWithoutExtension(ordered[i])), "position " + i);
            Assert.AreEqual(0, ShowcaseMode.StageOf("Castle_tencent_v31_multiview_hero"), "only the plain Tencent castle hero is stage 5");
            Assert.AreEqual(0, ShowcaseMode.StageOf("Well"));
        }
    }
}
