using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-75: a thin HP bar under a unit tile that drains smoothly (<see cref="CombatPresentationTimeline.HpFill"/>, 0.25 s ease). Presentation only.</summary>
    public sealed class UnitHpBar : MonoBehaviour
    {
        private RectTransform _fill;
        private float _from, _to, _t = CombatPresentationTimeline.HpDrainSeconds, _shown;
        private RectTransform _ghost;
        private float _ghostShown, _ghostTarget, _ghostT;

        private Image _fillImage; private bool _art;
        public const float GaugeFillX0 = 0.1111f, GaugeFillX1 = 0.8968f;      // the manifest fill window of the HpGauge pieces
        /// <summary>P2338 (B3): the HpGauge Blue / Red pieces are painted at 75 percent: their colour runs from the window start to this fraction of the width (measured: 476 of 630 px) and the rest of the window is the dark socket. A full bar therefore showed a dark tail.</summary>
        public const float GaugeColourEnd = 0.7556f;
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> GaugeWindows = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>The coloured part of the HpGauge piece (window start to colour end), to be stretched over the whole window, so a full bar fills the well end to end and a Filled image maps 0..1 to empty..full. Null when the piece is missing.</summary>
        public static Sprite GaugeWindow(bool enemy)
        {
            string key = enemy ? "Red" : "Blue";
            if (GaugeWindows.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite whole = Resources.Load<Sprite>("UI/Battle4DV1/pieces/HpGauge_" + key);
            if (whole == null) return null;
            Rect source = whole.rect; float left = source.x + source.width * GaugeFillX0, right = source.x + source.width * GaugeColourEnd;
            Sprite window = Sprite.Create(whole.texture, new Rect(left, source.y, right - left, source.height), new Vector2(0.5f, 0.5f), whole.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
            window.name = "HpGauge_" + key + "_window";
            GaugeWindows[key] = window;
            return window;
        }

        public static UnitHpBar Attach(RectTransform tile, float frac, bool enemy = false, string cardId = null)
        {
            Sprite empty = Resources.Load<Sprite>("UI/Battle4DV1/pieces/HpGauge_Empty"), full = Resources.Load<Sprite>("UI/Battle4DV1/pieces/HpGauge_" + (enemy ? "Red" : "Blue"));
            var track = new GameObject("HpBar", typeof(RectTransform), typeof(Image));
            StandeeVisual sv = tile.GetComponent<StandeeVisual>();      // CR-473: a standee's bar lives in its feet pin and stands above the head
            track.transform.SetParent(sv != null && sv.Pin != null ? (Transform)sv.Pin : tile, false);
            var tr = (RectTransform)track.transform;
            tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(1f, 0f);
            Image back = track.GetComponent<Image>(); back.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            var fr = (RectTransform)fill.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.pivot = new Vector2(0f, 0.5f);
            Image fi = fill.GetComponent<Image>(); fi.raycastTarget = false;
            var ghost = new GameObject("Ghost", typeof(RectTransform), typeof(Image));
            ghost.transform.SetParent(track.transform, false);
            RectTransform gr = (RectTransform)ghost.transform; gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one; gr.pivot = new Vector2(0f, 0.5f); gr.offsetMin = gr.offsetMax = Vector2.zero;
            Image gi = ghost.GetComponent<Image>(); gi.color = new Color(1f, 1f, 1f, 0.82f); gi.raycastTarget = false; ghost.transform.SetSiblingIndex(0);
            UnitHpBar bar = tile.gameObject.AddComponent<UnitHpBar>();
            if (empty != null && full != null)
            {
                // CR-307: the HpGauge art: Empty under, Blue / Red on top clipped to the well (the art is about 83 percent full, so the fill is measured from the well, not the sprite)
                tr.offsetMin = new Vector2(-6f, -26f); tr.offsetMax = new Vector2(6f, -4f);
                back.sprite = empty; back.color = Color.white;
                fr.anchorMin = new Vector2(GaugeFillX0, 0f); fr.anchorMax = new Vector2(GaugeFillX1, 1f); fr.offsetMin = fr.offsetMax = Vector2.zero;      // P2338: the fill is the well (the window), the coloured part of the art stretched over it
                fi.sprite = GaugeWindow(enemy) ?? full; fi.type = Image.Type.Filled; fi.fillMethod = Image.FillMethod.Horizontal; fi.fillOrigin = 0; fi.color = Color.white; bar._art = true;
            }
            else
            {
                tr.offsetMin = new Vector2(4f, -12f); tr.offsetMax = new Vector2(-4f, -4f);
                back.color = new Color(0f, 0f, 0f, 0.7f); fr.offsetMin = new Vector2(1f, 1f); fr.offsetMax = new Vector2(-1f, -1f); fi.color = new Color(0.35f, 0.85f, 0.4f);
            }
            if (sv != null && sv.Pin != null && sv.HeadTop > 0f) { tr.offsetMin = new Vector2(tr.offsetMin.x, sv.HeadTop + sv.BarOffset); tr.offsetMax = new Vector2(tr.offsetMax.x, sv.HeadTop + sv.BarOffset + StandeeVisual.BarHeight); sv.BarRect = tr; }      // CR-473
            bar._fill = fr; bar._fillImage = fi; bar._ghost = gr; bar._ghostShown = bar._ghostTarget = bar._shown = bar._from = bar._to = Mathf.Clamp01(frac); bar.Apply(); bar.ApplyGhost();
            if (!string.IsNullOrEmpty(cardId)) AddTag(track.transform, cardId, enemy);      // CR-1070
            track.gameObject.AddComponent<FigureHudFollower>().Initialize(tile);
            return bar;
        }

        /// <summary>The portrait of a unit's squad tag: the card's existing tile art (the figure sprite for a retired painting).</summary>
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> TagCache = new System.Collections.Generic.Dictionary<string, Sprite>();
        private static readonly System.Collections.Generic.HashSet<string> TagLogged = new System.Collections.Generic.HashSet<string>();
        public static Sprite TagPortrait(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            if (!TagCache.TryGetValue(cardId, out Sprite s) || (s == null && TagCache[cardId] != null)) TagCache[cardId] = s = CardTileCompositionV1.LoadPortraitTile(cardId) ?? CardFaceArt.FigureSprite(cardId);      // loaded once per card per session
            return s;
        }

        /// <summary>CR-1070 (P1070): the squad tag: a 36 px round card portrait to the LEFT of the unit's HP bar, in a team-coloured ring (blue = yours, red = theirs). Existing art only. Logs [UNITTAG].</summary>
        private static void AddTag(Transform track, string cardId, bool enemy)
        {
            Sprite pic = TagPortrait(cardId);
            if (TagLogged.Add(cardId + (enemy ? "|e" : "|p"))) Debug.Log("[UNITTAG] id=" + cardId + " portrait=" + (pic != null ? pic.name : "none") + " side=" + (enemy ? "enemy" : "player"));      // once per card and side
            if (pic == null) return;
            var ringGo = new GameObject("UnitTagRing", typeof(RectTransform), typeof(Image)); ringGo.transform.SetParent(track, false);
            var rr = (RectTransform)ringGo.transform; rr.anchorMin = rr.anchorMax = new Vector2(0f, 0.5f); rr.pivot = new Vector2(1f, 0.5f); rr.sizeDelta = new Vector2(40f, 40f); rr.anchoredPosition = new Vector2(-2f, 0f);
            Image ring = ringGo.GetComponent<Image>(); ring.sprite = ArcaneUiSprites.Disc(); ring.color = enemy ? new Color(0.86f, 0.22f, 0.2f, 1f) : new Color(0.25f, 0.55f, 1f, 1f); ring.raycastTarget = false;
            var maskGo = new GameObject("UnitTag", typeof(RectTransform), typeof(Image), typeof(Mask)); maskGo.transform.SetParent(ringGo.transform, false);
            var mr = (RectTransform)maskGo.transform; mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = new Vector2(2f, 2f); mr.offsetMax = new Vector2(-2f, -2f);
            Image mi = maskGo.GetComponent<Image>(); mi.sprite = ArcaneUiSprites.Disc(); mi.color = Color.white; mi.raycastTarget = false; maskGo.GetComponent<Mask>().showMaskGraphic = false;
            var pg = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)); pg.transform.SetParent(maskGo.transform, false);
            var pr = (RectTransform)pg.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;
            RawImage pi = pg.GetComponent<RawImage>(); pi.texture = pic.texture; pi.uvRect = CoverCrop.Uv(pic, 1f); pi.raycastTarget = false;      // CR-1171: cropped from the centre, never stretched
        }

        public void SetInstant(float frac)
        {
            _shown = _from = _to = Mathf.Clamp01(frac); _t = CombatPresentationTimeline.HpDrainSeconds; Apply();
        }

        public void DrainTo(float frac)
        {
            _ghostShown = _shown; _ghostTarget = Mathf.Clamp01(frac); _ghostT = 0f;
            _from = _shown; _to = _ghostTarget; _shown = _to; _t = CombatPresentationTimeline.HpDrainSeconds; Apply();
            if (MotionPolicy.ReduceMotion) { _ghostShown = _ghostTarget; _ghostT = CombatPresentationTimeline.HpDrainSeconds; }
        }

        private void Update()
        {
            if (_ghostT < CombatPresentationTimeline.HpDrainSeconds)
            {
                _ghostT += Time.unscaledDeltaTime;
                _ghostShown = CombatPresentationTimeline.HpFill(_ghostShown, _ghostTarget, _ghostT);
                ApplyGhost();
            }
            if (_shown > 0f && _shown < 0.25f && _fillImage != null && !MotionPolicy.ReduceMotion)
                _fillImage.canvasRenderer.SetAlpha(0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f)));
        }

        private void ApplyGhost()
        {
            if (_ghost == null) return;
            if (_art) { _ghost.anchorMin = new Vector2(GaugeFillX0, 0f); _ghost.anchorMax = new Vector2(GaugeFillX0 + (GaugeFillX1 - GaugeFillX0) * Mathf.Max(0.001f, _ghostShown), 1f); return; }      // P2338: the drained part is drawn inside the well too
            _ghost.anchorMax = new Vector2(Mathf.Max(0.001f, _ghostShown), 1f);
        }

        private void Apply()
        {
            if (_fill == null) return;
            if (_art) { if (_fillImage != null) _fillImage.fillAmount = Mathf.Clamp01(_shown); return; }      // P2338: the window sprite maps 0..1 to empty..full
            _fill.anchorMax = new Vector2(Mathf.Max(0.001f, _shown), 1f);
            Image fi = _fill.GetComponent<Image>();
            if (fi != null) fi.color = _shown > 0.5f ? new Color(0.35f, 0.85f, 0.4f) : _shown > 0.25f ? new Color(0.95f, 0.75f, 0.25f) : new Color(0.9f, 0.3f, 0.25f);
        }
    }

    internal sealed class FigureHudFollower : MonoBehaviour
    {
        private RectTransform _tile;
        private RectTransform _self;
        private RectTransform _canvas;

        public void Initialize(RectTransform tile)
        {
            _tile = tile; _self = (RectTransform)transform;
            Canvas canvas = tile != null ? tile.GetComponentInParent<Canvas>() : null;
            _canvas = canvas != null ? canvas.transform as RectTransform : null;
        }

        private void LateUpdate()
        {
            if (_tile == null || _self == null) return;
            BattleFigure3D figure = BattleFigure3D.For(_tile);
            if (figure == null || _canvas == null) return;
            Vector2 p = figure.FigureFootCanvas;
            Vector2 screen = new Vector2(p.x / 1920f * Screen.width, (1f - p.y / 1080f) * Screen.height);
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(_canvas, screen, _canvas.GetComponentInParent<Canvas>()?.worldCamera, out Vector3 world))
            {
                _self.position = world + Vector3.up * (figure.ModelHeight * 0.6f);
            }
        }
    }

    /// <summary>CR-75: the sideways offset of a tile during a clash (lunge + knock-back), applied on top of its resting x so both can run at once.</summary>
    public sealed class StageOffset : MonoBehaviour
    {
        public float Lunge, Knock;
        public static float ResetOffset(float from, float elapsed, float duration) => BattleMotion.ReturnToRest(from, elapsed, duration);
        private float _baseX; private bool _captured;
        public static StageOffset Of(RectTransform tile)
        {
            StageOffset o = tile.GetComponent<StageOffset>();
            if (o == null) { o = tile.gameObject.AddComponent<StageOffset>(); o._baseX = tile.anchoredPosition.x; o._captured = true; }
            return o;
        }
        private void LateUpdate()
        {
            if (!_captured) return;
            var rt = (RectTransform)transform;
            Vector2 p = rt.anchoredPosition; p.x = _baseX + Lunge + Knock; rt.anchoredPosition = p;
        }
        private void OnDisable() { if (_captured) { var rt = (RectTransform)transform; Vector2 p = rt.anchoredPosition; p.x = _baseX; rt.anchoredPosition = p; Lunge = Knock = 0f; } }
    }
}
