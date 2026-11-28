using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (r6 step 4c): the transcript field TrickleStageId (canonical line "trickle=", wire optional field "T:"). Written, NOT run.</summary>
    public class TrickleTranscriptTests
    {
        private static BattleReplayTranscript Runtime(string stage)
        {
            var t = new BattleReplayTranscript { RngSeed = 7, PlayerResourceCap = 20, PlayerTurn1Resource = 10, PlayerStartingAvatarHealth = 300, EnemyResourceCap = 20, EnemyTurn1Resource = 10, EnemyStartingAvatarHealth = 400, TrickleStageId = stage };
            t.PlayerDeckIds.Add("warrior"); t.EnemyDeckIds.Add("ogre"); t.PlayerOpeningHandIds.Add("warrior"); t.EnemyOpeningHandIds.Add("ogre");
            return t;
        }

        private static PureReplayTranscript Pure(string stage)
        {
            var t = new PureReplayTranscript { RngSeed = 7, PlayerResourceCap = 20, PlayerTurn1Resource = 10, PlayerStartingAvatarHealth = 300, EnemyResourceCap = 20, EnemyTurn1Resource = 10, EnemyStartingAvatarHealth = 400, TrickleStageId = stage };
            t.PlayerDeckIds.Add("warrior"); t.EnemyDeckIds.Add("ogre"); t.PlayerOpeningHandIds.Add("warrior"); t.EnemyOpeningHandIds.Add("ogre");
            return t;
        }

        [Test]
        public void Transcript_WithoutASchedule_IsByteIdenticalToToday()
        {
            BattleReplayTranscript none = Runtime(string.Empty), baseline = Runtime(null);
            StringAssert.DoesNotContain("trickle=", none.Canonical());
            Assert.AreEqual(baseline.Canonical(), none.Canonical()); Assert.AreEqual(baseline.Hash(), none.Hash());
            StringAssert.DoesNotContain("T:", BattleReplayTranscriptSerializer.ToJson(none));
            Assert.AreEqual(BattleReplayTranscriptSerializer.ToJson(baseline), BattleReplayTranscriptSerializer.ToJson(none));
        }

        [Test]
        public void Transcript_WithASchedule_CarriesTheStage_AndChangesTheHash()
        {
            BattleReplayTranscript with = Runtime("1-5");
            StringAssert.Contains("trickle=1-5", with.Canonical());
            Assert.AreNotEqual(Runtime(string.Empty).Hash(), with.Hash(), "the schedule is part of the record");
            Assert.AreNotEqual(Runtime("1-5").Hash(), Runtime("1-6").Hash());
        }

        [Test]
        public void Transcript_WithASchedule_RoundTripsRuntimeAndPure_AndTheHashMatches()
        {
            BattleReplayTranscript t = Runtime("2-10");
            string blob = BattleReplayTranscriptSerializer.ToJson(t);
            StringAssert.Contains("T:2-10", blob);
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(back); Assert.AreEqual("2-10", back.TrickleStageId); Assert.AreEqual(t.Hash(), back.Hash());
            PureReplayTranscript pureBack = PureReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(pureBack); Assert.AreEqual("2-10", pureBack.TrickleStageId); Assert.AreEqual(t.Hash(), pureBack.Hash(), "the CloudCode mirror hashes the same bytes");
            Assert.AreEqual(blob, PureReplayTranscriptSerializer.ToJson(pureBack), "and writes the same blob");
            Assert.AreEqual(t.Hash(), Pure("2-10").Hash());
        }

        [Test]
        public void Transcript_WithEveryOptionalField_StillRoundTrips()
        {
            BattleReplayTranscript t = Runtime("3-30"); t.PlayerEvolutionSteps.Add(3); t.PlayerCardLevels.Add(4); t.PlayerSkillLevels.Add(2); t.EnemySkillLevel = 3;
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(BattleReplayTranscriptSerializer.ToJson(t));
            Assert.IsNotNull(back, "seven trailing fields (evolution, L, K, E, T) are accepted"); Assert.AreEqual("3-30", back.TrickleStageId); Assert.AreEqual(t.Hash(), back.Hash());
        }

        [Test]
        public void TrickleStageId_IsTheLastOptionalField_AfterTheSkillFields()
        {
            BattleReplayTranscript t = Runtime("1-1"); t.PlayerCardLevels.Add(1); t.PlayerSkillLevels.Add(1); t.EnemySkillLevel = 1;
            string blob = BattleReplayTranscriptSerializer.ToJson(t);
            Assert.Greater(blob.IndexOf("T:1-1", System.StringComparison.Ordinal), blob.IndexOf("E:1", System.StringComparison.Ordinal));
        }
    }
}
