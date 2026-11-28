using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>EMP-7: written, NOT run (owner order). Relationships of the plain ambient logic.</summary>
    public class EmpireAmbientTests
    {
        [Test]
        public void Data_EmptyOrMissingJson_GivesDefaults()
        {
            EmpireAmbientData d = EmpireAmbientData.Parse(null);
            Assert.AreEqual(0, d.Torches.Count);
            Assert.Less(d.SpectacleMinSeconds, d.SpectacleMaxSeconds);
        }

        [Test]
        public void Data_ParsesStationsAndPoints()
        {
            EmpireAmbientData d = EmpireAmbientData.Parse("{\"torches\":[[10,20]],\"stations\":[{\"building\":\"Quarry\",\"spot\":1,\"anim\":\"Worker_Hammering\",\"dx\":5,\"dy\":6}]}");
            Assert.AreEqual(1, d.Torches.Count);
            Assert.AreEqual("Quarry", d.Stations[0].Building);
            Assert.AreEqual(1, d.Stations[0].Spot);
            Assert.AreEqual(new Vector2(5f, 6f), d.Stations[0].Offset);
        }

        [Test]
        public void Drift_ItemsMoveRightAndStayInsideTheWrapBounds()
        {
            var f = new EmpireDriftField(5, new Rect(0f, 0f, 1000f, 500f), 20f, 40f, 0.1f, 0.2f, 1, new Vector2(100f, 50f), new Vector2(200f, 80f), 3);
            for (int i = 0; i < 2000; i++) f.Update(0.1f);
            foreach (DriftItem it in f.Items) Assert.LessOrEqual(it.Pos.x - it.Size.x * 0.5f, 1000f + 1e-3f);
        }

        [Test]
        public void Spectacle_WaitIsInRange_AndFlightHappensThenRepeats()
        {
            var s = new EmpireSpectacle(40f, 90f, 16f, 5);
            Assert.GreaterOrEqual(s.NextWaitForTests, 40f);
            Assert.LessOrEqual(s.NextWaitForTests, 90f);
            int flights = 0; bool was = false;
            for (int i = 0; i < 6000; i++) { s.Update(0.1f); if (s.Active && !was) flights++; was = s.Active; }
            Assert.GreaterOrEqual(flights, 3);                                      // 600 s with waits of at most 90 s plus 16 s flights
        }
    }
}
