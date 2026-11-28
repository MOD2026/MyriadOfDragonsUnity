using System.Collections.Generic;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-97: the full-body STANDEE of a deployed unit (Assets/Resources/UI/Standees/Standee_{cardId}.png, pivot bottom-centre, figures facing right): drawn on the unit's slot instead of the card art, with a slow idle
    /// breathing (scale 1.0-1.02 in y over 2.4 s, random phase) and a 2 px bob, the spell-cast raise (goblin shaman: 1.08 for 200 ms with a glow ring), a white-silhouette hit flash and the death tilt-and-fall.
    /// Presentation only; the lunge / knock-back offsets live on the tile (<see cref="StageOffset"/>), this component owns the body. Reduced Motion: static.
    /// </summary>
    public sealed class StandeeVisual : MonoBehaviour
    {
        public const float IdlePeriod = 2.4f, BreathAmount = 0.02f, BobPx = 2f, RaiseScale = 1.08f, RaiseSeconds = 0.2f;
        public const float StandeeHeight = 160f;      // CR-184: 1.35x; the feet stay on the base, the head may rise above the cell       // about 150 px for a 224 px slot: scaled to this build's 208 px slot
        public const string ResourceRoot = "UI/Standees/Standee_";

        public FigureMotionRig Rig; public RectTransform Body; public Image BodyImage; public bool Enemy, Archer; public float Depth = 1f;
        public float Phase; public bool Dying;
        /// <summary>CR-473: the container the body, the stone base and the HP bar live in; it is moved so the FEET stand on the painted oval of the slot (BattleOvals), whatever the layout above puts the tile at.</summary>
        public RectTransform Pin;
        /// <summary>Distance from the tile bottom to the top of the visible figure (the head), tile-local px: the HP bar goes above it.</summary>
        public float HeadTop;
        /// <summary>The HP bar track of this unit (set by UnitHpBar.Attach) so the pin can keep it clear of the HUD.</summary>
        public RectTransform BarRect; public float BarOffset = 4f;
        public const float FeetLine = 28f, BarHeight = 22f, MinBarTopCanvasY = 190f;
        private RectTransform _root; private Vector2 _pinned;
        private float _w0, _h0, _visWFrac, _visFrac, _padFrac, _fitK = 1f;      // the size at Build and the share of the figure that is opaque, so the fit to the oval can rescale it about the feet
        private bool _figureFitLogged;
        /// <summary>CR-105: the AN sprite-sheet animation (idle loop + select reaction), or null when the card has none (then the code idle below runs).</summary>
        public StandeeAnimPlayer Anim;
        /// <summary>CR-179: figures with an animation sheet hold their first frame until the fight starts; the loop plays only in Combat (and never under Reduced Motion).</summary>
        public static bool CombatActive;
        private Image _silhouette, _ring;
        private float _raiseT = -1f, _flash;
        private float _baseY;
        private static readonly Dictionary<Sprite, Sprite> Silhouettes = new Dictionary<Sprite, Sprite>();
        private static readonly HashSet<Sprite> NoSilhouette = new HashSet<Sprite>();      // CR-454: sprites whose texture cannot be read (player builds): never retried

        public static Sprite SpriteFor(string cardId) => string.IsNullOrEmpty(cardId) ? null : Resources.Load<Sprite>(ResourceRoot + cardId) ?? CardFaceArt.FigureSprite(cardId);      // CR-177 E3: every unit stands as its realistic figure (premium when it exists), not a framed card

        /// <summary>Plain, testable: the vertical idle scale and bob at time <paramref name="t"/> (seconds) for a unit with <paramref name="phase"/> (0..1).</summary>
        public static void IdlePose(float t, float phase, out float scaleY, out float bobPx)
        {
            float s = Mathf.Sin((t / IdlePeriod + phase) * Mathf.PI * 2f);
            scaleY = 1f + BreathAmount * (0.5f + 0.5f * s);
            bobPx = BobPx * s;
        }

        /// <summary>Plain, testable: the raise multiplier 1.0 -> 1.08 -> 1.0 over 200 ms.</summary>
        public static float RaiseFactor(float t) => t < 0f || t > RaiseSeconds ? 1f : 1f + (RaiseScale - 1f) * Mathf.Sin(t / RaiseSeconds * Mathf.PI);

        public const float FigureBoost = 1.3f; public const float FrontRowWidth = 150f; public const float FrontRowHeight = 190f;      // CR-310: about 150 px wide at the front row; the back row 85 percent
        /// <summary>The opaque height of a sprite as a fraction of its rect, and the empty fraction under its feet (from the sprite's tight mesh; a full-rect mesh reports 1 and 0).</summary>
        public static void VisibleBounds(Sprite sp, out float visFrac, out float padBottomFrac)
        {
            visFrac = 1f; padBottomFrac = 0f;
            Vector2[] v = sp.vertices; if (v == null || v.Length < 3 || sp.rect.height < 1f) return;
            float ppu = sp.pixelsPerUnit, min = float.MaxValue, max = float.MinValue;
            foreach (Vector2 p in v) { float y = p.y * ppu + sp.pivot.y; if (y < min) min = y; if (y > max) max = y; }
            float h = sp.rect.height; visFrac = Mathf.Clamp01((max - min) / h); padBottomFrac = Mathf.Clamp01(min / h);
        }

        private static float VisibleWidthFrac(Sprite sp)
        {
            Vector2[] v = sp.vertices; if (v == null || v.Length < 3 || sp.rect.width < 1f) return 1f;
            float ppu = sp.pixelsPerUnit, min = float.MaxValue, max = float.MinValue;
            foreach (Vector2 p in v) { float x = p.x * ppu + sp.pivot.x; if (x < min) min = x; if (x > max) max = x; }
            return Mathf.Clamp01((max - min) / sp.rect.width);
        }

        public static StandeeVisual Build(RectTransform tile, Sprite sprite, bool enemy, bool archer, float footY, string cardId = null, float depth = 1f)
        {
            StandeeAnimLibrary.TryGet(cardId, out StandeeAnimPlayer anim);               // CR-105/CR-495: a figure with a PACKED AN idle sheet is animated (none are packed now), the rest keep the static image and the code idle
            if (anim != null) sprite = anim.Idle[0];
            var pinGo = new GameObject("FeetPin", typeof(RectTransform)); pinGo.transform.SetParent(tile, false);
            var pin = (RectTransform)pinGo.transform; pin.anchorMin = Vector2.zero; pin.anchorMax = Vector2.one; pin.offsetMin = pin.offsetMax = Vector2.zero;      // CR-473: the same rect as the tile; only its position is corrected
            var go = new GameObject("Standee", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(pin, false);
            var r = (RectTransform)go.transform;
            // CR-347: every figure is normalised by its art bounds: its VISIBLE height (the opaque mesh, not the padded rect) is 78 percent of the row's height cap (FrontRowHeight x depth), its feet (the lowest opaque row) sit on footY,
            // and its visible width never exceeds the recess width (about 215 x depth). The same rule for both sides.
            float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            VisibleBounds(sprite, out float visFrac, out float padBottomFrac);
            float cap = FrontRowHeight * depth, h = cap * 0.78f * FigureBoost / Mathf.Max(0.3f, visFrac), w = h * aspect;      // CR-364: figures about 1.3x (the recesses were too big for them); the head may rise above the recess
            float visW = w * Mathf.Max(0.3f, VisibleWidthFrac(sprite)), wCap = BattleOvals.WidthForDepth(depth) * BattleOvals.FigureWidthFraction;      // CR-473: at most 80 percent of the painted oval wide (it was 215 x depth x 1.3, wider than the oval)
            if (visW > wCap) { float k = wCap / visW; h *= k; w *= k; }
            float headTop = footY + h * visFrac;      // before the pad shift: the top of the visible figure above the tile bottom
            footY -= padBottomFrac * h;      // the lowest opaque row, not the rect's bottom edge, stands on the recess
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0f);
            r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(0f, footY);
            Image im = go.GetComponent<Image>(); im.sprite = sprite; im.raycastTarget = false; im.preserveAspect = true;
            var sv = tile.gameObject.AddComponent<StandeeVisual>();
            sv.Anim = anim;
            sv.Rig = FigureMotionRig.Attach(im, cardId ?? "unit");      // CR-359: breathing warp, cape, pulse, rim and shadow while placing; rim only in combat (the sheet animation runs)
            sv.Body = r; sv.BodyImage = im; sv.Enemy = enemy; sv.Archer = archer; sv.Depth = depth; sv._baseY = footY; sv.Pin = pin; sv.HeadTop = headTop;
            sv._w0 = w; sv._h0 = h; sv._visWFrac = Mathf.Max(0.3f, VisibleWidthFrac(sprite)); sv._visFrac = visFrac; sv._padFrac = padBottomFrac;
            sv.Phase = Random.value;
            r.localScale = new Vector3(enemy ? -1f : 1f, 1f, 1f);          // the enemy side faces the other way
            return sv;
        }

        /// <summary>CR-473: every frame (outside a lunge or knock, which move the tile) the feet are put on the oval of this slot: the nearest painted oval of the unit's side to the tile centre, the feet a little below its centre; the HP bar above the head, clear of the HUD.</summary>
        private void LateUpdate() { PinNow(); }

        /// <summary>CR-508c: the feet of the figure in canvas px (1920x1080, top-left origin) as the pin leaves them. Call <see cref="PinNow"/> first.</summary>
        public Vector2 FeetCanvas()
        {
            if (Pin == null || _root == null) return Vector2.zero;
            var tile = (RectTransform)transform;
            return ToCanvas(tile.TransformPoint(new Vector3(Pin.anchoredPosition.x, tile.rect.yMin + FeetLine + Pin.anchoredPosition.y, 0f)));
        }

        /// <summary>CR-508c: the centre of the tile in canvas px, before any pin. Call <see cref="PinNow"/> first (it finds the root).</summary>
        public Vector2 TileCanvas() => _root == null ? Vector2.zero : ToCanvas(((RectTransform)transform).TransformPoint(((RectTransform)transform).rect.center));

        /// <summary>P2338: the lane and slot of a PLAYER tile from the board hierarchy: the container "Lane_Front/Middle/Back" it sits in and its cell's position there (clamped to 0..2).</summary>
        private bool TryOwnLaneSlot(out Lane laneOut, out int slotOut)
        {
            laneOut = Lane.Front; slotOut = 0;
            Transform cell = transform;
            for (Transform up = transform.parent; up != null; cell = up, up = up.parent)
                if (up.name.StartsWith("Lane_") && System.Enum.TryParse(up.name.Substring(5), out Lane parsedLane)) { laneOut = parsedLane; slotOut = Mathf.Clamp(cell.GetSiblingIndex(), 0, 2); return true; }
            return false;
        }

        /// <summary>The body of LateUpdate as a plain method (EditMode cannot run LateUpdate): puts the feet on the ring of this slot.</summary>
        public void PinNow()
        {
            if (Pin == null || Dying) return;
            if (_root == null) { for (Transform t = transform.parent; t != null && _root == null; t = t.parent) if (t.name == "BattlePresentationRoot") _root = t as RectTransform; if (_root == null) return; }
            StageOffset so = GetComponent<StageOffset>();
            if (so != null && (Mathf.Abs(so.Lunge) + Mathf.Abs(so.Knock)) > 0.01f) return;      // moving: keep the pin as it was
            var tile = (RectTransform)transform;
            Vector2 centre = ToCanvas(tile.TransformPoint(new Vector3(0f, tile.rect.yMin + FeetLine, 0f)));      // the same point for both sides: where the feet stand unpinned (the tile centre sat a half tile above the ring and, on the red side, nearer the wrong ring)
            BattleFigurePlacement placement = Enemy ? GetComponent<BattleFigurePlacement>() : null;
            bool placedEnemy = placement != null && placement.Enemy;
            BattleOvals.Oval oval = default;
            bool found = placedEnemy
                ? (oval = BoardMap.RingFor(true, (Lane)Mathf.Clamp(placement.Row, 0, 2), Mathf.Clamp(placement.Column, 0, 2))).W > 0f
                : BattleOvals.TryNearest(Enemy, centre, out oval) || BattleOvals.TryNearestRing(Enemy, centre, out oval);
            if (!found && !Enemy && TryOwnLaneSlot(out Lane ownLane, out int ownSlot))
            {      // P2338: no ring within reach of where the layout left this figure: it stands on the ring of the lane and slot it was placed in (BoardMap, the same mapping the enemy uses), not between circles
                oval = BoardMap.RingFor(false, ownLane, ownSlot); found = oval.W > 0f;
            }
            if (!found) {      // FR: a double-slot unit (tile midway between two rings) now stands ON its first ring instead of floating between them
                 Pin.anchoredPosition = Vector2.zero; _pinned = Vector2.zero; return; }
            FitTo(BattleOvals.MaxFigureWidth(oval, Enemy), BattleOvals.MaxFigureHeight(oval, Enemy));      // never wider than 80 percent of the oval, never taller than 1.15 x the row pitch (so it cannot cover the row above's HP bar)
            OrderRow(tile, oval.Y);
            Vector3 rest = tile.TransformPoint(new Vector3(0f, tile.rect.yMin + FeetLine, 0f));      // where the feet stand without the pin
            Vector2 feet = BattleOvals.FeetPoint(oval);
            Vector3 target = _root.TransformPoint(new Vector3((feet.x / 1920f - 0.5f) * _root.rect.width, (0.5f - feet.y / 1080f) * _root.rect.height, 0f));
            Vector3 local = tile.InverseTransformVector(target - rest);
            Pin.anchoredPosition = new Vector2(local.x, local.y); _pinned = Pin.anchoredPosition;
            if (!_figureFitLogged)
            {
                _figureFitLogged = true;
                BattleFigurePlacement fitPlacement = GetComponent<BattleFigurePlacement>();
                int row = fitPlacement != null ? Mathf.Clamp(fitPlacement.Row, 0, 2) : (Enemy && placedEnemy ? Mathf.Clamp(placement.Row, 0, 2) : -1);
                int column = placedEnemy ? Mathf.Clamp(placement.Column, 0, 2) : Mathf.Clamp(tile.GetSiblingIndex(), 0, 2);
                Vector2 ring = BattleOvals.FeetPoint(oval);
                Debug.Log($"[FIGUREFIT] id={(BodyImage != null && BodyImage.sprite != null ? BodyImage.sprite.name : "standee")} row={row} col={column} heightPx={_h0 * _fitK:0} rowPitchPx={BattleOvals.RowPitch(Enemy, oval):0} footY={FeetCanvas().y:0} ringY={ring.y:0}");
            }
            if (BarRect != null)
            {
                float top = HeadTop + BarOffset;      // tile-local: the bar sits just above the head ...
                float headCanvasY = ToCanvas(tile.TransformPoint(new Vector3(_pinned.x, tile.rect.yMin + HeadTop + _pinned.y, 0f))).y;
                float barTopCanvas = headCanvasY - BarOffset - BarHeight;
                if (barTopCanvas < MinBarTopCanvasY) top -= (MinBarTopCanvasY - barTopCanvas);      // ... but never into the top HUD (the avatar plates end at y 182)
                BarRect.offsetMin = new Vector2(BarRect.offsetMin.x, top); BarRect.offsetMax = new Vector2(BarRect.offsetMax.x, top + BarHeight);
            }
        }

        /// <summary>Scales the figure about its feet so its visible width is at most <paramref name="maxVisibleWidth"/> (never enlarges it).</summary>
        private void FitTo(float maxVisibleWidth, float maxVisibleHeight = float.MaxValue)
        {
            if (_w0 <= 0f) return;
            float k = Mathf.Clamp01(maxVisibleWidth / Mathf.Max(1f, _w0 * _visWFrac));
            if (maxVisibleHeight < float.MaxValue) k = Mathf.Min(k, Mathf.Clamp01(maxVisibleHeight / Mathf.Max(1f, _h0 * _visFrac)));
            if (Mathf.Abs(k - _fitK) < 0.001f) return;
            _fitK = k; Body.sizeDelta = new Vector2(_w0 * k, _h0 * k);
            _baseY = FeetLine - _padFrac * _h0 * k; HeadTop = FeetLine + _visFrac * _h0 * k;
            if (BarRect != null) { BarRect.offsetMin = new Vector2(BarRect.offsetMin.x, HeadTop + BarOffset); BarRect.offsetMax = new Vector2(BarRect.offsetMax.x, HeadTop + BarOffset + BarHeight); }
        }

        private static readonly Dictionary<RectTransform, float> RowY = new Dictionary<RectTransform, float>();
        private static readonly List<RectTransform> RowScratch = new List<RectTransform>();

        /// <summary>Draw rows back to front: the row containers (BoardRow_*, anchored panels, no layout group) that hold units are re-ordered among their own sibling slots by ring Y (top of the screen first), so a lower (front) unit overlaps the row above it and not the other way round. Only re-orders when out of order.</summary>
        private static void OrderRow(RectTransform tile, float ringY)
        {
            Transform lane = tile.parent; Transform row = lane != null ? lane.parent : null; if (row == null || row.parent == null || !row.name.StartsWith("BoardRow")) return;
            var rowRt = (RectTransform)row; RowY[rowRt] = ringY;
            Transform host = row.parent; RowScratch.Clear();
            var dead = (List<RectTransform>)null;
            foreach (var kv in RowY) { if (kv.Key == null) { (dead ?? (dead = new List<RectTransform>())).Add(kv.Key); continue; } if (kv.Key.parent == host) RowScratch.Add(kv.Key); }
            if (dead != null) { foreach (var d in dead) RowY.Remove(d); }
            int n = RowScratch.Count; if (n < 2) return;
            var slots = new int[n]; for (int i = 0; i < n; i++) slots[i] = RowScratch[i].GetSiblingIndex();
            System.Array.Sort(slots);
            RowScratch.Sort((a, b) => { int c = RowY[a].CompareTo(RowY[b]); return c != 0 ? c : a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()); });
            bool ordered = true; for (int i = 0; i < n; i++) if (RowScratch[i].GetSiblingIndex() != slots[i]) { ordered = false; break; }
            if (ordered) return;
            for (int pass = 0; pass < 4; pass++)      // moving one sibling shifts the others, so repeat until every row sits in its slot
            {
                for (int i = 0; i < n; i++) RowScratch[i].SetSiblingIndex(slots[i]);
                bool ok = true; for (int i = 0; i < n; i++) if (RowScratch[i].GetSiblingIndex() != slots[i]) { ok = false; break; }
                if (ok) break;
            }
        }

        private Vector2 ToCanvas(Vector3 world)
        {
            Vector3 l = _root.InverseTransformPoint(world);
            return new Vector2((l.x / Mathf.Max(1f, _root.rect.width) + 0.5f) * 1920f, (0.5f - l.y / Mathf.Max(1f, _root.rect.height)) * 1080f);
        }

        private void Update()
        {
            if (Body == null || Dying) return;
            if (Rig != null) Rig.RimOnly = CombatActive;      // CR-359: the sheet animation runs in combat: rim light only
            float flip = Enemy ? -1f : 1f;
            if (Anim != null && Anim.Stale) Anim = null;                              // CR-107: the sheets were unloaded (battle over): stop using them
            if (Anim != null)
            {
                // AN animation: idle loop at the sheet's fps, the reaction plays once and chains back to idle; Reduced Motion shows the first idle frame only. No code breathing or bob on top.
                Anim.State.ReducedMotion = MotionPolicy.ReduceMotion || !CombatActive;
                Anim.State.Advance(Time.deltaTime);
                Sprite frame = Anim.Current;
                if (BodyImage.sprite != frame) BodyImage.sprite = frame;
                Body.localScale = new Vector3(flip, 1f, 1f);
                Body.anchoredPosition = new Vector2(0f, _baseY);
                return;
            }
            if (_raiseT >= 0f) { _raiseT += Time.deltaTime; if (_raiseT > RaiseSeconds) { _raiseT = -1f; if (_ring != null) _ring.gameObject.SetActive(false); } }
            float raise = RaiseFactor(_raiseT);
            if (MotionPolicy.ReduceMotion) { Body.localScale = new Vector3(flip, 1f, 1f); return; }
            IdlePose(Time.unscaledTime, Phase, out float sy, out float bob);
            Body.localScale = new Vector3(flip * raise, sy * raise, 1f);
            Body.anchoredPosition = new Vector2(0f, _baseY + bob);
            // P2364: no sideways weight shift and no roll in the idle (it swayed the standees left-right like a boat): the vertical breath above is the whole idle. BattleMotion.Idle stays as data for the tests.      // CR-446: the slow weight shift on top of the breathing
            if (_ring != null && _ring.gameObject.activeSelf) { Color c = _ring.color; c.a = 0.85f * Mathf.Sin(Mathf.Clamp01(_raiseT / RaiseSeconds) * Mathf.PI); _ring.color = c; }
        }

        /// <summary>CR-105: the 'select' reaction clip, played once then back to idle: when the figure is chosen, and as the 'act' beat when the unit attacks or a spell is cast. False when the figure has no reaction clip.</summary>
        public bool PlayReaction() => Anim != null && !Dying && Anim.State.Trigger();

        /// <summary>The spell-cast raise (goblin shaman): scale 1.08 for 200 ms with a coloured glow ring behind the figure.</summary>
        public void Raise(Color ringColor)
        {
            if (Dying || MotionPolicy.ReduceMotion) return;
            if (_ring == null)
            {
                var go = new GameObject("RaiseRing", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false); go.transform.SetAsFirstSibling();
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0.35f); r.sizeDelta = new Vector2(150f, 150f); r.anchoredPosition = new Vector2(0f, _baseY + 40f);
                _ring = go.GetComponent<Image>(); _ring.sprite = CombatFx.Ring(); _ring.raycastTarget = false;
            }
            _ring.color = new Color(ringColor.r, ringColor.g, ringColor.b, 0f); _ring.gameObject.SetActive(true);
            _raiseT = 0f;
        }

        /// <summary>White-silhouette hit flash (0 = none, 1 = full white): the figure's own alpha shape in solid white, drawn over it.</summary>
        public void SetFlash(float a)
        {
            _flash = a;
            if (Anim != null)
            {
                // the AN sheets are not CPU-readable (too big), so no silhouette can be cut: an animated figure flashes as a red-white tint instead
                BodyImage.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.45f, 1f), Mathf.Clamp01(a));
                return;
            }
            if (_silhouette == null)
            {
                Sprite sil = SilhouetteOf(BodyImage.sprite);
                if (sil == null)
                {
                    BodyImage.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.45f, 1f), Mathf.Clamp01(a));      // CR-454: no readable texture to cut a silhouette from: the same red-white tint as an animated figure (the flash is never silently lost)
                    return;
                }
                var go = new GameObject("Flash", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(Body, false);
                var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                _silhouette = go.GetComponent<Image>(); _silhouette.sprite = sil; _silhouette.raycastTarget = false; _silhouette.preserveAspect = true;
            }
            _silhouette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }

        private static Sprite SilhouetteOf(Sprite src)
        {
            if (src == null) return null;
            if (Silhouettes.TryGetValue(src, out Sprite cached) && cached != null) return cached;
            if (NoSilhouette.Contains(src)) return null;
            try
            {
                Texture2D t = src.texture;
                Rect rc = src.rect;
                Color32[] px = t.GetPixels32();
                var outTex = new Texture2D((int)rc.width, (int)rc.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var o = new Color32[(int)rc.width * (int)rc.height];
                for (int y = 0; y < (int)rc.height; y++)
                    for (int x = 0; x < (int)rc.width; x++)
                    {
                        Color32 c = px[((int)rc.y + y) * t.width + (int)rc.x + x];
                        o[y * (int)rc.width + x] = new Color32(255, 255, 255, c.a);
                    }
                outTex.SetPixels32(o); outTex.Apply(false, false);
                Sprite s = Sprite.Create(outTex, new Rect(0f, 0f, rc.width, rc.height), new Vector2(0.5f, 0f), 100f);
                Silhouettes[src] = s; return s;
            }
            catch (System.Exception) { NoSilhouette.Add(src); return null; }     // CR-454: a non-readable texture throws ArgumentException (not UnityException) in a player build; it escaped, killed HitRoutine at the first flash frame (no knock, no death pose)
        }

        /// <summary>The death pose at progress <paramref name="p"/> (0..1): tilt up to 70 degrees (away from the facing) and fall 24 px.</summary>
        public static void DeathPose(float p, bool enemy, out float zRotation, out float fallPx)
        {
            zRotation = (enemy ? -1f : 1f) * 70f * p;
            fallPx = 24f * p;
        }
    }
}
