using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-392: the model-independent liveliness of the 3D Empire pilot. Everything hangs off a per-building ANCHORS table (Resources/Config/pilot_anchors.json, positions in the building's local space),
    /// so when the rebuilt models arrive only the numbers change: cloth banners (6x6 planes, sway shader, wind gusts about every 8 s), torches (flame, flickering warm light, embers), chimney smoke,
    /// a window emissive pulse and a three-minute day-to-dusk drift (sun colour and angle follow it), and small camera-facing figures from the existing walker sheets with contact shadows.
    /// DeviceTier: High everything; Mid fewer figures and lights; Low smoke only plus two figures per building. Reduced Motion: static cloth, steady lights, no drift, still figures.
    /// </summary>
    public sealed partial class EmpireWorldPilot
    {
        [Serializable] public sealed class AnchorPoint { public float x, y, z, dx, dz; public string sheet; }
        [Serializable] public sealed class BuildingAnchors { public string id; public AnchorPoint[] banners, torches, smoke, figures, windows; }
        [Serializable] public sealed class AnchorFile { public BuildingAnchors[] buildings; }

        public const string AnchorsResource = "Config/pilot_anchors";
        public const float DaySeconds = 180f, GustSeconds = 8f, ReducedMotionDusk = 0.35f;
        public static int MaxFiguresPerBuilding(DeviceTier t) => t == DeviceTier.High ? 8 : t == DeviceTier.Mid ? 4 : 2;
        public static bool TorchLights(DeviceTier t) => t != DeviceTier.Low;
        public static bool TorchShadows(DeviceTier t) => t != DeviceTier.Low && DeviceTiers.RealShadows(t);      // CR-1605: no torch shadows on Lite

        /// <summary>Parse an anchors file (null on bad JSON).</summary>
        public static BuildingAnchors[] ParseAnchors(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { AnchorFile f = JsonUtility.FromJson<AnchorFile>(json); return f != null ? f.buildings : null; } catch (Exception) { return null; }
        }

        public static BuildingAnchors[] LoadAnchors()
        {
            TextAsset ta = Resources.Load<TextAsset>(AnchorsResource);
            return ta != null ? ParseAnchors(ta.text) : null;
        }

        /// <summary>0 = the day look, 1 = full dusk. The slider drifts over <see cref="DaySeconds"/> (day, dusk at half, day again); a fixed slider value when drift is off; steady under Reduced Motion.</summary>
        public static float DuskAt(float t, bool drift, float slider)
        {
            if (MotionPolicy.ReduceMotion) return ReducedMotionDusk;
            if (!drift) return Mathf.Clamp01(slider);
            return 0.5f - 0.5f * Mathf.Cos(t / DaySeconds * Mathf.PI * 2f);
        }

        /// <summary>0..1 envelope of the wind gust: a swell about every <see cref="GustSeconds"/>.</summary>
        public static float GustAt(float t) => MotionPolicy.ReduceMotion ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t / GustSeconds * Mathf.PI * 2f)), 3f);

        public float DuskSlider; public bool DriftDay = true; public float Dusk { get; private set; }
        private static readonly int IdGust = Shader.PropertyToID("_Gust"), IdSwayAmp = Shader.PropertyToID("_SwayAmp"), IdWindowGlow = Shader.PropertyToID("_WindowGlow");
        public readonly List<Light> LifeWindowLights = new List<Light>();
        private sealed class BillboardInfo { public string Kind; public Vector3 Base; public float Width, Height; }
        private readonly List<BillboardInfo> _billboards = new List<BillboardInfo>();
        private sealed class LifeTarget { public BuildingAnchors A; public Vector3 Origin; public Quaternion Rot; }
        /// <summary>CR-479b: a billboard building (Home) registers its sprite quad so the life layer can place its fraction anchors.</summary>
        private void RegisterBillboard(string kind, Bounds b) { _billboards.Add(new BillboardInfo { Kind = kind, Base = new Vector3(b.center.x, b.min.y, b.center.z), Width = b.size.x, Height = b.size.y }); }

        /// <summary>CR-479b: fraction anchors turned into the local metre anchors of the quad (x across from the centre, y up, z 0).</summary>
        public static BuildingAnchors AnchorsOfFractions(FractionBuilding f, float width, float height)
        {
            AnchorPoint[] Conv(FractionPoint[] list)
            {
                if (list == null) return null;
                var r = new AnchorPoint[list.Length];
                for (int i = 0; i < list.Length; i++) r[i] = new AnchorPoint { x = (list[i].u - 0.5f) * width, y = list[i].v * height, z = 0f };
                return r;
            }
            return new BuildingAnchors { id = f.id, banners = Conv(f.banners), torches = Conv(f.torches), smoke = Conv(f.smoke), windows = Conv(f.windows) };
        }

        public readonly List<Transform> LifeBanners = new List<Transform>();
        public readonly List<Transform> LifeFlames = new List<Transform>();
        public readonly List<Light> LifeTorches = new List<Light>();
        public readonly List<ParticleSystem> LifeSmoke = new List<ParticleSystem>();
        public readonly List<ParticleSystem> LifeEmbers = new List<ParticleSystem>();
        public readonly List<Transform> LifeFigures = new List<Transform>();
        private sealed class Figure { public Transform T, Shadow; public Material Mat; public Vector3 A, B; public int Rows; public float Phase, Speed; }
        private readonly List<Figure> _figures = new List<Figure>();
        private Color _baseSunColor, _baseSky, _baseEquator, _baseGround; private float _baseSunIntensity;
        private bool _lifeBuilt, _lifeReduced;

        private static BuildingAnchors FindAnchors(BuildingAnchors[] table, string id)
        {
            foreach (BuildingAnchors a in table) if (a != null && a.id == id) return a;
            return null;
        }

        private static Mesh ClothGrid(float width, float height, int cols, int rows)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++) { float u = c / (float)cols, w = r / (float)rows; v.Add(new Vector3((u - 0.5f) * width, height * (1f - w), 0f)); uv.Add(new Vector2(u, 1f - w)); }
            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int a = r * stride + c, b = a + 1, d = a + stride, e = d + 1;
                    t.Add(a); t.Add(b); t.Add(d); t.Add(b); t.Add(e); t.Add(d);
                    t.Add(a); t.Add(d); t.Add(b); t.Add(b); t.Add(d); t.Add(e);      // both faces
                }
            var m = new Mesh { name = "PilotCloth" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = new Vector3(0f, 0f, -1f);      // CR-405: both faces share the vertices, so RecalculateNormals cancelled them to zero and the cloth rendered black
            m.SetNormals(nrm); m.RecalculateBounds(); return m;
        }

        private ParticleSystem MakeSmoke(Transform parent, Vector3 worldPos, Material mat, float scale)
        {
            var go = new GameObject("LifeSmoke"); go.transform.SetParent(parent, false); go.transform.position = worldPos; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.startLifetime = 4.5f; main.startSpeed = 0.9f; main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startColor = new Color(0.82f, 0.82f, 0.85f, 0.6f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = DeviceTiers.BattleParticleCap(120, DeviceTiers.Current);
            var em = ps.emission; em.rateOverTime = 12f * scale;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 0.12f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.4f)));
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 0.5f; vel.y = 0f; vel.z = 0f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.74f), 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Billboard; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.sharedMaterial = mat;
            return ps;
        }

        private ParticleSystem MakeEmbers(Transform parent, Vector3 worldPos, Material mat, float scale)
        {
            var go = new GameObject("LifeEmbers"); go.transform.SetParent(parent, false); go.transform.position = worldPos; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f); main.startColor = new Color(1f, 0.62f, 0.2f, 1f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = DeviceTiers.BattleParticleCap(40, DeviceTiers.Current);
            var em = ps.emission; em.rateOverTime = 6f * scale;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.08f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(0.9f, 0.25f, 0.08f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Billboard; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.sharedMaterial = mat;
            return ps;
        }

        private EmpireAmbientData _fx;
        /// <summary>CR-476: the building effects from empire_ambient.json "effects", inside the 150-slot cap that the weather shares (<see cref="EmpireEffectsBudget"/>).</summary>
        private void ApplyEffectsConfig()
        {
            // CR-532: the weather draws only intensity x the precipitation slots (snow 0.85 of 90), so the rest of the cap goes to the chimney smoke and torch embers (it counted all 90 and left them 40 slots).
            TextAsset json = Resources.Load<TextAsset>("Config/empire_ambient");
            _fx = EmpireAmbientData.Parse(json != null ? json.text : null);
            EmpireEffectsBudget.Allocate(EmpireWeather.Cap, Mathf.RoundToInt(_fx.RainMax * Mathf.Clamp01(_fx.WeatherIntensity)) + _fx.DustMax, LifeSmoke.Count, LifeEmbers.Count, _fx.EffSmokeParticles, _fx.EffEmberParticles, out int smoke, out int ember);
            foreach (ParticleSystem ps in LifeSmoke) LimitEmitter(ps, smoke);
            foreach (ParticleSystem ps in LifeEmbers) LimitEmitter(ps, ember);
        }

        private static void LimitEmitter(ParticleSystem ps, int maxParticles)
        {
            if (ps == null) return;
            var main = ps.main; main.maxParticles = maxParticles;
            var em = ps.emission; em.rateOverTime = maxParticles / Mathf.Max(0.5f, main.startLifetime.constantMax);
        }

        private static string SheetPath(string sheet)
        {
            switch (sheet)
            {
                case "wayfarer": return "UI/Empire/Living/NPC_Villager_Walk_96x96";
                case "quartermaster": return "UI/Empire/Living/NPC_Merchant_Walk_96x96";
                case "quartermaster_carrying": return "UI/Empire/Living/NPC_Worker_CarryingCrate_96x96";
                case "scout": return "UI/Empire/Living/NPC_Soldier_Walk_96x96";
                case "villager": return "UI/Empire/Living/NPC_Villager_Walk_96x96";
                case "worker": return "UI/Empire/Living/NPC_Worker_Walk_96x96";
                case "drill": return "UI/Empire/Living/NPC_Soldier_Drilling_96x96";
                default: return "UI/Empire/Living/NPC_Soldier_Walk_96x96";
            }
        }

        /// <summary>CR-1617: the Home buildings that get ambient life beyond Castle, Barracks and Gate, in priority order, and the ones with a chimney or forge that smokes.</summary>
        private static readonly string[] ExtraLifeOrder = { "Embassy", "Quarry", "GuildHall", "Storage", "Academy", "Prison" };
        private static readonly string[] ExtraLifeSmoke = { "Quarry", "Embassy", "Storage" };

        /// <summary>CR-1617: synthesizes anchors from each dressed building's roof (<c>_displayedRoofs</c>): a banner on the roof, a chimney / forge smoke where the kind has one, a torch beside it on Mid and High. The count is the tier's ambientBuildings (Lite 1, Mid 3, High 5); Lite gets the banner and the smoke only (no light).</summary>
        private void AddExtraLifeTargets(List<LifeTarget> targets, DeviceTier tier)
        {
            int budget = DeviceTiers.AmbientBuildings(tier);
            if (budget <= 0 || targets == null) return;
            bool lights = tier == DeviceTier.High || tier == DeviceTier.Mid;
            foreach (string kind in ExtraLifeOrder)
            {
                if (budget <= 0) break;
                if (!_displayedRoofs.TryGetValue(kind, out Vector3 roof)) continue;
                float ground = TerrainHeight(roof.x, roof.z), h = Mathf.Max(1f, roof.y - ground);
                var a = new BuildingAnchors { id = kind, banners = new[] { new AnchorPoint { x = 0.9f, y = h * 0.97f, z = 0f } } };
                if (System.Array.IndexOf(ExtraLifeSmoke, kind) >= 0) a.smoke = new[] { new AnchorPoint { x = -0.7f, y = h * 0.82f, z = 0.4f } };
                if (lights) a.torches = new[] { new AnchorPoint { x = -1.2f, y = 0.9f, z = -1.4f } };
                targets.Add(new LifeTarget { A = a, Origin = new Vector3(roof.x, ground, roof.z), Rot = Quaternion.identity });
                budget--;
            }
        }

        private void BuildLife()
        {
            if (!UsesRealModels || _models.Count == 0) return;
            BuildingAnchors[] table = LoadAnchors(); if (table == null) return;
            DeviceTier tier = DeviceTiers.Current; float pscale = DeviceTiers.ParticleScale(tier);
            _baseSunColor = Sun.color; _baseSunIntensity = Sun.intensity; _baseSky = RenderSettings.ambientSkyColor; _baseEquator = RenderSettings.ambientEquatorColor; _baseGround = RenderSettings.ambientGroundColor;
            var root = new GameObject("Life"); root.transform.SetParent(transform, false);
            Mesh cloth = ClothGrid(0.9f, 2.2f, 6, 6); _owned.Add(cloth);
            Material pole = Lit(new Color(0.3f, 0.22f, 0.15f), 0.05f);
            Material flame = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse")); _owned.Add(flame);
            flame.color = new Color(1f, 0.62f, 0.2f); if (flame.HasProperty("_EmissionColor")) { flame.EnableKeyword("_EMISSION"); flame.SetColor("_EmissionColor", new Color(2.2f, 1.1f, 0.3f)); }
            Texture2D dot = SoftDot(64); _owned.Add(dot);
            var smokeMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = dot }; _owned.Add(smokeMat);
            Shader add = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            var emberMat = new Material(add) { mainTexture = dot }; _owned.Add(emberMat);
            Mesh quad = BillboardQuad(); _owned.Add(quad);
            Shader figShader = Shader.Find("Unlit/Transparent Cutout") ?? Shader.Find("Sprites/Default");
            var shadowMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = dot, color = new Color(0f, 0f, 0f, 0.5f) }; _owned.Add(shadowMat);
            Mesh flat = new Mesh { name = "PilotContactShadow" }; _owned.Add(flat);
            flat.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            flat.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }; flat.triangles = new[] { 0, 2, 1, 0, 3, 2 }; flat.RecalculateBounds();
            var sheets = new Dictionary<string, Texture2D>();
            Quaternion yaw0 = Quaternion.Euler(0f, LifeYaw, 0f);
            var targets = new List<LifeTarget>();      // CR-479b: the baked models (metre anchors) and the billboard buildings (fraction anchors)
            foreach (ModelInfo mi in _models)
            {
                BuildingAnchors ma = FindAnchors(table, AnchorId(mi.Index));
                if (ma != null) targets.Add(new LifeTarget { A = ma, Origin = new Vector3(mi.Bounds.center.x, mi.Bounds.min.y, mi.Bounds.center.z), Rot = yaw0 });
            }
            FractionBuilding[] fractions = HomeBillboardAnchors.Load();
            foreach (BillboardInfo bi in _billboards)
            {
                FractionBuilding fb = HomeBillboardAnchors.Find(fractions, bi.Kind);
                if (fb != null) targets.Add(new LifeTarget { A = AnchorsOfFractions(fb, bi.Width, bi.Height), Origin = bi.Base, Rot = Quaternion.Euler(0f, PilotCameraMath.YawDegrees, 0f) });
            }
            AddExtraLifeTargets(targets, tier);      // CR-1617: banners, smoke and torches on more of the Home's buildings (the table above only knows Castle, Barracks and Gate)
            PilotCameraMath.GroundAxes(out Vector2 camRight, out Vector2 camFwd);
            int lightsMade = 0;

            foreach (LifeTarget tg in targets)
            {
                BuildingAnchors a = tg.A; Quaternion yaw = tg.Rot; Vector3 origin = tg.Origin;
                Vector3 World(AnchorPoint p) => origin + yaw * new Vector3(p.x, p.y, p.z);

                if (a.banners != null && LifeBannersEnabled)      // P2598: the pink flag markers broke the scale
                    foreach (AnchorPoint p in a.banners)
                    {
                        Vector3 w = World(p);
                        var b = new GameObject("LifeBanner_" + LifeBanners.Count); b.transform.SetParent(root.transform, false); b.transform.position = w; b.transform.localScale = new Vector3(1f, 0.8f, 1f);
                        b.AddComponent<MeshFilter>().sharedMesh = cloth; b.AddComponent<MeshRenderer>().sharedMaterial = BannerMaterial; LifeBanners.Add(b.transform);
                        var pl = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pl.name = "LifePole_" + LifeBanners.Count; pl.transform.SetParent(root.transform, false); DestroyImmediate(pl.GetComponent<Collider>());
                        pl.transform.position = w + Vector3.up * 0.95f; pl.transform.localScale = new Vector3(0.07f, 1.0f, 0.07f); pl.GetComponent<MeshRenderer>().sharedMaterial = pole;
                    }

                if (a.torches != null && TorchLights(tier))
                    foreach (AnchorPoint p in a.torches)
                    {
                        Vector3 w = World(p);
                        var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); f.name = "LifeFlame_" + LifeFlames.Count; f.transform.SetParent(root.transform, false); DestroyImmediate(f.GetComponent<Collider>());
                        f.transform.position = w; f.transform.localScale = new Vector3(0.24f, 0.36f, 0.24f);
                        var fr = f.GetComponent<MeshRenderer>(); fr.sharedMaterial = flame; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; LifeFlames.Add(f.transform);
                        var lg = new GameObject("LifeTorchLight_" + LifeTorches.Count); lg.transform.SetParent(root.transform, false); lg.transform.position = w + Vector3.up * 0.2f;
                        Light l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.26f); l.range = 7f; l.intensity = 1.2f;
                        l.shadows = TorchShadows(tier) && (tier == DeviceTier.High || lightsMade < 2) ? LightShadows.Soft : LightShadows.None; l.shadowStrength = 0.6f; lightsMade++; LifeTorches.Add(l);
                        LifeEmbers.Add(MakeEmbers(root.transform, w + Vector3.up * 0.25f, emberMat, pscale));
                    }

                if (a.smoke != null)
                    foreach (AnchorPoint p in a.smoke) LifeSmoke.Add(MakeSmoke(root.transform, World(p), smokeMat, pscale));

                if (a.windows != null && TorchLights(tier) && (_fx == null || _fx.EffWindowLight > 0f))      // CR-479b: a warm window glow (a soft light that swells toward dusk)
                    foreach (AnchorPoint p in a.windows)
                    {
                        var wg = new GameObject("LifeWindowLight_" + LifeWindowLights.Count); wg.transform.SetParent(root.transform, false); wg.transform.position = World(p);
                        Light wl = wg.AddComponent<Light>(); wl.type = LightType.Point; wl.color = new Color(1f, 0.78f, 0.4f); wl.range = 3.5f; wl.intensity = 0f; wl.shadows = LightShadows.None; LifeWindowLights.Add(wl);
                    }

                if (a.figures != null)
                {
                    int cap = MaxFiguresPerBuilding(tier), made = 0;
                    foreach (AnchorPoint p in a.figures)
                    {
                        if (made >= cap) break;
                        string path = SheetPath(p.sheet);
                        if (!sheets.TryGetValue(path, out Texture2D tex)) sheets[path] = tex = Resources.Load<Texture2D>(path);
                        if (tex == null) continue;
                        var m = new Material(figShader) { mainTexture = tex }; _owned.Add(m); if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f);
                        int rows = Mathf.Max(1, tex.height / 96), cols = Mathf.Max(1, tex.width / 96);
                        m.mainTextureScale = new Vector2(1f / cols, 1f / rows);
                        Vector3 a0 = World(p), b0 = a0 + yaw * new Vector3(p.dx, 0f, p.dz);
                        var go = new GameObject("LifeFigure_" + LifeFigures.Count); go.transform.SetParent(root.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = quad; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                        go.transform.localScale = new Vector3(LifeFigureScale, LifeFigureScale, 1f);
                        go.transform.position = new Vector3(a0.x, TerrainHeight(a0.x, a0.z), a0.z);
                        var sh = new GameObject("LifeContactShadow_" + LifeFigures.Count); sh.transform.SetParent(root.transform, false);
                        sh.AddComponent<MeshFilter>().sharedMesh = flat; var sr = sh.AddComponent<MeshRenderer>(); sr.sharedMaterial = shadowMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
                        sh.transform.localScale = new Vector3(0.7f, 1f, 0.35f);
                        LifeFigures.Add(go.transform);
                        _figures.Add(new Figure { T = go.transform, Shadow = sh.transform, Mat = m, A = a0, B = b0, Rows = rows, Phase = made * 0.37f + LifeFigures.Count * 0.11f, Speed = 0.6f });
                        made++;
                    }
                }
            }
            if (BannerMaterial != null && BannerMaterial.HasProperty("_SwayFreq")) BannerMaterial.SetFloat("_SwayFreq", 2.4f);
            BuildHomeBirds(root.transform, tier);      // CR-1617: a few birds crossing (count from the tier data)
            ApplyEffectsConfig();
            _lifeBuilt = true; _lifeReduced = !MotionPolicy.ReduceMotion;      // forces the first ApplyLife to settle the particle state
            ApplyLife(0f);
        }

        /// <summary>One frame of the life layer for the clock <paramref name="t"/> (seconds). Deterministic: the same t gives the same picture.</summary>
        private const bool LifeBannersEnabled = false; private const float LifeFigureScale = 1.25f;      // P2598: the giant NPCs seen at Home were a capture artifact (the UI camera redrew the 3D scene), so the real figure scale is unchanged

        private void ApplyLife(float t)
        {
            if (!_lifeBuilt) return;
            bool rm = MotionPolicy.ReduceMotion;
            float d = DuskAt(t, DriftDay, DuskSlider); Dusk = d; ApplyLit(d);

            // cloth: gusts swell the sway; Reduced Motion hangs still
            if (BannerMaterial != null)
            {
                if (BannerMaterial.HasProperty(IdGust)) BannerMaterial.SetFloat(IdGust, GustAt(t));      // CR-409: cached property ids: no per-frame string hashing
                if (BannerMaterial.HasProperty(IdSwayAmp)) BannerMaterial.SetFloat(IdSwayAmp, rm ? 0f : (_fx != null ? _fx.EffFlagSway : 0.45f));
            }

            // the day-to-dusk drift: the sun lowers, reddens and dims; the ambient cools and sinks
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(36f, 12f, d), Mathf.Lerp(-38f, -62f, d), 0f);
                Sun.color = Color.Lerp(_baseSunColor, new Color(1f, 0.42f, 0.22f), d); Sun.intensity = Mathf.Lerp(_baseSunIntensity, _baseSunIntensity * 0.55f, d);
                float k = Mathf.Lerp(1f, 0.7f, d);
                float cool = _fx != null ? _fx.EffCoolFill : 0f;      // CR-479: a cool fill at dusk, tied to the same time of day
                RenderSettings.ambientSkyColor = EmpireEffectsBudget.Cooled(_baseSky * k, d, cool); RenderSettings.ambientEquatorColor = EmpireEffectsBudget.Cooled(_baseEquator * k, d, cool); RenderSettings.ambientGroundColor = EmpireEffectsBudget.Cooled(_baseGround * k, d, cool);
            }

            // windows: a slow emissive pulse per building, brighter toward dusk
            for (int i = 0; i < _models.Count; i++)
            {
                float amp = _fx != null ? _fx.EffGlowPulse : 0.12f, pulse = rm ? 1f : 1f - amp + amp * Mathf.Sin(t * 1.7f + _models[i].Index * 2.1f);
                float glow = (0.25f + 1.35f * d) * pulse;
                foreach (MeshRenderer r in _models[i].Renderers) if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(IdWindowGlow)) r.sharedMaterial.SetFloat(IdWindowGlow, glow);
            }

            // CR-479b: window lights: off by day, glowing toward dusk with a slow pulse (steady under Reduced Motion)
            for (int i = 0; i < LifeWindowLights.Count; i++)
                if (LifeWindowLights[i] != null) LifeWindowLights[i].intensity = (_fx != null ? _fx.EffWindowLight : 0.25f) * d * (rm ? 1f : 0.9f + 0.1f * Mathf.Sin(t * 1.3f + i * 1.9f));

            // fire: warm light flickering at 8-12 Hz between 0.6 and 1.0 of its peak, a little hotter at dusk; flames breathe with it
            for (int i = 0; i < LifeTorches.Count; i++)
            {
                if (LifeTorches[i] == null) continue;
                float n = Mathf.PerlinNoise(t * (8f + (i % 5)) + i * 7.3f, i * 1.7f), flick = rm ? 0.8f : 0.6f + 0.4f * n;
                LifeTorches[i].intensity = 2.0f * (1f + 0.7f * d) * flick;
                if (i < LifeFlames.Count && LifeFlames[i] != null) LifeFlames[i].localScale = new Vector3(0.24f, 0.36f * (0.85f + 0.3f * (rm ? 0.5f : n)), 0.24f);
            }

            // particles: Reduced Motion freezes them (paused, not cleared)
            if (rm != _lifeReduced)
            {
                _lifeReduced = rm;
                foreach (ParticleSystem ps in LifeSmoke) if (ps != null) { if (rm) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); else ps.Play(true); }      // CR-476: Reduced Motion = off
                foreach (ParticleSystem ps in LifeEmbers) if (ps != null) { if (rm) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); else ps.Play(true); }
            }

            // figures: camera-facing billboards stepping through the walker sheet; contact shadows under their feet
            PilotCameraMath.GroundAxes(out Vector2 right, out Vector2 fwd);
            foreach (Figure f in _figures)
            {
                if (f.T == null) continue;
                Vector3 pos = f.A, dir = Vector3.zero; float span = (f.B - f.A).magnitude; bool walks = span > 0.01f && !rm;
                if (walks)
                {
                    float u = Mathf.PingPong(t * f.Speed / span + f.Phase, 1f); pos = Vector3.Lerp(f.A, f.B, u);
                    dir = Mathf.Repeat(t * f.Speed / span + f.Phase, 2f) < 1f ? (f.B - f.A) : (f.A - f.B);
                }
                else if (span > 0.01f) dir = f.B - f.A;
                pos.y = TerrainHeight(pos.x, pos.z);
                f.T.position = pos; f.Shadow.position = pos + Vector3.up * 0.03f;
                if (Cam != null) { Vector3 away = f.T.position - Cam.transform.position; away.y = 0f; if (away.sqrMagnitude > 0.0001f) f.T.rotation = Quaternion.LookRotation(away); }
                int row = f.Rows >= 4 ? (Vector2.Dot(new Vector2(dir.x, dir.z), fwd) > 0f ? 2 : 0) + (Vector2.Dot(new Vector2(dir.x, dir.z), right) < 0f ? 0 : 1) : 0;
                if (dir.sqrMagnitude < 1e-6f) row = f.Rows >= 4 ? 0 : 0;      // standing: faces the viewer's left, frame 0 when still
                int frame = rm || (!walks && f.Rows >= 4) ? 0 : Mathf.FloorToInt(t * DeviceTiers.FxFps(8f, DeviceTiers.Current) + f.Phase * 8f) % 8;
                int vrow = f.Rows - 1 - Mathf.Min(row, f.Rows - 1);
                f.Mat.mainTextureOffset = new Vector2(frame / 8f, vrow / (float)f.Rows);
            }
        }

        private void SimulateLife(float t)
        {
            foreach (ParticleSystem ps in LifeSmoke) if (ps != null) ps.Simulate(Mathf.Min(t, 8f), true, true);
            foreach (ParticleSystem ps in LifeEmbers) if (ps != null) ps.Simulate(Mathf.Min(t, 4f), true, true);
        }
    }
}
