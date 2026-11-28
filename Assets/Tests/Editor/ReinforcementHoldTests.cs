using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2273, BS P2261): the reinforcement window hold is a PRESENTATION state machine (DONE or a 10 real second safety timeout, windows after clash 4 and 8, the speed restored) and never touches the match: a run with the hold interleaved has the same transcript as a run without it.
    /// </summary>
    public sealed class ReinforcementHoldTests
    {
        [Test]
        public void Done_BeforeTheTimeout_ReleasesTheHold()
        {
            var doneHold = new ReinforcementHold();
            Assert.IsTrue(doneHold.Open(4, 1, false)); Assert.IsTrue(doneHold.IsHolding);
            Assert.AreEqual(ReinforcementHold.Outcome.Held, doneHold.Advance(3f));
            Assert.IsTrue(doneHold.Done()); Assert.IsFalse(doneHold.IsHolding); Assert.AreEqual(ReinforcementHold.Outcome.ReleasedByDone, doneHold.Last);
            Assert.AreEqual(ReinforcementHold.Outcome.None, doneHold.Advance(1f), "a released hold ignores time");
            Assert.IsFalse(doneHold.Done(), "DONE with nothing held does nothing");
        }

        [Test]
        public void TheSafetyTimeout_IsTenRealSeconds_AndReleasesAtExactlyThatTime()
        {
            Assert.AreEqual(10f, ReinforcementHold.SafetyTimeoutSeconds);
            var timeoutHold = new ReinforcementHold(); timeoutHold.Open(8, 1, false);
            Assert.AreEqual(ReinforcementHold.Outcome.Held, timeoutHold.Advance(9.99f)); Assert.IsTrue(timeoutHold.IsHolding);
            Assert.AreEqual(ReinforcementHold.Outcome.ReleasedByTimeout, timeoutHold.Advance(0.02f)); Assert.IsFalse(timeoutHold.IsHolding);
            Assert.AreEqual(ReinforcementHold.Outcome.ReleasedByTimeout, timeoutHold.Last);
        }

        [Test]
        public void ANothingToConfirmWindow_ReleasesAtOnce_AndKeepsTheSpeed()
        {
            var immediateHold = new ReinforcementHold();
            Assert.IsFalse(immediateHold.Open(4, 2, true), "auto-battle, an empty hand or the AI side: no wait");
            Assert.IsFalse(immediateHold.IsHolding); Assert.AreEqual(ReinforcementHold.Outcome.ReleasedImmediately, immediateHold.Last); Assert.AreEqual(2, immediateHold.SpeedToRestore);
        }

        [Test]
        public void NoHoldBeginsOutsideTheWindowsAfterClash4And8()
        {
            for (int clash = 0; clash <= 12; clash++)
            {
                var windowProbe = new ReinforcementHold();
                bool began = windowProbe.Open(clash, 1, false);
                Assert.AreEqual(clash == 4 || clash == 8, began, "clash " + clash);
                if (!began) Assert.AreEqual(ReinforcementHold.Outcome.None, windowProbe.Last, "clash " + clash);
            }
        }

        [Test]
        public void TheHoldIsTheSameAtOneTimesAndTwoTimes_BecauseItRunsOnRealTime()
        {
            var normalSpeedHold = new ReinforcementHold(); var doubleSpeedHold = new ReinforcementHold();
            normalSpeedHold.Open(4, 1, false); doubleSpeedHold.Open(4, 2, false);
            float[] realSteps = { 1.5f, 2.5f, 3f, 2.9f, 0.2f };
            foreach (float step in realSteps) Assert.AreEqual(normalSpeedHold.Advance(step), doubleSpeedHold.Advance(step), "the same real seconds give the same result at either speed");
            Assert.AreEqual(normalSpeedHold.ElapsedSeconds, doubleSpeedHold.ElapsedSeconds, 1e-4f); Assert.AreEqual(normalSpeedHold.Last, doubleSpeedHold.Last);
        }

        [Test]
        public void ThePreviousSpeed_IsHandedBackAfterDone_AndAfterTheTimeout()
        {
            var doneSpeedHold = new ReinforcementHold(); doneSpeedHold.Open(8, 2, false); doneSpeedHold.Done();
            Assert.AreEqual(2, doneSpeedHold.SpeedToRestore);
            var timeoutSpeedHold = new ReinforcementHold(); timeoutSpeedHold.Open(4, 2, false); timeoutSpeedHold.Advance(10f);
            Assert.AreEqual(2, timeoutSpeedHold.SpeedToRestore); Assert.AreEqual(ReinforcementHold.Outcome.ReleasedByTimeout, timeoutSpeedHold.Last);
        }

        [Test]
        public void TheDoneRect_IsBehindOneAccessor_TheAd66RectOnWindows_FrsDoneCellOnThePhone()
        {
            BattleArenaV3Layout.SetPhone(null);
            Assert.AreEqual(new Rect(1746f, 921f, 126f, 126f), BattleArenaV3Layout.DoneR, "AD-66: x 1746..1872, y 921..1047");
            BattleTouchLayout.Layout phoneOpen = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, true);
            BattleArenaV3Layout.SetPhone(phoneOpen);
            try { Assert.AreEqual(phoneOpen.DoneCell, BattleArenaV3Layout.DoneR); Assert.Greater(phoneOpen.DoneCell.width, 0f, "the open state has a DONE cell"); }
            finally { BattleArenaV3Layout.SetPhone(null); }
        }

        // ---- the match is never touched ----

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp] public void SetUp() { var dbGo = new GameObject("HoldTestCardDatabase"); _spawned.Add(dbGo); _db = dbGo.AddComponent<CardDatabase>(); _db.Initialize(); _db = CardDatabase.Instance; }
        [TearDown] public void TearDown() { PlayerBattleState.ClearShuffleSeedForTests(); foreach (GameObject spawnedGo in _spawned) if (spawnedGo != null) Object.DestroyImmediate(spawnedGo); _spawned.Clear(); }

        private static BattleController.MatchEconomy Economy() => new BattleController.MatchEconomy(20, 10, 30);

        /// <summary>One whole recorded match; with <paramref name="withHold"/> the hold state machine is driven (opened, advanced, released) before every tick in a window. Returns the canonical transcript, the result hash and the number of holds that began.</summary>
        private (string canonical, string resultHash, int holdsBegun) RunRecorded(bool withHold)
        {
            PlayerBattleState.SetShuffleSeedForTests(424242);
            var controllerGo = new GameObject("HoldTestController"); _spawned.Add(controllerGo);
            BattleController controller = controllerGo.AddComponent<BattleController>();
            MatchResult? matchResult = null; controller.OnMatchCompleted += r => matchResult = r;
            List<Card> playerDeck = _db.AllCards.Skip(0).Take(12).ToList(), enemyDeck = _db.AllCards.Skip(20).Take(12).ToList();
            var recorder = new BattleTranscriptRecorder(controller, playerDeck, enemyDeck, Economy(), Economy(), 424242, 1, null, false, Enumerable.Repeat(0, playerDeck.Count).ToList());
            recorder.DealOpeningHands();
            foreach (Card handCard in controller.PlayerState.Hand.ToList())
                foreach (Lane laneChoice in new[] { Lane.Front, Lane.Middle, Lane.Back }) if (recorder.PlayerPlayCard(handCard, laneChoice)) break;
            foreach (Card enemyCard in controller.EnemyState.Hand.ToList())
                foreach (Lane enemyLane in new[] { Lane.Front, Lane.Middle, Lane.Back }) if (recorder.EnemyPlayCard(enemyCard, enemyLane)) break;
            Assert.IsTrue(recorder.ConfirmFormation(), "Setup: something is deployed to start combat");
            var hold = new ReinforcementHold(); int begun = 0, guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
            {
                if (withHold && controller.IsReinforcementWindowOpen && hold.Open(controller.TickCount, 2, false)) { begun++; hold.Advance(4f); hold.Done(); }
                for (int spellIndex = 0; spellIndex < controller.Spellbook.Count; spellIndex++) if (recorder.CastSpell(spellIndex, Lane.Front)) break;
                recorder.Tick();
            }
            Assert.IsTrue(matchResult.HasValue, "Setup: the match resolves");
            return (recorder.Transcript.Canonical(), BattleAttestationHasher.MatchResultHash(matchResult.Value), begun);
        }

        [Test]
        public void ARunWithTheHold_HasTheSameTranscriptAndResultAsARunWithoutIt()
        {
            var plainRun = RunRecorded(false);
            var holdRun = RunRecorded(true);
            Assert.GreaterOrEqual(holdRun.holdsBegun, 1, "the hold really began at a window in the hold run");
            Assert.AreEqual(0, plainRun.holdsBegun);
            Assert.AreEqual(plainRun.canonical, holdRun.canonical, "the transcript is identical: the hold is presentation only");
            Assert.AreEqual(plainRun.resultHash, holdRun.resultHash, "and so is the result");
        }
    }
}
