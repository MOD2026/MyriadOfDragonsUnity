using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-139 (BS-56 + AD-39): written, NOT run. A free construction slot with no eligible project says so honestly; a disabled upgrade is never shown as an action.</summary>
    public class EmpireFreeSlotLineTests
    {
        private const string Expected = "Slot free. Nothing to build right now.";

        private static PlayerProfile AllLaddersMaxed()
        {
            var p = new PlayerProfile { castleLevel = PlayerEmpireData.MaxCastleLevel, barracksLevel = PlayerEmpireData.MaxCastleLevel, gateLevel = PlayerEmpireData.MaxCastleLevel };
            foreach (EmpireBuildingDefinition def in EmpireBuildingRoster.Buildings)
                if (def.HasUpgradeLadder) EmpireBuildingLevels.SetLevel(p, def.Kind, PlayerEmpireData.MaxCastleLevel);
            return p;
        }

        [Test]
        public void TheLine_IsTheExactApprovedText()
        {
            Assert.AreEqual(Expected, EmpireFreeSlotLine.Text);
        }

        [Test]
        public void WhileAnUpgradeExists_EvenOneShortOfResources_NoLineIsShown()
        {
            var p = new PlayerProfile();                       // Castle, Barracks and Gate can all still be upgraded
            Assert.IsNull(EmpireFreeSlotLine.For(p));
            p.gold = 0; p.constructionMaterials = 0;
            Assert.IsNull(EmpireFreeSlotLine.For(p), "short of Gold and Materials is still an eligible project");
        }

        [Test]
        public void WhenEverythingIsAtMaximum_AFreeSlotSaysNothingIsToBuild()
        {
            PlayerProfile p = AllLaddersMaxed();
            Assert.AreEqual(Expected, EmpireFreeSlotLine.For(p));
        }

        [Test]
        public void ARealBuild_WithOnlyTheOtherBuildingsLeft_ShowsTheLine_BecauseTheirUpgradesAreNotAvailableYet()
        {
#if !MOD_DEMO_DATA
            var p = new PlayerProfile { castleLevel = PlayerEmpireData.MaxCastleLevel, barracksLevel = PlayerEmpireData.MaxCastleLevel, gateLevel = PlayerEmpireData.MaxCastleLevel };
            Assert.IsFalse(EmpireFreeSlotLine.IsEligible(EmpireUpgradeQuote.For(p, EmpireBuildingKind.Storage).Block), "Storage is NotYetAvailable in a real build");
            Assert.AreEqual(Expected, EmpireFreeSlotLine.For(p));
#else
            Assert.Pass("in a demo build the other buildings upgrade, so the line does not apply");
#endif
        }

        [Test]
        public void WithNoFreeSlot_NoLineIsShown()
        {
            PlayerProfile p = AllLaddersMaxed();
            var slots = EmpireConstructionSlots.OfProfile(p);
            foreach (EmpireConstructionState s in slots) { s.status = EmpireConstructionStatus.Building; s.buildingId = EmpireBuildingId.Castle; s.projectId = "x"; }
            EmpireConstructionSlots.Store(p, slots);
            Assert.IsNull(EmpireFreeSlotLine.For(p), "both slots are busy: nothing is free");
        }

        [Test]
        public void ABuildingThatIsBusyOrAtMaximumOrNotYetAvailable_IsNeverEligible()
        {
            Assert.IsFalse(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.MaxLevel));
            Assert.IsFalse(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.ProjectActive));
            Assert.IsFalse(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.NotYetAvailable));
            Assert.IsTrue(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.None));
            Assert.IsTrue(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.NeedGold));
            Assert.IsTrue(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.NeedMaterials));
            Assert.IsTrue(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.CastlePrerequisite));
            Assert.IsTrue(EmpireFreeSlotLine.IsEligible(EmpireUpgradeBlock.RequirementNotMet));
        }

        [Test]
        public void ADisabledUpgrade_IsNeverAnAvailableAction()
        {
#if !MOD_DEMO_DATA
            var p = new PlayerProfile { castleLevel = PlayerEmpireData.MaxCastleLevel, gold = 1_000_000, constructionMaterials = 1_000_000 };
            EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, EmpireBuildingKind.Quarry);
            Assert.AreEqual(EmpireUpgradeBlock.NotYetAvailable, q.Block);
            Assert.IsFalse(q.Startable, "rich and with a high Castle, the Quarry still cannot be started");
            Assert.AreEqual("LATER UPDATE", q.ButtonLabel());
            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Quarry, "q", out _));
#else
            Assert.Pass("demo builds keep these upgrades");
#endif
        }

        [Test]
        public void TheClassicEmpireStatus_ShowsTheLine_WhenASlotIsFreeAndNothingIsEligible()
        {
#if !MOD_DEMO_DATA
            string dir = Path.Combine(Path.GetTempPath(), "MoDFreeSlot_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            SaveSystem.ResetCurrentProfileForTests();
            EmpirePresenter.ForceClassicMapForTests = true;
            var host = new GameObject("FreeSlotHost");
            try
            {
                var profile = new PlayerProfile { castleLevel = PlayerEmpireData.MaxCastleLevel, barracksLevel = PlayerEmpireData.MaxCastleLevel, gateLevel = PlayerEmpireData.MaxCastleLevel };
                Assert.IsTrue(SaveSystem.Save(profile));
                SaveSystem.ResetCurrentProfileForTests();
                var presenter = host.AddComponent<EmpirePresenter>();
                presenter.BuildUIForTests();
                presenter.RefreshPanelForTests();
                StringAssert.Contains(Expected, presenter.QueueStatusTextForTests);
            }
            finally
            {
                EmpirePresenter.ForceClassicMapForTests = false;
                Object.DestroyImmediate(host);
                SaveSystem.ClearRootDirectoryOverride();
                SaveSystem.ResetCurrentProfileForTests();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
#else
            Assert.Pass("real-build contract");
#endif
        }
    }
}
