using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public class PresentationTransitionRunnerTests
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

        private PresentationTransitionRunner Build(out CanvasGroup group)
        {
            GameObject go = new GameObject("PresentationTransitionRunnerHost");
            _spawned.Add(go);
            group = go.AddComponent<CanvasGroup>();
            return go.AddComponent<PresentationTransitionRunner>();
        }

        [Test]
        public void EditModeEntry_IsImmediateAndLeavesControlsLive()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group);

            runner.Initialize(group);

            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
            Assert.IsFalse(runner.IsRunningForTests);
        }

        [Test]
        public void ReducedMotionEntryAndExit_AreImmediateAndInvokeHandoffOnce()
        {
            MotionPolicy.ReduceMotion = true;
            PresentationTransitionRunner runner = Build(out CanvasGroup group);
            runner.Initialize(group);

            int callbackCount = 0;
            runner.AnimateOutAndComplete(() => callbackCount++);

            Assert.AreEqual(0f, group.alpha);
            Assert.AreEqual(1, callbackCount);
            Assert.IsFalse(runner.IsRunningForTests);
        }

        [Test]
        public void RevealCanvas_UsesExistingCanvasAndDoesNotCreateAnOverlayBlocker()
        {
            GameObject canvas = new GameObject("HomePageCanvas");
            _spawned.Add(canvas);

            PresentationTransitionRunner.RevealCanvas(canvas);

            Assert.IsNotNull(canvas.GetComponent<CanvasGroup>());
            Assert.IsNotNull(canvas.GetComponent<PresentationTransitionRunner>());
            Assert.IsNull(canvas.transform.Find("PresentationTransitionOverlay"),
                "Transitions must animate the destination CanvasGroup, never add a duplicate overlay.");
        }

        [Test]
        public void EditModeParallaxReveal_IsImmediateAndReturnsLayersToTheirBaseState()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group);
            GameObject layerObject = new GameObject("ParallaxLayer");
            _spawned.Add(layerObject);
            RectTransform layer = layerObject.AddComponent<RectTransform>();
            layer.anchoredPosition = new Vector2(12f, 8f);
            layer.localScale = new Vector3(1.1f, 1.1f, 1f);

            runner.Initialize(group, new[] { layer });

            Assert.AreEqual(1f, group.alpha);
            Assert.AreEqual(new Vector2(12f, 8f), layer.anchoredPosition);
            Assert.AreEqual(new Vector3(1.1f, 1.1f, 1f), layer.localScale);
            Assert.IsFalse(runner.IsRunningForTests);
        }

        [Test]
        public void ReducedMotionParallaxExit_IsStaticAndDoesNotDrift()
        {
            MotionPolicy.ReduceMotion = true;
            PresentationTransitionRunner runner = Build(out CanvasGroup group);
            GameObject layerObject = new GameObject("ReducedMotionParallaxLayer");
            _spawned.Add(layerObject);
            RectTransform layer = layerObject.AddComponent<RectTransform>();
            layer.anchoredPosition = new Vector2(-7f, 4f);
            layer.localScale = Vector3.one;
            runner.Initialize(group, new[] { layer });

            int callbackCount = 0;
            runner.AnimateOutAndComplete(() => callbackCount++);

            Assert.AreEqual(0f, group.alpha);
            Assert.AreEqual(new Vector2(-7f, 4f), layer.anchoredPosition);
            Assert.AreEqual(Vector3.one, layer.localScale);
            Assert.AreEqual(1, callbackCount);
            Assert.IsFalse(runner.IsRunningForTests);
        }

        [Test]
        public void ReturnToCityReveal_UsesExistingHomeCanvasAndRestoresParallaxWithoutOverlay()
        {
            GameObject canvas = new GameObject("HomePageCanvas");
            _spawned.Add(canvas);
            GameObject layerObject = new GameObject("HomeParallaxLayer");
            _spawned.Add(layerObject);
            RectTransform layer = layerObject.AddComponent<RectTransform>();
            layer.anchoredPosition = new Vector2(5f, -3f);

            PresentationTransitionRunner.RevealCanvas(canvas, new[] { layer });

            Assert.AreEqual(1f, canvas.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(new Vector2(5f, -3f), layer.anchoredPosition);
            Assert.IsNull(canvas.transform.Find("PresentationTransitionOverlay"));
        }

        [Test]
        public void CancelAndHide_SuppressesCompletionAndRemovesTheStaleInputBlocker()
        {
            PresentationTransitionRunner runner = Build(out CanvasGroup group);
            runner.Initialize(group);
            int callbackCount = 0;
            runner.AnimateOutAndComplete(() => callbackCount++);

            // EditMode resolves transitions immediately; cancellation must not replay the
            // already-accepted completion while still removing the stale input blocker.
            Assert.AreEqual(1, callbackCount);

            runner.CancelAndHide();

            Assert.AreEqual(1, callbackCount);
            Assert.AreEqual(0f, group.alpha);
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts);
            Assert.IsFalse(runner.IsRunningForTests);
        }
    }
}
