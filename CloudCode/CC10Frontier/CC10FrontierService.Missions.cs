using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed partial class CC10FrontierService
{
    // ------------------------------------------------------------------------------------------------ assignment

    /// <summary>Assigns a mission from a deterministic NPC spot. Stamina (10) is consumed HERE and only here: it leaves as a
    /// receipt debit. Enforces the Tavern unlock, the bound world-map node, the per-UTC-day limit and the refresh spacing
    /// from the locked mission rows. A Vein Convoy also opens its temporary cargo custody record.</summary>
    public Task<CC10CommandResult> AssignMissionAsync(IExecutionContext context, IGameApiClient apiClient, AssignMissionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Missions, "AssignMission", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            if (s.TamperStrikes >= ctx.Rows.MaxTamperStrikes)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.TamperLocked));
            }

            if (!Enum.IsDefined(typeof(MissionType), request!.MissionType) || !CC10Hashing.IsHex64(request.DeckSnapshotHash))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidRequest));
            }

            var row = ctx.Rows.MissionFor(request.MissionType);
            if (s.Tavern.Level < row.UnlockTavernLevel)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.MissionLocked));
            }

            if (!s.DiscoveredNodes.ContainsKey(row.NodeId))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NodeUndiscovered));
            }

            string typeKey = row.Type.ToString();
            if (s.Missions.Any(m => m.Type == row.Type && (m.Status == MissionStatus.Active || m.Status == MissionStatus.Completed)))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.MissionActive));
            }

            // Packet §5's per-level active-mission slot cap - checked inside this same atomic CAS commit, so a
            // two-client race can never both squeeze a mission past the limit (the loser's whole commit fails and
            // retries against the winner's fresh Active count, exactly like every other Assign guard here).
            int activeCount = s.Missions.Count(m => m.Status == MissionStatus.Active);
            if (activeCount >= ctx.Rows.MaxActiveMissionsForLevel(s.Tavern.Level))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.MissionSlotsFull));
            }

            s.DayCounts.TryGetValue(typeKey, out int usedToday);
            if (usedToday >= row.DailyLimit)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.DailyLimitReached));
            }

            if (s.LastAssignedUtcMs.TryGetValue(typeKey, out long lastAssigned) && ctx.NowMs < lastAssigned + row.RefreshMs)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.RefreshNotReady));
            }

            NpcSpotDto? spot = string.IsNullOrEmpty(request.SpotId)
                ? s.Spots.FirstOrDefault(x => x.MissionType == row.Type && x.Status == SpotStatus.Available)
                : s.Spots.FirstOrDefault(x => x.SpotId == request.SpotId && x.MissionType == row.Type && x.Status == SpotStatus.Available);
            if (spot == null)
            {
                return Task.FromResult(Outcome.Fail(string.IsNullOrEmpty(request.SpotId) ? CC10Errors.DailyLimitReached : CC10Errors.UnknownEntity));
            }

            long seq = s.NextMissionSeq++;
            string missionId = $"m-{seq}";
            bool convoy = row.Type == MissionType.VeinConvoy;
            var band = ctx.Rows.Node(row.NodeId)?.Phase ?? MapPhase.HomeOutpost;
            string encounterSeed = CC10Hashing.Seed(ctx.PlayerId, missionId, 1, ctx.NowMs);
            var mission = new MissionDto
            {
                MissionId = missionId,
                Type = row.Type,
                Status = MissionStatus.Active,
                SpotId = spot.SpotId,
                NodeId = row.NodeId,
                AssignedUtcMs = ctx.NowMs,
                ReadyUtcMs = convoy ? 0 : ctx.NowMs + row.DurationMs,
                ExpiresUtcMs = convoy ? 0 : ctx.NowMs + row.DurationMs + ctx.Rows.MissionExpiryAfterReadyMs,
                EncounterId = "enc-" + missionId,
                EncounterSeed = encounterSeed,
                DeckSnapshotHash = request.DeckSnapshotHash!.ToLowerInvariant(),
                ThreatBand = ThreatBandView(ctx.Rows.ThreatBandFor(band)),
                NpcPool = NpcPoolView(ctx.Rows.NpcPoolFor(band, encounterSeed)),
            };
            s.Missions.Add(mission);
            s.DayCounts[typeKey] = usedToday + 1;
            s.LastAssignedUtcMs[typeKey] = ctx.NowMs;

            CargoDto? cargo = null;
            if (convoy)
            {
                cargo = OpenCargo(s, mission, row, ctx);
                mission.CargoId = cargo.CargoId;
            }

            RegenerateSpots(s, ctx.DayKey);
            var spec = new ReceiptSpec
            {
                Namespace = "mission",
                EntityId = missionId,
                AttemptId = "assign",
                RewardContract = "MissionAssignment",
                StaminaDebit = row.StaminaCost,
            };
            Journal(s, ctx.NowMs, "mission.assigned", missionId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.Mission = mission;
                r.Cargo = cargo;
            }));
        });

    // ------------------------------------------------------------------------------------------------ verified result

    /// <summary>Submits the frozen-MatchResult attestation for a Patrol / Relic Rescue mission. Client result data is
    /// advisory: the server checks the binding (mission, encounter, server-issued seed, deck snapshot, ruleset), attempt
    /// uniqueness and the ready time, then asks the verifier. Tampering earns a strike (persisted); three strikes lock the
    /// account's CC10 mission/cargo settlement. Nothing is rewarded here - Victory only makes the mission claimable.</summary>
    public Task<CC10CommandResult> SubmitMissionResultAsync(IExecutionContext context, IGameApiClient apiClient, MissionResultRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Missions, "SubmitMissionResult", request, async ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            if (s.TamperStrikes >= ctx.Rows.MaxTamperStrikes)
            {
                return Outcome.Fail(CC10Errors.TamperLocked);
            }

            var mission = IsSafeId(request!.MissionId) ? s.Missions.Find(m => m.MissionId == request.MissionId) : null;
            if (mission == null)
            {
                return Outcome.Fail(CC10Errors.UnknownEntity);
            }

            if (mission.Type == MissionType.VeinConvoy || mission.Status != MissionStatus.Active)
            {
                return Outcome.Fail(CC10Errors.InvalidState);
            }

            if (ctx.NowMs < mission.ReadyUtcMs)
            {
                return Outcome.Fail(CC10Errors.NotReady);
            }

            if (request.Attestation == null)
            {
                return Outcome.Fail(CC10Errors.InvalidRequest);
            }

            var attestation = request.Attestation;
            var rejection = await CheckAttestationAsync(ctx, s, attestation, mission.MissionId, mission.EncounterId, mission.EncounterSeed, mission.DeckSnapshotHash);
            if (rejection != null)
            {
                return rejection;
            }

            mission.BattleAttemptId = attestation.BattleAttemptId;
            mission.Outcome = attestation.Outcome;
            mission.Status = attestation.Outcome == BattleOutcome.Victory ? MissionStatus.Completed : MissionStatus.Failed;
            BurnAttempt(s, attestation.BattleAttemptId!);
            RegenerateSpots(s, ctx.DayKey);
            var spec = new ReceiptSpec
            {
                Namespace = "mission",
                EntityId = mission.MissionId,
                AttemptId = attestation.BattleAttemptId!,
                RewardContract = "BattleAttestation",
            };
            Journal(s, ctx.NowMs, "mission." + (mission.Status == MissionStatus.Completed ? "victory" : "loss"), mission.MissionId, ReceiptIdFor(ctx, spec));
            return Outcome.Ok(spec, r => r.Mission = mission);
        });

    /// <summary>Shared attestation gate for missions and cargo encounters. Returns null when the attestation is Valid and
    /// binds exactly to the server-issued entity; otherwise the rejecting Outcome (structural/verifier tamper = a
    /// persisted strike; an unavailable verifier = a plain rejection that changes nothing).</summary>
    private async Task<Outcome?> CheckAttestationAsync(
        CommandCtx<PlayerFrontierState> ctx,
        PlayerFrontierState s,
        BattleAttestation attestation,
        string missionId,
        string encounterId,
        string encounterSeed,
        string deckSnapshotHash)
    {
        if (!IsSafeId(attestation.BattleAttemptId))
        {
            return Strike(ctx, s, missionId);
        }

        if (s.UsedBattleAttemptIds.Contains(attestation.BattleAttemptId!))
        {
            return Outcome.Fail(CC10Errors.AttemptAlreadyUsed);
        }

        bool bound =
            string.Equals(attestation.MissionId, missionId, StringComparison.Ordinal)
            && string.Equals(attestation.EncounterId, encounterId, StringComparison.Ordinal)
            && string.Equals(attestation.EncounterSeed, encounterSeed, StringComparison.Ordinal)
            && string.Equals(attestation.DeckSnapshotHash, deckSnapshotHash, StringComparison.OrdinalIgnoreCase)
            && string.Equals(attestation.RulesetVersion, ctx.Rows.RulesetVersion, StringComparison.Ordinal)
            && CC10Hashing.IsHex64(attestation.MatchResultHash)
            && CC10Hashing.IsHex64(attestation.ReplayTranscriptHash)
            && Enum.IsDefined(typeof(BattleOutcome), attestation.Outcome);
        if (!bound)
        {
            return Strike(ctx, s, missionId);
        }

        AttestationVerdict verdict = await _attestation.VerifyAsync(ctx.Context, ctx.Api, attestation, ctx.Rows.RulesetVersion);
        return verdict switch
        {
            AttestationVerdict.Valid => null,
            AttestationVerdict.Invalid => Strike(ctx, s, missionId),
            _ => Outcome.Fail(CC10Errors.AttestationUnverified),
        };
    }

    private Outcome Strike(CommandCtx<PlayerFrontierState> ctx, PlayerFrontierState s, string entityId)
    {
        s.TamperStrikes++;
        var spec = new ReceiptSpec
        {
            Namespace = "anticheat",
            EntityId = entityId,
            AttemptId = "strike-" + s.TamperStrikes,
            RewardContract = "none",
        };
        Journal(s, ctx.NowMs, "anticheat.strike", entityId, ReceiptIdFor(ctx, spec));
        return Outcome.CommitFail(CC10Errors.AttestationInvalid, spec);
    }

    private static void BurnAttempt(PlayerFrontierState s, string battleAttemptId)
    {
        s.UsedBattleAttemptIds.Add(battleAttemptId);
        if (s.UsedBattleAttemptIds.Count > PlayerFrontierState.MaxUsedAttempts)
        {
            s.UsedBattleAttemptIds.RemoveRange(0, s.UsedBattleAttemptIds.Count - PlayerFrontierState.MaxUsedAttempts);
        }
    }

    // ------------------------------------------------------------------------------------------------ claim / abandon

    /// <summary>Claims a Completed mission (or a Delivered Vein Convoy) with ONE atomic commit: the complete reward (300 Gold
    /// + 200 Materials, existing Empire Expedition contract) is validated against the shared 900 Gold UTC-day cap BEFORE any
    /// mutation, and a claim that would cross the cap is rejected whole - no partial settlement. Duplicate claims replay the
    /// original receipt (same requestId) or return ALREADY_COMMITTED (different requestId).</summary>
    public Task<CC10CommandResult> ClaimMissionAsync(IExecutionContext context, IGameApiClient apiClient, MissionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Missions, "ClaimMission", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            if (s.TamperStrikes >= ctx.Rows.MaxTamperStrikes)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.TamperLocked));
            }

            var mission = IsSafeId(request!.MissionId) ? s.Missions.Find(m => m.MissionId == request.MissionId) : null;
            if (mission == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var row = ctx.Rows.MissionFor(mission.Type);
            var spec = new ReceiptSpec
            {
                Namespace = "mission",
                EntityId = mission.MissionId,
                AttemptId = "claim",
                RewardContract = "EmpireExpeditionClear",
                GoldCredit = row.Gold,
                MaterialsCredit = row.Materials,
            };
            if (mission.Status == MissionStatus.Claimed)
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            if (mission.Status != MissionStatus.Completed)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (s.Gold.Cc10Gold + s.Gold.ExpeditionGold + row.Gold > ctx.Rows.GoldCapPerUtcDay)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.GoldCapExceeded));
            }

            s.Gold.Cc10Gold += row.Gold;
            mission.Status = MissionStatus.Claimed;
            mission.ClaimReceiptId = ReceiptIdFor(ctx, spec);
            CargoDto? cargo = mission.CargoId == null ? null : s.Cargo.Find(c => c.CargoId == mission.CargoId);
            if (cargo != null)
            {
                cargo.Status = CargoStatus.Claimed;
                cargo.ClaimReceiptId = mission.ClaimReceiptId;
            }

            RegenerateSpots(s, ctx.DayKey);
            EmitRankingEvent(s, RankingScope.Individual, "mission.claimed", ctx.Pseudonym, spec.Key, ctx.NowMs);
            Journal(s, ctx.NowMs, "mission.claimed", mission.MissionId, mission.ClaimReceiptId);
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.Mission = mission;
                r.Cargo = cargo;
                r.Gold = GoldView(s, ctx.Rows);
            }));
        });

    public Task<CC10CommandResult> AbandonMissionAsync(IExecutionContext context, IGameApiClient apiClient, MissionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Missions, "AbandonMission", request, ctx =>
        {
            var s = ctx.Doc;
            Housekeep(s, ctx.NowMs);
            var mission = IsSafeId(request!.MissionId) ? s.Missions.Find(m => m.MissionId == request.MissionId) : null;
            if (mission == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (mission.Status != MissionStatus.Active)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            mission.Status = MissionStatus.Abandoned;
            CargoDto? cargo = mission.CargoId == null ? null : s.Cargo.Find(c => c.CargoId == mission.CargoId);
            if (cargo != null && IsOpen(cargo))
            {
                cargo.Status = CargoStatus.Abandoned;
                cargo.TerminalReason = "abandoned";
            }

            RegenerateSpots(s, ctx.DayKey);
            var spec = new ReceiptSpec { Namespace = "mission", EntityId = mission.MissionId, AttemptId = "abandon" };
            Journal(s, ctx.NowMs, "mission.abandoned", mission.MissionId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r =>
            {
                r.Mission = mission;
                r.Cargo = cargo;
            }));
        });

    private static bool IsOpen(CargoDto cargo) =>
        cargo.Status == CargoStatus.Accepted || cargo.Status == CargoStatus.Scouting || cargo.Status == CargoStatus.Active;
}
