using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Shop, Play Mode: Destroy() is deferred to the end of the frame, so the outgoing canvas must be
    /// hidden the moment a rebuild/teardown happens - one live canvas after rebuild, none after teardown,
    /// no raycast layer left behind, Back fires once, reopen makes exactly one.
    /// </summary>
    public class ShopCanvasLifecyclePlayModeTests
    {
        private string _scratchSaveDir;
        private GameObject _databaseHost;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDShopLifecycle_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _databaseHost = new GameObject("CardDatabase_ShopLifecycle");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _host = new GameObject("ShopLifecycleHost");
        }

        [TearDown]
        public void TearDown()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            if (_host != null) UnityEngine.Object.Destroy(_host);
            if (_databaseHost != null) UnityEngine.Object.Destroy(_databaseHost);
            GameObject leftover = GameObject.Find("ShopCanvas");
            if (leftover != null) UnityEngine.Object.Destroy(leftover);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private ShopPresenter Open(Action onBack = null)
        {
            var profile = new PlayerProfile { gems = 5000 };
            CollectionSchemaMigration.Apply(profile);
            var shop = _host.GetComponent<ShopPresenter>() ?? _host.AddComponent<ShopPresenter>();
            shop.Initialize(profile, onBack);
            return shop;
        }

        private static Canvas[] LiveShopCanvases() =>
            UnityEngine.Object.FindObjectsOfType<Canvas>()
                .Where(c => c != null && c.name == "ShopCanvas" && c.gameObject.activeInHierarchy).ToArray();

        /// <summary>Every raycast-receiving graphic that is live under a Shop canvas.</summary>
        private static int LiveRaycastGraphics() =>
            UnityEngine.Object.FindObjectsOfType<Graphic>()
                .Count(g => g != null && g.raycastTarget && g.gameObject.activeInHierarchy
                            && g.canvas != null && g.canvas.rootCanvas.name == "ShopCanvas");

        [UnityTest]
        public IEnumerator Rebuild_LeavesExactlyOneLiveCanvas_ThisVeryFrame()
        {
            ShopPresenter shop = Open();
            GameObject first = shop.CanvasObjectForTests;
            int raycastsOne = LiveRaycastGraphics();

            Open(); // rebuild on the same presenter
            Assert.AreEqual(1, LiveShopCanvases().Length, "one live canvas immediately, not after the deferred Destroy");
            Assert.AreNotSame(first, shop.CanvasObjectForTests);
            Assert.IsFalse(first.activeSelf, "the outgoing canvas is hidden at once");
            Assert.AreEqual(raycastsOne, LiveRaycastGraphics(), "no second set of raycast targets while the old one awaits Destroy");

            yield return null;
            Assert.IsTrue(first == null, "destroyed by the next frame");
            Assert.AreEqual(1, LiveShopCanvases().Length);
        }

        [UnityTest]
        public IEnumerator Teardown_LeavesZeroLiveCanvases_NoStaleBlocker_AndClearsReferences()
        {
            ShopPresenter shop = Open();
            Assert.Greater(LiveRaycastGraphics(), 0, "setup: the built shop has live controls");
            Assert.IsTrue(shop.HoldsScreenReferencesForTests);

            shop.TeardownUI();
            Assert.AreEqual(0, LiveShopCanvases().Length, "zero live canvases the same frame");
            Assert.AreEqual(0, LiveRaycastGraphics(), "no stale raycast blocker");
            Assert.IsFalse(shop.HoldsScreenReferencesForTests, "stale UI references cleared");
            Assert.IsNull(shop.CanvasObjectForTests);

            shop.TeardownUI(); // idempotent
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == "ShopCanvas"));
            Assert.AreEqual(0, LiveRaycastGraphics());
        }

        [UnityTest]
        public IEnumerator Back_FiresOnce_AndTheScreenStaysOwnedByTheCaller()
        {
            int calls = 0;
            ShopPresenter shop = Open(() => calls++);
            Button back = shop.CanvasObjectForTests.transform.Find("HeaderBar/Btn_Back").GetComponent<Button>();
            back.onClick.Invoke();

            Assert.AreEqual(1, calls, "Back fires exactly once");
            Assert.IsNotNull(shop.CanvasObjectForTests, "Back semantics unchanged: the owner decides when to tear down");
            shop.TeardownUI(); // what the owning navigation does
            yield return null;
            Assert.AreEqual(1, calls);
            Assert.AreEqual(0, LiveShopCanvases().Length);
        }

        [UnityTest]
        public IEnumerator Reopen_AfterTeardown_CreatesExactlyOneCanvas_AndTheNewBackStillWorks()
        {
            ShopPresenter shop = Open();
            shop.TeardownUI();
            Assert.AreEqual(0, LiveShopCanvases().Length);

            int calls = 0;
            shop = Open(() => calls++);
            Assert.AreEqual(1, LiveShopCanvases().Length, "reopen makes exactly one canvas");
            yield return null;
            Assert.AreEqual(1, LiveShopCanvases().Length);

            shop.CanvasObjectForTests.transform.Find("HeaderBar/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, calls);
        }

        [UnityTest]
        public IEnumerator Teardown_WithAPackOpenOverlayUp_LeavesNoLiveOverlayOrBlocker()
        {
            ShopPresenter shop = Open();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Assert.Greater(LiveRaycastGraphics(), 0);

            shop.TeardownUI();
            Assert.AreEqual(0, LiveShopCanvases().Length);
            Assert.AreEqual(0, LiveRaycastGraphics(), "the overlay's dimmer/blocker goes with the canvas");
            yield return null;
            Assert.AreEqual(0, LiveRaycastGraphics());
        }
    }
}
