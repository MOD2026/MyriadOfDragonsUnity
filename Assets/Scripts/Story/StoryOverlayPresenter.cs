using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using System;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Story
{
    public class StoryOverlayPresenter : MonoBehaviour
    {
        /// <summary>PRODUCTIVE CODING TASK - Tutorial/Story Revamp V2 binding. Approved
        /// 2026-09-12 (docs/REVAMP_V2_APPROVAL_REGISTRY.md), packaged at
        /// tools/seat_reports commit 05cc2fc1 lineage / RevampV2Approved. Resources.Load path
        /// (no extension) for the backdrop Image on StoryCanvas/StoryBackdrop.</summary>
        public const string ApprovedBackdropResourcePath =
            "UI/RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2";

        private GameObject overlayCanvasObj;
        private Image backdropImg;
        private Image leftPortraitImg;
        private Image rightPortraitImg;
        private Text speakerNameText;
        private Text dialogueContentText;

        // The fresh-player opening uses the approved video pair as a Story-owned prelude. The
        // existing Story dialogue panel and its CONTINUE/SKIP owners remain above this visual
        // layer; no Startup logo or second navigation surface is introduced.
        public const string TutorialOpeningGameplayClipResourcePath =
            "Cinematics/Chapter1/Opening/Chapter1GameplayOpening";
        public const string TutorialOpeningBridgeClipResourcePath =
            "Cinematics/Chapter1/Opening/Chapter1OptionalBridge";

        private RawImage tutorialPreludeImage;
        private VideoPlayer tutorialPreludePlayer;
        private RenderTexture tutorialPreludeTexture;
        private int tutorialPreludeClipIndex;
        private bool tutorialPreludeActive;

        private enum TutorialPreludeBeat
        {
            None,
            GameplayOpening,
            BattlefieldArrivalLiveBeat,
            OptionalBridge,
            BridgeLiveBeat,
        }

        private TutorialPreludeBeat tutorialPreludeBeat;
        private ChapterCinematicSource tutorialOptionalBridgeClip;

        private StorySequence currentSequence;
        private int currentLineIndex = 0;
        private Action onCompletedAction;
        private bool completed;

        // MS-42 (D65): progressive reveal (first tap completes the line, the next advances) and an optional portrait entrance. Both run only in Play Mode
        // with Reduced Motion off; otherwise the line is shown whole and nothing moves.
        private StoryLineReveal _reveal;
        private float _entranceElapsed = -1f;
        private RectTransform _entrancePortrait;
        private CanvasGroup _entranceGroup;
        private float _entranceBaseX;
        private float _entranceDir = -1f;      // -1: the speaker stands in the LEFT third and slides in from the left edge, +1: RIGHT third
        private const float EntranceSlidePx = 90f; // MS-49: a large entrance (slide + fade)

        // MS-46: the dialogue box is sized to the line (header band + text height), bottom-anchored in the lower third so the backdrop shows.
        private RectTransform _plateRect, _panelRect, _advanceRect, _contentRect;
        /// <summary>CR-305 (UX79): the Story3DV1 Panel_Story_Dark_Wide (1624x306, the name tab fused into its top-left) drawn at this 1920x1080 top-left rect; its measured name and text windows are fractions of it.</summary>
        public static readonly Rect DialoguePanelPx = new Rect(230f, 740f, 1310f, 247f);      // GUI-1: UX79 box, x 230-1540, name tab fused at its top-left; AUTO/SKIP and the dots stand to its right
        private static readonly Rect PanelNameWin = new Rect(0.0899f, 0.0523f, 0.3023f - 0.0899f, 0.2386f - 0.0523f), PanelTextWin = new Rect(0.0345f, 0.2974f, 0.9643f - 0.0345f, 0.9183f - 0.2974f);
        private const float DialogueBottomPx = 1000f;   // bottom edge (1920x1080 top-left px): the lower third
        private const float DialogueHeaderPx = 112f;     // speaker band above the text (matches the content rect offset)
        private const float DialogueMinBoxPx = 280f; // the Frame_Dialogue needs this much height for its ornaments
        private const float DialoguePadPx = 64f;  // the frame's lower ornaments
        private const float DialogueMaxTextPx = 296f;   // text taller than this is clipped to the box (lines are short, so this is the safety cap)

        /// <summary>Box height for a line of text at the given pixel width: header band + the text's real height (at least two lines) + padding, capped.</summary>
        public static float DialogueBoxHeightFor(float textHeightPx, int fontSize)
        {
            float twoLines = fontSize * 2f * 1.25f;
            float text = Mathf.Clamp(textHeightPx, twoLines, DialogueMaxTextPx);
            return Mathf.Max(DialogueMinBoxPx, DialogueHeaderPx + text + DialoguePadPx);
        }

        private void FitDialogueToText(string fullText)
        {
            if (dialogueContentText == null || _panelRect == null) return;
            Rect pn = DialoguePanelPx;      // CR-305: one fixed panel (UX79), not a box sized to the line
            Vector2 min = new Vector2(pn.xMin / 1920f, 1f - pn.yMax / 1080f), max = new Vector2(pn.xMax / 1920f, 1f - pn.yMin / 1080f);
            foreach (RectTransform r in new[] { _panelRect, _advanceRect })
                if (r != null) { r.anchorMin = min; r.anchorMax = max; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
            if (_plateRect != null) { _plateRect.anchorMin = min; _plateRect.anchorMax = max; _plateRect.offsetMin = Vector2.zero; _plateRect.offsetMax = Vector2.zero; }
            if (_contentRect != null)
            {
                float tw = PanelTextWin.width * pn.width - 72f;
                _contentRect.anchoredPosition = new Vector2(96f, -PanelTextWin.y * pn.height - 6f);      // CR-345: 96 px from the frame's left edge (the ornament covers about 90), symmetric on the right
                _contentRect.sizeDelta = new Vector2(-192f, PanelTextWin.height * pn.height - 14f);
            }
        }

        private static bool MotionAllowed => Application.isPlaying && !MyriadOfDragons.UI.MotionPolicy.ReduceMotion;

        /// <summary>Exposed for tests: the line is still being revealed (a tap would complete it rather than advance).</summary>
        public bool RevealInProgressForTests => _reveal != null && !_reveal.IsComplete;

        private void Update()
        {
            if (Application.isPlaying && !completed && Input.GetKeyDown(KeyCode.Escape)) { Debug.Log("[Battle] story skipped with Esc / back"); EndSequence(); return; }      // CR-360c: never a dead end
            if (_reveal != null && !_reveal.IsComplete && dialogueContentText != null)
            {
                _reveal.Tick(Time.unscaledDeltaTime);
                dialogueContentText.text = _reveal.VisibleText;
            }
            TickEntrance(Time.unscaledDeltaTime);
            TickChoice(Time.unscaledDeltaTime);
            TickBackdropDrift(Time.unscaledDeltaTime);
            TickAuto(Time.unscaledDeltaTime);
        }

        // ---- MS-49: slow backdrop zoom, AUTO, choice prompt. Timing only here; the rules are StoryMotion / StoryAutoPlay / StoryChoiceState.
        private float _backdropElapsed;
        private bool _autoOn;
        private float _autoTimer;
        private Text _autoButtonText;
        private StoryChoiceState _choiceState;
        private bool _choiceHandled;
        private GameObject _choicePanel;
        private Text _progressText;

        public bool AutoOnForTests => _autoOn;
        public bool ChoicePendingForTests => _choicePanel != null;
        public StoryChoiceState ChoiceStateForTests => _choiceState;
        public void PickChoiceForTests(int index) => OnChoicePicked(index);
        public void ToggleAutoForTests() => ToggleAuto();

        private void TickBackdropDrift(float dt)
        {
            // CR-431 (NO FAKE PARALLAX): the backdrop is a flat picture; it no longer zooms over time. It stays at the scale and position set when the sequence was built.
            if (backdropImg == null) return;
            backdropImg.rectTransform.localScale = Vector3.one;
            // Owner pass: a slow 6 px sideways drift of the backdrop (never a zoom) and a gentle breathing/bob on the speaker portrait; both are decorative and
            // run only in Play Mode with Reduced Motion off (MotionAllowed), so EditMode and Reduced Motion keep everything still.
            if (!MotionAllowed) return;
            _backdropElapsed += dt;
            backdropImg.rectTransform.anchoredPosition = _bgBasePos + new Vector2(BackdropParallaxPx * Mathf.Sin(_backdropElapsed * 0.35f), 0f);
            if (_idlePortrait != null && _idlePortrait.gameObject.activeSelf)
            {
                _idleElapsed += dt;
                float s = 1f + PortraitBreathScale * (1f - Mathf.Cos(_idleElapsed * 2f * Mathf.PI / 3f));      // CC13 2026-11-08 (owner 7): 1.00-1.02 over 3 s
                _idlePortrait.localScale = new Vector3(s, s, 1f);
                _idlePortrait.localRotation = Quaternion.Euler(0f, 0f, 0.5f * Mathf.Sin(_idleElapsed * 2f * Mathf.PI / 6f));      // a very slight idle sway
                _idlePortrait.anchoredPosition = new Vector2(_idlePortrait.anchoredPosition.x, PortraitBobPx * Mathf.Sin(_idleElapsed * 2f * Mathf.PI / 3.1f));
            }
        }
        private const float BackdropParallaxPx = 6f, PortraitBreathScale = 0.01f, PortraitBobPx = 3f;
        private Vector2 _bgBasePos;
        private RectTransform _idlePortrait;
        private float _idleElapsed;
        private readonly System.Collections.Generic.Dictionary<string, SpeakerPosition> _speakerSides = new System.Collections.Generic.Dictionary<string, SpeakerPosition>();
        private SpeakerPosition _lastSide = SpeakerPosition.Right;      // the first speaker of a sequence stands LEFT, the next different speaker RIGHT, and so on

        /// <summary>The third of the screen a speaker stands in: a speaker keeps the side first given in the sequence; a new speaker takes the side opposite the previous one. Never the centre.</summary>
        private SpeakerPosition ResolveSpeakerSide(StorySpeaker speaker)
        {
            if (speaker == null) return _lastSide;
            string id = !string.IsNullOrEmpty(speaker.speakerId) ? speaker.speakerId : (speaker.displayName ?? string.Empty);
            if (!_speakerSides.TryGetValue(id, out SpeakerPosition side))
            {
                side = _lastSide == SpeakerPosition.Left ? SpeakerPosition.Right : SpeakerPosition.Left;
                _speakerSides[id] = side;
            }
            _lastSide = side;
            return side;
        }

        public void TickBackdropForTests(float dt) => TickBackdropDrift(dt);
        public RectTransform BackdropRectForTests => backdropImg != null ? backdropImg.rectTransform : null;

        private void TickAuto(float dt)
        {
            if (!_autoOn || completed || _choicePanel != null || tutorialPreludeActive || currentSequence == null) return;
            if (currentLineIndex >= currentSequence.lines.Count) return;
            if (_reveal != null && !_reveal.IsComplete) { _autoTimer = 0f; return; } // wait until the whole line is shown
            _autoTimer += dt;
            string text = currentSequence.lines[currentLineIndex].text;
            if (_autoTimer >= StoryAutoPlay.PauseSeconds(text != null ? text.Length : 0))
            {
                _autoTimer = 0f;
                AdvanceDialogue();
            }
        }

        private void ToggleAuto()
        {
            _autoOn = !_autoOn;
            _autoTimer = 0f;
            if (overlayCanvasObj != null)
            {
                Image ai = overlayCanvasObj.transform.Find("Btn_Auto")?.GetComponent<Image>();
                Sprite on = StoryKit3D.Piece("Pill_Story_Gold_A"), off = StoryKit3D.Piece("Pill_Story_Dark_A");
                if (ai != null && on != null && off != null) ai.sprite = _autoOn ? on : off; // the chip lights while AUTO is on
            }
        }

        // CC13 2026-11-08 (owner 7): the choice screen is the SAME bottom dialogue box the story lines use (Panel_Story_Dark_Wide at DialoguePanelPx), the two options as rows
        // inside it, with a 250 ms fade/slide-in, a gentle idle pulse on the highlighted row and a typewriter reveal. Nothing floats over the speaker portrait any more.
        private const float ChoiceInSeconds = 0.25f;
        private CanvasGroup _choiceGroup;
        private RectTransform _choiceRect;
        private float _choiceElapsed;
        private int _choiceHighlight;
        private Text[] _choiceTexts;
        private StoryLineReveal[] _choiceReveals;
        private RectTransform[] _choiceRows;
        private Outline[] _choiceOutlines;

        private void BeginChoice(StoryChoice choice)
        {
            _choiceHandled = true;
            _choiceState = new StoryChoiceState(choice, StoryChoiceTable.SourcedResultFor(currentSequence.sequenceId));
            StorySfx.Play("story_choice");
            SetDialogueUiActive(false);

            Rect pn = DialoguePanelPx;
            _choicePanel = new GameObject("ChoicePanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _choicePanel.transform.SetParent(overlayCanvasObj.transform, false);
            RectTransform pr = _choicePanel.GetComponent<RectTransform>(); _choiceRect = pr;
            pr.anchorMin = new Vector2(pn.xMin / 1920f, 1f - pn.yMax / 1080f); pr.anchorMax = new Vector2(pn.xMax / 1920f, 1f - pn.yMin / 1080f);
            pr.offsetMin = pr.offsetMax = Vector2.zero;
            Image plate = _choicePanel.GetComponent<Image>();
            Sprite frame = StoryKit3D.Piece("Panel_Story_Dark_Wide");
            if (frame != null) { plate.sprite = frame; plate.type = Image.Type.Simple; plate.preserveAspect = false; plate.color = Color.white; }
            else plate.color = new Color(0.04f, 0.05f, 0.08f, 0.96f);
            plate.raycastTarget = true; // taps in the choice area never fall through to the dialogue advance
            _choiceGroup = _choicePanel.GetComponent<CanvasGroup>();

            Font cinzel = MyriadOfDragons.UI.HomeArtBoundLayout.CinzelBold();
            // the panel's own name tab carries the label (its measured name window), so no extra tab or badge is drawn
            Text label = UISharedFoundation.CreateText(_choicePanel.transform, "ChoiceLabel", StringTable.T("story.choice_label", "YOUR CHOICE"), UITextRole.Caption, TextAnchor.MiddleCenter,
                new Color(1f, 0.85f, 0.3f), true, new Vector2(278f, 46f));
            label.font = cinzel; label.fontSize = 22; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.raycastTarget = false;
            PlaceTopLeft(label.rectTransform, 118f, 13f, 278f, 46f);

            if (!string.IsNullOrEmpty(choice.prompt)) // the 1-1..1-3 flavour choices carry no prompt line (nothing is invented)
            {
                GameObject pp = new GameObject("PromptPlate", typeof(RectTransform), typeof(Image)); pp.transform.SetParent(_choicePanel.transform, false);
                PlaceTopLeft((RectTransform)pp.transform, 45f, -66f, 1220f, 56f);      // a dark plate (alpha 0.75) just above the box
                Image ppi = pp.GetComponent<Image>(); ppi.color = new Color(0.03f, 0.04f, 0.07f, 0.75f); ppi.raycastTarget = false;
                Text prompt = UISharedFoundation.CreateText(pp.transform, "Prompt", choice.prompt, UITextRole.Display, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.62f), true, new Vector2(1180f, 56f));
                prompt.font = cinzel; prompt.fontSize = 26; prompt.horizontalOverflow = HorizontalWrapMode.Wrap; prompt.raycastTarget = false;
                UISharedFoundation.StretchFull(prompt.rectTransform);
            }

            _choiceTexts = new Text[2]; _choiceReveals = new StoryLineReveal[2]; _choiceRows = new RectTransform[2]; _choiceOutlines = new Outline[2];
            _choiceHighlight = 0;
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                GameObject b = new GameObject("Btn_Choice" + (i == 0 ? "A" : "B"), typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(UnityEngine.EventSystems.EventTrigger));
                b.transform.SetParent(_choicePanel.transform, false);
                RectTransform br = b.GetComponent<RectTransform>(); _choiceRows[i] = br;
                PlaceTopLeft(br, 96f, 82f + i * 72f, 1118f, 64f);
                Image bi = b.GetComponent<Image>(); bi.color = new Color(0.05f, 0.07f, 0.12f, 0.85f);
                Outline ol = b.GetComponent<Outline>(); _choiceOutlines[i] = ol; ol.effectDistance = new Vector2(2f, 2f);
                Button btn = b.GetComponent<Button>(); btn.targetGraphic = bi;
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = btn.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.25f, 1.2f, 1.05f, 1f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.selectedColor = Color.white; cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f; btn.colors = cb;
                btn.onClick.AddListener(() => OnChoicePicked(index));
                var trig = b.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => { _choiceHighlight = index; });
                trig.triggers.Add(enter);
                Text t = UISharedFoundation.CreateText(b.transform, "Text", choice.OptionText(i), UITextRole.Body, TextAnchor.MiddleLeft, Color.white, true, new Vector2(1060f, 64f));
                t.font = cinzel; t.fontSize = 26; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
                UISharedFoundation.StretchFull(t.rectTransform); t.rectTransform.offsetMin = new Vector2(28f, 0f); t.rectTransform.offsetMax = new Vector2(-28f, 0f);
                _choiceTexts[i] = t;
                _choiceReveals[i] = MotionAllowed ? new StoryLineReveal(choice.OptionText(i)) : null;
                if (_choiceReveals[i] != null) t.text = string.Empty;
            }
            _choiceElapsed = MotionAllowed ? 0f : ChoiceInSeconds;
            TickChoice(0f);
        }

        private static void PlaceTopLeft(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Plain-method clock for the choice box (EditMode can drive it): 250 ms fade + slide-in, typewriter reveal of the options one after the other, idle pulse on the highlighted row.</summary>
        public void TickChoice(float dt)
        {
            if (_choicePanel == null || _choiceGroup == null) return;
            _choiceElapsed += dt;
            float p = StoryLineReveal.EntranceProgress(_choiceElapsed, ChoiceInSeconds);
            _choiceGroup.alpha = p;
            if (_choiceRect != null) _choiceRect.anchoredPosition = new Vector2(0f, -28f * (1f - p));
            if (!MotionAllowed || _choiceReveals == null) return;
            for (int i = 0; i < 2; i++)
            {
                if (_choiceReveals[i] == null || _choiceReveals[i].IsComplete) continue;
                if (p >= 1f) { _choiceReveals[i].Tick(dt); if (_choiceTexts[i] != null) _choiceTexts[i].text = _choiceReveals[i].VisibleText; }
                break;      // one option types at a time
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(_choiceElapsed * 2f * Mathf.PI / 1.6f);
            for (int i = 0; i < 2; i++)
            {
                bool hot = i == _choiceHighlight;
                float sc = hot ? 1f + 0.012f * pulse : 1f;
                if (_choiceRows[i] != null) _choiceRows[i].localScale = new Vector3(sc, sc, 1f);
                if (_choiceOutlines[i] != null) _choiceOutlines[i].effectColor = hot ? new Color(1f, 0.82f, 0.3f, Mathf.Lerp(0.6f, 1f, pulse)) : new Color(0.45f, 0.42f, 0.35f, 0.7f);
            }
        }

        private void SetDialogueUiActive(bool active)
        {
            if (_plateRect != null) _plateRect.gameObject.SetActive(active);
            if (_panelRect != null) _panelRect.gameObject.SetActive(active);
            if (_advanceRect != null) _advanceRect.gameObject.SetActive(active);
            Transform cont = overlayCanvasObj != null ? overlayCanvasObj.transform.Find(ContinueButtonName) : null;
            if (cont != null) cont.gameObject.SetActive(active);
        }

        private void OnChoicePicked(int index)
        {
            if (completed || _choiceState == null || _choiceState.Answered) return;
            DialogueLine result = _choiceState.Select(index);
            if (_choicePanel != null)
            {
                if (Application.isPlaying) Destroy(_choicePanel); else DestroyImmediate(_choicePanel);
                _choicePanel = null; _choiceGroup = null; _choiceRect = null; _choiceTexts = null; _choiceReveals = null; _choiceRows = null; _choiceOutlines = null;
            }
            SetDialogueUiActive(true);
            if (result == null) { EndSequence(); return; } // no authored result for this option: straight to the next beat, same as the other branch
            StorySfx.Play("story_result");
            currentSequence.lines.Add(result);
            currentLineIndex = currentSequence.lines.Count - 1;
            ShowCurrentLine();
        }

        private void BeginEntrance(Image portrait)
        {
            CancelEntrance();
            if (!MotionAllowed || portrait == null || !portrait.gameObject.activeSelf) return;
            _entrancePortrait = portrait.rectTransform;
            _entranceGroup = portrait.GetComponent<CanvasGroup>();
            if (_entranceGroup == null) _entranceGroup = portrait.gameObject.AddComponent<CanvasGroup>();
            _entranceBaseX = _entrancePortrait.anchoredPosition.x;
            _entranceDir = _entrancePortrait.anchoredPosition.x < 960f ? -1f : 1f;
            _entranceElapsed = 0f;
            ApplyEntrance(0f);
        }

        private void TickEntrance(float dt)
        {
            if (_entranceElapsed < 0f) return;
            _entranceElapsed += dt;
            float p = StoryLineReveal.EntranceProgress(_entranceElapsed, StoryLineReveal.PortraitEntranceSeconds);
            ApplyEntrance(p);
            if (p >= 1f) { _entranceElapsed = -1f; _entrancePortrait = null; _entranceGroup = null; }
        }

        private void ApplyEntrance(float p)
        {
            if (_entranceGroup != null) _entranceGroup.alpha = p;
            if (_entrancePortrait != null)
                _entrancePortrait.anchoredPosition = new Vector2(_entranceBaseX + _entranceDir * EntranceSlidePx * (1f - p), _entrancePortrait.anchoredPosition.y);
        }

        /// <summary>Stops any entrance and leaves the portrait at rest (fully visible, in place): used when the line changes, on Skip, and under Reduced Motion.</summary>
        private void CancelEntrance()
        {
            if (_entranceElapsed >= 0f) ApplyEntrance(1f);
            _entranceElapsed = -1f;
            _entrancePortrait = null;
            _entranceGroup = null;
        }

        /// <summary>Approved canonical text shown when a line has no speaker.</summary>
        public static string SpeakerFallbackText => MyriadOfDragons.UI.StringTable.T("storyoverlaypresenter.unknown_speaker", "A voice speaks. Tap to continue.");

        /// <summary>Last sequence id handed to <see cref="PlaySequence"/> (EditMode + Play Mode).
        /// Cleared via <see cref="ResetTestHooks"/>.</summary>
        public static string LastPlayedSequenceIdForTests { get; private set; }

        public static void ResetTestHooks()
        {
            LastPlayedSequenceIdForTests = null;
            BackdropBakesCharacterPortraitOverrideForTests = null;
        }

        /// <summary>The approved cinematic backdrop carries the character artwork used by this Story
        /// presentation. While that artwork is present, no separate runtime speaker portrait is drawn
        /// over it. A missing backdrop falls back to the plain dim surface.</summary>
        public static bool BackdropBakesCharacterPortrait(string backdropResourcePath, bool backdropLoaded) =>
            backdropLoaded && string.Equals(backdropResourcePath, ApprovedBackdropResourcePath, StringComparison.Ordinal);

        /// <summary>Test seam for the "no baked character" case; null = use the real backdrop state.</summary>
        public static bool? BackdropBakesCharacterPortraitOverrideForTests { get; set; }

        private bool _backdropBakesPortrait;

        /// <summary>Exposed for tests: whether this overlay's backdrop carries the character portrait (so runtime portraits are suppressed).</summary>
        public bool BackdropBakesPortraitForTests => _backdropBakesPortrait;

        public bool TutorialPreludeActiveForTests => tutorialPreludeActive;
        public string TutorialPreludeClipResourcePathForTests => tutorialPreludeActive
            ? (tutorialPreludeClipIndex == 0
                ? TutorialOpeningGameplayClipResourcePath
                : TutorialOpeningBridgeClipResourcePath)
            : null;

        public string TutorialPreludeBeatForTests => tutorialPreludeBeat.ToString();

        private static bool IsCompactLandscape(out Vector2 reference, out Rect dialogue, out Rect skip)
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            if (Screen.width <= 0 || Screen.height <= 0
                || Mathf.Abs(aspect - 16f / 9f) > 0.03f || Screen.width > 1280)
            {
                reference = new Vector2(1920f, 1080f);
                dialogue = new Rect(260f, 40f, 1400f, 260f);
                skip = new Rect(1760f, 40f, 120f, 45f);
                return false;
            }

            if (Screen.width > 960)
            {
                reference = new Vector2(1280f, 720f);
                dialogue = new Rect(40f, 500f, 1200f, 190f);
                skip = new Rect(1128f, 24f, 120f, 44f);
            }
            else
            {
                reference = new Vector2(960f, 540f);
                dialogue = new Rect(24f, 374f, 912f, 146f);
                skip = new Rect(808f, 20f, 128f, 44f);
            }
            return true;
        }

        private static void SetTopLeftRect(RectTransform rect, Rect px, Vector2 reference)
        {
            rect.anchorMin = new Vector2(px.xMin / reference.x, 1f - px.yMax / reference.y);
            rect.anchorMax = new Vector2(px.xMax / reference.x, 1f - px.yMin / reference.y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Exposed for tests: the StoryBackdrop Image's sprite after BuildUI().</summary>
        public Sprite BackdropSpriteForTests => backdropImg != null ? backdropImg.sprite : null;

        public static void PlaySequence(StorySequence sequence, Action onCompleted)
        {
            if (sequence == null || sequence.lines == null || sequence.lines.Count == 0)
            {
                onCompleted?.Invoke();
                return;
            }

            LastPlayedSequenceIdForTests = sequence.sequenceId;

            // EditMode cannot drive uGUI click-through overlays (and Destroy is deferred). Content
            // still registers via LastPlayedSequenceIdForTests; the callback completes immediately
            // so reward/unlock owners are never blocked by a phantom canvas.
            if (!Application.isPlaying)
            {
                onCompleted?.Invoke();
                return;
            }

            GameObject host = new GameObject("StoryOverlayHost");
            var presenter = host.AddComponent<StoryOverlayPresenter>();
            int storyChapter = StoryBackdropByChapter.ChapterOf(sequence.sequenceId);      // CR-306: the chapter ambience under the Story (ducked under the dialogue), released when the sequence ends
            AudioService.SetStoryChapter(storyChapter);
            presenter.Initialize(sequence, () => { AudioService.SetStoryChapter(0); onCompleted?.Invoke(); });
        }

        private void Initialize(StorySequence sequence, Action onCompleted)
        {
            // MS-49: a private copy, so appending a choice's result line never touches the shared StoryDatabase sequence.
            string title = string.IsNullOrEmpty(sequence.localizationKey) ? sequence.title : MyriadOfDragons.UI.StringTable.T(sequence.localizationKey, sequence.title);
            var copy = new StorySequence(sequence.sequenceId, title) { choice = sequence.choice, localizationKey = sequence.localizationKey };
            copy.lines.AddRange(sequence.lines);
            string postResult = StoryChoiceTable.PostResultFor(sequence.sequenceId);
            if (postResult != null) copy.lines.Add(new DialogueLine(null, postResult) { narration = true });
            this.currentSequence = copy;
            this.onCompletedAction = onCompleted;
            this.currentLineIndex = 0;

            BuildUI();
            ShowCurrentLine();
        }

        /// <summary>1920x1080 top-left px rects of chrome baked into the approved Story backdrop.</summary>
        private static readonly (string name, Rect px)[] StoryBakedChromeMasks =
        {
            // BACK/CLOSE are already part of the approved backdrop. Do not paint masks over the
            // corner artwork: those masks read as blackout boxes in the player. The transparent
            // InputBlocker below still keeps the baked controls non-interactive.
            ("Localization", new Rect(500f, 935f, 60f, 65f)),
            // The baked sample speaker header and sample speech: the runtime prints the real speaker and
            // line in exactly this block, so the baked copy must not show through as a second dialogue box.
            ("SampleSpeech", SpeechBlockPx),
        };

        /// <summary>1920x1080 top-left px of the speech block baked into the approved backdrop. The runtime speaker name and line are drawn
        /// here (DialoguePanel is only a transparent positioning parent), so there is one dialogue block, not a baked one plus a detached one.</summary>
        public static readonly Rect SpeechBlockPx = new Rect(230f, 300f, 1050f, 300f); // UX79: leave the left-side controls clear

        /// <summary>The baked CONTINUE plate. It is NOT masked: a transparent Continue control sits exactly over it, so the player sees one
        /// Continue and it is the functional one.</summary>
        public static readonly Rect ContinuePlatePx = new Rect(1335f, 835f, 420f, 110f);
        public const string ContinueButtonName = "Btn_Continue";

        /// <summary>Fixed on-screen feather width in pixels, at the 1920x1080 reference resolution
        /// this canvas locks. Story runtime correction (MS-CC11-040): a percentage-of-rect feather
        /// stretched via Image.Type.Simple made the falloff width scale with each mask's own
        /// aspect ratio, so the short, wide Back/Close corner masks read as a near-hard rectangle
        /// (a ~9px-of-64 falloff zone stretched over their ~184-264px rect barely softened the
        /// edge) while the larger SampleSpeech mask looked fine. Image.Type.Sliced with an
        /// explicit sprite.border renders the corner/edge regions at their true texture-pixel
        /// size regardless of the target rect's size, so every masked region - however small or
        /// elongated - gets the exact same soft edge width.</summary>
        private const float StoryMaskFeatherPx = 36f;
        private static Sprite _featherSprite;

        /// <summary>Procedural soft-edged dark-navy patch: an opaque core with a fixed-width smooth
        /// alpha falloff border (see <see cref="StoryMaskFeatherPx"/>), used with Image.Type.Sliced
        /// so the falloff never stretches with the target rect. Colour matches the Story backdrop's
        /// own shadow tone; it is a mask, not new art.</summary>
        private static Sprite FeatherSprite()
        {
            if (_featherSprite != null) return _featherSprite;
            const int n = 64;
            int border = Mathf.RoundToInt(StoryMaskFeatherPx);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color navy = new Color(0.035f, 0.042f, 0.06f, 1f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Min(x, n - 1 - x) / (float)border;
                float dy = Mathf.Min(y, n - 1 - y) / (float)border;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(dx, dy)));
                tex.SetPixel(x, y, new Color(navy.r, navy.g, navy.b, a));
            }
            tex.Apply();
            _featherSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            return _featherSprite;
        }

        private void BuildUI()
        {
            overlayCanvasObj = new GameObject("StoryCanvas");
            overlayCanvasObj.transform.SetParent(transform, false);

            Canvas canvas = overlayCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // GameBootstrap's battle canvas also uses 100; on a tie the Battle UI can sit above (and steal
            // taps from) the Story surface. One above keeps Story on top of Home AND Battle.
            canvas.sortingOrder = StoryCanvasSortingOrder;

            CanvasScaler scaler = overlayCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = MyriadOfDragons.UI.UISharedFoundation.MatchWidthOrHeight;

            overlayCanvasObj.AddComponent<GraphicRaycaster>();
            MyriadOfDragons.UI.CinzelScreenSkin.Attach(overlayCanvasObj); // MS-24: Cinzel face, 22 px floor

            // Dim Backdrop - bound to the approved Revamp V2 art where available; falls back to
            // the original plain dim color if the sprite isn't found, so this never regresses to
            // a blank/broken backdrop if Resources.Load ever misses.
            GameObject bgObj = new GameObject("StoryBackdrop");
            bgObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image bgImg = bgObj.AddComponent<Image>();
            backdropImg = bgImg;
            bgImg.raycastTarget = false;
            // D52: the backdrop matches the chapter (StoryBackdropByChapter); the approved tutorial overlay is the fallback.
            Sprite approvedBackdrop = StoryBackdropByChapter.Resolve(currentSequence != null ? currentSequence.sequenceId : null, out string resolvedBackdropPath);
            bool usingFallbackBackdrop = string.Equals(resolvedBackdropPath, StoryBackdropByChapter.FallbackPath, StringComparison.Ordinal);
            if (approvedBackdrop != null)
            {
                bgImg.sprite = approvedBackdrop;
                bgImg.color = Color.white;
            }
            else
            {
                bgImg.color = new Color(0f, 0f, 0f, 0.65f);
            }

            _backdropBakesPortrait = BackdropBakesCharacterPortraitOverrideForTests
                ?? BackdropBakesCharacterPortrait(resolvedBackdropPath, approvedBackdrop != null);

            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            bgRect.offsetMin = new Vector2(-BackdropParallaxPx, 0f); bgRect.offsetMax = new Vector2(BackdropParallaxPx, 0f);      // 6 px overscan each side so the parallax drift never shows an edge
            if (approvedBackdrop != null && !usingFallbackBackdrop && currentSequence != null)      // CR-292: a deterministic per-stage view (zoom 1.00..1.12 and a pan inside the overscan) so consecutive stages differ
            {
                MyriadOfDragons.UI.BattleArenaV3View.StageView(currentSequence.sequenceId, out float z0, out float px, out float py);
                float zoom = Mathf.Max(1.01f, 1f + (z0 - 1.10f) * 0.65f);
                bgRect.anchorMin = bgRect.anchorMax = new Vector2(0.5f, 0.5f); bgRect.pivot = new Vector2(0.5f, 0.5f);
                bgRect.sizeDelta = new Vector2(1920f * zoom, 1080f * zoom);
                bgRect.anchoredPosition = new Vector2(px * (zoom - 1f) * 960f, py * (zoom - 1f) * 540f);
            }
            _bgBasePos = bgRect.anchoredPosition;

            // The approved Story backdrop bakes mock UI chrome that duplicates the runtime controls (BACK, CLOSE, the
            // localization tag, a CONTINUE plate, a placeholder box and a sample speech block). Dark plates over
            // exactly those regions keep one visible button set and one line of copy; the scene art is untouched.
            foreach ((string name, Rect px) mask in StoryBakedChromeMasks)
            {
                if (!usingFallbackBackdrop) break; // chapter backdrops are clean (no baked chrome): no masks
                GameObject m = new GameObject("StoryChromeMask_" + mask.name, typeof(RectTransform), typeof(Image));
                m.transform.SetParent(overlayCanvasObj.transform, false);
                Image mi = m.GetComponent<Image>();
                mi.raycastTarget = false;
                RectTransform mr = m.GetComponent<RectTransform>();
                mr.anchorMin = new Vector2(mask.px.xMin / 1920f, 1f - mask.px.yMax / 1080f);
                mr.anchorMax = new Vector2(mask.px.xMax / 1920f, 1f - mask.px.yMin / 1080f);
                mr.offsetMin = Vector2.zero; mr.offsetMax = Vector2.zero;
                // A feathered dark-navy patch (the backdrop's own shadow tone) that is fully opaque over the baked
                // control and fades to nothing at its edges, so it reads as the scene's vignette rather than a
                // rectangle. The rect is grown by the feather margin so the opaque core still covers the chrome.
                mi.sprite = FeatherSprite();
                mi.type = Image.Type.Sliced;
                mi.color = Color.white;
                mr.offsetMin = new Vector2(-StoryMaskFeatherPx, -StoryMaskFeatherPx);
                mr.offsetMax = new Vector2(StoryMaskFeatherPx, StoryMaskFeatherPx);
            }

            // Modal input blocker: while the Story is active nothing underneath (Home/Battle) may take a
            // tap. Invisible, callback-free and BENEATH the advance region and Skip. cullTransparentMesh is
            // off because uGUI's GraphicRaycaster skips culled (fully transparent) graphics.
            GameObject blockerObj = new GameObject(InputBlockerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blockerObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image blockerImg = blockerObj.GetComponent<Image>();
            blockerImg.color = new Color(0f, 0f, 0f, 0f);
            blockerImg.raycastTarget = true;
            blockerObj.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            RectTransform blockerRect = blockerObj.GetComponent<RectTransform>();
            blockerRect.anchorMin = Vector2.zero;
            blockerRect.anchorMax = Vector2.one;
            blockerRect.sizeDelta = Vector2.zero;

            // Two speaker slots (left and right third of the 1920x1080 reference); only the current speaker is shown, placed in pixels by UpdatePortrait, behind the dialogue plate.
            // Left NPC Avatar Portrait
            GameObject leftPortObj = new GameObject("Portrait_Left");
            leftPortObj.transform.SetParent(overlayCanvasObj.transform, false);
            leftPortraitImg = leftPortObj.AddComponent<Image>();
            RectTransform leftRect = leftPortObj.GetComponent<RectTransform>();
            leftRect.anchorMin = leftRect.anchorMax = Vector2.zero;      // placed in pixels by UpdatePortrait; an idle slot is a zero rect in the corner, never a stretched or centred figure
            leftRect.pivot = new Vector2(0.5f, 0f);
            leftRect.sizeDelta = Vector2.zero;

            // Right NPC Avatar Portrait
            GameObject rightPortObj = new GameObject("Portrait_Right");
            rightPortObj.transform.SetParent(overlayCanvasObj.transform, false);
            rightPortraitImg = rightPortObj.AddComponent<Image>();
            RectTransform rightRect = rightPortObj.GetComponent<RectTransform>();
            rightRect.anchorMin = rightRect.anchorMax = Vector2.zero;
            rightRect.pivot = new Vector2(0.5f, 0f);
            rightRect.sizeDelta = Vector2.zero;

            // Readability plate: a semi-opaque dark framed plate behind the speaker and line (the shared framed-panel look), so the
            // text never sits straight on the scene art. Visual-only and BEFORE DialoguePanel, which itself stays transparent.
            GameObject plateObj = new GameObject("DialoguePlate", typeof(RectTransform), typeof(Image));
            plateObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image plateImg = plateObj.GetComponent<Image>();
            // WH-76.2: the Story3DV1 Frame_Dialogue (9-slice: the ornate corners keep their shape, the middle stretches to the line); no flat framed panel, no ring
            Sprite frameSprite = StoryKit3D.Piece("Panel_Story_Dark_Wide");      // CR-305: the wide dark panel with the name tab fused in
            if (frameSprite != null) { plateImg.sprite = frameSprite; plateImg.type = Image.Type.Simple; plateImg.preserveAspect = false; plateImg.color = Color.white; }
            else UISharedFoundation.ApplyFramedPanel(plateImg, null, new Color(0.04f, 0.05f, 0.08f, 0.84f), new Color(0.05f, 0.07f, 0.1f, 0.84f));
            plateImg.raycastTarget = false;
            RectTransform plateRect = plateObj.GetComponent<RectTransform>();
            plateRect.anchorMin = new Vector2(SpeechBlockPx.xMin / 1920f, 1f - SpeechBlockPx.yMax / 1080f);
            plateRect.anchorMax = new Vector2(SpeechBlockPx.xMax / 1920f, 1f - SpeechBlockPx.yMin / 1080f);
            plateRect.offsetMin = new Vector2(-16f, -16f);
            plateRect.offsetMax = new Vector2(16f, 16f);

            // Dialogue Container Box
            GameObject panelObj = new GameObject("DialoguePanel");
            panelObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image panelImg = panelObj.AddComponent<Image>();
            // The backdrop supplies the speech frame, and SampleSpeech mask clears its sample copy.
            // Keep the runtime panel transparent even on the plain-dim fallback so no black slab can
            // cover the Story artwork or read as a second dialogue layer.
            bool backdropBound = backdropImg != null && backdropImg.sprite != null;
            panelImg.color = new Color(0f, 0f, 0f, 0f);
            panelImg.raycastTarget = false;

            RectTransform panelRect = panelObj.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(SpeechBlockPx.xMin / 1920f, 1f - SpeechBlockPx.yMax / 1080f);
            panelRect.anchorMax = new Vector2(SpeechBlockPx.xMax / 1920f, 1f - SpeechBlockPx.yMin / 1080f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;

            // Speaker plate (approved piece, runtime name on it)
            GameObject spPlate = new GameObject("SpeakerPlate", typeof(RectTransform), typeof(Image));
            spPlate.transform.SetParent(panelObj.transform, false);
            RectTransform spr = (RectTransform)spPlate.transform;
            spr.anchorMin = spr.anchorMax = new Vector2(0f, 1f); spr.pivot = new Vector2(0f, 1f);
            Sprite nameSprite = null;      // CR-305: the tab is part of the panel art
            const float NamePlateW = 420f, NamePlateH = 83f;
            // the plate stands on the frame top edge, only its lower 40 px overlap the box
            spr.anchoredPosition = new Vector2(60f, nameSprite != null ? NamePlateH - 40f : 12f);
            spr.sizeDelta = nameSprite != null ? new Vector2(NamePlateW, NamePlateH) : new Vector2(430f, 64f);
            Image spImg = spPlate.GetComponent<Image>();
            spImg.raycastTarget = false;
            if (nameSprite != null) { spImg.sprite = nameSprite; spImg.type = Image.Type.Simple; spImg.preserveAspect = false; spImg.color = Color.white; }
            else
            {
                MyriadOfDragons.UI.DeckShellKit.SkinButton(spImg, "C_OwnedCounter_Empty", true);
                if (spImg.sprite == null) spImg.color = new Color(0.08f, 0.1f, 0.16f, 0.9f);
            }

            // Speaker Name Header
            GameObject nameObj = new GameObject("SpeakerNameText");
            nameObj.transform.SetParent(panelObj.transform, false);
            speakerNameText = nameObj.AddComponent<Text>();
            speakerNameText.font = MyriadOfDragons.UI.HomeArtBoundLayout.CinzelBold(); // MS-32: Cinzel, 22 px or more
            speakerNameText.fontSize = 30;
            speakerNameText.fontStyle = FontStyle.Bold;
            speakerNameText.color = new Color(1f, 0.85f, 0.3f);

            RectTransform nameRect = nameObj.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0, 1);
            nameRect.anchorMax = new Vector2(0, 1);
            nameRect.pivot = new Vector2(0, 1);
            if (nameSprite != null)
            {
                // the plate's measured label_left field (the crest covers the centre): x .122-.496, y .567-.772 of the plate, the plate's top-left at (14, -46 above the box top)
                nameRect.anchoredPosition = new Vector2(60f + 0.2679f * NamePlateW, (NamePlateH - 40f) - (1f - 0.8636f) * NamePlateH);      // CR-290: on the plate (the text lives in the panel, the plate stands above its top edge)
                nameRect.sizeDelta = new Vector2((0.8281f - 0.2679f) * NamePlateW, (0.8636f - 0.1182f) * NamePlateH);      // WH-CR445: clear of the plate's left diamond (the first letter was under it)
                speakerNameText.fontSize = 24; speakerNameText.alignment = TextAnchor.MiddleCenter;
                speakerNameText.horizontalOverflow = HorizontalWrapMode.Wrap; speakerNameText.verticalOverflow = VerticalWrapMode.Overflow; speakerNameText.fontSize = 20; speakerNameText.resizeTextForBestFit = true; speakerNameText.resizeTextMinSize = 16; speakerNameText.resizeTextMaxSize = 22; if (speakerNameText.GetComponent<MyriadOfDragons.UI.CinzelScreenSkin.SmallTextFloor>() == null) speakerNameText.gameObject.AddComponent<MyriadOfDragons.UI.CinzelScreenSkin.SmallTextFloor>().Min = 16; // one line in the plate field, shrunk to fit
            }
            else
            {
                Rect pnl = DialoguePanelPx;      // CR-305: the name sits in the panel's measured name_window
                nameRect.anchoredPosition = new Vector2(70f, 8f);      // QA pass: the name sat low and was clipped by the frame line; the tab spans panel x 61-488 and starts ~10 px above the panel top
                nameRect.sizeDelta = new Vector2(410f, 46f);
                speakerNameText.alignment = TextAnchor.MiddleCenter; speakerNameText.horizontalOverflow = HorizontalWrapMode.Overflow; speakerNameText.verticalOverflow = VerticalWrapMode.Overflow; speakerNameText.fontSize = 24;
                spPlate.SetActive(true);
                // Owner pass: a long name ("THALEIA, THE OLYMPUS ENVOY") overflowed the tab. 28 px gold, shrunk to fit the name window (a second line only as a last resort), never clipped.
                speakerNameText.fontSize = 28; speakerNameText.color = new Color(1f, 0.85f, 0.3f);
                speakerNameText.horizontalOverflow = HorizontalWrapMode.Wrap; speakerNameText.verticalOverflow = VerticalWrapMode.Overflow;
                speakerNameText.resizeTextForBestFit = true; speakerNameText.resizeTextMinSize = 18; speakerNameText.resizeTextMaxSize = 28;
                if (speakerNameText.GetComponent<MyriadOfDragons.UI.CinzelScreenSkin.SmallTextFloor>() == null) speakerNameText.gameObject.AddComponent<MyriadOfDragons.UI.CinzelScreenSkin.SmallTextFloor>().Min = 18;
            }

            // Dialogue Body Text
            GameObject contentObj = new GameObject("DialogueContentText");
            contentObj.transform.SetParent(panelObj.transform, false);
            dialogueContentText = contentObj.AddComponent<Text>();
            dialogueContentText.font = MyriadOfDragons.UI.BodyFont.Regular(); // MS-53: UX71 pairing C: Source Sans 3 for body text, Cinzel Bold for titles
            dialogueContentText.fontSize = 30; dialogueContentText.lineSpacing = 1.2f; dialogueContentText.resizeTextForBestFit = true; dialogueContentText.resizeTextMinSize = 18; dialogueContentText.resizeTextMaxSize = 30; dialogueContentText.horizontalOverflow = HorizontalWrapMode.Wrap; dialogueContentText.verticalOverflow = VerticalWrapMode.Truncate;      // P2354: long dialogue stays inside its body band
            dialogueContentText.color = Color.white;
            dialogueContentText.supportRichText = true;

            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0, 1);
            // Reserve a distinct header band. The body begins below the speaker baseline so
            // long names cannot visually collide with the first line of dialogue.
            contentRect.anchoredPosition = new Vector2(96, -140); // inside the Frame_Dialogue text window, clear of its top ornament
            contentRect.sizeDelta = new Vector2(-192, 250);

            // Advance input: the ONLY place a dialogue tap is taken. Same rect as the panel so advancing
            // behaves exactly as before, but the panel itself stays visual-only. Sits above the panel and
            // below Skip (created next), so Skip is never covered.
            GameObject advanceObj = new GameObject(AdvanceRegionName, typeof(RectTransform), typeof(Image), typeof(Button));
            advanceObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image advanceImg = advanceObj.GetComponent<Image>();
            advanceImg.color = new Color(0f, 0f, 0f, 0f);
            advanceImg.raycastTarget = true;
            Button advanceBtn = advanceObj.GetComponent<Button>();
            advanceBtn.targetGraphic = advanceImg;
            advanceBtn.transition = Selectable.Transition.None;
            advanceBtn.onClick.AddListener(AdvanceDialogue);
            RectTransform advanceRect = advanceObj.GetComponent<RectTransform>();
            advanceRect.anchorMin = panelRect.anchorMin;
            advanceRect.anchorMax = panelRect.anchorMax;
            advanceRect.pivot = panelRect.pivot;
            advanceRect.offsetMin = Vector2.zero;
            advanceRect.offsetMax = Vector2.zero;

            // The one visible Continue is the backdrop's own plate: a transparent, label-less control over it advances the line, exactly as a
            // tap on the dialogue does. (It used to be masked out, leaving a dark patch and no visible Continue.)
            // Skip Button
            GameObject skipObj = new GameObject("Btn_Skip");
            skipObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image skipImg = skipObj.AddComponent<Image>();
            Sprite chipOff = StoryKit3D.Piece("Pill_Story_Dark_B"), chipOn = StoryKit3D.Piece("Pill_Story_Gold_B");      // CR-305
            if (chipOff != null) { skipImg.sprite = chipOff; skipImg.type = Image.Type.Simple; skipImg.preserveAspect = false; skipImg.color = Color.white; }
            else
            {
                MyriadOfDragons.UI.DeckShellKit.SkinButton(skipImg, "C_OwnedCounter_Empty", true); // MS-67: approved piece, not a flat box (GUI-59 plates come later)
                if (skipImg.sprite == null) skipImg.color = new Color(0.25f, 0.25f, 0.3f, 0.85f);
            }

            Button skipBtn = skipObj.AddComponent<Button>();
            skipBtn.onClick.AddListener(EndSequence);
            if (chipOff != null && chipOn != null)
            {
                SpriteState skipState = skipBtn.spriteState;
                skipState.pressedSprite = chipOn;
                skipBtn.spriteState = skipState;
            }

            RectTransform skipRect = skipObj.GetComponent<RectTransform>();
            // Keep Skip in the lower-right safe area, clear of the baked upper-right chrome
            // and outside the dialogue/Continue hit regions.
            skipRect.anchorMin = new Vector2(1, 1);
            skipRect.anchorMax = new Vector2(1, 1);
            skipRect.pivot = new Vector2(1, 1);
            skipRect.anchoredPosition = new Vector2(-180f, -888f);      // GUI-1: UX79 stack, SKIP under AUTO, right of the dialogue box
            skipRect.sizeDelta = chipOff != null ? new Vector2(155f, 155f * 87f / 267f + 8f) : new Vector2(160, 56); // inside the safe area: right edge 48, bottom >= 32
            AddStoryButtonLabel(skipObj.transform, "SKIP");


            // MS-49: AUTO, left of Skip (same band): turns on timed advance (StoryAutoPlay); it never answers a choice for the player.
            GameObject autoObj = new GameObject("Btn_Auto");
            autoObj.transform.SetParent(overlayCanvasObj.transform, false);
            Image autoImg = autoObj.AddComponent<Image>();
            Sprite autoNormal = StoryKit3D.Piece("Pill_Story_Dark_A"), autoPressed = StoryKit3D.Piece("Pill_Story_Gold_A");      // CR-305
            if (autoNormal != null) { autoImg.sprite = autoNormal; autoImg.type = Image.Type.Simple; autoImg.preserveAspect = false; autoImg.color = Color.white; }
            else
            {
                MyriadOfDragons.UI.DeckShellKit.SkinButton(autoImg, "C_OwnedCounter_Empty", true);
                if (autoImg.sprite == null) autoImg.color = new Color(0.25f, 0.25f, 0.3f, 0.85f);
            }
            Button autoBtn = autoObj.AddComponent<Button>();
            autoBtn.onClick.AddListener(ToggleAuto);
            if (autoNormal != null && autoPressed != null)
            {
                SpriteState autoState = autoBtn.spriteState;
                autoState.pressedSprite = autoPressed;
                autoBtn.spriteState = autoState;
            }
            RectTransform autoRect = autoObj.GetComponent<RectTransform>();
            autoRect.anchorMin = autoRect.anchorMax = new Vector2(1, 1); autoRect.pivot = new Vector2(1, 1);
            autoRect.anchoredPosition = new Vector2(-180f, -826f);
             autoRect.sizeDelta = chipOff != null ? new Vector2(155f, 155f * 87f / 267f + 8f) : new Vector2(180, 56);
            AddStoryButtonLabel(autoObj.transform, "AUTO");

            // Input ownership: only the advance region and Skip take taps; every other graphic (backdrop,
            // portraits, panel, texts) is decoration and never intercepts what is underneath.
            foreach (Graphic g in overlayCanvasObj.GetComponentsInChildren<Graphic>(true))
                if (g.GetComponentInParent<Selectable>(true) == null && g.name != InputBlockerName) g.raycastTarget = false;

            _plateRect = plateRect; _panelRect = panelRect; _advanceRect = advanceRect; _contentRect = contentRect;
            GameObject progressObj = new GameObject("StoryProgress", typeof(RectTransform), typeof(Text));
            progressObj.transform.SetParent(panelRect, false);
            _progressText = progressObj.GetComponent<Text>();
            _progressText.font = MyriadOfDragons.UI.BodyFont.SemiBold(); _progressText.fontSize = 22; _progressText.alignment = TextAnchor.MiddleRight;
            _progressText.color = new Color(0.82f, 0.78f, 0.66f, 1f); _progressText.raycastTarget = false;
            RectTransform pgr = (RectTransform)progressObj.transform;
            pgr.anchorMin = pgr.anchorMax = new Vector2(1f, 1f); pgr.pivot = new Vector2(1f, 1f);
            pgr.anchoredPosition = new Vector2(-24f, -20f); pgr.sizeDelta = new Vector2(160f, 34f);
            _progressText.enabled = false; // MS-67: the progress line is the KIT_STORY_V1 diamond row (the text stays as the readable value for tests)
            GameObject markers = new GameObject("StoryProgressMarkers", typeof(RectTransform));
            markers.transform.SetParent(overlayCanvasObj.transform, false);
            _progressMarkers = (RectTransform)markers.transform;
            _progressMarkers.anchorMin = _progressMarkers.anchorMax = new Vector2(0f, 0f); _progressMarkers.pivot = new Vector2(0f, 0f);
            _progressMarkers.anchoredPosition = new Vector2(1572f, 86f); _progressMarkers.sizeDelta = new Vector2(210f, 30f);      // GUI-1: UX79 dots row at x 1572-1782, just under SKIP      // WH-CR445: centred under the frame (at its top-right corner the row floated over the portrait)
            BeginTutorialPreludeIfNeeded();
        }

        private static string _bustJson;
        /// <summary>CR-305: the enemy commander bust of a chapter from Resources/UI/Story3DV1/StorySpeakerBusts.json ("stage_enemy_prefix_to_bust": "<chapter>-": "<cutout>"); null when the chapter has none.</summary>
        public static string CommanderBustFor(int chapter)
        {
            if (_bustJson == null) { TextAsset ta = Resources.Load<TextAsset>("UI/Story3DV1/StorySpeakerBusts"); _bustJson = ta != null ? ta.text : string.Empty; }
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(_bustJson, "\"" + chapter + "-\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static void AddStoryButtonLabel(Transform button, string label)
        {
            Text text = UISharedFoundation.CreateText(button, "KitLabel", label, UITextRole.Caption,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(100f, 42f));
            text.fontSize = 22; text.horizontalOverflow = HorizontalWrapMode.Overflow; text.alignment = TextAnchor.MiddleLeft; text.resizeTextForBestFit = false;
            SetButtonLabelRect(text.rectTransform);
        }

        private static void SetButtonLabelRect(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0.40f, 0.1609f);      // CR-344: the icon is on the left, the label starts 10 px right of it
            rect.anchorMax = new Vector2(0.92f, 0.8391f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public const int StoryCanvasSortingOrder = 101;
        public const string AdvanceRegionName = "AdvanceRegion";
        public const string InputBlockerName = "InputBlocker";

        /// <summary>Hands input back the instant the sequence completes: the blocker and the canvas raycaster
        /// are disabled and the canvas is hidden before the (deferred, in Play Mode) Destroy, so a
        /// handoff/Continue control underneath is never blocked by a finished Story surface.</summary>
        private void ReleaseInput()
        {
            if (overlayCanvasObj == null) return;
            Transform blocker = overlayCanvasObj.transform.Find(InputBlockerName);
            if (blocker != null)
            {
                Image blockerImage = blocker.GetComponent<Image>();
                if (blockerImage != null) blockerImage.raycastTarget = false;
                blocker.gameObject.SetActive(false);
            }
            GraphicRaycaster raycaster = overlayCanvasObj.GetComponent<GraphicRaycaster>();
            if (raycaster != null) raycaster.enabled = false;
            overlayCanvasObj.SetActive(false);
        }

        private RectTransform _progressMarkers;

        /// <summary>MS-67: one KIT_STORY_V1 diamond per line, the current one lit; more than 12 lines fall back to the number only.</summary>
        private void RefreshProgressMarkers(int index, int count)
        {
            if (_progressMarkers == null) return;
            for (int k = _progressMarkers.childCount - 1; k >= 0; k--)
            {
                GameObject old = _progressMarkers.GetChild(k).gameObject;
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            count = Mathf.Clamp(count, 1, 5);
            if (count > 12) { if (_progressText != null) _progressText.enabled = true; return; }
            if (_progressText != null) _progressText.enabled = false;
            Sprite active = StoryKit3D.Piece("Diamond_Story_Lit");      // CR-305
            Sprite idle = StoryKit3D.Piece("Diamond_Story_Dark");
            if (active == null || idle == null)
            {
                GameObject fallback = new GameObject("ProgressDots", typeof(RectTransform), typeof(Text));
                fallback.transform.SetParent(_progressMarkers, false);
                Text dots = fallback.GetComponent<Text>();
                dots.font = MyriadOfDragons.UI.BodyFont.SemiBold();
                dots.fontSize = 22;
                dots.alignment = TextAnchor.MiddleRight;
                dots.color = new Color(0.9f, 0.78f, 0.35f, 1f);
                dots.text = string.Empty;
                for (int d = 0; d < 5; d++) dots.text += d == Mathf.Clamp(index, 0, 4) ? "● " : "○ ";
                RectTransform dotRect = fallback.GetComponent<RectTransform>();
                dotRect.anchorMin = Vector2.zero; dotRect.anchorMax = Vector2.one;
                dotRect.offsetMin = Vector2.zero; dotRect.offsetMax = Vector2.zero;
                return;
            }
            float x = 0f;
            for (int i = 4; i >= 0; i--)
            {
                bool on = i == Mathf.Clamp(index, 0, 4);
                float size = 26f;
                GameObject m = new GameObject("Marker_" + i, typeof(RectTransform), typeof(Image));
                m.transform.SetParent(_progressMarkers, false);
                RectTransform r = (RectTransform)m.transform;
                r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f); r.pivot = new Vector2(1f, 0.5f);
                r.sizeDelta = new Vector2(size, size); r.anchoredPosition = new Vector2(-x, 0f);
                x += size + 14f;
                Image img = m.GetComponent<Image>();
                img.sprite = on ? active : idle; img.preserveAspect = true; img.raycastTarget = false;
                if (img.sprite == null) img.color = on ? new Color(1f, 0.82f, 0.3f, 1f) : new Color(0.3f, 0.3f, 0.34f, 1f);
            }
        }

        private void ShowCurrentLine()
        {
            if (currentLineIndex >= currentSequence.lines.Count)
            {
                if (!_choiceHandled && currentSequence.choice != null && !completed) { BeginChoice(currentSequence.choice); return; }
                EndSequence();
                return;
            }

            _autoTimer = 0f;
            if (_progressText != null) _progressText.text = $"{currentLineIndex + 1} / {currentSequence.lines.Count}"; // MS-54: progress line
            RefreshProgressMarkers(currentLineIndex, currentSequence.lines.Count);
            StorySfx.Play("story_line");
            var line = currentSequence.lines[currentLineIndex];
            string speakerFallback = line.speaker != null ? line.speaker.displayName : (line.narration ? string.Empty : SpeakerFallbackText);
            string speakerKey = line.speakerLocalizationKey ?? (line.speaker != null ? line.speaker.localizationKey : null);
            speakerNameText.text = string.IsNullOrEmpty(speakerKey) ? speakerFallback : MyriadOfDragons.UI.StringTable.T(speakerKey, speakerFallback);
            CancelEntrance();
            string text = string.IsNullOrEmpty(line.localizationKey) ? line.text : MyriadOfDragons.UI.StringTable.T(line.localizationKey, line.text);
            _reveal = MotionAllowed ? new StoryLineReveal(text) : null;
            dialogueContentText.text = _reveal != null ? _reveal.VisibleText : text;
            FitDialogueToText(text);

            SpeakerPosition side = ResolveSpeakerSide(line.speaker);      // owner pass: the speaker stands in the LEFT or RIGHT third, alternating by speaker, never behind the dialogue's centre
            UpdatePortrait(leftPortraitImg, line.speaker, SpeakerPosition.Left, side);
            UpdatePortrait(rightPortraitImg, line.speaker, SpeakerPosition.Right, side);
            Image shown = leftPortraitImg != null && leftPortraitImg.gameObject.activeSelf ? leftPortraitImg : rightPortraitImg;
            _idlePortrait = shown != null && shown.gameObject.activeSelf ? shown.rectTransform : null;
            _idleElapsed = 0f;
            BeginEntrance(shown);
        }

        private void UpdatePortrait(Image portraitImg, StorySpeaker speaker, SpeakerPosition slot, SpeakerPosition side)
        {
            bool paintedIn = _backdropBakesPortrait && currentSequence != null && currentSequence.sequenceId == HomePagePresenter.TutorialOpeningStoryId;      // only the opening prologue's backdrop paints its own character
            if (speaker == null || slot != side || paintedIn)      // ONE speaker portrait at a time, in the slot of the resolved side; a backdrop that paints its own character gets none
            {
                portraitImg.gameObject.SetActive(false);
                return;
            }

            // The approved backdrop already carries the character artwork: a runtime portrait card
            // must not cover or duplicate it.
            // Only the opening prologue's backdrop art carries its character; every other Story (stage dialogue) has none painted,
            // so its speaker's own portrait is drawn.

            portraitImg.gameObject.SetActive(true);
            string cutoutName = null;
            string speakerId = speaker.speakerId ?? string.Empty;
            string portraitKey = speaker.portraitPath ?? string.Empty;
            if (speakerId.Equals("player", StringComparison.OrdinalIgnoreCase) || speakerId.Equals("sovereign", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Sovereign", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Sovereign_Cutout";
            else if (speakerId.Equals("kaelen", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Kaelen", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Kaelen_Cutout";
            else if (speakerId.Equals("gorn", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Gorn", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Gorn_Cutout";
            else if (speakerId.Equals("ione", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Ione", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Ione_Cutout";
            else if (speakerId.Equals("rusk", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Rusk", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Rusk_Cutout";
            else if (speakerId.Equals("thaleia", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("Thaleia", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "Thaleia_Cutout";
            else if (speakerId.Equals("orc scout", StringComparison.OrdinalIgnoreCase) || speakerId.Equals("orcscout", StringComparison.OrdinalIgnoreCase) || portraitKey.IndexOf("OrcScout", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = "OrcScout_Cutout";

            if (string.IsNullOrEmpty(cutoutName) && !string.IsNullOrEmpty(speakerId))      // GUI-1: ids that carry no bust of their own (ash_overseer, vein_warden, legion_commander ...) borrow the chapter commander bust
            {
                int chFallback = StoryBackdropByChapter.ChapterOf(currentSequence != null ? currentSequence.sequenceId : null);
                if (chFallback > 0 && portraitKey.IndexOf("Paladin", StringComparison.OrdinalIgnoreCase) >= 0) cutoutName = CommanderBustFor(chFallback);
            }
            if (string.IsNullOrEmpty(cutoutName))      // CR-290: StorySpeakerBusts.json: Eryx (unknown_voice) and the chapter 4-10 commanders by the stage prefix
            {
                if (speakerId.Equals("eryx", StringComparison.OrdinalIgnoreCase) || speakerId.Equals("unknown_voice", StringComparison.OrdinalIgnoreCase)) cutoutName = "Eryx_Cutout";
                else if (speakerId.EndsWith("_enemy", StringComparison.OrdinalIgnoreCase))
                {
                    int ch = StoryBackdropByChapter.ChapterOf(currentSequence != null ? currentSequence.sequenceId : null);
                    cutoutName = CommanderBustFor(ch);      // CR-305: StorySpeakerBusts.json stage_enemy_prefix_to_bust (chapters 3-18 as the file grows)
                }
            }

            // GUI-156: use the transparent chest-cropped cutouts for review dialogue.
            // Keep the legacy portrait as a graceful fallback for speakers without a cutout.
            Sprite portraitSprite = !string.IsNullOrEmpty(cutoutName)
                ? Resources.Load<Sprite>("UI/Story3DV1/pieces/" + cutoutName)
                : null;
            if (portraitSprite == null && !string.IsNullOrEmpty(speaker.portraitPath))
                portraitSprite = Resources.Load<Sprite>(speaker.portraitPath);
            if (portraitSprite == null)      // GUI-1: every speaker gets a portrait: the Sovereign for the player side, the Orc Scout for any other voice
                portraitSprite = Resources.Load<Sprite>("UI/Story3DV1/pieces/" + (speaker.position == SpeakerPosition.Left ? "Sovereign_Cutout" : "OrcScout_Cutout"));

            if (portraitSprite != null)
            {
                // Visual-novel portraits are clean cut-outs; do not wrap them in the legacy oval mask.
                RectTransform portraitRoot = portraitImg.rectTransform;
                portraitImg.sprite = portraitSprite;
                // Tall bust art fills the left Story stage; it is deliberately unframed per UX79.
                portraitImg.preserveAspect = true;
                portraitImg.color = Color.white;
                MyriadOfDragons.UI.FigureMotionRig.Attach(portraitImg, speakerId);      // CR-355
                // Image has no uvRect (that belongs to RawImage). The Sovereign's tiny
                // top step disappears against the dark backdrop, so keep the plain Image.
                // Pixel placement (bottom-centre pivot, bottom-left anchor): the figure keeps its aspect, stays inside its third of the 1920 canvas (640 px)
                // and stands 24 px past the screen edge on its side, so it is never centred behind the dialogue.
                float aspect = portraitSprite.rect.width / Mathf.Max(1f, portraitSprite.rect.height);
                float bh = 1000f, bwid = bh * aspect;
                if (bwid > 640f) { bwid = 640f; bh = bwid / aspect; }
                float cx = side == SpeakerPosition.Left ? bwid * 0.5f - 24f : 1920f - bwid * 0.5f + 24f;
                portraitRoot.anchorMin = portraitRoot.anchorMax = Vector2.zero;
                portraitRoot.pivot = new Vector2(0.5f, 0f);
                portraitRoot.anchoredPosition = new Vector2(cx, 0f);
                portraitRoot.sizeDelta = new Vector2(bwid, bh);
                portraitRoot.localScale = Vector3.one;
            }
            else
            {
                // No portrait asset: draw nothing rather than a flat colour slab (it read as a stale mockup box over
                // the approved backdrop). The speaker is still named in the dialogue header.
                portraitImg.sprite = null;
                portraitImg.gameObject.SetActive(false);
            }
        }

        private static RectTransform EnsurePortraitRingMask(Image portraitImg)
        {
            Transform parent = portraitImg.transform.parent;
            if (parent != null && parent.name == portraitImg.gameObject.name + "_RingMask")
                return (RectTransform)parent;

            Transform canvasParent = parent;
            Transform existing = canvasParent != null ? canvasParent.Find(portraitImg.gameObject.name + "_RingMask") : null;
            if (existing != null)
            {
                portraitImg.transform.SetParent(existing, false);
                return (RectTransform)existing;
            }

            var maskGo = new GameObject(portraitImg.gameObject.name + "_RingMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskGo.transform.SetParent(canvasParent, false);
            maskGo.transform.SetSiblingIndex(portraitImg.transform.GetSiblingIndex());
            RectTransform maskRect = (RectTransform)maskGo.transform;
            Image maskImage = maskGo.GetComponent<Image>();
            maskImage.sprite = Resources.Load<Sprite>("UI/Story3DV1/pieces/Ring_Portrait");
            maskImage.color = Color.white;
            maskImage.raycastTarget = false;
            maskImage.preserveAspect = false;
            Mask mask = maskGo.GetComponent<Mask>();
            mask.showMaskGraphic = false;
            portraitImg.transform.SetParent(maskGo.transform, false);
            portraitImg.raycastTarget = false;

            var frameGo = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(canvasParent, false);
            frameGo.transform.SetSiblingIndex(maskGo.transform.GetSiblingIndex() + 1);
            RectTransform frameRect = (RectTransform)frameGo.transform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;
            Image frameImage = frameGo.GetComponent<Image>();
            frameImage.sprite = maskImage.sprite;
            frameImage.color = Color.white;
            frameImage.raycastTarget = false;
            frameImage.preserveAspect = false;
            return maskRect;
        }

        public static Sprite PortraitRingSpriteForTests => Resources.Load<Sprite>("UI/Story3DV1/pieces/Ring_Portrait");

        private void AdvanceDialogue()
        {
            if (completed) return;

            // An animation always returns to this live Story surface before another animation can
            // begin. The same Continue control owns the explicit beat-to-beat trigger; natural
            // completion only reveals the live beat and never starts the next clip directly.
            if (tutorialPreludeBeat == TutorialPreludeBeat.GameplayOpening)
            {
                FinishTutorialPrelude();
                tutorialPreludeBeat = TutorialPreludeBeat.BattlefieldArrivalLiveBeat;
                return;
            }

            if (tutorialPreludeBeat == TutorialPreludeBeat.BattlefieldArrivalLiveBeat)
            {
                if (tutorialOptionalBridgeClip != null)
                {
                    BeginTutorialBridge(tutorialOptionalBridgeClip);
                    return;
                }

                tutorialPreludeBeat = TutorialPreludeBeat.None;
            }
            else if (tutorialPreludeBeat == TutorialPreludeBeat.OptionalBridge)
            {
                FinishTutorialPrelude();
                tutorialPreludeBeat = TutorialPreludeBeat.BridgeLiveBeat;
                return;
            }

            if (tutorialPreludeBeat == TutorialPreludeBeat.BridgeLiveBeat)
                tutorialPreludeBeat = TutorialPreludeBeat.None;

            // MS-42: the first tap completes a line that is still being revealed; only the NEXT tap advances (one tap never does both).
            if (_reveal != null && !_reveal.IsComplete)
            {
                _reveal.Complete();
                dialogueContentText.text = _reveal.FullText;
                CancelEntrance();
                return;
            }

            currentLineIndex++;
            ShowCurrentLine();
        }

        /// <summary>Plays the approved Chapter 1 opening clips for the explicit fresh-player opening
        /// Story. Story runtime correction 2026-09-29: Reduced Motion no longer bypasses this cinematic
        /// prelude entirely - it still builds the same VideoPlayer/RenderTexture surface but holds on
        /// the clip's real, decoded first frame (never plays past it - see OnTutorialPreludePrepared),
        /// the same technique GameBootstrap.RunTitanVeinStaticFrame already uses for its own Reduced
        /// Motion cinematic. The logo end card is intentionally not part of Startup or this route.</summary>
        private void BeginTutorialPreludeIfNeeded()
        {
            if (currentSequence == null || currentSequence.sequenceId != "intro_prologue" || !Application.isPlaying)
                return;

            ChapterCinematicSource gameplay = ChapterCinematicSidecar.Load(TutorialOpeningGameplayClipResourcePath);
            ChapterCinematicSource bridge = ChapterCinematicSidecar.Load(TutorialOpeningBridgeClipResourcePath);
            if (gameplay == null)
            {
                Debug.LogWarning("Missing approved tutorial opening clip; skipping the cinematic and continuing with the static Story surface.");
                return;
            }

            tutorialPreludeActive = true;
            tutorialPreludeClipIndex = 0;
            tutorialPreludeBeat = TutorialPreludeBeat.GameplayOpening;
            tutorialOptionalBridgeClip = bridge;

            GameObject videoObject = new GameObject("TutorialOpeningPrelude", typeof(RectTransform), typeof(RawImage));
            videoObject.transform.SetParent(overlayCanvasObj.transform, false);
            videoObject.transform.SetSiblingIndex(1); // above backdrop, below masks and Story controls
            tutorialPreludeImage = videoObject.GetComponent<RawImage>();
            tutorialPreludeImage.raycastTarget = false;
            RectTransform videoRect = videoObject.GetComponent<RectTransform>();
            videoRect.anchorMin = Vector2.zero;
            videoRect.anchorMax = Vector2.one;
            videoRect.offsetMin = Vector2.zero;
            videoRect.offsetMax = Vector2.zero;

            tutorialPreludeTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
            {
                name = "TutorialOpeningPreludeTexture",
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tutorialPreludeTexture.Create();
            tutorialPreludeImage.texture = tutorialPreludeTexture;

            tutorialPreludePlayer = videoObject.AddComponent<VideoPlayer>();
            tutorialPreludePlayer.playOnAwake = false;
            gameplay.ApplyTo(tutorialPreludePlayer);
            tutorialPreludePlayer.errorReceived += OnTutorialPreludeError;
            tutorialPreludePlayer.isLooping = false;
            tutorialPreludePlayer.skipOnDrop = true;
            tutorialPreludePlayer.renderMode = VideoRenderMode.RenderTexture;
            tutorialPreludePlayer.targetTexture = tutorialPreludeTexture;
            tutorialPreludePlayer.prepareCompleted += OnTutorialPreludePrepared;
            tutorialPreludePlayer.loopPointReached += OnTutorialPreludeClipComplete;
            tutorialPreludePlayer.Prepare();
        }

        private const float TutorialPreludeStaticFrameTimeoutSeconds = 4.0f;
        private const float TutorialPreludeStaticHoldSeconds = 1.0f;

        private void OnTutorialPreludePrepared(VideoPlayer player)
        {
            if (!tutorialPreludeActive || player != tutorialPreludePlayer) return;

            if (MyriadOfDragons.UI.MotionPolicy.ReduceMotion)
                StartCoroutine(HoldTutorialPreludeOnFirstFrame(player));
            else
                player.Play();
        }

        /// <summary>Reduced Motion's static hold must be a REAL rendered first frame, not a black
        /// render texture from an immediate Play()/Pause() (the same lesson GameBootstrap's
        /// RunTitanVeinStaticFrame documents). Plays until the player's own frameReady event fires -
        /// proving a real frame decoded - pauses on it, holds briefly, then completes through the
        /// exact same OnTutorialPreludeClipComplete path a fully-played clip's loopPointReached would
        /// use. This keeps the beat state machine's tap contract identical in both motion modes -
        /// Reduced Motion shows the approved static frame instead of skipping the beat entirely, but
        /// still does not make the player tap through an extra step to dismiss it.</summary>
        private System.Collections.IEnumerator HoldTutorialPreludeOnFirstFrame(VideoPlayer player)
        {
            bool frameReady = false;
            VideoPlayer.FrameReadyEventHandler onFrameReady = (source, index) => frameReady = true;
            player.sendFrameReadyEvents = true;
            player.frameReady += onFrameReady;
            player.Play();

            float waited = 0f;
            while (!frameReady && waited < TutorialPreludeStaticFrameTimeoutSeconds
                   && tutorialPreludeActive && player == tutorialPreludePlayer)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (player != null)
            {
                player.frameReady -= onFrameReady;
                player.sendFrameReadyEvents = false;
            }
            if (!tutorialPreludeActive || player != tutorialPreludePlayer) yield break;
            player.Pause();

            float held = 0f;
            while (held < TutorialPreludeStaticHoldSeconds && tutorialPreludeActive && player == tutorialPreludePlayer)
            {
                held += Time.unscaledDeltaTime;
                yield return null;
            }

            if (tutorialPreludeActive && player == tutorialPreludePlayer)
                OnTutorialPreludeClipComplete(player);
        }

        private void OnTutorialPreludeClipComplete(VideoPlayer player)
        {
            if (!tutorialPreludeActive || player != tutorialPreludePlayer) return;

            if (tutorialPreludeClipIndex == 0)
            {
                FinishTutorialPrelude();
                tutorialPreludeBeat = TutorialPreludeBeat.BattlefieldArrivalLiveBeat;
                return;
            }

            FinishTutorialPrelude();
            tutorialPreludeBeat = TutorialPreludeBeat.BridgeLiveBeat;
        }

        private void BeginTutorialBridge(ChapterCinematicSource bridge)
        {
            if (completed || bridge == null || tutorialPreludePlayer != null) return;

            tutorialPreludeBeat = TutorialPreludeBeat.OptionalBridge;
            tutorialPreludeActive = true;
            tutorialPreludeClipIndex = 1;

            GameObject videoObject = new GameObject("TutorialOpeningBridge", typeof(RectTransform), typeof(RawImage));
            videoObject.transform.SetParent(overlayCanvasObj.transform, false);
            videoObject.transform.SetSiblingIndex(1);
            tutorialPreludeImage = videoObject.GetComponent<RawImage>();
            tutorialPreludeImage.raycastTarget = false;
            RectTransform videoRect = videoObject.GetComponent<RectTransform>();
            videoRect.anchorMin = Vector2.zero;
            videoRect.anchorMax = Vector2.one;
            videoRect.offsetMin = Vector2.zero;
            videoRect.offsetMax = Vector2.zero;

            tutorialPreludeTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
            {
                name = "TutorialOpeningBridgeTexture",
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tutorialPreludeTexture.Create();
            tutorialPreludeImage.texture = tutorialPreludeTexture;

            tutorialPreludePlayer = videoObject.AddComponent<VideoPlayer>();
            tutorialPreludePlayer.playOnAwake = false;
            bridge.ApplyTo(tutorialPreludePlayer);
            tutorialPreludePlayer.errorReceived += OnTutorialPreludeError;
            tutorialPreludePlayer.isLooping = false;
            tutorialPreludePlayer.skipOnDrop = true;
            tutorialPreludePlayer.renderMode = VideoRenderMode.RenderTexture;
            tutorialPreludePlayer.targetTexture = tutorialPreludeTexture;
            tutorialPreludePlayer.prepareCompleted += OnTutorialPreludePrepared;
            tutorialPreludePlayer.loopPointReached += OnTutorialPreludeClipComplete;
            tutorialPreludePlayer.Prepare();
        }

        /// <summary>A clip that cannot be opened (e.g. a StreamingAssets file absent from an Android build)
        /// reveals the live Story beat exactly as if it had finished. Never throws.</summary>
        private void OnTutorialPreludeError(VideoPlayer player, string message)
        {
            Debug.LogWarning("[Story] Tutorial opening clip failed (" + message + "); continuing with the live Story beat.");
            OnTutorialPreludeClipComplete(player);
        }

        private void FinishTutorialPrelude()
        {
            if (!tutorialPreludeActive) return;
            tutorialPreludeActive = false;
            if (tutorialPreludePlayer != null)
            {
                tutorialPreludePlayer.prepareCompleted -= OnTutorialPreludePrepared;
                tutorialPreludePlayer.loopPointReached -= OnTutorialPreludeClipComplete;
                tutorialPreludePlayer.errorReceived -= OnTutorialPreludeError;
                tutorialPreludePlayer.Stop();
            }

            GameObject videoObject = tutorialPreludePlayer != null ? tutorialPreludePlayer.gameObject : null;
            tutorialPreludePlayer = null;
            tutorialPreludeImage = null;
            if (videoObject != null)
            {
                if (Application.isPlaying) Destroy(videoObject);
                else DestroyImmediate(videoObject);
            }

            if (tutorialPreludeTexture != null)
            {
                tutorialPreludeTexture.Release();
                if (Application.isPlaying) Destroy(tutorialPreludeTexture);
                else DestroyImmediate(tutorialPreludeTexture);
                tutorialPreludeTexture = null;
            }

        }

        /// <summary>Exposed for tests: builds the overlay even outside Play Mode (PlaySequence
        /// completes immediately there) so lifecycle can be driven deterministically.</summary>
        public static StoryOverlayPresenter CreateForTests(StorySequence sequence, Action onCompleted)
        {
            var host = new GameObject("StoryOverlayHost");
            var presenter = host.AddComponent<StoryOverlayPresenter>();
            presenter.Initialize(sequence, onCompleted);
            return presenter;
        }

        public void AdvanceForTests() => AdvanceDialogue();
        public GameObject CanvasObjectForTests => overlayCanvasObj;
        public void SkipForTests() => EndSequence();
        public bool IsCompletedForTests => completed;

        // Story-to-gameplay handoff: completion (last line OR SKIP) fires the owner's callback
        // (e.g. CampaignMapPresenter's AttemptLaunch) EXACTLY ONCE. Destroy is deferred in Play
        // Mode, so a SKIP and a tap in the same frame, or a tap after the last line, used to reach
        // this method twice and would have launched the stage twice. A host destroyed externally
        // (canvas cleanup) never reaches here, so a torn-down overlay never launches anything.
        private void EndSequence()
        {
            if (completed) return;
            completed = true;
            _reveal = null;         // MS-42: Skip cancels the reveal and any entrance (there is no per-line sound)
            CancelEntrance();
            Action callback = onCompletedAction;
            onCompletedAction = null;
            FinishTutorialPrelude();
            ReleaseInput();
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
            callback?.Invoke();
        }

        private void OnDestroy()
        {
            FinishTutorialPrelude();
        }
    }
}

