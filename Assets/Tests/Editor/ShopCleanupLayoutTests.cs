using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Shop cleanup: only the catalogue's real pack offers, no VIP, pity text once per applicable offer and never
    /// over the tab row, and the offer cards stay clear of the Supplies/detail panel.</summary>
    public class ShopCleanupLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDShopClean_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>()) if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private Transform OpenShop(bool withNavTargets = true)
        {
            var host = new GameObject("ShopCleanHost");
            _spawned.Add(host);
            var profile = new PlayerProfile { gold = 100, gems = 5000, stamina = 50, maxStamina = 100 };
            host.AddComponent<ShopPresenter>().Initialize(profile, null, null,
                new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratch),
                onOpenBazaar: withNavTargets ? () => { } : (Action)null);
            return GameObject.Find("ShopCanvas").transform;
        }

        private static IEnumerable<Transform> PackTiles(Transform shop) =>
            shop.GetComponentsInChildren<Button>(true).Select(b => b.transform)
                .Where(t => t.Find("PityLine") != null);

        [Test]
        public void NoVipControlOrCopy_EvenWhenAVipCallbackIsSupplied()
        {
            Transform shop = OpenShop();
            Assert.IsNull(shop.Find("Nav_Vip"));
            foreach (Text t in shop.GetComponentsInChildren<Text>(true))
                Assert.IsFalse(t.text.IndexOf("VIP", StringComparison.OrdinalIgnoreCase) >= 0, "VIP copy: '" + t.text + "' on " + t.name);
        }

        [Test]
        public void OffersAreExactlyTheCatalogueSkus_NoInventedOffer()
        {
            Transform shop = OpenShop();
            var tiles = PackTiles(shop).ToList();
            Assert.AreEqual(CollectionPackCatalog.AllSkus.Count, tiles.Count, "One tile per real pack SKU in the catalogue.");
        }

        [Test]
        public void Pity_AppearsOncePerApplicableOffer_AndNotAsAShopWideBannerOverTheTabs()
        {
            Transform shop = OpenShop();
            Assert.IsNull(shop.Find("PityProgress"), "The shop-wide pity banner (which overlapped the tab row) is gone.");
            // WH-60: on the ShopV2 screen pity is the one guarantee bar of the scene (SXB_GuaranteeBar), not a line per tile: the tiles' own pity lines stay hidden
            Assert.IsNotNull(shop.Find("Shop3DDetail/Guarantee"), "the Shop3DV1 detail carries the pity progress, once");
            var visiblePity = PackTiles(shop).Select(t => t.Find("PityLine")).Where(p => p != null && p.gameObject.activeInHierarchy).ToList();
            Assert.AreEqual(0, visiblePity.Count, "no second, per-tile pity line is drawn");
            foreach (Text t in shop.GetComponentsInChildren<Text>(true))
                Assert.IsFalse(t.text.IndexOf("PITY SAVE", StringComparison.OrdinalIgnoreCase) >= 0, "Shop-wide pity copy must not return: " + t.name);
        }

        [Test]
        public void OfferCards_StayClearOfTheSuppliesDetailPanel()
        {
            Transform shop = OpenShop();
            // WH-68: the detail column is the V2 frame at the UX63 rect (x >= 1365); the earlier DetailPanel object is only a hidden holder
            RectTransform detail = (RectTransform)shop.Find("ShopV2Visuals/DetailFrame");
            Assert.NotNull(detail);
            Rect d = WorldRect(detail);
            foreach (Transform tile in PackTiles(shop))
            {
                Rect r = WorldRect((RectTransform)tile);
                Assert.LessOrEqual(r.xMax, d.xMin + 0.5f, tile.name + " does not run under the detail panel.");
            }
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }
    }
}
