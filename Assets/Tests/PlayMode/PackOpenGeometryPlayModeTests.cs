using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>PlayMode: the measured Pack Open rects hold while the reveal runs, in Reduced Motion, and across reopen.</summary>
    public class PackOpenGeometryPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MoDPackGeoPlay_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            var db = new GameObject("CardDb_PackGeoPlay"); _spawned.Add(db);
            db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            PackOpenGeometry.ScreenSizeOverrideForTests = default;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            var c = GameObject.Find("ShopCanvas"); if (c != null) Object.Destroy(c);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 9000 };
            CollectionSchemaMigration.Apply(profile);
            var go = new GameObject("ShopPackGeoPlayHarness"); _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>(); shop.Initialize(profile, null);
            return shop;
        }

        private static Vector2 SkipAnchor(Transform canvas) =>
            ((RectTransform)canvas.Find("PackOpenOverlay/PackOpenDim/ModalPanel/BtnSkip")).anchorMin;

        [UnityTest]
        public IEnumerator ControlAndWellAnchors_DoNotMoveWhileTheRevealRuns_NormalOrReduced()
        {
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                ShopPresenter shop = OpenShop();
                Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
                Transform canvas = GameObject.Find("ShopCanvas").transform;
                var panel = canvas.Find("PackOpenOverlay/PackOpenDim/ModalPanel");
                var cont = (RectTransform)panel.Find("BtnContinue");
                Vector2 cMin = cont.anchorMin, cMax = cont.anchorMax, sMin = SkipAnchor(canvas);
                var chest = PackOpenOverlayPresenter.ChestForTests(canvas);
                Vector2 wellMin = chest != null ? ((RectTransform)chest).anchorMin : default;
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(cMin, cont.anchorMin, "Continue anchors are geometry, not animation (reduced=" + reduced + ")");
                Assert.AreEqual(cMax, cont.anchorMax);
                Assert.AreEqual(sMin, SkipAnchor(canvas));
                if (chest != null) Assert.AreEqual(wellMin, ((RectTransform)chest).anchorMin, "the chest keeps its well; motion only scales/rotates");
                var g = PackOpenGeometry.ForCurrentScreen();
                Assert.AreEqual(g.PrimaryAction.y / 1080f, 1f - cont.anchorMax.y, 0.002f);
                PackOpenOverlayPresenter.Dismiss(canvas);
                yield return null;
                Object.Destroy(shop.gameObject);
                Object.Destroy(canvas.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ReopenOverExisting_SameFrame_LeavesOneOverlayOneRunnerOneBlocker_AndTeardownLeavesNone()
        {
            MotionPolicy.ReduceMotion = false;
            ShopPresenter shop = OpenShop();
            shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId);
            shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            yield return null; // deferred Destroy of the retired overlay lands
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == PackOpenOverlayPresenter.OverlayRootName));
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "PackOpenDim"));
            Assert.AreEqual(1, canvas.GetComponentsInChildren<PackOpenRevealRunner>(true).Length);
            PackOpenOverlayPresenter.Dismiss(canvas);
            yield return null;
            Assert.AreEqual(0, canvas.GetComponentsInChildren<PackOpenRevealRunner>(true).Length);
            Assert.AreEqual(0, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "PackOpenDim"));
        }
    }
}
