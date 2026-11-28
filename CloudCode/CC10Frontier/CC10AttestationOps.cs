using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

// The testable operational layer for CC10 attestation (temporary Platform/SRE ownership pass, continuing BE
// a5e17638/6e93d10d): structured, player-data-free audit events; signing-key rotation with overlap and expiry
// (CC10Infrastructure.cs's CC10SigningKey.ExpiresAtUtcMs); endpoint configuration validation; timeout/retry
// telemetry; fail-closed behavior when any of the three attestation-infrastructure dependencies is unavailable; and
// a deployment-readiness check that fails fast (an exception, not a silent Unverified) when required secrets or
// endpoints are absent from a REAL (non-default) production wiring attempt. None of this fabricates a live endpoint
// or key - every check here operates on whatever config object is actually passed in, real or absent.

/// <summary>What kind of attestation-pipeline event this is. Deliberately narrow and structural - never a free-text
/// message that could accidentally carry player-identifying data.</summary>
public enum AttestationAuditEventKind
{
    TranscriptFetchRequested,
    TranscriptFetchResult,
    SignatureVerifyResult,
    ReplayRequested,
    ReplayResult,
    ReplayTimeout,
    ReplayRetry,
    Verdict,
    ConfigValidationFailed,
}

/// <summary>One structured, player-data-free audit record. Every field is a technical identifier (a hash reference,
/// a synthetic mission/battle-attempt id already used as a non-secret key elsewhere in this module, a verdict
/// string, a duration) - NEVER a player id, pseudonym, deck contents, transcript contents, or a signing key. Reviewed
/// field-by-field in AttestationAuditTests.cs's own "no player data" assertions, not just documented here.</summary>
public sealed class AttestationAuditEvent
{
    public AttestationAuditEventKind Kind { get; set; }
    public long ServerUtcMs { get; set; }

    /// <summary>The transcript's own content-hash reference (never the blob itself).</summary>
    public string? TranscriptHash { get; set; }

    /// <summary>A synthetic, non-secret identifier already used as a receipt/journal key elsewhere (e.g.
    /// BattleAttemptId) - never a player id or pseudonym.</summary>
    public string? CorrelationId { get; set; }

    public string? Verdict { get; set; }

    /// <summary>A short, structured reason CODE (e.g. "NOT_FOUND", "SIGNATURE_INVALID", "TIMEOUT") - never a free-text
    /// message that could be built from player-controlled or player-identifying content.</summary>
    public string? ReasonCode { get; set; }

    public int AttemptNumber { get; set; }
    public long? DurationMs { get; set; }
}

/// <summary>THE BE seam for operational logging. The shipped default (<see cref="NoOpAttestationAuditLog"/>) records
/// nothing - a real deployment plugs in whatever the real Cloud Code / observability pipeline is (this module does
/// not fabricate one). <see cref="RecordingAttestationAuditLog"/> is the in-memory test double used to prove the
/// exact events and their player-data-free shape.</summary>
public interface IAttestationAuditLog
{
    void Record(AttestationAuditEvent evt);
}

public sealed class NoOpAttestationAuditLog : IAttestationAuditLog
{
    public void Record(AttestationAuditEvent evt)
    {
    }
}

/// <summary>In-memory recording audit log - the real production seam a deployment forwards into its own
/// observability pipeline is Platform/SRE's own implementation of <see cref="IAttestationAuditLog"/>; this class
/// itself is a straightforward capture buffer suitable for both tests and a minimal real deployment that just wants
/// an in-process ring buffer.</summary>
public sealed class RecordingAttestationAuditLog : IAttestationAuditLog
{
    private readonly List<AttestationAuditEvent> _events = new();
    public IReadOnlyList<AttestationAuditEvent> Events => _events;

    public void Record(AttestationAuditEvent evt) => _events.Add(evt);
}

/// <summary>Endpoint configuration validation, shared by the transcript store and the headless replay client (both
/// use the same <see cref="HeadlessReplayEndpoint"/> shape). A non-null endpoint object with a missing/malformed URL
/// or a non-positive timeout is a Platform/SRE configuration MISTAKE, not merely "not configured yet" - both are
/// still treated as Unavailable at the call site (never a guessed verdict), but this distinguishes "nobody has
/// wired anything" (null) from "someone wired it wrong" (non-null but invalid) for audit purposes.</summary>
public static class HeadlessReplayEndpointValidation
{
    public static string? Validate(HeadlessReplayEndpoint? endpoint)
    {
        if (endpoint == null)
        {
            return "NOT_CONFIGURED";
        }

        if (string.IsNullOrWhiteSpace(endpoint.EndpointUrl))
        {
            return "MISSING_ENDPOINT_URL";
        }

        if (!Uri.TryCreate(endpoint.EndpointUrl, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
        {
            return "INVALID_ENDPOINT_URL";
        }

        if (endpoint.TimeoutMs <= 0)
        {
            return "INVALID_TIMEOUT";
        }

        return null;
    }
}

/// <summary>Deployment-readiness check for a REAL (non-default) production wiring attempt - fails FAST with a
/// thrown exception (never a silently-Unverified runtime path) when a caller is clearly trying to stand up real
/// attestation infrastructure but has left a required piece out. This is deliberately NOT called by
/// CC10FrontierModule's own constructors (which must keep working with partial/absent config and simply route to
/// Unverified at runtime, per every other fail-closed BE seam) - it is an explicit opt-in a deployment's own startup
/// script calls once, on purpose, to catch a misconfigured release before it ships.</summary>
public static class CC10AttestationDeploymentReadiness
{
    /// <summary>Returns every missing/invalid piece found (empty = fully ready). Never throws itself - see
    /// <see cref="ValidateOrThrow"/> for the fail-fast wrapper a real startup script should call.</summary>
    public static List<string> Check(HeadlessReplayEndpoint? transcriptStoreEndpoint, HeadlessReplayEndpoint? replayEndpoint, CC10SigningKeyRing? signingKeyRing)
    {
        var problems = new List<string>();

        string? transcriptProblem = HeadlessReplayEndpointValidation.Validate(transcriptStoreEndpoint);
        if (transcriptProblem != null)
        {
            problems.Add("transcriptStore:" + transcriptProblem);
        }

        string? replayProblem = HeadlessReplayEndpointValidation.Validate(replayEndpoint);
        if (replayProblem != null)
        {
            problems.Add("headlessReplay:" + replayProblem);
        }

        if (signingKeyRing == null)
        {
            problems.Add("signingKey:NOT_CONFIGURED");
        }
        else if (signingKeyRing.Current == null)
        {
            problems.Add("signingKey:CURRENT_KEY_MISSING_FROM_RING");
        }

        return problems;
    }

    /// <summary>Throws <see cref="InvalidOperationException"/> listing every missing/invalid piece if the deployment
    /// is not fully ready. A real deployment's own startup/CI step calls this once against its actual resolved
    /// config before accepting traffic - this is what makes a missing secret or endpoint a build/startup failure
    /// instead of a silent runtime Unverified.</summary>
    public static void ValidateOrThrow(HeadlessReplayEndpoint? transcriptStoreEndpoint, HeadlessReplayEndpoint? replayEndpoint, CC10SigningKeyRing? signingKeyRing)
    {
        var problems = Check(transcriptStoreEndpoint, replayEndpoint, signingKeyRing);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("CC10 attestation deployment is not ready: " + string.Join(", ", problems));
        }
    }
}
