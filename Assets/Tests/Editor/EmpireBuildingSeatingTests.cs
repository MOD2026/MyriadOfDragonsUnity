using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1789 (pass 4): the pure seating of the 11 real building models on the layout: each stands on its terrace, inside its deck polygon, sunk by 3 percent, scaled by its measured fit; the LOD follows the device tier. Written, NOT run.</summary>
    public class EmpireBuildingSeatingTests
    {
        private static Layout3DFile F => EmpireLayout3D.Load();

        [Test]
        public void ElevenBuildings_EachWithAPrefabAndAFit()
        {
            Layout3DFile f = F; Assert.AreEqual(11, f.landmarks.Length);
            foreach (Layout3DLandmark l in f.landmarks) { Assert.IsFalse(string.IsNullOrEmpty(l.prefab), l.kind); Assert.Greater(l.fit, 0f, l.kind); }
        }

        [Test]
        public void EachBuilding_StandsInsideItsDeckPolygon_OnItsTerrace_WithinAFewMetresOfItsPlace()
        {
            Layout3DFile f = F;
            foreach (Layout3DLandmark l in f.landmarks)
            {
                EmpireBuildingSeat s = EmpireBuildingSeating.Seat(f, l);
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
                Assert.AreEqual(l.terrace, s.Terrace);
                Assert.IsTrue(EmpireBuildingSeating.PointInPolygon(s.Position.x, s.Position.z, t.polygon), l.kind + " must stand inside " + l.terrace);
                Assert.LessOrEqual(s.MovedMetres, 4f, l.kind + " moved " + s.MovedMetres + " m to get inside its deck");
                if (EmpireBuildingSeating.PointInPolygon(l.x, l.z, t.polygon)) Assert.AreEqual(0f, s.MovedMetres, 1e-4f, l.kind + " was already inside: not moved");
            }
        }

        [Test]
        public void EachBuilding_SitsAtTheDeckHeightMinusTheThreePercentSink_ScaledByItsFit()
        {
            Layout3DFile f = F;
            foreach (Layout3DLandmark l in f.landmarks)
            {
                EmpireBuildingSeat s = EmpireBuildingSeating.Seat(f, l);
                Layout3DTerrace t = EmpireLayout3D.TerraceOf(f, l.terrace);
                Assert.AreEqual(t.y - l.sink * l.h * l.scale, s.Position.y, 1e-3f, l.kind + " base height");
                Assert.Less(s.Position.y, t.y, l.kind + " is sunk into the deck"); Assert.Greater(s.Position.y, t.y - 0.05f * l.h * l.scale - 0.01f, l.kind + ": the sink is small");
                Assert.AreEqual(l.fit * l.scale, s.Scale, 1e-4f, l.kind + " scale"); Assert.AreEqual(l.yaw, s.YawDegrees, 1e-4f, l.kind + " yaw");
                Assert.AreEqual(l.norm[0] * s.Scale, l.w * l.scale, l.w * 0.02f + 0.02f, l.kind + ": the model footprint (norm x scale) is the footprint of the layout");
            }
        }

        [Test]
        public void BuildingsThatWereInsideTheirDeck_StillProjectOntoTheirUX109Pixel()
        {
            Layout3DFile f = F;
            foreach (Layout3DLandmark l in f.landmarks)
            {
                EmpireBuildingSeat s = EmpireBuildingSeating.Seat(f, l);
                if (s.MovedMetres > 0f) continue;
                Vector2 p = EmpireLayout3D.ProjectToPixel(f.camera, s.Position);
                Assert.Less(Vector2.Distance(p, new Vector2(l.scenePx[0], l.scenePx[1])), 4f, l.kind);
            }
        }

        [Test]
        public void Lod_FollowsTheTier_AndTheLowTierKeepsTheSprites()
        {
            Assert.AreEqual(0, EmpireBuildingSeating.LodFor(DeviceTier.High)); Assert.AreEqual(1, EmpireBuildingSeating.LodFor(DeviceTier.Mid)); Assert.AreEqual(2, EmpireBuildingSeating.LodFor(DeviceTier.Lite)); Assert.AreEqual(-1, EmpireBuildingSeating.LodFor(DeviceTier.Low));
            Assert.IsNull(EmpireBuildingSeating.MeshAssetPath("Castle_S1", 0)); Assert.AreEqual("Baked3D/Meshes/Castle_S1_lod1", EmpireBuildingSeating.MeshAssetPath("Castle_S1", 1)); Assert.AreEqual("Baked3D/Meshes/Castle_S1_lod2", EmpireBuildingSeating.MeshAssetPath("Castle_S1", 2));
            Assert.IsNull(EmpireBuildingSeating.MeshAssetPath("Castle_S1", -1)); Assert.IsNull(EmpireBuildingSeating.MeshAssetPath(null, 1));
        }

        [Test]
        public void Builder_PlacesOneObjectPerLandmark_FallsBackToABoxWithoutAPrefab_AndSkipsTheLowTier()
        {
            Layout3DFile f = F; var root = new GameObject("PlacementTestRoot");
            try
            {
                var loaded = new List<string>();
                GameObject built = EmpireLayoutBuildings.Build(f, root.transform, DeviceTier.Mid, path => { loaded.Add(path); return null; }, path => null);
                Assert.IsNotNull(built); Assert.AreEqual(11, built.transform.childCount, "one object per landmark");
                Assert.AreEqual(11, loaded.Count); Assert.IsTrue(loaded.TrueForAll(p => p.StartsWith("Baked3D/")), "prefabs are asked for under Baked3D");
                foreach (Transform c in built.transform) Assert.IsNotNull(c.GetComponent<MeshFilter>(), c.name + ": the grey box stands in for a missing prefab");
                Assert.IsNull(EmpireLayoutBuildings.Build(f, root.transform, DeviceTier.Low, path => null, path => null), "Low keeps the sprite Home: no 3D buildings");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Builder_SwapsInTheLodMesh_ForTheTier_AndScalesAndSeatsEachPrefab()
        {
            Layout3DFile f = F; var root = new GameObject("PlacementTestRoot2"); var proto = new GameObject("proto"); proto.AddComponent<MeshFilter>(); proto.AddComponent<MeshRenderer>();
            var lodMesh = new Mesh { name = "lod1" };
            try
            {
                GameObject built = EmpireLayoutBuildings.Build(f, root.transform, DeviceTier.Mid, path => proto, path => path.EndsWith("_lod1") ? lodMesh : null);
                Layout3DLandmark castle = System.Array.Find(f.landmarks, l => l.kind == "Castle");
                Transform tr = built.transform.Find("Building_Castle"); Assert.IsNotNull(tr);
                Assert.AreSame(lodMesh, tr.GetComponent<MeshFilter>().sharedMesh, "the LOD mesh of the tier is used");
                EmpireBuildingSeat s = EmpireBuildingSeating.Seat(f, castle);
                Assert.AreEqual(s.Position.x, tr.localPosition.x, 1e-3f); Assert.AreEqual(s.Position.y, tr.localPosition.y, 1e-3f); Assert.AreEqual(s.Scale, tr.localScale.x, 1e-4f);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(proto); Object.DestroyImmediate(lodMesh); }
        }

        [Test]
        public void GreyBox_WithoutLandmarkBoxes_HasTheDecksButNoLandmarks()
        {
            Layout3DFile f = F; GameObject withBoxes = EmpireGreyBox.Build(f), without = EmpireGreyBox.Build(f, null, landmarkBoxes: false);
            try
            {
                Assert.IsNotNull(withBoxes.transform.Find("Landmark_Castle")); Assert.IsNull(without.transform.Find("Landmark_Castle"));
                Assert.IsNotNull(without.transform.Find("Deck_T1"));
            }
            finally { Object.DestroyImmediate(withBoxes); Object.DestroyImmediate(without); }
        }
    }
}
