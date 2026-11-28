using System.Globalization;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed partial class CC10FrontierService
{
    // Cargo is TEMPORARY custody of a Vein Convoy mission's haul (its existing 300 Gold + 200 Materials reward row).
    // The haul is never in the wallet until the mission claim settles it, so an intercepted / abandoned / expired /
    // failed run forfeits only that unsettled haul: permanent progression (wallet, cards, Tavern level, research) is never
    // exposed to loss. Lifecycle: Accepted -> Scouting -> Active -> Delivered -> Claimed, terminals Intercepted,
    // Abandoned, Expired, Failed. Claim = ClaimMission on the convoy (one atomic settlement).

    private CargoDto OpenCargo(PlayerFrontierState s, MissionDto mission, MissionRow row, CommandCtx<PlayerFrontierState> ctx)
    {
        long seq = s.NextCargoSeq++;
        string cargoId = $"c-{seq}";
        if (!string.Equals(s.WorldMapRaidDayKey, ctx.DayKey, StringComparison.Ordinal))
        {
            s.WorldMapRaidDayKey = ctx.DayKey;
            s.WorldMapRaidCount = 0;
        }
        int? raidIndex = s.WorldMapRaidCount < 2 ? s.WorldMapRaidCount : null;
        string? raidSeed = raidIndex.HasValue
            ? CC10Hashing.Sha256Hex($"world-map-raid|{ctx.PlayerId}|{ctx.DayKey}|{raidIndex.Value}").Substring(0, 32)
            : null;
        if (raidIndex.HasValue) s.WorldMapRaidCount++;
        var cargo = new CargoDto
        {
            CargoId = cargoId,
            MissionId = mission.MissionId,
            Status = CargoStatus.Accepted,
            AcceptedUtcMs = ctx.NowMs,
            ExpiresUtcMs = ctx.NowMs + row.DurationMs + ctx.Rows.CargoGraceMs,
            TargetNodeId = row.NodeId,
            RouteNodeIds = RouteTo(ctx.Rows, row.NodeId),
            EncounterId = "cargo-enc-" + cargoId,
            EncounterSeed = raidSeed ?? CC10Hashing.Seed(ctx.PlayerId, cargoId, 1, ctx.NowMs),
            RaidDayKey = raidIndex.HasValue ? ctx.DayKey : null,
            RaidIndex = raidIndex,
            RaidSeed = raidSeed,
            HaulGold = row.Gold,
            HaulMaterials = row.Materials,
        };
        s.Cargo.Add(cargo);
        return cargo;
    }

    /// <summary>Shortest node path from the start node to the target over the deterministic map graph.</summary>
    private static List<string> RouteTo(CC10RowSet rows, string targetNodeId)
    {
        var start = rows.Nodes.First(n => n.IsStart).NodeId;
        var previous = new Dictionary<string, string?> { [start] = null };
        var queue = new Queue<string>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            string node = queue.Dequeue();
            if (node == targetNodeId)
            {
                break;
            }

            foreach (string next in rows.Node(node)?.Neighbors ?? Array.Empty<string>())
            {
                if (!previous.ContainsKey(next))
                {
                    previous[next] = node;
                    queue.Enqueue(next);
                }
            }
        }

        var path = new List<string>();
        string? cursor = previous.ContainsKey(targetNodeId) ? targetNodeId : null;
        while (cursor != null)
        {
            path.Insert(0, cursor);
            cursor = previous[cursor];
        }

        return path;
    }

    private static bool InterceptRoll(CargoDto cargo, int percent)
    {
        if (percent <= 0)
        {
            return false;
        }

        string hex = CC10Hashing.Sha256Hex(cargo.EncounterSeed + "|intercept").Substring(0, 8);
        long value = long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return value % 100 < percent;
    }

    private static (CargoDto? cargo, MissionDto? mission) FindCargo(PlayerFrontierState s, string? cargoId)
    {
        var cargo = IsSafeId(cargoId) ? s.Cargo.Find(c => c.CargoId == cargoId) : null;
        var mission = cargo == null ? null : s.Missions.Find(m => m.MissionId == cargo.MissionId);
        return (cargo, mission);
    }

    /// <summary>Accepted -> Scouting: the server checks target eligibility (the target node must be discovered) and decides,
    /// deterministically from the server-issued seed, whether the run will need an encounter.</summary>
    public Task<CC10CommandResult> ScoutCargoAsync(IExecutionContext context, IGameApiClient apiClient, CargoRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Cargo, "ScoutCargo", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            var (cargo, mission) = FindCargo(s, request!.CargoId);
            if (cargo == null || mission == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (cargo.Status == CargoStatus.Expired)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.CargoExpired));
            }

            if (cargo.Status != CargoStatus.Accepted)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (!s.DiscoveredNodes.ContainsKey(cargo.TargetNodeId))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NodeUndiscovered));
            }

            cargo.Status = CargoStatus.Scouting;
            cargo.ScoutedUtcMs = ctx.NowMs;
            var targetNodeRow = ctx.Rows.Node(cargo.TargetNodeId);
            int interceptPercent = ctx.Rows.NpcInterceptPercentOverrideForTests ?? ctx.Rows.ThreatBandFor(targetNodeRow?.Phase ?? MapPhase.HomeOutpost).NpcInterceptPercent;
            cargo.EncounterRequired = InterceptRoll(cargo, interceptPercent);
            var spec = new ReceiptSpec { Namespace = "cargo", EntityId = cargo.CargoId, AttemptId = "scout" };
            Journal(s, ctx.NowMs, "cargo.scouting", cargo.CargoId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Cargo = cargo));
        });

    /// <summary>Scouting -> Active: the defense snapshot is captured from the escort deck bound at assignment (the client
    /// cannot swap decks mid-run) and the UTC arrival time is set from the locked 120-minute convoy row.</summary>
    public Task<CC10CommandResult> DispatchCargoAsync(IExecutionContext context, IGameApiClient apiClient, CargoRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Cargo, "DispatchCargo", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            var (cargo, mission) = FindCargo(s, request!.CargoId);
            if (cargo == null || mission == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (cargo.Status == CargoStatus.Expired)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.CargoExpired));
            }

            if (cargo.Status != CargoStatus.Scouting)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            var row = ctx.Rows.MissionFor(MissionType.VeinConvoy);
            cargo.Status = CargoStatus.Active;
            cargo.DispatchedUtcMs = ctx.NowMs;
            cargo.ArriveUtcMs = ctx.NowMs + row.DurationMs;
            cargo.DefenseSnapshotHash = mission.DeckSnapshotHash;
            mission.ReadyUtcMs = cargo.ArriveUtcMs;
            var spec = new ReceiptSpec { Namespace = "cargo", EntityId = cargo.CargoId, AttemptId = "dispatch" };
            Journal(s, ctx.NowMs, "cargo.active", cargo.CargoId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.Cargo = cargo;
                r.Mission = mission;
            }));
        });

    /// <summary>Active -> Delivered (or Intercepted). Requires the server arrival time. When the scouting roll required an
    /// encounter, the frozen-MatchResult attestation must bind to the cargo encounter: Victory delivers, Loss intercepts
    /// (terminal; only the unsettled haul is forfeited).</summary>
    public Task<CC10CommandResult> DeliverCargoAsync(IExecutionContext context, IGameApiClient apiClient, CargoRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Cargo, "DeliverCargo", request, async ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            if (s.TamperStrikes >= ctx.Rows.MaxTamperStrikes)
            {
                return Outcome.Fail(CC10Errors.TamperLocked);
            }

            var (cargo, mission) = FindCargo(s, request!.CargoId);
            if (cargo == null || mission == null)
            {
                return Outcome.Fail(CC10Errors.UnknownEntity);
            }

            if (cargo.Status == CargoStatus.Expired)
            {
                return Outcome.Fail(CC10Errors.CargoExpired);
            }

            if (cargo.Status != CargoStatus.Active)
            {
                return Outcome.Fail(CC10Errors.InvalidState);
            }

            if (ctx.NowMs < cargo.ArriveUtcMs)
            {
                return Outcome.Fail(CC10Errors.NotReady);
            }

            string attemptId = "deliver";
            bool intercepted = false;
            if (cargo.EncounterRequired)
            {
                if (request.Attestation == null)
                {
                    return Outcome.Fail(CC10Errors.InvalidRequest);
                }

                var rejection = await CheckAttestationAsync(ctx, s, request.Attestation, mission.MissionId, cargo.EncounterId, cargo.EncounterSeed, cargo.DefenseSnapshotHash ?? string.Empty);
                if (rejection != null)
                {
                    return rejection;
                }

                attemptId = request.Attestation.BattleAttemptId!;
                BurnAttempt(s, attemptId);
                intercepted = request.Attestation.Outcome == BattleOutcome.Loss;
            }

            if (intercepted)
            {
                cargo.Status = CargoStatus.Intercepted;
                cargo.TerminalReason = "intercepted";
                mission.Status = MissionStatus.Failed;
            }
            else
            {
                cargo.Status = CargoStatus.Delivered;
                mission.Status = MissionStatus.Completed;
            }

            RegenerateSpots(s, ctx.DayKey);
            var spec = new ReceiptSpec { Namespace = "cargo", EntityId = cargo.CargoId, AttemptId = attemptId, RewardContract = "BattleAttestation" };
            Journal(s, ctx.NowMs, "cargo." + (intercepted ? "intercepted" : "delivered"), cargo.CargoId, ReceiptIdFor(ctx, spec));
            return Outcome.Ok(spec, r =>
            {
                r.Cargo = cargo;
                r.Mission = mission;
            });
        });

    public Task<CC10CommandResult> AbandonCargoAsync(IExecutionContext context, IGameApiClient apiClient, CargoRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Cargo, "AbandonCargo", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            var (cargo, mission) = FindCargo(s, request!.CargoId);
            if (cargo == null || mission == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (!IsOpen(cargo))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            cargo.Status = CargoStatus.Abandoned;
            cargo.TerminalReason = "abandoned";
            if (mission.Status == MissionStatus.Active)
            {
                mission.Status = MissionStatus.Abandoned;
            }

            RegenerateSpots(s, ctx.DayKey);
            var spec = new ReceiptSpec { Namespace = "cargo", EntityId = cargo.CargoId, AttemptId = "abandon" };
            Journal(s, ctx.NowMs, "cargo.abandoned", cargo.CargoId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.Cargo = cargo;
                r.Mission = mission;
            }));
        });
}
