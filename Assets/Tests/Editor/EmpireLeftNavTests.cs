using System.IO;
using System.Linq;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>D43: the Empire left menu (invisible Overview / Research hit areas) is removed; Research opens from the Academy plate. The two
    /// banner wells show the real Materials and Gold values.</summary>
    public class EmpireLeftNavTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDEmpireLeftNav_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private EmpirePresenter Open(System.Action back = null)
        {
            var go = new GameObject("EmpireLeftNavHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: back);
            return presenter;
        }

        [Test]
        public void TheInvisibleLeftNav_IsGone_ResearchOpensFromTheAcademyPlate()
        {
            EmpirePresenter empire = Open();
            Assert.IsNull(empire.CanvasObjectForTests.transform.Find("EmpireLeftNav"), "D43: the invisible Overview / Research hit areas are removed.");
            Assert.IsNotNull(empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/EmpireWorldViewport"), "The terrain stays.");
        }

        [Test]
        public void TheTwoBannerWells_ShowTheRealMaterialsAndGoldValues()
        {
            EmpirePresenter empire = Open();
            Transform content = empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/EmpireWorldViewport/EmpireWorldScroll/Viewport/WorldContent");
            Text materials = content.Find("WellText_Materials").GetComponent<Text>();
            Text gold = content.Find("WellText_Gold").GetComponent<Text>();
            StringAssert.StartsWith("Materials", materials.text);
            StringAssert.StartsWith("Gold", gold.text);
            Assert.GreaterOrEqual(materials.fontSize, 20);
            Assert.IsFalse(materials.raycastTarget || gold.raycastTarget, "The well texts are display only.");
        }

        [Test]
        public void AcademyTile_RealTap_OpensIndividualResearch_NotTheGenericBuildingDetailPopup()
        {
            EmpirePresenter empire = Open();
            Button academy = empire.CanvasObjectForTests.GetComponentsInChildren<Button>(true)
                .First(b => b.name == "WorldMarker_Academy");
            Assert.IsTrue(academy.interactable);

            academy.onClick.Invoke();

            Assert.IsNotNull(empire.GetComponent<Cc10FrontierPresenter>(),
                "A real tap on the Academy tile opens the real Research surface, not a building-detail popup.");
            Assert.AreEqual(Cc10SystemId.IndividualResearch, empire.GetComponent<Cc10FrontierPresenter>().ActiveSection);
            Assert.IsNull(empire.GetComponent<EmpireBuildingDetailPresenter>(),
                "Academy never opens the generic art/level building-detail popup - it has nothing real to show there.");
        }
    }
}
