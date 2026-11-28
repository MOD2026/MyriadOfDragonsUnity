using NUnit.Framework;
using UnityEngine;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class ShopSingleSigilPityNoteTests
    {
        [Test]
        public void SingleSigilPityNote_IsBelowOddsAndAboveBuy()
        {
            Rect odds = Rect.MinMaxRect(1400f, 560f, 1860f, 820f);
            Rect buy = Rect.MinMaxRect(1400f, 900f, 1860f, 980f);
            Rect note = ShopPresenter.SingleSigilPityNoteRectForTests(odds, buy);
            Assert.GreaterOrEqual(note.yMin, odds.yMax + 8f);
            Assert.LessOrEqual(note.yMax, buy.yMin - 8f);
            Assert.AreEqual("shoppresenter.single_sigil_pity_note", ShopPresenter.SingleSigilPityNoteKey);
        }

        [Test]
        public void SingleSigilPityNote_IsScopedToSingleSigilSku()
        {
            Assert.IsTrue(ShopPresenter.ShowsSingleSigilPityNoteForTests("pack_single_sigil"));
            foreach (string sku in new[] { "pack_scout_cache", "pack_warband_cache", "pack_legion_cache" })
                Assert.IsFalse(ShopPresenter.ShowsSingleSigilPityNoteForTests(sku));
        }
    }
}
