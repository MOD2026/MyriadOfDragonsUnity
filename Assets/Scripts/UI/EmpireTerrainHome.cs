using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-537 step 1: the Empire hub on the APPROVED terrain (APPROVED_ART/EMPIRE/Empire_Terrain_Approved_2026-10-11_5760x3240.png, about 3x the screen), a drag-to-scroll painted overview with the buildings already on it.
    /// The picture ships as 12 tiles of 960x720 (Resources/UI/EmpireTerrain/Terrain_r&lt;row&gt;_c&lt;col&gt;, the 5760x3240 original downscaled to 3840x2160 and cut so every texture stays inside the 1024 cap); the world is
    /// 5760x3240 canvas units, so the NATIVE pixel positions of the placement sheet (docs: Empire_Terrain_Approved_2026-10-11_PLACEMENT_SHEET.md) are canvas units here.
    /// On top of the painted plates (they are blank) the game draws each building's name and level, and over each building a tappable hotspot (at least 56 px) that takes the same route as a tap on a building anywhere else
    /// (<see cref="OnBuildingTapped"/>). Pure layout and input: nothing is saved and no rule is read except a building's level.
    /// </summary>
    public sealed class EmpireTerrainHome
    {
        public const string TileFolder = "UI/EmpireTerrain/";
        public const int TileCols = 4, TileRows = 3;
        public const float WorldW = 5760f, WorldH = 3240f, ViewW = 1920f, ViewH = 1080f;
        public const float MinHit = 56f;

        /// <summary>One building as measured on the terrain: its plate rect (x0, y0, x1, y1), the medallion centre and radius, all in native pixels (top-left origin).</summary>
        public struct Spot
        {
            public EmpireBuildingKind Kind; public Rect Plate; public Vector2 Medallion; public float Radius;
            public Spot(EmpireBuildingKind kind, float x0, float y0, float x1, float y1, float mx, float my, float r) { Kind = kind; Plate = Rect.MinMaxRect(x0, y0, x1, y1); Medallion = new Vector2(mx, my); Radius = r; }
            /// <summary>The tap area: the plate and the medallion with room above for the painted building (about 170 px), never smaller than <see cref="MinHit"/>.</summary>
            public Rect Hotspot
            {
                get
                {
                    float x0 = Plate.xMin - 30f, x1 = Plate.xMax + 30f, y0 = Medallion.y - Radius - 170f, y1 = Plate.yMax + 10f;
                    return Rect.MinMaxRect(x0, y0, Mathf.Max(x1, x0 + MinHit), Mathf.Max(y1, y0 + MinHit));
                }
            }
        }

        /// <summary>The ten buildings on the terrain (the Guild Hall has no baked plate; it is an activity marker, CR-537 step 2).</summary>
        public static readonly Spot[] Spots =
        {
            new Spot(EmpireBuildingKind.Castle,          2549, 625, 2931, 704, 2726, 549, 87),
            new Spot(EmpireBuildingKind.Academy,         1152, 869, 1534, 946, 1332, 791, 81),
            new Spot(EmpireBuildingKind.Quarry,          3818, 646, 4216, 727, 4019, 570, 79),
            new Spot(EmpireBuildingKind.Barracks,        1072, 1458, 1467, 1535, 1265, 1376, 95),
            new Spot(EmpireBuildingKind.TrainingGrounds, 3775, 1340, 4180, 1418, 3971, 1254, 88),
            new Spot(EmpireBuildingKind.Storage,         2230, 1722, 2603, 1800, 2408, 1642, 93),
            new Spot(EmpireBuildingKind.Embassy,         4794, 1699, 5197, 1779, 4994, 1619, 91),
            new Spot(EmpireBuildingKind.Prison,          3605, 2068, 4004, 2146, 3808, 1987, 92),
            new Spot(EmpireBuildingKind.TreeOfKnowledge, 801, 2208, 1182, 2286, 978, 2117, 89),
            new Spot(EmpireBuildingKind.Gate,            4502, 2563, 4905, 2647, 4698, 2486, 92),
        };

        /// <summary>Called with the tapped building's kind (EmpirePresenter routes it to the building side sheet).</summary>
        public Action<EmpireBuildingKind> OnBuildingTapped;

        public RectTransform Root { get; private set; }
        public ScrollRect Scroll { get; private set; }
        public RectTransform Content { get; private set; }
        private readonly Text[] _plateTexts = new Text[Spots.Length];
        private readonly Button[] _hotspots = new Button[Spots.Length];

        /// <summary>True when the terrain tiles are in the build (a build without them keeps the earlier Empire scene).</summary>
        public static bool Available => Resources.Load<Sprite>(TileFolder + "Terrain_r0_c0") != null;

        /// <summary>The scroll offset (top-left corner of the viewport, native px) that centres a point, kept inside the picture: clamp(centre - (960, 540), (0, 0), (3840, 2160)).</summary>
        public static Vector2 OffsetCentring(Vector2 point)
        {
            return new Vector2(Mathf.Clamp(point.x - ViewW * 0.5f, 0f, WorldW - ViewW), Mathf.Clamp(point.y - ViewH * 0.5f, 0f, WorldH - ViewH));
        }

        public static EmpireTerrainHome Build(Transform parent, Font font, Action<EmpireBuildingKind> onTap)
        {
            if (parent == null || !Available) return null;
            var h = new EmpireTerrainHome { OnBuildingTapped = onTap };

            var rootGo = new GameObject("EmpireTerrainHome", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
            rootGo.transform.SetParent(parent, false);
            h.Root = (RectTransform)rootGo.transform;
            h.Root.anchorMin = Vector2.zero; h.Root.anchorMax = Vector2.one; h.Root.offsetMin = h.Root.offsetMax = Vector2.zero;
            Image catcher = rootGo.GetComponent<Image>(); catcher.color = new Color(0.03f, 0.04f, 0.06f, 1f); catcher.raycastTarget = true;      // an opaque floor under the terrain: the drag works everywhere on the screen

            var contentGo = new GameObject("TerrainContent", typeof(RectTransform));
            contentGo.transform.SetParent(h.Root, false);
            h.Content = (RectTransform)contentGo.transform;
            h.Content.anchorMin = h.Content.anchorMax = h.Content.pivot = new Vector2(0f, 1f);
            h.Content.sizeDelta = new Vector2(WorldW, WorldH);

            float tw = WorldW / TileCols, th = WorldH / TileRows;
            for (int r = 0; r < TileRows; r++)
                for (int c = 0; c < TileCols; c++)
                {
                    var tg = new GameObject("Terrain_r" + r + "_c" + c, typeof(RectTransform), typeof(Image));
                    tg.transform.SetParent(h.Content, false);
                    var rt = (RectTransform)tg.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    rt.sizeDelta = new Vector2(tw + 1f, th + 1f);      // one unit of overlap: no seam between tiles
                    rt.anchoredPosition = new Vector2(c * tw, -r * th);
                    Image im = tg.GetComponent<Image>(); im.sprite = Resources.Load<Sprite>(TileFolder + "Terrain_r" + r + "_c" + c); im.preserveAspect = false; im.raycastTarget = false;
                    im.enabled = im.sprite != null;
                }

            for (int i = 0; i < Spots.Length; i++)
            {
                Spot s = Spots[i];
                // the building's name and level on its (blank) painted plate
                var pillGo = new GameObject("PlatePill_" + s.Kind, typeof(RectTransform), typeof(Image));      // a dark pill behind the label so it reads on any terrain
                pillGo.transform.SetParent(h.Content, false);
                PlaceTopLeft((RectTransform)pillGo.transform, s.Plate);
                Image pill = pillGo.GetComponent<Image>(); pill.sprite = ArcaneUiSprites.Disc(); pill.color = new Color(0.03f, 0.04f, 0.07f, 0.78f); pill.raycastTarget = false;
                var tg = new GameObject("PlateText_" + s.Kind, typeof(RectTransform), typeof(Text));
                tg.transform.SetParent(h.Content, false);
                PlaceTopLeft((RectTransform)tg.transform, s.Plate);
                Text t = tg.GetComponent<Text>();
                t.font = font != null ? font : MyriadOfDragons.UI.BodyFont.Regular(); t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
                t.color = new Color(0.96f, 0.9f, 0.74f); t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 40;
                var sh = tg.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
                h._plateTexts[i] = t;

                // the tap area over the painted building
                var hg = new GameObject("Hit_" + s.Kind, typeof(RectTransform), typeof(Image), typeof(Button));
                hg.transform.SetParent(h.Content, false);
                PlaceTopLeft((RectTransform)hg.transform, s.Hotspot);
                Image hi = hg.GetComponent<Image>(); hi.color = new Color(0f, 0f, 0f, 0f); hi.raycastTarget = true;
                Button b = hg.GetComponent<Button>(); b.targetGraphic = hi; b.transition = Selectable.Transition.None;
                EmpireBuildingKind kind = s.Kind;
                b.onClick.AddListener(() => { if (h.OnBuildingTapped != null) h.OnBuildingTapped(kind); });
                h._hotspots[i] = b;
            }

            ScrollRect sr = rootGo.GetComponent<ScrollRect>();
            sr.viewport = h.Root; sr.content = h.Content; sr.horizontal = true; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.inertia = true; sr.decelerationRate = 0.12f; sr.scrollSensitivity = 40f;
            h.Scroll = sr;

            h.CenterOn(EmpireBuildingKind.Castle);
            h.Refresh(SaveManager.SaveData);
            return h;
        }

        private static void PlaceTopLeft(RectTransform rt, Rect px)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(px.width, px.height);
            rt.anchoredPosition = new Vector2(px.xMin, -px.yMin);
        }

        public const float MinZoom = 0.5f, MaxZoom = 1.25f;
        /// <summary>The scale of the picture (1 = native: the screen shows a third of the width; 0.5 = the whole 5760 px is 2880 wide).</summary>
        public float Zoom { get; private set; } = 1f;

        /// <summary>Zooms about the middle of the screen and keeps the picture covering the screen.</summary>
        public void SetZoom(float z)
        {
            if (Content == null) return;
            z = Mathf.Clamp(z, MinZoom, MaxZoom);
            Vector2 c = Content.anchoredPosition;
            Vector2 local = new Vector2((ViewW * 0.5f - c.x) / Zoom, (-ViewH * 0.5f - c.y) / Zoom);      // the content point under the screen centre
            Zoom = z; Content.localScale = new Vector3(z, z, 1f);
            float sw = WorldW * z, sh = WorldH * z;
            Vector2 p = new Vector2(ViewW * 0.5f - local.x * z, -ViewH * 0.5f - local.y * z);
            Content.anchoredPosition = new Vector2(Mathf.Clamp(p.x, Mathf.Min(0f, ViewW - sw), 0f), Mathf.Clamp(p.y, 0f, Mathf.Max(0f, sh - ViewH)));
            if (Scroll != null) Scroll.StopMovement();
        }

        /// <summary>Scrolls so a building is in the middle of the screen (clamped to the picture).</summary>
        public void CenterOn(EmpireBuildingKind kind)
        {
            if (Content == null) return;
            foreach (Spot s in Spots)
                if (s.Kind == kind) { Vector2 o = OffsetCentring(s.Medallion); Content.anchoredPosition = new Vector2(-o.x, o.y); return; }
        }

        public const string MarkerMedallion = "UI/Empire3DV1/pieces/Medallion_Empty", LockIcon = "UI/ActivitiesHub3DV1/pieces/Icon_Lock";
        public const float MarkerSize = 150f;

        /// <summary>
        /// CR-537 step 2: an ACTIVITY MARKER on the terrain (the UX28 layout: a medallion with the feature's icon and its name under it) at a native-pixel position. Enabled = a tap opens the feature; disabled (its release flag is off) = the same
        /// medallion greyed with a lock and no action. The tap area is the medallion plus its label, never below <see cref="MinHit"/>. Returns the marker's root.
        /// </summary>
        public RectTransform AddMarker(string id, string label, Vector2 centre, Sprite icon, bool enabled, Action onTap, Font font)
        {
            if (Content == null) return null;
            var go = new GameObject("Marker_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(Content, false);
            var rt = (RectTransform)go.transform;
            const float w = 230f, h = MarkerSize + 70f;
            PlaceTopLeft(rt, new Rect(centre.x - w * 0.5f, centre.y - MarkerSize * 0.5f - 10f, Mathf.Max(w, MinHit), Mathf.Max(h, MinHit)));
            Image hit = go.GetComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = hit; b.transition = Selectable.Transition.None; b.interactable = enabled;
            if (enabled && onTap != null) b.onClick.AddListener(() => onTap());

            Color tint = enabled ? Color.white : new Color(0.55f, 0.55f, 0.58f, 1f);
            var mg = new GameObject("Medallion", typeof(RectTransform), typeof(Image)); mg.transform.SetParent(rt, false);
            var mr = (RectTransform)mg.transform; mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 1f); mr.pivot = new Vector2(0.5f, 1f); mr.sizeDelta = new Vector2(MarkerSize, MarkerSize); mr.anchoredPosition = new Vector2(0f, -10f);
            Image mi = mg.GetComponent<Image>(); mi.sprite = Resources.Load<Sprite>(MarkerMedallion); mi.preserveAspect = true; mi.raycastTarget = false; mi.color = tint; mi.enabled = mi.sprite != null;

            Sprite shown = enabled ? icon : (Resources.Load<Sprite>(LockIcon) ?? icon);
            if (shown != null)
            {
                var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ig.transform.SetParent(mr, false);
                var ir = (RectTransform)ig.transform; ir.anchorMin = new Vector2(0.2f, 0.2f); ir.anchorMax = new Vector2(0.8f, 0.8f); ir.offsetMin = ir.offsetMax = Vector2.zero;
                Image ii = ig.GetComponent<Image>(); ii.sprite = shown; ii.preserveAspect = true; ii.raycastTarget = false; ii.color = tint;
            }

            var lpg = new GameObject("LabelPill", typeof(RectTransform), typeof(Image)); lpg.transform.SetParent(rt, false);
            var lpr = (RectTransform)lpg.transform; lpr.anchorMin = new Vector2(0.04f, 0f); lpr.anchorMax = new Vector2(0.96f, 0f); lpr.pivot = new Vector2(0.5f, 0f); lpr.sizeDelta = new Vector2(0f, 48f); lpr.anchoredPosition = new Vector2(0f, 4f);
            Image lpi = lpg.GetComponent<Image>(); lpi.sprite = ArcaneUiSprites.Disc(); lpi.color = new Color(0.03f, 0.04f, 0.07f, 0.78f); lpi.raycastTarget = false;
            var lg = new GameObject("Label", typeof(RectTransform), typeof(Text)); lg.transform.SetParent(rt, false);
            var lr = (RectTransform)lg.transform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f); lr.sizeDelta = new Vector2(0f, 56f); lr.anchoredPosition = Vector2.zero;
            Text lt = lg.GetComponent<Text>(); lt.font = font != null ? font : MyriadOfDragons.UI.BodyFont.Regular(); lt.text = label.ToUpperInvariant();
            lt.alignment = TextAnchor.MiddleCenter; lt.fontStyle = FontStyle.Bold; lt.color = enabled ? new Color(0.98f, 0.94f, 0.8f, 1f) : new Color(0.85f, 0.85f, 0.88f, 1f); lt.raycastTarget = false;
            lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.verticalOverflow = VerticalWrapMode.Overflow; lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 20; lt.resizeTextMaxSize = 32;
            var sh = lg.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            return rt;
        }

        /// <summary>Writes each plate's text: the building's name and its level from the profile.</summary>
        public void Refresh(PlayerProfile profile)
        {
            for (int i = 0; i < Spots.Length; i++)
            {
                if (_plateTexts[i] == null) continue;
                EmpireBuildingKind k = Spots[i].Kind;
                int level = profile != null ? EmpireBuildingLevels.LevelOf(profile, k) : 1;
                _plateTexts[i].text = EmpireBuildingRoster.Get(k).DisplayName.ToUpperInvariant() + "  Lv " + level;
            }
        }
    }
}
