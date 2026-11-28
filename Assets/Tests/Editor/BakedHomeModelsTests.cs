using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-443: the baked Home models: name lookup, a missing model is simply absent (the Home then stands a sprite for it), the Low tier loads nothing, an existing provider is not overwritten, and a baked material keeps its texture on the Home shader.
    /// Written without a Unity run (no Library in the cr-440 worktree): compile and results are NOT verified here; FR runs this class when it ports the change.</summary>
    public class BakedHomeModelsTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private Transform _holder;

        [SetUp]
        public void SetUp()
        {
            PilotModelRuntime.Provider = null;
            var h = new GameObject("BakedHolderForTests"); h.SetActive(false); _spawned.Add(h); _holder = h.transform;
        }

        [TearDown]
        public void TearDown()
        {
            PilotModelRuntime.Provider = null;
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear();
        }

        private GameObject Prefab(string name)
        {
            var g = new GameObject(name); _spawned.Add(g);
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.transform.SetParent(g.transform, false); return g;
        }

        [Test]
        public void EveryBakedNameMapsToTheNameTheHomeLooksFor()
        {
            Assert.AreEqual("Castle_S1_hero", BakedHomeModels.CanonicalName("Castle_S1"));
            Assert.AreEqual("Castle_S3_hero", BakedHomeModels.CanonicalName("Castle_S3"));
            Assert.AreEqual("Barracks_T2_tencent_hero", BakedHomeModels.CanonicalName("Barracks_T2"));
            Assert.AreEqual("Gate_T1_tencent_hero", BakedHomeModels.CanonicalName("Gate_T1"));
            foreach (string prop in new[] { "Well", "WagonCrates", "TreeAutumn", "TreeDead" }) Assert.AreEqual(prop, BakedHomeModels.CanonicalName(prop));
            Assert.IsTrue(EmpireWorldPilot.IsCleanModel(BakedHomeModels.CanonicalName("Castle_S2")), "the castle counts as a clean UV-mapped model");
            Assert.IsTrue(EmpireWorldPilot.IsCleanModel(BakedHomeModels.CanonicalName("Barracks_T1")));
            Assert.IsTrue(BakedHomeModels.CanonicalName("Barracks_T1").StartsWith("Barracks") && BakedHomeModels.CanonicalName("Gate_T2").StartsWith("Gate"), "the pilot picks buildings by name prefix");
        }

        [Test]
        public void MidAndHigh_LoadTheNamedPrefabs_UnderTheirCanonicalNames()
        {
            foreach (DeviceTier tier in new[] { DeviceTier.Mid, DeviceTier.High })
            {
                GameObject[] t = BakedHomeModels.BuildTemplates(n => Prefab(n), tier, _holder, out string[] missing);
                Assert.IsNotNull(t, tier.ToString());
                Assert.AreEqual(BakedHomeModels.BakedNames.Length, t.Length);
                Assert.AreEqual(0, missing.Length);
                CollectionAssert.AreEquivalent(BakedHomeModels.BakedNames.Select(BakedHomeModels.CanonicalName).ToArray(), t.Select(x => x.name).ToArray());
            }
        }

        [Test]
        public void AMissingModel_IsAbsentAndListed_AndNothingLoadedMeansNoProvider()
        {
            GameObject[] t = BakedHomeModels.BuildTemplates(n => n == "Well" || n == "Castle_S1" ? Prefab(n) : null, DeviceTier.High, _holder, out string[] missing);
            Assert.AreEqual(2, t.Length);
            CollectionAssert.Contains(missing, "Castle_S2");
            CollectionAssert.DoesNotContain(missing, "Well");
            Assert.IsTrue(BakedHomeModels.Register(t));
            Assert.IsTrue(PilotModelRuntime.Ready);
            PilotModelRuntime.Provider = null;
            Assert.IsNull(BakedHomeModels.BuildTemplates(n => null, DeviceTier.High, _holder, out string[] all), "no baked model at all: no template list");
            Assert.AreEqual(BakedHomeModels.BakedNames.Length, all.Length);
            Assert.IsFalse(BakedHomeModels.Register(null), "nothing to register: the provider stays null and the Home stays the sprite Home");
            Assert.IsFalse(PilotModelRuntime.Ready);
        }

        [Test]
        public void LowTier_LoadsNothing_AndNeverCallsTheLoader()
        {
            int calls = 0;
            Assert.IsNull(BakedHomeModels.BuildTemplates(n => { calls++; return Prefab(n); }, DeviceTier.Low, _holder, out string[] missing));
            Assert.AreEqual(0, calls, "the Low tier does not even ask for a prefab");
            Assert.IsFalse(BakedHomeModels.TierLoads(DeviceTier.Low));
            Assert.IsTrue(BakedHomeModels.TierLoads(DeviceTier.Mid) && BakedHomeModels.TierLoads(DeviceTier.High));
        }

        [Test]
        public void AnExistingProvider_IsNotOverwritten()
        {
            var windows = new[] { Prefab("Castle_S1_hero") };
            PilotModelRuntime.Provider = () => windows;
            GameObject[] t = BakedHomeModels.BuildTemplates(n => Prefab(n), DeviceTier.High, _holder, out string[] missing);
            Assert.IsFalse(BakedHomeModels.Register(t), "the Windows dev loader (a Pilot3D folder) keeps priority");
            Assert.AreSame(windows, PilotModelRuntime.Models());
        }

        private GameObject[] Named(params string[] names) { return names.Select(n => Prefab(n)).ToArray(); }

        [Test]
        public void TierOne_GetsT1_TierTwo_GetsT2()
        {
            GameObject[] set = Named("Barracks_T1_tencent_hero", "Barracks_T2_tencent_hero", "Gate_T1_tencent_hero", "Gate_T2_tencent_hero");
            Assert.AreEqual("Barracks_T1_tencent_hero", BakedHomeModels.PickByTier(set, "Barracks", 1).name);
            Assert.AreEqual("Barracks_T2_tencent_hero", BakedHomeModels.PickByTier(set, "Barracks", 2).name);
            Assert.AreEqual("Gate_T1_tencent_hero", BakedHomeModels.PickByTier(set, "Gate", 1).name, "a Gate is never a Barracks model");
            Assert.AreEqual("Gate_T2_tencent_hero", BakedHomeModels.PickByTier(set, "Gate", 2).name);
        }

        [Test]
        public void AMissingT3_UsesT2_AndAMissingT1UsesTheLowestThatIsBaked()
        {
            GameObject[] set = Named("Barracks_T1_tencent_hero", "Barracks_T2_tencent_hero");
            Assert.AreEqual("Barracks_T2_tencent_hero", BakedHomeModels.PickByTier(set, "Barracks", 3).name, "tier 3 is not baked: the nearest lower tier");
            Assert.AreEqual("Barracks_T2_tencent_hero", BakedHomeModels.PickByTier(Named("Barracks_T2_tencent_hero"), "Barracks", 1).name, "nothing lower is baked: the lowest tier that is");
            Assert.AreEqual("Barracks_T2_tencent_hero", BakedHomeModels.PickByTier(Named("Barracks_T1_tencent_hero", "Barracks_T2_tencent_hero", "Barracks_T4_tencent_hero"), "Barracks", 3).name, "T4 is above the asked tier, T2 is the nearest lower");
        }

        [Test]
        public void NoTieredModel_ReturnsNull_SoTheWindowsPilot3DPickIsUnchanged()
        {
            GameObject[] windows = Named("Barracks_tencent_v31_multiview_hero", "Gate_tencent_v31_multiview_hero", "Castle_S1_hero");
            Assert.IsNull(BakedHomeModels.PickByTier(windows, "Barracks", 1));
            Assert.IsNull(BakedHomeModels.PickByTier(windows, "Gate", 2));
            Assert.IsNull(BakedHomeModels.PickByTier(null, "Barracks", 1));
            Assert.IsNull(BakedHomeModels.PickByTier(Named("Barracks_T1_tencent_hero"), "Gate", 1), "a building the baked set does not cover");
        }

        [Test]
        public void TheModelTier_IsTheSameTierTheSpriteUses()
        {
            foreach (int level in new[] { 1, 9, 10, 19, 20, 30 })
            {
                int tier = EmpireBaseMap.TierOf(level);
                string suffix = EmpireBaseMap.TierSuffix(level);
                Assert.AreEqual(tier == 1 ? "_T1" : tier == 3 ? "_T3" : string.Empty, suffix, "level " + level);
            }
            Assert.AreEqual(1, EmpireBaseMap.TierOf(1)); Assert.AreEqual(1, EmpireBaseMap.TierOf(9));
            Assert.AreEqual(2, EmpireBaseMap.TierOf(10)); Assert.AreEqual(2, EmpireBaseMap.TierOf(19));
            Assert.AreEqual(3, EmpireBaseMap.TierOf(20)); Assert.AreEqual(3, EmpireBaseMap.TierOf(30));
        }

        [Test]
        public void ABakedMaterial_KeepsItsTexture_OnTheHomeShader()
        {
            Shader home = Shader.Find(BakedHomeModels.HomeShaderName);
            if (home == null) Assert.Ignore("MyriadOfDragons/PilotBuilding is not loadable in this run");
            var tex = new Texture2D(4, 4);
            var src = new Material(Shader.Find("Standard")) { mainTexture = tex, mainTextureScale = new Vector2(2f, 3f), mainTextureOffset = new Vector2(0.25f, 0.5f) };
            var g = Prefab("Well"); g.GetComponentInChildren<MeshRenderer>().sharedMaterial = src;
            BakedHomeModels.ApplyHomeMaterials(g, home);
            Material made = g.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Assert.AreEqual(BakedHomeModels.HomeShaderName, made.shader.name);
            Assert.AreSame(tex, made.mainTexture);
            Assert.AreEqual(new Vector2(2f, 3f), made.mainTextureScale);
            Assert.AreEqual(new Vector2(0.25f, 0.5f), made.mainTextureOffset);
            Object.DestroyImmediate(tex); Object.DestroyImmediate(src);
        }
    }
}
