using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>The shared wallet strip: one number format everywhere, four real profile fields, top-right inside the safe area,
    /// decorative, Full/Compact variants, stamina flash only on a real grant.</summary>
    public class MetagameWalletStripTests
    {
        private string _dir;
        private GameObject _canvasGo;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWalletStrip_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            _canvasGo = new GameObject("WalletTestCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            ((RectTransform)_canvasGo.transform).sizeDelta = new Vector2(1920f, 1080f);
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            if (_canvasGo != null) UnityEngine.Object.DestroyImmediate(_canvasGo);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static PlayerProfile Profile(int gold = 10520, int gems = 48, int stamina = 59, int max = 100, int materials = 943) =>
            new PlayerProfile { gold = gold, gems = gems, stamina = stamina, maxStamina = max, constructionMaterials = materials };

        [Test]
        public void Format_CommasBelowTenThousand_KmFromTenThousand_StaminaIsCurrentOverMax()
        {
            Assert.AreEqual("0", WalletFormat.Number(0));
            Assert.AreEqual("0", WalletFormat.Number(-5), "never a negative balance");
            Assert.AreEqual("948", WalletFormat.Number(948));
            Assert.AreEqual("9,310", WalletFormat.Number(9310));
            Assert.AreEqual("9,999", WalletFormat.Number(9999));
            Assert.AreEqual("10K", WalletFormat.Number(10000));
            Assert.AreEqual("10.5K", WalletFormat.Number(10520));
            Assert.AreEqual("128.4K", WalletFormat.Number(128400));
            Assert.AreEqual("1.2M", WalletFormat.Number(1234567));
            StringAssert.DoesNotContain("1000K", WalletFormat.Number(999999), "rolls over to M instead of printing 1000K");
            Assert.AreEqual("59/100", WalletFormat.Stamina(59, 100));
        }

        [Test]
        public void Home_UsesTheSameHelperAsEveryOtherScreen()
        {
            foreach (int v in new[] { 0, 7, 999, 1000, 9999, 10000, 10520, 99999, 100000, 999999, 1000000, 12345678 })
                Assert.AreEqual(WalletFormat.Number(v), HomePagePresenter.FormatHudValue(v), "Home's baked HUD binds through the shared helper for " + v);
        }

        [Test]
        public void FullStrip_BindsTheFourRealFields_ThroughTheSharedFormat()
        {
            PlayerProfile p = Profile();
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => p);

            Assert.AreEqual(WalletFormat.Number(p.gold), strip.GoldText.text);
            Assert.AreEqual(WalletFormat.Number(p.gems), strip.GemsText.text);
            Assert.AreEqual(WalletFormat.Stamina(p.stamina, p.maxStamina), strip.StaminaText.text);
            Assert.AreEqual(WalletFormat.Number(p.constructionMaterials), strip.MaterialsText.text);

            p.gold = 42; p.constructionMaterials = 5;
            strip.Refresh();
            Assert.AreEqual(WalletFormat.Number(42), strip.GoldText.text, "Refresh re-reads the profile");
            Assert.AreEqual(WalletFormat.Number(5), strip.MaterialsText.text);
        }

        [Test]
        public void FullStrip_IsTopRight_InsideTheSafeArea_AndDecorativeOnly()
        {
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full,
                () => Profile(gold: 1234567, gems: 99999, materials: 123456));
            var corners = new Vector3[4];
            strip.Root.GetWorldCorners(corners);
            float xMin = corners.Min(c => c.x), xMax = corners.Max(c => c.x), yMax = corners.Max(c => c.y);

            // An overlay canvas takes the screen size in EditMode, so measure against the canvas itself: 48 px in from the right and
            // 32 px down from the top, which on the 1920x1080 reference is exactly the safe area's top-right corner.
            var canvasCorners = new Vector3[4];
            ((RectTransform)_canvasGo.transform).GetWorldCorners(canvasCorners);
            float canvasRight = canvasCorners.Max(c => c.x), canvasTop = canvasCorners.Max(c => c.y);
            Assert.AreEqual(canvasRight - (1920f - MetagameWalletStrip.SafeRight), xMax, 0.5f, "right edge sits on the safe right margin");
            Assert.AreEqual(canvasTop - MetagameWalletStrip.SafeTop, yMax, 0.5f, "top edge sits on the safe top margin");
            Assert.GreaterOrEqual(xMin, MetagameWalletStrip.SafeLeft - 0.5f, "inside the left safe edge");
            Assert.LessOrEqual(strip.Root.rect.width, MetagameWalletStrip.SafeWidth, "never wider than the safe area");
            foreach (Graphic g in strip.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(g.raycastTarget, "the strip is decorative: " + g.name);
            Assert.IsNull(strip.GetComponentInChildren<ScrollRect>(true), "no scrolling");
        }

        [Test]
        public void GoldAndGems_UseDistinctPillArt()
        {
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => Profile());
            Sprite gold = strip.GoldText.transform.parent.parent.Find("PillBacking")?.GetComponent<Image>().sprite;
            Sprite gems = strip.GemsText.transform.parent.parent.Find("PillBacking")?.GetComponent<Image>().sprite;
            Assert.IsNotNull(gold);
            Assert.IsNotNull(gems);
            Assert.AreNotEqual(gold, gems, "Gold and Gems read as different pills");
        }

        [Test]
        public void CompactStrip_ShowsGoldAndStaminaOnly()
        {
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Compact, () => Profile());
            Assert.IsNotNull(strip.GoldText);
            Assert.IsNotNull(strip.StaminaText);
            Assert.IsNull(strip.GemsText);
            Assert.IsNull(strip.MaterialsText);
        }

        [Test]
        public void MountingTwice_LeavesOneActiveStrip()
        {
            MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => Profile());
            MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Compact, () => Profile());
            Assert.AreEqual(1, _canvasGo.transform.Cast<Transform>().Count(t => t.name == MetagameWalletStrip.ObjectName && t.gameObject.activeSelf));
        }

        [Test]
        public void StaminaFlash_OnlyWhenARealGrantRaisesIt_AndNeverUnderReducedMotion()
        {
            PlayerProfile p = Profile(stamina: 50);
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => p);
            Assert.IsFalse(strip.StaminaFlashPendingForTests, "first read is not a grant");

            strip.Refresh();
            Assert.IsFalse(strip.StaminaFlashPendingForTests, "an unchanged value does not flash");

            p.stamina = 40;
            strip.Refresh();
            Assert.IsFalse(strip.StaminaFlashPendingForTests, "spending is not a grant");

            p.stamina = 90;
            strip.Refresh();
            Assert.IsTrue(strip.StaminaFlashPendingForTests, "a real increase flashes");

            MotionPolicy.ReduceMotion = true;
            MetagameWalletStrip calm = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => p);
            p.stamina = 95;
            calm.Refresh();
            Assert.IsFalse(calm.StaminaFlashPendingForTests, "Reduced Motion shows the static value only");
        }

        [Test]
        public void StaminaFill_TracksCurrentOverMax()
        {
            PlayerProfile p = Profile(stamina: 25, max: 100);
            MetagameWalletStrip strip = MetagameWalletStrip.Mount(_canvasGo.transform, WalletStripVariant.Full, () => p);
            float quarter = strip.StaminaFillFractionForTests;
            p.stamina = 100;
            strip.Refresh();
            Assert.Greater(strip.StaminaFillFractionForTests, quarter, "a fuller stamina draws a longer fill");
        }

        [Test]
        public void Collection_UsesTheStrip_AndKeepsPermitsOutsideIt()
        {
            SaveManager.Load();
            SaveManager.SaveData.gold = 10520;
            SaveManager.SaveData.ascensionPermitBalance = 3;
            var host = new GameObject("WalletCollectionHost");
            try
            {
                var collection = host.AddComponent<CollectionPresenter>();
                collection.Initialize(null, () => { });
                MetagameWalletStrip strip = collection.WalletStripForTests;
                Assert.IsNotNull(strip, "Collection mounts the shared strip.");
                Assert.AreEqual(WalletFormat.Number(SaveManager.SaveData.gold), strip.GoldText.text);

                Transform canvas = strip.transform.parent;
                Text[] pillTexts = canvas.Find("CardDetailColumn/PermitPill").GetComponentsInChildren<Text>(true);      // the Permit pill of the left column (the legacy CurrencyPillGroup was deleted)
                Assert.IsTrue(pillTexts.Any(t => t.text.Contains("Permits")), "Permits stay on Collection, outside the strip.");
                Assert.IsFalse(pillTexts.Any(t => t.text == "Gold"), "Gold is no longer drawn twice.");
                Assert.IsFalse(strip.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains("Permits")), "no Permits in the strip");
            }
            finally
            {
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                    if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
