using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2346 (BS P2339): 100 Gold for reaching Avatar level 2, 3 and 4, and the two level-up bands that say so. Relationships: each level pays once, nothing below 2 or above 4, and a jump over several levels pays each one.</summary>
    public class LevelGoldTests
    {
        [Test]
        public void OnlyLevelsTwoToFour_PayGold_TheSameAmountEach()
        {
            for (int level = 1; level <= 12; level++)
                Assert.AreEqual(level >= 2 && level <= 4 ? LevelProgress.LevelGoldAmount : 0, LevelProgress.GoldFor(level), "level " + level);
        }

        [Test]
        public void TheLevelsCrossed_PayEachOnce_AndNoLevelPaysTwice()
        {
            Assert.AreEqual(100, LevelProgress.GoldForLevelsCrossed(1, 2));
            Assert.AreEqual(300, LevelProgress.GoldForLevelsCrossed(1, 4));
            Assert.AreEqual(0, LevelProgress.GoldForLevelsCrossed(4, 5), "level 5 pays no Gold");
            Assert.AreEqual(0, LevelProgress.GoldForLevelsCrossed(2, 2), "no level crossed, nothing paid (a loss adds no level)");
            Assert.AreEqual(LevelProgress.GoldForLevelsCrossed(1, 3) + LevelProgress.GoldForLevelsCrossed(3, 4), LevelProgress.GoldForLevelsCrossed(1, 4), "paying in steps equals paying at once");
        }

        [Test]
        public void TheBands_ShowTheGrantedGold_ThenTheNextReward_AndFromLevelFiveTheNextBonus()
        {
            CollectionAssert.AreEqual(new[] { "LevelGold", "NextGold" }, LevelProgress.PreviewGains(LevelProgress.For(2)).Select(g => g.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "LevelGold", "NextGold" }, LevelProgress.PreviewGains(LevelProgress.For(3)).Select(g => g.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "LevelGold", "NextLevel" }, LevelProgress.PreviewGains(LevelProgress.For(4)).Select(g => g.Key).ToArray(), "no Gold after level 4: the next bonus level instead");
            Assert.IsFalse(LevelProgress.PreviewGains(LevelProgress.For(6)).Any(g => g.Key.Contains("Gold")), "from level 5 the bands are the next-bonus preview");
        }
    }
}
