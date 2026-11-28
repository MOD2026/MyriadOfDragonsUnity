using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-493: when StaticBatchingUtility.Combine is allowed. Plain logic; not compiled or run here.</summary>
    public class StaticBatchGuardTests
    {
        [Test]
        public void ItCombines_OnlyWhenPlaying_WithTwoOrMoreMeshes_AllReadable()
        {
            Assert.IsTrue(StaticBatchGuard.ShouldCombine(true, 2, 0, out string ok)); Assert.AreEqual(string.Empty, ok);
            Assert.IsTrue(StaticBatchGuard.ShouldCombine(true, 80, 0, out _));
        }

        [Test]
        public void ItSkips_InEditMode_WithTooFewMeshes_OrAnUnreadableOne_AndSaysWhy()
        {
            Assert.IsFalse(StaticBatchGuard.ShouldCombine(false, 50, 0, out string r1)); StringAssert.Contains("not playing", r1);
            Assert.IsFalse(StaticBatchGuard.ShouldCombine(true, 1, 0, out string r2)); StringAssert.Contains("fewer than two", r2);
            Assert.IsFalse(StaticBatchGuard.ShouldCombine(true, 0, 0, out _));
            Assert.IsFalse(StaticBatchGuard.ShouldCombine(true, 10, 3, out string r3)); StringAssert.Contains("3 unreadable", r3);
        }

        [Test]
        public void ANullRoot_IsIgnored()
        {
            Assert.IsFalse(StaticBatchGuard.TryCombine(null, "x"));
        }
    }
}
