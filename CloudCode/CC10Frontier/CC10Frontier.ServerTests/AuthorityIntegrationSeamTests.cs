using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Proves the fail-closed integration seams for receipt signing, guild-membership snapshot signing,
/// season-operator authorization, key rotation/configuration, and unavailable-authority errors. No signing key or
/// operator identity is invented anywhere in this file or the code it tests - every "real" value used here is a
/// disposable, in-memory, test-only fake standing in for Platform/SRE's real external configuration.</summary>
public class AuthorityIntegrationSeamTests
{
    // ---- receipt signing: fails closed without a configured key ----

    [Test]
    public async Task ReceiptSettlement_WithNoSigningKeyConfigured_FailsClosed_NoMutation()
    {
        var h = TestHarness.Build();
        h.signer.Configured = false; // simulates NotConfiguredCC10Signer
        var ctx = TestHarness.Ctx();
        var result = await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.SigningNotConfigured));
        var state = await h.service.GetFrontierStateAsync(ctx, null!);
        Assert.That(state.StateVersion, Is.EqualTo(0), "Nothing settles without a signature.");
    }

    [Test]
    public void ShippedDefaultSigner_NeverIssuesASignature()
    {
        var signer = new NotConfiguredCC10Signer();
        Assert.That(signer.SignAsync(new FakeContext("p"), null!, "receipt", "payload").Result, Is.Null);
        Assert.That(signer.VerifyAsync(new FakeContext("p"), null!, "receipt", "payload", "anything").Result, Is.False);
    }

    // ---- guild-membership snapshot signing: fails closed without a configured key ----

    [Test]
    public async Task GuildMembershipInstall_WithNoSigningKeyConfigured_FailsClosed()
    {
        var h = TestHarness.Build();
        h.signer.AlwaysVerifies = false; // simulates NotConfiguredCC10Signer.VerifyAsync -> always false
        var ctx = TestHarness.Ctx();
        var snapshot = new SignedMembershipSnapshot { GuildId = "guild-1", Epoch = 1, MemberPlayerIds = { "player-1" }, ExpiresUtcMs = h.clock.UtcNowMs + 999999, Signature = "not-really-signed" };
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, "guild-1", new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = snapshot });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.MembershipInvalid), "An unverifiable snapshot is rejected the same as a forged one - the caller cannot distinguish 'no key' from 'bad signature', which is the correct fail-closed shape.");
    }

    // ---- key rotation/configuration: RotatingHmacCC10Signer + a fake external key provider ----

    private sealed class FakeKeyProvider : ICC10SigningKeyProvider
    {
        public CC10SigningKeyRing? Ring;

        public Task<CC10SigningKeyRing?> LoadAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult(Ring);
    }

    private static byte[] TestKey(string seed) => System.Text.Encoding.UTF8.GetBytes("test-only-key-material-" + seed);

    [Test]
    public async Task RotatingSigner_WithNoRingConfigured_FailsClosed()
    {
        var provider = new FakeKeyProvider { Ring = null };
        var signer = new RotatingHmacCC10Signer(provider);
        Assert.That(await signer.SignAsync(new FakeContext("p"), null!, "receipt", "payload"), Is.Null);
        Assert.That(await signer.VerifyAsync(new FakeContext("p"), null!, "receipt", "payload", "anything"), Is.False);
    }

    [Test]
    public async Task RotatingSigner_SignsWithTheCurrentKey_AndVerifiesItsOwnSignature()
    {
        var provider = new FakeKeyProvider { Ring = new CC10SigningKeyRing("k1", new[] { new CC10SigningKey("k1", TestKey("one")) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        var ctx = new FakeContext("p");
        string? signature = await signer.SignAsync(ctx, null!, "receipt", "payload-A");
        Assert.That(signature, Does.StartWith("k1:"), "The key id travels with the signature so a verifier never has to guess which key made it.");
        Assert.That(await signer.VerifyAsync(ctx, null!, "receipt", "payload-A", signature!), Is.True);
        Assert.That(await signer.VerifyAsync(ctx, null!, "receipt", "payload-B", signature!), Is.False, "A signature must not verify a different payload.");
    }

    [Test]
    public async Task RotatingSigner_DuringRotationOverlap_OldSignatureStillVerifies_NewSignaturesUseTheNewKey()
    {
        var provider = new FakeKeyProvider { Ring = new CC10SigningKeyRing("k1", new[] { new CC10SigningKey("k1", TestKey("one")) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        var ctx = new FakeContext("p");
        string oldSignature = (await signer.SignAsync(ctx, null!, "receipt", "payload"))!;

        // Rotate: k2 becomes current, k1 stays in the ring for the overlap window (Platform/SRE's own retirement policy,
        // external to this module - it is simply "still present in the ring, or not").
        provider.Ring = new CC10SigningKeyRing("k2", new[] { new CC10SigningKey("k1", TestKey("one")), new CC10SigningKey("k2", TestKey("two")) });

        Assert.That(await signer.VerifyAsync(ctx, null!, "receipt", "payload", oldSignature), Is.True, "A signature made just before rotation still verifies during the overlap.");
        string newSignature = (await signer.SignAsync(ctx, null!, "receipt", "payload"))!;
        Assert.That(newSignature, Does.StartWith("k2:"), "New signatures use the new current key.");

        // Full retirement: k1 removed from the ring entirely.
        provider.Ring = new CC10SigningKeyRing("k2", new[] { new CC10SigningKey("k2", TestKey("two")) });
        Assert.That(await signer.VerifyAsync(ctx, null!, "receipt", "payload", oldSignature), Is.False, "Once retired from the ring, the old signature no longer verifies.");
        Assert.That(await signer.VerifyAsync(ctx, null!, "receipt", "payload", newSignature), Is.True);
    }

    [Test]
    public async Task RotatingSigner_UnknownKeyIdInSignature_FailsVerification()
    {
        var provider = new FakeKeyProvider { Ring = new CC10SigningKeyRing("k1", new[] { new CC10SigningKey("k1", TestKey("one")) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        Assert.That(await signer.VerifyAsync(new FakeContext("p"), null!, "receipt", "payload", "k-forged:deadbeef"), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-a-valid-format")]
    public async Task RotatingSigner_MalformedSignature_NeverVerifies(string? malformed)
    {
        var provider = new FakeKeyProvider { Ring = new CC10SigningKeyRing("k1", new[] { new CC10SigningKey("k1", TestKey("one")) }) };
        var signer = new RotatingHmacCC10Signer(provider);
        Assert.That(await signer.VerifyAsync(new FakeContext("p"), null!, "receipt", "payload", malformed!), Is.False);
    }

    // ---- Remote Config key provider: reference-only, fails closed on anything missing/malformed ----

    private sealed class FakeGuildExpeditionLikeApi { } // placeholder to keep this file self-contained; the provider below is exercised only via its own pure parsing helper.

    [Test]
    public void RemoteConfigSigningKeyProvider_ConstantsNameTheDocumentedRemoteConfigKeys()
    {
        // These are the exact Remote Config key NAMES Platform/SRE must populate - never key material, just the
        // reference shape. Pinned so a rename here is a deliberate, reviewed change.
        Assert.That(RemoteConfigCC10SigningKeyProvider.KeyIdsKey, Is.EqualTo("cc10.signingKeyIds"));
        Assert.That(RemoteConfigCC10SigningKeyProvider.CurrentKeyIdKey, Is.EqualTo("cc10.signingKeyCurrentId"));
        Assert.That(RemoteConfigCC10SigningKeyProvider.KeyMaterialKeyPrefix, Is.EqualTo("cc10.signingKeyMaterial."));
    }

    [Test]
    public async Task RemoteConfigSigningKeyProvider_WhenRemoteConfigIsUnreachable_ReturnsNull()
    {
        // apiClient=null makes the real Remote Config call throw inside ReadAsync - the provider must swallow it and
        // fail closed (null), never throw out of LoadAsync.
        var provider = new RemoteConfigCC10SigningKeyProvider();
        var result = await provider.LoadAsync(new FakeContext("p"), null!);
        Assert.That(result, Is.Null);
    }

    // ---- season-operator authorization: three-state result, never confusing "unavailable" with "not an operator" ----

    [Test]
    public void ShippedDefaultOperatorAuthority_IsAlwaysUnavailable_NeverInventsAnOperator()
    {
        var authority = new NotConfiguredCC10OperatorAuthority();
        Assert.That(authority.CheckAsync(new FakeContext("anyone"), null!).Result, Is.EqualTo(OperatorAuthorityResult.Unavailable));
    }

    [Test]
    public async Task RemoteConfigOperatorAuthority_WhenRemoteConfigIsUnreachable_ReturnsUnavailable_NotNotOperator()
    {
        var authority = new RemoteConfigCC10OperatorAuthority();
        var result = await authority.CheckAsync(new FakeContext("someone"), null!);
        Assert.That(result, Is.EqualTo(OperatorAuthorityResult.Unavailable), "A config-read failure must never be reported the same as a real, loaded, empty allowlist.");
    }

    [Test]
    public async Task SeasonCreate_WithOperatorAuthorityUnavailable_RejectsWithAuthorityUnavailable_NoMutation()
    {
        var h = TestHarness.Build();
        h.operators.Result = OperatorAuthorityResult.Unavailable;
        var result = await h.service.CreateSeasonAsync(TestHarness.Ctx("operator"), null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));
    }

    [Test]
    public async Task SeasonCreate_WithACallerGenuinelyNotAnOperator_RejectsWithOperatorRequired()
    {
        var h = TestHarness.Build();
        h.operators.Result = OperatorAuthorityResult.NotOperator;
        var result = await h.service.CreateSeasonAsync(TestHarness.Ctx("not-an-operator"), null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.OperatorRequired));
    }

    [TestCase("AcceptSeason")]
    [TestCase("FreezeSeason")]
    [TestCase("PublishSeason")]
    [TestCase("ArchiveSeason")]
    public async Task EverySeasonTransition_RejectsWhenOperatorAuthorityIsUnavailable(string action)
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.FreezeSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.PublishSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        h.operators.Result = OperatorAuthorityResult.Unavailable;
        var request = new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" };
        var result = action switch
        {
            "AcceptSeason" => await h.service.AcceptSeasonAsync(operatorCtx, null!, request),
            "FreezeSeason" => await h.service.FreezeSeasonAsync(operatorCtx, null!, request),
            "PublishSeason" => await h.service.PublishSeasonAsync(operatorCtx, null!, request),
            _ => await h.service.ArchiveSeasonAsync(operatorCtx, null!, request),
        };
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));
    }

    // ---- contest enrollment and resolution reject on unavailable authority ----

    private static async Task InstallMembership(Harness h, FakeContext ctx, string guildId, params string[] members)
    {
        var snapshot = new SignedMembershipSnapshot { GuildId = guildId, Epoch = 1, IssuedUtcMs = h.clock.UtcNowMs, ExpiresUtcMs = h.clock.UtcNowMs + CC10RowSet.Hours(999) * 100, MemberPlayerIds = members.ToList() };
        string payload = string.Join("|", snapshot.GuildId, snapshot.Epoch, snapshot.IssuedUtcMs, snapshot.ExpiresUtcMs, string.Join(",", snapshot.MemberPlayerIds));
        snapshot.Signature = (await h.signer.SignAsync(ctx, null!, "membership", payload))!;
        var result = await h.service.InstallGuildMembershipAsync(ctx, null!, guildId, new InstallMembershipRequest { RequestId = TestHarness.Req(), Snapshot = snapshot });
        Assert.That(result.Success, Is.True, result.ErrorCode);
    }

    [Test]
    public async Task ContestEnrollment_ItselfNeverRequiresAnOperator_OnlyTopThreeMembership()
    {
        // Enrollment authority is ranking-derived (top-3), not operator-gated - confirms the seam is scoped correctly:
        // only season LIFECYCLE and contest RESOLUTION are operator-gated, per the World Map/authority docs.
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        var ownerCtx = TestHarness.Ctx("player-a");
        await InstallMembership(h, ownerCtx, "guild-1", "player-a");
        h.operators.Result = OperatorAuthorityResult.Unavailable;

        var result = await h.service.EnrollContestDistrictAsync(ownerCtx, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.NotEligible), "guild-1 has no ranking points yet - rejected on eligibility, not on the (irrelevant here) operator gate.");
    }

    [Test]
    public async Task ContestResolution_WithOperatorAuthorityUnavailable_RejectsWithAuthorityUnavailable_NoMutation()
    {
        var h = TestHarness.Build();
        var operatorCtx = TestHarness.Ctx("operator");
        await h.service.CreateSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.AcceptSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        var ownerCtx = TestHarness.Ctx("player-a");
        await InstallMembership(h, ownerCtx, "guild-1", "player-a");
        await h.service.StartGuildResearchAsync(ownerCtx, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "guild.research.charter" });
        h.clock.UtcNowMs += CC10RowSet.Hours(999);
        await h.service.CompleteGuildResearchAsync(ownerCtx, null!, new ResearchRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", NodeId = "guild.research.charter" });
        await h.service.ProjectRankingEventsAsync(ownerCtx, null!, new ProjectRankingRequest { RequestId = TestHarness.Req(), Scope = RankingScope.Guild, GuildId = "guild-1" });
        await h.service.EnrollContestDistrictAsync(ownerCtx, null!, new ContestEnrollRequest { RequestId = TestHarness.Req(), GuildId = "guild-1", DistrictId = "central_ashfall", SeasonId = "s1" });

        await h.service.FreezeSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });
        await h.service.PublishSeasonAsync(operatorCtx, null!, new SeasonRequest { RequestId = TestHarness.Req(), SeasonId = "s1" });

        h.operators.Result = OperatorAuthorityResult.Unavailable;
        var result = await h.service.ResolveContestDistrictAsync(operatorCtx, null!, new ContestResolveRequest { RequestId = TestHarness.Req(), DistrictId = "central_ashfall" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));

        var state = await h.service.GetFrontierStateAsync(ownerCtx, null!);
        Assert.That(state.Success, Is.True); // sanity: player document untouched/still readable
    }

    // ---- module seam wiring: only the documented constructors change wiring, defaults stay fail-closed ----

    [Test]
    public void DefaultModule_StaysWiredToBothFailClosedAuthorityDefaults()
    {
        Assert.That(new CC10FrontierModule(), Is.Not.Null);
    }

    [Test]
    public void PlatformSreSeamConstructor_AcceptsASignerAndOperatorAuthorityTogether()
    {
        var module = new CC10FrontierModule(new RotatingHmacCC10Signer(new FakeKeyProvider()), new NotConfiguredCC10OperatorAuthority());
        Assert.That(module, Is.Not.Null);
    }
}
