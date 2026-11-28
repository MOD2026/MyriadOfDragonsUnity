using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1718 / CR-1733: the pure, Gold-only skill upgrade rules and their data. Written, NOT run.</summary>
    public class CardSkillUpgradeRulesTests
    {
        private const string Id = "warrior";      // a HexSparkDamage card in the data; its rarity band decides the gates

        private static CardProgressionRecord Rec(int cardLevel, int copies, int skill) => new CardProgressionRecord { cardId = Id, cardLevel = cardLevel, copyCount = copies, skillLevel = skill };

        [Test]
        public void Costs_AreGoldOnly_TheLockedTable()
        {
            Assert.AreEqual(200, CardSkillCatalog.UpgradeCost(2).Value); Assert.AreEqual(400, CardSkillCatalog.UpgradeCost(3).Value);
            Assert.AreEqual(600, CardSkillCatalog.UpgradeCost(4).Value); Assert.AreEqual(800, CardSkillCatalog.UpgradeCost(5).Value);
            Assert.IsNull(CardSkillCatalog.UpgradeCost(1)); Assert.IsNull(CardSkillCatalog.UpgradeCost(6));
            for (int to = 3; to <= 5; to++) Assert.Greater(CardSkillCatalog.UpgradeCost(to).Value, CardSkillCatalog.UpgradeCost(to - 1).Value, "each step costs more than the last");
        }

        [Test]
        public void Gates_ComeFromTheRarityBand_AllFiveLevels_NoNulls()
        {
            int[][] band = { new[] { 2, 3, 5, 7, 10 }, new[] { 3, 4, 6, 8, 12 }, new[] { 4, 6, 8, 10, 15 }, new[] { 5, 8, 10, 12, 18 } };
            var db = new UnityEngine.GameObject("UpgradeDb");
            try
            {
                var cdb = db.AddComponent<CardDatabase>(); cdb.Initialize();
                foreach (Card c in cdb.AllCards)
                {
                    int[] m = band[c.Rarity <= 2 ? 0 : c.Rarity <= 4 ? 1 : c.Rarity <= 6 ? 2 : 3];
                    for (int sk = 1; sk <= 5; sk++) Assert.AreEqual(m[sk - 1], CardSkillCatalog.MilestoneCardLevel(c.Id, sk), c.Id + " skill " + sk);
                    Assert.AreEqual(m[0], CardSkillCatalog.UnlockCardLevel(c.Id), c.Id + ": the unlock is skill 1's gate");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(db); }
        }

        [Test]
        public void Check_CardLevelBelowGate_IsRefused()
        {
            int gate = CardSkillCatalog.MilestoneCardLevel(Id, 2);
            CardSkillUpgradeCheck c = CardSkillUpgradeRules.Check(Rec(gate - 1, 1, 1), 1000000);
            Assert.IsFalse(c.CanUpgrade); Assert.AreEqual(CardSkillUpgradeReason.CardLevelBelowGate, c.Reason); Assert.AreEqual(gate, c.GateCardLevel);
        }

        [Test]
        public void Check_NeedsNoDuplicates_OneCopyIsEnough()
        {
            Assert.IsTrue(CardSkillUpgradeRules.Check(Rec(100, 1, 1), 200).CanUpgrade, "a single owned copy can be upgraded: no duplicate rule");
            Assert.IsTrue(CardSkillUpgradeRules.Check(Rec(100, 1, 4), 800).CanUpgrade);
        }

        [Test]
        public void Check_NotEnoughGold_IsRefused()
        {
            CardSkillUpgradeCheck c = CardSkillUpgradeRules.Check(Rec(100, 1, 1), 199);
            Assert.IsFalse(c.CanUpgrade); Assert.AreEqual(CardSkillUpgradeReason.NotEnoughGold, c.Reason); Assert.AreEqual(200, c.Gold);
            Assert.IsTrue(CardSkillUpgradeRules.Check(Rec(100, 1, 1), 200).CanUpgrade);
        }

        [Test]
        public void Check_AlreadySkill5_UnknownCard_AndNoRecord_AreRefused()
        {
            Assert.AreEqual(CardSkillUpgradeReason.AlreadyMaxSkill, CardSkillUpgradeRules.Check(Rec(100, 9, 5), 9999999).Reason);
            Assert.AreEqual(CardSkillUpgradeReason.UnknownCard, CardSkillUpgradeRules.Check(new CardProgressionRecord { cardId = "not_a_card", cardLevel = 100, copyCount = 9 }, 9999999).Reason);
            Assert.AreEqual(CardSkillUpgradeReason.UnknownCard, CardSkillUpgradeRules.Check(null, 9999999).Reason);
        }

        [Test]
        public void Apply_Success_DebitsGoldOnly_RaisesTheSkillByOne_LeavesCopiesAlone()
        {
            CardProgressionRecord r = Rec(100, 3, 3); int gold = 10000;
            CardSkillUpgradeCheck c = CardSkillUpgradeRules.Apply(r, ref gold, 3);
            Assert.IsTrue(c.CanUpgrade); Assert.AreEqual(4, r.skillLevel); Assert.AreEqual(9400, gold, "3 to 4 costs 600"); Assert.AreEqual(3, r.copyCount, "no duplicate is consumed");
            c = CardSkillUpgradeRules.Apply(r, ref gold, 4);
            Assert.IsTrue(c.CanUpgrade); Assert.AreEqual(5, r.skillLevel); Assert.AreEqual(8600, gold, "4 to 5 costs 800"); Assert.AreEqual(3, r.copyCount);
        }

        [Test]
        public void Apply_Refused_ChangesNothing()
        {
            CardProgressionRecord r = Rec(1, 2, 1); int gold = 50;
            CardSkillUpgradeCheck c = CardSkillUpgradeRules.Apply(r, ref gold, 1);
            Assert.IsFalse(c.CanUpgrade); Assert.AreEqual(1, r.skillLevel); Assert.AreEqual(2, r.copyCount); Assert.AreEqual(50, gold);
        }

        [Test]
        public void Apply_IsIdempotent_ADoubleCallAppliesOnce()
        {
            CardProgressionRecord r = Rec(100, 1, 1); int gold = 5000;
            Assert.IsTrue(CardSkillUpgradeRules.Apply(r, ref gold, 1).CanUpgrade);
            CardSkillUpgradeCheck again = CardSkillUpgradeRules.Apply(r, ref gold, 1);
            Assert.IsFalse(again.CanUpgrade); Assert.AreEqual(CardSkillUpgradeReason.StaleRequest, again.Reason);
            Assert.AreEqual(2, r.skillLevel); Assert.AreEqual(4800, gold);
        }

        [Test]
        public void PrisonDiscount_MultipliesByOneHundredMinusPOverOneHundred_RoundsDown_AndClamps()
        {
            Assert.AreEqual(200, CardSkillUpgradeRules.DiscountedPrice(200, 0));
            Assert.AreEqual(188, CardSkillUpgradeRules.DiscountedPrice(200, 6), "200 x 94 / 100 = 188"); Assert.AreEqual(376, CardSkillUpgradeRules.DiscountedPrice(400, 6)); Assert.AreEqual(564, CardSkillUpgradeRules.DiscountedPrice(600, 6)); Assert.AreEqual(752, CardSkillUpgradeRules.DiscountedPrice(800, 6));
            Assert.AreEqual(198, CardSkillUpgradeRules.DiscountedPrice(200, 1), "200 x 99 / 100 = 198"); Assert.AreEqual(396, CardSkillUpgradeRules.DiscountedPrice(400, 1)); Assert.AreEqual(594, CardSkillUpgradeRules.DiscountedPrice(600, 1)); Assert.AreEqual(792, CardSkillUpgradeRules.DiscountedPrice(800, 1));
            Assert.AreEqual(1, CardSkillUpgradeRules.DiscountedPrice(2, 1), "rounds down: 2 x 99 / 100 = 1.98");
            Assert.AreEqual(564, CardSkillUpgradeRules.DiscountedPrice(600, 7), "7 clamps to 6");
            Assert.AreEqual(600, CardSkillUpgradeRules.DiscountedPrice(600, -3), "negative clamps to 0");
            Assert.AreEqual(0, CardSkillUpgradeRules.DiscountedPrice(1, 6), "rounds down");
            Assert.AreEqual(9, CardSkillUpgradeRules.DiscountedPrice(10, 6), "10 x 94 / 100 = 9.4 -> 9");
            CardProgressionRecord r = Rec(100, 1, 1); int gold = 188;
            Assert.IsTrue(CardSkillUpgradeRules.Apply(r, ref gold, 1, 6).CanUpgrade, "the discounted price is what is debited"); Assert.AreEqual(0, gold);
        }
    }
}
