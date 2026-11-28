using System.Collections.Generic;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Save
{
    /// <summary>
    /// One completion API: mutates profile wallet + levels, then ApplyDataToEmpire once.
    /// Construction v2: Gold + Materials + client-clock pacing timer.
    /// </summary>
    public static class EmpireConstructionService
    {
        public static bool TryStart(PlayerProfile profile, EmpireBuildingId building, string projectId, out string error)
        {
            error = null;
            if (profile == null)
            {
                error = "No profile.";
                return false;
            }

            // CR-119: up to two simultaneous projects (one per building); the slot list is the profile's one slot until the second persisted slot is approved
            List<EmpireConstructionState> slots = EmpireConstructionSlots.OfProfile(profile);
            AdvanceIfDue(profile);

            int currentLevel = CurrentLevel(profile, building);
            var result = EmpireConstructionSlots.TryStart(slots,
                new EmpireConstructionStartRequest
                {
                    BuildingId = building,
                    CurrentBuildingLevel = currentLevel,
                    CastleLevel = profile.castleLevel,
                    Interlock = EmpireInterlockRules.Facts.Of(profile),
                    AvailableGold = profile.gold,
                    AvailableMaterials = profile.constructionMaterials,
                    ProjectId = projectId,
                    NowUtcMs = EmpireConstructionTimer.UtcNowMs,
                    Research = profile.research,
                    GuildResearch = GuildResearchSandbox.LoadSession(),
                }, out _);

            if (!result.Ok)
            {
                error = result.Error;
                return false;
            }

            if (!profile.TrySpendGold(result.GoldCharged))
            {
                error = "Insufficient Gold.";
                return false;
            }

            if (result.MaterialsCharged > 0)
            {
                if (profile.constructionMaterials < result.MaterialsCharged)
                {
                    // Gold already spent — refund so start stays atomic.
                    profile.gold += result.GoldCharged;
                    error = "Insufficient Materials.";
                    return false;
                }

                profile.constructionMaterials -= result.MaterialsCharged;
            }

            EmpireConstructionSlots.Store(profile, slots);
            return true;
        }

        /// <summary>Tick Building → ReadyToCollect when the pacing timer elapses.</summary>
        public static bool AdvanceIfDue(PlayerProfile profile)
        {
            if (profile?.empireConstruction == null)
                return false;
            return EmpireConstructionSlots.AdvanceAll(EmpireConstructionSlots.OfProfile(profile), EmpireConstructionTimer.UtcNowMs).Count > 0;
        }

        public static bool TryClaimComplete(PlayerProfile profile, string projectId)
        {
            if (profile?.empireConstruction == null)
                return false;

            AdvanceIfDue(profile);

            List<EmpireConstructionState> slots = EmpireConstructionSlots.OfProfile(profile);
            if (!EmpireConstructionSlots.TryClaim(slots, projectId, id => CurrentLevel(profile, id), (id, level) => SetLevel(profile, id, level), out _))
                return false;

            EmpireConstructionSlots.Store(profile, slots);
            profile.ApplyDataToEmpire();
            MyriadOfDragons.Metagame.FunnelTelemetryServices.RecordFirst(MyriadOfDragons.Metagame.FunnelSteps.FirstBuildingUpgrade);      // CR-328 (MT-37): once per install
            return true;
        }

        private static int CurrentLevel(PlayerProfile profile, EmpireBuildingId building)
        {
            EmpireBuildingKind? kind = EmpireBuildingIdMap.KindOf(building);
            return kind.HasValue ? EmpireBuildingLevels.LevelOf(profile, kind.Value) : 0;
        }

        private static void SetLevel(PlayerProfile profile, EmpireBuildingId building, int level)
        {
            EmpireBuildingKind? kind = EmpireBuildingIdMap.KindOf(building);
            if (kind.HasValue) EmpireBuildingLevels.SetLevel(profile, kind.Value, level);
        }
    }
}
