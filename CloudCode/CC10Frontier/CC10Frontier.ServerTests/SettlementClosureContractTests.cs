using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Coverage keyed directly to CC10_BETA_FULL_SCOPE_IMPLEMENTATION_CONTRACT_SETTLEMENT_CLOSURE_2026-09-27.md
/// (superseding doc, settlement/retry/clock/claim behavior): duplicate requests, conflicting requests, cap crossing,
/// rollback, reconnect, offline completion, two-client races, atomic settlement. Uses the same in-memory harness as
/// the other CC10 suites; each test title names the exact contract row it proves.</summary>
public class SettlementClosureContractTests
{
    private static async Task<(Harness h, FakeContext ctx, MissionDto mission)> ReadyPatrolMission()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(assign.Success, Is.True);
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        return (h, ctx, assign.Mission!);
    }

    // ---- "Same request ID after timeout/reconnect -> original response and receipt, no mutation" ----

    [Test]
    public async Task DuplicateRequest_SameRequestId_ReturnsOriginalReceipt_NoMutation()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });
        string requestId = TestHarness.Req();
        var first = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        var replay = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });

        Assert.That(replay.Success, Is.True);
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
        Assert.That(replay.StateVersion, Is.EqualTo(first.StateVersion));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(300), "The replay grants nothing further.");
    }

    // ---- "Same entity/attempt, different request ID after commit -> AlreadyCommitted, no mutation" ----

    [Test]
    public async Task ConflictingRequest_DifferentRequestIdAfterCommit_ReturnsAlreadyCommitted_NoMutation()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });
        await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });

        var again = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(again.Success, Is.False);
        Assert.That(again.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(300));
    }

    // ---- "Conflicting attestation for committed identity -> Conflict, no mutation" ----

    [Test]
    public async Task ConflictingAttestation_ForAnAlreadyResolvedMission_IsRejected_NoMutation()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        var first = TestHarness.ValidAttestation(mission, "attempt-original");
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = first });

        // A different, also well-formed attestation for the SAME mission/entity after it already resolved.
        var conflicting = TestHarness.ValidAttestation(mission, "attempt-different");
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = conflicting });
        Assert.That(result.Success, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.InvalidState), "Mission is no longer Active - the conflicting attempt cannot re-resolve it.");

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Missions.Single(m => m.MissionId == mission.MissionId).BattleAttemptId, Is.EqualTo("attempt-original"), "The originally-committed attestation is never overwritten.");
    }

    // ---- "GoldCapExceeded changes nothing: no Gold/Materials/Stamina/limit/journal/cargo/research/minigame/receipt" ----

    [Test]
    public async Task AtomicGoldCapRejection_TouchesNothing_MissionStaysCompletedAndRetryable()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 330 });
        await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 271 });
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });

        var before = await h.service.GetFrontierStateAsync(ctx, null!);
        var rejected = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(rejected.Success, Is.False);
        Assert.That(rejected.ErrorCode, Is.EqualTo(CC10Errors.GoldCapExceeded));
        Assert.That(rejected.Receipt, Is.Null, "No receipt is ever issued for a rejected claim.");

        var after = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(after.Gold.Cc10Gold, Is.EqualTo(before.Gold.Cc10Gold));
        Assert.That(after.Gold.ExpeditionGold, Is.EqualTo(before.Gold.ExpeditionGold));
        Assert.That(after.StateVersion, Is.EqualTo(before.StateVersion), "No state version advance on a rejected claim - nothing was committed.");
        Assert.That(after.Missions.Single(m => m.MissionId == mission.MissionId).Status, Is.EqualTo(MissionStatus.Completed), "The claim is retryable, not lost.");

        // Retry after the cap frees up (a new UTC day) succeeds and grants exactly once.
        h.clock.UtcNowMs = CC10Time.DayStartMs(h.clock.UtcNowMs) + CC10RowSet.Hours(24) + CC10RowSet.Minutes(1);
        var retried = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(retried.Success, Is.True);
        Assert.That(retried.Receipt!.GoldCredit, Is.EqualTo(300));
    }

    [Test]
    public async Task NoStaminaOrMaterialsDeduction_OnAssignmentRejection()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        // Locked (no Tavern level, no discovered node) -> both checks must fail before any Stamina is spent.
        var locked = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(locked.Success, Is.False);
        Assert.That(locked.Receipt, Is.Null);
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.StateVersion, Is.EqualTo(0), "A rejected assignment never advances state or spends Stamina.");
    }

    // ---- "Reconnect/restart: reload authoritative state, then retry the original request ID only" ----

    [Test]
    public async Task Reconnect_ReloadsAuthoritativeState_ThenTheOriginalRequestIdReplays()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });
        string requestId = TestHarness.Req();
        var beforeDisconnect = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        Assert.That(beforeDisconnect.Success, Is.True);

        // Simulate reconnect: a fresh service instance sharing only the persisted store, reloading state.
        var reconnected = new CC10FrontierService(h.store, h.clock, h.signer, h.disable, new StaticCC10RowCatalog(), h.attestation, h.minigame, h.operators);
        var snapshot = await reconnected.GetFrontierStateAsync(ctx, null!);
        Assert.That(snapshot.StateVersion, Is.EqualTo(beforeDisconnect.StateVersion));

        var retried = await reconnected.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        Assert.That(retried.Replayed, Is.True);
        Assert.That(retried.Receipt!.ReceiptId, Is.EqualTo(beforeDisconnect.Receipt!.ReceiptId));
    }

    [Test]
    public async Task Reconnect_WithAStaleAuthorityGeneration_IsRejectedAuthorityStale_ThenSucceedsAfterReload()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        h.disable.State!.Generation = 3;
        var stale = await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road", ExpectedAuthorityGeneration = 1 });
        Assert.That(stale.ErrorCode, Is.EqualTo(CC10Errors.AuthorityStale));
        Assert.That(stale.AuthorityGeneration, Is.EqualTo(3), "The reload target: the response carries the real generation.");

        var reloaded = await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road", ExpectedAuthorityGeneration = 3 });
        Assert.That(reloaded.Success, Is.True);
    }

    // ---- "Offline: read-only; no start, spend, complete, refresh, intercept, settle, or claim is accepted" ----

    [TestCase("start")]
    [TestCase("claim")]
    public async Task OfflineCompletion_IsRejected_UnlessItReplaysAnAlreadyAcceptedRequestId(string mode)
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });

        if (mode == "start")
        {
            var offlineAssign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.RelicRescue, DeckSnapshotHash = TestHarness.ValidDeckHash, OfflineQueued = true });
            Assert.That(offlineAssign.ErrorCode, Is.EqualTo(CC10Errors.OfflineClaimRejected));
            return;
        }

        var offlineClaim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, OfflineQueued = true });
        Assert.That(offlineClaim.ErrorCode, Is.EqualTo(CC10Errors.OfflineClaimRejected));

        // The exception the contract itself carves out: a request built and accepted while online, whose response was
        // lost, may be resubmitted flagged offline and still replays (never a NEW mutation while offline).
        string requestId = TestHarness.Req();
        var onlineClaim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        Assert.That(onlineClaim.Success, Is.True);
        var offlineReplay = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId, OfflineQueued = true });
        Assert.That(offlineReplay.Success, Is.True);
        Assert.That(offlineReplay.Replayed, Is.True);
    }

    // ---- "Two clients at version 18: first valid CAS commits 19; the other gets AlreadyCommitted or Conflict. Spends/grants nothing." ----

    [Test]
    public async Task TwoClientRace_OnTheSameClaim_LoserSpendsAndGrantsNothing()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });

        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True);
        };
        var loser = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });

        Assert.That(loser.Success, Is.False);
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted).Or.EqualTo(CC10Errors.Conflict));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(300), "Exactly one grant reached the wallet.");
    }

    // ---- "Any failure before StateAndWalletCommitted mutates nothing" (atomic settlement / rollback) ----

    [Test]
    public async Task AtomicSettlement_StorageFailureBeforeCommit_MutatesNothing_RetrySucceedsExactlyOnce()
    {
        var (h, ctx, mission) = await ReadyPatrolMission();
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = TestHarness.ValidAttestation(mission) });

        h.store.FailNextSaveCount = 1;
        string requestId = TestHarness.Req();
        var failed = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        Assert.That(failed.Success, Is.False);
        Assert.That(failed.Receipt, Is.Null);

        var afterFailure = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(afterFailure.Gold.Cc10Gold, Is.EqualTo(0), "The failed commit left no partial write.");

        var retried = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = requestId, MissionId = mission.MissionId });
        Assert.That(retried.Success, Is.True);
        var afterRetry = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(afterRetry.Gold.Cc10Gold, Is.EqualTo(300), "Exactly one grant, from the retry.");
    }

    [Test]
    public async Task ServerUtc_EveryMutatingResponse_CarriesUtcDayKeyAuthorityGenerationAndStateVersion()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var result = await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(result.ServerUtcMs, Is.EqualTo(h.clock.UtcNowMs));
        Assert.That(result.UtcDayKey, Is.EqualTo(CC10Time.DayKey(h.clock.UtcNowMs)));
        Assert.That(result.AuthorityGeneration, Is.EqualTo(0));
        Assert.That(result.StateVersion, Is.EqualTo(1));
    }
}
