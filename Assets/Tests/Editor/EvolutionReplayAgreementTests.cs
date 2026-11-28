using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-104 / CR-106: written, NOT run (no test runs without a named decision). Since CR-106 (D328) the transcript carries the player's Evolution steps (PlayerEvolutionSteps, canonical "pevo=" line only
    /// when some step is non-zero), so a replay rebuilds the identical evolved units with the PLAIN base-card resolver: a step-3 match replays to the same result with no outside knowledge.
    /// Two independent live runs are never compared with each other: the opening hand comes from an unseeded shuffle, so only a recorded run and ITS replay are comparable.
    /// </summary>
    public class EvolutionReplayAgreementTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("EvolutionReplayCardDatabase");
            _spawned.Add(go);
            _db = go.AddComponent<CardDatabase>();
            _db.Initialize();
            _db = CardDatabase.Instance;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private BattleController NewController()
        {
            var go = new GameObject("EvolutionReplayController");
            _spawned.Add(go);
            return go.AddComponent<BattleController>();
        }

        private static BattleController.MatchEconomy Economy() => new BattleController.MatchEconomy(20, 10, 30);
        private List<Card> Deck(int offset) => _db.AllCards.Skip(offset).Take(12).ToList();
        private Card Base(string id) => _db.AllCards.First(c => c.Id == id);
        private Func<string, Card> PlainResolver => id => Base(id);
        private static string HashOf(MatchResult r) => BattleAttestationHasher.MatchResultHash(r);

        /// <summary>Records a whole match. <paramref name="playerBase"/> is evolved to <paramref name="step"/> exactly as GameBootstrap does; the recorder gets the FIELDED deck plus the steps.</summary>
        private (BattleReplayTranscript transcript, MatchResult result) RunRecorded(List<Card> playerBase, List<Card> enemy, int step, int seed)
        {
            List<Card> fielded = EvolutionStatBonus.ApplyToDeck(playerBase, id => step);
            var steps = Enumerable.Repeat(step, fielded.Count).ToList();
            BattleController controller = NewController();
            MatchResult? result = null;
            controller.OnMatchCompleted += r => result = r;
            var rec = new BattleTranscriptRecorder(controller, fielded, enemy, Economy(), Economy(), seed, 1, null, false, steps);
            rec.DealOpeningHands();
            foreach (Card card in controller.PlayerState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.PlayerPlayCard(card, lane)) break;
            foreach (Card card in controller.EnemyState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.EnemyPlayCard(card, lane)) break;
            Assert.IsTrue(rec.ConfirmFormation(), "Setup: something must be deployed to start combat.");
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
            {
                for (int s = 0; s < controller.Spellbook.Count; s++) if (rec.CastSpell(s, Lane.Front)) break;
                rec.Tick();
            }
            Assert.IsTrue(result.HasValue, "Setup: the recorded match must resolve.");
            return (rec.Transcript, result.Value);
        }

        [Test]
        public void Step3_LiveResultEqualsReplayResult_WithThePlainResolver()
        {
            var (t, live) = RunRecorded(Deck(0), Deck(20), 3, 424242);
            Assert.IsTrue(t.HasEvolution);
            BattleReplayOutcome replay = BattleReplayRunner.Replay(t, NewController(), PlainResolver);
            Assert.IsTrue(replay.Completed, replay.Error);
            Assert.AreEqual(HashOf(live), HashOf(replay.Result), "A step-3 match must replay to the identical result from the transcript alone.");
        }

        [Test]
        public void Step3_WithACardInBothDecks_OnlyThePlayerSideIsEvolved()
        {
            List<Card> player = Deck(0), enemy = Deck(6);                                   // overlapping decks: some ids are on both sides
            Assert.IsTrue(player.Select(c => c.Id).Intersect(enemy.Select(c => c.Id)).Any(), "Setup: the decks must share an id.");
            var (t, live) = RunRecorded(player, enemy, 3, 11);
            BattleReplayOutcome replay = BattleReplayRunner.Replay(t, NewController(), PlainResolver);
            Assert.IsTrue(replay.Completed, replay.Error);
            Assert.AreEqual(HashOf(live), HashOf(replay.Result));
        }

        [Test]
        public void Step3_Replay_IsDeterministic()
        {
            var (t, _) = RunRecorded(Deck(0), Deck(20), 3, 99);
            BattleReplayOutcome one = BattleReplayRunner.Replay(t, NewController(), PlainResolver), two = BattleReplayRunner.Replay(t, NewController(), PlainResolver);
            Assert.IsTrue(one.Completed && two.Completed);
            Assert.AreEqual(HashOf(one.Result), HashOf(two.Result));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Steps0To2_LeaveTheTranscriptBytesAndHashUnchanged(int step)
        {
            var (t, live) = RunRecorded(Deck(0), Deck(20), step, 7);
            // CR-527: CR-106 records any NON-ZERO step (the transcript says what the player fielded); only step 0 leaves the bytes untouched. Steps 1-2 change no stat, so they still replay to the live result.
            Assert.AreEqual(step != 0, t.HasEvolution, step == 0 ? "Step 0: nothing is recorded." : "A non-zero step is recorded as played.");
            if (step == 0) { Assert.IsEmpty(t.PlayerEvolutionSteps); StringAssert.DoesNotContain("pevo=", t.Canonical()); }
            BattleReplayOutcome replay = BattleReplayRunner.Replay(t, NewController(), PlainResolver);
            Assert.IsTrue(replay.Completed, replay.Error);
            Assert.AreEqual(HashOf(live), HashOf(replay.Result));
        }

        [Test]
        public void EnemyDeck_IsNeverAdjusted_InTheLiveMatch()
        {
            List<Card> playerBase = Deck(0), enemy = Deck(20);
            BattleController controller = NewController();
            controller.StartMatch(EvolutionStatBonus.ApplyToDeck(playerBase, id => 3), enemy, Economy(), Economy());
            controller.DealFormationHand(controller.PlayerState);
            controller.DealFormationHand(controller.EnemyState);
            foreach (Card c in controller.EnemyState.Hand)
            {
                Card b = Base(c.Id);
                Assert.AreEqual(b.Attack, c.Attack); Assert.AreEqual(b.Health, c.Health);
            }
        }

        [Test]
        public void TheTranscript_NowCarriesEvolution_SoItHashesDifferentlyFromThePlainOne()
        {
            // The CR-104 gap test, inverted: the steps are part of the canonical text, hence of ReplayTranscriptHash.
            var (t, _) = RunRecorded(Deck(0), Deck(20), 3, 5);
            StringAssert.Contains("pevo=", t.Canonical());
            string withSteps = t.Hash();
            t.PlayerEvolutionSteps.Clear();
            Assert.AreNotEqual(withSteps, t.Hash(), "Dropping the steps must change the hash: they are attested input.");
        }

        [Test]
        public void ReplayRejects_StepsThatDoNotMatchTheDeck_OrAreOutOfRange()
        {
            var (t, _) = RunRecorded(Deck(0), Deck(20), 3, 5);
            t.PlayerEvolutionSteps.Add(3);                                                   // one too many
            Assert.IsFalse(BattleReplayRunner.Replay(t, NewController(), PlainResolver).Completed);
            t.PlayerEvolutionSteps.RemoveAt(t.PlayerEvolutionSteps.Count - 1);
            t.PlayerEvolutionSteps[0] = 4;                                                   // beyond the last step
            Assert.IsFalse(BattleReplayRunner.Replay(t, NewController(), PlainResolver).Completed);
            t.PlayerEvolutionSteps[0] = -1;
            Assert.IsFalse(BattleReplayRunner.Replay(t, NewController(), PlainResolver).Completed);
        }

        [Test]
        public void Serializer_RoundTripsTheSteps_AndAPlainBlobIsUnchanged()
        {
            var (t, _) = RunRecorded(Deck(0), Deck(20), 3, 5);
            string blob = BattleReplayTranscriptSerializer.ToJson(t);
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(back);
            CollectionAssert.AreEqual(t.PlayerEvolutionSteps, back.PlayerEvolutionSteps);
            Assert.AreEqual(t.Hash(), back.Hash());

            t.PlayerEvolutionSteps.Clear();                                                  // no evolution: exactly the pre-CR-106 14-field blob
            string plain = BattleReplayTranscriptSerializer.ToJson(t);
            Assert.AreEqual(14, plain.Count(ch => ch == '\u0001'), "the legacy layout: 13 field separators plus the one inside the last field");
            BattleReplayTranscript plainBack = BattleReplayTranscriptSerializer.FromJson(plain);
            Assert.IsNotNull(plainBack);
            Assert.IsEmpty(plainBack.PlayerEvolutionSteps);
            Assert.AreEqual(t.Hash(), plainBack.Hash());
        }

        [Test]
        public void Serializer_FailsClosed_OnAStepsFieldThatDoesNotMatchTheDeck()
        {
            var (t, _) = RunRecorded(Deck(0), Deck(20), 3, 5);
            string blob = BattleReplayTranscriptSerializer.ToJson(t) + "\u00023";            // one extra step appended to the last field
            Assert.IsNull(BattleReplayTranscriptSerializer.FromJson(blob));
        }

        [Test]
        public void TheRuleset_IsAtLeastRevisionTwo_WhereEvolutionEntered()
        {
            Assert.GreaterOrEqual(BattleAttestationRuleset.Revision, 2, "r2 added the Evolution step 3 bonus; later revisions keep it (CR-527: r3 lists EvolutionStatBonus.cs)");
            Assert.IsTrue(BattleAttestationRuleset.Current.EndsWith("/r" + BattleAttestationRuleset.Revision));
        }
    }
}
