using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Empire upgrade quote mirrors the real rules (same order, same tables) so the screen can
    /// state cost, timer, prerequisite, unlock and the exact blocker without ever contradicting a real press.</summary>
    public class EmpireUpgradeQuoteTests
    {
        private static PlayerProfile Fresh() => new PlayerProfile();

        [Test]
        public void FreshGate_Quote_MatchesVerifiedGateNumbers_AndIsCastleBlocked()
        {
            EmpireUpgradeQuote q = EmpireUpgradeQuote.For(Fresh(), EmpireBuildingId.Gate);
            Assert.AreEqual(3, q.TargetLevel);
            Assert.AreEqual(1900, q.GoldCost);
            Assert.AreEqual(2200, q.MaterialsCost);
            Assert.AreEqual(5, q.RequiredCastleLevel);
            Assert.AreEqual(EmpireUpgradeBlock.CastlePrerequisite, q.Block);
            Assert.Greater(q.DurationSeconds, 0);
            StringAssert.Contains("Campaign Ch2", q.Unlocks);
            Assert.AreEqual("CASTLE L5 FIRST", q.ButtonLabel());
        }

        [Test]
        public void BlockOrder_MatchesTryStart_Castle_Then_Gold_Then_Materials()
        {
            var p = Fresh();
            p.castleLevel = 5;
            p.gold = 0; p.constructionMaterials = 0;
            Assert.AreEqual(EmpireUpgradeBlock.NeedGold, EmpireUpgradeQuote.For(p, EmpireBuildingId.Gate).Block);
            p.gold = 5000;
            EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, EmpireBuildingId.Gate);
            Assert.AreEqual(EmpireUpgradeBlock.NeedMaterials, q.Block);
            Assert.AreEqual(2200, q.MaterialsShort);
            StringAssert.Contains("Campaign", q.BlockedMessage(5), "The way out (where Materials come from) is stated.");
            p.constructionMaterials = 2200;
            Assert.IsTrue(EmpireUpgradeQuote.For(p, EmpireBuildingId.Gate).Startable);
        }

        [Test]
        public void Quote_AgreesWithTheRealStart_ForEveryBuilding()
        {
            foreach (EmpireBuildingId b in new[] { EmpireBuildingId.Castle, EmpireBuildingId.Barracks, EmpireBuildingId.Gate })
            {
                var p = Fresh();
                p.castleLevel = 30; p.gold = 999999; p.constructionMaterials = 999999;
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, b);
                bool started = EmpireConstructionService.TryStart(p, b, "quote-" + b, out string error);
                Assert.AreEqual(q.Startable, started, b + ": " + error);
                if (started)
                {
                    Assert.AreEqual(q.TargetLevel, p.empireConstruction.targetLevel);
                    Assert.AreEqual(q.GoldCost, p.empireConstruction.costGold);
                    Assert.AreEqual(q.MaterialsCost, p.empireConstruction.costMaterials);
                    Assert.AreEqual(EmpireUpgradeBlock.ProjectActive, EmpireUpgradeQuote.For(p, b).Block);
                }
            }
        }

        [Test]
        public void GoalLine_NamesTheCastleStep_WhenTheCastleGatesTheGate()
        {
            string goal = EmpireUpgradeQuote.GoalLine(Fresh());
            StringAssert.Contains("Gate L1->L3", goal);
            StringAssert.Contains("1,900 Gold", goal);
            StringAssert.Contains("2,200 Materials", goal);
            StringAssert.Contains("Castle L5", goal);
            StringAssert.Contains("Next step: Castle", goal);
        }
    }
}
