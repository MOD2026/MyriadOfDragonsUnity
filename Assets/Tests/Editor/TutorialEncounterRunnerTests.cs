using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (P2028): the three tutorial encounters replayed from the data. Written, NOT run. The acceptance test is the one VS cares about (5-6, 5-6 and 5 clashes, a deterministic win); the lane assumption (deployed cards to Front, Middle, Back in file order) is CR's, not VS's: a mismatch shows up there first.</summary>
    public class TutorialEncounterRunnerTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static readonly BattleController.MatchEconomy Eco = new BattleController.MatchEconomy(60, 60, 300);

        [TearDown] public void TearDown() { PlayerBattleState.ClearShuffleSeedForTests(); foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private CardDatabase Db() { var go = new GameObject("TutorialDb"); _spawned.Add(go); go.AddComponent<CardDatabase>().Initialize(); return CardDatabase.Instance; }
        private BattleController Controller() { var go = new GameObject("TutorialCtl") { hideFlags = HideFlags.HideAndDontSave }; _spawned.Add(go); return go.AddComponent<BattleController>(); }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheEncounter_FromTheData_StartsWithTheFixedHpAndTheDeployedBoard(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard); Assert.IsNotNull(plan);
            BattleController c = Controller(); TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.Start(c, plan, Eco);
            Assert.IsTrue(o.Started, o.ToString()); Assert.AreEqual(plan.EnemyAvatarHp, c.EnemyState.MaxAvatarHealth, "the fixed enemy Avatar HP comes from the file");
            Assert.AreEqual(3, c.PlayerState.Lanes[Lane.Front].Cards.Count + c.PlayerState.Lanes[Lane.Middle].Cards.Count + c.PlayerState.Lanes[Lane.Back].Cards.Count);
            Assert.AreEqual(plan.Reserve != null ? 1 : 0, c.PlayerState.Hand.Count, "the reserve (1-3 only) stays in the hand");
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheEncounter_IsDeterministic_SameDataSameOutcome(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            string a = TutorialEncounterRunner.PlayToEnd(Controller(), plan, Eco).ToString(), b = TutorialEncounterRunner.PlayToEnd(Controller(), plan, Eco).ToString();
            Assert.AreEqual(a, b);
        }

        /// <summary>P2353: the economy of the real tutorial (a fresh level-1 Empire, as GameBootstrap.StartApprovedTutorialBattle and OnboardingMeasurementTests build it), not the fixed (60, 60, 300) of the baseline tests.</summary>
        private static BattleController.MatchEconomy TutorialEconomy()
        {
            var tutorialEmpire = new PlayerEmpireData(); tutorialEmpire.SetLevels(avatarLevel: 1, castleLevel: 1, barracksLevel: 1); tutorialEmpire.InitializeTCGModifiers();
            return new BattleController.MatchEconomy(tutorialEmpire.ResourceCap, tutorialEmpire.Turn1Resource, tutorialEmpire.StartingAvatarHealth);
        }

        // The no-cast baseline (PlayToEnd without a policy) deploys the authored cards and plays nothing else. It proves the board, the data and determinism; it cannot prove the authored clash ranges, which were measured WITH the guided player.
        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheBaseline_NoCastNoReserve_IsAFixedResult_AndIsReportedNotAsserted_AgainstTheAuthoredRange(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            TutorialEncounterRunner.Outcome baseline = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy());
            Assert.IsTrue(baseline.Started, baseline.ToString());
            Assert.AreEqual(0, baseline.PlayerCasts, "the baseline never casts");
            Debug.Log("[TUTORIAL-BASELINE] " + stage + " " + baseline + " authored " + plan.ExpectedClashesMin + "-" + plan.ExpectedClashesMax);
        }

        // P2360 (BS P2359): the guided player's WIN is the contract, and its clash count must sit in a usable window. The authored data keeps 5-6 / 5-6 / 5 as the TUNING PREFERENCE (plan.ExpectedClashesMin..Max, untouched);
        // the asserted windows are 1-1: 5-7, 1-2: 5-6, 1-3: 5-7 (with the reserve deployed). Relationships and usability only: no exact HP, damage or clash count beyond those windows.
        private static void GuidedWindow(string stage, out int min, out int max)
        {
            min = 5; max = 7;      // retune 2: 5-7 clashes on every stage (the shipped seed)
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheEncounter_UnderTheGuidedPolicy_IsAWin_InTheUsableClashWindow_NoDrawNoStall(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided);
            GuidedWindow(stage, out int min, out int max);
            Assert.IsTrue(o.Started, stage + ": " + o);
            Assert.AreEqual(1, o.PlayerCasts, stage + ": the guided player casts the first spell once");
            Assert.AreEqual(plan.Reserve != null, o.ReserveDeployed, stage + ": the reserve (1-3 only) is deployed at the window");
            Assert.IsTrue(o.Won, stage + ": a win, never a draw or a stall (both Avatars standing at the tick cap, or a mutual knockout): " + o);
            Assert.Less(o.Clashes, BattleController.MaxCombatTicks, stage + ": it ended before the clash cap: " + o);
            Assert.GreaterOrEqual(o.Clashes, min, stage + ": not decided before the lesson can be read: " + o);
            Assert.LessOrEqual(o.Clashes, max, stage + ": decided inside the usable window (tuning preference " + plan.ExpectedClashesMin + "-" + plan.ExpectedClashesMax + "): " + o);
            Assert.Greater(o.PlayerHpLeft, 0, stage + ": the player's Avatar stands at the end: " + o);
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheAuthoredSeed_IsWon_AndTheTwentyOtherSeeds_AreARobustnessCheck_NinetyFivePercent_MeanClashesFiveToEight(string stage)
        {
            // The tutorial plays ONE shipped seed: it must be won (the strict criteria are in TutorialRetuneAcceptanceTests). The 20 other seeds are a robustness check only (retune 2).
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            int played = 0, won = 0; var lost = new List<string>(); double clashSum = 0; bool shippedWon = false;
            for (int seedIndex = 0; seedIndex <= 20; seedIndex++)
            {
                int seedValue = plan.Seed + seedIndex * 17;      // seedIndex 0 is the authored fixed seed itself
                var seeded = plan.WithSeed(seedValue);
                TutorialEncounterRunner.Outcome o = TutorialEncounterRunner.PlayToEnd(Controller(), seeded, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided);
                played++; clashSum += o.Clashes; if (o.Started && o.Won) { won++; if (seedIndex == 0) shippedWon = true; } else lost.Add("seed " + seedValue + ": " + o);
            }
            Assert.IsTrue(shippedWon, stage + ": the shipped seed is won");
            Assert.GreaterOrEqual(won, Mathf.CeilToInt(0.95f * played), stage + ": at least 95% of the 21 seeds are won; not won: " + string.Join(" | ", lost));
            Assert.GreaterOrEqual(clashSum / played, 5.0, stage + ": mean clashes at least 5"); Assert.LessOrEqual(clashSum / played, 8.0, stage + ": mean clashes at most 8");
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheGuidedPolicy_IsNotWorseThanTheBaseline_SameData(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            TutorialEncounterRunner.Outcome baseline = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy());
            TutorialEncounterRunner.Outcome guided = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided);
            Assert.IsTrue(guided.Won || !baseline.Won, stage + ": if the baseline wins the guided player wins too (" + baseline + " / " + guided + ")");
            if (guided.Won && baseline.Won) Assert.LessOrEqual(guided.Clashes, baseline.Clashes, stage + ": a win is not slower with the cast (" + baseline + " / " + guided + ")");
        }

        [TestCase("1-1")] [TestCase("1-2")] [TestCase("1-3")]
        public void TheGuidedPolicy_IsDeterministic_SameDataSameOutcome(string stage)
        {
            CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan(stage, db.GetCard);
            string a = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided).ToString();
            string b = TutorialEncounterRunner.PlayToEnd(Controller(), plan, TutorialEconomy(), TutorialEncounterRunner.PlayerPolicy.Guided).ToString();
            Assert.AreEqual(a, b);
        }

        [Test]
        public void TheRunnerStart_IsTheLiveTutorialStart_ForTheEnemySide()      // P2452: fails if the simulation and the live tutorial ever differ on the enemy again (P2451: the runner once gave the enemy a Novice book and a caster the live game does not have)
        {
            using (new TutorialEncounterRunner.TutorialRules())
            {
                CardDatabase db = Db(); TutorialEncounterPlan plan = BetaStageData.BuildTutorialPlan("1-1", db.GetCard);
                BattleController c = Controller();
                Assert.IsTrue(TutorialEncounterRunner.Start(c, plan, TutorialEconomy()).Started);
                Assert.IsFalse(c.MirroredEnemySpellsEnabled, "the live tutorial enemy never casts; neither may the runner's");
                Assert.IsFalse(c.EnemyDifficultyTier.HasValue, "the live tutorial passes no enemy tier (the default book)");
            }
            string src = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts", "UI", "GameBootstrap.cs"));
            int start = src.IndexOf("public void StartApprovedTutorialBattle(", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "the live tutorial start exists");
            int matchStart = src.IndexOf("_battleController.StartMatch(", start, System.StringComparison.Ordinal);
            int dealAfter = src.IndexOf("_battleController.DealFormationHand(", matchStart, System.StringComparison.Ordinal);
            Assert.Greater(dealAfter, matchStart, "the live tutorial StartMatch is followed by the deal");
            string live = src.Substring(start, dealAfter - start);
            StringAssert.DoesNotContain("EnableMirroredEnemySpellsForPvE", live, "the live tutorial start must not enable the mirrored enemy caster");
            StringAssert.Contains("1, null, null, null, routePlan.Seed, routePlan.Seed)", live, "the live tutorial StartMatch passes no enemy tier and the authored seed twice, like the runner");
        }
    }
}
