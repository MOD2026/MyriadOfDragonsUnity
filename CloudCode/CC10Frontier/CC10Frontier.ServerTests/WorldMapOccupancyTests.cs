using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Contract tests for the strategic World Map occupancy read data (docs: CC10 World Map occupancy
/// dispatch). Every field is server-authoritative: layout position is fixed catalog data, occupant identity is the
/// caller's own pseudonym only (no cross-player occupancy board exists in this beta), and guild color keys are
/// deterministic palette-index derivations of an already-verified guild pseudonym - never a client-supplied value.</summary>
public class WorldMapOccupancyTests
{
    // ---- privacy: never expose private player data ----

    private static async Task UnlockOuterMarches(Harness h, FakeContext ctx)
    {
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);
        await h.service.ReportCampaignChapterCompleteAsync(ctx, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
    }

    [Test]
    public async Task OccupantDisplayId_IsTheCallersOwnPseudonym_NeverTheirRawPlayerId()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx("player-alpha");
        await UnlockOuterMarches(h, ctx);
        await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        var node = state.Nodes.Single(n => n.NodeId == "patrol_road");
        Assert.That(node.Owned, Is.True);
        Assert.That(node.OccupantDisplayId, Is.Not.Null.And.Not.EqualTo("player-alpha"), "Never the raw player id.");
        Assert.That(node.OccupantDisplayId, Is.EqualTo(CC10Hashing.PlayerPseudonym("player-alpha")), "The stable, privacy-safe pseudonym.");
        Assert.That(node.OccupantDisplayId, Is.EqualTo(state.YourDisplayId));
    }

    [Test]
    public async Task UnownedNode_HasNoOccupantDisplayId()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        var node = state.Nodes.Single(n => n.NodeId == "central_ashfall");
        Assert.That(node.Owned, Is.False);
        Assert.That(node.OccupantDisplayId, Is.Null);
    }

    [Test]
    public async Task DifferentPlayers_NeverSeeEachOthersOccupantDisplayId()
    {
        // No cross-player occupancy board exists in this beta - each player's own read only ever shows THEIR OWN
        // occupancy. Two different players' own snapshots must never reveal one another's identity.
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        var ctxB = TestHarness.Ctx("player-b");
        await UnlockOuterMarches(h, ctxA);
        await UnlockOuterMarches(h, ctxB);
        await h.service.ExpandNodeAsync(ctxA, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        await h.service.ExpandNodeAsync(ctxB, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });

        var stateA = await h.service.GetFrontierStateAsync(ctxA, null!);
        var stateB = await h.service.GetFrontierStateAsync(ctxB, null!);
        Assert.That(stateA.YourDisplayId, Is.Not.EqualTo(stateB.YourDisplayId));
        Assert.That(stateA.Nodes.Single(n => n.NodeId == "patrol_road").OccupantDisplayId, Is.EqualTo(stateA.YourDisplayId), "Player A's own read shows only player A's own occupancy.");
        Assert.That(stateB.Nodes.Single(n => n.NodeId == "patrol_road").OccupantDisplayId, Is.EqualTo(stateB.YourDisplayId), "Player B's own read shows only player B's own occupancy - never player A's.");
    }

    // ---- visibility: phase, adjacency/discovery ----

    [Test]
    public async Task Visibility_PhaseAndAdjacencyFieldsAreExposed_AndConsistentWithExistingRules()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        var hub = state.Nodes.Single(n => n.NodeId == "hub");
        Assert.That(hub.PhaseUnlocked, Is.True);
        Assert.That(hub.Discovered, Is.True, "The start node is always discovered.");

        var farNode = state.Nodes.Single(n => n.NodeId == "central_ashfall");
        Assert.That(farNode.PhaseUnlocked, Is.False, "Central Realm is not yet unlocked for a fresh player.");
        Assert.That(farNode.Available, Is.False);
    }

    [Test]
    public async Task CentralContestOwnership_IsExposedSeparately_ViaContestDistrictsNotMapNodeDto()
    {
        var h = TestHarness.Build();
        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        var district = state.Nodes.Single(n => n.NodeId == "central_ashfall");
        Assert.That(district.IsContestDistrict, Is.True);
        // MapNodeDto itself carries no guild-ownership field - that is ContestDistrictDto's job (a real, shared,
        // cross-guild concern), never conflated with the per-player node-occupancy fields.
        Assert.That(typeof(MapNodeDto).GetProperty("OwnerGuildColorKey"), Is.Null);
        Assert.That(typeof(ContestDistrictDto).GetProperty("OwnerGuildColorKey"), Is.Not.Null);
    }

    // ---- guild-color mapping: deterministic, server-derived, never client-invented ----

    [Test]
    public void GuildColorKey_IsDeterministic_ForTheSameGuildPseudonym()
    {
        string pseudonym = CC10Hashing.GuildPseudonym("guild-1");
        int first = CC10Hashing.GuildColorKey(pseudonym);
        int second = CC10Hashing.GuildColorKey(pseudonym);
        Assert.That(first, Is.EqualTo(second));
        Assert.That(first, Is.InRange(0, CC10Hashing.GuildColorPaletteSize - 1));
    }

    [Test]
    public void GuildColorKey_DiffersAcrossDifferentGuilds_AtLeastSometimes()
    {
        var keys = Enumerable.Range(0, 20)
            .Select(i => CC10Hashing.GuildColorKey(CC10Hashing.GuildPseudonym("guild-" + i)))
            .Distinct()
            .ToList();
        Assert.That(keys.Count, Is.GreaterThan(1), "20 different guilds should not all collide onto a single color index.");
    }

    [Test]
    public async Task ContestDistrict_EnrolledAndOwnerGuildColorKeys_AreServerDerived_NeverClientSupplied()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");
        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 7);
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 1 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 2 });
        await h.service.ReportCampaignChapterCompleteAsync(ctxA, null!, new ReportCampaignChapterRequest { RequestId = TestHarness.Req(), Chapter = 3 });

        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Guild, GuildId = "guild-1" });

        var enroll = await h.service.EnrollContestDistrictAsync(ctxA, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(enroll.Success, Is.True, enroll.ErrorCode);
        int expectedKey = CC10Hashing.GuildColorKey(CC10Hashing.GuildPseudonym("guild-1"));
        Assert.That(enroll.ContestDistrict!.EnrolledGuildColorKey, Is.EqualTo(expectedKey), "Server-derived from the already-verified enrolled guild's pseudonym, never from anything the client could supply in the enroll request.");
    }

    // ---- duplicate occupancy: a node's identity/position is never ambiguous ----

    [Test]
    public void EveryNode_HasAUniqueLayoutPosition_NoTwoNodesShareACoordinate()
    {
        var rows = new CC10RowSet();
        var positions = rows.Nodes.Select(n => (n.LayoutX, n.LayoutY)).ToList();
        Assert.That(positions.Distinct().Count(), Is.EqualTo(positions.Count));
    }

    [Test]
    public void TamperedDuplicateLayoutPosition_FailsValidation()
    {
        var rows = new CC10RowSet();
        rows.Nodes[1].LayoutX = rows.Nodes[0].LayoutX;
        rows.Nodes[1].LayoutY = rows.Nodes[0].LayoutY;
        Assert.That(rows.Validate(), Is.Not.Null);
    }

    [Test]
    public async Task ANodeCanNeverAppearOwnedByMoreThanOneOccupant_StructurallyOneFieldOnly()
    {
        // MapNodeDto.OccupantDisplayId is a single nullable string, not a list - the DTO shape itself makes
        // "duplicate occupancy" (two different occupants for one node) structurally impossible to represent.
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await UnlockOuterMarches(h, ctx);
        await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        var node = state.Nodes.Single(n => n.NodeId == "patrol_road");
        Assert.That(typeof(MapNodeDto).GetProperty("OccupantDisplayId")!.PropertyType, Is.EqualTo(typeof(string)));
        Assert.That(node.OccupantDisplayId, Is.Not.Null);
    }

    // ---- deterministic/stable ordering ----

    [Test]
    public async Task NodeOrdering_IsStable_AcrossRepeatedReads_AndMatchesTheCatalogOrder()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var first = await h.service.GetFrontierStateAsync(ctx, null!);
        var second = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(first.Nodes.Select(n => n.NodeId), Is.EqualTo(second.Nodes.Select(n => n.NodeId)), "Two reads of the same state return nodes in the identical order.");

        var rows = new CC10RowSet();
        Assert.That(first.Nodes.Select(n => n.NodeId), Is.EqualTo(rows.Nodes.Select(n => n.NodeId)), "Read order matches the server's own fixed catalog order - never re-sorted per request.");
    }

    [Test]
    public async Task NodeOrdering_IsStable_AcrossDifferentPlayers_SameCatalogOrderRegardlessOfOwnership()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        var ctxB = TestHarness.Ctx("player-b");
        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 3);
        await h.service.ExpandNodeAsync(ctxA, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });

        var stateA = await h.service.GetFrontierStateAsync(ctxA, null!);
        var stateB = await h.service.GetFrontierStateAsync(ctxB, null!);
        Assert.That(stateA.Nodes.Select(n => n.NodeId), Is.EqualTo(stateB.Nodes.Select(n => n.NodeId)), "Node order never depends on a particular player's ownership state.");
    }

    // ---- offline/reconnect-safe read behavior ----

    [Test]
    public async Task Read_IsSafeAfterOfflineWrite_ReflectsRealServerState_NoOfflineOnlyBranch()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 3);

        // An offline-queued mutation is rejected (existing shared pipeline rule) - the subsequent ordinary read must
        // reflect that nothing was mutated, with no special "was offline" read path of its own.
        var offlineAttempt = await h.service.ExpandNodeAsync(ctx, null!, new ExpandNodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road", OfflineQueued = true });
        Assert.That(offlineAttempt.ErrorCode, Is.EqualTo(CC10Errors.OfflineClaimRejected));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Nodes.Single(n => n.NodeId == "patrol_road").Owned, Is.False, "The rejected offline mutation never touched real state.");

        // A genuine reconnect (an ordinary read right after) works normally and reflects the same real state.
        var reconnectRead = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(reconnectRead.StateVersion, Is.EqualTo(state.StateVersion));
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
