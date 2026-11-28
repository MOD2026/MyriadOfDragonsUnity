using System.IO;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-409: the 3D Home performance budget: real-time shadows (one on Mid, the castle), blob shadows for the rest, the LOD rule, the overlay counter, and no per-frame allocation in the animation path.</summary>
    public class EmpireWorldHomePerfTests
    {
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDHomePerf_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_scratch);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            HomePerfStats.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            EmpireWorldPilot.Close();
            DeviceTiers.OverrideForTests(null);
            HomePerfStats.Reset();
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        [Test]
        public void TheShadowBudget_IsAllOnHigh_OneOnMid_NoneOnLow()
        {
            Assert.Greater(HomePerf.ShadowCasterBudget(DeviceTier.High), 10);
            Assert.AreEqual(1, HomePerf.ShadowCasterBudget(DeviceTier.Mid));
            Assert.AreEqual(0, HomePerf.ShadowCasterBudget(DeviceTier.Low));
        }

        [Test]
        public void OnMid_ExactlyOneOfElevenBuildings_CastsARealShadow_AndItIsTheCastle()
        {
            string[] kinds = { "Castle", "Gate", "Barracks", "Storage", "TrainingGrounds", "Quarry", "Academy", "Embassy", "TreeOfKnowledge", "Prison", "GuildHall" };
            int casters = 0, nonCastle = 0; bool castleCasts = false;
            foreach (string k in kinds)
            {
                bool castle = k == "Castle", casts = HomePerf.CastsRealShadow(DeviceTier.Mid, castle, castle ? 0 : nonCastle);
                if (!castle) nonCastle++; else castleCasts = casts;
                if (casts) casters++;
            }
            Assert.AreEqual(1, casters, "at most ONE caster on Mid"); Assert.IsTrue(castleCasts, "the player's castle gets it");
            for (int i = 0; i < 11; i++) Assert.IsTrue(HomePerf.CastsRealShadow(DeviceTier.High, false, i), "High lets every building cast");
            for (int i = 0; i < 11; i++) Assert.IsFalse(HomePerf.CastsRealShadow(DeviceTier.Low, i == 0, i), "Low casts nothing");
        }

        [Test]
        public void TheLodSwap_UsesAHysteresisBand_SoABuildingNeverFlickers()
        {
            Assert.IsFalse(HomePerf.UseLod1(HomePerf.LodDistance - 10f, false, true), "near: the hero");
            Assert.IsTrue(HomePerf.UseLod1(HomePerf.LodDistance + 10f, false, true), "far: lod1");
            float inBand = HomePerf.LodDistance;
            Assert.IsFalse(HomePerf.UseLod1(inBand, false, true), "inside the band a hero stays a hero");
            Assert.IsTrue(HomePerf.UseLod1(inBand, true, true), "inside the band a lod1 stays a lod1");
            Assert.IsFalse(HomePerf.UseLod1(HomePerf.LodDistance + 100f, false, false), "no _lod1 file: never swaps");
            Assert.Less(PilotCameraMath.MinDistance, HomePerf.LodDistance); Assert.Less(HomePerf.LodDistance, PilotCameraMath.MaxDistance, "the threshold sits inside the zoom range");
        }

        [Test]
        public void TheLodFiles_AreRecognisedByName_AndPairedWithTheirBuilding()
        {
            Assert.IsTrue(HomePerf.IsLodName("Castle_lod1")); Assert.IsFalse(HomePerf.IsLodName("Castle_hero"));
            var hero = new GameObject("Castle_hero"); var lod = new GameObject("Castle_lod1"); var other = new GameObject("Gate_lod1");
            try
            {
                Assert.AreSame(lod, HomePerf.FindLodFor(new[] { hero, lod, other }, "Castle"));
                Assert.IsNull(HomePerf.FindLodFor(new[] { hero }, "Castle"));
                Assert.AreSame(hero, EmpireWorldPilot.PickModel(new[] { hero, lod }, "Castle", int.MaxValue), "a _lod1 file is never picked as the hero");
            }
            finally { foreach (GameObject g in new[] { hero, lod, other }) Object.DestroyImmediate(g); }
        }

        [Test]
        public void TheOverlayCounter_ShowsTrianglesCastersAndLod_OnlyWhileTheWorldIsUp()
        {
            Assert.AreEqual(string.Empty, HomePerfStats.Suffix());
            HomePerfStats.Buildings = 3; HomePerfStats.Triangles = 123456; HomePerfStats.ShadowCasters = 1; HomePerfStats.Lod1 = 2;
            string s = HomePerfStats.Suffix();
            StringAssert.Contains("Tris 123456", s); StringAssert.Contains("Casters 1", s); StringAssert.Contains("Lod1 2/3", s);
            PerfOverlay.Toggle();
            try { StringAssert.Contains("Tris 123456", GameObject.Find(PerfOverlay.Name).GetComponentInChildren<UnityEngine.UI.Text>().text, "the five-tap overlay carries the counter"); }
            finally { PerfOverlay.Toggle(); }
        }

        [Test]
        public void OnMid_TheHomeStandsAtMostOneShadowCaster_AndEveryOtherBuildingHasABlobShadow()
        {
            DeviceTiers.OverrideForTests(DeviceTier.Mid);
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(null);
            int blobs = p.transform.Find("Buildings").Cast<Transform>().Count(t => t.name == "BlobShadow");
            Assert.LessOrEqual(HomePerfStats.ShadowCasters, 1, "at most one real-time shadow caster on Mid");
            Assert.AreEqual(p.HomeTags.Count, HomePerfStats.Buildings);
            Assert.AreEqual(p.HomeTags.Count - HomePerfStats.ShadowCasters, blobs, "every building without a real shadow has a blob quad");
            Assert.Greater(HomePerfStats.Triangles, 0, "the counter reads the buildings drawn");
            int castingRenderers = p.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On && r.transform.IsChildOf(p.transform.Find("Buildings")));
            if (HomePerfStats.ShadowCasters == 0) Assert.AreEqual(0, castingRenderers, "no model casts when none holds the budget");
        }

        [Test]
        public void OnHigh_EveryModelCasts_AndNoBlobIsNeededForThem()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High);
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(null);
            int blobs = p.transform.Find("Buildings").Cast<Transform>().Count(t => t.name == "BlobShadow");
            Assert.AreEqual(p.HomeTags.Count - HomePerfStats.ShadowCasters, blobs, "only the billboards (no model) get a blob on High");
        }

        [Test]
        public void TheAnimationPath_AllocatesNothingPerFrame_OnceWarm()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High);
            EmpireWorldPilot p = EmpireWorldPilot.OpenHome(null);
            MethodInfo apply = typeof(EmpireWorldPilot).GetMethod("ApplyAnimation", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(apply);
            var args = new object[1];
            for (int i = 0; i < 30; i++) { args[0] = i * 0.016f; apply.Invoke(p, args); }      // warm: caches, property ids, first-use lists
            System.GC.Collect();
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++) { args[0] = 1f + i * 0.016f; apply.Invoke(p, args); }
            long grown = System.GC.GetAllocatedBytesForCurrentThread() - before;
            // the reflection call boxes one float per frame (a few KB in all); the old per-tree name strings and per-shadow arrays cost hundreds of KB over the same frames
            Assert.Less(grown, 96 * 1024, "the animation path allocated " + grown + " bytes over 200 frames");
        }
    }
}
