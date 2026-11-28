using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed partial class CC10FrontierService
{
    // ------------------------------------------------------------------------------------------------ housekeeping

    /// <summary>Applies every time-driven transition to a working copy: UTC-day rollover (Gold ledger, mission counters,
    /// NPC spots), start-node discovery, and lazy expiry of stale missions/cargo/minigame sessions. Pure function of
    /// (state, server UTC): it is run at the top of every command and on every snapshot read, so the client can never
    /// observe or act on a stale-but-not-yet-expired entity.</summary>
    private void Housekeep(PlayerFrontierState s, long now)
    {
        string day = CC10Time.DayKey(now);
        if (s.Gold.DayKey != day)
        {
            s.Gold = new GoldLedgerState { DayKey = day };
        }

        if (s.DayCountKey != day)
        {
            s.DayCounts = new Dictionary<string, int>();
            s.DayCountKey = day;
        }

        foreach (var node in _rows.Nodes.Where(n => n.IsStart))
        {
            if (!s.DiscoveredNodes.ContainsKey(node.NodeId))
            {
                s.DiscoveredNodes[node.NodeId] = now;
            }

            // The server-assigned Home Outpost is always owned (§2.1) - never a client action.
            if (!s.OwnedNodes.ContainsKey(node.NodeId))
            {
                s.OwnedNodes[node.NodeId] = now;
            }
        }

        // PhaseUnlocked is irreversible (§8) - only ever advances, even if computed inputs were somehow to regress.
        var computedPhase = ComputePhase(s);
        if (computedPhase > s.MapPhase)
        {
            s.MapPhase = computedPhase;
        }

        foreach (var cargo in s.Cargo)
        {
            bool open = cargo.Status == CargoStatus.Accepted || cargo.Status == CargoStatus.Scouting || cargo.Status == CargoStatus.Active;
            if (open && now > cargo.ExpiresUtcMs)
            {
                cargo.Status = CargoStatus.Expired;
                cargo.TerminalReason = "expired";
                var linked = s.Missions.Find(m => m.MissionId == cargo.MissionId);
                if (linked != null && linked.Status == MissionStatus.Active)
                {
                    linked.Status = MissionStatus.Expired;
                }
            }
        }

        foreach (var mission in s.Missions)
        {
            // A Completed (verified) mission never expires - the reward can wait for a day the shared Gold cap allows.
            if (mission.Status == MissionStatus.Active && mission.CargoId == null && mission.ExpiresUtcMs > 0 && now > mission.ExpiresUtcMs)
            {
                mission.Status = MissionStatus.Expired;
            }
        }

        if (s.Minigame != null && s.Minigame.Status == MinigameStatus.Active && now > s.Minigame.ExpiresUtcMs)
        {
            s.Minigame.Status = MinigameStatus.Expired;
        }

        // Derived, never stored authority: recomputed from the current Tavern level on every command/read, exactly
        // like MapPhase above, so a level-up (or a reconnect after one) is reflected immediately without a separate
        // migration step.
        s.Tavern.ActiveMissionSlots = _rows.MaxActiveMissionsForLevel(s.Tavern.Level);

        RegenerateSpots(s, day);
    }

    /// <summary>NPC spots are deterministic per (mission row, UTC day, slot) and inherit their state from the bound mission
    /// row: they are mission sources, never independent faucets.</summary>
    private void RegenerateSpots(PlayerFrontierState s, string day)
    {
        if (s.SpotsDayKey != day)
        {
            s.Spots = new List<NpcSpotDto>();
            foreach (var row in _rows.Missions)
            {
                for (int slot = 0; slot < row.DailyLimit; slot++)
                {
                    var regionRow = _rows.Node(row.NodeId);
                    s.Spots.Add(new NpcSpotDto
                    {
                        // §3's deterministic formula: mapCatalogVersion + regionId + serverCycleKey + hotspotOrdinal.
                        // serverCycleKey = the UTC day the refresh cadence already keys on; ordinal = the row's own slot.
                        SpotId = CC10Hashing.Sha256Hex(string.Join("|", _rows.MapCatalogVersion, regionRow?.RegionId ?? row.NodeId, day, slot)).Substring(0, 24),
                        NodeId = row.NodeId,
                        MissionType = row.Type,
                        DayKey = day,
                        Slot = slot,
                    });
                }
            }

            s.SpotsDayKey = day;
        }

        foreach (var spot in s.Spots)
        {
            var bound = s.Missions.Find(m => m.SpotId == spot.SpotId);
            spot.BoundMissionId = bound?.MissionId;
            spot.Status = bound == null
                ? SpotStatus.Available
                : bound.Status switch
                {
                    MissionStatus.Active or MissionStatus.Completed => SpotStatus.Bound,
                    MissionStatus.Claimed => SpotStatus.Cleared,
                    _ => SpotStatus.Expired,
                };
        }
    }

    private static GoldLedgerDto GoldView(PlayerFrontierState s, CC10RowSet rows) => new()
    {
        DayKey = s.Gold.DayKey,
        Cc10Gold = s.Gold.Cc10Gold,
        ExpeditionGold = s.Gold.ExpeditionGold,
        Cap = rows.GoldCapPerUtcDay,
        Remaining = Math.Max(0, rows.GoldCapPerUtcDay - s.Gold.Cc10Gold - s.Gold.ExpeditionGold),
    };

    // ------------------------------------------------------------------------------------------------ snapshot

    /// <summary>Authoritative read of the caller's whole CC10 frontier state (all housekeeping applied, nothing written).</summary>
    public async Task<FrontierSnapshotResult> GetFrontierStateAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new FrontierSnapshotResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return Reject(result, CC10Errors.AuthenticationRequired);
        }

        long now = _clock.UtcNowMs;
        Stamp(result, now);
        var disable = await _disable.LoadAsync(context, apiClient);
        if (disable == null)
        {
            return Reject(result, CC10Errors.AuthorityUnavailable);
        }

        result.AuthorityGeneration = disable.Generation;
        result.DisabledSystems = disable.AllDisabled
            ? Enum.GetValues(typeof(CC10SystemId)).Cast<CC10SystemId>().ToList()
            : disable.Disabled.OrderBy(x => x).ToList();

        PlayerFrontierState state;
        try
        {
            state = await _store.LoadAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context));
        }
        catch (CC10StorageException exception)
        {
            return Reject(result, exception.ErrorCode);
        }

        long effectiveNow = Math.Max(now, state.LastServerUtcMs);
        Stamp(result, effectiveNow);
        var view = Clone(state);
        Housekeep(view, effectiveNow);

        result.StateVersion = state.StateVersion;
        result.Tavern = view.Tavern;
        result.Missions = view.Missions;
        string callerPseudonym = CC10Hashing.PlayerPseudonym(context.PlayerId!);
        result.YourDisplayId = callerPseudonym;
        result.Nodes = _rows.Nodes.Select(n => NodeView(view, n, callerPseudonym)).ToList();
        result.Spots = view.Spots;
        result.Research = view.Research;
        result.Cargo = view.Cargo;
        result.Minigame = view.Minigame;
        result.Gold = GoldView(view, _rows);
        result.Journal = view.Journal;
        result.Phase = view.MapPhase;
        result.Phases = _rows.PhaseUnlocks.Select(p => new PhaseDto
        {
            Phase = p.Phase,
            Unlocked = view.MapPhase >= p.Phase,
            RequiredTavernLevel = p.RequiredTavernLevel,
            RequiredCampaignChapter = p.RequiredCampaignChapter,
        }).ToList();
        result.ThreatBands = _rows.ThreatBands.Select(ThreatBandView).ToList();
        result.TavernCatalog = _rows.TavernSteps.Select(step => new TavernLevelRowDto
        {
            FromLevel = step.FromLevel,
            ToLevel = step.FromLevel + 1,
            GoldCost = step.Gold,
            MaterialsCost = step.Materials,
            DurationMs = step.DurationMs,
        }).ToList();
        result.NpcPools = _rows.NpcPools.Select(NpcPoolView).ToList();
        result.Success = true;
        return result;
    }

    /// <summary>Server-computed World Map phase (§1). Tavern level is real CC10-owned state; Campaign-chapter
    /// completion is a client-reported, monotonic, set-once-per-chapter fact (see WorldMap.cs header) - the ONLY input
    /// here that is not fully independently server-verified, because true Campaign progress lives in Unity
    /// Save/PlayerProfile, which this module must not touch. Flagged as an open integration point, not guessed past.</summary>
    private MapPhase ComputePhase(PlayerFrontierState s)
    {
        MapPhase highest = MapPhase.HomeOutpost;
        foreach (var row in _rows.PhaseUnlocks.OrderBy(p => p.Phase))
        {
            bool tavernOk = s.Tavern.Level >= row.RequiredTavernLevel;
            bool campaignOk = row.RequiredCampaignChapter == 0 || s.CampaignChaptersReported.Contains(row.RequiredCampaignChapter);
            if (tavernOk && campaignOk)
            {
                highest = row.Phase;
            }
        }

        return highest;
    }

    private static ThreatBandDto ThreatBandView(ThreatBandRow row) => new()
    {
        Phase = row.Phase,
        BandName = row.BandName,
        HpMultiplier = row.HpMultiplier,
        DamageMultiplier = row.DamageMultiplier,
        RewardMultiplier = row.RewardMultiplier,
        AiDifficultyTier = row.AiDifficultyTier,
    };

    private static NpcPoolDto NpcPoolView(NpcPoolRow row) => new()
    {
        PoolName = row.PoolName,
        Band = row.Band,
        EncounterType = row.EncounterType,
        Archetype = row.Archetype,
        LaneFront = row.LaneFront,
        LaneMiddle = row.LaneMiddle,
        LaneBack = row.LaneBack,
    };

    private MapNodeDto NodeView(PlayerFrontierState s, MapNodeRow row, string callerPseudonym)
    {
        bool phaseUnlocked = s.MapPhase >= row.Phase;
        bool owned = s.OwnedNodes.ContainsKey(row.NodeId);
        bool adjacentToOwned = row.Neighbors.Any(n => s.OwnedNodes.ContainsKey(n));
        return new MapNodeDto
        {
            NodeId = row.NodeId,
            RegionId = row.RegionId,
            Phase = row.Phase,
            EncounterBand = row.EncounterBand,
            IsContestDistrict = row.IsContestDistrict,
            Neighbors = row.Neighbors.ToList(),
            Discovered = s.DiscoveredNodes.ContainsKey(row.NodeId),
            DiscoveredUtcMs = s.DiscoveredNodes.TryGetValue(row.NodeId, out long t) ? t : 0,
            PhaseUnlocked = phaseUnlocked,
            Available = owned || (phaseUnlocked && (row.IsStart || adjacentToOwned)),
            Owned = owned,
            OwnedUtcMs = s.OwnedNodes.TryGetValue(row.NodeId, out long ownedAt) ? ownedAt : 0,
            Expanded = s.ExpandedNodes.Contains(row.NodeId),
            LayoutX = row.LayoutX,
            LayoutY = row.LayoutY,
            // Privacy-safe by construction: the ONLY occupant identity this beta can ever expose is the caller's
            // own (see MapNodeDto.OccupantDisplayId's own doc comment for why - no cross-player occupancy board
            // exists). Never another player's id, pseudonym, or any derived identifier.
            OccupantDisplayId = owned ? callerPseudonym : null,
        };
    }

    // ------------------------------------------------------------------------------------------------ tavern

    /// <summary>Starts the next Tavern project (1-10 track). Costs are settlement instructions in the receipt (debits);
    /// project rows are INCLUDED in the 5,400 Gold + 5,400 Materials total, never additional.</summary>
    public Task<CC10CommandResult> StartTavernUpgradeAsync(IExecutionContext context, IGameApiClient apiClient, CC10Request? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Tavern, "StartTavernUpgrade", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            if (s.Tavern.ActiveProject != null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.ProjectActive));
            }

            int from = s.Tavern.Level;
            var step = ctx.Rows.TavernStep(from);
            if (from >= ctx.Rows.TavernMaxLevel || step == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.TavernMaxLevel));
            }

            var spec = new ReceiptSpec
            {
                Namespace = "tavern",
                EntityId = $"level-{from}-to-{from + 1}",
                AttemptId = "start",
                RewardContract = "TavernProject",
                GoldDebit = step.Gold,
                MaterialsDebit = step.Materials,
            };
            s.Tavern.ActiveProject = new TavernProjectDto
            {
                FromLevel = from,
                ToLevel = from + 1,
                StartedUtcMs = ctx.NowMs,
                ReadyUtcMs = ctx.NowMs + step.DurationMs,
                GoldCost = step.Gold,
                MaterialsCost = step.Materials,
                ReceiptId = ReceiptIdFor(ctx, spec),
            };
            Journal(s, ctx.NowMs, "tavern.started", spec.EntityId, s.Tavern.ActiveProject.ReceiptId);
            return Task.FromResult(Outcome.Ok(spec, r => r.Tavern = s.Tavern));
        });

    public Task<CC10CommandResult> CompleteTavernUpgradeAsync(IExecutionContext context, IGameApiClient apiClient, CC10Request? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Tavern, "CompleteTavernUpgrade", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            var project = s.Tavern.ActiveProject;
            if (project == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (ctx.NowMs < project.ReadyUtcMs)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NotReady));
            }

            var spec = new ReceiptSpec { Namespace = "tavern", EntityId = $"level-{project.ToLevel}", AttemptId = "complete" };
            s.Tavern.Level = project.ToLevel;
            s.Tavern.ActiveProject = null;
            Journal(s, ctx.NowMs, "tavern.completed", spec.EntityId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Tavern = s.Tavern));
        });

    // ------------------------------------------------------------------------------------------------ shared 900 Gold cap

    /// <summary>The client's existing Empire Expedition transaction grants Gold locally (PlayerProfile is frozen). This
    /// records that use of the SHARED daily cap so CC10 cannot pay Gold on top of it. It is advisory and monotonic: a
    /// report can only consume cap, never raise it. Reports are clamped to the cap and to one clear (300 + 10% guild bonus).</summary>
    public Task<CC10CommandResult> ReportExpeditionGoldAsync(IExecutionContext context, IGameApiClient apiClient, ExpeditionGoldReportRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Missions, "ReportExpeditionGold", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            int gold = request!.Gold;
            if (gold <= 0 || gold > ctx.Rows.MaxExpeditionGoldPerReport)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidRequest));
            }

            int remaining = Math.Max(0, ctx.Rows.GoldCapPerUtcDay - s.Gold.Cc10Gold - s.Gold.ExpeditionGold);
            int accepted = Math.Min(gold, remaining);
            if (accepted <= 0)
            {
                return Task.FromResult(Outcome.Unchanged(r =>
                {
                    r.AcceptedGold = 0;
                    r.Gold = GoldView(s, ctx.Rows);
                }));
            }

            s.Gold.ExpeditionGold += accepted;
            var spec = new ReceiptSpec
            {
                Namespace = "expeditionGold",
                EntityId = ctx.DayKey,
                AttemptId = request.RequestId!,
                RewardContract = "EmpireExpeditionGoldReport",
            };
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.AcceptedGold = accepted;
                r.Gold = GoldView(s, ctx.Rows);
            }));
        });

    // ------------------------------------------------------------------------------------------------ world map

    /// <summary>Deterministic node discovery. Travel costs 0 and grants 0 in beta: a node is discovered from a discovered
    /// neighbour and nothing else changes.</summary>
    public Task<CC10CommandResult> DiscoverNodeAsync(IExecutionContext context, IGameApiClient apiClient, NodeRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "DiscoverNode", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            string? nodeId = request!.NodeId;
            var row = IsSafeId(nodeId) ? ctx.Rows.Node(nodeId!) : null;
            if (row == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var spec = new ReceiptSpec { Namespace = "map", EntityId = row.NodeId, AttemptId = "discover" };
            if (s.DiscoveredNodes.ContainsKey(row.NodeId))
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            if (!row.Neighbors.Any(n => s.DiscoveredNodes.ContainsKey(n)))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.PrerequisiteNotMet));
            }

            s.DiscoveredNodes[row.NodeId] = ctx.NowMs;
            Journal(s, ctx.NowMs, "map.discovered", row.NodeId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Node = NodeView(s, row, ctx.Pseudonym)));
        });

    private static string ReceiptIdFor<TDoc>(CommandCtx<TDoc> ctx, ReceiptSpec spec) where TDoc : FrontierDocBase =>
        "r_" + CC10Hashing.Sha256Hex(ctx.PlayerId + "|" + ctx.DocKey + "|" + spec.Key).Substring(0, 32);
}
