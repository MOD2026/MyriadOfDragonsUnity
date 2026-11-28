using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P1991 S9): skills V2 are pure functions of the transcript (card ids, card levels, skill levels, the clash order), so a recorded match replays to the same result; the fingerprint covers the V2 files. Written, NOT run.</summary>
    public class SkillsV2ReplayTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy Eco = new BattleController.MatchEconomy(60, 60, 400);
        [SetUp] public void SetUp() { ReleaseFlags.SetCardSkillsForTests(true); }
        [TearDown] public void TearDown() { ReleaseFlags.SetCardSkillsForTests(null); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private BattleController NewController() { var go = new GameObject("SkillsV2Replay") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); return go.AddComponent<BattleController>(); }

        private static Card Resolve(string id)
        {
            switch (id)
            {
                case "cyclops": return Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = 4, attack = 4, health = 4 });
                case "phoenix": return Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "warrior", rarity = 6, attack = 6, health = 6 });
                case "dragonqueen": return Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "strategist", rarity = 7, attack = 7, health = 7 });
                case "bunny": return Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "perfect", rarity = 2, attack = 2, health = 2 });
                default: return Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "warrior", rarity = 3, attack = 3, health = 3 });
            }
        }

        private (BattleReplayTranscript t, MatchResult result) Record()
        {
            BattleController c = NewController();
            string[] ids = { "warrior", "forest", "cyclops", "phoenix", "dragonqueen", "bunny", "warrior", "forest", "cyclops", "bunny" };
            List<Card> deck = ids.Select(Resolve).ToList(), enemy = Enumerable.Range(0, 10).Select(i => Resolve(i % 2 == 0 ? "warrior" : "forest")).ToList();
            var rec = new BattleTranscriptRecorder(c, deck, enemy, Eco, Eco, 91, playerCardLevels: deck.Select(_ => 100).ToList(), playerSkillLevels: deck.Select((_, i) => 1 + i % 5).ToList(), enemySkillLevel: 3);
            rec.DealOpeningHands();
            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back };
            for (int i = 0; i < 6; i++) rec.PlayerPlayCard(c.PlayerState.Hand[0], lanes[i % 3]);
            for (int i = 0; i < 4; i++) rec.EnemyPlayCard(c.EnemyState.Hand[0], lanes[i % 3]);
            MatchResult? done = null; c.OnMatchCompleted += r => done = r;
            Assert.IsTrue(rec.ConfirmFormation());
            for (int i = 0; i < 40 && c.Phase == BattlePhase.Combat; i++) rec.Tick();
            Assert.IsTrue(done.HasValue, "the match resolved");
            return (rec.Transcript, done.Value);
        }

        [Test]
        public void Replay_WithSkillsV2_ReproducesTheRecordedMatch()
        {
            var (t, original) = Record();
            Assert.IsTrue(t.HasSkillLevels);
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(BattleReplayTranscriptSerializer.ToJson(t));
            BattleReplayOutcome replayed = BattleReplayRunner.Replay(back, NewController(), Resolve);
            Assert.IsTrue(replayed.Completed, "the replay failed: " + replayed.Error);
            Assert.AreEqual(original.IsVictory, replayed.Result.IsVictory); Assert.AreEqual(original.TicksTaken, replayed.Result.TicksTaken);
            Assert.AreEqual(original.PlayerHealthRemaining, replayed.Result.PlayerHealthRemaining); Assert.AreEqual(original.EnemyHealthRemaining, replayed.Result.EnemyHealthRemaining);
        }

        [Test]
        public void Replay_IsDeterministic_TheSameTranscriptTwice()
        {
            var (t, _) = Record();
            BattleReplayOutcome a = BattleReplayRunner.Replay(t, NewController(), Resolve), b = BattleReplayRunner.Replay(t, NewController(), Resolve);
            Assert.IsTrue(a.Completed && b.Completed); Assert.AreEqual(a.Result.PlayerHealthRemaining, b.Result.PlayerHealthRemaining); Assert.AreEqual(a.Result.EnemyHealthRemaining, b.Result.EnemyHealthRemaining); Assert.AreEqual(a.Result.TicksTaken, b.Result.TicksTaken);
        }

        [Test]
        public void Replay_FlagMismatch_IsRefused()
        {
            var (t, _) = Record(); ReleaseFlags.SetCardSkillsForTests(false);
            BattleReplayOutcome refused = BattleReplayRunner.Replay(t, NewController(), Resolve);
            Assert.IsFalse(refused.Completed); StringAssert.Contains("card_skills", refused.Error);
        }

        [Test]
        public void Transcript_CarriesTheLevelsThatDriveTheBudget_AndThePureSerializerAgrees()
        {
            var (t, _) = Record(); string blob = BattleReplayTranscriptSerializer.ToJson(t);
            PureReplayTranscript pure = PureReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(pure); Assert.AreEqual(t.Canonical(), pure.Canonical(), "the CloudCode mirror sees the same levels and so the same budgets"); Assert.AreEqual(t.PlayerSkillLevels.Count, t.PlayerDeckIds.Count);
        }

        [Test]
        public void Ruleset_FingerprintCoversTheV2Files()
        {
            var names = BattleRulesetFingerprints.CombatCodePaths.Select(System.IO.Path.GetFileName).ToList();
            CollectionAssert.Contains(names, "CardSkillsV2.cs"); CollectionAssert.Contains(names, "SkillsV2Effects.cs"); CollectionAssert.Contains(names, "card_skills.json");
            Assert.GreaterOrEqual(BattleAttestationRuleset.Revision, 6, "skills V2 shipped with r6 and every later revision keeps them");
        }
    }
}
