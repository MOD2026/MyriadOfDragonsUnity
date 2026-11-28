using MyriadOfDragons.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Story-to-gameplay handoff lifecycle: the completion callback (e.g. Campaign's
    /// AttemptLaunch) must fire exactly once whether the sequence ends by its last line or by
    /// SKIP, never after the overlay is torn down, and authored copy / speaker fallback must be
    /// untouched. The overlay has no animation or tween of its own, so reduced motion has nothing
    /// to suppress; the tests pin that it builds no Animator.
    /// </summary>
    public class StoryOverlayHandoffLifecycleTests
    {
        private StoryOverlayPresenter _overlay;

        [TearDown]
        public void TearDown()
        {
            if (_overlay != null) Object.DestroyImmediate(_overlay.gameObject);
            StoryOverlayPresenter.ResetTestHooks();
        }

        private static StorySequence TwoLines(bool withSpeaker = true)
        {
            var seq = new StorySequence("handoff_test", "Handoff");
            var speaker = withSpeaker ? new StorySpeaker("s1", "Captain Thorne", null) : null;
            seq.lines.Add(new DialogueLine(speaker, "Hold the line."));
            seq.lines.Add(new DialogueLine(speaker, "Now, forward."));
            return seq;
        }

        private static Text Find(StoryOverlayPresenter o, string textContains)
        {
            foreach (Text t in o.GetComponentsInChildren<Text>(true))
                if (t.text != null && t.text.Contains(textContains)) return t;
            return null;
        }

        [Test]
        public void CompletingTheLastLine_FiresTheHandoffCallbackExactlyOnce()
        {
            int calls = 0;
            _overlay = StoryOverlayPresenter.CreateForTests(TwoLines(), () => calls++);
            Assert.AreEqual(0, calls);
            _overlay.AdvanceForTests();
            Assert.AreEqual(0, calls, "Must not complete before the last line has been read.");
            _overlay.AdvanceForTests();
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void SkipThenFurtherInput_NeverFiresTheCallbackAgain()
        {
            int calls = 0;
            StoryOverlayPresenter o = StoryOverlayPresenter.CreateForTests(TwoLines(), () => calls++);
            _overlay = o;
            o.SkipForTests();
            // Play Mode's Destroy is deferred, so the overlay stays live for the rest of the frame;
            // EditMode DestroyImmediate removes the host but the managed instance and its
            // 'completed' flag persist, so repeated input reaches the same guard.
            o.SkipForTests();
            o.AdvanceForTests();
            o.AdvanceForTests();
            Assert.AreEqual(1, calls, "SKIP followed by more input must not launch a second time.");
            Assert.IsTrue(o.IsCompletedForTests);
        }

        [Test]
        public void AuthoredCopy_AndSpeakerFallback_AreShownUnchanged()
        {
            _overlay = StoryOverlayPresenter.CreateForTests(TwoLines(), null);
            Assert.IsNotNull(Find(_overlay, "Hold the line."));
            Assert.IsNotNull(Find(_overlay, "Captain Thorne"));
            _overlay.AdvanceForTests();
            Assert.IsNotNull(Find(_overlay, "Now, forward."));

            Object.DestroyImmediate(_overlay.gameObject);
            _overlay = StoryOverlayPresenter.CreateForTests(TwoLines(withSpeaker: false), null);
            Assert.IsNotNull(Find(_overlay, StoryOverlayPresenter.SpeakerFallbackText),
                "A line with no speaker shows the approved canonical fallback text.");
            Assert.AreEqual("A voice speaks. Tap to continue.", StoryOverlayPresenter.SpeakerFallbackText);
        }

        [Test]
        public void ExternalTeardown_BeforeCompletion_NeverFiresTheCallback()
        {
            int calls = 0;
            StoryOverlayPresenter o = StoryOverlayPresenter.CreateForTests(TwoLines(), () => calls++);
            Object.DestroyImmediate(o.gameObject);
            Assert.AreEqual(0, calls, "A torn-down overlay must never launch gameplay.");
        }

        [Test]
        public void EmptySequence_CompletesImmediately_WithoutBuildingAnOverlay()
        {
            int calls = 0;
            StoryOverlayPresenter.PlaySequence(new StorySequence("empty", "Empty"), () => calls++);
            Assert.AreEqual(1, calls);
            Assert.IsNull(GameObject.Find("StoryOverlayHost"));
        }

        [Test]
        public void Overlay_HasNoAnimatorOrTween_SoReducedMotionHasNothingToSuppress()
        {
            _overlay = StoryOverlayPresenter.CreateForTests(TwoLines(), null);
            Assert.AreEqual(0, _overlay.GetComponentsInChildren<Animator>(true).Length);
        }

        [Test]
        public void TutorialOpening_UsesCanonicalClipKeys_AndExplicitBridgeGate()
        {
            Assert.AreEqual(
                "Cinematics/Chapter1/Opening/Chapter1GameplayOpening",
                StoryOverlayPresenter.TutorialOpeningGameplayClipResourcePath);
            Assert.AreEqual(
                "Cinematics/Chapter1/Opening/Chapter1OptionalBridge",
                StoryOverlayPresenter.TutorialOpeningBridgeClipResourcePath);

            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(
                Application.dataPath, "Scripts/Story/StoryOverlayPresenter.cs"));
            StringAssert.DoesNotContain("chapter1_opening_v1", source);

            int completion = source.IndexOf("private void OnTutorialPreludeClipComplete", System.StringComparison.Ordinal);
            int completionEnd = source.IndexOf("private void BeginTutorialBridge", completion, System.StringComparison.Ordinal);
            Assert.Greater(completion, 0);
            Assert.Greater(completionEnd, completion);
            string completionBody = source.Substring(completion, completionEnd - completion);
            StringAssert.DoesNotContain("Prepare();", completionBody,
                "Clip completion must expose a live Story beat; Continue owns the next clip trigger.");
        }
    }
}
