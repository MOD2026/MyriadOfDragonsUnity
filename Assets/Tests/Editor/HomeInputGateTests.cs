using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-484: the Home input gate. Plain logic; not compiled or run here.</summary>
    public class HomeInputGateTests
    {
        [Test]
        public void TheGate_IsOpenWithNoPage_ClosedWithOne_AndOpenAgainWhenItCloses()
        {
            var g = new HomeInputGate();
            Assert.IsFalse(g.IsClosed); Assert.AreEqual(0, g.OpenCount);
            g.SetOpen("DeckBuilderCanvas", true); Assert.IsTrue(g.IsClosed); Assert.AreEqual(1, g.OpenCount);
            g.SetOpen("DeckBuilderCanvas", false); Assert.IsFalse(g.IsClosed);
        }

        [Test]
        public void OpeningThePageTwice_IsStillOnePage()
        {
            var g = new HomeInputGate(); g.SetOpen("BattlePassCanvas", true); g.SetOpen("BattlePassCanvas", true);
            Assert.AreEqual(1, g.OpenCount); g.SetOpen("BattlePassCanvas", false); Assert.IsFalse(g.IsClosed);
        }

        [Test]
        public void TwoStackedPages_KeepTheGateClosed_UntilTheLastOneCloses()
        {
            var g = new HomeInputGate();
            g.SetOpen("DeckBuilderCanvas", true); g.SetOpen("SpellLoadoutPickerCanvas", true);
            Assert.AreEqual(2, g.OpenCount);
            g.SetOpen("SpellLoadoutPickerCanvas", false); Assert.IsTrue(g.IsClosed, "the deck builder is still up: nothing may fall through to the Home");
            g.SetOpen("DeckBuilderCanvas", false); Assert.IsFalse(g.IsClosed);
        }

        [Test]
        public void ThePoll_ReplacesTheWholeSet()
        {
            var g = new HomeInputGate(); g.SetOpen("ShopCanvas", true);
            g.Sync(new[] { "BattlePassCanvas", "Battle", "" }); Assert.AreEqual(2, g.OpenCount); Assert.IsFalse(g.IsOpen("ShopCanvas"));
            g.Sync(null); Assert.IsFalse(g.IsClosed);
            g.SetOpen("", true); g.SetOpen(null, true); Assert.IsFalse(g.IsClosed, "no name, no page");
        }

        [Test]
        public void AClosedGate_BlocksEveryHomeTap_EvenOverNoUi()
        {
            Assert.IsTrue(HomeInputGate.BlocksHomeTap(true, false, false));
            Assert.IsTrue(HomeInputGate.BlocksHomeTap(false, true, false));
            Assert.IsTrue(HomeInputGate.BlocksHomeTap(false, false, true));
            Assert.IsFalse(HomeInputGate.BlocksHomeTap(false, false, false));
        }

        [Test]
        public void TheBattlePass_TheDeckBuilder_AndTheLineupPicker_AreAmongTheGatedPages_AndTheHomeIsNot()
        {
            CollectionAssert.Contains(HomeInputGate.PageCanvasNames, "BattlePassCanvas");
            CollectionAssert.Contains(HomeInputGate.PageCanvasNames, "DeckBuilderCanvas");
            CollectionAssert.Contains(HomeInputGate.PageCanvasNames, "SpellLoadoutPickerCanvas");
            CollectionAssert.DoesNotContain(HomeInputGate.PageCanvasNames, "EmpireCanvas");
            foreach (string home in HomeInputGate.HomeCanvasNames) CollectionAssert.DoesNotContain(HomeInputGate.PageCanvasNames, home);
        }
    }
}
