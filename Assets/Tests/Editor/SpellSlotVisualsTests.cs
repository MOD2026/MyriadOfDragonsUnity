using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2317d (AD-79): the 3 plus 1 spell-slot visuals. Phone strip: 126 px cells, 12 px gaps, left aligned, no redistribution (3 spells end at x 1416, 4 spells at x 1554). Avatar screen: exactly four
    /// slot visuals, the fourth locked below Avatar level 10. Spell Library: four rows at every level, row 4 locked below level 10, no fifth or sixth row. Windows battle rail: four rows.
    /// </summary>
    public class SpellSlotVisualsTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsSpellSlotVisuals_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject spawned in _spawned) { if (spawned != null) Object.DestroyImmediate(spawned); }
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static float Floor126Dpi => 126f * 160f / 48f;

        /// <summary>P2327: the layout is float arithmetic (462 comes back as 462.000031), so positions are compared within a hundredth of a pixel, never exactly.</summary>
        private static void AssertEachNear(float[] expectedValues, float[] actualValues, string what)
        {
            Assert.AreEqual(expectedValues.Length, actualValues.Length, what + " count");
            for (int valueIndex = 0; valueIndex < expectedValues.Length; valueIndex++) Assert.AreEqual(expectedValues[valueIndex], actualValues[valueIndex], 0.01f, what + " " + valueIndex);
        }

        // ---- phone strip ----

        [Test]
        public void ThePhoneStrip_WithThreeSpells_StandsOnTheAdTable_AtFloor126()
        {
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, Floor126Dpi, true, 3, false);
            Assert.AreEqual(48f, layout.Leave.x, 0.01f); Assert.AreEqual(186f, layout.Energy.x, 0.01f);
            AssertEachNear(new[] { 324f, 462f, 600f }, layout.Spells.Take(3).Select(r => r.x).ToArray(), "spell cell x");
            Assert.AreEqual(738f, layout.SpeedPause.x, 0.01f); Assert.AreEqual(876f, layout.Skip.x, 0.01f);
            Assert.AreEqual(1014f, layout.Reinforce1.x, 0.01f); Assert.AreEqual(1152f, layout.Reinforce2.x, 0.01f); Assert.AreEqual(1290f, layout.Reinforce3.x, 0.01f);
            Assert.AreEqual(1416f, layout.Reinforce3.xMax, 0.01f, "the strip ends at x 1416");
            Assert.AreEqual(126f, layout.Spells[0].width, 0.01f);
        }

        [Test]
        public void ThePhoneStrip_WithFourSpells_StandsOnTheAdTable_AtFloor126()
        {
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, Floor126Dpi, true, 4, false);
            Assert.AreEqual(48f, layout.Leave.x, 0.01f); Assert.AreEqual(186f, layout.Energy.x, 0.01f);
            AssertEachNear(new[] { 324f, 462f, 600f, 738f }, layout.Spells.Take(4).Select(r => r.x).ToArray(), "spell cell x");
            Assert.AreEqual(876f, layout.SpeedPause.x, 0.01f); Assert.AreEqual(1014f, layout.Skip.x, 0.01f);
            Assert.AreEqual(1152f, layout.Reinforce1.x, 0.01f); Assert.AreEqual(1290f, layout.Reinforce2.x, 0.01f); Assert.AreEqual(1428f, layout.Reinforce3.x, 0.01f);
            Assert.AreEqual(1554f, layout.Reinforce3.xMax, 0.01f, "the strip ends at x 1554");
        }

        // ---- Avatar screen ----

        private AvatarPresenter OpenTheAvatarScreen(int avatarLevel, string harnessName, bool formationDoctrine = false)
        {
            var profile = new PlayerProfile { avatarLevel = avatarLevel, equippedSpellIds = new List<string> { "firestorm", "mend", "war_cry", "divine_bolt" } };
            if (formationDoctrine) profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            var harness = new GameObject(harnessName);
            _spawned.Add(harness);
            var presenter = harness.AddComponent<AvatarPresenter>();
            presenter.Initialize(onBackToHome: null);
            return presenter;
        }

        private static List<Transform> Named(GameObject root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).ToList();

        [Test]
        public void TheAvatarScreen_AtLevelOne_BuildsExactlyFourSlotVisuals_ThreeLocked_WithTheUnmetRequirementsListed()
        {
            AvatarPresenter presenter = OpenTheAvatarScreen(1, "SlotVisuals_AvatarL1");
            List<Transform> orbs = Named(presenter.CanvasObjectForTests, "SpellOrb_");
            CollectionAssert.AreEquivalent(new[] { "SpellOrb_0", "SpellOrb_1", "SpellOrb_2", "SpellOrb_3" }, orbs.Select(o => o.name).ToList(), "exactly four slot visuals, no fifth or sixth");
            List<Transform> locks = Named(presenter.CanvasObjectForTests, "SpellLock_");
            CollectionAssert.AreEquivalent(new[] { "SpellLock_1", "SpellLock_2", "SpellLock_3" }, locks.Select(l => l.name).ToList(), "every slot beyond the first carries the lock");
            Text unlockList = Named(presenter.CanvasObjectForTests, "SpellUnlockList").Select(t => t.GetComponent<Text>()).Single();
            Assert.AreEqual("Slot 2: research FD-01 in the Academy\nSlot 3: Avatar level 10\nSlot 4: Avatar level 20", unlockList.text, "P2385: one line per locked slot, naming what opens it");
            Assert.AreEqual(SpellLoadoutAutoEquip.RequiredSlotCount(1), Named(presenter.CanvasObjectForTests, "SpellIcon_").Count, "an open slot shows its spell, a locked one shows none");
        }

        [Test]
        public void TheAvatarScreen_WithResearchAndLevelTwenty_HasNoLockAndNoRequirementList_OnlyTheUnmetOnesAreListed()
        {
            AvatarPresenter all = OpenTheAvatarScreen(20, "SlotVisuals_AvatarL20Fd", true);
            Assert.AreEqual(0, Named(all.CanvasObjectForTests, "SpellLock_").Count);
            Assert.AreEqual(0, Named(all.CanvasObjectForTests, "SpellUnlockList").Count);
            Object.DestroyImmediate(all.CanvasObjectForTests);
            AvatarPresenter researchOnly = OpenTheAvatarScreen(1, "SlotVisuals_AvatarL1Fd", true);
            Text list = Named(researchOnly.CanvasObjectForTests, "SpellUnlockList").Select(t => t.GetComponent<Text>()).Single();
            Assert.AreEqual("Slot 3: Avatar level 10\nSlot 4: Avatar level 20", list.text, "FD-01 done: the research line is gone, the level lines stay");
        }

        [Test]
        public void TheAvatarScreen_AtLevelTwenty_WithResearch_BuildsExactlyFourSlotVisuals_AllAvailable_NoLock()
        {
            AvatarPresenter presenter = OpenTheAvatarScreen(20, "SlotVisuals_AvatarL20", true);
            CollectionAssert.AreEquivalent(new[] { "SpellOrb_0", "SpellOrb_1", "SpellOrb_2", "SpellOrb_3" }, Named(presenter.CanvasObjectForTests, "SpellOrb_").Select(o => o.name).ToList());
            Assert.AreEqual(0, Named(presenter.CanvasObjectForTests, "SpellLock_").Count);
            Assert.AreEqual(0, Named(presenter.CanvasObjectForTests, "SpellUnlockList").Count);
        }

        // ---- Spell Library ----

        private SpellLoadoutPickerPresenter OpenTheLibrary(int avatarLevel, string harnessName, bool formationDoctrine = false)
        {
            var profile = new PlayerProfile { avatarLevel = avatarLevel, equippedSpellIds = new List<string> { "firestorm", "mend", "divine_bolt" } };
            if (formationDoctrine) profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            var harness = new GameObject(harnessName);
            _spawned.Add(harness);
            var presenter = harness.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);
            return presenter;
        }

        private static Image TheRow(SpellLoadoutPickerPresenter presenter, int rowIndex) =>
            presenter.CanvasObjectForTests.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "SlotRow_" + rowIndex);

        [Test]
        public void TheLibrary_ForANewPlayer_HasFourRows_ThreeLockedEachNamingWhatOpensIt_AndNoFifthOrSixth()
        {
            SpellLoadoutPickerPresenter presenter = OpenTheLibrary(1, "SlotVisuals_LibraryL1");
            for (int rowIndex = 0; rowIndex < 4; rowIndex++) Assert.IsNotNull(TheRow(presenter, rowIndex), "row " + rowIndex);
            Assert.IsNull(TheRow(presenter, 4), "no fifth row");
            Assert.IsNull(TheRow(presenter, 5), "no sixth row");
            Assert.AreNotEqual("SL_Row_Locked_sliced", TheRow(presenter, 0).sprite.name, "row 1 is open");
            string[] expectedLocked = { "Spell Slot 2 - Research FD-01 in the Academy", "Spell Slot 3 - Unlocks at Avatar Level 10", "Spell Slot 4 - Unlocks at Avatar Level 20" };
            for (int lockedIndex = 0; lockedIndex < 3; lockedIndex++)
            {
                Image locked = TheRow(presenter, lockedIndex + 1);
                Assert.AreEqual("SL_Row_Locked_sliced", locked.sprite.name, "row " + (lockedIndex + 2) + " uses the locked row art");
                Assert.AreEqual(expectedLocked[lockedIndex], locked.transform.Find("Name").GetComponent<Text>().text);
                Assert.AreEqual(1, presenter.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Count(t => t.text == expectedLocked[lockedIndex]), "the text appears once");
            }
        }

        [Test]
        public void TheLibrary_AtLevelTwenty_WithResearch_HasFourOpenRows_AndNoFifthOrSixth()
        {
            SpellLoadoutPickerPresenter presenter = OpenTheLibrary(20, "SlotVisuals_LibraryL20", true);
            for (int rowIndex = 0; rowIndex < 4; rowIndex++)
            {
                Image row = TheRow(presenter, rowIndex);
                Assert.IsNotNull(row, "row " + rowIndex);
                Assert.AreNotEqual("SL_Row_Locked_sliced", row.sprite.name, "row " + rowIndex + " is open at level 20 with FD-01");
            }
            Assert.IsNull(TheRow(presenter, 4)); Assert.IsNull(TheRow(presenter, 5));
            Assert.AreEqual(0, presenter.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Count(t => t.text != null && t.text.Contains("Unlocks at Avatar Level")));
        }

        // ---- Windows battle rail ----

        [Test]
        public void TheWindowsBattleRail_BuildsExactlyFourRows()
        {
            var host = new GameObject("SlotVisuals_RailHost");
            _spawned.Add(host);
            GameBootstrap bootstrap = host.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate)) _spawned.Add(candidate);

            Assert.AreEqual(4, bootstrap.SpellRailSlotCountForTests, "four rows, the six-row compression is gone");
            Assert.AreEqual(4, SpellLoadoutAutoEquip.MaxSlotCount);
        }
    }
}
