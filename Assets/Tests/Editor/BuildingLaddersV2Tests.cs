using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1757: the flag building_ladders_v2 enables the Materials upgrade ladder of the seven Materials-only buildings in a real build. Written, NOT run (a demo build keeps them enabled anyway).</summary>
    public class BuildingLaddersV2Tests
    {
        private static readonly EmpireBuildingKind[] Seven = { EmpireBuildingKind.Academy, EmpireBuildingKind.Storage, EmpireBuildingKind.TrainingGrounds, EmpireBuildingKind.Quarry, EmpireBuildingKind.TreeOfKnowledge, EmpireBuildingKind.Prison, EmpireBuildingKind.Embassy };

        [TearDown] public void TearDown() => ReleaseFlags.SetBuildingLaddersV2ForTests(null);

        private static PlayerProfile Profile(EmpireBuildingKind kind, int castle, int level, int materials = 100000000)
        {
            var p = new PlayerProfile { castleLevel = castle, constructionMaterials = materials };
            EmpireBuildingLevels.SetLevel(p, kind, level);
            return p;
        }

        [Test]
        public void FlagOff_TheSevenStayDisabled_AsToday()
        {
#if !MOD_DEMO_DATA
            ReleaseFlags.SetBuildingLaddersV2ForTests(false);
            foreach (EmpireBuildingKind k in Seven)
            {
                Assert.IsTrue(EmpireUpgradeAvailability.IsDisabled(EmpireBuildingIdMap.IdOf(k)), k.ToString());
                Assert.AreEqual(EmpireUpgradeBlock.NotYetAvailable, EmpireUpgradeQuote.For(Profile(k, 10, 1), k).Block, k.ToString());
            }
            Assert.IsFalse(EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Castle)); Assert.IsFalse(EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Barracks)); Assert.IsFalse(EmpireUpgradeAvailability.IsDisabled(EmpireBuildingId.Gate));
#else
            Assert.Pass("a demo build keeps the upgrade");
#endif
        }

        [Test]
        public void FlagOn_EachOfTheSevenHasAnAvailableQuote_AndTheOtherLaddersAreUntouched()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            foreach (EmpireBuildingKind k in Seven)
            {
                Assert.IsFalse(EmpireUpgradeAvailability.IsDisabled(EmpireBuildingIdMap.IdOf(k)), k.ToString());
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(Profile(k, 10, 1), k);
                Assert.AreNotEqual(EmpireUpgradeBlock.NotYetAvailable, q.Block, k.ToString()); Assert.IsTrue(q.Startable, k + " " + q.Block); Assert.AreEqual(2, q.TargetLevel, k.ToString());
            }
        }

        [Test]
        public void FlagOn_TheCastleSameTierGateStillApplies()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            foreach (EmpireBuildingKind k in Seven)
            {
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(Profile(k, castle: 1, level: 1), k);      // target 2 passes Castle 1
                Assert.AreEqual(EmpireUpgradeBlock.CastlePrerequisite, q.Block, k.ToString()); Assert.AreEqual(2, q.RequiredCastleLevel, k.ToString());
                Assert.IsTrue(EmpireUpgradeQuote.For(Profile(k, castle: 2, level: 1), k).Startable, k + ": Castle 2 allows level 2");
            }
        }

        [Test]
        public void FlagOn_TheCostIsTheSharedMaterialsLadder_NoGold_AndTheSameTimer()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(true);
            foreach (EmpireBuildingKind k in Seven)
                for (int lvl = 1; lvl <= 29; lvl += 7)
                {
                    EmpireUpgradeQuote q = EmpireUpgradeQuote.For(Profile(k, 30, lvl), k);
                    Assert.AreEqual(EmpireMaterialsLadder.CostBetween(lvl, lvl + 1), q.MaterialsCost, k + " Lv" + lvl); Assert.AreEqual(0, q.GoldCost, k.ToString());
                    Assert.AreEqual(EmpireConstructionTimer.DurationSecondsForTargetLevel(lvl + 1), q.DurationSeconds, k + " timer");
                }
            int total = 0; for (int l = 1; l < 30; l++) total += EmpireMaterialsLadder.CostBetween(l, l + 1);
            Assert.AreEqual(total, EmpireMaterialsLadder.CostBetween(1, 30), "the ladder's per-level costs add up to the whole climb");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CastleUpgrade_NeverDemandsALevelOfTheSeven_WhateverTheFlag(bool flag)
        {
#if !MOD_DEMO_DATA
            ReleaseFlags.SetBuildingLaddersV2ForTests(flag);
            int checkedRows = 0;
            for (int target = 2; target <= 30; target++)
            {
                if (!EmpireInterlockRules.TryCastleNeed(target, out EmpireBuildingId need, out int level)) continue;
                bool seven = false; foreach (EmpireBuildingKind k in Seven) if (EmpireBuildingIdMap.IdOf(k) == need) seven = true;
                if (!seven) continue;
                checkedRows++;
                var p = new PlayerProfile { castleLevel = target - 1, constructionMaterials = 100000000, gold = 100000000, barracksLevel = 30, gateLevel = 30 };      // the named building is left at level 1, far below the row's level
                EmpireUpgradeQuote q = EmpireUpgradeQuote.For(p, EmpireBuildingKind.Castle);
                Assert.IsNull(q.Requirement, "Castle to " + target + " must not require " + need + " Lv " + level + " (flag " + flag + "): " + q.Requirement);
                Assert.AreNotEqual(EmpireUpgradeBlock.RequirementNotMet, q.Block, "Castle to " + target);
            }
            Assert.Greater(checkedRows, 0, "the rotation names at least one of the seven");
#else
            Assert.Pass("a demo build enforces them as before");
#endif
        }

        [Test]
        public void CastleRotation_StillIncludesCastleBarracksAndGate()
        {
            Assert.IsFalse(EmpireUpgradeAvailability.SkippedByCastleRotation(EmpireBuildingId.Castle)); Assert.IsFalse(EmpireUpgradeAvailability.SkippedByCastleRotation(EmpireBuildingId.Barracks)); Assert.IsFalse(EmpireUpgradeAvailability.SkippedByCastleRotation(EmpireBuildingId.Gate));
        }

        [Test]
        public void ReleaseFlag_ShipsOn_WithTheApprovedBetaConfiguration()
        {
            ReleaseFlags.SetBuildingLaddersV2ForTests(null);
            UnityEngine.TextAsset releaseFlagsAsset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/release_flags");
            Assert.IsNotNull(releaseFlagsAsset);
            ReleaseFlags.Snapshot shippedFlags = ReleaseFlags.Parse(releaseFlagsAsset.text);
            Assert.IsTrue(shippedFlags.building_ladders_v2);
        }
    }
}
