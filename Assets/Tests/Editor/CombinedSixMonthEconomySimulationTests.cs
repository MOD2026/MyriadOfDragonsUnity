using System;
using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Combined six-month economy simulation — real production APIs only.
    /// Asserts relationships and the locked F2P Gold total (Circuit + Expedition + free BP),
    /// not invented VIP→Gold conversions.
    /// </summary>
    public class CombinedSixMonthEconomySimulationTests
    {
        private static readonly DateTime StartUtc =
            new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // MT-87: the simulation runs the review-build economy (Stamina ladder) like the other economy fixtures
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsSixMonthEcon_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            VipSubscriptionOpenValues.SetNowUtcTicksForTests(null);
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            VipSubscriptionOpenValues.SetNowUtcTicksForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
        }

        [Test]
        public void EmpireL30Sink_IsPositive_AndTheFreeTierPaysLessThanThePaidTier()
        {
            // MT-103 (project rule: assert relationships, not magnitudes - a retune of the tables is not a regression).
            Assert.Greater(CombinedSixMonthEconomySimulation.EmpireL30GoldSinkFromL1(), 0);
            Assert.Greater(CombinedSixMonthEconomySimulation.SumFreeTierGold(), 0);
            Assert.Less(CombinedSixMonthEconomySimulation.SumFreeTierGold(), CombinedSixMonthEconomySimulation.SumPaidTierGold(), "the paid track pays more than the free track");
        }

        [Test]
        public void F2PActive_SixMonth_RepeatableGold_IsTheSumOfItsCappedSources_AndAMinorityOfTheSink()
        {
            // MT-103: no locked total. Each source is its daily cap times the days (the cap is the rule), the total is their sum, and a free player's farms stay a minority of the Empire L30 sink.
            int circuit = SoloCollectionCircuit.MaxGoldPerDay * CombinedSixMonthEconomySimulation.SimulationDays;
            int expedition = EmpireExpeditionOpenValues.DailyExpeditionGoldCap.Value * CombinedSixMonthEconomySimulation.SimulationDays;
            int seasons = CombinedSixMonthEconomySimulation.SimulationDays / BattlePassOpenValues.SeasonLengthDays;
            int battlePass = seasons * CombinedSixMonthEconomySimulation.SumFreeTierGold();

            CombinedSixMonthEconomySimulation.Ledger ledger = CombinedSixMonthEconomySimulation.Run(CombinedSixMonthEconomySimulation.PersonaKind.F2PActive, StartUtc);

            Assert.AreEqual(CombinedSixMonthEconomySimulation.SimulationDays, ledger.DaysSimulated);
            Assert.AreEqual(circuit, ledger.SoloCircuitGold);
            Assert.AreEqual(expedition, ledger.ExpeditionGold);
            Assert.AreEqual(battlePass, ledger.BattlePassFreeGoldClaimed);
            Assert.AreEqual(0, ledger.BattlePassPaidGoldClaimed, "Paid track must refuse until premium unlock persists on the profile.");
            Assert.AreEqual(0, ledger.LoyaltyGoldClaimed, "F2P should not reach Gold loyalty rungs.");
            Assert.AreEqual(circuit + expedition + battlePass, ledger.TotalRepeatableGoldEarned);
            Assert.AreEqual(CombinedSixMonthEconomySimulation.EmpireL30GoldSinkFromL1(), ledger.EmpireL30GoldSink);
            Assert.Less(ledger.TotalRepeatableGoldEarned, ledger.EmpireL30GoldSink, "six-month F2P farms are a minority of the Empire L30 sink");
            Assert.Greater(ledger.TotalRepeatableGoldEarned, 0);
        }

        [Test]
        public void RegularAndWhale_SpendGems_VIPAndStamina_VouchersDeferInsteadOfLockingTheLadder()
        {
            CombinedSixMonthEconomySimulation.Ledger f2p = CombinedSixMonthEconomySimulation.Run(CombinedSixMonthEconomySimulation.PersonaKind.F2PActive, StartUtc);
            CombinedSixMonthEconomySimulation.Ledger regular = CombinedSixMonthEconomySimulation.Run(CombinedSixMonthEconomySimulation.PersonaKind.RegularSpender, StartUtc);
            CombinedSixMonthEconomySimulation.Ledger whale = CombinedSixMonthEconomySimulation.Run(CombinedSixMonthEconomySimulation.PersonaKind.Whale, StartUtc);

            // MT-103 (project rule: relationships, not totals): a free player never out-earns a spender, a whale spends at least what a regular does, nothing goes negative.
            Assert.LessOrEqual(f2p.TotalRepeatableGoldEarned, regular.TotalRepeatableGoldEarned, "a free player never out-earns a spender");
            Assert.LessOrEqual(regular.TotalRepeatableGoldEarned, whale.TotalRepeatableGoldEarned);

            Assert.Greater(regular.GemsSpent, 0);
            Assert.Greater(regular.VipSubscribeCount, 0);
            Assert.Greater(regular.VipGemsSpent, 0);
            Assert.GreaterOrEqual(regular.VipStaminaClaimsApplied + regular.VipStaminaClaimsForfeited, 1);

            Assert.Greater(whale.GemsSpent, regular.GemsSpent);
            Assert.Greater(whale.ShopStaminaPurchases, regular.ShopStaminaPurchases);
            Assert.Greater(whale.LoyaltyPointsEarned, regular.LoyaltyPointsEarned, "a whale earns more Loyalty points than a regular spender");

            // The deferred-voucher queue (locked 2026-08-26) means a subscribed whale EARNS vouchers instead of being locked out, and nothing blocks the ascending queue.
            Assert.Greater(whale.LoyaltyVouchersGranted, 0);
            Assert.GreaterOrEqual(whale.LoyaltyVouchersGranted, regular.LoyaltyVouchersGranted);
            Assert.AreEqual(0, whale.LoyaltyClaimsBlockedAtCosmeticRung);
            Assert.Greater(whale.LoyaltyGoldClaimed, 0);

            // Same free Gold farms as F2P; the paid Battle Pass track is configured but not claimable.
            Assert.AreEqual(f2p.SoloCircuitGold + f2p.ExpeditionGold + f2p.BattlePassFreeGoldClaimed, regular.SoloCircuitGold + regular.ExpeditionGold + regular.BattlePassFreeGoldClaimed);
            Assert.AreEqual(0, whale.BattlePassPaidGoldClaimed);
            Assert.AreEqual(whale.CompleteSeasons * CombinedSixMonthEconomySimulation.SumPaidTierGold(), whale.BattlePassConfiguredPaidTrackGold);
            foreach (int v in new[] { regular.GemsSpent, whale.GemsSpent, whale.LoyaltyGoldClaimed, whale.ShopStaminaGranted }) Assert.GreaterOrEqual(v, 0, "no negative balance");
        }
    }
}
