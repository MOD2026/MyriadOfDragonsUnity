using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>The six states a building plate on the Empire terrain can show (KIT_EMPIRE_STATES_V1 / Empire_BuildingPlateStates reference).</summary>
    public enum EmpireBuildingPlateState
    {
        Idle,
        UpgradeAvailable,
        Construction,
        ReadyToCollect,
        InsufficientResources,
        MaxLevel,
    }

    /// <summary>
    /// Pure resolver for the plate state, from the live construction slot and the same <see cref="EmpireUpgradeQuote"/> the detail panel and
    /// <see cref="EmpireConstructionRules.TryStart"/> use, so a plate never promises an upgrade a press would refuse for resources.
    /// A building blocked only by another running project, or by a Castle prerequisite, stays Idle (nothing to do on it now).
    /// </summary>
    public static class EmpireBuildingPlateStates
    {
        public static EmpireBuildingPlateState Resolve(PlayerProfile profile, EmpireBuildingKind kind)
        {
            if (profile == null || !EmpireBuildingRoster.Get(kind).HasUpgradeLadder)
                return EmpireBuildingPlateState.Idle;

            EmpireBuildingId id = EmpireBuildingIdMap.IdOf(kind);
            EmpireConstructionState construction = EmpireConstructionSlots.ForBuilding(profile, id);     // CR-119: this building's own project, from either slot
            if (construction != null && construction.buildingId == id && id != EmpireBuildingId.None)
            {
                if (construction.status == EmpireConstructionStatus.Building) return EmpireBuildingPlateState.Construction;
                if (construction.status == EmpireConstructionStatus.ReadyToCollect) return EmpireBuildingPlateState.ReadyToCollect;
            }

            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, kind);
            switch (quote.Block)
            {
                case EmpireUpgradeBlock.MaxLevel: return EmpireBuildingPlateState.MaxLevel;
                case EmpireUpgradeBlock.NeedGold:
                case EmpireUpgradeBlock.NeedMaterials: return EmpireBuildingPlateState.InsufficientResources;
                case EmpireUpgradeBlock.None: return EmpireBuildingPlateState.UpgradeAvailable;
                default: return EmpireBuildingPlateState.Idle; // ProjectActive elsewhere, or Castle prerequisite
            }
        }

        /// <summary>Seconds left on the running project for this building (0 when it is not the one building).</summary>
        public static int SecondsRemaining(PlayerProfile profile, EmpireBuildingKind kind, long nowUtcMs)
        {
            EmpireConstructionState c = profile != null ? EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(kind)) : null;
            if (c == null || c.status != EmpireConstructionStatus.Building) return 0;
            long left = c.endsAtUtcMs - nowUtcMs;
            return left <= 0 ? 0 : (int)(left / 1000L);
        }

        /// <summary>0..1 progress of the running project for this building.</summary>
        public static float Progress(PlayerProfile profile, EmpireBuildingKind kind, long nowUtcMs)
        {
            EmpireConstructionState c = profile != null ? EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(kind)) : null;
            if (c == null) return 0f;
            if (c.status == EmpireConstructionStatus.ReadyToCollect) return 1f;
            if (c.status != EmpireConstructionStatus.Building || c.endsAtUtcMs <= c.startedUtcMs) return 0f;
            float t = (nowUtcMs - c.startedUtcMs) / (float)(c.endsAtUtcMs - c.startedUtcMs);
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }
    }
}
