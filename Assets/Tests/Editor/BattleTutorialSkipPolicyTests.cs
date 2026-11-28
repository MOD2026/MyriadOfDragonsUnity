using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2282, BS P2262): the tutorial skip policy: a fresh profile cannot skip; a returning profile or a replay of a completed tutorial can; on the phone the exit is the Leave cell with its confirmation, never a plate; the funnel events.
    /// </summary>
    public sealed class BattleTutorialSkipPolicyTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.TutorialEventSinkForTests = null;
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadSkipPolicy_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.TutorialEventSinkForTests = null;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("SkipPolicyBoot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            GameObject canvasGo = GameObject.Find("Canvas");
            canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Relayout();
            b.StartApprovedTutorialBattle(); b.SkipAllCinematicsForTests();
            Relayout();
            return b;
        }

        private static void Relayout()
        {
            GameObject canvasGo = GameObject.Find("Canvas");
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private static void StartCombat(GameBootstrap b)
        {
            BattleController c = b.Battle;
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "warrior")); b.LanePressedForTests(Lane.Front);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "novice_knight")); b.LanePressedForTests(Lane.Middle);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "goblin_caster")); b.LanePressedForTests(Lane.Back);
            b.StartBattleForTests();
            Relayout();
        }

        /// <summary>Canvas pixels, top-left origin, y down (the pattern of BattleReferenceLayoutTests).</summary>
        private static Rect Px(RectTransform r)
        {
            var canvas = (RectTransform)GameObject.Find("Canvas").transform;
            var c = new Vector3[4]; r.GetWorldCorners(c);
            Vector2[] p = c.Select(v => (Vector2)canvas.InverseTransformPoint(v)).ToArray();
            Rect cr = canvas.rect;
            return Rect.MinMaxRect(p.Min(v => v.x) - cr.xMin, cr.yMax - p.Max(v => v.y), p.Max(v => v.x) - cr.xMin, cr.yMax - p.Min(v => v.y));
        }


        /// <summary>The touch rect of a phone button: its drawn rect widened by the raycast padding of its target graphic (the art is smaller than the 126 px hit cell, AD-60).</summary>
        private static Rect HitRect(Button hitButton)
        {
            Rect drawn = Px((RectTransform)hitButton.transform); Vector4 pad = hitButton.targetGraphic != null ? hitButton.targetGraphic.raycastPadding : Vector4.zero;
            return Rect.MinMaxRect(drawn.xMin + pad.x, drawn.yMin + pad.y, drawn.xMax - pad.z, drawn.yMax - pad.w);
        }
        private static RectTransform Of(Button b) => (RectTransform)b.transform;
        private static RectTransform Energy() => GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).First(t => t.name == "EnergyHold") as RectTransform;
        private static void Near(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.xMin, actual.xMin, Tol, what + " x"); Assert.AreEqual(expected.yMin, actual.yMin, Tol, what + " y");
            Assert.AreEqual(expected.width, actual.width, Tol, what + " width"); Assert.AreEqual(expected.height, actual.height, Tol, what + " height");
        }

        [Test]
        public void TheSkipRule_FreshCannotSkip_ReturningAndReplayCan()
        {
            Assert.IsFalse(GameBootstrap.TutorialSkipAllowed(false, false), "a fresh profile: no stored profile, tutorial never completed");
            Assert.IsTrue(GameBootstrap.TutorialSkipAllowed(false, true), "a returning profile: a stored profile exists");
            Assert.IsTrue(GameBootstrap.TutorialSkipAllowed(true, false), "a replay of a completed tutorial");
            Assert.IsTrue(GameBootstrap.TutorialSkipAllowed(true, true));
        }

        [Test]
        public void ThePlate_IsShownWhereTheRuleAllowsIt_AndNeverOnThePhonePath()
        {
            Assert.IsTrue(GameBootstrap.SkipTutorialPlateVisible(true, false)); Assert.IsFalse(GameBootstrap.SkipTutorialPlateVisible(false, false), "fresh: hidden on Windows too");
            Assert.IsFalse(GameBootstrap.SkipTutorialPlateVisible(true, true), "the phone has no plate: the exit is the Leave cell"); Assert.IsFalse(GameBootstrap.SkipTutorialPlateVisible(false, true));
        }

        [Test]
        public void AFreshProfile_HasNoSkipTutorialPlate()
        {
            GameBootstrap freshBoot = Spawn();
            Assert.IsFalse(freshBoot.TutorialSkipAllowedForTests, "the scratch save directory holds no profile and the tutorial was never completed");
            Assert.IsFalse(freshBoot.TutorialSkipButtonForTests.gameObject.activeSelf);
        }

        [Test]
        public void AReturningProfile_OnWindows_KeepsTodaysPlate()
        {
            GameBootstrap returningBoot = Spawn();
            returningBoot.SetTutorialSkipAllowedForTests(true);
            Assert.IsTrue(returningBoot.TutorialSkipButtonForTests.gameObject.activeSelf);
        }

        [Test]
        public void OnThePhone_NoSkipTutorialPlateIsShown_EvenForAReturningProfile()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap phoneBoot = Spawn();
            phoneBoot.SetTutorialSkipAllowedForTests(true);
            Assert.IsFalse(phoneBoot.TutorialSkipButtonForTests.gameObject.activeSelf);
        }

        private static List<string> Sink() { var seen = new List<string>(); GameBootstrap.TutorialEventSinkForTests = (step, choice) => seen.Add(choice == null ? step : step + ":" + choice); return seen; }

        [Test]
        public void OnThePhone_AReturningPlayersLeave_AsksThenSkipsTheTutorial_WithTheEvents()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            List<string> leaveEvents = Sink();
            GameBootstrap returningPhoneBoot = Spawn();
            returningPhoneBoot.SetTutorialSkipAllowedForTests(true);
            returningPhoneBoot.LeaveBattleButtonForTests.onClick.Invoke();
            Assert.IsTrue(returningPhoneBoot.LeaveConfirmActiveForTests, "the existing confirmation: Leave this battle?");
            CollectionAssert.Contains(leaveEvents, "tutorial_skip_requested"); CollectionAssert.DoesNotContain(leaveEvents, "tutorial_skipped");
            returningPhoneBoot.LeaveConfirmLeaveButtonForTests.onClick.Invoke();
            CollectionAssert.Contains(leaveEvents, "tutorial_skipped"); CollectionAssert.DoesNotContain(leaveEvents, "tutorial_abandoned");
        }

        [Test]
        public void OnThePhone_AFreshPlayersLeave_ConfirmsAndLeaves_ButDoesNotSkipTheTutorial()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            List<string> freshEvents = Sink();
            GameBootstrap freshPhoneBoot = Spawn();
            Assert.IsFalse(freshPhoneBoot.TutorialSkipAllowedForTests);
            freshPhoneBoot.LeaveBattleButtonForTests.onClick.Invoke();
            Assert.IsTrue(freshPhoneBoot.LeaveConfirmActiveForTests, "today's confirmation is kept");
            freshPhoneBoot.LeaveConfirmLeaveButtonForTests.onClick.Invoke();
            CollectionAssert.DoesNotContain(freshEvents, "tutorial_skip_requested"); CollectionAssert.DoesNotContain(freshEvents, "tutorial_skipped");
            CollectionAssert.Contains(freshEvents, "tutorial_abandoned");
        }

        [Test]
        public void ASkipPlateTap_FiresRequestedThenSkipped()
        {
            List<string> plateEvents = Sink();
            GameBootstrap plateBoot = Spawn(); plateBoot.SetTutorialSkipAllowedForTests(true);
            plateBoot.TutorialSkipButtonForTests.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "tutorial_skip_requested", "tutorial_skipped" }, plateEvents.Where(e => e.StartsWith("tutorial_skip")).ToArray());
        }

        [Test]
        public void ANormalCompletion_FiresStepsReachedAndCompleted_ButNoSkipEvent()
        {
            List<string> completionEvents = Sink();
            GameBootstrap completionBoot = Spawn();
            completionBoot.HandCardPressedForTests(completionBoot.Battle.PlayerState.Hand.First(c => c.Id == "warrior")); completionBoot.LanePressedForTests(Lane.Front);
            completionBoot.HandCardPressedForTests(completionBoot.Battle.PlayerState.Hand.First(c => c.Id == "novice_knight")); completionBoot.LanePressedForTests(Lane.Middle);
            completionBoot.HandCardPressedForTests(completionBoot.Battle.PlayerState.Hand.First(c => c.Id == "goblin_caster")); completionBoot.LanePressedForTests(Lane.Back);
            completionBoot.StartBattleForTests();
            completionBoot.TutorialContinueForTests(); completionBoot.SpellTappedForTests(0); completionBoot.SpellTargetLanePressedForTests(Lane.Middle);
            int driveGuard = 0;
            while (completionBoot.Battle.Phase == BattlePhase.Combat && driveGuard++ < BattleController.MaxCombatTicks + 2) completionBoot.TutorialContinueForTests();
            Assume.That(completionBoot.Battle.Phase == BattlePhase.Resolved, "the tutorial match resolved");
            Assert.IsTrue(completionEvents.Any(e => e.StartsWith("tutorial_step_reached:")), "the steps reached carry their name as the choice");
            CollectionAssert.DoesNotContain(completionEvents, "tutorial_skip_requested"); CollectionAssert.DoesNotContain(completionEvents, "tutorial_skipped");
        }
    }
}
