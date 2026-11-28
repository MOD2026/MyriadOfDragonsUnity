using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-MS-BETA-RUNTIME-020: the Campaign header never names a "next battle" that does not exist, and the Embassy
    /// shell crop is applied to the Embassy only.</summary>
    public class MetagameRuntime020Tests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDRt020_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("Rt020Host");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void CampaignHeader_FrontierStage_StillNamesTheNextBattle()
        {
            var profile = new PlayerProfile();
            var window = CampaignMapPresenter.GetMvpWindowStagesForTests(1, profile);
            string hint = CampaignMapPresenter.BuildMvpProgressHintForTests(1, profile, window);
            StringAssert.Contains("Next battle: Stage 1-1", hint);
        }

        [Test]
        public void CampaignHeader_AllAvailableStagesCleared_NeverNamesAStaleNextBattle()
        {
            var profile = new PlayerProfile();
            var ids = Enumerable.Range(1, 12).Select(n => "1-" + n).ToList();
            profile.unlockedStageIds = new List<string>(ids);
            profile.claimedStageRewardIds = new List<string>(ids);
            var window = CampaignMapPresenter.GetMvpWindowStagesForTests(1, profile);
            Assert.IsTrue(window.All(s => s.isUnlocked), "Setup: every stage in the window is unlocked.");

            string hint = CampaignMapPresenter.BuildMvpProgressHintForTests(1, profile, window);

            StringAssert.DoesNotContain("Next battle", hint);
            StringAssert.Contains("cleared", hint);
        }

        private string ShellSprite(EmpireBuildingKind kind)
        {
            var p = _host.GetComponent<EmpireBuildingDetailPresenter>() ?? _host.AddComponent<EmpireBuildingDetailPresenter>();
            p.Initialize(kind, null, null);
            Canvas.ForceUpdateCanvases();
            return p.SurfaceSpriteNameForTests;
        }

        [Test]
        public void ApprovedShellPath_IsResolvedForEveryBuilding()
        {
            StringAssert.Contains("Embassy_Detail_Shell_Normal", EmpireBuildingDetailPresenter.EmbassyShellPathFor(EmpireBuildingKind.Embassy, false));
            // The approved Embassy shell is a still composition: Reduced Motion falls back to the same file.
            Assert.AreEqual(EmpireBuildingDetailPresenter.EmbassyShellPathFor(EmpireBuildingKind.Embassy, false),
                EmpireBuildingDetailPresenter.EmbassyShellPathFor(EmpireBuildingKind.Embassy, true));
            foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)).Cast<EmpireBuildingKind>())
            {
                StringAssert.Contains("Embassy_Detail_Shell_Normal", EmpireBuildingDetailPresenter.EmbassyShellPathFor(kind, false), kind + " uses the approved shell (normal motion).");
                StringAssert.Contains("Embassy_Detail_Shell_Normal", EmpireBuildingDetailPresenter.EmbassyShellPathFor(kind, true), kind + " uses the approved shell (reduced motion).");
            }
        }

        [Test]
        public void EveryBuilding_RendersTheApprovedShell()
        {
            foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)).Cast<EmpireBuildingKind>())
            {
                string name = ShellSprite(kind);
                Assert.AreEqual("ES_Upgrade_Shell_StoneGreen", name, kind + " must use the approved KIT_EMPIRE_STATES_V1 upgrade-panel shell (CR-22).");
            }
        }

        [Test]
        public void BuildingDetailClose_RunsTheCallerExactlyOnce_AndLeavesNoCanvas()
        {
            int closed = 0;
            var p = _host.AddComponent<EmpireBuildingDetailPresenter>();
            p.Initialize(EmpireBuildingKind.Storage, () => closed++, null);
            Canvas.ForceUpdateCanvases();
            var ret = p.CanvasObjectForTests.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Btn_Return");

            ret.onClick.Invoke();
            ret.onClick.Invoke(); // a repeat tap on the already-closed popup

            Assert.AreEqual(1, closed, "Back/Close returns exactly once.");
            Assert.IsTrue(p.CanvasObjectForTests == null || !p.CanvasObjectForTests.activeInHierarchy, "The popup canvas is gone.");
        }

        [Test]
        public void ReopeningBuildingDetail_NeverLeavesTwoDetailCanvases()
        {
            var p = _host.AddComponent<EmpireBuildingDetailPresenter>();
            p.Initialize(EmpireBuildingKind.Storage, null, null);
            p.Initialize(EmpireBuildingKind.Quarry, null, null);
            Canvas.ForceUpdateCanvases();
            int live = UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.isRootCanvas && c.gameObject.activeInHierarchy);
            Assert.AreEqual(1, live, "One live detail canvas after reopening.");
            Assert.AreEqual(EmpireBuildingKind.Quarry, p.KindForTests);
        }
    }
}
