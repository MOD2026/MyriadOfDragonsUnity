using System;
using System.Collections;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>One building's seat on its terrace: where, how it is turned, how big, which baked prefab and how far it had to move to stand inside its deck.</summary>
    public readonly struct EmpireBuildingSeat
    {
        public readonly string Kind, Prefab, Terrace; public readonly Vector3 Position; public readonly float YawDegrees, Scale, MovedMetres;
        public EmpireBuildingSeat(string kind, string prefab, string terrace, Vector3 position, float yaw, float scale, float moved) { Kind = kind; Prefab = prefab; Terrace = terrace; Position = position; YawDegrees = yaw; Scale = scale; MovedMetres = moved; }
    }

    /// <summary>
    /// CR-1789 (pass 4): the PURE placement logic that seats the 11 real baked building models on the Empire layout (Config/empire_layout3d.json) instead of the grey boxes. A model's mesh is normalised (its measured w, h, d are the layout's <c>norm</c>), so the uniform scale is the layout's <c>fit</c> (times
    /// <c>scale</c>) and its footprint then matches the UX109 size; the pivot is the base centre, so the position is the landmark base: the deck height minus the 3 percent sink (the fused plinth sinks into the flat deck). A landmark whose UX109 pixel falls just outside its deck outline is moved inward until
    /// its centre stands INSIDE the deck polygon (reported in <see cref="EmpireBuildingSeat.MovedMetres"/>). The LOD follows the device tier (High: the full mesh, Mid: LOD1 about 8,000 triangles, Lite: LOD2 about 3,000; Low keeps the sprite Home: no 3D). Plain data in, plain data out: no scene, no flag read.
    /// </summary>
    public static class EmpireBuildingSeating
    {
        public const string PrefabFolder = "Baked3D/", MeshFolder = "Baked3D/Meshes/";
        public const float InwardMargin = 0.75f;

        /// <summary>The LOD level of a tier: 0 full mesh, 1, 2; -1 = no 3D building (the Low tier keeps the sprite Home).</summary>
        public static int LodFor(DeviceTier tier) => tier == DeviceTier.High ? 0 : tier == DeviceTier.Mid ? 1 : tier == DeviceTier.Lite ? 2 : -1;

        /// <summary>The Resources path of a LOD mesh asset written by the LOD bake (MoD / Bake building LODs), or null for the full mesh (which is the prefab's own) and for no 3D.</summary>
        public static string MeshAssetPath(string prefab, int lod) => lod >= 1 && !string.IsNullOrEmpty(prefab) ? MeshFolder + prefab + "_lod" + lod : null;

        public static bool PointInPolygon(float x, float z, Layout3DPoint[] poly)
        {
            if (poly == null || poly.Length < 3) return false;
            bool inside = false;
            for (int i = 0, n = poly.Length; i < n; i++)
            {
                Layout3DPoint a = poly[i], b = poly[(i + 1) % n];
                if ((a.z > z) != (b.z > z) && x < (b.x - a.x) * (z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            return inside;
        }

        public static Vector2 Centroid(Layout3DPoint[] poly)
        {
            Vector2 c = Vector2.zero; foreach (Layout3DPoint p in poly) c += new Vector2(p.x, p.z); return c / Mathf.Max(1, poly.Length);
        }

        /// <summary>The seat of one landmark on its terrace.</summary>
        public static EmpireBuildingSeat Seat(Layout3DFile f, Layout3DLandmark l)
        {
            Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
            Vector3 b = EmpireLayout3D.LandmarkBase(f, l);
            float x = b.x, z = b.z, moved = 0f;
            if (t != null && t.polygon != null && t.polygon.Length >= 3 && !PointInPolygon(x, z, t.polygon))
            {
                Vector2 c = Centroid(t.polygon), p = new Vector2(x, z);
                float lo = 0f, hi = 1f;      // the smallest share of the way to the centroid at which the point is inside the outline (bisection; the centroid itself is inside a convex or near-convex deck)
                for (int i = 0; i < 24; i++) { float mid = (lo + hi) * 0.5f; Vector2 q = Vector2.Lerp(p, c, mid); if (PointInPolygon(q.x, q.y, t.polygon)) hi = mid; else lo = mid; }
                float len = Vector2.Distance(p, c);
                float share = len > 1e-4f ? Mathf.Min(1f, hi + InwardMargin / len) : 0f;
                Vector2 inside = Vector2.Lerp(p, c, share);
                moved = Vector2.Distance(p, inside); x = inside.x; z = inside.y;
            }
            return new EmpireBuildingSeat(l.kind, l.prefab, l.terrace, new Vector3(x, b.y, z), l.yaw, Mathf.Max(0.01f, l.fit * (l.scale > 0f ? l.scale : 1f)), moved);
        }
    }

    /// <summary>
    /// CR-1789: builds the real building models of the Empire layout under a parent: each landmark's baked prefab (Resources/Baked3D/&lt;prefab&gt;) instantiated at its <see cref="EmpireBuildingSeating.Seat"/>, with the LOD mesh of the device tier swapped in when the LOD bake has written it (otherwise the prefab's own mesh stays,
    /// which is the full LOD0). A landmark whose prefab cannot be loaded falls back to its grey box, so a frame is never missing a building. Roads, bridges, stairs and waterfalls are the grey-box placeholders (<see cref="EmpireGreyBox.Build"/> with <c>landmarkBoxes: false</c>).
    /// </summary>
    public static class EmpireLayoutBuildings
    {
        public const string RootName = "EmpireBuildings";

        public static GameObject Build(Layout3DFile f, Transform parent, DeviceTier tier, Func<string, GameObject> loadPrefab = null, Func<string, Mesh> loadMesh = null)
        {
            int lod = EmpireBuildingSeating.LodFor(tier);
            if (f == null || f.landmarks == null || lod < 0) return null;
            loadPrefab ??= path => Resources.Load<GameObject>(path);
            loadMesh ??= path => Resources.Load<Mesh>(path);
            var root = new GameObject(RootName); if (parent != null) root.transform.SetParent(parent, false);
            foreach (Layout3DLandmark l in f.landmarks)
            {
                EmpireBuildingSeat seat = EmpireBuildingSeating.Seat(f, l);
                GameObject prefab = string.IsNullOrEmpty(l.prefab) ? null : loadPrefab(EmpireBuildingSeating.PrefabFolder + l.prefab);
                GameObject go;
                if (prefab != null)
                {
                    go = UnityEngine.Object.Instantiate(prefab, root.transform, false); go.name = "Building_" + l.kind;
                    string meshPath = EmpireBuildingSeating.MeshAssetPath(l.prefab, lod);
                    Mesh lodMesh = meshPath != null ? loadMesh(meshPath) : null;
                    if (lodMesh != null) foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true)) mf.sharedMesh = lodMesh;
                    foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                }
                else
                {   // no baked prefab: the grey box stands in
                    go = new GameObject("Building_" + l.kind + "_box");
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = EmpireGreyBox.Box(l.w * l.scale, l.d * l.scale, l.h * l.scale);
                    go.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default")) { color = new Color(0.7f, 0.7f, 0.74f) };
                }
                Transform tr = go.transform;
                tr.localPosition = seat.Position; tr.localRotation = Quaternion.Euler(0f, seat.YawDegrees, 0f);
                tr.localScale = prefab != null ? Vector3.one * seat.Scale : Vector3.one;      // the grey box is already built at its real size
            }
            return root;
        }
    }

    /// <summary>
    /// CR-1789: the pass-4 frame capture: <c>MyriadOfDragons.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -empire-pass4-capture</c>. Like the grey-box capture but with the real building models on the grey decks (LOD by the device tier): writes <c>empire_pass4_clean.png</c>, then the UX109 overlay at 50 percent,
    /// <c>empire_pass4_overlay.png</c> (both to the persistent data path, which is logged), and quits. Debug only: nothing happens without the argument.
    /// </summary>
    public sealed class EmpirePass4Capture : MonoBehaviour
    {
        public const string CaptureArg = "-empire-pass4-capture";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Application.isPlaying) return;
            bool arg = false; foreach (string a in Environment.GetCommandLineArgs()) if (string.Equals(a, CaptureArg, StringComparison.OrdinalIgnoreCase)) arg = true;
            if (!arg) return;
            var go = new GameObject("EmpirePass4Capture"); DontDestroyOnLoad(go); go.AddComponent<EmpirePass4Capture>();
        }

        private IEnumerator Start()
        {
            for (int i = 0; i < 5; i++) yield return null;
            Layout3DFile layout = EmpireLayout3D.Load();
            if (layout == null) { Debug.LogError("[EmpirePass4] Config/empire_layout3d.json missing or unreadable"); Application.Quit(1); yield break; }
            EmpireWorldPilot pilot = EmpireWorldPilot.Open();
            if (pilot == null) { Debug.LogError("[EmpirePass4] the pilot scene did not open"); Application.Quit(2); yield break; }
            pilot.enabled = false;      // its Update would move the camera back
            foreach (Transform child in pilot.transform)
            {
                bool keep = child.GetComponentInChildren<Camera>(true) != null || child.GetComponentInChildren<Light>(true) != null;
                if (!keep) child.gameObject.SetActive(false);
            }
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.name != EmpireLayoutOverlay.CanvasName) c.gameObject.SetActive(false);
            EmpireGreyBox.Build(layout, pilot.transform, landmarkBoxes: false);      // decks, roads, bridges, stairs and waterfalls stay the grey placeholders
            DeviceTier tier = DeviceTiers.Current;
            GameObject buildings = EmpireLayoutBuildings.Build(layout, pilot.transform, tier);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "GreyGround"; DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(pilot.transform, false); ground.transform.position = new Vector3(0f, -6.2f, 0f); ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default")) { color = new Color(0.16f, 0.2f, 0.26f) };
            Camera cam = pilot.Cam != null ? pilot.Cam : Camera.main;
            EmpireLayout3D.CameraPose(layout.camera, out Vector3 pos, out Quaternion rot);
            cam.fieldOfView = layout.camera.fov; cam.transform.position = pos; cam.transform.rotation = rot; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.15f, 0.2f);
            RenderSettings.fog = false;
            for (int i = 0; i < 8; i++) yield return null;
            yield return Capture("empire_pass4_clean.png");
            EmpireLayoutOverlay.Show(true, 0.5f);
            for (int i = 0; i < 3; i++) yield return null;
            yield return Capture("empire_pass4_overlay.png");
            Debug.Log("[EmpirePass4] capture done: " + Application.persistentDataPath + " tier=" + tier + " lod=" + EmpireBuildingSeating.LodFor(tier) + " buildings=" + (buildings != null ? buildings.transform.childCount : 0));
            Application.Quit(0);
        }

        private IEnumerator Capture(string file)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            string path = System.IO.Path.Combine(Application.persistentDataPath, file);
            try { System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Debug.Log("[EmpirePass4] wrote " + path + " " + tex.width + "x" + tex.height); }
            catch (Exception e) { Debug.LogError("[EmpirePass4] could not write " + path + ": " + e.Message); }
            Destroy(tex);
        }
    }
}
