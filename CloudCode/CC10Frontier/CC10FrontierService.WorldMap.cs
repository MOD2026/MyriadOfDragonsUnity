using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>
/// docs/CC10_BETA_WORLD_MAP_PHASE_MODEL_2026-09-27.md: four server-authored phases, adjacency-only expansion,
/// permanent prior-location occupancy (no relocation/teleport), deterministic hotspot distribution (wired into the
/// existing spot-generation code in CC10FrontierService.Player.cs), outer-to-central threat bands (read-only catalog
/// data on MapNodeRow/MapNodeDto), the central three-guild contest, and the shared anti-farming/anti-teleport rules
/// (all inherited for free from the shared RunAsync pipeline: requestId idempotency, receipt uniqueness, CAS,
/// offline rejection, clock-rollback rejection, emergency disable).
///
/// ONE FLAGGED GAP, not guessed past: "Charter Campaign N complete" is a real phase-unlock input the server cannot
/// independently verify without touching Unity Save/PlayerProfile (frozen, out of this module's scope). It is
/// implemented as a client-reported, monotonic, set-once-per-chapter fact (<see cref="ReportCampaignChapterCompleteAsync"/>),
/// the same shape as the already-shipped ReportExpeditionGold pattern for a client-owned local system feeding a
/// shared server ledger. It gates only WHICH bound NPC mission rows/hotspots a player may reach and Central-Realm
/// entry - never currency directly - so a false report's blast radius is access, not economy. CR/MS/Platform-SRE
/// should replace this with a true server-verified source before wider release; flagged in the README.
/// </summary>
public sealed partial class CC10FrontierService
{
    // ------------------------------------------------------------------------------------------------ campaign report

    public Task<CC10CommandResult> ReportCampaignChapterCompleteAsync(IExecutionContext context, IGameApiClient apiClient, ReportCampaignChapterRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "ReportCampaignChapterComplete", request, ctx =>
        {
            var s = ctx.Doc;
            int chapter = request!.Chapter;
            if (chapter < 1 || chapter > 10)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidRequest));
            }

            var spec = new ReceiptSpec { Namespace = "campaignReport", EntityId = "chapter-" + chapter, AttemptId = "report" };
            if (s.CampaignChaptersReported.Contains(chapter))
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            s.CampaignChaptersReported.Add(chapter); // monotonic: never removed, never allows "un-completing" a chapter
            var newPhase = ComputePhase(s);
            if (newPhase > s.MapPhase)
            {
                s.MapPhase = newPhase;
            }

            Journal(s, ctx.NowMs, "campaign.reported", spec.EntityId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Phase = s.MapPhase));
        });

    // ------------------------------------------------------------------------------------------------ expansion

    /// <summary>Adjacency-only, phase-gated, permanent node ownership. Cost is exactly 0/0/0 (§7's table: "existing
    /// Tavern/project progression cost; no extra map cost" - Tavern's own project system already charges Gold/Materials
    /// to raise the Tavern level that unlocks a node's phase; expansion itself introduces no independent economy). A
    /// prior location is never removed - OwnedNodes only ever grows (§2.5, no relocation/abandonment/transfer exists).</summary>
    public Task<CC10CommandResult> ExpandNodeAsync(IExecutionContext context, IGameApiClient apiClient, ExpandNodeRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.WorldMap, "ExpandNode", request, ctx =>
        {
            var s = ctx.Doc;
            var row = IsSafeId(request!.NodeId) ? ctx.Rows.Node(request.NodeId!) : null;
            if (row == null)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var spec = new ReceiptSpec { Namespace = "map", EntityId = row.NodeId, AttemptId = "expand", RewardContract = "MapExpansion" };
            if (s.OwnedNodes.ContainsKey(row.NodeId))
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            if (s.MapPhase < row.Phase)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.PhaseLocked));
            }

            if (!row.Neighbors.Any(n => s.OwnedNodes.ContainsKey(n)))
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.NotAdjacent));
            }

            s.OwnedNodes[row.NodeId] = ctx.NowMs;
            foreach (string neighborId in row.Neighbors)
            {
                if (s.OwnedNodes.ContainsKey(neighborId))
                {
                    s.ExpandedNodes.Add(neighborId); // the node just expanded FROM now itself carries the "Expanded" state
                }
            }

            Journal(s, ctx.NowMs, "map.expanded", row.NodeId, ReceiptIdFor(ctx, spec));
            return Task.FromResult(Outcome.Ok(spec, r => r.Node = NodeView(s, row, ctx.Pseudonym)));
        });

    // ------------------------------------------------------------------------------------------------ central contest

    private static ContestDistrictState EnsureDistrict(ContestBoardState board, string districtId)
    {
        var district = board.Districts.Find(d => d.DistrictId == districtId);
        if (district == null)
        {
            district = new ContestDistrictState { DistrictId = districtId };
            board.Districts.Add(district);
        }

        return district;
    }

    private static ContestDistrictDto DistrictView(ContestDistrictState d, string? callerGuildPseudonym, bool callerEligible) => new()
    {
        DistrictId = d.DistrictId,
        Status = d.Status,
        EnrolledGuildPseudonym = d.EnrolledGuildPseudonym,
        OwnerGuildPseudonym = d.OwnerGuildPseudonym,
        CallerGuildEligible = callerEligible,
        EnrolledGuildColorKey = d.EnrolledGuildPseudonym == null ? null : CC10Hashing.GuildColorKey(d.EnrolledGuildPseudonym),
        OwnerGuildColorKey = d.OwnerGuildPseudonym == null ? null : CC10Hashing.GuildColorKey(d.OwnerGuildPseudonym),
    };

    /// <summary>Top-1/2/3 eligibility from the season's own live Guild score snapshot (§5.2). Deterministic tie-break
    /// matches GetRankingViewAsync's own ordering (points desc, then earliest LastScoredUtcMs, then pseudonym).</summary>
    private static bool IsTopThreeGuild(SeasonEntryState season, string guildPseudonym) =>
        season.Guild
            .OrderByDescending(kv => kv.Value.Points)
            .ThenBy(kv => kv.Value.LastScoredUtcMs)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(3)
            .Any(kv => kv.Key == guildPseudonym);

    /// <summary>Enrolls a top-3 guild in one Central Realm contest district. One district per guild per season, one
    /// enrolled guild per district (first valid CAS wins, since every district lives on the one shared board
    /// document) - a genuine cross-guild race, same pattern as ContributeTerritoryAsync. Closes once the season is
    /// Frozen or later (§5.4): no client claim, late score, or local clock can reopen enrollment.</summary>
    public Task<CC10CommandResult> EnrollContestDistrictAsync(IExecutionContext context, IGameApiClient apiClient, ContestEnrollRequest? request) =>
        RunAsync<ContestBoardState>(context, apiClient, ContestBoardDocId, CC10SystemId.GuildTerritory, "EnrollContestDistrict", request, async ctx =>
        {
            if (!IsSafeId(request!.GuildId) || !IsSafeId(request.DistrictId) || !IsSafeId(request.SeasonId))
            {
                return Outcome.Fail(CC10Errors.InvalidRequest);
            }

            var districtRow = ctx.Rows.Nodes.Find(n => n.IsContestDistrict && n.NodeId == request.DistrictId);
            if (districtRow == null)
            {
                return Outcome.Fail(CC10Errors.UnknownEntity);
            }

            var guild = await _store.LoadAsync<GuildFrontierState>(ctx.Context, ctx.Api, GuildDoc(request.GuildId!));
            var member = RequireMember(guild, ctx.Pseudonym, ctx.NowMs);
            if (member != null)
            {
                return member;
            }

            var seasons = await _store.LoadAsync<RankingSeasonState>(ctx.Context, ctx.Api, SeasonDocId);
            var season = seasons.Seasons.Find(x => x.SeasonId == request.SeasonId);
            if (season == null || season.State >= SeasonState.Frozen)
            {
                return Outcome.Fail(CC10Errors.WindowClosed);
            }

            string guildPseudonym = guild.GuildPseudonym;
            if (!IsTopThreeGuild(season, guildPseudonym))
            {
                return Outcome.Fail(CC10Errors.NotEligible);
            }

            var s = ctx.Doc;
            if (s.Districts.Any(d => d.SeasonId == request.SeasonId && d.EnrolledGuildPseudonym == guildPseudonym))
            {
                return Outcome.Fail(CC10Errors.AlreadyEnrolledElsewhere);
            }

            var district = EnsureDistrict(s, request.DistrictId!);
            var spec = new ReceiptSpec { Namespace = "contest", EntityId = request.DistrictId! + "|" + request.SeasonId, AttemptId = guildPseudonym };
            if (district.SeasonId == request.SeasonId && district.EnrolledGuildPseudonym == guildPseudonym)
            {
                return Outcome.Already(spec.Key);
            }

            if (district.SeasonId == request.SeasonId && district.EnrolledGuildPseudonym != null)
            {
                return Outcome.Fail(CC10Errors.DistrictTaken);
            }

            district.SeasonId = request.SeasonId!;
            district.Status = ContestStatus.Enrolled;
            district.EnrolledGuildPseudonym = guildPseudonym;
            district.EnrolledUtcMs = ctx.NowMs;
            return Outcome.Ok(spec, r => r.ContestDistrict = DistrictView(district, guildPseudonym, true));
        });

    /// <summary>Resolves an Active contest to Owned once the season is Published (§5.6, §5.7). No client settlement -
    /// resolution requires the season's own operator-gated Published transition. Economy-neutral (0/0) unless an
    /// existing approved guild reward contract is bound - none is, in this beta.</summary>
    public Task<CC10CommandResult> ResolveContestDistrictAsync(IExecutionContext context, IGameApiClient apiClient, ContestResolveRequest? request) =>
        RunAsync<ContestBoardState>(context, apiClient, ContestBoardDocId, CC10SystemId.GuildTerritory, "ResolveContestDistrict", request, async ctx =>
        {
            if (!IsSafeId(request!.DistrictId))
            {
                return Outcome.Fail(CC10Errors.InvalidRequest);
            }

            var operatorGate = await RequireOperatorAsync(ctx.Context, ctx.Api);
            if (operatorGate != null)
            {
                return operatorGate;
            }

            var s = ctx.Doc;
            var district = s.Districts.Find(d => d.DistrictId == request.DistrictId);
            if (district == null || district.Status != ContestStatus.Enrolled)
            {
                return Outcome.Fail(CC10Errors.InvalidState);
            }

            var seasons = await _store.LoadAsync<RankingSeasonState>(ctx.Context, ctx.Api, SeasonDocId);
            var season = seasons.Seasons.Find(x => x.SeasonId == district.SeasonId);
            if (season == null || season.State < SeasonState.Published)
            {
                return Outcome.Fail(CC10Errors.SeasonStateInvalid);
            }

            district.Status = ContestStatus.Owned;
            district.OwnerGuildPseudonym = district.EnrolledGuildPseudonym;
            var spec = new ReceiptSpec { Namespace = "contest", EntityId = district.DistrictId + "|" + district.SeasonId, AttemptId = "resolve", RewardContract = "GuildContestReward" };
            return Outcome.Ok(spec, r => r.ContestDistrict = DistrictView(district, district.OwnerGuildPseudonym, false));
        });
}
