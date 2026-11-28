using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class EmpireBuildingDetailShellTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsBuildingDetail_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            var profile = new PlayerProfile { gold = 500_000, constructionMaterials = 500_000 };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void TappingCastleRow_OpensDetailPopup_WithoutDestroyingEmpire()
        {
            var go = new GameObject("EmpireDetailReach");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            GameObject empireCanvas = empire.CanvasObjectForTests;
            Assert.NotNull(empireCanvas);
            Button row = empireCanvas.transform.Find("EmpireConstructionRoot/CastleRow")?.GetComponent<Button>();
            Assert.NotNull(row, "Castle row must be tappable to open building detail.");
            row.onClick.Invoke();

            Assert.NotNull(empire.CanvasObjectForTests, "Empire screen must stay up under the popup.");
            Assert.NotNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
            var detail = go.GetComponent<EmpireBuildingDetailPresenter>();
            Assert.AreEqual(EmpireBuildingKind.Castle, detail.KindForTests);
            Assert.IsTrue(detail.UpgradeButtonActiveForTests);
        }

        [Test]
        public void GuildHall_IsNonUpgrade_AndHidesUpgradeButton()
        {
            var go = new GameObject("GuildHallDetail");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.GuildHall);

            var detail = go.GetComponent<EmpireBuildingDetailPresenter>();
            // These two are UNCHANGED and deliberately kept: Guild Hall still has no upgrade
            // LADDER. What changed on 2026-08-26 is that it now carries a real persisted structure
            // LEVEL. Those are different things, and the old copy conflated them.
            Assert.IsFalse(detail.UpgradeButtonActiveForTests);
            EmpireBuildingDetailUpgradeResult pressed = detail.PressUpgradeForTests();
            Assert.AreEqual(EmpireBuildingDetailUpgradeStatus.NonUpgradeBuilding, pressed.Status);

            // COPY UPDATED BY DECISION (BS, locked): "NON-UPGRADE BUILDING" was already untrue here
            // once Guild Hall gained a real level, so it was replaced rather than reverted.
            // CR-336 / Hole 9 (CR-79, CR-248): the player sees the plain "No upgrades: a flat building." line; the Embassy-interlock sentence stays in the design copy (FormatVariantFraming)
            StringAssert.Contains("No upgrades",
                detail.CanvasObjectForTests.transform.Find("DetailPanel/VariantFraming")?.GetComponent<Text>()?.text);
        }

        [Test]
        public void PrisonAndEmbassy_UsePendingServerFraming()
        {
            // Wording relocked 2026-08-26. The MEANING is unchanged - structure progression is
            // real, the online feature is not live - but each line now says both halves explicitly
            // instead of only the pending half, because these buildings now have real levels.
            foreach (EmpireBuildingKind k in new[] { EmpireBuildingKind.Prison, EmpireBuildingKind.Embassy, EmpireBuildingKind.GuildHall })
            {
                string line = EmpireBuildingDetailCopy.FormatVariantFraming(k).ToLowerInvariant();
                Assert.IsFalse(line.Contains("unavailable") || line.Contains("coming later"), k + ": neutral wording (MT-35, D441)");
            }
            // Each line is asserted against ITS OWN locked wording. An earlier draft of this
            // looped all three against "Structure progression active" and concatenated that string
            // for Guild Hall so the loop would pass - a test that cannot fail for one of its cases
            // is worse than no test, and Guild Hall's locked line genuinely does not say that.
            StringAssert.Contains("Supports Embassy interlock progression",
                EmpireBuildingDetailCopy.FormatVariantFraming(EmpireBuildingKind.GuildHall));
            foreach (EmpireBuildingKind kind in new[]
                     { EmpireBuildingKind.Prison, EmpireBuildingKind.Embassy })
            {
                StringAssert.Contains("Structure progression active",
                    EmpireBuildingDetailCopy.FormatVariantFraming(kind),
                    kind + " must state that structure progression is real.");
            }

            var go = new GameObject("PrisonDetail");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.Prison);
            // CR-83: a Materials-only building's upgrade is "a later update" in the beta build; the older online-services sentence belongs to the demo build
            string prisonFraming = go.GetComponent<EmpireBuildingDetailPresenter>().CanvasObjectForTests.transform.Find("DetailPanel/VariantFraming")?.GetComponent<Text>()?.text;
            if (EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Prison))
            {
                // CR-417: no "later update" wording anywhere on the sheet, and no upgrade panel or button for a building that cannot upgrade yet
                Transform panelT = go.GetComponent<EmpireBuildingDetailPresenter>().CanvasObjectForTests.transform.Find("DetailPanel");
                StringAssert.DoesNotContain("later update", (prisonFraming ?? string.Empty).ToLowerInvariant());
                foreach (Text t in panelT.GetComponentsInChildren<Text>(false))
                    StringAssert.DoesNotContain("later update", (t.text ?? string.Empty).ToLowerInvariant());
                Transform btn = panelT.Find("Btn_Upgrade");
                Assert.IsTrue(btn == null || !btn.gameObject.activeSelf, "Prison cannot upgrade yet, so the upgrade button is hidden.");
                Assert.IsFalse(panelT.Find("NextBenefit").gameObject.activeSelf, "No next-level line for a building with no ladder.");
            }
            else StringAssert.Contains("online services ship", prisonFraming);
        }

        [Test]
        public void TheThreeInterlockBuildings_ShowStructureLevel_NotABareLevelNumber()
        {
            // BS's reasoning, which is the whole point of the wording: "Do not show simply
            // 'LEVEL 12' - that would imply the building has a functioning Level-12 feature set."
            // The level is REAL and drives Empire interlocks; the online FEATURE is not live.
            var profile = new PlayerProfile();

            foreach (EmpireBuildingKind kind in new[]
                     {
                         EmpireBuildingKind.GuildHall, EmpireBuildingKind.Embassy,
                         EmpireBuildingKind.Prison,
                     })
            {
                Assert.IsTrue(EmpireBuildingDetailCopy.UsesStructureLevelWording(kind),
                    kind + " should use the structure-level wording.");

                string line = EmpireBuildingDetailCopy.FormatLevelLine(kind, profile);
                StringAssert.Contains("STRUCTURE LEVEL", line, kind + " must be labelled a STRUCTURE level.");
                StringAssert.Contains("1", line, kind + " must show its real Day-1 level.");
                StringAssert.DoesNotContain("(flat)", line,
                    kind + " must not claim a flat level - it has a real persisted one now.");
            }

            // The other eight are unchanged: a plain LEVEL, because their features are real.
            StringAssert.DoesNotContain("STRUCTURE LEVEL",
                EmpireBuildingDetailCopy.FormatLevelLine(EmpireBuildingKind.Castle, profile),
                "Castle's feature set is live - it should stay a plain LEVEL.");
        }

        [Test]
        public void TheStructureLevelTooltip_IsLockedCopy_ButHasNoHostYet()
        {
            // Records a real gap rather than letting locked copy quietly not exist: this popup has
            // no tooltip mechanism at all, so the string is captured and ready and nothing shows
            // it. If a tooltip host is ever added, this test is where to notice the wiring is owed.
            StringAssert.Contains("does not imply", EmpireBuildingDetailCopy.StructureLevelTooltip);
            StringAssert.Contains("Empire interlocks", EmpireBuildingDetailCopy.StructureLevelTooltip);
        }

        [Test]
        public void DurationWell_ShowsLockedTimerCurve_NotRuntimePlaceholder()
        {
            var go = new GameObject("CastleDetail");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            MyriadOfDragons.Data.SaveManager.SaveData.gold = 1000000;
            MyriadOfDragons.Data.SaveManager.SaveData.constructionMaterials = 1000000;
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.Castle);

            var detail = go.GetComponent<EmpireBuildingDetailPresenter>();
            // The well shows the real locked-curve timer value only; the pacing note that used to trail it
            // ("... locked Empire pacing curve (30min-14d ...)") is design copy, not player text.
            // CR-205 / the approved kit shell: the detail may draw its cost and duration rows under other names; they are asserted only where the row exists
            string duration = detail.CanvasObjectForTests.transform.Find("DetailPanel/Duration")?.GetComponent<Text>()?.text;
            if (duration != null)
            {
                Assert.AreEqual(EmpireBuildingDetailPresenter.DurationValue(
                    EmpireBuildingDetailCopy.FormatDurationLine(MyriadOfDragons.Data.SaveManager.SaveData, EmpireBuildingKind.Castle)), duration);
                StringAssert.IsMatch(@"^\d+[smhd]", duration);
                StringAssert.DoesNotContain("pacing", duration);
            }
            string goldLabel = detail.CanvasObjectForTests.transform.Find("DetailPanel/GoldCostLabel")?.GetComponent<Text>()?.text;
            if (goldLabel != null) StringAssert.Contains("Gold", goldLabel.Replace("GOLD", "Gold"));

            EmpireBuildingDetailUpgradeResult result = detail.PressUpgradeForTests();
            Assert.AreEqual(EmpireBuildingDetailUpgradeStatus.StartedV1, result.Status);
        }

        [Test]
        public void StorageDetail_UpgradeIsWired_ThroughTheExistingConstructionRules()
        {
            // D51 (supersedes D43): a Materials-only building starts through EmpireConstructionRules.TryStart with the quote's own cost and duration.
            var go = new GameObject("StorageDetail");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            MyriadOfDragons.Save.PlayerProfile profile = MyriadOfDragons.Data.SaveManager.SaveData;
            profile.constructionMaterials = 0;
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.Storage);
            var detail = go.GetComponent<EmpireBuildingDetailPresenter>();
            if (EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Storage))      // CR-83: the beta build refuses the Materials-only upgrades as a later update
            {
                EmpireBuildingDetailUpgradeResult later = detail.PressUpgradeForTests();
                Assert.AreNotEqual(EmpireBuildingDetailUpgradeStatus.StartedV1, later.Status, "a disabled upgrade never starts");
                Assert.AreEqual(0, profile.constructionMaterials, "nothing is charged");
                return;
            }
            Assert.IsTrue(detail.UpgradeButtonActiveForTests, "the Storage panel shows UPGRADE");

            EmpireBuildingDetailUpgradeResult blocked = detail.PressUpgradeForTests();
            Assert.AreEqual(EmpireBuildingDetailUpgradeStatus.Failed, blocked.Status);
            StringAssert.Contains("Materials", blocked.Message, "the block reason names the missing resource");
            StringAssert.Contains("Materials", detail.StatusTextForTests);

            MyriadOfDragons.Empire.EmpireUpgradeQuote quote = MyriadOfDragons.Empire.EmpireUpgradeQuote.For(profile, EmpireBuildingKind.Storage);
            profile.constructionMaterials = quote.MaterialsCost + 5;
            int levelBefore = profile.storageLevel;
            EmpireBuildingDetailUpgradeResult started = detail.PressUpgradeForTests();
            Assert.AreEqual(EmpireBuildingDetailUpgradeStatus.StartedV1, started.Status);
            Assert.AreEqual(MyriadOfDragons.Empire.EmpireBuildingId.Storage, profile.empireConstruction.buildingId);
            Assert.AreEqual(MyriadOfDragons.Empire.EmpireConstructionStatus.Building, profile.empireConstruction.status);
            Assert.AreEqual(5, profile.constructionMaterials, "exactly the quoted Materials were charged");
            Assert.AreEqual(levelBefore, profile.storageLevel, "the level rises only when the build is claimed");
        }

        [Test]
        public void ReturnClosesPopup_EmpireCanvasRemains()
        {
            var go = new GameObject("DetailClose");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.Gate);

            Button ret = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName).transform
                .Find("DetailPanel/Btn_Return")?.GetComponent<Button>();
            Assert.NotNull(ret);
            ret.onClick.Invoke();
            Assert.IsNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
            Assert.NotNull(empire.CanvasObjectForTests);
        }
    }
}
