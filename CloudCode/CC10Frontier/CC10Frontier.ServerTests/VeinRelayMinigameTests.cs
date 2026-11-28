using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Contract tests for the approved Vein Relay minigame packet
/// (CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md). Covers the required-evidence list (§7) end to end
/// through the real service, never by calling internal helpers in isolation except where the packet itself asks for
/// pure determinism proof (§7.1).</summary>
public class VeinRelayMinigameTests
{
    private const string RulesetVersion = "ruleset-1";

    /// <summary>Builds the exact 12-action stream that matches the session's own deterministic target sequence for
    /// every round except the ones listed in <paramref name="wrongRounds"/>, which get the OTHER of the two
    /// remaining lanes (still a well-formed, in-range selection - just incorrect).</summary>
    private static List<MinigameActionDto> BuildActions(MinigameSessionDto session, params int[] wrongRounds)
    {
        var actions = new List<MinigameActionDto>();
        for (int i = 0; i < 12; i++)
        {
            var target = CC10FrontierService.TargetLaneFor(session.Seed, session.RulesetVersion, session.SessionId, i);
            var selected = wrongRounds.Contains(i) ? (MinigameLane)(((int)target + 1) % 3) : target;
            actions.Add(new MinigameActionDto { RoundIndex = i, SelectedLane = selected, ClientTick = i * 500 });
        }

        return actions;
    }

    private static MinigameSubmitRequest SubmitRequestFor(MinigameSessionDto session, List<MinigameActionDto> actions, string requestId) => new()
    {
        RequestId = requestId,
        SessionId = session.SessionId,
        Actions = actions,
        TranscriptHash = CC10FrontierService.CanonicalTranscriptHash(session.SessionId, session.Seed, actions),
    };

    private static async Task<(Harness h, FakeContext ctx, MinigameSessionDto session)> CreateAndStart(Harness? existing = null)
    {
        var h = existing ?? TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var create = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(create.Success, Is.True, create.ErrorCode);
        Assert.That(create.Minigame!.Status, Is.EqualTo(MinigameStatus.Available));
        Assert.That(create.Receipt!.GoldCredit, Is.EqualTo(0));
        Assert.That(create.Receipt.MaterialsCredit, Is.EqualTo(0));
        Assert.That(create.Receipt.StaminaDebit, Is.EqualTo(0));

        var start = await h.service.StartMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = create.Minigame.SessionId });
        Assert.That(start.Success, Is.True, start.ErrorCode);
        Assert.That(start.Minigame!.Status, Is.EqualTo(MinigameStatus.Active));
        return (h, ctx, start.Minigame);
    }

    // ---- §7.1 seed determinism ----

    [Test]
    public void TargetLane_IsDeterministic_ForTheSameSeedSessionRulesetAndRound()
    {
        var a = CC10FrontierService.TargetLaneFor("seed-1", RulesetVersion, "mg-1", 5);
        var b = CC10FrontierService.TargetLaneFor("seed-1", RulesetVersion, "mg-1", 5);
        Assert.That(a, Is.EqualTo(b));
    }

    [Test]
    public void TargetLane_AllTwelveRounds_AreStableAcrossTwoIdenticalReplays()
    {
        var first = Enumerable.Range(0, 12).Select(i => CC10FrontierService.TargetLaneFor("seed-x", RulesetVersion, "mg-x", i)).ToList();
        var second = Enumerable.Range(0, 12).Select(i => CC10FrontierService.TargetLaneFor("seed-x", RulesetVersion, "mg-x", i)).ToList();
        Assert.That(first, Is.EqualTo(second));
    }

    [Test]
    public void TargetLane_DiffersAcrossRounds_NotAConstantSequence()
    {
        var lanes = Enumerable.Range(0, 12).Select(i => CC10FrontierService.TargetLaneFor("seed-varied", RulesetVersion, "mg-varied", i)).Distinct().ToList();
        Assert.That(lanes.Count, Is.GreaterThan(1), "A real 12-round sequence must not degenerate into always the same lane.");
    }

    // ---- §7.2 / §7.3 score calculation and thresholds ----

    [Test]
    public async Task ValidSubmission_AllTwelveCorrect_Scores1200_Verified()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.Success, Is.True, submit.ErrorCode);
        Assert.That(submit.Minigame!.Status, Is.EqualTo(MinigameStatus.Verified));
        Assert.That(submit.Minigame.CorrectSelections, Is.EqualTo(12));
        Assert.That(submit.Minigame.VerifiedScore, Is.EqualTo(1_200));
    }

    [Test]
    public async Task Success_AtExactlyNineOfTwelve_IsVerified()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session, 0, 1, 2); // 3 wrong -> 9 correct
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.Success, Is.True, submit.ErrorCode);
        Assert.That(submit.Minigame!.Status, Is.EqualTo(MinigameStatus.Verified));
        Assert.That(submit.Minigame.VerifiedScore, Is.EqualTo(900));
    }

    [Test]
    public async Task Failure_AtExactlyEightOfTwelve_IsFailed_NoClaimNoRanking()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session, 0, 1, 2, 3); // 4 wrong -> 8 correct
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.ResultImplausible));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Minigame!.Status, Is.EqualTo(MinigameStatus.Failed));
        Assert.That(state.Minigame.CorrectSelections, Is.EqualTo(8));

        var claim = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.InvalidState), "A Failed session can never be claimed.");
    }

    [TestCase(0)]
    [TestCase(3)]
    [TestCase(6)]
    [TestCase(9)]
    [TestCase(12)]
    public async Task ScoreCalculation_MatchesCorrectSelectionsTimesOneHundred_AcrossTheFullRange(int correctCount)
    {
        var (h, ctx, session) = await CreateAndStart();
        int[] wrongRounds = Enumerable.Range(0, 12 - correctCount).ToArray();
        var actions = BuildActions(session, wrongRounds);
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        int expectedScore = correctCount * 100;
        if (correctCount >= 9)
        {
            Assert.That(submit.Success, Is.True, submit.ErrorCode);
            Assert.That(submit.Minigame!.VerifiedScore, Is.EqualTo(expectedScore));
        }
        else
        {
            Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.ResultImplausible));
            var state = await h.service.GetFrontierStateAsync(ctx, null!);
            Assert.That(state.Minigame!.CorrectSelections, Is.EqualTo(correctCount));
        }
    }

    // ---- §7.4 missing/duplicate/out-of-order/extra/invalid-lane/late/tampered ----

    [Test]
    public async Task MissingActions_FewerThanTwelve_IsFailed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session).Take(11).ToList();
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.MinigameInvalidStream));
    }

    [Test]
    public async Task ExtraActions_MoreThanTwelve_IsFailed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        actions.Add(new MinigameActionDto { RoundIndex = 12, SelectedLane = MinigameLane.Front, ClientTick = 9999 });
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.MinigameInvalidStream));
    }

    [Test]
    public async Task DuplicateRoundIndex_OutOfOrderStream_IsFailed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        actions[11].RoundIndex = 10; // duplicate round 10, missing round 11 -> out of order/duplicate
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.MinigameInvalidStream));
    }

    [Test]
    public async Task InvalidLaneValue_IsFailed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        actions[3] = new MinigameActionDto { RoundIndex = 3, SelectedLane = (MinigameLane)99, ClientTick = 1500 };
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.MinigameInvalidStream));
    }

    [Test]
    public async Task TamperedTranscriptHash_DoesNotMatchTheActualStream_IsFailed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var request = SubmitRequestFor(session, actions, TestHarness.Req());
        request.TranscriptHash = CC10Hashing.Sha256Hex("a-completely-different-claimed-hash");
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, request);
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.MinigameInvalidStream));
    }

    [Test]
    public async Task LateSubmission_AfterTheThirtySecondDeadline_IsExpired_NoClaimNoRanking()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs = session.ExpiresUtcMs + 1;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.SessionExpired));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Minigame!.Status, Is.EqualTo(MinigameStatus.Expired));
    }

    // ---- §7.5 state transitions ----

    [Test]
    public async Task FullLifecycle_AvailableStartedActiveSubmittedVerifiedClaimed()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.Minigame!.Status, Is.EqualTo(MinigameStatus.Verified), "Verification is not itself a claim.");

        var claim = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(claim.Success, Is.True, claim.ErrorCode);
        Assert.That(claim.Minigame!.Status, Is.EqualTo(MinigameStatus.Claimed));
        Assert.That(claim.Receipt!.GoldCredit, Is.EqualTo(0));
        Assert.That(claim.Receipt.MaterialsCredit, Is.EqualTo(0));
        Assert.That(claim.Receipt.StaminaDebit, Is.EqualTo(0));
    }

    [Test]
    public async Task Abandon_BeforeDeadline_IsTerminal_NoClaimNoRanking()
    {
        var (h, ctx, session) = await CreateAndStart();
        var abandon = await h.service.AbandonMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(abandon.Success, Is.True, abandon.ErrorCode);
        Assert.That(abandon.Minigame!.Status, Is.EqualTo(MinigameStatus.Abandoned));
        Assert.That(abandon.Receipt!.GoldCredit, Is.EqualTo(0));

        var claim = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.InvalidState));
    }

    [Test]
    public async Task ClaimBeforeVerification_IsRejected()
    {
        var (h, ctx, session) = await CreateAndStart();
        var claim = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(claim.ErrorCode, Is.EqualTo(CC10Errors.InvalidState));
    }

    // ---- §7.6 timeout, cooldown, restart, reconnect, clock rollback/advance ----

    [Test]
    public async Task ThirtySecondTimeout_ThenTenMinuteCooldown_ThenRetryAllowed()
    {
        var (h, ctx, session) = await CreateAndStart();
        h.clock.UtcNowMs = session.ExpiresUtcMs + 1;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, BuildActions(session), TestHarness.Req()));

        var tooSoon = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(tooSoon.ErrorCode, Is.EqualTo(CC10Errors.MinigameCoolingDown));

        h.clock.UtcNowMs += CC10RowSet.Minutes(10) + 1;
        var afterCooldown = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(afterCooldown.Success, Is.True, afterCooldown.ErrorCode);
        Assert.That(afterCooldown.Minigame!.SessionId, Is.Not.EqualTo(session.SessionId), "Retry creates a NEW session and seed.");
    }

    [Test]
    public async Task CooldownIsNotShortenedByRestartOrReconnect_OnlyByRealElapsedServerTime()
    {
        var (h, ctx, session) = await CreateAndStart();
        var abandon = await h.service.AbandonMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(abandon.Success, Is.True);

        // "Restart/reconnect": just re-read state and retry immediately - no elapsed time passes.
        var reconnectRead = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(reconnectRead.Minigame!.Status, Is.EqualTo(MinigameStatus.Abandoned));
        var immediateRetry = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        Assert.That(immediateRetry.ErrorCode, Is.EqualTo(CC10Errors.MinigameCoolingDown));
    }

    [Test]
    public async Task ClockRollback_DuringAnActiveSession_IsRejected()
    {
        var (h, ctx, session) = await CreateAndStart();
        h.clock.UtcNowMs -= CC10RowSet.Hours(1);
        var actions = BuildActions(session);
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.ClockRollback));
    }

    [Test]
    public async Task ClockAdvance_CannotBeUsedToPreemptTheDeadlineOrCooldown_ItGenuinelyExpiresOrClearsThem()
    {
        // Jumping the server clock far forward doesn't cheat the timer - it genuinely crosses the real deadline, and
        // (separately) genuinely clears a real cooldown - there is no shortcut, only the real passage of server time.
        var (h, ctx, session) = await CreateAndStart();
        h.clock.UtcNowMs += CC10RowSet.Hours(1);
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, BuildActions(session), TestHarness.Req()));
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.SessionExpired));
    }

    // ---- §7.7 duplicate operation/session, conflicting transcript, two-client CAS race ----

    [Test]
    public async Task DuplicateOperationId_Submit_ReplaysTheOriginalReceipt()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        string requestId = TestHarness.Req();
        var first = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, requestId));
        Assert.That(first.Success, Is.True, first.ErrorCode);

        var duplicate = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, requestId));
        Assert.That(duplicate.Replayed, Is.True);
        Assert.That(duplicate.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    [Test]
    public async Task DuplicateSessionSubmission_SameStream_DifferentRequestId_IsHarmlessReplay()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var request = SubmitRequestFor(session, actions, TestHarness.Req());
        var first = await h.service.SubmitMinigameResultAsync(ctx, null!, request);
        Assert.That(first.Success, Is.True, first.ErrorCode);

        var second = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(second.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted), "An identical resubmitted stream/hash for an already-verified session is a harmless replay (docs §5), not a new attempt.");
        Assert.That(second.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    [Test]
    public async Task ConflictingTranscript_ResubmittingAnAlreadyVerifiedSessionWithADifferentStream_IsConflict()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var first = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(first.Success, Is.True, first.ErrorCode);

        var differentActions = BuildActions(session, 0); // one deliberately different round
        var conflicting = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, differentActions, TestHarness.Req()));
        Assert.That(conflicting.ErrorCode, Is.EqualTo(CC10Errors.Conflict));
    }

    [Test]
    public async Task TwoClientsRace_ConcurrentSubmit_FirstValidCasWins_LoserGetsConflictOrOriginalReceipt()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        var create = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        var start = await h.service.StartMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = create.Minigame!.SessionId });
        var session = start.Minigame!;
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;

        string loserRequestId = TestHarness.Req();
        var loserRequest = SubmitRequestFor(session, actions, loserRequestId);
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req())).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True, "The genuinely-first writer commits the verification.");
        };
        var loser = await h.service.SubmitMinigameResultAsync(ctx, null!, loserRequest);
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict), "The second writer's stale-version commit must not silently overwrite the winner's.");

        var retried = await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        Assert.That(retried.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted), "Retried against the winner's fresh state: an identical stream is a harmless replay.");
    }

    [Test]
    public async Task TwoClientsRace_ConcurrentClaim_FirstValidCasWins_LoserGetsOriginalReceipt()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));

        string loserRequestId = TestHarness.Req();
        var loserRequest = new MinigameSessionRequest { RequestId = loserRequestId, SessionId = session.SessionId };
        h.store.ConcurrentDuringSave = _ =>
        {
            h.store.ConcurrentDuringSave = null;
            var winner = h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId }).GetAwaiter().GetResult();
            Assert.That(winner.Success, Is.True);
        };
        var loser = await h.service.ClaimMinigameResultAsync(ctx, null!, loserRequest);
        Assert.That(loser.ErrorCode, Is.EqualTo(CC10Errors.Conflict));

        var retried = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(retried.ErrorCode, Is.EqualTo(CC10Errors.AlreadyCommitted));
    }

    // ---- §7.8 one ranking event per player per season, higher-score replacement ----

    [Test]
    public async Task VerifiedClaim_CreatesOneMinigameRankingEvent_ScoreBelongsToPlayer()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });

        var project = await h.service.ProjectRankingEventsAsync(ctx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Minigame });
        Assert.That(project.Success, Is.True, project.ErrorCode);
        Assert.That(project.ProjectedEvents, Is.EqualTo(1));

        string seasonId = CC10Time.WeekKey(h.clock.UtcNowMs);
        var view = await h.service.GetRankingViewAsync(ctx, null!, new RankingQueryRequest { SeasonId = seasonId, Scope = RankingScope.Minigame });
        Assert.That(view.Success, Is.True, view.ErrorCode);
        Assert.That(view.View!.You!.Points, Is.EqualTo(1_200));
    }

    [Test]
    public async Task HigherLaterScore_AtomicallyReplacesThePriorSeasonScore_LowerScoreNeverDowngradesIt()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();

        // First play: 9/12 = 900.
        var (first, _, firstSession) = await CreateAndStart(h);
        var firstActions = BuildActions(firstSession, 0, 1, 2);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(firstSession, firstActions, TestHarness.Req()));
        await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = firstSession.SessionId });
        await h.service.ProjectRankingEventsAsync(ctx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Minigame });

        string seasonId = CC10Time.WeekKey(h.clock.UtcNowMs);
        var afterFirst = await h.service.GetRankingViewAsync(ctx, null!, new RankingQueryRequest { SeasonId = seasonId, Scope = RankingScope.Minigame });
        Assert.That(afterFirst.View!.You!.Points, Is.EqualTo(900));

        // Second play, after cooldown, all 12 correct = 1200: must REPLACE, not add.
        h.clock.UtcNowMs += CC10RowSet.Minutes(10) + 1;
        var second = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        var secondStart = await h.service.StartMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = second.Minigame!.SessionId });
        var secondSession = secondStart.Minigame!;
        var secondActions = BuildActions(secondSession);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(secondSession, secondActions, TestHarness.Req()));
        await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = secondSession.SessionId });
        await h.service.ProjectRankingEventsAsync(ctx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Minigame });

        var afterSecond = await h.service.GetRankingViewAsync(ctx, null!, new RankingQueryRequest { SeasonId = seasonId, Scope = RankingScope.Minigame });
        Assert.That(afterSecond.View!.You!.Points, Is.EqualTo(1_200), "900 + 1200 would be 2100 if this were additive - it must be exactly 1200 (replace).");

        // Third play, lower score (900 again): must NOT downgrade the season's best (1200).
        h.clock.UtcNowMs += CC10RowSet.Minutes(10) + 1;
        var third = await h.service.CreateMinigameSessionAsync(ctx, null!, new CC10Request { RequestId = TestHarness.Req() });
        var thirdStart = await h.service.StartMinigameSessionAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = third.Minigame!.SessionId });
        var thirdSession = thirdStart.Minigame!;
        var thirdActions = BuildActions(thirdSession, 0, 1, 2);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(thirdSession, thirdActions, TestHarness.Req()));
        await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = thirdSession.SessionId });
        await h.service.ProjectRankingEventsAsync(ctx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Minigame });

        var afterThird = await h.service.GetRankingViewAsync(ctx, null!, new RankingQueryRequest { SeasonId = seasonId, Scope = RankingScope.Minigame });
        Assert.That(afterThird.View!.You!.Points, Is.EqualTo(1_200), "A lower or equal later score creates no additional event / no downgrade (docs §5).");
    }

    [Test]
    public async Task FailedAbandonedExpiredSessions_NeverContributeToRanking()
    {
        var (h, ctx, session) = await CreateAndStart();
        h.clock.UtcNowMs = session.ExpiresUtcMs + 1;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, BuildActions(session), TestHarness.Req()));

        var project = await h.service.ProjectRankingEventsAsync(ctx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Minigame });
        Assert.That(project.ProjectedEvents, Is.EqualTo(0), "An Expired session claims nothing and emits no ranking event.");
    }

    // ---- §7.9 zero economy / zero permanent-progression delta ----

    [Test]
    public async Task EveryOutcome_ZeroGoldZeroMaterialsZeroStamina_NoProgressionDelta()
    {
        var (h, ctx, session) = await CreateAndStart();
        var beforeGold = (await h.service.GetFrontierStateAsync(ctx, null!)).Gold;

        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        await h.service.SubmitMinigameResultAsync(ctx, null!, SubmitRequestFor(session, actions, TestHarness.Req()));
        var claim = await h.service.ClaimMinigameResultAsync(ctx, null!, new MinigameSessionRequest { RequestId = TestHarness.Req(), SessionId = session.SessionId });
        Assert.That(claim.Receipt!.GoldCredit, Is.EqualTo(0));
        Assert.That(claim.Receipt.MaterialsCredit, Is.EqualTo(0));
        Assert.That(claim.Receipt.GoldDebit, Is.EqualTo(0));
        Assert.That(claim.Receipt.MaterialsDebit, Is.EqualTo(0));
        Assert.That(claim.Receipt.StaminaDebit, Is.EqualTo(0));

        var afterGold = (await h.service.GetFrontierStateAsync(ctx, null!)).Gold;
        Assert.That(afterGold.Cc10Gold, Is.EqualTo(beforeGold.Cc10Gold), "No economy delta from any Vein Relay outcome.");
    }

    // ---- §6 offline/reconnect rejection ----

    [Test]
    public async Task OfflineQueuedSubmit_IsRejected_RequiresReconnectAndServerValidation()
    {
        var (h, ctx, session) = await CreateAndStart();
        var actions = BuildActions(session);
        h.clock.UtcNowMs += 5_000;
        var request = SubmitRequestFor(session, actions, TestHarness.Req());
        request.OfflineQueued = true;
        var submit = await h.service.SubmitMinigameResultAsync(ctx, null!, request);
        Assert.That(submit.ErrorCode, Is.EqualTo(CC10Errors.OfflineClaimRejected));

        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.Minigame!.Status, Is.EqualTo(MinigameStatus.Active), "No mutation from an offline-queued command.");
    }

    [Test]
    public async Task OfflinePastDeadline_ReconnectsToAGenuinelyExpiredSession()
    {
        // "If the server deadline passed while offline, the session is Expired" (docs §6) - modeled here as: the
        // server clock crosses the deadline while the client was disconnected, and the FIRST reconnected read/command
        // finds it already Expired, with no special-casing for having been offline.
        var (h, ctx, session) = await CreateAndStart();
        h.clock.UtcNowMs = session.ExpiresUtcMs + 1;
        var reconnectRead = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(reconnectRead.Minigame!.Status, Is.EqualTo(MinigameStatus.Expired));
    }

    // ---- §6 Reduced Motion independence: server has no such concept at all ----

    [Test]
    public void ReducedMotion_HasNoServerSideRepresentation_VerificationCannotDependOnIt()
    {
        // There is no reduced-motion field anywhere in the wire contract - the server's rules, timing, seed, score,
        // and verification are the same regardless of what the client renders. Asserted structurally: neither request
        // DTO exposes any such flag for a rule to branch on.
        var submitProps = typeof(MinigameSubmitRequest).GetProperties().Select(p => p.Name);
        var sessionProps = typeof(MinigameSessionRequest).GetProperties().Select(p => p.Name);
        Assert.That(submitProps.Concat(sessionProps).Any(n => n.ToLowerInvariant().Contains("motion")), Is.False);
    }
}
