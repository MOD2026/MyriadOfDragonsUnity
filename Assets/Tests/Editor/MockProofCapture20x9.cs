using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2671: the 20:9 phone window (2400 x 1080) - Home, the first battle and the Shop. Owner_ captures only; the layout is read from the PNGs.</summary>
    public partial class MockProofCapture
    {
        private const int W20 = 2400, H20 = 1080;

        [TestCase(W20, H20)] public void Owner_Home20x9(int w, int h) => OwnerRun("home20x9", w, h, true, () => BuildOwnerHome(w, h, false));
        [TestCase(W20, H20)] public void Owner_BattleFormation20x9(int w, int h) => OwnerRun("battle20x9", w, h, false, () => { FirstBattle(w, h); return GameObject.Find("Canvas"); });
        [TestCase(W20, H20)] public void Owner_ShopFeatured20x9(int w, int h) => OwnerRun("shop20x9", w, h, false, () => OwnerShopTab(0));
        [TestCase(W20, H20)] public void Owner_ShopPacks20x9(int w, int h) => OwnerRun("shop_packs20x9", w, h, false, () => OwnerShopTab(1));
    }
}
