using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-63: how much two filmstrip frames differ. A pixel counts as different when any colour channel differs by more than the tolerance (3 of 255).</summary>
    public static class FilmstripMetrics
    {
        public const float MotionMinPercent = 0.3f, ReducedMotionMaxPercent = 0.1f;
        public const int Tolerance = 3;

        public static float PercentDifferent(Color32[] a, Color32[] b, int tolerance = Tolerance)
        {
            if (a == null || b == null || a.Length == 0 || a.Length != b.Length) return 0f;
            int different = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) > tolerance || Mathf.Abs(a[i].g - b[i].g) > tolerance || Mathf.Abs(a[i].b - b[i].b) > tolerance) different++;
            return 100f * different / a.Length;
        }
    }

    public class FilmstripMetricsTests
    {
        private static Color32[] Frame(int n, byte v) { var c = new Color32[n]; for (int i = 0; i < n; i++) c[i] = new Color32(v, v, v, 255); return c; }

        [Test]
        public void IdenticalFrames_AreZeroPercent() => Assert.AreEqual(0f, FilmstripMetrics.PercentDifferent(Frame(1000, 10), Frame(1000, 10)));

        [Test]
        public void AChangeWithinTheTolerance_IsNotCounted() => Assert.AreEqual(0f, FilmstripMetrics.PercentDifferent(Frame(1000, 10), Frame(1000, 13)));

        [Test]
        public void TenPixelsOfAThousand_AreOnePercent()
        {
            Color32[] b = Frame(1000, 10);
            for (int i = 0; i < 10; i++) b[i] = new Color32(200, 10, 10, 255);
            Assert.AreEqual(1f, FilmstripMetrics.PercentDifferent(Frame(1000, 10), b), 1e-4f);
        }

        [Test]
        public void MismatchedOrEmptyInput_IsZero()
        {
            Assert.AreEqual(0f, FilmstripMetrics.PercentDifferent(Frame(10, 0), Frame(11, 0)));
            Assert.AreEqual(0f, FilmstripMetrics.PercentDifferent(null, Frame(10, 0)));
        }

        [Test]
        public void TheThresholds_AreTheOnesInTheDispatch()
        {
            Assert.AreEqual(0.3f, FilmstripMetrics.MotionMinPercent);
            Assert.AreEqual(0.1f, FilmstripMetrics.ReducedMotionMaxPercent);
        }
    }
}
