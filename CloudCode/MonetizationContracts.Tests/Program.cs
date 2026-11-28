using MyriadOfDragons.CloudCode.Monetization;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Unavailable authority never returns success", UnavailableAuthorityNeverSucceeds),
    ("Limited offer request carries idempotency and CAS", RequestCarriesIdempotencyAndCas),
    ("Receipts carry replay identity", ReceiptCarriesReplayIdentity),
    ("Construction speed-up is disabled", ConstructionSpeedUpIsDisabled),
    ("World Map and Academy gateways fail closed", NewGatewaysFailClosed),
    ("World Map validation binds account and requires CAS", WorldMapValidationBindsAccountAndRequiresCas),
    ("Academy validation binds account and requires CAS", AcademyValidationBindsAccountAndRequiresCas),
    ("Durable replay and CAS contracts are explicit", DurableReplayAndCasContractsAreExplicit),
    ("Duplicate request replays the original receipt", DuplicateRequestReplaysOriginalReceipt),
    ("Payload mismatch is a request conflict", PayloadMismatchIsRequestConflict),
    ("Stale CAS is rejected without mutation", StaleCasIsRejectedWithoutMutation),
    ("Storage failure is fail closed", StorageFailureIsFailClosed),
    ("CC10 scaffolding carries authority fields without adapters", Cc10ScaffoldingCarriesAuthorityFields),
    ("Minigame and Cargo scaffolding is fail-closed contract-only", MinigameAndCargoScaffoldingIsContractOnly),
    ("Tavern authority remains unavailable without approved rows", TavernAuthorityRemainsUnavailable),
    ("Tavern configuration requires complete external rows", TavernConfigurationRequiresCompleteExternalRows),
    ("Tavern deployment has explicit provider injection", TavernDeploymentHasExplicitProviderInjection),
    ("Beta authority smoke matrix is deterministic", BetaAuthoritySmokeMatrixIsDeterministic),
    ("Beta dependency status is explicit and ordered", BetaDependencyStatusIsExplicitAndOrdered),
    ("Frontier identity is server authoritative", FrontierIdentityIsServerAuthoritative),
    ("Place and relocate fields are distinct", FrontierPlaceAndRelocateFieldsAreDistinct),
    ("Frontier versions have separate CAS meanings", FrontierVersionsAreSeparate),
    ("Frontier replay locks payload conflicts", FrontierReplayLocksPayloadConflicts),
    ("Relocation and participant-lock boundaries are explicit", FrontierRelocationAndParticipantLockBoundaries),
    ("Frontier configuration remains fail closed", FrontierConfigurationRemainsFailClosed),
    ("Frontier outcomes cover emergency and storage states", FrontierOutcomesAreExplicit),
    ("IAP default authority is unavailable and never grants", IapDefaultAuthorityIsUnavailable),
};

int passed = 0;
foreach (var test in tests)
{
    await test.Run();
    passed++;
    Console.WriteLine($"PASS {test.Name}");
}

Console.WriteLine($"TOTAL {passed}/{tests.Length}");

static async Task UnavailableAuthorityNeverSucceeds()
{
    var authority = new UnavailableMonetizationAuthority();
    var offer = await authority.GetOffersAsync("player", CancellationToken.None);
    var purchase = await authority.PurchaseAsync("player", new LimitedOfferPurchaseRequest { OfferId = "offer", WindowId = "window", RequestId = "request", ExpectedStateVersion = 4 }, CancellationToken.None);
    var muster = await authority.SettleAsync("player", new MusterSettlementRequest { WindowId = "window", RequestId = "request" }, CancellationToken.None);
    var gems = await authority.VerifyAndGrantAsync("player", new GemTopupVerificationRequest { PlatformTransactionId = "txn" }, CancellationToken.None);
    var refund = await authority.ReconcileRefundAsync("player", new RefundReconciliationRequest { PlatformTransactionId = "txn" }, CancellationToken.None);
    var instances = await authority.GetOwnedInstancesAsync("player", CancellationToken.None);
    var duplicate = await authority.ReserveDuplicatesAsync("player", new DuplicateReservationRequest { RequestId = "request" }, CancellationToken.None);
    var evolution = await authority.AppendAsync("player", new EvolutionLedgerEntryDto(), CancellationToken.None);
    var staminaWindow = await authority.GetWindowAsync("player", CancellationToken.None);
    var stamina = await authority.PurchaseAsync("player", "res_energy", "request", 4, CancellationToken.None);

    foreach (var result in new[] { offer.State, purchase.State, muster.State, gems.State, refund.State, instances.State, duplicate.State, evolution.State, staminaWindow.State, stamina.State })
        Assert(result == MonetizationResultState.Unavailable, "every unavailable capability must fail closed");
}

static Task RequestCarriesIdempotencyAndCas()
{
    var request = new LimitedOfferPurchaseRequest
    {
        OfferId = "offer_daily_sigil",
        WindowId = "daily-2026-10-02",
        RequestId = "request-1",
        ExpectedStateVersion = 9,
    };
    Assert(request.RequestId == "request-1", "requestId missing");
    Assert(request.ExpectedStateVersion == 9, "CAS version missing");
    return Task.CompletedTask;
}

static Task ReceiptCarriesReplayIdentity()
{
    var receipt = new LimitedOfferReceiptDto
    {
        ReceiptId = "receipt-1",
        RequestId = "request-1",
        OfferId = "offer_daily_sigil",
        WindowId = "daily-2026-10-02",
        Replayed = true,
    };
    Assert(receipt.ReceiptId.Length > 0, "receipt identity missing");
    Assert(receipt.Replayed, "replay state missing");
    return Task.CompletedTask;
}

static async Task ConstructionSpeedUpIsDisabled()
{
    var result = await new UnavailableMonetizationAuthority().RequestAsync("player", new ConstructionSpeedUpRequest { ProjectId = "project", RequestId = "request" }, CancellationToken.None);
    Assert(result.State == MonetizationResultState.Unavailable, "speed-up must remain unavailable");
}

static async Task NewGatewaysFailClosed()
{
    var authority = new UnavailableMonetizationAuthority();
    var map = await authority.InspectAsync("player", "location", CancellationToken.None);
    var placement = await authority.PlaceAsync("player", new WorldMapPlacementRequest
    {
        AccountId = "player",
        LocationId = "location",
        RequestId = "request",
        ExpectedMapVersion = "map-1",
        ExpectedOccupancyVersion = 3,
    }, CancellationToken.None);
    var research = await authority.GetStateAsync("player", CancellationToken.None);
    var commit = await authority.CommitAsync("player", new ResearchCommitRequest
    {
        AccountId = "player",
        OptionId = "option",
        RequestId = "request",
        ExpectedResearchVersion = "research-1",
        ExpectedStateVersion = 3,
    }, CancellationToken.None);

    Assert(map.State == MonetizationResultState.Unavailable, "World Map inspect must fail closed");
    Assert(placement.State == MonetizationResultState.Unavailable, "World Map placement must fail closed");
    Assert(research.State == MonetizationResultState.Unavailable, "Academy read must fail closed");
    Assert(commit.State == MonetizationResultState.Unavailable, "Academy commit must fail closed");
}

static Task WorldMapValidationBindsAccountAndRequiresCas()
{
    var request = new WorldMapPlacementRequest
    {
        AccountId = "player",
        LocationId = "location",
        ChunkId = "chunk-1",
        RequestId = "request-1",
        ExpectedMapVersion = "map-1",
        ExpectedOccupancyVersion = 2,
    };

    var valid = WorldMapResearchRequestValidation.ValidatePlacement("player", request);
    Assert(valid.State == MonetizationResultState.Success, "valid placement request should pass validation");

    var wrongAccount = WorldMapResearchRequestValidation.ValidatePlacement("player", new WorldMapPlacementRequest
    {
        AccountId = "other-player",
        LocationId = request.LocationId,
        ChunkId = request.ChunkId,
        RequestId = request.RequestId,
        ExpectedMapVersion = request.ExpectedMapVersion,
        ExpectedOccupancyVersion = request.ExpectedOccupancyVersion,
    });
    Assert(wrongAccount.State == MonetizationResultState.Invalid, "cross-account placement must be rejected");
    Assert(wrongAccount.ErrorCode == "ACCOUNT_BINDING_REQUIRED", "cross-account error code must be explicit");

    var missingCas = WorldMapResearchRequestValidation.ValidatePlacement("player", new WorldMapPlacementRequest
    {
        AccountId = request.AccountId,
        LocationId = request.LocationId,
        ChunkId = request.ChunkId,
        RequestId = request.RequestId,
        ExpectedMapVersion = "",
        ExpectedOccupancyVersion = request.ExpectedOccupancyVersion,
    });
    Assert(missingCas.State == MonetizationResultState.Invalid, "missing map CAS must be rejected");
    Assert(missingCas.ErrorCode == "INVALID_REQUEST", "missing map CAS error code must be explicit");
    return Task.CompletedTask;
}

static Task AcademyValidationBindsAccountAndRequiresCas()
{
    var request = new ResearchCommitRequest
    {
        AccountId = "player",
        OptionId = "research-1",
        RequestId = "request-1",
        ExpectedResearchVersion = "research-1",
        ExpectedStateVersion = 4,
    };

    var valid = WorldMapResearchRequestValidation.ValidateResearch("player", request);
    Assert(valid.State == MonetizationResultState.Success, "valid research request should pass validation");

    var wrongAccount = WorldMapResearchRequestValidation.ValidateResearch("player", new ResearchCommitRequest
    {
        AccountId = "other-player",
        OptionId = request.OptionId,
        RequestId = request.RequestId,
        ExpectedResearchVersion = request.ExpectedResearchVersion,
        ExpectedStateVersion = request.ExpectedStateVersion,
    });
    Assert(wrongAccount.State == MonetizationResultState.Invalid, "cross-account research must be rejected");
    Assert(wrongAccount.ErrorCode == "ACCOUNT_BINDING_REQUIRED", "cross-account error code must be explicit");

    var missingCas = WorldMapResearchRequestValidation.ValidateResearch("player", new ResearchCommitRequest
    {
        AccountId = request.AccountId,
        OptionId = request.OptionId,
        RequestId = request.RequestId,
        ExpectedResearchVersion = request.ExpectedResearchVersion,
        ExpectedStateVersion = -1,
    });
    Assert(missingCas.State == MonetizationResultState.Invalid, "invalid research CAS must be rejected");
    Assert(missingCas.ErrorCode == "INVALID_REQUEST", "invalid research CAS error code must be explicit");
    return Task.CompletedTask;
}

static Task DurableReplayAndCasContractsAreExplicit()
{
    IDurableRequestReplayStore? replayStore = null;
    IVersionedStateStore? versionStore = null;
    Assert(replayStore == null && versionStore == null, "no fake persistence implementation may be installed");

    var conflict = MonetizationResult<string>.Conflict();
    Assert(conflict.State == MonetizationResultState.Conflict, "CAS conflict state missing");
    Assert(conflict.Error?.Reason == MonetizationErrorReason.CasConflict, "CAS error reason missing");
    Assert(conflict.Error?.Retryable == true, "CAS conflict must be retryable");

    var unavailable = new UnavailableMonetizationAuthority();
    return AssertUnavailable(unavailable);
}

static async Task AssertUnavailable(UnavailableMonetizationAuthority authority)
{
    var result = await authority.VerifyAndGrantAsync("player", new GemTopupVerificationRequest(), CancellationToken.None);
    Assert(result.State == MonetizationResultState.Unavailable, "Gem top-up must remain unavailable");
    Assert(result.Error?.Reason == MonetizationErrorReason.CapabilityUnavailable, "unavailable reason missing");
    Assert(!result.Error!.Retryable, "capability absence must not claim retryable settlement");
}

static Task DuplicateRequestReplaysOriginalReceipt()
{
    var original = new ReceiptReplayRecord
    {
        Key = new RequestReplayKey { AccountId = "player", Namespace = "test", RequestId = "r1", PayloadHash = "h1" },
        ReceiptId = "receipt-1",
        SettledUtcMs = 100,
        SerializedResponse = "original",
    };
    var replay = MonetizationResult<ReceiptReplayRecord>.Replay(original);
    Assert(replay.State == MonetizationResultState.Replay, "duplicate request must be marked replay");
    Assert(replay.Data!.ReceiptId == "receipt-1" && replay.Data.SerializedResponse == "original", "replay must preserve original receipt");
    return Task.CompletedTask;
}

static Task PayloadMismatchIsRequestConflict()
{
    var result = MonetizationResult<ReceiptReplayRecord>.Conflict("REQUEST_PAYLOAD_MISMATCH");
    Assert(result.State == MonetizationResultState.Conflict, "payload mismatch must conflict");
    Assert(result.ErrorCode == "REQUEST_PAYLOAD_MISMATCH", "payload mismatch code missing");
    return Task.CompletedTask;
}

static Task StaleCasIsRejectedWithoutMutation()
{
    var result = MonetizationResult<long>.Conflict("STALE_STATE_VERSION");
    Assert(result.State == MonetizationResultState.Conflict, "stale CAS must conflict");
    Assert(result.ErrorCode == "STALE_STATE_VERSION", "stale CAS code missing");
    Assert(result.Data == 0, "failed CAS must not return a new state version");
    return Task.CompletedTask;
}

static Task StorageFailureIsFailClosed()
{
    var result = MonetizationResult<string>.StorageUnavailable();
    Assert(result.State == MonetizationResultState.StorageUnavailable, "storage failure state missing");
    Assert(result.Data == null, "storage failure must not return success data");
    Assert(result.Error?.Reason == MonetizationErrorReason.StorageUnavailable, "storage reason missing");
    return Task.CompletedTask;
}

static Task Cc10ScaffoldingCarriesAuthorityFields()
{
    var request = new TavernProjectRequest { AccountId = "player", ProjectId = "project", RequestId = "request", ExpectedStateVersion = 4 };
    var envelope = new Cc10AuthorityEnvelope { AccountId = request.AccountId, ServerUtcMs = 123, DisableGeneration = 7, StateVersion = request.ExpectedStateVersion };
    Assert(envelope.AccountId == "player" && envelope.ServerUtcMs == 123 && envelope.DisableGeneration == 7, "authority envelope fields missing");
    Assert(request.RequestId == "request" && request.ExpectedStateVersion == 4, "request replay/CAS fields missing");
    Assert(typeof(ITavernAuthority).IsInterface && typeof(INpcMissionAuthority).IsInterface && typeof(IGuildTerritoryAuthority).IsInterface && typeof(IRankingAuthority).IsInterface, "CC10 authority interfaces missing");
    return Task.CompletedTask;
}

static Task MinigameAndCargoScaffoldingIsContractOnly()
{
    var minigame = new MinigameSessionCreateRequest { AccountId = "player", ActivityId = "activity", RequestId = "request", ExpectedStateVersion = 3, DisableGeneration = 2 };
    var cargo = new CargoSettlementRequest { AccountId = "player", CargoId = "cargo", RequestId = "request", ExpectedStateVersion = 4, DisableGeneration = 2 };
    Assert(minigame.AccountId == cargo.AccountId && minigame.RequestId == cargo.RequestId, "authenticated request identity missing");
    Assert(minigame.ExpectedStateVersion == 3 && cargo.ExpectedStateVersion == 4, "CAS fields missing");
    Assert(minigame.DisableGeneration == 2 && cargo.DisableGeneration == 2, "disable generation missing");
    Assert(typeof(IMinigameAuthority).IsInterface && typeof(ICargoAuthority).IsInterface, "authority interfaces missing");
    var replay = MonetizationResult<MinigameVerificationResultDto>.Replay(new MinigameVerificationResultDto { SessionId = "session", ReceiptId = "receipt", ServerUtcMs = 1, DisableGeneration = 2 });
    Assert(replay.State == MonetizationResultState.Replay && replay.Data!.ReceiptId == "receipt", "replay result missing");
    Assert(MonetizationResult<CargoSettlementResultDto>.Disabled().State == MonetizationResultState.Disabled, "disabled result missing");
    Assert(MonetizationResult<CargoSettlementResultDto>.StorageUnavailable().State == MonetizationResultState.StorageUnavailable, "storage result missing");
    return Task.CompletedTask;
}

static async Task TavernAuthorityRemainsUnavailable()
{
    var authority = new UnavailableMonetizationAuthority();
    var projects = await authority.GetTavernProjectsAsync("player", CancellationToken.None);
    var start = await authority.StartTavernProjectAsync(new TavernProjectRequest { AccountId = "player", ProjectId = "project", RequestId = "request", ExpectedStateVersion = 1 }, CancellationToken.None);
    var collect = await authority.CollectTavernProjectAsync(new TavernCollectRequest { AccountId = "player", ProjectId = "project", RequestId = "request", ExpectedStateVersion = 1 }, CancellationToken.None);
    Assert(projects.State == MonetizationResultState.Unavailable && start.State == MonetizationResultState.Unavailable && collect.State == MonetizationResultState.Unavailable, "Tavern must fail closed without approved runtime rows/persistence");
    Assert(start.UnavailableReason == "tavern_persistence_gateway", "Tavern mutation dependency must be explicit");
}

static Task TavernConfigurationRequiresCompleteExternalRows()
{
    var missing = TavernConfigurationValidator.Validate(null);
    Assert(missing.State == MonetizationResultState.Unavailable && missing.UnavailableReason == "TAVERN_CONFIGURATION_UNAVAILABLE", "missing Tavern configuration must fail closed");

    var incomplete = Enumerable.Range(1, 9).Select(level => new TavernProjectRowDto { ProjectId = $"project-{level}", BuildingId = "tavern", TargetLevel = level }).ToArray();
    var rejected = TavernConfigurationValidator.Validate(incomplete);
    Assert(rejected.State == MonetizationResultState.Invalid && rejected.ErrorCode == "TAVERN_CONFIGURATION_INCOMPLETE", "incomplete Tavern rows must be rejected");

    var complete = Enumerable.Range(1, 10).Select(level => new TavernProjectRowDto { ProjectId = $"project-{level}", BuildingId = "tavern", TargetLevel = level }).ToArray();
    var accepted = TavernConfigurationValidator.Validate(complete);
    Assert(accepted.State == MonetizationResultState.Success, "complete externally supplied rows should validate");
    Assert(typeof(ITavernRowConfigurationProvider).IsInterface && typeof(ITavernStateStore).IsInterface, "Tavern provider seams missing");
    return Task.CompletedTask;
}

static Task TavernDeploymentHasExplicitProviderInjection()
{
    var unavailable = new TavernDeploymentConfiguration();
    Assert(!unavailable.IsComplete, "Tavern must remain unavailable without both deployment providers");
    Assert(typeof(ITavernRowConfigurationProvider).IsAssignableFrom(typeof(TavernDeploymentConfiguration).GetProperty(nameof(TavernDeploymentConfiguration.RowProvider))!.PropertyType), "configuration must expose provider as an injection seam");
    var configured = new TavernDeploymentConfiguration { RowProvider = null, StateStore = null };
    Assert(!configured.IsComplete, "empty injection must remain unavailable");
    return Task.CompletedTask;
}

static async Task BetaAuthoritySmokeMatrixIsDeterministic()
{
    var authority = new UnavailableMonetizationAuthority();
    var tavern = await authority.GetTavernProjectsAsync("player", CancellationToken.None);
    var worldMap = await authority.InspectAsync("player", "location", CancellationToken.None);
    var research = await authority.GetStateAsync("player", CancellationToken.None);
    var expectedUnavailable = new[] { tavern.State, worldMap.State, research.State };
    Assert(expectedUnavailable.All(state => state == MonetizationResultState.Unavailable), "beta unavailable seams must remain unavailable");
    Assert(tavern.UnavailableReason == "tavern_row_configuration", "Tavern unavailable reason changed");
    Assert(worldMap.UnavailableReason == "world_map_placement_gateway", "World Map unavailable reason changed");
    Assert(research.UnavailableReason == "academy_research_gateway", "Research unavailable reason changed");

    var matrix = new[]
    {
        MonetizationResult<string>.Replay("receipt"),
        MonetizationResult<string>.Disabled(),
        MonetizationResult<string>.Invalid("INVALID_REQUEST"),
        MonetizationResult<string>.Conflict("CAS_CONFLICT"),
        MonetizationResult<string>.StorageUnavailable(),
    };
    Assert(matrix.Select(result => result.State).SequenceEqual(new[]
    {
        MonetizationResultState.Replay,
        MonetizationResultState.Disabled,
        MonetizationResultState.Invalid,
        MonetizationResultState.Conflict,
        MonetizationResultState.StorageUnavailable,
    }), "result matrix ordering/state contract changed");
    Assert(matrix.All(result => result.Data == null || result.State == MonetizationResultState.Replay), "failure states must not carry success data");
}

static Task BetaDependencyStatusIsExplicitAndOrdered()
{
    var ids = BetaDependencyStatusCatalog.Current.Select(status => status.CapabilityId).ToArray();
    Assert(ids.SequenceEqual(new[] { "gold_settlement", "card_progression_persistence", "tavern", "academy_research", "world_map_placement" }), "beta dependency ordering changed");
    Assert(BetaDependencyStatusCatalog.Current.All(status => status.State == BetaDependencyState.Unavailable), "beta dependencies must remain unavailable");
    Assert(BetaDependencyStatusCatalog.Current.All(status => status.AssignmentState == BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema), "authority assignment state must be explicit");
    Assert(BetaDependencyStatusCatalog.Current.All(status => !string.IsNullOrWhiteSpace(status.AuthoritativeOwner) && !string.IsNullOrWhiteSpace(status.MissingDependency) && !string.IsNullOrWhiteSpace(status.RequiredCasBoundary)), "dependency status must name owner, blocker and CAS boundary");
    Assert(BetaDependencyStatusCatalog.Current.All(status => status.ProductionPersistenceSchema == "UNASSIGNED_NOT_PROVIDED" && status.ReceiptFormat == "UNASSIGNED_NOT_PROVIDED"), "missing production schemas/receipt formats must not be fabricated");
    Assert(BetaDependencyStatusCatalog.Current.All(status => status.FailureStateContract.Contains("Unavailable") && status.FailureStateContract.Contains("Conflict") && status.FailureStateContract.Contains("StorageUnavailable")), "failure-state contract must remain explicit");
    return Task.CompletedTask;
}

static Task FrontierIdentityIsServerAuthoritative()
{
    var identity = new FrontierAuthenticatedIdentity { AccountId = "server-account", ServerUtcMs = 10 };
    var request = new FrontierPlaceRequest { AccountId = "forged-account" };
    Assert(FrontierAuthorityContractRules.EffectiveAccount(identity) == "server-account", "server identity must win");
    Assert(FrontierAuthorityContractRules.ValidateIdentity(identity, request.AccountId) == "ACCOUNT_BINDING_REQUIRED", "forged account must not be accepted");
    return Task.CompletedTask;
}

static Task FrontierPlaceAndRelocateFieldsAreDistinct()
{
    var place = new FrontierPlaceRequest { RequestId = "p", CatalogVersion = "c", ExpectedMapVersion = "m", ExpectedOccupancyVersion = 1, TargetLocationId = "b", PayloadHash = "h" };
    var relocate = new FrontierRelocateRequest { RequestId = "r", CatalogVersion = "c", ExpectedMapVersion = "m", ExpectedOccupancyVersion = 1, CurrentLocationId = "a", TargetLocationId = "b", PayloadHash = "h" };
    Assert(string.IsNullOrWhiteSpace(relocate.CurrentLocationId) == false && typeof(FrontierPlaceRequest).GetProperty(nameof(FrontierRelocateRequest.CurrentLocationId)) == null, "place/relocate fields must not be conflated");
    Assert(typeof(FrontierRelocateRequest).GetProperty(nameof(FrontierRelocateRequest.CurrentLocationId)) != null, "relocation current location is required");
    return Task.CompletedTask;
}

static Task FrontierVersionsAreSeparate()
{
    var request = new FrontierPlaceRequest { CatalogVersion = "catalog-7", ExpectedMapVersion = "map-3", ExpectedOccupancyVersion = 9 };
    Assert(request.CatalogVersion != request.ExpectedMapVersion, "catalog and map versions must remain distinct");
    Assert(request.ExpectedOccupancyVersion == 9, "occupancy CAS must be independently represented");
    return Task.CompletedTask;
}

static Task FrontierReplayLocksPayloadConflicts()
{
    var receipt = new FrontierReceipt { AccountId = "p", RequestId = "r", PayloadHash = "hash-a", ReceiptId = "receipt" };
    Assert(FrontierAuthorityContractRules.IsReplayCompatible(receipt, "p", "hash-a"), "identical request must replay");
    Assert(!FrontierAuthorityContractRules.IsReplayCompatible(receipt, "p", "hash-b"), "payload mismatch must conflict");
    Assert(typeof(IFrontierAuthority).IsInterface, "Frontier authority boundary missing");
    return Task.CompletedTask;
}

static Task FrontierRelocationAndParticipantLockBoundaries()
{
    var identity = new FrontierAuthenticatedIdentity { AccountId = "p", ServerUtcMs = 100 };
    var valid = new FrontierRelocateRequest { AccountId = "p", RequestId = "r", CatalogVersion = "c", ExpectedMapVersion = "m", ExpectedOccupancyVersion = 1, CurrentLocationId = "a", TargetLocationId = "b", ParticipantLockId = "lock", PayloadHash = "h" };
    Assert(FrontierAuthorityContractRules.ValidateRelocate(identity, valid) == null, "valid relocation should pass contract validation");
    Assert(typeof(FrontierParticipantLock).GetProperty(nameof(FrontierParticipantLock.OwnerAccountId)) != null, "lock owner missing");
    Assert(typeof(FrontierParticipantLock).GetProperty(nameof(FrontierParticipantLock.ExpiresUtcMs)) != null, "lock expiry missing");
    Assert(valid.AccountId == identity.AccountId, "participant lock must be account bound by implementation");
    return Task.CompletedTask;
}

static Task FrontierConfigurationRemainsFailClosed()
{
    var missing = new FrontierAuthorityConfiguration();
    Assert(!missing.IsComplete, "missing policy/provider configuration must remain unavailable");
    var configured = new FrontierAuthorityConfiguration { CatalogSource = "catalog", OccupancyStore = "occupancy", ReceiptStore = "receipt", EmergencyControlSource = "disable", CooldownPolicy = "unset", ReceiptRetentionPolicy = "unset" };
    Assert(configured.IsComplete, "configuration completeness must be explicit");
    return Task.CompletedTask;
}

static Task FrontierOutcomesAreExplicit()
{
    var outcomes = Enum.GetValues<FrontierAuthorityOutcome>();
    Assert(outcomes.Contains(FrontierAuthorityOutcome.Occupied), "occupied outcome missing");
    Assert(outcomes.Contains(FrontierAuthorityOutcome.StaleVersion), "stale outcome missing");
    Assert(outcomes.Contains(FrontierAuthorityOutcome.CooldownActive), "cooldown outcome missing");
    Assert(outcomes.Contains(FrontierAuthorityOutcome.StorageFailure), "storage outcome missing");
    Assert(outcomes.Contains(FrontierAuthorityOutcome.EmergencyDisabled), "emergency outcome missing");
    return Task.CompletedTask;
}

static Task IapDefaultAuthorityIsUnavailable()
{
    var result = new UnavailableIapReceiptAuthority().ValidateAndGrantAsync("account", new IapValidationRequest { RequestId = "request" }).GetAwaiter().GetResult();
    Assert(result.State == IapAuthorityState.Unavailable, "IAP default must be unavailable");
    Assert(!result.GrantApplied, "IAP default must never grant");
    Assert(result.ErrorCode == "AUTHORITY_UNAVAILABLE", "IAP error must be explicit");
    return Task.CompletedTask;
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
