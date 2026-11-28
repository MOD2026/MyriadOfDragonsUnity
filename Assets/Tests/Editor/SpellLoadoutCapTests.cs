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
    /// P2317c step 2 (BS, owner-delegated): the read-time cap of a saved loadout. New players have 3 slots (Firestorm, Mend, Divine Bolt), the fourth unlocks EMPTY at Avatar level 10
    /// and 4 stays the cap at level 20. A saved loadout of 4 to 6 spells is trimmed when it is READ (SpellLoadoutAutoEquip.CapEquippedIds, used by the match and the picker), by
    /// effect priority Damage, Heal, AvatarStrike, AttackBuff - so War Cry is the spell dropped at level 1 and Divine Bolt stays. The dropped spells stay in ownedSpellIds. Nothing here
    /// touches PlayerProfile, SaveSystem or SaveMigration.
    /// </summary>
    public class SpellLoadoutCapTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        private static readonly string[] SavedFour = { "firestorm", "mend", "war_cry", "divine_bolt" };
        private static readonly string[] SavedFive = { "firestorm", "mend", "war_cry", "divine_bolt", "ember_guard" };
        private static readonly string[] SavedSix = { "firestorm", "mend", "war_cry", "divine_bolt", "ember_guard", "cleansing_root" };
        private static readonly string[] TheStarterThree = { "firestorm", "mend", "divine_bolt" };

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsSpellLoadoutCap_" + System.Guid.NewGuid().ToString("N"));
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
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void TheIdsTheseTestsRelyOn_ExistInTheCatalog()
        {
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            foreach (string spellId in SavedSix) Assert.IsTrue(catalog.Any(c => c.Id == spellId), "Setup: " + spellId + " must exist in the catalog.");
        }

        // P2385 (BS P2383): slots = 1 + research FD-01 + Avatar level 10 + Avatar level 20, never above MaxSlotCount. Asserted as relationships, not a hardcoded table.
        private static int ExpectedSlots(int avatarLevel, bool formationDoctrine) => System.Math.Min(SpellLoadoutAutoEquip.MaxSlotCount, 1 + (formationDoctrine ? 1 : 0) + (avatarLevel >= 10 ? 1 : 0) + (avatarLevel >= 20 ? 1 : 0));
        private static readonly string[] PriorityOrder = { "firestorm", "mend", "divine_bolt", "war_cry" };      // Damage, Heal, AvatarStrike, AttackBuff (PlayerSlotPriority)

        private static PlayerProfile WithResearch(PlayerProfile profile, bool formationDoctrine)
        {
            if (formationDoctrine) profile.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 1 });
            return profile;
        }

        [TestCase(1, false)] [TestCase(1, true)] [TestCase(9, false)] [TestCase(9, true)] [TestCase(10, false)] [TestCase(10, true)] [TestCase(20, false)] [TestCase(20, true)]
        public void SavedLoadouts_OfFourFiveAndSix_ResolveToTheSlotCap_AndNeverGrowPastIt(int avatarLevel, bool formationDoctrine)
        {
            foreach (string[] saved in new[] { SavedFour, SavedFive, SavedSix })
            {
                List<string> kept = SpellLoadoutAutoEquip.CapEquippedIds(saved, avatarLevel, formationDoctrine);
                Assert.AreEqual(ExpectedSlots(avatarLevel, formationDoctrine), kept.Count, "saved " + saved.Length + " spells at level " + avatarLevel + " fd " + formationDoctrine);
                Assert.LessOrEqual(kept.Count, SpellLoadoutAutoEquip.MaxSlotCount);
                Assert.AreEqual(kept.Count, kept.Distinct().Count());
                CollectionAssert.IsSubsetOf(kept, saved);
            }
        }

        [Test]
        public void TheSlotCount_Relationships_ResearchAddsOne_LevelTenAddsOne_LevelTwentyAddsOne_NeverAboveFour()
        {
            Assert.AreEqual(1, SpellLoadoutAutoEquip.RequiredSlotCount(1, false), "a new profile has one slot");
            Assert.AreEqual(SpellLoadoutAutoEquip.RequiredSlotCount(1, false) + 1, SpellLoadoutAutoEquip.RequiredSlotCount(1, true), "FD-01 adds one");
            Assert.AreEqual(SpellLoadoutAutoEquip.RequiredSlotCount(9, false) + 1, SpellLoadoutAutoEquip.RequiredSlotCount(10, false), "Avatar level 10 adds one");
            Assert.AreEqual(SpellLoadoutAutoEquip.RequiredSlotCount(19, false) + 1, SpellLoadoutAutoEquip.RequiredSlotCount(20, false), "Avatar level 20 adds one");
            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, SpellLoadoutAutoEquip.RequiredSlotCount(20, true), "all three earned = the cap");
            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, SpellLoadoutAutoEquip.RequiredSlotCount(999, true), "never above the cap");
        }

        [Test]
        public void TheSlotCount_IsReadFromTheProfile_ResearchCompleted_AndAvatarLevel_NothingIsStored()
        {
            Assert.AreEqual(1, SpellLoadoutAutoEquip.SlotCountFor(new PlayerProfile { avatarLevel = 1 }));
            Assert.AreEqual(2, SpellLoadoutAutoEquip.SlotCountFor(WithResearch(new PlayerProfile { avatarLevel = 1 }, true)));
            var running = new PlayerProfile { avatarLevel = 1 }; running.research.items.Add(new ResearchItemProgress { itemId = SpellLoadoutAutoEquip.FormationDoctrineNodeId, completedRank = 0 });
            Assert.AreEqual(1, SpellLoadoutAutoEquip.SlotCountFor(running), "a research that is not completed opens nothing");
            Assert.AreEqual(1, SpellLoadoutAutoEquip.SlotCountFor(null));
        }

        [Test]
        public void TheUnmetRequirements_AreNamedInOrder_ResearchThenLevelTenThenLevelTwenty_OneForEachLockedSlot()
        {
            CollectionAssert.AreEqual(new[] { "FD-01", "10", "20" }, SpellLoadoutAutoEquip.UnmetSlotRequirements(1, false));
            CollectionAssert.AreEqual(new[] { "10", "20" }, SpellLoadoutAutoEquip.UnmetSlotRequirements(1, true));
            CollectionAssert.AreEqual(new[] { "FD-01", "20" }, SpellLoadoutAutoEquip.UnmetSlotRequirements(10, false));
            Assert.AreEqual(0, SpellLoadoutAutoEquip.UnmetSlotRequirements(20, true).Count);
            foreach (int level in new[] { 1, 10, 20 }) foreach (bool fd in new[] { false, true })
                Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, SpellLoadoutAutoEquip.RequiredSlotCount(level, fd) + SpellLoadoutAutoEquip.UnmetSlotRequirements(level, fd).Count, "open + locked = four rows");
        }

        [Test]
        public void TheCap_KeepsTheBestRankedSpells_InThePriorityOrder_AtEverySlotCount()
        {
            foreach (string[] saved in new[] { SavedFour, SavedFive, SavedSix })
                foreach (var levelAndResearch in new[] { (1, false), (1, true), (10, true), (20, true) })
                {
                    List<string> kept = SpellLoadoutAutoEquip.CapEquippedIds(saved, levelAndResearch.Item1, levelAndResearch.Item2);
                    int slots = ExpectedSlots(levelAndResearch.Item1, levelAndResearch.Item2);
                    CollectionAssert.AreEquivalent(PriorityOrder.Take(slots).ToList(), kept, "saved " + saved.Length + " at slots " + slots + ": the best-ranked effects stay (Damage, Heal, AvatarStrike, AttackBuff)");
                }
            CollectionAssert.AreEqual(new[] { "firestorm" }, SpellLoadoutAutoEquip.CapEquippedIds(SavedFour, 1, false), "a new player keeps Firestorm");
        }

        [Test]
        public void TheCap_DoesNotMutateTheSavedList_AndTheDroppedSpellsStayOwned()
        {
            var profile = new PlayerProfile { avatarLevel = 1, equippedSpellIds = new List<string>(SavedSix) };
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            profile.ownedSpellIds = profile.ownedSpellIds.Union(SavedSix).ToList();
            List<string> ownedBefore = new List<string>(profile.ownedSpellIds);

            List<string> kept = SpellLoadoutAutoEquip.CapEquippedIds(profile.equippedSpellIds, profile.avatarLevel, SpellLoadoutAutoEquip.HasFormationDoctrine(profile));

            Assert.AreEqual(SpellLoadoutAutoEquip.SlotCountFor(profile), kept.Count);
            CollectionAssert.AreEqual(SavedSix, profile.equippedSpellIds, "the cap reads; it never rewrites the saved list");
            CollectionAssert.AreEqual(ownedBefore, profile.ownedSpellIds, "ownedSpellIds is untouched");
            foreach (string droppedId in SavedSix.Except(kept)) CollectionAssert.Contains(profile.ownedSpellIds, droppedId, droppedId + " stays owned, only unequipped");
        }

        [Test]
        public void TheNewPlayerDefault_IsFirestorm_ByAutoEquip_AndByTheCapOfTheShippedDefaultList()
        {
            CollectionAssert.AreEqual(new[] { "Firestorm" }, SpellLoadoutAutoEquip.AutoEquip(1, null).Select(s => s.Name).ToList());
            var fresh = new PlayerProfile();
            CollectionAssert.AreEqual(new[] { "firestorm" }, SpellLoadoutAutoEquip.CapEquippedIds(fresh.equippedSpellIds, 1, false), "the shipped default list holds four ids; a new player fields the first (Firestorm)");
        }

        [Test]
        public void ANewlyOpenedSlot_IsEmpty_AndNothingAutoFillsIt()
        {
            var profile = WithResearch(new PlayerProfile { avatarLevel = 10, equippedSpellIds = new List<string> { "firestorm" }, unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3", "4-15" } }, true);

            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            CollectionAssert.AreEqual(new[] { "firestorm" }, profile.equippedSpellIds, "the ownership sync never fills a newly unlocked slot");
            CollectionAssert.AreEqual(new[] { "firestorm" }, SpellLoadoutAutoEquip.CapEquippedIds(profile.equippedSpellIds, profile.avatarLevel, true), "the cap never adds a spell either");
            Assert.AreEqual(3, SpellLoadoutAutoEquip.SlotCountFor(profile));
        }

        [Test]
        public void TheCap_OnNullAndEmptyLists_ReturnsAnEmptyList_SoAutoEquipStillBacksTheMatch()
        {
            Assert.AreEqual(0, SpellLoadoutAutoEquip.CapEquippedIds(null, 1).Count);
            Assert.AreEqual(0, SpellLoadoutAutoEquip.CapEquippedIds(new List<string>(), 20, true).Count);
        }

        private SpellLoadoutPickerPresenter OpenThePicker(PlayerProfile profile, string harnessName)
        {
            SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            var harness = new GameObject(harnessName);
            _spawned.Add(harness);
            var presenter = harness.AddComponent<SpellLoadoutPickerPresenter>();
            presenter.Initialize(onBack: null);
            return presenter;
        }

        private static string HeaderOf(SpellLoadoutPickerPresenter presenter)
        {
            string compact = null;
            foreach (Text label in presenter.CanvasObjectForTests.GetComponentsInChildren<Text>(true))
            {
                string squeezed = (label.text ?? string.Empty).Replace(" ", string.Empty).ToLowerInvariant();
                if (squeezed.StartsWith("loadout") && squeezed.Contains("/")) { compact = squeezed; break; }
            }
            return compact;
        }

        [Test]
        public void TheHeader_ReadsOneOfOne_ForANewPlayer_WhoseSavedFourIsCappedToOne()
        {
            SpellLoadoutPickerPresenter presenter = OpenThePicker(new PlayerProfile { avatarLevel = 1, equippedSpellIds = new List<string>(SavedFour) }, "CapHeader_L1");
            Assert.AreEqual(1, presenter.RequiredSlotsForTests);
            Assert.AreEqual(1, presenter.SlotSelectionForTests.Count, "the saved four is capped to the one open slot at read time");
            Assert.AreEqual("loadout1/1", HeaderOf(presenter));
        }

        [Test]
        public void TheHeader_CountsFilledOverOpen_ForAllFourSlots_UntilTheLastIsEquipped()
        {
            var profile = WithResearch(new PlayerProfile
            {
                avatarLevel = 20, equippedSpellIds = new List<string>(PriorityOrder.Take(3)),
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3", "4-15" },
            }, true);
            SpellLoadoutPickerPresenter presenter = OpenThePicker(profile, "CapHeader_L20");
            Assert.AreEqual(SpellLoadoutAutoEquip.MaxSlotCount, presenter.RequiredSlotsForTests);
            Assert.AreEqual(3, presenter.SlotSelectionForTests.Count, "the fourth slot is empty on arrival");
            Assert.AreEqual("loadout3/4", HeaderOf(presenter));

            AvatarSpell fourth = SpellLoadoutSelection.ResolveSelectablePool(SaveManager.SaveData).First(s => !presenter.SlotSelectionForTests.ContainsKey(s.Effect));
            presenter.SelectSpellForTests(fourth.Id);

            Assert.AreEqual(4, presenter.SlotSelectionForTests.Count);
            Assert.AreEqual("loadout4/4", HeaderOf(presenter));
        }
    }
}
