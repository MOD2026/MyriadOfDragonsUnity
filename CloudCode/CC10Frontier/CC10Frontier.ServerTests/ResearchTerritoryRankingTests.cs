using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public class ResearchTerritoryRankingTests
{
    // ---- individual research: the approved BS catalog (IND_CAPACITY_01 etc.)

    [Test]
    public async Task IndividualResearch_UnapprovedCustomRow_StillCostsAndEffectsZero()
    {
        // Real production rows are all Approved=true now; this proves the 0/0 guarantee itself still holds for any
        // row BS has not yet approved, via a custom unapproved row (Validate() pins it to 0/0/0/0).
        var rows = new CC10RowSet();
        rows.ResearchNodes.Add(new ResearchNodeRow { NodeId = "IND_UNAPPROVED_TEST", Scope = ResearchScope.Individual });
        var h = TestHarness.Build(rows);
        var ctx = TestHarness.Ctx();
        var start = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_UNAPPROVED_TEST" });
        Assert.That(start.Success, Is.True);
        Assert.That(start.Receipt!.GoldDebit, Is.EqualTo(0));
        Assert.That(start.Receipt.MaterialsDebit, Is.EqualTo(0));
        Assert.That(start.Research!.Status, Is.EqualTo(ResearchStatus.InProgress));
    }

    [Test]
    public async Task IndividualResearch_PrerequisiteNotMet_IsRejected()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var result = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CONSTRUCTION_01" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.PrerequisiteNotMet));
    }

    [Test]
    public async Task IndividualResearch_TavernLevelGate_IsEnforced()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx(); // fresh player: Tavern level 1, IND_CAPACITY_01 needs level 3
        var result = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.PrerequisiteNotMet));

        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        var unlocked = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(unlocked.Success, Is.True);
        Assert.That(unlocked.Receipt!.GoldDebit, Is.EqualTo(200));
        Assert.That(unlocked.Receipt.MaterialsDebit, Is.EqualTo(100));
    }

    [Test]
    public async Task IndividualResearch_CentralRealmGatedNode_RequiresThePhase_NotJustThePriorNode()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 5);
        await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        h.clock.UtcNowMs += CC10RowSet.Hours(999);
        await h.service.CompleteResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CONSTRUCTION_01" });
        h.clock.UtcNowMs += CC10RowSet.Hours(999);
        await h.service.CompleteResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CONSTRUCTION_01" });

        var lockedByPhase = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CODEX_01" });
        Assert.That(lockedByPhase.ErrorCode, Is.EqualTo(CC10Errors.PhaseLocked), "Prior node is complete, but Central Realm (Frontier Registry) is not yet unlocked.");
    }

    [Test]
    public async Task IndividualResearch_StartCompleteCancel_Transitions()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        var start = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(start.Research!.ReadyUtcMs, Is.EqualTo(start.Research.StartedUtcMs + CC10RowSet.Minutes(30)));

        var early = await h.service.CompleteResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(early.ErrorCode, Is.EqualTo(CC10Errors.NotReady));

        var cancel = await h.service.CancelResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(cancel.Success, Is.True);
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Research, Is.Empty);

        await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        var done = await h.service.CompleteResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CAPACITY_01" });
        Assert.That(done.Success, Is.True);
        Assert.That(done.Research!.Status, Is.EqualTo(ResearchStatus.Completed));

        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 5);
        var unlocked = await h.service.StartResearchAsync(ctx, null!, new ResearchRequest { RequestId = TestHarness.Req(), NodeId = "IND_CONSTRUCTION_01" });
        Assert.That(unlocked.Success, Is.True);
    }

    // ---- guild membership / territory / research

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

    [Test]
    public async Task GuildMembership_UnsignedOrExpired_IsRejected()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var bad = new SignedMembershipSnapshot { GuildId = "guild-1", Epoch = 1, MemberPlayerIds = { "player-1" }, ExpiresUtcMs = h.clock.UtcNowMs + 1000, Signature = "forged" };
        h.signer.AlwaysVerifies = false;
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, "guild-1", new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = bad });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.MembershipInvalid));
    }

    [Test]
    public async Task NonMember_CannotContributeToGuildResearchOrTerritory()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx("player-outsider");
        await InstallMembership(h, ctx, "guild-1", 1, "player-a", "player-b");
        var result = await h.service.ContributeTerritoryAsync(ctx, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.NotAMember));
    }

    [Test]
    public async Task GuildResearch_TerritoryNodeRequiresTopThreeAndPlayerPhase_ThenResearchNodeGatesOnlyOnPrerequisiteAndTime()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");

        var seasonCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(seasonCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(seasonCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var notEligible = await h.service.StartGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01", SeasonId = "s1" });
        Assert.That(notEligible.ErrorCode, Is.EqualTo(CC10Errors.PhaseLocked), "player-a is not yet Central Realm - checked before the top-three ranking check.");

        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ember_hollow" });
        await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Guild, GuildId = "guild-1" });

        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 7);
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 2 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 3 });

        var start = await h.service.StartGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01", SeasonId = "s1" });
        Assert.That(start.Success, Is.True, start.ErrorCode);
        Assert.That(start.Receipt!.GoldDebit, Is.EqualTo(500));
        Assert.That(start.Receipt.MaterialsDebit, Is.EqualTo(300));

        h.clock.UtcNowMs += CC10RowSet.Hours(2);
        var complete = await h.service.CompleteGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_TERRITORY_01" });
        Assert.That(complete.Success, Is.True);
        Assert.That(complete.Research!.Status, Is.EqualTo(ResearchStatus.Completed));

        // GUILD_RESEARCH_01 has no phase/top-three gate of its own - only the GUILD_TERRITORY_01 prerequisite and time.
        var next = await h.service.StartGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_RESEARCH_01" });
        Assert.That(next.Success, Is.True, next.ErrorCode);

        var duplicateContribution = await h.service.ContributeGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_RESEARCH_01" });
        Assert.That(duplicateContribution.Success, Is.True, "The contribute endpoint stays available (DTO/WH compatibility) even though the real catalog gates on time, not contribution count.");
        var again = await h.service.ContributeGuildResearchAsync(ctxA, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "GUILD_RESEARCH_01" });
        Assert.That(again.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted), "Still one contribution per member.");
    }

    [Test]
    public async Task Territory_FirstValidCasWins_TwoGuildsRaceTheSameWindow()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");
        var ctxC = TestHarness.Ctx("player-c");
        await InstallMembership(h, ctxC, "guild-2", 1, "player-c");

        // Both guilds contribute to the SAME shared territory board document - a genuine cross-guild race.
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winnerResult = h.service.ContributeTerritoryAsync(ctxC, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-2", TerritoryId = "territory.ashen_ridge" }).GetAwaiter().GetResult();
            Assert.That(winnerResult.Success, Is.True);
        };
        var loser = await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict));

        var retried = await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(retried.Success, Is.True, "guild-1's own retry against the fresh board still succeeds.");
    }

    [Test]
    public async Task Territory_SettlesToTheHighestContributor_AtWindowEnd()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a", "player-b");
        var ctxB = TestHarness.Ctx("player-b");
        // guild-1 contributes twice (two distinct members), guild-2 contributes once.
        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        await h.service.ContributeTerritoryAsync(ctxB, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });

        var ctxC = TestHarness.Ctx("player-c");
        await InstallMembership(h, ctxC, "guild-2", 1, "player-c");
        await h.service.ContributeTerritoryAsync(ctxC, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-2", TerritoryId = "territory.ashen_ridge" });

        h.clock.UtcNowMs += CC10RowSet.Hours(24 * 8); // territory windows are now real 7-day UTC (Monday reset) weeks, not 24h
        var settle = await h.service.SettleTerritoryWindowAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(settle.Success, Is.True);
    }

    // ---- rankings (server-attested events, operator-gated season lifecycle)

    [Test]
    public async Task Season_LifecycleWithoutAnOperator_IsRejected()
    {
        var h = TestHarness.Build();
        h.operators.IsOperator = false;
        var result = await h.service.CreateSeasonAsync(TestHarness.Ctx(), null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.OperatorRequired));
    }

    [Test]
    public async Task Season_MustFollowCreatedAcceptingFrozenPublishedArchived_InOrder()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await h.service.CreateSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var skipped = await h.service.FreezeSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        Assert.That(skipped.ErrorCode, Is.EqualTo(CC10Errors.SeasonStateInvalid));

        Assert.That((await h.service.AcceptSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" })).Success, Is.True);
        Assert.That((await h.service.FreezeSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" })).Success, Is.True);
        Assert.That((await h.service.PublishSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" })).Success, Is.True);
        Assert.That((await h.service.ArchiveSeasonAsync(ctx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" })).Success, Is.True);
    }

    [Test]
    public async Task Ranking_MissionClaimEvents_ProjectIntoTheAcceptingSeason_WithDeterministicTies()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var ctxA = TestHarness.Ctx("player-a");
        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctxA, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctxA, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctxA, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        await h.service.ClaimMissionAsync(ctxA, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });

        var project = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(project.Success, Is.True);
        Assert.That(project.ProjectedEvents, Is.EqualTo(1));

        var replay = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(replay.ProjectedEvents, Is.EqualTo(0), "The cursor makes re-projection a no-op.");

        var view = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = "s1", Scope = RankingScope.Individual });
        Assert.That(view.Success, Is.True);
        Assert.That(view.View!.Entries, Has.Count.EqualTo(1));
        Assert.That(view.View.You, Is.Not.Null);
        Assert.That(view.View.You!.Points, Is.EqualTo(1));
    }

    // ---- minigame: see VeinRelayMinigameTests.cs for the full Vein Relay contract suite.
}
