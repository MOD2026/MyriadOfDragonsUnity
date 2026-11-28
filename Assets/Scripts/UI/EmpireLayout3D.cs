using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-1639 (P1639 step 0): the grey-box layout of the cliff-city Empire (data). World metres: x east, z north, y up. Traced BY EYE from UX109; every terrace and landmark keeps its UX109 pixel (<c>scenePx</c>) so it can be re-projected.</summary>
    [Serializable] public sealed class Layout3DCamera { public float pitch = 40f, yaw = 0f, fov = 38f, distance = 62f, focusX, focusY = 2f, focusZ; }      // CR-1656: fitted to UX109 (a near front-facing oblique), not the Home diorama
    [Serializable] public sealed class Layout3DTerrace { public string id; public float x, z, w, d, y, bevel = 0.5f, bottom = -6f; public int[] scenePx; public Layout3DPoint[] polygon, scenePolygon; }      // CR-1683: polygon = the UX109 trace-v2 outline in world metres (x, z), scenePolygon = the same outline in UX109 pixels (x, y); x, z, w, d = its bounding box
    [Serializable] public sealed class Layout3DLandmark { public string kind, terrace, prefab; public float x, z, yaw, scale = 1f, w = 8f, d = 6f, h = 5f, sink = 0.03f, fit; public float[] norm; public int[] scenePx; }      // CR-1656: w, d, h = norm (the real prefab's measured normalised size) x fit (the scale it is placed at)
    [Serializable] public sealed class Layout3DPoint { public float x, y, z; }
    [Serializable] public sealed class Layout3DRoad { public string id; public float width = 2.5f; public Layout3DPoint[] points; }
    [Serializable] public sealed class Layout3DBridge { public string id, from, to; public Layout3DPoint a, b; public float width = 3.2f, thickness = 0.8f; public int[] scenePx; }
    [Serializable] public sealed class Layout3DStairs { public string id, from, to; public Layout3DPoint a, b; public float width = 3f; public int steps = 8; public int[] scenePx; }
    [Serializable] public sealed class Layout3DFall { public string id, terrace; public float x, z, bx, bz, topY, bottomY, width = 3f, depth = 0.9f; public int[] scenePx; }
    [Serializable] public sealed class Layout3DFile { public Layout3DCamera camera = new Layout3DCamera(); public Layout3DTerrace[] terraces; public Layout3DLandmark[] landmarks; public Layout3DRoad[] roads; public Layout3DBridge[] bridges; public Layout3DStairs[] stairs; public Layout3DFall[] falls; }

    /// <summary>The loader, the flags and the plain math of the layout (testable without a scene). Everything is behind a flag: the current Home is untouched unless the grey-box or the overlay is switched on.</summary>
    public static class EmpireLayout3D
    {
        public const string Resource = "Config/empire_layout3d";
        public const string OverlayResource = "DebugLayout/UX109_EmpireScene_Preview_1920x1080";
        public const string GreyBoxPref = "mod.empire.greybox", OverlayPref = "mod.empire.overlay", CaptureArg = "-empire-greybox-capture";

        public static Layout3DFile Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<Layout3DFile>(json); } catch (Exception) { return null; }
        }

        public static Layout3DFile Load()
        {
            TextAsset ta = Resources.Load<TextAsset>(Resource);
            return Parse(ta != null ? ta.text : null);
        }

        private static bool HasArg(string arg) { foreach (string a in Environment.GetCommandLineArgs()) if (string.Equals(a, arg, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        public static bool GreyBoxOn => PlayerPrefs.GetInt(GreyBoxPref, 0) == 1 || HasArg("-empire-greybox") || HasArg(CaptureArg);
        public static bool OverlayOn => PlayerPrefs.GetInt(OverlayPref, 0) == 1 || HasArg("-empire-overlay");

        /// <summary>The camera pose of the layout: the Home's diorama camera (the focus, then back along the view direction by the distance).</summary>
        public static void CameraPose(Layout3DCamera c, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(c.pitch, c.yaw, 0f);
            position = new Vector3(c.focusX, c.focusY, c.focusZ) - rotation * Vector3.forward * c.distance;
        }

        public static Layout3DTerrace TerraceOf(Layout3DFile f, string id)
        {
            if (f == null || f.terraces == null) return null;
            foreach (Layout3DTerrace t in f.terraces) if (t != null && t.id == id) return t;
            return null;
        }

        /// <summary>Where a landmark's base stands: its x / z on its deck, sunk by <c>sink</c> of its height into the deck (the fused plinth of the baked models then sits in the flat deck).</summary>
        public static Vector3 LandmarkBase(Layout3DFile f, Layout3DLandmark l)
        {
            Layout3DTerrace t = TerraceOf(f, l.terrace);
            float y = (t != null ? t.y : 0f) - l.sink * l.h * l.scale;
            return new Vector3(l.x, y, l.z);
        }

        /// <summary>The UX109 pixel (top-left origin, 1920 x 1080) a world point projects to through the layout camera; used to check a landmark against its scenePx.</summary>
        public static Vector2 ProjectToPixel(Layout3DCamera c, Vector3 world)
        {
            CameraPose(c, out Vector3 pos, out Quaternion rot);
            Vector3 local = Quaternion.Inverse(rot) * (world - pos);
            if (local.z <= 0.0001f) return new Vector2(float.NaN, float.NaN);
            float th = Mathf.Tan(c.fov * 0.5f * Mathf.Deg2Rad), aspect = 1920f / 1080f;
            float nx = local.x / (local.z * th * aspect), ny = local.y / (local.z * th);
            return new Vector2((nx * 0.5f + 0.5f) * 1920f, (1f - (ny * 0.5f + 0.5f)) * 1080f);
        }
    }

    /// <summary>The overlay: UX109 at 50 percent over whatever the camera draws (a screen-space canvas above everything). Toggled by the flag or by <see cref="Show"/>.</summary>
    public static class EmpireLayoutOverlay
    {
        public const string CanvasName = "EmpireLayoutOverlay";
        public static GameObject Show(bool on, float alpha = 0.5f)
        {
            GameObject old = GameObject.Find(CanvasName);
            if (!on) { if (old != null) UnityEngine.Object.Destroy(old); return null; }
            if (old != null) return old;
            Texture2D tex = Resources.Load<Texture2D>(EmpireLayout3D.OverlayResource);
            if (tex == null) { Debug.LogWarning("[EmpireLayout] overlay picture missing: " + EmpireLayout3D.OverlayResource); return null; }
            var root = new GameObject(CanvasName, typeof(Canvas), typeof(CanvasScaler));
            Canvas cv = root.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 5000;
            var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var go = new GameObject("UX109", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(root.transform, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            RawImage ri = go.GetComponent<RawImage>(); ri.texture = tex; ri.color = new Color(1f, 1f, 1f, alpha); ri.raycastTarget = false;
            return root;
        }
    }

    /// <summary>The overlay flag on the real Home: with <c>PlayerPrefs mod.empire.overlay = 1</c> (or <c>-empire-overlay</c>) the UX109 picture shows at 50 percent over every frame while the 3D Home (the pilot scene) is open; nothing else changes.</summary>
    public sealed class EmpireLayoutOverlayDriver : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Application.isPlaying || !EmpireLayout3D.OverlayOn) return;
            var go = new GameObject("EmpireLayoutOverlayDriver"); DontDestroyOnLoad(go); go.AddComponent<EmpireLayoutOverlayDriver>();
        }

        private float _next;
        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            bool pilotOpen = EmpireWorldPilot.Instance != null;
            bool shown = GameObject.Find(EmpireLayoutOverlay.CanvasName) != null;
            if (pilotOpen && !shown) EmpireLayoutOverlay.Show(true, 0.5f);
            else if (!pilotOpen && shown) EmpireLayoutOverlay.Show(false);
        }
    }

    /// <summary>The grey-box: flat grey terrace decks with a bevel, grey landmark placeholders, road strips. Built from the layout data; flat-shaded standard material; no colliders, no scripts.</summary>
    public static class EmpireGreyBox
    {
        public const string RootName = "EmpireGreyBox";

        public static GameObject Build(Layout3DFile f, Transform parent = null, bool landmarkBoxes = true)      // CR-1789: pass 4 builds the real buildings instead of the grey boxes (landmarkBoxes: false); the default keeps the pass-3 behaviour
        {
            if (f == null) return null;
            var root = new GameObject(RootName); if (parent != null) root.transform.SetParent(parent, false);
            Shader sh = Shader.Find("Standard") ?? Shader.Find("Diffuse") ?? Shader.Find("Sprites/Default");
            if (f.terraces != null)
                foreach (Layout3DTerrace t in f.terraces)      // CR-1683: each terrace is its UX109 outline at its own height with a vertical cliff face down to its bottom; higher = lighter
                {
                    bool poly = t.polygon != null && t.polygon.Length >= 3;
                    Mesh m = poly ? Prism(t.polygon, t.y, t.bottom) : BevelBox(t.w, t.d, t.y, t.bottom, t.bevel);
                    float g = Mathf.Lerp(0.40f, 0.62f, Mathf.Clamp01(t.y / 12f));
                    Part(root.transform, "Deck_" + t.id, m, sh, new Color(g, g + 0.02f, g + 0.06f), poly ? Vector3.zero : new Vector3(t.x, 0f, t.z), 0f);
                }
            if (f.landmarks != null && landmarkBoxes)
            {
                int i = 0;
                foreach (Layout3DLandmark l in f.landmarks)
                {
                    Vector3 b = EmpireLayout3D.LandmarkBase(f, l);
                    float hue = (i++ % 11) / 11f;
                    Part(root.transform, "Landmark_" + l.kind, Box(l.w * l.scale, l.d * l.scale, l.h * l.scale), sh, Color.HSVToRGB(hue, 0.35f, 0.82f), b, l.yaw);
                }
            }
            Color water = new Color(0.35f, 0.62f, 0.9f), stone = new Color(0.62f, 0.58f, 0.52f);
            if (f.bridges != null)
                foreach (Layout3DBridge br in f.bridges)
                    if (br.a != null && br.b != null) Part(root.transform, "Bridge_" + br.id, Beam(V(br.a), V(br.b), br.width, br.thickness), sh, stone, Vector3.zero, 0f);
            if (f.stairs != null)
                foreach (Layout3DStairs st in f.stairs)
                    if (st.a != null && st.b != null) Part(root.transform, "Stairs_" + st.id, Steps(V(st.a), V(st.b), st.width, Mathf.Max(2, st.steps)), sh, new Color(0.7f, 0.66f, 0.58f), Vector3.zero, 0f);
            if (f.falls != null)
                foreach (Layout3DFall fl in f.falls)      // a tall slab from the lip down to its base (the water below)
                    Part(root.transform, "Fall_" + fl.id, Box(fl.width, fl.depth, Mathf.Max(0.5f, fl.topY - fl.bottomY)), sh, water, new Vector3((fl.x + fl.bx) * 0.5f, fl.bottomY, (fl.z + fl.bz) * 0.5f), 0f);      // CR-1713: lip x, z and base x, z differ by a little (perspective)
            if (f.roads != null) foreach (Layout3DRoad r in f.roads) { Mesh m = RoadStrip(r); if (m != null) Part(root.transform, "Road_" + r.id, m, sh, new Color(0.74f, 0.70f, 0.60f), Vector3.zero, 0f); }
            return root;
        }

        private static void Part(Transform parent, string name, Mesh mesh, Shader sh, Color c, Vector3 pos, float yaw)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = new Material(sh) { color = c };
        }

        // ---- plain mesh makers (flat shaded: every face has its own vertices)
        private static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        private static Mesh Finish(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name }; if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>A flat deck: the top plate (inset by the bevel), the chamfer ring down by the bevel, then the straight side to the bottom. Centred on x = z = 0.</summary>
        public static Mesh BevelBox(float w, float d, float top, float bottom, float bevel)
        {
            float hw = w * 0.5f, hd = d * 0.5f, b = Mathf.Min(bevel, Mathf.Min(hw, hd) * 0.5f);
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 T0 = new Vector3(-(hw - b), top, -(hd - b)), T1 = new Vector3(hw - b, top, -(hd - b)), T2 = new Vector3(hw - b, top, hd - b), T3 = new Vector3(-(hw - b), top, hd - b);
            float ym = top - b;
            Vector3 M0 = new Vector3(-hw, ym, -hd), M1 = new Vector3(hw, ym, -hd), M2 = new Vector3(hw, ym, hd), M3 = new Vector3(-hw, ym, hd);
            Vector3 B0 = new Vector3(-hw, bottom, -hd), B1 = new Vector3(hw, bottom, -hd), B2 = new Vector3(hw, bottom, hd), B3 = new Vector3(-hw, bottom, hd);
            Quad(v, t, T0, T3, T2, T1);      // top, facing up
            Quad(v, t, T0, T1, M1, M0); Quad(v, t, T1, T2, M2, M1); Quad(v, t, T2, T3, M3, M2); Quad(v, t, T3, T0, M0, M3);      // chamfer
            Quad(v, t, M0, M1, B1, B0); Quad(v, t, M1, M2, B2, B1); Quad(v, t, M2, M3, B3, B2); Quad(v, t, M3, M0, B0, B3);      // sides
            return Finish("GreyDeck", v, t);
        }

        /// <summary>A box from y = 0 up to h, centred on x = z = 0.</summary>
        public static Mesh Box(float w, float d, float h)
        {
            float hw = w * 0.5f, hd = d * 0.5f; var v = new List<Vector3>(); var t = new List<int>();
            Vector3 a0 = new Vector3(-hw, 0f, -hd), a1 = new Vector3(hw, 0f, -hd), a2 = new Vector3(hw, 0f, hd), a3 = new Vector3(-hw, 0f, hd);
            Vector3 b0 = new Vector3(-hw, h, -hd), b1 = new Vector3(hw, h, -hd), b2 = new Vector3(hw, h, hd), b3 = new Vector3(-hw, h, hd);
            Quad(v, t, b0, b3, b2, b1); Quad(v, t, a0, a1, b1, b0); Quad(v, t, a1, a2, b2, b1); Quad(v, t, a2, a3, b3, b2); Quad(v, t, a3, a0, b0, b3);
            return Finish("GreyLandmark", v, t);
        }

        private static Vector3 V(Layout3DPoint p) => new Vector3(p.x, p.y, p.z);

        /// <summary>Both windings, so a face shows from either side (the grey-box does not depend on the winding of a face).</summary>
        private static void QuadBoth(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Quad(v, t, a, b, c, d); Quad(v, t, d, c, b, a); }

        /// <summary>A flat top at <paramref name="top"/> over the polygon outline (x, z) with vertical sides down to <paramref name="bottom"/>. The top is a fan from the centroid (the outlines are convex or nearly).</summary>
        public static Mesh Prism(Layout3DPoint[] poly, float top, float bottom)
        {
            var v = new List<Vector3>(); var t = new List<int>(); int n = poly.Length;
            Vector2 c = Vector2.zero; foreach (Layout3DPoint p in poly) c += new Vector2(p.x, p.z); c /= n;
            Vector3 centre = new Vector3(c.x, top, c.y);
            for (int i = 0; i < n; i++)
            {
                Layout3DPoint p0 = poly[i], p1 = poly[(i + 1) % n];
                Vector3 a = new Vector3(p0.x, top, p0.z), b = new Vector3(p1.x, top, p1.z);
                QuadBoth(v, t, a, b, new Vector3(p1.x, bottom, p1.z), new Vector3(p0.x, bottom, p0.z));
                // CR-1690: the fan triangle once per winding, each with its OWN three vertices. Sharing the vertices made RecalculateNormals add an up normal and a down normal into zero: the black tops
                int k = v.Count; v.Add(centre); v.Add(a); v.Add(b); t.Add(k); t.Add(k + 1); t.Add(k + 2);
                k = v.Count; v.Add(centre); v.Add(b); v.Add(a); t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            return Finish("GreyTerrace", v, t);
        }

        /// <summary>An oriented slab from a to b (their own heights are the top), of the given width and thickness below the top.</summary>
        public static Mesh Beam(Vector3 a, Vector3 b, float width, float thickness)
        {
            var v = new List<Vector3>(); var t = new List<int>(); AddBeam(v, t, a, b, width, a.y, b.y, a.y - thickness, b.y - thickness); return Finish("GreyBridge", v, t);
        }

        private static void AddBeam(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float width, float topA, float topB, float botA, float botB)
        {
            Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z); if (d.sqrMagnitude < 1e-6f) d = Vector3.forward; d.Normalize();
            Vector3 s = new Vector3(-d.z, 0f, d.x) * (width * 0.5f);
            Vector3 aT0 = new Vector3(a.x, topA, a.z) - s, aT1 = new Vector3(a.x, topA, a.z) + s, bT0 = new Vector3(b.x, topB, b.z) - s, bT1 = new Vector3(b.x, topB, b.z) + s;
            Vector3 aB0 = new Vector3(a.x, botA, a.z) - s, aB1 = new Vector3(a.x, botA, a.z) + s, bB0 = new Vector3(b.x, botB, b.z) - s, bB1 = new Vector3(b.x, botB, b.z) + s;
            QuadBoth(v, t, aT0, aT1, bT1, bT0); QuadBoth(v, t, aB0, bB0, bB1, aB1);
            QuadBoth(v, t, aT0, bT0, bB0, aB0); QuadBoth(v, t, aT1, aB1, bB1, bT1);
            QuadBoth(v, t, aT0, aB0, aB1, aT1); QuadBoth(v, t, bT0, bT1, bB1, bB0);
        }

        /// <summary>A flight of steps from a (the upper end) to b (the lower end): each step a block whose top falls by an equal share and whose foot is just under the lower end.</summary>
        public static Mesh Steps(Vector3 a, Vector3 b, float width, int steps)
        {
            var v = new List<Vector3>(); var t = new List<int>(); float low = Mathf.Min(a.y, b.y) - 0.3f;
            for (int i = 0; i < steps; i++)
            {
                float y = Mathf.Lerp(a.y, b.y, (i + 1f) / steps);
                AddBeam(v, t, Vector3.Lerp(a, b, i / (float)steps), Vector3.Lerp(a, b, (i + 1f) / steps), width, y, y, low, low);
            }
            return Finish("GreySteps", v, t);
        }

        /// <summary>A flat strip of the road's width along its points (world positions, y as given plus a small lift).</summary>
        public static Mesh RoadStrip(Layout3DRoad r)
        {
            if (r == null || r.points == null || r.points.Length < 2) return null;
            var v = new List<Vector3>(); var t = new List<int>(); float hw = r.width * 0.5f;
            for (int i = 0; i + 1 < r.points.Length; i++)
            {
                Vector3 a = new Vector3(r.points[i].x, r.points[i].y + 0.02f, r.points[i].z), b = new Vector3(r.points[i + 1].x, r.points[i + 1].y + 0.02f, r.points[i + 1].z);
                Vector3 dir = b - a; dir.y = 0f; if (dir.sqrMagnitude < 0.0001f) continue; dir.Normalize();
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * hw;
                Quad(v, t, a - side, b - side, b + side, a + side);
            }
            return v.Count == 0 ? null : Finish("GreyRoad", v, t);
        }
    }

    /// <summary>
    /// The one-scene frame capture: <c>MyriadOfDragons.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -empire-greybox-capture</c>. It opens the pilot scene (its real camera and sun), hides the pilot's own scenery, builds the grey-box, puts the camera
    /// on the layout pose, writes <c>empire_greybox_clean.png</c>, shows the UX109 overlay at 50 percent, writes <c>empire_greybox_overlay.png</c> (both to the persistent data path, which is logged), then quits.
    /// </summary>
    public sealed class EmpireGreyBoxCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Application.isPlaying) return;
            bool arg = false; foreach (string a in Environment.GetCommandLineArgs()) if (string.Equals(a, EmpireLayout3D.CaptureArg, StringComparison.OrdinalIgnoreCase)) arg = true;
            if (!arg) return;
            var go = new GameObject("EmpireGreyBoxCapture"); DontDestroyOnLoad(go); go.AddComponent<EmpireGreyBoxCapture>();
        }

        private IEnumerator Start()
        {
            for (int i = 0; i < 5; i++) yield return null;
            Layout3DFile layout = EmpireLayout3D.Load();
            if (layout == null) { Debug.LogError("[EmpireLayout] Config/empire_layout3d.json missing or unreadable"); Application.Quit(1); yield break; }
            EmpireWorldPilot pilot = EmpireWorldPilot.Open();
            if (pilot == null) { Debug.LogError("[EmpireLayout] the pilot scene did not open"); Application.Quit(2); yield break; }
            pilot.enabled = false;      // its Update would move the camera back
            foreach (Transform child in pilot.transform)
            {
                bool keep = child.GetComponentInChildren<Camera>(true) != null || child.GetComponentInChildren<Light>(true) != null;
                if (!keep) child.gameObject.SetActive(false);
            }
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.name != EmpireLayoutOverlay.CanvasName) c.gameObject.SetActive(false);
            GameObject box = EmpireGreyBox.Build(layout, pilot.transform);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "GreyGround"; DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(pilot.transform, false); ground.transform.position = new Vector3(0f, -6.2f, 0f); ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default")) { color = new Color(0.16f, 0.2f, 0.26f) };
            Camera cam = pilot.Cam != null ? pilot.Cam : Camera.main;
            EmpireLayout3D.CameraPose(layout.camera, out Vector3 pos, out Quaternion rot);
            cam.fieldOfView = layout.camera.fov; cam.transform.position = pos; cam.transform.rotation = rot; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.15f, 0.2f);
            RenderSettings.fog = false;
            for (int i = 0; i < 6; i++) yield return null;
            yield return Capture("empire_greybox_clean.png");
            EmpireLayoutOverlay.Show(true, 0.5f);
            for (int i = 0; i < 3; i++) yield return null;
            yield return Capture("empire_greybox_overlay.png");
            Debug.Log("[EmpireLayout] capture done: " + Application.persistentDataPath + " (landmarks=" + (layout.landmarks != null ? layout.landmarks.Length : 0) + ", box=" + (box != null) + ")");
            Application.Quit(0);
        }

        private IEnumerator Capture(string file)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            string path = System.IO.Path.Combine(Application.persistentDataPath, file);
            try { System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Debug.Log("[EmpireLayout] wrote " + path + " " + tex.width + "x" + tex.height); }
            catch (Exception e) { Debug.LogError("[EmpireLayout] could not write " + path + ": " + e.Message); }
            Destroy(tex);
        }
    }
}
