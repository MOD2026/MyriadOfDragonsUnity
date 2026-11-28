using System.IO;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-60: pure-logic tests for the FigureMotion and BuildingAmbience maths, the json, the rigs' mesh data and the shader sources (no GPU needed). Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class FigureMotionTests
    {
        private bool _savedReduce;
        private GameObject _go;

        [SetUp] public void SetUp() { _savedReduce = MotionPolicy.ReduceMotion; }
        [TearDown] public void TearDown() { MotionPolicy.ReduceMotion = _savedReduce; BuildingAmbienceData.SetForTests(null); if (_go != null) Object.DestroyImmediate(_go); }

        [Test]
        public void TheBreath_FeetStayHeadMoves_AndStaysInsideTheSpec()
        {
            Assert.AreEqual(0f, FigureMotionMath.BreathOffsetPx(1.3f, 0.4f, 0f, 800f, false), "the feet do not move");
            float max = 0f;
            for (float t = 0f; t < 7f; t += 0.05f)
            {
                float head = FigureMotionMath.BreathOffsetPx(t, 0f, 1f, 800f, false);
                float mid = FigureMotionMath.BreathOffsetPx(t, 0f, 0.5f, 800f, false);
                Assert.GreaterOrEqual(head, 0f);
                Assert.LessOrEqual(mid, head + 1e-4f, "the head moves at least as much as the middle");
                max = Mathf.Max(max, head);
            }
            Assert.AreEqual(FigureMotionMath.BreathBobPx + 800f * FigureMotionMath.BreathScale, max, 0.2f, "the head peaks at the bob plus the 1.2 percent rise");
        }

        [Test]
        public void TheCape_SwaysOnlyInTheTopThirtyPercent()
        {
            Assert.AreEqual(0f, FigureMotionMath.CapeWeight(0f));
            Assert.AreEqual(0f, FigureMotionMath.CapeWeight(0.7f), 1e-5f);
            Assert.AreEqual(0f, FigureMotionMath.CapeOffsetPx(2.2f, 0f, 0.5f, false), "nothing below 70 percent");
            Assert.AreEqual(1f, FigureMotionMath.CapeWeight(1f), 1e-5f);
            float last = -1f;
            for (float h = 0.7f; h <= 1f; h += 0.03f) { float w = FigureMotionMath.CapeWeight(h); Assert.GreaterOrEqual(w, last); last = w; }
            for (float t = 0f; t < 10f; t += 0.1f) Assert.LessOrEqual(Mathf.Abs(FigureMotionMath.CapeOffsetPx(t, 0f, 1f, false)), FigureMotionMath.CapeAmplitudePx + 1e-4f);
        }

        [Test]
        public void ReducedMotion_StopsEveryMovingTerm_AndKeepsTheRimLight()
        {
            Assert.AreEqual(0f, FigureMotionMath.BreathOffsetPx(1.1f, 0f, 1f, 800f, true));
            Assert.AreEqual(0f, FigureMotionMath.CapeOffsetPx(1.1f, 0f, 1f, true));
            Assert.AreEqual(FigureMotionMath.PulseAt(0f, 0f, true), FigureMotionMath.PulseAt(5f, 0f, true), "a steady pulse level");
            Assert.IsFalse(FigureMotionMath.IsMoving(true));
            Assert.AreEqual(0.18f, FigureMotionMath.RimAt(true), 1e-6f, "the rim stays");
            Assert.AreEqual(FigureMotionMath.RimAt(false), FigureMotionMath.RimAt(true));
        }

        [Test]
        public void TheRimLight_IsWarmFromTheUpperLeft_AtEighteenPercent()
        {
            Assert.AreEqual(0.18f, FigureMotionMath.RimStrength, 1e-6f);
            Assert.Less(FigureMotionMath.RimDirection.x, 0f);
            Assert.Greater(FigureMotionMath.RimDirection.y, 0f);
            Assert.AreEqual(1f, FigureMotionMath.RimDirection.magnitude, 1e-5f);
        }

        [Test]
        public void ThePulse_StaysBetweenTheTwoLevels()
        {
            for (float t = 0f; t < 6f; t += 0.1f) Assert.That(FigureMotionMath.PulseAt(t, 0.3f, false), Is.InRange(0.549f, 1.001f));
        }

        [Test]
        public void LocalCoordinates_MapTheRect_AndADegenerateRectIsSafe()
        {
            var rect = new Rect(-50f, -100f, 100f, 200f);
            Assert.AreEqual(new Vector2(0f, 0f), FigureMotionMath.Local(new Vector2(-50f, -100f), rect));
            Assert.AreEqual(new Vector2(1f, 1f), FigureMotionMath.Local(new Vector2(50f, 100f), rect));
            Assert.AreEqual(0.5f, FigureMotionMath.Local(new Vector2(0f, 0f), rect).y, 1e-5f);
            Assert.AreEqual(Vector2.zero, FigureMotionMath.Local(new Vector2(3f, 3f), new Rect(0f, 0f, 0f, 10f)));
        }

        [Test]
        public void ThePhase_IsStableAndSpreadsAFigureRow()
        {
            Assert.AreEqual(FigureMotionMath.PhaseFor("elfangel"), FigureMotionMath.PhaseFor("elfangel"));
            Assert.AreNotEqual(FigureMotionMath.PhaseFor("elfangel"), FigureMotionMath.PhaseFor("dragonknight"));
            Assert.That(FigureMotionMath.PhaseFor("x"), Is.InRange(0f, FigureMotionMath.BreathPeriod));
            Assert.AreEqual(0f, FigureMotionMath.PhaseFor(null));
        }

        [Test]
        public void TheFigureMaths_AgreeWithMotionKit()
        {
            Assert.AreEqual(MotionKit.BreathPeriod, FigureMotionMath.BreathPeriod);
            Assert.AreEqual(MotionKit.BreathScale, FigureMotionMath.BreathScale);
            Assert.AreEqual(MotionKit.BreathBobPx, FigureMotionMath.BreathBobPx);
            Assert.AreEqual(MotionKit.ShadowAlpha, FigureMotionMath.ShadowAlpha);
            Assert.AreEqual(MotionKit.WobbleWeight(0.8f), FigureMotionMath.BreathWeight(0.8f));
        }

        // ---------- buildings ----------

        [Test]
        public void TheTorch_FlickersWithinItsBand_AndHoldsSteadyUnderReducedMotion()
        {
            for (float t = 0f; t < 10f; t += 0.07f) Assert.That(BuildingAmbienceMath.TorchAt(t, false), Is.InRange(0.5f, 1f));
            Assert.AreEqual(BuildingAmbienceMath.TorchAt(0f, true), BuildingAmbienceMath.TorchAt(3.3f, true));
            Assert.AreEqual(BuildingAmbienceMath.WindowAt(0f, true), BuildingAmbienceMath.WindowAt(9f, true));
            for (float t = 0f; t < 20f; t += 0.3f) Assert.That(BuildingAmbienceMath.WindowAt(t, false), Is.InRange(0.59f, 1.01f));
        }

        [Test]
        public void TheSmoke_RisesAndFadesAtBothEnds_AndTheBannerPoleIsFixed()
        {
            Assert.AreEqual(0f, BuildingAmbienceMath.SmokeAlpha(0f), 1e-5f);
            Assert.AreEqual(0f, BuildingAmbienceMath.SmokeAlpha(1f), 1e-5f);
            Assert.AreEqual(0.5f, BuildingAmbienceMath.SmokeAlpha(0.5f), 1e-5f);
            Assert.That(BuildingAmbienceMath.SmokeProgress(123.4f, 2f), Is.InRange(0f, 1f));
            Assert.AreEqual(0f, BuildingAmbienceMath.BannerOffsetPx(1.7f, 0f, false));
            Assert.AreEqual(0f, BuildingAmbienceMath.BannerOffsetPx(1.7f, 1f, true), "Reduced Motion: the banner stands still");
        }

        [Test]
        public void TheJson_IsClampedAndCapped_AndABrokenFileMeansNoAmbience()
        {
            string json = "{\"buildings\":[{\"id\":\"Tavern\",\"torches\":[{\"x\":-3,\"y\":9,\"w\":0,\"h\":0}],\"smoke\":[" + string.Join(",", System.Linq.Enumerable.Repeat("{\"x\":0.5,\"y\":0.9}", 20)) + "]}]}";
            BuildingAmbienceFile f = BuildingAmbienceData.Parse(json);
            BuildingAmbienceEntry e = BuildingAmbienceData.Find(f, "tavern");
            Assert.IsNotNull(e, "the id match ignores case");
            Assert.AreEqual(0f, e.torches[0].x);
            Assert.AreEqual(1f, e.torches[0].y);
            Assert.AreEqual(BuildingAmbienceMath.MaxAnchorsPerKind, e.smoke.Length);
            Assert.AreEqual(0, e.windows.Length);
            Assert.IsNull(BuildingAmbienceData.Find(f, "Castle"));
            Assert.AreEqual(0, BuildingAmbienceData.Parse("not json").buildings.Length);
            Assert.AreEqual(0, BuildingAmbienceData.Parse(null).buildings.Length);
        }

        [Test]
        public void TheShippedJson_Parses()
        {
            var asset = Resources.Load<TextAsset>(BuildingAmbienceData.Resource);
            Assert.IsNotNull(asset);
            Assert.IsNotNull(BuildingAmbienceData.Parse(asset.text).buildings);
        }

        // ---------- the rigs ----------

        private static VertexHelper Quad100x200()
        {
            var vh = new VertexHelper();
            vh.AddVert(new Vector3(-50f, -100f), Color.white, Vector2.zero);
            vh.AddVert(new Vector3(-50f, 100f), Color.white, Vector2.up);
            vh.AddVert(new Vector3(50f, 100f), Color.white, Vector2.one);
            vh.AddVert(new Vector3(50f, -100f), Color.white, Vector2.right);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
            return vh;
        }

        private FigureMotionRig NewRig(float heightPx)
        {
            _go = new GameObject("FigureRigHost", typeof(RectTransform), typeof(Canvas));
            var imgGo = new GameObject("Figure", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(_go.transform, false);
            ((RectTransform)imgGo.transform).sizeDelta = new Vector2(heightPx / 2f, heightPx);
            return FigureMotionRig.Attach(imgGo.GetComponent<Image>(), "elfangel");
        }

        [Test]
        public void TheFigureRig_SubdividesTheQuadIntoAnEightByEightGrid_WithLocalCoordinatesAndPhase()
        {
            FigureMotionRig rig = NewRig(200f);
            Assert.IsNotNull(rig);
            Assert.AreEqual("elfangel", rig.FigureId);
            Assert.AreSame(rig, FigureMotionRig.Attach(rig.GetComponent<Image>(), "elfangel"), "attaching twice keeps one rig");
            rig.SetTimeForTests(0f);
            VertexHelper vh = Quad100x200();
            rig.ModifyMesh(vh);
            Assert.AreEqual((FigureMeshGrid.Cells + 1) * (FigureMeshGrid.Cells + 1), vh.currentVertCount, "a 9 x 9 grid, not four corners (four corners can only shear)");
            Assert.AreEqual(FigureMeshGrid.Cells * FigureMeshGrid.Cells * 6, vh.currentIndexCount);
            var v = new UIVertex();
            vh.PopulateUIVertex(ref v, vh.currentVertCount - 1);
            Assert.AreEqual(1f, v.uv1.x, 1e-4f);
            Assert.AreEqual(1f, v.uv1.y, 1e-4f, "the last vertex is the top-right: the head");
            Assert.AreEqual(200f, v.uv2.y, 1e-3f, "the rect height in pixels (negative would mean rim light only)");
            Assert.AreEqual(FigureMotionMath.PhaseFor("elfangel"), v.uv2.x, 1e-4f);
            if (MotionShaderMaterials.Figure != null) Assert.AreSame(MotionShaderMaterials.Figure, rig.GetComponent<Image>().material, "one shared material");
        }

        [Test]
        public void TheHead_RisesAtLeastSixPixels_AtThePeakOfTheBreath_AndTheFeetStay()
        {
            MotionPolicy.ReduceMotion = false;
            FigureMotionRig rig = NewRig(780f);
            float peak = 1.6f - FigureMotionMath.PhaseFor("elfangel");      // the wave is 1 at half the 3.2 s period
            rig.SetTimeForTests(peak);
            VertexHelper vh = new VertexHelper();
            vh.AddVert(new Vector3(-100f, -390f), Color.white, Vector2.zero); vh.AddVert(new Vector3(-100f, 390f), Color.white, Vector2.up);
            vh.AddVert(new Vector3(100f, 390f), Color.white, Vector2.one); vh.AddVert(new Vector3(100f, -390f), Color.white, Vector2.right);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
            ((RectTransform)rig.transform).sizeDelta = new Vector2(200f, 780f);
            rig.ModifyMesh(vh);
            var head = new UIVertex(); vh.PopulateUIVertex(ref head, vh.currentVertCount - 1);
            var foot = new UIVertex(); vh.PopulateUIVertex(ref foot, 0);
            Assert.GreaterOrEqual(head.position.y - 390f, 6f, "the head rises at least 6 px (about 12 px on a 780 px figure)");
            Assert.AreEqual(-390f, foot.position.y, 1e-3f, "the feet do not move");
            Assert.AreNotEqual(100f, head.position.x, "the cape sways the top edge sideways");
        }

        [Test]
        public void ReducedMotion_AndRimOnly_LeaveTheMeshFlat()
        {
            FigureMotionRig rig = NewRig(200f);
            rig.SetTimeForTests(1.6f - FigureMotionMath.PhaseFor("elfangel"));
            MotionPolicy.ReduceMotion = true;
            VertexHelper vh = Quad100x200();
            rig.ModifyMesh(vh);
            var head = new UIVertex(); vh.PopulateUIVertex(ref head, vh.currentVertCount - 1);
            Assert.AreEqual(100f, head.position.y, 1e-3f);
            Assert.AreEqual(50f, head.position.x, 1e-3f);
            MotionPolicy.ReduceMotion = false;
            rig.RimOnly = true;
            vh = Quad100x200();
            rig.ModifyMesh(vh);
            vh.PopulateUIVertex(ref head, vh.currentVertCount - 1);
            Assert.AreEqual(100f, head.position.y, 1e-3f, "RimOnly: no breathing");
            Assert.Less(head.uv2.y, 0f, "RimOnly: the shader gets a negative rect height");
        }

        [Test]
        public void ASpriteMesh_ThatIsNotAPlainQuad_IsStillWarped_VertexByVertex()
        {
            MotionPolicy.ReduceMotion = false;
            FigureMotionRig rig = NewRig(200f);
            rig.SetTimeForTests(1.6f - FigureMotionMath.PhaseFor("elfangel"));
            var vh = new VertexHelper();      // a tight sprite mesh: more than four vertices
            vh.AddVert(new Vector3(-30f, -100f), Color.white, Vector2.zero);
            vh.AddVert(new Vector3(30f, -100f), Color.white, Vector2.right);
            vh.AddVert(new Vector3(-40f, 20f), Color.white, Vector2.up);
            vh.AddVert(new Vector3(40f, 20f), Color.white, Vector2.one);
            vh.AddVert(new Vector3(0f, 100f), Color.white, Vector2.one);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(1, 3, 2); vh.AddTriangle(2, 3, 4);
            rig.ModifyMesh(vh);
            Assert.AreEqual("mesh", rig.LastPath);
            float top = float.MinValue;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); if (Mathf.Approximately(v.uv1.y, 1f)) top = v.position.y; }
            Assert.Greater(top, 100f + 5f, "the topmost vertex rose");
            StringAssert.Contains("path=mesh", rig.Diagnostics);
        }

        [Test]
        public void TheRig_ReportsWhatItDid()
        {
            FigureMotionRig rig = NewRig(200f);
            Assert.AreEqual(0, rig.ModifyCalls);
            rig.SetTimeForTests(0.5f);
            rig.ModifyMesh(Quad100x200());
            Assert.AreEqual("grid", rig.LastPath);
            Assert.AreEqual((FigureMeshGrid.Cells + 1) * (FigureMeshGrid.Cells + 1), rig.LastVertexCount);
            Assert.AreEqual(0.5f, rig.LastTime, 1e-5f);
            StringAssert.Contains("verts=81", rig.Diagnostics);
        }

        [Test]
        public void TheWarpOffset_IsTheBreathUpAndTheCapeAcross()
        {
            Vector2 o = FigureMotionMath.WarpOffsetPx(1.6f, 0f, 1f, 780f, false);
            Assert.GreaterOrEqual(o.y, 6f);
            Assert.AreEqual(Vector2.zero, FigureMotionMath.WarpOffsetPx(1.6f, 0f, 0f, 780f, false), "the feet");
            Assert.AreEqual(0f, FigureMotionMath.WarpOffsetPx(1.6f, 0f, 0.5f, 780f, false).x, "no cape below 70 percent");
            Assert.AreEqual(Vector2.zero, FigureMotionMath.WarpOffsetPx(1.6f, 0f, 1f, 780f, true));
        }

        // ---------- the ambience CPU drive ----------

        [Test]
        public void TheAmbienceColour_CarriesTheKindAndTheIntensity()
        {
            for (int mode = 0; mode <= 3; mode++) Assert.AreEqual(mode, BuildingAmbienceRig.DecodeMode(BuildingAmbienceRig.Encode(mode, 0.4f)));
            Assert.AreEqual(0.4f, BuildingAmbienceRig.Encode(1, 0.4f).a, 1e-6f);
        }

        [Test]
        public void UnderReducedMotion_TheTorchHoldsASteadyGlow_AndTheSmokeStandsStill()
        {
            BuildingAmbienceData.SetForTests(BuildingAmbienceData.Parse("{\"buildings\":[{\"id\":\"Tavern\",\"torches\":[{\"x\":0.2,\"y\":0.5}],\"smoke\":[{\"x\":0.6,\"y\":0.5}],\"banners\":[{\"x\":0.9,\"y\":0.8}]}]}"));
            _go = new GameObject("BuildingHost", typeof(RectTransform), typeof(Canvas));
            var imgGo = new GameObject("Tavern", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(_go.transform, false);
            ((RectTransform)imgGo.transform).sizeDelta = new Vector2(400f, 300f);
            BuildingAmbienceRig rig = BuildingAmbienceRig.Attach(imgGo.GetComponent<Image>(), "Tavern");
            if (MotionShaderMaterials.Building == null) { Assert.Pass("no shader on this machine"); return; }
            Transform torch = imgGo.transform.Find("Torch_0"), smoke = imgGo.transform.Find("Smoke_1");
            Assert.IsNotNull(torch); Assert.IsNotNull(smoke);
            MotionPolicy.ReduceMotion = false;
            float a0 = 0f, a1 = 0f;
            rig.Tick(0f); a0 = torch.GetComponent<RawImage>().color.a;
            rig.Tick(0.13f); a1 = torch.GetComponent<RawImage>().color.a;
            Assert.AreNotEqual(a0, a1, "the torch flickers");
            MotionPolicy.ReduceMotion = true;
            rig.Tick(0f); float r0 = torch.GetComponent<RawImage>().color.a; Vector2 s0 = ((RectTransform)smoke).offsetMin;
            rig.Tick(2.9f); float r1 = torch.GetComponent<RawImage>().color.a; Vector2 s1 = ((RectTransform)smoke).offsetMin;
            Assert.AreEqual(r0, r1, "a steady glow");
            Assert.AreEqual(s0, s1, "the smoke stands still");
        }

        [Test]
        public void TwoFigures_ShareOneMaterial_AndTwoBuildingsShareTheOther()
        {
            Assert.AreSame(MotionShaderMaterials.Figure, MotionShaderMaterials.Figure);
            Assert.AreSame(MotionShaderMaterials.Building, MotionShaderMaterials.Building);
            if (MotionShaderMaterials.Figure != null && MotionShaderMaterials.Building != null) Assert.AreNotSame(MotionShaderMaterials.Figure, MotionShaderMaterials.Building);
        }

        [Test]
        public void TheBuildingRig_PlacesOneQuadPerAnchor_UnderTheBuildingImage()
        {
            BuildingAmbienceData.SetForTests(BuildingAmbienceData.Parse("{\"buildings\":[{\"id\":\"Tavern\",\"torches\":[{\"x\":0.2,\"y\":0.5},{\"x\":0.8,\"y\":0.5}],\"smoke\":[{\"x\":0.6,\"y\":0.9}],\"windows\":[{\"x\":0.4,\"y\":0.4}],\"banners\":[{\"x\":0.9,\"y\":0.8}]}]}"));
            _go = new GameObject("BuildingHost", typeof(RectTransform), typeof(Canvas));
            var imgGo = new GameObject("Tavern", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(_go.transform, false);
            BuildingAmbienceRig rig = BuildingAmbienceRig.Attach(imgGo.GetComponent<Image>(), "Tavern");
            if (MotionShaderMaterials.Building == null) { Assert.AreEqual(0, rig.SpawnedCountForTests, "no shader, no quads"); return; }
            Assert.AreEqual(5, rig.SpawnedCountForTests);
            Assert.AreEqual(5, imgGo.transform.childCount);
            Assert.AreEqual(0, BuildingAmbienceRig.Attach(imgGo.GetComponent<Image>(), "NoSuchBuilding").SpawnedCountForTests, "an unlisted building gets nothing");
        }

        // ---------- the shaders ----------

        private static string ShaderText(string name) => File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Shaders", name + ".shader"));

        [Test]
        public void TheShaders_AreGles3AndVulkanSafe_NoGrabPass_AndKeepTheReducedMotionSwitch()
        {
            foreach (string n in new[] { "FigureMotion", "BuildingAmbience" })
            {
                string s = ShaderText(n);
                StringAssert.DoesNotContain("GrabPass", s, n);
                StringAssert.DoesNotContain("tex2Dlod", s, n);
                StringAssert.Contains("#pragma target 3.0", s, n);
                if (n == "FigureMotion") StringAssert.Contains("_MOD_ReduceMotion", s, n);      // the building shader takes Reduced Motion from the CPU (MT-64)
                StringAssert.Contains("Fallback \"UI/Default\"", s, n);
                StringAssert.Contains("_ClipRect", s, n);
            }
        }

        [Test]
        public void TheFigureShader_HasEveryEffect_WithTheSpecConstants()
        {
            string s = ShaderText("FigureMotion");
            StringAssert.Contains("CapeStart = 0.7", s);
            StringAssert.Contains("RimStrength = 0.18", s);
            StringAssert.Contains("BreathPeriod = 3.2", s);
            StringAssert.Contains("ShadowAlpha = 0.35", s);
            StringAssert.Contains("float2(-0.7071068, 0.7071068)", s);
            StringAssert.Contains("emissive", s);
            StringAssert.Contains("shadow", s);
        }

        [Test]
        public void TheBuildingShader_HasTorchWindowSmokeAndBanner()
        {
            string s = ShaderText("BuildingAmbience");
            StringAssert.Contains("torch", s);
            StringAssert.Contains("window", s);
            StringAssert.Contains("smoke", s);
            StringAssert.Contains("banner", s);
            StringAssert.DoesNotContain("_Time", s, "the building shader has no time term: the CPU drives it (MT-64)");
        }

        [Test]
        public void TheShaderConstants_MatchTheCSharpMirror()
        {
            Assert.AreEqual(8f, BuildingAmbienceMath.SmokePeriod);
            Assert.AreEqual(4f, BuildingAmbienceMath.BannerAmplitudePx);
            Assert.AreEqual(4f, FigureMotionMath.CapeAmplitudePx);
            Assert.AreEqual(0.7f, FigureMotionMath.CapeStart);
        }
    }
}
