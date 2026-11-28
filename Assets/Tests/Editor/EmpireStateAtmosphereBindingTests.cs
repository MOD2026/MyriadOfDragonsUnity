using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Empire_Building_Detail_State_Assets_2026-09-23: the four state atmosphere overlays
    /// (Upgrade, Materials Cost on the building-detail popup; Construction, Collect on the Empire
    /// root screen) are bound at their documented Resources path, are non-raycast, and are shown
    /// only under the exact same condition that already governs the runtime content each sits
    /// behind - never an invented rule of its own.
    /// </summary>
    public class EmpireStateAtmosphereBindingTests
    {
        private System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsEmpireAtmosphere_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
        }

        // ------------------------------------------------------------ Pure path/asset checks

        [TestCase(EmpireDetailAtmosphere.Upgrade, "UI/Empire/States/Empire_Upgrade_Atmosphere_Overlay")]
        [TestCase(EmpireDetailAtmosphere.MaterialsCost, "UI/Empire/States/Empire_MaterialsCost_Atmosphere_Overlay")]
        [TestCase(EmpireDetailAtmosphere.Construction, "UI/Empire/States/Empire_Construction_Atmosphere_Overlay")]
        [TestCase(EmpireDetailAtmosphere.Collect, "UI/Empire/States/Empire_Collect_Atmosphere_Overlay")]
        public void AtmospherePath_MatchesTheDocumentedResourcesPath(EmpireDetailAtmosphere state, string expectedNormalPath)
        {
            Assert.AreEqual(expectedNormalPath, EmpireStateArtSet.AtmospherePath(state, reduceMotion: false));
            Assert.AreEqual(expectedNormalPath + "_ReducedMotion_Static", EmpireStateArtSet.AtmospherePath(state, reduceMotion: true));
        }

        [TestCase(EmpireDetailAtmosphere.Upgrade)]
        [TestCase(EmpireDetailAtmosphere.MaterialsCost)]
        [TestCase(EmpireDetailAtmosphere.Construction)]
        [TestCase(EmpireDetailAtmosphere.Collect)]
        public void BothMotionVariants_AreImportedAndMeasureTheDocumentedGeometry(EmpireDetailAtmosphere state)
        {
            foreach (bool reduceMotion in new[] { false, true })
            {
                // 2d636526a removed the proven-duplicate Reduced Motion rasters; the product degrades to the sibling variant (ResolveAtmosphereSprite), so each mode must still resolve to a measured overlay
                string path = EmpireStateArtSet.AtmospherePath(state, reduceMotion);
                Sprite sprite = EmpireStateArtSet.ResolveAtmosphereSprite(state, reduceMotion, Resources.Load<Sprite>);
                Assert.IsNotNull(sprite, $"No overlay resolves for '{path}' or its sibling variant.");
                // MT-119 caps the imported texture (1024x576 in the build); the overlay is stretched over the 1920x1080 canvas, so what is documented is its 16:9 shape and that it is never larger than the source composition
                Assert.AreEqual(1920f / 1080f, sprite.rect.width / sprite.rect.height, 0.01f, path);
                Assert.LessOrEqual(sprite.rect.width, 1920f, path); Assert.LessOrEqual(sprite.rect.height, 1080f, path);
                // CR-528: MT-119 caps the texture, so the importer raises pixelsPerUnit (53.33 for 1024 px) to keep the documented size: assert the on-screen size (width / PPU * 100 = 1920 canvas units), not the PPU
                Assert.AreEqual(1920f, sprite.rect.width / sprite.pixelsPerUnit * 100f, 1.5f, path + " on-screen width");
                Assert.AreEqual(1080f, sprite.rect.height / sprite.pixelsPerUnit * 100f, 1.5f, path + " on-screen height");
                Assert.AreEqual(0.5f, sprite.pivot.x / sprite.rect.width, 0.001f, path);
                Assert.AreEqual(0.5f, sprite.pivot.y / sprite.rect.height, 0.001f, path);
            }
        }

        // ------------------------------------------------------------ Building detail popup: Upgrade / Materials Cost

        private EmpireBuildingDetailPresenter OpenDetail(EmpireBuildingKind kind)
        {
            var go = new GameObject("AtmosphereDetail_" + kind);
            _spawned.Add(go);
            var detail = go.AddComponent<EmpireBuildingDetailPresenter>();
            detail.Initialize(kind, onClose: null, onV1Upgrade: null);
            return detail;
        }

        /// <summary>CR-205 / KitShellPath: when the approved stone-green kit shell is drawn, EmpireBuildingDetailPresenter builds BuildShellBody, which carries its own atmosphere and binds no StateAtmosphere_* overlay; the legacy BuildBody path (no kit shell) still binds them.</summary>
        private static bool KitShellDrawn(EmpireBuildingDetailPresenter detail) => detail.CanvasObjectForTests.transform.Find("DetailPanel/Shell") != null;

        [Test]
        public void Castle_HasUpgradeLadder_BothOverlaysBound_NonRaycast()
        {
            EmpireBuildingDetailPresenter detail = OpenDetail(EmpireBuildingKind.Castle);
            Assert.IsTrue(EmpireBuildingRoster.Get(EmpireBuildingKind.Castle).HasUpgradeLadder,
                "Setup: Castle is expected to carry an upgrade ladder.");

            if (KitShellDrawn(detail))
            {
                Assert.IsNull(detail.UpgradeOverlayForTests, "The kit shell carries its own atmosphere: no separate Upgrade overlay.");
                Assert.IsNull(detail.MaterialsCostOverlayForTests, "The kit shell carries its own atmosphere: no separate Materials Cost overlay.");
                return;
            }
            Image upgrade = detail.UpgradeOverlayForTests;
            Assert.IsNotNull(upgrade, "Upgrade overlay must bind behind the primary action for a ladder building.");
            Assert.IsFalse(upgrade.raycastTarget, "Upgrade overlay must never intercept the Upgrade tap.");

            Image cost = detail.MaterialsCostOverlayForTests;
            Assert.IsNotNull(cost, "Materials Cost overlay must bind behind the cost row.");
            Assert.IsFalse(cost.raycastTarget, "Materials Cost overlay must never intercept input.");
        }

        [Test]
        public void NonLadderBuilding_NoUpgradeOverlay_ButMaterialsCostStillBinds()
        {
            EmpireBuildingKind nonLadder = EmpireBuildingKind.GuildHall;
            Assert.IsFalse(EmpireBuildingRoster.Get(nonLadder).HasUpgradeLadder,
                "Setup: expected a building with no upgrade ladder.");

            EmpireBuildingDetailPresenter detail = OpenDetail(nonLadder);
            if (KitShellDrawn(detail))
            {
                Assert.IsNull(detail.UpgradeOverlayForTests, "No Upgrade atmosphere for a non-ladder building under the kit shell either.");
                Assert.IsNull(detail.MaterialsCostOverlayForTests, "The kit shell carries its own atmosphere.");
                return;
            }

            Assert.IsNull(detail.UpgradeOverlayForTests,
                "No inert Upgrade button exists for a non-ladder building, so no Upgrade atmosphere either.");
            Assert.IsNotNull(detail.MaterialsCostOverlayForTests,
                "Materials Cost overlay is independent of the upgrade ladder - it always binds behind the cost row.");
        }

        [Test]
        public void Reopen_LeavesExactlyOneOfEachOverlay()
        {
            EmpireBuildingDetailPresenter detail = OpenDetail(EmpireBuildingKind.Castle);
            detail.OpenBuildingForTests(EmpireBuildingKind.Barracks); // rebuild, same popup

            GameObject canvas = detail.CanvasObjectForTests;
            Transform detailPanel = canvas.transform.Find("DetailPanel");
            int expected = KitShellDrawn(detail) ? 0 : 1;      // the kit shell binds none; the legacy body binds exactly one of each
            Assert.AreEqual(expected, detailPanel.Cast<Transform>().Count(t => t.name == "StateAtmosphere_Upgrade"),
                "No duplicate Upgrade overlay after rebuild.");
            Assert.AreEqual(expected, detailPanel.Cast<Transform>().Count(t => t.name == "StateAtmosphere_MaterialsCost"),
                "No duplicate Materials Cost overlay after rebuild.");
        }

        // ------------------------------------------------------------ Empire root screen: Construction / Collect

        private EmpirePresenter SpawnAndInitializePresenter(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            EmpirePresenter presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null, onOpenAvatar: () => { });
            return presenter;
        }

        [Test]
        public void Idle_BothRootOverlays_AreBoundButDisabled()
        {
            var profile = new PlayerProfile();
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            EmpirePresenter presenter = SpawnAndInitializePresenter("Atmosphere_EmpireIdle");

            Assert.IsNotNull(presenter.ConstructionOverlayForTests, "Construction overlay must be created (present, disabled) even when idle.");
            Assert.IsFalse(presenter.ConstructionOverlayForTests.enabled, "Construction overlay must stay off with no active project.");
            Assert.IsFalse(presenter.ConstructionOverlayForTests.raycastTarget);

            Assert.IsNotNull(presenter.CollectOverlayForTests);
            Assert.IsFalse(presenter.CollectOverlayForTests.enabled, "Collect overlay must stay off with nothing ready.");
            Assert.IsFalse(presenter.CollectOverlayForTests.raycastTarget);
        }

        [Test]
        public void Building_EnablesConstructionOverlayOnly()
        {
            var profile = new PlayerProfile { gold = 999999, constructionMaterials = 999999 };
            bool started = EmpireConstructionService.TryStart(profile, EmpireBuildingId.Castle, "atmosphere-building", out string error);
            Assert.IsTrue(started, $"Setup: expected TryStart to succeed, got '{error}'.");
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            EmpirePresenter presenter = SpawnAndInitializePresenter("Atmosphere_EmpireBuilding");

            Assert.IsTrue(presenter.ConstructionOverlayForTests.enabled,
                "Construction overlay must show exactly when the QUEUE status is Building - same condition as the status text.");
            Assert.IsFalse(presenter.CollectOverlayForTests.enabled,
                "Collect overlay must stay off while still Building, same as the Collect button itself.");
        }

        [Test]
        public void ReadyToCollect_EnablesCollectOverlayOnly()
        {
            var profile = new PlayerProfile { gold = 999999, constructionMaterials = 999999 };
            bool started = EmpireConstructionService.TryStart(profile, EmpireBuildingId.Castle, "atmosphere-ready", out string error);
            Assert.IsTrue(started, $"Setup: expected TryStart to succeed, got '{error}'.");
            profile.empireConstruction.endsAtUtcMs = 1L;
            bool advanced = EmpireConstructionService.AdvanceIfDue(profile);
            Assert.IsTrue(advanced, "Setup: expected AdvanceIfDue to tick to ReadyToCollect.");
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            EmpirePresenter presenter = SpawnAndInitializePresenter("Atmosphere_EmpireReady");

            Assert.IsTrue(presenter.CollectOverlayForTests.enabled,
                "Collect overlay must show exactly when a project is ReadyToCollect - same condition as the Collect button.");
            Assert.IsFalse(presenter.ConstructionOverlayForTests.enabled,
                "Construction overlay must turn off once the project is ready (no longer 'Building').");
        }

        [Test]
        public void RootOverlays_SurviveTeardownAndReopen_ExactlyOneEach()
        {
            EmpirePresenter presenter = SpawnAndInitializePresenter("Atmosphere_EmpireReopen");
            presenter.TeardownUI();
            Assert.IsNull(presenter.ConstructionOverlayForTests, "Teardown clears the overlay reference.");

            presenter.Initialize(onBackToHome: null, onOpenAvatar: null);
            Assert.IsNotNull(presenter.ConstructionOverlayForTests);
            Transform constructionRoot = presenter.CanvasObjectForTests.transform.Find("EmpireConstructionRoot");
            Assert.AreEqual(1, constructionRoot.Cast<Transform>().Count(t => t.name == "StateAtmosphere_Construction"),
                "Exactly one Construction overlay after reopen.");
        }
    }
}
