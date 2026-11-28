using System.Collections;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Video;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>The Chapter 1 Formation handoff is APPENDED after the existing opening (gameplay -> bridge -> logo ->
    /// Titan-Vein) and never replaces it. Skip, Reduced Motion and a missing clip all land on the same live Formation,
    /// and nothing here starts combat.</summary>
    public sealed class ChapterOneFormationHandoffEntryFlowPlayModeTests
    {
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            // A previous class may have left Campaign/Home state up; start every flow from the city.
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
        }

        private static IEnumerator WaitForBootstrap()
        {
            int frames = 0;
            while (GameBootstrap.Instance == null && frames++ < 180) yield return null;
            Assert.IsNotNull(GameBootstrap.Instance, "GameBootstrap did not auto-boot.");
        }

        [UnityTest]
        public IEnumerator NormalMotion_ExistingOpeningUnchanged_ThenMissingHandoffFallsBackToLiveFormation_AfterSkip()
        {
            yield return WaitForBootstrap();
            GameBootstrap b = GameBootstrap.Instance;
            b.SetBattleCanvasVisible(true);
            b.StartApprovedTutorialBattle();

            int frames = 0;
            while (GameObject.Find("Chapter1Cinematic") == null && frames++ < 180) yield return null;
            Assert.AreEqual(GameBootstrap.OpeningGameplayVideoResourcePath, b.OpeningVideoResourcePathForTests,
                "The approved gameplay opening still starts first - it is not replaced.");
            b.CompleteOpeningVideoForTests();
            Assert.IsTrue(b.OpeningBridgeActiveForTests, "Bridge still follows the gameplay opening.");
            b.CompleteOpeningBridgeForTests();
            Assert.IsTrue(b.OpeningLogoEndCardActiveForTests, "Logo still follows the bridge.");
            b.CompleteOpeningLogoEndCardForTests();
            Assert.AreEqual(GameBootstrap.MandatoryTitanVeinAwakeningResourcePath, b.OpeningVideoResourcePathForTests,
                "Titan-Vein still follows the logo; the Formation handoff is not inserted before it.");
            Assert.IsFalse(b.FormationHandoffActiveForTests);
            Assert.IsFalse(b.FormationInteractiveForTests, "Input stays gated while the opening plays.");

            b.SkipCinematicForTests(); // finish Titan-Vein -> the appended handoff step is evaluated

            if (Resources.Load<VideoClip>(GameBootstrap.FormationHandoffVideoResourcePath) == null)
            {
                Assert.IsTrue(b.FormationHandoffUnavailableForTests, "A missing clip is reported, not hidden.");
                Assert.IsFalse(b.FormationHandoffActiveForTests);
                Assert.IsFalse(b.CinematicActiveForTests);
            }
            else
            {
                Assert.IsTrue(b.FormationHandoffActiveForTests, "Shipped clip plays after Titan-Vein.");
                Assert.AreEqual(GameBootstrap.FormationHandoffVideoResourcePath, b.OpeningVideoResourcePathForTests);
                Assert.IsFalse(b.FormationInteractiveForTests, "Input is gated during the handoff.");
                b.SkipCinematicForTests(); // Skip completes the handoff immediately
                Assert.IsFalse(b.FormationHandoffActiveForTests);
            }

            bool overlayUp = GameObject.Find("Chapter1Cinematic") != null;
            Assert.IsTrue(b.FormationInteractiveForTests, $"Live Formation is revealed and interactive. phase={b.Battle?.Phase} cinematic={b.CinematicActiveForTests} overlay={overlayUp}");
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"), "No overlay left behind.");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_NeverStartsTheHandoff_RevealsLiveFormationImmediatelyAfterTitanStill()
        {
            yield return WaitForBootstrap();
            GameBootstrap b = GameBootstrap.Instance;
            b.SetBattleCanvasVisible(true);
            MotionPolicy.ReduceMotion = true;
            b.StartApprovedTutorialBattle();

            float start = Time.realtimeSinceStartup;
            while (b.CinematicActiveForTests && Time.realtimeSinceStartup - start < 12f)
            {
                Assert.IsFalse(b.FormationHandoffActiveForTests, "Reduced Motion never plays the handoff clip.");
                yield return null;
            }

            Assert.IsFalse(b.CinematicActiveForTests);
            Assert.IsFalse(b.FormationHandoffUnavailableForTests, "Not attempted under Reduced Motion, so not 'unavailable'.");
            bool overlayUp = GameObject.Find("Chapter1Cinematic") != null;
            Assert.IsTrue(b.FormationInteractiveForTests, $"phase={b.Battle?.Phase} cinematic={b.CinematicActiveForTests} overlay={overlayUp}");
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"));
        }

    }
}
