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
    public class SpellLoadoutPickerTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsSpellLoadoutPicker_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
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

        /// <summary>P2327: the loadout rows of the Spell Library are the V2 SlotRow_N images (CR-588 removed the legacy SlotSummary and EffectColumns layers); a locked row wears the SL_Row_Locked art.</summary>
        private static Image SlotRowOf(SpellLoadoutPickerPresenter presenter, int rowIndex) =>
            presenter.CanvasObjectForTests.GetComponentsInChildren<Image>(true).FirstOrDefault(image => image.name == "SlotRow_" + rowIndex);

        private static bool RowIsLocked(SpellLoadoutPickerPresenter presenter, int rowIndex) => SlotRowOf(presenter, rowIndex).sprite.name == "SL_Row_Locked_sliced";

        [Test]
        public void ResolveSelectablePool_FreshPlayer_IsStarterFourFromUnlockResolver()
        {
            var profile = new PlayerProfile { avatarLevel = 1 };
            List<AvatarSpell> pool = SpellLoadoutSelection.ResolveSelectablePool(profile);
            CollectionAssert.AreEquivalent(
                new[] { "firestorm", "mend", "war_cry", "divine_bolt" },
                pool.Select(s => s.Id).ToList());
            Assert.IsTrue(SpellLoadoutSelection.PoolCoversAllSlots(pool));
        }

        [Test]
        public void ResolveSelectablePool_IncludesOwnedSpellBookGrant()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 1,
                ownedSpellIds = new List<string> { "sun_lance" },
            };
            List<AvatarSpell> pool = SpellLoadoutSelection.ResolveSelectablePool(profile);
            Assert.IsTrue(pool.Any(s => s.Id == "sun_lance"),
                "SpellBookGrant ownership must remain equippable even though SpellUnlockResolver never unlocks it.");
        }

        [Test]
        public void TryApply_RejectsTwoDifferentHealSpells_AsDuplicateEffect()
        {
            var profile = new PlayerProfile { avatarLevel = 10, unlockedStageIds = new List<string> { "1-6" } }; // unlocks Vital Spark alongside starter Mend
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });      // P2385: three slots = 1 + FD-01 + Avatar level 10
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "firestorm", "mend", "vital_spark" });

            Assert.AreEqual(SpellLoadoutApplyStatus.DuplicateEffect, result.Status);
        }

        [Test]
        public void TryApply_RejectsTheSameSpellIdTwice_AsDuplicateSpellId()
        {
            var profile = new PlayerProfile { avatarLevel = 10 };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });      // P2385: three slots = 1 + FD-01 + Avatar level 10
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "firestorm", "mend", "mend" });

            Assert.AreEqual(SpellLoadoutApplyStatus.DuplicateSpellId, result.Status);
        }

        [Test]
        public void TryApply_WritesEquippedSpellIds_InSlotOrder()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 9, // under the L10 fourth-slot threshold - this test is about slot ORDER/write, not the loadout expansion itself
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3" },
            };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });      // P2385: below level 10 the only extra slot is the FD-01 research one: two slots
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            // P2385: two slots (1 + FD-01). The expansion is SpellLoadoutExpansionTests' job, this one stays about slot order/write.
            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "cinder_lash", "vital_spark" });
            Assert.AreEqual(SpellLoadoutApplyStatus.Applied, result.Status);
            CollectionAssert.AreEqual(
                new[] { "cinder_lash", "vital_spark", "divine_bolt" },
                profile.equippedSpellIds);
        }

        [Test]
        public void TryApply_RejectsSpellNotInPool()
        {
            var profile = new PlayerProfile { avatarLevel = 10 };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });      // P2385: three slots = 1 + FD-01 + Avatar level 10
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile,
                new[] { "cinder_lash", "mend", "divine_bolt" });
            Assert.AreEqual(SpellLoadoutApplyStatus.NotSelectable, result.Status);
        }

        [Test]
        public void Presenter_BuildsColumns_AndConfirmWritesProfile()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 9, // under the L10 fourth-slot threshold - this test is about the presenter's own confirm flow, not expansion
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3" },
                equippedSpellIds = new List<string> { "firestorm", "mend", "war_cry", "divine_bolt" },
            };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });      // P2385: two slots = 1 + FD-01 (the saved four is capped to them at read time)
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("LoadoutHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);

            Assert.NotNull(presenter.CanvasObjectForTests);
            Assert.IsTrue(SpellLoadoutUiLibrary.HasSpellLoadoutV1Pack);
            Assert.IsNotNull(presenter.CanvasObjectForTests.transform.Find("Background")?.GetComponent<Image>()?.sprite, "CR-159: the screen draws the SpellLibrary3DV1 backdrop (not the retired cinematic one)");
            Assert.AreEqual(2, presenter.RequiredSlotsForTests, "level 9 with FD-01: 1 + 1");
            Assert.NotNull(SlotRowOf(presenter, 0), "the loadout rows are the V2 SlotRow_N (CR-588)");
            Assert.NotNull(presenter.CanvasObjectForTests.transform.Find("ConfirmBar/Btn_ConfirmLoadout"));
            Assert.IsFalse(RowIsLocked(presenter, 1), "the second row is open (FD-01)");
            Assert.IsTrue(RowIsLocked(presenter, 2), "level 9: the third row is locked (Avatar level 10)");
            Assert.IsTrue(RowIsLocked(presenter, 3), "level 9: the fourth row is locked (Avatar level 20)");

            // CR-159: a pick goes into the SELECTED slot (the Equip/Replace model), so each replacement selects the slot it replaces first.
            presenter.SelectSlotForTests(0); presenter.SelectSpellForTests("cinder_lash");
            presenter.SelectSlotForTests(1); presenter.SelectSpellForTests("vital_spark");

            SpellLoadoutApplyResult applied = presenter.ConfirmForTests();
            Assert.AreEqual(SpellLoadoutApplyStatus.Applied, applied.Status, applied.Message);

            PlayerProfile saved = SaveManager.SaveData;
            CollectionAssert.AreEqual(
                new[] { "cinder_lash", "vital_spark" },
                saved.equippedSpellIds);
        }

        [Test]
        public void Presenter_AtAvatarL10WithFd01_RendersThreeOpenSlots_TheThirdEmptyAndNeverAutoFilled_AndConfirmWritesThree()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 10,
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3", "4-15" },
                equippedSpellIds = new List<string> { "firestorm", "mend" },
            };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("LoadoutHarness_L10");
            _spawned.Add(go);
            var presenter = go.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);

            Assert.AreEqual(3, presenter.RequiredSlotsForTests, "1 + FD-01 + Avatar level 10");
            Assert.IsFalse(RowIsLocked(presenter, 2), "the third row is open");
            Assert.IsTrue(RowIsLocked(presenter, 3), "the fourth row waits for Avatar level 20");
            Assert.IsNull(SlotRowOf(presenter, 4), "no fifth row");

            // Prefill kept the saved two and left the new third slot EMPTY; pick a third distinct effect from the unlocked pool.
            Assert.AreEqual(2, presenter.SlotSelectionForTests.Count, "The new slot unlocks empty - never auto-filled.");
            List<AvatarSpell> pool = SpellLoadoutSelection.ResolveSelectablePool(SaveManager.SaveData);
            AvatarSpell fourth = pool.First(s =>
                !presenter.SlotSelectionForTests.ContainsKey(s.Effect));
            presenter.SelectSpellForTests(fourth.Id);

            SpellLoadoutApplyResult applied = presenter.ConfirmForTests();
            Assert.AreEqual(SpellLoadoutApplyStatus.Applied, applied.Status, applied.Message);
            Assert.AreEqual(3, SaveManager.SaveData.equippedSpellIds.Count);
            Assert.AreEqual(3, SaveManager.SaveData.equippedSpellIds.Distinct().Count());
        }

        [Test]
        public void Presenter_AtAvatarL20WithFd01_StaysAtFourSlots_AndRefusesConfirmUntilFull()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 20,
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3", "4-15", "5-15", "7-15" },
                equippedSpellIds = new List<string> { "firestorm", "mend", "divine_bolt" },
            };
            profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("LoadoutHarness_L20");
            _spawned.Add(go);
            var presenter = go.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);

            Assert.AreEqual(4, presenter.RequiredSlotsForTests);
            Assert.IsFalse(RowIsLocked(presenter, 3), "the fourth row is open");
            Assert.IsNull(SlotRowOf(presenter, 4), "no fifth row");

            SpellLoadoutApplyResult incomplete = presenter.ConfirmForTests();
            Assert.AreEqual(SpellLoadoutApplyStatus.WrongCount, incomplete.Status,
                "Migration never auto-fills newly unlocked slots — confirm must refuse until the player picks 4.");

            List<AvatarSpell> pool = SpellLoadoutSelection.ResolveSelectablePool(SaveManager.SaveData);
            foreach (AvatarSpell spell in pool)
            {
                if (presenter.SlotSelectionForTests.Count >= 4) break;
                if (presenter.SlotSelectionForTests.ContainsKey(spell.Effect)) continue;
                presenter.SelectSpellForTests(spell.Id);
            }

            Assert.AreEqual(4, presenter.SlotSelectionForTests.Count);
            SpellLoadoutApplyResult applied = presenter.ConfirmForTests();
            Assert.AreEqual(SpellLoadoutApplyStatus.Applied, applied.Status, applied.Message);
            Assert.AreEqual(4, SaveManager.SaveData.equippedSpellIds.Count);
        }

        [Test]
        public void Home_SpellsButton_OpensPicker_AndBackReturnsHome()
        {
            var profile = new PlayerProfile { avatarLevel = 1, gold = 100, gems = 50, stamina = 30, maxStamina = 100 };
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("HomeLoadoutReach");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            // Real reachability path since the Home IA rebuild - Spell Loadout is no longer a
            // direct Home button (register: "SpellLoadoutPicker -> modal launched from Collection
            // or Battle preparation. Never permanent navigation"). Neither of those two launch
            // points has been wired yet (real, separate follow-up work, not done in this pass) -
            // the one still-real path today is Avatar's own existing Spell Loadout button
            // (AvatarPresenter's onOpenSpellLoadout callback, unchanged by this rebuild).
            Button identityBtn = homeCanvas.transform.Find("TopHud/IdentityRoot")?.GetComponent<Button>();
            Assert.NotNull(identityBtn, "Setup: expected the identity header to open Avatar.");
            identityBtn.onClick.Invoke();
            GameObject avatarCanvas = GameObject.Find("AvatarCanvas");
            Assert.NotNull(avatarCanvas, "Setup: expected Avatar to open.");
            Button spellBtn = avatarCanvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_SpellLoadout");
            Assert.NotNull(spellBtn, "Setup: expected Avatar's own Spell Loadout button.");
            spellBtn.onClick.Invoke();
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find(SpellLoadoutPickerPresenter.CanvasName));

            Button back = GameObject.Find(SpellLoadoutPickerPresenter.CanvasName).transform
                .Find("LoadoutHeader/Btn_Back")?.GetComponent<Button>();
            Assert.NotNull(back);
            back.onClick.Invoke();
            // Opened from Avatar, so Back returns to Avatar (the previous screen); Avatar's own Back then reaches Home.
            Assert.NotNull(GameObject.Find("AvatarCanvas"), "Back returns to Avatar, the opener.");
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.IsNull(go.GetComponent<SpellLoadoutPickerPresenter>());
        }
    }
}
