using MyriadOfDragons.Battle;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-145: written, NOT run. The existing effects are wired: the screen helper adds the ambient layer above the backdrop, press feedback and shine; shine is capped; every effect has a Reduced Motion fallback; every spell family has its sheet.</summary>
    public class EffectsWiringTests
    {
        private bool _reduce;
        [SetUp] public void SetUp() { _reduce = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = false; }
        [TearDown] public void TearDown() { MotionPolicy.ReduceMotion = _reduce; }

        [Test]
        public void TheShine_IsCappedAtThreeAtOnce()
        {
            Assert.AreEqual(3, ShineSweepDriver.MaxConcurrent);
            Assert.IsTrue(ShineSweepDriver.CanStart(2)); Assert.IsFalse(ShineSweepDriver.CanStart(3));
        }

        [Test]
        public void TheShineTargets_ArePrimaryButtonsRewardChipsPackObjectsAndCardTiles_NotPlainLabels()
        {
            foreach (string n in new[] { "Btn_PrimaryAction", "Btn_Claim", "RewardChip_1", "PackObject_3", "CardTile_butcher", "Btn_Continue" }) Assert.IsTrue(ScreenMotion.IsShineWorthy(n), n);
            foreach (string n in new[] { "Title", "Background", "", null }) Assert.IsFalse(ScreenMotion.IsShineWorthy(n), n);
        }

        [Test]
        public void ScreenMotionAttach_AddsPressToEveryButton_AndTheAmbientLayerAboveTheBackdrop()
        {
            var root = new GameObject("Screen", typeof(RectTransform));
            try
            {
                var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(root.transform, false);
                var rt = (RectTransform)bg.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                var b = new GameObject("Btn_Claim", typeof(RectTransform), typeof(Image), typeof(Button)); b.transform.SetParent(root.transform, false);
                ScreenMotion.Attach(root.transform, AmbientPreset.TealMist);
                Assert.IsNotNull(b.GetComponent<PressFeedback>());
                Transform layer = root.transform.Find("AmbientParticles");
                Assert.IsNotNull(layer);
                Assert.AreEqual(1, layer.GetSiblingIndex(), "just above the full-bleed backdrop, below the content");
                ScreenMotion.Attach(root.transform, AmbientPreset.TealMist);
                Assert.AreEqual(1, root.GetComponentsInChildren<AmbientParticlesDriver>(true).Length, "idempotent");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void UnderReducedMotion_NoAmbientLayerAndNoShine_ButPressFeedbackStays()
        {
            MotionPolicy.ReduceMotion = true;
            var root = new GameObject("Screen", typeof(RectTransform));
            try
            {
                var b = new GameObject("Btn_Claim", typeof(RectTransform), typeof(Image), typeof(Button)); b.transform.SetParent(root.transform, false);
                ScreenMotion.Attach(root.transform, AmbientPreset.GoldDust);
                Assert.IsNull(root.transform.Find("AmbientParticles"));
                Assert.IsNull(b.GetComponent<ShineSweepDriver>());
                Assert.IsNotNull(b.GetComponent<PressFeedback>(), "press acknowledgement is essential feedback, not decoration");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheSheetLoop_ShowsOneStillFrameUnderReducedMotion_AndLoopsOtherwise()
        {
            Assert.AreEqual(SheetLoopDriver.StillFrame, SheetLoopDriver.FrameFor(5.3f, 10f, 8, true));
            Assert.AreEqual(SheetLoopDriver.StillFrame, SheetLoopDriver.FrameFor(0f, 10f, 8, true));
            int seen = 0; var set = new System.Collections.Generic.HashSet<int>();
            for (float t = 0f; t < 2f; t += 0.05f) { int f = SheetLoopDriver.FrameFor(t, 10f, 8, false); Assert.That(f, Is.InRange(0, 7)); set.Add(f); seen++; }
            Assert.AreEqual(8, set.Count, "all eight frames play in a loop");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpriteStrip.SheetPath("Magic_Circle")), "the existing Magic_Circle sheet is the dais ring effect");
        }

        [Test]
        public void EverySpellEffect_ResolvesToAnExistingSheet_AndAStaticFallback()
        {
            foreach (SpellEffect e in System.Enum.GetValues(typeof(SpellEffect)))
            {
                string family = SpellVfxCatalog.FamilyAssetBaseName(e);
                Assert.IsNotNull(Resources.Load<Texture2D>(SpriteStrip.SheetPath(family)), e + " -> " + family + " has no sheet");
                Assert.IsNotNull(Resources.Load<Sprite>(SpellVfxCatalog.VfxResourceRoot + family + SpellVfxCatalog.StaticSuffix) ?? Resources.Load<Sprite>(SpellVfxCatalog.VfxResourceRoot + family), e + " has no static fallback");
            }
        }

        [Test]
        public void BarracksAndStorage_HaveChimneySmoke_WithinTheLayerCap()
        {
            TextAsset ta = Resources.Load<TextAsset>("Config/empire_building_fx");
            EmpireBuildingFxTable t = EmpireBuildingFxTable.Parse(ta.text);
            foreach (string b in new[] { "Barracks", "Storage", "GuildHall" })
            {
                Assert.IsTrue(t.Buildings[b].Exists(e => e.Res != null && e.Res.Contains("Fx_chimney_smoke")), b + " has chimney smoke");
                Assert.LessOrEqual(t.Buildings[b].Count, 3);
            }
        }
    }
}
