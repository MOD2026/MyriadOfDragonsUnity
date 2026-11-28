using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-69 item 3: the pack popup (art, odds, BUY) that replaces the Shop's right-hand detail box. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ShopPackPopupTests
    {
        private GameObject _canvas;

        [TearDown] public void TearDown() { if (_canvas != null) Object.DestroyImmediate(_canvas); }

        private GameObject Build(string skuId, bool affordable, System.Action onBuy, System.Action onClose)
        {
            _canvas = new GameObject("PopupHost", typeof(RectTransform), typeof(Canvas));
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(skuId, out CollectionPackSku sku));
            return ShopPackPopup.Build(_canvas.transform, "Warband Cache", sku, new PlayerProfile(), null, sku.GemCost, affordable, onBuy, onClose);
        }

        [Test]
        public void ItShowsTheSevenRarities_ForEveryDrawType_AndTheDrawLines()
        {
            GameObject popup = Build(CollectionPackCatalog.WarbandCacheSkuId, true, null, null);
            for (int rar = 1; rar <= 7; rar++)
            {
                Assert.IsNotNull(popup.transform.Find("Std" + rar), "standard chance " + rar);
                Assert.IsNotNull(popup.transform.Find("High" + rar), "premium chance " + rar + " (this pack has high draws)");
            }
            Assert.IsNotNull(popup.transform.Find("Line0"));
            Assert.IsNotNull(popup.transform.Find("PackArt"));
            Assert.IsNotNull(popup.transform.Find("Btn_Buy"));
        }

        [Test]
        public void ASinglePack_HasNoPremiumColumn()
        {
            GameObject popup = Build(CollectionPackCatalog.SingleSigilSkuId, true, null, null);
            Assert.IsNotNull(popup.transform.Find("Std1"));
            Assert.IsNull(popup.transform.Find("High1"));
        }

        [Test]
        public void TappingTheDim_Closes_AndReportsIt()
        {
            int closed = 0;
            GameObject popup = Build(CollectionPackCatalog.ScoutCacheSkuId, true, null, () => closed++);
            popup.transform.Find("Dim").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, closed);
            Assert.IsNull(_canvas.transform.Find(ShopPackPopup.Name));
        }

        [Test]
        public void ThePopupBody_TakesItsOwnTaps_ItIsASiblingOfTheDim_NotItsChild()
        {
            GameObject popup = Build(CollectionPackCatalog.ScoutCacheSkuId, true, null, null);
            Assert.IsNull(popup.GetComponent<Button>(), "the root has no click, so a tap inside never reaches a close handler");
            Image plate = popup.transform.Find("Plate").GetComponent<Image>();
            Assert.IsTrue(plate.raycastTarget);
            Assert.AreNotSame(popup.transform.Find("Dim"), plate.transform.parent);
        }

        [Test]
        public void Buy_RunsTheHandOver_AndClosesThePopup_OnlyWhenAffordable()
        {
            int bought = 0;
            GameObject popup = Build(CollectionPackCatalog.LegionCacheSkuId, true, () => bought++, null);
            popup.transform.Find("Btn_Buy").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, bought);

            Object.DestroyImmediate(_canvas);
            bought = 0;
            GameObject poor = Build(CollectionPackCatalog.LegionCacheSkuId, false, () => bought++, null);
            poor.transform.Find("Btn_Buy").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(0, bought, "a pack the player cannot afford is not bought");
            Assert.IsNotNull(_canvas.transform.Find(ShopPackPopup.Name), "and the popup stays");
        }

        [Test]
        public void Close_ButtonDismisses()
        {
            int closed = 0;
            GameObject popup = Build(CollectionPackCatalog.ScoutCacheSkuId, true, null, () => closed++);
            popup.transform.Find("Btn_Close").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, closed);
        }
    }
}
