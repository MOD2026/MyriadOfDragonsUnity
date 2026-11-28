using System;
using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2601: the Gem-priced Supplies rows. Relationships only: a cap blocks the second purchase in a window, a new window resets it, too few Gems blocks, and the speed-up shortens the running timer.</summary>
    public sealed class ShopSupplyOffersTests
    {
        private string _file;
        private static readonly long Monday = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc).Ticks;

        [SetUp] public void SetUp() { _file = Path.Combine(Path.GetTempPath(), "shop_caps_" + Guid.NewGuid().ToString("N") + ".json"); ShopSupplyOffers.PathOverrideForTests = _file; }
        [TearDown] public void TearDown() { ShopSupplyOffers.PathOverrideForTests = null; try { if (File.Exists(_file)) File.Delete(_file); } catch (Exception) { } }

        private static PlayerProfile Rich() { var p = new PlayerProfile(); p.gems = 1000; p.constructionMaterials = 0; return p; }

        [Test] public void DailyCap_BlocksSecondPurchaseInSameDay_AndResetsNextDay()
        {
            PlayerProfile p = Rich(); SupplyOffer pouch = ShopSupplyOffers.Find("materials_pouch");
            Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, pouch, Monday));
            int gemsAfterFirst = p.gems, matsAfterFirst = p.constructionMaterials;
            Assert.Greater(matsAfterFirst, 0); Assert.Less(gemsAfterFirst, 1000);
            Assert.AreEqual(SupplyBuyStatus.CapReached, ShopSupplyOffers.TryBuy(p, pouch, Monday + TimeSpan.TicksPerHour));
            Assert.AreEqual(gemsAfterFirst, p.gems); Assert.AreEqual(matsAfterFirst, p.constructionMaterials);      // a blocked purchase changes nothing
            Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, pouch, Monday + TimeSpan.TicksPerDay));      // next UTC day
            Assert.Greater(p.constructionMaterials, matsAfterFirst);
        }

        [Test] public void WeeklyCrate_AllowsCapThenBlocks_UntilNextWeek()
        {
            PlayerProfile p = Rich(); SupplyOffer crate = ShopSupplyOffers.Find("materials_crate");
            for (int i = 0; i < crate.Cap; i++) Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, crate, Monday + i * TimeSpan.TicksPerDay));
            Assert.AreEqual(SupplyBuyStatus.CapReached, ShopSupplyOffers.TryBuy(p, crate, Monday + 3 * TimeSpan.TicksPerDay));
            Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, crate, Monday + 7 * TimeSpan.TicksPerDay));
        }

        [Test] public void InsufficientGems_Blocks_AndChangesNothing()
        {
            PlayerProfile p = Rich(); SupplyOffer crate = ShopSupplyOffers.Find("materials_crate"); p.gems = crate.GemCost - 1;
            Assert.AreEqual(SupplyBuyStatus.NotEnoughGems, ShopSupplyOffers.TryBuy(p, crate, Monday));
            Assert.AreEqual(crate.GemCost - 1, p.gems); Assert.AreEqual(0, p.constructionMaterials); Assert.AreEqual(crate.Cap, ShopSupplyOffers.Remaining(crate, Monday));
        }

        [Test] public void SpeedUp_NeedsRunningConstruction_AndShortensTheTimer()
        {
            PlayerProfile p = Rich(); SupplyOffer up = ShopSupplyOffers.Find("builder_speedup");
            Assert.AreEqual(SupplyBuyStatus.NoConstruction, ShopSupplyOffers.TryBuy(p, up, Monday)); Assert.AreEqual(1000, p.gems);
            long nowMs = new DateTime(Monday, DateTimeKind.Utc).Subtract(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / TimeSpan.TicksPerMillisecond;
            long end = nowMs + 20L * 3600 * 1000;
            p.empireConstruction = new EmpireConstructionState { status = EmpireConstructionStatus.Building, startedUtcMs = nowMs, endsAtUtcMs = end };
            Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, up, Monday));
            Assert.Less(p.empireConstruction.endsAtUtcMs, end); Assert.Greater(p.empireConstruction.endsAtUtcMs, nowMs);
            Assert.AreEqual(SupplyBuyStatus.CapReached, ShopSupplyOffers.TryBuy(p, up, Monday));
        }

        [Test] public void SpeedUp_NeverEndsBeforeNow()
        {
            PlayerProfile p = Rich(); SupplyOffer up = ShopSupplyOffers.Find("builder_speedup");
            long nowMs = new DateTime(Monday, DateTimeKind.Utc).Subtract(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / TimeSpan.TicksPerMillisecond;
            p.empireConstruction = new EmpireConstructionState { status = EmpireConstructionStatus.Building, startedUtcMs = nowMs, endsAtUtcMs = nowMs + 1000 };
            Assert.AreEqual(SupplyBuyStatus.Bought, ShopSupplyOffers.TryBuy(p, up, Monday));
            Assert.GreaterOrEqual(p.empireConstruction.endsAtUtcMs, nowMs);
        }
    }
}

namespace MyriadOfDragons.Tests
{
    /// <summary>P2608: FD-01 "Formation Doctrine" can be STARTED through the research service (Gold spent, timer set) and, once collected, opens spell slot 2. No UI.</summary>
    public sealed class FormationDoctrineResearchTests
    {
        [SetUp] public void Flags() { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(new MyriadOfDragons.Metagame.ReleaseFlags.Snapshot { research_sandbox = true }); }
        [TearDown] public void Reset() { MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null); }

        [Test] public void FD01_StartsDeductsGoldSetsTimer_AndCompletingItOpensSlotTwo()
        {
            ResearchSandboxNode fd = System.Array.Find(AcademyResearchSandbox.DefaultNodes, n => n.id == "FD-01");
            Assert.IsNotNull(fd); Assert.Greater(fd.goldCost, 0); Assert.Greater(fd.durationSeconds, 0);
            PlayerProfile p = new PlayerProfile { gold = fd.goldCost + 100, academyLevel = 30 };
            int slotsBefore = MyriadOfDragons.Battle.SpellLoadoutAutoEquip.SlotCountFor(p);
            Assert.AreEqual(ResearchStartStatus.Started, AcademyResearchSandbox.CanStart(p, fd));
            long start = 1_800_000_000_000L;
            ResearchStartResult r = AcademyResearchSandbox.Start(p, fd, start);
            Assert.IsTrue(r.Succeeded);
            Assert.AreEqual(100, p.gold);      // gold deducted by the node cost
            ResearchSlotState slot = p.research.activeSlots.Find(s => s.itemId == "FD-01");
            Assert.IsNotNull(slot); Assert.AreEqual(start, slot.startedUtcMs); Assert.Greater(slot.durationSeconds, 0);
            Assert.AreEqual(slotsBefore, MyriadOfDragons.Battle.SpellLoadoutAutoEquip.SlotCountFor(p));      // not open until collected
            Assert.IsFalse(AcademyResearchSandbox.IsComplete(p.research, fd, start + 1000));
            Assert.IsTrue(AcademyResearchSandbox.IsComplete(p.research, fd, start + slot.durationSeconds * 1000L));
            Assert.IsTrue(AcademyResearchSandbox.Collect(p.research, fd));
            Assert.IsTrue(MyriadOfDragons.Battle.SpellLoadoutAutoEquip.HasFormationDoctrine(p));
            Assert.AreEqual(1, AcademyResearchSandbox.SpellSlotBonus(p.research));
            Assert.AreEqual(slotsBefore + 1, MyriadOfDragons.Battle.SpellLoadoutAutoEquip.SlotCountFor(p));      // slot 2 opens
        }
    }
}
