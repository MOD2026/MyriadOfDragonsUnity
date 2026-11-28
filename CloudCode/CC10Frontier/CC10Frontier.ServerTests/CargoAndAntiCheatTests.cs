using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public class CargoAndAntiCheatTests
{
    private static async Task<(Harness h, FakeContext ctx, CargoDto cargo, MissionDto mission)> SetUpConvoyAsync(Harness h, FakeContext ctx)
    {
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 6); // Convoy unlocks at Tavern level 6
        foreach (string node in new[] { "patrol_road", "ruined_shrine", "titan_vein", "titan_vein_depths" })
        {
            await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = node });
        }

        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.VeinConvoy, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(assign.Success, Is.True, assign.ErrorCode);
        return (h, ctx, assign.Cargo!, assign.Mission!);
    }

    [Test]
    public async Task AssignConvoy_OpensCargoInAcceptedState_WithTheLockedHaul()
    {
        var (h, ctx, cargo, mission) = await SetUpConvoyAsync(TestHarness.Build(), TestHarness.Ctx());
        Assert.That(cargo.Status, Is.EqualTo(CargoStatus.Accepted));
        Assert.That(cargo.HaulGold, Is.EqualTo(300));
        Assert.That(cargo.HaulMaterials, Is.EqualTo(200));
        Assert.That(mission.CargoId, Is.EqualTo(cargo.CargoId));
        Assert.That(cargo.RaidDayKey, Is.Not.Null);
        Assert.That(cargo.RaidIndex, Is.EqualTo(0));
        Assert.That(cargo.RaidSeed, Is.Not.Null.And.Not.Empty);
        Assert.That(cargo.EncounterSeed, Is.EqualTo(cargo.RaidSeed));
    }

    [Test]
    public async Task Cargo_FullHappyPath_ScoutDispatchDeliverClaim_SettlesTheHaulOnce()
    {
        var (h, ctx, cargo, mission) = await SetUpConvoyAsync(TestHarness.Build(new CC10RowSet { NpcInterceptPercentOverrideForTests = 0 }), TestHarness.Ctx());
        var scout = await h.service.ScoutCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(scout.Success, Is.True);
        Assert.That(scout.Cargo!.Status, Is.EqualTo(CargoStatus.Scouting));
        Assert.That(scout.Cargo.EncounterRequired, Is.False, "Forced to 0% for this deterministic happy-path test.");

        var dispatch = await h.service.DispatchCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(dispatch.Success, Is.True);
        Assert.That(dispatch.Cargo!.Status, Is.EqualTo(CargoStatus.Active));

        var earlyDeliver = await h.service.DeliverCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(earlyDeliver.ErrorCode, Is.EqualTo(CC10Errors.NotReady));

        h.clock.UtcNowMs = dispatch.Cargo.ArriveUtcMs;
        var deliver = await h.service.DeliverCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(deliver.Success, Is.True);
        Assert.That(deliver.Cargo!.Status, Is.EqualTo(CargoStatus.Delivered));
        Assert.That(deliver.Mission!.Status, Is.EqualTo(MissionStatus.Completed));

        var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(claim.Success, Is.True);
        Assert.That(claim.Cargo!.Status, Is.EqualTo(CargoStatus.Claimed));
        Assert.That(claim.Receipt!.GoldCredit, Is.EqualTo(300));
    }

    [Test]
    public async Task Cargo_Expired_IsATerminal_AndForfeitsOnlyTheUnsettledHaul_NoPermanentLoss()
    {
        var (h, ctx, cargo, mission) = await SetUpConvoyAsync(TestHarness.Build(), TestHarness.Ctx());
        var before = await h.service.GetFrontierStateAsync(ctx, null!);
        h.clock.UtcNowMs = cargo.ExpiresUtcMs + 1;

        var scoutAfterExpiry = await h.service.ScoutCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(scoutAfterExpiry.ErrorCode, Is.EqualTo(CC10Errors.CargoExpired));

        var after = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(after.Cargo.Single(c => c.CargoId == cargo.CargoId).Status, Is.EqualTo(CargoStatus.Expired));
        Assert.That(after.Missions.Single(m => m.MissionId == mission.MissionId).Status, Is.EqualTo(MissionStatus.Expired));
        Assert.That(after.Gold.Cc10Gold, Is.EqualTo(before.Gold.Cc10Gold), "Only the unsettled haul (never in the wallet) is forfeited - nothing already-owned is touched.");
    }

    [Test]
    public async Task Cargo_Interception_IsTerminal_MissionFailed_NoHaulSettled()
    {
        var rows = new CC10RowSet { NpcInterceptPercentOverrideForTests = 100 };
        var (h, ctx, cargo, mission) = await SetUpConvoyAsync(TestHarness.Build(rows), TestHarness.Ctx());
        var scout = await h.service.ScoutCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(scout.Cargo!.EncounterRequired, Is.True);
        var dispatch = await h.service.DispatchCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        h.clock.UtcNowMs = dispatch.Cargo!.ArriveUtcMs;

        var losingAttestation = TestHarness.ValidAttestation(mission, "cargo-attempt-1");
        losingAttestation.MissionId = mission.MissionId;
        losingAttestation.EncounterId = dispatch.Cargo.EncounterId;
        losingAttestation.EncounterSeed = dispatch.Cargo.EncounterSeed;
        losingAttestation.DeckSnapshotHash = dispatch.Cargo.DefenseSnapshotHash;
        losingAttestation.Outcome = BattleOutcome.Loss;

        var deliver = await h.service.DeliverCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId, Attestation = losingAttestation });
        Assert.That(deliver.Success, Is.True, "Loss is a valid, verified outcome - the call itself succeeds.");
        Assert.That(deliver.Cargo!.Status, Is.EqualTo(CargoStatus.Intercepted));
        Assert.That(deliver.Mission!.Status, Is.EqualTo(MissionStatus.Failed));

        var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.InvalidState), "A failed mission is never claimable.");
    }

    [Test]
    public async Task Cargo_AbandonBeforeDelivery_ForfeitsOnlyTheHaul()
    {
        var (h, ctx, cargo, mission) = await SetUpConvoyAsync(TestHarness.Build(), TestHarness.Ctx());
        var abandon = await h.service.AbandonCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(abandon.Success, Is.True);
        Assert.That(abandon.Cargo!.Status, Is.EqualTo(CargoStatus.Abandoned));
        Assert.That(abandon.Mission!.Status, Is.EqualTo(MissionStatus.Abandoned));
    }

    // ---- anti-cheat / tamper strikes

    [Test]
    public async Task Mission_AttestationNotBoundToTheServerIssuedEncounter_IsRejected_AndCountsAsAStrike()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);

        var tampered = TestHarness.ValidAttestation(assign.Mission!);
        tampered.EncounterSeed = "not-the-real-seed";
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = tampered });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Journal.Any(j => j.Kind == "anticheat.strike"), Is.True, "The strike is persisted even though the command itself failed.");
    }

    [Test]
    public async Task Mission_ThreeTamperStrikes_LocksFurtherMissionAndCargoCommands()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });

        for (int i = 0; i < 3; i++)
        {
            var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
            h.clock.UtcNowMs += CC10RowSet.Minutes(31);
            var tampered = TestHarness.ValidAttestation(assign.Mission!, "tamper-" + i);
            tampered.MatchResultHash = "not-a-hash";
            var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = tampered });
            Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));
            await h.service.AbandonMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });
            if (i < 2)
            {
                h.clock.UtcNowMs += CC10RowSet.Hours(8) + 1;
            }
        }

        var locked = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(locked.ErrorCode, Is.EqualTo(CC10Errors.TamperLocked));
    }

    [Test]
    public async Task Mission_AttestationVerifierRejectsIt_IsInvalid_AndCountsAsAStrike()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        h.attestation.Verdict = AttestationVerdict.Invalid;

        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));
    }

    [Test]
    public async Task Mission_AttestationVerifierUnavailable_FailsClosed_RetryableNotAStrike()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        h.attestation.Verdict = AttestationVerdict.Unverified;

        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationUnverified));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Journal.Any(j => j.Kind == "anticheat.strike"), Is.False, "An unavailable verifier is not the client's fault - no strike.");
    }

    [Test]
    public async Task Mission_ReusedBattleAttemptId_IsRejected()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var first = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = first.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(first.Mission, "shared-attempt") });
        await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = first.Mission.MissionId });

        h.clock.UtcNowMs += CC10RowSet.Hours(8) + 1;
        var second = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        var attestation = TestHarness.ValidAttestation(second.Mission!, "shared-attempt");
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = second.Mission!.MissionId, Attestation = attestation });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttemptAlreadyUsed));
    }
}
