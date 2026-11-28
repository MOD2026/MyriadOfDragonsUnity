using System.Collections.Generic;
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
    /// <summary>Pack Open: one intentional reveal blocker, existing controls own every other tap, reopen leaves one overlay.</summary>
    public class PackOpenInputOwnershipTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MoDPackInput_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            var db = new GameObject("CardDb_PackInput"); _spawned.Add(db);
            db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            var c = GameObject.Find("ShopCanvas"); if (c != null) Object.DestroyImmediate(c);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 9000 };
            CollectionSchemaMigration.Apply(profile);
            var go = new GameObject("ShopPackInputHarness"); _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(profile, null);
            return shop;
        }

        [Test]
        public void OnlyTheDimAndModalPanelBlock_ArtAndTextNeverTakeTaps_ControlsInsideSafeArea()
        {
            OpenShop().PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId);
            Transform overlay = GameObject.Find("ShopCanvas").transform.Find(PackOpenOverlayPresenter.OverlayRootName);
            Assert.IsNotNull(overlay);
            foreach (Graphic g in overlay.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget || g.GetComponentInParent<Selectable>() != null) continue;
                Assert.Contains(g.name, new[] { "PackOpenDim", "ModalPanel" }, "unexpected tap-taking graphic " + g.name);
            }
            var chest = PackOpenOverlayPresenter.ChestForTests(GameObject.Find("ShopCanvas").transform);
            if (chest != null) foreach (Graphic g in chest.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget);
            Assert.IsNotNull(PackOpenOverlayPresenter.SkipButtonForTests(GameObject.Find("ShopCanvas").transform), "existing Skip control kept");
            Canvas.ForceUpdateCanvases();
            var root = (RectTransform)GameObject.Find("ShopCanvas").transform;
            var cc = new Vector3[4]; root.GetWorldCorners(cc);
            float w = cc[2].x - cc[0].x, h = cc[2].y - cc[0].y;
            foreach (Selectable s in overlay.GetComponentsInChildren<Selectable>(false))
            {
                var r = new Vector3[4]; ((RectTransform)s.transform).GetWorldCorners(r);
                float x0 = (r[0].x - cc[0].x) / w * 1920f, x1 = (r[2].x - cc[0].x) / w * 1920f;
                if (x1 - x0 < 1f || s.name == "PackOpenDim") continue; // the dim is the full-screen blocker by design
                Assert.GreaterOrEqual(x0, 47f, s.name); Assert.LessOrEqual(x1, 1873f, s.name);
            }
        }

        [Test]
        public void ReopenOverExisting_LeavesOneOverlayAndOneBlocker()
        {
            ShopPresenter shop = OpenShop();
            shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId);
            shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == PackOpenOverlayPresenter.OverlayRootName));
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "PackOpenDim"));
        }

        [Test]
        public void FailedPack_ShowsNoRawErrorEnum()
        {
            OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            var result = new PackReceiptResult { Success = false, Error = PackReceiptError.SaveFailed, SkuId = CollectionPackCatalog.SingleSigilSkuId };
            PackOpenOverlayPresenter.Show(canvas, result, null);
            string s = PackOpenOverlayPresenter.SubtitleForTests(canvas).text;
            StringAssert.DoesNotContain("SaveFailed", s);
            StringAssert.DoesNotContain("(", s);
            PackOpenOverlayPresenter.Dismiss(canvas);
            Assert.IsNull(canvas.Find(PackOpenOverlayPresenter.OverlayRootName));
        }
    }
}
