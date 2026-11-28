using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2588: the Battle V2 star rule. Relationships only (3 stars implies the 2-star conditions, a loss is 0, more HP never fewer stars); the thresholds live in StageStars.TierFor.</summary>
    public class StageStarsV2Tests
    {
        private static readonly (int chapter, bool boss)[] Kinds = { (1, false), (2, false), (3, false), (1, true), (2, true), (3, true) };

        private static StageStarInput In(bool win, int hpPercent, int clashes, int cards, int chapter, bool boss) => new StageStarInput(win, hpPercent, 100, 12, clashes, cards, chapter, boss);

        [SetUp] public void SetUp() { BattleRules.SetV2(true); }
        [TearDown] public void TearDown() { BattleRules.SetV2(false); }

        [Test]
        public void ALoss_IsZeroStars_AndAnyWinIsAtLeastOne()
        {
            foreach (var k in Kinds)
            {
                Assert.AreEqual(0, StageStars.Evaluate(In(false, 100, 0, 0, k.chapter, k.boss)));
                Assert.GreaterOrEqual(StageStars.Evaluate(In(true, 1, 99, 99, k.chapter, k.boss)), 1);
            }
        }

        [Test]
        public void ThreeStars_ImpliesTheTwoStarConditions_ForEveryTier()
        {
            foreach (var k in Kinds)
            {
                StageStars.V2Tier t = StageStars.TierFor(k.chapter, k.boss);
                Assert.GreaterOrEqual(t.Hp3, t.Hp2, "3 stars never needs less HP than 2 stars");
                if (t.Clashes3 >= 0 && t.Clashes2 >= 0) Assert.LessOrEqual(t.Clashes3, t.Clashes2, "3 stars never allows more lost clashes than 2 stars");
            }
        }

        [Test]
        public void MoreHealth_NeverGivesFewerStars_AndFewerLosses_NeverGiveFewerStars()
        {
            foreach (var k in Kinds)
            {
                int prev = 0;
                for (int hp = 0; hp <= 100; hp++) { int s = StageStars.Evaluate(In(true, hp, 2, 2, k.chapter, k.boss)); Assert.GreaterOrEqual(s, prev, $"{k} hp {hp}"); prev = s; }
                prev = 3;
                for (int c = 0; c <= 40; c++) { int s = StageStars.Evaluate(In(true, 100, c, 2, k.chapter, k.boss)); Assert.LessOrEqual(s, prev, $"{k} clashes {c}"); prev = s; }
            }
        }

        [Test]
        public void APerfectWin_IsThreeStars_ForEveryTier_AndTheBossTierIsNotHarderThanNormalInChapter1()
        {
            foreach (var k in Kinds) Assert.AreEqual(3, StageStars.Evaluate(In(true, 100, 0, 0, k.chapter, k.boss)), k.ToString());
            Assert.LessOrEqual(StageStars.BossChapter1.Hp3, StageStars.NormalChapter1.Hp3);
        }

        [Test]
        public void TheClassicRule_StillAppliesOutsideV2()
        {
            BattleRules.SetV2(false);
            Assert.AreEqual(3, StageStars.Evaluate(new StageStarInput(true, 100, 100, 10, 0, 0)));
            Assert.AreEqual(1, StageStars.Evaluate(new StageStarInput(true, 40, 100, 10, 0, 0)));
            Assert.AreEqual(0, StageStars.Evaluate(new StageStarInput(false, 100, 100, 1, 0, 0)));
        }
    }
}
