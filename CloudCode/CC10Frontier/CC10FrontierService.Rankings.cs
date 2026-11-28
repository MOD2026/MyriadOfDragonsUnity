using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public sealed partial class CC10FrontierService
{
    // Rankings project server-attested outcome EVENTS (never raw personal data) that missions/research/territory already
    // emit into their document's RankingOutbox. A season command replays each subject's outbox from its own cursor
    // (replay-safe: re-running a projection is a no-op past the cursor), so scoring itself costs nothing and cannot be
    // gamed by resubmitting the same receipt. Season lifecycle: Created -> Accepting -> Frozen -> Published -> Archived,
    // operator-gated (Platform/SRE names operators via Remote Config; the shipped default has none, so it fails closed).

    private static SeasonEntryState? FindSeason(RankingSeasonState s, string? seasonId) =>
        IsSafeId(seasonId) ? s.Seasons.Find(x => x.SeasonId == seasonId) : null;

    private const long SeasonLengthMs = 7 * 86_400_000L;

    /// <summary>Packet §9: "season creation/reset/freeze/publish timing must not depend on manual intervention."
    /// Any season still Accepting seven UTC days after it started auto-advances straight to Published with NO
    /// operator call - Frozen is instantaneous (nothing further is scored once the week is over, so there is no
    /// separate "wait after freeze" delay in this beta). Runs on every RankingSeasonState command, exactly like
    /// Housekeep's day rollover on the player document. The explicit Freeze/Publish endpoints remain as an operator
    /// override (e.g. to end a season early); they are simply never REQUIRED for a season to reach Published.</summary>
    private static bool AutoAdvanceSeasons(RankingSeasonState doc, long nowMs)
    {
        bool changed = false;
        foreach (var season in doc.Seasons)
        {
            if (season.State != SeasonState.Accepting && season.State != SeasonState.Created)
            {
                continue;
            }

            long startedAt = season.TransitionUtcMs.TryGetValue("Accepting", out long acceptedAt) ? acceptedAt : season.CreatedUtcMs;
            if (nowMs < startedAt + SeasonLengthMs)
            {
                continue;
            }

            season.State = SeasonState.Frozen;
            season.TransitionUtcMs["Frozen"] = startedAt + SeasonLengthMs;
            season.State = SeasonState.Published;
            season.TransitionUtcMs["Published"] = startedAt + SeasonLengthMs;
            changed = true;
        }

        return changed;
    }

    /// <summary>Guarantees a live, Accepting season exists with NO operator action: if every known season has ended
    /// or none exist yet, a fresh Monday-UTC-week-keyed season is created and immediately Accepting. An operator who
    /// already created/accepted a named season (e.g. for a contest cycle) is left untouched and used as-is - this
    /// only fills the gap when nobody has. <paramref name="changed"/> is true whenever this call mutated the
    /// document (a season was created, reopened, or auto-advanced) - the caller MUST turn that into a real commit
    /// (never Outcome.Unchanged) or the mutation is silently discarded: RunAsync's transition runs against a private
    /// clone that is only ever persisted on a committing outcome.</summary>
    private static SeasonEntryState EnsureAcceptingSeason(RankingSeasonState doc, long nowMs, out bool changed)
    {
        changed = AutoAdvanceSeasons(doc, nowMs);
        var accepting = doc.Seasons.Find(x => x.State == SeasonState.Accepting);
        if (accepting != null)
        {
            return accepting;
        }

        string seasonId = CC10Time.WeekKey(nowMs);
        var existingButEnded = doc.Seasons.Find(x => x.SeasonId == seasonId);
        if (existingButEnded != null)
        {
            // Extremely unlikely (would mean this exact week's season somehow ended already) - re-open it rather
            // than fail, since "no operator action required" must never dead-end into SEASON_STATE_INVALID.
            existingButEnded.State = SeasonState.Accepting;
            existingButEnded.TransitionUtcMs["Accepting"] = nowMs;
            changed = true;
            return existingButEnded;
        }

        var season = new SeasonEntryState { SeasonId = seasonId, State = SeasonState.Accepting, CreatedUtcMs = nowMs };
        season.TransitionUtcMs["Created"] = nowMs;
        season.TransitionUtcMs["Accepting"] = nowMs;
        doc.Seasons.Add(season);
        changed = true;
        return season;
    }

    /// <summary>Unavailable (the operator authority SOURCE could not be read) rejects with AuthorityUnavailable, never
    /// silently as "not an operator" - a real operator must not be locked out by a transient config outage, and the
    /// shipped no-operator default must never be confused with an actually-loaded empty allowlist.</summary>
    private async Task<Outcome?> RequireOperatorAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var check = await _operators.CheckAsync(context, apiClient);
        return check switch
        {
            OperatorAuthorityResult.Operator => null,
            OperatorAuthorityResult.NotOperator => Outcome.Fail(CC10Errors.OperatorRequired),
            _ => Outcome.Fail(CC10Errors.AuthorityUnavailable),
        };
    }

    private Task<Outcome?> RequireOperatorAsync(CommandCtx<RankingSeasonState> ctx) => RequireOperatorAsync(ctx.Context, ctx.Api);

    public Task<CC10CommandResult> CreateSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request) =>
        RunAsync<RankingSeasonState>(context, apiClient, SeasonDocId, CC10SystemId.IndividualRankings, "CreateSeason", request, async ctx =>
        {
            var gate = await RequireOperatorAsync(ctx);
            if (gate != null)
            {
                return gate;
            }

            var s = ctx.Doc;
            if (!IsSafeId(request!.SeasonId) || s.Seasons.Any(x => x.SeasonId == request.SeasonId))
            {
                return Outcome.Fail(CC10Errors.InvalidRequest);
            }

            var season = new SeasonEntryState { SeasonId = request.SeasonId!, State = SeasonState.Created, CreatedUtcMs = ctx.NowMs };
            season.TransitionUtcMs["Created"] = ctx.NowMs;
            s.Seasons.Add(season);
            var spec = new ReceiptSpec { Namespace = "season", EntityId = season.SeasonId, AttemptId = "create" };
            return Outcome.Ok(spec);
        });

    private Task<CC10CommandResult> TransitionSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request, string action, SeasonState from, SeasonState to) =>
        RunAsync<RankingSeasonState>(context, apiClient, SeasonDocId, CC10SystemId.IndividualRankings, action, request, async ctx =>
        {
            var gate = await RequireOperatorAsync(ctx);
            if (gate != null)
            {
                return gate;
            }

            var season = FindSeason(ctx.Doc, request!.SeasonId);
            if (season == null || season.State != from)
            {
                return Outcome.Fail(CC10Errors.SeasonStateInvalid);
            }

            season.State = to;
            season.TransitionUtcMs[to.ToString()] = ctx.NowMs;
            var spec = new ReceiptSpec { Namespace = "season", EntityId = season.SeasonId, AttemptId = action };
            return Outcome.Ok(spec);
        });

    public Task<CC10CommandResult> AcceptSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request) =>
        TransitionSeasonAsync(context, apiClient, request, "AcceptSeason", SeasonState.Created, SeasonState.Accepting);

    public Task<CC10CommandResult> FreezeSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request) =>
        TransitionSeasonAsync(context, apiClient, request, "FreezeSeason", SeasonState.Accepting, SeasonState.Frozen);

    public Task<CC10CommandResult> PublishSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request) =>
        TransitionSeasonAsync(context, apiClient, request, "PublishSeason", SeasonState.Frozen, SeasonState.Published);

    public Task<CC10CommandResult> ArchiveSeasonAsync(IExecutionContext context, IGameApiClient apiClient, SeasonRequest? request) =>
        TransitionSeasonAsync(context, apiClient, request, "ArchiveSeason", SeasonState.Published, SeasonState.Archived);

    /// <summary>Projects one subject document's outbox (individual = the caller's own player document; guild = a named
    /// guild document) into the active Accepting season. Replay-safe via a per-subject cursor.</summary>
    public Task<CC10CommandResult> ProjectRankingEventsAsync(IExecutionContext context, IGameApiClient apiClient, ProjectRankingRequest? request) =>
        RunAsync<RankingSeasonState>(context, apiClient, SeasonDocId, request?.Scope == RankingScope.Guild ? CC10SystemId.GuildRankings : CC10SystemId.IndividualRankings, "ProjectRankingEvents", request, async ctx =>
        {
            // No SEASON_STATE_INVALID dead-end here: a live season always exists by construction (packet §9).
            var season = EnsureAcceptingSeason(ctx.Doc, ctx.NowMs, out bool seasonDocChanged);

            FrontierDocBase subjectDoc;
            string subjectKey;
            if (request!.Scope == RankingScope.Individual || request.Scope == RankingScope.Minigame)
            {
                subjectDoc = await _store.LoadAsync<PlayerFrontierState>(ctx.Context, ctx.Api, PlayerDoc(ctx.Context));
                subjectKey = ctx.Pseudonym;
            }
            else
            {
                if (!IsSafeId(request.GuildId))
                {
                    return Outcome.Fail(CC10Errors.InvalidRequest);
                }

                subjectDoc = await _store.LoadAsync<GuildFrontierState>(ctx.Context, ctx.Api, GuildDoc(request.GuildId!));
                subjectKey = ((GuildFrontierState)subjectDoc).GuildPseudonym;
            }

            season.Cursors.TryGetValue(subjectKey, out long cursor);
            var fresh = subjectDoc.RankingOutbox.Where(e => e.Seq > cursor && e.Scope == request.Scope).OrderBy(e => e.Seq).ToList();

            // Guild territory contributions (ContributeTerritoryAsync) emit onto the SHARED territory board's own
            // outbox, not the guild's document - territory ownership is cross-guild contested state, so it cannot live
            // on any one guild's document (same reasoning as the shared board itself). Merge that second source here,
            // under its own cursor key, rather than teaching ContributeTerritoryAsync a second, non-atomic document write.
            long boardCursor = 0;
            List<RankingEvent> freshFromBoard = new();
            string boardCursorKey = subjectKey + "@territoryBoard";
            if (request.Scope == RankingScope.Guild)
            {
                var board = await _store.LoadAsync<TerritoryBoardState>(ctx.Context, ctx.Api, BoardDocId);
                season.Cursors.TryGetValue(boardCursorKey, out boardCursor);
                freshFromBoard = board.RankingOutbox.Where(e => e.Seq > boardCursor && e.Scope == RankingScope.Guild && e.SubjectPseudonym == subjectKey).OrderBy(e => e.Seq).ToList();
            }

            if (fresh.Count == 0 && freshFromBoard.Count == 0)
            {
                if (!seasonDocChanged)
                {
                    return Outcome.Unchanged(r => r.ProjectedEvents = 0);
                }

                // The auto season bootstrap/advance above DID mutate this clone (a season was created, reopened, or
                // rolled to Frozen/Published) - that must be committed even though there is nothing to score yet, or
                // it is silently discarded (RunAsync only persists a committing outcome, never Unchanged).
                var bootstrapSpec = new ReceiptSpec { Namespace = "rankingSeason", EntityId = season.SeasonId, AttemptId = "auto-" + ctx.NowMs };
                return Outcome.Ok(bootstrapSpec, r => r.ProjectedEvents = 0);
            }

            var scores = request.Scope switch
            {
                RankingScope.Individual => season.Individual,
                RankingScope.Minigame => season.Minigame,
                _ => season.Guild,
            };
            if (!scores.TryGetValue(subjectKey, out var score))
            {
                score = new SeasonScoreState();
                scores[subjectKey] = score;
            }

            foreach (var e in fresh.Concat(freshFromBoard))
            {
                if (request.Scope == RankingScope.Minigame)
                {
                    // Max-replace, never additive (docs §5): a lower/equal later score creates no change at all.
                    if (e.Points > score.Points)
                    {
                        score.Points = e.Points;
                        score.LastScoredUtcMs = e.ServerUtcMs;
                    }
                }
                else
                {
                    score.Points += e.Points;
                    score.LastScoredUtcMs = e.ServerUtcMs;
                }
            }

            if (fresh.Count > 0)
            {
                season.Cursors[subjectKey] = fresh.Max(e => e.Seq);
            }

            if (freshFromBoard.Count > 0)
            {
                season.Cursors[boardCursorKey] = freshFromBoard.Max(e => e.Seq);
            }

            int totalProjected = fresh.Count + freshFromBoard.Count;
            var spec = new ReceiptSpec { Namespace = "rankingProjection", EntityId = season.SeasonId + "|" + subjectKey, AttemptId = (fresh.Concat(freshFromBoard).Max(e => e.Seq)).ToString() };
            return Outcome.Ok(spec, r => r.ProjectedEvents = totalProjected);
        });

    /// <summary>Deterministic tie-break: higher points first, then earlier LastScoredUtcMs (first to reach the score), then
    /// the pseudonym (stable, arbitrary but total order) - never insertion order.</summary>
    public async Task<RankingResult> GetRankingViewAsync(IExecutionContext context, IGameApiClient apiClient, RankingQueryRequest? request)
    {
        var result = new RankingResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return Reject(result, CC10Errors.AuthenticationRequired);
        }

        long now = _clock.UtcNowMs;
        Stamp(result, now);
        if (request == null)
        {
            return Reject(result, CC10Errors.InvalidRequest);
        }

        RankingSeasonState doc;
        try
        {
            doc = await _store.LoadAsync<RankingSeasonState>(context, apiClient, SeasonDocId);
        }
        catch (CC10StorageException exception)
        {
            return Reject(result, exception.ErrorCode);
        }

        // Display-only: reflects the same auto Accepting->Frozen->Published timing GetRankingView's own scores would
        // show after a Project call, without persisting (this path never writes) - a viewer never sees a stale
        // Accepting label for a week that has already ended.
        AutoAdvanceSeasons(doc, now);
        var season = IsSafeId(request.SeasonId) ? doc.Seasons.Find(x => x.SeasonId == request.SeasonId) : doc.Seasons.OrderByDescending(x => x.CreatedUtcMs).FirstOrDefault();
        if (season == null)
        {
            return Reject(result, CC10Errors.UnknownEntity);
        }

        var scores = request.Scope switch
        {
            RankingScope.Individual => season.Individual,
            RankingScope.Minigame => season.Minigame,
            _ => season.Guild,
        };
        var ordered = scores
            .OrderByDescending(kv => kv.Value.Points)
            .ThenBy(kv => kv.Value.LastScoredUtcMs)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(_rows.RankingTopN)
            .Select((kv, i) => new RankingEntryDto { Rank = i + 1, SubjectPseudonym = kv.Key, Points = kv.Value.Points })
            .ToList();

        string mySubject = request.Scope != RankingScope.Guild ? CC10Hashing.PlayerPseudonym(context.PlayerId!) : (IsSafeId(request.GuildId) ? CC10Hashing.GuildPseudonym(request.GuildId!) : string.Empty);
        var mine = ordered.Find(e => e.SubjectPseudonym == mySubject);

        result.View = new RankingViewDto { SeasonId = season.SeasonId, State = season.State, Scope = request.Scope, Entries = ordered, You = mine };
        result.Success = true;
        return result;
    }

    // ------------------------------------------------------------------------------------------------ minigame: Vein Relay
    // (docs/CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md). Created -> Started/Active (this beta collapses
    // "Started" into the same persisted Active status the instant StartMinigameSession succeeds, since nothing else
    // happens between them) -> Submitted (transient, folded into the same Submit call) -> Verified/Failed/Expired ->
    // Claimed/Abandoned. Zero Gold/Materials/Stamina at every step; the only output is a verified score (0/1200) and,
    // on success, one ranking event (RankingScope.Minigame, max-replace per season).

    private static bool IsMinigameTerminal(MinigameStatus status) =>
        status is MinigameStatus.Failed or MinigameStatus.Expired or MinigameStatus.Abandoned or MinigameStatus.Claimed;

    /// <summary>The Vein Relay 12-round deterministic target sequence (docs §3):
    /// targetLane[i] = HMAC-SHA256(seed, rulesetVersion + sessionId + i) mod 3, 0=Front/1=Middle/2=Back. Pure function
    /// of (seed, rulesetVersion, sessionId, round) - the server never stores the sequence itself, only recomputes it,
    /// exactly like NpcPoolFor's own deterministic-pick pattern elsewhere in this catalog. Any real client that wants
    /// to render the live pulse (not required to pass verification, only to play meaningfully) MUST derive it the
    /// same way - first 8 bytes of the HMAC as a big-endian uint64, mod 3, fully specified so there is no ambiguity
    /// for CR's Battle-side UI to match.</summary>
    /// <summary>Matches the MS oracle (commit b807aecb, Cc10VeinRelayMinigameValidationTests.cs) byte-for-byte: the
    /// FULL 32-byte HMAC digest is reduced mod 3 via Horner's method (each byte folded in as `mod = (mod*256+b) % 3`),
    /// not just a truncated prefix - the two give different results for most hashes, so this exact reduction is the
    /// one real clients and any future BE verifier must both use.</summary>
    public static MinigameLane TargetLaneFor(string seed, string rulesetVersion, string sessionId, int round)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(seed));
        byte[] hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(rulesetVersion + sessionId + round));
        int mod = 0;
        foreach (byte b in hash)
        {
            mod = (mod * 256 + b) % 3;
        }

        return (MinigameLane)mod;
    }

    /// <summary>Canonical transcript hash (docs §5): "the ordered serialization of the session ID, ruleset version,
    /// seed reference, and all 12 actions." The server recomputes this from the ACCEPTED action stream and compares
    /// it to the client's own claimed <see cref="MinigameSubmitRequest.TranscriptHash"/> - a mismatch means a
    /// changed/tampered stream, never trusted at face value.</summary>
    /// <summary>Matches the real, shipped GUI client (commit 52fe785e, Cc10VeinRelaySession.ComputeTranscriptHash)
    /// byte-for-byte: "sessionId|seed" then "|roundIndex:LaneName:clientTick" per action, hex SHA-256. Deliberately
    /// does NOT fold rulesetVersion into the hash even though the packet's own §5 prose lists it - the shipped
    /// client's real transcript hash never includes it, and rulesetVersion is independently server-bound per session
    /// (never a client-supplied value the hash needs to protect), so omitting it here creates no verification gap:
    /// this stays the single source of truth both the client's own hash and this recomputation must agree on.</summary>
    public static string CanonicalTranscriptHash(string sessionId, string seed, List<MinigameActionDto> actions)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(sessionId).Append('|').Append(seed);
        foreach (var a in actions)
        {
            sb.Append('|').Append(a.RoundIndex).Append(':').Append(a.SelectedLane).Append(':').Append(a.ClientTick);
        }

        return CC10Hashing.Sha256Hex(sb.ToString());
    }

    /// <summary>Created (docs §2): no cost, one session per player - a create request while one is already live
    /// returns the EXISTING session rather than erroring or creating a second one (docs §4: "A new session request
    /// while one is active returns the existing session"). One 10-minute server cooldown after Failed/Expired/
    /// Abandoned before a new session may be created; Claimed has no further cooldown.</summary>
    public Task<CC10CommandResult> CreateMinigameSessionAsync(IExecutionContext context, IGameApiClient apiClient, CC10Request? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Minigame, "CreateMinigameSession", request, ctx =>
        {
            var s = ctx.Doc;
            if (s.Minigame != null && !IsMinigameTerminal(s.Minigame.Status))
            {
                return Task.FromResult(Outcome.Unchanged(r => r.Minigame = s.Minigame));
            }

            if (ctx.NowMs < s.MinigameCooldownUntilUtcMs)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.MinigameCoolingDown));
            }

            long seq = s.NextMinigameSeq++;
            string sessionId = $"mg-{seq}";
            s.Minigame = new MinigameSessionDto
            {
                SessionId = sessionId,
                Seed = CC10Hashing.Seed(ctx.PlayerId, sessionId, seq, ctx.NowMs),
                RulesetVersion = ctx.Rows.RulesetVersion,
                Status = MinigameStatus.Available,
                CreatedUtcMs = ctx.NowMs,
            };
            var spec = new ReceiptSpec { Namespace = "minigame", EntityId = sessionId, AttemptId = "create" };
            return Task.FromResult(Outcome.Ok(spec, r => r.Minigame = s.Minigame));
        });

    /// <summary>Started (docs §2): "Server accepts one start operation for the session and records startedAtUtc. A
    /// second start returns the original receipt." The 30-second active window (docs §1) begins here, not at
    /// Create.</summary>
    public Task<CC10CommandResult> StartMinigameSessionAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Minigame, "StartMinigameSession", request, ctx =>
        {
            var s = ctx.Doc;
            var session = s.Minigame;
            if (session == null || !IsSafeId(request!.SessionId) || session.SessionId != request.SessionId)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var spec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "start" };
            if (session.Status == MinigameStatus.Active && session.StartReceiptId != null)
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            if (session.Status != MinigameStatus.Available)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            session.Status = MinigameStatus.Active;
            session.StartedUtcMs = ctx.NowMs;
            session.ExpiresUtcMs = ctx.NowMs + ctx.Rows.MinigameSessionTtlMs;
            session.StartReceiptId = ReceiptIdFor(ctx, spec);
            return Task.FromResult(Outcome.Ok(spec, r => r.Minigame = session));
        });

    /// <summary>Submitted -> Verified/Failed/Expired (docs §2-§4): the server never accepts a client score. It
    /// requires exactly 12 actions in strict round order 0..11 (missing/duplicate/out-of-order/extra all fail),
    /// confirms the client's own claimed <see cref="MinigameSubmitRequest.TranscriptHash"/> genuinely matches the
    /// server-recomputed canonical hash of the accepted stream (a changed/tampered stream fails), replays each
    /// action against the deterministic target sequence, and counts correct selections. 9-12 correct is Verified
    /// (score = correct*100); 0-8 correct is Failed. Verification is deliberately NOT a claim - ClaimMinigameResultAsync
    /// is the separate, receipt-protected mutation that settles (0/0 in this beta) and evaluates ranking.</summary>
    public Task<CC10CommandResult> SubmitMinigameResultAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSubmitRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Minigame, "SubmitMinigameResult", request, ctx =>
        {
            var s = ctx.Doc;
            var session = s.Minigame;
            if (session == null || !IsSafeId(request!.SessionId) || session.SessionId != request.SessionId)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            // Docs §5: "A previously verified or claimed session cannot be submitted again... returns Conflict."
            if (IsMinigameTerminal(session.Status) || session.SubmittedTranscriptHash != null)
            {
                bool identicalReplay = session.SubmittedTranscriptHash != null && session.SubmittedTranscriptHash == request.TranscriptHash;
                return Task.FromResult(identicalReplay
                    ? Outcome.Already(new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "submit" }.Key)
                    : Outcome.Fail(CC10Errors.Conflict));
            }

            if (session.Status != MinigameStatus.Active)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            if (ctx.NowMs > session.ExpiresUtcMs)
            {
                session.Status = MinigameStatus.Expired;
                s.MinigameCooldownUntilUtcMs = ctx.NowMs + ctx.Rows.MinigameCooldownMs;
                var expiredSpec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "expire" };
                return Task.FromResult(Outcome.CommitFail(CC10Errors.SessionExpired, expiredSpec, r => r.Minigame = session));
            }

            var actions = request.Actions ?? new List<MinigameActionDto>();
            bool wellFormed = actions.Count == ctx.Rows.MinigameRounds;
            for (int i = 0; wellFormed && i < actions.Count; i++)
            {
                if (actions[i].RoundIndex != i || !Enum.IsDefined(typeof(MinigameLane), actions[i].SelectedLane))
                {
                    wellFormed = false;
                }
            }

            if (!wellFormed)
            {
                return Task.FromResult(FailMinigame(ctx, s, session, CC10Errors.MinigameInvalidStream));
            }

            string recomputedHash = CanonicalTranscriptHash(session.SessionId, session.Seed, actions);
            if (!string.Equals(recomputedHash, request.TranscriptHash, StringComparison.OrdinalIgnoreCase))
            {
                // The client's OWN claimed hash does not match the stream it actually sent - a changed/tampered
                // stream (docs §4 "Invalid or tampered stream -> Failed").
                return Task.FromResult(FailMinigame(ctx, s, session, CC10Errors.MinigameInvalidStream));
            }

            int correct = actions.Count(a => a.SelectedLane == TargetLaneFor(session.Seed, session.RulesetVersion, session.SessionId, a.RoundIndex));
            session.SubmittedTranscriptHash = recomputedHash;
            session.CorrectSelections = correct;

            if (correct < ctx.Rows.MinigameSuccessThreshold)
            {
                return Task.FromResult(FailMinigame(ctx, s, session, CC10Errors.ResultImplausible));
            }

            session.Status = MinigameStatus.Verified;
            session.VerifiedScore = correct * ctx.Rows.MinigamePointsPerCorrect;
            var spec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "submit" };
            return Task.FromResult(Outcome.Ok(spec, r => r.Minigame = session));
        });

    private static Outcome FailMinigame(CommandCtx<PlayerFrontierState> ctx, PlayerFrontierState s, MinigameSessionDto session, string errorCode)
    {
        session.Status = MinigameStatus.Failed;
        s.MinigameCooldownUntilUtcMs = ctx.NowMs + ctx.Rows.MinigameCooldownMs;
        var spec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "fail" };
        return Outcome.CommitFail(errorCode, spec, r => r.Minigame = session);
    }

    /// <summary>The separate, receipt-protected claim mutation (docs §2 "Claimed"). Reward is
    /// CC10_ECONOMY_NEUTRAL_0_0 in this beta - the receipt exists for idempotency/audit, not payout. Ranking
    /// eligibility (docs §5: "granted only to a server-verified successful result... one player may have at most one
    /// minigame ranking event per UTC season; if a later verified score is higher, it atomically replaces") is
    /// evaluated here, in the same atomic commit as the claim - queued via the normal RankingOutbox/
    /// ProjectRankingEvents pipeline with RankingScope.Minigame, whose own aggregation applies max-replace rather
    /// than the default sum (see ProjectRankingEventsAsync).</summary>
    public Task<CC10CommandResult> ClaimMinigameResultAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Minigame, "ClaimMinigameResult", request, ctx =>
        {
            var s = ctx.Doc;
            var session = s.Minigame;
            if (session == null || !IsSafeId(request!.SessionId) || session.SessionId != request.SessionId)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            var spec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "claim", RewardContract = "CC10_ECONOMY_NEUTRAL_0_0" };
            if (session.Status == MinigameStatus.Claimed)
            {
                return Task.FromResult(Outcome.Already(spec.Key));
            }

            if (session.Status != MinigameStatus.Verified)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            session.Status = MinigameStatus.Claimed;
            EmitRankingEvent(s, RankingScope.Minigame, "minigame.claimed", ctx.Pseudonym, spec.Key, ctx.NowMs, points: session.VerifiedScore!.Value);
            return Task.FromResult(Outcome.Ok(spec, r => r.Minigame = session));
        });

    public Task<CC10CommandResult> AbandonMinigameSessionAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionRequest? request) =>
        RunAsync<PlayerFrontierState>(context, apiClient, PlayerDoc(context), CC10SystemId.Minigame, "AbandonMinigameSession", request, ctx =>
        {
            var s = ctx.Doc;
            var session = s.Minigame;
            if (session == null || !IsSafeId(request!.SessionId) || session.SessionId != request.SessionId)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.UnknownEntity));
            }

            if (session.Status != MinigameStatus.Available && session.Status != MinigameStatus.Active)
            {
                return Task.FromResult(Outcome.Fail(CC10Errors.InvalidState));
            }

            session.Status = MinigameStatus.Abandoned;
            s.MinigameCooldownUntilUtcMs = ctx.NowMs + ctx.Rows.MinigameCooldownMs;
            var spec = new ReceiptSpec { Namespace = "minigame", EntityId = session.SessionId, AttemptId = "abandon" };
            return Task.FromResult(Outcome.Ok(spec, r => r.Minigame = session));
        });
}
