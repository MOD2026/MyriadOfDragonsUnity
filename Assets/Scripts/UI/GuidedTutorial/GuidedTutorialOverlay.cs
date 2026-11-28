using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI.GuidedTutorial
{
    /// <summary>
    /// Renders a <see cref="GuidedTutorialFlow"/> over whatever screen is up: the real target control stays clear and clickable, the rest of
    /// the screen is dimmed and blocks input (so only the intended action is accepted), an anchored pointer + hollow pulse ring mark the
    /// target, the step's one-line prompt and the immediate feedback are attached to it, and Skip / Continue are always reachable.
    /// It adds no route of its own: it only listens to the target's own Button and reports it to the flow.
    /// Reduced Motion (MotionPolicy.ReduceMotion) makes the ring and pointer static.
    /// </summary>
    public sealed class GuidedTutorialOverlay : MonoBehaviour
    {
        public const string CanvasName = "GuidedTutorialCanvas";
        public const float DimAlpha = 0.72f;
        public const float HolePadding = 0.006f;   // fraction of the screen around the target that stays undimmed
        private const float FeedbackSeconds = 1.6f;
        public static string CompletionFallbackFeedback => StringTable.T("guidedtutorial.completion_fallback", "Tutorial complete!");

        private GuidedTutorialFlow _flow;
        private GameObject _canvasObj;
        private readonly Image[] _dims = new Image[4];   // top, bottom, left, right
        private RectTransform _pulse;
        private RectTransform _pointer;
        private RectTransform _bubble;
        private Text _promptText;
        private Text _feedbackText;
        private Button _skipButton;
        private Button _continueButton;
        private Button _hookedButton;
        private UnityAction _hook;
        private string _hookedAnchor;
        private float _feedbackUntil;
        private bool _closing;
        private float _closeAt;
        private Rect _hole;
        private bool _hasHole;
        private float _stepShownAt;
        private float _pointerDir = 1f;
        private Outline _pulseOutline;
        // CR-600: kit look + animation
        private Image _ringImage;
        private CanvasGroup _ringGroup, _bubbleGroup, _pointerGroup;
        private float _revealAt;
        private bool _pointerIsHand;
        public const float RevealSeconds = 0.2f, PulseSeconds = 1.2f, SlidePx = 24f;
        private const string LoginKit = "UI/LoginOnboarding3DV1/pieces/";
        private static readonly Rect PlayArea = Rect.MinMaxRect(0.03f, 0.05f, 0.97f, 0.88f);      // the top 12 percent is the currency HUD: never covered
        public static readonly Rect SkipRect = Rect.MinMaxRect(0.80f, 0.05f, 0.95f, 0.12f);      // bottom right, inside the safe area
        public static readonly Rect ContinueRect = Rect.MinMaxRect(0.40f, 0.08f, 0.60f, 0.15f);
        // CR-1988 (P2269): ONE place for the plates of the overlay on the PHONE path (fractions of the canvas, y up, like the two rects above). They equal today's rects until AD-64 rules the new ones (today's rects collide with the phone combat strip: Reinforce3 at x 1428..1554
        // against the SKIP at x 1536..1824, and the CONTINUE plate against the strip): one edit of these two lines moves them, and every use below reads them through SkipRectNow / ContinueRectNow.
        // AD-67: on the phone the SKIP TUTORIAL plate is NOT shown (AD rejected it for now; BS rules later): its rect is empty. The tutorial's completion route is unchanged (the flow's own Skip and finish). CONTINUE stands on a strip cell (BattleArenaV3Layout.ContinueR),
        // as a fraction of the canvas with y up like the two rects above.
        public static Rect PhoneSkipRect => default;
        public static Rect PhoneContinueRect => PixelsToFractions(BattleArenaV3Layout.ContinueR(BattleArenaV3Layout.Phone != null && BattleArenaV3Layout.Phone.Combat));
        public static Rect SkipRectNow => BattleArenaV3Layout.Phone != null ? PhoneSkipRect : SkipRect;
        public static Rect ContinueRectNow => BattleArenaV3Layout.Phone != null ? PhoneContinueRect : ContinueRect;
        private static Rect PixelsToFractions(Rect px) => px.width <= 0f ? default : Rect.MinMaxRect(px.xMin / 1920f, 1f - px.yMax / 1080f, px.xMax / 1920f, 1f - px.yMin / 1080f);
        public RectTransform RingForTests => _pulse;

        public GameObject CanvasObjectForTests => _canvasObj;
        public Text PromptTextForTests => _promptText;
        public Text FeedbackTextForTests => _feedbackText;
        public Button SkipButtonForTests => _skipButton;
        public Button ContinueButtonForTests => _continueButton;
        public RectTransform PointerForTests => _pointer;
        public RectTransform PulseForTests => _pulse;
        public RectTransform BubbleForTests => _bubble;
        public Image[] DimsForTests => _dims;
        public bool HasHoleForTests => _hasHole;
        public Rect HoleForTests => _hole;
        public bool AnimatesForTests => !MotionPolicy.ReduceMotion;
        /// <summary>True from the last step's success until the overlay closes: the feedback is on screen and nothing is dimmed or blocked.</summary>
        public bool ClosingForTests => _closing;

        /// <summary>CR-515: false = the dimming never blocks a tap (the first-session route keeps Back and Settings usable); the flow still only accepts the highlighted control.</summary>
        public bool BlocksInput { get; private set; } = true;
        public void SetBlocksInput(bool blocks) { BlocksInput = blocks; foreach (Image d in _dims) if (d != null) d.raycastTarget = blocks; }
        /// <summary>True while the overlay canvas exists and is shown.</summary>
        public bool Visible => _canvasObj != null && _canvasObj.activeSelf;
        public bool IsOpen => _canvasObj != null;
        public void SetVisible(bool visible) { if (_canvasObj != null && _canvasObj.activeSelf != visible) _canvasObj.SetActive(visible); }
        /// <summary>Re-points the overlay at the current step (its control may have appeared after the step was shown).</summary>
        public void Retarget() { if (_canvasObj != null && _flow != null && _flow.Current != null) OnStepShown(_flow.Current); }
        /// <summary>Restarts the 90 s no-progress timer (the driver calls it while it waits for the player to reach the step's screen).</summary>
        public void KeepAlive() { _stepShownAt = Time.unscaledTime; }

        /// <summary>Builds the overlay on <paramref name="host"/> for <paramref name="flow"/> and starts it. Call Restart on the flow to replay.</summary>
        public static GuidedTutorialOverlay Begin(GameObject host, GuidedTutorialFlow flow)
        {
            var overlay = host.AddComponent<GuidedTutorialOverlay>();
            overlay.Build(flow);
            flow.Start();
            return overlay;
        }

        /// <summary>Replay: rebuilds the overlay (whether the previous run is still showing its final feedback, was skipped, or finished)
        /// and restarts the flow from step one.</summary>
        public void Replay()
        {
            Close();
            Build(_flow);
            _flow.Start();
        }

        /// <summary>Closes now, without waiting out the final feedback (EditMode cannot run Update; also for a screen that must go at once).</summary>
        public void CloseNow() => Close();

        /// <summary>The run finished: show the last step's success feedback with all guidance and dimming gone (so nothing is blocked), and
        /// close once it has been readable for a moment.</summary>
        private void OnCompleted()
        {
            if (_canvasObj == null) return;
            Unhook();
            foreach (Image d in _dims) d.gameObject.SetActive(false);
            _pulse.gameObject.SetActive(false);
            _pointer.gameObject.SetActive(false);
            _bubble.gameObject.SetActive(false);
            _skipButton.gameObject.SetActive(false);
            _continueButton.gameObject.SetActive(false);
            if (string.IsNullOrEmpty(_feedbackText.text))
            {
                _feedbackText.text = CompletionFallbackFeedback;
                _feedbackText.color = new Color(0.62f, 0.92f, 0.62f);
                Place(_feedbackText.rectTransform, new Rect(0.30f, 0.48f, 0.40f, 0.05f));
            }
            _closing = true;
            _closeAt = Time.unscaledTime + FeedbackSeconds * 1.5f;
        }

        /// <summary>The four dim rectangles (top, bottom, left, right; screen fractions) that surround <paramref name="hole"/> and leave it
        /// uncovered. With no hole the whole screen is one dimmed region.</summary>
        public static Rect[] ComputeDimRects(Rect? hole)
        {
            if (!hole.HasValue)
                return new[] { new Rect(0f, 0f, 1f, 1f), Rect.zero, Rect.zero, Rect.zero };
            Rect h = hole.Value;
            float x0 = Mathf.Clamp01(h.xMin), x1 = Mathf.Clamp01(h.xMax), y0 = Mathf.Clamp01(h.yMin), y1 = Mathf.Clamp01(h.yMax);
            return new[]
            {
                Rect.MinMaxRect(0f, y1, 1f, 1f),    // top
                Rect.MinMaxRect(0f, 0f, 1f, y0),    // bottom
                Rect.MinMaxRect(0f, y0, x0, y1),    // left
                Rect.MinMaxRect(x1, y0, 1f, y1),    // right
            };
        }

        /// <summary>The target's bounds as a fraction of the screen (overlay canvases draw in screen pixels).</summary>
        public static Rect ToScreenFraction(RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector3 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector3 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            return Rect.MinMaxRect(min.x / w, min.y / h, max.x / w, max.y / h);
        }

        private void Build(GuidedTutorialFlow flow)
        {
            _flow = flow;
            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920f, 1080f));
            canvas.sortingOrder = 300;
            _canvasObj = canvas.gameObject;

            string[] dimNames = { "Dim_Top", "Dim_Bottom", "Dim_Left", "Dim_Right" };
            for (int i = 0; i < 4; i++)
            {
                GameObject d = new GameObject(dimNames[i], typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                d.transform.SetParent(_canvasObj.transform, false);
                _dims[i] = d.GetComponent<Image>();
                _dims[i].color = new Color(0.02f, 0.02f, 0.04f, DimAlpha);
                _dims[i].raycastTarget = true;   // blocks every control outside the hole: only the intended action gets through
            }

            // Hollow pulse ring: a transparent Image whose Outline draws the border, so nothing fills or covers the target.
            GameObject ring = new GameObject("PulseRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            ring.transform.SetParent(_canvasObj.transform, false);
            Image ringImg = ring.GetComponent<Image>();
            ringImg.raycastTarget = false;
            Outline outline = ring.GetComponent<Outline>();
            Sprite ringKit = EmpireSpriteLoader.Load("UI/Tutorial3DV1/pieces/Ring_Highlight");      // CR-600: the kit's soft glow ring (the flat outline stays only as a fallback)
            if (ringKit != null) { ringImg.sprite = ringKit; ringImg.type = Image.Type.Simple; ringImg.color = Color.white; outline.enabled = false; }
            else
            {
                ringImg.color = new Color(1f, 1f, 1f, 0.004f);
                outline.effectColor = new Color(0.98f, 0.80f, 0.30f, 0.95f);
                outline.effectDistance = new Vector2(4f, 4f);
                outline.useGraphicAlpha = false;
            }
            _ringImage = ringImg;
            _ringGroup = ring.AddComponent<CanvasGroup>(); _ringGroup.blocksRaycasts = false; _ringGroup.interactable = false;
            _pulse = ring.GetComponent<RectTransform>();

            GameObject pointer = new GameObject("Pointer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pointer.transform.SetParent(_canvasObj.transform, false);
            Image pointerImg = pointer.GetComponent<Image>();
            Sprite pointerSprite = Resources.Load<Sprite>("UI/Tutorial3DV1/pieces/Tutorial_Hand_Pointer");
            if (pointerSprite != null) pointerImg.sprite = pointerSprite;
            _pointerIsHand = pointerSprite != null;
            pointerImg.preserveAspect = true;
            pointerImg.color = _pointerIsHand ? Color.white : new Color(0.98f, 0.80f, 0.30f, 1f);
            pointerImg.raycastTarget = false;
            _pointerGroup = pointer.AddComponent<CanvasGroup>(); _pointerGroup.blocksRaycasts = false; _pointerGroup.interactable = false;
            _pointer = pointer.GetComponent<RectTransform>();
            _pointer.localRotation = _pointerIsHand ? Quaternion.identity : Quaternion.Euler(0f, 0f, 45f);   // a diamond fallback reads as an arrow head

            GameObject bubble = new GameObject("PromptBubble", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bubble.transform.SetParent(_canvasObj.transform, false);
            Image bubbleImage = bubble.GetComponent<Image>();
            Sprite bubbleSprite = Resources.Load<Sprite>("UI/Tutorial3DV1/pieces/Tutorial_Bubble_Frame");
            // CC13 2026-11-08 (owner 7): the same clean dark plate as the story box (no busy frame art behind the words); the kit frame stays only as a fallback when no colour plate is wanted
            // CR-600: the kit's small plate (Tutorial3DV1 Callout_Frame, text in its measured body window) instead of a flat dark box with an outline
            Sprite plateKit = EmpireSpriteLoader.Load("UI/Tutorial3DV1/pieces/Callout_Frame");
            if (plateKit != null) { bubbleImage.sprite = plateKit; bubbleImage.type = Image.Type.Simple; bubbleImage.preserveAspect = false; bubbleImage.color = Color.white; }
            else
            {
                bubbleImage.sprite = null; bubbleImage.color = new Color(0.03f, 0.04f, 0.07f, 0.9f);
                Outline bubbleEdge = bubble.AddComponent<Outline>(); bubbleEdge.effectColor = new Color(0.78f, 0.6f, 0.22f, 0.9f); bubbleEdge.effectDistance = new Vector2(2f, 2f);
            }
            bubble.GetComponent<Image>().raycastTarget = false;
            _bubbleGroup = bubble.AddComponent<CanvasGroup>(); _bubbleGroup.blocksRaycasts = false; _bubbleGroup.interactable = false;
            _bubble = bubble.GetComponent<RectTransform>();
            _promptText = UISharedFoundation.CreateText(bubble.transform, "Prompt", string.Empty, UITextRole.Body,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(560f, 64f));
            _promptText.font = HomeArtBoundLayout.CinzelBold();
            _promptText.fontSize = 26;
            _promptText.fontStyle = FontStyle.Bold;
            _promptText.resizeTextForBestFit = true; _promptText.resizeTextMinSize = 22; _promptText.resizeTextMaxSize = 26; _promptText.horizontalOverflow = HorizontalWrapMode.Wrap; _promptText.verticalOverflow = VerticalWrapMode.Truncate;
            _promptText.raycastTarget = false;
            if (plateKit != null)
            {
                PlateField bw = PlateTextField.Load("Callout_Frame", "body_window", "UI/plate_text_fields_tutorial3dv1");
                Stretch(_promptText.rectTransform, bw.x0, 1f - bw.y1, bw.x1, 1f - bw.y0);
                _promptText.color = new Color(0.97f, 0.94f, 0.85f);
            }
            else Stretch(_promptText.rectTransform, 0.03f, 0.05f, 0.97f, 0.95f);

            _feedbackText = UISharedFoundation.CreateText(_canvasObj.transform, "Feedback", string.Empty, UITextRole.Body,
                TextAnchor.MiddleCenter, Color.white, true, new Vector2(560f, 44f));
            _feedbackText.font = HomeArtBoundLayout.CinzelBold();
            _feedbackText.fontSize = 26;
            _feedbackText.fontStyle = FontStyle.Bold;
            _feedbackText.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(_feedbackText);

            _skipButton = MakeKitButton("Btn_TutorialSkip", Ftue.Skip.ToUpperInvariant(), "Button_Primary_Disabled", SkipRectNow, () => _flow.Skip());
            _continueButton = MakeKitButton("Btn_TutorialContinue", Ftue.Continue.ToUpperInvariant(), "Button_Primary_Normal", ContinueRectNow, () => _flow.Continue());

            _flow.StepShown += OnStepShown;
            _flow.Feedback += OnFeedback;
            _flow.Completed += OnCompleted;
            _flow.Skipped += Close;
        }

        /// <summary>CR-600: a Login-kit button piece (primary = the main action, the disabled piece = the quiet secondary) with a Cinzel label, falling back to the flat button when the piece is missing.</summary>
        private Button MakeKitButton(string name, string label, string piece, Rect frac, UnityAction action)
        {
            Sprite sp = EmpireSpriteLoader.Load(LoginKit + piece);
            if (sp == null) return MakeButton(name, label, piece.Contains("Disabled") ? new Color(0.22f, 0.24f, 0.30f) : new Color(0.18f, 0.40f, 0.30f), frac.xMin, frac.yMin, frac.xMax, frac.yMax, action);
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(_canvasObj.transform, false);
            Image img = go.GetComponent<Image>(); img.sprite = sp; img.preserveAspect = false; img.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; b.onClick.AddListener(action);
            Stretch((RectTransform)go.transform, frac.xMin, frac.yMin, frac.xMax, frac.yMax);
            Text t = UISharedFoundation.CreateText(go.transform, "Text", label, UITextRole.Body, TextAnchor.MiddleCenter, Color.white, true, new Vector2(200f, 50f));
            if (HomeArtBoundLayout.CinzelBold() != null) t.font = HomeArtBoundLayout.CinzelBold();
            t.fontStyle = FontStyle.Bold; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 28; t.raycastTarget = false;
            Stretch(t.rectTransform, 0.08f, 0.1f, 0.92f, 0.9f);
            UISharedFoundation.ApplyTextShadow(t);
            return b;
        }

        private Button MakeButton(string name, string label, Color fill, float x0, float y0, float x1, float y1, UnityAction action)
        {
            Button b = UISharedFoundation.CreateButton(_canvasObj.transform, name, label, new Vector2(240f, 64f), fill, action, null, true);
            Stretch((RectTransform)b.transform, x0, y0, x1, y1);
            return b;
        }

        private static void Stretch(RectTransform r, float x0, float y0, float x1, float y1)
        {
            r.anchorMin = new Vector2(x0, y0);
            r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform r, Rect frac) => Stretch(r, frac.xMin, frac.yMin, frac.xMax, frac.yMax);

        private void OnStepShown(GuidedTutorialStep step)
        {
            _stepShownAt = Time.unscaledTime;
            Unhook();
            _promptText.text = step.Prompt ?? string.Empty;
            if (BattleArenaV3Layout.Phone != null && _continueButton != null) { Rect cellFraction = ContinueRectNow; if (cellFraction.width > 0f) Stretch((RectTransform)_continueButton.transform, cellFraction.xMin, cellFraction.yMin, cellFraction.xMax, cellFraction.yMax); }      // the cell of THIS phase
            if (BattleArenaV3Layout.Phone != null && _skipButton != null) _skipButton.gameObject.SetActive(false);      // AD-67 (d)
            _continueButton.gameObject.SetActive(step.Kind == TutorialStepKind.Info);

            _hasHole = TutorialAnchors.TryGet(step.AnchorId, out RectTransform target);
            if (_hasHole)
            {
                Rect t = ToScreenFraction(target);
                _hole = Rect.MinMaxRect(
                    Mathf.Clamp01(t.xMin - HolePadding), Mathf.Clamp01(t.yMin - HolePadding),
                    Mathf.Clamp01(t.xMax + HolePadding), Mathf.Clamp01(t.yMax + HolePadding));
            }
            else _hole = Rect.zero;

            Rect[] dims = ComputeDimRects(_hasHole ? _hole : (Rect?)null);
            for (int i = 0; i < 4; i++) { Place(_dims[i].rectTransform, dims[i]); _dims[i].raycastTarget = BlocksInput; }

            _pulse.gameObject.SetActive(_hasHole);
            _pointer.gameObject.SetActive(_hasHole);
            if (_hasHole)
            {
                Place(_pulse, _hole);
                _pulse.localScale = Vector3.one;
                // CR-600: the prompt plate goes above, below, right or left of the target, the first spot that covers neither the target, the Skip / Continue buttons nor the currency HUD (the top 12 percent)
                bool plate = _bubble.GetComponent<Image>().sprite != null && _bubble.GetComponent<Image>().type == Image.Type.Simple;
                float bubbleW = plate ? 0.34f : 0.30f, bubbleH = plate ? bubbleW * 367f / 1168f * 1920f / 1080f : 0.085f;
                Rect bubbleRect = ChooseBubbleRect(_hole, bubbleW, bubbleH, out int side);
                Place(_bubble, bubbleRect);
                // the hand sits on the target's edge that faces the plate and bobs toward the target
                bool plateAbove = side == 0, plateBelow = side == 1;
                bool handBelowTarget = plateAbove;      // plate above: the hand comes from underneath
                _pointerDir = handBelowTarget ? -1f : 1f;
                float pointerY = Mathf.Clamp(handBelowTarget ? _hole.yMin - 0.045f : _hole.yMax + 0.045f, 0.03f, 0.86f);
                if (side >= 2) { handBelowTarget = true; _pointerDir = -1f; pointerY = Mathf.Clamp(_hole.yMin - 0.045f, 0.03f, 0.86f); }
                Place(_pointer, new Rect(_hole.center.x - 0.014f, pointerY - 0.03f, 0.028f, 0.06f));
                if (_pointerIsHand) _pointer.localRotation = handBelowTarget ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
                float feedbackY = Mathf.Clamp(plateBelow ? _hole.yMax + 0.01f : _hole.yMin - 0.06f, 0.05f, 0.85f);
                Place(_feedbackText.rectTransform, new Rect(Mathf.Clamp(_hole.center.x - 0.15f, 0.02f, 0.68f), feedbackY, 0.30f, 0.05f));
                HookTarget(step, target);
            }
            else
            {
                // No anchor (an opening/closing note): the prompt sits mid-screen and nothing is highlighted.
                Place(_bubble, new Rect(0.30f, 0.50f, 0.40f, 0.20f));
                Place(_feedbackText.rectTransform, new Rect(0.30f, 0.48f, 0.40f, 0.05f));
            }
            _bubble.gameObject.SetActive(!string.IsNullOrEmpty(step.Prompt));
            _revealAt = Time.unscaledTime;      // CR-600: the step slides and fades in over 0.2 s
            ApplyReveal(MotionPolicy.ReduceMotion || !Application.isPlaying ? 1f : 0f);
        }

        private static bool Overlaps(Rect a, Rect b) => a.xMin < b.xMax && a.xMax > b.xMin && a.yMin < b.yMax && a.yMax > b.yMin;

        /// <summary>CR-600: the plate's rect (screen fractions, y up) and which side of the target it took (0 above, 1 below, 2 right, 3 left, 4 none fit).</summary>
        private Rect ChooseBubbleRect(Rect hole, float w, float h, out int side)
        {
            Rect keepClear = Rect.MinMaxRect(hole.xMin - 0.012f, hole.yMin - 0.02f, hole.xMax + 0.012f, hole.yMax + 0.02f);
            bool continueOn = _continueButton != null && _continueButton.gameObject.activeSelf;
            Rect[] cands =
            {
                new Rect(hole.center.x - w * 0.5f, hole.yMax + 0.07f, w, h),      // above (room for the hand between)
                new Rect(hole.center.x - w * 0.5f, hole.yMin - 0.07f - h, w, h),      // below
                new Rect(hole.xMax + 0.02f, hole.center.y - h * 0.5f, w, h),      // right
                new Rect(hole.xMin - 0.02f - w, hole.center.y - h * 0.5f, w, h),      // left
            };
            for (int i = 0; i < cands.Length; i++)
            {
                Rect r = cands[i];
                r.x = Mathf.Clamp(r.x, PlayArea.xMin, PlayArea.xMax - r.width);
                if (r.yMin < PlayArea.yMin || r.yMax > PlayArea.yMax || r.xMin < PlayArea.xMin || r.xMax > PlayArea.xMax) continue;
                if (Overlaps(r, keepClear) || Overlaps(r, SkipRectNow) || (continueOn && Overlaps(r, ContinueRectNow))) continue;
                side = i; return r;
            }
            side = 4;
            Rect f = cands[0];      // nothing fits cleanly: the top-most spot inside the play area, as far from the target as possible
            f.x = Mathf.Clamp(f.x, PlayArea.xMin, PlayArea.xMax - f.width); f.y = Mathf.Clamp(hole.center.y > 0.5f ? PlayArea.yMin + 0.12f : PlayArea.yMax - f.height, PlayArea.yMin, PlayArea.yMax - f.height);
            return f;
        }

        private void ApplyReveal(float k)
        {
            k = Mathf.Clamp01(k);
            if (_bubbleGroup != null) _bubbleGroup.alpha = k;
            if (_pointerGroup != null) _pointerGroup.alpha = k;
            if (_ringGroup != null) _ringGroup.alpha = k;
            if (_bubble != null) _bubble.anchoredPosition = new Vector2(0f, -(1f - k) * SlidePx);
        }

        private void HookTarget(GuidedTutorialStep step, RectTransform target)
        {
            if (step.Kind != TutorialStepKind.Action) return;
            Button button = target.GetComponent<Button>() ?? target.GetComponentInChildren<Button>(true);
            if (button == null) return;   // a non-button target reports through flow.NotifyAction itself
            _hookedButton = button;
            _hookedAnchor = step.AnchorId;
            _hook = () => _flow.NotifyAction(_hookedAnchor);
            _hookedButton.onClick.AddListener(_hook);
        }

        private void Unhook()
        {
            if (_hookedButton != null && _hook != null) _hookedButton.onClick.RemoveListener(_hook);
            _hookedButton = null;
            _hook = null;
        }

        private void OnFeedback(GuidedTutorialStep step, bool accepted, string message)
        {
            if (_feedbackText == null) return;
            _feedbackText.text = message ?? string.Empty;
            _feedbackText.color = accepted ? new Color(0.62f, 0.92f, 0.62f) : new Color(0.98f, 0.66f, 0.50f);
            _feedbackUntil = Time.unscaledTime + FeedbackSeconds;
        }

        private void Update()
        {
            if (_canvasObj == null) return;
            if (!_closing && Time.unscaledTime - _stepShownAt >= 90f) { Close(); return; }
            if (_closing)
            {
                if (Time.unscaledTime > _closeAt) Close();
                return;
            }
            if (_feedbackText != null && _feedbackText.text.Length > 0 && Time.unscaledTime > _feedbackUntil) _feedbackText.text = string.Empty;
            if (MotionPolicy.ReduceMotion) { ApplyReveal(1f); return; }      // Reduced Motion: shown at once, a steady ring, a still hand
            if (Time.unscaledTime - _revealAt <= RevealSeconds + 0.05f) ApplyReveal((Time.unscaledTime - _revealAt) / RevealSeconds);
            if (!_hasHole) return;
            // CR-600: the glow ring breathes on a 1.2 s loop (scale 1.00-1.06, alpha 0.6-1.0); the hand bobs toward the target
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / PulseSeconds));
            float pulse = 1f + 0.06f * wave;
            _pulse.localScale = new Vector3(pulse, pulse, 1f);
            float alpha = Mathf.Lerp(0.6f, 1f, wave);
            if (_ringImage != null && _ringImage.sprite != null) { Color c = _ringImage.color; c.a = alpha; _ringImage.color = c; }
            else
            {
                if (_pulseOutline == null) _pulseOutline = _pulse.GetComponent<Outline>();
                if (_pulseOutline != null) _pulseOutline.effectColor = new Color(0.98f, 0.80f, 0.30f, alpha);
            }
            _pointer.anchoredPosition = new Vector2(0f, -_pointerDir * 14f * wave);
        }

        private void Close()
        {
            _closing = false;
            Unhook();
            if (_flow != null)
            {
                _flow.StepShown -= OnStepShown;
                _flow.Feedback -= OnFeedback;
                _flow.Completed -= OnCompleted;
                _flow.Skipped -= Close;
            }
            if (_canvasObj != null) DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => Close();
    }
}
