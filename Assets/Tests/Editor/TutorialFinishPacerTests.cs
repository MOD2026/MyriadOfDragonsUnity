using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2224): the tutorial finish plays its remaining clashes at the normal pace. The schedule is <see cref="TutorialFinishPacer"/> (plain logic); these tests cover it with a fake match (1, 2) and with the real tutorial encounter on its shipped seed (3).
    /// The play-mode coroutine (GameBootstrap.TutorialFinishLoop) only feeds the pacer time and cannot run in EditMode; the EditMode Continue path stays synchronous, which is why the route tests are unaffected.
    /// </summary>
    public class TutorialFinishPacerTests
    {
        private const float Interval = 2.2f;

        private sealed class FakeMatch
        {
            public int Left = 5, Presented, Skipped;
            public bool InCombat => Left > 0;
            public void Advance(bool presented) { Left--; if (presented) Presented++; else Skipped++; }
        }

        private static TutorialFinishPacer PacerFor(FakeMatch m, int cap = 12) => new TutorialFinishPacer(() => m.InCombat, m.Advance, Interval, cap);

        [Test]
        public void TheFinish_IsNotComplete_BeforeTheLastScheduledClash_AndTheResultTransition()
        {
            var m = new FakeMatch(); TutorialFinishPacer p = PacerFor(m);
            Assert.AreEqual(0, p.Advance(Interval - 0.1f), "no clash is due before the first interval");
            Assert.IsFalse(p.IsComplete);
            for (int i = 0; i < 4; i++) { p.Advance(Interval); Assert.IsFalse(p.IsComplete, "clash " + (i + 1) + " of 5: not complete"); Assert.IsFalse(p.MatchOver, "not over before the last scheduled clash"); }
            p.Advance(Interval);
            Assert.AreEqual(5, p.ClashesPlayed); Assert.IsTrue(p.MatchOver, "the last scheduled clash was advanced");
            Assert.IsFalse(p.IsComplete, "the match is over but the result transition has not happened: not complete");
            p.MarkResultShown();
            Assert.IsTrue(p.IsComplete);
        }

        [Test]
        public void MarkResultShown_IsIgnoredWhileAClashIsStillToPlay()
        {
            var m = new FakeMatch(); TutorialFinishPacer p = PacerFor(m);
            p.Advance(Interval); p.MarkResultShown();
            Assert.IsFalse(p.ResultShown); Assert.IsFalse(p.IsComplete);
        }

        [Test]
        public void OneClashPerInterval_AndALongFrameNeverSkipsAClashSilently()
        {
            var m = new FakeMatch(); TutorialFinishPacer p = PacerFor(m);
            Assert.AreEqual(1, p.Advance(Interval)); Assert.AreEqual(1, p.ClashesPlayed);
            Assert.AreEqual(2, p.Advance(Interval * 2f)); Assert.AreEqual(3, m.Presented, "two due clashes in one long frame are both presented, in order");
        }

        [Test]
        public void TheClashCapStopsTheFinish_EvenIfTheMatchNeverEnds()
        {
            var m = new FakeMatch { Left = int.MaxValue }; TutorialFinishPacer p = PacerFor(m, 12);
            for (int i = 0; i < 40; i++) p.Advance(Interval);
            Assert.AreEqual(12, p.ClashesPlayed); Assert.IsTrue(p.MatchOver);
        }

        [Test]
        public void Skip_CompletesImmediately_PlayingTheSameRemainingClashes()
        {
            var paced = new FakeMatch(); TutorialFinishPacer a = PacerFor(paced);
            while (!a.MatchOver) a.Advance(Interval);
            var skipped = new FakeMatch(); TutorialFinishPacer b = PacerFor(skipped);
            b.Advance(Interval);      // one clash was played at pace, then SKIP
            int rest = b.Skip();
            Assert.IsTrue(b.MatchOver); Assert.IsTrue(b.Skipped); Assert.AreEqual(4, rest);
            Assert.AreEqual(a.ClashesPlayed, b.ClashesPlayed, "the same clashes, paced or skipped");
            Assert.AreEqual(0, b.Advance(Interval), "after a skip nothing is scheduled any more");
            b.MarkResultShown(); Assert.IsTrue(b.IsComplete, "a skip completes as soon as the result is marked");
        }

        // ---- the real tutorial encounter on its shipped seed ----

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadTutorialPacer_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(null); PlayerBattleState.ClearShuffleSeedForTests();
            Cleanup(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private void Cleanup() { foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private GameBootstrap BootAtFinish(string stage)
        {
            var go = new GameObject("TutorialPacerBoot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            b.StartApprovedTutorialBattle(false, stage);
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, stage + ": P2345: the authored squad is already placed, the player lands on Start Battle");
            b.StartBattleForTests();
            b.TutorialContinueForTests(); b.SpellTappedForTests(0); b.SpellTargetLanePressedForTests(Lane.Middle);
            Assert.AreEqual(TutorialStep.Finish, b.TutorialStepForTests, stage + ": the finish step is reached");
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase, stage + ": the match is still in Combat at the finish step");
            return b;
        }

        private struct Outcome { public bool Won; public int Ticks, PlayerHp, EnemyHp; public int Endings; public override string ToString() => "won=" + Won + " ticks=" + Ticks + " playerHp=" + PlayerHp + " enemyHp=" + EnemyHp + " endings=" + Endings; }

        private Outcome Play(string stage, int mode)      // 0 synchronous (the EditMode Continue path), 1 paced by the pacer, 2 paced then SKIP after the first paced clash
        {
            GameBootstrap b = BootAtFinish(stage); var o = new Outcome();
            b.Battle.OnMatchEnded += won => { o.Won = won; o.Endings++; };
            int startTick = b.Battle.TickCount;
            if (mode == 0) { int g = 0; while (b.Battle.Phase == BattlePhase.Combat && g++ < BattleController.MaxCombatTicks + 2) b.TutorialContinueForTests(); }
            else
            {
                var p = new TutorialFinishPacer(() => b.Battle.Phase == BattlePhase.Combat, presented => b.Battle.AdvanceCombatTick(), Interval, BattleController.MaxCombatTicks);
                int steps = 0;
                while (!p.MatchOver && steps++ < 1000) { p.Advance(0.25f); if (mode == 2 && p.ClashesPlayed == 1) p.Skip(); }
                Assert.IsFalse(p.IsComplete, "the match is over but the result transition has not been marked yet");
                p.MarkResultShown(); Assert.IsTrue(p.IsComplete);
            }
            o.Ticks = b.Battle.TickCount; o.PlayerHp = b.Battle.PlayerState.AvatarHealth; o.EnemyHp = b.Battle.EnemyState.AvatarHealth;
            Assert.AreEqual(BattlePhase.Resolved, b.Battle.Phase, stage + ": resolved");
            Assert.LessOrEqual(o.Ticks, BattleController.MaxCombatTicks, stage + ": inside the 12-clash cap");
            Debug.Log("[TUTORIAL-FINISH-TEST] stage=" + stage + " mode=" + mode + " startTick=" + startTick + " " + o);
            Cleanup(); PlayerBattleState.ClearShuffleSeedForTests();
            return o;
        }

        [TestCase("1-1")]
        [TestCase("1-2")]
        public void PacedAndSkippedFinish_GiveTheSameResultAsTheSynchronousFinish_OnTheTutorialSeed(string stage)
        {
            Outcome sync = Play(stage, 0), paced = Play(stage, 1), skipped = Play(stage, 2);
            Assert.AreEqual(sync.ToString(), paced.ToString(), stage + ": paced equals synchronous");
            Assert.AreEqual(sync.ToString(), skipped.ToString(), stage + ": skipped equals synchronous");
            Assert.AreEqual(1, sync.Endings, "the match ends exactly once (the tutorial result and rewards callbacks fire once)");
        }
    }
}
