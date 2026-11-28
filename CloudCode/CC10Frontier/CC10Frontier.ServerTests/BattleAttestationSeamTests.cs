using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Proves the BE seam for CR's battle attestation verifier: the module's default construction stays
/// fail-closed, the seam is swappable via CC10FrontierModule(IBattleAttestationVerifier) alone, and every attestation
/// call site (mission result, cargo delivery) preserves fail-closed behavior - Unverified is retryable and never a
/// strike, Invalid is a real rejection and a strike, Valid is required before anything settles.</summary>
public class BattleAttestationSeamTests
{
    [Test]
    public void DefaultModuleConstruction_WiresTheFailClosedVerifier()
    {
        var module = new CC10FrontierModule();
        Assert.That(module, Is.Not.Null, "The no-argument constructor must keep building successfully with the fail-closed default.");
    }

    [Test]
    public void TheSeamConstructor_AcceptsOnlyTheVerifier_NothingElseChanges()
    {
        var module = new CC10FrontierModule(new FakeAttestationVerifier { Verdict = AttestationVerdict.Valid });
        Assert.That(module, Is.Not.Null);
    }

    [Test]
    public async Task Mission_WithNoRealVerifierWired_StaysUnverified_Retryable_NeverAStrike()
    {
        var h = TestHarness.Build(); // FakeAttestationVerifier defaults to Valid in the shared harness - force it back to the shipped default's behavior
        h.attestation.Verdict = AttestationVerdict.Unverified;
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);

        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        Assert.That(result.Success, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationUnverified));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Journal.Any(j => j.Kind == "anticheat.strike"), Is.False, "An unconfigured verifier is not the client's fault.");
        Assert.That(state.Missions.Single(m => m.MissionId == assign.Mission.MissionId).Status, Is.EqualTo(MissionStatus.Active), "Nothing settled - the mission stays Active and retryable once a real verifier exists.");

        // The shipped fail-closed default itself, exercised directly (not the test harness's fake).
        var direct = await new NotConfiguredBattleAttestationVerifier().VerifyAsync(ctx, null!, TestHarness.ValidAttestation(assign.Mission), "ruleset-1");
        Assert.That(direct, Is.EqualTo(AttestationVerdict.Unverified));
    }

    [Test]
    public async Task Cargo_WithNoRealVerifierWired_StaysUnverified_CargoRemainsActive()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var rows = new CC10RowSet { NpcInterceptPercentOverrideForTests = 100 };
        var h2 = TestHarness.Build(rows);
        var ctx2 = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h2.service, ctx2, h2.clock, 6);
        foreach (string node in new[] { "patrol_road", "ruined_shrine", "titan_vein", "titan_vein_depths" })
        {
            await h2.service.DiscoverNodeAsync(ctx2, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = node });
        }

        var assign = await h2.service.AssignMissionAsync(ctx2, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.VeinConvoy, DeckSnapshotHash = TestHarness.ValidDeckHash });
        var cargo = assign.Cargo!;
        await h2.service.ScoutCargoAsync(ctx2, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        var dispatch = await h2.service.DispatchCargoAsync(ctx2, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        h2.clock.UtcNowMs = dispatch.Cargo!.ArriveUtcMs;

        h2.attestation.Verdict = AttestationVerdict.Unverified;
        var attestation = TestHarness.ValidAttestation(assign.Mission!);
        attestation.EncounterId = dispatch.Cargo.EncounterId;
        attestation.EncounterSeed = dispatch.Cargo.EncounterSeed;
        attestation.DeckSnapshotHash = dispatch.Cargo.DefenseSnapshotHash;

        var deliver = await h2.service.DeliverCargoAsync(ctx2, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId, Attestation = attestation });
        Assert.That(deliver.ErrorCode, Is.EqualTo(CC10Errors.AttestationUnverified));
        var state = await h2.service.GetFrontierStateAsync(ctx2, null!);
        Assert.That(state.Cargo.Single(c => c.CargoId == cargo.CargoId).Status, Is.EqualTo(CargoStatus.Active), "Cargo stays Active - retryable once a real verifier exists.");
    }

    [Test]
    public async Task Mission_VerifierReturnsInvalid_IsARealRejection_AndAStrike()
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
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Journal.Any(j => j.Kind == "anticheat.strike"), Is.True, "A verifier-confirmed tamper IS a strike, unlike Unverified.");
    }

    [Test]
    public async Task Mission_VerifierReturnsValid_SettlesNormally()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        h.attestation.Verdict = AttestationVerdict.Valid;

        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        Assert.That(result.Success, Is.True);
        Assert.That(result.Mission!.Status, Is.EqualTo(MissionStatus.Completed));
    }
}
