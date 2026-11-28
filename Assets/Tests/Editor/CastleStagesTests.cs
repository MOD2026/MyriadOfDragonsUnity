using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-407: ONE castle, two places. The level-to-stage rule, the data table, the stage model pick (stage 5 stands in for every stage until AN delivers the others), the impostor names and the team recolour; plus a render of the impostor from the stage-5 model.</summary>
    public class CastleStagesTests
    {
        [SetUp] public void SetUp() { CastleStages.ResetForTests(); }
        [TearDown] public void TearDown() { CastleStages.ResetForTests(); }

        [Test]
        public void TheDataTable_HasFiveRisingStages_FromLevelOne_UnderTheLevelCap()
        {
            IReadOnlyList<int> starts = CastleStages.StageStartLevels;
            Assert.AreEqual(CastleStages.StageCount, starts.Count);
            Assert.AreEqual(1, starts[0]);
            for (int i = 1; i < starts.Count; i++) Assert.Greater(starts[i], starts[i - 1], "stages rise");
            Assert.LessOrEqual(starts[starts.Count - 1], PlayerEmpireData.MaxCastleLevel, "the last stage starts at or below the cap");
        }

        [Test]
        public void TheStageRule_IsMonotonic_CoversEveryLevel_AndHitsEveryStage()
        {
            int last = 0; var seen = new HashSet<int>();
            for (int level = 1; level <= PlayerEmpireData.MaxCastleLevel; level++)
            {
                int stage = CastleStages.StageOf(level);
                Assert.GreaterOrEqual(stage, last, "level " + level + ": a higher level never has a lower stage");
                Assert.That(stage, Is.InRange(1, CastleStages.StageCount));
                last = stage; seen.Add(stage);
            }
            Assert.AreEqual(CastleStages.StageCount, seen.Count, "every stage is reachable");
            Assert.AreEqual(1, CastleStages.StageOf(1)); Assert.AreEqual(CastleStages.StageCount, CastleStages.StageOf(PlayerEmpireData.MaxCastleLevel));
        }

        [Test]
        public void TheStageRule_ClampsOutOfRangeLevels()
        {
            Assert.AreEqual(1, CastleStages.StageOf(0)); Assert.AreEqual(1, CastleStages.StageOf(-5));
            Assert.AreEqual(CastleStages.StageCount, CastleStages.StageOf(999));
        }

        [Test]
        public void EqualBands_AreTheDefault_WhenTheFileIsMissingOrUnusable()
        {
            int[] bands = CastleStages.EqualBands(30);
            Assert.AreEqual(new[] { 1, 7, 13, 19, 25 }, bands, "equal bands of six over the cap of 30");
            Assert.IsNull(CastleStages.ParseMinLevels("{ not json"));
            Assert.IsNull(CastleStages.ParseMinLevels("{\"stages\":[{\"stage\":1,\"minLevel\":1}]}"), "five stages are required");
            Assert.IsNull(CastleStages.ParseMinLevels("{\"stages\":[{\"stage\":1,\"minLevel\":2},{\"stage\":2,\"minLevel\":7},{\"stage\":3,\"minLevel\":13},{\"stage\":4,\"minLevel\":19},{\"stage\":5,\"minLevel\":25}]}"), "stage 1 starts at level 1");
            Assert.IsNull(CastleStages.ParseMinLevels("{\"stages\":[{\"stage\":1,\"minLevel\":1},{\"stage\":2,\"minLevel\":7},{\"stage\":3,\"minLevel\":7},{\"stage\":4,\"minLevel\":19},{\"stage\":5,\"minLevel\":25}]}"), "stages must rise");
            Assert.AreEqual(new[] { 1, 7, 13, 19, 25 }, CastleStages.ParseMinLevels(Resources.Load<TextAsset>(CastleStages.ConfigResource).text), "the shipped file");
        }

        [Test]
        public void TheModelPick_UsesTheStagesOwnModel_ElseStageFive_ElseAnyCastle()
        {
            string[] all = { "Castle_textured_40k_v2", "Castle_tencent_v31_multiview_1p5m", "Castle_S3_model", "Gate_textured" };
            Assert.AreEqual("Castle_S3_model", CastleStages.PickModel(all, n => n, 3), "the stage's own file");
            Assert.AreEqual("Castle_tencent_v31_multiview_1p5m", CastleStages.PickModel(all, n => n, 1), "stage 5 (the Tencent stand-in) is built first for every stage");
            Assert.AreEqual("Castle_S5_final", CastleStages.PickModel(new[] { "Castle_S5_final", "Castle_textured" }, n => n, 2), "an explicit stage-5 file");
            Assert.AreEqual("Castle_textured_40k_v2", CastleStages.PickModel(new[] { "Castle_textured_40k_v2", "Gate_x" }, n => n, 4), "else any castle");
            Assert.IsNull(CastleStages.PickModel(new[] { "Gate_x" }, n => n, 1), "no castle at all");
        }

        [Test]
        public void ThePilotsCastlePick_FollowsTheStage_AndTheTriangleBudget()
        {
            GameObject low = Tri("Castle_textured_40k_v2", 40000), five = Tri("Castle_tencent_v31", 100000), three = Tri("Castle_S3_a", 50000);
            try
            {
                var all = new[] { low, five, three };
                Assert.AreSame(three, EmpireWorldPilot.PickCastle(all, 3, int.MaxValue));
                Assert.AreSame(five, EmpireWorldPilot.PickCastle(all, 1, int.MaxValue));
                Assert.AreSame(low, EmpireWorldPilot.PickCastle(all, 5, 60000), "Low never loads more than about 60k triangles");
            }
            finally { foreach (GameObject g in new[] { low, five, three }) Object.DestroyImmediate(g); }
        }

        private static GameObject Tri(string name, int triangles)
        {
            var go = new GameObject(name); var mesh = new Mesh(); var idx = new int[triangles * 3];
            for (int i = 0; i < idx.Length; i += 3) { idx[i] = 0; idx[i + 1] = 1; idx[i + 2] = 2; }
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }; mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; return go;
        }

        [Test]
        public void TheImpostorNames_FollowTheStageAndTheTeam()
        {
            Assert.AreEqual("Castle3D_S1", CastleStages.ImpostorName(1, CastleStages.Team.Own));
            Assert.AreEqual("Castle3D_S5_Grey", CastleStages.ImpostorName(5, CastleStages.Team.Grey));
            Assert.AreEqual("Castle3D_S3_Red", CastleStages.ImpostorName(3, CastleStages.Team.Red));
            Assert.AreEqual("UI/WorldMap3DV1/buildings/Castle3D_S2", CastleStages.ImpostorPath(2, CastleStages.Team.Own));
            Assert.AreEqual("Castle3D_S5", CastleStages.ImpostorName(99, CastleStages.Team.Own), "an out-of-range stage clamps");
        }

        [Test]
        public void TheMapCastlePiece_UsesTheImpostor_WhenItExists_AndTheOldSpriteOtherwise()
        {
            string piece = MyriadOfDragons.WorldMap.WorldMapRealmView.CastlePiece(MyriadOfDragons.WorldMap.MarkerKind.BaseOwn, 28);
            string impostor = CastleStages.ImpostorName(CastleStages.StageOf(28), CastleStages.Team.Own);
            bool generated = Resources.Load<Sprite>(CastleStages.ImpostorFolder + impostor) != null;
            if (generated) Assert.AreEqual(impostor, piece, "the map and the Empire show the same castle");
            else Assert.AreEqual("Citadel_Blue_B6", piece, "until the impostors are rendered the map keeps its existing sprites");
        }

        [Test]
        public void TheEmpireHomeAndTheWorldMap_ShowTheSameCastleStage_AtEveryLevel()
        {
            string scratch = Path.Combine(Path.GetTempPath(), "MoDCastleParity_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(scratch); MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            try
            {
                var levels = new List<int>();
                foreach (int start in CastleStages.StageStartLevels) { levels.Add(start); levels.Add(start + 1); if (start > 1) levels.Add(start - 1); }
                levels.Add(PlayerEmpireData.MaxCastleLevel);
                foreach (int level in levels.Distinct())
                {
                    MyriadOfDragons.Data.SaveManager.SaveData.castleLevel = level;
                    EmpireWorldPilot home = EmpireWorldPilot.OpenHome(null);
                    int empireStage = home.CastleStage; EmpireWorldPilot.Close();
                    Assert.AreEqual(CastleStages.StageOf(level), empireStage, "level " + level + ": the Empire castle shows the level's stage");
                    // the map marker for the same level resolves to the same stage's impostor (or, before the PNGs exist, the old band sprite: then only the stage rule is compared)
                    string expected = CastleStages.ImpostorName(empireStage, CastleStages.Team.Own);
                    string piece = MyriadOfDragons.WorldMap.WorldMapRealmView.CastlePiece(MyriadOfDragons.WorldMap.MarkerKind.BaseOwn, level);
                    if (CastleStages.ImpostorPiece(true, level) != null) Assert.AreEqual(expected, piece, "level " + level + ": the map shows the Empire's stage");
                    Assert.AreEqual(empireStage, CastleStages.StageOf(level), "level " + level);
                }
            }
            finally
            {
                EmpireWorldPilot.Close();
                MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride(); MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
                if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
            }
        }

        [Test]
        public void TheRecolour_KeepsAlpha_ShiftsTheHue_AndGreysByLoweringSaturation()
        {
            var blue = new Color32[] { new Color32(40, 80, 220, 255), new Color32(40, 80, 220, 128), new Color32(0, 0, 0, 0) };
            Color32[] red = CastleStages.Recolor(blue, CastleStages.RedHueShift, 1f);
            Color.RGBToHSV(red[0], out float hRed, out _, out _); Color.RGBToHSV(blue[0], out float hBlue, out _, out _);
            Assert.AreEqual(Mathf.Repeat(hBlue + CastleStages.RedHueShift, 1f), hRed, 0.02f, "the blue roofs turn red");
            Assert.Greater(red[0].r, red[0].b, "red now dominates");
            Assert.AreEqual(128, red[1].a, "alpha is kept"); Assert.AreEqual(0, red[2].a);
            Color32[] grey = CastleStages.Recolor(blue, 0f, CastleStages.GreySaturation);
            Color.RGBToHSV(grey[0], out _, out float sGrey, out _); Color.RGBToHSV(blue[0], out _, out float sBlue, out _);
            Assert.Less(sGrey, sBlue * 0.3f, "grey is far less saturated");
        }

        [Test]
        public void TheImpostorTool_RendersTheStageFiveModel_AsATransparentPng_AtTheGameCameraAngle()
        {
            GameObject model = MyriadOfDragons.Editor.CastleImpostorTool.FindStageModel(1);      // stage 5 stands in for stage 1
            if (model == null) Assert.Ignore("no castle model in Assets/Pilot3D_Dev");
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_pilot_empire_3d_work", "impostors");
            Assert.IsTrue(MyriadOfDragons.Editor.CastleImpostorTool.RenderStageFiles(1, dir));
            foreach (string suffix in new[] { "", "_Grey", "_Red" })
            {
                string path = Path.Combine(dir, "Castle3D_S1" + suffix + ".png");
                FileAssert.Exists(path);
                var t = new Texture2D(2, 2); Assert.IsTrue(ImageConversion.LoadImage(t, File.ReadAllBytes(path)));
                Assert.AreEqual(MyriadOfDragons.Editor.CastleImpostorTool.Width, t.width, "512 px wide");
                Color32[] px = t.GetPixels32();
                Assert.IsTrue(px.Any(p => p.a == 0), suffix + ": has transparent pixels around the castle");
                Assert.IsTrue(px.Any(p => p.a > 200), suffix + ": has opaque castle pixels");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void TheCastleFootprintWidth_GrowsWithEveryStage()
        {
            for (int stage = 2; stage <= CastleStages.StageCount; stage++)
                Assert.Greater(CastleStages.WidthOf(stage), CastleStages.WidthOf(stage - 1), "stage " + stage + " is wider than stage " + (stage - 1));
            Assert.Greater(CastleStages.WidthOf(1), 0f);
            Assert.AreEqual(CastleStages.WidthOf(1), CastleStages.WidthOf(0), "out-of-range stages clamp");
        }
    }
}
