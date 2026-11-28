using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-436: with store_iap off (the closed-test build) the Shop has no GEMS tab and nothing in it leads to a real-money purchase flow; the three remaining tabs sit on the three-tab strip.</summary>
    public class ShopNoRealMoneyTests
    {
        private GameObject _host;
        private string _saveDir, _telemetryDir;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDShopNoMoney_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _telemetryDir = Path.Combine(Path.GetTempPath(), "MoDShopNoMoneyTel_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            ReleaseFlags.SetSnapshotForTests(null);
            ReviewBuild.SetOverrideForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_saveDir != null && Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
            if (_telemetryDir != null && Directory.Exists(_telemetryDir)) Directory.Delete(_telemetryDir, true);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 500, stamina = 20, maxStamina = 100 };
            CollectionSchemaMigration.Apply(profile);
            _host = new GameObject("ShopNoMoneyHost");
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _telemetryDir);
            var shop = _host.AddComponent<ShopPresenter>();
            shop.Initialize(profile, onBackToHome: null, telemetryOutbox: outbox);
            return shop;
        }

        private static string[] AllNames() => Object.FindObjectsOfType<Transform>(true).Select(t => t.name).ToArray();

        [Test]
        public void StoreIapOff_NoGemsTab_AndNoPurchaseSurfaceExists()
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Defaults(true); s.store_iap = false;
            ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsFalse(ReleaseFlags.StoreIapAvailable);
            ShopPresenter shop = OpenShop();
            string[] names = AllNames();
            Assert.AreEqual(3, names.Count(n => n.StartsWith("TabPlateV2_")), "FEATURED, CARD PACKS, SUPPLIES only");
            CollectionAssert.DoesNotContain(names, "TabPlateV2_3", "no GEMS tab");
            CollectionAssert.DoesNotContain(names, "ShopGemsCanvas", "no Gems surface is open");
            Assert.IsFalse(shop.GemsOverlayOpenForTests);
            foreach (string real in new[] { "Buy0", "Buy1", "Buy2", "Buy3", "Buy4", "BuyWide_70", "BuyWide_614" })
                CollectionAssert.DoesNotContain(names, real, real + " is a real-money buy button");
        }

        private bool GemsTabShown(bool reviewBuild, bool storeIap)
        {
            ReviewBuild.SetOverrideForTests(reviewBuild);
            ReleaseFlags.Snapshot s = ReleaseFlags.Defaults(true); s.store_iap = storeIap;
            ReleaseFlags.SetSnapshotForTests(s);
            OpenShop();
            bool shown = AllNames().Contains("TabPlateV2_3");
            TearDown(); SetUp();
            return shown;
        }

        [Test]
        public void ReviewBuildOn_StoreIapOn_ShowsTheGemsTab() { Assert.IsTrue(GemsTabShown(true, true)); }

        [Test]
        public void ReviewBuildOn_StoreIapOff_HidesTheGemsTab() { Assert.IsFalse(GemsTabShown(true, false)); }

        [Test]
        public void StoreBuild_StoreIapOff_HidesTheGemsTab() { Assert.IsFalse(GemsTabShown(false, false)); }

        [Test]
        public void StoreBuild_StoreIapOn_ShowsTheGemsTab_WhereTheBuildHasTheStoreSdk()
        {
            // ReleaseFlags.StoreIapAvailable is true in a store build only where the Runtime assembly has MOD_STORE_IAP (the Unity IAP package); the tab must follow it exactly
            ReviewBuild.SetOverrideForTests(false);
            ReleaseFlags.Snapshot s = ReleaseFlags.Defaults(true); s.store_iap = true;
            ReleaseFlags.SetSnapshotForTests(s);
            bool expected = ReleaseFlags.StoreIapAvailable;
            TearDown(); SetUp();
            Assert.AreEqual(expected, GemsTabShown(false, true), "store build, store_iap on: the GEMS tab shows exactly when StoreIapAvailable is true (" + expected + " in this build)");
        }
    }
}
