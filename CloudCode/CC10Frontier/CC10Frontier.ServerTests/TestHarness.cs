using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>In-memory store keyed exactly like CloudSaveCC10Store's document identity, with a real CAS
/// (WriteLock == a version counter): SaveAsync throws Conflict unless the caller's VersionToken matches the stored
/// version. FailNextSaveCount/FailNextLoadCount inject storage faults for retry/rollback tests. ConcurrentDuringLoad lets
/// a test simulate a second writer racing between this Load and this Save (real two-client-race coverage, not a mock of
/// the race itself - the store enforces the same CAS a real Cloud Save WriteLock would).</summary>
public sealed class FakeCC10Store : ICC10Store
{
    private readonly Dictionary<string, (string json, int version)> _docs = new();
    public int FailNextSaveCount;
    public int FailNextLoadCount;
    public Action<string>? ConcurrentDuringSave;
    public int SaveCount { get; private set; }
    public int LoadCount { get; private set; }

    public Task<T> LoadAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id) where T : FrontierDocBase, new()
    {
        LoadCount++;
        if (FailNextLoadCount > 0)
        {
            FailNextLoadCount--;
            throw new CC10StorageException(CC10Errors.StorageUnavailable);
        }

        string key = Key(id);
        T doc;
        int version;
        if (_docs.TryGetValue(key, out var entry))
        {
            doc = Newtonsoft.Json.JsonConvert.DeserializeObject<T>(entry.json) ?? new T();
            version = entry.version;
        }
        else
        {
            doc = new T();
            version = 0;
        }

        doc.VersionToken = version.ToString();
        return Task.FromResult(doc);
    }

    public Task SaveAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id, T doc) where T : FrontierDocBase
    {
        SaveCount++;
        if (FailNextSaveCount > 0)
        {
            FailNextSaveCount--;
            throw new CC10StorageException(CC10Errors.StorageUnavailable);
        }

        string key = Key(id);
        int expected = int.Parse(doc.VersionToken ?? "0");
        ConcurrentDuringSave?.Invoke(key);
        _docs.TryGetValue(key, out var entry);
        int current = entry.version;
        if (current != expected)
        {
            throw new CC10StorageException(CC10Errors.Conflict);
        }

        _docs[key] = (Newtonsoft.Json.JsonConvert.SerializeObject(doc), current + 1);
        return Task.CompletedTask;
    }

    private static string Key(CC10DocId id) => id.Kind + "|" + id.Key;
}

public sealed class FakeCC10Clock : ICC10Clock
{
    public long UtcNowMs { get; set; }
}

public sealed class FakeContext : IExecutionContext
{
    public FakeContext(string? playerId)
    {
        PlayerId = playerId!;
    }

    public string ProjectId => "project";
    public string PlayerId { get; }
    public string EnvironmentId => "environment";
    public string EnvironmentName => "nonprod-validation";
    public string AccessToken => "test-token";
    public string UserId => null!;
    public string Issuer => null!;
    public string ServiceToken => "test-service-token";
    public string AnalyticsUserId => null!;
    public string UnityInstallationId => null!;
    public string CorrelationId => null!;
    public string ScopeId => null!;
    public int CallDepth => 0;
    public ISession Session => null!;
}

public sealed class FakeDisableConfig : ICC10DisableConfig
{
    public CC10DisableState? State = new();

    public Task<CC10DisableState?> LoadAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult(State);
}

public sealed class FakeSigner : ICC10Signer
{
    public bool Configured = true;
    public bool AlwaysVerifies = true;

    public Task<string?> SignAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload) =>
        Task.FromResult(Configured ? "sig_" + CC10Hashing.Sha256Hex(domain + "|" + payload).Substring(0, 16) : null);

    public Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload, string signature) =>
        Task.FromResult(AlwaysVerifies);
}

public sealed class FakeAttestationVerifier : IBattleAttestationVerifier
{
    public AttestationVerdict Verdict = AttestationVerdict.Valid;

    public Task<AttestationVerdict> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, BattleAttestation attestation, string expectedRulesetVersion) =>
        Task.FromResult(Verdict);
}

public sealed class FakeMinigameVerifier : IMinigameVerifier
{
    public bool Verifies = true;

    public Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionDto session, int score, string proofHash) =>
        Task.FromResult(Verifies);
}

public sealed class FakeOperatorAuthority : ICC10OperatorAuthority
{
    public OperatorAuthorityResult Result = OperatorAuthorityResult.Operator;

    public bool IsOperator
    {
        get => Result == OperatorAuthorityResult.Operator;
        set => Result = value ? OperatorAuthorityResult.Operator : OperatorAuthorityResult.NotOperator;
    }

    public Task<OperatorAuthorityResult> CheckAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult(Result);
}

public sealed class Harness
{
    public required CC10FrontierService service;
    public required FakeCC10Store store;
    public required FakeCC10Clock clock;
    public required FakeDisableConfig disable;
    public required FakeSigner signer;
    public required FakeAttestationVerifier attestation;
    public required FakeMinigameVerifier minigame;
    public required FakeOperatorAuthority operators;
}

public static class TestHarness
{
    public static Harness Build(CC10RowSet? rows = null)
    {
        var store = new FakeCC10Store();
        var clock = new FakeCC10Clock { UtcNowMs = 1_800_000_000_000L };
        var disable = new FakeDisableConfig();
        var signer = new FakeSigner();
        var attestation = new FakeAttestationVerifier();
        var minigame = new FakeMinigameVerifier();
        var operators = new FakeOperatorAuthority();
        var service = new CC10FrontierService(store, clock, signer, disable, new StaticCC10RowCatalog(rows), attestation, minigame, operators);
        return new Harness { service = service, store = store, clock = clock, disable = disable, signer = signer, attestation = attestation, minigame = minigame, operators = operators };
    }

    public static FakeContext Ctx(string playerId = "player-1") => new(playerId);

    public static string Req(string tag = "req") => tag + "-" + Guid.NewGuid().ToString("N");

    public static string ValidDeckHash => CC10Hashing.Sha256Hex("deck-1");

    /// <summary>Completes real Tavern projects (StartTavernUpgrade/CompleteTavernUpgrade, real costs/timers) up to the
    /// given level, so mission-unlock tests exercise real state instead of a shortcut field.</summary>
    public static async Task LevelTavernTo(CC10FrontierService service, FakeContext ctx, FakeCC10Clock clock, int level)
    {
        while (true)
        {
            var snapshot = await service.GetFrontierStateAsync(ctx, null!);
            if (snapshot.Tavern.Level >= level)
            {
                return;
            }

            await service.StartTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = Req() });
            clock.UtcNowMs += CC10RowSet.Minutes(500);
            await service.CompleteTavernUpgradeAsync(ctx, null!, new CC10Request { RequestId = Req() });
        }
    }

    public static BattleAttestation ValidAttestation(MissionDto mission, string attemptId = "attempt-1") => new()
    {
        MissionId = mission.MissionId,
        EncounterId = mission.EncounterId,
        EncounterSeed = mission.EncounterSeed,
        DeckSnapshotHash = mission.DeckSnapshotHash,
        RulesetVersion = "ruleset-1",
        BattleAttemptId = attemptId,
        MatchResultHash = CC10Hashing.Sha256Hex("match-" + attemptId),
        ReplayTranscriptHash = CC10Hashing.Sha256Hex("replay-" + attemptId),
        Outcome = BattleOutcome.Victory,
    };
}
