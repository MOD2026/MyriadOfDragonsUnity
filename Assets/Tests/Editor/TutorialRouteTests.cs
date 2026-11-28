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
    /// <summary>CR-1988 (P2041): the tutorial route (1-1, 1-2, 1-3) built from Config/beta_stage_data.json behind the tutorial_encounters_v2 flag. Written, NOT run. Flag off = the original guided encounter (TutorialGuidedSequenceTests cover it).</summary>
    public class TutorialRouteTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTutorialRoute_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(null); PlayerBattleState.ClearShuffleSeedForTests();
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GameBootstrap Boot()
        {
            var go = new GameObject("TutorialRouteBoot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            return b;
        }

        // ----- pure route -----

        [Test] public void Route_RunsOneThenTwoThenThree_ThenEnds() { Assert.AreEqual("1-1", TutorialRoute.FirstStage); Assert.AreEqual("1-2", TutorialRoute.NextStage("1-1")); Assert.AreEqual("1-3", TutorialRoute.NextStage("1-2")); Assert.IsNull(TutorialRoute.NextStage("1-3")); }
        [Test] public void Route_AStageOffTheRoute_HasNoNext() { Assert.IsNull(TutorialRoute.NextStage("1-4")); Assert.IsNull(TutorialRoute.NextStage(null)); Assert.IsFalse(TutorialRoute.IsRouteStage("1-4")); Assert.IsTrue(TutorialRoute.IsRouteStage("1-2")); }
        [Test] public void Route_EveryStage_HasADataEncounter() { foreach (string s in TutorialRoute.Stages) Assert.IsNotNull(BetaStageData.Tutorial(s), s); }

        // ----- the flag -----

        [Test] public void TheFlag_DefaultsToFalse_InTheCodeDefaults() { ReleaseFlags.SetTutorialEncountersV2ForTests(null); Assert.IsFalse(ReleaseFlags.TutorialEncountersV2Enabled); }

        /// <summary>CC14 (2026-11-21): the closed-beta build ships the authored tutorial route ON: the shipped Config/release_flags.json parsed through ReleaseFlags.Parse (in EditMode Current is the code default, which stays false).</summary>
        [Test] public void TheFlag_IsOn_InTheShippedFile()
        {
            var shipped = ReleaseFlags.Parse(UnityEngine.Resources.Load<UnityEngine.TextAsset>(ReleaseFlags.ConfigResource).text);
            Assert.IsTrue(shipped.tutorial_encounters_v2, "the closed beta ships the tutorial route (1-1, 1-2, 1-3 from beta_stage_data.json)");
        }

        [Test]
        public void FlagOff_TheOriginalGuidedEncounterIsUnchanged()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(false);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false);
            Assert.IsNull(b.TutorialRouteStageId); Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth, "the original tutorial enemy HP");
            CollectionAssert.AreEquivalent(new[] { "cleric", "zombified_captain", "giant_worms" }, b.Battle.EnemyState.Hand.Select(c => c.Id).ToArray());
        }

        // ----- flag on: built from the data -----

        [TestCase("1-1", 40, new[] { "giant_worms", "mountain_harpy", "snake_archer" }, 0)]
        [TestCase("1-2", 40, new[] { "fire_worm", "butcher", "cursed_soldier" }, 0)]
        [TestCase("1-3", 60, new[] { "ogre", "werewolf", "wood_wizard" }, 1)]
        public void FlagOn_TheEncounterComesFromTheData_HpDeckAndReserve(string stage, int hp, string[] enemy, int reserveCount)
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, stage);
            Assert.AreEqual(stage, b.TutorialRouteStageId); Assert.IsTrue(b.IsTutorialMatch);
            Assert.AreEqual(hp, b.Battle.EnemyState.MaxAvatarHealth, "the fixed enemy Avatar HP of the data");
            CollectionAssert.AreEquivalent(enemy, b.Battle.EnemyState.Hand.Select(c => c.Id).ToArray());
            // P2345 (e17d80436): the authored squad is PRE-PLACED (Front, Middle, Back): the three deployed cards stand on the board and only the reserve (1-3) stays in the hand
            CollectionAssert.AreEquivalent(new[] { "warrior", "bunny", "forest" }, new[] { Lane.Front, Lane.Middle, Lane.Back }.SelectMany(l => b.Battle.PlayerState.Lanes[l].Cards.Select(u => u.Definition.Id)).ToArray(), "the authored squad stands on the board");
            CollectionAssert.AreEquivalent(reserveCount == 1 ? new[] { "novice_knight" } : new string[0], b.Battle.PlayerState.Hand.Select(c => c.Id).ToArray(), "the player\'s hand: the three deployed cards, plus the reserve only in 1-3");
        }

        [TestCase("1-1", false)] [TestCase("1-2", true)] [TestCase("1-3", true)]
        public void TheTutorialAidBadge_AppearsOnlyInTheTutorialStagesThatHaveAnAssist(string stage, bool expected)      // P2461 (BS P2458)
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, stage);
            Assert.AreEqual(expected, b.TutorialAidBadgeVisibleForTests, stage + ": the TUTORIAL AID badge shows only where the starter cards have temporary protection");
            // P2475: a pre-placed unit already stands in its lane, and the lane gives its own Health (Middle +1): a fresh unit built the same way is the CARD plus that lane bonus. The protection is then exactly the plan percent of it (100 = none).
            int percent = BetaStageData.Tutorial(stage).playerCardHealthPercent > 0 ? BetaStageData.Tutorial(stage).playerCardHealthPercent : 100;
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                foreach (BattleCardInstance u in b.Battle.PlayerState.Lanes[lane].Cards)
                {
                    int unscaled = new BattleCardInstance(u.Definition, false, 0, 0).MaxHealth + RepositionRules.LaneHealthBonusFor(lane);
                    int scaledExpected = percent == 100 ? unscaled : System.Math.Max(1, (int)System.Math.Floor(unscaled * percent / 100.0 + 0.5));
                    Assert.AreEqual(scaledExpected, u.MaxHealth, stage + " " + lane + ": the live pre-placed unit carries exactly the plan protection (" + percent + "% of card + lane bonus)");
                    Assert.AreEqual(expected, percent > 100, stage + ": the badge shows exactly when the plan has an assist");
                }
        }

        [Test]
        public void FlagOn_WithoutAStage_StartsTheFirstOfTheRoute()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false);
            Assert.AreEqual("1-1", b.TutorialRouteStageId); Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth);
        }

        [Test]
        public void FlagOn_AnUnknownStage_FallsBackToTheOriginalEncounter()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "9-9");
            Assert.IsNull(b.TutorialRouteStageId); Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth);
        }

        [Test]
        public void FlagOn_TheFixedSeed_GivesTheSameOpeningHandOrder_EveryTime()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            string Hand() { GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "1-1"); return string.Join(",", b.Battle.EnemyState.Hand.Select(c => c.Id)); }
            Assert.AreEqual(Hand(), Hand());
        }

        // ----- CR-1988 (P2126): the guided placement lesson on a route stage uses the AUTHORED cards in the authored lanes -----

        private static Card InHand(GameBootstrap b, string id) => b.Battle.PlayerState.Hand.First(c => c.Id == id);

        private static void PlaceGuided(GameBootstrap b, string cardId, Lane lane, TutorialStep expectedAfter)
        {
            b.HandCardPressedForTests(InHand(b, cardId)); b.LanePressedForTests(lane);
            Assert.AreEqual(expectedAfter, b.TutorialStepForTests, cardId + " into " + lane);
        }

        [Test]
        public void Route1_2_TheGuidedSteps_PlaceTheThreeAuthoredCards_InTheirAuthoredLanes_AndTheMatchCanStart()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "1-2");
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, "P2345: the authored squad is already standing: the player lands on Start Battle");
            Assert.AreEqual("warrior", b.Battle.PlayerState.Lanes[Lane.Front].Cards.Single().Definition.Id);
            Assert.AreEqual("bunny", b.Battle.PlayerState.Lanes[Lane.Middle].Cards.Single().Definition.Id);
            Assert.AreEqual("forest", b.Battle.PlayerState.Lanes[Lane.Back].Cards.Single().Definition.Id);
            b.StartBattleForTests();
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase, "the authored formation lets the match start");
            Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth);
        }

        [Test]
        public void Route1_2_NoPlacementStepIsAsked_TheBattleOpensOnStartBattle_AndTheFlagOffEncounterStillTeachesPlacement()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "1-2");
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, "P2345: on the route nothing is asked to be placed");
            ReleaseFlags.SetTutorialEncountersV2ForTests(false);
            GameBootstrap legacy = Boot(); legacy.StartApprovedTutorialBattle(false);
            Assert.AreEqual(TutorialStep.CardCost, legacy.TutorialStepForTests, "the original encounter (flag off) keeps its placement steps");
        }

        [Test]
        public void Route1_3_TheReserveStaysInTheHand_AfterTheThreeAuthoredPlacements()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "1-3");
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, "P2345: the three authored cards were placed for the player");
            CollectionAssert.AreEqual(new[] { "novice_knight" }, b.Battle.PlayerState.Hand.Select(c => c.Id).ToArray(), "only the reserve is left for the reinforcement lesson");
        }

        [Test]
        public void TutorialCard_MapsTheStarterIdsToTheAuthoredCards_OnARouteStageOnly()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(false);
            GameBootstrap off = Boot(); off.StartApprovedTutorialBattle(false);
            Assert.AreEqual("novice_knight", off.TutorialCardForTests("novice_knight")); Assert.AreEqual("goblin_caster", off.TutorialCardForTests("goblin_caster"));
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap on = Boot(); on.StartApprovedTutorialBattle(false, "1-2");
            Assert.AreEqual("warrior", on.TutorialCardForTests("warrior")); Assert.AreEqual("bunny", on.TutorialCardForTests("novice_knight")); Assert.AreEqual("forest", on.TutorialCardForTests("goblin_caster"));
        }

        [Test]
        public void Retry_OfRouteStage1_2_StartsTheSameStage_NotStage1_1()
        {
            ReleaseFlags.SetTutorialEncountersV2ForTests(true);
            GameBootstrap b = Boot(); b.StartApprovedTutorialBattle(false, "1-2");
            Assert.AreEqual("1-2", b.TutorialRouteStageId); Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth);
            b.RetryForTests();
            Assert.AreEqual("1-2", b.TutorialRouteStageId, "the retry restarts the same route stage"); Assert.AreEqual(40, b.Battle.EnemyState.MaxAvatarHealth, "with its own enemy Avatar HP (P2461: 1-1 and 1-2 are both 40 now; the stage id above tells them apart)");
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, "and the route starts again with the squad pre-placed (P2345): no placement steps");
        }
    }
}
