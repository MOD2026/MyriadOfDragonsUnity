using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.WorldMap
{
    /// <summary>Plain camera over the isometric map plane (pixels at zoom 1): centre, zoom 0.5..1.5, and which cells are on screen (plus a margin). Testable, no Unity objects.</summary>
    public sealed class WorldMapCamera
    {
        public const float MinZoom = 0.5f, MaxZoom = 1.5f; public const int Margin = 2;
        public float CentreX, CentreY, Zoom = 1f;
        public void SetZoom(float z) { Zoom = Mathf.Clamp(z, MinZoom, MaxZoom); }
        public void CentreOnCell(int gx, int gy) { var p = WorldMapMath.ToPlane(gx, gy); CentreX = p.x; CentreY = p.y; }
        /// <summary>Screen px (origin at the viewport centre, y down) of a map-plane point.</summary>
        public Vector2 ToScreen(float px, float py) => new Vector2((px - CentreX) * Zoom, (py - CentreY) * Zoom);
        public Vector2 ToPlane(Vector2 screen) => new Vector2(screen.x / Zoom + CentreX, screen.y / Zoom + CentreY);
        /// <summary>The inclusive cell range covering the viewport (w x h px) plus <see cref="Margin"/> cells, clamped to the zone.</summary>
        public void VisibleRange(float w, float h, out int minG, out int maxG)
        {
            // the screen rectangle is a rotated box in cell space: take the extremes of gx and gy over its corners, then IsVisible filters the cells
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (var c in new[] { new Vector2(-w / 2, -h / 2), new Vector2(w / 2, -h / 2), new Vector2(-w / 2, h / 2), new Vector2(w / 2, h / 2) })
            {
                Vector2 p = ToPlane(c); var cell = WorldMapMath.FromPlane(p.x, p.y);
                minX = Mathf.Min(minX, cell.gx); maxX = Mathf.Max(maxX, cell.gx); minY = Mathf.Min(minY, cell.gy); maxY = Mathf.Max(maxY, cell.gy);
            }
            minG = Mathf.Max(0, Mathf.Min(minX, minY) - Margin - 2); maxG = Mathf.Min(WorldMapMath.ZoneCells - 1, Mathf.Max(maxX, maxY) + Margin + 2);
        }
        /// <summary>True when the cell centre is inside the viewport grown by a margin of <see cref="Margin"/> cells.</summary>
        public bool IsVisible(int gx, int gy, float w, float h)
        {
            var p = WorldMapMath.ToPlane(gx, gy); Vector2 s = ToScreen(p.x, p.y);
            float mx = Margin * WorldMapMath.TileW * Zoom * 0.5f, my = Margin * WorldMapMath.TileH * Zoom * 0.5f;
            return Mathf.Abs(s.x) <= w / 2 + WorldMapMath.TileW * Zoom * 0.5f + mx && Mathf.Abs(s.y) <= h / 2 + WorldMapMath.TileH * Zoom + my;
        }
    }

    /// <summary>Streams chunks in a 3 x 3 window around the camera's chunk and drops the rest (5 x 5 kept). A request that is already complete (the demo) lands at once; real ones are picked up by <see cref="Poll"/>.</summary>
    public sealed class WorldMapChunkCache
    {
        private readonly IWorldMapGateway _gw;
        public readonly Dictionary<(int, int), WorldMapChunk> Chunks = new Dictionary<(int, int), WorldMapChunk>();
        private readonly Dictionary<(int, int), Task<WorldMapResult<WorldMapChunk>>> _pending = new Dictionary<(int, int), Task<WorldMapResult<WorldMapChunk>>>();
        public WorldMapChunkCache(IWorldMapGateway gw) { _gw = gw; }

        public void EnsureWindow(int centreGx, int centreGy)
        {
            int cx = WorldMapMath.ChunkOf(centreGx), cy = WorldMapMath.ChunkOf(centreGy);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var k = (cx + dx, cy + dy);
                    if (k.Item1 < 0 || k.Item2 < 0 || k.Item1 >= WorldMapMath.ZoneChunks || k.Item2 >= WorldMapMath.ZoneChunks) continue;
                    if (Chunks.ContainsKey(k) || _pending.ContainsKey(k) || _pending.Count >= 2) continue;
                    _pending[k] = _gw.GetZoneChunkAsync("z0", k.Item1, k.Item2, CancellationToken.None);
                    Poll();      // an already-complete request (the demo) lands before the next one counts against the in-flight limit
                }
            foreach (var k in new List<(int, int)>(Chunks.Keys)) if (Math.Abs(k.Item1 - cx) > 2 || Math.Abs(k.Item2 - cy) > 2) Chunks.Remove(k);
            Poll();
        }

        public bool Poll()
        {
            bool any = false;
            foreach (var kv in new List<KeyValuePair<(int, int), Task<WorldMapResult<WorldMapChunk>>>>(_pending))
                if (kv.Value.IsCompleted) { if (!kv.Value.IsFaulted && kv.Value.Result.success) { Chunks[kv.Key] = kv.Value.Result.value; any = true; } _pending.Remove(kv.Key); }
            return any;
        }

        public bool TryCell(int gx, int gy, out WorldMapCell cell)
        {
            cell = null;
            if (!Chunks.TryGetValue((WorldMapMath.ChunkOf(gx), WorldMapMath.ChunkOf(gy)), out WorldMapChunk c)) return false;
            int i = gx - c.chunkX * WorldMapMath.ChunkCells, j = gy - c.chunkY * WorldMapMath.ChunkCells;
            int idx = j * WorldMapMath.ChunkCells + i;
            if (idx < 0 || idx >= c.cells.Length) return false;
            cell = c.cells[idx]; return true;
        }
    }

    /// <summary>CR-265 step 2: the isometric chunk renderer. 160 x 80 px diamond cells at zoom 1 (0.5..1.5), terrain per cell from its sector plus a hash of the cell id, drawn back to front so the next tile hides the
    /// previous tile's rock edge; only cells inside the screen plus a 2-cell margin are drawn; drag pans (inertia in the live view), a tap selects a cell. The painted continent plate stays as the overview.</summary>
    public sealed class WorldMapRealmView : MonoBehaviour, IDragHandler, IPointerClickHandler, IScrollHandler, ICanvasRaycastFilter
    {
        /// <summary>CR-366: the view takes taps and drags only inside the MAP rectangle: the top strip (the screen's own Back / title row) is left to whatever sits under or over it.</summary>
        public const float TopStripPx = 110f;
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_rt == null) return true;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, screenPoint, eventCamera, out Vector2 local)) return false;
            return _rt.rect.yMax - local.y >= TopStripPx;
        }

        private static readonly string[][] Terrain = {
            new[] { "Terrain_Grass" }, new[] { "Terrain_Forest" }, new[] { "Terrain_Snow" }, new[] { "Terrain_Desert" }, new[] { "Terrain_Ash" }, new[] { "Terrain_Water", "Terrain_Coast" } };
        private const string Root = "UI/WorldMap3DV1/pieces/";

        public WorldMapCamera Camera = new WorldMapCamera();
        public WorldMapChunkCache Cache;
        public Action<int, int> OnCellTapped;
        public int SelectedGx = -1, SelectedGy = -1;
        private RectTransform _rt, _terrainLayer, _markerLayer, _propLayer;
        private Image _groundImg; private Material _groundMat;
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private readonly HashSet<string> _shadowLogIds = new HashSet<string>();
        private Vector2 _velocity;

        public static WorldMapRealmView Build(Transform parent, IWorldMapGateway gateway, int centreGx, int centreGy)
        {
            var go = new GameObject("WorldMapRealmView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(WorldMapRealmView));
            go.transform.SetParent(parent, false); go.AddComponent<MyriadOfDragons.UI.SafeAreaOptOut>();      // CR-923: the map is full-bleed
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 1f);
            var v = go.GetComponent<WorldMapRealmView>();
            v._rt = rt; v.Cache = new WorldMapChunkCache(gateway);
            v.MakeGround(); v._terrainLayer = v.Layer("Terrain"); v._propLayer = v.Layer("Props"); v._markerLayer = v.Layer("Markers");
            v.Camera.CentreOnCell(centreGx, centreGy);
            v.Redraw();
            v.BuildOverlays();
            MyriadOfDragons.UI.MotionKit.TimeSet += v.OnMotionTime;
            return v;
        }

        private RectTransform _clouds; private readonly RectTransform[] _fog = new RectTransform[2];
        /// <summary>CR-352: a 16 percent edge vignette and a slow cloud-shadow layer (about 2 percent of the width per second; static under Reduced Motion). Both ignore input.</summary>
        private void BuildOverlays()
        {
            var cl = new GameObject("CloudShadow", typeof(RectTransform), typeof(Image)); cl.transform.SetParent(transform, false);
            _clouds = (RectTransform)cl.transform; _clouds.anchorMin = _clouds.anchorMax = _clouds.pivot = new Vector2(0.5f, 0.5f); _clouds.sizeDelta = new Vector2(2600f, 1500f);
            Image ci = cl.GetComponent<Image>(); ci.sprite = CloudSprite(); ci.color = new Color(0f, 0.02f, 0.06f, 0.18f); ci.raycastTarget = false;
            for (int side = 0; side < 2; side++)      // CR-359: a slow animated fog bank along the left and right edges
            {
                var fg = new GameObject(side == 0 ? "EdgeFog_L" : "EdgeFog_R", typeof(RectTransform), typeof(Image)); fg.transform.SetParent(transform, false);
                var fr = (RectTransform)fg.transform; fr.anchorMin = fr.anchorMax = new Vector2(side == 0 ? 0f : 1f, 0.5f); fr.pivot = new Vector2(side == 0 ? 0f : 1f, 0.5f); fr.sizeDelta = new Vector2(760f, 1300f);
                Image fi = fg.GetComponent<Image>(); fi.sprite = CloudSprite(); fi.color = new Color(0.82f, 0.9f, 1f, 0.26f); fi.raycastTarget = false; _fog[side] = fr;
            }
            var vg = new GameObject("Vignette", typeof(RectTransform), typeof(Image)); vg.transform.SetParent(transform, false);
            var vr = (RectTransform)vg.transform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
            Image vi = vg.GetComponent<Image>(); vi.sprite = VignetteSprite(); vi.color = new Color(0.02f, 0.01f, 0f, 0.30f);      // CC13 item 10: a softer, deeper edge vignette vi.raycastTarget = false;
            BuildWorldMapKitOverlay();
        }

        /// <summary>CR-602: set by the screen; the compass tap (recentre on the base).</summary>
        public System.Action OnCompassTap;

        private void BuildWorldMapKitOverlay()
        {
            // CR-602 (P602): the compass is a control now: 88 x 88 (was a 140 px picture with no function) and a tap recentres the map on the player's base (88 px is also the hit area)
            Image compass = CreateKitImage("CompassRose", "Compass_Rose", new Vector2(1f, 1f), new Vector2(-112f, -112f), new Vector2(88f, 88f));
            if (compass != null) { compass.raycastTarget = true; var cb = compass.gameObject.AddComponent<Button>(); cb.targetGraphic = compass; cb.transition = Selectable.Transition.None; cb.onClick.AddListener(() => OnCompassTap?.Invoke()); }
            Image coordinates = CreateKitImage("Coordinates", "Chip_Coordinates", new Vector2(1f, 0f), new Vector2(-132f, 78f), new Vector2(222f, 52f));      // CR-752: 24 px higher: the chip ended at y 1052, past the bottom safe margin (1032)
            if (coordinates != null)
            {
                var label = new GameObject("Text", typeof(RectTransform), typeof(Text)); label.transform.SetParent(coordinates.transform, false);
                RectTransform lr = (RectTransform)label.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(14f, 6f); lr.offsetMax = new Vector2(-14f, -6f);      // CR-752: the text is inside its plate (it sat 46 px below it)
                Text text = label.GetComponent<Text>(); text.font = MyriadOfDragons.UI.HomeArtBoundLayout.CinzelBold(); text.fontSize = 18; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.text = "REALM MAP"; text.raycastTarget = false;
            }
            // CR-1546 (P1546): the empty LayerToggle pill and the three empty MarchSlot rings are removed: they were non-interactive and bound to no data (the real Layers control is the LAYERS icon; the marches list is on the right)
        }

        private Image CreateKitImage(string name, string piece, Vector2 anchor, Vector2 position, Vector2 size)
        {
            Sprite sprite = Sprite(piece); if (sprite == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false);
            RectTransform rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = position; rt.sizeDelta = size;
            Image image = go.GetComponent<Image>(); image.sprite = sprite; image.preserveAspect = true; image.color = Color.white; image.raycastTarget = false;
            return image;
        }
        private static Sprite _vig, _cloud;
        private static Sprite VignetteSprite()
        {
            if (_vig != null) return _vig;
            var tex = new Texture2D(64, 36, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 36; y++) for (int x = 0; x < 64; x++) { float dx = (x + 0.5f) / 64f * 2f - 1f, dy = (y + 0.5f) / 36f * 2f - 1f; float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.55f) / 0.75f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d)); }
            tex.Apply(); return _vig = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 64, 36), new Vector2(0.5f, 0.5f), 100f);
        }
        private static Sprite CloudSprite()
        {
            if (_cloud != null) return _cloud;
            var tex = new Texture2D(64, 36, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 36; y++) for (int x = 0; x < 64; x++) { float n = Mathf.PerlinNoise(x * 0.09f, y * 0.14f) * 0.6f + Mathf.PerlinNoise(x * 0.2f + 9f, y * 0.3f) * 0.4f; float ex = Mathf.SmoothStep(0f, 1f, Mathf.Min(x, 63 - x) / 14f), ey = Mathf.SmoothStep(0f, 1f, Mathf.Min(y, 35 - y) / 8f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.35f) * 2.2f)) * ex * ey)); }
            tex.Apply(); return _cloud = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 64, 36), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>CR-359: banner sway, cloud shadow and edge fog at an instant of the shared motion clock (Time in Play Mode, the capture clock in a filmstrip); still under Reduced Motion.</summary>
        public void ApplyMotion(float time)
        {
            bool moving = MyriadOfDragons.UI.MotionKit.Allowed; float t = moving ? time : 0f;
            foreach (var bn in _banners) if (bn.rt != null) bn.rt.localRotation = Quaternion.Euler(0f, 0f, moving ? BannerSwayDegrees(t, bn.phase) : 0f);
            // CR-431 (NO FAKE PARALLAX): the cloud-shadow and edge-fog pictures no longer slide; they stay at their t = 0 place. Only the banners (small sprites on the map) still sway.
            if (_clouds != null) _clouds.anchoredPosition = new Vector2(-300f, 0f);
            for (int i = 0; i < 2; i++) if (_fog[i] != null) _fog[i].anchoredPosition = new Vector2((i == 0 ? -1f : 1f) * (60f + 70f * Mathf.Sin(i * 1.7f)), 40f * Mathf.Sin((float)i));
        }

        public Vector2[] AtmospherePositionsForTests() => new[] { _clouds != null ? _clouds.anchoredPosition : Vector2.zero, _fog[0] != null ? _fog[0].anchoredPosition : Vector2.zero, _fog[1] != null ? _fog[1].anchoredPosition : Vector2.zero };
        private void OnMotionTime(float t) { if (this == null) { MyriadOfDragons.UI.MotionKit.TimeSet -= OnMotionTime; return; } ApplyMotion(t); }

        private RectTransform Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = Vector2.zero; return r;
        }

        /// <summary>CR-267: a terrain piece trimmed to its diamond top face (the rock skirt and rim cropped away) so neighbours meet without a honeycomb.</summary>
        private readonly Dictionary<string, Sprite> _faces = new Dictionary<string, Sprite>();
        private Sprite Face(string name)
        {
            if (_faces.TryGetValue(name, out Sprite f)) return f;
            Sprite full = Sprite(name);
            if (full != null)
            {
                Rect r = full.rect; Rect cut = new Rect(r.x + r.width * FaceX, r.y + r.height * FaceBottom, r.width * (1f - 2f * FaceX), r.height * (FaceTop - FaceBottom));
                f = UnityEngine.Sprite.Create(full.texture, cut, new Vector2(0.5f, 0.5f), full.pixelsPerUnit);
            }
            return _faces[name] = f;
        }
        public const float FaceX = 0.045f, FaceBottom = 0.26f, FaceTop = 0.97f;

        private Sprite Sprite(string name)
        {
            if (!_sprites.TryGetValue(name, out Sprite s)) _sprites[name] = s = Resources.Load<Sprite>(Root + name);
            return s;
        }

        /// <summary>The terrain piece of a cell: its sector's piece, with the water border's outer ring as coast, and a hash of the cell picking among a sector's variants.</summary>
        public static string TerrainFor(WorldMapCell c, bool coast)
        {
            int sector = Mathf.Clamp(c.sector, 0, Terrain.Length - 1);
            if (sector == 0)
            {
                int zone = WorldMapMath.Hash(c.gx / 6, c.gy / 6, 17);
                if (zone == 0) sector = 1;
                else if (zone == 1) sector = 4;
            }
            string[] set = Terrain[sector];
            return set[set.Length == 1 ? 0 : (coast ? 1 : 0)];
        }

        public void Redraw()
        {
            Vector2 size = _rt.rect.size; if (size.x < 1900f || size.y < 1060f) size = new Vector2(1920f, 1080f);      // the layout may not have run yet: the game is a fixed 1920x1080 landscape canvas
            var cell = WorldMapMath.FromPlane(Camera.CentreX, Camera.CentreY);
            Cache.EnsureWindow(Mathf.Clamp(cell.gx, 0, WorldMapMath.ZoneCells - 1), Mathf.Clamp(cell.gy, 0, WorldMapMath.ZoneCells - 1));
            for (int i = _terrainLayer.childCount - 1; i >= 0; i--) DestroyImmediate(_terrainLayer.GetChild(i).gameObject);
            for (int i = _markerLayer.childCount - 1; i >= 0; i--) DestroyImmediate(_markerLayer.GetChild(i).gameObject);
            for (int i = _propLayer.childCount - 1; i >= 0; i--) DestroyImmediate(_propLayer.GetChild(i).gameObject);
            _banners.Clear();
            UpdateGround(size);
            Camera.VisibleRange(size.x, size.y, out int lo, out int hi);
            var visible = new List<WorldMapCell>();
            for (int d = lo * 2; d <= hi * 2; d++)      // back to front by gx + gy
                for (int gx = lo; gx <= hi; gx++)
                {
                    int gy = d - gx; if (gy < lo || gy > hi) continue;
                    if (!Camera.IsVisible(gx, gy, size.x, size.y)) continue;
                    if (Cache.TryCell(gx, gy, out WorldMapCell c)) visible.Add(c);      // CR-354: the ground is one world-space surface, no per-cell tile is drawn
                }
            DrawProps(visible);
            DrawMasks(size);
            DrawBorders(visible);      // CR-1077: under the markers and the tokens
            foreach (WorldMapCell c in visible) DrawMarkers(c);
            DrawTokens();
        }

        // ---- CR-354: continuous ground, props, contact points
        private const string MapRoot = "UI/WorldMap3DV1/";
        private const string GroundTileResource = "UI/WorldMapGround/WorldMap_Ground_Tile";
        public const float GroundScale = 2f;      // plane px per texel: the 512 px textures are drawn at about 2x
        private static readonly Dictionary<string, Texture2D> _flat = new Dictionary<string, Texture2D>();
        private static Texture2D RepeatTex(string name)
        {
            if (_flat.TryGetValue(name, out Texture2D cached)) return cached;
            Sprite sp = Resources.Load<Sprite>(MapRoot + "ground/" + name); Texture2D t = sp != null ? sp.texture : Resources.Load<Texture2D>(MapRoot + "ground/" + name);
            Texture2D flat = t != null ? FlattenLighting(t) : null;
            return _flat[name] = flat;
        }
        private static Texture2D WorldMapGroundTile()
        {
            const string key = "__world_map_ground_tile";
            if (_flat.TryGetValue(key, out Texture2D cached)) return cached;
            Sprite sprite = Resources.Load<Sprite>(GroundTileResource);
            Texture2D tile = sprite != null ? sprite.texture : Resources.Load<Texture2D>(GroundTileResource);
            if (tile != null) { tile.wrapMode = TextureWrapMode.Repeat; tile.filterMode = FilterMode.Bilinear; tile.anisoLevel = 4; }
            return _flat[key] = tile;
        }
        /// <summary>CR-354: removes the low-frequency light/dark drift of a ground texture (src - wrap box blur + mean), so a mirrored or rotated copy never shows a crease. Readable copy; the source stays untouched.</summary>
        public static Texture2D FlattenLighting(Texture2D src)
        {
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false); read.ReadPixels(new Rect(0, 0, w, h), 0, 0); read.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            Color32[] px = read.GetPixels32(); UnityEngine.Object.DestroyImmediate(read);
            int r = Mathf.Max(4, w / 8); int n = 2 * r + 1;
            float[] ch = new float[w * h], tmp = new float[w * h], blur = new float[w * h]; Color32[] outp = new Color32[w * h];
            long[] mean = new long[3];
            for (int c = 0; c < 3; c++)
            {
                for (int i = 0; i < px.Length; i++) { byte v = c == 0 ? px[i].r : c == 1 ? px[i].g : px[i].b; ch[i] = v; mean[c] += v; }
                for (int y = 0; y < h; y++) { float acc = 0f; for (int k = -r; k <= r; k++) acc += ch[y * w + ((k % w) + w) % w]; for (int x = 0; x < w; x++) { tmp[y * w + x] = acc / n; acc += ch[y * w + (((x + r + 1) % w) + w) % w] - ch[y * w + (((x - r) % w) + w) % w]; } }
                for (int x = 0; x < w; x++) { float acc = 0f; for (int k = -r; k <= r; k++) acc += tmp[(((k % h) + h) % h) * w + x]; for (int y = 0; y < h; y++) { blur[y * w + x] = acc / n; acc += tmp[(((y + r + 1) % h) * w) + x] - tmp[((((y - r) % h) + h) % h) * w + x]; } }
                float m = mean[c] / (float)px.Length;
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(ch[i] - blur[i] + m), 0, 255);
                    Color32 o = outp[i]; if (c == 0) o.r = v; else if (c == 1) o.g = v; else o.b = v; o.a = 255; outp[i] = o;
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(outp); tex.Apply(false, false); return tex;
        }
        private void MakeGround()
        {
            var go = new GameObject("Ground", typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            _groundImg = go.GetComponent<Image>(); _groundImg.raycastTarget = false; _groundImg.color = Color.white;
            Shader sh = Resources.Load<Shader>("Shaders/WorldGround");
            if (sh == null) { _groundImg.color = new Color(0.25f, 0.4f, 0.2f, 1f); return; }      // no shader (a stripped build): a flat green rather than a hole
            _groundMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            Texture2D tile = WorldMapGroundTile();
            if (tile != null)
            {
                _groundMat.SetTexture("_Grass", tile); _groundMat.SetTexture("_Dry", tile); _groundMat.SetTexture("_Rock", tile);
            }
            else
            {
                _groundMat.SetTexture("_Grass", RepeatTex("Ground_Grass") ?? RepeatTex("Ground_Grass_Blended")); _groundMat.SetTexture("_Dry", RepeatTex("Ground_DryEarth") ?? RepeatTex("Ground_DryEarth_Blended")); _groundMat.SetTexture("_Rock", RepeatTex("Ground_Rocky") ?? RepeatTex("Ground_Rocky_Blended"));
            }
            _groundMat.SetFloat("_Scale", GroundScale);
            MyriadOfDragons.UI.WorldGradeConfig.Apply(_groundMat, "WorldMap");
            _groundImg.material = _groundMat;
        }
        private void UpdateGround(Vector2 size)
        {
            if (_groundMat == null) return;
            _groundMat.SetVector("_Centre", new Vector4(Camera.CentreX, Camera.CentreY, 0f, 0f)); _groundMat.SetVector("_View", new Vector4(size.x, size.y, 0f, 0f)); _groundMat.SetFloat("_Zoom", Camera.Zoom);
        }
        private void OnDestroy() { ReleaseFigures(); foreach (var ud in _unitDust.Values) ud.Destroy(); _unitDust.Clear(); if (_fogTex != null) DestroyImmediate(_fogTex); if (_waterTex != null) DestroyImmediate(_waterTex); if (_groundMat != null) DestroyImmediate(_groundMat); if (_waterMat != null) DestroyImmediate(_waterMat); }

        [Serializable] private class ManifestPiece { public string piece; public float[] ground_contact; }
        [Serializable] private class Manifest { public ManifestPiece[] pieces; }
        private static Dictionary<string, Vector2> _contacts;
        /// <summary>The manifest's ground_contact (fractions of the sprite, y from the top) of a building or prop piece: the point that stands on the cell centre.</summary>
        public static Vector2 ContactOf(string piece)
        {
            if (_contacts == null)
            {
                _contacts = new Dictionary<string, Vector2>();
                TextAsset ta = Resources.Load<TextAsset>(MapRoot + "WorldMap3DV1_MANIFEST");
                Manifest m = ta != null ? JsonUtility.FromJson<Manifest>(ta.text) : null;
                if (m != null && m.pieces != null) foreach (ManifestPiece mp in m.pieces) if (mp != null && mp.ground_contact != null && mp.ground_contact.Length == 2) _contacts[mp.piece] = new Vector2(mp.ground_contact[0], 1f - mp.ground_contact[1]);
            }
            return _contacts.TryGetValue(piece, out Vector2 c) ? c : new Vector2(0.5f, 0.1f);
        }

        // ---- CR-358: the Overview minimap, painted from the same ground as the map
        private static float H21(float x, float y)
        {
            float px = Frac(x * 123.34f), py = Frac(y * 456.21f); float d = px * (px + 45.32f) + py * (py + 45.32f); px += d; py += d; return Frac(px * py);
        }
        private static float Frac(float v) { return v - Mathf.Floor(v); }
        private static float VNoise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = Frac(x), fy = Frac(y); fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(H21(ix, iy), H21(ix + 1f, iy), fx), Mathf.Lerp(H21(ix, iy + 1f), H21(ix + 1f, iy + 1f), fx), fy);
        }
        /// <summary>The same low-frequency region noise the WorldGround shader uses (0 grass .. 1 rocky), at a map-plane point.</summary>
        public static float RegionNoise(float planeX, float planeY)
        {
            float x = planeX / 3200f, y = planeY / 3200f;
            return VNoise(x, y) * 0.6f + VNoise(x * 2.07f + 17.3f, y * 2.07f + 17.3f) * 0.3f + VNoise(x * 4.1f + 5.9f, y * 4.1f + 5.9f) * 0.1f;
        }
        private static readonly Color MiniGrass = new Color(0.40f, 0.50f, 0.17f), MiniDry = new Color(0.62f, 0.46f, 0.27f), MiniRock = new Color(0.44f, 0.43f, 0.40f), MiniWater = new Color(0.10f, 0.34f, 0.48f);
        /// <summary>The minimap colour of a cell: grass, dry earth or rocky blended by the region noise, water on the border band.</summary>
        public static Color MiniColour(int gx, int gy)
        {
            int edge = Mathf.Min(Mathf.Min(gx, gy), Mathf.Min(WorldMapMath.ZoneCells - 1 - gx, WorldMapMath.ZoneCells - 1 - gy));
            if (edge < Mathf.Max(4, WorldMapMath.ZoneCells / 25)) return MiniWater;
            var p = WorldMapMath.ToPlane(gx, gy); float n = RegionNoise(p.x, p.y);
            float dryW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.58f, n)), rockW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.78f, n));
            return Color.Lerp(Color.Lerp(MiniGrass, MiniDry, dryW), MiniRock, rockW);
        }
        /// <summary>A flat painted minimap (128 x 128 over the 100 x 100 zone): three ground colours, water band, lakes, and a small dot per loaded base (blue friend / red other).</summary>
        public static Texture2D MakeMinimapTexture(WorldMapChunkCache cache, WorldMapDot[] dots = null)
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int gx = x * WorldMapMath.ZoneCells / N, gy = (N - 1 - y) * WorldMapMath.ZoneCells / N;      // texture y is up, the map's gy grows downward
                    Color c = MiniColour(gx, gy);
                    if (c != MiniWater) { string prop = PropFor(gx - gx % 8 + 4, gy - gy % 8 + 4); if ((prop == "Lake" || prop == "River_Bend") && Mathf.Abs(gx % 8 - 4) < 3 && Mathf.Abs(gy % 8 - 4) < 2) c = MiniWater; }
                    px[y * N + x] = c;
                }
            if (dots != null)      // the overview call's dots: every base of the realm, loaded or not
            {
                // CR-371: dots are clustered by an 8 px bucket (one dot per bucket, bigger when the bucket holds several), others in a muted tone; the own base is drawn last, gold with a dark ring, and allies blue
                const int Bucket = 8;
                var counts = new Dictionary<int, int>(); var sums = new Dictionary<int, Vector2>(); var ally = new HashSet<int>(); Vector2? own = null;
                foreach (WorldMapDot d in dots)
                {
                    int cx = d.gx * N / WorldMapMath.ZoneCells, cy = N - 1 - d.gy * N / WorldMapMath.ZoneCells;
                    if (d.occupancy == CellOccupancy.Own) { own = new Vector2(cx, cy); continue; }
                    int key = (cy / Bucket) * 1000 + cx / Bucket;
                    counts[key] = (counts.TryGetValue(key, out int n0) ? n0 : 0) + 1; sums[key] = (sums.TryGetValue(key, out Vector2 s0) ? s0 : Vector2.zero) + new Vector2(cx, cy);
                    if (d.occupancy == CellOccupancy.Ally || d.occupancy == CellOccupancy.Guild) ally.Add(key);
                }
                Color muted = new Color(0.72f, 0.68f, 0.62f), blue = new Color(0.3f, 0.55f, 1f), ringC = new Color(0.05f, 0.07f, 0.12f);
                void Disc(int cx, int cy, int r, Color col) { for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) { int tx = cx + dx, ty = cy + dy; if (tx >= 0 && ty >= 0 && tx < N && ty < N && dx * dx + dy * dy <= r * r + 1) px[ty * N + tx] = col; } }
                foreach (var kv in counts) { Vector2 m = sums[kv.Key] / kv.Value; Disc(Mathf.RoundToInt(m.x), Mathf.RoundToInt(m.y), kv.Value >= 3 ? 2 : 1, ally.Contains(kv.Key) ? blue : muted); }
                if (own.HasValue) { Disc((int)own.Value.x, (int)own.Value.y, 4, ringC); Disc((int)own.Value.x, (int)own.Value.y, 3, new Color(1f, 0.85f, 0.3f)); }
            }
            else if (cache != null)
                foreach (var kv in cache.Chunks)
                    foreach (WorldMapMarker m in kv.Value.markers)
                    {
                        if (m.kind != MarkerKind.BaseOwn && m.kind != MarkerKind.BaseAlly && m.kind != MarkerKind.BaseGuild && m.kind != MarkerKind.EnclaveCorner) continue;
                        Color dot = m.kind == MarkerKind.BaseOwn ? new Color(1f, 0.85f, 0.3f) : BannerColour(m.kind);
                        int cx = m.gx * N / WorldMapMath.ZoneCells, cy = N - 1 - m.gy * N / WorldMapMath.ZoneCells;
                        for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) { int tx = cx + dx, ty = cy + dy; if (tx >= 0 && ty >= 0 && tx < N && ty < N && dx * dx + dy * dy <= 9) px[ty * N + tx] = (dx * dx + dy * dy <= 3) ? dot : Color.black; }
                    }
            tex.SetPixels32(px); tex.Apply(false, false); return tex;
        }

        /// <summary>Castle band of a level (CC13): B1 1-5, B2 6-10, B3 11-15, B4 16-20, B5 21-25, B6 citadel 26-30.</summary>
        public static int BandOf(int level) { return level >= 26 ? 6 : Mathf.Clamp((Mathf.Max(1, level) - 1) / 5 + 1, 1, 5); }
        public static string CastlePiece(MarkerKind k, int level)
        {
            int band = BandOf(level); bool friendly = k == MarkerKind.BaseOwn || k == MarkerKind.BaseAlly || k == MarkerKind.BaseGuild;
            string impostor = MyriadOfDragons.Empire.CastleStages.ImpostorPiece(friendly, level);      // CR-407: the castle pre-rendered from the Empire's own stage model, when it has been generated
            if (impostor != null) return impostor;
            if (band == 6) return friendly ? "Citadel_Blue_B6" : "Castle_Red_B5";
            return "Castle_" + (friendly ? "Blue" : "Red") + "_B" + band;
        }

        /// <summary>CR-3D-HOME-LIVE: swap the own castle's impostor sprite for the live studio render (the real stage model, swaying); keeps the sprite on Low tier or without runtime models. The live texture is slightly larger than the impostor's frame, so the rect grows by the margin ratio to keep the castle the same size.</summary>
        private static void AttachLiveCastle(Image impostor, int level)
        {
            Texture live = MyriadOfDragons.UI.LiveCastleStudio.Acquire(MyriadOfDragons.Empire.CastleStages.StageOf(level), out float aspect);
            if (live == null) return;
            impostor.enabled = false;
            var go = new GameObject("LiveCastle", typeof(RectTransform), typeof(RawImage), typeof(MyriadOfDragons.UI.LiveCastleStudio.Consumer)); go.transform.SetParent(impostor.transform, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            float grow = (MyriadOfDragons.UI.LiveCastleStudio.FitMargin / MyriadOfDragons.UI.LiveCastleStudio.ImpostorMargin - 1f) * 0.5f;
            var size = impostor.rectTransform.sizeDelta; rt.offsetMin = new Vector2(-size.x * grow, -size.y * grow); rt.offsetMax = new Vector2(size.x * grow, size.y * grow);
            var raw = go.GetComponent<RawImage>(); raw.texture = live; raw.raycastTarget = false;
        }

        private static readonly string[] PropPool = { "Tree_A", "Tree_Pine", "Tree_Autumn", "Tree_A", "Tree_Pine", "Rock_Small", "Rock_Peak", "Rock_Slab", "Hill_A", "Hill_B", "Ruin_Wall", "Campfire" };
        /// <summary>CR-354: the prop (or null) of a cell: about 1 cell in 6 by a deterministic hash, a lake or river bend on a sparse 8-cell lattice.</summary>
        public static string PropFor(int gx, int gy)
        {
            if (gx % 8 == 4 && gy % 8 == 4) { int w = WorldMapMath.Hash(gx / 8, gy / 8, 36); if (w == 0) return "Lake"; if (w == 1) return "River_Bend"; }
            if (WorldMapMath.Hash(gx, gy, 4) != 0) return null;      // viewport density: about one prop in four cells, using only the existing map prop pool
            return PropPool[WorldMapMath.Hash(gx, gy, 77) % PropPool.Length];
        }

        private Material _waterMat;
        private Sprite Prop(string name) { string k = "prop:" + name; if (!_sprites.TryGetValue(k, out Sprite sp)) _sprites[k] = sp = Resources.Load<Sprite>(MapRoot + "props/" + name); return sp; }
        private Sprite Bld(string name) { string k = "bld:" + name; if (!_sprites.TryGetValue(k, out Sprite sp)) _sprites[k] = sp = Resources.Load<Sprite>(MapRoot + "buildings/" + name); return sp; }

        private void DrawProps(List<WorldMapCell> visible)
        {
            var blocked = new HashSet<(int, int)>();
            foreach (var kv in Cache.Chunks)
            {
                foreach (WorldMapMarker m in kv.Value.markers) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) blocked.Add((m.gx + dx, m.gy + dy));      // never on or beside a base or marker
                foreach (WorldMapCargoToken t in kv.Value.tokens)      // never on a march path: cells within about one cell of the route line
                {
                    int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(t.toGx - t.fromGx), Mathf.Abs(t.toGy - t.fromGy)) * 2);
                    for (int i = 0; i <= steps; i++) { int cx = Mathf.RoundToInt(Mathf.Lerp(t.fromGx, t.toGx, i / (float)steps)), cy = Mathf.RoundToInt(Mathf.Lerp(t.fromGy, t.toGy, i / (float)steps)); for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) blocked.Add((cx + dx, cy + dy)); }
                }
            }
            bool lod = LowDetail;
            foreach (WorldMapCell c in visible)      // visible is already back to front
            {
                if (c.fogged || c.sector == 5 || blocked.Contains((c.gx, c.gy))) continue;
                string name = PropFor(c.gx, c.gy); if (name == null) continue;
                if (lod && name == "Campfire") continue;
                Sprite sp = Prop(name); if (sp == null) continue;
                bool water = name == "Lake" || name == "River_Bend";
                var p = WorldMapMath.ToPlane(c.gx, c.gy); Vector2 s = Camera.ToScreen(p.x, p.y);
                if (s.y < 100f) continue;      // keep map props below the fixed top tab row
                float jx = (WorldMapMath.Hash(c.gx, c.gy, 41) - 20f) * 1.4f, jy = (WorldMapMath.Hash(c.gx, c.gy, 43) - 20f) * 0.7f;      // a little jitter off the cell centre
                var go = new GameObject("P_" + c.gx + "_" + c.gy, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_propLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                float k = (water ? 0.8f : 0.42f) * Camera.Zoom; r.pivot = ContactOf(name); r.sizeDelta = new Vector2(sp.rect.width * k, sp.rect.height * k);
                r.anchoredPosition = new Vector2(s.x + jx * Camera.Zoom, -s.y - jy * Camera.Zoom);
                Image im = go.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false;
                if (water) im.material = WaterMaterial();
                if (!water && !lod)      // a soft contact shadow under every standing prop
                {
                    var sh = new GameObject("S_" + c.gx + "_" + c.gy, typeof(RectTransform), typeof(Image)); sh.transform.SetParent(_propLayer, false); sh.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
                    var sr = (RectTransform)sh.transform; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f); sr.sizeDelta = new Vector2(sp.rect.width * k * 0.7f, sp.rect.width * k * 0.26f); sr.anchoredPosition = new Vector2(s.x + jx * Camera.Zoom, -s.y - jy * Camera.Zoom);
                    Image si = sh.GetComponent<Image>(); si.sprite = RingSprite(); si.color = new Color(0f, 0f, 0f, 0.35f); si.raycastTarget = false;
                    string shadowId = "P_" + c.gx + "_" + c.gy;
                    if (_shadowLogIds.Add(shadowId)) Debug.Log("[SHADOW] id=" + shadowId + " screen=WorldMap");
                }
            }
        }
        private Material WaterMaterial()
        {
            if (_waterMat != null) return _waterMat;
            Shader sh = Resources.Load<Shader>("Shaders/WorldWater"); if (sh == null) return null;
            MyriadOfDragons.UI.MotionShaderMaterials.ApplyGlobals();
            return _waterMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        // banner sway (CR-354): each banner pivots on the pole foot and swings a few degrees; static under Reduced Motion
        private readonly List<(RectTransform rt, float phase)> _banners = new List<(RectTransform, float)>();
        public static float BannerSwayDegrees(float time, float phase) { return Mathf.Sin(time * 1.9f + phase) * 4f + Mathf.Sin(time * 0.7f + phase * 2f) * 1.5f; }

        private void DrawTile(WorldMapCell c, Vector2 size)
        {
            bool coast = c.sector == 5 && (c.gx < 5 || c.gy < 5 || c.gx >= WorldMapMath.ZoneCells - 5 || c.gy >= WorldMapMath.ZoneCells - 5) && !(c.gx < 3 || c.gy < 3 || c.gx >= WorldMapMath.ZoneCells - 3 || c.gy >= WorldMapMath.ZoneCells - 3);
            Sprite sp = Face(coast ? "Terrain_Coast" : TerrainFor(c, false));
            var p = WorldMapMath.ToPlane(c.gx, c.gy); Vector2 s = Camera.ToScreen(p.x, p.y);
            var go = new GameObject("T_" + c.gx + "_" + c.gy, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_terrainLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            float w = WorldMapMath.TileW * 1.1f * Camera.Zoom, h = sp != null ? w * sp.rect.height / sp.rect.width : w * 0.5f;      // a little over the footprint: neighbours overdraw the seam
            r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(s.x, -s.y);
            int flip = WorldMapMath.Hash(c.gx, c.gy, 4);      // CR-352: a hash of the cell id mirrors and/or turns the tile 180 degrees (a diamond stays a diamond): no repeating pattern
            r.localScale = new Vector3((flip & 1) == 1 ? -1f : 1f, (flip & 2) == 2 ? -1f : 1f, 1f);
            Image im = go.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false;
            float j = 1f + (WorldMapMath.Hash(c.gx, c.gy, 9) - 4f) * 0.01f + BlockTone(c.gx, c.gy);      // +/-4 percent by cell, plus a slow patch tone so no tile grid shows
            im.color = c.fogged ? new Color(0.55f * j, 0.58f * j, 0.66f * j, 1f) : new Color(j, j, j, 1f);
        }

        /// <summary>CR-352: a smooth +/-3 percent ground tone across 6-cell patches (bilinear value noise), so the ground reads as one surface.</summary>
        public static float BlockTone(int gx, int gy)
        {
            const float B = 6f; float fx = gx / B, fy = gy / B; int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy); float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            return Mathf.Lerp(Mathf.Lerp(ToneAt(x0, y0), ToneAt(x0 + 1, y0), tx), Mathf.Lerp(ToneAt(x0, y0 + 1), ToneAt(x0 + 1, y0 + 1), tx), ty);
        }
        private static float ToneAt(int a, int b) { return (WorldMapMath.Hash(a, b, 7001) / 7000f - 0.5f) * 0.06f; }

        /// <summary>CR-352: the level (size band) of a base for its Empire Castle art tier: 1-9 T1, 10-19 plain, 20+ T3.</summary>
        public static int BaseLevel(WorldMapMarker m) { return m.kind == MarkerKind.BaseOwn ? 12 : 3 + WorldMapMath.Hash(m.gx, m.gy, 25); }
        /// <summary>CR-352: blue for the player, allies and guild; red for everyone else.</summary>
        public static Color BannerColour(MarkerKind k) { return k == MarkerKind.BaseOwn || k == MarkerKind.BaseAlly || k == MarkerKind.BaseGuild ? new Color(0.25f, 0.5f, 0.95f, 1f) : new Color(0.85f, 0.2f, 0.2f, 1f); }

        private static string MarkerPiece(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.BaseOwn: return "Marker_Base_Own"; case MarkerKind.BaseAlly: return "Marker_Base_Ally"; case MarkerKind.BaseGuild: return "Marker_Base_Guild";
                case MarkerKind.EnclaveCorner: return "Marker_Enclave_Corner"; case MarkerKind.HotspotPatrol: return "Marker_Hotspot_Patrol"; case MarkerKind.HotspotRelic: return "Marker_Hotspot_Relic";
                case MarkerKind.HotspotConvoy: return "Marker_Hotspot_Convoy"; case MarkerKind.ScoutCamp: return "Marker_ScoutCamp"; default: return "Marker_Raider";
            }
        }

        private void DrawMarkers(WorldMapCell c)
        {
            if (c.fogged) return;      // MT-GAP-1: unexplored territory must not leak bases, resources or mission markers through the fog
            if (!Cache.Chunks.TryGetValue((WorldMapMath.ChunkOf(c.gx), WorldMapMath.ChunkOf(c.gy)), out WorldMapChunk ch)) return;
            foreach (WorldMapMarker m in ch.markers)
            {
                if (m.gx != c.gx || m.gy != c.gy) continue;
                if ((Layers & LayerOf(m.kind)) == 0 && m.kind != MarkerKind.BaseOwn) continue;
                Sprite sp = Sprite(MarkerPiece(m.kind));
                bool baseKind = m.kind == MarkerKind.BaseOwn || m.kind == MarkerKind.BaseAlly || m.kind == MarkerKind.BaseGuild;
                string piece = null;
                if (baseKind) piece = CastlePiece(m.kind, BaseLevel(m));      // CR-354: the WorldMap3DV1 castles by size band, blue for friends, red for others
                else if (m.kind == MarkerKind.ScoutCamp) piece = "Tent_Camp";
                else if (m.kind == MarkerKind.HotspotRelic) piece = "CrystalNode";
                if (piece != null) { Sprite bs = Bld(piece); if (bs != null) sp = bs; else piece = null; }
                if (sp == null) continue;
                var p = WorldMapMath.ToPlane(m.gx, m.gy); Vector2 s = Camera.ToScreen(p.x, p.y);
                bool own = m.kind == MarkerKind.BaseOwn, isBase = own || m.kind == MarkerKind.BaseAlly || m.kind == MarkerKind.BaseGuild;
                // a soft dark ring under every marker; gold for the player's own base
                bool lod = LowDetail;
                var ring = new GameObject("Ring_" + m.markerId, typeof(RectTransform), typeof(Image)); ring.transform.SetParent(_markerLayer, false);
                var rr = (RectTransform)ring.transform; rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f);
                rr.sizeDelta = new Vector2(150f * Camera.Zoom, 62f * Camera.Zoom); rr.anchoredPosition = new Vector2(s.x, -s.y + 4f * Camera.Zoom);
                if (lod) ring.SetActive(false);
                Image ri = ring.GetComponent<Image>(); ri.sprite = RingSprite(); ri.raycastTarget = false; ri.color = own ? new Color(1f, 0.82f, 0.25f, 0.95f) : new Color(0f, 0f, 0f, 0.35f);      // CR-352: soft contact shadow, 35 percent
                var go = new GameObject("M_" + m.markerId, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                float h = Mathf.Clamp((piece != null ? sp.rect.height * 0.8f : 150f) * Camera.Zoom, 49f, 76f);
                float w = h * sp.rect.width / Mathf.Max(1f, sp.rect.height);      // markers stay 49-76 px high while preserving each sprite ratio
                r.pivot = piece != null ? ContactOf(piece) : new Vector2(0.5f, 0.1f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(s.x, -s.y);      // the manifest ground_contact stands on the cell centre
                Image im = go.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false;
                if (!lod && !baseKind && piece == null)      // CR-680 (P680): the unit markers are alive: a convoy rocks, a patrol or raider breathes (never the buildings; Reduced Motion: static)
                {
                    var mm = go.AddComponent<MapUnitMotion>(); mm.Kind = m.kind == MarkerKind.HotspotConvoy ? MapUnitKind.Caravan : MapUnitKind.Idle; mm.Moving = false; mm.Zoom = Camera.Zoom; mm.Phase = WorldMapMath.Hash(m.gx, m.gy, 313) * 0.01f;
                }
                if (own && piece != null && piece.StartsWith(MyriadOfDragons.Empire.CastleStages.ImpostorPrefix, System.StringComparison.Ordinal)) AttachLiveCastle(im, BaseLevel(m));      // CR-3D-HOME-LIVE: the player's own castle as live 3D when the budget and the models allow
                if (piece != null && !lod) MyriadOfDragons.UI.BuildingAmbienceRig.Attach(im, piece);      // CR-357: castle / camp ids as in building_ambience.json
                if (baseKind && !lod)      // CR-354: the owner's banner (Banner_Blue / Banner_Red art) at the building's right, swaying on its pole foot
                {
                    float z = Camera.Zoom; bool friendly = BannerColour(m.kind).b > BannerColour(m.kind).r;
                    string bn = friendly ? "Banner_Blue" : "Banner_Red"; Sprite bsp = Bld(bn);
                    if (bsp != null)
                    {
                        var flag = new GameObject("Banner_" + m.markerId, typeof(RectTransform), typeof(Image)); flag.transform.SetParent(_markerLayer, false);
                        var fr = (RectTransform)flag.transform; fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.5f); fr.pivot = ContactOf(bn);
                        float bh = Mathf.Clamp(bsp.rect.height * 0.3f * z, 49f, 76f); float bw = bh * bsp.rect.width / Mathf.Max(1f, bsp.rect.height);
                        fr.sizeDelta = new Vector2(bw, bh); fr.anchoredPosition = new Vector2(s.x + w * 0.36f, -s.y + 2f * z);
                        Image fi = flag.GetComponent<Image>(); fi.sprite = bsp; fi.preserveAspect = true; fi.raycastTarget = false;
                        if (MyriadOfDragons.UI.DeviceTiers.Current != MyriadOfDragons.UI.DeviceTier.Low) _banners.Add((fr, WorldMapMath.Hash(m.gx, m.gy, 628) * 0.1f));      // CR-704 (P704): on the Low tier the banner hangs still (no sway tick)
                    }
                }
                if (baseKind && Camera.Zoom >= 0.95f)      // CR-376: a small name + guild tag above the castle at close zoom: own gold, allies blue, others muted red
                {
                    string who = !string.IsNullOrEmpty(m.ownerName) ? m.ownerName : own ? OwnName() : null;
                    if (!string.IsNullOrEmpty(who))
                    {
                        string line = string.IsNullOrEmpty(m.guildTag) ? who : "[" + m.guildTag + "] " + who;
                        Color nc = own ? new Color(1f, 0.85f, 0.3f) : (m.kind == MarkerKind.BaseAlly || m.kind == MarkerKind.BaseGuild) ? new Color(0.45f, 0.7f, 1f) : new Color(0.85f, 0.45f, 0.42f);
                        var pill = new GameObject("NamePill_" + m.markerId, typeof(RectTransform), typeof(Image)); pill.transform.SetParent(_markerLayer, false);      // CC13 item 10: a dark pill under the name so it reads on any ground
                        var pr = (RectTransform)pill.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.pivot = new Vector2(0.5f, 0f);
                        pr.sizeDelta = new Vector2(Mathf.Clamp(line.Length * 13f + 30f, 120f, 340f), 32f); pr.anchoredPosition = new Vector2(s.x, -s.y + h + 2f);
                        Image pim = pill.GetComponent<Image>(); pim.sprite = SoftSprite(); pim.color = new Color(0.03f, 0.05f, 0.09f, 0.82f); pim.raycastTarget = false;
                        var nm = new GameObject("Name_" + m.markerId, typeof(RectTransform), typeof(Text)); nm.transform.SetParent(pill.transform, false);
                        var nr = (RectTransform)nm.transform; nr.anchorMin = Vector2.zero; nr.anchorMax = Vector2.one; nr.offsetMin = nr.offsetMax = Vector2.zero;
                        Text nt = nm.GetComponent<Text>(); nt.font = MyriadOfDragons.UI.HomeArtBoundLayout.CinzelBold(); nt.text = line; nt.fontSize = 22; nt.alignment = TextAnchor.MiddleCenter; nt.color = nc; nt.raycastTarget = false; nt.horizontalOverflow = HorizontalWrapMode.Overflow;
                        var nsh = nm.AddComponent<Shadow>(); nsh.effectColor = new Color(0f, 0f, 0f, 0.9f); nsh.effectDistance = new Vector2(2f, -2f);
                    }
                }
                if (isBase && !lod && Mathf.Abs(s.x + 52f * Camera.Zoom) < 960f - 72f && Mathf.Abs(-s.y + 36f * Camera.Zoom) < 540f - 56f)
                {
                    float bw = 76f * Camera.Zoom, bh = 32f * Camera.Zoom;
                    var bd = new GameObject("Level_" + m.markerId, typeof(RectTransform), typeof(Image)); bd.transform.SetParent(_markerLayer, false);
                    var br = (RectTransform)bd.transform; br.anchorMin = br.anchorMax = new Vector2(0.5f, 0.5f); br.sizeDelta = new Vector2(bw, bh); br.pivot = new Vector2(0.5f, 0.5f);
                    br.anchoredPosition = new Vector2(s.x + 64f * Camera.Zoom, -s.y + 30f * Camera.Zoom);
                    Image bi = bd.GetComponent<Image>(); bi.sprite = MyriadOfDragons.UI.ArcaneUiSprites.Disc(); bi.color = new Color(0.04f, 0.07f, 0.13f, 0.94f); bi.raycastTarget = false;
                    var tx = new GameObject("Text", typeof(RectTransform), typeof(Text)); tx.transform.SetParent(bd.transform, false);
                    var tr = (RectTransform)tx.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
                    Text t = tx.GetComponent<Text>(); t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.text = "Lv " + BaseLevel(m);
                    t.fontSize = 20; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.fontStyle = FontStyle.Bold; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
                }
            }
        }

        // ---- CR-354: fog of war and the water around the realm as two soft, blurred, low-resolution masks drawn over the ground (no cell shape can show)
        private const int MaskW = 128, MaskH = 72;
        private Texture2D _fogTex, _waterTex; private Image _fogImg, _waterImg;
        private readonly float[] _fogA = new float[MaskW * MaskH], _waterA = new float[MaskW * MaskH], _blurTmp = new float[MaskW * MaskH];
        private void DrawMasks(Vector2 size)
        {
            if (_waterImg == null) { _waterImg = MaskImage("WaterMask", out _waterTex); _fogImg = MaskImage("FogMask", out _fogTex); }
            for (int ty = 0; ty < MaskH; ty++)
                for (int tx = 0; tx < MaskW; tx++)
                {
                    float sx = (tx + 0.5f) / MaskW * size.x - size.x * 0.5f, sy = ((MaskH - 1 - ty) + 0.5f) / MaskH * size.y - size.y * 0.5f;
                    Vector2 pl = Camera.ToPlane(new Vector2(sx, sy)); var cell = WorldMapMath.FromPlane(pl.x, pl.y);
                    int i = ty * MaskW + tx; float fog = 0f, water = 0f;
                    if (cell.gx < 0 || cell.gy < 0 || cell.gx >= WorldMapMath.ZoneCells || cell.gy >= WorldMapMath.ZoneCells) water = 1f;
                    else if (Cache.TryCell(cell.gx, cell.gy, out WorldMapCell c)) { if (c.sector == 5) water = 1f; if (c.fogged) fog = 1f; }
                    else fog = 1f;      // not loaded yet: unexplored
                    _fogA[i] = fog; _waterA[i] = water;
                }
            BlurMask(_fogA); BlurMask(_fogA); BlurMask(_waterA);
            PaintMask(_fogTex, _fogA, new Color(0.05f, 0.07f, 0.16f, 1f), 0.62f); PaintMask(_waterTex, _waterA, new Color(0.10f, 0.34f, 0.46f, 1f), 0.92f);
        }
        private Image MaskImage(string name, out Texture2D tex)
        {
            tex = new Texture2D(MaskW, MaskH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false); go.transform.SetSiblingIndex(name == "WaterMask" ? 1 : 2);      // persistent: above the ground, below terrain/props/markers (Redraw clears those)
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            Image im = go.GetComponent<Image>(); im.raycastTarget = false;
            im.sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, MaskW, MaskH), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            return im;
        }
        private void BlurMask(float[] a)
        {
            for (int y = 0; y < MaskH; y++) for (int x = 0; x < MaskW; x++) { float v = 0f; for (int k = -1; k <= 1; k++) v += a[y * MaskW + Mathf.Clamp(x + k, 0, MaskW - 1)]; _blurTmp[y * MaskW + x] = v / 3f; }
            for (int y = 0; y < MaskH; y++) for (int x = 0; x < MaskW; x++) { float v = 0f; for (int k = -1; k <= 1; k++) v += _blurTmp[Mathf.Clamp(y + k, 0, MaskH - 1) * MaskW + x]; a[y * MaskW + x] = v / 3f; }
        }
        private static void PaintMask(Texture2D tex, float[] a, Color col, float maxAlpha)
        {
            var px = new Color32[MaskW * MaskH];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(col.r, col.g, col.b, Mathf.Clamp01(a[i]) * maxAlpha);
            tex.SetPixels32(px); tex.Apply(false, false);
        }

        /// <summary>CR-352: fog of war as soft painted veils (Fog_Veil, wider than a tile so neighbours blend) instead of square reveals.</summary>
        private void DrawFogVeils(List<WorldMapCell> visible)
        {
            Sprite veil = Sprite("Fog_Veil"); if (veil == null) return;
            foreach (WorldMapCell c in visible)
            {
                if (!c.fogged) continue;
                var p = WorldMapMath.ToPlane(c.gx, c.gy); Vector2 s = Camera.ToScreen(p.x, p.y);
                var go = new GameObject("Veil_" + c.gx + "_" + c.gy, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_terrainLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                float w = WorldMapMath.TileW * 1.9f * Camera.Zoom; r.sizeDelta = new Vector2(w, w * veil.rect.height / veil.rect.width); r.anchoredPosition = new Vector2(s.x, -s.y);
                Image im = go.GetComponent<Image>(); im.sprite = veil; im.color = new Color(1f, 1f, 1f, 0.55f); im.raycastTarget = false;
            }
        }

        /// <summary>CR-275: Fog_Edge_Strip, bottom-anchored and tiled, 40 percent opacity: along the map's bottom edge and where explored ground meets an unexplored cell.</summary>
        private void DrawFogEdges(List<WorldMapCell> visible)
        {
            Sprite strip = Sprite("Fog_Edge_Strip"); if (strip == null) return;
            foreach (WorldMapCell c in visible)
            {
                bool mapEdge = c.gx == WorldMapMath.ZoneCells - 1 || c.gy == WorldMapMath.ZoneCells - 1;
                bool edge = mapEdge;
                if (!edge && c.fogged)
                    foreach (var d in new[] { (1, 0), (0, 1), (-1, 0), (0, -1) })
                        if (Cache.TryCell(c.gx + d.Item1, c.gy + d.Item2, out WorldMapCell n) && !n.fogged) { edge = true; break; }
                if (!edge) continue;
                var p = WorldMapMath.ToPlane(c.gx, c.gy); Vector2 s = Camera.ToScreen(p.x, p.y);
                var go = new GameObject("FogEdge_" + c.gx + "_" + c.gy, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                float w = WorldMapMath.TileW * 1.2f * Camera.Zoom, h = w * strip.rect.height / strip.rect.width;
                r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(s.x, -s.y - WorldMapMath.TileH * 0.5f * Camera.Zoom);      // bottom edge of the tile
                Image im = go.GetComponent<Image>(); im.sprite = strip; im.color = new Color(1f, 1f, 1f, 0.4f); im.raycastTarget = false;
            }
        }

        /// <summary>The terrain face of a sector (for the tap panel picture).</summary>
        public Sprite TerrainPicture(int sector) => Face(TerrainFor(new WorldMapCell { sector = sector }, false));
        public Sprite MarkerPicture(CellOccupancy o) => o == CellOccupancy.Own ? Sprite("Marker_Base_Own") : o == CellOccupancy.Ally ? Sprite("Marker_Base_Ally") : o == CellOccupancy.Guild ? Sprite("Marker_Base_Guild") : null;

        /// <summary>CR-267 step 4: each march's squad token moves along its route by the clock; the route is a dotted line with a small squad token on it.</summary>
        /// <summary>Layer filter bits: Explore (camps, raiders, enclave corners), Missions (hotspots), Cargo (squads and routes), Base (bases).</summary>
        public const int LayerExplore = 1, LayerMissions = 2, LayerCargo = 4, LayerBase = 8;
        public int Layers = 15;
        private static int LayerOf(MarkerKind k)
        {
            switch (k) { case MarkerKind.BaseOwn: case MarkerKind.BaseAlly: case MarkerKind.BaseGuild: return LayerBase; case MarkerKind.HotspotPatrol: case MarkerKind.HotspotRelic: case MarkerKind.HotspotConvoy: return LayerMissions; default: return LayerExplore; }
        }

        // ---- CC13 item 10: the march token faces its travel direction (the art faces left, so it is mirrored when the march goes right), walks with a bob, leaves dust, and glides between redraws
        private sealed class TokenView { public RectTransform badge; public int fromGx, fromGy, toGx, toGy; public RectTransform rt; public RectTransform[] escorts; public Vector2 a, b; public long start, end; public float smooth = -1f, nextDust; public bool faceRight; public MapUnitMotion motion; public UnityEngine.Sprite[] frames; public Image[] escortImages; public float planeSpeed; public RectTransform shadow; public Image img; public string id, tokenKind; public bool mine, marching; public Vector2 pos; public string unitType, animState; }
        private readonly Dictionary<string, MapUnitFigureSlot> _figureSlots = new Dictionary<string, MapUnitFigureSlot>();      // CR-695: one 3D figure billboard per marching unit (the commander first)
        private readonly Dictionary<string, MapUnitDust> _unitDust = new Dictionary<string, MapUnitDust>();      // CR-680: per unit, kept across the redraws that rebuild the unit objects
        private readonly List<TokenView> _tokenViews = new List<TokenView>();
        private readonly HashSet<string> _marchFormationLogged = new HashSet<string>();
        private sealed class Puff { public RectTransform rt; public Image img; public float born, life, size; }
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly List<Puff> _pings = new List<Puff>();
        private static Sprite _pingRing, _soft;
        private static Sprite PingRingSprite()
        {
            if (_pingRing != null) return _pingRing;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f; tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.1f))); }
            tex.Apply(); return _pingRing = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
        }
        private static Sprite SoftSprite()
        {
            if (_soft != null) return _soft;
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f); tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 3f))); }
            tex.Apply(); return _soft = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 100f);
        }

        private void SpawnFx(Sprite sp, Color c, Vector2 screen, float size, float life, List<Puff> into)
        {
            var go = new GameObject("Fx", typeof(RectTransform), typeof(Image)); go.transform.SetParent(into == _pings ? (Transform)transform : _markerLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(size, size); r.anchoredPosition = new Vector2(screen.x, -screen.y);
            Image im = go.GetComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false;
            into.Add(new Puff { rt = r, img = im, born = Time.unscaledTime, life = life, size = size });
        }

        /// <summary>The click-to-move ping: a ring that expands and fades at the tapped point (a short static ring under Reduced Motion).</summary>
        private void Ping(Vector2 localCentred)
        {
            SpawnFx(PingRingSprite(), new Color(1f, 0.86f, 0.4f, 0.95f), new Vector2(localCentred.x, -localCentred.y), 36f, MyriadOfDragons.UI.MotionKit.Allowed ? 0.55f : 0.25f, _pings);
        }

        private void TickFx(List<Puff> list, bool ring)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Puff p = list[i];
                if (p.rt == null) { list.RemoveAt(i); continue; }
                float k = (Time.unscaledTime - p.born) / p.life;
                if (k >= 1f) { DestroyImmediate(p.rt.gameObject); list.RemoveAt(i); continue; }
                float e = 1f - (1f - k) * (1f - k);      // ease-out
                float sz = ring ? p.size * (1f + 2.4f * e) : p.size * (1f + 1.1f * e);
                p.rt.sizeDelta = new Vector2(sz, sz);
                Color c = p.img.color; c.a = (ring ? 0.95f : 0.38f) * (1f - k); p.img.color = c;
                if (!ring) p.rt.anchoredPosition += new Vector2(0f, 9f * Time.unscaledDeltaTime);
            }
        }

        /// <summary>Per frame: glide each march token along its route (eased, never a jump), keep it mirrored to its heading, bob its walk, move its escorts and drop dust behind it.</summary>
        private void TickTokens()
        {
            bool moving = MyriadOfDragons.UI.MotionKit.Allowed;
            float t = Time.unscaledTime;
            for (int i = _tokenViews.Count - 1; i >= 0; i--)
            {
                TokenView v = _tokenViews[i];
                if (v.rt == null) { _tokenViews.RemoveAt(i); continue; }
                float target = Mathf.Clamp01((float)(WorldMapMath.ClockMs - v.start) / Mathf.Max(1f, v.end - v.start));
                v.smooth = v.smooth < 0f ? target : (moving ? Mathf.Lerp(v.smooth, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)) : target);
                float u = v.smooth;
                Vector2 pos = Camera.ToScreen(Mathf.Lerp(v.a.x, v.b.x, u), Mathf.Lerp(v.a.y, v.b.y, u));
                bool walking = moving && u < 1f;
                string state = u < 1f && WorldMapMath.ClockMs >= v.start ? "march" : WorldMapMath.ClockMs - v.end < ImpactMs ? "work" : "idle";
                if (state != v.animState)
                {
                    string clip = MapUnitClipConfig.ClipFor(v.unitType, state, v.id, false);
                    Debug.Log("[MAPANIM] unit=" + v.unitType + " state=" + state + " clip=" + (clip ?? "fallback-current-motion"));
                    v.animState = state;
                }
                v.rt.anchoredPosition = new Vector2(pos.x, -pos.y);      // CR-680: the hop, tilt, squash and dust are MapUnitMotion's (it adds its offset in LateUpdate)
                v.pos = new Vector2(pos.x, -pos.y); v.marching = u < 1f;
                if (v.badge != null) v.badge.anchoredPosition = new Vector2(pos.x, -pos.y + 78f * Camera.Zoom);      // CR-1042: the badge rides with the token
                if (v.shadow != null) v.shadow.anchoredPosition = new Vector2(pos.x, -pos.y + 2f * Camera.Zoom);      // CR-689: the contact shadow stays on the ground while the token hops
                if (v.motion != null) { v.motion.Kind = MapUnitKinds.For(v.tokenKind, u < 1f); v.motion.Moving = u < 1f; v.motion.FaceRight = v.faceRight; v.motion.Zoom = Camera.Zoom; v.motion.HeadingX = v.faceRight ? 1f : -1f; }
                for (int k = 0; v.escorts != null && k < v.escorts.Length; k++)
                {
                    if (v.escorts[k] == null) continue;
                    float uk = Mathf.Clamp01(u - (k + 1) * 0.018f); Vector2 pk = Camera.ToScreen(Mathf.Lerp(v.a.x, v.b.x, uk), Mathf.Lerp(v.a.y, v.b.y, uk));
                    v.escorts[k].anchoredPosition = new Vector2(pk.x, -pk.y + (v.motion != null && v.motion.enabled ? v.motion.CurrentBobPx : 0f));      // CR-726 (P726): the escorts hop with the token (the same offset)
                }
                if (walking) { }      // CR-680: dust moved to MapUnitDust (pooled, 6 puffs per unit)
                // CR-689 (P689): the escort soldiers walk at the march's speed (the frame was picked once per redraw at a fixed 8 fps, so they froze between redraws) and vanish when the march has arrived
                if (v.escortImages != null && v.frames != null && v.frames.Length > 0)
                {
                    float fps = MapUnitCurves.EscortFps(v.planeSpeed, v.frames.Length);
                    for (int k = 0; k < v.escortImages.Length; k++)
                    {
                        Image ei = v.escortImages[k]; if (ei == null) continue;
                        ei.gameObject.SetActive(u < 1f);
                        ei.sprite = v.frames[moving ? MapUnitCurves.EscortFrame(t, fps, k + 1, v.frames.Length) : 0];      // Reduced Motion: a still first frame
                    }
                }
            }
        }

        /// <summary>CR-695 (P695): after the tokens have moved, the commander's march and up to two others stand as animated 3D figures (FigureBillboard) while they march on screen; the sprite token (with its MapUnitMotion bob) stays
        /// whenever no figure can be had (Reduced Motion, the cap, the prefab still loading, or the unit off screen).</summary>
        private readonly List<bool> _fMine = new List<bool>(), _fMarching = new List<bool>(), _fOnScreen = new List<bool>();
        private readonly List<int> _fChosen = new List<int>(); private bool[] _fChosenFlags = new bool[8];
        private readonly HashSet<string> _fLive = new HashSet<string>(); private readonly List<string> _fGone = new List<string>();

        private void TickFigures()
        {
            // CR-726 (P726): the working lists are fields, cleared each frame (this ran with five fresh collections a frame)
            _fMine.Clear(); _fMarching.Clear(); _fOnScreen.Clear(); _fLive.Clear(); _fGone.Clear();
            foreach (TokenView v in _tokenViews)
            {
                _fMine.Add(v.mine); _fMarching.Add(v.marching);
                _fOnScreen.Add(Mathf.Abs(v.pos.x) < 960f + 60f && Mathf.Abs(v.pos.y) < 540f + 60f);
            }
            MapUnitFigureRules.Select(_fMine, _fMarching, _fOnScreen, MapUnitFigureConfig.Current.maxFigures, _fChosen);
            if (_fChosenFlags.Length < _tokenViews.Count) _fChosenFlags = new bool[Mathf.Max(8, _tokenViews.Count * 2)];
            System.Array.Clear(_fChosenFlags, 0, _fChosenFlags.Length);
            for (int c = 0; c < _fChosen.Count; c++) _fChosenFlags[_fChosen[c]] = true;      // O(1) lookup instead of List.Contains
            var live = _fLive;
            for (int i = 0; i < _tokenViews.Count; i++)
            {
                TokenView v = _tokenViews[i]; if (v.rt == null || string.IsNullOrEmpty(v.id)) continue;
                live.Add(v.id);
                if (!_figureSlots.TryGetValue(v.id, out MapUnitFigureSlot slot)) { slot = new MapUnitFigureSlot(); _figureSlots[v.id] = slot; }
                bool active = slot.Tick(_fChosenFlags[i], _rt, v.pos, v.faceRight, Camera.Zoom, v.planeSpeed, v.unitType, v.id, v.animState, false);
                if (v.img != null) v.img.enabled = !active;      // the figure stands in for the sprite
                if (v.motion != null) v.motion.enabled = !active;
            }
            foreach (var kv in _figureSlots) if (!live.Contains(kv.Key)) _fGone.Add(kv.Key);
            for (int g = 0; g < _fGone.Count; g++) { _figureSlots[_fGone[g]].Release(); _figureSlots.Remove(_fGone[g]); }
        }

        private void ReleaseFigures() { foreach (var kv in _figureSlots) kv.Value.Release(); _figureSlots.Clear(); }

        /// <summary>CR-726 (P726): when the view is hidden or the app pauses: every figure billboard is disposed (their cameras and render textures), the dust puffs are cleared and the map's own timers stop (nothing ticks while disabled). Everything is rebuilt by the next TickTokens / TickFigures after the view is enabled or the app resumes.</summary>
        public void SuspendFx()
        {
            ReleaseFigures();
            foreach (var ud in _unitDust.Values) ud.Destroy();
            _unitDust.Clear();
            _velocity = Vector2.zero;
        }

        private void OnDisable() { SuspendFx(); }
        private void OnApplicationPause(bool paused) { if (paused) SuspendFx(); }

        private readonly HashSet<string> _dustSeen = new HashSet<string>();

        /// <summary>The unit's dust pool, created on first use under this view (below the marker layer) and kept for as long as the unit exists.</summary>
        private MapUnitDust DustFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _dustSeen.Add(id);
            if (!_unitDust.TryGetValue(id, out MapUnitDust d)) { d = new MapUnitDust(_rt, SoftSprite(), _markerLayer != null ? _markerLayer.GetSiblingIndex() : 0); _unitDust[id] = d; }
            return d;
        }

        private void PruneDust()
        {
            if (_unitDust.Count == _dustSeen.Count) return;
            var gone = new List<string>();
            foreach (var kv in _unitDust) if (!_dustSeen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (string id in gone) { _unitDust[id].Destroy(); _unitDust.Remove(id); }
        }

        private void DrawTokens()
        {
            _tokenViews.Clear(); _dustSeen.Clear();
            try { DrawTokensInner(); } finally { PruneDust(); }
        }

        private void DrawTokensInner()
        {
            if ((Layers & LayerCargo) == 0) return;
            Sprite sqDefault = Sprite("Marker_Cargo_Squad");
            foreach (var kv in Cache.Chunks)
                foreach (WorldMapCargoToken t in kv.Value.tokens)
                {
                    Sprite sq = Sprite("Token_March_" + (string.IsNullOrEmpty(t.kind) ? "Spear" : t.kind)) ?? sqDefault; if (sq == null) continue;
                    var a = WorldMapMath.ToPlane(t.fromGx, t.fromGy); var b = WorldMapMath.ToPlane(t.toGx, t.toGy);
                    float u = Mathf.Clamp01((float)(WorldMapMath.ClockMs - t.startUtcMs) / Mathf.Max(1f, t.endUtcMs - t.startUtcMs));
                    Vector2 pos = Camera.ToScreen(Mathf.Lerp(a.x, b.x, u), Mathf.Lerp(a.y, b.y, u));
                    if (ShowRoutes) DrawRoute(new Vector2(a.x, a.y), new Vector2(b.x, b.y), u, t.mine);      // CR-1042: the "March Path" toggle; CR-688 (P688): the dotted route from the origin to the destination, fading behind the unit
                    // CR-689 (P689): a soft contact shadow under every token (it reads as standing on the ground at 1x); the same soft ellipse the markers use, no new art
                    var shGo = new GameObject("Shadow_" + t.tokenId, typeof(RectTransform), typeof(Image)); shGo.transform.SetParent(_markerLayer, false);
                    var shR = (RectTransform)shGo.transform; shR.anchorMin = shR.anchorMax = new Vector2(0.5f, 0.5f); shR.sizeDelta = new Vector2(78f * Camera.Zoom, 28f * Camera.Zoom); shR.anchoredPosition = new Vector2(pos.x, -pos.y + 2f * Camera.Zoom);
                    Image shI = shGo.GetComponent<Image>(); shI.sprite = RingSprite(); shI.color = new Color(0f, 0f, 0f, 0.42f); shI.raycastTarget = false;
                    var go = new GameObject("Tok_" + t.tokenId, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
                    var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                    float w = 54f * Camera.Zoom * 1.3f; r.pivot = new Vector2(0.5f, 0.15f); r.sizeDelta = new Vector2(w, w * sq.rect.height / sq.rect.width); r.anchoredPosition = new Vector2(pos.x, -pos.y);
                    Image im = go.GetComponent<Image>(); im.sprite = sq; im.raycastTarget = false;
                    string unitType = MapUnitClipConfig.Normalize(t.kind);
                    var tv = new TokenView { rt = r, a = new Vector2(a.x, a.y), b = new Vector2(b.x, b.y), start = t.startUtcMs, end = t.endUtcMs, smooth = u, unitType = unitType, animState = u < 1f ? "march" : "idle" };
                    Debug.Log("[MAPANIM] unit=" + unitType + " state=" + tv.animState + " clip=" + (MapUnitClipConfig.ClipFor(unitType, tv.animState, t.tokenId, false) ?? "fallback-current-motion"));
                    tv.motion = go.AddComponent<MapUnitMotion>(); tv.motion.Kind = MapUnitKind.Walker; tv.motion.Phase = WorldMapMath.Hash(t.fromGx, t.toGy, 977) * 0.01f; tv.motion.Dust = DustFor(t.tokenId);      // CR-680: the procedural walk
                    Vector2 heading = Camera.ToScreen(b.x, b.y) - Camera.ToScreen(a.x, a.y); tv.faceRight = heading.x > 0f;      // CC13 item 10: the token art faces left: mirror it when the march heads right
                    r.localScale = new Vector3(tv.faceRight ? -1f : 1f, 1f, 1f);
                    tv.shadow = shR; tv.img = im; tv.id = t.tokenId; tv.tokenKind = t.kind; tv.mine = t.mine;
                    if (_figureSlots.TryGetValue(t.tokenId, out MapUnitFigureSlot figSlot) && figSlot.Active) im.enabled = false;      // CR-695: a standing figure replaces the sprite across redraws
                    tv.fromGx = t.fromGx; tv.fromGy = t.fromGy; tv.toGx = t.toGx; tv.toGy = t.toGy;
                    tv.badge = MakeBadge(t, pos);      // CR-1042: the avatar portrait (own) or the squad crest (allied) rides above the token
                    if (ShowRoutes && u < 1f) DrawDestination(new Vector2(b.x, b.y), t.mine);
                    LogToken(t, false);
                    _tokenViews.Add(tv);
                    int before = _markerLayer.childCount;
                    tv.planeSpeed = Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y)) / Mathf.Max(1f, (t.endUtcMs - t.startUtcMs) / 1000f);
                    DrawUnitLine(t, new Vector2(a.x, a.y), new Vector2(b.x, b.y), u, tv);
                    int made = _markerLayer.childCount - before;
                    if (made > 0) { tv.escorts = new RectTransform[made]; for (int e = 0; e < made; e++) tv.escorts[e] = (RectTransform)_markerLayer.GetChild(before + e); }      // CR-376: marching armies as small unit lines on the path
                    DrawImpact(t, new Vector2(b.x, b.y));              // CR-376: flash + floating damage numbers when the march reaches its target
                }
        }

        // ---- CR-1042 (P1042, BS-21 change 3): the march badge, the visible route, the destination ring and the tap info
        /// <summary>The "March Path" toggle: the route dots and the destination rings (the layers popup flips it).</summary>
        public bool ShowRoutes = true;
        public Sprite WorldPiece(string name) => Sprite(name);
        private readonly HashSet<string> _loggedTokens = new HashSet<string>();
        private GameObject _tokInfo; private string _tokInfoId; private Text _tokInfoEta; private long _tokInfoEnd; private bool _tokInfoMine;

        private RectTransform MakeBadge(WorldMapCargoToken t, Vector2 pos)
        {
            float d = Mathf.Max(30f, 40f * Camera.Zoom);
            var go = new GameObject("Badge_" + t.tokenId, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(d, d); r.anchoredPosition = new Vector2(pos.x, -pos.y + 78f * Camera.Zoom);
            Image back = go.GetComponent<Image>(); back.sprite = MyriadOfDragons.UI.ArcaneUiSprites.Disc(); back.color = new Color(0.03f, 0.05f, 0.1f, 0.95f); back.raycastTarget = false;
            Sprite pic = Resources.Load<Sprite>(t.mine ? WorldMapMarchVisuals.AvatarPortraitPath : "UI/GuildCrests3DV1/pieces/" + WorldMapMarchVisuals.CrestFor(t.tokenId));
            if (pic != null)
            {
                var pg = new GameObject("Picture", typeof(RectTransform), typeof(Image)); pg.transform.SetParent(go.transform, false);
                var pr = (RectTransform)pg.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(d * 0.76f, d * 0.76f); pr.anchoredPosition = Vector2.zero;
                Image pi = pg.GetComponent<Image>(); pi.sprite = pic; pi.preserveAspect = true; pi.raycastTarget = false;
            }
            var rg = new GameObject("Ring", typeof(RectTransform), typeof(Image)); rg.transform.SetParent(go.transform, false);
            var rr = (RectTransform)rg.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Sprite crestFrame = Sprite("Marker_Squad_Crest_Frame");      // CR-1064: the crest frame (a ring with a transparent centre) when it has shipped, else the slot ring as before
            Image ri = rg.GetComponent<Image>(); ri.sprite = crestFrame ?? Sprite("March_Slot_Ring") ?? RingSprite(); ri.color = crestFrame != null ? Color.white : WorldMapMarchVisuals.RouteColor(t.mine); ri.preserveAspect = crestFrame != null; ri.raycastTarget = false;
            return r;
        }

        private void DrawDestination(Vector2 b, bool mine)
        {
            Sprite cap = Sprite("Marker_Route_Cap");      // CR-1064: the teardrop pin with a ring at the destination end of the route; the tinted Node_Available stays the fallback
            Sprite ring = cap ?? Sprite("Node_Available"); if (ring == null) return;
            Vector2 s = Camera.ToScreen(b.x, b.y); float size = Mathf.Max(30f, 46f * Camera.Zoom);
            var go = new GameObject("Destination", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            if (cap != null) { float ph = size * 1.25f; r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(ph * cap.rect.width / Mathf.Max(1f, cap.rect.height), ph); }      // the pin's tip stands on the destination point
            else r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2(s.x, -s.y);
            Image im = go.GetComponent<Image>(); im.sprite = ring; im.preserveAspect = true; im.color = cap != null ? Color.white : new Color(0.45f, 0.9f, 0.5f, 0.95f); im.raycastTarget = false;
        }

        private void LogToken(WorldMapCargoToken t, bool tapped)
        {
            if (!tapped && !_loggedTokens.Add(t.tokenId)) return;
            Debug.Log("[MARCHTOKEN] id=" + t.tokenId + " squad=" + WorldMapMarchVisuals.SquadLabel(t.mine, t.tokenId) + " route=" + WorldMapMarchVisuals.RouteLabel(t.fromGx, t.fromGy, t.toGx, t.toGy) + " mine=" + t.mine + (tapped ? " tap=1" : string.Empty));
        }

        /// <summary>A tap on (or just above) a marching token opens its info instead of selecting the cell under it.</summary>
        private bool TryTapToken(Vector2 local)
        {
            for (int i = 0; i < _tokenViews.Count; i++)
            {
                TokenView v = _tokenViews[i]; if (v.rt == null || v.id == null) continue;
                float reach = 56f * Mathf.Max(0.8f, Camera.Zoom);
                if (Vector2.Distance(local, v.pos + new Vector2(0f, 40f * Camera.Zoom)) > reach) continue;
                ShowTokenInfo(v); return true;
            }
            return false;
        }

        private void ShowTokenInfo(TokenView v)
        {
            CloseTokenInfo();
            _tokInfoId = v.id; _tokInfoEnd = v.end; _tokInfoMine = v.mine;
            Debug.Log("[MARCHTOKEN] id=" + v.id + " squad=" + WorldMapMarchVisuals.SquadLabel(v.mine, v.id) + " route=" + WorldMapMarchVisuals.RouteLabel(v.fromGx, v.fromGy, v.toGx, v.toGy) + " mine=" + v.mine + " tap=1");
            var go = new GameObject("TokenInfo", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_rt, false); _tokInfo = go;
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(330f, 124f);
            Image bg = go.GetComponent<Image>(); bg.color = new Color(0.03f, 0.05f, 0.09f, 0.94f); bg.raycastTarget = false;
            var ol = go.AddComponent<Outline>(); ol.effectColor = WorldMapMarchVisuals.RouteColor(v.mine); ol.effectDistance = new Vector2(2f, -2f);
            Font font = MyriadOfDragons.UI.HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();
            InfoLine(go.transform, font, 0, v.mine ? MyriadOfDragons.UI.StringTable.T("worldmap.token_own", "YOUR MARCH") : MyriadOfDragons.UI.StringTable.T("worldmap.token_allied", "ALLIED MARCH"), 24, WorldMapMarchVisuals.RouteColor(v.mine));
            InfoLine(go.transform, font, 1, MyriadOfDragons.UI.StringTable.F("worldmap.token_to", "TO  X {0}  Y {1}", v.toGx, v.toGy), 22, new Color(0.96f, 0.92f, 0.82f));
            _tokInfoEta = InfoLine(go.transform, font, 2, string.Empty, 22, new Color(1f, 0.93f, 0.7f));
            TickTokenInfo();
        }

        private static Text InfoLine(Transform p, Font font, int row, string text, int size, Color c)
        {
            var go = new GameObject("Line" + row, typeof(RectTransform), typeof(Text)); go.transform.SetParent(p, false);
            var r = (RectTransform)go.transform; r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f); r.sizeDelta = new Vector2(-24f, 34f); r.anchoredPosition = new Vector2(0f, -10f - row * 36f);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleLeft; t.color = c; t.text = text; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private void TickTokenInfo()
        {
            if (_tokInfo == null) return;
            TokenView v = null; for (int i = 0; i < _tokenViews.Count; i++) if (_tokenViews[i].id == _tokInfoId && _tokenViews[i].rt != null) { v = _tokenViews[i]; break; }
            long left = _tokInfoEnd - WorldMapMath.ClockMs;
            if (v == null || left < -3000) { CloseTokenInfo(); return; }
            string eta = left > 0 ? MyriadOfDragons.UI.StringTable.F("worldmap.token_eta", "ARRIVES IN  {0}", WorldMapMarchVisuals.FormatRemaining(left)) : MyriadOfDragons.UI.StringTable.T("worldmap.token_arrived", "ARRIVED");
            if (_tokInfoEta != null && _tokInfoEta.text != eta) _tokInfoEta.text = eta;
            Rect rc = _rt.rect; var r = (RectTransform)_tokInfo.transform;
            float x = Mathf.Clamp(v.pos.x, rc.xMin + 190f, rc.xMax - 190f), y = Mathf.Clamp(v.pos.y + 150f * Camera.Zoom + 40f, rc.yMin + 80f, rc.yMax - TopStripPx - 70f);
            r.anchoredPosition = new Vector2(x, y);
        }

        private void CloseTokenInfo() { if (_tokInfo != null) { Destroy(_tokInfo); _tokInfo = null; } _tokInfoId = null; _tokInfoEta = null; }

        // ---- CR-1077 (P1077): territory borders
        /// <summary>The "BORDERS" toggle in the layers popup (beside MARCH PATH).</summary>
        public bool ShowBorders = true;
        private string _borderLast;

        private void LogBorder(bool on, int edges, int own, int ally, int enemy)
        {
            string st = WorldMapTerritory.State(on, edges, own, ally, enemy);
            if (st == _borderLast) return; _borderLast = st;
            Debug.Log("[MAPBORDER] state=" + st);
        }

        /// <summary>DECORATIVE (CR-1089): the borders come from an invented 2-cell radius around each base (<see cref="WorldMapTerritory"/>), not from server territory; replace them when the server sends real territory.</summary>
        private void DrawBorders(List<WorldMapCell> visible)
        {
            if (!ShowBorders || LowDetail || MyriadOfDragons.UI.DeviceTiers.Current == MyriadOfDragons.UI.DeviceTier.Low || visible.Count == 0) { LogBorder(ShowBorders && !LowDetail, 0, 0, 0, 0); return; }
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (WorldMapCell c in visible) { minX = Mathf.Min(minX, c.gx); maxX = Mathf.Max(maxX, c.gx); minY = Mathf.Min(minY, c.gy); maxY = Mathf.Max(maxY, c.gy); }
            var bases = new List<WorldMapTerritory.Base>();
            foreach (var kv in Cache.Chunks)
                foreach (WorldMapCell c in kv.Value.cells)
                {
                    if (c.fogged || c.occupancy == CellOccupancy.Empty) continue;      // fogged ground never leaks a base
                    if (c.gx < minX - WorldMapTerritory.Radius - 1 || c.gx > maxX + WorldMapTerritory.Radius + 1 || c.gy < minY - WorldMapTerritory.Radius - 1 || c.gy > maxY + WorldMapTerritory.Radius + 1) continue;
                    bases.Add(new WorldMapTerritory.Base { Gx = c.gx, Gy = c.gy, Kind = WorldMapTerritory.OfOccupancy(c.occupancy) });
                }
            int edges = 0, own = 0, ally = 0, enemy = 0; const int Max = 360;
            if (bases.Count > 0)
                foreach (WorldMapCell c in visible)
                {
                    if (c.fogged) continue;
                    WorldMapTerritory.Kind k = WorldMapTerritory.ClassAt(c.gx, c.gy, bases); if (k == WorldMapTerritory.Kind.None) continue;
                    var p = WorldMapMath.ToPlane(c.gx, c.gy);
                    foreach (int[] e in WorldMapTerritory.Edges)
                    {
                        if (edges >= Max) break;
                        if (!WorldMapTerritory.ShouldDraw(k, WorldMapTerritory.ClassAt(c.gx + e[0], c.gy + e[1], bases))) continue;
                        Vector2 a = Camera.ToScreen(WorldMapTerritory.Corner(p.x, p.y, e[2]).x, WorldMapTerritory.Corner(p.x, p.y, e[2]).y), b = Camera.ToScreen(WorldMapTerritory.Corner(p.x, p.y, e[3]).x, WorldMapTerritory.Corner(p.x, p.y, e[3]).y);
                        DrawBorderSegment(a, b, k);
                        edges++; if (k == WorldMapTerritory.Kind.Own) own++; else if (k == WorldMapTerritory.Kind.Ally) ally++; else enemy++;
                    }
                }
            LogBorder(true, edges, own, ally, enemy);
        }

        private void DrawBorderSegment(Vector2 a, Vector2 b, WorldMapTerritory.Kind k)
        {
            float thick = Mathf.Max(3f, 4.5f * Camera.Zoom); Color col = WorldMapTerritory.ColourOf(k);
            switch (WorldMapTerritory.StyleOf(k))
            {
                case WorldMapTerritory.LineStyle.Solid: Dash(a, b, thick, col); break;
                case WorldMapTerritory.LineStyle.Dashed: Dash(Vector2.Lerp(a, b, 0.05f), Vector2.Lerp(a, b, 0.45f), thick, col); Dash(Vector2.Lerp(a, b, 0.55f), Vector2.Lerp(a, b, 0.95f), thick, col); break;
                default: Dot(Vector2.Lerp(a, b, 0.3f), thick * 1.5f, col); Dot(Vector2.Lerp(a, b, 0.7f), thick * 1.5f, col); break;
            }
        }

        private static string OwnName()
        {
            var p = MyriadOfDragons.Data.SaveManager.SaveData;
            return MyriadOfDragons.UI.MetagameShellProfileBinding.DisplayNameFor(p != null ? p.playerName : null);
        }

        private static UnityEngine.Sprite[][] _unitFrames;
        /// <summary>CR-376: the existing soldier walk sheet (NPC_Soldier_Walk_96x96: four headings by eight frames), cut once; no new art.</summary>
        private static UnityEngine.Sprite[][] UnitFrames()
        {
            if (_unitFrames != null) return _unitFrames;
            Texture2D tex = Resources.Load<Texture2D>("UI/Empire/Living/NPC_Soldier_Walk_96x96"); if (tex == null) return null;
            int cols = Mathf.Max(1, tex.width / 96), rows = Mathf.Max(1, tex.height / 96);
            var sheet = new UnityEngine.Sprite[rows][];
            for (int r = 0; r < rows; r++)
            {
                sheet[r] = new UnityEngine.Sprite[cols];
                for (int c = 0; c < cols; c++) sheet[r][c] = UnityEngine.Sprite.Create(tex, new Rect(c * 96, tex.height - (r + 1) * 96, 96, 96), new Vector2(0.5f, 8f / 96f), 100f, 0u, SpriteMeshType.FullRect);
            }
            return _unitFrames = sheet;
        }

        /// <summary>Four small soldiers in a line behind the march token, facing the way the march goes (frame animation, not sliding).</summary>
        private void DrawUnitLine(WorldMapCargoToken t, Vector2 a, Vector2 b, float u, TokenView tv)
        {
            MapUnitFigureConfig.Data cfg = MapUnitFigureConfig.Formation;
            int formationCount = MyriadOfDragons.UI.DeviceTiers.Current == MyriadOfDragons.UI.DeviceTier.Low ? cfg.lowFormationFigures : cfg.formationFigures;
            formationCount = Mathf.Clamp(formationCount, 2, 5);
            UnityEngine.Sprite[][] sheet = UnitFrames(); if (sheet == null || u >= 1f) return;      // CR-689: visible at every zoom (the soldiers scale with it); only the Low tier and a finished march hide them
            Vector2 dir = Camera.ToScreen(b.x, b.y) - Camera.ToScreen(a.x, a.y);
            UnityEngine.Sprite[] frames = sheet[Mathf.Min(MyriadOfDragons.UI.EmpireWalkerSim.DirectionRow(dir), sheet.Length - 1)];
            float size = 64f * Camera.Zoom;
            tv.frames = frames; tv.escortImages = new Image[formationCount];
            for (int k = 1; k <= formationCount; k++)
            {
                float uk = Mathf.Clamp01(u - k * 0.018f); Vector2 pk = Camera.ToScreen(Mathf.Lerp(a.x, b.x, uk), Mathf.Lerp(a.y, b.y, uk));
                var go = new GameObject("Unit_" + t.tokenId + "_" + k, typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 8f / 96f); r.sizeDelta = new Vector2(size, size); r.anchoredPosition = new Vector2(pk.x, -pk.y);
                Image im = go.GetComponent<Image>(); im.sprite = frames[MapUnitCurves.EscortFrame(Time.unscaledTime, MapUnitCurves.EscortFps(tv.planeSpeed, frames.Length), k, frames.Length)]; im.raycastTarget = false; tv.escortImages[k - 1] = im;
            }
            if (_marchFormationLogged.Add(t.tokenId)) Debug.Log("[MARCHFORM] token=" + t.tokenId + " figures=" + formationCount);
        }

        public const long ImpactMs = 1600;
        /// <summary>A march that reached its target in the last 1.6 s: a warm flash on the cell and three floating damage numbers that rise and fade (skipped under Reduced Motion).</summary>
        private void DrawImpact(WorldMapCargoToken t, Vector2 target)
        {
            if (MyriadOfDragons.UI.MotionPolicy.ReduceMotion) return;
            long since = WorldMapMath.ClockMs - t.endUtcMs; if (since < 0 || since >= ImpactMs) return;
            float f = since / (float)ImpactMs; Vector2 sp = Camera.ToScreen(target.x, target.y);
            Dot(new Vector2(sp.x, sp.y - 20f * Camera.Zoom), (70f + 150f * f) * Camera.Zoom, new Color(1f, 0.93f, 0.65f, 0.75f * (1f - f)));
            for (int i = 0; i < 3; i++)
            {
                int dmg = 8 + WorldMapMath.Hash(t.toGx + i, t.toGy, 40);
                var go = new GameObject("Damage_" + t.tokenId + "_" + i, typeof(RectTransform), typeof(Text)); go.transform.SetParent(_markerLayer, false);
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(120f, 40f);
                r.anchoredPosition = new Vector2(sp.x + (i - 1) * 46f * Camera.Zoom, -sp.y + (30f + 70f * f + i * 14f) * Camera.Zoom);
                Text tx = go.GetComponent<Text>(); tx.font = MyriadOfDragons.UI.BodyFont.Regular(); tx.text = "-" + dmg; tx.fontSize = 28; tx.fontStyle = FontStyle.Bold; tx.alignment = TextAnchor.MiddleCenter; tx.raycastTarget = false;
                tx.color = new Color(1f, 0.45f + 0.1f * i, 0.3f, 1f - f);
                var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f * (1f - f)); sh.effectDistance = new Vector2(2f, -2f);
            }
        }

        /// <summary>CR-688: the march route as a dotted line from origin to destination (plane coordinates a, b): bright ahead of the unit, fading out behind it (u = how far it has gone). The existing disc sprite as a dot;
        /// no new art. Spacing 26 px (wider on the Low tier and at the far zoom); at most 60 dots. Drawn under the token, static (no motion), so Reduced Motion needs nothing.</summary>
        private void DrawRoute(Vector2 a, Vector2 b, float u, bool mine)
        {
            Vector2 sa = Camera.ToScreen(a.x, a.y), sb = Camera.ToScreen(b.x, b.y);
            float len = Vector2.Distance(sa, sb); if (len < 30f) return;
            bool thin = LowDetail || MyriadOfDragons.UI.DeviceTiers.Current == MyriadOfDragons.UI.DeviceTier.Low;
            float step = (thin ? 52f : 26f) * Mathf.Max(0.6f, Camera.Zoom);
            int n = Mathf.Min(60, Mathf.FloorToInt(len / step));
            for (int i = 1; i < n; i++)
            {
                float f = i / (float)n;
                float alpha = WorldMapMarchVisuals.VisibleRouteAlpha(MapUnitCurves.RouteDotAlpha(f, u));      // CR-1042: the whole route stays visible, origin to destination
                if (alpha < 0.03f) continue;
                Color rc = WorldMapMarchVisuals.RouteColor(mine); rc.a = alpha;
                Dot(Vector2.Lerp(sa, sb, f), Mathf.Max(4f, 5f * Camera.Zoom), rc);
            }
        }

        private void Dash(Vector2 from, Vector2 to, float thick, Color col)
        {
            Vector2 d = to - from; if (d.sqrMagnitude < 0.01f) return;
            var go = new GameObject("Dash", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0f, 0.5f); r.sizeDelta = new Vector2(d.magnitude, thick);
            r.anchoredPosition = new Vector2(from.x, -from.y); r.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Image im = go.GetComponent<Image>(); im.color = col; im.raycastTarget = false;
        }

        private void Dot(Vector2 s, float size, Color col)
        {
            var go = new GameObject("Dot", typeof(RectTransform), typeof(Image)); go.transform.SetParent(_markerLayer, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(size, size); r.anchoredPosition = new Vector2(s.x, -s.y);
            Image im = go.GetComponent<Image>(); im.sprite = DiscSprite(); im.color = col; im.raycastTarget = false;
        }

        private static Sprite _ring, _disc;
        private static Sprite MakeSoft(int w, int h, bool soft)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = soft ? Mathf.Clamp01((1f - d) * 2.2f) : (d < 0.92f ? 1f : Mathf.Clamp01((1f - d) * 12f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(); return UnityEngine.Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
        private static Sprite RingSprite() { return _ring != null ? _ring : _ring = MakeSoft(96, 40, true); }
        private static Sprite DiscSprite() { return _disc != null ? _disc : _disc = MakeSoft(64, 64, false); }

        // ---- input (live view): plain testable methods; the handlers below only call them
        /// <summary>CR-688: FOLLOW keeps the camera on the player's first march. Off by default; never switched on by the map itself; a drag switches it off.</summary>
        public bool Follow;
        public System.Action OnFollowChanged;

        private void FollowTick()
        {
            if (!Follow || _tokenViews.Count == 0) return;
            TokenView v = _tokenViews[0]; if (v.rt == null) return;
            float u = Mathf.Clamp01(v.smooth); float px = Mathf.Lerp(v.a.x, v.b.x, u), py = Mathf.Lerp(v.a.y, v.b.y, u);
            float k = MyriadOfDragons.UI.MotionKit.Allowed ? 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime) : 1f;
            float nx = Mathf.Lerp(Camera.CentreX, px, k), ny = Mathf.Lerp(Camera.CentreY, py, k);
            if (Mathf.Abs(nx - Camera.CentreX) + Mathf.Abs(ny - Camera.CentreY) < 0.05f) return;
            Camera.CentreX = nx; Camera.CentreY = ny; Redraw();      // the same redraw a drag makes
        }

        /// <summary>Drags the map by a screen delta (pixels); the delta becomes the inertia velocity.</summary>
        public void PanBy(float dx, float dy)
        {
            if (Follow) { Follow = false; OnFollowChanged?.Invoke(); }      // CR-688: dragging the map takes the camera back
            Camera.CentreX -= dx / Camera.Zoom; Camera.CentreY += dy / Camera.Zoom;
            _velocity = new Vector2(dx, dy);
        }
        /// <summary>Scroll zoom: multiplies the zoom by a factor (clamped by the camera).</summary>
        public void ZoomBy(float factor) { Camera.SetZoom(Camera.Zoom * factor); }
        /// <summary>Inertia: moves the map by the remaining velocity and damps it; false when it has come to rest.</summary>
        public bool Settle(float dt)
        {
            if (MyriadOfDragons.UI.MotionPolicy.ReduceMotion || _velocity.sqrMagnitude < 0.25f) { _velocity = Vector2.zero; return false; }      // Reduced Motion: a drag moves the map and stops, no inertia
            float k = Mathf.Max(0f, dt) * 60f;
            Camera.CentreX -= _velocity.x * k / Camera.Zoom; Camera.CentreY += _velocity.y * k / Camera.Zoom;
            _velocity *= Mathf.Pow(0.92f, k);
            return true;
        }
        public Vector2 Velocity => _velocity;
        /// <summary>Level of detail: markers lose their ring and badge, and the route dots thin out, below this zoom.</summary>
        public bool LowDetail => Camera.Zoom < 0.75f;
        public void OnDrag(PointerEventData e) { PanBy(e.delta.x, e.delta.y); Redraw(); }
        private void Update()
        {
            if (Settle(Time.unscaledDeltaTime)) Redraw();
            ApplyMotion(MyriadOfDragons.UI.MotionKit.CurrentTime);
            TickTokens(); TickTokenInfo(); TickFigures(); FollowTick(); TickFx(_puffs, false); TickFx(_pings, true); foreach (var ud in _unitDust.Values) ud.Fade();      // CC13 item 10 + CR-680 dust
        }
        public void OnScroll(PointerEventData e) { ZoomBy(e.scrollDelta.y > 0f ? 1.1f : 1f / 1.1f); Redraw(); }
        public void OnPointerClick(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out Vector2 local)) return;
            if (TryTapToken(local)) return;      // CR-1042: a tap on a marching token shows its destination and the time left
            CloseTokenInfo();
            Vector2 p = Camera.ToPlane(new Vector2(local.x, -local.y));
            Ping(local);      // CC13 item 10: click feedback ring
            var cell = WorldMapMath.FromPlane(p.x, p.y);
            SelectedGx = cell.gx; SelectedGy = cell.gy; OnCellTapped?.Invoke(cell.gx, cell.gy);
        }
    }
}
