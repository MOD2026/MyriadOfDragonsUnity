using System.IO;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-384: the 3D Empire pilot: the camera rules, what the scene contains, the HUD rule (no plates), and the capture hook.</summary>
    public class EmpireWorldPilotTests
    {
        private EmpireWorldPilot _pilot;

        [TearDown] public void TearDown() { EmpireWorldPilot.Close(); }

        // ---------------------------------------------------------------- the camera rules (pure)
        [Test]
        public void TheCamera_StaysInsideItsBounds()
        {
            Assert.AreEqual(PilotCameraMath.MinDistance, PilotCameraMath.ClampDistance(1f));
            Assert.AreEqual(PilotCameraMath.MaxDistance, PilotCameraMath.ClampDistance(500f));
            Vector2 c = PilotCameraMath.ClampTarget(new Vector2(999f, -999f));
            Assert.AreEqual(PilotCameraMath.PanHalfExtent, c.x); Assert.AreEqual(-PilotCameraMath.PanHalfExtent, c.y);
        }

        [Test]
        public void Inertia_DecaysSmoothly_AndNeverReverses()
        {
            Vector2 v = new Vector2(10f, -4f), last = v;
            for (int i = 0; i < 60; i++) { v = PilotCameraMath.InertiaStep(v, 1f / 60f); Assert.Less(v.magnitude, last.magnitude); Assert.Greater(v.x, 0f); Assert.Less(v.y, 0f); last = v; }
            Assert.Less(v.magnitude, 10f * 0.05f, "after a second most of the drag speed is gone");
        }

        [Test]
        public void TheCamera_LooksDownAtThe32DegreePitch_AndTheMinus43DegreeYaw_OfTheProjectedTexture()
        {
            Vector3 p = PilotCameraMath.CameraPosition(new Vector2(3f, 4f), 0f, 60f);
            Vector3 toTarget = (new Vector3(3f, 0f, 4f) - p).normalized;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            Assert.AreEqual(32f, Vector3.Angle(toTarget, flat), 0.1f, "pitch 32 degrees below the horizontal");
            Assert.AreEqual(-43f, Mathf.DeltaAngle(0f, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg), 0.1f, "yaw -43 degrees");
            Assert.LessOrEqual(PilotCameraMath.Fov, 30f, "mild perspective");
        }

        [Test]
        public void TheZoomRange_KeepsTheBuildingsAbout300To450PxTall()
        {
            foreach (float h in EmpireWorldPilot.ModelHeights)
            {
                float near = PilotCameraMath.ApparentHeightPx(h, PilotCameraMath.MinDistance), far = PilotCameraMath.ApparentHeightPx(h, PilotCameraMath.MaxDistance);
                Assert.LessOrEqual(near, 480f, "never taller than about 450 px when zoomed in (height " + h + ")");
                Assert.GreaterOrEqual(far, 240f, "never much shorter than 300 px when zoomed out (height " + h + ")");
            }
            Assert.That(PilotCameraMath.ApparentHeightPx(EmpireWorldPilot.ModelHeights[0], PilotCameraMath.DefaultDistance), Is.InRange(300f, 450f), "the Castle at the default zoom");
        }

        // ---------------------------------------------------------------- the scene
        private EmpireWorldPilot Open() { _pilot = EmpireWorldPilot.Open(); return _pilot; }

        [Test]
        public void TheScene_HasAPerspectiveCameraAndASoftShadowSun()
        {
            EmpireWorldPilot p = Open();
            Assert.IsFalse(p.Cam.orthographic, "a real perspective camera");
            Assert.AreEqual(PilotCameraMath.TiltDegrees, p.Cam.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(LightType.Directional, p.Sun.type);
            Assert.AreEqual(LightShadows.Soft, p.Sun.shadows, "real-time soft shadows");
            Assert.Greater(p.Sun.color.r, p.Sun.color.b, "a warm sun");
            Assert.Greater(RenderSettings.ambientSkyColor.b, RenderSettings.ambientSkyColor.r, "a cool ambient");
        }

        [Test]
        public void TheTerrain_IsAHeightNoiseMesh_NotAFlatPlate()
        {
            EmpireWorldPilot p = Open();
            Mesh m = p.TerrainFilter.sharedMesh;
            Assert.AreEqual((EmpireWorldPilot.GridCells + 1) * (EmpireWorldPilot.GridCells + 1), m.vertexCount);
            float min = m.vertices.Min(v => v.y), max = m.vertices.Max(v => v.y);
            Assert.Greater(max - min, 3f, "the ground has real relief");
            Assert.AreEqual(EmpireWorldPilot.TerrainHeight(0f, 0f), EmpireWorldPilot.TerrainHeight(1f, -4f), 0.35f, "the build area in the middle is flat enough to stand buildings on");
            Assert.IsNotNull(p.TerrainFilter.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, "the ground carries the splat texture");
        }

        [Test]
        public void WithoutAnModels_ThreeLabelledPlaceholderCubesStand_OnTheGround()
        {
            EmpireWorldPilot p = Open();
            if (p.UsesRealModels) Assert.Ignore("real models are delivered: the placeholders are not used");
            Assert.AreEqual(3, p.Buildings.Count);
            Assert.AreEqual(3, p.Labels.Count);
            foreach (TextMesh l in p.Labels) StringAssert.StartsWith("PLACEHOLDER", l.text, "clearly labelled");
            foreach (Transform b in p.Buildings) Assert.Greater(b.position.y, EmpireWorldPilot.TerrainHeight(b.position.x, b.position.z), "standing on the terrain");
        }

        [Test]
        public void TheScene_HasLife_SwayingTreesAndBanners_Water_Torches_Smoke()
        {
            EmpireWorldPilot p = Open();
            Assert.Greater(p.Trees.Count, 10); Assert.Greater(p.Banners.Count, 0);
            Assert.IsNotNull(p.SwayMaterial); Assert.IsNotNull(p.BannerMaterial);
            if (Shader.Find("MyriadOfDragons/PilotSway") != null) StringAssert.Contains("PilotSway", p.SwayMaterial.shader.name, "the trees use the vertex sway shader");
            Assert.IsNotNull(p.WaterMaterial); Assert.IsNotNull(p.Smoke, "smoke from the Barracks chimney");
            Assert.GreaterOrEqual(p.Torches.Count, 2); foreach (Light l in p.Torches) Assert.AreEqual(LightType.Point, l.type);
        }

        [Test]
        public void TheTorchLights_Flicker_AndTheTimeMovesTheWater()
        {
            EmpireWorldPilot p = Open();
            MotionPolicy.ReduceMotion = false;
            p.SetTimeForTests(0f); float a = p.Torches[0].intensity; Vector2 w0 = p.WaterMaterial.GetTextureOffset("_BumpMap");
            p.SetTimeForTests(1.37f); float b = p.Torches[0].intensity; Vector2 w1 = p.WaterMaterial.GetTextureOffset("_BumpMap");
            Assert.AreNotEqual(a, b, "the flame flickers");
            Assert.AreNotEqual(w0, w1, "the water normal scrolls");
        }

        [Test]
        public void TheHud_IsIconsNumbersAndText_NoPlatesFramesDiscsOrRings()
        {
            EmpireWorldPilot p = Open();
            foreach (Image im in p.Hud.GetComponentsInChildren<Image>(true))
                StringAssert.StartsWith("Icon_", im.name, "the only images on the HUD are icons: '" + im.name + "' is not");
            Assert.Greater(p.Hud.GetComponentsInChildren<Text>(true).Length, 3);
            foreach (Text t in p.Hud.GetComponentsInChildren<Text>(true)) Assert.IsNotNull(t.GetComponent<Shadow>(), "every text has a shadow: " + t.name);
        }

        // ---------------------------------------------------------------- CR-388: the textured models and the locked camera
        [Test]
        public void TheCamera_NeverRotates_OnlyPansAndZooms()
        {
            EmpireWorldPilot p = Open();
            Quaternion before = p.Cam.transform.rotation;
            p.PanBy(new Vector2(200f, -80f), 1f / 60f); p.ZoomBy(500f); p.Release();
            for (int i = 0; i < 100; i++) p.Tick(0.05f);
            Assert.AreEqual(0f, Quaternion.Angle(before, p.Cam.transform.rotation), 0.01f, "the rotation is fixed to the projected-texture angle");
            Assert.AreEqual(32f, p.Cam.transform.eulerAngles.x, 0.01f); Assert.AreEqual(317f, p.Cam.transform.eulerAngles.y, 0.01f);
            Assert.LessOrEqual(p.Cam.fieldOfView, 30f);
        }

        [Test]
        public void TheTexturedModels_StandOnTheTerrain_WithTheTipCleanUp_AndCastShadows()
        {
            EmpireWorldPilot p = Open();
            if (!p.UsesRealModels) Assert.Ignore("the GLBs are not imported in this run");
            Assert.AreEqual(3, p.Buildings.Count, "Castle, Barracks, Gate");
            foreach (Transform b in p.Buildings)
                foreach (MeshRenderer r in b.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, r.shadowCastingMode, "real-time shadows fall from " + b.name);
                    Assert.GreaterOrEqual(r.bounds.min.y, EmpireWorldPilot.TerrainHeight(r.bounds.center.x, r.bounds.center.z) - 0.6f, b.name + " stands on the ground");
                }
            if (Shader.Find("MyriadOfDragons/PilotBuilding") != null)
                foreach (Material m in p.BuildingMaterials) { StringAssert.Contains("PilotBuilding", m.shader.name); Assert.Less(m.GetFloat("_TipStart"), m.GetFloat("_TipEnd")); }
            Assert.IsNotNull(p.Smoke, "the Barracks smoke");
        }

        [Test]
        public void TheSpires_AreCutAboveTheBlobs_AndCappedWithCleanConesAndFlags()
        {
            EmpireWorldPilot p = Open();
            if (!p.UsesRealModels) Assert.Ignore("the GLBs are not imported in this run");
            if (Shader.Find("MyriadOfDragons/PilotBuilding") != null)
                foreach (Material m in p.BuildingMaterials) Assert.Less(m.GetFloat("_TipStart"), m.GetFloat("_TipCut"), "the cut sits above the tip fade");
            if (p.CastleIsClean) Assert.Ignore("the castle is a clean UV-mapped model (Tencent): no tip clean-up, so no caps (CR-403)");
            Assert.Greater(p.SpireCaps.Count, 0, "a pointed cone cap on the spires");
            Assert.AreEqual(p.SpireCaps.Count, p.SpireFlags.Count, "and a cloth flag on each");
            foreach (Transform c in p.SpireCaps) Assert.IsNotNull(c.GetComponent<MeshFilter>().sharedMesh);
        }

        // ---------------------------------------------------------------- CR-386: the mood
        [Test]
        public void TheMood_DenseCoolFog_AGradientSky_AGradeEffect_AndSunShafts()
        {
            EmpireWorldPilot p = Open();
            Assert.IsTrue(RenderSettings.fog, "depth fog");
            Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode, "dense toward the horizon");
            Assert.Greater(RenderSettings.fogColor.b, RenderSettings.fogColor.r, "a cool fog");
            if (Shader.Find("Skybox/Procedural") != null) { Assert.IsNotNull(RenderSettings.skybox, "a gradient sky, not a flat colour"); Assert.AreEqual(CameraClearFlags.Skybox, p.Cam.clearFlags); }
            if (Shader.Find("Hidden/MyriadOfDragons/PilotGrade") != null) Assert.IsNotNull(p.Grade, "the grade image effect (desaturate, cool shadows, warm highlights, vignette)");
            Assert.Greater(p.Sun.color.r, p.Sun.color.b, "a warm key");
            Assert.Greater(p.Shafts.Count, 0, "soft sun-shaft planes");
        }

        [Test]
        public void TheTrees_AreCameraFacingBillboards_WithSomeDeadBareOnes()
        {
            EmpireWorldPilot p = Open();
            Assert.Greater(p.BillboardTreeCount, 10, "tree pictures on billboards");
            Assert.Greater(p.DeadTreeCount, 0, "some trees are dead and bare");
            Assert.AreEqual(EmpireWorldPilot.TreeCount, p.Trees.Count);
            Transform billboard = p.Trees.First(t => !t.name.StartsWith("DeadTree"));
            p.SetTimeForTests(0f);
            Vector3 toCam = p.Cam.transform.position - billboard.position; toCam.y = 0f;
            Assert.Greater(Vector3.Dot(-billboard.forward, toCam.normalized), 0.9f, "the billboard faces the camera");
        }

        [Test]
        public void ThePlaceholders_ReadAsMasses_WithARoofAndAGlowingDoor()
        {
            EmpireWorldPilot p = Open();
            if (p.UsesRealModels) Assert.Ignore("real models are delivered");
            foreach (string n in new[] { "Castle", "Barracks", "Gate" })
            {
                Assert.IsNotNull(GameObject.Find("Roof_" + n), "a roof-like top: " + n);
                GameObject door = GameObject.Find("Door_" + n); Assert.IsNotNull(door, "a door: " + n);
                Assert.IsTrue(door.GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_EMISSION"), "the door glows: " + n);
                StringAssert.StartsWith("PLACEHOLDER", GameObject.Find("Label_" + n).GetComponent<TextMesh>().text, "still labelled");
            }
        }

        [Test]
        public void Close_RestoresFogAndSky()
        {
            bool fog = RenderSettings.fog; Material sky = RenderSettings.skybox;
            Open(); EmpireWorldPilot.Close();
            Assert.AreEqual(fog, RenderSettings.fog); Assert.AreSame(sky, RenderSettings.skybox);
        }

        // ---------------------------------------------------------------- the camera controls
        [Test]
        public void DragPansTheView_ReleaseCoasts_AndZoomStaysInBounds()
        {
            EmpireWorldPilot p = Open();
            Vector2 before = p.Target;
            p.PanBy(new Vector2(-120f, 0f), 1f / 60f);
            Assert.Greater(p.Target.x, before.x, "dragging left moves the view right (the ground follows the finger)");
            Assert.Greater(p.VelocityForTests.magnitude, 0.1f);
            p.Release(); Vector2 at = p.Target; p.Tick(0.1f);
            Assert.AreNotEqual(at, p.Target, "it coasts after release");
            for (int i = 0; i < 200; i++) p.Tick(0.05f);
            Assert.Less(p.VelocityForTests.magnitude, 0.01f, "and comes to rest");
            p.ZoomBy(-1000f); Assert.AreEqual(PilotCameraMath.MaxDistance, p.ZoomGoalForTests);
            p.ZoomBy(1000f); Assert.AreEqual(PilotCameraMath.MinDistance, p.ZoomGoalForTests);
            p.PanBy(new Vector2(-1e6f, 0f), 0f); Assert.LessOrEqual(p.Target.x, PilotCameraMath.PanHalfExtent, "pan stays in bounds");
        }

        [Test]
        public void Close_RemovesTheSceneAndRestoresTheSettings()
        {
            var shadows = QualitySettings.shadows; var ambient = RenderSettings.ambientMode;
            Open(); EmpireWorldPilot.Close();
            Assert.IsNull(GameObject.Find(EmpireWorldPilot.RootName));
            Assert.AreEqual(shadows, QualitySettings.shadows); Assert.AreEqual(ambient, RenderSettings.ambientMode);
        }

        // ---------------------------------------------------------------- the capture hook: pilot_empire_3d.png and a three-frame filmstrip
        [Test]
        public void CapturePilotEmpire3D()
        {
            EmpireWorldPilot p = Open();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
            p.SetTimeForTests(0f);
            Assert.IsTrue(p.RenderPng(Path.Combine(dir, "pilot_empire_3d.png")), "the pilot renders");
            for (int i = 0; i < 3; i++)
            {
                p.SetTimeForTests(i * 1.0f);
                Assert.IsTrue(p.RenderPng(Path.Combine(dir, "pilot_empire_3d_t" + i + ".png")));
            }
            FileAssert.Exists(Path.Combine(dir, "pilot_empire_3d.png"));
            Assert.Greater(new FileInfo(Path.Combine(dir, "pilot_empire_3d.png")).Length, 20000, "not an empty frame");
        }

        // ---------------------------------------------------------------- CR-388: which spin of the models shows their projected front to the fixed camera (a probe: four frames to read by eye)
        [Test]
        public void CapturePilotYawProbe()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
            float old = EmpireWorldPilot.BuildingYawDegrees;
            try
            {
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    EmpireWorldPilot.BuildingYawDegrees = yaw;
                    EmpireWorldPilot p = EmpireWorldPilot.Open(); p.SetTimeForTests(0f);
                    Assert.IsTrue(p.RenderPng(Path.Combine(dir, "probe_yaw" + (int)yaw + ".png")));
                    EmpireWorldPilot.Close();
                }
            }
            finally { EmpireWorldPilot.BuildingYawDegrees = old; }
        }

        // ---------------------------------------------------------------- CR-391: which cut height removes the blobs (a probe: one frame per fraction, to read by eye)
        [Test]
        public void CapturePilotTipProbe()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
            float[] old = (float[])EmpireWorldPilot.TipCutFraction.Clone();
            try
            {
                foreach (float f in new[] { 0.84f, 0.88f, 0.92f, 0.95f, 0.98f })
                {
                    for (int i = 0; i < 3; i++) EmpireWorldPilot.TipCutFraction[i] = f;
                    EmpireWorldPilot p = EmpireWorldPilot.Open(); p.SetTimeForTests(0f);
                    Assert.IsTrue(p.RenderPng(Path.Combine(dir, "probe_cut" + Mathf.RoundToInt(f * 100f) + ".png")));
                    EmpireWorldPilot.Close();
                }
            }
            finally { for (int i = 0; i < 3; i++) EmpireWorldPilot.TipCutFraction[i] = old[i]; }
        }

        // ---------------------------------------------------------------- CR-392: the model-independent life layer
        [Test]
        public void Anchors_FileParses_AndNamesTheThreeBuildings()
        {
            var table = EmpireWorldPilot.LoadAnchors();
            Assert.IsNotNull(table, "Resources/Config/pilot_anchors.json loads");
            foreach (string id in new[] { "Castle", "Barracks", "Gate" }) Assert.IsTrue(table.Any(b => b.id == id), id);
            Assert.IsNull(EmpireWorldPilot.ParseAnchors("{ not json"), "bad JSON gives null, not a crash");
        }

        [Test]
        public void TheDayDrift_StartsAtDay_PeaksAtDuskHalfwayThroughThreeMinutes_AndFollowsTheSlider()
        {
            MotionPolicy.ReduceMotion = false;
            Assert.AreEqual(0f, EmpireWorldPilot.DuskAt(0f, true, 0f), 0.001f);
            Assert.AreEqual(1f, EmpireWorldPilot.DuskAt(EmpireWorldPilot.DaySeconds * 0.5f, true, 0f), 0.001f);
            Assert.AreEqual(0.7f, EmpireWorldPilot.DuskAt(33f, false, 0.7f), 0.001f, "with the drift off the slider rules");
            Assert.Greater(EmpireWorldPilot.DuskAt(60f, true, 0f), EmpireWorldPilot.DuskAt(30f, true, 0f), "dusk deepens toward the half-way mark");
        }

        [Test]
        public void ReducedMotion_FreezesTheDrift_AndTheGusts()
        {
            bool old = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                Assert.AreEqual(EmpireWorldPilot.DuskAt(0f, true, 0f), EmpireWorldPilot.DuskAt(77f, true, 0f));
                Assert.AreEqual(0f, EmpireWorldPilot.GustAt(2f));
                MotionPolicy.ReduceMotion = false;
                Assert.Greater(EmpireWorldPilot.GustAt(2f), 0.9f, "a gust swells every 8 s");
            }
            finally { MotionPolicy.ReduceMotion = old; }
        }

        [Test]
        public void TheLifeLayer_BuildsClothFireSmokeAndFigures_OnHigh()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High);
            try
            {
                EmpireWorldPilot p = Open();
                if (!p.UsesRealModels) Assert.Ignore("placeholder cubes: the life layer waits for the models");
                Assert.GreaterOrEqual(p.LifeBanners.Count, 3); Assert.GreaterOrEqual(p.LifeTorches.Count, 3); Assert.GreaterOrEqual(p.LifeEmbers.Count, 3);
                Assert.GreaterOrEqual(p.LifeSmoke.Count, 1); Assert.GreaterOrEqual(p.LifeFigures.Count, 6);
            }
            finally { DeviceTiers.OverrideForTests(null); }
        }

        [Test]
        public void OnLow_OnlySmokeAndTwoFiguresPerBuilding_NoLightsNoEmbers()
        {
            DeviceTiers.OverrideForTests(DeviceTier.Low);
            try
            {
                EmpireWorldPilot p = Open();
                if (!p.UsesRealModels) Assert.Ignore("placeholder cubes: the life layer waits for the models");
                Assert.AreEqual(0, p.LifeTorches.Count, "no torch lights on Low"); Assert.AreEqual(0, p.LifeEmbers.Count, "no embers on Low");
                Assert.GreaterOrEqual(p.LifeSmoke.Count, 1, "smoke stays");
                Assert.LessOrEqual(p.LifeFigures.Count, 2 * 3);
            }
            finally { DeviceTiers.OverrideForTests(null); }
        }

        [Test]
        public void TorchLights_FlickerBetweenTheirBounds_AndHoldSteadyUnderReducedMotion()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High); bool old = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = false;
                EmpireWorldPilot p = Open();
                if (!p.UsesRealModels) Assert.Ignore("placeholder cubes");
                float lo = float.MaxValue, hi = 0f;
                for (int i = 0; i < 60; i++) { p.SetTimeForTests(i * 0.05f); lo = Mathf.Min(lo, p.LifeTorches[0].intensity); hi = Mathf.Max(hi, p.LifeTorches[0].intensity); }
                Assert.Greater(hi, lo, "the light flickers");
                MotionPolicy.ReduceMotion = true;
                p.SetTimeForTests(1f); float a = p.LifeTorches[0].intensity; p.SetTimeForTests(2.3f);
                Assert.AreEqual(a, p.LifeTorches[0].intensity, 0.0001f, "steady under Reduced Motion");
            }
            finally { MotionPolicy.ReduceMotion = old; DeviceTiers.OverrideForTests(null); }
        }

        [Test]
        public void TheSun_LowersAndReddens_AsDuskDeepens()
        {
            bool old = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false;
            try
            {
                EmpireWorldPilot p = Open();
                if (!p.UsesRealModels) Assert.Ignore("placeholder cubes");
                p.SetTimeForTests(0f); float pitch0 = p.Sun.transform.eulerAngles.x, g0 = p.Sun.color.g, i0 = p.Sun.intensity;
                p.SetTimeForTests(EmpireWorldPilot.DaySeconds * 0.5f);
                Assert.Less(p.Sun.transform.eulerAngles.x, pitch0); Assert.Less(p.Sun.color.g, g0); Assert.Less(p.Sun.intensity, i0);
            }
            finally { MotionPolicy.ReduceMotion = old; }
        }

        [Test]
        public void CapturePilotLifeFilmstrip_SixFramesAtOneSecond()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High); bool old = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false;
            try
            {
                EmpireWorldPilot p = Open();
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
                for (int i = 0; i < 6; i++)
                {
                    p.SetTimeForTests(i * 1.0f);
                    Assert.IsTrue(p.RenderPng(Path.Combine(dir, "life_film_" + i + ".png")));
                }
                p.SetTimeForTests(EmpireWorldPilot.DaySeconds * 0.5f);
                Assert.IsTrue(p.RenderPng(Path.Combine(dir, "life_dusk.png")));
            }
            finally { MotionPolicy.ReduceMotion = old; DeviceTiers.OverrideForTests(null); }
        }

        // ---------------------------------------------------------------- CR-403: the model picked per tier
        private static GameObject TriModel(string name, int triangles)
        {
            var go = new GameObject(name);
            var mesh = new Mesh(); var v = new Vector3[3] { Vector3.zero, Vector3.right, Vector3.up }; var idx = new int[triangles * 3];
            for (int i = 0; i < idx.Length; i += 3) { idx[i] = 0; idx[i + 1] = 1; idx[i + 2] = 2; }
            mesh.vertices = v; mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go;
        }

        [Test]
        public void PickModel_TakesTheRichestModelThatFitsTheTier_AndTheLightestWhenNoneFits()
        {
            GameObject low = TriModel("Castle_textured_40k_v2", 40000), rich = TriModel("Castle_tencent_v31_multiview_1p5m", 100000), other = TriModel("Gate_textured", 30000);
            try
            {
                var all = new[] { low, rich, other };
                Assert.AreSame(rich, EmpireWorldPilot.PickModel(all, "Castle", EmpireWorldPilot.TriangleBudget(DeviceTier.High)), "High takes the richest");
                Assert.AreSame(low, EmpireWorldPilot.PickModel(all, "Castle", EmpireWorldPilot.TriangleBudget(DeviceTier.Low)), "Low never loads more than about 60k triangles");
                Assert.AreSame(low, EmpireWorldPilot.PickModel(new[] { low, TriModel("Castle_big", 500000) }, "Castle", 1000), "nothing fits: the lightest");
                Assert.IsNull(EmpireWorldPilot.PickModel(all, "Barracks", int.MaxValue));
                Assert.LessOrEqual(EmpireWorldPilot.TriangleBudget(DeviceTier.Low), 60000);
                Assert.Less(EmpireWorldPilot.TriangleBudget(DeviceTier.Low), EmpireWorldPilot.TriangleBudget(DeviceTier.Mid));
                Assert.Less(EmpireWorldPilot.TriangleBudget(DeviceTier.Mid), EmpireWorldPilot.TriangleBudget(DeviceTier.High));
                Assert.IsTrue(EmpireWorldPilot.IsCleanModel("Castle_tencent_v31")); Assert.IsFalse(EmpireWorldPilot.IsCleanModel("Castle_textured_40k_v2"));
            }
            finally { foreach (GameObject g in new[] { low, rich, other }) Object.DestroyImmediate(g); }
        }

        [Test]
        public void CapturePilotTencentCastle_YawProbe_SunSweep_AndTorches()
        {
            DeviceTiers.OverrideForTests(DeviceTier.High); bool rm = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false; float oldYaw = EmpireWorldPilot.CleanModelYawDegrees, oldPitch = EmpireWorldPilot.CleanModelPitchDegrees;
            try
            {
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
                foreach (float pitch in new[] { -90f, 90f })
                    foreach (float yaw in new[] { -43f, 137f, 47f, -133f })
                    {
                        EmpireWorldPilot.CleanModelPitchDegrees = pitch; EmpireWorldPilot.CleanModelYawDegrees = yaw;
                        EmpireWorldPilot q = EmpireWorldPilot.Open(); q.SetTimeForTests(45f);
                        Assert.IsTrue(q.RenderPng(Path.Combine(dir, "tencent_p" + (int)pitch + "_yaw_" + (int)yaw + ".png")));
                        EmpireWorldPilot.Close();
                    }
                EmpireWorldPilot.CleanModelYawDegrees = oldYaw; EmpireWorldPilot.CleanModelPitchDegrees = oldPitch;
                EmpireWorldPilot p = Open();
                bool tencent = p.Buildings.Count > 0 && p.Buildings[0] != null && EmpireWorldPilot.TriangleCount(p.Buildings[0].gameObject) > 500000;
                foreach (float t in new[] { 0f, 30f, 60f, 90f, 120f, 150f })
                {
                    p.SetTimeForTests(t);
                    Assert.IsTrue(p.RenderPng(Path.Combine(dir, "tencent_sweep_" + (int)t + ".png")));
                }
                if (!tencent) Assert.Inconclusive("the Tencent model is not in Assets/Pilot3D_Dev: the old Castle was captured");
            }
            finally { EmpireWorldPilot.CleanModelYawDegrees = oldYaw; EmpireWorldPilot.CleanModelPitchDegrees = oldPitch; DeviceTiers.OverrideForTests(null); MotionPolicy.ReduceMotion = rm; }
        }

        // ---------------------------------------------------------------- CR-396: lit painted sprites
        [Test]
        public void NormalsFromLuminance_FlatIsStraightUp_ASlopeTiltsAwayFromTheBrightSide_AlphaIsKept()
        {
            const int w = 8, h = 8;
            var flat = new Color32[w * h]; for (int i = 0; i < flat.Length; i++) flat[i] = new Color32(128, 128, 128, 200);
            Color32[] nf = EmpireWorldPilot.NormalsFromLuminance(flat, w, h, 3f);
            Assert.AreEqual(128, nf[3 * w + 3].r, 2); Assert.AreEqual(128, nf[3 * w + 3].g, 2); Assert.Greater(nf[3 * w + 3].b, 250, "flat = straight out");
            Assert.AreEqual(200, nf[3 * w + 3].a, "the silhouette alpha is kept");
            var ramp = new Color32[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { byte v = (byte)(x * 30); ramp[y * w + x] = new Color32(v, v, v, 255); }
            Color32[] nr = EmpireWorldPilot.NormalsFromLuminance(ramp, w, h, 3f);
            Assert.Less(nr[3 * w + 4].r, 128, "brighter to the right: the normal leans left");
            Color32[] weak = EmpireWorldPilot.NormalsFromLuminance(ramp, w, h, 0.5f);
            Assert.Less(Mathf.Abs(weak[3 * w + 4].r - 128), Mathf.Abs(nr[3 * w + 4].r - 128), "a smaller strength tilts less");
        }

        [Test]
        public void LitSprites_StandThreeQuads_WithNormalMapsShadowsAndTheLifeLayer()
        {
            bool old = EmpireWorldPilot.LitSprites; EmpireWorldPilot.LitSprites = true; DeviceTiers.OverrideForTests(DeviceTier.High);
            try
            {
                EmpireWorldPilot p = Open();
                Assert.AreEqual(3, p.LitQuads.Count); Assert.IsNotNull(p.LitNormalMap(0)); Assert.IsNotNull(p.LitNormalMap(2));
                Assert.AreEqual(0, p.SpireCaps.Count, "no spire caps on flat painted quads");
                Assert.GreaterOrEqual(p.LifeBanners.Count, 3); Assert.GreaterOrEqual(p.LifeFigures.Count, 6);
            }
            finally { EmpireWorldPilot.LitSprites = old; DeviceTiers.OverrideForTests(null); }
        }

        [Test]
        public void CapturePilotLitFilmstrip_SunSweepAndNormalAB()
        {
            bool old = EmpireWorldPilot.LitSprites; EmpireWorldPilot.LitSprites = true; DeviceTiers.OverrideForTests(DeviceTier.High); bool rm = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false;
            try
            {
                EmpireWorldPilot p = Open();
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work");
                float[] ts = { 0f, 30f, 60f, 90f, 120f, 150f };
                for (int i = 0; i < ts.Length; i++) { p.SetTimeForTests(ts[i]); Assert.IsTrue(p.RenderPng(Path.Combine(dir, "lit_sweep_" + (int)ts[i] + ".png"))); }
                foreach (float n in new[] { 0f, 1.5f }) { p.LitNormalScale = n; p.SetTimeForTests(45f); Assert.IsTrue(p.RenderPng(Path.Combine(dir, "lit_normal_" + (n == 0f ? "off" : "on") + ".png"))); }
            }
            finally { EmpireWorldPilot.LitSprites = old; DeviceTiers.OverrideForTests(null); MotionPolicy.ReduceMotion = rm; }
        }
    }
}
