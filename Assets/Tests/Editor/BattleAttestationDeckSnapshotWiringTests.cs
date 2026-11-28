using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Proves BattleAttestationDeckSnapshot (the CC10 mission-assignment wiring point) against
    /// docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md: the hash computed for CC10 assignment, BEFORE a match
    /// starts, from the confirmed deck argument, agrees with what the finished attestation carries - and that a
    /// shuffled draw pile or the post-battle hand can never stand in for it.
    /// </summary>
    public class BattleAttestationDeckSnapshotWiringTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("DeckSnapshotWiringCardDatabase");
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
            var go = new GameObject("DeckSnapshotWiringController");
            _spawned.Add(go);
            return go.AddComponent<BattleController>();
        }

        private static BattleController.MatchEconomy Economy() => new BattleController.MatchEconomy(20, 10, 30);

        [Test]
        public void AssignmentTimeHash_MatchesTheFinishedAttestation_ForTheSameConfirmedDeck()
        {
            List<Card> confirmedDeck = _db.AllCards.Take(12).ToList();
            // Step 1 - CC10 mission assignment: computed from the confirmed deck BEFORE StartMatch runs.
            string assignmentTimeHash = BattleAttestationDeckSnapshot.ForConfirmedDeck(confirmedDeck);

            // Step 2 - the match actually plays out.
            BattleController controller = NewController();
            MatchResult? result = null;
            controller.OnMatchCompleted += r => result = r;
            var rec = new BattleTranscriptRecorder(controller, confirmedDeck, confirmedDeck, Economy(), Economy(), 555);
            rec.DealOpeningHands();
            foreach (Card card in controller.PlayerState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.PlayerPlayCard(card, lane)) break;
            foreach (Card card in controller.EnemyState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.EnemyPlayCard(card, lane)) break;
            Assert.IsTrue(rec.ConfirmFormation());
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks) rec.Tick();
            Assert.IsTrue(result.HasValue, "Setup: the match must resolve.");

            // Step 3 - the finished attestation's DeckSnapshotHash must be the SAME value assigned in step 1.
            BattleAttestation attestation = BattleAttestation.Create("mission-1", "encounter-1", "attempt-1", rec.Transcript, result.Value);
            Assert.AreEqual(assignmentTimeHash, attestation.DeckSnapshotHash,
                "The mission-assignment hash and the finished attestation's DeckSnapshotHash must be identical for an honest match.");
            Assert.IsTrue(BattleAttestationDeckSnapshot.MatchesTranscript(assignmentTimeHash, rec.Transcript));
        }

        [Test]
        public void AssignmentTimeHash_FromConfirmedDeckIds_MatchesTheOneFromResolvedCards()
        {
            List<Card> confirmedDeck = _db.AllCards.Take(10).ToList();
            List<string> confirmedDeckIds = confirmedDeck.Select(c => c.Id).ToList();
            Assert.AreEqual(BattleAttestationDeckSnapshot.ForConfirmedDeck(confirmedDeck),
                BattleAttestationDeckSnapshot.ForConfirmedDeckIds(confirmedDeckIds),
                "A caller holding only the saved id list (e.g. PlayerProfile.activeDeckCardIds) must get the same hash as one holding resolved Card objects.");
        }

        [Test]
        public void ShuffledDrawPile_CanNeverStandInForTheConfirmedDeckHash()
        {
            List<Card> confirmedDeck = _db.AllCards.Take(12).ToList();
            string confirmedHash = BattleAttestationDeckSnapshot.ForConfirmedDeck(confirmedDeck);

            BattleController controller = NewController();
            var rec = new BattleTranscriptRecorder(controller, confirmedDeck, confirmedDeck, Economy(), Economy(), 777);
            rec.DealOpeningHands();

            // The live draw pile is PlayerBattleState's own (unseeded) shuffled copy of the confirmed deck - real
            // data, not a stand-in, but a DIFFERENT order than the confirmed argument almost certainly.
            List<string> drawPileOrderIds = controller.PlayerState.Hand.Select(c => c.Id).ToList();
            string drawPileHash = BattleAttestationDeckSnapshot.ForConfirmedDeckIds(drawPileOrderIds);

            Assert.AreNotEqual(controller.PlayerState.Hand.Select(c => c.Id).ToList(), confirmedDeck.Select(c => c.Id).ToList(),
                "Setup: the dealt hand (a subset in shuffled order) is not merely the confirmed deck relisted.");
            Assert.AreNotEqual(confirmedHash, drawPileHash, "A hash taken from the shuffled draw pile/hand must never equal the confirmed-deck assignment hash.");
            Assert.IsFalse(BattleAttestationDeckSnapshot.MatchesTranscript(drawPileHash, rec.Transcript),
                "A draw-pile-derived hash must never validate against the real transcript either.");
        }

        [Test]
        public void PostBattleSurvivingHand_CanNeverStandInForTheConfirmedDeckHash()
        {
            List<Card> confirmedDeck = _db.AllCards.Take(12).ToList();
            string confirmedHash = BattleAttestationDeckSnapshot.ForConfirmedDeck(confirmedDeck);

            BattleController controller = NewController();
            MatchResult? result = null;
            controller.OnMatchCompleted += r => result = r;
            var rec = new BattleTranscriptRecorder(controller, confirmedDeck, confirmedDeck, Economy(), Economy(), 888);
            rec.DealOpeningHands();
            foreach (Card card in controller.PlayerState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.PlayerPlayCard(card, lane)) break;
            foreach (Card card in controller.EnemyState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.EnemyPlayCard(card, lane)) break;
            Assert.IsTrue(rec.ConfirmFormation());
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks) rec.Tick();
            Assert.IsTrue(result.HasValue);

            // Whatever remains in hand once the match is over (a reinforcement window leftover, or simply an empty
            // hand) is never the confirmed deck - even in the degenerate case both empty, this proves the FUNCTION
            // never silently treats "post-battle hand" as an acceptable substitute input by asserting the real
            // transcript hash (from the confirmed deck) is what MatchesTranscript actually agrees with.
            List<string> postBattleHandIds = controller.PlayerState.Hand.Select(c => c.Id).ToList();
            string postBattleHandHash = BattleAttestationDeckSnapshot.ForConfirmedDeckIds(postBattleHandIds);
            BattleAttestation attestation = BattleAttestation.Create("mission-1", "encounter-1", "attempt-1", rec.Transcript, result.Value);

            Assert.AreEqual(confirmedHash, attestation.DeckSnapshotHash, "The real attestation is bound to the CONFIRMED deck, not the post-battle hand.");
            if (postBattleHandIds.Count != confirmedDeck.Count || !postBattleHandIds.SequenceEqual(confirmedDeck.Select(c => c.Id)))
                Assert.AreNotEqual(attestation.DeckSnapshotHash, postBattleHandHash, "A post-battle-hand hash must not coincidentally equal the real, confirmed-deck attestation hash.");
        }

        [Test]
        public void DuplicateIdsAndOrder_SurviveEndToEnd_ThroughTheWiringPoint()
        {
            var withDuplicates = new List<string> { "warrior", "warrior", "novice_knight", "goblin_caster", "warrior" };
            var reordered = new List<string> { "warrior", "novice_knight", "warrior", "goblin_caster", "warrior" };
            string a = BattleAttestationDeckSnapshot.ForConfirmedDeckIds(withDuplicates);
            string b = BattleAttestationDeckSnapshot.ForConfirmedDeckIds(reordered);
            Assert.AreNotEqual(a, b, "Order (even among duplicate ids) must be preserved through the wiring point, not sorted.");
            Assert.AreEqual(BattleAttestationHasher.DeckSnapshotHash(withDuplicates), a, "The wiring point must delegate to the exact canonical hasher, no extra transform.");
        }

        [Test]
        public void RulesetVersion_HasNoWayToReachThisHash()
        {
            // The wiring point's own signatures take no ruleset parameter at all - this is a structural guarantee,
            // asserted here so a future signature change adding one would need to deliberately break this test.
            var method = typeof(BattleAttestationDeckSnapshot).GetMethod(nameof(BattleAttestationDeckSnapshot.ForConfirmedDeckIds));
            Assert.AreEqual(1, method.GetParameters().Length, "ForConfirmedDeckIds must take only the deck ids - no ruleset version parameter.");
        }
    }
}
