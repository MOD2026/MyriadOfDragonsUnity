using System.Linq;
using MyriadOfDragons.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Story input ownership: DialoguePanel is visual-only; the only raycast owners are one transparent
    /// full-screen blocker (no callbacks, beneath everything interactive), the advance region (panel-sized,
    /// the only dialogue advance target) and Skip. Skip stays above the blocker and the advance region,
    /// completion/teardown disables the blocker and raycaster, and authored copy / speaker fallback /
    /// exactly-once completion are untouched.
    /// </summary>
    public class StoryOverlayInputOwnershipTests
    {
        private StoryOverlayPresenter _overlay;

        [TearDown]
        public void TearDown()
        {
            if (_overlay != null) Object.DestroyImmediate(_overlay.gameObject);
            StoryOverlayPresenter.ResetTestHooks();
        }

        private static StorySequence TwoLines()
        {
            var seq = new StorySequence("input_test", "Input");
            var speaker = new StorySpeaker("s1", "Captain Thorne", null);
            seq.lines.Add(new DialogueLine(speaker, "Hold the line."));
            seq.lines.Add(new DialogueLine(speaker, "Now, forward."));
            return seq;
        }

        private Transform Canvas(int[] calls = null)
        {
            _overlay = StoryOverlayPresenter.CreateForTests(TwoLines(), () => { if (calls != null) calls[0]++; });
            return _overlay.transform.Find("StoryCanvas");
        }

        private static string Shown(Transform canvas) =>
            canvas.Find("DialoguePanel/DialogueContentText").GetComponent<Text>().text;

        [Test]
        public void DialoguePanel_IsVisualOnly_NoButtonNoRaycast()
        {
            Transform canvas = Canvas();
            Transform panel = canvas.Find("DialoguePanel");
            Assert.IsNotNull(panel);
            Assert.IsNull(panel.GetComponent<Button>(), "The 1400x260 panel must not own a Button.");
            Assert.IsFalse(panel.GetComponent<Image>().raycastTarget, "The panel is decoration.");
            Assert.AreEqual(0f, panel.GetComponent<Image>().color.a, 1e-5f,
                "DialoguePanel must remain transparent; the backdrop owns the visible speech frame.");
            Assert.IsFalse(canvas.Find("StoryBackdrop").GetComponent<Image>().raycastTarget, "The backdrop is art.");
        }

        [Test]
        public void Blocker_IsOneTransparentFullScreenLayer_WithNoCallbacks_BeneathAdvanceRegionAndSkip()
        {
            Transform canvas = Canvas();
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == StoryOverlayPresenter.InputBlockerName));
            Transform blocker = canvas.Find(StoryOverlayPresenter.InputBlockerName);
            var rect = (RectTransform)blocker;
            Assert.AreEqual(Vector2.zero, rect.anchorMin);
            Assert.AreEqual(Vector2.one, rect.anchorMax);
            Assert.AreEqual(Vector2.zero, rect.sizeDelta);

            Image img = blocker.GetComponent<Image>();
            Assert.IsTrue(img.raycastTarget, "The blocker owns the raycast so nothing underneath receives input.");
            Assert.AreEqual(0f, img.color.a, 1e-5f, "The blocker draws nothing.");
            Assert.IsNull(img.sprite);
            Assert.IsFalse(blocker.GetComponent<CanvasRenderer>().cullTransparentMesh,
                "uGUI skips culled (fully transparent) graphics when raycasting.");
            Assert.IsNull(blocker.GetComponent<Selectable>(), "The blocker owns no button behavior.");
            Assert.AreEqual(0, blocker.childCount);

            int blockerIndex = blocker.GetSiblingIndex();
            Assert.Less(blockerIndex, canvas.Find("DialoguePanel").GetSiblingIndex());
            Assert.Less(blockerIndex, canvas.Find(StoryOverlayPresenter.AdvanceRegionName).GetSiblingIndex());
            Assert.Less(blockerIndex, canvas.Find("Btn_Skip").GetSiblingIndex(), "Skip stays above the blocker.");
            Assert.Greater(blockerIndex, canvas.Find("StoryBackdrop").GetSiblingIndex(), "Blocker sits just above the art.");
        }

        [Test]
        public void Story_IsModal_TheBlockerOwnsTheRaycastAboveTheScreenUnderneath()
        {
            // A live control on a lower canvas (Home/Battle stand-in), fully covered by the story canvas.
            var below = new GameObject("BelowCanvas", typeof(Canvas), typeof(GraphicRaycaster));
            below.GetComponent<Canvas>().sortingOrder = 5;
            var underButton = new GameObject("UnderButton", typeof(RectTransform), typeof(Image), typeof(Button));
            underButton.transform.SetParent(below.transform, false);
            try
            {
                Transform canvas = Canvas();
                Assert.AreEqual(StoryOverlayPresenter.StoryCanvasSortingOrder, canvas.GetComponent<Canvas>().sortingOrder);
                Assert.Greater(canvas.GetComponent<Canvas>().sortingOrder, 100,
                    "Story must render strictly above GameBootstrap's battle canvas (100), not tie with it.");
                Assert.IsTrue(canvas.Find(StoryOverlayPresenter.InputBlockerName).GetComponent<Image>().raycastTarget);
                Assert.IsTrue(underButton.GetComponent<Button>().interactable, "Setup: the underlying control is live.");
                Assert.IsTrue(canvas.GetComponent<GraphicRaycaster>().enabled, "The Story raycaster is active while the Story is.");
            }
            finally
            {
                Object.DestroyImmediate(below);
            }
        }

        [Test]
        public void OnlyTheBlockerAdvanceRegionAndSkip_OwnRaycasts()
        {
            Transform canvas = Canvas();
            Graphic[] owners = canvas.GetComponentsInChildren<Graphic>(true)
                .Where(g => g.raycastTarget && g.GetComponentInParent<Selectable>(true) == null).ToArray();
            CollectionAssert.AreEqual(new[] { StoryOverlayPresenter.InputBlockerName }, owners.Select(o => o.name).ToArray(),
                "The blocker is the only non-control raycast owner; no decorative graphic may intercept.");

            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            // Continue is the transparent control over the backdrop's own CONTINUE plate: the one visible Continue is the functional one.
            CollectionAssert.AreEquivalent(new[] { StoryOverlayPresenter.AdvanceRegionName, "Btn_Skip", "Btn_Auto" },
                buttons.Select(b => b.name).ToArray());
            Assert.IsNotNull(canvas.Find(StoryOverlayPresenter.InputBlockerName), "The transparent blocker owns the non-control raycast.");
            foreach (Button b in buttons)
                Assert.IsTrue(b.targetGraphic.raycastTarget, b.name + " must own its raycast.");
            Assert.Greater(canvas.Find("Btn_Skip").GetSiblingIndex(), canvas.Find(StoryOverlayPresenter.AdvanceRegionName).GetSiblingIndex());
            Assert.Greater(canvas.Find("Btn_Auto").GetSiblingIndex(), canvas.Find(StoryOverlayPresenter.AdvanceRegionName).GetSiblingIndex());
        }

        [Test]
        public void AdvanceRegion_MatchesThePanelRect_IsTransparent_AndSitsBelowSkip()
        {
            Transform canvas = Canvas();
            var panel = (RectTransform)canvas.Find("DialoguePanel");
            var region = (RectTransform)canvas.Find(StoryOverlayPresenter.AdvanceRegionName);
            Assert.AreEqual(panel.anchorMin, region.anchorMin);
            Assert.AreEqual(panel.anchorMax, region.anchorMax);
            Assert.AreEqual(panel.sizeDelta, region.sizeDelta);
            Assert.AreEqual(panel.anchoredPosition, region.anchoredPosition);
            Assert.AreEqual(0f, region.GetComponent<Image>().color.a, 1e-5f, "The region draws nothing.");
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == StoryOverlayPresenter.AdvanceRegionName));

            Transform skip = canvas.Find("Btn_Skip");
            Assert.Greater(skip.GetSiblingIndex(), region.GetSiblingIndex(), "Skip must be drawn (and hit) above the advance region.");
            Assert.AreEqual("SKIP", skip.Find("KitLabel").GetComponent<Text>().text);
            Assert.IsTrue(skip.GetComponent<Button>().interactable);
        }

        [Test]
        public void TappingTheAdvanceRegion_AdvancesThenCompletesOnce_WithAuthoredCopyIntact()
        {
            var calls = new[] { 0 };
            Transform canvas = Canvas(calls);
            Button region = canvas.Find(StoryOverlayPresenter.AdvanceRegionName).GetComponent<Button>();

            Assert.AreEqual("Hold the line.", Shown(canvas));
            Assert.AreEqual("Captain Thorne", canvas.Find("DialoguePanel/SpeakerNameText").GetComponent<Text>().text);
            region.onClick.Invoke();
            Assert.AreEqual("Now, forward.", Shown(canvas));
            Assert.AreEqual(0, calls[0]);
            region.onClick.Invoke();
            Assert.AreEqual(1, calls[0], "Completion fires exactly once.");
            region.onClick.Invoke();
            Assert.AreEqual(1, calls[0], "Further taps never re-fire completion.");
        }

        [Test]
        public void Skip_StillCompletesOnce_AndSpeakerFallbackIsUnchanged()
        {
            var calls = new[] { 0 };
            Transform canvas = Canvas(calls);
            canvas.Find("Btn_Skip").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, calls[0]);
            Assert.IsTrue(_overlay == null || _overlay.IsCompletedForTests);
            Assert.AreEqual("A voice speaks. Tap to continue.", StoryOverlayPresenter.SpeakerFallbackText);
        }

        [Test]
        public void CompletedSurface_HandsInputBack_NoLiveRaycastSurvives()
        {
            Transform canvas = Canvas();
            GameObject canvasObj = canvas.gameObject;
            Assert.IsTrue(canvas.Find(StoryOverlayPresenter.InputBlockerName).GetComponent<Image>().raycastTarget);
            _overlay.SkipForTests();

            // EditMode destroys immediately; the contract is that nothing raycast-capable is left behind.
            Assert.IsTrue(canvasObj == null, "The Story canvas is gone once the sequence completes.");
            Assert.AreEqual(0, Object.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None)
                .Count(r => r != null && r.gameObject.name == "StoryCanvas"));
            Assert.AreEqual(0, Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Count(i => i != null && i.name == StoryOverlayPresenter.InputBlockerName && i.raycastTarget),
                "No live blocker survives completion.");
        }

        [Test]
        public void Teardown_ReleasesTheBlockerAndRaycasterBeforeTheDeferredDestroy()
        {
            // Play Mode's Destroy is deferred and EditMode cannot observe the gap, so pin the ordering on the
            // presenter source: ReleaseInput (blocker off, raycaster off, canvas hidden) runs before Destroy.
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Scripts/Story/StoryOverlayPresenter.cs"));
            int end = source.IndexOf("private void EndSequence()", System.StringComparison.Ordinal);
            Assert.Greater(end, 0);
            string body = source.Substring(end);
            int release = body.IndexOf("ReleaseInput();", System.StringComparison.Ordinal);
            int destroy = body.IndexOf("Destroy(gameObject)", System.StringComparison.Ordinal);
            Assert.Greater(release, 0);
            Assert.Greater(destroy, release, "The blocker/raycaster must be disabled before the deferred Destroy.");

            int releaseDef = source.IndexOf("private void ReleaseInput()", System.StringComparison.Ordinal);
            string releaseBody = source.Substring(releaseDef, 900);
            StringAssert.Contains("InputBlockerName", releaseBody);
            StringAssert.Contains("raycaster.enabled = false", releaseBody);
            StringAssert.Contains("SetActive(false)", releaseBody);
        }

        [Test]
        public void Reopen_LeavesExactlyOneStoryCanvasAndOneAdvanceRegion()
        {
            Transform first = Canvas();
            Assert.IsNotNull(first);
            Object.DestroyImmediate(_overlay.gameObject);
            Transform second = Canvas();
            Assert.AreEqual(1, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Count(c => c != null && c.name == "StoryCanvas"));
            Assert.AreEqual(1, second.Cast<Transform>().Count(t => t.name == StoryOverlayPresenter.AdvanceRegionName));
            Assert.AreEqual(1, second.Cast<Transform>().Count(t => t.name == StoryOverlayPresenter.InputBlockerName));
        }

        [Test]
        public void EmptySequence_StillCompletesImmediately_WithoutABuiltSurface()
        {
            int calls = 0;
            StoryOverlayPresenter.PlaySequence(new StorySequence("empty", "Empty"), () => calls++);
            Assert.AreEqual(1, calls);
            Assert.IsNull(GameObject.Find("StoryOverlayHost"));
        }
    }
}
