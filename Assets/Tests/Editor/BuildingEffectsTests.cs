using System;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1772: the building effects of the seven buildings behind building_ladders_v2: pure relationships, and flag off = the old behaviour. Written, NOT run.</summary>
    public class BuildingEffectsTests
    {
        private static readonly DateTime Day1 = new DateTime(2026, 11, 18, 9, 0, 0, DateTimeKind.Utc);
        [TearDown] public void TearDown() { ReleaseFlags.SetBuildingLaddersV2ForTests(null); BuildingEffects.ResetForTests(); }

        private static PlayerProfile P(int storage = 1, int quarry = 1, int tree = 1, int prison = 1, int academy = 1, int training = 1, int materials = 0)
        {
            var p = new PlayerProfile { constructionMaterials = materials };
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Storage, storage); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Quarry, quarry);
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.TreeOfKnowledge, tree); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Prison, prison);
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Academy, academy); EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.TrainingGrounds, training);
            return p;
        }

        // ---------------- pure ----------------

        [Test]
        public void Bands_AreFiveLevelsEach()
        {
            Assert.AreEqual(0, BuildingEffects.Band(1)); Assert.AreEqual(0, BuildingEffects.Band(5)); Assert.AreEqual(1, BuildingEffects.Band(6)); Assert.AreEqual(1, BuildingEffects.Band(10));
            Assert.AreEqual(2, BuildingEffects.Band(11)); Assert.AreEqual(3, BuildingEffects.Band(16)); Assert.AreEqual(4, BuildingEffects.Band(21)); Assert.AreEqual(5, BuildingEffects.Band(26)); Assert.AreEqual(5, BuildingEffects.Band(30));
            Assert.AreEqual(0, BuildingEffects.Band(0)); Assert.AreEqual(5, BuildingEffects.Band(99));
        }

        [Test]
        public void StorageCap_IsBasePlusAStepPerLevelByBand_NeverFallsWithLevel()
        {
            Assert.AreEqual(101640, BuildingEffects.StorageMaterialsCap(0));
            Assert.AreEqual(101640 + 1000, BuildingEffects.StorageMaterialsCap(1));
            Assert.AreEqual(101640 + 5 * 1000, BuildingEffects.StorageMaterialsCap(5));
            Assert.AreEqual(101640 + 5 * 1000 + 2000, BuildingEffects.StorageMaterialsCap(6), "level 6 is in the second band: +2,000");
            Assert.AreEqual(101640 + 5 * (1000 + 2000 + 3000 + 4000 + 5000 + 6000), BuildingEffects.StorageMaterialsCap(30));
            int prev = 0; for (int l = 0; l <= 40; l++) { int c = BuildingEffects.StorageMaterialsCap(l); Assert.GreaterOrEqual(c, prev, "level " + l); prev = c; }
        }

        [Test]
        public void ClipGrant_ClipsAtTheCap_AndNeverDeletesABalanceAboveIt()
        {
            Assert.AreEqual(150, BuildingEffects.ClipGrant(100, 50, 1000)); Assert.AreEqual(1000, BuildingEffects.ClipGrant(900, 500, 1000), "clipped");
            Assert.AreEqual(1000, BuildingEffects.ClipGrant(1000, 50, 1000), "at the cap: nothing added");
            Assert.AreEqual(5000, BuildingEffects.ClipGrant(5000, 50, 1000), "above the cap (a cap that fell, or an old balance): kept whole");
            Assert.AreEqual(5000, BuildingEffects.ClipGrant(5000, 0, 1000)); Assert.AreEqual(300, BuildingEffects.ClipGrant(300, -10, 1000), "a non-positive grant changes nothing");
            for (int cur = 0; cur <= 3000; cur += 250) foreach (int grant in new[] { -5, 0, 1, 700, 99999 })
                Assert.GreaterOrEqual(BuildingEffects.ClipGrant(cur, grant, 1000), cur, "cur " + cur + " grant " + grant);
        }

        [Test]
        public void QuarryDiscountsSlotsAndBonus_FollowTheBands()
        {
            int[] quarry = { 10, 20, 30, 40, 50, 60 }, pct = { 1, 2, 3, 4, 5, 6 }, xp = { 100, 200, 300, 400, 500, 600 };
            for (int band = 0; band < 6; band++)
            {
                int lv = band * 5 + 1, lvEnd = band * 5 + 5;
                foreach (int l in new[] { lv, lvEnd })
                {
                    Assert.AreEqual(quarry[band], BuildingEffects.QuarryMaterialsPerDay(l), "quarry " + l); Assert.AreEqual(pct[band], BuildingEffects.EvolutionGoldDiscountPercent(l), "tree " + l);
                    Assert.AreEqual(pct[band], BuildingEffects.SkillUpGoldDiscountPercent(l), "prison " + l); Assert.AreEqual(xp[band], BuildingEffects.TrainingBonusXp(l), "training " + l);
                }
            }
            Assert.AreEqual(0, BuildingEffects.QuarryMaterialsPerDay(0)); Assert.AreEqual(0, BuildingEffects.TrainingBonusXp(0));
        }

        [Test]
        public void Discount_RoundsDown()
        {
            Assert.AreEqual(98, BuildingEffects.ApplyDiscount(99, 1), "99 x 99 / 100 = 98.01"); Assert.AreEqual(9, BuildingEffects.ApplyDiscount(10, 6), "9.4 -> 9");
            Assert.AreEqual(1000, BuildingEffects.ApplyDiscount(1000, 0)); Assert.AreEqual(0, BuildingEffects.ApplyDiscount(1, 100)); Assert.AreEqual(1000, BuildingEffects.ApplyDiscount(1000, -5));
        }

        [Test]
        public void AcademySlots_OneTwoThree_ByTheLevelThresholds()
        {
            Assert.AreEqual(1, BuildingEffects.AcademyResearchSlots(0)); Assert.AreEqual(1, BuildingEffects.AcademyResearchSlots(1)); Assert.AreEqual(1, BuildingEffects.AcademyResearchSlots(14));
            Assert.AreEqual(2, BuildingEffects.AcademyResearchSlots(15)); Assert.AreEqual(2, BuildingEffects.AcademyResearchSlots(24));
            Assert.AreEqual(3, BuildingEffects.AcademyResearchSlots(25)); Assert.AreEqual(3, BuildingEffects.AcademyResearchSlots(30));
        }

        // ---------------- flag off = the old behaviour ----------------

        [Test]
        public void FlagOff_NothingChanges()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(false);
            PlayerProfile p = P(storage: 1, quarry: 30, tree: 30, prison: 30, academy: 30, training: 30, materials: 500);
            Assert.AreEqual(int.MaxValue, BuildingEffects.MaterialsCap(p)); Assert.AreEqual(500 + 7, BuildingEffects.Granted(p, 7), "exactly the old max(0, balance) + grant");
            p.constructionMaterials = 5000000; Assert.AreEqual(5000000 + 10, BuildingEffects.Granted(p, 10), "no cap");
            Assert.AreEqual(0, BuildingEffects.EvolutionDiscount(p)); Assert.AreEqual(0, BuildingEffects.SkillUpDiscount(p)); Assert.AreEqual(0, BuildingEffects.TrainingBonus(p));
            BuildingEffects.SyncAcademySlots(p); Assert.AreEqual(1, p.research.ownedSlotCount);
            Assert.AreEqual(QuarryClaimResult.Disabled, BuildingEffects.ClaimQuarryDaily(p, Day1, out int added)); Assert.AreEqual(0, added);
            Assert.AreEqual(1000, CollectionEvolutionRules.ComputeGoldDue(p, 3, 1000, out _, out _), "the evolution price is untouched");
        }

        // ---------------- flag on ----------------

        [Test]
        public void FlagOn_GrantsClipAtTheStorageCap_AndABalanceAboveItIsKept()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            PlayerProfile p = P(storage: 1, materials: 101000);
            int cap = BuildingEffects.StorageMaterialsCap(1);
            Assert.AreEqual(cap, BuildingEffects.MaterialsCap(p)); Assert.AreEqual(cap, BuildingEffects.Granted(p, 5000), "clipped");
            p.constructionMaterials = cap + 9999; Assert.AreEqual(cap + 9999, BuildingEffects.Granted(p, 5000), "above the cap: kept, nothing added");
        }

        [Test]
        public void FlagOn_QuarryClaim_OncePerUtcDay_ThroughTheCap_AndRollsOver()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            PlayerProfile p = P(quarry: 7, materials: 0);      // band 1: +20 a day
            Assert.AreEqual(QuarryClaimResult.Applied, BuildingEffects.ClaimQuarryDaily(p, Day1, out int a1)); Assert.AreEqual(20, a1); Assert.AreEqual(20, p.constructionMaterials);
            Assert.AreEqual(QuarryClaimResult.AlreadyClaimedToday, BuildingEffects.ClaimQuarryDaily(p, Day1.AddHours(10), out int a2)); Assert.AreEqual(0, a2); Assert.AreEqual(20, p.constructionMaterials);
            Assert.AreEqual(QuarryClaimResult.Applied, BuildingEffects.ClaimQuarryDaily(p, Day1.AddDays(1), out int a3), "next UTC day"); Assert.AreEqual(40, p.constructionMaterials);
            PlayerProfile full = P(quarry: 7, storage: 1, materials: BuildingEffects.StorageMaterialsCap(1) - 5);
            BuildingEffects.ClaimQuarryDaily(full, Day1, out int clipped); Assert.AreEqual(5, clipped, "the claim clips at the cap"); Assert.AreEqual(BuildingEffects.StorageMaterialsCap(1), full.constructionMaterials);
            var wallet = new CollectionMaterialWallet(); wallet.CopyDailyCountersFrom(p.collectionWallet); Assert.AreEqual(p.collectionWallet.quarryClaimDay, wallet.quarryClaimDay, "the claim day survives a wallet copy");
        }

        [Test]
        public void FlagOn_NoQuarry_ClaimsNothing()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            PlayerProfile p = P(quarry: 0);
            Assert.AreEqual(QuarryClaimResult.NoQuarry, BuildingEffects.ClaimQuarryDaily(p, Day1, out int added)); Assert.AreEqual(0, added);
        }

        [Test]
        public void FlagOn_EvolutionDiscount_SkillUpDiscount_TrainingBonus_AndAcademySlots()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            PlayerProfile p = P(tree: 10, prison: 26, academy: 15, training: 12);
            Assert.AreEqual(2, BuildingEffects.EvolutionDiscount(p)); Assert.AreEqual(6, BuildingEffects.SkillUpDiscount(p)); Assert.AreEqual(300, BuildingEffects.TrainingBonus(p));
            Assert.AreEqual(980, CollectionEvolutionRules.ComputeGoldDue(p, 3, 1000, out _, out _), "Tree Lv10: 2 percent off the recipe, rounded down");
            BuildingEffects.SyncAcademySlots(p); Assert.AreEqual(2, p.research.ownedSlotCount);
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Academy, 1); BuildingEffects.SyncAcademySlots(p); Assert.AreEqual(2, p.research.ownedSlotCount, "a slot is never taken away");
            EmpireBuildingLevels.SetLevel(p, EmpireBuildingKind.Academy, 30); BuildingEffects.SyncAcademySlots(p); Assert.AreEqual(3, p.research.ownedSlotCount);
        }

        [Test]
        public void TrainingBonus_RidesOnTheDailyAction()
        {
            var w = new CollectionMaterialWallet(); var rec = new CardProgressionRecord { cardId = "warrior", cardLevel = 1 }; int gold = 100;
            CardXpOutcome o = CardXpSourceRules.ApplyTraining(w, rec, ref gold, Day1, 300);
            Assert.IsTrue(o.Applied); Assert.AreEqual(CardXpSourceRules.TrainingXp + 300, o.Xp); Assert.AreEqual(100 - CardXpSourceRules.TrainingGold, gold);
        }
    }
}
