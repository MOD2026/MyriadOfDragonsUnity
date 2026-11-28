using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using MyriadOfDragons.Metagame;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2287): the fresh-install proof. On a real first launch the profile file is written by the boot seeding (GameBootstrap.Initialize) BEFORE the tutorial starts, so "a stored profile exists" cannot tell a fresh player from a returning one: the seeding leaves the first-run marker
    /// and the skip rule reads it. Also: tutorial_step_reached is counted once per step name in the funnel.
    /// </summary>
    public sealed class FreshInstallProofTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.TutorialEventSinkForTests = null;
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadFreshProof_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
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
            var go = new GameObject("FreshProofBoot"); _spawned.Add(go);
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

        private GameBootstrap NewBootWithoutTheTutorial()
        {
            var bootGo = new GameObject("FreshProofBoot"); _spawned.Add(bootGo);
            GameBootstrap boot = bootGo.AddComponent<GameBootstrap>(); boot.Initialize();
            foreach (string rootName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject sceneRoot in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (sceneRoot.name == rootName && !_spawned.Contains(sceneRoot)) _spawned.Add(sceneRoot);
            return boot;
        }

        [Test]
        public void AFreshInstall_WithNoSaveFile_IsNotAllowedToSkip_EvenThoughTheBootSeedingWroteTheSave()
        {
            Assert.IsFalse(SaveSystem.Exists, "the scratch directory holds no save: a fresh install");
            GameBootstrap freshBoot = NewBootWithoutTheTutorial();
            freshBoot.SeedFirstRunProfileForTests();      // what GameBootstrap.Initialize does in Play Mode, before consent, the landing, Home and the story
            Assert.IsTrue(SaveSystem.Exists, "the boot seeding is the first writer of the profile file (this is what made a fresh player look like a returning one)");
            Assert.IsTrue(freshBoot.PlayerProfileForTests.seenChapters.Contains(GameBootstrap.FirstRunSeedMarker), "and it left the first-run marker");
            Assert.IsFalse(GameBootstrap.ReturningProfile(freshBoot.PlayerProfileForTests, SaveSystem.Exists), "a profile with the marker is not a returning one");
            freshBoot.StartApprovedTutorialBattle();
            Assert.IsFalse(freshBoot.TutorialSkipAllowedForTests, "a first-time player cannot skip the guided tutorial");
        }

        [Test]
        public void AfterTheTutorialWasCompletedOnce_TheSkipIsAllowed_ThatIsAReplay()
        {
            GameBootstrap replayBoot = NewBootWithoutTheTutorial();
            replayBoot.SeedFirstRunProfileForTests();
            replayBoot.PlayerProfileForTests.MarkChapterSeen(GameBootstrap.TutorialCompletedChapterId);
            Assert.IsTrue(GameBootstrap.IsTutorialCompletedRecorded(replayBoot.PlayerProfileForTests));
            replayBoot.StartApprovedTutorialBattle();
            Assert.IsTrue(replayBoot.TutorialSkipAllowedForTests, "a completed tutorial may be replayed and left");
        }

        [Test]
        public void AProfileSavedBeforeTheBootSeeding_IsAReturningProfile_AndMaySkip()
        {
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile()), "setup: a save already exists (an older install, a restored save)");
            SaveSystem.ResetCurrentProfileForTests();
            GameBootstrap returningBoot = NewBootWithoutTheTutorial();
            returningBoot.SeedFirstRunProfileForTests();
            Assert.IsFalse(returningBoot.PlayerProfileForTests.seenChapters.Contains(GameBootstrap.FirstRunSeedMarker), "no marker: the file existed at boot");
            Assert.IsTrue(GameBootstrap.ReturningProfile(returningBoot.PlayerProfileForTests, SaveSystem.Exists));
            returningBoot.StartApprovedTutorialBattle();
            Assert.IsTrue(returningBoot.TutorialSkipAllowedForTests);
        }

        [Test]
        public void TheReturningRule_IsPlain()
        {
            var markedProfile = new PlayerProfile(); markedProfile.MarkChapterSeen(GameBootstrap.FirstRunSeedMarker);
            Assert.IsFalse(GameBootstrap.ReturningProfile(markedProfile, true), "marker: a fresh install");
            Assert.IsFalse(GameBootstrap.ReturningProfile(new PlayerProfile(), false), "no file: fresh");
            Assert.IsTrue(GameBootstrap.ReturningProfile(new PlayerProfile(), true), "a file and no marker: returning");
        }

        [Test]
        public void TheFunnel_RecordsTutorialStepReached_OncePerStepName()
        {
            string logPath = Path.Combine(_scratch, "funnel_local.json");
            var localLog = new LocalFunnelEventLog(logPath);
            var funnel = new FunnelTelemetry(() => null, () => true, null, new MemoryFunnelFlags(), localLog);
            Assert.IsTrue(funnel.Fire(FunnelSteps.TutorialStepReached, "CardCost"), "the first step name is recorded");
            Assert.IsTrue(funnel.Fire(FunnelSteps.TutorialStepReached, "FrontLane"), "a second, different step name in the same session is recorded too");
            Assert.IsFalse(funnel.Fire(FunnelSteps.TutorialStepReached, "FrontLane"), "the same step name twice is counted once");
            Assert.AreEqual(2, localLog.EventCountForTests);
        }
    }
}
