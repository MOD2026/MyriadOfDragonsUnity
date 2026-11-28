using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>The building popup's Prerequisites row is printed from the existing upgrade rules only.</summary>
    public class EmpireBuildingDetailPrerequisiteTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDDetailPrereq_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { gold = 500_000, constructionMaterials = 500_000 }));
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private string PrerequisiteTextFor(EmpireBuildingKind kind)
        {
            var go = new GameObject("PrereqHost_" + kind);
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            empire.OpenBuildingDetailForTests(kind);
            var detail = go.GetComponent<EmpireBuildingDetailPresenter>();
            Transform t = detail.CanvasObjectForTests.transform.Find("DetailPanel/Prerequisites");
            Assert.IsNotNull(t, "The Prerequisites row exists on the popup.");
            Assert.IsFalse(t.GetComponent<Text>().raycastTarget, "The row is data, never a hit target.");
            return t.GetComponent<Text>().text;
        }

        [Test]
        public void Castle_HasNoPrerequisite()
        {
            Assert.AreEqual("None", PrerequisiteTextFor(EmpireBuildingKind.Castle));
        }

        [Test]
        public void Barracks_AndGate_ShowTheCastleLevelTheirNextUpgradeNeeds()
        {
            // CR-120b: the requirement reads "Requires Castle Lv N" (the rule's own text), or "None"
            Assert.That(PrerequisiteTextFor(EmpireBuildingKind.Barracks), Does.Contain("Castle Lv").Or.EqualTo("None"));
            Assert.That(PrerequisiteTextFor(EmpireBuildingKind.Gate), Does.Contain("Castle Lv").Or.EqualTo("None"));
        }

        [Test]
        public void FormatPrerequisiteLine_MatchesTheRealRule_ForARealProfile()
        {
            var profile = new PlayerProfile { castleLevel = 1 };
            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, EmpireBuildingId.Gate);
            string line = EmpireBuildingDetailCopy.FormatPrerequisiteLine(EmpireBuildingKind.Gate, profile);
            if (quote.RequiredCastleLevel > 0) Assert.AreEqual($"Castle Lv. {quote.RequiredCastleLevel}", line);
            else Assert.AreEqual("None", line);
        }

        [Test]
        public void BuildingsWithoutPrerequisiteData_ShowNothingInsteadOfAnInventedLine()
        {
            Assert.AreEqual(string.Empty, EmpireBuildingDetailCopy.FormatPrerequisiteLine(EmpireBuildingKind.Embassy, new PlayerProfile()));
        }
    }
}
