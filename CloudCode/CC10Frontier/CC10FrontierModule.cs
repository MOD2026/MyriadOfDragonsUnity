using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>
/// Cloud Code endpoint surface for CC10FrontierService. Every endpoint takes (context, apiClient[, request]) and returns
/// the service's own result type - no wrapping, no extra fields. Signing, attestation verification, minigame verification
/// and operator authority all default to their fail-closed "not configured" implementations (Platform/SRE, Battle and
/// Ranking owners supply the real ones); the service itself refuses to construct on a row catalog that violates the
/// locked economy (see CC10RowSet.Validate).
/// </summary>
public sealed class CC10FrontierModule
{
    private readonly CC10FrontierService _service;

    public CC10FrontierModule()
        : this(new HeadlessReplayBattleAttestationVerifier(new NotConfiguredTranscriptBlobStore(), new NotConfiguredCC10Signer(), new NotConfiguredHeadlessReplayClient()))
    {
    }

    /// <summary>THE BE SEAM FOR PLATFORM/SRE's three attestation-infrastructure dependencies (temporary Platform/SRE
    /// ownership pass, 2026-09-27; see CC10HeadlessReplay.cs's header comment for the full architecture, why an
    /// engine-independent reimplementation was rejected, and the documented cross-boundary conventions this pass
    /// introduces): the trusted, authenticated transcript store (<see cref="ITranscriptBlobStore"/>, e.g.
    /// <see cref="HttpTranscriptBlobStore"/>), the receipt/transcript signing key (<see cref="ICC10Signer"/>, e.g.
    /// <see cref="RotatingHmacCC10Signer"/>), and the trusted headless Unity replay service
    /// (<see cref="IHeadlessReplayClient"/>, e.g. <see cref="HttpHeadlessReplayClient"/>). This is THE production
    /// path - <see cref="HeadlessReplayBattleAttestationVerifier"/> verifies every attestation against all three.
    /// Until real endpoints/keys are configured, the parameterless constructor wires all three to their
    /// <c>NotConfigured*</c> fail-closed defaults (every mission/cargo attestation returns Unverified) - this is the
    /// SAME verifier class either way, not a placeholder swapped out later. The signer passed here is also used for
    /// every other signed surface (receipts, guild-membership snapshots) via the sibling
    /// <see cref="CC10FrontierModule(ICC10Signer, ICC10OperatorAuthority)"/> constructor's own signer parameter -
    /// pass the SAME signer instance to both when wiring a real deployment, so "transcript" and every other domain
    /// verify against the same key ring.</summary>
    public CC10FrontierModule(ITranscriptBlobStore transcripts, ICC10Signer signer, IHeadlessReplayClient headlessReplayClient)
        : this(new HeadlessReplayBattleAttestationVerifier(transcripts, signer, headlessReplayClient))
    {
    }

    /// <summary>Convenience overload of <see cref="CC10FrontierModule(ITranscriptBlobStore, ICC10Signer, IHeadlessReplayClient)"/>
    /// for wiring just the replay service while leaving the transcript store and signer at their fail-closed
    /// defaults (useful for a staged rollout: wire the replay service first, then the transcript store, then the
    /// signer, each independently testable). Every attestation stays Unverified until all three are real.</summary>
    public CC10FrontierModule(IHeadlessReplayClient headlessReplayClient)
        : this(new NotConfiguredTranscriptBlobStore(), new NotConfiguredCC10Signer(), headlessReplayClient)
    {
    }

    /// <summary>Generic BE seam accepting any <see cref="IBattleAttestationVerifier"/> directly - kept for tests and
    /// for a future verifier shape that is not a headless-replay client (e.g. a cryptographic proof scheme). The
    /// production path (docs/CC10_BETA_AUTHORITY_2026-09-27.md rule 4, "server verifies attestation around frozen
    /// MatchResult") is <see cref="CC10FrontierModule(IHeadlessReplayClient)"/> above; this constructor is what that
    /// one delegates to. See <see cref="IBattleAttestationVerifier"/>'s own interface doc comment for exactly what
    /// an implementation must check.</summary>
    public CC10FrontierModule(IBattleAttestationVerifier battleAttestationVerifier)
        : this(new CC10FrontierService(
            new CloudSaveCC10Store(),
            new SystemCC10Clock(),
            new NotConfiguredCC10Signer(),
            new RemoteConfigCC10DisableConfig(),
            new StaticCC10RowCatalog(),
            battleAttestationVerifier,
            new StructuralMinigameVerifier(),
            new RemoteConfigCC10OperatorAuthority()))
    {
    }

    /// <summary>THE BE SEAM FOR PLATFORM/SRE's real receipt/membership signing key and season-operator allowlist
    /// (docs/CC10_BETA_AUTHORITY_2026-09-27.md rule 5 and the ranking/contest operator gate). Pass a
    /// <see cref="RotatingHmacCC10Signer"/> wired to a real <see cref="ICC10SigningKeyProvider"/> (key rotation/
    /// configuration is external - Remote Config or Platform/SRE's own secret store; see
    /// <see cref="RemoteConfigCC10SigningKeyProvider"/> for the reference-only Remote Config shape, which stores no
    /// secret material of its own) and a real <see cref="ICC10OperatorAuthority"/> naming actual operator player ids.
    /// Until both are supplied, the module stays wired to <see cref="NotConfiguredCC10Signer"/> and
    /// <see cref="NotConfiguredCC10OperatorAuthority"/> - every receipt, guild-membership install, season transition,
    /// contest enrollment and contest resolution fails closed (SIGNING_NOT_CONFIGURED / AuthorityUnavailable). No key
    /// or operator identity is ever invented by this module - see CC10Frontier.ServerTests/AuthorityIntegrationSeamTests.cs.</summary>
    public CC10FrontierModule(ICC10Signer signer, ICC10OperatorAuthority operatorAuthority)
        : this(new CC10FrontierService(
            new CloudSaveCC10Store(),
            new SystemCC10Clock(),
            signer,
            new RemoteConfigCC10DisableConfig(),
            new StaticCC10RowCatalog(),
            new NotConfiguredBattleAttestationVerifier(),
            new StructuralMinigameVerifier(),
            operatorAuthority))
    {
    }

    internal CC10FrontierModule(CC10FrontierService service)
    {
        _service = service;
    }

    [CloudCodeFunction("GetServerUtc")]
    public Task<ServerUtcResult> GetServerUtc(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetServerUtcAsync(context, apiClient);

    [CloudCodeFunction("GetWorldMapCatalog")]
    public Task<WorldMapCatalogResult> GetWorldMapCatalog(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetWorldMapCatalogAsync(context, apiClient);

    [CloudCodeFunction("GetWorldMapState")]
    public Task<WorldMapStateResult> GetWorldMapState(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetWorldMapStateAsync(context, apiClient);

    [CloudCodeFunction("PlaceWorldMapBase")]
    public Task<CC10CommandResult> PlaceWorldMapBase(IExecutionContext context, IGameApiClient apiClient, PlaceWorldMapBaseRequest request) =>
        _service.PlaceWorldMapBaseAsync(context, apiClient, request);

    [CloudCodeFunction("RelocateWorldMapBase")]
    public Task<CC10CommandResult> RelocateWorldMapBase(IExecutionContext context, IGameApiClient apiClient, RelocateWorldMapBaseRequest request) =>
        _service.RelocateWorldMapBaseAsync(context, apiClient, request);

    [CloudCodeFunction("ScoutWorldMapNode")]
    public Task<CC10CommandResult> ScoutWorldMapNode(IExecutionContext context, IGameApiClient apiClient, ScoutWorldMapNodeRequest request) =>
        _service.ScoutWorldMapNodeAsync(context, apiClient, request);

    [CloudCodeFunction("CompleteWorldMapScout")]
    public Task<CC10CommandResult> CompleteWorldMapScout(IExecutionContext context, IGameApiClient apiClient, CC10Request request) =>
        _service.CompleteWorldMapScoutAsync(context, apiClient, request);

    [CloudCodeFunction("GetWorldMapDailyMarkers")]
    public Task<WorldMapDailyMarkersResult> GetWorldMapDailyMarkers(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetWorldMapDailyMarkersAsync(context, apiClient);

    [CloudCodeFunction("AcceptWorldMapMarker")]
    public Task<CC10CommandResult> AcceptWorldMapMarker(IExecutionContext context, IGameApiClient apiClient, AcceptWorldMapMarkerRequest request) =>
        _service.AcceptWorldMapMarkerAsync(context, apiClient, request);

    [CloudCodeFunction("GetWorldMapMarches")]
    public Task<WorldMapMarchesResult> GetWorldMapMarches(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetWorldMapMarchesAsync(context, apiClient);

    [CloudCodeFunction("StartWorldMapMarch")]
    public Task<CC10CommandResult> StartWorldMapMarch(IExecutionContext context, IGameApiClient apiClient, StartWorldMapMarchRequest request) =>
        _service.StartWorldMapMarchAsync(context, apiClient, request);

    [CloudCodeFunction("RecallWorldMapMarch")]
    public Task<CC10CommandResult> RecallWorldMapMarch(IExecutionContext context, IGameApiClient apiClient, RecallWorldMapMarchRequest request) =>
        _service.RecallWorldMapMarchAsync(context, apiClient, request);

    [CloudCodeFunction("GetWorldMapRaidState")]
    public Task<WorldMapRaidStateResult> GetWorldMapRaidState(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetWorldMapRaidStateAsync(context, apiClient);

    [CloudCodeFunction("GetFrontierState")]
    public Task<FrontierSnapshotResult> GetFrontierState(IExecutionContext context, IGameApiClient apiClient) =>
        _service.GetFrontierStateAsync(context, apiClient);

    [CloudCodeFunction("GetGuildState")]
    public Task<GuildSnapshotResult> GetGuildState(IExecutionContext context, IGameApiClient apiClient, GuildQueryRequest request) =>
        _service.GetGuildStateAsync(context, apiClient, request);

    [CloudCodeFunction("StartTavernUpgrade")]
    public Task<CC10CommandResult> StartTavernUpgrade(IExecutionContext context, IGameApiClient apiClient, CC10Request request) =>
        _service.StartTavernUpgradeAsync(context, apiClient, request);

    [CloudCodeFunction("CompleteTavernUpgrade")]
    public Task<CC10CommandResult> CompleteTavernUpgrade(IExecutionContext context, IGameApiClient apiClient, CC10Request request) =>
        _service.CompleteTavernUpgradeAsync(context, apiClient, request);

    [CloudCodeFunction("ReportExpeditionGold")]
    public Task<CC10CommandResult> ReportExpeditionGold(IExecutionContext context, IGameApiClient apiClient, ExpeditionGoldReportRequest request) =>
        _service.ReportExpeditionGoldAsync(context, apiClient, request);

    [CloudCodeFunction("DiscoverNode")]
    public Task<CC10CommandResult> DiscoverNode(IExecutionContext context, IGameApiClient apiClient, NodeRequest request) =>
        _service.DiscoverNodeAsync(context, apiClient, request);

    [CloudCodeFunction("AssignMission")]
    public Task<CC10CommandResult> AssignMission(IExecutionContext context, IGameApiClient apiClient, AssignMissionRequest request) =>
        _service.AssignMissionAsync(context, apiClient, request);

    [CloudCodeFunction("SubmitMissionResult")]
    public Task<CC10CommandResult> SubmitMissionResult(IExecutionContext context, IGameApiClient apiClient, MissionResultRequest request) =>
        _service.SubmitMissionResultAsync(context, apiClient, request);

    [CloudCodeFunction("ClaimMission")]
    public Task<CC10CommandResult> ClaimMission(IExecutionContext context, IGameApiClient apiClient, MissionRequest request) =>
        _service.ClaimMissionAsync(context, apiClient, request);

    [CloudCodeFunction("AbandonMission")]
    public Task<CC10CommandResult> AbandonMission(IExecutionContext context, IGameApiClient apiClient, MissionRequest request) =>
        _service.AbandonMissionAsync(context, apiClient, request);

    [CloudCodeFunction("ScoutCargo")]
    public Task<CC10CommandResult> ScoutCargo(IExecutionContext context, IGameApiClient apiClient, CargoRequest request) =>
        _service.ScoutCargoAsync(context, apiClient, request);

    [CloudCodeFunction("DispatchCargo")]
    public Task<CC10CommandResult> DispatchCargo(IExecutionContext context, IGameApiClient apiClient, CargoRequest request) =>
        _service.DispatchCargoAsync(context, apiClient, request);

    [CloudCodeFunction("DeliverCargo")]
    public Task<CC10CommandResult> DeliverCargo(IExecutionContext context, IGameApiClient apiClient, CargoRequest request) =>
        _service.DeliverCargoAsync(context, apiClient, request);

    [CloudCodeFunction("AbandonCargo")]
    public Task<CC10CommandResult> AbandonCargo(IExecutionContext context, IGameApiClient apiClient, CargoRequest request) =>
        _service.AbandonCargoAsync(context, apiClient, request);

    [CloudCodeFunction("StartResearch")]
    public Task<CC10CommandResult> StartResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.StartResearchAsync(context, apiClient, request);

    [CloudCodeFunction("CompleteResearch")]
    public Task<CC10CommandResult> CompleteResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.CompleteResearchAsync(context, apiClient, request);

    [CloudCodeFunction("CancelResearch")]
    public Task<CC10CommandResult> CancelResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.CancelResearchAsync(context, apiClient, request);

    [CloudCodeFunction("CancelGuildResearch")]
    public Task<CC10CommandResult> CancelGuildResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.CancelGuildResearchAsync(context, apiClient, request);

    [CloudCodeFunction("InstallGuildMembership")]
    public Task<CC10CommandResult> InstallGuildMembership(IExecutionContext context, IGameApiClient apiClient, string guildId, InstallMembershipRequest request) =>
        _service.InstallGuildMembershipAsync(context, apiClient, guildId, request);

    [CloudCodeFunction("StartGuildResearch")]
    public Task<CC10CommandResult> StartGuildResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.StartGuildResearchAsync(context, apiClient, request);

    [CloudCodeFunction("ContributeGuildResearch")]
    public Task<CC10CommandResult> ContributeGuildResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.ContributeGuildResearchAsync(context, apiClient, request);

    [CloudCodeFunction("CompleteGuildResearch")]
    public Task<CC10CommandResult> CompleteGuildResearch(IExecutionContext context, IGameApiClient apiClient, ResearchRequest request) =>
        _service.CompleteGuildResearchAsync(context, apiClient, request);

    [CloudCodeFunction("ContributeTerritory")]
    public Task<CC10CommandResult> ContributeTerritory(IExecutionContext context, IGameApiClient apiClient, GuildRequest request) =>
        _service.ContributeTerritoryAsync(context, apiClient, request);

    [CloudCodeFunction("SettleTerritoryWindow")]
    public Task<CC10CommandResult> SettleTerritoryWindow(IExecutionContext context, IGameApiClient apiClient, GuildRequest request) =>
        _service.SettleTerritoryWindowAsync(context, apiClient, request);

    [CloudCodeFunction("CreateSeason")]
    public Task<CC10CommandResult> CreateSeason(IExecutionContext context, IGameApiClient apiClient, SeasonRequest request) =>
        _service.CreateSeasonAsync(context, apiClient, request);

    [CloudCodeFunction("AcceptSeason")]
    public Task<CC10CommandResult> AcceptSeason(IExecutionContext context, IGameApiClient apiClient, SeasonRequest request) =>
        _service.AcceptSeasonAsync(context, apiClient, request);

    [CloudCodeFunction("FreezeSeason")]
    public Task<CC10CommandResult> FreezeSeason(IExecutionContext context, IGameApiClient apiClient, SeasonRequest request) =>
        _service.FreezeSeasonAsync(context, apiClient, request);

    [CloudCodeFunction("PublishSeason")]
    public Task<CC10CommandResult> PublishSeason(IExecutionContext context, IGameApiClient apiClient, SeasonRequest request) =>
        _service.PublishSeasonAsync(context, apiClient, request);

    [CloudCodeFunction("ArchiveSeason")]
    public Task<CC10CommandResult> ArchiveSeason(IExecutionContext context, IGameApiClient apiClient, SeasonRequest request) =>
        _service.ArchiveSeasonAsync(context, apiClient, request);

    [CloudCodeFunction("ProjectRankingEvents")]
    public Task<CC10CommandResult> ProjectRankingEvents(IExecutionContext context, IGameApiClient apiClient, ProjectRankingRequest request) =>
        _service.ProjectRankingEventsAsync(context, apiClient, request);

    [CloudCodeFunction("GetRankingView")]
    public Task<RankingResult> GetRankingView(IExecutionContext context, IGameApiClient apiClient, RankingQueryRequest request) =>
        _service.GetRankingViewAsync(context, apiClient, request);

    [CloudCodeFunction("ReportCampaignChapterComplete")]
    public Task<CC10CommandResult> ReportCampaignChapterComplete(IExecutionContext context, IGameApiClient apiClient, ReportCampaignChapterRequest request) =>
        _service.ReportCampaignChapterCompleteAsync(context, apiClient, request);

    [CloudCodeFunction("ExpandNode")]
    public Task<CC10CommandResult> ExpandNode(IExecutionContext context, IGameApiClient apiClient, ExpandNodeRequest request) =>
        _service.ExpandNodeAsync(context, apiClient, request);

    [CloudCodeFunction("EnrollContestDistrict")]
    public Task<CC10CommandResult> EnrollContestDistrict(IExecutionContext context, IGameApiClient apiClient, ContestEnrollRequest request) =>
        _service.EnrollContestDistrictAsync(context, apiClient, request);

    [CloudCodeFunction("ResolveContestDistrict")]
    public Task<CC10CommandResult> ResolveContestDistrict(IExecutionContext context, IGameApiClient apiClient, ContestResolveRequest request) =>
        _service.ResolveContestDistrictAsync(context, apiClient, request);

    [CloudCodeFunction("CreateMinigameSession")]
    public Task<CC10CommandResult> CreateMinigameSession(IExecutionContext context, IGameApiClient apiClient, CC10Request request) =>
        _service.CreateMinigameSessionAsync(context, apiClient, request);

    [CloudCodeFunction("StartMinigameSession")]
    public Task<CC10CommandResult> StartMinigameSession(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest request) =>
        _service.StartMinigameSessionAsync(context, apiClient, request);

    [CloudCodeFunction("SubmitMinigameResult")]
    public Task<CC10CommandResult> SubmitMinigameResult(IExecutionContext context, IGameApiClient apiClient, MinigameSubmitRequest request) =>
        _service.SubmitMinigameResultAsync(context, apiClient, request);

    [CloudCodeFunction("ClaimMinigameResult")]
    public Task<CC10CommandResult> ClaimMinigameResult(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest request) =>
        _service.ClaimMinigameResultAsync(context, apiClient, request);

    [CloudCodeFunction("AbandonMinigameSession")]
    public Task<CC10CommandResult> AbandonMinigameSession(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest request) =>
        _service.AbandonMinigameSessionAsync(context, apiClient, request);
}
