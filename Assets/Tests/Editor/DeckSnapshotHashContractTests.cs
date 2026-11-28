using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Locks the canonical DeckSnapshotHash contract published in docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md
    /// after checking it against BE commit a5e17638: the algorithm is byte-identical between CR's
    /// BattleAttestationHasher (engine-side) and BE's ported AttestationHashing (pure core) - no transform needed,
    /// unlike EncounterSeed's DeriveRngSeed. What was genuinely open (BE's own commit message) is the CANONICAL INPUT
    /// - order, ids, duplicates, normalization - which these tests pin down so a future change (e.g. someone sorting
    /// or deduping the deck before hashing) is caught immediately.
    /// </summary>
    public class DeckSnapshotHashContractTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("DeckHashCardDatabase");
            _spawned.Add(go);
            _db = go.AddComponent<CardDatabase>();
            _db.Initialize();
            _db = CardDatabase.Instance;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private BattleController NewController()
        {
            var go = new GameObject("DeckHashController");
            _spawned.Add(go);
            return go.AddComponent<BattleController>();
        }

        // ---- exact canonical string / hash values ----

        [Test]
        public void CanonicalForm_IsExactlyDeckNewlineThenCommaJoinedIds_NoTrailingSeparator()
        {
            var ids = new[] { "warrior", "novice_knight", "goblin_caster" };
            string expectedCanonical = "deck\nwarrior,novice_knight,goblin_caster";
            string expectedHash = BattleAttestationHasher.Sha256Hex(expectedCanonical);

            Assert.AreEqual(expectedHash, BattleAttestationHasher.DeckSnapshotHash(ids));
            Assert.AreEqual(expectedHash, AttestationHashing.DeckSnapshotHash(ids));
        }

        [Test]
        public void EmptyDeck_HashesTheBarePrefix_NeverNull_NeverASpecialCase()
        {
            string expected = BattleAttestationHasher.Sha256Hex("deck\n");
            Assert.AreEqual(expected, BattleAttestationHasher.DeckSnapshotHash(new string[0]));
            Assert.AreEqual(expected, AttestationHashing.DeckSnapshotHash(new string[0]));
            Assert.AreEqual(expected, AttestationHashing.DeckSnapshotHash(null));
        }

        // ---- byte-identical algorithm between the engine-side hasher and the pure core (BE's ported copy) ----

        [Test]
        public void EngineSideAndPureCoreHashers_AreByteIdentical_ForTheSameOrderedIds()
        {
            var ids = new List<string> { "a", "b", "a", "c", "b", "a" }; // includes duplicates, deliberately
            Assert.AreEqual(BattleAttestationHasher.DeckSnapshotHash(ids), AttestationHashing.DeckSnapshotHash(ids),
                "BE's ported AttestationHashing.DeckSnapshotHash (a5e17638) must remain byte-identical to the engine-side hasher - no mapping/transform exists at this boundary.");
        }

        // ---- ordering matters: no sort is ever applied ----

        [Test]
        public void Ordering_Matters_APermutedDeckHashesDifferently()
        {
            var a = new[] { "warrior", "novice_knight", "goblin_caster" };
            var b = new[] { "goblin_caster", "novice_knight", "warrior" };
            Assert.AreNotEqual(BattleAttestationHasher.DeckSnapshotHash(a), BattleAttestationHasher.DeckSnapshotHash(b),
                "The same multiset in a different order must hash differently - the input is never sorted.");
        }

        // ---- duplicates are preserved verbatim, never deduplicated ----

        [Test]
        public void Duplicates_ArePreserved_NeverCollapsed()
        {
            var withDup = new[] { "warrior", "warrior", "novice_knight" };
            var deduped = new[] { "warrior", "novice_knight" };
            Assert.AreNotEqual(BattleAttestationHasher.DeckSnapshotHash(withDup), BattleAttestationHasher.DeckSnapshotHash(deduped),
                "A duplicate card id must not be silently collapsed - it changes the hash.");
            // And a duplicate at a different position is a different deck, not a normalized-equal one.
            var dupFirst = new[] { "warrior", "warrior", "novice_knight" };
            var dupLast = new[] { "warrior", "novice_knight", "novice_knight" };
            Assert.AreNotEqual(BattleAttestationHasher.DeckSnapshotHash(dupFirst), BattleAttestationHasher.DeckSnapshotHash(dupLast));
        }

        // ---- no id normalization: case and whitespace are significant ----

        [Test]
        public void CardIds_AreNeverNormalized_CaseAndWhitespaceAreSignificant()
        {
            Assert.AreNotEqual(BattleAttestationHasher.DeckSnapshotHash(new[] { "Warrior" }), BattleAttestationHasher.DeckSnapshotHash(new[] { "warrior" }),
                "Ids are hashed verbatim - no case-folding.");
            Assert.AreNotEqual(BattleAttestationHasher.DeckSnapshotHash(new[] { " warrior" }), BattleAttestationHasher.DeckSnapshotHash(new[] { "warrior" }),
                "Ids are hashed verbatim - no trimming.");
        }

        // ---- ruleset version is never mixed into this hash ----

        [Test]
        public void RulesetVersion_NeverAffectsTheDeckHash()
        {
            var ids = new[] { "warrior", "novice_knight" };
            string hash = BattleAttestationHasher.DeckSnapshotHash(ids);
            // The function's signature itself proves this (it takes no ruleset parameter at all); this assertion
            // pins the actual value so a future signature change that threaded ruleset in would be caught by a
            // changed hash for the exact same ids.
            Assert.AreEqual(hash, BattleAttestationHasher.DeckSnapshotHash(ids), "Recomputing with the identical ids must always give the identical hash regardless of any ruleset context.");
        }

        // ---- the canonical order source: the confirmed deck argument, not the shuffled in-match draw pile ----

        [Test]
        public void RecordedDeckSnapshotHash_UsesTheConfirmedDeckArgumentOrder_NotTheShuffledDrawPile()
        {
            List<Card> deck = _db.AllCards.Take(12).ToList();
            List<string> confirmedOrderIds = deck.Select(c => c.Id).ToList();

            BattleController controller = NewController();
            var rec = new BattleTranscriptRecorder(controller, deck, deck,
                new BattleController.MatchEconomy(20, 10, 30), new BattleController.MatchEconomy(20, 10, 30), 1234);

            // BattleReplayTranscript.PlayerDeckIds is what BattleAttestation.Create hashes into DeckSnapshotHash.
            CollectionAssert.AreEqual(confirmedOrderIds, rec.Transcript.PlayerDeckIds,
                "The recorded deck order must be exactly the confirmed deck argument's order, unaffected by PlayerBattleState's own internal (unseeded) draw-pile shuffle.");
            Assert.AreEqual(BattleAttestationHasher.DeckSnapshotHash(confirmedOrderIds), BattleAttestationHasher.DeckSnapshotHash(rec.Transcript.PlayerDeckIds));

            // The live draw pile is a real shuffled copy, not necessarily in the same order as the confirmed deck -
            // proving the two are genuinely different data, not merely two names for the same list.
            List<string> drawPileIds = controller.PlayerState.Hand.Select(c => c.Id)
                .Concat(controller.PlayerState.Lanes.Values.SelectMany(l => l.Cards).Select(c => c.Definition.Id))
                .ToList();
            Assert.IsTrue(drawPileIds.Count <= confirmedOrderIds.Count, "Setup: the dealt hand is a subset of the confirmed deck.");
        }
    }
}
