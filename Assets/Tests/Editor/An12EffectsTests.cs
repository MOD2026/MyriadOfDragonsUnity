using System.Linq;
using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-154: the AN-12 build effects: sheets, footprint scaling, lifecycle, the dust built from existing sheets, Reduced Motion.</summary>
    public class An12EffectsTests
    {
        private bool _reduce;
        [SetUp] public void SetUp() { _reduce = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false; An7bEffects.ResetForTests(); }
        [TearDown] public void TearDown() { MotionPolicy.ReduceMotion = _reduce; }

        [Test]
        public void TheTwoSheets_AreImported_WithThePacketGeometry()
        {
            foreach (An7bClip c in new[] { An12Effects.ScaffoldGlow, An12Effects.CompletionFlash })
            {
                Texture2D tex = Resources.Load<Texture2D>(c.Resource);
                Assert.IsNotNull(tex, c.Resource);
                // MT-193: the MT-119 cap shrinks these sheets (UI/Effects is capped at 1024); the packet's 341x192 cells are asserted as a shape (the sheet keeps its columns x rows proportion) and as never larger than the source. FrameRect divides the imported size by the grid, so the cells follow
                float sourceW = An7bEffects.CellW * c.Cols, sourceH = An7bEffects.CellH * c.Rows;
                Assert.AreEqual(sourceW / sourceH, (float)tex.width / tex.height, 0.02f * sourceW / sourceH, c.Name + " keeps the grid's proportion");
                Assert.LessOrEqual(tex.width, sourceW, c.Name); Assert.LessOrEqual(tex.height, sourceH, c.Name);
                Assert.LessOrEqual(tex.width, 2048);
                Assert.IsNotNull(An7bEffects.Frames(c), c.Name);
                Assert.AreEqual(c.Frames, An7bEffects.Frames(c).Length);
            }
            Assert.AreEqual(38, An12Effects.ScaffoldGlow.Frames); Assert.IsTrue(An12Effects.ScaffoldGlow.Loop);
            Assert.AreEqual(48, An12Effects.CompletionFlash.Frames); Assert.IsFalse(An12Effects.CompletionFlash.Loop);
            Assert.AreEqual(An7bBlend.Additive, An12Effects.ScaffoldGlow.Blend); Assert.AreEqual(An7bBlend.Additive, An12Effects.CompletionFlash.Blend);
        }

        [Test]
        public void ARectOnAFootprint_IsCentredOnIt_KeepsTheClipAspect_AndScalesLinearly()
        {
            var fp = new Rect(300f, 400f, 240f, 120f);
            Rect glow = An12Effects.ScaledRect(fp, An12Effects.GlowScale), flash = An12Effects.ScaledRect(fp, An12Effects.FlashScale), dust = An12Effects.ScaledRect(fp, An12Effects.DustScale);
            foreach (Rect r in new[] { glow, flash, dust })
            {
                Assert.AreEqual(fp.center.x, r.center.x, 1e-3f); Assert.AreEqual(fp.center.y, r.center.y, 1e-3f);
                Assert.AreEqual(An7bEffects.CellW / An7bEffects.CellH, r.width / r.height, 1e-3f);
            }
            Assert.AreEqual(fp.width, glow.width, 1e-3f, "the glow is scaled to the footprint");
            Assert.AreEqual(1.6f, flash.width / glow.width, 1e-4f, "the flash is 1.6x the footprint");
            Assert.Greater(flash.width, fp.width, "it bleeds past the footprint");
            Assert.AreEqual(0.35f, dust.width / glow.width, 1e-4f, "the dust is 35 percent");
        }

        [Test]
        public void TheLifecycle_StartsWhenConstructionBegins_AndStopsWhenItEnds_AndIsQuietOtherwise()
        {
            Assert.AreEqual(An12Effects.Change.StartConstruction, An12Effects.Decide(false, true));
            Assert.AreEqual(An12Effects.Change.StopConstruction, An12Effects.Decide(true, false));
            Assert.AreEqual(An12Effects.Change.None, An12Effects.Decide(true, true), "no restart every refresh");
            Assert.AreEqual(An12Effects.Change.None, An12Effects.Decide(false, false));
        }

        [Test]
        public void TheConstructionLayers_AreGlowThenFogThenDust_AndTheDustIsNotTheAnClip()
        {
            var layers = An12Effects.ConstructionLayers();
            Assert.AreEqual(3, layers.Length);
            Assert.AreSame(An12Effects.ScaffoldGlow, layers[0].Clip); Assert.AreEqual(1f, layers[0].Scale);
            Assert.AreSame(An7bEffects.GroundFog, layers[1].Clip, "built from the existing ground_fog sheet");
            Assert.AreEqual("upgrade_dust", layers[2].Clip.Name, "built from the existing upgrade_dust sheet");
            Assert.AreEqual(An7bEffects.Root, layers[2].Clip.Root);
            Assert.AreEqual("bld_construction_dust", An12Effects.NotUsed);
            foreach (var l in layers) Assert.AreNotEqual("bld_construction_dust", l.Clip.Name);
            Assert.AreEqual(0.35f, layers[1].Scale); Assert.AreEqual(0.35f, layers[2].Scale);
            Assert.Less(layers[1].Alpha, 0.5f); Assert.Less(layers[2].Alpha, 0.5f, "low opacity");
            foreach (var l in layers) Assert.IsTrue(l.Clip.Loop, l.Clip.Name + " loops while under construction");
            Assert.IsNull(Resources.Load<Texture2D>(An12Effects.Root + "bld_construction_dust_sheet"), "the AN dust sheet is not imported");
        }

        [Test]
        public void UnderReducedMotion_EachEffectIsOneStillFrame()
        {
            foreach (An7bClip c in new[] { An12Effects.ScaffoldGlow, An12Effects.CompletionFlash, An12Effects.DustLoop, An12Effects.FogLoop })
            {
                int a = An7bEffects.FrameIndex(c, 0f, true), b = An7bEffects.FrameIndex(c, 7.7f, true);
                Assert.AreEqual(a, b, c.Name);
            }
            Assert.IsTrue(An7bEffects.IsFinished(An12Effects.CompletionFlash, An7bEffects.StillSeconds + 0.01f, true), "the flash's still is removed");
            Assert.IsFalse(An7bEffects.IsFinished(An12Effects.ScaffoldGlow, 999f, true), "a construction loop's still stays while it builds");
        }

        [Test]
        public void TheFlashRemovesItselfAfterItsFortyEightFrames_AndTheLoopsNever()
        {
            Assert.IsTrue(An7bEffects.IsFinished(An12Effects.CompletionFlash, 4.01f, false));
            Assert.IsFalse(An7bEffects.IsFinished(An12Effects.CompletionFlash, 3.9f, false));
            Assert.AreEqual(47, An7bEffects.FrameIndex(An12Effects.CompletionFlash, 99f, false));
            Assert.AreEqual(0, An7bEffects.FrameIndex(An12Effects.ScaffoldGlow, 38f / 12f + 0.01f, false), "the glow wraps on its last frame");
        }

        [Test]
        public void ThePlayers_RunTheConstructionLayers_OnAHolder()
        {
            var root = new GameObject("root", typeof(RectTransform));
            try
            {
                var fp = new Rect(0f, 0f, 240f, 120f);
                foreach (var l in An12Effects.ConstructionLayers())
                {
                    Rect r = An12Effects.ScaledRect(fp, l.Scale);
                    An7bPlayer p = An7bPlayer.PlayOnce(root.transform, r.center, r.size, l.Clip, l.Alpha);
                    Assert.IsNotNull(p, l.Clip.Name);
                    Assert.AreEqual(l.Alpha, p.GetComponent<UnityEngine.UI.Image>().color.a, 1e-4f);
                }
                Assert.AreEqual(3, root.GetComponentsInChildren<An7bPlayer>().Length);
                Assert.IsNotNull(An7bPlayer.PlayOnce(root.transform, Vector2.zero, new Vector2(384f, 216f), An12Effects.CompletionFlash, 1f));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
