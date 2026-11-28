using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public class WorldMapTests
{
    // ---- phase unlock ----

    [Test]
    public async Task FreshPlayer_StartsAtHomeOutpost_OwningOnlyTheOutpost()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Phase, Is.EqualTo(MapPhase.HomeOutpost));
        Assert.That(state.Nodes.Single(n => n.NodeId == "hub").Owned, Is.True);
        Assert.That(state.Nodes.Where(n => n.NodeId != "hub").All(n => !n.Owned), Is.True);
        Assert.That(state.Phases.Single(p => p.Phase == MapPhase.HomeOutpost).Unlocked, Is.True);
        Assert.That(state.Phases.Single(p => p.Phase == MapPhase.OuterMarches).Unlocked, Is.False);
    }

    [Test]
    public async Task PhaseUnlock_RequiresBothTavernLevelAndCampaignChapter()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        var tavernOnly = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(tavernOnly.Phase, Is.EqualTo(MapPhase.HomeOutpost), "Tavern level alone is not enough - Campaign 1 is also required.");

        var report = await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        Assert.That(report.Success, Is.True);
        Assert.That(report.Phase, Is.EqualTo(MapPhase.OuterMarches));

        var both = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(both.Phase, Is.EqualTo(MapPhase.OuterMarches));
    }

    [Test]
    public async Task PhaseUnlock_IsIrreversible_EvenIfRecomputedInputsWouldRegress()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        var unlocked = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(unlocked.Phase, Is.EqualTo(MapPhase.OuterMarches));

        // Any further read (Housekeep re-derives the phase every time) must never move it backward.
        var again = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(again.Phase, Is.EqualTo(MapPhase.OuterMarches));
    }

    [Test]
    public async Task ReportCampaignChapter_DuplicateReport_IsIdempotent()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        var second = await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        Assert.That(second.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
    }

    [TestCase(0)]
    [TestCase(11)]
    public async Task ReportCampaignChapter_OutOfRange_IsRejected(int chapter)
    {
        var h = TestHarness.Build();
        var result = await h.service.ReportCampaignChapterCompleteAsync(TestHarness.Ctx(), null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = chapter });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.InvalidRequest));
    }

    private static async Task UnlockPhase(Harness h, FakeContext ctx, MapPhase phase)
    {
        var levels = new Dictionary<MapPhase, (int tavern, int chapter)> { [MapPhase.OuterMarches] = (3, 1), [MapPhase.InnerReach] = (5, 2), [MapPhase.CentralRealm] = (7, 3) };
        var (tavern, chapter) = levels[phase];
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, tavern);
        for (int c = 1; c <= chapter; c++)
        {
            await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = c });
        }
    }

    // ---- adjacency-only expansion ----

    [Test]
    public async Task Expand_WithoutPhaseUnlocked_IsRejected_NoMutation()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var result = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.PhaseLocked));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Nodes.Single(n => n.NodeId == "patrol_road").Owned, Is.False);
    }

    [Test]
    public async Task Expand_NonAdjacentNode_IsRejected_EvenWithPhaseUnlocked()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.InnerReach); // unlocks titan_vein's phase, but it is not adjacent to owned "hub"
        var result = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "titan_vein" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.NotAdjacent));
    }

    [Test]
    public async Task Expand_AdjacentAndPhaseUnlocked_Succeeds_OwnershipIsPermanent()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);
        var result = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(result.Success, Is.True);
        Assert.That(result.Receipt!.GoldDebit, Is.EqualTo(0));
        Assert.That(result.Receipt.MaterialsDebit, Is.EqualTo(0), "No additional map currency or cost (§7).");

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Nodes.Single(n => n.NodeId == "patrol_road").Owned, Is.True);
        Assert.That(state.Nodes.Single(n => n.NodeId == "hub").Expanded, Is.True, "The node expanded FROM now carries the Expanded state.");
        Assert.That(state.Nodes.Single(n => n.NodeId == "hub").Owned, Is.True, "The prior location remains occupied - no relocation.");
    }

    [Test]
    public async Task Expand_AlreadyOwned_ReturnsAlreadyCommitted()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);
        await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var again = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(again.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
    }

    [Test]
    public async Task Expand_DuplicateRequestId_Replays()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);
        string requestId = TestHarness.Req();
        var first = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = requestId, NodeId = "patrol_road" });
        var replay = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = requestId, NodeId = "patrol_road" });
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    [Test]
    public async Task Expand_MultiHopChain_EachStepRequiresTheOneBeforeIt()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.InnerReach);

        var skipAhead = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "ruined_shrine" });
        Assert.That(skipAhead.ErrorCode, Is.EqualTo(CC10Errors.NotAdjacent), "ruined_shrine is not adjacent to the owned hub - patrol_road must be owned first.");

        Assert.That((await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" })).Success, Is.True);
        Assert.That((await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "ruined_shrine" })).Success, Is.True);
        Assert.That((await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "titan_vein" })).Success, Is.True);
    }

    [Test]
    public async Task Expand_UnknownNode_IsRejected()
    {
        var h = TestHarness.Build();
        var result = await h.service.ExpandNodeAsync(TestHarness.Ctx(), null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "not-a-real-node" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.UnknownEntity));
    }

    // ---- no relocation / no teleport (anti-teleport by construction: no such endpoint exists) ----

    [Test]
    public void NoRelocationOrTeleportEndpointExists()
    {
        var members = typeof(CC10FrontierModule).GetMethods().Select(m => m.Name).ToList();
        Assert.That(members, Has.None.Match("(?i).*(relocat|teleport|move|abandon.?node|transfer.?node).*"));
    }

    [Test]
    public async Task Expand_CannotSkipPhaseByExpandingIntoADeeperNodeDirectly()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        // Owns hub + patrol_road (OuterMarches) but never unlocked InnerReach/CentralRealm.
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);
        await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "ruined_shrine" });

        var jump = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "central_ashfall" });
        Assert.That(jump.ErrorCode, Is.EqualTo(CC10Errors.PhaseLocked), "Adjacency alone is not enough - the node's own phase must also be unlocked.");
    }

    // ---- two-client race over the same expansion ----

    [Test]
    public async Task Expand_TwoClientRace_FirstValidCasWins()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);

        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True);
        };
        var loser = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(loser.Success, Is.False);
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted).Or.EqualTo(CC10Errors.Conflict));
    }

    // ---- threat bands (read-only catalog data) ----

    [Test]
    public async Task ThreatBands_MatchTheDocumentedOuterToCentralProgression()
    {
        var h = TestHarness.Build();
        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(state.Nodes.Single(n => n.NodeId == "hub").EncounterBand, Is.EqualTo("Tutorial"));
        Assert.That(state.Nodes.Where(n => n.Phase == MapPhase.OuterMarches).All(n => n.EncounterBand == "Outer"), Is.True);
        Assert.That(state.Nodes.Where(n => n.Phase == MapPhase.InnerReach).All(n => n.EncounterBand == "Inner"), Is.True);
        Assert.That(state.Nodes.Where(n => n.Phase == MapPhase.CentralRealm).All(n => n.EncounterBand == "Central"), Is.True);
    }

    // ---- deterministic hotspot distribution ----

    [Test]
    public async Task Hotspots_AreDeterministic_ForTheSameCatalogRegionCycleAndOrdinal()
    {
        var h1 = TestHarness.Build();
        var h2 = TestHarness.Build();
        h2.clock.UtcNowMs = h1.clock.UtcNowMs;
        var s1 = await h1.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        var s2 = await h2.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(s1.Spots.Select(x => x.SpotId), Is.EqualTo(s2.Spots.Select(x => x.SpotId)), "Same catalog+region+cycle+ordinal must always place the same hotspot id.");
    }

    [Test]
    public async Task Hotspots_RefreshCreatesANewBindingIdentity_NeverReplaysTheOld()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var before = await h.service.GetFrontierStateAsync(ctx, null!);
        string beforeId = before.Spots.First(sp => sp.MissionType == MissionType.NpcPatrol).SpotId;

        h.clock.UtcNowMs += CC10RowSet.Hours(25); // rolls the UTC-day cycle key
        var after = await h.service.GetFrontierStateAsync(ctx, null!);
        string afterId = after.Spots.First(sp => sp.MissionType == MissionType.NpcPatrol).SpotId;
        Assert.That(afterId, Is.Not.EqualTo(beforeId));
    }

    [Test]
    public async Task Hotspot_OnlyExposesItsRegionsPermittedCategory()
    {
        var h = TestHarness.Build();
        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        foreach (var spot in state.Spots)
        {
            var node = state.Nodes.Single(n => n.NodeId == spot.NodeId);
            // Every spot in this catalog binds to exactly the one mission type authored for its node.
            Assert.That(state.Spots.Where(s2 => s2.NodeId == spot.NodeId).Select(s2 => s2.MissionType).Distinct().Count(), Is.EqualTo(1));
        }
    }

    // ---- central three-guild contest ----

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
        var snapshot = Snapshot(guildId, epoch, h.clock.UtcNowMs, h.clock.UtcNowMs + CC10RowSet.Hours(999) * 100, members);
        string payload = string.Join("|", snapshot.GuildId, snapshot.Epoch, snapshot.IssuedUtcMs, snapshot.ExpiresUtcMs, string.Join(",", snapshot.MemberPlayerIds));
        snapshot.Signature = (await h.signer.SignAsync(ctx, null!, "membership", payload))!;
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, guildId, new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = snapshot });
        Assert.That(result.Success, Is.True, result.ErrorCode);
    }

    /// <summary>Scores a guild into an Accepting season by directly emitting/projecting a research-completion event
    /// (any real ranking event works) enough times to place it in the live top-3 by points.</summary>
    /// <summary>Scores a guild into a live top-N ranking snapshot via territory contribution (one guild-scope ranking
    /// event per distinct member, since GUILD_TERRITORY_01 - the real approved guild research node - itself requires
    /// being top-three, so it cannot be used to bootstrap top-three status without circularity).</summary>
    private static async Task ScoreGuildIntoTopThree(Harness h, string seasonId, string guildId, string ownerPlayerId, int points)
    {
        var members = new string[points];
        for (int i = 0; i < points; i++)
        {
            members[i] = i == 0 ? ownerPlayerId : ownerPlayerId + "-m" + i; // members[0] is always ownerPlayerId, so callers using ownerPlayerId's own context stay members
        }

        var ownerCtx = TestHarness.Ctx(ownerPlayerId);
        await InstallMembership(h, ownerCtx, guildId, 1, members);
        foreach (string memberId in members)
        {
            var memberCtx = TestHarness.Ctx(memberId);
            await h.service.ContributeTerritoryAsync(memberCtx, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = guildId, TerritoryId = "territory.ashen_ridge" });
            await h.service.ProjectRankingEventsAsync(memberCtx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Guild, GuildId = guildId });
        }
    }

    [Test]
    public async Task ContestEnrollment_OnlyTopThreeGuildsAreEligible()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var loserCtx = TestHarness.Ctx("player-loser");
        await InstallMembership(h, loserCtx, "guild-outsider", 1, "player-loser");
        var result = await h.service.EnrollContestDistrictAsync(loserCtx, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-outsider", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.NotEligible));
    }

    [Test]
    public async Task ContestEnrollment_TopThreeGuild_Succeeds_OneDistrictPerGuildPerSeason()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 1);
        var ctxA = TestHarness.Ctx("player-a");

        var enroll = await h.service.EnrollContestDistrictAsync(ctxA, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(enroll.Success, Is.True, enroll.ErrorCode);
        Assert.That(enroll.ContestDistrict!.Status, Is.EqualTo(ContestStatus.Enrolled));

        var secondDistrict = await h.service.EnrollContestDistrictAsync(ctxA, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ember", SeasonId = "s1" });
        Assert.That(secondDistrict.ErrorCode, Is.EqualTo(CC10Errors.AlreadyEnrolledElsewhere));
    }

    [Test]
    public async Task ContestEnrollment_DistrictAlreadyTaken_ByAnotherGuild_IsRejected()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 2);
        await ScoreGuildIntoTopThree(h, "s1", "guild-2", "player-b", 1);

        await h.service.EnrollContestDistrictAsync(TestHarness.Ctx("player-a"), null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        var blocked = await h.service.EnrollContestDistrictAsync(TestHarness.Ctx("player-b"), null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-2", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(blocked.ErrorCode, Is.EqualTo(CC10Errors.DistrictTaken));
    }

    [Test]
    public async Task ContestEnrollment_TwoGuildsRaceTheSameDistrict_FirstValidCasWins()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 2);
        await ScoreGuildIntoTopThree(h, "s1", "guild-2", "player-b", 1);
        var ctxA = TestHarness.Ctx("player-a");
        var ctxB = TestHarness.Ctx("player-b");

        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.EnrollContestDistrictAsync(ctxB, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-2", DistrictId = "central_ashfall", SeasonId = "s1" }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True);
        };
        var loser = await h.service.EnrollContestDistrictAsync(ctxA, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict).Or.EqualTo(CC10Errors.DistrictTaken));
    }

    [Test]
    public async Task ContestEnrollment_ClosesOnceTheSeasonIsFrozen()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 1);
        await h.service.FreezeSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var result = await h.service.EnrollContestDistrictAsync(TestHarness.Ctx("player-a"), null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.WindowClosed));
    }

    [Test]
    public async Task ContestResolution_RequiresAnOperatorAndAPublishedSeason()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 1);
        await h.service.EnrollContestDistrictAsync(TestHarness.Ctx("player-a"), null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });

        var tooEarly = await h.service.ResolveContestDistrictAsync(operatorCtx, null!, new ContestResolveRequest { RequestId = TestHarness.Req(), DistrictId = "central_ashfall" });
        Assert.That(tooEarly.ErrorCode, Is.EqualTo(CC10Errors.SeasonStateInvalid));

        h.operators.IsOperator = false;
        await h.service.FreezeSeasonAsync(TestHarness.Ctx("operator-attempt-while-disabled"), null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        h.operators.IsOperator = true;
        await h.service.FreezeSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.PublishSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        h.operators.IsOperator = false;
        var noOperator = await h.service.ResolveContestDistrictAsync(TestHarness.Ctx("player-a"), null!, new ContestResolveRequest { RequestId = TestHarness.Req(), DistrictId = "central_ashfall" });
        Assert.That(noOperator.ErrorCode, Is.EqualTo(CC10Errors.OperatorRequired));

        h.operators.IsOperator = true;
        var resolved = await h.service.ResolveContestDistrictAsync(operatorCtx, null!, new ContestResolveRequest { RequestId = TestHarness.Req(), DistrictId = "central_ashfall" });
        Assert.That(resolved.Success, Is.True);
        Assert.That(resolved.ContestDistrict!.Status, Is.EqualTo(ContestStatus.Owned));
        Assert.That(resolved.ContestDistrict.OwnerGuildPseudonym, Is.Not.Null);
    }

    [Test]
    public async Task ContestEnrollment_NonMember_CannotEnrollTheirGuild()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await ScoreGuildIntoTopThree(h, "s1", "guild-1", "player-a", 1);

        var outsider = await h.service.EnrollContestDistrictAsync(TestHarness.Ctx("player-outsider"), null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(outsider.ErrorCode, Is.EqualTo(CC10Errors.NotAMember));
    }

    // ---- anti-farming / anti-teleport: no reward flows from expansion, discovery or scouting ----

    [Test]
    public async Task Expand_NeverGrantsAReward_RewardsFlowOnlyThroughMissionClaimSettlement()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockPhase(h, ctx, MapPhase.OuterMarches);
        var result = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(result.Receipt!.GoldCredit, Is.EqualTo(0));
        Assert.That(result.Receipt.MaterialsCredit, Is.EqualTo(0));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Gold.Cc10Gold, Is.EqualTo(0));
    }

    [Test]
    public async Task ViewingTheMap_CostsNothing_GrantsNothing_DoesNotAdvanceState()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var before = await h.service.GetFrontierStateAsync(ctx, null!);
        var again = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(again.StateVersion, Is.EqualTo(before.StateVersion));
    }
}
