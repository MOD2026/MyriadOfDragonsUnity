using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Battle-side onboarding tutorial hooks (2026-09-23) - proves the five production (not
    /// "...ForTests") accessors GameBootstrap exposes for an external onboarding presenter:
    /// TutorialOnboardingAllowedHandCardId, TutorialOnboardingAllowedLane,
    /// TutorialOnboardingSpellTargetingArmed, TutorialOnboardingSpellTargetLane,
    /// TutorialOnboardingHighlightTarget, and TutorialOnboardingReadyForRewardReturn. Every
    /// assertion here mirrors an already-locked TutorialGuidedSequenceTests step boundary - these
    /// hooks are pure passthroughs onto that existing, already-tested step machine, not a new
    /// gating rule, so this file never re-derives step behavior, only that the new accessors
    /// report it correctly at each step.
    /// </summary>
    public class TutorialOnboardingHooksTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();

            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
            {
                Directory.Delete(_scratchSaveDir, recursive: true);
            }
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate))
                        _spawned.Add(candidate);
                }
            }
            return bootstrap;
        }

        private static Card Find(BattleController controller, string id) =>
            controller.PlayerState.Hand.First(c => c.Id == id);

        private static void DeployApprovedFormation(GameBootstrap bootstrap, BattleController controller)
        {
            bootstrap.HandCardPressedForTests(Find(controller, "warrior"));
            bootstrap.LanePressedForTests(Lane.Front);
            bootstrap.HandCardPressedForTests(Find(controller, "novice_knight"));
            bootstrap.LanePressedForTests(Lane.Middle);
            bootstrap.HandCardPressedForTests(Find(controller, "goblin_caster"));
            bootstrap.LanePressedForTests(Lane.Back);
        }

        [Test]
        public void HandPlacementHooks_ReportTheOneAllowedCard_AndItsHighlightTarget_PerStep()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Hooks_HandPlacementBootstrap");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipCinematicForTests();
            BattleController controller = bootstrap.Battle;

            Assert.AreEqual("warrior", bootstrap.TutorialOnboardingAllowedHandCardId, "Step 1 allows only warrior.");
            Assert.IsNull(bootstrap.TutorialOnboardingAllowedLane, "Step 1 has no lane gate yet.");
            Assert.IsNotNull(bootstrap.TutorialOnboardingHighlightTarget, "Step 1 must have a real highlight target (the warrior card).");

            bootstrap.HandCardPressedForTests(Find(controller, "warrior"));
            Assert.IsNull(bootstrap.TutorialOnboardingAllowedHandCardId, "Step 2 has nothing left to select.");
            Assert.AreEqual(Lane.Front, bootstrap.TutorialOnboardingAllowedLane, "Step 2 allows only Front.");
            Assert.IsNotNull(bootstrap.TutorialOnboardingHighlightTarget, "Step 2 must highlight the Front lane.");

            bootstrap.LanePressedForTests(Lane.Front);
            Assert.AreEqual("novice_knight", bootstrap.TutorialOnboardingAllowedHandCardId, "Step 3 allows only novice_knight.");
            Assert.AreEqual(Lane.Middle, bootstrap.TutorialOnboardingAllowedLane, "Step 3's lane gate is Middle.");

            bootstrap.HandCardPressedForTests(Find(controller, "novice_knight"));
            bootstrap.LanePressedForTests(Lane.Middle);
            Assert.AreEqual("goblin_caster", bootstrap.TutorialOnboardingAllowedHandCardId, "Step 4 allows only goblin_caster.");
            Assert.AreEqual(Lane.Back, bootstrap.TutorialOnboardingAllowedLane, "Step 4's lane gate is Back.");

            bootstrap.HandCardPressedForTests(Find(controller, "goblin_caster"));
            bootstrap.LanePressedForTests(Lane.Back);
            Assert.IsNull(bootstrap.TutorialOnboardingAllowedHandCardId, "Step 5 (BeginBattle) has no card gate.");
            Assert.IsNull(bootstrap.TutorialOnboardingAllowedLane, "Step 5 (BeginBattle) has no lane gate - nothing left to place.");
            Assert.IsNotNull(bootstrap.TutorialOnboardingHighlightTarget, "Step 5 must highlight Start Battle.");
        }

        [Test]
        public void SpellTargetingHooks_ArmOnlyForTheScriptedSpell_AndReportTheFixedTargetLane()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Hooks_SpellTargetingBootstrap");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipCinematicForTests();
            BattleController controller = bootstrap.Battle;
            DeployApprovedFormation(bootstrap, controller);
            bootstrap.StartBattleForTests();
            bootstrap.TutorialContinueForTests(); // -> SpellLesson

            Assert.AreEqual(TutorialStep.SpellLesson, bootstrap.TutorialStepForTests);
            Assert.AreEqual(Lane.Middle, bootstrap.TutorialOnboardingSpellTargetLane,
                "The scripted lesson's target lane is fixed (Middle), independent of arm state.");
            Assert.IsFalse(bootstrap.TutorialOnboardingSpellTargetingArmed, "Not armed until the one approved spell is tapped.");
            Assert.IsNotNull(bootstrap.TutorialOnboardingHighlightTarget, "Must highlight the spell tile before it's armed.");

            bootstrap.SpellTappedForTests(1); // wrong spell - must not arm
            Assert.IsFalse(bootstrap.TutorialOnboardingSpellTargetingArmed, "A rejected spell tap must never arm targeting.");

            bootstrap.SpellTappedForTests(0); // arms Firestorm
            Assert.IsTrue(bootstrap.TutorialOnboardingSpellTargetingArmed, "The one approved spell must arm targeting.");
            Assert.AreEqual(Lane.Middle, bootstrap.TutorialOnboardingSpellTargetLane);
            Assert.IsNotNull(bootstrap.TutorialOnboardingHighlightTarget, "Once armed, must highlight the enemy target lane.");

            bootstrap.SpellTargetLanePressedForTests(Lane.Middle);
            Assert.AreEqual(TutorialStep.Finish, bootstrap.TutorialStepForTests, "Setup: the approved cast must advance to Finish.");
            Assert.IsFalse(bootstrap.TutorialOnboardingSpellTargetingArmed, "Targeting is no longer armed once the lesson step has ended.");
        }

        [Test]
        public void RewardReturnHook_IsFalseUntilTheScriptedEncounterActuallyResolvesToVictory()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Hooks_RewardReturnBootstrap");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipCinematicForTests();
            BattleController controller = bootstrap.Battle;

            Assert.IsFalse(bootstrap.TutorialOnboardingReadyForRewardReturn, "Never ready during Formation.");

            DeployApprovedFormation(bootstrap, controller);
            bootstrap.StartBattleForTests();
            Assert.IsFalse(bootstrap.TutorialOnboardingReadyForRewardReturn, "Not ready mid-combat, before the scripted spell lesson.");

            bootstrap.TutorialContinueForTests(); // -> SpellLesson
            bootstrap.SpellTappedForTests(0);
            bootstrap.SpellTargetLanePressedForTests(Lane.Middle); // -> Finish
            Assert.AreEqual(TutorialStep.Finish, bootstrap.TutorialStepForTests);
            Assert.IsFalse(bootstrap.TutorialOnboardingReadyForRewardReturn,
                "Finish step alone (still resolving ticks) is not yet a real victory.");

            int continuesRun = 0;
            while (controller.Phase == BattlePhase.Combat)
            {
                bootstrap.TutorialContinueForTests();
                continuesRun++;
                Assert.LessOrEqual(continuesRun, BattleController.MaxCombatTicks,
                    "Setup: the scripted encounter must resolve within the existing tick cap.");
            }

            Assert.AreEqual(BattlePhase.Resolved, controller.Phase, "Setup: expected a real resolved match.");
            Assert.IsTrue(bootstrap.TutorialOnboardingReadyForRewardReturn,
                "Once the scripted encounter has actually resolved to victory and the Result overlay is showing, the reward-return hand-off must be true.");
        }

        [Test]
        public void OnboardingHooks_AreAllNeutral_OutsideTheGuidedTutorial()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Hooks_NormalMatchBootstrap");
            // Initialize() already ran the normal (non-tutorial) StartNewMatch path.
            Assert.IsNull(bootstrap.TutorialStepForTests, "Setup: expected a normal match.");

            Assert.IsNull(bootstrap.TutorialOnboardingAllowedHandCardId, "A normal match has no card gate.");
            Assert.IsNull(bootstrap.TutorialOnboardingAllowedLane, "A normal match has no lane gate.");
            Assert.IsFalse(bootstrap.TutorialOnboardingSpellTargetingArmed, "A normal match never reports armed tutorial targeting.");
            Assert.IsNull(bootstrap.TutorialOnboardingHighlightTarget, "A normal match has nothing to highlight.");
            Assert.IsFalse(bootstrap.TutorialOnboardingReadyForRewardReturn, "A normal match never signals the tutorial reward-return hand-off.");
        }
    }
}
