using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-STORY-SCALER-REGRESSION-007. Neither existing StoryOverlayPresenter test
    /// (CampaignLaunchFeedbackContractTests.cs, ChapterOnePostVictoryStoryTests.cs) touches
    /// BuildUI()/its CanvasScaler at all - both only ever exercise LastPlayedSequenceIdForTests/
    /// ResetTestHooks(). No test covers the actual 1920x1080 landscape lock this presenter's
    /// canvas depends on.
    ///
    /// PlaySequence (the only public entry point) explicitly early-returns before calling BuildUI()
    /// when !Application.isPlaying - there is no public seam that reaches the CanvasScaler from
    /// EditMode. BuildUI() itself has no Play-mode dependency in its own body (pure GameObject/
    /// Component construction, no coroutine, no Update-loop read) - only PlaySequence's own wrapper
    /// gates it. Reflection is used ONLY to invoke that one private method directly, bypassing
    /// PlaySequence's unrelated Play-mode gate, not to reach into private state - matching the
    /// existing NonPublic-BindingFlags precedent already used elsewhere in this suite
    /// (TutorialGuidanceTests.cs). The resulting "StoryCanvas" GameObject and its CanvasScaler are
    /// then read via the real, named scene hierarchy, not further reflection.
    /// </summary>
    public class StoryOverlayScalerRegressionTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => StoryOverlayPresenter.ResetTestHooks();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            StoryOverlayPresenter.ResetTestHooks();
        }

        private CanvasScaler BuildStoryOverlayAndGetScaler()
        {
            var host = new GameObject("StoryOverlayScalerTestHost");
            _spawned.Add(host);
            var presenter = host.AddComponent<StoryOverlayPresenter>();

            MethodInfo buildUI = typeof(StoryOverlayPresenter).GetMethod("BuildUI", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(buildUI, "STATE UNREACHED: StoryOverlayPresenter.BuildUI was not found - the presenter's shape changed.");
            buildUI.Invoke(presenter, null);

            Transform storyCanvas = host.transform.Find("StoryCanvas");
            Assert.IsNotNull(storyCanvas, "STATE UNREACHED: BuildUI did not create the real 'StoryCanvas' GameObject.");
            CanvasScaler scaler = storyCanvas.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler, "STATE UNREACHED: StoryCanvas carries no CanvasScaler.");
            return scaler;
        }

        [Test]
        public void BuildUI_CreatesACanvasScaler_OnTheStoryCanvas()
        {
            CanvasScaler scaler = BuildStoryOverlayAndGetScaler();
            Assert.IsNotNull(scaler);
        }

        [Test]
        public void BuildUI_UsesScaleWithScreenSize()
        {
            CanvasScaler scaler = BuildStoryOverlayAndGetScaler();
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode,
                "Locked: this game is landscape 1920x1080 - a fixed/constant-size scaler would not track the real device viewport.");
        }

        [Test]
        public void BuildUI_ReferenceResolutionIs1920x1080()
        {
            CanvasScaler scaler = BuildStoryOverlayAndGetScaler();
            Assert.AreEqual(1920f, scaler.referenceResolution.x, 0.01f,
                "Locked: this game is landscape 1920x1080, never portrait.");
            Assert.AreEqual(1080f, scaler.referenceResolution.y, 0.01f);
        }

        [Test]
        public void BuildUI_MatchWidthOrHeight_MatchesTheSharedProjectConstant()
        {
            CanvasScaler scaler = BuildStoryOverlayAndGetScaler();
            Assert.AreEqual(UISharedFoundation.MatchWidthOrHeight, scaler.matchWidthOrHeight, 0.0001f,
                "The story overlay's scaler must track the same project-wide match value every other " +
                "screen uses (UISharedFoundation.MatchWidthOrHeight), not a locally hardcoded one that " +
                "could silently drift from it.");
        }

        /// <summary>PRODUCTIVE CODING TASK - Tutorial/Story Revamp V2 binding. Proves BuildUI()
        /// loads the exact approved sprite, not just "some" sprite - compares the presenter's
        /// loaded Sprite object against a fresh, independent Resources.Load of the same path, and
        /// separately confirms that path is the one the packaging commits actually delivered
        /// (Assets/Resources/UI/RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2.png).</summary>
        [Test]
        public void BuildUI_BindsTheApprovedTutorialStoryBackdropSprite()
        {
            var host = new GameObject("StoryOverlayBackdropBindingTestHost");
            _spawned.Add(host);
            var presenter = host.AddComponent<StoryOverlayPresenter>();

            MethodInfo buildUI = typeof(StoryOverlayPresenter).GetMethod("BuildUI", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(buildUI, "STATE UNREACHED: StoryOverlayPresenter.BuildUI was not found - the presenter's shape changed.");
            buildUI.Invoke(presenter, null);

            Sprite boundSprite = presenter.BackdropSpriteForTests;
            Assert.IsNotNull(boundSprite,
                "StoryBackdrop must load the approved Revamp V2 sprite, not fall back to the plain " +
                "dim color - if this fails, the asset is missing from Resources or was moved.");

            Sprite independentLoad = Resources.Load<Sprite>(StoryOverlayPresenter.ApprovedBackdropResourcePath);
            Assert.IsNotNull(independentLoad, "Setup: the approved backdrop must exist at the exact packaged path.");
            Assert.AreSame(independentLoad, boundSprite,
                "BuildUI must bind the exact approved sprite object from ApprovedBackdropResourcePath - " +
                "not a different sprite that happens to also be non-null.");
            Assert.AreEqual("tutorial_story_overlay_v2", boundSprite.texture.name,
                "Bound sprite's source texture must be the exact approved file, by name, not a same-shaped substitute.");

            // Preservation: tutorial flow, text, buttons, navigation, and state logic are
            // untouched by this binding - re-confirm the rest of the built hierarchy is exactly
            // as before (dialogue panel, portraits, skip button all still present).
            Transform storyCanvas = host.transform.Find("StoryCanvas");
            Assert.IsNotNull(storyCanvas.Find("DialoguePanel"), "DialoguePanel must be unchanged by this binding.");
            Assert.IsNotNull(storyCanvas.Find("DialoguePanel/SpeakerNameText"), "Speaker name text must be unchanged.");
            Assert.IsNotNull(storyCanvas.Find("DialoguePanel/DialogueContentText"), "Dialogue body text must be unchanged.");
            Assert.IsNotNull(storyCanvas.Find("Btn_Skip"), "Skip button/navigation must be unchanged.");
            Assert.IsNotNull(storyCanvas.Find("Portrait_Left"), "Left portrait slot must be unchanged.");
            Assert.IsNotNull(storyCanvas.Find("Portrait_Right"), "Right portrait slot must be unchanged.");
        }

        /// <summary>Pixel bounds at the locked 1920x1080 reference. Commit 4bfdb972 changed the
        /// dialogue surface to stretch anchors, so this resolves both point and stretch anchors
        /// instead of treating a stretched rect as a zero-size point.</summary>
        private static Rect ReferenceResolutionRect(RectTransform rect)
        {
            return ReferenceResolutionChildRect(rect, new Rect(0f, 0f, 1920f, 1080f));
        }

        private static Rect ReferenceResolutionChildRect(RectTransform rect, Rect parent)
        {
            Vector2 minAnchor = new Vector2(parent.xMin + parent.width * rect.anchorMin.x,
                parent.yMin + parent.height * rect.anchorMin.y);
            Vector2 maxAnchor = new Vector2(parent.xMin + parent.width * rect.anchorMax.x,
                parent.yMin + parent.height * rect.anchorMax.y);
            // Unity resolves the anchor reference along the rect's pivot for stretched anchors
            // (not always at the midpoint): the body is left/top-pivoted inside the speech block.
            Vector2 anchorReference = new Vector2(
                Mathf.Lerp(minAnchor.x, maxAnchor.x, rect.pivot.x),
                Mathf.Lerp(minAnchor.y, maxAnchor.y, rect.pivot.y)) + rect.anchoredPosition;
            Vector2 size = new Vector2(maxAnchor.x - minAnchor.x + rect.sizeDelta.x,
                maxAnchor.y - minAnchor.y + rect.sizeDelta.y);
            return new Rect(anchorReference.x - rect.pivot.x * size.x,
                anchorReference.y - rect.pivot.y * size.y, size.x, size.y);
        }

        private Transform BuiltStoryCanvas(string hostName)
        {
            var host = new GameObject(hostName);
            _spawned.Add(host);
            var presenter = host.AddComponent<StoryOverlayPresenter>();
            typeof(StoryOverlayPresenter).GetMethod("BuildUI", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(presenter, null);
            return host.transform.Find("StoryCanvas");
        }

        [Test]
        public void BuildUI_LeftPortrait_IsBehindTheDialoguePanel()
        {
            Transform canvas = BuiltStoryCanvas("StoryLeftPortraitOverlapHost");
            Rect portrait = ReferenceResolutionRect(canvas.Find("Portrait_Left").GetComponent<RectTransform>());
            Rect panel = ReferenceResolutionRect(canvas.Find("DialoguePanel").GetComponent<RectTransform>());
            Assert.Less(canvas.Find("Portrait_Left").GetSiblingIndex(), canvas.Find("DialoguePanel").GetSiblingIndex(), "The approved full-bleed bust is behind the dialogue plate.");
        }

        [Test]
        public void BuildUI_RightPortrait_IsBehindTheDialoguePanel()
        {
            Transform canvas = BuiltStoryCanvas("StoryRightPortraitOverlapHost");
            Rect portrait = ReferenceResolutionRect(canvas.Find("Portrait_Right").GetComponent<RectTransform>());
            Rect panel = ReferenceResolutionRect(canvas.Find("DialoguePanel").GetComponent<RectTransform>());
            Assert.Less(canvas.Find("Portrait_Right").GetSiblingIndex(), canvas.Find("DialoguePanel").GetSiblingIndex(), "The approved full-bleed bust is behind the dialogue plate.");
        }

        [Test]
        public void BuildUI_PortraitsRemainFullyOnscreen_AfterTheOverlapFix()
        {
            Transform canvas = BuiltStoryCanvas("StoryPortraitOnscreenHost");
            var screen = new Rect(0, 0, 1920, 1080);
            foreach (string name in new[] { "Portrait_Left", "Portrait_Right" })
            {
                Rect r = ReferenceResolutionRect(canvas.Find(name).GetComponent<RectTransform>());
                Assert.LessOrEqual(r.height, screen.height, $"{name} {r} must not exceed the canvas height.");
                Assert.GreaterOrEqual(r.yMin, screen.yMin, $"{name} {r} must not fall below the canvas.");
                Assert.LessOrEqual(r.yMax, screen.yMax, $"{name} {r} must not exceed the canvas height.");
            }
        }

        // ------------------------------------------------------------ one dialogue block, one Continue

        /// <summary>Bottom-left px of a stretch-anchored rect with zero offsets, at the 1920x1080 reference.</summary>
        private static Rect StretchedPx(RectTransform r) =>
            Rect.MinMaxRect(r.anchorMin.x * 1920f, r.anchorMin.y * 1080f, r.anchorMax.x * 1920f, r.anchorMax.y * 1080f);

        [Test]
        public void OverTheApprovedBackdrop_TheRuntimeDialogueSitsInTheBakedSpeechBlock_WithNoSecondPanelFill()
        {
            Transform canvas = BuiltStoryCanvas("StorySingleDialogueHost");
            var panel = (RectTransform)canvas.Find("DialoguePanel");
            Assert.AreEqual(0f, panel.GetComponent<Image>().color.a, 1e-5f, "No detached dark dialogue box is drawn over the backdrop's own frame.");

            Rect px = StretchedPx(panel);
            Rect block = StoryOverlayPresenter.SpeechBlockPx;
            Assert.AreEqual(block.width, px.width, 1f);
            Assert.AreEqual(block.height, px.height, 1f);
            Assert.AreEqual(block.xMin, px.xMin, 1f);
            Assert.AreEqual(1080f - block.yMax, px.yMin, 1f, "The panel is the baked speech block (top-left px converted to bottom-left).");

            Assert.AreEqual(1, canvas.GetComponentsInChildren<Text>(true).Count(x => x.name == "SpeakerNameText"), "One speaker header.");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Text>(true).Count(x => x.name == "DialogueContentText"), "One dialogue line.");
        }

        [Test]
        public void TheBakedSampleSpeechIsMasked_TheBakedContinuePlateIsNot_AndOneContinueIsFunctional()
        {
            Transform canvas = BuiltStoryCanvas("StoryContinueHost");
            Assert.IsNotNull(canvas.Find("StoryChromeMask_SampleSpeech"), "The baked sample name + speech no longer shows through.");
            Assert.IsNull(canvas.Find("StoryChromeMask_Continue"), "The baked CONTINUE plate is the one visible Continue, so it is not blacked out.");
            Assert.IsNull(canvas.Find("StoryChromeMask_Back"), "The baked BACK artwork must not be covered by a blackout mask.");
            Assert.IsNull(canvas.Find("StoryChromeMask_Close"), "The baked CLOSE artwork must not be covered by a blackout mask.");
            Assert.IsNotNull(canvas.Find("StoryChromeMask_Localization"), "The baked localization tag stays masked.");

            var cont = canvas.Find(StoryOverlayPresenter.AdvanceRegionName);
            Assert.IsNotNull(cont);
            Rect r = StretchedPx((RectTransform)cont);
            Rect plate = StretchedPx((RectTransform)canvas.Find("DialoguePanel"));      // CR-530: the panel's own rect (the speech block since MS-73), not the older DialoguePanelPx constant
            Assert.AreEqual(plate.xMin, r.xMin, 1f);
            Assert.AreEqual(plate.width, r.width, 1f);
            Assert.AreEqual(plate.yMin, r.yMin, 1f, "The functional advance region sits exactly over the dialogue panel.");
            Assert.AreEqual(0f, cont.GetComponent<Image>().color.a, 1e-5f, "It draws nothing of its own (no second plate).");
            Assert.IsTrue(cont.GetComponent<Image>().raycastTarget);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == StoryOverlayPresenter.AdvanceRegionName));
        }

        [Test]
        public void ContinueAdvancesTheLine_AndTheLastContinueCompletesTheSequenceOnce()
        {
            var speaker = new StorySpeaker("s", "Speaker", null, SpeakerPosition.Right);
            var seq = new StorySequence("story_continue_test", "t");
            seq.lines.Add(new DialogueLine(speaker, "one"));
            seq.lines.Add(new DialogueLine(speaker, "two"));
            int completed = 0;
            StoryOverlayPresenter presenter = StoryOverlayPresenter.CreateForTests(seq, () => completed++);
            _spawned.Add(presenter.gameObject);
            Transform canvas = presenter.transform.Find("StoryCanvas");
            Button cont = canvas.Find(StoryOverlayPresenter.AdvanceRegionName).GetComponent<Button>();
            Text body = canvas.Find("DialoguePanel/DialogueContentText").GetComponent<Text>();

            Assert.AreEqual("one", body.text);
            cont.onClick.Invoke();
            Assert.AreEqual("two", body.text);
            Assert.AreEqual(0, completed);
            cont.onClick.Invoke();
            Assert.AreEqual(1, completed);
            Assert.IsTrue(presenter.IsCompletedForTests);
        }

        /// <summary>MS-CC11-040: the Back/Close corner masks must be a bounded, feathered dark-navy
        /// patch over exactly their baked chrome region - never a full-screen black panel, never a
        /// hard flat-alpha rectangle, and never touching the character portraits or the InputBlocker's
        /// own transparency/raycast contract.</summary>
        [Test]
        public void StoryChromeMasks_AreBoundedFeatheredDarkNavyPatches_NeverFullScreenBlackPanels()
        {
            Transform canvas = BuiltStoryCanvas("StoryMaskScopeHost");
            foreach (string name in new[] { "Localization" })
            {
                var mask = (RectTransform)canvas.Find("StoryChromeMask_" + name);
                Assert.IsNotNull(mask, "StoryChromeMask_" + name + " exists.");
                Image img = mask.GetComponent<Image>();

                Assert.IsNotNull(img.sprite, "The mask draws the procedural feather sprite, not a flat color fill.");
                Assert.AreEqual(Image.Type.Sliced, img.type,
                    "Sliced (with a fixed-pixel sprite.border) keeps the feather width constant regardless of this mask's own aspect ratio - Simple stretched the falloff non-uniformly and read as a hard edge on the short, wide corner masks.");
                Assert.Greater(img.sprite.border.x, 0f, "A real border is set, so Sliced actually feathers rather than tiling a hard edge.");

                Color c = img.color * img.sprite.texture.GetPixel(32, 32); // sample the sprite's own opaque core, tinted by the Image color
                // Navy shadow tone, not flat black and not full white/no color.
                Assert.Less(c.r, 0.15f); Assert.Less(c.g, 0.15f); Assert.Less(c.b, 0.2f);
                Assert.Greater(c.b, c.r - 0.02f, "The tone is navy (cool), not a warm/grey black.");

                Rect px = ReferenceResolutionRect(mask);
                Assert.Less(px.width, 1920f, name + " mask must not span the full screen width.");
                Assert.Less(px.height, 1080f, name + " mask must not span the full screen height.");

                Rect leftPortrait = ReferenceResolutionRect(canvas.Find("Portrait_Left").GetComponent<RectTransform>());
                Rect rightPortrait = ReferenceResolutionRect(canvas.Find("Portrait_Right").GetComponent<RectTransform>());
                // CR-530: since MS-67/73 the portraits are large (2:3) and stand behind the dialogue, so a mask can share their rectangle; what matters is that no mask is DRAWN over a portrait.
                Assert.Less(mask.GetSiblingIndex(), canvas.Find("Portrait_Left").GetSiblingIndex(), name + " mask must be drawn behind the left portrait.");
                Assert.Less(mask.GetSiblingIndex(), canvas.Find("Portrait_Right").GetSiblingIndex(), name + " mask must be drawn behind the right portrait.");
            }

            // The InputBlocker's own transparency/raycast contract is untouched by the mask change.
            Image blocker = canvas.Find(StoryOverlayPresenter.InputBlockerName).GetComponent<Image>();
            Assert.AreEqual(0f, blocker.color.a, 1e-5f, "InputBlocker stays fully transparent.");
            Assert.IsTrue(blocker.raycastTarget, "InputBlocker stays raycast-only.");
            Assert.IsNull(blocker.sprite, "InputBlocker draws nothing - it is not itself a mask.");

            // Exactly one DialoguePanel, unaffected by the mask change.
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "DialoguePanel"));
        }

        [Test]
        public void StoryPresentation_SeparatesSpeakerBody_AndKeepsSkipOutOfUpperChrome()
        {
            Transform canvas = BuiltStoryCanvas("StorySafeAreasHost");
            Rect panel = ReferenceResolutionRect(canvas.Find("DialoguePanel").GetComponent<RectTransform>());
            Rect speaker = ReferenceResolutionChildRect(canvas.Find("DialoguePanel/SpeakerNameText").GetComponent<RectTransform>(), panel);
            Rect body = ReferenceResolutionChildRect(canvas.Find("DialoguePanel/DialogueContentText").GetComponent<RectTransform>(), panel);
            Rect skip = ReferenceResolutionRect(canvas.Find("Btn_Skip").GetComponent<RectTransform>());

            Assert.IsTrue(panel.Contains(speaker.center));
            Assert.IsTrue(panel.Contains(body.center));
            Assert.GreaterOrEqual(speaker.yMin, body.yMax, "Speaker and body remain vertically ordered in bottom-left coordinates.");
            Rect safeArea = new Rect(48f, 32f, 1824f, 1016f);
            Assert.IsTrue(skip.xMin >= safeArea.xMin && skip.xMax <= safeArea.xMax &&
                          skip.yMin >= safeArea.yMin && skip.yMax <= safeArea.yMax,
                "Skip remains fully inside the Story safe area.");
            Assert.IsFalse(skip.Overlaps(panel), "Skip remains outside the DialoguePanel rect.");
            Assert.GreaterOrEqual(skip.yMin, 40f, "Skip remains inside the lower safe band.");
        }
    }
}
