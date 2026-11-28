using System.Linq;
using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-481b: the turntable rotation and the figure bake plan, as plain logic. Not compiled or run here.</summary>
    public class FigureTurntableTests
    {
        [Test]
        public void AFullTurn_TakesThePeriod_AndTheAngleStaysInZeroTo360()
        {
            float a = 0f; for (int i = 0; i < 120; i++) a = TurntableMath.Advance(a, 0.1f, TurntableMath.DefaultPeriodSeconds, false, false);
            Assert.AreEqual(0f, Mathf.Min(a, 360f - a), 0.01f, "12 s of 0.1 s steps is one full turn");
            Assert.AreEqual(30f, TurntableMath.DegreesPerSecond(12f), 0.0001f);
            for (int i = 0; i < 500; i++) { a = TurntableMath.Advance(a, 0.37f, 12f, false, false); Assert.GreaterOrEqual(a, 0f); Assert.Less(a, 360f); }
        }

        [Test]
        public void PausedOrReducedMotion_DoesNotRotate()
        {
            Assert.AreEqual(40f, TurntableMath.Advance(40f, 1f, 12f, true, false));
            Assert.AreEqual(40f, TurntableMath.Advance(40f, 1f, 12f, false, true), "reduced motion = still");
            Assert.AreEqual(40f, TurntableMath.Advance(40f, 0f, 12f, false, false));
        }

        [Test]
        public void ItPausesWhileDragged_AndResumesAfterTheDelay()
        {
            Assert.IsTrue(TurntableMath.IsPaused(true, 999f, 1.5f));
            Assert.IsTrue(TurntableMath.IsPaused(false, 0.5f, 1.5f));
            Assert.IsFalse(TurntableMath.IsPaused(false, 1.5f, 1.5f));
            Assert.AreEqual(350f, TurntableMath.Normalise(-10f), 0.0001f);
        }

        [Test]
        public void TheCameraDistance_GrowsWithTheFigureHeight_AndShrinksWithAWiderView()
        {
            Assert.Greater(TurntableMath.DistanceFor(4f, 24f), TurntableMath.DistanceFor(2f, 24f));
            Assert.Greater(TurntableMath.DistanceFor(2f, 20f), TurntableMath.DistanceFor(2f, 40f));
        }

        [Test]
        public void TheBakeList_IsTheBaseGlbs_NamedByCardId_NeverThePremiumOnes()
        {
            var names = Baked3DBuilder.FigureNames(new[] { "Assets/Baked3DSource/Figures/warrior.glb", "Assets/Baked3DSource/Figures/medusa_premium.glb", "x/cyclops.GLB", "x/readme.txt", "x/archer_dragon.glb" });
            CollectionAssert.AreEqual(new[] { "archer_dragon", "cyclops", "warrior" }, names);
        }

        [Test]
        public void TheSoleOffset_PutsTheFeetOnTheOrigin_AndTheFigureOnTheAxis()
        {
            var b = new Bounds(new Vector3(3f, 5f, -2f), new Vector3(2f, 4f, 2f));      // min y = 3
            Vector3 o = Baked3DBuilder.SoleOffset(b);
            Assert.AreEqual(new Vector3(-3f, -3f, 2f), o);
            Assert.AreEqual(0f, b.min.y + o.y, 0.0001f);
        }

        [Test]
        public void TheFigureTexturePlan_IsAstc6x6At512_AndTheOutputFoldersAreInResources()
        {
            Baked3DBuilder.TexturePlan p = Baked3DBuilder.PlanFor(Baked3DBuilder.Kind.Figure);
            Assert.AreEqual(UnityEditor.TextureImporterFormat.ASTC_6x6, p.Format); Assert.AreEqual(512, p.MaxSize);
            StringAssert.StartsWith("Assets/Resources/Baked3D/Figures/", Baked3DBuilder.FiguresOutput);
            StringAssert.StartsWith("Assets/Baked3DSource/Figures/", Baked3DBuilder.FiguresSource);
            Assert.AreNotEqual(Baked3DBuilder.FiguresSource, Baked3DBuilder.FiguresPremiumSource);
        }
    }
}
