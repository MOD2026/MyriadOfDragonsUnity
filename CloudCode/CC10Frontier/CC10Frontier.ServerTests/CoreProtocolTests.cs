using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>The shared authority-rule pipeline: requestId idempotency, duplicate claims, CAS races, rollback safety,
/// reconnect/offline rejection, clock abuse and emergency disable, exercised through a plain command (DiscoverNode)
/// so these tests do not depend on any one system's own rules.</summary>
public class CoreProtocolTests
{
    private static async Task<CC10CommandResult> DiscoverHub(Harness h, string requestId, bool offline = false, long? expectedVersion = null, long? expectedGeneration = null) =>
        await h.service.DiscoverNodeAsync(TestHarness.Ctx(), null!, new NodeRequest { RequestId = requestId, NodeId = "patrol_road", OfflineQueued = offline, ExpectedStateVersion = expectedVersion, ExpectedAuthorityGeneration = expectedGeneration });

    // ---- request id / idempotency

    [TestCase("")]
    [TestCase("short")]
    [TestCase("bad id with spaces")]
    [TestCase(null)]
    public async Task InvalidRequestId_IsRejected_WithoutMutation(string? requestId)
    {
        var h = TestHarness.Build();
        var result = await DiscoverHub(h, requestId!);
        Assert.That(result.Success, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.InvalidRequestId));
        Assert.That(h.store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task DuplicateRequestId_ReplaysTheOriginalReceipt_NoSecondMutation()
    {
        var h = TestHarness.Build();
        string requestId = TestHarness.Req();
        var first = await DiscoverHub(h, requestId);
        var second = await DiscoverHub(h, requestId);

        Assert.That(first.Success, Is.True);
        Assert.That(second.Success, Is.True);
        Assert.That(second.Replayed, Is.True);
        Assert.That(second.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
        Assert.That(second.StateVersion, Is.EqualTo(first.StateVersion), "A replay must not advance state.");
        Assert.That(h.store.SaveCount, Is.EqualTo(1));
    }

    [Test]
    public async Task RequestIdReusedForADifferentAction_IsRejected()
    {
        var h = TestHarness.Build();
        string requestId = TestHarness.Req();
        await DiscoverHub(h, requestId);
        var result = await h.service.StartTavernUpgradeAsync(TestHarness.Ctx(), null!, new CC10Request { RequestId = requestId });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.RequestIdReused));
    }

    // ---- duplicate claims (namespace/entity/attempt/reward/version receipt uniqueness)

    [Test]
    public async Task SameEntityDiscoveredTwice_DifferentRequestIds_ReturnsAlreadyCommitted_WithTheOriginalReceipt()
    {
        var h = TestHarness.Build();
        var first = await DiscoverHub(h, TestHarness.Req());
        var second = await DiscoverHub(h, TestHarness.Req());
        Assert.That(second.Success, Is.False);
        Assert.That(second.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
        Assert.That(second.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    // ---- compare-and-swap / two-client races

    [Test]
    public async Task StaleExpectedStateVersion_IsRejectedAsConflict_WithoutMutation()
    {
        var h = TestHarness.Build();
        var result = await DiscoverHub(h, TestHarness.Req(), expectedVersion: 999);
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.Conflict));
        Assert.That(h.store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task TwoClientsRaceTheSameDocument_FirstValidCasWins_LoserGetsConflictWithFreshVersion()
    {
        var h = TestHarness.Build();
        // Prime discovery via the neighbour so a second, different entity write is available to race over.
        await DiscoverHub(h, TestHarness.Req());

        var raceCtx = TestHarness.Ctx();
        string loserRequestId = TestHarness.Req();
        // Both clients race to discover the SAME node with DIFFERENT requestIds - the real "two clients act on the same
        // entity at once" shape. Each computes its own transition from the version it loaded; only the first Save commits.
        var request = new NodeRequest { RequestId = loserRequestId, NodeId = "ruined_shrine" };
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.DiscoverNodeAsync(raceCtx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "ruined_shrine" }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True, "The genuinely-first writer commits.");
        };
        var loser = await h.service.DiscoverNodeAsync(raceCtx, null!, request);

        Assert.That(loser.Success, Is.False, "The second writer's stale-version commit must not silently overwrite the winner's.");
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict));
        var afterRace = await h.service.GetFrontierStateAsync(raceCtx, null!);
        Assert.That(loser.StateVersion, Is.EqualTo(afterRace.StateVersion), "The rejection carries the winner's fresh state version.");
        Assert.That(afterRace.Nodes.Single(n => n.NodeId == "ruined_shrine").Discovered, Is.True, "The winner's mutation committed exactly once.");

        var retried = await h.service.DiscoverNodeAsync(raceCtx, null!, new NodeRequest { RequestId = loserRequestId, NodeId = "ruined_shrine" });
        Assert.That(retried.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted), "Retrying the loser's own requestId against the now-current state finds the entity already discovered by the winner.");
    }

    [Test]
    public async Task RacingDuplicateOfTheSameRequestId_ReplaysInsteadOfDoubleCommitting()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        string requestId = TestHarness.Req();
        var request = new NodeRequest { RequestId = requestId, NodeId = "patrol_road" };
        // Set the hook BEFORE calling, since this in-memory pipeline runs synchronously to completion: the hook must be
        // armed before the outer call's own first SaveAsync, not after.
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var inner = h.service.DiscoverNodeAsync(ctx, null!, request).GetAwaiter().GetResult();
            Assert.That(inner.Success, Is.True, "The genuinely-first racer (same requestId) commits normally.");
        };
        var result = await h.service.DiscoverNodeAsync(ctx, null!, request);
        Assert.That(result.Success, Is.True);
        Assert.That(result.Replayed, Is.True, "The second physical call for the same requestId must replay, never re-mutate.");
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.StateVersion, Is.EqualTo(1), "Exactly one commit reached the store despite two racing physical calls for the same requestId.");
    }

    // ---- atomic rollback

    [Test]
    public async Task StorageFailureDuringCommit_LeavesNoPartialReceipt_RetrySucceedsOnce()
    {
        var h = TestHarness.Build();
        h.store.FailNextSaveCount = 1;
        string requestId = TestHarness.Req();
        var failed = await DiscoverHub(h, requestId);
        Assert.That(failed.ErrorCode, Is.EqualTo(CC10Errors.StorageUnavailable));

        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(state.Nodes.Single(n => n.NodeId == "patrol_road").Discovered, Is.False, "The failed save left no partial write.");
        Assert.That(state.StateVersion, Is.EqualTo(0));

        var retried = await DiscoverHub(h, requestId);
        Assert.That(retried.Success, Is.True, "The identical retry (same requestId) now succeeds as a fresh, real commit.");
        Assert.That(retried.Replayed, Is.False);

        var thirdCall = await DiscoverHub(h, requestId);
        Assert.That(thirdCall.Replayed, Is.True, "A further identical call now replays the receipt the retry created.");
    }

    [Test]
    public async Task SigningUnavailable_CommitsNothing_NoUnsignedReceiptIsEverIssued()
    {
        var h = TestHarness.Build();
        h.signer.Configured = false;
        var result = await DiscoverHub(h, TestHarness.Req());
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.SigningNotConfigured));
        Assert.That(h.store.SaveCount, Is.EqualTo(0));
    }

    // ---- reconnect / offline rejection

    [Test]
    public async Task OfflineQueuedCommand_IsRejected_UnlessItReplaysAnAlreadyCommittedRequestId()
    {
        var h = TestHarness.Build();
        var offlineFirst = await DiscoverHub(h, TestHarness.Req(), offline: true);
        Assert.That(offlineFirst.ErrorCode, Is.EqualTo(CC10Errors.OfflineClaimRejected));

        string requestId = TestHarness.Req();
        await DiscoverHub(h, requestId);
        var offlineReplay = await DiscoverHub(h, requestId, offline: true);
        Assert.That(offlineReplay.Success, Is.True);
        Assert.That(offlineReplay.Replayed, Is.True, "Reconnect may retry its own original requestId even while flagged offline.");
    }

    [Test]
    public async Task ReconnectWithStaleAuthorityGeneration_MustReloadBeforeItCanMutate()
    {
        var h = TestHarness.Build();
        h.disable.State!.Generation = 5;
        var stale = await DiscoverHub(h, TestHarness.Req(), expectedGeneration: 1);
        Assert.That(stale.ErrorCode, Is.EqualTo(CC10Errors.AuthorityStale));
        Assert.That(stale.AuthorityGeneration, Is.EqualTo(5), "The response carries the real generation so the client can resync.");

        var fresh = await DiscoverHub(h, TestHarness.Req(), expectedGeneration: 5);
        Assert.That(fresh.Success, Is.True);
    }

    // ---- clock rollback / advance abuse

    [Test]
    public async Task ClockRollback_BeyondTolerance_IsRejected_NoMutation()
    {
        var h = TestHarness.Build();
        await DiscoverHub(h, TestHarness.Req());
        h.clock.UtcNowMs -= 60_000;
        var result = await DiscoverHub(h, TestHarness.Req());
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.ClockRollback));
    }

    [Test]
    public async Task ClockAdvance_IsAccepted_AndBecomesTheNewFloor()
    {
        var h = TestHarness.Build();
        await DiscoverHub(h, TestHarness.Req());
        h.clock.UtcNowMs += 1_000_000;
        var result = await DiscoverHub(h, TestHarness.Req());
        Assert.That(result.Success || result.ErrorCode == CC10Errors.AlreadyCommitted); // hub already discovered; either is fine here
        Assert.That(result.ServerUtcMs, Is.EqualTo(h.clock.UtcNowMs));
    }

    [Test]
    public async Task SmallClockBackwardJitter_WithinTolerance_IsAccepted_ClampedToTheDocumentFloor()
    {
        var h = TestHarness.Build();
        var first = await DiscoverHub(h, TestHarness.Req());
        h.clock.UtcNowMs -= 500; // within ClockBackwardToleranceMs
        var request = new NodeRequest { RequestId = TestHarness.Req(), NodeId = "ruined_shrine" };
        var result = await h.service.DiscoverNodeAsync(TestHarness.Ctx(), null!, request);
        Assert.That(result.Success, Is.True);
        Assert.That(result.ServerUtcMs, Is.GreaterThanOrEqualTo(first.ServerUtcMs), "Effective time never moves the document's own clock backward.");
    }

    // ---- emergency disable

    [Test]
    public async Task DisabledSystem_RejectsNewMutations_WithoutChangingState()
    {
        var h = TestHarness.Build();
        h.disable.State!.Disabled.Add(CC10SystemId.WorldMap);
        var result = await DiscoverHub(h, TestHarness.Req());
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.SystemDisabled));
        Assert.That(h.store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task DisabledSystem_StillAllowsReads()
    {
        var h = TestHarness.Build();
        await DiscoverHub(h, TestHarness.Req());
        h.disable.State!.Disabled.Add(CC10SystemId.WorldMap);
        var snapshot = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(snapshot.Success, Is.True);
        Assert.That(snapshot.DisabledSystems, Contains.Item(CC10SystemId.WorldMap));
    }

    [Test]
    public async Task AllDisabled_RejectsEveryMutation_AllOtherSystemsToo()
    {
        var h = TestHarness.Build();
        h.disable.State!.AllDisabled = true;
        var result = await h.service.StartTavernUpgradeAsync(TestHarness.Ctx(), null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.SystemDisabled));
    }

    [Test]
    public async Task AuthorityUnavailable_FailsClosed_NoMutation()
    {
        var h = TestHarness.Build();
        h.disable.State = null;
        var result = await DiscoverHub(h, TestHarness.Req());
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));
        Assert.That(h.store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Unauthenticated_IsRejected_NoStoreAccess()
    {
        var h = TestHarness.Build();
        var result = await h.service.DiscoverNodeAsync(new FakeContext(null), null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "hub" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthenticationRequired));
        Assert.That(h.store.LoadCount, Is.EqualTo(0));
    }

    [Test]
    public void RowCatalog_MatchingTheLockedAuthority_Validates()
    {
        Assert.That(new CC10RowSet().Validate(), Is.Null);
    }

    [TestCase(901)]
    [TestCase(899)]
    public void RowCatalog_WithATamperedGoldCap_FailsValidation_ServiceRefusesToConstruct(int cap)
    {
        var rows = new CC10RowSet { GoldCapPerUtcDay = cap };
        Assert.That(rows.Validate(), Is.Not.Null);
        Assert.Throws<InvalidOperationException>(() => new CC10FrontierService(new FakeCC10Store(), new FakeCC10Clock(), new FakeSigner(), new FakeDisableConfig(), new StaticCC10RowCatalog(rows)));
    }
}
