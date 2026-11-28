using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// Real EventSystem raycasts against the Story surface in Play Mode (the real PlaySequence path):
    /// the modal blocker keeps a live Home/Battle stand-in underneath from receiving any input while the
    /// Story is active, AdvanceRegion and Skip stay the tappable owners above it, and the moment the
    /// sequence completes - before the deferred Destroy - input is handed straight back.
    /// </summary>
    public sealed class StoryOverlayInputPlayModeTests
    {
        private string _saveDir;
        private GameObject _below;
        private GameObject _eventSystem;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDStoryInputPlay_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") UnityEngine.Object.Destroy(go);
            if (_below != null) UnityEngine.Object.Destroy(_below);
            if (_eventSystem != null) UnityEngine.Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static StorySequence TwoLines()
        {
            var seq = new StorySequence("play_input", "PlayInput");
            var speaker = new StorySpeaker("s1", "Captain Thorne", null);
            seq.lines.Add(new DialogueLine(speaker, "Hold the line."));
            seq.lines.Add(new DialogueLine(speaker, "Now, forward."));
            return seq;
        }

        private static GameObject TopHit(Vector2 screen)
        {
            var data = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static Vector2 ScreenCenterOf(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

        private static bool IsOrIsUnder(GameObject hit, Transform owner) => hit != null && (hit.transform == owner || hit.transform.IsChildOf(owner));

        /// <summary>Home/Battle stand-in: a full-screen live button on a lower canvas.</summary>
        private Button BuildUnderlyingScreen(Action onClick)
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("StoryProofEventSystem", typeof(EventSystem));
            _below = new GameObject("HomeProbeCanvas", typeof(Canvas), typeof(GraphicRaycaster));
            _below.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _below.GetComponent<Canvas>().sortingOrder = 5;
            var probe = new GameObject("HomeProbeButton", typeof(RectTransform), typeof(Image), typeof(Button));
            probe.transform.SetParent(_below.transform, false);
            UISharedFoundation_Stretch((RectTransform)probe.transform);
            probe.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            var b = probe.GetComponent<Button>();
            b.onClick.AddListener(() => onClick());
            return b;
        }

        private static void UISharedFoundation_Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator StoryActive_BlocksTheUnderlyingScreen_AdvanceAndSkipStayTappable_AndInputReturnsAtCompletion()
        {
            int underClicks = 0, completions = 0;
            BuildUnderlyingScreen(() => underClicks++);

            StoryOverlayPresenter.PlaySequence(TwoLines(), () => completions++);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            GameObject host = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(host, "PlaySequence must build the real Story surface in Play Mode.");
            Transform canvas = host.transform.Find("StoryCanvas");
            Transform blocker = canvas.Find(StoryOverlayPresenter.InputBlockerName);
            Transform advance = canvas.Find(StoryOverlayPresenter.AdvanceRegionName);
            Transform skip = canvas.Find("Btn_Skip");

            // 1. A tap anywhere outside the panel and Skip lands on the blocker, never on the screen underneath.
            Vector2 free = new Vector2(Screen.width * 0.15f, Screen.height * 0.6f);
            GameObject freeHit = TopHit(free);
            Assert.IsNotNull(freeHit);
            Assert.AreEqual(StoryOverlayPresenter.InputBlockerName, freeHit.name, "The blocker owns free-area taps while Story is active.");
            ExecuteEvents.Execute(freeHit, new PointerEventData(EventSystem.current) { position = free }, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(0, underClicks, "Home/Battle underneath must receive no input while Story is active.");

            // 2. The panel area is owned by AdvanceRegion (not the blocker, not the visual-only panel).
            GameObject panelHit = TopHit(ScreenCenterOf((RectTransform)advance));
            Assert.IsTrue(IsOrIsUnder(panelHit, advance), "AdvanceRegion is the only dialogue advance target; got " + (panelHit != null ? panelHit.name : "null"));
            Assert.IsNull(canvas.Find("DialoguePanel").GetComponent<Button>());

            // 3. Skip is above the blocker and tappable.
            GameObject skipHit = TopHit(ScreenCenterOf((RectTransform)skip));
            Assert.IsTrue(IsOrIsUnder(skipHit, skip), "Skip must sit above the blocker; got " + (skipHit != null ? skipHit.name : "null"));

            // 4. Advance once through the real hit target, then complete via the advance region again.
            var ped = new PointerEventData(EventSystem.current) { position = ScreenCenterOf((RectTransform)advance) };
            ExecuteEvents.ExecuteHierarchy(panelHit, ped, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(0, completions);
            Assert.AreEqual("Now, forward.", canvas.Find("DialoguePanel/DialogueContentText").GetComponent<Text>().text);
            Assert.AreEqual(0, underClicks);

            ExecuteEvents.ExecuteHierarchy(TopHit(ScreenCenterOf((RectTransform)advance)), ped, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(1, completions, "Completion fires exactly once.");

            // 5. Same frame as completion (Destroy is deferred): the surface must already be inert.
            Assert.IsFalse(canvas.gameObject.activeInHierarchy, "The Story canvas is hidden the moment it completes.");
            GameObject after = TopHit(free);
            Assert.IsNotNull(after);
            Assert.AreEqual("HomeProbeButton", after.name, "A handoff/Continue control underneath is not blocked by a finished Story.");

            yield return null;
            yield return null;
            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "The Story host is destroyed after completion.");
            Assert.AreEqual(1, completions);
        }

        [UnityTest]
        public IEnumerator Skip_IsTappableThroughARealRaycast_CompletesOnce_AndReleasesInput()
        {
            int underClicks = 0, completions = 0;
            BuildUnderlyingScreen(() => underClicks++);
            StoryOverlayPresenter.PlaySequence(TwoLines(), () => completions++);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            Transform canvas = GameObject.Find("StoryOverlayHost").transform.Find("StoryCanvas");
            Transform skip = canvas.Find("Btn_Skip");
            Vector2 pos = ScreenCenterOf((RectTransform)skip);
            GameObject hit = TopHit(pos);
            Assert.IsTrue(IsOrIsUnder(hit, skip), "Skip must be the top hit at its own position.");

            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = pos }, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(1, completions);
            Assert.AreEqual(0, underClicks, "Skipping must not also tap the screen underneath.");

            GameObject after = TopHit(pos);
            Assert.IsNotNull(after);
            Assert.AreEqual("HomeProbeButton", after.name, "Input is handed back immediately after Skip.");

            yield return null;
            yield return null;
            Assert.AreEqual(1, completions, "No second completion after teardown.");
        }
    }
}
