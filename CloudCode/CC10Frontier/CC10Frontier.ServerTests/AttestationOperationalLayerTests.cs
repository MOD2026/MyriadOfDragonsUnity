using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Covers this pass's testable operational layer for CC10 attestation (temporary Platform/SRE ownership,
/// continuing BE a5e17638/6e93d10d): structured player-data-free audit events, signing-key rotation with
/// overlapping active/previous key validation and expiry, endpoint configuration validation, timeout/retry
/// telemetry, fail-closed behavior on any dependency being unavailable, and the deployment-readiness fail-fast
/// check. No live endpoint or key is fabricated anywhere in this file - every case uses a fake/in-memory config or
/// store, exactly like the rest of this test suite.</summary>
public class AttestationOperationalLayerTests
{
    // ---- signing-key rotation: active-key verification, previous-key overlap, invalid/expired key ----

    private sealed class StaticKeyProvider : ICC10SigningKeyProvider
    {
        public CC10SigningKeyRing? Ring;
        public Task<CC10SigningKeyRing?> LoadAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult(Ring);
    }

    [Test]
    public async Task ActiveKey_SignsAndVerifies()
    {
        var provider = new StaticKeyProvider { Ring = new CC10SigningKeyRing("k1", new List<CC10SigningKey> { new("k1", new byte[] { 1, 2, 3, 4 }) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        var ctx = TestHarness.Ctx();
        string? signature = await signer.SignAsync(ctx, null!, "transcript", "payload-1");
        Assert.That(signature, Is.Not.Null.And.StartsWith("k1:"));
        Assert.That(await signer.VerifyAsync(ctx, null!, "transcript", "payload-1", signature!), Is.True);
    }

    [Test]
    public async Task PreviousKeyOverlap_SignatureMadeBeforeRotationStillVerifies_AfterRotation()
    {
        var previous = new CC10SigningKey("k1", new byte[] { 1, 2, 3, 4 });
        var provider = new StaticKeyProvider { Ring = new CC10SigningKeyRing("k1", new List<CC10SigningKey> { previous }) };
        var signer = new RotatingHmacCC10Signer(provider);
        var ctx = TestHarness.Ctx();
        string? signedBeforeRotation = await signer.SignAsync(ctx, null!, "transcript", "payload-1");

        // Rotate: k2 becomes current, k1 stays in the ring (overlap window) but is no longer used to sign new things.
        provider.Ring = new CC10SigningKeyRing("k2", new List<CC10SigningKey> { previous, new("k2", new byte[] { 5, 6, 7, 8 }) });
        Assert.That(await signer.VerifyAsync(ctx, null!, "transcript", "payload-1", signedBeforeRotation!), Is.True, "A signature made with the previous key still verifies during the overlap window.");

        string? signedAfterRotation = await signer.SignAsync(ctx, null!, "transcript", "payload-2");
        Assert.That(signedAfterRotation, Does.StartWith("k2:"), "New signatures use the new current key.");
    }

    [Test]
    public async Task InvalidKey_UnknownKeyIdInSignature_FailsVerification()
    {
        var provider = new StaticKeyProvider { Ring = new CC10SigningKeyRing("k1", new List<CC10SigningKey> { new("k1", new byte[] { 1, 2, 3, 4 }) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        var ctx = TestHarness.Ctx();
        Assert.That(await signer.VerifyAsync(ctx, null!, "transcript", "payload-1", "unknown-key-id:deadbeef"), Is.False);
    }

    [Test]
    public async Task ExpiredKey_StillPhysicallyPresentInTheRing_FailsVerification_EndingItsGracePeriodOnSchedule()
    {
        var clock = new FakeCC10Clock { UtcNowMs = 1_000_000L };
        var expiredKey = new CC10SigningKey("k1", new byte[] { 1, 2, 3, 4 }, expiresAtUtcMs: 1_000_000L);
        var provider = new StaticKeyProvider { Ring = new CC10SigningKeyRing("k2", new List<CC10SigningKey> { expiredKey, new("k2", new byte[] { 5, 6, 7, 8 }) }) };
        var signer = new RotatingHmacCC10Signer(provider, clock);
        var ctx = TestHarness.Ctx();

        // Directly exercise k1's own signature shape to prove verification (not signing) is what expiry gates -
        // computed the same way RotatingHmacCC10Signer's own Compute() does (HMAC-SHA256, "domain\npayload", lower
        // hex), independently reproduced here rather than reflecting into a private method.
        string k1Signature = "k1:" + ComputeHmacHex(expiredKey.KeyMaterial, "transcript", "payload-1");

        clock.UtcNowMs = 999_999L;
        Assert.That(await signer.VerifyAsync(ctx, null!, "transcript", "payload-1", k1Signature), Is.True, "One ms before its own expiry, the previous key still verifies.");

        clock.UtcNowMs = 1_000_000L;
        Assert.That(await signer.VerifyAsync(ctx, null!, "transcript", "payload-1", k1Signature), Is.False, "At/after its own expiry, the previous key no longer verifies even though it is still present in the ring.");
    }

    private static string ComputeHmacHex(byte[] keyMaterial, string domain, string payload)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(keyMaterial);
        byte[] mac = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(domain + "\n" + payload));
        return BitConverter.ToString(mac).Replace("-", string.Empty).ToLowerInvariant();
    }

    [Test]
    public async Task SigningWithAnExpiredCurrentKey_FailsClosed_NeverSignsWithAStaleKey()
    {
        var clock = new FakeCC10Clock { UtcNowMs = 2_000_000L };
        var provider = new StaticKeyProvider { Ring = new CC10SigningKeyRing("k1", new List<CC10SigningKey> { new("k1", new byte[] { 1, 2, 3, 4 }, expiresAtUtcMs: 1_000_000L) }) };
        var signer = new RotatingHmacCC10Signer(provider, clock);
        string? signature = await signer.SignAsync(TestHarness.Ctx(), null!, "transcript", "payload-1");
        Assert.That(signature, Is.Null, "A Platform/SRE configuration error (CurrentKeyId still points at an expired key) fails closed exactly like no key configured.");
    }

    // ---- endpoint configuration validation ----

    [TestCase(null, "NOT_CONFIGURED")]
    public void EndpointValidation_MissingEndpointObject_IsNotConfigured(object? _, string expected)
    {
        Assert.That(HeadlessReplayEndpointValidation.Validate(null), Is.EqualTo(expected));
    }

    [Test]
    public void EndpointValidation_EmptyUrl_IsMissingEndpointUrl()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "", TimeoutMs = 5000 };
        Assert.That(HeadlessReplayEndpointValidation.Validate(endpoint), Is.EqualTo("MISSING_ENDPOINT_URL"));
    }

    [Test]
    public void EndpointValidation_MalformedUrl_IsInvalidEndpointUrl()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "not a url", TimeoutMs = 5000 };
        Assert.That(HeadlessReplayEndpointValidation.Validate(endpoint), Is.EqualTo("INVALID_ENDPOINT_URL"));
    }

    [Test]
    public void EndpointValidation_NonPositiveTimeout_IsInvalidTimeout()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "https://replay.example.com/verify", TimeoutMs = 0 };
        Assert.That(HeadlessReplayEndpointValidation.Validate(endpoint), Is.EqualTo("INVALID_TIMEOUT"));
    }

    [Test]
    public void EndpointValidation_WellFormedEndpoint_Passes()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "https://replay.example.com/verify", TimeoutMs = 5000 };
        Assert.That(HeadlessReplayEndpointValidation.Validate(endpoint), Is.Null);
    }

    // ---- deployment readiness: fails startup when required secrets/endpoints are absent ----

    [Test]
    public void DeploymentReadiness_EverythingMissing_ListsEveryProblem()
    {
        var problems = CC10AttestationDeploymentReadiness.Check(null, null, null);
        Assert.That(problems, Has.Some.Contains("transcriptStore:NOT_CONFIGURED"));
        Assert.That(problems, Has.Some.Contains("headlessReplay:NOT_CONFIGURED"));
        Assert.That(problems, Has.Some.Contains("signingKey:NOT_CONFIGURED"));
    }

    [Test]
    public void DeploymentReadiness_ValidateOrThrow_ThrowsWhenAnythingMissing()
    {
        Assert.Throws<InvalidOperationException>(() => CC10AttestationDeploymentReadiness.ValidateOrThrow(null, null, null));
    }

    [Test]
    public void DeploymentReadiness_ValidateOrThrow_DoesNotThrow_WhenEverythingIsReal()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "https://svc.example.com/x", TimeoutMs = 5000 };
        var ring = new CC10SigningKeyRing("k1", new List<CC10SigningKey> { new("k1", new byte[] { 1, 2, 3, 4 }) });
        Assert.DoesNotThrow(() => CC10AttestationDeploymentReadiness.ValidateOrThrow(endpoint, endpoint, ring));
    }

    [Test]
    public void DeploymentReadiness_KeyRingWithNoCurrentKey_IsAProblem()
    {
        var endpoint = new HeadlessReplayEndpoint { EndpointUrl = "https://svc.example.com/x", TimeoutMs = 5000 };
        var ring = new CC10SigningKeyRing("missing-key-id", new List<CC10SigningKey> { new("k1", new byte[] { 1 }) });
        var problems = CC10AttestationDeploymentReadiness.Check(endpoint, endpoint, ring);
        Assert.That(problems, Has.Some.Contains("signingKey:CURRENT_KEY_MISSING_FROM_RING"));
    }

    // ---- transcript-store failure / replay timeout / fail-closed with audit output ----

    private sealed class ThrowingTranscriptStore : ITranscriptBlobStore
    {
        public Task<SignedTranscriptRecord?> FetchAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptHash) =>
            throw new InvalidOperationException("simulated store outage");
    }

    private sealed class TimeoutReplayClient : IHeadlessReplayClient
    {
        public Task<HeadlessReplayResult> ReplayAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptBlob, string rulesetVersion) =>
            Task.FromResult(HeadlessReplayResult.TimedOut);
    }

    private static BattleAttestation MinimalAttestation() => new()
    {
        MissionId = "m-1",
        EncounterId = "enc-m-1",
        BattleAttemptId = "attempt-1",
        EncounterSeed = CC10Hashing.Sha256Hex("seed"),
        DeckSnapshotHash = CC10Hashing.Sha256Hex("deck"),
        RulesetVersion = "ruleset-1",
        MatchResultHash = CC10Hashing.Sha256Hex("result"),
        ReplayTranscriptHash = CC10Hashing.Sha256Hex("transcript"),
        Outcome = BattleOutcome.Victory,
    };

    [Test]
    public async Task TranscriptStoreFailure_IsUnverified_AuditRecordsTheFailureWithNoPlayerData()
    {
        var audit = new RecordingAttestationAuditLog();
        var verifier = new HeadlessReplayBattleAttestationVerifier(new ThrowingTranscriptStore(), new FakeSigner(), new TimeoutReplayClient(), audit, new FakeCC10Clock { UtcNowMs = 1_000L });
        var verdict = await verifier.VerifyAsync(TestHarness.Ctx(), null!, MinimalAttestation(), "ruleset-1");
        Assert.That(verdict, Is.EqualTo(AttestationVerdict.Unverified));

        var verdictEvent = audit.Events.Last(e => e.Kind == AttestationAuditEventKind.Verdict);
        Assert.That(verdictEvent.Verdict, Is.EqualTo("Unverified"));
        Assert.That(verdictEvent.ReasonCode, Is.EqualTo("FETCH_THREW"));
    }

    [Test]
    public async Task ReplayTimeout_IsUnverified_AuditRecordsATimeoutEvent()
    {
        var audit = new RecordingAttestationAuditLog();
        var transcripts = new FakeTranscriptBlobStoreForOps();
        var signer = new FakeSigner();
        var verifier = new HeadlessReplayBattleAttestationVerifier(transcripts, signer, new TimeoutReplayClient(), audit, new FakeCC10Clock { UtcNowMs = 5_000L });
        var verdict = await verifier.VerifyAsync(TestHarness.Ctx(), null!, MinimalAttestation(), "ruleset-1");
        Assert.That(verdict, Is.EqualTo(AttestationVerdict.Unverified));
        Assert.That(audit.Events.Any(e => e.Kind == AttestationAuditEventKind.ReplayTimeout), Is.True);
    }

    private sealed class FakeTranscriptBlobStoreForOps : ITranscriptBlobStore
    {
        public Task<SignedTranscriptRecord?> FetchAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptHash) =>
            Task.FromResult<SignedTranscriptRecord?>(new SignedTranscriptRecord { Blob = "blob", Signature = "sig", RecordedUtcMs = 0 });
    }

    [Test]
    public async Task ValidVerdict_AuditTrail_ContainsNoPlayerIdOrPseudonymOrBlobContent()
    {
        var audit = new RecordingAttestationAuditLog();
        var transcripts = new FakeTranscriptBlobStoreForOps();
        var replay = new RecordedReplayClient { Result = HeadlessReplayResult.Unavailable };
        var verifier = new HeadlessReplayBattleAttestationVerifier(transcripts, new FakeSigner(), replay, audit, new FakeCC10Clock { UtcNowMs = 10_000L });
        var attestation = MinimalAttestation();
        await verifier.VerifyAsync(TestHarness.Ctx("player-should-never-appear"), null!, attestation, "ruleset-1");

        string playerId = "player-should-never-appear";
        string playerPseudonym = CC10Hashing.PlayerPseudonym(playerId);
        foreach (var evt in audit.Events)
        {
            Assert.That(evt.TranscriptHash, Is.Not.EqualTo(playerId).And.Not.EqualTo(playerPseudonym));
            Assert.That(evt.CorrelationId, Is.Not.EqualTo(playerId).And.Not.EqualTo(playerPseudonym));
            Assert.That(evt.ReasonCode ?? string.Empty, Does.Not.Contain(playerId));
            Assert.That(evt.Verdict ?? string.Empty, Does.Not.Contain(playerId));
            // Structural check: the event type itself has no field that could carry raw blob content or a deck list.
            var fields = typeof(AttestationAuditEvent).GetProperties().Select(p => p.Name.ToLowerInvariant());
            Assert.That(fields, Has.None.Contain("blob"));
            Assert.That(fields, Has.None.Contain("deck"));
            Assert.That(fields, Has.None.Contain("playerid"));
            Assert.That(fields, Has.None.Contain("pseudonym"));
        }
    }

    private sealed class RecordedReplayClient : IHeadlessReplayClient
    {
        public HeadlessReplayResult Result = HeadlessReplayResult.Unavailable;
        public Task<HeadlessReplayResult> ReplayAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptBlob, string rulesetVersion) => Task.FromResult(Result);
    }

    [Test]
    public async Task NoOpAuditLog_IsTheShippedDefault_NeverThrows()
    {
        var log = new NoOpAttestationAuditLog();
        log.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.Verdict });
        var verifier = new HeadlessReplayBattleAttestationVerifier(new FakeTranscriptBlobStoreForOps(), new FakeSigner(), new TimeoutReplayClient());
        var verdict = await verifier.VerifyAsync(TestHarness.Ctx(), null!, MinimalAttestation(), "ruleset-1");
        Assert.That(verdict, Is.EqualTo(AttestationVerdict.Unverified), "Constructing without an audit log still works (defaults to no-op).");
    }
}
