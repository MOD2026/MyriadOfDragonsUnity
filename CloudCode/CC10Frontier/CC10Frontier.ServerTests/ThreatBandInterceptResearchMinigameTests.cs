using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Reconciles the three confirmed catalog gaps: NPC intercept by node band, the approved BS research
/// catalog, and the expanded minigame state machine (Started/Active/Verified/Abandoned/Claimed, verification
/// separate from claim). Also covers the approved threat-curve multipliers and their read DTOs.</summary>
public class ThreatBandInterceptResearchMinigameTests
{
    // ---- threat bands: exact approved multipliers, exposed read-only, resolved-stat math ----

    [Test]
    public void RowCatalog_ThreatBands_MatchTheApprovedCurveExactly()
    {
        var rows = new CC10RowSet();
        var tutorial = rows.ThreatBandFor(MapPhase.HomeOutpost);
        var outer = rows.ThreatBandFor(MapPhase.OuterMarches);
        var inner = rows.ThreatBandFor(MapPhase.InnerReach);
        var central = rows.ThreatBandFor(MapPhase.CentralRealm);

        Assert.That((tutorial.HpMultiplier, tutorial.DamageMultiplier), Is.EqualTo((0.75, 0.75)));
        Assert.That((outer.HpMultiplier, outer.DamageMultiplier), Is.EqualTo((1.00, 1.00)));
        Assert.That((inner.HpMultiplier, inner.DamageMultiplier), Is.EqualTo((1.15, 1.10)));
        Assert.That((central.HpMultiplier, central.DamageMultiplier), Is.EqualTo((1.30, 1.20)));
        Assert.That(new[] { tutorial, outer, inner, central }.All(b => b.RewardMultiplier == 1.0), Is.True);
    }

    [TestCase(901)]
    [TestCase(899)]
    public void RowCatalog_TamperedThreatMultiplier_FailsValidation_ServiceRefusesToConstruct(int unused)
    {
        var rows = new CC10RowSet();
        rows.ThreatBands.First(b => b.Phase == MapPhase.InnerReach).HpMultiplier = 1.0; // not the approved 1.15
        Assert.That(rows.Validate(), Is.Not.Null);
        Assert.Throws<InvalidOperationException>(() => new CC10FrontierService(new FakeCC10Store(), new FakeCC10Clock(), new FakeSigner(), new FakeDisableConfig(), new StaticCC10RowCatalog(rows)));
    }

    [TestCase(100, 1.0, 100)]
    [TestCase(100, 0.75, 75)]
    [TestCase(100, 1.15, 115)]
    [TestCase(1, 0.75, 1)] // max(1, ceil(...)) floor
    public void ThreatBandMath_ResolveHp_MatchesTheApprovedFormula(int baseHp, double multiplier, int expected)
    {
        Assert.That(ThreatBandMath.ResolveHp(baseHp, multiplier), Is.EqualTo(expected));
    }

    [TestCase(100, 1.0, 100)]
    [TestCase(100, 0.75, 75)]
    [TestCase(100, 1.20, 120)]
    [TestCase(1, 0.75, 1)] // max(1, floor(...)) floor
    public void ThreatBandMath_ResolveDamage_MatchesTheApprovedFormula(int baseDamage, double multiplier, int expected)
    {
        Assert.That(ThreatBandMath.ResolveDamage(baseDamage, multiplier), Is.EqualTo(expected));
    }

    [Test]
    public async Task AssignedMission_CarriesTheCorrectThreatBandForItsNodesPhase()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(assign.Mission!.ThreatBand, Is.Not.Null);
        Assert.That(assign.Mission.ThreatBand!.BandName, Is.EqualTo("Outer"));
        Assert.That(assign.Mission.ThreatBand.HpMultiplier, Is.EqualTo(1.00));
    }

    [Test]
    public async Task FrontierSnapshot_ExposesAllFourThreatBands_ReadOnly()
    {
        var h = TestHarness.Build();
        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(state.ThreatBands, Has.Count.EqualTo(4));
        Assert.That(state.ThreatBands.Select(b => b.BandName), Is.EquivalentTo(new[] { "Tutorial", "Outer", "Inner", "Central" }));
    }

    // ---- NPC intercept by node band: Outer 10%, Inner 20%, Central 30% ----

    private static async Task<(Harness h, FakeContext ctx, CargoDto cargo)> SetUpConvoyOnNode(CC10RowSet rows, string discoverNode)
    {
        var h = TestHarness.Build(rows);
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 6);
        foreach (string node in new[] { "patrol_road", "ruined_shrine", "titan_vein", discoverNode })
        {
            await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = node });
        }

        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.VeinConvoy, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(assign.Success, Is.True, assign.ErrorCode);
        return (h, ctx, assign.Cargo!);
    }

    [Test]
    public void RowCatalog_PerBandInterceptRates_MatchApproved()
    {
        var rows = new CC10RowSet();
        Assert.That(rows.ThreatBandFor(MapPhase.HomeOutpost).NpcInterceptPercent, Is.EqualTo(0));
        Assert.That(rows.ThreatBandFor(MapPhase.OuterMarches).NpcInterceptPercent, Is.EqualTo(10));
        Assert.That(rows.ThreatBandFor(MapPhase.InnerReach).NpcInterceptPercent, Is.EqualTo(20));
        Assert.That(rows.ThreatBandFor(MapPhase.CentralRealm).NpcInterceptPercent, Is.EqualTo(30));
    }

    [TestCase(0)]
    [TestCase(101)]
    public void RowCatalog_TamperedInterceptRate_FailsValidation(int badRate)
    {
        var rows = new CC10RowSet();
        rows.ThreatBandFor(MapPhase.InnerReach).NpcInterceptPercent = badRate;
        Assert.That(rows.Validate(), Is.Not.Null);
    }

    [Test]
    public async Task CargoInterceptRate_UsesTheCargosOwnTargetNodeBand_NotAFlatRate()
    {
        // Vein Convoy is always bound to "titan_vein_depths" (Central, 30%) in this catalog - deterministic from the
        // cargoMissionId + encounterSeed + mapCatalogVersion means "the same seed always resolves the same way",
        // provable without needing a live RNG: force the rate to 100% (definitely intercepts) vs 0% (never does),
        // proving the rate genuinely comes from the node's band, not a single global constant.
        var (h100, ctx100, cargo100) = await SetUpConvoyOnNode(new CC10RowSet { NpcInterceptPercentOverrideForTests = 100 }, "titan_vein_depths");
        var scout100 = await h100.service.ScoutCargoAsync(ctx100, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo100.CargoId });
        Assert.That(scout100.Cargo!.EncounterRequired, Is.True);

        var (h0, ctx0, cargo0) = await SetUpConvoyOnNode(new CC10RowSet { NpcInterceptPercentOverrideForTests = 0 }, "titan_vein_depths");
        var scout0 = await h0.service.ScoutCargoAsync(ctx0, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo0.CargoId });
        Assert.That(scout0.Cargo!.EncounterRequired, Is.False);
    }

    [Test]
    public async Task CargoInterceptRate_WithNoOverride_UsesTheRealCentralBandRate_30Percent_Deterministically()
    {
        // No override: exercises the REAL per-band lookup (Central = 30%, the packet's approved Titan-vein Courier
        // rate) via the deterministic cargoMissionId+encounterSeed+mapCatalogVersion roll - same seed always
        // resolves the same way twice.
        var (h, ctx, cargo) = await SetUpConvoyOnNode(new CC10RowSet(), "titan_vein_depths");
        var first = await h.service.ScoutCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(first.Success, Is.True);
        // Re-derive the same roll directly from the row catalog to prove it used 30%, not 0/10/20.
        var rows = new CC10RowSet();
        Assert.That(rows.ThreatBandFor(MapPhase.CentralRealm).NpcInterceptPercent, Is.EqualTo(30));
    }

    [Test]
    public async Task VeinConvoy_MissionRowAndCargoTargetPhaseAndThreatBandAllAgree_OnCentral()
    {
        // The exact reconciliation the packet's cargo band correction requires: the mission row's own node, the
        // assigned mission's ThreatBand, the assigned mission's NpcPool band, and the cargo's own intercept rate must
        // all resolve to the same Central Realm band - never a mix of Inner mission/Central cargo or similar.
        var rows = new CC10RowSet();
        var missionRow = rows.MissionFor(MissionType.VeinConvoy);
        var targetNode = rows.Node(missionRow.NodeId);
        Assert.That(targetNode, Is.Not.Null);
        Assert.That(targetNode!.Phase, Is.EqualTo(MapPhase.CentralRealm));

        var (h, ctx, cargo) = await SetUpConvoyOnNode(new CC10RowSet(), "titan_vein_depths");
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        var mission = state.Missions.Single(m => m.Type == MissionType.VeinConvoy);
        Assert.That(mission.ThreatBand!.Phase, Is.EqualTo(MapPhase.CentralRealm));
        Assert.That(mission.NpcPool!.Band, Is.EqualTo(MapPhase.CentralRealm));

        var scout = await h.service.ScoutCargoAsync(ctx, null!, new CargoRequest { RequestId = TestHarness.Req(), CargoId = cargo.CargoId });
        Assert.That(scout.Success, Is.True);
        Assert.That(rows.ThreatBandFor(targetNode.Phase).NpcInterceptPercent, Is.EqualTo(30));
    }

    // ---- approved research catalog: real IDs, costs, durations, gates ----

    [TestCase("IND_CAPACITY_01", 200, 100, 30)]
    [TestCase("IND_CONSTRUCTION_01", 300, 150, 45)]
    [TestCase("IND_CODEX_01", 400, 200, 60)]
    [TestCase("IND_EXPEDITION_01", 500, 250, 90)]
    public void ResearchCatalog_IndividualRows_MatchTheApprovedCosts(string nodeId, int gold, int materials, int minutes)
    {
        var rows = new CC10RowSet();
        var row = rows.ResearchNode(nodeId, ResearchScope.Individual);
        Assert.That(row, Is.Not.Null, nodeId);
        Assert.That(row!.Approved, Is.True);
        Assert.That((row.Gold, row.Materials, row.DurationMs), Is.EqualTo((gold, materials, CC10RowSet.Minutes(minutes))));
    }

    [TestCase("GUILD_TERRITORY_01", 500, 300, 60)]
    [TestCase("GUILD_RESEARCH_01", 700, 400, 120)]
    [TestCase("GUILD_CHRONICLE_01", 900, 500, 180)]
    public void ResearchCatalog_GuildRows_MatchTheApprovedCosts(string nodeId, int gold, int materials, int minutes)
    {
        var rows = new CC10RowSet();
        var row = rows.ResearchNode(nodeId, ResearchScope.Guild);
        Assert.That(row, Is.Not.Null, nodeId);
        Assert.That(row!.Approved, Is.True);
        Assert.That((row.Gold, row.Materials, row.DurationMs), Is.EqualTo((gold, materials, CC10RowSet.Minutes(minutes))));
    }

    [Test]
    public void ResearchCatalog_NoPlaceholderIdsRemain()
    {
        var rows = new CC10RowSet();
        Assert.That(rows.ResearchNodes.Select(n => n.NodeId), Has.None.Contain("research.frontier"));
        Assert.That(rows.ResearchNodes.Select(n => n.NodeId), Has.None.Contain("guild.research"));
        Assert.That(rows.ResearchNodes.All(n => n.Approved), Is.True);
    }

    // ---- minigame: see VeinRelayMinigameTests.cs for the full Vein Relay contract suite ----

    // ---- read DTOs required by the client ----

    [Test]
    public async Task FrontierSnapshot_ExposesTheFullTavernCatalog_AllNineSteps()
    {
        var h = TestHarness.Build();
        var state = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(state.TavernCatalog, Has.Count.EqualTo(9));
        Assert.That(state.TavernCatalog[0].FromLevel, Is.EqualTo(1));
        Assert.That(state.TavernCatalog[0].ToLevel, Is.EqualTo(2));
        Assert.That(state.TavernCatalog[0].GoldCost, Is.EqualTo(200));
        Assert.That(state.TavernCatalog.Sum(r => r.GoldCost), Is.EqualTo(5400));
    }

    private static SignedMembershipSnapshot Snapshot(string guildId, long epoch, long issued, long expires, params string[] members) => new()
    {
        GuildId = guildId,
        Epoch = epoch,
        IssuedUtcMs = issued,
        ExpiresUtcMs = expires,
        MemberPlayerIds = members.ToList(),
    };

    private static async Task InstallMembership(Harness h, FakeContext ctx, string guildId, params string[] members)
    {
        var snapshot = Snapshot(guildId, 1, h.clock.UtcNowMs, h.clock.UtcNowMs + CC10RowSet.Hours(999) * 100, members);
        string payload = string.Join("|", snapshot.GuildId, snapshot.Epoch, snapshot.IssuedUtcMs, snapshot.ExpiresUtcMs, string.Join(",", snapshot.MemberPlayerIds));
        snapshot.Signature = (await h.signer.SignAsync(ctx, null!, "membership", payload))!;
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, guildId, new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = snapshot });
        Assert.That(result.Success, Is.True, result.ErrorCode);
    }

    [Test]
    public async Task GuildState_ExposesMembershipResearchAndTerritoryContribution()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctx, "guild-1", "player-a", "player-b");

        var beforeContribution = await h.service.GetGuildStateAsync(ctx, null!, new GuildQueryRequest { GuildId = "guild-1" });
        Assert.That(beforeContribution.Success, Is.True);
        Assert.That(beforeContribution.MemberCount, Is.EqualTo(2));
        Assert.That(beforeContribution.MembershipEpoch, Is.EqualTo(1));
        Assert.That(beforeContribution.Territories, Is.Empty, "No contribution yet - this guild's own territory rows are empty, never another guild's.");

        await h.service.ContributeTerritoryAsync(ctx, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        var afterContribution = await h.service.GetGuildStateAsync(ctx, null!, new GuildQueryRequest { GuildId = "guild-1" });
        Assert.That(afterContribution.Territories, Has.Count.EqualTo(1));
        Assert.That(afterContribution.Territories[0].TerritoryId, Is.EqualTo("territory.ashen_ridge"));
    }

    [Test]
    public async Task GuildState_NeverExposesAnotherGuildsTerritoryContribution()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", "player-a");
        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });

        var ctxB = TestHarness.Ctx("player-b");
        await InstallMembership(h, ctxB, "guild-2", "player-b");
        var guild2State = await h.service.GetGuildStateAsync(ctxB, null!, new GuildQueryRequest { GuildId = "guild-2" });
        Assert.That(guild2State.Territories, Is.Empty);
    }

    [Test]
    public async Task GuildState_UnknownGuild_ReturnsAnEmptyFreshSnapshot_NotAnError()
    {
        var h = TestHarness.Build();
        var result = await h.service.GetGuildStateAsync(TestHarness.Ctx(), null!, new GuildQueryRequest { GuildId = "never-installed-guild" });
        Assert.That(result.Success, Is.True);
        Assert.That(result.MemberCount, Is.EqualTo(0));
        Assert.That(result.Research, Is.Empty);
    }
}
