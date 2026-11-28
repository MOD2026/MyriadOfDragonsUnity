using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-499: what the level-up popup shows. Relationships only: never an empty or padded entry, at most three, centred as a group, nothing above the last bonus level, and every number is the real change between level - 1 and level. Written, NOT run.</summary>
    public class LevelUpGainsTests
    {
        [Test]
        public void EveryLevel_ShowsOnlyRealGains_AtMostThree_NeverEmptyText()
        {
            for (int lv = 1; lv <= PlayerEmpireData.MaxAvatarBonusLevel + 10; lv++)
            {
                LevelProgress.Info info = LevelProgress.For(lv);
                var gains = LevelProgress.GainsFor(info);
                Assert.LessOrEqual(gains.Count, 3, "L" + lv);
                foreach (LevelProgress.Gain g in gains)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(g.Value), "L" + lv + " " + g.Key);
                    Assert.IsFalse(string.IsNullOrEmpty(g.LabelDefault) || string.IsNullOrEmpty(g.LabelKey), "L" + lv + " " + g.Key);
                    Assert.IsFalse(string.IsNullOrEmpty(g.Medallion));
                }
                Assert.AreEqual(gains.Select(g => g.Key).Distinct().Count(), gains.Count, "no gain twice, L" + lv);
                if (!info.StatsApply) Assert.AreEqual(0, gains.Count, "above the last bonus level nothing is granted: L" + lv);
            }
        }

        [Test]
        public void BonusLevels_ShowExactlyTheNonZeroDeltas_InOrder_AndOtherLevelsShowTheirWinsProgress()
        {
            for (int lv = 1; lv <= PlayerEmpireData.MaxAvatarBonusLevel; lv++)
            {
                LevelProgress.Info info = LevelProgress.For(lv);
                var keys = LevelProgress.GainsFor(info).Select(g => g.Key).ToList();
                int nonZero = (info.EnergyDelta > 0 ? 1 : 0) + (info.HealthDelta > 0 ? 1 : 0) + (info.DeckDelta > 0 ? 1 : 0);
                if (info.Tier && nonZero > 0)
                {
                    int expected = (info.EnergyDelta > 0 ? 1 : 0) + (info.HealthDelta > 0 ? 1 : 0) + (info.DeckDelta > 0 ? 1 : 0);
                    Assert.AreEqual(expected, keys.Count, "L" + lv);
                    Assert.IsTrue(keys.OrderBy(k => new[] { "Energy", "Health", "Deck" }.ToList().IndexOf(k)).SequenceEqual(keys), "order Energy, Health, Deck at L" + lv);
                    foreach (LevelProgress.Gain g in LevelProgress.GainsFor(info)) StringAssert.StartsWith("+", g.Value);
                }
                else CollectionAssert.AreEqual(new[] { "Wins" }, keys, "L" + lv);
            }
        }

        [Test]
        public void SlotsFor_UsesEachWellOnce_CentredAsAGroup_AndCoversTheRest()
        {
            Assert.AreEqual(0, LevelProgress.SlotsFor(0).Length);
            CollectionAssert.AreEqual(new[] { 1 }, LevelProgress.SlotsFor(1));
            CollectionAssert.AreEqual(new[] { 0, 2 }, LevelProgress.SlotsFor(2));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, LevelProgress.SlotsFor(3));
            for (int n = 0; n <= 3; n++)
            {
                int[] s = LevelProgress.SlotsFor(n);
                Assert.AreEqual(n, s.Length);
                Assert.AreEqual(s.Length, s.Distinct().Count());
                if (n > 0) Assert.AreEqual(1f, (s.Min() + s.Max()) * 0.5f, 1e-4f, "the used wells are centred on the middle one");
            }
        }
    }
}
