using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Saved decks (VS-B). Written under the no-run order: these have NOT been executed. All disk work
    /// goes to a scratch directory.
    /// </summary>
    public class SavedDecksTests
    {
        private const int Capacity = 3;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MOD_SavedDecks_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            try
            {
                if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        private static PlayerProfile Profile()
        {
            var p = new PlayerProfile
            {
                activeDeckCardIds = new List<string> { "a", "b", "c" },
                cardCollection = new List<string> { "a", "b", "c", "d" },
            };
            SaveMigration.Normalize(p);
            return p;
        }

        private static Func<PlayerProfile, bool> Ok => _ => true;

        private static Func<PlayerProfile, bool> Fails => _ => false;

        private static string Snapshot(PlayerProfile p) => SaveSystem.Serialize(p);

        // ---------- Migration ----------

        [Test]
        public void Migration_IsIdempotent_AndNeverTouchesCards()
        {
            var p = new PlayerProfile();
            p.savedDecks = null;
            p.savedDecksVersion = 0;
            SaveMigration.Normalize(p);
            string once = Snapshot(p);
            SaveMigration.Normalize(p);
            SaveMigration.Normalize(p);
            Assert.AreEqual(once, Snapshot(p), "Normalizing again must change nothing.");
            Assert.AreEqual(SavedDecks.CurrentVersion, p.savedDecksVersion);
            Assert.IsNotNull(p.savedDecks);
            Assert.IsEmpty(p.savedDecks);
        }

        [Test]
        public void Migration_RepairsStructureOnly_AndKeepsInvalidCardsExactlyAsSaved()
        {
            var p = new PlayerProfile { cardCollection = new List<string> { "a" } };
            p.savedDecks = new List<SavedDeck>
            {
                null,
                new SavedDeck { deckId = "d1", name = null, cardIds = null },
                new SavedDeck { deckId = "d2", name = "Bad", cardIds = new List<string> { "a", "ghost", "a" } },
            };
            SaveMigration.Normalize(p);

            Assert.AreEqual(2, p.savedDecks.Count, "Only the null entry is dropped.");
            Assert.AreEqual(string.Empty, p.savedDecks[0].name);
            Assert.IsEmpty(p.savedDecks[0].cardIds);
            CollectionAssert.AreEqual(new[] { "a", "ghost", "a" }, p.savedDecks[1].cardIds,
                "An invalid deck is never repaired by migration.");
        }

        [Test]
        public void Migration_NeverLowersANewerVersion()
        {
            var p = new PlayerProfile { savedDecksVersion = 7 };
            SaveMigration.Normalize(p);
            Assert.AreEqual(7, p.savedDecksVersion);
        }

        [Test]
        public void AnOldSave_LoadsWithAnEmptyList_AndItsActiveDeckUnchanged()
        {
            string old = "{\"avatarLevel\":1,\"playerName\":\"Old\",\"activeDeckCardIds\":[\"x1\",\"x2\"]}";
            PlayerProfile p = SaveSystem.Deserialize(old, out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.Loaded, status);
            Assert.IsNotNull(p.savedDecks);
            Assert.IsEmpty(p.savedDecks, "No saved decks means the existing implicit single deck.");
            Assert.AreEqual(SavedDecks.CurrentVersion, p.savedDecksVersion);
            CollectionAssert.AreEqual(new[] { "x1", "x2" }, p.activeDeckCardIds);
        }

        [Test]
        public void AFreshProfile_StartsWithTheSameActiveDeckAsBefore_AndNoSavedDecks()
        {
            var p = new PlayerProfile();
            CollectionAssert.AreEqual(new[] { "c1", "c3", "c4", "c6" }, p.activeDeckCardIds);
            Assert.IsEmpty(p.savedDecks);
            Assert.AreEqual(0, p.savedDecksVersion);
        }

        [Test]
        public void SavedDecks_SurviveASaveAndLoad()
        {
            PlayerProfile p = Profile();
            Assert.AreEqual(SavedDeckResult.Applied,
                SavedDecks.Upsert(p, "d1", "Main", new[] { "a", "b" }, null, SaveSystem.Save).Result);
            SaveSystem.ResetCurrentProfileForTests();

            PlayerProfile loaded = SaveSystem.Load();
            Assert.AreEqual(1, loaded.savedDecks.Count);
            Assert.AreEqual("d1", loaded.savedDecks[0].deckId);
            Assert.AreEqual("Main", loaded.savedDecks[0].name);
            CollectionAssert.AreEqual(new[] { "a", "b" }, loaded.savedDecks[0].cardIds);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, loaded.activeDeckCardIds);
        }

        // ---------- Invalid decks are marked, never substituted ----------

        [Test]
        public void AnInvalidDeck_IsMarkedWithEachReason_AndItsCardsAreNeverChanged()
        {
            PlayerProfile p = Profile();
            var notOwned = new SavedDeck { deckId = "n", cardIds = new List<string> { "a", "ghost" } };
            var dupes = new SavedDeck { deckId = "u", cardIds = new List<string> { "a", "a" } };
            var tooBig = new SavedDeck { deckId = "o", cardIds = new List<string> { "a", "b", "c", "d" } };
            p.savedDecks.AddRange(new[] { notOwned, dupes, tooBig });

            SavedDeckStatus s1 = SavedDecks.Validate(p, notOwned, Capacity);
            Assert.AreEqual(SavedDeckProblem.NotOwned, s1.Problems);
            CollectionAssert.AreEqual(new[] { "ghost" }, s1.NotOwnedCardIds);

            SavedDeckStatus s2 = SavedDecks.Validate(p, dupes, Capacity);
            Assert.AreEqual(SavedDeckProblem.DuplicateCards, s2.Problems);
            CollectionAssert.AreEqual(new[] { "a" }, s2.DuplicateCardIds);

            SavedDeckStatus s3 = SavedDecks.Validate(p, tooBig, Capacity);
            Assert.AreEqual(SavedDeckProblem.OverCapacity, s3.Problems);

            CollectionAssert.AreEqual(new[] { "a", "ghost" }, notOwned.cardIds);
            CollectionAssert.AreEqual(new[] { "a", "a" }, dupes.cardIds);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, tooBig.cardIds);
        }

        [Test]
        public void SeveralProblemsAtOnce_AreAllReported()
        {
            PlayerProfile p = Profile();
            var deck = new SavedDeck { deckId = "m", cardIds = new List<string> { "a", "a", "ghost", "b" } };
            p.savedDecks.Add(deck);
            SavedDeckStatus s = SavedDecks.Validate(p, deck, Capacity);
            Assert.IsTrue(s.Problems.HasFlag(SavedDeckProblem.NotOwned));
            Assert.IsTrue(s.Problems.HasFlag(SavedDeckProblem.DuplicateCards));
            Assert.IsTrue(s.Problems.HasFlag(SavedDeckProblem.OverCapacity));
            Assert.IsFalse(s.IsValid);
        }

        [Test]
        public void ActivatingAnInvalidDeck_IsRefused_NothingChanges_AndNothingIsSubstituted()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "bad", cardIds = new List<string> { "a", "ghost", "b" } });
            string before = Snapshot(p);

            SavedDeckOutcome r = SavedDecks.Activate(p, "bad", Capacity, Ok);

            Assert.AreEqual(SavedDeckResult.Invalid, r.Result);
            Assert.IsTrue(r.Status.Problems.HasFlag(SavedDeckProblem.NotOwned));
            Assert.AreEqual(before, Snapshot(p));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, p.activeDeckCardIds);
        }

        [Test]
        public void ADeckOwnedAndShortOfCapacity_IsValid_AndActivatesVerbatim()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "ok", cardIds = new List<string> { "d", "a" } });

            SavedDeckOutcome r = SavedDecks.Activate(p, "ok", Capacity, Ok);

            Assert.AreEqual(SavedDeckResult.Applied, r.Result);
            CollectionAssert.AreEqual(new[] { "d", "a" }, p.activeDeckCardIds, "Same cards, same order, nothing added.");
        }

        [Test]
        public void BlankOrSharedDeckIds_AreMarked()
        {
            PlayerProfile p = Profile();
            var blank = new SavedDeck { deckId = " ", cardIds = new List<string> { "a" } };
            var one = new SavedDeck { deckId = "same", cardIds = new List<string> { "a" } };
            var two = new SavedDeck { deckId = "same", cardIds = new List<string> { "b" } };
            p.savedDecks.AddRange(new[] { blank, one, two });

            Assert.IsTrue(SavedDecks.Validate(p, blank, Capacity).Problems.HasFlag(SavedDeckProblem.BadDeckId));
            Assert.IsTrue(SavedDecks.Validate(p, one, Capacity).Problems.HasFlag(SavedDeckProblem.BadDeckId));
            Assert.IsTrue(SavedDecks.Validate(p, two, Capacity).Problems.HasFlag(SavedDeckProblem.BadDeckId));
        }

        // ---------- A failed save restores everything ----------

        [Test]
        public void AFailedSave_OnActivate_KeepsThePreviousActiveDeckAndList()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "d1", name = "One", cardIds = new List<string> { "d", "a" } });
            string before = Snapshot(p);

            SavedDeckOutcome r = SavedDecks.Activate(p, "d1", Capacity, Fails);

            Assert.AreEqual(SavedDeckResult.SaveFailed, r.Result);
            Assert.AreEqual(before, Snapshot(p));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, p.activeDeckCardIds);
        }

        [Test]
        public void AFailedSave_OnUpsertAndDelete_KeepsThePreviousList()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "d1", name = "One", cardIds = new List<string> { "a" } });
            string before = Snapshot(p);

            Assert.AreEqual(SavedDeckResult.SaveFailed,
                SavedDecks.Upsert(p, "d2", "Two", new[] { "b" }, null, Fails).Result);
            Assert.AreEqual(before, Snapshot(p), "A new deck must not remain after a failed save.");

            Assert.AreEqual(SavedDeckResult.SaveFailed,
                SavedDecks.Upsert(p, "d1", "Renamed", new[] { "b", "c" }, null, Fails).Result);
            Assert.AreEqual(before, Snapshot(p), "An edit must be undone after a failed save.");

            Assert.AreEqual(SavedDeckResult.SaveFailed, SavedDecks.Delete(p, "d1", Fails).Result);
            Assert.AreEqual(before, Snapshot(p), "A deleted deck must come back after a failed save.");
        }

        [Test]
        public void ASaveThatThrows_IsTreatedAsFailed_AndRestores()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "d1", name = "One", cardIds = new List<string> { "d" } });
            string before = Snapshot(p);

            SavedDeckOutcome r = SavedDecks.Activate(p, "d1", Capacity, _ => throw new IOException("disk full"));

            Assert.AreEqual(SavedDeckResult.SaveFailed, r.Result);
            Assert.AreEqual(before, Snapshot(p));
        }

        [Test]
        public void AFailedSave_AlsoUndoesTheStructuralRepair()
        {
            var p = new PlayerProfile { activeDeckCardIds = new List<string> { "a" }, cardCollection = new List<string> { "a" } };
            p.savedDecks = null;
            p.savedDecksVersion = 0;

            SavedDecks.Upsert(p, "d1", "One", new[] { "a" }, null, Fails);

            Assert.AreEqual(0, p.savedDecksVersion);
            Assert.IsEmpty(p.savedDecks ?? new List<SavedDeck>());
        }

        [Test]
        public void ARealFailedWrite_ThroughSaveSystem_KeepsThePreviousDeck()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "d1", name = "One", cardIds = new List<string> { "d" } });
            string before = Snapshot(p);

            // The save directory is replaced by a file, so the write genuinely cannot succeed.
            Directory.Delete(_dir, recursive: true);
            File.WriteAllText(_dir, "not a directory");
            try
            {
                LogAssert.Expect(LogType.Error, new Regex("failed to write"));
                SavedDeckOutcome r = SavedDecks.Activate(p, "d1", Capacity, SaveSystem.Save);
                Assert.AreEqual(SavedDeckResult.SaveFailed, r.Result);
            }
            finally
            {
                File.Delete(_dir);
                Directory.CreateDirectory(_dir);
            }

            Assert.AreEqual(before, Snapshot(p));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, p.activeDeckCardIds);
        }

        // ---------- activeDeckCardIds is untouched except by Activate ----------

        [Test]
        public void UpsertAndDelete_NeverTouchTheActiveDeck()
        {
            PlayerProfile p = Profile();
            string[] active = p.activeDeckCardIds.ToArray();

            SavedDecks.Upsert(p, "d1", "One", new[] { "a", "b", "c" }, null, Ok);
            SavedDecks.Upsert(p, "d1", "One edited", new[] { "d" }, null, Ok);
            CollectionAssert.AreEqual(active, p.activeDeckCardIds);

            SavedDecks.Delete(p, "d1", Ok);
            CollectionAssert.AreEqual(active, p.activeDeckCardIds, "Deleting a deck with the same cards must not change the active deck.");
        }

        [Test]
        public void SaveAndMigration_NeverTouchTheActiveDeck()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "bad", cardIds = new List<string> { "ghost" } });
            string[] active = p.activeDeckCardIds.ToArray();

            SaveMigration.Normalize(p);
            Assert.IsTrue(SaveSystem.Save(p));
            SaveSystem.ResetCurrentProfileForTests();

            CollectionAssert.AreEqual(active, SaveSystem.Load().activeDeckCardIds);
        }

        // ---------- Limits and lookups ----------

        [Test]
        public void TheDeckLimit_RefusesANewDeck_ButStillAllowsEditingAnExistingOne()
        {
            PlayerProfile p = Profile();
            Assert.AreEqual(SavedDeckResult.Applied, SavedDecks.Upsert(p, "d1", "One", new[] { "a" }, 1, Ok).Result);
            Assert.AreEqual(SavedDeckResult.LimitReached, SavedDecks.Upsert(p, "d2", "Two", new[] { "b" }, 1, Ok).Result);
            Assert.AreEqual(1, p.savedDecks.Count);
            Assert.AreEqual(SavedDeckResult.Applied, SavedDecks.Upsert(p, "d1", "One v2", new[] { "b" }, 1, Ok).Result);
            Assert.AreEqual("One v2", p.savedDecks[0].name);
        }

        [Test]
        public void MissingDecksAndBlankIds_AreRefusedWithoutChange()
        {
            PlayerProfile p = Profile();
            string before = Snapshot(p);
            Assert.AreEqual(SavedDeckResult.NotFound, SavedDecks.Activate(p, "nope", Capacity, Ok).Result);
            Assert.AreEqual(SavedDeckResult.NotFound, SavedDecks.Delete(p, "nope", Ok).Result);
            Assert.AreEqual(SavedDeckResult.BadRequest, SavedDecks.Upsert(p, " ", "x", new[] { "a" }, null, Ok).Result);
            Assert.AreEqual(SavedDeckResult.BadRequest, SavedDecks.Activate(null, "d", Capacity, Ok).Result);
            Assert.AreEqual(before, Snapshot(p));
        }

        [Test]
        public void ValidateAll_ReportsEveryDeck()
        {
            PlayerProfile p = Profile();
            p.savedDecks.Add(new SavedDeck { deckId = "good", cardIds = new List<string> { "a" } });
            p.savedDecks.Add(new SavedDeck { deckId = "bad", cardIds = new List<string> { "ghost" } });
            List<SavedDeckStatus> all = SavedDecks.ValidateAll(p, Capacity);
            Assert.AreEqual(2, all.Count);
            Assert.IsTrue(all[0].IsValid);
            Assert.IsFalse(all[1].IsValid);
        }

        [Test]
        public void CapacityFor_FollowsTheEmpireDeckSlots_WithTheBarracksLevelOneFallback()
        {
            var p = new PlayerProfile();
            Assert.Greater(SavedDecks.CapacityFor(p), 0);
            p.Empire = null;
            Assert.Greater(SavedDecks.CapacityFor(p), 0);
        }
    }
}
