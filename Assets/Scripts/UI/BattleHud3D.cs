using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-181 (owner order f5e1f1ff: Battle = art first, few numbers): a thin fill gauge that replaces a persistent number: an icon cut from a Battle3DV1 chip piece, a dark track and a fill, with optional notches.
    /// The exact number lives in the press-and-hold tooltip (<see cref="HoldTip"/>). Presentation only.
    /// </summary>
    public sealed class BattleGauge
    {
        public readonly GameObject Root;
        private readonly RectTransform _fill;
        private readonly Image _fillImage;
        public string Tip = string.Empty;
        private readonly System.Collections.Generic.List<Image> _notches = new System.Collections.Generic.List<Image>();
        /// <summary>Lights the notch of the tier in force (0 = x4, 1 = x6, 2 = x8); the others stay dim.</summary>
        public void SetTier(int tier) { for (int i = 0; i < _notches.Count; i++) { bool on = i == tier; _notches[i].color = on ? new Color(1f, 0.9f, 0.4f, 1f) : new Color(1f, 0.92f, 0.7f, 0.35f); _notches[i].rectTransform.sizeDelta = new Vector2(on ? 4f : 2f, 0f); } }

        /// <param name="iconPiece">Battle3DV1 piece whose icon window is cut out (Chip_Attack / Chip_Star), or null.</param>
        public BattleGauge(Transform parent, string name, Rect canvasRect, string iconPiece, Color fill, float[] notches)
        {
            Root = new GameObject(name, typeof(RectTransform), typeof(Image));
            Root.transform.SetParent(parent, false);
            BattleArenaV3View.SetCanvasRect((RectTransform)Root.transform, canvasRect);
            Image hit = Root.GetComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;      // the hold target
            float iconW = canvasRect.height * 1.3f;
            Sprite icon = iconPiece != null ? EmpireSpriteLoader.Load("UI/Battle3DV1/pieces/" + iconPiece) : null;
            if (icon != null)
            {
                var ig = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)); ig.transform.SetParent(Root.transform, false);
                var ir = (RectTransform)ig.transform; ir.anchorMin = new Vector2(0f, 0f); ir.anchorMax = new Vector2(0f, 1f); ir.pivot = new Vector2(0f, 0.5f); ir.sizeDelta = new Vector2(iconW, 0f); ir.anchoredPosition = Vector2.zero;
                RawImage ri = ig.GetComponent<RawImage>(); ri.texture = icon.texture; ri.raycastTarget = false;
                Rect tr = icon.textureRect; float tw = icon.texture.width, th = icon.texture.height;
                // the icon window of the chip piece (fractions of the piece, top-left origin): x 0.085-0.36, y 0.19-0.81
                ri.uvRect = new Rect((tr.x + tr.width * 0.085f) / tw, (tr.y + tr.height * (1f - 0.81f)) / th, tr.width * 0.277f / tw, tr.height * 0.62f / th);
            }
            var track = new GameObject("Track", typeof(RectTransform), typeof(Image)); track.transform.SetParent(Root.transform, false);
            var tk = (RectTransform)track.transform; tk.anchorMin = Vector2.zero; tk.anchorMax = Vector2.one; tk.offsetMin = new Vector2(icon != null ? iconW + 3f : 0f, canvasRect.height * 0.15f); tk.offsetMax = new Vector2(0f, -canvasRect.height * 0.15f);
            Image tImg = track.GetComponent<Image>(); tImg.color = new Color(0.03f, 0.03f, 0.06f, 0.9f); tImg.raycastTarget = false;
            var fl = new GameObject("Fill", typeof(RectTransform), typeof(Image)); fl.transform.SetParent(track.transform, false);
            _fill = (RectTransform)fl.transform; _fill.anchorMin = Vector2.zero; _fill.anchorMax = new Vector2(0f, 1f); _fill.pivot = new Vector2(0f, 0.5f); _fill.offsetMin = new Vector2(1f, 1f); _fill.offsetMax = new Vector2(1f, -1f);
            _fillImage = fl.GetComponent<Image>(); _fillImage.color = fill; _fillImage.raycastTarget = false;
            if (notches != null)
                foreach (float n in notches)
                {
                    var nt = new GameObject("Notch", typeof(RectTransform), typeof(Image)); nt.transform.SetParent(track.transform, false);
                    var nr = (RectTransform)nt.transform; nr.anchorMin = new Vector2(n, 0f); nr.anchorMax = new Vector2(n, 1f); nr.sizeDelta = new Vector2(2f, 0f); nr.anchoredPosition = Vector2.zero;
                    Image ni = nt.GetComponent<Image>(); ni.color = new Color(1f, 0.92f, 0.7f, 0.35f); ni.raycastTarget = false; _notches.Add(ni);
                }
            Root.AddComponent<HoldTip>().Source = () => Tip;
            SetFraction(0f);
        }

        public void SetFraction(float f) { _fill.anchorMax = new Vector2(Mathf.Clamp01(f), 1f); }
        public float Fraction => _fill.anchorMax.x;
    }

    /// <summary>
    /// CR-181: press-and-hold on a gauge, orb or figure shows a small <c>Chrome3DV1/Tooltip_Frame</c> plate with the exact numbers; a tap still reaches whatever is underneath (the click is forwarded up the hierarchy).
    /// </summary>
    public sealed class HoldTip : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public const float HoldSeconds = 0.35f;
        public static RectTransform Root;
        private static GameObject _plate; private static Text _label;
        public Func<string> Source;
        private float _down = -1f; private Vector2 _at; private bool _shown;

        public void OnPointerDown(PointerEventData e) { _down = Time.unscaledTime; _shown = false; _at = ToCanvas(e); }
        public void OnPointerUp(PointerEventData e) { Hide(); _down = -1f; }
        public void OnPointerExit(PointerEventData e) { Hide(); _down = -1f; }
        public void OnPointerClick(PointerEventData e)
        {
            if (_shown || transform.parent == null) return;
            ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, e, ExecuteEvents.pointerClickHandler);
        }

        private void Update()
        {
            if (_down < 0f || _shown || Time.unscaledTime - _down < HoldSeconds) return;
            string text = Source != null ? Source() : null;
            if (string.IsNullOrEmpty(text)) return;
            _shown = true; Show(text, _at);
        }

        private static Vector2 ToCanvas(PointerEventData e)
        {
            if (Root == null) return new Vector2(960f, 540f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, e.position, e.pressEventCamera, out Vector2 l);
            Rect rc = Root.rect;
            return new Vector2((l.x - rc.xMin) / Mathf.Max(1f, rc.width) * 1920f, (1f - (l.y - rc.yMin) / Mathf.Max(1f, rc.height)) * 1080f);
        }

        public static void Show(string text, Vector2 canvasPx)
        {
            if (Root == null) return;
            if (_plate == null)
            {
                _plate = new GameObject("HoldTipPlate", typeof(RectTransform), typeof(Image)); _plate.transform.SetParent(Root, false);
                Image im = _plate.GetComponent<Image>(); im.sprite = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Tooltip_Frame"); im.type = Image.Type.Simple; im.raycastTarget = false; im.preserveAspect = false;
                if (im.sprite == null) im.color = new Color(0.05f, 0.06f, 0.1f, 0.92f);
                var lg = new GameObject("Text", typeof(RectTransform), typeof(Text)); lg.transform.SetParent(_plate.transform, false);
                _label = lg.GetComponent<Text>(); _label.font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular(); _label.fontSize = 22;      // CR-1035: the display face (Cinzel), same size _label.fontStyle = FontStyle.Bold; _label.alignment = TextAnchor.MiddleCenter; _label.color = new Color(0.97f, 0.93f, 0.8f); _label.raycastTarget = false;
                var r = (RectTransform)lg.transform; r.anchorMin = new Vector2(0.08f, 0.14f); r.anchorMax = new Vector2(0.92f, 0.86f); r.offsetMin = r.offsetMax = Vector2.zero;
            }
            _label.text = text;
            int lines = text.Split('\n').Length;
            float w = 250f, h = 40f + 28f * lines;
            _plate.transform.SetAsLastSibling(); _plate.SetActive(true);
            BattleArenaV3View.SetCanvasRect((RectTransform)_plate.transform, new Rect(Mathf.Clamp(canvasPx.x - w * 0.5f, 8f, 1912f - w), Mathf.Clamp(canvasPx.y - h - 26f, 8f, 1072f - h), w, h));
        }

        public static void Hide() { if (_plate != null) _plate.SetActive(false); }
    }
}

namespace MyriadOfDragons.UI
{
    /// <summary>CR-182: the soft pulse of the empty-cell footprints (25 percent alpha, 60 percent when a card is armed); still under Reduced Motion.</summary>
    public sealed class FootprintPulse : UnityEngine.MonoBehaviour
    {
        public BattleArenaV3View View;
        private bool _painted, _paintedKnown;
        private void Update()
        {
            if (View == null) return;
            if (!_paintedKnown) { _painted = BattlePlateSlots.PaintedPlateLoaded; _paintedKnown = true; }      // CR-536: on the painted plate the code rings only show while a card is armed (a drop cue); the plate paints the resting rings
            float a = View.Armed ? 0.6f : 0.25f;
            if (!MotionPolicy.ReduceMotion) a *= 0.85f + 0.15f * UnityEngine.Mathf.Sin(UnityEngine.Time.unscaledTime * 2.4f);
            foreach (UnityEngine.UI.Image f in View.Footprints) if (f != null) { UnityEngine.Color c = f.color; c.a = a; f.color = c; if (_painted) f.enabled = View.Armed; }
            View.Breathe(MotionKit.CurrentTime);      // CR-359
        }
    }
}
