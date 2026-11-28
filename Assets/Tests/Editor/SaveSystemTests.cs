using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The save system, exercised against a scratch directory rather than the real
    /// persistentDataPath - a test suite that writes to the machine's actual player profile would
    /// destroy the progress of whoever ran it.
    ///
    /// REWRITTEN 2026-08-07 against PlayerProfile as the serialised type directly (see
    /// SaveSystem.cs's own note) - the previous version of this file tested a SaveData/PlayerProfile
    /// split that PlayerProfile.cs no longer has. The emphasis is still deliberately on the failure
    /// paths rather than the happy path: a save system that round-trips a valid file is easy, the
    /// ones that lose people's progress lose it to a half-written file or a null list nobody ever
    /// serialised.
    /// </summary>
    public class SaveSystemTests
    {
        private string _scratchDirectory;

        [SetUp]
        public void SetUp()
        {
            _scratchDirectory = Path.Combine(Path.GetTempPath(), "MOD_SaveTests_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_scratchDirectory);
            SaveSystem.OverrideRootDirectoryForTests(_scratchDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            // The override is static state. A test that leaked it would point every later test in
            // the run - and any interactive Editor session afterwards - at a deleted directory.
            EmpireConstructionTimer.ClearTestClock();
            SaveSystem.ClearRootDirectoryOverride();
            // Same leak risk for the cached singleton - a test that populated CurrentProfile would
            // otherwise hand every later test in the run a stale in-memory profile instead of
            // letting it load its own.
            SaveSystem.ResetCurrentProfileForTests();

            try
            {
                if (Directory.Exists(_scratchDirectory)) Directory.Delete(_scratchDirectory, recursive: true);
            }
            catch (IOException)
            {
                // A leftover scratch directory in %TEMP% is not worth failing a green test over.
            }
        }

        private void WriteRawSaveFile(string contents) => File.WriteAllText(SaveSystem.SavePath, contents);

        // ---------- First run ----------

        [Test]
        public void Load_WithNoFileOnDisk_ReportsNewGameRatherThanCorruption()
        {
            PlayerProfile profile = SaveSystem.Load(out SaveLoadStatus status);

            // These two used to be indistinguishable, and they must not be: a first run shows the
            // tutorial, a failed load shows the tutorial AND has lost something.
            Assert.AreEqual(SaveLoadStatus.NewGame, status);
            Assert.AreEqual(1, profile.avatarLevel, "A new player must start at level 1, not 0 - a " +
                                                    "level-0 profile derives a 0-slot deck and an unplayable match.");
        }

        // ---------- Round trip ----------

        [Test]
        public void SaveThenLoad_PreservesEveryPersistedField()
        {
            var written = new PlayerProfile
            {
                avatarLevel = 31,
                castleLevel = 12,
                barracksLevel = 25,
                gateLevel = 4,
                totalMatches = 40,
                totalWins = 27,
                winStreak = 3,
                gold = 2500,
                gems = 300,
                constructionMaterials = 4200,
                expeditionDayKeyUtc = "2026-08-24",
                expeditionGoldEarnedTodayUtc = 350,
                expeditionAttemptsTodayUtc = 2,
                vipPlanId = "monthly",
                vipStartedUtcTicks = 1000,
                vipExpiresUtcTicks = 2000,
                vipClaimsConsumed = 2,
                battlePassClaimedFreeTier = 3,
                battlePassClaimedPaidTier = 1,
            };
            written.hasSeenIntro = true;
            written.seenChapters.Add("prologue");
            written.seenChapters.Add("chapter_two");
            written.cardCollection.Add("dragon_007");
            written.activeDeckCardIds.Clear();
            written.activeDeckCardIds.Add("dragon_007");
            written.ownedSpellIds = new List<string> { "firestorm", "mend", "war_cry", "divine_bolt", "sun_lance" };
            written.equippedSpellIds = new List<string> { "firestorm", "mend", "war_cry", "sun_lance" };

            Assert.IsTrue(SaveSystem.Save(written));

            PlayerProfile read = SaveSystem.Load(out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.Loaded, status);
            Assert.AreEqual(31, read.avatarLevel);
            Assert.AreEqual(12, read.castleLevel);
            Assert.AreEqual(25, read.barracksLevel);
            Assert.AreEqual(4, read.gateLevel);
            Assert.AreEqual(40, read.totalMatches);
            Assert.AreEqual(27, read.totalWins);
            Assert.AreEqual(3, read.winStreak);
            Assert.AreEqual(2500, read.gold);
            Assert.AreEqual(300, read.gems);
            Assert.AreEqual(4200, read.constructionMaterials);
            Assert.AreEqual("2026-08-24", read.expeditionDayKeyUtc);
            Assert.AreEqual(350, read.expeditionGoldEarnedTodayUtc);
            Assert.AreEqual(2, read.expeditionAttemptsTodayUtc);
            Assert.AreEqual("monthly", read.vipPlanId);
            Assert.AreEqual(1000, read.vipStartedUtcTicks);
            Assert.AreEqual(2000, read.vipExpiresUtcTicks);
            Assert.AreEqual(2, read.vipClaimsConsumed);
            Assert.AreEqual(3, read.battlePassClaimedFreeTier);
            Assert.AreEqual(1, read.battlePassClaimedPaidTier);
            Assert.IsTrue(read.hasSeenIntro);
            CollectionAssert.AreEqual(new[] { "prologue", "chapter_two" }, read.seenChapters);
            CollectionAssert.AreEqual(new[] { "dragon_007" }, read.activeDeckCardIds);
            CollectionAssert.Contains(read.cardCollection, "dragon_007");
            // Not exact equality: Load() runs SaveMigration.Normalize, which runs
            // SpellOwnershipSync - with this profile's real avatarLevel (31), that legitimately
            // adds every Avatar-level-gated spell (ember_wave/rallying_gale/stone_judgment) on
            // top of what was explicitly written, same as it would for a real returning player.
            CollectionAssert.IsSubsetOf(new[] { "firestorm", "mend", "war_cry", "divine_bolt", "sun_lance" }, read.ownedSpellIds);
            CollectionAssert.AreEqual(new[] { "firestorm", "mend", "war_cry", "sun_lance" }, read.equippedSpellIds,
                "equippedSpellIds was written non-empty, so the sync's backfill-only-when-empty rule must leave it untouched.");
        }

        [Test]
        public void Save_OverAnExistingProfile_ReplacesItWithoutLeavingATempFile()
        {
            SaveSystem.Save(new PlayerProfile { avatarLevel = 5 });
            SaveSystem.Save(new PlayerProfile { avatarLevel = 9 });

            Assert.AreEqual(9, SaveSystem.Load().avatarLevel);
            Assert.IsFalse(File.Exists(SaveSystem.SavePath + ".tmp"),
                "The write-then-swap left its temp file behind - it would be picked up as debris " +
                "and, worse, means the swap did not complete.");
        }

        // ---------- Corruption ----------

        [Test]
        public void Load_WithMalformedJson_QuarantinesTheFileAndStartsFresh()
        {
            WriteRawSaveFile("{ this is not json at all ");

            PlayerProfile profile = SaveSystem.Load(out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.RecoveredFromCorruption, status);
            Assert.AreEqual(1, profile.avatarLevel);
            Assert.IsFalse(File.Exists(SaveSystem.SavePath), "The unreadable file should have been moved aside.");

            // Renamed, never deleted: a corrupt save is still the only copy of that player's
            // progress, and destroying it removes any chance of recovering it by hand.
            string[] quarantined = Directory.GetFiles(_scratchDirectory, "*.corrupt-*");
            Assert.AreEqual(1, quarantined.Length, "The corrupt save was not preserved for recovery.");
        }

        [Test]
        public void Load_WithWellFormedJsonOfTheWrongShape_IsTreatedAsCorruption()
        {
            // JsonUtility does not throw on this - it returns a PlayerProfile with every field at
            // its default, which is indistinguishable from a real save unless something checks.
            // Checking for a known field name in the raw text is that check.
            WriteRawSaveFile("{\"someOtherGame\":true,\"score\":42}");

            SaveSystem.Load(out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.RecoveredFromCorruption, status);
        }

        [Test]
        public void Load_WithAnEmptyFile_IsTreatedAsCorruption()
        {
            // The exact shape a crash mid-write used to leave behind, before write-then-swap.
            WriteRawSaveFile(string.Empty);

            SaveSystem.Load(out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.RecoveredFromCorruption, status);
        }

        [Test]
        public void Load_WithTruncatedJson_DoesNotThrow()
        {
            string valid = SaveSystem.Serialize(new PlayerProfile { avatarLevel = 20 });
            WriteRawSaveFile(valid.Substring(0, valid.Length / 2));

            Assert.DoesNotThrow(() => SaveSystem.Load(out _),
                "A half-written save must degrade to a fresh profile, never throw on the boot path.");
        }

        // ---------- Normalisation ----------

        [Test]
        public void Normalize_ClampsLevelsThatWouldProduceAnUnplayableMatch()
        {
            var profile = new PlayerProfile { avatarLevel = 0, castleLevel = -5, barracksLevel = 0, gateLevel = -1 };

            SaveMigration.Normalize(profile);

            Assert.AreEqual(1, profile.avatarLevel);
            Assert.AreEqual(1, profile.castleLevel);
            Assert.AreEqual(1, profile.barracksLevel);
            Assert.AreEqual(1, profile.gateLevel);
        }

        [Test]
        public void Normalize_ReplacesNullListsRatherThanLeavingThemForTheFirstCallerToTripOver()
        {
            // JsonUtility leaves a List field null when the key is absent from the JSON - the
            // single most common source of a NullReferenceException on a load path.
            var profile = new PlayerProfile
            {
                seenChapters = null,
                cardCollection = null,
                activeDeckCardIds = null,
                unlockedStageIds = null,
                inventoryAssets = null,
                ownedSpellIds = null,
                equippedSpellIds = null,
            };

            SaveMigration.Normalize(profile);

            Assert.IsNotNull(profile.seenChapters);
            Assert.IsNotNull(profile.cardCollection);
            Assert.IsNotNull(profile.activeDeckCardIds);
            Assert.IsNotNull(profile.unlockedStageIds);
            Assert.IsNotNull(profile.inventoryAssets);
            Assert.IsNotNull(profile.ownedSpellIds);
            Assert.IsNotNull(profile.equippedSpellIds);
        }

        [Test]
        public void Normalize_MigrationRepairPass_BackfillsARealReturningPlayersProgressDerivedSpells()
        {
            // Spell-Book Acquisition + Ownership Sync (LOCKED 2026-08-24): a pre-existing save
            // that predates ownedSpellIds/equippedSpellIds (both null, as JsonUtility leaves them
            // for any key absent from an old file) but has real Avatar-level/stage progress must
            // not regress to the starter four on its first load under the new schema.
            var profile = new PlayerProfile
            {
                avatarLevel = 12,
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-6", "2-4", "2-8", "3-3" },
                ownedSpellIds = null,
                equippedSpellIds = null,
            };

            SaveMigration.Normalize(profile);

            CollectionAssert.Contains(profile.ownedSpellIds, "stone_judgment",
                "Avatar L12 progress should have backfilled Stone Judgment ownership, not just the starter four.");
            CollectionAssert.Contains(profile.ownedSpellIds, "cinder_lash");
            CollectionAssert.Contains(profile.ownedSpellIds, "fault_line");
            Assert.IsTrue(profile.equippedSpellIds.Count > 0,
                "A profile with no equippedSpellIds and a non-empty backfilled ownedSpellIds must get a real auto-equipped loadout, not stay empty.");
        }

        [Test]
        public void Normalize_RepairsAWinCountThatExceedsMatchesPlayed()
        {
            var profile = new PlayerProfile { totalMatches = 2, totalWins = 10 };

            SaveMigration.Normalize(profile);

            Assert.GreaterOrEqual(profile.totalMatches, profile.totalWins,
                "A win rate above 100% divides every downstream calculation into nonsense.");
        }

        [Test]
        public void Normalize_ClampsStaminaToItsOwnMaxAndNeverBelowZero()
        {
            var overMax = new PlayerProfile { stamina = 999, maxStamina = 100 };
            SaveMigration.Normalize(overMax);
            Assert.AreEqual(100, overMax.stamina, "Current stamina must never read above its own maximum.");

            var negative = new PlayerProfile { stamina = -5, gold = -10, gems = -3 };
            SaveMigration.Normalize(negative);
            Assert.AreEqual(0, negative.stamina);
            Assert.AreEqual(0, negative.gold);
            Assert.AreEqual(0, negative.gems);
        }

        [Test]
        public void Normalize_ClampsExpeditionMaterialsAndDailyCountersToNeverBelowZero()
        {
            var profile = new PlayerProfile
            {
                constructionMaterials = -50,
                expeditionGoldEarnedTodayUtc = -1,
                expeditionAttemptsTodayUtc = -1,
            };

            SaveMigration.Normalize(profile);

            Assert.AreEqual(0, profile.constructionMaterials);
            Assert.AreEqual(0, profile.expeditionGoldEarnedTodayUtc);
            Assert.AreEqual(0, profile.expeditionAttemptsTodayUtc);
        }

        [Test]
        public void Normalize_ReplacesANullExpeditionDayKeyWithEmptyString()
        {
            // JsonUtility leaves a string field null (not empty) when its key is absent from the
            // JSON - a pre-2026-08-24 save on disk predates this field entirely.
            var profile = new PlayerProfile { expeditionDayKeyUtc = null };

            SaveMigration.Normalize(profile);

            Assert.IsNotNull(profile.expeditionDayKeyUtc);
            Assert.AreEqual(string.Empty, profile.expeditionDayKeyUtc);
        }

        // ---------- SaveSystem.CurrentProfile ----------

        [Test]
        public void CurrentProfile_ReturnsTheSameInstanceOnRepeatedAccess()
        {
            PlayerProfile first = SaveSystem.CurrentProfile;
            PlayerProfile second = SaveSystem.CurrentProfile;
            Assert.AreSame(first, second, "Two systems reading CurrentProfile must get the same live object.");
        }

        [Test]
        public void CurrentProfile_ChangesFromOneReaderAreVisibleToAnother()
        {
            // The actual point of a shared singleton over "everyone calls LoadOrCreate() and gets
            // their own copy": one system's change must be visible to another WITHOUT a
            // save-then-reload round trip, in the same running session.
            int before = SaveSystem.CurrentProfile.gold;

            SaveSystem.CurrentProfile.gold += 777;

            Assert.AreEqual(before + 777, SaveSystem.CurrentProfile.gold,
                "A second reference obtained afterward must see the change the first one made.");
        }

        [Test]
        public void Profile_IsTheSameSingletonAsCurrentProfile()
        {
            // SaveSystem.Profile and SaveSystem.CurrentProfile are two names for the same shared
            // instance (CurrencyManager uses one, SaveManager uses the other) - they must never
            // drift into two independently-loaded copies, which is the exact bug CurrentProfile
            // exists to prevent in the first place.
            Assert.AreSame(SaveSystem.Profile, SaveSystem.CurrentProfile);
        }

        // ---------- PlayerProfile behaviour ----------

        [Test]
        public void RecordMatchResult_TracksMatchesAndWinsAcrossAReload()
        {
            var profile = PlayerProfile.LoadOrCreate();

            profile.RecordMatchResult(isVictory: true);
            SaveSystem.Save(profile);

            var reloaded = PlayerProfile.LoadOrCreate();
            Assert.AreEqual(1, reloaded.totalMatches);
            Assert.AreEqual(1, reloaded.totalWins);
        }

        [Test]
        public void RecordMatchResult_ResetsWinStreakOnALoss()
        {
            var profile = PlayerProfile.LoadOrCreate();

            profile.RecordMatchResult(isVictory: true);
            profile.RecordMatchResult(isVictory: true);
            Assert.AreEqual(2, profile.winStreak);

            profile.RecordMatchResult(isVictory: false);
            Assert.AreEqual(0, profile.winStreak, "A loss must end the current streak.");
        }

        [Test]
        public void MarkChapterSeen_IsIdempotent()
        {
            var profile = PlayerProfile.LoadOrCreate();

            profile.MarkChapterSeen("prologue");
            profile.MarkChapterSeen("prologue");

            Assert.AreEqual(1, profile.seenChapters.Count(id => id == "prologue"));
            Assert.IsTrue(profile.HasSeenChapter("prologue"));
        }

        [Test]
        public void ResetProgress_RemovesTheFileFromDisk()
        {
            var profile = new PlayerProfile { avatarLevel = 12 };
            SaveSystem.Save(profile);
            Assert.IsTrue(SaveSystem.Exists);

            Assert.IsTrue(SaveSystem.Delete());

            Assert.IsFalse(SaveSystem.Exists);
        }
        // ================= Frozen save v4 (D381, VS-F) =================
        // Written under the no-run rule: NOT executed. JsonUtility cannot carry unknown fields through a load, so there
        // is deliberately no test claiming it does; the downgrade aid is the backup file.

        private const string LegacyV3Json =
            "{\"avatarLevel\":1,\"playerName\":\"OldV3\",\"gold\":50000,\"constructionMaterials\":50000," +
            "\"empireConstruction\":{\"projectId\":\"legacy-1\",\"buildingId\":1,\"targetLevel\":2,\"status\":1," +
            "\"costCharged\":true,\"costGold\":250,\"costMaterials\":1100,\"startedUtcMs\":1000,\"endsAtUtcMs\":99999999999}}";

        [Test]
        public void PlayerProfileV3_LoadsIntoV4_WithIdleSecondConstructionSlot()
        {
            PlayerProfile p = SaveSystem.Deserialize(LegacyV3Json, out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.Loaded, status);
            Assert.AreEqual(ProfileSchema.Current, p.profileSchemaVersion);
            Assert.IsNotNull(p.empireConstructionSecond);
            Assert.AreEqual(EmpireConstructionStatus.Idle, p.empireConstructionSecond.status);
            Assert.AreEqual(string.Empty, p.empireConstructionSecond.projectId);
            Assert.AreEqual(EmpireBuildingId.None, p.empireConstructionSecond.buildingId);

            Assert.AreEqual("legacy-1", p.empireConstruction.projectId, "Slot 1 is never moved, reset or duplicated.");
            Assert.AreEqual(EmpireConstructionStatus.Building, p.empireConstruction.status);
            Assert.AreEqual(EmpireBuildingId.Castle, p.empireConstruction.buildingId);
            Assert.AreEqual(99999999999L, p.empireConstruction.endsAtUtcMs);
        }

        [Test]
        public void PlayerProfileV3_LoadsIntoV4_WithEmptyResearchAndCosmetics()
        {
            PlayerProfile p = SaveSystem.Deserialize(LegacyV3Json, out _);

            Assert.IsNotNull(p.research);
            Assert.AreEqual(1, p.research.ownedSlotCount);
            Assert.AreEqual(0, p.research.definitionVersion);
            Assert.IsEmpty(p.research.items);
            Assert.IsEmpty(p.research.activeSlots);
            Assert.IsEmpty(p.research.trees);

            Assert.IsNotNull(p.cosmetics);
            Assert.IsEmpty(p.cosmetics.ownedCardFrameIds);
            Assert.IsEmpty(p.cosmetics.ownedTitleIds);
            Assert.AreEqual(string.Empty, p.cosmetics.equippedCardFrameId);
            Assert.AreEqual(string.Empty, p.cosmetics.equippedTitleId);
        }

        [Test]
        public void SaveMigration_Normalize_InitializesAllResearchNestedLists()
        {
            var nothing = new PlayerProfile { research = null, cosmetics = null, empireConstructionSecond = null };
            SaveMigration.Normalize(nothing);
            Assert.IsNotNull(nothing.empireConstructionSecond);
            Assert.IsNotNull(nothing.research);
            Assert.IsNotNull(nothing.research.items);
            Assert.IsNotNull(nothing.research.activeSlots);
            Assert.IsNotNull(nothing.research.trees);
            Assert.IsNotNull(nothing.cosmetics);
            Assert.IsNotNull(nothing.cosmetics.ownedCardFrameIds);
            Assert.IsNotNull(nothing.cosmetics.ownedTitleIds);

            var hollow = new PlayerProfile
            {
                research = new ResearchProfileState { items = null, activeSlots = null, trees = null },
                cosmetics = new CosmeticEntitlementsState { ownedCardFrameIds = null, ownedTitleIds = null, equippedCardFrameId = null, equippedTitleId = null },
            };
            SaveMigration.Normalize(hollow);
            Assert.IsEmpty(hollow.research.items);
            Assert.IsEmpty(hollow.research.activeSlots);
            Assert.IsEmpty(hollow.research.trees);
            Assert.IsEmpty(hollow.cosmetics.ownedCardFrameIds);
            Assert.IsEmpty(hollow.cosmetics.ownedTitleIds);
            Assert.AreEqual(string.Empty, hollow.cosmetics.equippedCardFrameId);
            Assert.AreEqual(string.Empty, hollow.cosmetics.equippedTitleId);
        }

        [Test]
        public void SaveMigration_Normalize_ClampsResearchSlotsRanksAndTimes()
        {
            foreach ((int given, int expected) in new[] { (0, 1), (-4, 1), (1, 1), (2, 2), (3, 3), (9, 3) })
            {
                var p = new PlayerProfile { research = new ResearchProfileState { ownedSlotCount = given } };
                SaveMigration.Normalize(p);
                Assert.AreEqual(expected, p.research.ownedSlotCount, "ownedSlotCount " + given);
            }

            var q = new PlayerProfile();
            q.research.definitionVersion = -3;
            q.research.items.Add(new ResearchItemProgress { itemId = "a", completedRank = -5 });
            q.research.items.Add(new ResearchItemProgress { itemId = "b", completedRank = 7 });
            q.research.trees.Add(new ResearchTreeTierState { treeId = "t", completedTier = -2, publishedTierRevision = -9 });
            q.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "a", targetRank = 2, durationSeconds = 60, startedUtcMs = -50 });

            SaveMigration.Normalize(q);

            Assert.AreEqual(0, q.research.definitionVersion);
            Assert.AreEqual(0, q.research.items.Single(i => i.itemId == "a").completedRank);
            Assert.AreEqual(7, q.research.items.Single(i => i.itemId == "b").completedRank);
            Assert.AreEqual(0, q.research.trees.Single().completedTier);
            Assert.AreEqual(0, q.research.trees.Single().publishedTierRevision);
            Assert.IsEmpty(q.research.activeSlots,
                "A negative start time clamps to 0, and a research with no start time is not running - it must never complete.");
        }

        [Test]
        public void SaveMigration_Normalize_RejectsMalformedActiveResearchAsIdle()
        {
            var p = new PlayerProfile();
            p.research.ownedSlotCount = 1;
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "ok", targetRank = 3, durationSeconds = 600, startedUtcMs = 1_700_000_000_000L });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "duplicate-slot", targetRank = 1, durationSeconds = 60, startedUtcMs = 5 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 1, itemId = "unowned-slot", targetRank = 1, durationSeconds = 60, startedUtcMs = 5 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "", targetRank = 1, durationSeconds = 60, startedUtcMs = 5 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "no-rank", targetRank = 0, durationSeconds = 60, startedUtcMs = 5 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "no-duration", targetRank = 1, durationSeconds = 0, startedUtcMs = 5 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "no-start", targetRank = 1, durationSeconds = 60, startedUtcMs = 0 });
            p.research.activeSlots.Add(null);

            SaveMigration.Normalize(p);

            Assert.AreEqual(1, p.research.activeSlots.Count, "Only the one well-formed research in an owned slot survives; every other slot reads Idle.");
            Assert.AreEqual("ok", p.research.activeSlots[0].itemId);
            Assert.AreEqual(3, p.research.activeSlots[0].targetRank);
            Assert.AreEqual(600, p.research.activeSlots[0].durationSeconds);
            Assert.AreEqual(1_700_000_000_000L, p.research.activeSlots[0].startedUtcMs);
            Assert.IsEmpty(p.research.items, "A malformed research must grant nothing.");
        }

        [Test]
        public void SaveMigration_Normalize_ClearsUnearnedEquippedCosmetics()
        {
            var p = new PlayerProfile();
            p.cosmetics.ownedCardFrameIds.AddRange(new[] { "frame-a", "frame-a", "", "frame-b", null });
            p.cosmetics.ownedTitleIds.AddRange(new[] { "title-a", " ", "title-a" });
            p.cosmetics.equippedCardFrameId = "frame-NOT-owned";
            p.cosmetics.equippedTitleId = "title-a";

            SaveMigration.Normalize(p);

            CollectionAssert.AreEqual(new[] { "frame-a", "frame-b" }, p.cosmetics.ownedCardFrameIds, "Duplicate and empty ids are removed.");
            CollectionAssert.AreEqual(new[] { "title-a" }, p.cosmetics.ownedTitleIds);
            Assert.AreEqual(string.Empty, p.cosmetics.equippedCardFrameId, "An equipped id that is not owned is cleared, never auto-granted.");
            Assert.AreEqual("title-a", p.cosmetics.equippedTitleId, "An owned equipped id is kept.");
        }

        // ---------- Two construction slots through the real service ----------
        // Only buildings that are enabled in EVERY build are started here (Castle, Barracks, Gate). The Materials-only
        // buildings (Storage, Quarry, ...) are disabled in real builds ("later update") and are gated by the Castle
        // interlock, so a test that starts one fails for reasons unrelated to the slots.
        //   Barracks 1 -> 5 needs Castle >= MinimumCastleForBarracksLevel(5) = 3.
        //   Castle N -> N+1 needs, per the interlock, a building at level N (Academy at 1 for 1 -> 2; Storage at 3 for
        //   3 -> 4); Storage is only enforced in a build where it can be upgraded, so the profiles below give it level 3
        //   and are valid either way.

        private const string LegacyBarracksProjectJson =
            "{\"avatarLevel\":1,\"playerName\":\"OldV3\",\"gold\":50000,\"constructionMaterials\":50000," +
            "\"empireConstruction\":{\"projectId\":\"legacy-1\",\"buildingId\":2,\"targetLevel\":5,\"status\":1," +
            "\"costCharged\":true,\"costGold\":1000,\"costMaterials\":1000,\"startedUtcMs\":1000,\"endsAtUtcMs\":99999999999}}";

        [Test]
        public void EmpireConstructionService_TwoSlots_PreservesLegacySlotOneProject()
        {
            Assert.IsTrue(EmpireConstructionSlots.SecondSlotEnabled, "The CR-119 seam must be wired to empireConstructionSecond.");
            PlayerProfile p = SaveSystem.Deserialize(LegacyBarracksProjectJson, out _);
            EmpireConstructionTimer.UtcNowMsOverrideForTests = 2_000;

            Assert.IsTrue(EmpireConstructionService.TryStart(p, EmpireBuildingId.Castle, "second-1", out string error), error);

            Assert.AreEqual("legacy-1", p.empireConstruction.projectId, "The legacy project stays in Slot 1, untouched.");
            Assert.AreEqual(EmpireConstructionStatus.Building, p.empireConstruction.status);
            Assert.AreEqual(EmpireBuildingId.Barracks, p.empireConstruction.buildingId);
            Assert.AreEqual(5, p.empireConstruction.targetLevel);
            Assert.AreEqual(1_000L, p.empireConstruction.startedUtcMs);
            Assert.AreEqual(99999999999L, p.empireConstruction.endsAtUtcMs);

            Assert.AreEqual("second-1", p.empireConstructionSecond.projectId);
            Assert.AreEqual(EmpireBuildingId.Castle, p.empireConstructionSecond.buildingId);
            Assert.AreEqual(EmpireConstructionStatus.Building, p.empireConstructionSecond.status);
            Assert.AreEqual(2_000L, p.empireConstructionSecond.startedUtcMs, "Slot 2 has its own timer.");

            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Gate, "third", out string busy));
            Assert.AreEqual(EmpireConstructionSlots.AllSlotsBusy, busy);
            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Castle, "again", out string same));
            Assert.AreEqual(EmpireConstructionSlots.SameBuildingBlocked, same);
            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Barracks, "legacy-again", out string sameLegacy));
            Assert.AreEqual(EmpireConstructionSlots.SameBuildingBlocked, sameLegacy);
        }

        [Test]
        public void EmpireConstructionService_TwoSlots_IndependentCompletionAndClaim()
        {
            var p = new PlayerProfile
            {
                gold = 1_000_000_000,
                constructionMaterials = 1_000_000_000,
                castleLevel = 3,
                barracksLevel = 1,
                storageLevel = 3,
            };
            const long t0 = 1_000_000L;
            const long later = t0 + 10_000_000_000L;   // far past the first project, long before the second one ends

            EmpireConstructionTimer.UtcNowMsOverrideForTests = t0;
            Assert.IsTrue(EmpireConstructionService.TryStart(p, EmpireBuildingId.Barracks, "barracks-p", out string e1), e1);
            int barracksTarget = p.empireConstruction.targetLevel;
            EmpireConstructionTimer.UtcNowMsOverrideForTests = later;
            Assert.IsTrue(EmpireConstructionService.TryStart(p, EmpireBuildingId.Castle, "castle-p", out string e2), e2);
            int castleTarget = p.empireConstructionSecond.targetLevel;

            Assert.AreEqual(EmpireConstructionStatus.ReadyToCollect, p.empireConstruction.status, "Slot 1's own timer elapsed.");
            Assert.AreEqual(EmpireConstructionStatus.Building, p.empireConstructionSecond.status, "Slot 2 has its own timer.");
            Assert.Greater(p.empireConstructionSecond.endsAtUtcMs, later);
            Assert.AreEqual(EmpireBuildingId.Barracks, p.empireConstruction.buildingId);
            Assert.AreEqual(EmpireBuildingId.Castle, p.empireConstructionSecond.buildingId);

            Assert.IsTrue(EmpireConstructionService.TryClaimComplete(p, "barracks-p"));
            Assert.AreEqual(barracksTarget, p.barracksLevel);
            Assert.AreEqual(EmpireConstructionStatus.Building, p.empireConstructionSecond.status, "Claiming one slot must not disturb the other.");
            Assert.AreEqual(3, p.castleLevel);
            Assert.IsFalse(EmpireConstructionService.TryClaimComplete(p, "castle-p"), "Not finished yet, so nothing is granted.");

            EmpireConstructionTimer.UtcNowMsOverrideForTests = p.empireConstructionSecond.endsAtUtcMs;
            Assert.IsTrue(EmpireConstructionService.AdvanceIfDue(p));
            Assert.AreEqual(EmpireConstructionStatus.ReadyToCollect, p.empireConstructionSecond.status);
            Assert.IsTrue(EmpireConstructionService.TryClaimComplete(p, "castle-p"));
            Assert.AreEqual(castleTarget, p.castleLevel);
            Assert.IsFalse(EmpireConstructionService.TryClaimComplete(p, "castle-p"), "A claim is idempotent.");
            Assert.AreEqual(barracksTarget, p.barracksLevel, "The first project was not claimed twice.");
        }

        [Test]
        public void EmpireConstructionService_DisabledBuilding_RefusesWithItsRealReason()
        {
            if (!EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Storage))
                Assert.Ignore("Storage upgrades are enabled in this build, so there is no disabled building to refuse.");

            var p = new PlayerProfile { gold = 50_000, constructionMaterials = 50_000, storageLevel = 1 };
            Assert.IsFalse(EmpireConstructionService.TryStart(p, EmpireBuildingId.Storage, "disabled-p", out string error));
            Assert.AreEqual(EmpireUpgradeAvailability.LaterUpdateLine, error);
            Assert.AreEqual(50_000, p.gold, "Nothing is charged for a refused project.");
            Assert.AreEqual(50_000, p.constructionMaterials);
            Assert.AreEqual(EmpireConstructionStatus.Idle, p.empireConstruction.status);
            Assert.AreEqual(EmpireConstructionStatus.Idle, p.empireConstructionSecond.status);
        }

        // ---------- Research round trips ----------

        private static string DescribeResearch(ResearchProfileState r) =>
            r.definitionVersion + "|" + r.ownedSlotCount + "|" +
            string.Join(",", r.items.Select(i => i.itemId + ":" + i.completedRank)) + "|" +
            string.Join(",", r.activeSlots.Select(a => $"{a.slotIndex}:{a.itemId}:{a.targetRank}:{a.startedUtcMs}:{a.durationSeconds}")) + "|" +
            string.Join(",", r.trees.Select(t => $"{t.treeId}:{t.completedTier}:{t.publishedTierRevision}"));

        [Test]
        public void ResearchProfile_RoundTripsAll105RankProgress()
        {
            var p = new PlayerProfile();
            p.research.definitionVersion = 3;
            for (int i = 0; i < 21; i++)
                p.research.items.Add(new ResearchItemProgress { itemId = "item-" + i.ToString("00"), completedRank = 5 });
            p.research.trees.Add(new ResearchTreeTierState { treeId = "tree-a", completedTier = 4, publishedTierRevision = 2 });
            p.research.trees.Add(new ResearchTreeTierState { treeId = "tree-b", completedTier = 1, publishedTierRevision = 0 });

            PlayerProfile loaded = SaveSystem.Deserialize(SaveSystem.Serialize(p), out _);

            Assert.AreEqual(21, loaded.research.items.Count);
            Assert.AreEqual(105, loaded.research.items.Sum(i => i.completedRank), "All 105 completed ranks survive.");
            Assert.AreEqual(DescribeResearch(p.research), DescribeResearch(loaded.research));
        }

        [Test]
        public void ResearchProfile_RoundTripsThreeConcurrentSlots()
        {
            var p = new PlayerProfile();
            p.research.ownedSlotCount = 3;
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 0, itemId = "item-a", targetRank = 2, startedUtcMs = 1_700_000_000_111L, durationSeconds = 3600 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 1, itemId = "item-b", targetRank = 5, startedUtcMs = 1_700_000_000_222L, durationSeconds = 86_400 });
            p.research.activeSlots.Add(new ResearchSlotState { slotIndex = 2, itemId = "item-c", targetRank = 1, startedUtcMs = 1_700_000_000_333L, durationSeconds = 45 });

            PlayerProfile loaded = SaveSystem.Deserialize(SaveSystem.Serialize(p), out _);

            Assert.AreEqual(3, loaded.research.ownedSlotCount);
            Assert.AreEqual(3, loaded.research.activeSlots.Count, "Three concurrent researches in three owned slots all survive normalization.");
            Assert.AreEqual(DescribeResearch(p.research), DescribeResearch(loaded.research));
        }

        // ---------- First v4 write keeps the previous file ----------

        [Test]
        public void ProfileV4_DowngradeBackup_IsCreatedBeforeWrite()
        {
            string path = SaveSystem.SavePath;
            const string original = "{\"avatarLevel\":1,\"playerName\":\"V3Player\",\"gold\":123}";
            File.WriteAllText(path, original);
            SaveSystem.ResetCurrentProfileForTests();

            PlayerProfile p = SaveSystem.Load();
            Assert.AreEqual(ProfileSchema.Current, p.profileSchemaVersion, "Loading moves the profile up in memory...");
            Assert.AreEqual(original, File.ReadAllText(path), "...but loading alone does not touch the file.");
            Assert.IsFalse(File.Exists(SaveSystem.BackupPathFor(path, 0)));

            p.gold = 999;
            Assert.IsTrue(SaveSystem.Save(p));

            string backup = SaveSystem.BackupPathFor(path, 0);
            Assert.IsTrue(File.Exists(backup), "The previous file must be copied before the first v4 write.");
            Assert.AreEqual(original, File.ReadAllText(backup));
            Assert.IsTrue(Regex.IsMatch(File.ReadAllText(path), "\"profileSchemaVersion\":\\s*4"));

            p.gold = 1000;
            Assert.IsTrue(SaveSystem.Save(p));
            Assert.AreEqual(original, File.ReadAllText(backup), "A backup is never overwritten, and a v4 file needs no new one.");

            File.WriteAllText(path, "{\"avatarLevel\":1,\"profileSchemaVersion\":2,\"gold\":55}");
            SaveSystem.ResetCurrentProfileForTests();
            PlayerProfile fromV2 = SaveSystem.Load();
            fromV2.gold = 56;
            Assert.IsTrue(SaveSystem.Save(fromV2));
            Assert.IsTrue(File.Exists(SaveSystem.BackupPathFor(path, 2)), "One backup per source version.");
            Assert.AreEqual(original, File.ReadAllText(backup), "The version-0 backup is still the original file.");
        }

        [Test]
        public void SelectedAvatarAppearance_OldSaveIsEmpty_OwnedAndLadyRoundTrip_UnownedIsCleared_NullIsEmpty()
        {
            // 'warrior' and 'butcher' are real ids in Resources/Data/card_data.json. cardCollection itself is never mutated by
            // CollectionSchemaMigration (ids it cannot verify are only listed in collectionMigrationUnknownIds), so the
            // ownership check does not depend on whether a CardDatabase exists in EditMode.
            Assert.AreEqual(string.Empty, SaveSystem.Deserialize(LegacyV3Json, out _).selectedAvatarAppearanceId,
                "An old save has no selection, so the featured card is derived.");
            Assert.AreEqual(string.Empty, new PlayerProfile().selectedAvatarAppearanceId);

            var owned = new PlayerProfile { cardCollection = new List<string> { "warrior", "butcher" }, selectedAvatarAppearanceId = "warrior" };
            Assert.AreEqual("warrior", SaveSystem.Deserialize(SaveSystem.Serialize(owned), out _).selectedAvatarAppearanceId,
                "An owned card id round-trips.");

            var lady = new PlayerProfile { selectedAvatarAppearanceId = ProfileSchema.LadyAvatarId };
            Assert.IsEmpty(lady.cardCollection, "The lady look needs no card.");
            Assert.AreEqual("lady_avatar", ProfileSchema.LadyAvatarId);
            Assert.AreEqual(ProfileSchema.LadyAvatarId, SaveSystem.Deserialize(SaveSystem.Serialize(lady), out _).selectedAvatarAppearanceId,
                "'lady_avatar' is always valid and round-trips.");

            var unowned = new PlayerProfile { cardCollection = new List<string> { "warrior" }, selectedAvatarAppearanceId = "butcher" };
            SaveMigration.Normalize(unowned);
            Assert.AreEqual(string.Empty, unowned.selectedAvatarAppearanceId, "A card the player does not own is cleared, never granted.");
            CollectionAssert.AreEqual(new[] { "warrior" }, unowned.cardCollection);

            var unknown = new PlayerProfile { cardCollection = new List<string> { "warrior" }, selectedAvatarAppearanceId = "no_such_appearance" };
            SaveMigration.Normalize(unknown);
            Assert.AreEqual(string.Empty, unknown.selectedAvatarAppearanceId);

            var nulled = new PlayerProfile { selectedAvatarAppearanceId = null };
            SaveMigration.Normalize(nulled);
            Assert.AreEqual(string.Empty, nulled.selectedAvatarAppearanceId);
            Assert.AreEqual(ProfileSchema.Current, nulled.profileSchemaVersion, "The schema version is not bumped by this field.");
        }

        [Test]
        public void ProfileV4_BackupFailure_BlocksTheWrite_AndLeavesTheOldFile()
        {
            string path = SaveSystem.SavePath;
            const string original = "{\"avatarLevel\":1,\"playerName\":\"V3Player\",\"gold\":123}";
            File.WriteAllText(path, original);
            SaveSystem.ResetCurrentProfileForTests();
            PlayerProfile p = SaveSystem.Load();
            p.gold = 999;

            Directory.CreateDirectory(SaveSystem.BackupPathFor(path, 0));   // a directory squats on the backup name

            LogAssert.Expect(LogType.Error, new Regex("failed to write"));
            Assert.IsFalse(SaveSystem.Save(p), "No backup means no write.");
            Assert.AreEqual(original, File.ReadAllText(path), "The previous file must still be there, unchanged.");
        }
    }
}
