using System.Collections;
using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>Runtime lifecycle proof for the shared non-Battle transition primitive. These
    /// tests deliberately interrupt real coroutines because EditMode cannot exercise the frame
    /// boundary where Skip, replay, teardown, and completion can race.</summary>
    public sealed class PresentationTransitionRunnerPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _previousReduceMotion;

        [SetUp]
        public void SetUp()
        {
            _previousReduceMotion = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _previousReduceMotion;
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.Destroy(go);
            }
            _spawned.Clear();
        }

        private PresentationTransitionRunner Build(out CanvasGroup group, out RectTransform layer)
        {
            GameObject host = new GameObject("PresentationTransitionRunnerPlayHost");
            _spawned.Add(host);
            group = host.AddComponent<CanvasGroup>();
            layer = new GameObject("PresentationTransitionRunnerPlayLayer").AddComponent<RectTransform>();
            layer.SetParent(host.transform, false);
            layer.anchoredPosition = new Vector2(9f, -4f);
            return host.AddComponent<PresentationTransitionRunner>();
        }

        private static IEnumerator WaitForStop(PresentationTransitionRunner runner)
        {
            float deadline = Time.realtimeSinceStartup + 2f;
            while (runner != null && runner.IsRunningForTests && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsNotNull(runner);
            Assert.IsFalse(runner.IsRunningForTests, "transition coroutine did not settle");
        }

        [UnityTest]
        public IEnumerator EntryAndExit_CompleteAtRuntime_WithControlsRestored()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            Vector2 basePosition = layer.anchoredPosition;
            runner.Initialize(group, new[] { layer }, 0.04f);
            yield return WaitForStop(runner);

            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
            Assert.AreEqual(basePosition, layer.anchoredPosition);

            int completionCount = 0;
            runner.AnimateOutAndComplete(() => completionCount++, 0.04f);
            yield return WaitForStop(runner);

            Assert.AreEqual(0f, group.alpha);
            Assert.AreEqual(1, completionCount);
            Assert.IsFalse(group.interactable);
            Assert.IsTrue(group.blocksRaycasts, "the outgoing surface remains modal until handoff");
        }

        [UnityTest]
        public IEnumerator SkipInterruption_CancelsCompletion_AndReplayStartsFresh()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            int completionCount = 0;
            runner.Initialize(group, new[] { layer }, 0.25f);
            yield return null;
            runner.AnimateOutAndComplete(() => completionCount++, 0.25f);
            yield return null;

            runner.CancelAndReveal();
            yield return null;
            Assert.AreEqual(0, completionCount, "Skip/cancel must drop the interrupted handoff");
            Assert.AreEqual(1f, group.alpha);
            Assert.IsFalse(runner.IsRunningForTests);

            runner.AnimateOutAndComplete(() => completionCount++, 0.04f);
            yield return WaitForStop(runner);
            Assert.AreEqual(1, completionCount, "the replayed transition completes exactly once");
        }

        [UnityTest]
        public IEnumerator ReplayDuringEntry_InvalidatesTheOldCoroutine()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            runner.Initialize(group, new[] { layer }, 0.25f);
            yield return null;
            runner.Initialize(group, new[] { layer }, 0.04f);
            yield return WaitForStop(runner);

            Assert.AreEqual(1f, group.alpha);
            Assert.AreEqual(new Vector2(9f, -4f), layer.anchoredPosition);
            Assert.IsFalse(runner.IsRunningForTests);
        }

        [UnityTest]
        public IEnumerator TeardownDuringExit_DropsLateCompletion()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            int completionCount = 0;
            runner.Initialize(group, new[] { layer }, 0.04f);
            yield return WaitForStop(runner);
            runner.AnimateOutAndComplete(() => completionCount++, 0.25f);
            yield return null;

            GameObject host = runner.gameObject;
            Object.Destroy(host);
            yield return null;
            yield return null;

            Assert.AreEqual(0, completionCount, "teardown must suppress a stale completion callback");
        }

        [UnityTest]
        public IEnumerator ReducedMotionAndReturnToCityReveal_AreImmediateAndStatic()
        {
            MotionPolicy.ReduceMotion = true;
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            Vector2 basePosition = layer.anchoredPosition;
            runner.Initialize(group, new[] { layer }, 0.25f);
            Assert.IsFalse(runner.IsRunningForTests);

            int completionCount = 0;
            runner.AnimateOutAndComplete(() => completionCount++, 0.25f);
            Assert.IsFalse(runner.IsRunningForTests);
            Assert.AreEqual(1, completionCount);
            Assert.AreEqual(basePosition, layer.anchoredPosition);

            GameObject home = new GameObject("HomePageCanvas");
            _spawned.Add(home);
            GameObject homeLayerObject = new GameObject("HomeParallaxLayer");
            _spawned.Add(homeLayerObject);
            RectTransform homeLayer = homeLayerObject.AddComponent<RectTransform>();
            homeLayer.anchoredPosition = new Vector2(-6f, 2f);
            PresentationTransitionRunner.RevealCanvas(home, new[] { homeLayer });

            Assert.AreEqual(1f, home.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(new Vector2(-6f, 2f), homeLayer.anchoredPosition);
            Assert.IsFalse(home.GetComponent<PresentationTransitionRunner>().IsRunningForTests);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StorySkip_CompletesOnce_AndReleasesTheOutgoingBlocker()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            runner.Initialize(group, new[] { layer }, 0.04f);
            yield return WaitForStop(runner);

            GameObject adapterHost = new GameObject("StoryHandoffPlayHost");
            _spawned.Add(adapterHost);
            StoryGameplayHandoffAdapter adapter = adapterHost.AddComponent<StoryGameplayHandoffAdapter>();
            int launchCount = 0;
            adapter.InitializeForTests(_ => launchCount++, runner);

            adapter.Skip();
            adapter.Skip();
            yield return WaitForStop(runner);
            yield return null;

            Assert.AreEqual(1, launchCount, "Skip must launch the existing gameplay entry once.");
            Assert.AreEqual(0f, group.alpha);
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts, "the Story surface must release its input blocker before gameplay");
        }

        [UnityTest]
        public IEnumerator StoryTeardown_DropsLateCompletion_AndReleasesTheBlocker()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group, out RectTransform layer);
            runner.Initialize(group, new[] { layer }, 0.04f);
            yield return WaitForStop(runner);

            GameObject adapterHost = new GameObject("StoryHandoffTeardownPlayHost");
            _spawned.Add(adapterHost);
            StoryGameplayHandoffAdapter adapter = adapterHost.AddComponent<StoryGameplayHandoffAdapter>();
            int launchCount = 0;
            adapter.InitializeForTests(_ => launchCount++, runner);
            adapter.AcceptStoryCompletion();
            yield return null;

            adapter.Teardown();
            yield return null;

            Assert.AreEqual(0, launchCount, "teardown must suppress the late gameplay callback");
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts);
        }
    }
}
