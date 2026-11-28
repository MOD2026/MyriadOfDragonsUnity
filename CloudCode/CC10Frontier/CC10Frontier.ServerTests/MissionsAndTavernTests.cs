using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public class MissionsAndTavernTests
{
    // ---- tavern transitions

    [Test]
    public async Task Tavern_StartThenComplete_AdvancesOneLevel_MatchesLockedRowCosts()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var start = await h.service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(start.Success, Is.True);
        Assert.That(start.Tavern!.ActiveProject!.GoldCost, Is.EqualTo(200));
        Assert.That(start.Tavern.ActiveProject.MaterialsCost, Is.EqualTo(200));
        Assert.That(start.Receipt!.GoldDebit, Is.EqualTo(200));

        var early = await h.service.CompleteTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(early.ErrorCode, Is.EqualTo(CC10Errors.NotReady));

        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        var done = await h.service.CompleteTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(done.Success, Is.True);
        Assert.That(done.Tavern!.Level, Is.EqualTo(2));
        Assert.That(done.Tavern.ActiveProject, Is.Null);
    }

    [Test]
    public async Task Tavern_CannotStartASecondProjectWhileOneIsActive()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await h.service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        var second = await h.service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(second.ErrorCode, Is.EqualTo(CC10Errors.ProjectActive));
    }

    [Test]
    public async Task Tavern_FullTrack_ReachesLevel10_TotalsMatchTheLocked5400Rows()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        long totalGold = 0, totalMaterials = 0;
        for (int i = 1; i < 10; i++)
        {
            var start = await h.service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
            Assert.That(start.Success, Is.True, $"start level {i}");
            totalGold += start.Receipt!.GoldDebit;
            totalMaterials += start.Receipt.MaterialsDebit;
            h.clock.UtcNowMs += CC10RowSet.Minutes(500);
            var complete = await h.service.CompleteTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
            Assert.That(complete.Success, Is.True, $"complete level {i}");
        }

        var final = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(final.Tavern.Level, Is.EqualTo(10));
        Assert.That(totalGold, Is.EqualTo(5400));
        Assert.That(totalMaterials, Is.EqualTo(5400));

        var overMax = await h.service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(overMax.ErrorCode, Is.EqualTo(CC10Errors.TavernMaxLevel));
    }

    // ---- mission unlock / lifecycle

    private static async Task<PlayerFrontierState> Nothing() => await Task.FromResult<PlayerFrontierState>(null!);

    [Test]
    public async Task Mission_LockedByTavernLevel_IsRejected()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var result = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.RelicRescue, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.MissionLocked), "Relic Rescue unlocks at Tavern level 4.");
    }

    [Test]
    public async Task Mission_UndiscoveredNode_IsRejected()
    {
        var h = TestHarness.Build(RowsWithNoStartingNode());
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var result = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.NodeUndiscovered));
    }

    private static CC10RowSet RowsWithNoStartingNode()
    {
        var rows = new CC10RowSet();
        rows.Nodes = rows.Nodes.Select(n => new MapNodeRow { NodeId = n.NodeId, RegionId = n.RegionId, IsStart = false, Neighbors = n.Neighbors, Phase = n.Phase, EncounterBand = n.EncounterBand, IsContestDistrict = n.IsContestDistrict, LayoutX = n.LayoutX, LayoutY = n.LayoutY }).ToList();
        return rows;
    }

    [Test]
    public async Task Mission_AssignThenClaim_GrantsTheLockedRewardRow_AndConsumesStamina()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(assign.Success, Is.True);
        Assert.That(assign.Receipt!.StaminaDebit, Is.EqualTo(10));
        var mission = assign.Mission!;

        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        var attestation = TestHarness.ValidAttestation(mission);
        var submit = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(submit.Success, Is.True);
        Assert.That(submit.Mission!.Status, Is.EqualTo(MissionStatus.Completed));

        var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId });
        Assert.That(claim.Success, Is.True);
        Assert.That(claim.Receipt!.GoldCredit, Is.EqualTo(300));
        Assert.That(claim.Receipt.MaterialsCredit, Is.EqualTo(200));
        Assert.That(claim.Gold!.Cc10Gold, Is.EqualTo(300));
    }

    [Test]
    public async Task Mission_DailyLimit_IsEnforced_PerType()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        h.clock.UtcNowMs = CC10Time.DayStartMs(h.clock.UtcNowMs) + CC10RowSet.Hours(24) + CC10RowSet.Minutes(10); // forward-only: lands just after the NEXT day boundary
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        for (int i = 0; i < 3; i++)
        {
            var r = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
            Assert.That(r.Success, Is.True, $"assignment {i}");
            var abandon = await h.service.AbandonMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = r.Mission!.MissionId });
            Assert.That(abandon.Success, Is.True);
            if (i < 2)
            {
                h.clock.UtcNowMs += CC10RowSet.Hours(8) + 1; // clear the per-type refresh spacing, staying within the same UTC day
            }
        }

        // The daily-limit check runs before the refresh-spacing check, so the 4th attempt needs no further wait.
        var fourth = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(fourth.ErrorCode, Is.EqualTo(CC10Errors.DailyLimitReached));
    }

    [Test]
    public async Task Mission_DailyLimit_ResetsOnUtcDayRollover()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        h.clock.UtcNowMs = CC10Time.DayStartMs(h.clock.UtcNowMs) + CC10RowSet.Hours(24) + CC10RowSet.Minutes(10); // forward-only: lands just after the NEXT day boundary
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        for (int i = 0; i < 3; i++)
        {
            var r = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
            await h.service.AbandonMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = r.Mission!.MissionId });
            h.clock.UtcNowMs += CC10RowSet.Hours(9);
        }

        h.clock.UtcNowMs += CC10RowSet.Hours(24);
        var afterRollover = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(afterRollover.Success, Is.True);
    }

    [Test]
    public async Task Mission_ClaimBeforeCompletion_IsRejected()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId });
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.InvalidState));
    }

    // ---- duplicate claims

    [Test]
    public async Task Mission_DuplicateClaim_SameRequestId_Replays()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });

        string claimRequestId = TestHarness.Req();
        var first = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = claimRequestId, MissionId = assign.Mission.MissionId });
        var second = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = claimRequestId, MissionId = assign.Mission.MissionId });
        Assert.That(second.Replayed, Is.True);
        Assert.That(second.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(300), "A replayed claim must not credit twice.");
    }

    [Test]
    public async Task Mission_DuplicateClaim_DifferentRequestId_ReturnsAlreadyCommitted_NoDoubleCredit()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });

        var again = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });
        Assert.That(again.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(300));
    }

    // ---- shared 900 Gold UTC-day cap boundary

    [Test]
    public async Task GoldCap_ExactlyThreeClears_FillsTheCap_ExactlyAtTheBoundary()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        h.clock.UtcNowMs = CC10Time.DayStartMs(h.clock.UtcNowMs) + CC10RowSet.Hours(24) + CC10RowSet.Minutes(10); // forward-only: lands just after the NEXT day boundary
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        for (int i = 0; i < 3; i++)
        {
            var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
            Assert.That(assign.Success, Is.True, $"assign {i}");
            h.clock.UtcNowMs += CC10RowSet.Minutes(31);
            var submit = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission, "attempt-" + i) });
            var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });
            Assert.That(claim.Success, Is.True, $"claim {i}");
            if (i < 2)
            {
                h.clock.UtcNowMs += CC10RowSet.Hours(8) + 1;
            }
        }

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(900));
        Assert.That(state.Gold.Remaining, Is.EqualTo(0));
    }

    [Test]
    public async Task GoldCap_ClaimThatWouldCrossTheCap_IsRejectedWhole_NoPartialSettlement()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        // Fill to within 299 of the cap using expedition-gold reports, then attempt a 300-Gold claim.
        await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 330 });
        await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 271 });
        var status = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(status.Gold.Remaining, Is.EqualTo(299));

        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });

        var claim = await h.service.ClaimMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });
        Assert.That(claim.Success, Is.False);
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.GoldCapExceeded));

        var after = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(after.Gold.Cc10Gold + after.Gold.ExpeditionGold, Is.EqualTo(601), "Nothing was partially credited by the rejected claim.");
        Assert.That(after.Missions.Single(m => m.MissionId == assign.Mission.MissionId).Status, Is.EqualTo(MissionStatus.Completed), "The mission stays claimable; a later day (or cap room) can still claim it.");
    }

    [Test]
    public async Task ExpeditionGoldReport_IsClampedToRemainingCap_NeverRaisesIt()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var r1 = await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 330 });
        var r2 = await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 330 });
        var r3 = await h.service.ReportExpeditionGoldAsync(ctx, null!, new ExpeditionGoldReportRequest { RequestId = TestHarness.Req(), Gold = 330 });
        Assert.That(r1.AcceptedGold, Is.EqualTo(330));
        Assert.That(r2.AcceptedGold, Is.EqualTo(330));
        Assert.That(r3.AcceptedGold, Is.EqualTo(240), "Clamped to the 900 cap, never above it.");
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold + state.Gold.ExpeditionGold, Is.EqualTo(900));
    }
}
