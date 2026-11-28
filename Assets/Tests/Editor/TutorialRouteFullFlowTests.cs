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
    /// CR-1988 (P2128, board row B13): drives the guided tutorial step machine through EVERY step on each route stage (1-1, 1-2, 1-3; flag tutorial_encounters_v2) with the same production handlers the UI calls (HandCardPressedForTests, LanePressedForTests, StartBattleForTests, SpellTappedForTests,
    /// SpellTargetLanePressedForTests, TutorialContinueForTests): placement, Start Battle, first combat result, the spell lesson, the reinforcement lesson (1-3, the only stage with a reserve) and Finish, until the match is Resolved. A step that cannot be reached fails with the step and the stage in its message. Written, NOT run.
    /// </summary>
    public class TutorialRouteFullFlowTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadTutorialFlow_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(null); PlayerBattleState.ClearShuffleSeedForTests();
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GameBootstrap Boot(string stage)
        {
            var go = new GameObject("TutorialFlowBoot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            b.StartApprovedTutorialBattle(false, stage);
            return b;
        }

        private static Card InHand(GameBootstrap b, string id) => b.Battle.PlayerState.Hand.First(c => c.Id == id);
        private static void Expect(GameBootstrap b, string stage, TutorialStep step) => Assert.AreEqual(step, b.TutorialStepForTests, "route stage " + stage + ": the step " + step + " must be reached");

        /// <summary>P2345: the authored squad is already standing (the formation is taught in the Deck builder, not asked for in the battle): BeginBattle at once, then Combat and FirstCombatResult.</summary>
        private static void PlaceAndStart(GameBootstrap b, string stage)
        {
            Expect(b, stage, TutorialStep.BeginBattle);
            Assert.AreEqual(b.TutorialCardForTests("warrior"), b.Battle.PlayerState.Lanes[Lane.Front].Cards.Single().Definition.Id, "route stage " + stage + ": the first authored card stands in Front");
            Assert.AreEqual(b.TutorialCardForTests("novice_knight"), b.Battle.PlayerState.Lanes[Lane.Middle].Cards.Single().Definition.Id, "route stage " + stage + ": the second in Middle");
            Assert.AreEqual(b.TutorialCardForTests("goblin_caster"), b.Battle.PlayerState.Lanes[Lane.Back].Cards.Single().Definition.Id, "route stage " + stage + ": the third in Back");
            b.StartBattleForTests();
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase, "route stage " + stage + ": the match must still be in Combat after the first clash (FirstCombatResult needs it)");
            Expect(b, stage, TutorialStep.FirstCombatResult);
        }

        private static void SpellLesson(GameBootstrap b, string stage)
        {
            b.TutorialContinueForTests(); Expect(b, stage, TutorialStep.SpellLesson);
            Assert.AreEqual(0, b.Battle.Energy, "route stage " + stage + ": no Energy in the tutorial (P2433)"); Assert.IsTrue(b.Battle.Spellbook[0].IsOffCooldown, "route stage " + stage + ": Firestorm is READY for the spell lesson");
            b.SpellTappedForTests(0); b.SpellTargetLanePressedForTests(Lane.Middle);
        }

        private static bool FinishToTheEnd(GameBootstrap b, string stage, out bool won)
        {
            bool w = false; b.Battle.OnMatchEnded += x => w = x;
            int guard = 0;
            while (b.Battle.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks + 2) b.TutorialContinueForTests();
            won = w; return b.Battle.Phase == BattlePhase.Resolved;
        }

        // ----- one test per route stage: every step to the end -----

        [Test]
        public void Route1_1_ReachesTheEndOfTheTutorial_EveryStepTriggers()
        {
            GameBootstrap b = Boot("1-1"); PlaceAndStart(b, "1-1"); SpellLesson(b, "1-1");
            Expect(b, "1-1", TutorialStep.Finish);      // no reserve on 1-1: no reinforcement lesson
            Assert.IsTrue(FinishToTheEnd(b, "1-1", out bool won), "1-1: Finish resolves the match inside the tick cap"); Assert.IsTrue(won, "1-1: the guided formation wins");
        }

        [Test]
        public void Route1_2_ReachesTheEndOfTheTutorial_EveryStepTriggers()
        {
            GameBootstrap b = Boot("1-2"); PlaceAndStart(b, "1-2"); SpellLesson(b, "1-2");
            Expect(b, "1-2", TutorialStep.Finish);
            Assert.IsTrue(FinishToTheEnd(b, "1-2", out bool won), "1-2: Finish resolves the match inside the tick cap"); Assert.IsTrue(won, "1-2: the guided formation wins");
        }

        [Test]
        public void Route1_3_ReachesTheEndOfTheTutorial_IncludingTheReinforcementLesson_WithTheReserveDeployed()
        {
            GameBootstrap b = Boot("1-3"); PlaceAndStart(b, "1-3"); SpellLesson(b, "1-3");
            Expect(b, "1-3", TutorialStep.ReinforceLesson);
            Assert.IsFalse(b.Battle.IsReinforcementWindowOpen, "before the window");
            b.TutorialContinueForTests();      // Continue advances to the window
            Assert.IsTrue(b.Battle.IsReinforcementWindowOpen, "1-3: the reinforcement window (clash 4) is reached"); Expect(b, "1-3", TutorialStep.ReinforceLesson);
            b.HandCardPressedForTests(InHand(b, "novice_knight"));      // only the reserve is allowed
            Assert.AreEqual("novice_knight", b.SelectedCardIdForTests, "one tap selects the reserve (Combat would otherwise open the detail overlay first, and the lane tap would deploy nothing)");
            Lane lane = new[] { Lane.Front, Lane.Middle, Lane.Back }.First(l => b.Battle.PlayerState.Lanes[l].HasRoomFor(InHand(b, "novice_knight")));
            b.LanePressedForTests(lane);
            Expect(b, "1-3", TutorialStep.ReinforceLesson);      // CR-1988 (P2273): one card, one lane: the lesson now waits for DONE
            Assert.IsTrue(b.ReinforcementDoneVisibleForTests, "DONE is shown after the reserve is placed");
            b.ReinforcementDonePressedForTests();
            Expect(b, "1-3", TutorialStep.Finish);
            Assert.IsFalse(b.ReinforcementDoneVisibleForTests, "DONE goes when the lesson ends");
            Assert.IsTrue(b.Battle.PlayerState.Lanes[lane].Cards.Any(u => u.Definition.Id == "novice_knight"), "the reserve is on the board");
            Assert.IsTrue(FinishToTheEnd(b, "1-3", out bool won), "1-3: Finish resolves the match"); Assert.IsTrue(won, "1-3: the guided formation with its reserve wins");
        }

        [Test]
        public void Route1_3_TheReinforcementLesson_CanBeDeclinedWithContinue_AtTheWindow_NeverBlocksForever()
        {
            GameBootstrap b = Boot("1-3"); PlaceAndStart(b, "1-3"); SpellLesson(b, "1-3"); Expect(b, "1-3", TutorialStep.ReinforceLesson);
            b.TutorialContinueForTests(); Assert.IsTrue(b.Battle.IsReinforcementWindowOpen);
            b.TutorialContinueForTests(); Expect(b, "1-3", TutorialStep.Finish);
            Assert.IsTrue(FinishToTheEnd(b, "1-3", out _));
        }

        [Test]
        public void Route1_3_TheReinforcementLesson_OnlyTheReserveIsTappable()
        {
            GameBootstrap b = Boot("1-3"); PlaceAndStart(b, "1-3"); SpellLesson(b, "1-3"); b.TutorialContinueForTests();
            Assert.AreEqual("novice_knight", b.TutorialOnboardingAllowedHandCardId, "only the reserve is allowed at the window");
            int before = b.Battle.PlayerState.Lanes.Values.Sum(l => l.Cards.Count);
            b.LanePressedForTests(Lane.Front); Assert.AreEqual(before, b.Battle.PlayerState.Lanes.Values.Sum(l => l.Cards.Count), "a lane tap without the reserve selected deploys nothing");
            Expect(b, "1-3", TutorialStep.ReinforceLesson);
        }

        [Test]
        public void Route1_1_And_1_2_HaveNoReinforcementLesson_BecauseTheyHaveNoReserve()
        {
            foreach (string stage in new[] { "1-1", "1-2" })
            {
                GameBootstrap b = Boot(stage); PlaceAndStart(b, stage); SpellLesson(b, stage);
                Assert.AreNotEqual(TutorialStep.ReinforceLesson, b.TutorialStepForTests, stage + ": no reserve, no reinforcement lesson");
                Assert.AreEqual(0, b.Battle.PlayerState.Hand.Count, stage);
            }
        }

        // ----- exits: no step blocks forever -----

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void EveryStep_HasAnExit_SkipEndsTheTutorialAndReturnsToTheCity(string stage)
        {
            // Skip at: BeginBattle (the first step on the route), FirstCombatResult, SpellLesson, ReinforceLesson (1-3) and Finish: the step is cleared and the return-to-city handoff fires
            var stops = new List<System.Action<GameBootstrap>>
            {
                b => { },      // BeginBattle: the squad is pre-placed (P2345)
                b => { b.StartBattleForTests(); },      // FirstCombatResult
                b => { PlaceAndStartQuiet(b); b.TutorialContinueForTests(); },
                b => { PlaceAndStartQuiet(b); b.TutorialContinueForTests(); b.SpellTappedForTests(0); b.SpellTargetLanePressedForTests(Lane.Middle); },
            };
            foreach (var advance in stops)
            {
                GameBootstrap b = Boot(stage); int returns = 0; b.OnReturnToCityRequested += () => returns++;
                advance(b);
                Assert.IsNotNull(b.TutorialStepForTests, stage + ": a step is active before Skip");
                b.SkipTutorialForTests();
                Assert.IsNull(b.TutorialStepForTests, stage + ": Skip clears the step"); Assert.AreEqual(1, returns, stage + ": Skip hands over to the city");
            }
        }

        private static void PlaceAndStartQuiet(GameBootstrap b)
        {
            b.StartBattleForTests();      // P2345: the authored squad is already standing: no placement steps on the route
        }

        [Test]
        public void AMatchThatEndsDuringTheLesson_IsNotAStuckStep_ContinueStillWorks_AndTheResultOverlayOwnsTheExit()
        {
            GameBootstrap b = Boot("1-3"); PlaceAndStart(b, "1-3"); SpellLesson(b, "1-3"); Expect(b, "1-3", TutorialStep.ReinforceLesson);
            b.Battle.EnemyState.AvatarHealth = 0; b.TutorialContinueForTests();      // the next clash resolves the match
            Assert.AreEqual(BattlePhase.Resolved, b.Battle.Phase, "the match ended during the lesson");
            Assert.DoesNotThrow(() => b.TutorialContinueForTests(), "Continue after the end is harmless: the lesson hands over to Finish and the result overlay offers the exit");
        }
    }
}
