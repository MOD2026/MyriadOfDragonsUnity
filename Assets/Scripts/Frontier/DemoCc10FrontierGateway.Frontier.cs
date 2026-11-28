using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Frontier / World Map half of the demo gateway: GetFrontierState, GetWorldMapSnapshot, GetWorldMapRegion,
    /// GetWorldMapBaseSnapshot and the research catalog. Placeholder ids and tiny layout numbers only: no real coordinates,
    /// rewards, receipts or prices (every cost is 0 and no receipt id is ever set).</summary>
    public sealed partial class DemoCc10FrontierGateway
    {
        private const string MapVersion = "Avalor Frontier";

        /// <summary>Cargo module seam (Cc10FrontierClient binds a gateway that is also an ICc10ModuleGateway as its Cargo authority).
        /// Demo: GetCargoArmyEligibility answers an in-memory "Eligible" record for exactly the asked cargo/army/formation. The lock
        /// endpoint is never answered (null): the demo Confirm is intercepted in the presenter and never reaches here.</summary>
        public async System.Threading.Tasks.Task<T> CallModuleAsync<T>(string module, string endpoint, Dictionary<string, object> request,
            System.Threading.CancellationToken cancellationToken) where T : class
        {
            await System.Threading.Tasks.Task.Yield();
            if (Cc10CargoWire.IsPermittedRoute(module, endpoint) && endpoint == Cc10CargoWire.GetEligibility && typeof(T) == typeof(Cc10CargoEligibilityEnvelope))
            {
                string Get(string k) => request != null && request.TryGetValue(k, out object v) ? v as string : null;
                var env = new Cc10CargoEligibilityEnvelope
                {
                    state = Cc10BeState.Success,
                    data = new Cc10CargoArmyEligibilitySnapshotDto
                    {
                        cargoId = Get("cargoId") ?? string.Empty, armyId = Get("armyId") ?? string.Empty, formationId = Get("formationId") ?? string.Empty,
                        state = Cc10CargoEligibilityState.Eligible, catalogVersion = "v1", snapshotUtcMs = Now, stateVersion = 1, disableGeneration = 0,
                    },
                };
                return (T)(object)env;
            }
            return null;
        }

        private Cc10ResultBase ServeFrontier(string endpoint, Dictionary<string, object> request)
        {
            switch (endpoint)
            {
                case Cc10Endpoints.GetFrontierState: return FrontierState();
                case Cc10Endpoints.GetResearchCatalog: return ResearchCatalog();
                case Cc10Endpoints.GetAcademyResearch: return Academy();
                case Cc10Endpoints.GetCargoSelectionCatalog:
                    return new Cc10CargoSelectionCatalogResult
                    {
                        missions = new[]
                        {
                            new Cc10MissionDto { missionId = "Convoy Run 1", type = Cc10MissionType.VeinConvoy, status = Cc10MissionStatus.Active, cargoId = "Supply Crate 1" },
                            new Cc10MissionDto { missionId = "Convoy Run 2", type = Cc10MissionType.VeinConvoy, status = Cc10MissionStatus.Active, cargoId = "Supply Crate 2" },
                        },
                        avatars = new[] { "Thorne", "Aldric", "Brienne" },
                        formations = new[] { "Vanguard Line", "Rear Guard" },
                    };
                case Cc10Endpoints.GetWorldMapSnapshot:
                    return new Cc10WorldMapSnapshotResult
                    {
                        snapshot = new Cc10WorldMapSnapshotDto
                        {
                            mapVersion = MapVersion, serverUtc = Now, unlockedPhase = Cc10WorldMapPhaseToken.Tutorial, occupancyVersion = 1,
                            ownOccupiedNodes = new[] { new Cc10WorldMapOwnNodeDto { nodeId = "Watchpost 1", phaseId = Cc10WorldMapPhaseToken.Tutorial } },
                            centralContest = new[]
                            {
                                new Cc10WorldMapContestDto { districtId = "Ember District 1", seasonId = "Season of Embers", ownershipState = Cc10ContestOwnershipState.Unclaimed },
                            },
                        },
                    };
                case Cc10Endpoints.GetWorldMapRegion:
                    return new Cc10WorldMapRegionSnapshotResult
                    {
                        cells = Cells(), basePlacement = Unplaced(), mapVersion = MapVersion, occupancyVersion = 1,
                        coordinateSystem = new Cc10WorldMapCoordinateSystemDto { units = "layout-grid", originX = 0, originY = 0 },
                        mapBounds = new Cc10WorldMapBoundsDto { minX = 0, minY = 0, maxX = 3, maxY = 1 },
                        markers = Markers(), eligibilityState = "preview",
                    };
                case Cc10Endpoints.GetWorldMapBaseSnapshot:
                    return new Cc10WorldMapBaseSnapshotResult
                    {
                        basePlacement = Unplaced(), cells = new[] { "Watchpost 1", "Watchpost 2", "Watchpost 3", "Watchpost 4" },
                        mapVersion = MapVersion, occupancyVersion = 1,
                        coordinateSystem = new Cc10WorldMapCoordinateSystemDto { units = "layout-grid", originX = 0, originY = 0 },
                        mapBounds = new Cc10WorldMapBoundsDto { minX = 0, minY = 0, maxX = 3, maxY = 1 },
                        markers = Markers(), eligibilityState = "preview",
                    };
                case Cc10Endpoints.AssignMission: case Cc10Endpoints.SubmitMissionResult: case Cc10Endpoints.ClaimMission:
                case Cc10Endpoints.ScoutCargo: case Cc10Endpoints.DispatchCargo: case Cc10Endpoints.DeliverCargo:
                    return MissionCommand(endpoint, request);
                default:
                    return null; // every command and anything unlisted: read-only denial
            }
        }


        private static Cc10WorldMapBasePlacementDto Unplaced() =>
            new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Unplaced };

        private static Cc10WorldMapCellDto[] Cells()
        {
            var cells = new Cc10WorldMapCellDto[4];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = new Cc10WorldMapCellDto { nodeId = "Watchpost " + (i + 1), regionId = "Ashen Reach", x = i, y = i % 2, validPlacement = i != 0, occupiedByYou = false };
            return cells;
        }

        private static Cc10WorldMapMarkerDto[] Markers() => new[]
        {
            new Cc10WorldMapMarkerDto { id = "Beacon 1", displayName = "Ashen Outpost", type = "outpost", status = "Scouted", regionId = "Ashen Reach", priority = 1, actions = Array.Empty<string>() },
            new Cc10WorldMapMarkerDto { id = "Beacon 2", displayName = "Ridge Camp", type = "outpost", status = "Scouted", regionId = "Ashen Reach", priority = 2, actions = Array.Empty<string>() },
        };

        private static Cc10ResearchCatalogResult ResearchCatalog()
        {
            Cc10ResearchNodeDefinitionDto Node(string id, string scope, int gold, int materials, int contribution, int tavern, long duration, params string[] pre) => new Cc10ResearchNodeDefinitionDto
            {
                nodeId = id, scope = scope, prerequisites = pre, goldCost = gold, materialsCost = materials, durationMs = duration * 60000L,
                requiredContributionPoints = contribution, requiredTavernLevel = tavern, requiredPhase = Cc10MapPhase.HomeOutpost,
                requiredPlayerPhase = Cc10MapPhase.HomeOutpost,
            };
            return new Cc10ResearchCatalogResult
            {
                nodes = new[]
                {
                    Node("Cooperation|guild_archive", Cc10ResearchScope.Guild, 0, 0, 0, 1, 0),
                    Node("Treasury|guild_vaults", Cc10ResearchScope.Guild, 1000, 50, 10, 2, 30, "Cooperation|guild_archive"),
                    Node("Development|guild_forge", Cc10ResearchScope.Guild, 1200, 60, 12, 2, 30, "Cooperation|guild_archive"),
                    Node("Community|guild_banner", Cc10ResearchScope.Guild, 900, 40, 8, 2, 20, "Cooperation|guild_archive"),
                    Node("Logistics|guild_ward", Cc10ResearchScope.Guild, 1500, 75, 15, 3, 45, "Community|guild_banner"),
                    Node("Logistics|guild_scout", Cc10ResearchScope.Guild, 1300, 65, 13, 3, 40, "Development|guild_forge"),
                    Node("Community|guild_chronicle", Cc10ResearchScope.Guild, 1100, 55, 11, 3, 35, "Community|guild_banner"),
                    Node("Cooperation|guild_legacy", Cc10ResearchScope.Guild, 1800, 90, 18, 4, 60, "Community|guild_chronicle", "Treasury|guild_vaults"),
                    Node("Development|guild_territory", Cc10ResearchScope.Guild, 2000, 100, 20, 4, 75, "Logistics|guild_ward", "Logistics|guild_scout"),
                },
            };
        }

        private static Cc10AcademyResearchResult Academy()
        {
            Cc10AcademyResearchOptionDto Opt(string id, string cat) => new Cc10AcademyResearchOptionDto { optionId = id, category = cat, durationMs = 600000L };
            return new Cc10AcademyResearchResult
            {
                state = new Cc10AcademyResearchStateDto
                {
                    accountId = "Avalor Account", phase = Cc10MapPhase.HomeOutpost, researchVersion = "v1", stateVersion = 1,
                    availableOptions = new[] { Opt("Scout Option 1", "Scouting"), Opt("Scout Option 2", "Scouting"), Opt("Scout Option 3", "Logistics") },
                },
            };
        }

        private Cc10FrontierSnapshot FrontierState()
        {
            string[] phases = { Cc10MapPhase.HomeOutpost, Cc10MapPhase.OuterMarches, Cc10MapPhase.InnerReach, Cc10MapPhase.CentralRealm };
            var nodes = new Cc10MapNodeDto[4];
            var phaseRows = new Cc10PhaseDto[4];
            for (int i = 0; i < 4; i++)
            {
                nodes[i] = new Cc10MapNodeDto
                {
                    nodeId = "Watchpost " + (i + 1), regionId = "Ashen Reach", phase = phases[i], encounterBand = "Band " + (i + 1),
                    discovered = i < 2, phaseUnlocked = i == 0, available = i < 2, owned = i == 0, expanded = false,
                    neighbors = i < 3 ? new[] { "Watchpost " + (i + 2) } : Array.Empty<string>(),
                    layoutX = i, layoutY = i % 2, occupantDisplayId = i == 0 ? "Thorne" : null,
                };
                phaseRows[i] = new Cc10PhaseDto { phase = phases[i], unlocked = i == 0, requiredTavernLevel = i + 1, requiredCampaignChapter = i + 1 };
            }
            var snap = new Cc10FrontierSnapshot
            {
                tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 1 },
                nodes = nodes,
                spots = new[]
                {
                    new Cc10NpcSpotDto { spotId = "Ridge Patrol 1", nodeId = "Watchpost 1", missionType = Cc10MissionType.NpcPatrol, dayKey = "Day One", slot = 1, status = Cc10SpotStatus.Available },
                    new Cc10NpcSpotDto { spotId = "Ridge Patrol 2", nodeId = "Watchpost 2", missionType = Cc10MissionType.RelicRescue, dayKey = "Day One", slot = 2, status = Cc10SpotStatus.Available },
                },
                missions = new[]
                {
                    new Cc10MissionDto { missionId = "Convoy Run 1", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, spotId = "Ridge Patrol 1", nodeId = "Watchpost 1", assignedUtcMs = Now - 60000L, readyUtcMs = Now + 600000L, expiresUtcMs = Now + 3600000L, npcPool = new Cc10NpcPoolDto { poolName = "Guild Pool" } },
                    new Cc10MissionDto { missionId = "Convoy Run 2", type = Cc10MissionType.RelicRescue, status = Cc10MissionStatus.Completed, spotId = "Ridge Patrol 2", nodeId = "Watchpost 2", assignedUtcMs = Now - 3600000L, readyUtcMs = Now - 60000L, expiresUtcMs = Now + 3600000L },
                    new Cc10MissionDto { missionId = "Convoy Run 3", type = Cc10MissionType.VeinConvoy, status = Cc10MissionStatus.Expired, nodeId = "Watchpost 3" },
                },
                research = new[]
                {
                    new Cc10ResearchDto { nodeId = "Ledger Lore", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.Completed, completedUtcMs = Now - 3600000L },
                    new Cc10ResearchDto { nodeId = "Ward Lore", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.InProgress, startedUtcMs = Now - 60000L, readyUtcMs = Now + 900000L },
                    new Cc10ResearchDto { nodeId = "Community|guild_banner", scope = Cc10ResearchScope.Guild, status = Cc10ResearchStatus.InProgress, startedUtcMs = Now - 60000L, readyUtcMs = Now + 1140000L },
                    new Cc10ResearchDto { nodeId = "Cooperation|guild_archive", scope = Cc10ResearchScope.Guild, status = Cc10ResearchStatus.Completed, completedUtcMs = Now - 7200000L },
                    new Cc10ResearchDto { nodeId = "Development|guild_forge", scope = Cc10ResearchScope.Guild, status = Cc10ResearchStatus.Completed, completedUtcMs = Now - 10800000L },
                },
                cargo = new[]
                {
                    new Cc10CargoDto { cargoId = "Supply Crate 1", missionId = "Convoy Run 1", status = Cc10CargoStatus.Accepted, acceptedUtcMs = Now - 120000L, targetNodeId = "Watchpost 2" },
                    new Cc10CargoDto { cargoId = "Supply Crate 2", missionId = "Convoy Run 2", status = Cc10CargoStatus.Scouting, acceptedUtcMs = Now - 240000L, targetNodeId = "Watchpost 3", routeNodeIds = new[] { "Watchpost 1", "Watchpost 2", "Watchpost 3" } },
                    new Cc10CargoDto { cargoId = "Supply Crate 3", missionId = "Convoy Run 3", status = Cc10CargoStatus.Active, acceptedUtcMs = Now - 360000L, arriveUtcMs = Now + 600000L, targetNodeId = "Watchpost 4", routeNodeIds = new[] { "Watchpost 2", "Watchpost 4" } },
                },
                minigame = new Cc10MinigameSessionDto { sessionId = "Session 1", status = Cc10MinigameStatus.Available, createdUtcMs = Now, expiresUtcMs = Now + 3600000L },
                journal = new[]
                {
                    new Cc10JournalEntryDto { serverUtcMs = Now - 100000L, kind = "Mission claimed", entityId = "Convoy Run 2" },
                    new Cc10JournalEntryDto { serverUtcMs = Now - 200000L, kind = "Watchpost discovered", entityId = "Watchpost 2" },
                    new Cc10JournalEntryDto { serverUtcMs = Now - 300000L, kind = "Research completed", entityId = "Ledger Lore" },
                    new Cc10JournalEntryDto { serverUtcMs = Now - 400000L, kind = "Cargo accepted", entityId = "Supply Crate 1" },
                    new Cc10JournalEntryDto { serverUtcMs = Now - 500000L, kind = "Tavern upgraded", entityId = "Hearthstone Tavern" },
                },
                gold = new Cc10GoldLedgerDto { dayKey = "Day One", cc10Gold = 0, expeditionGold = 0, cap = 100, remaining = 100 },
                phase = Cc10MapPhase.HomeOutpost,
                phases = phaseRows,
                contestDistricts = new[]
                {
                    new Cc10ContestDistrictDto { districtId = "Ember District 1", status = Cc10ContestStatus.NotEnrolled },
                    new Cc10ContestDistrictDto { districtId = "Ember District 2", status = Cc10ContestStatus.Eligible, callerGuildEligible = true },
                    new Cc10ContestDistrictDto { districtId = "Ember District 3", status = Cc10ContestStatus.NotEnrolled },
                },
                yourDisplayId = "Thorne",
            };
            ApplyLiveMissions(snap);      // CR-222: missions, cargo and the gold ledger are live local state
            return snap;
        }
    }
}
