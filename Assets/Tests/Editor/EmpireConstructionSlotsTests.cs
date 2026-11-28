using System.Collections.Generic;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-119: written, NOT run. Two free simultaneous construction slots: two projects at once, a third blocked, one project per building, a finished project frees its slot, independent timers, costs unchanged.</summary>
    public class EmpireConstructionSlotsTests
    {
        private const long T0 = 1_700_000_000_000L;

        private static List<EmpireConstructionState> Slots() => new List<EmpireConstructionState> { new EmpireConstructionState(), new EmpireConstructionState() };

        private static EmpireConstructionStartRequest Req(EmpireBuildingId id, int level, string project, long now = T0) => new EmpireConstructionStartRequest
        {
            BuildingId = id, CurrentBuildingLevel = level, CastleLevel = 5, AvailableGold = 10_000_000, AvailableMaterials = 10_000_000, ProjectId = project, NowUtcMs = now,
        };

        private static EmpireConstructionStartRequest Castle(string p, long now = T0) => Req(EmpireBuildingId.Castle, 1, p, now);
        private static EmpireConstructionStartRequest Barracks(string p, long now = T0) => Req(EmpireBuildingId.Barracks, 1, p, now);
        private static EmpireConstructionStartRequest Gate(string p, long now = T0) => Req(EmpireBuildingId.Gate, 1, p, now);

        [Test]
        public void TwoProjectsCanRunAtTheSameTime()
        {
            List<EmpireConstructionState> slots = Slots();
            Assert.IsTrue(EmpireConstructionSlots.TryStart(slots, Castle("a"), out int first).Ok);
            Assert.IsTrue(EmpireConstructionSlots.TryStart(slots, Barracks("b"), out int second).Ok);
            Assert.AreNotEqual(first, second, "the two projects use different slots");
            Assert.AreEqual(2, EmpireConstructionSlots.ActiveCount(slots));
            Assert.AreEqual(EmpireConstructionStatus.Building, slots[first].status); Assert.AreEqual(EmpireConstructionStatus.Building, slots[second].status);
        }

        [Test]
        public void AThirdProject_IsBlocked_WithAClearReason_AndNothingIsCharged()
        {
            List<EmpireConstructionState> slots = Slots();
            EmpireConstructionSlots.TryStart(slots, Castle("a"), out _); EmpireConstructionSlots.TryStart(slots, Barracks("b"), out _);
            EmpireConstructionStartResult third = EmpireConstructionSlots.TryStart(slots, Gate("c"), out int idx);
            Assert.IsFalse(third.Ok); Assert.AreEqual(EmpireConstructionSlots.AllSlotsBusy, third.Error); Assert.AreEqual(-1, idx);
            Assert.AreEqual(0, third.GoldCharged); Assert.AreEqual(0, third.MaterialsCharged);
            Assert.AreEqual(2, EmpireConstructionSlots.ActiveCount(slots));
        }

        [Test]
        public void TheSameBuildingTwice_IsBlocked_EvenWithAFreeSlot()
        {
            List<EmpireConstructionState> slots = Slots();
            Assert.IsTrue(EmpireConstructionSlots.TryStart(slots, Castle("a"), out _).Ok);
            EmpireConstructionStartResult again = EmpireConstructionSlots.TryStart(slots, Castle("a2"), out _);
            Assert.IsFalse(again.Ok); Assert.AreEqual(EmpireConstructionSlots.SameBuildingBlocked, again.Error);
            Assert.AreEqual(1, EmpireConstructionSlots.ActiveCount(slots), "the free slot stays free");
        }

        [Test]
        public void CollectingAFinishedProject_FreesItsSlot_SoANewOneCanStart()
        {
            List<EmpireConstructionState> slots = Slots();
            EmpireConstructionSlots.TryStart(slots, Castle("a"), out int castleSlot); EmpireConstructionSlots.TryStart(slots, Barracks("b"), out _);
            long done = slots[castleSlot].endsAtUtcMs;
            EmpireConstructionSlots.AdvanceAll(slots, done);
            int level = 1;
            Assert.IsTrue(EmpireConstructionSlots.TryClaim(slots, "a", id => level, (id, l) => level = l, out int claimed));
            Assert.AreEqual(castleSlot, claimed); Assert.AreEqual(2, level);
            Assert.IsFalse(EmpireConstructionSlots.IsActive(slots[castleSlot]));
            Assert.IsTrue(EmpireConstructionSlots.TryStart(slots, Gate("c", done), out int reused).Ok, "the freed slot takes the next project");
            Assert.AreEqual(castleSlot, reused);
        }

        [Test]
        public void EachSlotHasItsOwnTimer()
        {
            List<EmpireConstructionState> slots = Slots();
            EmpireConstructionSlots.TryStart(slots, Castle("a", T0), out int a);
            EmpireConstructionSlots.TryStart(slots, Barracks("b", T0 + 3_600_000L), out int b);
            Assert.AreNotEqual(slots[a].endsAtUtcMs, slots[b].endsAtUtcMs, "the timers are independent");
            long firstEnd = System.Math.Min(slots[a].endsAtUtcMs, slots[b].endsAtUtcMs);
            List<EmpireConstructionState> finished = EmpireConstructionSlots.AdvanceAll(slots, firstEnd);
            Assert.AreEqual(1, finished.Count, "only the project whose own timer elapsed finishes");
            int other = slots[a].endsAtUtcMs == firstEnd ? b : a;
            Assert.AreEqual(EmpireConstructionStatus.Building, slots[other].status, "the other keeps running");
        }

        [Test]
        public void Costs_AndTimers_AreExactlyTheSingleSlotRules()
        {
            List<EmpireConstructionState> slots = Slots();
            EmpireConstructionStartResult viaSlots = EmpireConstructionSlots.TryStart(slots, Castle("a"), out _);
            EmpireConstructionStartResult direct = EmpireConstructionRules.TryStart(new EmpireConstructionState(), Castle("a"));
            Assert.AreEqual(direct.GoldCharged, viaSlots.GoldCharged); Assert.AreEqual(direct.MaterialsCharged, viaSlots.MaterialsCharged);
            Assert.AreEqual(direct.State.endsAtUtcMs - direct.State.startedUtcMs, viaSlots.State.endsAtUtcMs - viaSlots.State.startedUtcMs);
            Assert.AreEqual(direct.State.targetLevel, viaSlots.State.targetLevel);
        }

        [Test]
        public void TheBlockReasons_ArePlainText_OneForEachCase()
        {
            List<EmpireConstructionState> slots = Slots();
            Assert.IsNull(EmpireConstructionSlots.BlockReason(slots, EmpireBuildingId.Castle));
            EmpireConstructionSlots.TryStart(slots, Castle("a"), out _);
            Assert.AreEqual(EmpireConstructionSlots.SameBuildingBlocked, EmpireConstructionSlots.BlockReason(slots, EmpireBuildingId.Castle));
            Assert.IsNull(EmpireConstructionSlots.BlockReason(slots, EmpireBuildingId.Gate));
            EmpireConstructionSlots.TryStart(slots, Barracks("b"), out _);
            Assert.AreEqual(EmpireConstructionSlots.AllSlotsBusy, EmpireConstructionSlots.BlockReason(slots, EmpireBuildingId.Gate));
        }

        [Test]
        public void WithoutTheSecondPersistedSlot_TheProfileHasOneSlot_AndWithTheSeam_Two()
        {
            var saveGet = EmpireConstructionSlots.SecondSlotGet; var saveSet = EmpireConstructionSlots.SecondSlotSet;
            try
            {
                EmpireConstructionSlots.SecondSlotGet = null; EmpireConstructionSlots.SecondSlotSet = null;
                Assert.AreEqual(1, EmpireConstructionSlots.OfProfile(new PlayerProfile()).Count, "frozen PlayerProfile holds one slot until the field is approved");
                var second = new EmpireConstructionState();
                EmpireConstructionSlots.SecondSlotGet = p => second; EmpireConstructionSlots.SecondSlotSet = (p, s) => second = s;
                var profile = new PlayerProfile();
                List<EmpireConstructionState> slots = EmpireConstructionSlots.OfProfile(profile);
                Assert.AreEqual(2, slots.Count);
                EmpireConstructionSlots.TryStart(slots, Castle("a"), out _); EmpireConstructionSlots.TryStart(slots, Barracks("b"), out _);
                EmpireConstructionSlots.Store(profile, slots);
                Assert.AreEqual(2, ActiveInProfile(profile), "both projects survive a write-back to the profile");
            }
            finally { EmpireConstructionSlots.SecondSlotGet = saveGet; EmpireConstructionSlots.SecondSlotSet = saveSet; }
        }

        private static int ActiveInProfile(PlayerProfile p) => EmpireConstructionSlots.ActiveCount(EmpireConstructionSlots.OfProfile(p));
    }
}
