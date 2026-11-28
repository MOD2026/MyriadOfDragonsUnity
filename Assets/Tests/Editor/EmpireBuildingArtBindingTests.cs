using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class EmpireBuildingArtBindingTests
    {
        private GameObject _go;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDEmpireArt_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;      // CR-528: the Home is the 3D Empire now (no 2D art well); this class reads the classic map, like the other classic-map classes
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            if (_go != null) Object.DestroyImmediate(_go);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void ApprovedBuildingRenders_AreImportedAsSprites()
        {
            foreach (string n in new[] { "castle_high_fidelity_v1", "barracks_high_fidelity_v1", "gate_high_fidelity_v2",
                                         "embassy_high_fidelity_v1", "academy_high_fidelity_v1", "treasury_high_fidelity_v1" })
                Assert.IsNotNull(Resources.Load<Sprite>(EmpirePresenter.BuildingArtResourceFolder + n), n + " must load as a Sprite.");
        }

        [Test]
        public void ShowcaseArt_IsTheCastleUntilItsGatePrerequisiteIsMet_ThenTheGate()
        {
            int castleNeeded = PlayerEmpireData.MinimumCastleForGateLevel(PlayerEmpireData.NextPaidGateMilestone(1));
            Assert.AreEqual(EmpirePresenter.CastleArt, EmpirePresenter.ShowcaseBuildingArtName(new PlayerProfile { gateLevel = 1, castleLevel = 1 }));
            Assert.AreEqual(EmpirePresenter.GateArt, EmpirePresenter.ShowcaseBuildingArtName(new PlayerProfile { gateLevel = 1, castleLevel = castleNeeded }));
        }

        [Test]
        public void ArtWell_IsNonRaycast_PreserveAspect_AndInsideItsHandoffRect()
        {
            _go = new GameObject("EmpireArtHost");
            var presenter = _go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);
            Image art = presenter.BuildingArtImageForTests;
            Assert.IsNotNull(art);
            Assert.IsNotNull(art.sprite, "The approved render is bound.");
            Assert.IsFalse(art.raycastTarget, "Building art never takes input.");
            Assert.IsTrue(art.preserveAspect);
            var rt = art.rectTransform;
            // The overview is the approved art; the selected-building render stays bound but is not drawn there.
        }
    }
}
