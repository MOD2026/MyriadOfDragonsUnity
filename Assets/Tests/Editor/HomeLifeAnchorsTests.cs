using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-479b: the life anchors of all the Home buildings. Billboards: fractions of the sprite rect, all inside the unit rect. Baked prefabs: the metre anchors, checked against the REAL mesh bounds of every baked variant, placed the way the Home places them. Not compiled or run here.</summary>
    public class HomeLifeAnchorsTests
    {
        private static FractionBuilding[] Fractions() => HomeBillboardAnchors.Parse(Resources.Load<TextAsset>(EmpireWorldPilot.AnchorsResource).text);
        /// <summary>JsonUtility gives a missing array as an EMPTY array, not null: "has" means at least one point.</summary>
        private static bool Has(FractionPoint[] list) => list != null && list.Length > 0;
        private static FractionBuilding Of(string id) => HomeBillboardAnchors.Find(Fractions(), id);

        [Test]
        public void EveryFractionAnchor_LiesInsideTheUnitRect_ForAllFourBillboardBuildings()
        {
            FractionBuilding[] all = Fractions();
            Assert.IsNotNull(all);
            foreach (string id in new[] { "Academy", "Storage", "TrainingGrounds", "Quarry" })
            {
                FractionBuilding b = HomeBillboardAnchors.Find(all, id);
                Assert.IsNotNull(b, id);
                foreach (FractionPoint p in HomeBillboardAnchors.AllPoints(b)) Assert.IsTrue(HomeBillboardAnchors.InUnit(p), id + " (" + p.u + ", " + p.v + ")");
            }
        }

        [Test]
        public void TheEffectsAreOnTheBuildingsTheDecisionNamed()
        {
            Assert.IsTrue(Has(Of("TrainingGrounds").smoke)); Assert.IsTrue(Has(Of("Quarry").smoke));
            Assert.IsFalse(Has(Of("Storage").smoke), "storage has no smoke"); Assert.IsFalse(Has(Of("Academy").smoke));
            Assert.IsTrue(Has(Of("TrainingGrounds").banners)); Assert.IsFalse(Has(Of("Quarry").banners)); Assert.IsFalse(Has(Of("Storage").banners));
            Assert.IsTrue(Has(Of("Academy").windows)); Assert.IsFalse(Has(Of("Storage").windows));
        }

        [Test]
        public void TheSmokeIsAtTheTop_TheTorchesAtTheSides_TheFlagAtTheTopCorner()
        {
            foreach (FractionPoint p in Of("TrainingGrounds").smoke.Concat(Of("Quarry").smoke)) { Assert.AreEqual(0.5f, p.u, 0.1f, "top centre"); Assert.Greater(p.v, 0.5f); }
            foreach (FractionPoint p in Of("Storage").torches) Assert.IsTrue(p.u < 0.25f || p.u > 0.75f, "at the sides");
            FractionPoint flag = Of("TrainingGrounds").banners[0]; Assert.Greater(flag.v, 0.8f); Assert.IsTrue(flag.u < 0.2f || flag.u > 0.8f, "a top corner");
        }

        [Test]
        public void AFractionPoint_StandsOnTheQuadWhereTheFractionSays()
        {
            Vector3 w = HomeBillboardAnchors.WorldOf(new Vector3(10f, 2f, 5f), 0f, 8f, 6f, new FractionPoint { u = 1f, v = 1f });
            Assert.AreEqual(new Vector3(14f, 8f, 5f), w);
            Vector3 mid = HomeBillboardAnchors.WorldOf(new Vector3(10f, 2f, 5f), 90f, 8f, 6f, new FractionPoint { u = 0.5f, v = 0f });
            Assert.AreEqual(new Vector3(10f, 2f, 5f), mid);
            EmpireWorldPilot.BuildingAnchors metres = EmpireWorldPilot.AnchorsOfFractions(Of("Quarry"), 8f, 6f);
            Assert.AreEqual(0f, metres.smoke[0].x, 1.0f); Assert.AreEqual(Of("Quarry").smoke[0].v * 6f, metres.smoke[0].y, 0.001f);
        }

        // ------------------------------------------------------------------ the baked prefabs: real mesh bounds
        private static Bounds PlacedBounds(string prefab, float targetWidthOrHeight, bool byWidth, out Vector3 origin)
        {
            GameObject src = Resources.Load<GameObject>("Baked3D/" + prefab);
            Assert.IsNotNull(src, prefab);
            GameObject b = Object.Instantiate(src);
            try
            {
                b.transform.rotation = Quaternion.Euler(0f, EmpireWorldPilot.BuildingYawDegrees, 0f);
                Bounds bb = Of(b);
                float basis = byWidth ? Mathf.Max(bb.size.x, bb.size.z) : bb.size.y;
                b.transform.localScale *= targetWidthOrHeight / Mathf.Max(0.001f, basis);
                bb = Of(b);
                origin = new Vector3(bb.center.x, bb.min.y, bb.center.z);
                return bb;
            }
            finally { Object.DestroyImmediate(b); }
        }

        private static Bounds Of(GameObject g)
        {
            MeshRenderer[] rs = g.GetComponentsInChildren<MeshRenderer>(true);
            Assert.Greater(rs.Length, 0, g.name);
            Bounds bb = rs[0].bounds; for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);
            return bb;
        }

        private static IEnumerable<(string id, string prefab, float size, bool byWidth)> BakedVariants()
        {
            for (int s = 1; s <= CastleStages.StageCount; s++) foreach (string p in new[] { "Castle_S1", "Castle_S2", "Castle_S3" }) yield return ("Castle", p, CastleStages.WidthOf(s), true);
            foreach (string p in new[] { "Barracks_T1", "Barracks_T2" }) yield return ("Barracks", p, EmpireWorldPilot.ModelHeights[1], false);
            foreach (string p in new[] { "Gate_T1", "Gate_T2" }) yield return ("Gate", p, EmpireWorldPilot.ModelHeights[2], false);
        }

        [Test]
        public void EveryBakedAnchor_LiesInsideTheRealMeshBounds_OfEveryBakedVariant()
        {
            EmpireWorldPilot.BuildingAnchors[] table = EmpireWorldPilot.LoadAnchors();
            Assert.IsNotNull(table);
            Quaternion yaw = Quaternion.Euler(0f, EmpireWorldPilot.BuildingYawDegrees, 0f);
            foreach (var v in BakedVariants())
            {
                EmpireWorldPilot.BuildingAnchors a = table.First(x => x.id == v.id);
                Bounds bb = PlacedBounds(v.prefab, v.size, v.byWidth, out Vector3 origin);
                bb.Expand(0.1f);
                var points = new List<EmpireWorldPilot.AnchorPoint>();
                foreach (EmpireWorldPilot.AnchorPoint[] list in new[] { a.banners, a.torches, a.smoke }) if (list != null) points.AddRange(list);
                foreach (EmpireWorldPilot.AnchorPoint p in points)
                {
                    Vector3 w = origin + yaw * new Vector3(p.x, p.y, p.z);
                    Assert.IsTrue(bb.Contains(w), v.id + " / " + v.prefab + " at width/height " + v.size + ": anchor (" + p.x + ", " + p.y + ", " + p.z + ") is outside " + bb);
                }
            }
        }

        [Test]
        public void EveryBakedBuilding_WithEffects_HasAnchorsOfTheKindTheDecisionNamed()
        {
            EmpireWorldPilot.BuildingAnchors[] table = EmpireWorldPilot.LoadAnchors();
            Assert.Greater(table.First(x => x.id == "Barracks").smoke.Length, 0, "barracks chimney");
            Assert.Greater(table.First(x => x.id == "Castle").banners.Length, 0); Assert.Greater(table.First(x => x.id == "Gate").banners.Length, 0);
            Assert.IsTrue(table.First(x => x.id == "Castle").smoke == null || table.First(x => x.id == "Castle").smoke.Length == 0);
        }
    }
}
