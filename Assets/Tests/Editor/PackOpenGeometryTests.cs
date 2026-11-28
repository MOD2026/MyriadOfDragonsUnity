using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>Pack Open measured bounds at 1920x1080, 1280x720 and 960x540, minimum touch, and geometry parity.</summary>
    public class PackOpenGeometryTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MoDPackGeo_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            var db = new GameObject("CardDb_PackGeo"); _spawned.Add(db);
            db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = default;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            var c = GameObject.Find("ShopCanvas"); if (c != null) Object.DestroyImmediate(c);
        }

        private static void AssertRect(Rect e, Rect a, float tol, string what)
        {
            Assert.AreEqual(e.x, a.x, tol, what + " x"); Assert.AreEqual(e.y, a.y, tol, what + " y");
            Assert.AreEqual(e.width, a.width, tol, what + " w"); Assert.AreEqual(e.height, a.height, tol, what + " h");
        }

        private static Rect Scale(Rect r, float s) => new Rect(r.x * s, r.y * s, r.width * s, r.height * s);

        [Test]
        public void Bounds_At1920x1080_AreTheHandoffRects()
        {
            var g = PackOpenGeometry.For(1920f, 1080f);
            AssertRect(new Rect(704, 144, 512, 768), g.RevealWell, 0.01f, "well");
            AssertRect(new Rect(520, 176, 880, 176), g.StateBand, 0.01f, "band");
            AssertRect(new Rect(720, 824, 480, 88), g.PrimaryAction, 0.01f, "action");
            AssertRect(new Rect(72, 920, 320, 88), g.CloseBack, 0.01f, "close");
        }

        [Test]
        public void Bounds_At1280x720_MatchTheHandoffToRounding_And960x540_ShortenTheWell()
        {
            var a = PackOpenGeometry.For(1280f, 720f);
            float s = 720f / 1080f;
            AssertRect(new Rect(469, 96, 342, 512), Scale(a.RevealWell, s), 1f, "1280 well");
            AssertRect(new Rect(480, 549, 320, 56), Scale(a.PrimaryAction, s), 1f, "1280 action");
            AssertRect(new Rect(48, 613, 213, 56), Scale(a.CloseBack, s), 8f, "1280 close");
            var b = PackOpenGeometry.For(960f, 540f);
            s = 0.5f;
            AssertRect(new Rect(352, 72, 256, 320), Scale(b.RevealWell, s), 1f, "960 well");
            AssertRect(new Rect(360, 412, 240, 56), Scale(b.PrimaryAction, s), 1f, "960 action");
            AssertRect(new Rect(36, 460, 160, 56), Scale(b.CloseBack, s), 1f, "960 close (bottom-inset clamp)");
            AssertRect(new Rect(260, 88, 440, 88), Scale(b.StateBand, s), 1f, "960 band");
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 720f)]
        [TestCase(960f, 540f)]
        public void EveryProfile_KeepsMinimumTouchHeight_AndActionsInsideTheSafeArea(float w, float h)
        {
            var g = PackOpenGeometry.For(w, h);
            float scale = h / 1080f;
            Assert.GreaterOrEqual(g.PrimaryAction.height * scale, 55.9f);
            Assert.GreaterOrEqual(g.CloseBack.height * scale, 55.9f);
            foreach (Rect r in new[] { g.PrimaryAction, g.CloseBack })
            {
                Assert.GreaterOrEqual(r.xMin, 48f); Assert.LessOrEqual(r.xMax, 1872f); Assert.LessOrEqual(r.yMax, 1048f);
            }
        }

        // Rect as canvas fractions scaled to 1920x1080 reference units (same measure the other layout tests use).
        private static Rect CanvasRect(RectTransform canvas, RectTransform rt)
        {
            var c = new Vector3[4]; var r = new Vector3[4];
            canvas.GetWorldCorners(c); rt.GetWorldCorners(r);
            float w = c[2].x - c[0].x, h = c[2].y - c[0].y;
            return Rect.MinMaxRect((r[0].x - c[0].x) / w * 1920f, (1f - (r[2].y - c[0].y) / h) * 1080f,
                                   (r[2].x - c[0].x) / w * 1920f, (1f - (r[0].y - c[0].y) / h) * 1080f);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 9000 };
            CollectionSchemaMigration.Apply(profile);
            var go = new GameObject("ShopPackGeoHarness"); _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>(); shop.Initialize(profile, null);
            return shop;
        }

        [TestCase(1920f, 1080f)]
        [TestCase(960f, 540f)]
        public void Overlay_PlacesRealControlsAtTheMeasuredRects(float w, float h)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = new Vector2(w, h);
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            Canvas.ForceUpdateCanvases();
            var g = PackOpenGeometry.For(w, h);
            var root = (RectTransform)canvas;
            var panel = canvas.Find("PackOpenOverlay/PackOpenDim/ModalPanel");
            var sk = (RectTransform)panel.Find("BtnSkip");
            // CR (stale-test fix): the approved kit view (CR-211) re-seats Skip and Continue on its own plates after the geometry's default slots, so the controls are measured against the kit's slots
            AssertRect(PackOpenKitView.SkipSlot, CanvasRect(root, sk), 0.6f, "Skip slot (kit)");
            Rect action = CanvasRect(root, (RectTransform)panel.Find("BtnContinue"));
            Rect primary = PackOpenKitView.PrimarySlot(panel.Find("BtnOpenCollection") != null);
            AssertRect(primary, action, 0.6f, "Continue slot (kit)");
            var chest = PackOpenOverlayPresenter.ChestForTests(canvas);
            if (chest != null) AssertRect(g.RevealWell, CanvasRect(root, (RectTransform)chest), 0.6f, "chest in well");
        }

        [Test]
        public void ReducedMotion_GeometryIsIdenticalToNormal_AndReopenLeavesOneRunner()
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = new Vector2(1920f, 1080f);
            ShopPresenter shop = OpenShop();
            Rect[] Snap()
            {
                Transform canvas = GameObject.Find("ShopCanvas").transform;
                Canvas.ForceUpdateCanvases();
                var root = (RectTransform)canvas;
                var p = canvas.Find("PackOpenOverlay/PackOpenDim/ModalPanel");
                var ch = PackOpenOverlayPresenter.ChestForTests(canvas);
                return new[]
                {
                    CanvasRect(root, (RectTransform)p.Find("BtnContinue")),
                    CanvasRect(root, (RectTransform)p.Find("BtnSkip")),
                    ch != null ? CanvasRect(root, (RectTransform)ch) : default,
                };
            }
            bool prev = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = false;
                shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId);
                Rect[] normal = Snap();
                MotionPolicy.ReduceMotion = true;
                shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId);
                Rect[] reduced = Snap();
                for (int i = 0; i < normal.Length; i++) AssertRect(normal[i], reduced[i], 0.01f, "rect " + i);
                Transform overlay = GameObject.Find("ShopCanvas").transform.Find("PackOpenOverlay");
                Assert.AreEqual(1, overlay.GetComponents<PackOpenRevealRunner>().Length);
            }
            finally { MotionPolicy.ReduceMotion = prev; }
        }
    }
}
