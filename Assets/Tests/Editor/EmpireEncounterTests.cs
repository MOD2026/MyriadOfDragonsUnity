using System;
using MyriadOfDragons.Empire;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    public sealed class EmpireEncounterTests
    {
        [Test] public void FirstClaimIsSmall_SecondIsSeededSmallOrMedium()
        { Assert.AreEqual(EmpireEncounterTier.Small, EmpireEncounterRules.SelectTier(0, 3)); Assert.AreEqual(EmpireEncounterTier.Small, EmpireEncounterRules.SelectTier(1, 1)); Assert.AreEqual(EmpireEncounterTier.Medium, EmpireEncounterRules.SelectTier(1, 4)); }
        [Test] public void GoldCapClipsWithoutNegativeGrant()
        { var c = new EmpireEncounterConfig { dailyGoldCap = 300 }; Assert.AreEqual(0, EmpireEncounterRules.GoldWithinCap(200, 300, c)); Assert.AreEqual(100, EmpireEncounterRules.GoldWithinCap(200, 200, c)); }
        [Test] public void ExpiryIsInclusive()
        { var r = new EmpireEncounterRecord { spawnedUtcTicks = DateTime.UtcNow.Ticks, expiresUtcTicks = DateTime.UtcNow.Ticks }; Assert.IsTrue(EmpireEncounterRules.IsExpired(new DateTime(r.expiresUtcTicks, DateTimeKind.Utc), r)); }
        [Test] public void RewardGrantIsIdempotent()
        { var p = new MyriadOfDragons.Save.PlayerProfile { gold = 5000 }; var s = Available("Wayfarer"); var c = new EmpireEncounterConfig(); var a = EmpireEncounterReward.Grant(p, s, DateTime.UtcNow, c); var b = EmpireEncounterReward.Grant(p, s, DateTime.UtcNow, c); Assert.IsTrue(a.Applied); Assert.IsFalse(b.Applied); Assert.AreEqual(100, p.gold - 5000); }
        [Test] public void RichPlayerUsesEncounterGoldCounterNotTotalBalance()
        { var p = new MyriadOfDragons.Save.PlayerProfile { gold = 5000 }; var s = Available("Wayfarer"); var a = EmpireEncounterReward.Grant(p, s, DateTime.UtcNow, new EmpireEncounterConfig { dailyGoldCap = 300 }); Assert.IsTrue(a.Applied); Assert.AreEqual(100, a.Gold); }
        [Test] public void EncounterGoldCapIsStateLocalAcrossClaims()
        { var p = new MyriadOfDragons.Save.PlayerProfile(); var c = new EmpireEncounterConfig { dailyGoldCap = 300, wayfarerSmallGold = 200 }; var s = Available("Wayfarer"); var a = EmpireEncounterReward.Grant(p, s, DateTime.UtcNow, c); s.active = new EmpireEncounterRecord { encounterId = "two", npcType = "Wayfarer", tier = "Small", claimState = "Available", expiresUtcTicks = DateTime.UtcNow.AddHours(1).Ticks }; var b = EmpireEncounterReward.Grant(p, s, DateTime.UtcNow, c); Assert.AreEqual(200, a.Gold); Assert.AreEqual(100, b.Gold); Assert.AreEqual(300, s.goldGrantedToday); }
        private static EmpireEncounterState Available(string npc) => new EmpireEncounterState { utcDayKey = DateTime.UtcNow.ToString("yyyy-MM-dd"), active = new EmpireEncounterRecord { encounterId = "one", npcType = npc, tier = "Small", claimState = "Available", expiresUtcTicks = DateTime.UtcNow.AddHours(1).Ticks } };
    }
}
