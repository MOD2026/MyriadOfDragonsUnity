using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Shop teardown/rebuild bookkeeping in EditMode (synchronous destroy): one canvas, none after
    /// teardown, references cleared, idempotent, art non-raycast, Back callback preserved. The Play Mode
    /// same-frame guarantees live in ShopCanvasLifecyclePlayModeTests.</summary>
    public class ShopPresenterLifecycleTests
    {
        private string _scratchSaveDir;
        private GameObject _host;
        private GameObject _databaseHost;

        [SetUp]
        public void SetUp()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDShopLife_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _databaseHost = new GameObject("CardDatabase_ShopLife");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _host = new GameObject("ShopLifeHost");
        }

        [TearDown]
        public void TearDown()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            if (_databaseHost != null) UnityEngine.Object.DestroyImmediate(_databaseHost);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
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

        private static int CanvasCount() =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == "ShopCanvas");

        [Test]
        public void Rebuild_AndReopen_NeverDuplicateTheCanvasOrItsBackdrop()
        {
            ShopPresenter shop = Open();
            Open();
            Open();
            Assert.AreEqual(1, CanvasCount());
            Assert.AreEqual(1, shop.CanvasObjectForTests.transform.Cast<Transform>().Count(t => t.name == "Background"), "one backdrop");
        }

        [Test]
        public void Teardown_ClearsEveryScreenReference_AndIsIdempotent()
        {
            ShopPresenter shop = Open();
            Assert.IsTrue(shop.HoldsScreenReferencesForTests);

            shop.TeardownUI();
            shop.TeardownUI();
            Assert.AreEqual(0, CanvasCount());
            Assert.IsNull(shop.CanvasObjectForTests);
            Assert.IsFalse(shop.HoldsScreenReferencesForTests);
        }

        [Test]
        public void TeardownThenReopen_BuildsAFreshLiveScreen()
        {
            ShopPresenter shop = Open();
            shop.TeardownUI();
            shop = Open();
            Assert.AreEqual(1, CanvasCount());
            Assert.IsTrue(shop.HoldsScreenReferencesForTests);
            Assert.IsNotNull(shop.CanvasObjectForTests.transform.Find("HeaderBar/Btn_Back"));
        }

        [Test]
        public void Art_IsNonRaycast_AndBackFiresItsCallbackOnce_WithoutTearingDownTheScreen()
        {
            int calls = 0;
            ShopPresenter shop = Open(() => calls++);
            Transform canvas = shop.CanvasObjectForTests.transform;
            Assert.IsFalse(canvas.Find("Background").GetComponent<Image>().raycastTarget);
            Assert.IsFalse(canvas.Find("HeaderBar").GetComponent<Image>().raycastTarget);

            canvas.Find("HeaderBar/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsNotNull(shop.CanvasObjectForTests, "Back behavior unchanged");
        }

        [Test]
        public void TeardownWithAPackOpenOverlayUp_LeavesNoCanvasAndNoReferences()
        {
            ShopPresenter shop = Open();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            shop.TeardownUI();
            Assert.AreEqual(0, CanvasCount());
            Assert.IsFalse(shop.HoldsScreenReferencesForTests);
        }
    }
}
