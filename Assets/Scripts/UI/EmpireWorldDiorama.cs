using System.Collections.Generic;
using MyriadOfDragons.Empire;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-455: the numbers of the Home 3D look pass in one place (relationships are tested, not magnitudes).</summary>
    public static class DioramaLook
    {
        public const float ShadowStrength = 0.8f, ShadowBias = 0.08f, ShadowNormalBias = 0.6f, BlobSpread = 1.3f, FogDensity = 0.0034f;
        public static readonly Color BlobColour = new Color(0.03f, 0.04f, 0.07f, 0.22f);
        // CR-472 (1): the light of the Home against the approved mock: a warm key on the buildings, a cooler fill, a lighter haze, light shafts
        public static readonly Color KeyColour = new Color(1f, 0.88f, 0.68f), SkyFill = new Color(0.28f, 0.34f, 0.44f), EquatorFill = new Color(0.30f, 0.30f, 0.34f), GroundBounce = new Color(0.30f, 0.26f, 0.22f);      // CR-482: ambient channels <= MaxAmbientChannel so a light albedo is not clipped
        public static readonly Color FogColour = new Color(0.46f, 0.50f, 0.58f), SkyTint = new Color(1.25f, 1.20f, 1.12f), GradeHighlight = new Color(1.0f, 0.97f, 0.9f, 1f), GradeShadow = new Color(0.94f, 0.98f, 1.06f, 1f);
        // CR-472 (2): fewer and better trees: pines from the Props3D sprites with the soft leaf edge
        public const int TreesHigh = 28, TreesMid = 16, RocksHigh = 14, RocksMid = 8;
        public const float PineMinHeight = 7.5f, PineExtraHeight = 3.5f;
        public static readonly Color PineTint = new Color(0.96f, 0.98f, 0.94f);
        /// <summary>CR-507: the ground shader's tint. The old neutral (0.82, 0.80, 0.78) under the warm key read as bright yellow grass; a cool, darker tint keeps the grass and earth textures but sits in the dusk palette of the fog and sky.</summary>
        public static readonly Color GroundTint = new Color(0.38f, 0.39f, 0.43f, 1f);      // P2363: was (0.50, 0.55, 0.62): the grass read as flat bright green
        /// <summary>K-5: the painted home ground (unlit, no haze) is multiplied by this in the diorama so it sits in the same dusk palette as the ground shader around it (the shader tints by <see cref="GroundTint"/> and the haze).</summary>
        public static readonly Color PaintedGroundTint = new Color(0.74f, 0.79f, 0.88f, 1f);
        public static readonly string[] TreeMix = { "pine_1", "pine_2", "pine_3", "pine_1", "pine_3", "TreeDead" };
        // CR-472 (3): paving between the buildings (castle - barracks - gate) and a livelier ground
        public static readonly int[][] PathLinks = { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 0, 2 } };
        public const float PavingWidth = 1.5f, PavingStep = 1.9f, PavingGap = 0.6f, PavingLift = 0.04f; public const int PavingMaxTiles = 90;
        public static readonly Color PavingTint = new Color(0.92f, 0.9f, 0.86f);
        // CR-472 (5): torches and banners at the buildings
        public const float TorchHeight = 2.6f, BannerHeight = 3.4f, TorchFront = 0.85f, TorchSide = 0.7f, TorchRange = 7f, TorchIntensity = 1.4f;
        public static readonly Color FireColour = new Color(1f, 0.62f, 0.28f);
        /// <summary>The lights a tier may afford (Low has no diorama).</summary>
        public static int TorchLights(DeviceTier tier) => tier == DeviceTier.High ? 6 : tier == DeviceTier.Mid ? 2 : 0;
        /// <summary>A flicker factor of a torch light at a time: 0.75 to 1.25 around 1, a different rhythm per torch.</summary>
        public static float Flicker(float time, float phase) => 0.75f + 0.5f * Mathf.PerlinNoise(time * 7f + phase, phase * 0.37f);
        /// <summary>CR-482: the exposure caps (the RC6 Home had white buildings: a 1.35 key plus a 0.5 to 0.7 ambient clipped the light stone).</summary>
        public const float MaxKeyIntensity = 1.1f, MaxAmbientChannel = 0.55f, MaxGradeHighlight = 1.02f;
        /// <summary>CR-482 addendum: the worst-case sum on a white albedo: the key straight on, the brightest ambient channel and one window light at full dusk. The grade can bring back this much; above it the stone clips.</summary>
        public const float MaxSummedLight = 1.8f;
        public static float SummedLightWorstCase(float windowLightPeak)
        {
            float key = KeyIntensity * Mathf.Max(KeyColour.r, Mathf.Max(KeyColour.g, KeyColour.b));
            float amb = 0f; foreach (Color c in new[] { SkyFill, EquatorFill, GroundBounce }) amb = Mathf.Max(amb, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            return key + amb + Mathf.Max(0f, windowLightPeak);
        }
        public static bool ExposureWithinCaps()
        {
            foreach (Color c in new[] { SkyFill, EquatorFill, GroundBounce }) if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > MaxAmbientChannel) return false;
            return KeyIntensity <= MaxKeyIntensity && Mathf.Max(GradeHighlight.r, Mathf.Max(GradeHighlight.g, GradeHighlight.b)) <= MaxGradeHighlight;
        }
        public const float KeyIntensity = 1.0f, KeySunPitch = 36f, GradeSaturation = 1.08f, ShaftGain = 1.6f;
        /// <summary>Lowest leaf alpha that is drawn: just above zero when MSAA gives antialiased coverage, the sharpened edge centre when it does not.</summary>
        public static float ClipLow(int msaaSamples) => msaaSamples >= 2 ? 0.02f : 0.5f;
        /// <summary>The share of the ground colour that survives the exp2 haze at a distance (what the ground shader computes).</summary>
        public static float FogKeep(float distance, float density = FogDensity) { float e = density * distance; return Mathf.Exp(-e * e); }
    }

    /// <summary>CR-455: the Home building level tag: the existing plate and medallion art, a readable number.</summary>
    public static class HomeTagLook
    {
        public const string PlateResource = "UI/EmpireStatesKit/ES_BuildingPlate_Idle_Empty_FromHUD", BadgeResource = "UI/EmpireBuildingSheet3DV1/pieces/Badge_Level";
        public const int FontSize = 26;      // CR-472: two lines (the name, then the level) on a plate of the building-plate proportions (139 x 45 art)
        /// <summary>CR-507: the text is fitted inside the plate: 12 px clear of the plate edge on each side, best-fit down to a 16 px floor (a name like TRAINING GROUNDS is wider than the plate at the full size).</summary>
        public const float TextPad = 12f; public const int MinFontSize = 16;
        public static Vector2 TextSize => new Vector2(PlateSize.x - 2f * TextPad, PlateSize.y - 2f * TextPad);
        public const float BadgeSize = 62f, BadgeInset = 8f;
        public static readonly Vector2 PlateSize = new Vector2(216f, 72f);
        /// <summary>The tag text: the building name in capitals, then "Lv n".</summary>
        public static string Text(EmpireBuildingKind kind, int level) => EmpireInterlockRules.DisplayName(kind).ToUpperInvariant() + "\n" + "Lv " + Mathf.Max(1, level);
        public static readonly Color TextColour = new Color(1f, 0.96f, 0.82f, 1f);
    }

    /// <summary>
    /// CR-426: the 3D Home as a real DIORAMA (Mid and High tiers; Low keeps the sprite Home). No 2D backdrop stands behind the scene: the ground is one world-space surface (the seamless Grass / DryEarth / Rocky
    /// textures, two scales each, noise-blended, with CloudShadow drifting over it) that reaches far past anything the camera can see; the sky is a dome at infinity (SkyDusk); the horizon mountains are a far 3D
    /// ring standing in the world; the castle, Barracks and Gate stand on the ground with contact shadows; props from the GLB set (Well, wagon, stall, banners, trees, rocks) stand around them. The camera is a
    /// perspective camera that pans (drag), orbits within a safe range (right drag or Q / E; two-finger drag on touch) and sways a few degrees when idle, so a camera move changes the real angle between the buildings and
    /// the parallax comes from depth. Layers still 2D: the HUD canvas and the building level tags (screen-space UI), the blob shadow quads under props (3D quads, not pictures).
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        /// <summary>Master switch (tests and the sprite fallback can turn the diorama off).</summary>
        public static bool DioramaEnabled = true;
        public const float DioramaFov = 50f, DioramaPitch = 50f, DioramaPitchMin = 50f, DioramaPitchMax = 50f, DioramaMinDistance = 28f, DioramaMaxDistance = 50f, DioramaDefaultDistance = 40f;
        public const float OrbitMax = 0f, DioramaSwayYaw = 0f, DioramaSwayPitch = 0f, DioramaSwayShift = 0f;      // FR-GUILD-1: fixed oblique diorama; no orbit or idle camera drift
        public const float GroundHalf = 900f;

        /// <summary>The camera orbit away from the base yaw (degrees, clamped to +/- <see cref="OrbitMax"/>) and the pitch offset from <see cref="DioramaPitch"/>.</summary>
        public float OrbitYaw, OrbitPitch;
        private bool _dioramaCam;
        private Vector2 _lastCentroid; private bool _hasCentroid;
        private Transform _skyDome;

        /// <summary>True when this scene is the Home on a Mid or High tier with the diorama on.</summary>
        public bool Diorama { get { return HomeMode && DioramaEnabled && DeviceTiers.Current != DeviceTier.Low; } }
        public bool DioramaCameraActive => _dioramaCam;

        public void OrbitBy(float yawDegrees, float pitchDegrees)
        {
            OrbitYaw = Mathf.Clamp(OrbitYaw + yawDegrees, -OrbitMax, OrbitMax);
            OrbitPitch = Mathf.Clamp(OrbitPitch + pitchDegrees, DioramaPitchMin - DioramaPitch, DioramaPitchMax - DioramaPitch);
            ApplyCamera();
        }

        /// <summary>The current view yaw (base + orbit), degrees.</summary>
        public float ViewYaw => PilotCameraMath.YawDegrees + (_dioramaCam ? OrbitYaw : 0f);

        private void ApplyDioramaCamera()
        {
            float s = _swayAmount, t = _swayT, a = Mathf.Sin(t * 0.31f), b = Mathf.Sin(t * 0.23f + 1f);
            float yaw = PilotCameraMath.YawDegrees + OrbitYaw + a * DioramaSwayYaw * s;
            float pitch = Mathf.Clamp(DioramaPitch + OrbitPitch, DioramaPitchMin, DioramaPitchMax) + b * DioramaSwayPitch * s;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = new Vector3(Target.x, TerrainHeight(Target.x, Target.y) * 0.4f + 2f, Target.y);
            Cam.transform.rotation = rot;
            Cam.transform.position = focus - rot * Vector3.forward * Distance + rot * Vector3.right * (a * DioramaSwayShift * s);
            if (_skyDome != null) _skyDome.position = Cam.transform.position;      // the dome is at infinity: it never slides against the world
        }

        /// <summary>The ground axes (screen-right and screen-forward on the ground, unit XZ) of the CURRENT view yaw.</summary>
        private void ViewAxes(out Vector2 right, out Vector2 forward)
        {
            float y = ViewYaw * Mathf.Deg2Rad;
            right = new Vector2(Mathf.Cos(y), -Mathf.Sin(y)); forward = new Vector2(Mathf.Sin(y), Mathf.Cos(y));
        }

        private float ViewFov => _dioramaCam ? DioramaFov : PilotCameraMath.Fov;
        private float ViewPitch => _dioramaCam ? Mathf.Clamp(DioramaPitch + OrbitPitch, DioramaPitchMin, DioramaPitchMax) : PilotCameraMath.PitchDegrees;
        private float ViewMinDistance => _dioramaCam ? DioramaMinDistance : PilotCameraMath.MinDistance;
        private float ViewMaxDistance => _dioramaCam ? DioramaMaxDistance : PilotCameraMath.MaxDistance;

        // ------------------------------------------------------------------ the build
        private Material _groundMat;

        private void BuildDiorama()
        {
            _dioramaCam = true; Cam.fieldOfView = DioramaFov; Cam.farClipPlane = 1400f;
            Distance = _zoomGoal = DioramaDefaultDistance;
            if (_hasHomeBounds)
            {
                Bounds all = _homeBounds;      // K-5: all the placed buildings (11), not only the models
                Target = PilotCameraMath.ClampTarget(new Vector2(all.center.x, all.center.z));
                Distance = _zoomGoal = Mathf.Clamp(Mathf.Max(all.size.x, all.size.z) * 0.85f + 8f, DioramaMinDistance, DioramaMaxDistance);      // open on every building of the Home
            }
            // atmosphere: a light haze so the ground meets the mountains and the sky at one colour
            RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = DioramaLook.FogDensity; RenderSettings.fogColor = DioramaLook.FogColour;      // CR-441: also set in BuildDioramaLight
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = RenderSettings.fogColor;

            Texture2D grass = Load("Diorama/Ground_Grass"), dry = Load("Diorama/Ground_DryEarth"), rock = Load("Diorama/Ground_Rocky"), cloud = Load("Diorama/CloudShadow");
            Shader gs = Shader.Find("MyriadOfDragons/DioramaGround");
            if (gs != null && grass != null && dry != null && rock != null)
            {
                _groundMat = new Material(gs); _owned.Add(_groundMat);
                if (_groundMat.HasProperty("_Tint")) _groundMat.SetColor("_Tint", DioramaLook.GroundTint);      // CR-507: dusk palette
                _groundMat.SetTexture("_Grass", grass); _groundMat.SetTexture("_Dry", dry); _groundMat.SetTexture("_Rock", rock);
                if (cloud != null) _groundMat.SetTexture("_Cloud", cloud);
                if (TerrainFilter != null) { MeshRenderer tr = TerrainFilter.GetComponent<MeshRenderer>(); if (tr != null) tr.sharedMaterial = _groundMat; }
                BuildFarGround();
            }
            BuildSkyDome(); BuildMountains();
            ApplyCamera();
            BuildDioramaLight();
            BuildDioramaProps();
            ApplyCamera();
        }

        /// <summary>CR-441: a neutral warm key light and a neutral ambient for the diorama (the pilot's orange sun and cool dusk ambient made the whole scene orange); the haze is a soft blue-grey that the sky and the mountains share.</summary>
        private void BuildDioramaLight()
        {
            if (Sun != null) { Sun.color = DioramaLook.KeyColour; Sun.intensity = DioramaLook.KeyIntensity; Sun.transform.rotation = Quaternion.Euler(DioramaLook.KeySunPitch, -32f, 0f); Sun.shadows = DeviceTiers.RealShadows(DeviceTiers.Current) ? LightShadows.Soft : LightShadows.None; Sun.shadowStrength = DioramaLook.ShadowStrength; Sun.shadowBias = DioramaLook.ShadowBias; Sun.shadowNormalBias = DioramaLook.ShadowNormalBias; }      // CR-455: shadows at 0.95 read as black cut-outs
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = DioramaLook.SkyFill; RenderSettings.ambientEquatorColor = DioramaLook.EquatorFill; RenderSettings.ambientGroundColor = DioramaLook.GroundBounce;
            RenderSettings.fog = DeviceTiers.FogNow; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = DioramaLook.FogDensity; RenderSettings.fogColor = DioramaLook.FogColour;      // CR-1605: no fog on Lite
            Cam.backgroundColor = RenderSettings.fogColor;
            ShaftGain = DioramaLook.ShaftGain;      // CR-472: the light shafts read stronger
            if (Grade != null && Grade.Material != null)
            {
                if (Grade.Material.HasProperty("_HighlightTint")) Grade.Material.SetColor("_HighlightTint", DioramaLook.GradeHighlight);
                if (Grade.Material.HasProperty("_ShadowTint")) Grade.Material.SetColor("_ShadowTint", DioramaLook.GradeShadow);
                if (Grade.Material.HasProperty("_Saturation")) Grade.Material.SetFloat("_Saturation", DioramaLook.GradeSaturation);
            }
        }

        private static Texture2D Load(string resource)
        {
            Texture2D t = Resources.Load<Texture2D>(resource);
            if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4; }
            return t;
        }

        /// <summary>Flat ground (y = 0, where the terrain patch fades to 0 at its edge) from the patch edge out to <see cref="GroundHalf"/>: four rectangles of one mesh, so the camera can never see where the ground ends.</summary>
        private void BuildFarGround()
        {
            float p = PatchSize * 0.5f, R = GroundHalf;
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Rect(float x0, float z0, float x1, float z1)
            {
                int i = verts.Count; verts.Add(new Vector3(x0, 0f, z0)); verts.Add(new Vector3(x0, 0f, z1)); verts.Add(new Vector3(x1, 0f, z1)); verts.Add(new Vector3(x1, 0f, z0));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            Rect(-R, -R, -p, R); Rect(p, -R, R, R); Rect(-p, -R, p, -p); Rect(-p, p, p, R);
            var mesh = new Mesh { name = "DioramaFarGround" }; mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count]; for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up; mesh.normals = normals; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject("FarGround"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _groundMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
        }

        private void BuildSkyDome()
        {
            Shader ss = Shader.Find("MyriadOfDragons/DioramaSky"); Texture2D sky = Load("Diorama/SkyDusk");
            if (ss == null || sky == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "SkyDome"; go.transform.SetParent(transform, false);
            DestroyImmediate(go.GetComponent<Collider>()); go.transform.localScale = Vector3.one * 1000f; _skyDome = go.transform;
            var m = new Material(ss); _owned.Add(m); m.mainTexture = sky; m.SetColor("_Tint", DioramaLook.SkyTint);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// <summary>The horizon range: an open cylinder (radius 520, 130 high, repeated 7 times around) standing in the world, NOT following the camera, so it has true parallax against the nearer ground.</summary>
        private void BuildMountains()
        {
            Shader ms = Shader.Find("MyriadOfDragons/DioramaMountains"); Texture2D tex = Load("Diorama/HorizonMountains");
            if (ms == null || tex == null) return;
            tex.wrapMode = TextureWrapMode.Repeat;
            const int seg = 96; const float radius = 520f, y0 = -12f, y1 = 118f;
            var verts = new Vector3[(seg + 1) * 2]; var uv = new Vector2[verts.Length]; var tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f, x = Mathf.Sin(a) * radius, z = Mathf.Cos(a) * radius;
                verts[i * 2] = new Vector3(x, y0, z); verts[i * 2 + 1] = new Vector3(x, y1, z); uv[i * 2] = new Vector2(i / (float)seg, 0f); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
                if (i < seg) { int k = i * 6, v = i * 2; tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 2; tris[k + 3] = v + 2; tris[k + 4] = v + 1; tris[k + 5] = v + 3; }
            }
            var mesh = new Mesh { name = "DioramaMountains", vertices = verts, uv = uv, triangles = tris }; mesh.RecalculateBounds(); _owned.Add(mesh);
            var go = new GameObject("HorizonMountains"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(ms); _owned.Add(m); m.mainTexture = tex; m.SetColor("_Haze", RenderSettings.fogColor); m.SetFloat("_HazeAmount", 0.38f);
            mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        // ------------------------------------------------------------------ props (GLB set, loaded at runtime)
        private static readonly string[] TreeNames = DioramaLook.TreeMix;      // CR-472: pines from the Props3D sprites (no orange TreeAutumn cards), an occasional dead tree
        private static readonly string[] RockNames = { "rock_1", "rock_2", "rock_3" };

        private struct PropSpec { public string Name; public int Anchor; public float Right, Down, Height, Yaw; public PropSpec(string n, int a, float r, float d, float h, float y) { Name = n; Anchor = a; Right = r; Down = d; Height = h; Yaw = y; } }

        private static readonly PropSpec[] Landmarks =
        {
            new PropSpec("Well", 0, 10f, 8f, 2.6f, 137f),
            new PropSpec("WagonCrates", 2, 9f, 4f, 2.6f, 120f),
            new PropSpec("TrainingDummy", 1, 12f, 8f, 2.8f, 160f),
            new PropSpec("MarketStall", 1, -12f, 7f, 3.4f, 150f),
            new PropSpec("BannerPole", 2, -7f, 1f, 7.5f, 137f),
            new PropSpec("BannerPole", 2, 7f, 1f, 7.5f, 137f),
        };

        private void BuildDioramaProps()
        {
            GameObject[] models = PilotModelRuntime.Models(); if (models == null || models.Length == 0) models = LoadPilotModels();
            var by = new Dictionary<string, GameObject>(); foreach (GameObject m in models) if (m != null && !by.ContainsKey(m.name)) by[m.name] = m;
            var root = new GameObject("DioramaProps").transform; root.SetParent(transform, false);
            var pines = new GameObject("DioramaPines").transform; pines.SetParent(transform, false);      // CR-472: billboards turn to the camera every frame, so they are NOT in the statically batched props root
            var matCache = new Dictionary<Material, Material>();
            var centres = new List<Vector3>();      // x, z, radius of everything already standing: nothing is placed inside it
            Vector3[] anchor = new Vector3[3];
            foreach (ModelInfo mi in _models) { Vector3 c = new Vector3(mi.Bounds.center.x, mi.Bounds.center.z, Mathf.Max(mi.Bounds.extents.x, mi.Bounds.extents.z) + 2f); centres.Add(c); if (mi.Index >= 0 && mi.Index < 3) anchor[mi.Index] = c; }
            foreach (HomeBuildingTag ht in HomeTags) { if (ht == null) continue; Vector3 hs = ht.transform.localScale; float clear = ht.KindName == "Castle" ? 12f : 2.5f; centres.Add(new Vector3(ht.transform.position.x, ht.transform.position.z, Mathf.Max(hs.x, hs.z) * 0.5f + clear)); }      // FR-356: the Castle gets a visibly larger clearing; every other building keeps its normal prop exclusion
            centres.Add(new Vector3(-19f, 15f, 12f));      // the lake
            BuildDioramaPaths(anchor, centres);      // CR-472: paving first, so no tree or prop stands on it
            Vector2 right = new Vector2(Mathf.Cos(PilotCameraMath.YawDegrees * Mathf.Deg2Rad), -Mathf.Sin(PilotCameraMath.YawDegrees * Mathf.Deg2Rad)), down = new Vector2(-Mathf.Sin(PilotCameraMath.YawDegrees * Mathf.Deg2Rad), -Mathf.Cos(PilotCameraMath.YawDegrees * Mathf.Deg2Rad));
            bool high = DeviceTiers.Current == DeviceTier.High;
            int placed = 0;

            foreach (PropSpec s in Landmarks)
            {
                if (!by.TryGetValue(s.Name, out GameObject src) || _models.Count == 0) continue;
                Vector3 a = anchor[Mathf.Clamp(s.Anchor, 0, 2)]; if (a == Vector3.zero) continue;
                Vector2 p = new Vector2(a.x, a.y) + right * s.Right + down * s.Down;
                if (PlaceProp(root, src, p.x, p.y, s.Height, s.Yaw, high, matCache, centres)) placed++;
            }
            int trees = high ? DioramaLook.TreesHigh : DioramaLook.TreesMid, rocks = high ? DioramaLook.RocksHigh : DioramaLook.RocksMid;
            for (int i = 0, tried = 0; placed < Landmarks.Length + trees + rocks && tried < 1800; tried++, i++)
            {
                bool rockPass = placed >= Landmarks.Length + trees;
                float ang = Hash01(i, 1) * Mathf.PI * 2f;
                // FR-356: three readable tiers. Large trees form the island edge, medium rocks stay in the middle ring,
                // and the authored landmarks remain close to doors. The Castle exclusion above keeps the hero clearing open.
                float rad = rockPass ? 26f + Hash01(i, 2) * 34f : 58f + Hash01(i, 2) * 24f;
                float x = Mathf.Sin(ang) * rad, z = Mathf.Cos(ang) * rad - 4f;
                string name = rockPass ? RockNames[i % RockNames.Length] : TreeNames[i % TreeNames.Length];
                if (!rockPass && name.StartsWith("pine_")) { if (PlaceBillboardPine(pines, name, x, z, DioramaLook.PineMinHeight + Hash01(i, 3) * DioramaLook.PineExtraHeight, centres)) placed++; continue; }      // CR-472
                if (!by.TryGetValue(name, out GameObject src)) continue;
                float h = rockPass ? 1.4f + Hash01(i, 3) * 2.6f : (name == "TreeDead" ? 5.5f : 6.5f) + Hash01(i, 3) * 4f;
                if (PlaceProp(root, src, x, z, h, Hash01(i, 4) * 360f, high && rad < 52f, matCache, centres)) placed++;
            }
            BuildDioramaTorches(anchor);      // CR-472: torches with a flickering light, banners that sway
            if (placed > 1) StaticBatchGuard.TryCombine(root.gameObject, "diorama props");      // CR-493: guarded (a native crash cannot be caught)      // one draw per material: the trees and rocks are static
            Debug.Log("[Diorama] props placed: " + placed + " (tier " + DeviceTiers.Current + ")");
        }

        private static float Hash01(int i, int salt) { float v = Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.5453f; return v - Mathf.Floor(v); }

        private bool PlaceProp(Transform root, GameObject src, float x, float z, float height, float yaw, bool shadows, Dictionary<Material, Material> matCache, List<Vector3> centres)
        {
            foreach (Vector3 c in centres) { float dx = x - c.x, dz = z - c.y; if (dx * dx + dz * dz < c.z * c.z) return false; }
            if (Mathf.Abs(x) > PatchSize * 0.5f - 3f || Mathf.Abs(z) > PatchSize * 0.5f - 3f) { if (Mathf.Abs(x) > 95f || Mathf.Abs(z) > 95f) return false; }
            if (Cam != null) { Vector3 vp = Cam.WorldToViewportPoint(new Vector3(x, TerrainHeight(x, z), z)); if (vp.z > 0f && vp.y < 0.36f && vp.x > -0.1f && vp.x < 1.1f) return false; }      // CR-441: nothing stands in the bottom third of the first view (the HUD band): big dark rocks used to cover it
            GameObject b = Instantiate(src, root); b.name = src.name; b.SetActive(true);
            b.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var renderers = b.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) { DestroyImmediate(b); return false; }
            Bounds bb = BoundsOf(renderers);
            if (bb.size.y > 0.0001f) b.transform.localScale *= height / bb.size.y;
            bb = BoundsOf(renderers);
            b.transform.position += new Vector3(x - bb.center.x, TerrainHeight(x, z) - bb.min.y, z - bb.center.z);
            foreach (MeshRenderer r in renderers)
            {
                var src2 = r.sharedMaterials; var fresh = new Material[src2.Length];
                for (int i = 0; i < src2.Length; i++)
                {
                    Material key = src2[i];
                    if (key == null) { fresh[i] = null; continue; }
                    if (!matCache.TryGetValue(key, out Material made))
                    {
                        bool foliage = src.name.StartsWith("Tree") || src.name.StartsWith("pine");      // CR-441: leaf cards need the alpha cut (the building shader draws their transparent corners as solid colour: the flat orange blobs)
                        if (foliage) { made = WithTextureTransform(MakeSwayTex(FirstTexture(key), Color.white, Mathf.Max(0.5f, bb.size.y), 0.02f, 0.5f), key); }
                        else { made = WithTextureTransform(BuildingMaterial(FirstTexture(key), 100000f, 100001f, 100002f), key); BuildingMaterials.Add(made); }
                        matCache[key] = made;
                    }
                    fresh[i] = made;
                }
                r.sharedMaterials = fresh; r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
            }
            bb = BoundsOf(renderers);
            AddBlobShadow(root, bb);      // the contact shadow: a soft dark ellipse under every prop
            centres.Add(new Vector3(bb.center.x, bb.center.z, Mathf.Max(bb.extents.x, bb.extents.z) + 0.6f));
            return true;
        }
    }
}
