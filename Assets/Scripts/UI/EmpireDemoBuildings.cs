using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-56: DEMO-only dummy building levels and plate states, so owner-review builds show the Empire with every badge in use (level number, up-arrow,
    /// hammer + timer, collect, lock, max star). Read ONLY under MOD_DEMO_DATA by <see cref="EmpirePresenter"/>; it is display data, never saved and never read by any rule.</summary>
    public static class EmpireDemoBuildings
    {
        public struct Entry
        {
            public int Level;
            public EmpireBuildingPlateState State;
            public bool Locked;
            public float Progress;   // Construction only, 0..1
            public int SecondsLeft;  // Construction only
        }

        /// <summary>
        /// CR-142: ONE truthful view for the detail screen. The demo table says what the map shows (a level and a project state); the detail used to mix those with the REAL profile's quote, which produced contradictions
        /// (Castle Lv 12 "Requires Quarry Lv 2", next effect "Level 3", a Lv 9 build "ready" next to an upgrade cost). This returns a copy of the profile whose building levels are the demo levels and whose construction
        /// slots hold the demo projects (target = the real next level / milestone), so every rule, quote and text reads the same state. A real build returns the profile itself.
        /// </summary>
        public static PlayerProfile ViewOf(PlayerProfile real)
        {
#if MOD_DEMO_DATA
            if (real == null) return null;
            PlayerProfile v = UnityEngine.JsonUtility.FromJson<PlayerProfile>(UnityEngine.JsonUtility.ToJson(real));
            if (v == null) return real;
            foreach (EmpireBuildingKind kind in System.Enum.GetValues(typeof(EmpireBuildingKind)))
                if (TryGet(kind, out Entry e) && EmpireBuildingLevels.HasStoredLevel(kind)) EmpireBuildingLevels.SetLevel(v, kind, e.Level);
            v.empireConstruction = new EmpireConstructionState();
            v.empireConstructionSecond = new EmpireConstructionState();
            var slots = EmpireConstructionSlots.OfProfile(v);
            long now = EmpireConstructionTimer.UtcNowMs;
            int slot = 0;
            foreach (EmpireBuildingKind kind in System.Enum.GetValues(typeof(EmpireBuildingKind)))
            {
                if (!TryGet(kind, out Entry e) || (e.State != EmpireBuildingPlateState.Construction && e.State != EmpireBuildingPlateState.ReadyToCollect)) continue;
                EmpireBuildingId id = EmpireBuildingIdMap.IdOf(kind);
                if (id == EmpireBuildingId.None || slot >= slots.Count) continue;
                int target = kind == EmpireBuildingKind.Barracks ? PlayerEmpireData.NextPaidBarracksMilestone(e.Level) : kind == EmpireBuildingKind.Gate ? PlayerEmpireData.NextPaidGateMilestone(e.Level) : e.Level + 1;
                bool ready = e.State == EmpireBuildingPlateState.ReadyToCollect;
                slots[slot++] = new EmpireConstructionState
                {
                    projectId = "demo-" + kind, buildingId = id, targetLevel = target,
                    status = ready ? EmpireConstructionStatus.ReadyToCollect : EmpireConstructionStatus.Building, costCharged = true,
                    startedUtcMs = now - 3_600_000L, endsAtUtcMs = ready ? now - 1000L : now + e.SecondsLeft * 1000L,
                };
            }
            EmpireConstructionSlots.Store(v, slots);
            return v;
#else
            return real;
#endif
        }

        public static bool TryGet(EmpireBuildingKind kind, out Entry entry)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Castle: entry = new Entry { Level = 12, State = EmpireBuildingPlateState.UpgradeAvailable }; return true;
                case EmpireBuildingKind.Barracks: entry = new Entry { Level = 10, State = EmpireBuildingPlateState.Construction, Progress = 0.62f, SecondsLeft = 3 * 3600 + 24 * 60 }; return true;
                case EmpireBuildingKind.Academy: entry = new Entry { Level = 7, State = EmpireBuildingPlateState.Idle }; return true;
                case EmpireBuildingKind.Quarry: entry = new Entry { Level = 8, State = EmpireBuildingPlateState.ReadyToCollect }; return true;
                case EmpireBuildingKind.TrainingGrounds: entry = new Entry { Level = 6, State = EmpireBuildingPlateState.Idle }; return true;
                case EmpireBuildingKind.Storage: entry = new Entry { Level = 10, State = EmpireBuildingPlateState.InsufficientResources }; return true;
                case EmpireBuildingKind.Embassy: entry = new Entry { Level = 4, State = EmpireBuildingPlateState.Idle, Locked = true }; return true;
                case EmpireBuildingKind.Prison: entry = new Entry { Level = 3, State = EmpireBuildingPlateState.Idle }; return true;
                case EmpireBuildingKind.TreeOfKnowledge: entry = new Entry { Level = 5, State = EmpireBuildingPlateState.UpgradeAvailable }; return true;
                case EmpireBuildingKind.Gate: entry = new Entry { Level = PlayerEmpireData.MaxCastleLevel, State = EmpireBuildingPlateState.MaxLevel }; return true;     // CR-142: Gate Lv 30 is the real maximum (a Lv 15 "max" was a lie)
                default: entry = default; return false;
            }
        }
    }
}
