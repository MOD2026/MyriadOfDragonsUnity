using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-509: the Avatar page shows ONE hero. With the Lady as the look and her baked prefab present, the 3D render image 'Avatar3DLady' is on with a texture, the 2D figure image is off and no 2D HeroArt is drawn; with the prefab missing the 2D figure stays and no render image is on; closing the page leaves no Lady camera or stage in the scene. Written, NOT run.</summary>
    public class AvatarLadyStageWiringTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDAvatarLady_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            DeviceTiers.OverrideForTests(DeviceTier.High);
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { playerName = "Lady Wiring", selectedAvatarAppearanceId = AvatarAppearance.LadyId }), "Setup: the Lady is the saved look");
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            AvatarLadyConfig.ResetForTests();
            DeviceTiers.OverrideForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private AvatarPresenter Open()
        {
            var go = new GameObject("LadyWiring_Avatar"); _spawned.Add(go);
            AvatarPresenter p = go.AddComponent<AvatarPresenter>();
            p.Initialize(onBackToHome: null, onOpenEmpire: () => { }, onOpenSpellLoadout: () => { });
            Assert.IsNotNull(p.CanvasObjectForTests, "Setup: the Avatar page is built");
            Assert.AreEqual(AvatarAppearance.Kind.Lady, p.LookForTests.Kind, "Setup: the look is the Lady");
            return p;
        }

        private static Image Figure(AvatarPresenter p) => p.CanvasObjectForTests.transform.Find("Avatar3DLayer/Avatar3DFigure").GetComponent<Image>();
        private static RawImage[] Raws(AvatarPresenter p) => p.CanvasObjectForTests.GetComponentsInChildren<RawImage>(true);
        private static int SceneObjects(string name) => Resources.FindObjectsOfTypeAll<Transform>().Count(t => t.name == name && t.gameObject.scene.IsValid());

        [Test]
        public void WithTheBakedPrefab_TheLadyIsTheOnlyHero_Her3DImageOn_The2DFigureAndHeroArtOff()
        {
            Assert.NotNull(Resources.Load<GameObject>(AvatarLadyConfig.Current.prefab), "Setup: the baked Lady prefab is in Resources");
            AvatarPresenter p = Open();
            RawImage lady = Raws(p).FirstOrDefault(r => r.name == AvatarHeroStage.LadyRawName);
            Assert.NotNull(lady, "a RawImage named Avatar3DLady");
            Assert.IsTrue(lady.enabled, "the Lady's image is on"); Assert.NotNull(lady.texture, "with her render texture"); Assert.IsFalse(lady.raycastTarget);
            Assert.IsFalse(Figure(p).enabled, "the 2D figure image is off while she is shown");
            Assert.IsTrue(p.HeroFallbackVisibleForTests, "P2338: the 2D HeroArt stands in until the stage has been seen drawing");
            p.ConfirmHeroDrawForTests();
            Assert.IsFalse(p.HeroFallbackVisibleForTests, "once the draw is confirmed there is no 2D HeroArt: exactly one hero");
            Assert.AreEqual(1, Raws(p).Count(r => r.enabled && r.texture != null), "one 3D image is on");
            Assert.AreEqual(1, SceneObjects("LadyAvatarCamera"), "one Lady camera");
        }

        [Test]
        public void WithoutThePrefab_The2DFigureStays_AndNoRenderImageIsOn()
        {
            AvatarLadyConfig.UseForTests(AvatarLadyConfig.Parse("{\"prefab\":\"Baked3D/Avatar/DoesNotExist\"}"));
            AvatarPresenter p = Open();
            Image figure = Figure(p);
            Assert.IsTrue(figure.enabled && figure.sprite != null, "the 2D figure shows exactly as before");
            Assert.AreEqual(0, Raws(p).Count(r => r.enabled), "no render image is on");
            Assert.IsFalse(p.HeroFallbackVisibleForTests, "the 2D figure is the hero: no second 2D HeroArt");
            Assert.AreEqual(0, SceneObjects("LadyAvatarCamera") + SceneObjects("LadyAvatarStage"), "no stage was built");
        }

        [Test]
        public void ClosingThePage_LeavesNoLadyCameraOrStageInTheScene()
        {
            AvatarPresenter p = Open();
            Assert.GreaterOrEqual(SceneObjects("LadyAvatarStage"), 1, "Setup: the stage exists while the page is open");
            p.TeardownUI();
            Assert.AreEqual(0, SceneObjects("LadyAvatarCamera"), "no Lady camera after the page closes");
            Assert.AreEqual(0, SceneObjects("LadyAvatarStage"), "no Lady stage after the page closes");
            Assert.AreEqual(0, Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name == "LadyAvatarRT"), "no render texture left");
        }
    }
}
