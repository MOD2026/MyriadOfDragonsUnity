using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.Empire;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-384 / CR-388: the pure camera rules of the 3D pilot. The camera is FIXED TO THE PROJECTED-TEXTURE ANGLE: the three buildings are textured from one camera (azimuth about -43 degrees, elevation 31-34 degrees),
    /// so the pilot looks at yaw -43, pitch 32, never rotates, with a mild perspective (24 degree field of view). Only drag-pan and a limited zoom are allowed; the zoom range keeps the buildings about 300-450 px tall at 1080p. No Unity objects.
    /// </summary>
    public static class PilotCameraMath
    {
        public const float PitchDegrees = 32f, YawDegrees = -43f, MinDistance = 50f, MaxDistance = 70f, DefaultDistance = 58f, PanHalfExtent = 22f, Fov = 24f;
        public const float TiltDegrees = PitchDegrees;      // the old name, kept for readers of the pilot

        /// <summary>The one camera rotation (a fixed angle: nothing ever changes it).</summary>
        public static Quaternion Rotation => Quaternion.Euler(PitchDegrees, YawDegrees, 0f);

        /// <summary>CR-486: when the Home stands on the painted ground, the camera target stays inside this world rectangle (the ground inset), so the view never travels past the terrain edge. Null = the old square.</summary>
        public static Rect? GroundClamp;
        /// <summary>K-5: an extra pan bound applied after <see cref="GroundClamp"/> (the Home sets it to the land's own scene-px rectangle, so every building is reachable and nothing beyond it). Null = none.</summary>
        public static System.Func<Vector2, Vector2> ViewClamp;
        public static Vector2 ClampTarget(Vector2 target)
        {
            Vector2 t = ClampTargetBase(target);
            return ViewClamp != null ? ViewClamp(t) : t;
        }
        private static Vector2 ClampTargetBase(Vector2 target)
        {
            if (GroundClamp.HasValue) { Rect r = GroundClamp.Value; return new Vector2(Mathf.Clamp(target.x, r.xMin, r.xMax), Mathf.Clamp(target.y, r.yMin, r.yMax)); }
            return new Vector2(Mathf.Clamp(target.x, -PanHalfExtent, PanHalfExtent), Mathf.Clamp(target.y, -PanHalfExtent, PanHalfExtent));
        }
        public static float ClampDistance(float d) => Mathf.Clamp(d, MinDistance, MaxDistance);

        /// <summary>Exponential decay of the drag velocity after release (units per second): smooth inertia.</summary>
        public static Vector2 InertiaStep(Vector2 velocity, float dt, float damping = 5f) => velocity * Mathf.Exp(-damping * Mathf.Max(0f, dt));

        /// <summary>World units on the ground per screen pixel at this camera distance (vertical field of view).</summary>
        public static float UnitsPerPixel(float distance, float screenHeight) => distance * 2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, screenHeight);

        /// <summary>Screen height in pixels of a vertical object of this world height (at 1080p), seen from this distance at the fixed pitch.</summary>
        public static float ApparentHeightPx(float worldHeight, float distance) => worldHeight * Mathf.Cos(PitchDegrees * Mathf.Deg2Rad) * 1080f / (2f * distance * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad));

        /// <summary>The ground axes of the view: screen-right and screen-up (away from the camera) on the ground plane, as unit XZ vectors.</summary>
        public static void GroundAxes(out Vector2 right, out Vector2 forward)
        {
            Vector3 r = Rotation * Vector3.right, f = Rotation * Vector3.forward;
            right = new Vector2(r.x, r.z).normalized; forward = new Vector2(f.x, f.z).normalized;
        }

        /// <summary>The camera position looking at a ground point from <paramref name="distance"/> along the fixed view direction.</summary>
        public static Vector3 CameraPosition(Vector2 target, float groundY, float distance) => new Vector3(target.x, groundY, target.y) - Rotation * Vector3.forward * distance;
    }

    /// <summary>
    /// CR-384 (owner-approved pilot): a standalone REAL-TIME 3D Empire, built from code (no scene, no prefab), opened by a debug route. It does NOT replace Home.
    /// Perspective camera tilted 50 degrees over a procedural height-noise terrain whose ground is a CPU splat blend of the existing WorldMap3DV1 ground textures; a warm directional sun with soft real-time shadows over a cool ambient;
    /// three PLACEHOLDER cubes (labelled) until AN delivers models under Resources/Pilot3D; trees and banners that sway in the vertex shader (MyriadOfDragons/PilotSway); an animated water plane (scrolling normal map);
    /// smoke from the Barracks chimney; torches with flicker lights; drag to pan, pinch or scroll to zoom, with inertia. The HUD is icons, numbers and shadowed text only: no plates, frames, discs or rings.
    /// </summary>
    public sealed partial class EmpireWorldPilot : MonoBehaviour
    {
        public const string RootName = "EmpireWorldPilot";
        public const float PatchSize = 110f, WaterLevel = -0.2f;
        public const int GridCells = 140, TreeCount = 80;
        public static EmpireWorldPilot Instance { get; private set; }

        public Camera Cam;
        /// <summary>P2537: tests and captures only: the camera aspect of the Home view (0 = the window).</summary>
        public static float AspectOverrideForTests;
        public Light Sun;
        public MeshFilter TerrainFilter;
        public readonly List<Transform> Buildings = new List<Transform>();
        public readonly List<TextMesh> Labels = new List<TextMesh>();
        public readonly List<Light> Torches = new List<Light>();
        public readonly List<Transform> Flames = new List<Transform>();
        public readonly List<Transform> Trees = new List<Transform>();
        public readonly List<Transform> Banners = new List<Transform>();
        public ParticleSystem Smoke;
        public Material SwayMaterial, WaterMaterial, BannerMaterial;
        public Canvas Hud;
        public PilotGrade Grade;
        public readonly List<Transform> Shafts = new List<Transform>();
        public Material ShaftMaterial, BareMaterial;
        private readonly List<Object> _owned = new List<Object>();      // every material, mesh and texture this scene made: destroyed with it
        private bool _oldFog; private FogMode _oldFogMode; private Color _oldFogColor; private float _oldFogDensity; private Material _oldSkybox;
        public bool UsesRealModels;
        public float TimeSeconds;
        public Vector2 Target = new Vector2(0f, 2f);
        public float Distance = PilotCameraMath.DefaultDistance;

        private Vector2 _velocity; private float _zoomGoal = PilotCameraMath.DefaultDistance; private bool _dragging; private Vector2 _lastMouse; private float _lastPinch;
        private ShadowQuality _oldShadows; private float _oldShadowDistance; private ShadowResolution _oldShadowResolution; private int _oldShadowCascades; private UnityEngine.Rendering.AmbientMode _oldAmbient; private Color _oldSky, _oldEquator, _oldGround;
        private bool _restore;

        // ------------------------------------------------------------------ the terrain height (public: the objects stand on it)
        /// <summary>CR-486: true while the Home stands on the flat painted ground: the terrain is flat, so every building stands on its painted pad.</summary>
        public static bool FlatGround;

        [System.Serializable] private sealed class GroundConfig { public bool realGround3D = false; }
        private static bool? _realGround;
        /// <summary>CR-1595: the Home stands on the real 3D terrain (Config/empire_ground.json "realGround3D"; a missing file = the earlier painted ground).</summary>
        public static bool RealGroundHome
        {
            get
            {
                if (_realGround.HasValue) return _realGround.Value;
                TextAsset ta = Resources.Load<TextAsset>("Config/empire_ground");
                bool on = false;
                if (ta != null) { try { GroundConfig c = JsonUtility.FromJson<GroundConfig>(ta.text); on = c != null && c.realGround3D; } catch (System.Exception) { on = false; } }
                return (_realGround = on).Value;
            }
        }
        public static void SetRealGroundForTests(bool? on) { _realGround = on; }

        /// <summary>CR-1595: while the Home is on the real terrain, the world rectangle (XZ) of the land the buildings, roads and camera use: flat inside it, the height noise ramping in outside it.</summary>
        public static Rect? HomeLandRect;
        public static float TerrainHeight(float x, float z)
        {
            if (FlatGround) return 0f;
            if (HomeLandRect.HasValue)
            {
                Rect landR = HomeLandRect.Value;
                float ox = Mathf.Max(0f, Mathf.Max(landR.xMin - x, x - landR.xMax)), oz = Mathf.Max(0f, Mathf.Max(landR.yMin - z, z - landR.yMax));
                float outside = Mathf.Sqrt(ox * ox + oz * oz);
                if (outside <= 0f) return 0f;      // every pad and road of the Home: flat
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 14f, outside));
                if (k <= 0f) return 0f;
                float macroH = Mathf.PerlinNoise(x * 0.06f + 100f, z * 0.06f + 100f), detailH = Mathf.PerlinNoise(x * 0.22f + 30f, z * 0.22f + 30f);
                float hh = ((macroH - 0.5f) * 7f + (detailH - 0.5f) * 0.9f) * k;
                return hh * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 52f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)))));      // the patch still meets the flat far ground at height 0
            }
            float macro = Mathf.PerlinNoise(x * 0.06f + 100f, z * 0.06f + 100f), detail = Mathf.PerlinNoise(x * 0.22f + 30f, z * 0.22f + 30f);
            float h = (macro - 0.5f) * 7f + (detail - 0.5f) * 0.9f;
            float r = Mathf.Sqrt(x * x + (z + 4f) * (z + 4f));
            h *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(13f, 24f, r));      // the build area inside r 13 is flat
            float lx = x + 19f, lz = z - 15f, lr = Mathf.Sqrt(lx * lx + lz * lz);
            h -= (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 9f, lr))) * 3.6f;      // the lake basin
            h *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 52f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))));      // CR-426: the patch meets the flat far ground at height 0: the ground has no edge
            return h;
        }

        // ------------------------------------------------------------------ open / close (the debug route)
        public static EmpireWorldPilot Open()
        {
            Close();
            var go = new GameObject(RootName);
            var p = go.AddComponent<EmpireWorldPilot>();
            Instance = p; p.Build();
            return p;
        }

        public static void Close()
        {
            if (Instance == null) return;
            EmpireWorldPilot p = Instance; Instance = null;
            p.Teardown();
        }

        private bool _tornDown;
        /// <summary>CR-386: an explicit, ordered teardown: stop the particles, let go of the render target, restore the global settings, destroy the scene objects, then every material, mesh and texture this scene created.</summary>
        private void Teardown()
        {
            if (_tornDown) return;
            _tornDown = true;
            HomePerfStats.Reset();      // CR-409
            if (Smoke != null) Smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (Cam != null) Cam.targetTexture = null;
            if (Grade != null) Grade.Material = null;
            RestoreSettings();
            GameObject go = gameObject;
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
            foreach (Object o in _owned) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            _owned.Clear();
        }

        private void OnDestroy() { EmpireCollectEvents.CollectedEvent -= OnEmpireCollected; if (!_tornDown) { _tornDown = true; RestoreSettings(); foreach (Object o in _owned) if (o != null) DestroyImmediate(o); _owned.Clear(); } if (Instance == this) Instance = null; }

        private void RestoreSettings()
        {
            if (!_restore) return;
            _restore = false; FlatGround = false; HomeLandRect = null; PilotCameraMath.GroundClamp = null; PilotCameraMath.ViewClamp = null;      // CR-486
            QualitySettings.shadows = _oldShadows; QualitySettings.shadowDistance = _oldShadowDistance; QualitySettings.shadowResolution = _oldShadowResolution; QualitySettings.shadowCascades = _oldShadowCascades;
            RenderSettings.ambientMode = _oldAmbient; RenderSettings.ambientSkyColor = _oldSky; RenderSettings.ambientEquatorColor = _oldEquator; RenderSettings.ambientGroundColor = _oldGround;
            RenderSettings.fog = _oldFog; RenderSettings.fogMode = _oldFogMode; RenderSettings.fogColor = _oldFogColor; RenderSettings.fogDensity = _oldFogDensity; RenderSettings.skybox = _oldSkybox;
        }

        // ------------------------------------------------------------------ build
        private static Shader StandardShader => Shader.Find("Standard");

        private Material Lit(Color c, float smooth = 0.1f, float metal = 0f)
        {
            var m = new Material(StandardShader != null ? StandardShader : Shader.Find("Diffuse")) { color = c }; _owned.Add(m);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        private void Build()
        {
            _oldShadows = QualitySettings.shadows; _oldShadowDistance = QualitySettings.shadowDistance; _oldShadowResolution = QualitySettings.shadowResolution; _oldShadowCascades = QualitySettings.shadowCascades; _oldAmbient = RenderSettings.ambientMode;
            _oldSky = RenderSettings.ambientSkyColor; _oldEquator = RenderSettings.ambientEquatorColor; _oldGround = RenderSettings.ambientGroundColor;
            _oldFog = RenderSettings.fog; _oldFogMode = RenderSettings.fogMode; _oldFogColor = RenderSettings.fogColor; _oldFogDensity = RenderSettings.fogDensity; _oldSkybox = RenderSettings.skybox; _restore = true;
            QualitySettings.shadows = DeviceTiers.RealShadows(DeviceTiers.Current) ? ShadowQuality.All : ShadowQuality.Disable; QualitySettings.shadowDistance = 70f; QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.shadowCascades = 4;      // CR-1605: Lite has no real-time shadows. P2363: 70 m (was 90) with the highest resolution and 4 cascades: the project quality level gave 2 cascades at a lower resolution, which left the building shadows soft and faint at the Home camera distance
            // mood: a cool dim ambient, dense cool depth fog toward the horizon, a gradient sky
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.25f, 0.38f); RenderSettings.ambientEquatorColor = new Color(0.15f, 0.19f, 0.28f); RenderSettings.ambientGroundColor = new Color(0.09f, 0.10f, 0.15f);
            RenderSettings.fog = DeviceTiers.FogNow; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(0.17f, 0.21f, 0.28f);      // CR-1605: no fog on Lite
             RenderSettings.fogDensity = 0.017f;
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader); _owned.Add(sky);
                sky.SetColor("_SkyTint", new Color(0.30f, 0.36f, 0.52f)); sky.SetColor("_GroundColor", new Color(0.15f, 0.17f, 0.23f));
                sky.SetFloat("_Exposure", 0.8f); sky.SetFloat("_AtmosphereThickness", 1.35f); sky.SetFloat("_SunSize", 0.015f);
                RenderSettings.skybox = sky;
            }

            // camera: perspective, tilted about 50 degrees; a mood grade (desaturated, cool shadows, warm highlights, vignette) as an image effect that leaves the HUD alone
            var camGo = new GameObject("PilotCamera"); camGo.transform.SetParent(transform, false);
            Cam = camGo.AddComponent<Camera>(); Cam.fieldOfView = PilotCameraMath.Fov; Cam.nearClipPlane = 0.3f; Cam.farClipPlane = 220f; Cam.depth = 50f;
            Cam.clearFlags = skyShader != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0.17f, 0.21f, 0.28f); Cam.orthographic = false; Cam.allowMSAA = true;
            if (AspectOverrideForTests > 0f) Cam.aspect = AspectOverrideForTests;      // P2537: the capture harness renders the Home at a chosen window shape (the batch Editor window is 4:3)
            Shader gradeShader = Shader.Find("Hidden/MyriadOfDragons/PilotGrade");
            if (gradeShader != null && gradeShader.isSupported && DeviceTiers.PostFxNow) {      // CR-1605: no post-processing on Lite
                Grade = camGo.AddComponent<PilotGrade>(); Grade.Material = new Material(gradeShader); _owned.Add(Grade.Material); }
            ApplyCamera();

            // the sun: a warm low key with soft real-time shadows that stay dark
            var sunGo = new GameObject("Sun"); sunGo.transform.SetParent(transform, false);
            Sun = sunGo.AddComponent<Light>(); Sun.type = LightType.Directional; Sun.color = new Color(1f, 0.78f, 0.55f); Sun.intensity = 1.05f;
            Sun.shadows = DeviceTiers.RealShadows(DeviceTiers.Current) ? LightShadows.Soft : LightShadows.None; Sun.shadowStrength = 0.95f; Sun.shadowBias = 0.05f; Sun.shadowNormalBias = 0.4f;
            sunGo.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            RenderSettings.sun = Sun;

            FlatGround = HomeMode && !RealGroundHome;      // CR-486 (CR-1595: not when the Home stands on the real terrain)
            HomeLandRect = HomeMode && RealGroundHome ? (Rect?)EmpireWorld3DMapping.GroundClampRect(0f) : null;
            BuildTerrain(); if (!HomeMode) BuildWater(); BuildBuildings();      // CR-482: the pilot water quad (a blue 38 x 38 polygon left of the Castle) is not part of the Home
            if (!Diorama) BuildTrees(); BuildBanners(); BuildSpireCaps();      // CR-528: this call sat INSIDE the CR-482 comment above (since 2026-11-01) and never ran: no trees, no banner cloth, no spire caps
            if (Diorama) BuildDiorama();      // CR-426: the real 3D diorama (Mid / High): world-space ground, sky dome, far mountains, GLB props, orbit camera
            if (HomeMode) { Transform filler = transform.Find("Banners"); if (filler != null) filler.gameObject.SetActive(false); }      // CR-406: the pilot's four free-standing banners are not part of the Home (the cloth mesh and material stay for the life layer)
            else { BuildTorches(); BuildSmoke(); }
            if (Application.isPlaying || !HomeMode) BuildShafts();      // P2538: the sun shafts are billboards that only Update() turns toward the camera: at rest (EditMode, a first frame) they stand as hard white streaks
            BuildLife();
            if (HomeMode) BuildHomeTags(); else BuildHud();
            ApplyAnimation(0f);
        }

        private void ApplyCamera()
        {
            Target = PilotCameraMath.ClampTarget(Target);
            if (_dioramaCam) { Distance = Mathf.Clamp(Distance, DioramaMinDistance, DioramaMaxDistance); ApplyDioramaCamera(); return; }
            Distance = PilotCameraMath.ClampDistance(Distance);
            Cam.transform.position = PilotCameraMath.CameraPosition(Target, TerrainHeight(Target.x, Target.y) * 0.4f, Distance);
            Cam.transform.rotation = PilotCameraMath.Rotation;      // fixed to the projected-texture angle: never rotated
            if (_swayAmount > 0f)
            {
                // CR-3D-HOME-LIVE: a slow sway of the whole camera on the Home (a parallax of the 3D buildings against the painted backdrop); only Update() drives _swayAmount, so EditMode and tests see the fixed camera
                float a = Mathf.Sin(_swayT * 0.31f), b = Mathf.Sin(_swayT * 0.21f + 1f);
                Cam.transform.position += (Cam.transform.right * a * SwayMetres + Cam.transform.up * b * SwayMetres * 0.3f) * _swayAmount;
                Cam.transform.rotation = Quaternion.AngleAxis(a * SwayDegrees * _swayAmount, Vector3.up) * Cam.transform.rotation;
            }
        }

        /// <summary>CR-3D-HOME-LIVE: sway size (camera metres, yaw degrees); 0 switches it off.</summary>
        public static float SwayMetres = 0.45f, SwayDegrees = 0.35f;
        private float _swayT, _swayAmount; private Vector2 _lastMouseOrbit;

        // ------------------------------------------------------------------ terrain + splat
        public const string HomeGroundKitResource = "UI/HomeMapKit/Ground_Tile_Seamless"; public const float HomeGroundTexelWorld = 40f / 2048f, HomeGroundTileWorld = 2048f * HomeGroundTexelWorld;
        private void BuildTerrain()
        {
            int n = GridCells; var verts = new Vector3[(n + 1) * (n + 1)]; var uvs = new Vector2[verts.Length]; var tris = new int[n * n * 6];
            Texture2D homeKit = HomeMode ? Resources.Load<Texture2D>(HomeGroundKitResource) : null;      // P2597: the Home ground is the seamless kit tile (Repeat), one texel about HomeGroundTexelWorld world units
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = (i / (float)n - 0.5f) * PatchSize, z = (j / (float)n - 0.5f) * PatchSize;
                    verts[j * (n + 1) + i] = new Vector3(x, TerrainHeight(x, z), z); uvs[j * (n + 1) + i] = homeKit != null ? new Vector2(x / HomeGroundTileWorld + 0.5f, z / HomeGroundTileWorld + 0.5f) : new Vector2(i / (float)n, j / (float)n);
                }
            int t = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh { name = "PilotTerrain" }; mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Terrain"); go.transform.SetParent(transform, false);
            TerrainFilter = go.AddComponent<MeshFilter>(); TerrainFilter.sharedMesh = mesh;
            _owned.Add(mesh); var mr = go.AddComponent<MeshRenderer>(); Material m = Lit(Color.white, 0.02f); if (homeKit != null) { homeKit.wrapMode = TextureWrapMode.Repeat; m.mainTexture = homeKit; } else { Texture2D splat = BuildSplat(512); _owned.Add(splat); m.mainTexture = splat; } mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
        }

        /// <summary>A readable copy of any texture (a blit through a temporary render texture), tiled-sampled by the splat.</summary>
        private static Color32[] Pixels(string resource, int size, Color fallback)
        {
            var px = new Color32[size * size];
            Texture src = resource != null ? Resources.Load<Texture>(resource) : null;
            if (src != null)
            {
                RenderTexture rt = RenderTexture.GetTemporary(size, size, 0); RenderTexture prev = RenderTexture.active;
                try
                {
                    Graphics.Blit(src, rt); RenderTexture.active = rt;
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
                    Color32[] read = tex.GetPixels32(); DestroyImmediate(tex);
                    return read;
                }
                catch (System.Exception) { }
                finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
            }
            for (int i = 0; i < px.Length; i++) px[i] = fallback;
            return px;
        }

        /// <summary>The ground texture: grass, dry earth and rock from the existing WorldMap3DV1 ground tiles, blended per pixel by height, slope-like noise and the distance from the build area (a simple splat), tiled six times across the patch.</summary>
        /// <summary>P2528 (owner round 4, Empire map: "contrast wrong"): the Home ground is pulled further from olive (0.72 toward a brown-grey, was 0.5) and darker (0.5, was 0.6), so the lit buildings and the 72 px road stand off it. The pilot scene keeps its old numbers.</summary>
        private float HomeGroundDesaturate => HomeMode ? 0.72f : 0.5f;
        private float HomeGroundDarken => HomeMode ? 0.5f : 0.6f;

        private Texture2D BuildSplat(int size)
        {
            const int S = 256; const float Tile = 10f;
            Color32[] grass = Pixels("UI/WorldMap3DV1/ground/Ground_Grass", S, new Color(0.3f, 0.45f, 0.2f)), earth = Pixels("UI/WorldMap3DV1/ground/Ground_DryEarth", S, new Color(0.55f, 0.45f, 0.3f)), rock = Pixels("UI/WorldMap3DV1/ground/Ground_Rocky", S, new Color(0.45f, 0.45f, 0.47f));
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var outPx = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1), v = y / (float)(size - 1), wx = (u - 0.5f) * PatchSize, wz = (v - 0.5f) * PatchSize;
                    float h = TerrainHeight(wx, wz), r = Mathf.Sqrt(wx * wx + (wz + 4f) * (wz + 4f)), n = Mathf.PerlinNoise(wx * 0.35f + 7f, wz * 0.35f + 7f);
                    float wRock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f, 2.6f, h + (n - 0.5f) * 1.2f));
                    float wEarth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 9f, r + (n - 0.5f) * 6f)) * (1f - wRock);
                    float wGrass = Mathf.Max(0f, 1f - wRock - wEarth);
                    int tx = Mathf.FloorToInt(u * Tile * S) % S, ty = Mathf.FloorToInt(v * Tile * S) % S; int si = ty * S + tx;
                    Color c = (Color)grass[si] * wGrass + (Color)earth[si] * wEarth + (Color)rock[si] * wRock;
                    float gl = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; c = Color.Lerp(c, new Color(gl * 1.05f, gl * 0.92f, gl * 0.78f), HomeGroundDesaturate) * HomeGroundDarken;      // less yellow, more earth: pulled toward a dark brown-grey
                    outPx[y * size + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);
                }
            tex.SetPixels32(outPx); tex.Apply(true);
            return tex;
        }

        // ------------------------------------------------------------------ water
        private static Texture2D BuildNormalMap(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float H(float x, float y) => Mathf.PerlinNoise(x * 0.07f + 3f, y * 0.07f + 3f) + 0.5f * Mathf.PerlinNoise(x * 0.16f + 9f, y * 0.16f + 9f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = H(x + 1, y) - H(x - 1, y), dy = H(x, y + 1) - H(x, y - 1);
                    Vector3 nrm = new Vector3(-dx * 2.2f, -dy * 2.2f, 1f).normalized;
                    byte r = (byte)((nrm.x * 0.5f + 0.5f) * 255f), g = (byte)((nrm.y * 0.5f + 0.5f) * 255f), b = (byte)((nrm.z * 0.5f + 0.5f) * 255f);
                    px[y * size + x] = new Color32(r, g, b, r);      // x in both R and A, y in G: reads correctly as a plain or a DXT5nm-packed normal map
                }
            tex.SetPixels32(px); tex.Apply(true); return tex;
        }

        private void BuildWater()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Water"; go.transform.SetParent(transform, false);
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = new Vector3(-19f, WaterLevel, 15f); go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); go.transform.localScale = new Vector3(19f, 19f, 1f);
            WaterMaterial = Lit(new Color(0.10f, 0.32f, 0.46f), 0.92f, 0.05f);
            Texture2D nrm = BuildNormalMap(256); _owned.Add(nrm);
            if (WaterMaterial.HasProperty("_BumpMap")) { WaterMaterial.EnableKeyword("_NORMALMAP"); WaterMaterial.SetTexture("_BumpMap", nrm); WaterMaterial.SetFloat("_BumpScale", 0.9f); }
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = WaterMaterial; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ buildings (PLACEHOLDERS until AN delivers Resources/Pilot3D models)
        private static readonly string[] BuildingNames = { "Castle", "Barracks", "Gate" };
        /// <summary>Spin of the models about the vertical axis, set once from the capture probe so the projected front faces the fixed camera.</summary>
        public static float BuildingYawDegrees = 180f;      // read from the yaw probe (CR-388): at 180 the projected fronts (stairs, doors, lions) face the fixed camera
        public static readonly float[] ModelHeights = { 10f, 8.5f, 8f };
        /// <summary>CR-391: per building (Castle, Barracks, Gate), the fraction of the mesh height above which the shader discards fragments, so the bent goose-neck blobs at the spire tips and flags vanish. Read from the cut probe.</summary>
        public static readonly float[] TipCutFraction = { 0.93f, 0.93f, 0.93f };
        private Mesh _clothMesh;
        public readonly List<Transform> SpireCaps = new List<Transform>();
        public readonly List<Transform> SpireFlags = new List<Transform>();
        private sealed class ModelInfo { public Transform Root; public MeshRenderer[] Renderers; public Bounds Bounds; public float CutWorldY; public int Index; public bool Clean; }
        public bool CastleIsClean { get { foreach (ModelInfo m in _models) if (m.Index == 0 && m.Clean) return true; return false; } }      // CR-413: a clean (UV-mapped) castle needs no spire tip clean-up
        private readonly List<ModelInfo> _models = new List<ModelInfo>();      // world heights of the Castle, Barracks, Gate: about 300-450 px tall at the pilot zoom range

        /// <summary>CR-413: the glTF texture transform (KHR_texture_transform: the tiling/offset glTFast puts on the material) is copied onto the building material of a clean (UV-mapped) model; without it the Tencent hero shows a 1/16 corner of its atlas.</summary>
        public static Material WithTextureTransform(Material built, Material src)
        {
            if (built == null || src == null) return built;
            foreach (string n in src.GetTexturePropertyNames())
                if (src.GetTexture(n) != null) { built.mainTextureScale = src.GetTextureScale(n); built.mainTextureOffset = src.GetTextureOffset(n); break; }
            return built;
        }

        private static Texture FirstTexture(Material m)
        {
            if (m == null) return null;
            foreach (string n in m.GetTexturePropertyNames()) { Texture t = m.GetTexture(n); if (t != null) return t; }
            return null;
        }

        private static Texture2D _fallbackStone;
        /// <summary>CR-507: the picture a building wears when its own texture is missing: a small procedural weathered-stone noise (readable, no art asset), never the plain white a material without a texture draws.</summary>
        public static Texture2D FallbackStoneTexture()
        {
            if (_fallbackStone != null) return _fallbackStone;
            const int n = 64; var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0.5f * Mathf.PerlinNoise(x * 0.18f + 3f, y * 0.18f + 5f) + 0.3f * Mathf.PerlinNoise(x * 0.5f + 11f, y * 0.5f + 2f) + 0.2f * Mathf.PerlinNoise(x * 1.3f, y * 1.3f + 7f);
                    float l = Mathf.Lerp(0.34f, 0.62f, Mathf.Clamp01(v));
                    px[y * n + x] = new Color32((byte)(l * 255f), (byte)(l * 0.94f * 255f), (byte)(l * 0.86f * 255f), 255);
                }
            _fallbackStone = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "HomeFallbackStone", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _fallbackStone.SetPixels32(px); _fallbackStone.Apply(true);
            return _fallbackStone;
        }

        private Material BuildingMaterial(Texture tex, float tipStart, float tipEnd, float tipCut)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotBuilding");
            var m = sh != null && sh.isSupported ? new Material(sh) : Lit(new Color(0.62f, 0.58f, 0.54f), 0.1f); _owned.Add(m);
            m.mainTexture = tex != null ? tex : FallbackStoneTexture();      // CR-507: a missing texture is weathered stone, not white
            if (m.HasProperty("_TipStart")) { m.SetFloat("_TipStart", tipStart); m.SetFloat("_TipEnd", tipEnd); }
            if (m.HasProperty("_TipCut")) m.SetFloat("_TipCut", tipCut);
            return m;
        }

        public readonly List<Material> BuildingMaterials = new List<Material>();

        /// <summary>The textured GLBs (Castle, Barracks, Gate) stand on the terrain at their world heights, with the tip clean-up material; the shadows fall from them as from any mesh.</summary>
        private void PlaceModels(GameObject[] models, Transform root)
        {
            for (int k = 0; k < BuildingNames.Length; k++)
            {
                GameObject src = k == 0 ? PickCastle(models, CastleStage, TriangleBudget(DeviceTiers.Current)) : PickModel(models, BuildingNames[k], TriangleBudget(DeviceTiers.Current));      // CR-403: the best model that fits the tier's triangle budget; CR-407: the castle by stage
                if (src == null) continue;
                bool clean = IsCleanModel(src.name);      // a proper UV-mapped model (Tencent): no tip clean-up, its own yaw
                GameObject b = Instantiate(src, root); b.name = BuildingNames[k];
                b.transform.rotation = clean ? Quaternion.Euler(CleanModelPitchDegrees, CleanModelYawDegrees, 0f) : Quaternion.Euler(0f, BuildingYawDegrees, 0f);
                var renderers = b.GetComponentsInChildren<MeshRenderer>(true);
                Bounds bb = new Bounds(); bool first = true; foreach (MeshRenderer r in renderers) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
                float h = Mathf.Max(0.001f, bb.size.y), scale = ModelHeights[k] / h;
                b.transform.localScale *= scale;      // CR-413: multiply: a dequantised hero GLB carries its own node scale
                bb = new Bounds(); first = true; foreach (MeshRenderer r in renderers) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
                Vector3 p = BuildingPos[k];
                b.transform.position += new Vector3(p.x - bb.center.x, TerrainHeight(p.x, p.z) - bb.min.y, p.z - bb.center.z);
                foreach (MeshRenderer r in renderers)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>(); Bounds lb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
                    float y0 = lb.min.y, hh = Mathf.Max(0.0001f, lb.size.y);
                    Material mat = clean ? WithTextureTransform(BuildingMaterial(FirstTexture(r.sharedMaterial), 100000f, 100001f, 100002f), r.sharedMaterial) : BuildingMaterial(FirstTexture(r.sharedMaterial), y0 + hh * 0.80f, y0 + hh * 0.93f, y0 + hh * TipCutFraction[k]); BuildingMaterials.Add(mat);
                    r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                }
                Buildings.Add(b.transform);
                _models.Add(new ModelInfo { Root = b.transform, Renderers = renderers, Bounds = bb, CutWorldY = clean ? bb.max.y + 100f : bb.min.y + bb.size.y * TipCutFraction[k], Index = k, Clean = clean });
                if (k == 1)      // the smoke rises from the Barracks roof
                {
                    var anchor = new GameObject("ChimneyAnchor"); anchor.transform.SetParent(b.transform, true);
                    anchor.transform.position = new Vector3(bb.center.x + bb.size.x * 0.12f, bb.max.y - bb.size.y * 0.22f, bb.center.z); _chimney = anchor.transform;
                }
            }
            if (_chimney == null && Buildings.Count > 0) _chimney = Buildings[0];
        }
        private static readonly Vector3[] BuildingPos = { new Vector3(0f, 0f, 2f), new Vector3(14f, 0f, -3f), new Vector3(-8f, 0f, -11f) };
        private static readonly Vector3[] BuildingSize = { new Vector3(7f, 5f, 7f), new Vector3(5.5f, 3f, 4.5f), new Vector3(6.5f, 3.6f, 2f) };
        private Transform _chimney;

        /// <summary>CR-402: the pilot's three GLBs (64 MB of textures) live OUTSIDE Resources, in Assets/Pilot3D_Dev, so they are not in a release build. They load in the Editor (AssetDatabase) or, in a player, only when
        /// the scripting define MOD_PILOT3D is set and a dev copy sits under Resources/Pilot3D. Otherwise the pilot falls back to its placeholder masses.</summary>
        public const string DevModelFolder = "Assets/Pilot3D_Dev";

        /// <summary>CR-403: Y spin of a clean (Tencent) model so its front faces the fixed camera (yaw -43): the gate faces +Z-ish, so yaw 137 (= -43 + 180) turns it to the lens (CR-413 probe: gate and stairs toward the camera).</summary>
        public static float CleanModelYawDegrees = 137f;
        /// <summary>CR-413: the turn about X that stands a clean model up. The Tencent v31 HERO GLB (GLB_TOOLS/out) is Y-up already: 0 (the older multiview 1p5m file needed -90). Read from the orientation probe (artifacts/castle_probe).</summary>
        public static float CleanModelPitchDegrees = 0f;
        /// <summary>Triangles a tier may load per building: Low about 60k, Mid 250k, High no limit.</summary>
        public static int TriangleBudget(DeviceTier t) => t == DeviceTier.Low ? 60000 : t == DeviceTier.High ? int.MaxValue : 250000;      // CR-1605: Lite uses the Mid budget (it is not High)
        public static bool IsCleanModel(string name) => !string.IsNullOrEmpty(name) && (name.ToLowerInvariant().Contains("tencent") || System.Text.RegularExpressions.Regex.IsMatch(name, "^Castle_S[1-5]_hero"));      // CR-418: the numbered stage heroes are the same pipeline

        public static int TriangleCount(GameObject g)
        {
            int n = 0;
            if (g == null) return 0;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh; if (m == null) continue;
                for (int s = 0; s < m.subMeshCount; s++) n += (int)(m.GetIndexCount(s) / 3u);
            }
            return n;
        }

        /// <summary>Among the models named for a building, the one with the most triangles that still fits the budget; when none fits, the lightest one.</summary>
        public static GameObject PickModel(IEnumerable<GameObject> models, string building, int budget)
        {
            GameObject best = null, lightest = null; int bestN = -1, lightN = int.MaxValue;
            foreach (GameObject m in models)
            {
                if (m == null || !m.name.StartsWith(building) || HomePerf.IsLodName(m.name)) continue;      // CR-409: a _lod1 file is never the hero
                int n = TriangleCount(m);
                if (n <= budget && n > bestN) { best = m; bestN = n; }
                if (n < lightN) { lightest = m; lightN = n; }
            }
            return best != null ? best : lightest;
        }
        /// <summary>P2646: an Editor dev model larger than this on disk is not loaded for the Home (its mesh upload overruns the D3D12 upload buffer).</summary>
        public const long MaxDevModelBytes = 64L * 1024L * 1024L;
        private static GameObject[] LoadPilotModels()
        {
#if UNITY_EDITOR
            var list = new List<GameObject>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:GameObject", new[] { DevModelFolder }))
            {
                string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                try { if (new System.IO.FileInfo(assetPath).Length > MaxDevModelBytes) continue; } catch { }      // P2646: Castle_tencent_v31_multiview_1p5m.glb (98 MB, one 968,271-vertex mesh = a 38,730,840 byte vertex buffer) is never the Home castle (the baked Castle_S<n>_hero leads, and the player's runtime loader does not list it); loading it made D3D12 fail its 16 MB upload buffer and every Home capture rendered black
                GameObject g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (g != null) list.Add(g);
            }
            return list.ToArray();
#elif MOD_PILOT3D
            return Resources.LoadAll<GameObject>("Pilot3D");
#else
            GameObject[] runtime = PilotModelRuntime.Models();      // CR-3D-HOME-LIVE: models loaded at runtime from <exe>/Pilot3D (Windows play build only)
            return runtime ?? new GameObject[0];
#endif
        }

        private void BuildBuildings()
        {
            GameObject[] models = LoadPilotModels();
            UsesRealModels = models != null && models.Length > 0;
            var root = new GameObject("Buildings"); root.transform.SetParent(transform, false);
            if (HomeMode) { BuildHomeBuildings(root.transform, models ?? new GameObject[0]); return; }      // CR-406: the Home layout, not the pilot's three fixed spots
            if (LitSprites && BuildLitSprites(root.transform)) { UsesRealModels = true; return; }
            if (UsesRealModels)
            {
                PlaceModels(models, root.transform);
                return;
            }
            Texture stone = Resources.Load<Texture>("UI/WorldMap3DV1/ground/Ground_Rocky");
            if (stone != null) stone.wrapMode = TextureWrapMode.Repeat;      // the walls and roofs tile it
            Color[] tint = { new Color(0.52f, 0.51f, 0.56f), new Color(0.50f, 0.40f, 0.36f), new Color(0.46f, 0.47f, 0.45f) };
            float[] roofH = { 2.6f, 1.8f, 1.2f };
            Mesh roofMesh = Pyramid(); _owned.Add(roofMesh);
            Material roofMat = Lit(new Color(0.16f, 0.18f, 0.22f), 0.15f); if (stone != null) { roofMat.mainTexture = stone; roofMat.mainTextureScale = new Vector2(3f, 3f); }
            Material doorMat = Lit(new Color(0.1f, 0.06f, 0.03f), 0.05f); if (doorMat.HasProperty("_EmissionColor")) { doorMat.EnableKeyword("_EMISSION"); doorMat.SetColor("_EmissionColor", new Color(1.25f, 0.6f, 0.22f)); }
            for (int i = 0; i < 3; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = "Placeholder_" + BuildingNames[i]; cube.transform.SetParent(root.transform, false);
                Vector3 p = BuildingPos[i], s = BuildingSize[i];
                cube.transform.localScale = s; cube.transform.position = new Vector3(p.x, TerrainHeight(p.x, p.z) + s.y * 0.5f, p.z);
                Material wall = Lit(tint[i], 0.08f); if (stone != null) { wall.mainTexture = stone; wall.mainTextureScale = new Vector2(Mathf.Max(1f, s.x * 0.35f), Mathf.Max(1f, s.y * 0.35f)); }
                cube.GetComponent<MeshRenderer>().sharedMaterial = wall; DestroyImmediate(cube.GetComponent<Collider>());
                Buildings.Add(cube.transform);
                // a roof-like top: a four-sided pyramid wider than the walls
                var roof = new GameObject("Roof_" + BuildingNames[i]); roof.transform.SetParent(root.transform, false);
                roof.AddComponent<MeshFilter>().sharedMesh = roofMesh; roof.AddComponent<MeshRenderer>().sharedMaterial = roofMat;
                roof.transform.position = cube.transform.position + Vector3.up * (s.y * 0.5f); roof.transform.localScale = new Vector3(s.x * 0.82f, roofH[i], s.z * 0.82f);
                // a glowing door on the south face (the camera looks north), with a small warm light on the ground in front of it
                var door = GameObject.CreatePrimitive(PrimitiveType.Quad); door.name = "Door_" + BuildingNames[i]; door.transform.SetParent(cube.transform, false); DestroyImmediate(door.GetComponent<Collider>());
                door.transform.localPosition = new Vector3(0f, -0.5f + 0.9f / s.y, -0.505f); door.transform.localScale = new Vector3(1.1f / s.x, 1.8f / s.y, 1f);
                door.GetComponent<MeshRenderer>().sharedMaterial = doorMat; door.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var dl = new GameObject("DoorLight_" + BuildingNames[i]); dl.transform.SetParent(root.transform, false);
                dl.transform.position = new Vector3(p.x, TerrainHeight(p.x, p.z) + 1.2f, p.z - s.z * 0.5f - 0.8f);
                Light dli = dl.AddComponent<Light>(); dli.type = LightType.Point; dli.color = new Color(1f, 0.62f, 0.28f); dli.range = 7f; dli.intensity = 1.1f; dli.shadows = LightShadows.None;
                var label = new GameObject("Label_" + BuildingNames[i]); label.transform.SetParent(cube.transform, false);
                label.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);      // undo the cube scale so the text is not squashed
                label.transform.localPosition = new Vector3(0f, 0.5f + (roofH[i] + 0.5f) / s.y, 0f);
                TextMesh tm = label.AddComponent<TextMesh>(); tm.text = "PLACEHOLDER\n" + BuildingNames[i].ToUpperInvariant(); tm.anchor = TextAnchor.LowerCenter; tm.alignment = TextAlignment.Center;
                tm.characterSize = 0.1f; tm.fontSize = 48; tm.color = new Color(1f, 0.92f, 0.6f); tm.font = MyriadOfDragons.UI.BodyFont.Regular();
                var lr = label.GetComponent<MeshRenderer>(); lr.sharedMaterial = tm.font.material; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                Labels.Add(tm);
            }
            // the Barracks chimney
            var chim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); chim.name = "Chimney"; chim.transform.SetParent(Buildings[1], false); DestroyImmediate(chim.GetComponent<Collider>());
            chim.transform.localPosition = new Vector3(0.28f, 0.5f + 1.2f / BuildingSize[1].y, 0.2f); chim.transform.localScale = new Vector3(0.14f / BuildingSize[1].x * 2f, 1f / BuildingSize[1].y, 0.14f / BuildingSize[1].z * 2f);
            chim.GetComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.3f, 0.26f, 0.24f), 0.1f);
            _chimney = chim.transform;
        }

        // ------------------------------------------------------------------ CR-391: clean spires
        /// <summary>The vertices just under each building's cut, clustered into spires (connected cells on the ground plane); every spire is capped with a small pointed cone in the roof colour and a cloth flag on a thin pole, so the towers end in clean points.</summary>
        private void BuildSpireCaps()
        {
            if (!UsesRealModels || LitSprites || _models.Count == 0) return;
            Color[] roof = { new Color(0.20f, 0.27f, 0.42f), new Color(0.46f, 0.14f, 0.11f), new Color(0.20f, 0.27f, 0.42f) };
            Material pole = Lit(new Color(0.25f, 0.19f, 0.14f), 0.05f);
            var root = new GameObject("SpireCaps"); root.transform.SetParent(transform, false);
            Mesh cone = Cone(1f, 1f, 10, 0f); _owned.Add(cone);
            Mesh poleMesh = Cone(0.5f, 1f, 6, 0f); _owned.Add(poleMesh);
            foreach (ModelInfo mi in _models)
            {
                if (mi.Clean) continue;      // a clean model has no goose-neck tips to cap
                float H = mi.Bounds.size.y, band = H * 0.07f, cell = Mathf.Max(0.3f, H * 0.045f);
                var cells = new Dictionary<Vector2Int, List<Vector3>>();
                foreach (MeshRenderer r in mi.Renderers)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    Vector3[] vs = mf.sharedMesh.vertices; Matrix4x4 m = r.transform.localToWorldMatrix;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        Vector3 w = m.MultiplyPoint3x4(vs[i]);
                        if (w.y > mi.CutWorldY || w.y < mi.CutWorldY - band) continue;
                        var key = new Vector2Int(Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.z / cell));
                        if (!cells.TryGetValue(key, out List<Vector3> list)) cells[key] = list = new List<Vector3>();
                        list.Add(w);
                    }
                }
                var seen = new HashSet<Vector2Int>(); Material roofMat = Lit(roof[mi.Index], 0.12f);
                foreach (var kv in cells)
                {
                    if (seen.Contains(kv.Key)) continue;
                    var stack = new Stack<Vector2Int>(); stack.Push(kv.Key); seen.Add(kv.Key); var pts = new List<Vector3>();
                    while (stack.Count > 0)
                    {
                        Vector2Int c = stack.Pop(); pts.AddRange(cells[c]);
                        for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) { var n = new Vector2Int(c.x + dx, c.y + dz); if (!seen.Contains(n) && cells.ContainsKey(n)) { seen.Add(n); stack.Push(n); } }
                    }
                    if (pts.Count < 10) continue;
                    Vector3 centre = Vector3.zero; foreach (Vector3 q in pts) centre += q; centre /= pts.Count;
                    float rad = 0f; foreach (Vector3 q in pts) rad = Mathf.Max(rad, new Vector2(q.x - centre.x, q.z - centre.z).magnitude);
                    rad = Mathf.Clamp(rad, 0.12f, 0.6f);
                    var cap = new GameObject("SpireCap_" + BuildingNames[mi.Index] + "_" + SpireCaps.Count); cap.transform.SetParent(root.transform, false);
                    cap.AddComponent<MeshFilter>().sharedMesh = cone; cap.AddComponent<MeshRenderer>().sharedMaterial = roofMat;
                    cap.transform.position = new Vector3(centre.x, mi.CutWorldY - rad * 0.2f, centre.z); cap.transform.localScale = new Vector3(rad, rad * 2.8f, rad);
                    SpireCaps.Add(cap.transform);
                    // a thin pole and a cloth flag on the apex
                    float apex = mi.CutWorldY - rad * 0.2f + rad * 2.8f;
                    var pl = new GameObject("SpirePole_" + SpireFlags.Count); pl.transform.SetParent(root.transform, false);
                    pl.AddComponent<MeshFilter>().sharedMesh = poleMesh; pl.AddComponent<MeshRenderer>().sharedMaterial = pole;
                    pl.transform.position = new Vector3(centre.x, apex - 0.05f, centre.z); pl.transform.localScale = new Vector3(0.05f, 0.75f, 0.05f);
                    if (_clothMesh != null && BannerMaterial != null)
                    {
                        var fl = new GameObject("SpireFlag_" + SpireFlags.Count); fl.transform.SetParent(root.transform, false);
                        fl.AddComponent<MeshFilter>().sharedMesh = _clothMesh; fl.AddComponent<MeshRenderer>().sharedMaterial = BannerMaterial;
                        fl.transform.position = new Vector3(centre.x, apex + 0.65f - 2.2f * 0.2f, centre.z); fl.transform.localScale = new Vector3(0.5f, 0.2f, 1f);
                        SpireFlags.Add(fl.transform);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ trees and banners (the sway shader)
        private Material MakeSway(Color c, float mode, float height, float amp)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotSway");
            var m = sh != null && sh.isSupported ? new Material(sh) : Lit(c, 0.1f);      // no sway shader (a stripped build): a plain lit material, nothing breaks
            _owned.Add(m); m.color = c;
            if (m.HasProperty("_SwayMode")) { m.SetFloat("_SwayMode", mode); m.SetFloat("_SwayHeight", height); m.SetFloat("_SwayAmp", amp); }
            return m;
        }

        private static Mesh Cone(float radius, float height, int sides, float y0, float phase = 0f)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < sides; i++) { float a = i / (float)sides * Mathf.PI * 2f + phase; v.Add(new Vector3(Mathf.Cos(a) * radius, y0, Mathf.Sin(a) * radius)); }
            v.Add(new Vector3(0f, y0 + height, 0f)); v.Add(new Vector3(0f, y0, 0f));
            for (int i = 0; i < sides; i++) { int j = (i + 1) % sides; t.Add(i); t.Add(sides); t.Add(j); t.Add(i); t.Add(j); t.Add(sides + 1); }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
        }

        /// <summary>A four-sided pyramid of unit half-width and height (axis-aligned base), scaled per building into a roof.</summary>
        private static Mesh Pyramid()
        {
            Mesh m = Cone(1f, 1f, 4, 0f, Mathf.PI * 0.25f);
            Vector2[] uv = new Vector2[m.vertexCount]; Vector3[] vv = m.vertices;
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(vv[i].x * 0.5f + 0.5f, vv[i].z * 0.5f + 0.5f);      // planar from above: no streaks down the slopes
            m.uv = uv; return m;
        }

        private static Mesh Combine(params Mesh[] meshes)
        {
            var ci = new CombineInstance[meshes.Length]; for (int i = 0; i < meshes.Length; i++) ci[i] = new CombineInstance { mesh = meshes[i], transform = Matrix4x4.identity };
            var m = new Mesh(); m.CombineMeshes(ci, true, false); m.RecalculateBounds(); return m;
        }

        /// <summary>A unit-height quad standing on its bottom edge (width 1): the billboard a tree picture is drawn on. Its normals point up so the sun lights it evenly.</summary>
        private static Mesh BillboardQuad()
        {
            var m = new Mesh { name = "PilotBillboard" };
            m.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 }; m.RecalculateBounds(); return m;
        }

        /// <summary>A bare dead tree: a thin trunk and a handful of angled branches, one mesh.</summary>
        private static Mesh DeadTree()
        {
            var parts = new List<CombineInstance>();
            parts.Add(new CombineInstance { mesh = Cone(0.2f, 4.2f, 6, 0f), transform = Matrix4x4.identity });
            for (int i = 0; i < 6; i++)
            {
                float yaw = i * 61f, y = 1.6f + i * 0.35f, lean = 52f + (i % 3) * 8f;
                Matrix4x4 m = Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -lean), Vector3.one * (1.1f - i * 0.1f));
                parts.Add(new CombineInstance { mesh = Cone(0.075f, 1.6f, 4, 0f), transform = m });
            }
            var mesh = new Mesh { name = "PilotDeadTree" }; mesh.CombineMeshes(parts.ToArray(), true, true); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        private Material MakeSwayTex(Texture tex, Color tint, float height, float amp, float cutoff)
        {
            Shader sh = Shader.Find("MyriadOfDragons/PilotSway");
            Shader cutout = Shader.Find("Unlit/Transparent Cutout");
            var m = sh != null && sh.isSupported ? new Material(sh) : cutout != null ? new Material(cutout) : Lit(tint, 0.05f); _owned.Add(m);      // CR-482: no sway shader in the build: an alpha-cut unlit material, never an opaque white rectangle
            m.color = tint; if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_SwayMode")) { m.SetFloat("_SwayMode", 0f); m.SetFloat("_SwayHeight", height); m.SetFloat("_SwayAmp", amp); }
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutoff);
            if (m.HasProperty("_ClipLow")) m.SetFloat("_ClipLow", cutoff <= 0f ? 0f : DioramaLook.ClipLow(QualitySettings.antiAliasing));      // CR-455
            return m;
        }

        private readonly List<float> _treeYaw = new List<float>();
        private int _billboardCount;
        public int BillboardTreeCount => _billboardCount;
        public int DeadTreeCount => Trees.Count - _billboardCount;

        private void BuildTrees()
        {
            string[] art = { "UI/WorldMap3DV1/props/Tree_Pine", "UI/WorldMap3DV1/props/Tree_A", "UI/WorldMap3DV1/props/Tree_Autumn" };
            var sprites = new Sprite[art.Length]; for (int i = 0; i < art.Length; i++) sprites[i] = Resources.Load<Sprite>(art[i]);
            Color[] tint = { new Color(0.46f, 0.52f, 0.48f), new Color(0.42f, 0.5f, 0.42f), new Color(0.5f, 0.42f, 0.34f) };      // darker, cooler foliage
            var mats = new Material[art.Length];
            for (int i = 0; i < art.Length; i++) mats[i] = MakeSwayTex(sprites[i] != null ? sprites[i].texture : null, tint[i], 1f, 0.035f, 0.5f);
            SwayMaterial = mats[0];
            BareMaterial = MakeSwayTex(null, new Color(0.17f, 0.13f, 0.11f), 4.2f, 0.12f, 0f);
            Mesh quad = BillboardQuad(); _owned.Add(quad); Mesh dead = DeadTree(); _owned.Add(dead);
            var root = new GameObject("Trees"); root.transform.SetParent(transform, false);
            int placed = 0;
            for (int i = 0; i < 900 && placed < TreeCount; i++)
            {
                float x = (Mathf.PerlinNoise(i * 1.7f, 4.1f) - 0.5f) * (PatchSize - 6f), z = (Mathf.PerlinNoise(i * 2.3f, 9.7f) - 0.5f) * (PatchSize - 6f);
                float r = Mathf.Sqrt(x * x + (z + 4f) * (z + 4f)), lx = x + 19f, lz = z - 15f;
                if (r < 17f || Mathf.Sqrt(lx * lx + lz * lz) < 11f) continue;
                float y = TerrainHeight(x, z), size = 0.75f + 0.75f * Mathf.PerlinNoise(i * 0.9f, 1.3f);
                bool bare = placed % 4 == 3;      // about one tree in four is dead and bare
                var tree = new GameObject((bare ? "DeadTree_" : "Tree_") + placed); tree.transform.SetParent(root.transform, false);
                tree.transform.position = new Vector3(x, y - 0.1f, z);
                if (bare)
                {
                    tree.transform.localScale = Vector3.one * (0.9f + size * 0.5f); tree.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                    tree.AddComponent<MeshFilter>().sharedMesh = dead; tree.AddComponent<MeshRenderer>().sharedMaterial = BareMaterial;
                }
                else
                {
                    int k = (i + placed) % art.Length; Sprite sp = sprites[k];
                    float h = (4.5f + 3.2f * size) * (k == 1 ? 0.95f : 1f), w = sp != null ? h * sp.rect.width / sp.rect.height : h * 0.9f;
                    tree.transform.localScale = new Vector3(w, h, 1f);
                    tree.AddComponent<MeshFilter>().sharedMesh = quad; tree.AddComponent<MeshRenderer>().sharedMaterial = mats[k];
                    _billboardCount++;
                }
                Trees.Add(tree.transform); _treeYaw.Add(i * 47f); placed++;
            }
        }

        private void BuildBanners()
        {
            BannerMaterial = MakeSway(new Color(0.72f, 0.14f, 0.16f), 1f, 2.2f, 0.45f);
            Material pole = Lit(new Color(0.3f, 0.22f, 0.15f), 0.05f);
            var cloth = new Mesh(); var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            const int rows = 6; for (int r = 0; r <= rows; r++) { float y = 2.2f * (1f - r / (float)rows); v.Add(new Vector3(0f, y, 0f)); v.Add(new Vector3(0.9f, y, 0f)); uv.Add(new Vector2(0f, r / (float)rows)); uv.Add(new Vector2(1f, r / (float)rows)); }
            for (int r = 0; r < rows; r++) { int a = r * 2; t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a + 2); }      // both faces
            cloth.SetVertices(v); cloth.SetUVs(0, uv); cloth.SetTriangles(t, 0); { var nrm = new Vector3[v.Count]; for (int ni = 0; ni < nrm.Length; ni++) nrm[ni] = new Vector3(0f, 0f, -1f); cloth.SetNormals(nrm); } _clothMesh = cloth; _owned.Add(cloth);
            Vector2[] spots = { new Vector2(-4.2f, -1.2f), new Vector2(4.4f, -1.2f), new Vector2(-9f, -9f), new Vector2(9f, 5f) };
            var root = new GameObject("Banners"); root.transform.SetParent(transform, false);
            for (int i = 0; i < spots.Length; i++)
            {
                float y = TerrainHeight(spots[i].x, spots[i].y);
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); p.name = "Pole_" + i; p.transform.SetParent(root.transform, false); DestroyImmediate(p.GetComponent<Collider>());
                p.transform.position = new Vector3(spots[i].x, y + 1.3f, spots[i].y); p.transform.localScale = new Vector3(0.12f, 1.3f, 0.12f); p.GetComponent<MeshRenderer>().sharedMaterial = pole;
                var b = new GameObject("Banner_" + i); b.transform.SetParent(root.transform, false); b.transform.position = new Vector3(spots[i].x, y + 0.45f, spots[i].y);
                b.AddComponent<MeshFilter>().sharedMesh = cloth; b.AddComponent<MeshRenderer>().sharedMaterial = BannerMaterial; Banners.Add(b.transform);
            }
        }

        // ------------------------------------------------------------------ torches and smoke
        private void BuildTorches()
        {
            Vector2[] spots = { new Vector2(-3.5f, -9f), new Vector2(3.5f, -9f), new Vector2(-5.5f, 2f), new Vector2(5.5f, 2f) };
            Material pole = Lit(new Color(0.28f, 0.2f, 0.14f), 0.05f), flame = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse")); _owned.Add(flame);
            flame.color = new Color(1f, 0.62f, 0.2f); if (flame.HasProperty("_EmissionColor")) { flame.EnableKeyword("_EMISSION"); flame.SetColor("_EmissionColor", new Color(2.2f, 1.1f, 0.3f)); }
            var root = new GameObject("Torches"); root.transform.SetParent(transform, false);
            for (int i = 0; i < spots.Length; i++)
            {
                float y = TerrainHeight(spots[i].x, spots[i].y);
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); p.transform.SetParent(root.transform, false); DestroyImmediate(p.GetComponent<Collider>());
                p.transform.position = new Vector3(spots[i].x, y + 0.9f, spots[i].y); p.transform.localScale = new Vector3(0.1f, 0.9f, 0.1f); p.GetComponent<MeshRenderer>().sharedMaterial = pole;
                var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); f.name = "Flame_" + i; f.transform.SetParent(root.transform, false); DestroyImmediate(f.GetComponent<Collider>());
                f.transform.position = new Vector3(spots[i].x, y + 1.95f, spots[i].y); f.transform.localScale = new Vector3(0.28f, 0.42f, 0.28f);
                var fr = f.GetComponent<MeshRenderer>(); fr.sharedMaterial = flame; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Flames.Add(f.transform);
                var lg = new GameObject("TorchLight_" + i); lg.transform.SetParent(root.transform, false); lg.transform.position = f.transform.position + Vector3.up * 0.2f;
                Light l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.26f); l.range = 8f; l.intensity = 1.5f; l.shadows = LightShadows.None; Torches.Add(l);
            }
        }

        private void BuildSmoke()
        {
            var go = new GameObject("BarracksSmoke"); go.transform.SetParent(_chimney != null ? _chimney : transform, false);
            go.transform.position = (_chimney != null ? _chimney.position : Vector3.zero) + Vector3.up * 0.6f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            Smoke = go.AddComponent<ParticleSystem>();
            Smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = Smoke.main; main.loop = true; main.playOnAwake = false; main.startLifetime = 4f; main.startSpeed = 0.9f; main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startColor = new Color(0.82f, 0.82f, 0.85f, 0.6f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = DeviceTiers.BattleParticleCap(120, DeviceTiers.Current);
            var em = Smoke.emission; em.rateOverTime = 14f;
            var sh = Smoke.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 0.12f;
            var sz = Smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.4f)));
            var vel = Smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 0.5f; vel.y = 0f; vel.z = 0f;
            var col = Smoke.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.74f), 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Billboard; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")); Texture2D dot = SoftDot(64); _owned.Add(dot); _owned.Add(mat); mat.mainTexture = dot; pr.sharedMaterial = mat;
            Smoke.Play(true);
        }

        private static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy); float a = Mathf.Clamp01(1f - d); tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a)); }
            tex.Apply(); return tex;
        }

        // ------------------------------------------------------------------ sun shafts
        private static Texture2D SoftBeam(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h, a = Mathf.Exp(-dx * dx * 4.5f) * Mathf.SmoothStep(0f, 1f, Mathf.Min(v * 3f, (1f - v) * 1.6f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply(); return tex;
        }

        /// <summary>CR-472: scale of the light-shaft alpha (1 = the pilot scene; the Home diorama raises it).</summary>
        public float ShaftGain = 1f;

        private void BuildShafts()
        {
            Shader sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null || Sun == null) return;
            ShaftMaterial = new Material(sh); _owned.Add(ShaftMaterial);
            Texture2D beam = SoftBeam(64, 128); _owned.Add(beam); ShaftMaterial.mainTexture = beam;
            if (ShaftMaterial.HasProperty("_TintColor")) ShaftMaterial.SetColor("_TintColor", new Color(1f, 0.82f, 0.55f, 0.1f)); else ShaftMaterial.color = new Color(1f, 0.82f, 0.55f, 0.1f);
            Mesh quad = BillboardQuad(); _owned.Add(quad);
            var root = new GameObject("SunShafts"); root.transform.SetParent(transform, false);
            int made = 0;
            for (int i = 0; i < Trees.Count && made < 6; i += 5)
            {
                var go = new GameObject("Shaft_" + made); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = ShaftMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                go.transform.position = Trees[i].position; go.transform.localScale = new Vector3(2.6f, 17f, 1f);
                Shafts.Add(go.transform); made++;
            }
        }

        // ------------------------------------------------------------------ HUD: icons, numbers and shadowed text only
        private Text HudText(Transform parent, string name, string text, int size, TextAnchor anchor, Vector2 anchorPos, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = anchorPos; rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            Text t = go.GetComponent<Text>(); t.font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
            t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = new Color(0.97f, 0.93f, 0.8f); t.text = text; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.95f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private void BuildHud()
        {
            var go = new GameObject("PilotHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); go.transform.SetParent(transform, false);
            Hud = go.GetComponent<Canvas>(); Hud.renderMode = RenderMode.ScreenSpaceCamera; Hud.worldCamera = Cam; Hud.planeDistance = 1f; Hud.sortingOrder = 10;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            HudText(go.transform, "Title", "EMPIRE 3D PILOT", 32, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(48f, -44f), new Vector2(600f, 48f));
            HudText(go.transform, "Hint", "Drag to pan  -  pinch or scroll to zoom", 24, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(48f, 44f), new Vector2(800f, 36f));
            var back = HudText(go.transform, "BackText", "BACK", 32, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-48f, -44f), new Vector2(200f, 48f));
            back.raycastTarget = true; var bb = back.gameObject.AddComponent<Button>(); bb.targetGraphic = back; bb.transition = Selectable.Transition.None; bb.onClick.AddListener(Close);
            // resources: the icon and the number, nothing behind them
            PlayerProfile p = MyriadOfDragons.Data.SaveManager.SaveData;
            string[] labels = { "Gold", "Gems", "Materials" }; string[] values = { p != null ? WalletFormat.Number(p.gold) : "0", p != null ? WalletFormat.Number(p.gems) : "0", p != null ? WalletFormat.Number(p.constructionMaterials) : "0" };
            for (int i = 0; i < 3; i++)
            {
                float x = -560f + i * 200f;
                Sprite ic = CurrencyIcons.ForLabel(labels[i], 48f);
                var ig = new GameObject("Icon_" + labels[i], typeof(RectTransform), typeof(Image)); ig.transform.SetParent(go.transform, false);
                var ir = (RectTransform)ig.transform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(1f, 1f); ir.anchoredPosition = new Vector2(x - 150f, -44f); ir.sizeDelta = new Vector2(44f, 44f);
                Image im = ig.GetComponent<Image>(); im.sprite = ic; im.preserveAspect = true; im.raycastTarget = false; im.enabled = ic != null;
                HudText(go.transform, "Value_" + labels[i], values[i], 30, TextAnchor.MiddleLeft, new Vector2(1f, 1f), new Vector2(x - 96f + 100f, -44f), new Vector2(150f, 44f));
            }
        }

        // ------------------------------------------------------------------ animation (driven by one clock so a capture can show three moments)
        public void SetTimeForTests(float seconds) { TimeSeconds = seconds; _clockSet = true; ApplyAnimation(seconds); if (Smoke != null) Smoke.Simulate(seconds, true, true); SimulateLife(seconds); }
        private bool _clockSet;
        private bool[] _treeBillboard;

        private void ApplyAnimation(float t)
        {
            ApplyLife(t);
            if (HomeMode) { ApplyHomeTags(); ApplyHomeLod(); }
            TickHomeWalkers(Time.deltaTime);      // CR-487
            if (_homeWeather != null) _homeWeather.Tick(Time.unscaledDeltaTime, MotionPolicy.ReduceMotion, new Rect(0f, 0f, 1920f, 1080f));      // CR-475
            if (SwayMaterial != null && SwayMaterial.HasProperty("_PilotTime")) SwayMaterial.SetFloat("_PilotTime", t);
            if (BannerMaterial != null && BannerMaterial.HasProperty("_PilotTime")) BannerMaterial.SetFloat("_PilotTime", t);
            for (int di = 0; di < _swayDress.Count; di++) if (_swayDress[di] != null) _swayDress[di].SetFloat("_PilotTime", t);      // CR-472: the pines and banners of the diorama sway too
            if (WaterMaterial != null && WaterMaterial.HasProperty("_BumpMap")) WaterMaterial.SetTextureOffset("_BumpMap", new Vector2(t * 0.035f, t * 0.021f));
            for (int i = 0; i < Torches.Count; i++)
            {
                float n = Mathf.PerlinNoise(t * 7f + i * 13f, i * 3.1f), k = MotionPolicy.ReduceMotion ? 1f : 0.78f + 0.4f * n;
                Torches[i].intensity = 1.5f * k; if (i < Flames.Count) Flames[i].localScale = new Vector3(0.28f, 0.42f * (0.85f + 0.3f * n), 0.28f);
            }
            foreach (TextMesh l in Labels) if (l != null && Cam != null) l.transform.rotation = Quaternion.LookRotation(l.transform.position - Cam.transform.position);      // labels face the camera
            if (Cam != null)
            {
                if (_treeBillboard == null || _treeBillboard.Length != Trees.Count)      // CR-409: Transform.name allocates a string on every read: decided once, not per tree per frame
                {
                    _treeBillboard = new bool[Trees.Count];
                    for (int i = 0; i < Trees.Count; i++) _treeBillboard[i] = Trees[i] != null && !Trees[i].name.StartsWith("DeadTree");
                }
                for (int i = 0; i < Trees.Count; i++)
                {
                    Transform tr = Trees[i]; if (tr == null || !_treeBillboard[i]) continue;
                    Vector3 away = tr.position - Cam.transform.position; away.y = 0f;
                    if (away.sqrMagnitude > 0.0001f) tr.rotation = Quaternion.LookRotation(away);      // a billboard turns to face the camera (yaw only)
                }
                if (Sun != null)
                    for (int i = 0; i < Shafts.Count; i++)
                    {
                        Transform sf = Shafts[i]; if (sf == null) continue;
                        Vector3 along = -Sun.transform.forward, toCam = Cam.transform.position - sf.position;
                        sf.rotation = Quaternion.LookRotation(-toCam.normalized, along);
                    }
            }
            if (ShaftMaterial != null)
            {
                float a = (MotionPolicy.ReduceMotion ? 0.1f : 0.075f + 0.045f * Mathf.Sin(t * 0.45f)) * ShaftGain;
                if (ShaftMaterial.HasProperty("_TintColor")) ShaftMaterial.SetColor("_TintColor", new Color(1f, 0.82f, 0.55f, a)); else ShaftMaterial.color = new Color(1f, 0.82f, 0.55f, a);
            }
        }

        private void Update()
        {
            if (!_clockSet) TimeSeconds += Time.unscaledDeltaTime;
            ApplyAnimation(_clockSet ? TimeSeconds : TimeSeconds);
            ReadInput(Time.unscaledDeltaTime);
            float swayDt = Time.unscaledDeltaTime;
            if (HomeMode && SwayMetres > 0f && !_dragging) { _swayT += swayDt; _swayAmount = Mathf.MoveTowards(_swayAmount, 1f, swayDt * 0.5f); }
            else _swayAmount = Mathf.MoveTowards(_swayAmount, 0f, swayDt * 2f);
            Tick(Time.unscaledDeltaTime);
        }

        // ------------------------------------------------------------------ camera: drag to pan, pinch / scroll to zoom, with inertia
        /// <summary>Pan by a screen drag (pixels): the ground follows the finger. Records the velocity for the inertia.</summary>
        public void PanBy(Vector2 screenDeltaPx, float dt)
        {
            float u = Distance * 2f * Mathf.Tan(ViewFov * 0.5f * Mathf.Deg2Rad) / (Screen.height > 0 ? Screen.height : 1080f);
            ViewAxes(out Vector2 right, out Vector2 forward);      // CR-426: the axes follow the orbit
            Vector2 world = right * (-screenDeltaPx.x * u) + forward * (-screenDeltaPx.y * u / Mathf.Sin(ViewPitch * Mathf.Deg2Rad));
            Target = PilotCameraMath.ClampTarget(Target + world); if (dt > 0f) _velocity = world / dt; ApplyCamera();
        }

        public void ZoomBy(float delta) { _zoomGoal = Mathf.Clamp(_zoomGoal - delta, ViewMinDistance, ViewMaxDistance); }
        /// <summary>P1322: snaps the Home camera to the three approved zoom stops without changing its fixed rotation.</summary>
        public void SetHomeZoomLevel(int level)
        {
            if (!HomeMode) return;
            float scale = EmpireWorldCameraMath.ZoomLevels[Mathf.Clamp(level, 0, EmpireWorldCameraMath.ZoomLevels.Length - 1)];
            _zoomGoal = Mathf.Lerp(ViewMaxDistance, ViewMinDistance, (scale - EmpireWorldCameraMath.ZoomOut) / (EmpireWorldCameraMath.ZoomIn - EmpireWorldCameraMath.ZoomOut));
        }
        /// <summary>P1322: centres a world point with a 0.4 s ease; Reduced Motion applies the target immediately.</summary>
        public void GlideHomeTo(Vector2 worldPoint)
        {
            if (!HomeMode) return;
            if (_homeGlideRoutine != null) StopCoroutine(_homeGlideRoutine);
            _homeGlideRoutine = StartCoroutine(GlideHomeRoutine(worldPoint));
        }
        private Coroutine _homeGlideRoutine;
        private System.Collections.IEnumerator GlideHomeRoutine(Vector2 worldPoint)
        {
            Vector2 from = Target, to = PilotCameraMath.ClampTarget(worldPoint);
            float elapsed = 0f, duration = MotionPolicy.ReduceMotion ? 0f : 0.4f;
            while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; Target = Vector2.LerpUnclamped(from, to, elapsed / duration * (2f - elapsed / duration)); ApplyCamera(); yield return null; }
            Target = to; ApplyCamera(); _homeGlideRoutine = null;
        }
        public void Release() { _dragging = false; }

        /// <summary>One frame of inertia and zoom smoothing (no input): the part EditMode can test.</summary>
        public void Tick(float dt)
        {
            if (!_dragging)
            {
                if (_velocity.sqrMagnitude > 0.0004f) { Target = PilotCameraMath.ClampTarget(Target + _velocity * dt); _velocity = PilotCameraMath.InertiaStep(_velocity, dt); }
                else _velocity = Vector2.zero;
            }
            Distance = Mathf.Lerp(Distance, _zoomGoal, 1f - Mathf.Exp(-8f * dt));
            ApplyCamera();
        }
        public Vector2 VelocityForTests => _velocity;
        public float ZoomGoalForTests => _zoomGoal;

        private void ReadInput(float dt)
        {
            if (Input.touchSupported && Input.touchCount > 0)
            {
                if (Input.touchCount == 1) { Touch t = Input.GetTouch(0); if (HomeMode && t.phase == TouchPhase.Began) HomePress(t.position, PointerOverUi()); else if (HomeMode && (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)) HomeRelease(t.position); if (t.phase == TouchPhase.Began) _dragging = !(HomeMode && _pressOverUi); else if (t.phase == TouchPhase.Moved) PanBy(t.deltaPosition, Mathf.Max(0.001f, t.deltaTime)); else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _dragging = false; }
                else if (Input.touchCount >= 2)
                {
                    _dragging = true; float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                    if (_lastPinch > 0f) ZoomBy((d - _lastPinch) * 0.04f); _lastPinch = d;
                    Vector2 cen = (Input.GetTouch(0).position + Input.GetTouch(1).position) * 0.5f;      // CR-426: a two-finger drag orbits
                    if (_dioramaCam && _hasCentroid) OrbitBy((cen.x - _lastCentroid.x) * 0.04f, -(cen.y - _lastCentroid.y) * 0.02f);
                    _lastCentroid = cen; _hasCentroid = true;
                }
                if (Input.touchCount < 2) { _lastPinch = 0f; _hasCentroid = false; }
                return;
            }
            Vector2 m = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) { bool overUi = HomeMode && PointerOverUi(); if (HomeMode) HomePress(m, overUi); _dragging = !overUi; _lastMouse = m; }      // CR-406: a press on the Home chrome never pans
            else if (Input.GetMouseButton(0) && _dragging) { PanBy(m - _lastMouse, dt); _lastMouse = m; }
            else if (Input.GetMouseButtonUp(0)) { _dragging = false; if (HomeMode) HomeRelease(m); }
            if (_dioramaCam)      // CR-426: right drag or Q / E orbits; the orbit is clamped, so the ground edge never shows
            {
                if (Input.GetMouseButton(1)) { Vector2 dm = m - _lastMouseOrbit; OrbitBy(dm.x * 0.12f, -dm.y * 0.06f); }
                _lastMouseOrbit = m;
                if (Input.GetKey(KeyCode.Q)) OrbitBy(-40f * dt, 0f); if (Input.GetKey(KeyCode.E)) OrbitBy(40f * dt, 0f);
            }
            float scroll = Input.mouseScrollDelta.y; if (Mathf.Abs(scroll) > 0.01f) ZoomBy(scroll * (_dioramaCam ? 1.2f : 2.5f));
        }

        // ------------------------------------------------------------------ capture hook (MockProofCapture style)
        /// <summary>Renders the pilot (world and HUD) at 1920x1080 into a PNG at <paramref name="path"/>. Returns false when nothing could be rendered.</summary>
        public bool RenderPng(string path)
        {
            if (Cam == null) return false;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prev = RenderTexture.active, oldTarget = Cam.targetTexture;
            try
            {
                Cam.targetTexture = rt; Canvas.ForceUpdateCanvases(); Cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, tex.EncodeToPNG()); DestroyImmediate(tex);
                return true;
            }
            finally { Cam.targetTexture = oldTarget; RenderTexture.active = prev; rt.Release(); DestroyImmediate(rt); }
        }
    }

    /// <summary>CR-386: the mood grade as an image effect. [ImageEffectOpaque]: it runs after the opaque scene and before the transparent pass, so the HUD canvas is drawn on top, ungraded.</summary>
    public sealed class PilotGrade : MonoBehaviour
    {
        public Material Material;
        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (Material == null) Graphics.Blit(source, destination); else Graphics.Blit(source, destination, Material);
        }
    }

    /// <summary>The debug route: launch the player with <c>-empire3d</c> and the pilot opens over whatever is running (Back closes it).</summary>
    public static class EmpireWorldPilotLauncher
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Auto()
        {
            #if UNITY_EDITOR || DEVELOPMENT_BUILD || MOD_PILOT3D      // CR-402: in a release build -empire3d does nothing
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-empire3d" || a == "-empire3dlit") { EmpireWorldPilot.LitSprites = a == "-empire3dlit"; EmpireWorldPilot.Open(); return; }
#endif
        }
    }
}
