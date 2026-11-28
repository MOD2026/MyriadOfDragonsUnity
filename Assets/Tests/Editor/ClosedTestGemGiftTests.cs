using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-201 (owner 2026-11-03): in the closed beta the Gems-for-Stamina potion works offline on the device clock, and every tester gets a one-time gift of Gems. Relationships only, never the amount.</summary>
    public class ClosedTestGemGiftTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsGift_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(false);
            ReleaseFlags.SetSnapshotForTests(Flags(false));
        }

        [TearDown]
        public void TearDown()
        {
            ReviewBuild.SetOverrideForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        }

        private static ReleaseFlags.Snapshot Flags(bool network)
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text);
            s.social_network = network;
            return s;
        }

        [Test]
        public void TheClosedTestBuild_UsesTheDeviceClock_SoTheNextPotionIsAvailableOffline()
        {
            var profile = new PlayerProfile { gems = 1000 };
            Assert.IsTrue(ShopStaminaCatalog.DeviceClockAllowed);
            long now = ShopStaminaCatalog.NowUtcTicks();
            Assert.Greater(now, 0L, "a device clock, not the 0 of no trusted clock");
            Assert.IsTrue(ShopStaminaCatalog.TryGetNextGemCost(profile, now, out int cost, out string error), error);
            Assert.AreEqual(ShopStaminaCatalog.GemCosts[0], cost);
        }

        [Test]
        public void TheDailyCap_StillBlocksTheNextPotion_OnTheDeviceClock()
        {
            var profile = new PlayerProfile { gems = 10000 };
            long now = ShopStaminaCatalog.NowUtcTicks();
            for (int i = 0; i < ShopStaminaCatalog.MaxPurchasesPerRollingDay; i++)
            {
                Assert.IsTrue(ShopStaminaCatalog.TryGetNextGemCost(profile, now, out int cost, out _));
                Assert.AreEqual(ShopStaminaCatalog.GemCosts[i], cost, "the ladder still escalates in order");
                ShopStaminaCatalog.RecordSuccessfulPurchase(profile, now);
            }
            Assert.IsFalse(ShopStaminaCatalog.TryGetNextGemCost(profile, now, out _, out _), "the daily cap still blocks");
            Assert.IsTrue(ShopStaminaCatalog.TryGetNextGemCost(profile, now + System.TimeSpan.FromHours(25).Ticks, out _, out _), "and the window reopens a day later");
        }

        [Test]
        public void AnOnlineBuild_KeepsTheTrustedClockRule_AndTheReviewBuildKeepsItsDeviceClock()
        {
            ReleaseFlags.SetSnapshotForTests(Flags(true));
            Assert.IsFalse(ShopStaminaCatalog.DeviceClockAllowed);
            Assert.AreEqual(0L, ShopStaminaCatalog.NowUtcTicks());
            Assert.IsFalse(ShopStaminaCatalog.TryGetNextGemCost(new PlayerProfile { gems = 1000 }, 0L, out _, out _));

            ReviewBuild.SetOverrideForTests(true);
            Assert.IsTrue(ShopStaminaCatalog.DeviceClockAllowed);
            Assert.Greater(ShopStaminaCatalog.NowUtcTicks(), 0L);
        }

        [Test]
        public void TheShippedGiftConfig_IsPositive_AndTheGiftIsGrantedExactlyOnce_AndSurvivesAReload()
        {
            int amount = ClosedTestGemGift.Amount();
            Assert.Greater(amount, 0, "Config/closed_test_gift has a positive gems value");
            Assert.GreaterOrEqual(amount, ShopStaminaCatalog.GemCosts[0], "enough for at least one potion");

            var profile = new PlayerProfile { gems = 7 };
            Assert.AreEqual(amount, ClosedTestGemGift.TryGrant(profile));
            Assert.AreEqual(7 + amount, profile.gems);
            Assert.IsTrue(ClosedTestGemGift.AlreadyGranted(profile));

            Assert.AreEqual(0, ClosedTestGemGift.TryGrant(profile), "not twice in one session");
            PlayerProfile reloaded = SaveSystem.Load();
            Assert.IsTrue(ClosedTestGemGift.AlreadyGranted(reloaded), "the marker is saved");
            Assert.AreEqual(7 + amount, reloaded.gems);
            Assert.AreEqual(0, ClosedTestGemGift.TryGrant(reloaded), "not again on the next launch");
            Assert.AreEqual(7 + amount, reloaded.gems);
        }

        [Test]
        public void TheGift_DoesNotApplyToAnOnlineBuildOrTheReviewBuild_OrABadAmount()
        {
            ReleaseFlags.SetSnapshotForTests(Flags(true));
            Assert.AreEqual(0, ClosedTestGemGift.TryGrant(new PlayerProfile(), 100));
            ReleaseFlags.SetSnapshotForTests(Flags(false));
            ReviewBuild.SetOverrideForTests(true);
            Assert.AreEqual(0, ClosedTestGemGift.TryGrant(new PlayerProfile(), 100));
            ReviewBuild.SetOverrideForTests(false);
            Assert.AreEqual(0, ClosedTestGemGift.TryGrant(new PlayerProfile(), 0));
            Assert.AreEqual(0, ClosedTestGemGift.AmountFrom("not json"));
            Assert.AreEqual(0, ClosedTestGemGift.AmountFrom("{\"gems\": -5}"));
        }
    }
}
