using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Covers this pass's exact scope (CC10_BETA_MECHANICS_PACKET_SUPERSEDING_BE_b49d1bd6_2026-09-27.md,
/// gaps confirmed by MS): the approved 10-pool NPC catalog and its deterministic per-mission binding, individual and
/// guild research cancellation refunds, and the expanded MinigameStatus's Available/Started naming.</summary>
public class NpcPoolCancelRefundMinigameStatesTests
{
    // ---- NPC pool catalog ----

    [Test]
    public void RowCatalog_NpcPools_MatchTheApprovedTenPoolCatalogExactly()
    {
        var rows = new CC10RowSet();
        Assert.That(rows.NpcPools.Count, Is.EqualTo(10));
        Assert.That(rows.NpcPools.Count(p => p.Band == MapPhase.HomeOutpost), Is.EqualTo(1));
        Assert.That(rows.NpcPools.Count(p => p.Band == MapPhase.OuterMarches), Is.EqualTo(3));
        Assert.That(rows.NpcPools.Count(p => p.Band == MapPhase.InnerReach), Is.EqualTo(3));
        Assert.That(rows.NpcPools.Count(p => p.Band == MapPhase.CentralRealm), Is.EqualTo(3));

        var names = rows.NpcPools.Select(p => p.PoolName).ToList();
        foreach (var expected in new[]
                 {
                     "Ashen Initiates", "Ashroad Bandits", "Vein Wolves", "Ruin Wardens", "Ironroot Druids",
                     "Bone Legion", "Titanbound Marauders", "Olympus Envoy", "Elder Dragon", "Titan Warden",
                 })
        {
            Assert.That(names, Does.Contain(expected));
        }

        foreach (var pool in rows.NpcPools)
        {
            int expectedLanes = pool.Band switch
            {
                MapPhase.HomeOutpost => 2,
                MapPhase.OuterMarches => 3,
                MapPhase.InnerReach => 4,
                MapPhase.CentralRealm => 5,
                _ => -1,
            };
            Assert.That((pool.LaneFront, pool.LaneMiddle, pool.LaneBack), Is.EqualTo((expectedLanes, expectedLanes, expectedLanes)), pool.PoolName);
        }
    }

    [TestCase(9)]
    [TestCase(11)]
    public void RowCatalog_TamperedPoolCount_FailsValidation_ServiceRefusesToConstruct(int targetCount)
    {
        var rows = new CC10RowSet();
        if (targetCount < rows.NpcPools.Count)
        {
            rows.NpcPools.RemoveAt(0);
        }
        else
        {
            rows.NpcPools.Add(new NpcPoolRow { PoolName = "Extra Pool", Band = MapPhase.OuterMarches, LaneFront = 3, LaneMiddle = 3, LaneBack = 3 });
        }

        Assert.That(rows.Validate(), Is.Not.Null);
        Assert.Throws<InvalidOperationException>(() => new CC10FrontierService(new FakeCC10Store(), new FakeCC10Clock(), new FakeSigner(), new FakeDisableConfig(), new StaticCC10RowCatalog(rows)));
    }

    [Test]
    public void RowCatalog_PoolWithWrongLaneCountForItsBand_FailsValidation()
    {
        var rows = new CC10RowSet();
        rows.NpcPools.First(p => p.Band == MapPhase.CentralRealm).LaneFront = 4; // Central must be 5/5/5
        Assert.That(rows.Validate(), Is.Not.Null);
    }

    [Test]
    public void NpcPoolFor_IsDeterministic_ForTheSameSeed_AndOnlyPicksFromTheGivenBand()
    {
        var rows = new CC10RowSet();
        var a = rows.NpcPoolFor(MapPhase.InnerReach, "encounter-seed-fixed");
        var b = rows.NpcPoolFor(MapPhase.InnerReach, "encounter-seed-fixed");
        Assert.That(a.PoolName, Is.EqualTo(b.PoolName));
        Assert.That(a.Band, Is.EqualTo(MapPhase.InnerReach));

        // Enough distinct seeds should surface more than one of the three Inner Reach pools - proves it is a real
        // selection, not a constant fallback.
        var distinctPicks = Enumerable.Range(0, 30)
            .Select(i => rows.NpcPoolFor(MapPhase.InnerReach, "seed-" + i).PoolName)
            .Distinct()
            .ToList();
        Assert.That(distinctPicks.Count, Is.GreaterThan(1));
    }

    [Test]
    public async Task AssignedMission_CarriesADeterministicNpcPoolBoundToItsOwnBand()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });

        Assert.That(assign.Success, Is.True, assign.ErrorCode);
        Assert.That(assign.Mission!.NpcPool, Is.Not.Null);
        Assert.That(assign.Mission.NpcPool!.Band, Is.EqualTo(assign.Mission.ThreatBand!.Phase));

        var expected = new CC10RowSet().NpcPoolFor(assign.Mission.ThreatBand.Phase, assign.Mission.EncounterSeed);
        Assert.That(assign.Mission.NpcPool.PoolName, Is.EqualTo(expected.PoolName));
    }

    [Test]
    public async Task FrontierSnapshot_ExposesTheFullNpcPoolCatalog()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.NpcPools.Count, Is.EqualTo(10));
    }

    // ---- research cancellation refunds ----

    [Test]
    public async Task IndividualResearch_Cancel_CreditsTheFullReservedCostBackOnTheReceipt()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        var start = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(start.Receipt!.GoldDebit, Is.EqualTo(200));
        Assert.That(start.Receipt.MaterialsDebit, Is.EqualTo(100));

        var cancel = await h.service.CancelResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(cancel.Success, Is.True, cancel.ErrorCode);
        Assert.That(cancel.Receipt!.GoldCredit, Is.EqualTo(200), "The Start reservation must be restored in full, not forfeited.");
        Assert.That(cancel.Receipt.MaterialsCredit, Is.EqualTo(100));
    }

    [Test]
    public async Task GuildResearch_Cancel_CreditsTheFullReservedCostBackOnTheReceipt()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");
        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 7);
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 2 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 3 });

        var seasonCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(seasonCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(seasonCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ember_hollow" });
        await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Guild, GuildId = "guild-1" });

        var start = await h.service.StartGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01", SeasonId = "s1" });
        Assert.That(start.Success, Is.True, start.ErrorCode);
        Assert.That(start.Receipt!.GoldDebit, Is.EqualTo(500));
        Assert.That(start.Receipt.MaterialsDebit, Is.EqualTo(300));

        var cancel = await h.service.CancelGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01" });
        Assert.That(cancel.Success, Is.True, cancel.ErrorCode);
        Assert.That(cancel.Receipt!.GoldCredit, Is.EqualTo(500));
        Assert.That(cancel.Receipt.MaterialsCredit, Is.EqualTo(300));

        // A non-member cannot cancel the guild's research.
        var outsider = TestHarness.Ctx("player-outsider");
        var startAgain = await h.service.StartGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01", SeasonId = "s1" });
        Assert.That(startAgain.Success, Is.True, startAgain.ErrorCode);
        var outsiderCancel = await h.service.CancelGuildResearchAsync(outsider, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01" });
        Assert.That(outsiderCancel.ErrorCode, Is.EqualTo(CC10Errors.NotAMember));
    }

    [Test]
    public async Task GuildResearch_CancelUnknownOrAlreadyCompletedNode_IsRejected()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");
        var badNode = await h.service.CancelGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01" });
        Assert.That(badNode.ErrorCode, Is.EqualTo(CC10Errors.InvalidState));
    }

    // ---- minigame Available/Started naming ----

    [Test]
    public void MinigameStatus_HasThePacketsExactNineStates()
    {
        var values = Enum.GetNames(typeof(MinigameStatus));
        Assert.That(values, Is.EquivalentTo(new[] { "Available", "Started", "Active", "Submitted", "Verified", "Claimed", "Failed", "Expired", "Abandoned" }));
    }

    [Test]
    public async Task CreatedMinigameSession_StartsInAvailable_ThenStartMovesToActive()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var create = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(create.Minigame!.Status, Is.EqualTo(MinigameStatus.Available), "Created but not yet Started (docs §2).");

        var start = await h.service.StartMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = create.Minigame.SessionId });
        Assert.That(start.Success, Is.True, start.ErrorCode);
        Assert.That(start.Minigame!.Status, Is.EqualTo(MinigameStatus.Active));
    }

    [Test]
    public async Task AvailableMinigameSession_CanBeAbandoned()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var create = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        var abandon = await h.service.AbandonMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = create.Minigame!.SessionId });
        Assert.That(abandon.Success, Is.True, abandon.ErrorCode);
        Assert.That(abandon.Minigame!.Status, Is.EqualTo(MinigameStatus.Abandoned));
    }

    private static SignedMembershipSnapshot Snapshot(string guildId, long epoch, long issued, long expires, params string[] members) => new()
    {
        GuildId = guildId,
        Epoch = epoch,
        IssuedUtcMs = issued,
        ExpiresUtcMs = expires,
        MemberPlayerIds = members.ToList(),
    };

    private static async Task InstallMembership(Harness h, FakeContext ctx, string guildId, long epoch, params string[] members)
    {
        var snapshot = Snapshot(guildId, epoch, h.clock.UtcNowMs, h.clock.UtcNowMs + CC10RowSet.Hours(999), members);
        string payload = string.Join("|", snapshot.GuildId, snapshot.Epoch, snapshot.IssuedUtcMs, snapshot.ExpiresUtcMs, string.Join(",", snapshot.MemberPlayerIds));
        snapshot.Signature = (await h.signer.SignAsync(ctx, null!, "membership", payload))!;
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, guildId, new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = snapshot });
        Assert.That(result.Success, Is.True, result.ErrorCode);
    }
}
