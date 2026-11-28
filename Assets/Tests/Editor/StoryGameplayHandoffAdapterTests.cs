using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class StoryGameplayHandoffAdapterTests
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
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            MotionPolicy.ReduceMotion = _previousReduceMotion;
        }

        private StoryGameplayHandoffAdapter Build(out List<bool> cinematicChoices)
        {
            GameObject host = new GameObject("StoryGameplayHandoffAdapterHost");
            _spawned.Add(host);
            StoryGameplayHandoffAdapter adapter = host.AddComponent<StoryGameplayHandoffAdapter>();
            cinematicChoices = new List<bool>();
            adapter.InitializeForTests(cinematicChoices.Add);
            return adapter;
        }

        [Test]
        public void Completion_LaunchesExistingGameplayEntryOnce_WithOpeningCinematicNormally()
        {
            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);

            adapter.AcceptStoryCompletion();
            adapter.AcceptStoryCompletion();
            adapter.Skip();

            Assert.IsTrue(adapter.CompletionAcceptedForTests);
            Assert.IsTrue(adapter.GameplayLaunchedForTests);
            CollectionAssert.AreEqual(new[] { false }, cinematicChoices,
                "EditMode must use the immediate gameplay handoff and never request a runtime cinematic.");
        }

        [Test]
        public void ReducedMotion_UsesImmediateGameplayEntryWithoutOpeningCinematic()
        {
            MotionPolicy.ReduceMotion = true;
            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);

            adapter.AcceptStoryCompletion();

            CollectionAssert.AreEqual(new[] { false }, cinematicChoices);
            Assert.IsTrue(adapter.GameplayLaunchedForTests);
        }

        [Test]
        public void CanonicalOpeningRequest_UsesExistingVideoAndLogoRouteOnlyInNormalPlayMode()
        {
            MotionPolicy.ReduceMotion = false;
            Assert.IsTrue(StoryGameplayHandoffAdapter.ShouldRequestCanonicalOpeningCinematic(true));
            Assert.IsFalse(StoryGameplayHandoffAdapter.ShouldRequestCanonicalOpeningCinematic(false));

            MotionPolicy.ReduceMotion = true;
            Assert.IsFalse(StoryGameplayHandoffAdapter.ShouldRequestCanonicalOpeningCinematic(true));
        }

        [Test]
        public void Skip_UsesSameHandoff_AndTeardownIgnoresLateCompletion()
        {
            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);

            adapter.Skip();
            adapter.Teardown();
            adapter.AcceptStoryCompletion();

            Assert.IsTrue(adapter.TornDownForTests);
            Assert.IsFalse(adapter.CompletionAcceptedForTests,
                "Teardown must clear the accepted signal rather than retain stale Story state.");
            Assert.IsFalse(adapter.GameplayLaunchedForTests,
                "Teardown must clear the launch marker while late callbacks are ignored.");
            CollectionAssert.AreEqual(new[] { false }, cinematicChoices);
        }

        [Test]
        public void PrepareReplay_RearmsOnlyBeforeLaunch_AndReinitializeSupportsNewRun()
        {
            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);

            Assert.IsTrue(adapter.PrepareReplay());
            adapter.AcceptStoryCompletion();
            Assert.IsFalse(adapter.PrepareReplay(), "A launched handoff must not be replayed into a duplicate battle.");

            adapter.Teardown();
            adapter.InitializeForTests(cinematicChoices.Add);
            adapter.AcceptStoryCompletion();

            CollectionAssert.AreEqual(new[] { false, false }, cinematicChoices);
        }

        [Test]
        public void StoryTransition_CompletesHandoffOnce_AndLeavesNoPendingTransition()
        {
            GameObject transitionHost = new GameObject("StoryTransitionHost");
            _spawned.Add(transitionHost);
            CanvasGroup group = transitionHost.AddComponent<CanvasGroup>();
            PresentationTransitionRunner transition = transitionHost.AddComponent<PresentationTransitionRunner>();
            transition.Initialize(group);

            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);
            adapter.InitializeForTests(cinematicChoices.Add, transition);

            adapter.AcceptStoryCompletion();
            adapter.AcceptStoryCompletion();

            Assert.IsTrue(adapter.GameplayLaunchedForTests);
            Assert.IsFalse(adapter.HandoffInProgressForTests);
            Assert.AreEqual(0f, group.alpha,
                "The accepted Story surface must finish its exit before gameplay is launched.");
            CollectionAssert.AreEqual(new[] { false }, cinematicChoices);
        }

        [Test]
        public void StoryTransition_TeardownCancelsPendingCompletion()
        {
            GameObject transitionHost = new GameObject("StoryTransitionTeardownHost");
            _spawned.Add(transitionHost);
            CanvasGroup group = transitionHost.AddComponent<CanvasGroup>();
            PresentationTransitionRunner transition = transitionHost.AddComponent<PresentationTransitionRunner>();
            transition.Initialize(group);

            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);
            adapter.InitializeForTests(cinematicChoices.Add, transition);
            adapter.Teardown();
            adapter.AcceptStoryCompletion();

            Assert.IsFalse(adapter.HandoffInProgressForTests);
            CollectionAssert.IsEmpty(cinematicChoices);
            Assert.AreEqual(0f, group.alpha,
                "Teardown must hide the stale Story surface without invoking the handoff.");
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts);
        }

        [Test]
        public void Reinitialize_HidesPreviousStorySurface_AndNewRunStillCompletesOnce()
        {
            GameObject transitionHost = new GameObject("StoryTransitionReinitializeHost");
            _spawned.Add(transitionHost);
            CanvasGroup group = transitionHost.AddComponent<CanvasGroup>();
            PresentationTransitionRunner transition = transitionHost.AddComponent<PresentationTransitionRunner>();
            transition.Initialize(group);

            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);
            adapter.InitializeForTests(cinematicChoices.Add, transition);
            adapter.InitializeForTests(cinematicChoices.Add);

            Assert.AreEqual(0f, group.alpha, "Reinitialize must hide the previous Story surface.");
            Assert.IsFalse(group.interactable, "The retired Story surface must not remain interactive.");
            Assert.IsFalse(group.blocksRaycasts, "The retired Story surface must not block the new run.");

            adapter.AcceptStoryCompletion();
            adapter.AcceptStoryCompletion();

            CollectionAssert.AreEqual(new[] { false }, cinematicChoices,
                "The replacement run must complete exactly once through the existing handoff.");
        }

        [Test]
        public void StoryCompleted_UsesOneGateForNaturalSkipReducedMotionAndMissingVideo()
        {
            StoryGameplayHandoffAdapter adapter = Build(out List<bool> cinematicChoices);
            int completed = 0;
            adapter.StoryCompleted += () => completed++;

            adapter.AcceptStoryCompletion();
            adapter.Skip();
            adapter.CompleteForReducedMotion();
            adapter.CompleteForMissingVideo();

            Assert.AreEqual(1, completed);
            CollectionAssert.AreEqual(new[] { false }, cinematicChoices);
        }

        [Test]
        public void StoryCompleted_ReleasesCanvasGroupBeforeNotifying()
        {
            GameObject host = new GameObject("StoryInputSurfaceHost");
            _spawned.Add(host);
            CanvasGroup group = host.AddComponent<CanvasGroup>();
            group.interactable = true;
            group.blocksRaycasts = true;

            GameObject adapterObject = new GameObject("StoryGameplayHandoffAdapterHost");
            _spawned.Add(adapterObject);
            StoryGameplayHandoffAdapter adapter = adapterObject.AddComponent<StoryGameplayHandoffAdapter>();
            bool releasedBeforeEvent = false;
            adapter.Initialize(group, null);
            adapter.StoryCompleted += () => releasedBeforeEvent = !group.interactable && !group.blocksRaycasts;

            adapter.AcceptStoryCompletion();

            Assert.IsTrue(releasedBeforeEvent);
        }

        [Test]
        public void LegacyCompatibilityCallback_AlsoRunsAfterInputRelease()
        {
            GameObject host = new GameObject("StoryLegacyInputSurfaceHost");
            _spawned.Add(host);
            CanvasGroup group = host.AddComponent<CanvasGroup>();
            group.interactable = true;
            group.blocksRaycasts = true;

            GameObject adapterObject = new GameObject("StoryGameplayHandoffAdapterHost");
            _spawned.Add(adapterObject);
            StoryGameplayHandoffAdapter adapter = adapterObject.AddComponent<StoryGameplayHandoffAdapter>();
            bool releasedBeforeLegacyCallback = false;
            adapter.Initialize(group, () =>
                releasedBeforeLegacyCallback = !group.interactable && !group.blocksRaycasts);

            adapter.AcceptStoryCompletion();

            Assert.IsTrue(releasedBeforeLegacyCallback,
                "Compatibility callbacks must not receive ownership while the Story surface still blocks input.");
        }

        [Test]
        public void StoryCompleted_TeardownBlocksLateCompletion()
        {
            StoryGameplayHandoffAdapter adapter = Build(out _);
            int completed = 0;
            adapter.StoryCompleted += () => completed++;
            adapter.Teardown();

            adapter.AcceptStoryCompletion();
            adapter.Skip();
            adapter.CompleteForReducedMotion();
            adapter.CompleteForMissingVideo();

            Assert.AreEqual(0, completed);
        }
    }
}
