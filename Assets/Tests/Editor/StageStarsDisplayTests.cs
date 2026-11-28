using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-519 addendum (CC13): a cleared stage DISPLAYS at least one star; the stored best and Record() are unchanged. Written, NOT run.</summary>
    public class StageStarsDisplayTests
    {
        [Test]
        public void ADisplayedClearedStage_ShowsAtLeastOneStar_AnUnclearedOneShowsTheStoredBest()
        {
            const string unrecorded = "9-99-unrecorded";
            Assert.AreEqual(0, StageStarsStore.Best(unrecorded), "Setup: nothing is stored for it");
            Assert.AreEqual(1, StageStarsStore.DisplayBest(unrecorded, true), "cleared, no stored best: one star");
            Assert.AreEqual(0, StageStarsStore.DisplayBest(unrecorded, false), "not cleared: the stored best (0)");
            Assert.AreEqual(0, StageStarsStore.Best(unrecorded), "displaying stores nothing");
            Assert.AreEqual(0, StageStarsStore.Record(unrecorded, 0), "Record still ignores 0 stars");
        }
    }
}
