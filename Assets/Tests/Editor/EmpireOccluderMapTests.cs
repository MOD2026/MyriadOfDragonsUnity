using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>EMP-6b: written, NOT run (owner order). Relationships of the occluder map's pure query.</summary>
    public class EmpireOccluderMapTests
    {
        private const string Json = "{\"roads\":{\"A\":{\"under_hidden\":[[0.2,0.3]],\"under_partial\":[[0.3,0.4]]},\"B\":{\"under_hidden\":[[0.0,0.5],[0.6,0.9]],\"under_partial\":[]}}}";

        [Test]
        public void AlphaAt_HiddenPartialAndOpen()
        {
            EmpireOccluderMap m = EmpireOccluderMap.Parse(Json, new[] { "A", "B" });
            Assert.AreEqual(0f, m.AlphaAt(0, 0.25f));
            Assert.AreEqual(0.5f, m.AlphaAt(0, 0.35f));
            Assert.AreEqual(1f, m.AlphaAt(0, 0.9f));
        }

        [Test]
        public void HiddenShare_IsCappedAtSixtyPercent_RestIsPartial()
        {
            EmpireOccluderMap m = EmpireOccluderMap.Parse(Json, new[] { "A", "B" });
            float hidden = 0f;
            foreach (Vector2 r in m.Hidden(1)) hidden += r.y - r.x;
            Assert.LessOrEqual(hidden, EmpireOccluderMap.MaxHiddenShare + 1e-4f);
            Assert.AreEqual(0f, m.AlphaAt(1, 0.25f));                 // inside the first 60 percent
            Assert.AreEqual(0.5f, m.AlphaAt(1, 0.75f));               // the second range exceeded the cap: partial only
        }

        [Test]
        public void UnknownRoad_IsOpen()
        {
            EmpireOccluderMap m = EmpireOccluderMap.Parse(Json, new[] { "A" });
            Assert.AreEqual(1f, m.AlphaAt(5, 0.5f));
            Assert.AreEqual(1f, m.AlphaAt(-1, 0.5f));
        }
    }
}
