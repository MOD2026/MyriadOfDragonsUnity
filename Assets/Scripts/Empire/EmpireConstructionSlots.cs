using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-119 (owner decision): TWO free, simultaneous construction slots (neither paid). The rules, as plain logic over a list of <see cref="EmpireConstructionState"/> slots:
    /// at most <see cref="MaxSlots"/> projects are active (Building or ReadyToCollect) at once; a building has at most ONE active project (it is built one level at a time); a finished project is
    /// collected from its own slot and frees it; every slot has its own timer. Costs, timers and the Materials ladder are untouched: starting a project is still <see cref="EmpireConstructionRules.TryStart"/> on the free slot.
    ///
    /// PERSISTENCE: <c>PlayerProfile</c> (frozen) stores ONE slot, <c>empireConstruction</c>. Until the owner approves the proposed additive field (<c>empireConstructionSecond</c>, an
    /// <see cref="EmpireConstructionState"/> defaulting to Idle, JsonUtility-default-safe), <see cref="OfProfile"/> returns ONE slot and the game behaves exactly as before. When the field lands, setting
    /// <see cref="SecondSlotGet"/> / <see cref="SecondSlotSet"/> (one line each) turns the second slot on everywhere.
    /// </summary>
    public static class EmpireConstructionSlots
    {
        public const int MaxSlots = 2;
        public const string SameBuildingBlocked = "This building is already under construction.";
        public const string AllSlotsBusy = "Both construction slots are in use.";

        /// <summary>The seam for the second persisted slot (null = the profile has none yet).</summary>
        public static System.Func<PlayerProfile, EmpireConstructionState> SecondSlotGet = p => p.empireConstructionSecond;
        public static System.Action<PlayerProfile, EmpireConstructionState> SecondSlotSet = (p, s) => p.empireConstructionSecond = s;

        public static bool IsActive(EmpireConstructionState s) =>
            s != null && (s.status == EmpireConstructionStatus.Building || s.status == EmpireConstructionStatus.ReadyToCollect);

        public static int ActiveCount(IList<EmpireConstructionState> slots) { int n = 0; foreach (EmpireConstructionState s in slots) if (IsActive(s)) n++; return n; }

        public static int FreeSlotIndex(IList<EmpireConstructionState> slots)
        {
            for (int i = 0; i < slots.Count && i < MaxSlots; i++) if (!IsActive(slots[i])) return i;
            return -1;
        }

        /// <summary>The active project of a building, or null.</summary>
        public static EmpireConstructionState ForBuilding(IList<EmpireConstructionState> slots, EmpireBuildingId id)
        {
            if (id == EmpireBuildingId.None) return null;
            foreach (EmpireConstructionState s in slots) if (IsActive(s) && s.buildingId == id) return s;
            return null;
        }

        /// <summary>Why a project for <paramref name="id"/> cannot start right now because of the slots (null = it can): the same building twice, or no free slot.</summary>
        public static string BlockReason(IList<EmpireConstructionState> slots, EmpireBuildingId id)
        {
            if (ForBuilding(slots, id) != null) return SameBuildingBlocked;
            return FreeSlotIndex(slots) < 0 ? AllSlotsBusy : null;
        }

        public static EmpireConstructionStartResult TryStart(IList<EmpireConstructionState> slots, EmpireConstructionStartRequest request, out int slotIndex)
        {
            slotIndex = -1;
            string block = BlockReason(slots, request.BuildingId);
            if (block != null) return new EmpireConstructionStartResult { Ok = false, Error = block };
            int free = FreeSlotIndex(slots);
            EmpireConstructionStartResult result = EmpireConstructionRules.TryStart(slots[free], request);     // costs, prerequisites and the timer: unchanged
            if (result.Ok) { slotIndex = free; slots[free] = result.State; }
            return result;
        }

        /// <summary>Building to ReadyToCollect for every slot whose own timer has elapsed; returns the projects that just finished.</summary>
        public static List<EmpireConstructionState> AdvanceAll(IList<EmpireConstructionState> slots, long nowUtcMs)
        {
            var finished = new List<EmpireConstructionState>();
            foreach (EmpireConstructionState s in slots) if (EmpireConstructionRules.TryAdvanceToReady(s, nowUtcMs)) finished.Add(s);
            return finished;
        }

        /// <summary>Collects the ready project with this id from its own slot (the building level rises through <paramref name="applyLevel"/>); the slot is freed.</summary>
        public static bool TryClaim(IList<EmpireConstructionState> slots, string projectId, System.Func<EmpireBuildingId, int> levelOf, System.Action<EmpireBuildingId, int> applyLevel, out int slotIndex)
        {
            slotIndex = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                EmpireConstructionState s = slots[i];
                if (s == null || s.projectId != projectId || s.status != EmpireConstructionStatus.ReadyToCollect) continue;
                EmpireBuildingId id = s.buildingId;
                if (!EmpireConstructionRules.TryClaimComplete(s, projectId, levelOf(id), out int newLevel, out EmpireConstructionState next)) return false;
                applyLevel(id, newLevel); slots[i] = next; slotIndex = i; return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the profile adapter
        public static List<EmpireConstructionState> OfProfile(PlayerProfile p)
        {
            var list = new List<EmpireConstructionState>(MaxSlots);
            if (p == null) return list;
            p.empireConstruction = p.empireConstruction ?? new EmpireConstructionState();
            list.Add(p.empireConstruction);
            if (SecondSlotGet != null) list.Add(SecondSlotGet(p) ?? new EmpireConstructionState());
            return list;
        }

        /// <summary>Writes a slot list back to the profile (slot 0 to the existing field, slot 1 through the seam).</summary>
        public static void Store(PlayerProfile p, IList<EmpireConstructionState> slots)
        {
            if (p == null || slots == null || slots.Count == 0) return;
            p.empireConstruction = slots[0];
            if (slots.Count > 1 && SecondSlotSet != null) SecondSlotSet(p, slots[1]);
        }

        public static bool SecondSlotEnabled => SecondSlotGet != null && SecondSlotSet != null;
        public static EmpireConstructionState ForBuilding(PlayerProfile p, EmpireBuildingId id) => ForBuilding(OfProfile(p), id);
        public static EmpireConstructionState FirstReady(PlayerProfile p) { foreach (EmpireConstructionState s in OfProfile(p)) if (s.status == EmpireConstructionStatus.ReadyToCollect) return s; return null; }
        public static bool AnyBuilding(PlayerProfile p) { foreach (EmpireConstructionState s in OfProfile(p)) if (s.status == EmpireConstructionStatus.Building) return true; return false; }
    }
}
