using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Video;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    public sealed class ChapterOneCinematicRuntimePlayModeTests
    {
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            if (GameBootstrap.Instance != null)
                GameBootstrap.Instance.ReturnToCityForTests();
        }

        [UnityTest]
        public IEnumerator OpeningStartsFromCanonicalVideo_ThenHandsOffToLogoAndCompletesOnce()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            bootstrap.SetBattleCanvasVisible(true);
            bootstrap.StartApprovedTutorialBattle();

            VideoPlayer player = null;
            int frames = 0;
            while (player == null && frames++ < 180)
            {
                yield return null;
                GameObject overlay = GameObject.Find("Chapter1Cinematic");
                if (overlay != null) player = overlay.GetComponent<VideoPlayer>();
            }

            Assert.IsNotNull(player, "The normal-motion opening must create a VideoPlayer overlay.");
            Assert.AreEqual(GameBootstrap.OpeningGameplayVideoResourcePath,
                bootstrap.OpeningVideoResourcePathForTests);
            Assert.IsNotNull(Resources.Load<VideoClip>(GameBootstrap.OpeningGameplayVideoResourcePath));

            bootstrap.CompleteOpeningVideoForTests();
            Assert.IsTrue(bootstrap.OpeningBridgeActiveForTests,
                "The optional bridge must begin only after the canonical gameplay video completion callback.");
            bootstrap.CompleteOpeningBridgeForTests();
            Assert.IsTrue(bootstrap.OpeningLogoEndCardActiveForTests,
                "The logo end card must begin only after the real optional bridge completion callback.");
            Assert.IsNotNull(GameObject.Find("Chapter1LogoEndCard"));

            bootstrap.CompleteOpeningLogoEndCardForTests();
            bootstrap.CompleteOpeningLogoEndCardForTests();
            Assert.AreEqual(GameBootstrap.MandatoryTitanVeinAwakeningResourcePath,
                bootstrap.OpeningVideoResourcePathForTests);
            Assert.AreEqual(CinematicKind.TitanVeinAwakening, bootstrap.CinematicKindForTests);
            Assert.IsNotNull(Resources.Load<VideoClip>(GameBootstrap.MandatoryTitanVeinAwakeningResourcePath));
            Assert.AreEqual(VideoAudioOutputMode.None,
                GameObject.Find("Chapter1Cinematic").GetComponent<VideoPlayer>().audioOutputMode,
                "Titan playback must not add a second audio layer.");
            bootstrap.SkipCinematicForTests();
            Assert.IsFalse(bootstrap.CinematicActiveForTests);
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SkipReplayAndTeardownSuppressLateVideoCallbacks()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            bootstrap.SetBattleCanvasVisible(true);
            bootstrap.StartApprovedTutorialBattle();
            yield return null;

            bootstrap.SkipCinematicForTests();
            Assert.AreEqual(CinematicKind.TitanVeinAwakening, bootstrap.CinematicKindForTests);
            bootstrap.SkipCinematicForTests();
            bootstrap.CompleteOpeningVideoForTests();
            Assert.IsFalse(bootstrap.CinematicActiveForTests);
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"));

            bootstrap.StartApprovedTutorialBattle();
            yield return null;
            Assert.AreEqual(GameBootstrap.OpeningGameplayVideoResourcePath,
                bootstrap.OpeningVideoResourcePathForTests);
            bootstrap.ReturnToCityForTests();
            bootstrap.CompleteOpeningVideoForTests();
            Assert.IsFalse(bootstrap.CinematicActiveForTests);
            Assert.IsFalse(bootstrap.OpeningLogoEndCardActiveForTests);
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"));
        }

        [UnityTest]
        public IEnumerator ReducedMotionUsesTitanStaticFrameThenCompletesToFormation()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            bootstrap.SetBattleCanvasVisible(true);
            MotionPolicy.ReduceMotion = true;
            bootstrap.StartApprovedTutorialBattle();
            Assert.IsTrue(bootstrap.TitanVeinAwakeningAssetAvailableForTests,
                "Setup: the mandatory Titan clip must be available at its Resources key.");
            Assert.AreEqual(CinematicKind.TitanVeinAwakening, bootstrap.CinematicKindForTests,
                "Reduced Motion must enter the mandatory Titan stage before its static-frame handoff.");
            bool sawStaticFrame = bootstrap.TitanVeinAwakeningStaticFrameShownForTests;
            bool sawPreparedPausedFrame = false;
            bool playedAfterPause = false;
            float start = Time.realtimeSinceStartup;
            while (bootstrap.CinematicActiveForTests && Time.realtimeSinceStartup - start < 12f)
            {
                sawStaticFrame |= bootstrap.TitanVeinAwakeningStaticFrameShownForTests;
                sawPreparedPausedFrame |= bootstrap.TitanVeinAwakeningStaticFrameForTests;
                // Decoding the first frame needs a brief Play(); once the still is paused the
                // video must never move again for the rest of the hold.
                if (sawPreparedPausedFrame) playedAfterPause |= bootstrap.TitanVeinAwakeningVideoPlayingForTests;
                yield return null;
            }

            Assert.IsTrue(sawStaticFrame, "Reduced Motion must present the Titan first frame.");
            Assert.IsTrue(sawPreparedPausedFrame,
                "The static frame must be a really prepared, paused first frame (not just a flag).");
            Assert.IsFalse(playedAfterPause, "Reduced Motion must hold a still: the Titan-Vein video never plays once paused.");
            Assert.IsFalse(bootstrap.CinematicActiveForTests);
            Assert.IsFalse(bootstrap.OpeningLogoEndCardActiveForTests);
            Assert.IsNull(GameObject.Find("Chapter1Cinematic"));
        }

        private static IEnumerator WaitForBootstrap()
        {
            int frames = 0;
            while (GameBootstrap.Instance == null && frames++ < 180)
                yield return null;
            Assert.IsNotNull(GameBootstrap.Instance, "GameBootstrap did not auto-boot.");
        }
    }
}
