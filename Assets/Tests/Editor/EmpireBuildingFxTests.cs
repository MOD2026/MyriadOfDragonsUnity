using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-108: written, NOT run (no test runs without a named decision). Plain logic of the per-building effect layers.</summary>
    public class EmpireBuildingFxTests
    {
        [Test]
        public void Anchor_IsAFractionOfTheBounds_AndFollowsAMove()
        {
            var b = new Rect(100f, 200f, 200f, 100f);
            Assert.AreEqual(new Vector2(200f, 225f), EmpireFxMath.Anchor(b, 0.5f, 0.25f));
            var moved = new Rect(b.position + new Vector2(64f, -64f), b.size);
            Assert.AreEqual(EmpireFxMath.Anchor(b, 0.3f, 0.6f) + new Vector2(64f, -64f), EmpireFxMath.Anchor(moved, 0.3f, 0.6f));
        }

        [Test]
        public void Phase_IsStable_InRange_AndDiffersBetweenLayersAndBuildings()
        {
            Assert.AreEqual(EmpireFxMath.PhaseOf("Gate", 0), EmpireFxMath.PhaseOf("Gate", 0));
            string[] names = { "Castle", "Barracks", "Gate", "Storage", "TrainingGrounds", "Quarry", "Academy", "Embassy", "Prison", "TreeOfKnowledge", "GuildHall" };
            var seen = new HashSet<float>();
            foreach (string n in names) for (int i = 0; i < 3; i++) { float p = EmpireFxMath.PhaseOf(n, i); Assert.That(p, Is.InRange(0f, 1f)); seen.Add(p); }
            Assert.AreEqual(names.Length * 3, seen.Count, "No two layers share a phase offset.");
        }

        [Test]
        public void Frame_LoopsInsideTheStrip()
        {
            for (float t = 0f; t < 30f; t += 0.07f) Assert.That(EmpireFxMath.Frame(t, 0.4f, 8f, 8), Is.InRange(0, 7));
            Assert.AreNotEqual(EmpireFxMath.Frame(1f, 0.0f, 8f, 8), EmpireFxMath.Frame(1f, 0.5f, 8f, 8), "a phase offset moves the frame");
        }

        [Test]
        public void PulseAlpha_StaysInItsRange()
        {
            for (float t = 0f; t < 20f; t += 0.1f) Assert.That(EmpireFxMath.PulseAlpha(t, 0.3f, 2.4f, 0.2f, 0.6f), Is.InRange(0.2f - 1e-4f, 0.6f + 1e-4f));
        }

        [Test]
        public void SelectActive_OnlyOnScreen_NearestFirst_AndCapped()
        {
            var window = new Rect(0f, 0f, 1000f, 600f);
            var anchors = new List<Vector2> { new Vector2(500f, 300f), new Vector2(5000f, 300f), new Vector2(520f, 300f), new Vector2(900f, 500f), new Vector2(100f, 100f) };
            bool[] a = EmpireFxMath.SelectActive(anchors, window, 0f, 3);
            Assert.IsFalse(a[1], "off-screen is culled");
            Assert.AreEqual(3, a.Count(x => x));
            Assert.IsTrue(a[0] && a[2], "the layers nearest the window centre win the cap");
        }

        [Test]
        public void Table_CapsLayersPerBuilding_AndReadsTheAnchors()
        {
            string json = "{\"maxLayersPerBuilding\":2,\"globalCap\":5,\"buildings\":{\"Gate\":[{\"effect\":\"strip\",\"res\":\"a\",\"ax\":0.2,\"ay\":0.6},{\"effect\":\"strip\",\"res\":\"b\"},{\"effect\":\"strip\",\"res\":\"c\"}]}}";
            EmpireBuildingFxTable t = EmpireBuildingFxTable.Parse(json);
            Assert.AreEqual(5, t.GlobalCap);
            Assert.AreEqual(2, t.Buildings["Gate"].Count, "a building never gets more than the per-building cap");
            Assert.AreEqual(0.2f, t.Buildings["Gate"][0].Ax, 1e-5f);
        }

        [Test]
        public void MoteAndPuffMotion_IsBoundedAndDeterministic()
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 o = EmpireFxMath.MoteOffset(12.5f, 0.3f, i, 8, 70f);
                Assert.LessOrEqual(Mathf.Abs(o.x), 70f + 1e-3f);
                Assert.AreEqual(o, EmpireFxMath.MoteOffset(12.5f, 0.3f, i, 8, 70f));
            }
            EmpireFxMath.Puff(3f, 0.2f, 1, 4, 4f, 50f, out Vector2 off, out float size, out float alpha);
            Assert.That(alpha, Is.InRange(0f, 0.5f)); Assert.That(size, Is.InRange(0.5f, 1.5f)); Assert.LessOrEqual(off.y, 0f);
        }

        [Test]
        public void ShippedTable_HasAllElevenBuildings_WithinTheLayerCap()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_building_fx");
            Assert.IsNotNull(ta);
            EmpireBuildingFxTable t = EmpireBuildingFxTable.Parse(ta.text);
            foreach (string b in new[] { "Castle", "Barracks", "Gate", "Storage", "TrainingGrounds", "Quarry", "Academy", "Embassy", "Prison", "TreeOfKnowledge", "GuildHall" })
            {
                Assert.IsTrue(t.Buildings.ContainsKey(b), b);
                Assert.LessOrEqual(t.Buildings[b].Count, 3);
            }
        }
    }
}
