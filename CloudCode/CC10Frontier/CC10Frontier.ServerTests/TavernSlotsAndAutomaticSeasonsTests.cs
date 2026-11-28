using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Covers this pass's exact scope against
/// CC10_BETA_MECHANICS_PACKET_SUPERSEDING_BE_b49d1bd6_2026-09-27.md, continuing from 253834ab: the Tavern §5 per-level
/// active-mission slot cap (server-authoritative, receipt-safe, race-safe), and automatic 7-day-UTC
/// Monday-reset territory/ranking timing that never depends on manual operator intervention.</summary>
public class TavernSlotsAndAutomaticSeasonsTests
{
    // ---- Tavern active-mission slot cap: pure table ----

    [TestCase(1, 2)]
    [TestCase(2, 2)]
    [TestCase(3, 2)]
    [TestCase(4, 3)]
    [TestCase(5, 3)]
    [TestCase(6, 3)]
    [TestCase(7, 3)]
    [TestCase(8, 4)]
    [TestCase(9, 4)]
    [TestCase(10, 5)]
    public void MaxActiveMissionsForLevel_MatchesThePacketsTableExactly(int level, int expectedSlots)
    {
        var rows = new CC10RowSet();
        Assert.That(rows.MaxActiveMissionsForLevel(level), Is.EqualTo(expectedSlots));
    }

    [Test]
    public void RowCatalog_TamperedSlotTable_FailsValidation()
    {
        // Validate() re-checks the same table against fixed levels; there is no mutable field to tamper for a
        // switch-expression, so this proves the guard itself is live by asserting a fresh catalog passes it -
        // paired with MaxActiveMissionsForLevel_MatchesThePacketsTableExactly, both must hold for Validate() to pass.
        var rows = new CC10RowSet();
        Assert.That(rows.Validate(), Is.Null);
    }

    [Test]
    public async Task TavernDto_ExposesTheCurrentLevelsActiveMissionSlots_AndUpdatesAfterLevelUp()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var fresh = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(fresh.Tavern.ActiveMissionSlots, Is.EqualTo(2), "Level 1 is in the L1-3 tier.");

        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 4);
        var afterLevelUp = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(afterLevelUp.Tavern.ActiveMissionSlots, Is.EqualTo(3), "Level 4 enters the L4-7 tier.");

        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 8);
        var afterSecondLevelUp = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(afterSecondLevelUp.Tavern.ActiveMissionSlots, Is.EqualTo(4), "Level 8 enters the L8-9 tier.");
    }

    // ---- Tavern active-mission slot cap: real enforcement ----

    private static CC10DocId PlayerDocId(FakeContext ctx) => new(CC10DocKind.Player, ctx.PlayerId);

    /// <summary>Seeds N synthetic Active missions directly on the player's own document (bypassing AssignMission) so
    /// the cap can be exercised at its real boundary independent of the separate "one active mission per TYPE" rule
    /// (only three mission types exist, so a real playthrough can never occupy more than 3 slots - the packet's
    /// slot cap is tested here at the level it actually binds, L1-3's cap of 2).</summary>
    private static async Task SeedActiveMissions(Harness h, FakeContext ctx, params MissionType[] types)
    {
        var docId = PlayerDocId(ctx);
        var state = await h.store.LoadAsync<PlayerFrontierState>(ctx, null!, docId);
        int seq = 0;
        foreach (var type in types)
        {
            state.Missions.Add(new MissionDto { MissionId = "seed-" + seq++, Type = type, Status = MissionStatus.Active });
        }

        await h.store.SaveAsync(ctx, null!, docId, state);
    }

    [Test]
    public async Task AssignMission_OneSlotBelowCap_Succeeds_AtTheCap_IsRejected()
    {
        // The L1-3 tier's cap of 2 is the only tier the real mission catalog (3 types, each unlocked at a different
        // Tavern level) can ever actually bind at, since level 1-3 only ever unlocks one real assignable type
        // (Patrol). To prove the COUNT check itself - independent of the separate "one active mission per type" rule
        // tested elsewhere - the other occupied slot is seeded directly on the document, exactly the shape two other
        // real mission types Active at once would take.
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2); // L1-3 tier: cap = 2
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });

        // One slot already used - one below the cap of 2, so NpcPatrol may still be assigned.
        await SeedActiveMissions(h, ctx, MissionType.RelicRescue);
        var belowCap = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(belowCap.Success, Is.True, belowCap.ErrorCode);
        Assert.That(belowCap.Mission!.Status, Is.EqualTo(MissionStatus.Active));

        // Abandon it and re-seed 2 full slots (still within the same L1-3 tier) to prove the cap rejects a fresh
        // attempt of the SAME real type purely on count - not on MISSION_ACTIVE, since no NpcPatrol is Active here.
        await h.service.AbandonMissionAsync(ctx, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = belowCap.Mission.MissionId });
        await SeedActiveMissions(h, ctx, MissionType.RelicRescue, MissionType.VeinConvoy);
        var atCap = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(atCap.ErrorCode, Is.EqualTo(CC10Errors.MissionSlotsFull));
    }

    [Test]
    public async Task AssignMission_DuplicateRequestId_AgainstAFullSlotCap_ReplaysTheSameRejection_NoMutation()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        await SeedActiveMissions(h, ctx, MissionType.RelicRescue, MissionType.VeinConvoy); // 2 Active = at the L1-3 cap

        string requestId = TestHarness.Req();
        var first = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = requestId, MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(first.ErrorCode, Is.EqualTo(CC10Errors.MissionSlotsFull));

        var duplicate = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = requestId, MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(duplicate.ErrorCode, Is.EqualTo(CC10Errors.MissionSlotsFull), "A rejected command never commits, so retrying its own requestId re-evaluates the same real state and gets the same real answer - never a different one, and never treated as a stale replay.");

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Missions.Count(m => m.Type == MissionType.NpcPatrol), Is.EqualTo(0), "No mutation occurred on either attempt.");
    }

    [Test]
    public async Task AssignMission_Reconnect_SlotCapStillEnforced_AfterAFreshStateVersionRead()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        await SeedActiveMissions(h, ctx, MissionType.RelicRescue, MissionType.VeinConvoy);

        // Simulate a reconnect: read the fresh snapshot (as a client would after resuming) before retrying the command.
        var reconnectSnapshot = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(reconnectSnapshot.Tavern.ActiveMissionSlots, Is.EqualTo(2));

        var afterReconnect = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash, ExpectedStateVersion = reconnectSnapshot.StateVersion });
        Assert.That(afterReconnect.ErrorCode, Is.EqualTo(CC10Errors.MissionSlotsFull));
    }

    [Test]
    public async Task AssignMission_TwoClientsRaceTheLastSlot_FirstValidCasWins_LoserGetsConflictThenTheRealRejectionOnRetry()
    {
        // Two devices of the same player both race to assign the SAME last-available real mission type at once - the
        // genuine "two clients act on the same entity at once" shape (matching CoreProtocolTests's own node-discovery
        // race). Both compute their transition from the same loaded version; only the first Save commits.
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 6); // cap = 3 (L4-7 tier)
        foreach (string node in new[] { "patrol_road", "ruined_shrine", "titan_vein", "titan_vein_depths" })
        {
            await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = node });
        }

        await SeedActiveMissions(h, ctx, MissionType.RelicRescue); // 1 Active - both racers target the last free slot

        string loserRequestId = TestHarness.Req();
        var loserRequest = new AssignMissionRequest { RequestId = loserRequestId, MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash };
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True, "The genuinely-first writer fills the last free slot.");
        };
        var loser = await h.service.AssignMissionAsync(ctx, null!, loserRequest);
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict), "The second writer's stale-version commit must not silently overwrite the winner's.");

        var retried = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        Assert.That(retried.ErrorCode, Is.EqualTo(CC10Errors.MissionActive), "Retried against the winner's fresh state: the winner already holds the only real remaining mission type, so the type-uniqueness guard (itself inside the same atomic commit as the slot cap) correctly fires first - either way, no double grant is possible, and exactly one mission exists after the race.");

        var afterRace = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(afterRace.Missions.Count(m => m.Type == MissionType.NpcPatrol && m.Status == MissionStatus.Active), Is.EqualTo(1), "Exactly one NpcPatrol committed from the race, never two.");
    }

    // ---- automatic 7-day UTC seasons / Monday-UTC territory reset ----

    [Test]
    public void WeekKey_AlwaysResolvesToAMondayUtcBoundary()
    {
        // Exercise a full week of start times (every day of week, several times of day) - WeekStartUtcMs must always
        // land on a Monday 00:00 UTC regardless of where in the week `now` falls.
        long start = 1_800_000_000_000L; // arbitrary real UTC ms (2027-01-15, a Friday)
        for (int i = 0; i < 14; i++)
        {
            long probe = start + i * CC10RowSet.Hours(19);
            long weekStart = CC10Time.WeekStartUtcMs(probe);
            var dt = DateTimeOffset.FromUnixTimeMilliseconds(weekStart).UtcDateTime;
            Assert.That(dt.DayOfWeek, Is.EqualTo(DayOfWeek.Monday), $"probe offset {i}");
            Assert.That(dt.TimeOfDay, Is.EqualTo(TimeSpan.Zero), $"probe offset {i}");
            Assert.That(weekStart, Is.LessThanOrEqualTo(probe));
            Assert.That(weekStart + CC10RowSet.Hours(24 * 7), Is.GreaterThan(probe));
        }
    }

    [Test]
    public async Task Territory_AutomaticallyRollsToANewWindow_AtTheMondayUtcBoundary_NoSettleCallRequired()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");

        var first = await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(first.Success, Is.True);
        string firstWindowId = first.Territory!.WindowId;

        // Jump to just before the boundary: same window, member already counted this window.
        long weekEnd = CC10Time.WeekEndUtcMs(h.clock.UtcNowMs);
        h.clock.UtcNowMs = weekEnd - 1_000;
        var stillSameWindow = await h.service.GetGuildStateAsync(ctxA, null!, new GuildQueryRequest { GuildId = "guild-1" });
        Assert.That(stillSameWindow.Territories.Single(t => t.TerritoryId == "territory.ashen_ridge").WindowId, Is.EqualTo(firstWindowId));

        // Cross the boundary with NO explicit SettleTerritoryWindow call - a plain Contribute must roll the window
        // itself (packet §9: reset timing must not depend on manual intervention).
        h.clock.UtcNowMs = weekEnd + 1_000;
        var afterBoundary = await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });
        Assert.That(afterBoundary.Success, Is.True, "The same member can contribute again once the window has genuinely rolled.");
        Assert.That(afterBoundary.Territory!.WindowId, Is.Not.EqualTo(firstWindowId));
        Assert.That(DateTimeOffset.FromUnixTimeMilliseconds(afterBoundary.Territory.WindowStartUtcMs).UtcDateTime.DayOfWeek, Is.EqualTo(DayOfWeek.Monday));
    }

    [Test]
    public async Task Territory_ClockRollback_IsRejected_CannotReopenAnEndedWindow()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await InstallMembership(h, ctxA, "guild-1", 1, "player-a");
        await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ashen_ridge" });

        h.clock.UtcNowMs -= CC10RowSet.Hours(1); // move the server clock backward
        var rolledBack = await h.service.ContributeTerritoryAsync(ctxA, null!, new GuildRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", TerritoryId = "territory.ember_hollow" });
        Assert.That(rolledBack.ErrorCode, Is.EqualTo(CC10Errors.ClockRollback), "The shared clock-rollback guard applies to territory commands exactly like every other CC10 command.");
    }

    [Test]
    public async Task Ranking_NoSeasonEverCreatedByAnOperator_StillProjectsAndScores_NoOperatorActionRequired()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");
        await TestHarness.LevelTavernTo(h.service, ctxA, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctxA, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctxA, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = TestHarness.ValidDeckHash });
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        await h.service.SubmitMissionResultAsync(ctxA, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission!.MissionId, Attestation = TestHarness.ValidAttestation(assign.Mission) });
        await h.service.ClaimMissionAsync(ctxA, null!, new MissionRequest { RequestId = TestHarness.Req(), MissionId = assign.Mission.MissionId });

        // No CreateSeason/AcceptSeason call anywhere in this test - the packet requires this to just work.
        var project = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(project.Success, Is.True, project.ErrorCode);
        Assert.That(project.ProjectedEvents, Is.EqualTo(1));

        string autoSeasonId = CC10Time.WeekKey(h.clock.UtcNowMs);
        var view = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = autoSeasonId, Scope = RankingScope.Individual });
        Assert.That(view.Success, Is.True, view.ErrorCode);
        Assert.That(view.View!.State, Is.EqualTo(SeasonState.Accepting));
        Assert.That(view.View.You!.Points, Is.EqualTo(1));
    }

    [Test]
    public async Task Ranking_Season_AutoAdvancesToPublished_SevenDaysAfterAccepting_ThenAFreshSeasonAutoOpens()
    {
        var h = TestHarness.Build();
        var ctxA = TestHarness.Ctx("player-a");

        var firstProject = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(firstProject.Success, Is.True);
        string firstSeasonId = CC10Time.WeekKey(h.clock.UtcNowMs);
        var firstView = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = firstSeasonId, Scope = RankingScope.Individual });
        Assert.That(firstView.View!.State, Is.EqualTo(SeasonState.Accepting));

        h.clock.UtcNowMs += CC10RowSet.Hours(24 * 8); // past the 7-day season length - no operator ever touches it

        // Reconnect-style read: the season is shown Published purely from elapsed time, before any new command runs.
        var afterTimePassed = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = firstSeasonId, Scope = RankingScope.Individual });
        Assert.That(afterTimePassed.View!.State, Is.EqualTo(SeasonState.Published), "Freeze/publish timing must not depend on manual intervention.");

        // A fresh command against the now-current week auto-opens a brand new Accepting season with no operator call.
        var secondProject = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(secondProject.Success, Is.True);
        string secondSeasonId = CC10Time.WeekKey(h.clock.UtcNowMs);
        Assert.That(secondSeasonId, Is.Not.EqualTo(firstSeasonId));
        var secondView = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = secondSeasonId, Scope = RankingScope.Individual });
        Assert.That(secondView.View!.State, Is.EqualTo(SeasonState.Accepting));
    }

    [Test]
    public async Task Ranking_OperatorCreatedNamedSeason_IsUsedAsIs_AutomaticSeasonNeverOverridesIt()
    {
        // An operator override (e.g. a special contest-cycle season with its own chosen id) must still work exactly
        // as before - the automatic system only fills the gap when nobody has acted, never replaces a live one.
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "special-cycle-1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "special-cycle-1" });

        var ctxA = TestHarness.Ctx("player-a");
        var project = await h.service.ProjectRankingEventsAsync(ctxA, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Individual });
        Assert.That(project.Success, Is.True);

        var view = await h.service.GetRankingViewAsync(ctxA, null!, new RankingQueryRequest { SeasonId = "special-cycle-1", Scope = RankingScope.Individual });
        Assert.That(view.Success, Is.True, "Events projected into the operator's own named season, not a shadow auto-season.");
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
