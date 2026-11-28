using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed partial class CC10FrontierService
{
    // Individual research lives on the player document; guild research lives on the guild document (its window/CAS is
    // shared by every member). A row with Approved=false costs 0/effects 0 (never a client-defined value) but is still a
    // real, tracked node - only the economy is neutral until BS/MS approve it.

    public Task<CC10CommandResult> StartResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.IndividualResearch, "StartResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var row = IsSafeId(request!.NodeId) ? ctx.Rows.ResearchNode(request.NodeId!, ResearchScope.Individual) : null;
            if (row == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (s.Research.Any(r => r.NodeId == row.NodeId))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (!row.Prerequisites.All(p => s.Research.Any(r => r.NodeId == p && r.Status == ResearchStatus.Completed)))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.PrerequisiteNotMet));
            }

            if (row.RequiredTavernLevel > 0 && s.Tavern.Level < row.RequiredTavernLevel)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.PrerequisiteNotMet));
            }

            if (row.RequiredPhase.HasValue && s.MapPhase < row.RequiredPhase.Value)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.PhaseLocked));
            }

            s.ResearchAttempts.TryGetValue(row.NodeId, out int attempt);
            s.ResearchAttempts[row.NodeId] = attempt + 1;
            var node = new ResearchDto
            {
                NodeId = row.NodeId,
                Scope = ResearchScope.Individual,
                Status = ResearchStatus.InProgress,
                StartedUtcMs = ctx.NowMs,
                ReadyUtcMs = ctx.NowMs + row.DurationMs,
            };
            s.Research.Add(node);
            var spec = new ReceiptSpec
            {
                Namespace = "research",
                EntityId = row.NodeId,
                AttemptId = (attempt + 1).ToString(),
                RewardContract = row.Approved ? "ResearchStart" : "none",
                GoldDebit = row.Gold,
                MaterialsDebit = row.Materials,
            };
            Journal(s, ctx.NowMs, "research.started", row.NodeId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Research = node));
        });

    public Task<CC10CommandResult> CompleteResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.IndividualResearch, "CompleteResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var node = IsSafeId(request!.NodeId) ? s.Research.Find(r => r.NodeId == request.NodeId) : null;
            if (node == null || node.Status != ResearchStatus.InProgress)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (ctx.NowMs < node.ReadyUtcMs)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NotReady));
            }

            node.Status = ResearchStatus.Completed;
            node.CompletedUtcMs = ctx.NowMs;
            s.ResearchAttempts.TryGetValue(node.NodeId, out int attempt);
            var spec = new ReceiptSpec { Namespace = "research", EntityId = node.NodeId, AttemptId = attempt.ToString() + "-complete" };
            EmitRankingEvent(s, RankingScope.Individual, "research.completed", ctx.Pseudonym, spec.Key, ctx.NowMs);
            Journal(s, ctx.NowMs, "research.completed", node.NodeId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Research = node));
        });

    public Task<CC10CommandResult> CancelResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.IndividualResearch, "CancelResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var node = IsSafeId(request!.NodeId) ? s.Research.Find(r => r.NodeId == request.NodeId) : null;
            if (node == null || node.Status != ResearchStatus.InProgress)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            var row = ctx.Rows.ResearchNode(node.NodeId, ResearchScope.Individual)!;
            s.Research.Remove(node);
            s.ResearchAttempts.TryGetValue(node.NodeId, out int attempt);
            // BS packet §8: "cancellation is allowed before Completing, with reserved costs restored" - the atomic
            // charge at Start is a RESERVATION, not a forfeit; Cancel credits it back in full via the receipt.
            var spec = new ReceiptSpec
            {
                Namespace = "research",
                EntityId = node.NodeId,
                AttemptId = attempt.ToString() + "-cancel",
                RewardContract = row.Approved ? "ResearchCancelRefund" : "none",
                GoldCredit = row.Gold,
                MaterialsCredit = row.Materials,
            };
            Journal(s, ctx.NowMs, "research.cancelled", node.NodeId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec));
        });

    /// <summary>Guild counterpart of CancelResearchAsync - same reservation-restore contract, from the guild ledger.</summary>
    public Task<CC10CommandResult> CancelGuildResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<GuildFrontierState>(context, apiClient, GuildDoc(request?.GuildId ?? string.Empty), CC10SystemId.GuildResearch, "CancelGuildResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var member = RequireMember(s, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return Task.FromResult(member);
            }

            var node = IsSafeId(request!.NodeId) ? s.Research.Find(r => r.NodeId == request.NodeId) : null;
            if (node == null || node.Status != ResearchStatus.InProgress)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            var row = ctx.Rows.ResearchNode(node.NodeId, ResearchScope.Guild)!;
            s.Research.Remove(node);
            s.ResearchAttempts.TryGetValue(node.NodeId, out int attempt);
            var spec = new ReceiptSpec
            {
                Namespace = "guildResearch",
                EntityId = node.NodeId,
                AttemptId = "cancel-" + (attempt - 1),
                RewardContract = row.Approved ? "GuildResearchCancelRefund" : "none",
                GoldCredit = row.Gold,
                MaterialsCredit = row.Materials,
            };
            return Task.FromResult(Outcome.Ok(spec, r => r.ProjectedEvents = 0));
        });

    // ------------------------------------------------------------------------------------------------ guild research/territory

    /// <summary>Installs a verified guild membership snapshot before any guild command (authority: signed snapshot, epoch,
    /// expiry). Membership is verified by the platform signer and stored as PSEUDONYMS only.</summary>
    public Task<CC10CommandResult> InstallGuildMembershipAsync(IExecutionContext context, IGameApiClient apiClient, string guildId, InstallMembershipRequest? request) =>
        RunAsync<GuildFrontierState>(context, apiClient, GuildDoc(guildId), CC10SystemId.GuildTerritory, "InstallGuildMembership", request, async ctx =>
        {
            var s = ctx.Doc;
            var snapshot = request!.Snapshot;
            if (snapshot == null || !string.Equals(snapshot.GuildId, guildId, StringComparison.Ordinal) || snapshot.MemberPlayerIds.Count == 0)
            {
                return Outcome.Fail(CC10Errors.MembershipInvalid);
            }

            if (ctx.NowMs > snapshot.ExpiresUtcMs)
            {
                return Outcome.Fail(CC10Errors.MembershipInvalid);
            }

            string payload = string.Join("|", snapshot.GuildId, snapshot.Epoch, snapshot.IssuedUtcMs, snapshot.ExpiresUtcMs, string.Join(",", snapshot.MemberPlayerIds));
            bool verified = await _signer.VerifyAsync(ctx.Context, ctx.Api, "membership", payload, snapshot.Signature ?? string.Empty);
            if (!verified)
            {
                return Outcome.Fail(CC10Errors.MembershipInvalid);
            }

            if (snapshot.Epoch <= s.MembershipEpoch)
            {
                return Outcome.Fail(CC10Errors.MembershipInvalid);
            }

            s.MembershipEpoch = snapshot.Epoch;
            s.MembershipExpiresUtcMs = snapshot.ExpiresUtcMs;
            s.MemberPseudonyms = snapshot.MemberPlayerIds.Select(CC10Hashing.PlayerPseudonym).Distinct().ToList();
            s.GuildPseudonym = CC10Hashing.GuildPseudonym(guildId);
            var spec = new ReceiptSpec { Namespace = "guildMembership", EntityId = guildId, AttemptId = snapshot.Epoch.ToString() };
            return Outcome.Ok(spec, r => r.ProjectedEvents = s.MemberPseudonyms.Count);
        });

    private static Outcome? RequireMember(GuildFrontierState s, string pseudonym, long nowMs)
    {
        if (nowMs > s.MembershipExpiresUtcMs || !s.MemberPseudonyms.Contains(pseudonym))
        {
            return Outcome.Fail(CC10Errors.NotAMember);
        }

        return null;
    }

    public Task<CC10CommandResult> StartGuildResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<GuildFrontierState>(context, apiClient, GuildDoc(request?.GuildId ?? string.Empty), CC10SystemId.GuildResearch, "StartGuildResearch", request, async ctx =>
        {
            var s = ctx.Doc;
            var member = RequireMember(s, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return member;
            }

            var row = IsSafeId(request!.NodeId) ? ctx.Rows.ResearchNode(request.NodeId!, ResearchScope.Guild) : null;
            if (row == null)
            {
                return Outcome.Fail(CC10Errors.UnknownEntity);
            }

            if (s.Research.Any(r => r.NodeId == row.NodeId))
            {
                return Outcome.Fail(CC10Errors.InvalidState);
            }

            if (!row.Prerequisites.All(p => s.Research.Any(r => r.NodeId == p && r.Status == ResearchStatus.Completed)))
            {
                return Outcome.Fail(CC10Errors.PrerequisiteNotMet);
            }

            if (row.RequiredPlayerPhase.HasValue)
            {
                var player = await _store.LoadAsync<PlayerFrontierState>(ctx.Context, ctx.Api, PlayerDoc(ctx.Context));
                if (player.MapPhase < row.RequiredPlayerPhase.Value)
                {
                    return Outcome.Fail(CC10Errors.PhaseLocked);
                }
            }

            if (row.RequiresTopThreeGuild)
            {
                if (!IsSafeId(request.SeasonId))
                {
                    return Outcome.Fail(CC10Errors.InvalidRequest);
                }

                var seasons = await _store.LoadAsync<RankingSeasonState>(ctx.Context, ctx.Api, SeasonDocId);
                var season = seasons.Seasons.Find(x => x.SeasonId == request.SeasonId);
                if (season == null || !IsTopThreeGuild(season, s.GuildPseudonym))
                {
                    return Outcome.Fail(CC10Errors.NotEligible);
                }
            }

            var node = new ResearchDto { NodeId = row.NodeId, Scope = ResearchScope.Guild, Status = ResearchStatus.InProgress, StartedUtcMs = ctx.NowMs, ReadyUtcMs = ctx.NowMs + row.DurationMs };
            s.Research.Add(node);
            s.ResearchAttempts.TryGetValue(row.NodeId, out int attempt);
            s.ResearchAttempts[row.NodeId] = attempt + 1;
            var spec = new ReceiptSpec { Namespace = "guildResearch", EntityId = row.NodeId, AttemptId = "start-" + attempt, RewardContract = row.Approved ? "GuildResearchStart" : "none", GoldDebit = row.Gold, MaterialsDebit = row.Materials };
            return Outcome.Ok(spec, r => r.Research = node);
        });

    /// <summary>Member contribution toward a guild research node's required points; one contribution per member per node
    /// (not per window - a research node is one-shot, unlike territory's recurring window).</summary>
    public Task<CC10CommandResult> ContributeGuildResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<GuildFrontierState>(context, apiClient, GuildDoc(request?.GuildId ?? string.Empty), CC10SystemId.GuildResearch, "ContributeGuildResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var member = RequireMember(s, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return Task.FromResult(member);
            }

            var node = IsSafeId(request!.NodeId) ? s.Research.Find(r => r.NodeId == request.NodeId) : null;
            if (node == null || node.Status != ResearchStatus.InProgress)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            var spec = new ReceiptSpec { Namespace = "guildResearchContribution", EntityId = node.NodeId, AttemptId = ctx.Pseudonym };
            if (node.Contributions.ContainsKey(ctx.Pseudonym))
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            var row = ctx.Rows.ResearchNode(node.NodeId, ResearchScope.Guild)!;
            node.Contributions[ctx.Pseudonym] = 1;
            if (row.RequiredContributionPoints > 0 && node.Contributions.Count >= row.RequiredContributionPoints && node.Status == ResearchStatus.InProgress && ctx.NowMs >= node.ReadyUtcMs)
            {
                node.Status = ResearchStatus.Completed;
                node.CompletedUtcMs = ctx.NowMs;
            }

            return Task.FromResult(Outcome.Ok(spec, r => r.Research = node));
        });

    public Task<CC10CommandResult> CompleteGuildResearchAsync(IExecutionContext context, IGameApiClient apiClient, ResearchRequest? request) =>
        RunAsync<GuildFrontierState>(context, apiClient, GuildDoc(request?.GuildId ?? string.Empty), CC10SystemId.GuildResearch, "CompleteGuildResearch", request, ctx =>
        {
            var s = ctx.Doc;
            var member = RequireMember(s, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return Task.FromResult(member);
            }

            var node = IsSafeId(request!.NodeId) ? s.Research.Find(r => r.NodeId == request.NodeId) : null;
            if (node == null || node.Status != ResearchStatus.InProgress)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            var row = ctx.Rows.ResearchNode(node.NodeId, ResearchScope.Guild)!;
            if (ctx.NowMs < node.ReadyUtcMs || node.Contributions.Count < row.RequiredContributionPoints)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NotReady));
            }

            node.Status = ResearchStatus.Completed;
            node.CompletedUtcMs = ctx.NowMs;
            var spec = new ReceiptSpec { Namespace = "guildResearch", EntityId = node.NodeId, AttemptId = "complete" };
            EmitRankingEvent(s, RankingScope.Guild, "guildResearch.completed", s.GuildPseudonym, spec.Key, ctx.NowMs);
            return Task.FromResult(Outcome.Ok(spec, r => r.Research = node));
        });

    // ------------------------------------------------------------------------------------------------ guild territory

    /// <summary>Contributes to a UTC-windowed territory contest. Territory ownership is CROSS-GUILD contested state, so
    /// it lives on the one shared board document (never per-guild) - that is what makes "first valid CAS wins" mean
    /// anything between two different guilds. Membership is verified by a read-only load of the caller's own guild
    /// document before touching the board. No client PvP - contribution is a server-verified command, and there is no
    /// unsourced reward (0/0 unless an approved territory reward row exists, per authority).</summary>
    public Task<CC10CommandResult> ContributeTerritoryAsync(IExecutionContext context, IGameApiClient apiClient, GuildRequest? request) =>
        RunAsync<TerritoryBoardState>(context, apiClient, BoardDocId, CC10SystemId.GuildTerritory, "ContributeTerritory", request, async ctx =>
        {
            if (!IsSafeId(request!.GuildId))
            {
                return Outcome.Fail(CC10Errors.InvalidRequest);
            }

            var guild = await _store.LoadAsync<GuildFrontierState>(ctx.Context, ctx.Api, GuildDoc(request.GuildId!));
            var member = RequireMember(guild, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return member;
            }

            if (!IsSafeId(request.TerritoryId) || !ctx.Rows.TerritoryIds.Contains(request.TerritoryId))
            {
                return Outcome.Fail(CC10Errors.UnknownEntity);
            }

            var s = ctx.Doc;
            var territory = RollWindow(s, request.TerritoryId!, ctx);
            string guildPseudonym = guild.GuildPseudonym;
            string memberKey = guildPseudonym + "|" + ctx.Pseudonym;
            var spec = new ReceiptSpec { Namespace = "territory", EntityId = territory.TerritoryId + "|" + territory.WindowId, AttemptId = memberKey };
            if (territory.ContributedMembers.Contains(memberKey))
            {
                return Outcome.Already(spec.Key);
            }

            territory.ContributedMembers.Add(memberKey);
            territory.Contributions[guildPseudonym] = territory.Contributions.GetValueOrDefault(guildPseudonym) + ctx.Rows.TerritoryPointsPerContribution;
            if (!territory.FirstContributionUtcMs.ContainsKey(guildPseudonym))
            {
                territory.FirstContributionUtcMs[guildPseudonym] = ctx.NowMs;
            }

            EmitRankingEvent(s, RankingScope.Guild, "territory.contributed", guildPseudonym, spec.Key, ctx.NowMs);
            return Outcome.Ok(spec, r => r.Territory = territory);
        });

    public Task<CC10CommandResult> SettleTerritoryWindowAsync(IExecutionContext context, IGameApiClient apiClient, GuildRequest? request) =>
        RunAsync<TerritoryBoardState>(context, apiClient, BoardDocId, CC10SystemId.GuildTerritory, "SettleTerritoryWindow", request, ctx =>
        {
            var s = ctx.Doc;
            if (!IsSafeId(request!.TerritoryId) || !ctx.Rows.TerritoryIds.Contains(request.TerritoryId))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var territory = s.Territories.Find(t => t.TerritoryId == request.TerritoryId);
            if (territory == null || ctx.NowMs < territory.WindowEndUtcMs)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.WindowOpen));
            }

            var top = territory.Contributions.OrderByDescending(kv => kv.Value).ThenBy(kv => territory.FirstContributionUtcMs.GetValueOrDefault(kv.Key, long.MaxValue)).FirstOrDefault();
            territory.OwnerGuildPseudonym = top.Value > 0 ? top.Key : territory.OwnerGuildPseudonym;
            var spec = new ReceiptSpec { Namespace = "territory", EntityId = territory.TerritoryId + "|" + territory.WindowId, AttemptId = "settle" };
            RollWindow(s, territory.TerritoryId, ctx);
            return Task.FromResult(Outcome.Ok(spec, r => r.Territory = territory));
        });

    /// <summary>Rolls a territory to the current 7-day UTC season window (packet §9: "One enrollment per guild per
    /// 7-day UTC season; reset Monday 00:00 UTC"). WindowId is the Monday-keyed week string shared with
    /// <see cref="EnsureCurrentSeasonAsync"/>, so territory contribution and ranking scoring reset in the same
    /// instant - no manual settlement call is required to advance to a new window; this runs on every
    /// contribute/settle exactly like Housekeep's day rollover.</summary>
    private TerritoryDto RollWindow(TerritoryBoardState s, string territoryId, CommandCtx<TerritoryBoardState> ctx)
    {
        string windowId = CC10Time.WeekKey(ctx.NowMs);
        var territory = s.Territories.Find(t => t.TerritoryId == territoryId);
        if (territory == null || territory.WindowId != windowId)
        {
            string? ownerCarry = territory?.OwnerGuildPseudonym;
            territory = new TerritoryDto
            {
                TerritoryId = territoryId,
                WindowId = windowId,
                WindowStartUtcMs = CC10Time.WeekStartUtcMs(ctx.NowMs),
                WindowEndUtcMs = CC10Time.WeekEndUtcMs(ctx.NowMs),
                OwnerGuildPseudonym = ownerCarry,
            };
            s.Territories.RemoveAll(t => t.TerritoryId == territoryId);
            s.Territories.Add(territory);
        }

        return territory;
    }

    // ------------------------------------------------------------------------------------------------ guild read state

    /// <summary>Read-only guild snapshot required by the client: guild research state, membership epoch/count, and
    /// this guild's own territory contribution/ownership rows (joined from the shared cross-guild board, filtered to
    /// windows this guild has actually contributed to or owns - never another guild's private state). Never mutates.</summary>
    public async Task<GuildSnapshotResult> GetGuildStateAsync(IExecutionContext context, IGameApiClient apiClient, GuildQueryRequest? request)
    {
        var result = new GuildSnapshotResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return Reject(result, CC10Errors.AuthenticationRequired);
        }

        long now = _clock.UtcNowMs;
        Stamp(result, now);
        if (request == null || !IsSafeId(request.GuildId))
        {
            return Reject(result, CC10Errors.InvalidRequest);
        }

        var disable = await _disable.LoadAsync(context, apiClient);
        if (disable == null)
        {
            return Reject(result, CC10Errors.AuthorityUnavailable);
        }

        result.AuthorityGeneration = disable.Generation;
        result.DisabledSystems = disable.AllDisabled
            ? Enum.GetValues(typeof(CC10SystemId)).Cast<CC10SystemId>().ToList()
            : disable.Disabled.OrderBy(x => x).ToList();

        GuildFrontierState guild;
        TerritoryBoardState board;
        try
        {
            guild = await _store.LoadAsync<GuildFrontierState>(context, apiClient, GuildDoc(request.GuildId!));
            board = await _store.LoadAsync<TerritoryBoardState>(context, apiClient, BoardDocId);
        }
        catch (CC10StorageException exception)
        {
            return Reject(result, exception.ErrorCode);
        }

        result.StateVersion = guild.StateVersion;
        result.Research = guild.Research;
        result.MembershipEpoch = guild.MembershipEpoch;
        result.MemberCount = guild.MemberPseudonyms.Count;
        result.Territories = board.Territories.Where(t => t.Contributions.ContainsKey(guild.GuildPseudonym) || t.OwnerGuildPseudonym == guild.GuildPseudonym).ToList();
        result.Success = true;
        return result;
    }
}
