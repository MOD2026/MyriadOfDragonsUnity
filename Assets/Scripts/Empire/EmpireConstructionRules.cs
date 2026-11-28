namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// Empire construction v2: Gold + Materials + client-clock pacing timer
    /// (Idle → Building → ReadyToCollect → CompleteClaimed). Timers are pacing-only —
    /// no speed-up purchase. Additive timer fields on <see cref="EmpireConstructionState"/>
    /// are JsonUtility-default-safe for old saves (0 → treated as already Ready when status says so).
    /// </summary>
    public enum EmpireBuildingId
    {
        None = 0,
        Castle = 1,
        Barracks = 2,
        Gate = 3,
        // D51 / CR-22: the Materials-only buildings use the same construction slot (Gold 0, Materials from the locked ladder). Additive ids: old saves hold 0-3.
        Storage = 4,
        TrainingGrounds = 5,
        Quarry = 6,
        Academy = 7,
        TreeOfKnowledge = 8,
        Embassy = 9,
        Prison = 10,
    }

    /// <summary>Maps the construction slot's building id to the roster kind (and back), so levels live in one place (<see cref="EmpireBuildingLevels"/>).</summary>
    public static class EmpireBuildingIdMap
    {
        public static EmpireBuildingKind? KindOf(EmpireBuildingId id)
        {
            switch (id)
            {
                case EmpireBuildingId.Castle: return EmpireBuildingKind.Castle;
                case EmpireBuildingId.Barracks: return EmpireBuildingKind.Barracks;
                case EmpireBuildingId.Gate: return EmpireBuildingKind.Gate;
                case EmpireBuildingId.Storage: return EmpireBuildingKind.Storage;
                case EmpireBuildingId.TrainingGrounds: return EmpireBuildingKind.TrainingGrounds;
                case EmpireBuildingId.Quarry: return EmpireBuildingKind.Quarry;
                case EmpireBuildingId.Academy: return EmpireBuildingKind.Academy;
                case EmpireBuildingId.TreeOfKnowledge: return EmpireBuildingKind.TreeOfKnowledge;
                case EmpireBuildingId.Embassy: return EmpireBuildingKind.Embassy;
                case EmpireBuildingId.Prison: return EmpireBuildingKind.Prison;
                default: return null;
            }
        }

        public static EmpireBuildingId IdOf(EmpireBuildingKind kind)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Castle: return EmpireBuildingId.Castle;
                case EmpireBuildingKind.Barracks: return EmpireBuildingId.Barracks;
                case EmpireBuildingKind.Gate: return EmpireBuildingId.Gate;
                case EmpireBuildingKind.Storage: return EmpireBuildingId.Storage;
                case EmpireBuildingKind.TrainingGrounds: return EmpireBuildingId.TrainingGrounds;
                case EmpireBuildingKind.Quarry: return EmpireBuildingId.Quarry;
                case EmpireBuildingKind.Academy: return EmpireBuildingId.Academy;
                case EmpireBuildingKind.TreeOfKnowledge: return EmpireBuildingId.TreeOfKnowledge;
                case EmpireBuildingKind.Embassy: return EmpireBuildingId.Embassy;
                case EmpireBuildingKind.Prison: return EmpireBuildingId.Prison;
                default: return EmpireBuildingId.None; // Guild Hall: flat, no upgrade ladder
            }
        }

        /// <summary>True for the Materials-only buildings (no Gold, no Castle prerequisite table yet).</summary>
        public static bool IsMaterialsOnly(EmpireBuildingId id) => id >= EmpireBuildingId.Storage;
    }

    public enum EmpireConstructionStatus
    {
        Idle = 0,
        Building = 1,
        ReadyToCollect = 2,
        CompleteClaimed = 3,
    }

    [System.Serializable]
    public class EmpireConstructionState
    {
        public string projectId = "";
        public EmpireBuildingId buildingId = EmpireBuildingId.None;
        public int targetLevel;
        public EmpireConstructionStatus status = EmpireConstructionStatus.Idle;
        public bool costCharged;
        public int costGold;
        /// <summary>Additive — Materials charged at start (v2). Old saves deserialize as 0.</summary>
        public int costMaterials;
        /// <summary>Additive — Unix ms when Building started. Old saves: 0.</summary>
        public long startedUtcMs;
        /// <summary>Additive — Unix ms when Building becomes ReadyToCollect. Old saves: 0.</summary>
        public long endsAtUtcMs;
    }

    public struct EmpireConstructionStartRequest
    {
        public EmpireBuildingId BuildingId;
        public int CurrentBuildingLevel;
        public int CastleLevel;
        public int AvailableGold;
        public int AvailableMaterials;
        public string ProjectId;
        /// <summary>CR-120b: the facts the Castle rotation and the same-tier gate read. Null skips those two rules (the Gate / Barracks Castle floors always apply).</summary>
        public EmpireInterlockRules.Facts Interlock;
        /// <summary>Wall clock for timer start; 0 → <see cref="EmpireConstructionTimer.UtcNowMs"/>.</summary>
        public long NowUtcMs;
        public MyriadOfDragons.Save.ResearchProfileState Research;
        public GuildResearchSession GuildResearch;
    }

    public struct EmpireConstructionStartResult
    {
        public bool Ok;
        public string Error;
        public int GoldCharged;
        public int MaterialsCharged;
        public EmpireConstructionState State;
    }

    public static class EmpireConstructionRules
    {
        /// <summary>
        /// Charge Gold + Materials and enter Building with a pacing timer (locked 30min–14d curve).
        /// ReadyToCollect is reached only via <see cref="TryAdvanceToReady"/>.
        /// </summary>
        public static EmpireConstructionStartResult TryStart(
            EmpireConstructionState current,
            EmpireConstructionStartRequest request)
        {
            if (current != null &&
                (current.status == EmpireConstructionStatus.Building ||
                 current.status == EmpireConstructionStatus.ReadyToCollect))
            {
                return Fail("A project is already active.");
            }

            if (string.IsNullOrEmpty(request.ProjectId))
                return Fail("projectId required.");

            // CR-83 / D156: no project may start for a building whose levels no rule reads (real builds); nothing is charged.
            if (EmpireUpgradeAvailability.IsDisabled(request.BuildingId))
                return Fail(EmpireUpgradeAvailability.LaterUpdateLine);

            int target;
            int costGold;
            int costMaterials;
            switch (request.BuildingId)
            {
                case EmpireBuildingId.Castle:
                    target = request.CurrentBuildingLevel + 1;
                    if (target < 2 || target > PlayerEmpireData.MaxCastleLevel)
                        return Fail("Castle is at cap.");
                    if (request.Interlock != null)
                    {
                        EmpireInterlockRules.Requirement castleNeed = EmpireInterlockRules.ForUpgrade(request.Interlock, request.BuildingId, target);
                        if (castleNeed != null) return Fail(castleNeed.Text);
                    }
                    costGold = PlayerEmpireData.GoldCostForCastleUpgrade(request.CurrentBuildingLevel);
                    costMaterials = EmpireMaterialsLadder.CostBetween(
                        request.CurrentBuildingLevel, target);
                    break;
                case EmpireBuildingId.Barracks:
                    target = PlayerEmpireData.NextPaidBarracksMilestone(request.CurrentBuildingLevel);
                    if (target == 0)
                        return Fail("Barracks is at cap.");
                    if (request.CastleLevel < PlayerEmpireData.MinimumCastleForBarracksLevel(target))
                        return Fail("Requires Castle Lv " + PlayerEmpireData.MinimumCastleForBarracksLevel(target));
                    costGold = PlayerEmpireData.GoldCostForBarracksUpgrade(request.CurrentBuildingLevel, target);
                    costMaterials = PlayerEmpireData.BarracksScaled(EmpireMaterialsLadder.CostBetween(
                        request.CurrentBuildingLevel, target));      // CR-203
                    break;
                case EmpireBuildingId.Gate:
                    target = PlayerEmpireData.NextPaidGateMilestone(request.CurrentBuildingLevel);
                    if (target == 0)
                        return Fail("Gate is at cap.");
                    if (request.CastleLevel < PlayerEmpireData.MinimumCastleForGateLevel(target))
                        return Fail("Requires Castle Lv " + PlayerEmpireData.MinimumCastleForGateLevel(target));
                    costGold = PlayerEmpireData.GoldCostForGateUpgrade(request.CurrentBuildingLevel, target);
                    costMaterials = EmpireMaterialsLadder.CostBetween(
                        request.CurrentBuildingLevel, target);
                    break;
                case EmpireBuildingId.Storage:
                case EmpireBuildingId.TrainingGrounds:
                case EmpireBuildingId.Quarry:
                case EmpireBuildingId.Academy:
                case EmpireBuildingId.TreeOfKnowledge:
                case EmpireBuildingId.Embassy:
                case EmpireBuildingId.Prison:
                    target = request.CurrentBuildingLevel + 1;
                    if (request.CurrentBuildingLevel < 1 || target > PlayerEmpireData.MaxCastleLevel)
                        return Fail("Building is at cap.");
                    if (request.Interlock != null)
                    {
                        EmpireInterlockRules.Requirement tierNeed = EmpireInterlockRules.ForUpgrade(request.Interlock, request.BuildingId, target);     // same tier: the target level may not pass the Castle level
                        if (tierNeed != null) return Fail(tierNeed.Text);
                    }
                    costGold = 0;
                    costMaterials = EmpireMaterialsLadder.CostBetween(request.CurrentBuildingLevel, target);
                    break;
                default:
                    return Fail("Unknown building.");
            }

            costGold = AcademyResearchSandbox.ApplyConstructionGoldCost(costGold, request.Research);

            if (costGold < 0 || (costGold == 0 && costMaterials <= 0))
                return Fail("Invalid upgrade cost.");
            if (request.AvailableGold < costGold)
                return Fail("Insufficient Gold.");
            if (request.AvailableMaterials < costMaterials)
                return Fail("Insufficient Materials.");

            int durationSec = EmpireConstructionTimer.DurationSecondsForTargetLevel(target);
            if (request.BuildingId == EmpireBuildingId.Barracks) durationSec = PlayerEmpireData.BarracksScaled(durationSec);      // CR-203
            int personalReduction = AcademyResearchSandbox.ConstructionMultiplierPercent(request.Research);
            int guildReduction = GuildResearchSandbox.ConstructionMultiplierPercent(request.GuildResearch);
            durationSec = AcademyResearchSandbox.ApplyDurationSeconds(durationSec, -GuildResearchSandbox.CombinedDurationReductionPercent(personalReduction, guildReduction));
            if (durationSec <= 0)
                return Fail("Invalid build duration.");

            long now = request.NowUtcMs > 0 ? request.NowUtcMs : EmpireConstructionTimer.UtcNowMs;

            var state = new EmpireConstructionState
            {
                projectId = request.ProjectId,
                buildingId = request.BuildingId,
                targetLevel = target,
                status = EmpireConstructionStatus.Building,
                costCharged = true,
                costGold = costGold,
                costMaterials = costMaterials,
                startedUtcMs = now,
                endsAtUtcMs = now + durationSec * 1000L,
            };

            return new EmpireConstructionStartResult
            {
                Ok = true,
                GoldCharged = costGold,
                MaterialsCharged = costMaterials,
                State = state,
            };
        }

        /// <summary>
        /// Client-clock advance: Building → ReadyToCollect when now ≥ endsAt.
        /// Rollback rule: if now &lt; startedUtcMs (clock went backwards), do not complete —
        /// leave Building until a forward clock catches endsAt again.
        /// </summary>
        public static bool TryAdvanceToReady(EmpireConstructionState state, long nowUtcMs)
        {
            if (state == null || state.status != EmpireConstructionStatus.Building)
                return false;
            if (state.endsAtUtcMs <= 0)
                return false;
            if (nowUtcMs < state.startedUtcMs)
                return false;
            if (nowUtcMs < state.endsAtUtcMs)
                return false;

            state.status = EmpireConstructionStatus.ReadyToCollect;
            return true;
        }

        /// <summary>
        /// Idempotent claim: only ReadyToCollect + costCharged + matching projectId raises a level.
        /// Returns the new building level, or the same level on duplicate/no-op.
        /// </summary>
        public static bool TryClaimComplete(
            EmpireConstructionState state,
            string projectId,
            int currentBuildingLevel,
            out int newBuildingLevel,
            out EmpireConstructionState nextState)
        {
            newBuildingLevel = currentBuildingLevel;
            nextState = state;

            if (state == null || state.status != EmpireConstructionStatus.ReadyToCollect)
                return false;
            if (!state.costCharged || (state.costGold <= 0 && state.costMaterials <= 0))
                return false;
            if (state.projectId != projectId)
                return false;
            if (state.targetLevel <= currentBuildingLevel)
            {
                // Duplicate claim after level already applied.
                nextState = IdleClone(state);
                return false;
            }

            newBuildingLevel = state.targetLevel;
            nextState = IdleClone(state);
            nextState.status = EmpireConstructionStatus.CompleteClaimed;
            return true;
        }

        private static EmpireConstructionStartResult Fail(string error) =>
            new EmpireConstructionStartResult { Ok = false, Error = error };

        private static EmpireConstructionState IdleClone(EmpireConstructionState prior) =>
            new EmpireConstructionState
            {
                projectId = prior.projectId,
                buildingId = EmpireBuildingId.None,
                targetLevel = 0,
                status = EmpireConstructionStatus.Idle,
                costCharged = false,
                costGold = 0,
                costMaterials = 0,
                startedUtcMs = 0,
                endsAtUtcMs = 0,
            };
    }
}
