using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Realm;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-71: the locked BS-71 Vein Relay rules (register rows 2026-10-18 and 2026-10-21): 12 rounds in 30 s, a 1.25 s cue then a 1.25 s answer window,
    /// pass 9/12, 1 Stamina, 3 claims per UTC day, 100 Gold + 30 Materials, 10 minute cooldown after a fail. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class VeinRelayRoundsTests
    {
        private GameObject _go;

        [TearDown] public void TearDown() { if (_go != null) UnityEngine.Object.DestroyImmediate(_go); }

        private static int Oracle(string seed, string ruleset, string session, int round)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(seed)))
            {
                int mod = 0;
                foreach (byte b in h.ComputeHash(Encoding.UTF8.GetBytes(ruleset + session + round))) mod = (mod * 256 + b) % 3;
                return mod;
            }
        }

        private static VeinRelayRun NewRun() => new VeinRelayRun("seed-a", "rv1", "sess-a");

        /// <summary>Taps every round in its answer window; <paramref name="wrongRounds"/> get a wrong lane, the rest the right one.</summary>
        private static void PlayAll(VeinRelayRun run, params int[] wrongRounds)
        {
            for (int r = 0; r < VeinRelayRules.Rounds; r++)
            {
                float t = r * VeinRelayRules.RoundSeconds + VeinRelayRules.CueSeconds + 0.3f;
                int lane = Array.IndexOf(wrongRounds, r) >= 0 ? VeinRelayRules.WrongLaneFor(run.Targets[r]) : run.Targets[r];
                run.Answer(lane, t);
            }
        }

        [Test]
        public void TheNumbers_AreTheLockedOnes()
        {
            Assert.AreEqual(12, VeinRelayRules.Rounds);
            Assert.AreEqual(1.25f, VeinRelayRules.CueSeconds);
            Assert.AreEqual(1.25f, VeinRelayRules.AnswerSeconds);
            Assert.AreEqual(30f, VeinRelayRules.TotalSeconds, 0.0001f, "12 rounds of 2.5 s are the 30 s");
            Assert.AreEqual(9, VeinRelayRules.PassMark);
            Assert.AreEqual(1, VeinRelayRules.StaminaCost);
            Assert.AreEqual(3, VeinRelayRules.MaxClaimsPerDay);
            Assert.AreEqual(600, VeinRelayRules.CooldownSeconds);
            Assert.AreEqual(100, VeinRelayRules.RewardGold);
            Assert.AreEqual(30, VeinRelayRules.RewardMaterials);
        }

        [Test]
        public void EachLane_HasItsOwnShape_AndALabel()
        {
            CollectionAssert.AreEqual(new[] { "diamond", "circle", "triangle" }, VeinRelayRules.ShapeNames);
            CollectionAssert.AreEqual(new[] { "FRONT", "MIDDLE", "BACK" }, Enumerable.Range(0, 3).Select(VeinRelayRules.LabelOf).ToArray());
            for (int i = 0; i < 3; i++) Assert.IsNotNull(VeinRelayShapes.Of(i), "shape " + i);
            Assert.AreNotSame(VeinRelayShapes.Of(0), VeinRelayShapes.Of(1));
        }

        [Test]
        public void TheCues_AreTheServersOwnSequence()
        {
            foreach (var (seed, rv, sess) in new[] { ("seedAlpha", "rv1", "sessA"), ("seedBeta-2026", "rv2026.1", "sess-7"), ("", "rv1", "empty") })
            {
                int[] t = VeinRelayRules.Targets(seed, rv, sess);
                Assert.AreEqual(12, t.Length);
                for (int i = 0; i < 12; i++) Assert.AreEqual(Oracle(seed, rv, sess, i), t[i], seed + " round " + i);
            }
        }

        [Test]
        public void Locate_SplitsEachRoundIntoCueThenAnswer_AndEndsAtThirtySeconds()
        {
            VeinRelayRules.Locate(0f, out int r, out VeinRelayRules.Phase p, out float into);
            Assert.AreEqual((0, VeinRelayRules.Phase.Cue), (r, p));
            VeinRelayRules.Locate(1.24f, out r, out p, out into);
            Assert.AreEqual((0, VeinRelayRules.Phase.Cue), (r, p));
            VeinRelayRules.Locate(1.25f, out r, out p, out into);
            Assert.AreEqual((0, VeinRelayRules.Phase.Answer), (r, p));
            Assert.AreEqual(0f, into, 0.0001f);
            VeinRelayRules.Locate(2.5f, out r, out p, out into);
            Assert.AreEqual((1, VeinRelayRules.Phase.Cue), (r, p));
            VeinRelayRules.Locate(29.9f, out r, out p, out into);
            Assert.AreEqual((11, VeinRelayRules.Phase.Answer), (r, p));
            VeinRelayRules.Locate(30f, out r, out p, out into);
            Assert.AreEqual(VeinRelayRules.Phase.Done, p);
            Assert.AreEqual(12, r);
        }

        [Test]
        public void ATap_WhileTheCueShows_IsIgnored_AndOnlyTheAnswerWindowCounts()
        {
            VeinRelayRun run = NewRun();
            Assert.AreEqual(VeinRelayRun.AnswerResult.NotOpen, run.Answer(run.Targets[0], 0.5f));
            Assert.AreEqual(0, run.Correct);
            Assert.AreEqual(VeinRelayRun.AnswerResult.Correct, run.Answer(run.Targets[0], 1.5f));
            Assert.AreEqual(VeinRelayRun.AnswerResult.NotOpen, run.Answer(run.Targets[0], 1.8f), "only the first tap of a round counts");
            Assert.AreEqual(1, run.Correct);
            Assert.AreEqual(VeinRelayRun.AnswerResult.NotOpen, run.Answer(5, 40f), "after the 30 s nothing counts");
        }

        [Test]
        public void Combo_GrowsOnCorrect_ResetsOnWrongOrMiss_AndRemembersTheBest()
        {
            VeinRelayRun run = NewRun();
            float W(int r) => r * VeinRelayRules.RoundSeconds + VeinRelayRules.CueSeconds + 0.2f;
            run.Answer(run.Targets[0], W(0)); run.Answer(run.Targets[1], W(1)); run.Answer(run.Targets[2], W(2));
            Assert.AreEqual(3, run.Combo);
            Assert.AreEqual(VeinRelayRun.AnswerResult.Wrong, run.Answer(VeinRelayRules.WrongLaneFor(run.Targets[3]), W(3)));
            Assert.AreEqual(0, run.Combo);
            Assert.AreEqual(3, run.BestCombo);
            run.Answer(run.Targets[4], W(4));
            Assert.AreEqual(1, run.Combo);
            run.Flush(W(5) + 1.5f);      // round 5 was never answered
            Assert.AreEqual(0, run.Combo, "a round let run out is a miss");
        }

        [Test]
        public void ARoundNobodyAnswered_IsHandedOutAsAMiss_WithAWrongLane_InOrder()
        {
            VeinRelayRun run = NewRun();
            run.Answer(run.Targets[0], 1.5f);
            var entries = run.Flush(5.1f);      // rounds 0 and 1 are closed
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual(0, entries[0].Round); Assert.IsFalse(entries[0].Missed);
            Assert.AreEqual(1, entries[1].Round); Assert.IsTrue(entries[1].Missed);
            Assert.AreNotEqual(run.Targets[1], entries[1].Lane);
            Assert.AreEqual(0, run.Flush(5.1f).Count, "nothing is handed out twice");
            Assert.AreEqual(10, run.Flush(30f).Count, "the rest, to the end");
        }

        [Test]
        public void Nine_Of_Twelve_Passes_AndEightDoesNot()
        {
            VeinRelayRun nine = NewRun(); PlayAll(nine, 0, 1, 2);
            Assert.AreEqual(9, nine.Correct); Assert.IsTrue(nine.Passed);
            VeinRelayRun eight = NewRun(); PlayAll(eight, 0, 1, 2, 3);
            Assert.AreEqual(8, eight.Correct); Assert.IsFalse(eight.Passed);
            VeinRelayRun none = NewRun();
            Assert.AreEqual(12, none.Flush(30f).Count(e => e.Missed));
            Assert.IsFalse(none.Passed);
        }

        [Test]
        public void CanStart_ChecksCooldown_ThenTheDailyCap_ThenStamina()
        {
            Assert.AreEqual(VeinRelayRules.StartBlock.None, VeinRelayRules.CanStart(1000, 0, 0, 5));
            Assert.AreEqual(VeinRelayRules.StartBlock.Cooldown, VeinRelayRules.CanStart(1000, 2000, 3, 0), "the cooldown is named first");
            Assert.AreEqual(VeinRelayRules.StartBlock.DailyLimit, VeinRelayRules.CanStart(1000, 0, 3, 0));
            Assert.AreEqual(VeinRelayRules.StartBlock.NoStamina, VeinRelayRules.CanStart(1000, 0, 2, 0));
            Assert.AreEqual(VeinRelayRules.StartBlock.None, VeinRelayRules.CanStart(2000, 2000, 2, 1), "the cooldown ends exactly at its time");
            Assert.AreEqual(5000L + 600_000L, VeinRelayRules.CooldownUntil(5000));
        }

        [Test]
        public void TheBlockLines_AreNeverErrorWording()
        {
            foreach (VeinRelayRules.StartBlock b in new[] { VeinRelayRules.StartBlock.Cooldown, VeinRelayRules.StartBlock.DailyLimit, VeinRelayRules.StartBlock.NoStamina })
            {
                string line = VeinRelayLocal.BlockLine(b, 0, 125_000);
                Assert.IsNotEmpty(line);
                StringAssert.DoesNotContain("go through", line);
                StringAssert.DoesNotContain("unavailable", line.ToLowerInvariant());
            }
            StringAssert.Contains("2:05", VeinRelayLocal.BlockLine(VeinRelayRules.StartBlock.Cooldown, 0, 125_000));
        }

        [Test]
        public void TheGrant_PaysOnceAHundredGoldAndThirtyMaterials_AndCapsAtThreePerUtcDay()
        {
            var day = new DateTime(2026, 10, 21, 23, 0, 0, DateTimeKind.Utc);
            var g = new FakeGrantGateway { UtcNow = () => day };
            for (int i = 0; i < 3; i++)
            {
                GrantResult r = g.ClaimVeinRelayAsync("s" + i).Result;
                Assert.IsTrue(r.Ok, "claim " + i);
                StringAssert.Contains("\"gold\":100", r.Receipt.PayloadJson);
                StringAssert.Contains("\"materials\":30", r.Receipt.PayloadJson);
            }
            Assert.AreEqual(RealmCode.Conflict, g.ClaimVeinRelayAsync("s3").Result.Code, "the 4th claim of the day is refused");
            GrantResult again = g.ClaimVeinRelayAsync("s1").Result;
            Assert.IsTrue(again.Replayed, "the same run again is the same receipt");
            Assert.AreEqual(3, g.VeinClaimsOn(day));
            day = day.AddHours(2);      // past midnight UTC
            Assert.IsTrue(g.ClaimVeinRelayAsync("s4").Result.Ok, "a new UTC day opens three more");
        }

        [Test]
        public void AnOutage_GrantsNothing()
        {
            var g = new FakeGrantGateway { Fail = RealmCode.Offline };
            Assert.IsFalse(g.ClaimVeinRelayAsync("s").Result.Ok);
            Assert.AreEqual(0, g.Unacked.Count);
        }

        [Test]
        public void TheDriver_StepsAllTwelveRounds_RecordsThemInOrder_AndFinishesOnce()
        {
            _go = new GameObject("VeinDriver");
            var driver = _go.AddComponent<Cc10VeinRelayRoundDriver>();
            float now = 0f;
            driver.Clock = () => now;
            driver.Run = NewRun();
            driver.Session = new Cc10VeinRelaySession("sess-a", "seed-a", "rv1");
            int finished = 0;
            driver.OnFinished = r => finished++;
            driver.Begin();
            for (int r = 0; r < VeinRelayRules.Rounds; r++)
            {
                now = r * VeinRelayRules.RoundSeconds + 0.1f; driver.Tick(now);
                Assert.AreEqual(VeinRelayRun.AnswerResult.NotOpen, driver.Tap(driver.Run.Targets[r]), "no tap during the cue");
                now = r * VeinRelayRules.RoundSeconds + VeinRelayRules.CueSeconds + 0.4f; driver.Tick(now);
                Assert.AreEqual(VeinRelayRun.AnswerResult.Correct, driver.Tap(driver.Run.Targets[r]), "round " + r);
            }
            now = 30.01f; driver.Tick(now); driver.Tick(now + 1f);
            Assert.AreEqual(1, finished, "finishes once");
            Assert.IsTrue(driver.Finished);
            Assert.IsTrue(driver.Session.IsComplete);
            Assert.AreEqual(12, driver.Session.Actions.Count);
            for (int i = 0; i < 12; i++)
            {
                Assert.AreEqual(i, driver.Session.Actions[i].RoundIndex);
                Assert.AreEqual(VeinRelayRules.LaneNames[driver.Run.Targets[i]], driver.Session.Actions[i].SelectedLane);
            }
            Assert.IsTrue(driver.Run.Passed);
            Assert.AreEqual(12, driver.Run.BestCombo);
        }

        [Test]
        public void TheDriver_ARunWithNoTaps_FailsWithTwelveMisses()
        {
            _go = new GameObject("VeinDriver");
            var driver = _go.AddComponent<Cc10VeinRelayRoundDriver>();
            float now = 0f;
            driver.Clock = () => now;
            driver.Run = NewRun();
            driver.Session = new Cc10VeinRelaySession("sess-a", "seed-a", "rv1");
            VeinRelayRun done = null;
            driver.OnFinished = r => done = r;
            driver.Begin();
            for (now = 0f; now <= 30.5f; now += 0.25f) driver.Tick(now);
            Assert.IsNotNull(done);
            Assert.IsFalse(done.Passed);
            Assert.AreEqual(0, done.Correct);
            Assert.IsTrue(driver.Session.IsComplete, "all twelve are recorded so the server can replay them");
        }

        [Test]
        public void ReducedMotion_ChangesNoRule_OnlyTheTransitions()
        {
            bool saved = MyriadOfDragons.UI.MotionPolicy.ReduceMotion;
            try
            {
                foreach (bool reduce in new[] { false, true })
                {
                    MyriadOfDragons.UI.MotionPolicy.ReduceMotion = reduce;
                    VeinRelayRun run = NewRun(); PlayAll(run, 0, 1, 2);
                    Assert.AreEqual(9, run.Correct, "reduce=" + reduce);
                    VeinRelayRules.Locate(1.3f, out _, out VeinRelayRules.Phase p, out _);
                    Assert.AreEqual(VeinRelayRules.Phase.Answer, p, "the timing is the same");
                }
            }
            finally { MyriadOfDragons.UI.MotionPolicy.ReduceMotion = saved; }
        }
    }
}
