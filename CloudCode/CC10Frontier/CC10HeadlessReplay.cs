using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using MyriadOfDragons.Battle.AttestationCore;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

// The production replay boundary for IBattleAttestationVerifier (temporary Platform/SRE ownership pass,
// 2026-09-27 - no separate platform room exists yet - continuing CR's pure verification core at a23c8bce,
// ported verbatim into AttestationCore/*.cs in this project).
//
// CHOSEN ARCHITECTURE: a trusted headless Unity replay service, not an engine-independent reimplementation of
// combat math. This project's own standing rule (docs/AI_CONTRIBUTING.md, restated in CLAUDE.md non-negotiable #4)
// is "simulate in-engine, never in an external model" - an earlier external Python replica of this combat math
// predicted ~89% knockouts where the real game produced ~50% because it silently ignored a Resource constraint. A
// from-scratch reimplementation of BattleController's real rules inside Cloud Code would be exactly that mistake at
// far higher stakes (it would gate real Gold/Materials settlement, not just a balance report), and Cloud Code (BE)
// is explicitly forbidden from touching Battle/Unity code that could instead keep it in sync. A trusted headless
// service - a real Unity process (or a build of the real Battle assemblies) that Platform/SRE runs, which loads the
// submitted transcript and drives the ACTUAL BattleController deterministically - is the only production boundary
// that can never silently diverge from the shipping combat rules, because it IS those rules, not a copy of them.
//
// PRODUCTION BOUNDARY (executable, server-side, no UnityEngine/BattleController reference anywhere in this file or
// AttestationCore/*.cs - verified by this project's own netstandard2.1 build having zero such reference available):
//   1. AUTHENTICATED TRANSCRIPT REFERENCE FETCH: fetches the transcript BY ITS OWN CONTENT-HASH REFERENCE from the
//      trusted transcript store (ITranscriptBlobStore) - never trusts a client-resubmitted blob (see
//      BattleAttestation.ReplayTranscriptBlob's own doc comment for why that is weaker evidence).
//   2. SIGNING/VERIFICATION BOUNDARY: verifies the fetched record's signature via the EXISTING ICC10Signer ("transcript"
//      domain) - no new key material, no new signing scheme. A signature failure is treated as an infrastructure
//      problem (misconfigured/rotated key), never player tamper.
//   3. EXECUTABLE SERVER-SIDE VERIFICATION: runs CR's own ported PureBattleAttestationVerifier.VerifyByReference
//      in-process - real, executable code, not a stub - to check transcript self-consistency, deck-hash agreement,
//      claimed-result-hash agreement, outcome agreement, and structural plausibility (ValidateResult).
//   4. The ONE check that boundary explicitly cannot perform without an engine (does the transcript actually PLAY OUT
//      to the claimed result) is supplied by calling IHeadlessReplayClient.ReplayAsync against a Platform/SRE-owned
//      HTTPS endpoint (URL + bearer token + timeout from Remote Config via IHeadlessReplayConfig - reference-only,
//      no secret invented) with a bounded timeout, and feeding its own independently-computed result breakdown back
//      into the SAME ported AttestationHashing.MatchResultHash function BE/CR both use - a single source of hash
//      truth, never a hash the external service invents on its own.
//   5. SERVER UTC AUTHORITY / AUTHORITY-GENERATION / EMERGENCY-DISABLE: this verifier is only ever invoked from
//      inside RunAsync's own server-clock-stamped, authority-generation-checked, per-system-disable-checked pipeline
//      (CC10FrontierService.Missions.cs's CheckAttestationAsync, called from SubmitMissionResultAsync/
//      DeliverCargoAsync) - it never reads a client-supplied time field itself and has no separate clock/authority
//      surface to bypass. See HeadlessReplayIntegrationTests.cs's EmergencyDisable/AuthorityGeneration cases, which
//      exercise this exact inherited guarantee end to end through a real attestation.
//   6. FAIL-CLOSED Valid/Invalid/Unverified: Valid only when every structural check AND the independently-replayed
//      result agree with the claim; Invalid (a real strike, via CheckAttestationAsync's existing Strike() caller)
//      only on a genuine, attributable disagreement/tamper; Unverified (no strike, retryable) whenever the
//      transcript store, signer, or replay service could not produce a trustworthy answer.
//
// CROSS-BOUNDARY CONVENTIONS THIS PASS INTRODUCES (documented, not silently assumed):
//   - EncounterSeed -> RngSeed: BE's EncounterSeed is a server-issued hex-64 hash (CC10Hashing.Seed), never a bare
//     int, but CR's ported PureReplayTranscript.RngSeed is a plain int (it seeds Unity's real RNG). CC10Hashing.
//     DeriveRngSeed(encounterSeedHash) is the documented deterministic transform (same "first 8 hex chars as a
//     number" convention CC10RowSet.NpcPoolFor already uses) - the real Battle client/headless replay service MUST
//     derive its actual RNG seed the same way, or every attestation will show a genuine (and correct) seed mismatch.
//   - DeckSnapshotHash canonicalization: BE currently stores whatever opaque hash the client submits at mission
//     assignment (AssignMission's DeckSnapshotHash is accepted as-is, never computed by BE); CR's ported
//     AttestationHashing.DeckSnapshotHash expects a specific canonical form ("deck\n" + comma-joined ordered card
//     ids). THIS PASS DOES NOT CLAIM these are reconciled - it is a genuine open cross-team question (does the real
//     Battle client already compute DeckSnapshotHash this exact way? BE cannot answer that without touching
//     Battle/Save code it must not own) and is called out explicitly in this module's own report rather than
//     silently assumed to already agree.
//
// INFRASTRUCTURE DEPENDENCIES: (1) Platform/SRE must stand up and secure the trusted transcript store (an
// authenticated, content-addressed record store the real Battle client pushes signed transcripts to at play time)
// and configure its endpoint/token in Remote Config (ITranscriptStoreConfig); (2) Platform/SRE must stand up and
// secure the headless replay service itself and configure ITS endpoint/token (IHeadlessReplayConfig); (3) Platform/
// SRE must wire a real ICC10Signer with a real key so "transcript" domain signatures can actually verify (today's
// shipped NotConfiguredCC10Signer fails every VerifyAsync call, which routes to Unverified here exactly like every
// other not-yet-signed BE surface). Until all three exist, every attestation stays Unverified - the same fail-closed
// shape as every other not-yet-wired BE seam. This is not a placeholder verifier removed later: it IS the production
// verifier (CC10FrontierModule's own parameterless constructor default), simply unable to reach a verdict until its
// real dependencies are configured.

/// <summary>Outcome of a call to the trusted headless replay service.</summary>
public enum HeadlessReplayStatus
{
    /// <summary>The service genuinely replayed the transcript and reported a full result breakdown.</summary>
    Replayed,

    /// <summary>Not configured, unreachable, or returned a malformed/failed response - never evidence of tampering.</summary>
    Unavailable,

    /// <summary>The service did not respond within the bounded timeout - never evidence of tampering.</summary>
    Timeout,
}

/// <summary>The headless replay service's own independently-computed result BREAKDOWN (not a pre-hashed string) -
/// BE hashes it itself via CR's ported AttestationHashing.MatchResultHash, a single source of hash truth shared with
/// the claimed-result check, rather than trusting a hash the external service invents on its own.</summary>
public sealed class HeadlessReplayResult
{
    public HeadlessReplayStatus Status { get; set; }
    public bool IsVictory { get; set; }
    public int TicksTaken { get; set; }
    public int PlayerHealthRemaining { get; set; }
    public int PlayerMaxHealth { get; set; }
    public int EnemyHealthRemaining { get; set; }
    public int EnemyMaxHealth { get; set; }
    public string OutcomeReason { get; set; } = string.Empty;

    public static HeadlessReplayResult Unavailable { get; } = new() { Status = HeadlessReplayStatus.Unavailable };
    public static HeadlessReplayResult TimedOut { get; } = new() { Status = HeadlessReplayStatus.Timeout };
}

/// <summary>THE BE seam for a trusted headless Unity replay service. BE calls out to this boundary and compares its
/// independently-computed result to the client's claim; BE itself never re-derives combat outcomes. The shipped
/// default (<see cref="NotConfiguredHeadlessReplayClient"/>) always reports <see cref="HeadlessReplayStatus.Unavailable"/>,
/// so a missing/misconfigured service can only ever leave an attestation Unverified/retryable - it can never falsely
/// convict a real player.</summary>
public interface IHeadlessReplayClient
{
    Task<HeadlessReplayResult> ReplayAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptBlob, string rulesetVersion);
}

public sealed class NotConfiguredHeadlessReplayClient : IHeadlessReplayClient
{
    public Task<HeadlessReplayResult> ReplayAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptBlob, string rulesetVersion) =>
        Task.FromResult(HeadlessReplayResult.Unavailable);
}

/// <summary>Reference-only configuration for the trusted headless replay service: an endpoint URL, a bearer token,
/// and a timeout, all READ from Remote Config - never generated, defaulted, or invented here. Same shape as
/// RemoteConfigCC10SigningKeyProvider/RemoteConfigCC10OperatorAuthority. Platform/SRE owns the real service and its
/// real secret; the shipped default resolves to no endpoint, which routes to Unavailable, never a guessed verdict.</summary>
public interface IHeadlessReplayConfig
{
    Task<HeadlessReplayEndpoint?> GetAsync(IExecutionContext context, IGameApiClient apiClient);
}

public sealed class HeadlessReplayEndpoint
{
    public string EndpointUrl { get; set; } = string.Empty;
    public string? BearerToken { get; set; }
    public int TimeoutMs { get; set; } = 5_000;
}

public sealed class RemoteConfigHeadlessReplayConfig : IHeadlessReplayConfig
{
    public Task<HeadlessReplayEndpoint?> GetAsync(IExecutionContext context, IGameApiClient apiClient) =>
        // Reference-only: Platform/SRE wires the real Remote Config read (cc10.headlessReplay.endpointUrl /
        // .bearerToken / .timeoutMs) here. Deliberately returns null so the shipped default stays fail-closed
        // (Unavailable) until a real endpoint is configured - no URL or token is ever invented in this repository.
        Task.FromResult<HeadlessReplayEndpoint?>(null);
}

/// <summary>Real production implementation: POSTs the transcript to the configured trusted headless replay service
/// and expects its own independently-computed result BREAKDOWN back (never a pre-hashed string - BE hashes it via
/// CR's ported AttestationHashing itself). Bounded by a real timeout (default 5s, from config) - a slow or hung
/// service must never block a mission/cargo settlement indefinitely; timing out reports
/// <see cref="HeadlessReplayStatus.Timeout"/> (retryable), never a tamper verdict. Any transport failure, non-success
/// status, or malformed response reports <see cref="HeadlessReplayStatus.Unavailable"/> for the same reason.</summary>
public sealed class HttpHeadlessReplayClient : IHeadlessReplayClient
{
    private readonly IHeadlessReplayConfig _config;
    private readonly HttpClient _http;
    private readonly IAttestationAuditLog _audit;

    public HttpHeadlessReplayClient(IHeadlessReplayConfig config, HttpClient? httpClient = null, IAttestationAuditLog? audit = null)
    {
        _config = config;
        _http = httpClient ?? new HttpClient();
        _audit = audit ?? new NoOpAttestationAuditLog();
    }

    public async Task<HeadlessReplayResult> ReplayAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptBlob, string rulesetVersion)
    {
        HeadlessReplayEndpoint? endpoint;
        try
        {
            endpoint = await _config.GetAsync(context, apiClient);
        }
        catch (Exception)
        {
            return HeadlessReplayResult.Unavailable;
        }

        string? configProblem = HeadlessReplayEndpointValidation.Validate(endpoint);
        if (configProblem != null)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.ConfigValidationFailed, ReasonCode = "headlessReplay:" + configProblem });
            return HeadlessReplayResult.Unavailable;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(endpoint.TimeoutMs > 0 ? endpoint.TimeoutMs : 5_000));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.EndpointUrl);
            if (!string.IsNullOrEmpty(endpoint.BearerToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", endpoint.BearerToken);
            }

            string payload = JsonConvert.SerializeObject(new HeadlessReplayWireRequest { TranscriptBlob = transcriptBlob, RulesetVersion = rulesetVersion });
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using HttpResponseMessage response = await _http.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return HeadlessReplayResult.Unavailable;
            }

            string body = await response.Content.ReadAsStringAsync();
            var parsed = JsonConvert.DeserializeObject<HeadlessReplayWireResponse>(body);
            if (parsed == null)
            {
                return HeadlessReplayResult.Unavailable;
            }

            return new HeadlessReplayResult
            {
                Status = HeadlessReplayStatus.Replayed,
                IsVictory = parsed.IsVictory,
                TicksTaken = parsed.TicksTaken,
                PlayerHealthRemaining = parsed.PlayerHealthRemaining,
                PlayerMaxHealth = parsed.PlayerMaxHealth,
                EnemyHealthRemaining = parsed.EnemyHealthRemaining,
                EnemyMaxHealth = parsed.EnemyMaxHealth,
                OutcomeReason = parsed.OutcomeReason ?? string.Empty,
            };
        }
        catch (OperationCanceledException)
        {
            return HeadlessReplayResult.TimedOut;
        }
        catch (Exception)
        {
            return HeadlessReplayResult.Unavailable;
        }
    }

    private sealed class HeadlessReplayWireRequest
    {
        [JsonProperty("transcriptBlob")] public string TranscriptBlob { get; set; } = string.Empty;
        [JsonProperty("rulesetVersion")] public string RulesetVersion { get; set; } = string.Empty;
    }

    private sealed class HeadlessReplayWireResponse
    {
        [JsonProperty("isVictory")] public bool IsVictory { get; set; }
        [JsonProperty("ticksTaken")] public int TicksTaken { get; set; }
        [JsonProperty("playerHealthRemaining")] public int PlayerHealthRemaining { get; set; }
        [JsonProperty("playerMaxHealth")] public int PlayerMaxHealth { get; set; }
        [JsonProperty("enemyHealthRemaining")] public int EnemyHealthRemaining { get; set; }
        [JsonProperty("enemyMaxHealth")] public int EnemyMaxHealth { get; set; }
        [JsonProperty("outcomeReason")] public string? OutcomeReason { get; set; }
    }
}

/// <summary>THE production <see cref="IBattleAttestationVerifier"/>. Never trusts the client's claimed result:
/// fetches the transcript by authenticated reference, verifies its signature, runs CR's ported verification core
/// in-process, and compares the trusted headless replay service's own computed result to the claim. See this file's
/// header comment for the full production boundary and the cross-boundary conventions this pass introduces.</summary>
public sealed class HeadlessReplayBattleAttestationVerifier : IBattleAttestationVerifier
{
    private const string TranscriptSignatureDomain = "transcript";

    private readonly ITranscriptBlobStore _transcripts;
    private readonly ICC10Signer _signer;
    private readonly IHeadlessReplayClient _replay;
    private readonly IAttestationAuditLog _audit;
    private readonly ICC10Clock? _clock;

    public HeadlessReplayBattleAttestationVerifier(ITranscriptBlobStore transcripts, ICC10Signer signer, IHeadlessReplayClient replay, IAttestationAuditLog? audit = null, ICC10Clock? clock = null)
    {
        _transcripts = transcripts;
        _signer = signer;
        _replay = replay;
        _audit = audit ?? new NoOpAttestationAuditLog();
        _clock = clock;
    }

    private long Now => _clock?.UtcNowMs ?? 0;

    public async Task<AttestationVerdict> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, BattleAttestation attestation, string expectedRulesetVersion)
    {
        // CheckAttestationAsync (CC10FrontierService.Missions.cs) already confirmed structural binding
        // (mission/encounter/seed/deck/ruleset), attempt-id reuse, and that MatchResultHash/ReplayTranscriptHash are
        // well-formed hex-64 before this is ever called. This verifier never reads a client-supplied time field and
        // is only ever invoked from inside RunAsync's own server-clock/authority-generation/disable-checked
        // pipeline, so server UTC authority, authority-generation handling, and emergency-disable are all inherited,
        // not re-implemented here.
        string? transcriptHash = attestation.ReplayTranscriptHash;
        string? correlationId = attestation.BattleAttemptId;
        if (string.IsNullOrEmpty(transcriptHash))
        {
            return Conclude(AttestationVerdict.Unverified, transcriptHash, correlationId, "MISSING_TRANSCRIPT_HASH");
        }

        _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.TranscriptFetchRequested, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId });
        SignedTranscriptRecord? record;
        try
        {
            record = await _transcripts.FetchAsync(context, apiClient, transcriptHash!);
        }
        catch (Exception)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.TranscriptFetchResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = "FETCH_THREW" });
            return Conclude(AttestationVerdict.Unverified, transcriptHash, correlationId, "FETCH_THREW");
        }

        if (record == null)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.TranscriptFetchResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = "NOT_FOUND" });
            return Conclude(AttestationVerdict.Unverified, transcriptHash, correlationId, "NOT_FOUND"); // not found / store unavailable - never tamper evidence
        }

        _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.TranscriptFetchResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = "FOUND" });

        bool signatureValid;
        try
        {
            signatureValid = await _signer.VerifyAsync(context, apiClient, TranscriptSignatureDomain, record.Blob, record.Signature);
        }
        catch (Exception)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.SignatureVerifyResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = "VERIFY_THREW" });
            return Conclude(AttestationVerdict.Unverified, transcriptHash, correlationId, "VERIFY_THREW");
        }

        _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.SignatureVerifyResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = signatureValid ? "VALID" : "INVALID" });
        if (!signatureValid)
        {
            // Either the signing key is misconfigured/rotated, or the record was corrupted at rest - BE cannot
            // attribute either to the player from here, so this fails closed as Unverified, never a strike.
            return Conclude(AttestationVerdict.Unverified, transcriptHash, correlationId, "SIGNATURE_INVALID");
        }

        var dto = new PureBattleAttestationDto
        {
            MissionId = attestation.MissionId ?? string.Empty,
            EncounterId = attestation.EncounterId ?? string.Empty,
            BattleAttemptId = attestation.BattleAttemptId ?? string.Empty,
            // See this file's header comment: EncounterSeed -> RngSeed uses CC10Hashing.DeriveRngSeed's documented
            // transform, since BE's EncounterSeed is a hex-64 hash, never a bare int.
            EncounterSeed = CC10Hashing.DeriveRngSeed(attestation.EncounterSeed ?? string.Empty).ToString(System.Globalization.CultureInfo.InvariantCulture),
            DeckSnapshotHash = attestation.DeckSnapshotHash ?? string.Empty,
            RulesetVersion = expectedRulesetVersion,
            MatchResultHash = attestation.MatchResultHash ?? string.Empty,
            ReplayTranscriptHash = attestation.ReplayTranscriptHash ?? string.Empty,
            Outcome = attestation.Outcome == BattleOutcome.Victory ? PureBattleOutcome.Victory : PureBattleOutcome.Loss,
        };
        var expected = new AttestationExpectedBinding(dto.MissionId, dto.EncounterId, dto.EncounterSeed, dto.DeckSnapshotHash, expectedRulesetVersion);
        var claimedResult = new PureMatchResult(
            attestation.Outcome == BattleOutcome.Victory,
            attestation.ClaimedTicksTaken,
            attestation.ClaimedPlayerHealthRemaining,
            attestation.ClaimedPlayerMaxHealth,
            attestation.ClaimedEnemyHealthRemaining,
            attestation.ClaimedEnemyMaxHealth,
            attestation.ClaimedOutcomeReason ?? string.Empty);

        _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.ReplayRequested, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId });
        long replayStartedAt = Now;
        HeadlessReplayResult replay;
        try
        {
            replay = await _replay.ReplayAsync(context, apiClient, record.Blob, expectedRulesetVersion);
        }
        catch (Exception)
        {
            replay = HeadlessReplayResult.Unavailable;
        }

        long? durationMs = _clock != null ? Now - replayStartedAt : (long?)null;
        if (replay.Status == HeadlessReplayStatus.Timeout)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.ReplayTimeout, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, DurationMs = durationMs });
        }
        else
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.ReplayResult, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, ReasonCode = replay.Status.ToString(), DurationMs = durationMs });
        }

        PureMatchResult? actualReplayed = replay.Status == HeadlessReplayStatus.Replayed
            ? new PureMatchResult(replay.IsVictory, replay.TicksTaken, replay.PlayerHealthRemaining, replay.PlayerMaxHealth, replay.EnemyHealthRemaining, replay.EnemyMaxHealth, replay.OutcomeReason)
            : (PureMatchResult?)null;

        string fetchedHash = attestation.ReplayTranscriptHash!;
        AttestationVerification verification = PureBattleAttestationVerifier.VerifyByReference(
            dto,
            expected,
            hash => string.Equals(hash, fetchedHash, StringComparison.Ordinal) ? record.Blob : null!,
            claimedResult,
            actualReplayed);

        AttestationVerdict verdict = verification.Verdict switch
        {
            PureAttestationVerdict.Valid => AttestationVerdict.Valid,
            PureAttestationVerdict.Invalid => AttestationVerdict.Invalid,
            _ => AttestationVerdict.Unverified,
        };
        return Conclude(verdict, transcriptHash, correlationId, verdict == AttestationVerdict.Unverified ? "REPLAY_" + replay.Status : null);
    }

    private AttestationVerdict Conclude(AttestationVerdict verdict, string? transcriptHash, string? correlationId, string? reasonCode)
    {
        _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.Verdict, ServerUtcMs = Now, TranscriptHash = transcriptHash, CorrelationId = correlationId, Verdict = verdict.ToString(), ReasonCode = reasonCode });
        return verdict;
    }
}
