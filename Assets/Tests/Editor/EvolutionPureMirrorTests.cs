using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-106: written, NOT run. The pure (Cloud Code) mirror must carry the Evolution steps exactly like the engine transcript: same canonical text, same hash, same wire blob, in both directions.
    /// </summary>
    public class EvolutionPureMirrorTests
    {
        private static BattleReplayTranscript Engine(bool evolved)
        {
            var t = new BattleReplayTranscript { RngSeed = 5, PlayerResourceCap = 20, PlayerTurn1Resource = 10, PlayerStartingAvatarHealth = 30, EnemyResourceCap = 20, EnemyTurn1Resource = 10, EnemyStartingAvatarHealth = 30 };
            t.PlayerDeckIds.AddRange(new[] { "a", "b", "c" }); t.EnemyDeckIds.AddRange(new[] { "x", "y" });
            t.PlayerOpeningHandIds.Add("a"); t.EnemyOpeningHandIds.Add("x");
            t.Actions.Add(new BattleReplayAction(BattleReplayActionKind.AdvanceTick, 0, string.Empty, Lane.Front, 0));
            if (evolved) t.PlayerEvolutionSteps.AddRange(new[] { 3, 0, 2 });
            return t;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EngineAndPure_AgreeOnCanonicalHashAndBlob(bool evolved)
        {
            BattleReplayTranscript e = Engine(evolved);
            string blob = BattleReplayTranscriptSerializer.ToJson(e);
            PureReplayTranscript p = PureReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(p);
            Assert.AreEqual(e.Canonical(), p.Canonical());
            Assert.AreEqual(e.Hash(), p.Hash());
            Assert.AreEqual(blob, PureReplayTranscriptSerializer.ToJson(p), "The pure serializer must write the same bytes as the engine one.");
            Assert.AreEqual(evolved, p.HasEvolution);
            if (evolved) CollectionAssert.AreEqual(new[] { 3, 0, 2 }, p.PlayerEvolutionSteps);
        }

        [Test]
        public void AllZeroSteps_AreNeverEmitted_SoExistingHashesStay()
        {
            BattleReplayTranscript e = Engine(false);
            string before = e.Hash();
            e.PlayerEvolutionSteps.AddRange(new[] { 0, 0, 0 });
            Assert.AreEqual(before, e.Hash());
            StringAssert.DoesNotContain("pevo=", e.Canonical());
        }
    }
}
