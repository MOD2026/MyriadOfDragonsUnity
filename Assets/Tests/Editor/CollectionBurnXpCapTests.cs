using System.Collections.Generic;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1810: a duplicate burn when the daily XP cap is spent is REFUSED (the duplicate is kept, nothing granted, no receipt); with headroom it grants exactly the headroom; the receipt shows the XP actually granted. Written, NOT run.</summary>
    public class CollectionBurnXpCapTests
    {
        private const int Rarity = 3;
        private static int BaseYield => CollectionBurnRules.GetYield(CollectionBurnPath.TrainingXp, Rarity);

        [SetUp] public void SetUp() { CollectionBurnService.ClearCommittedReceiptsForTests(); ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests(); }
        [TearDown] public void TearDown() { CollectionBurnService.ClearCommittedReceiptsForTests(); ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.ResetForTests(); }

        private static PlayerProfile Profile(int copies = 3, int xp = 0)
        {
            var p = new PlayerProfile(); CollectionSchemaMigration.Apply(p);
            p.cardProgression.Add(new CardProgressionRecord { cardId = "warrior", copyCount = copies, cardLevel = 1, trainingXp = xp });
            return p;
        }

        private static bool Burn(PlayerProfile p, string receipt, out CollectionBurnReceiptResult r) =>
            CollectionBurnService.TryBurnCopy(p, "warrior", CollectionBurnPath.TrainingXp, receipt, out r, resolveRarity: id => Rarity, saveFn: _ => true);

        // ---------------- no caps, multiplier 1: unchanged ----------------

        [Test]
        public void NoCaps_MultiplierOne_IsTheOldBurn_AndTheReceiptShowsTheYield()
        {
            PlayerProfile p = Profile(copies: 3);
            Assert.IsTrue(Burn(p, "r1", out CollectionBurnReceiptResult r));
            Assert.AreEqual(2, p.cardProgression[0].copyCount); Assert.AreEqual(BaseYield, r.YieldAmount); Assert.AreEqual(BaseYield, r.BaseYield);
            Assert.AreEqual(BaseYield, p.cardProgression[0].trainingXp + LevelXp(p.cardProgression[0]));
        }

        private static int LevelXp(CardProgressionRecord rec) { int sum = 0; for (int l = 1; l < rec.cardLevel; l++) sum += CollectionTrainingRules.XpCostForNextLevel(l); return sum; }

        // ---------------- cap spent: refused ----------------

        [Test]
        public void BurnCapSpent_TheBurnIsRefused_TheDuplicateStays_NothingChanges_NoReceipt()
        {
            CardXpSourceRules.SetCapsForTests(0, 50);
            PlayerProfile p = Profile(copies: 3);
            CardXpCapRules.Grant(p.collectionWallet, true, 50, System.DateTime.UtcNow);      // the burn cap of 50 is spent
            string walletBefore = UnityEngine.JsonUtility.ToJson(p.collectionWallet); int goldBefore = p.gold;
            bool ok = Burn(p, "refused", out CollectionBurnReceiptResult r);
            Assert.IsFalse(ok); Assert.AreEqual(CollectionBurnError.BurnRefusedDailyXpCap, r.Error); Assert.IsFalse(r.Success);
            Assert.AreEqual(3, p.cardProgression[0].copyCount, "the duplicate is NOT consumed"); Assert.AreEqual(0, p.cardProgression[0].trainingXp);
            Assert.AreEqual(walletBefore, UnityEngine.JsonUtility.ToJson(p.collectionWallet), "the wallet is unchanged"); Assert.AreEqual(goldBefore, p.gold);
            ReleaseFlags.SetBetaXpMultiplierForTests(null); CardXpSourceRules.SetCapsForTests(0, 0);
            Assert.IsTrue(Burn(p, "refused", out CollectionBurnReceiptResult again), "no receipt was written for the refusal: the same id burns normally once the cap is gone"); Assert.AreEqual(2, p.cardProgression[0].copyCount); Assert.IsTrue(again.Success);
        }

        [Test]
        public void AccountCapSpent_RefusesTheBurnToo_AndDoesNotTouchOtherPaths()
        {
            CardXpSourceRules.SetCapsForTests(100, 0);
            PlayerProfile p = Profile(copies: 4);
            CardXpCapRules.Grant(p.collectionWallet, false, 100, System.DateTime.UtcNow);      // the account cap is spent by another source
            Assert.IsFalse(Burn(p, "a", out CollectionBurnReceiptResult r)); Assert.AreEqual(CollectionBurnError.BurnRefusedDailyXpCap, r.Error); Assert.AreEqual(4, p.cardProgression[0].copyCount);
            Assert.IsTrue(CollectionBurnService.TryBurnCopy(p, "warrior", CollectionBurnPath.ForgeCredit, "forge", out _, resolveRarity: id => Rarity, saveFn: _ => true), "burning for forge credits gives no XP: not held by an XP cap");
            Assert.AreEqual(3, p.cardProgression[0].copyCount);
        }

        // ---------------- partial headroom ----------------

        [Test]
        public void PartialHeadroom_GrantsExactlyTheHeadroom_AndConsumesTheDuplicate()
        {
            if (BaseYield < 2) Assert.Inconclusive("the rarity-3 yield is below 2: no partial headroom to test");
            int headroom = BaseYield - 1;
            ReleaseFlags.SetBetaXpMultiplierForTests(1);
            CardXpSourceRules.SetCapsForTests(0, headroom);
            PlayerProfile p = Profile(copies: 3);
            Assert.IsTrue(Burn(p, "partial", out CollectionBurnReceiptResult r), r.Error.ToString());
            Assert.AreEqual(headroom, r.YieldAmount, "the receipt shows the XP actually granted"); Assert.AreEqual(BaseYield, r.BaseYield, "the base yield is kept in its own field");
            Assert.AreEqual(2, p.cardProgression[0].copyCount, "the duplicate is consumed"); Assert.AreEqual(headroom, LevelXp(p.cardProgression[0]) + p.cardProgression[0].trainingXp);
            Assert.AreEqual(0, CardXpCapRules.Remaining(p.collectionWallet, true, System.DateTime.UtcNow));
            Assert.IsFalse(Burn(p, "next", out CollectionBurnReceiptResult next)); Assert.AreEqual(CollectionBurnError.BurnRefusedDailyXpCap, next.Error); Assert.AreEqual(2, p.cardProgression[0].copyCount, "now spent: the next burn is refused");
        }

        [Test]
        public void WithTheMultiplier_TheReceiptShowsTheMultipliedXpClippedToTheHeadroom()
        {
            ReleaseFlags.SetBetaXpMultiplierForTests(8);
            CardXpSourceRules.SetCapsForTests(0, BaseYield * 8 - 3);
            PlayerProfile p = Profile(copies: 3);
            Assert.IsTrue(Burn(p, "m8", out CollectionBurnReceiptResult r));
            Assert.AreEqual(BaseYield * 8 - 3, r.YieldAmount); Assert.AreEqual(BaseYield, r.BaseYield);
        }

        [Test]
        public void MultiplierEight_NoCap_ShowsTheMultipliedXp()
        {
            ReleaseFlags.SetBetaXpMultiplierForTests(8);
            PlayerProfile p = Profile(copies: 3);
            Assert.IsTrue(Burn(p, "m8b", out CollectionBurnReceiptResult r)); Assert.AreEqual(BaseYield * 8, r.YieldAmount); Assert.AreEqual(BaseYield, r.BaseYield);
        }

        [Test]
        public void OtherPaths_StillReportTheirYield()
        {
            PlayerProfile p = Profile(copies: 3);
            Assert.IsTrue(CollectionBurnService.TryBurnCopy(p, "warrior", CollectionBurnPath.Dust, "d", out CollectionBurnReceiptResult r, resolveRarity: id => Rarity, saveFn: _ => true));
            Assert.AreEqual(CollectionBurnRules.GetYield(CollectionBurnPath.Dust, Rarity), r.YieldAmount); Assert.AreEqual(r.YieldAmount, r.BaseYield);
        }

        [Test]
        public void ARefusedBurnAfterAFailedSave_IsStillRolledBack()
        {
            CardXpSourceRules.SetCapsForTests(0, 1000);
            PlayerProfile p = Profile(copies: 3);
            bool ok = CollectionBurnService.TryBurnCopy(p, "warrior", CollectionBurnPath.TrainingXp, null, out CollectionBurnReceiptResult r, resolveRarity: id => Rarity, saveFn: _ => false);
            Assert.IsFalse(ok); Assert.AreEqual(CollectionBurnError.SaveFailed, r.Error); Assert.AreEqual(3, p.cardProgression[0].copyCount);
            Assert.AreEqual(1000, CardXpCapRules.Remaining(p.collectionWallet, true, System.DateTime.UtcNow), "the cap counter is rolled back with the rest");
        }
    }
}
