using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The compact, frameless tutorial callout shown over the real battle: the Arcane tutorial guide bust, one soft speech
    /// surface with a tail aimed at the highlighted card or lane, and a soft rune ring on that target. It replaces the old
    /// Paladin panel (a large opaque rectangle), the full-screen 78% blackout and the cyan four-strip marker.
    ///
    /// Presentation only and passive by construction: every Graphic is raycastTarget=false and the root CanvasGroup blocks
    /// nothing, so input stays exactly where it was (the tutorial's own blocker and action proxy own it). Placement comes from
    /// <see cref="TutorialCalloutLayout"/>; this class only turns a placement into pixels. Coordinates handed to Show are canvas
    /// pixels, top-left origin, y down.
    /// </summary>
    public sealed class TutorialCalloutView : MonoBehaviour
    {
        public const string AvatarNormalResourcePath = "UI/Story/ArcaneTutorialGuide/AdultPortrait_Normal";
        public const string AvatarReducedMotionResourcePath = "UI/Story/ArcaneTutorialGuide/AdultPortrait_Normal";      // CR-293: byte-identical, one file

        /// <summary>The handoff's recommended displayed height for the full portrait is 360-520 px at 1920x1080; the callout
        /// uses the low end and shows the upper bust only (the face never stretched or cropped).</summary>
        public const float AvatarDisplayHeight = 360f;
        public const float AvatarBustFraction = 0.60f;
        public const int BodyFontSize = 28;
        public const float BubbleWidth = 560f;
        public const float BubblePadX = 30f, BubblePadY = 20f;
        public const float BubbleMinHeight = 96f, BubbleMaxHeight = 220f;
        public const float GlowPad = 14f;
        private static readonly Rect SafeRect = new Rect(48f, 32f, 1824f, 1016f);
        public const float FadeInSeconds = 0.18f;

        // Asset is 1145x1374; keep its aspect.
        private const float AvatarAspect = 1145f / 1374f;

        private RectTransform _root;
        private CanvasGroup _group;
        private RectTransform _glow;
        private Image _glowImage;
        private RectTransform _bubble;
        private Image _bubbleImage;
        private Text _body;
        private RectTransform _tail;
        private Image _tailImage;
        private RectTransform _avatarMask;
        private RectTransform _avatarArt;
        private Image _avatarImage;
        private float _fade = 1f;
        private bool _reduceMotion;

        /// <summary>True only when the callout is actually on screen: itself active AND under an active teaching overlay.</summary>
        public bool IsVisible => _root != null && _root.gameObject.activeInHierarchy;
        public RectTransform Root => _root;
        public RectTransform Bubble => _bubble;
        public RectTransform Glow => _glow;
        public RectTransform Tail => _tail;
        public RectTransform AvatarMask => _avatarMask;
        public Image AvatarImage => _avatarImage;
        public Text Body => _body;
        public Image BubbleImage => _bubbleImage;
        public Image GlowImage => _glowImage;
        public CanvasGroup Group => _group;

        /// <summary>Displayed size of the avatar bust window (what the layout reserves).</summary>
        public static Vector2 AvatarBustSize => new Vector2(AvatarDisplayHeight * AvatarAspect, AvatarDisplayHeight * AvatarBustFraction);

        public static TutorialCalloutView Create(Transform parent, Font font)
        {
            var go = new GameObject("TutorialCallout", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<TutorialCalloutView>();
            view.Build(font);
            return view;
        }

        private void Build(Font font)
        {
            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            // Soft rune ring around the target (drawn first so the bubble and avatar sit above it).
            _glow = NewChild("TargetRing");
            _glowImage = _glow.gameObject.AddComponent<Image>();
            Sprite ringKit = EmpireSpriteLoader.Load("UI/Tutorial3DV1/pieces/Ring_Highlight");      // CR-211 (11): Tutorial3DV1 Ring_Highlight (the Arcane rune ring stays the fallback)
            _glowImage.sprite = ringKit != null ? ringKit : ArcaneUiSprites.RuneRing();
            _glowImage.type = ringKit != null ? Image.Type.Simple : Image.Type.Sliced;
            _glowImage.color = ringKit != null ? Color.white : new Color(1f, 0.82f, 0.42f, 0.9f);
            _glowImage.raycastTarget = false;

            // Speech surface: one feathered translucent slab, no border, no per-element boxes.
            _bubble = NewChild("Bubble");
            _bubbleImage = _bubble.gameObject.AddComponent<Image>();
            Sprite frameKit = EmpireSpriteLoader.Load("UI/Tutorial3DV1/pieces/Callout_Frame");      // CR-211 (11): Tutorial3DV1 Callout_Frame (text in its measured body window)
            _bubbleImage.sprite = frameKit != null ? frameKit : ArcaneUiSprites.SoftSurface();
            _bubbleImage.type = frameKit != null ? Image.Type.Simple : Image.Type.Sliced;
            _bubbleImage.color = frameKit != null ? Color.white : new Color(0.03f, 0.07f, 0.09f, 0.90f);
            _bubbleImage.raycastTarget = false;

            _body = new GameObject("Body", typeof(RectTransform)).AddComponent<Text>();
            _body.transform.SetParent(_bubble, false);
            _body.font = font;
            _body.fontSize = BodyFontSize;
            _body.color = new Color(0.97f, 0.94f, 0.85f);
            _body.alignment = TextAnchor.MiddleLeft;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Overflow;
            _body.raycastTarget = false;
            var shadow = _body.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            var textRect = _body.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            if (frameKit != null)
            {
                PlateField bw = PlateTextField.Load("Callout_Frame", "body_window", "UI/plate_text_fields_tutorial3dv1");
                textRect.anchorMin = new Vector2(bw.x0, 1f - bw.y1); textRect.anchorMax = new Vector2(bw.x1, 1f - bw.y0);
                textRect.offsetMin = new Vector2(10f, 0f); textRect.offsetMax = new Vector2(-10f, 0f);
                _body.resizeTextForBestFit = true; _body.resizeTextMinSize = 18; _body.resizeTextMaxSize = BodyFontSize; _body.verticalOverflow = VerticalWrapMode.Truncate;
            }
            else
            {
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(BubblePadX, BubblePadY);
                textRect.offsetMax = new Vector2(-BubblePadX, -BubblePadY);
            }

            // Tail: a soft wedge from the bubble toward the target.
            _tail = NewChild("Tail");
            _tailImage = _tail.gameObject.AddComponent<Image>();
            _tailImage.sprite = ArcaneUiSprites.Tail();
            _tailImage.color = _bubbleImage.color;
            if (frameKit != null) _tailImage.enabled = false;      // the frame carries its own tail
            _tailImage.raycastTarget = false;

            // Guide bust: a mask window over the top of the approved cutout. The art is never stretched (fixed aspect) and the
            // face is never cut - only the lower robes fall outside the window.
            _avatarMask = NewChild("AvatarBust");
            _avatarMask.gameObject.AddComponent<RectMask2D>();
            var artGo = new GameObject("AvatarArt", typeof(RectTransform));
            artGo.transform.SetParent(_avatarMask, false);
            _avatarArt = (RectTransform)artGo.transform;
            _avatarArt.anchorMin = _avatarArt.anchorMax = new Vector2(0f, 1f);
            _avatarArt.pivot = new Vector2(0f, 1f);
            _avatarArt.anchoredPosition = Vector2.zero;
            _avatarArt.sizeDelta = new Vector2(AvatarDisplayHeight * AvatarAspect, AvatarDisplayHeight);
            _avatarImage = artGo.AddComponent<Image>();
            _avatarImage.preserveAspect = true;
            _avatarImage.raycastTarget = false;

            gameObject.SetActive(false);
        }

        private RectTransform NewChild(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            return r;
        }

        /// <summary>Bubble size for this text at the fixed body size and width - the layout needs it before it can place anything.</summary>
        public Vector2 MeasureBubble(string text)
        {
            if (_bubbleImage != null && _bubbleImage.type == Image.Type.Simple) return new Vector2(BubbleWidth + 120f, 200f);      // CR-211 (11): the kit frame has a fixed aspect (1168 : 367)
            var settings = _body.GetGenerationSettings(new Vector2(BubbleWidth - BubblePadX * 2f, 0f));
            float h = _body.cachedTextGeneratorForLayout.GetPreferredHeight(text ?? string.Empty, settings) / _body.pixelsPerUnit;
            return new Vector2(BubbleWidth, Mathf.Clamp(h + BubblePadY * 2f, BubbleMinHeight, BubbleMaxHeight));
        }

        /// <summary>Shows the callout for a resolved placement. All rects are canvas pixels, top-left origin, y down.</summary>
        public void Show(CalloutPlacement placement, Rect target, string text, bool reduceMotion)
        {
            _reduceMotion = reduceMotion;
            gameObject.SetActive(true);

            Sprite avatar = Resources.Load<Sprite>(reduceMotion ? AvatarReducedMotionResourcePath : AvatarNormalResourcePath)
                            ?? Resources.Load<Sprite>(AvatarNormalResourcePath);
            _avatarImage.sprite = avatar;
            _avatarImage.enabled = avatar != null;

            Place(_glow, new Rect(target.x - GlowPad, target.y - GlowPad, target.width + GlowPad * 2f, target.height + GlowPad * 2f));
            // P2683: a round ring stretched over a wide plate (Continue, Start Battle) drew as a stray circle at the plate's left end: wide targets get no ring (the plate itself is the cue)
            _glowImage.enabled = target.width < target.height * 1.8f;
            Place(_bubble, ClampRectToSafeArea(placement.Bubble));
            _body.text = text ?? string.Empty;
            Place(_avatarMask, placement.Avatar);
            // Anchor the art to the mask's top-left; when the avatar stands at the bubble's right end nothing changes - the bust
            // is symmetric enough that mirroring would only risk a stretched face.
            _avatarArt.anchoredPosition = Vector2.zero;

            PlaceTail(placement);

            // Normal Motion: a short reveal. Reduced Motion (and EditMode, where Update never runs): fully shown at once.
            _fade = (reduceMotion || !Application.isPlaying) ? 1f : 0f;
            _group.alpha = _fade;
        }

        public void Hide()
        {
            if (_root != null) gameObject.SetActive(false);
        }

        /// <summary>Drives the reveal and the target-ring breathing. Reduced Motion: a steady ring, no fade.</summary>
        public void Tick(float pulse01)
        {
            if (!IsVisible) return;
            if (!_reduceMotion && _fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / FadeInSeconds);
                _group.alpha = _fade;
            }
            float a = _reduceMotion ? 0.95f : Mathf.Lerp(0.6f, 1f, pulse01);
            Color c = _glowImage.color;
            c.a = a;
            _glowImage.color = c;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            Tick(0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f));
        }

        private void PlaceTail(CalloutPlacement p)
        {
            Vector2 from = ClampPointToSafeArea(p.TailBase);
            Vector2 to = ClampPointToSafeArea(p.TailTip);
            float length = Mathf.Clamp(Vector2.Distance(from, to) - 6f, 18f, 44f);
            _tail.pivot = new Vector2(0.5f, 0f);
            _tail.sizeDelta = new Vector2(34f, length);
            _tail.anchoredPosition = new Vector2(from.x, -from.y);
            // The wedge points up by default; aim it at the target (canvas y is down, UI y is up).
            Vector2 dir = new Vector2(to.x - from.x, -(to.y - from.y));
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            _tail.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static Rect ClampRectToSafeArea(Rect rect)
        {
            float width = Mathf.Min(rect.width, SafeRect.width);
            float height = Mathf.Min(rect.height, SafeRect.height);
            float x = Mathf.Clamp(rect.x, SafeRect.xMin, SafeRect.xMax - width);
            float y = Mathf.Clamp(rect.y, SafeRect.yMin, SafeRect.yMax - height);
            return new Rect(x, y, width, height);
        }

        private static Vector2 ClampPointToSafeArea(Vector2 point)
        {
            return new Vector2(
                Mathf.Clamp(point.x, SafeRect.xMin, SafeRect.xMax),
                Mathf.Clamp(point.y, SafeRect.yMin, SafeRect.yMax));
        }

        private static void Place(RectTransform r, Rect canvasRect)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(canvasRect.x, -canvasRect.y);
            r.sizeDelta = new Vector2(canvasRect.width, canvasRect.height);
        }
    }
}
