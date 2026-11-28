using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Apis;

namespace MyriadOfDragons.CloudCode.DailyLogin.ServerTests;

public sealed class DailyLoginOperationsTests
{
    [Test]
    public async Task DefaultAuthorityIsFailClosed()
    {
        var result = await Create().ClaimAsync(Context(), null!, new DailyLoginClaimRequest { RequestId = "r1", ExpectedStateVersion = 0 });
        Assert.That(result.Success, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(DailyLoginErrorCodes.StorageUnavailable));
        Assert.That(result.ReceiptId, Is.Null);
    }

    [Test]
    public async Task UnauthenticatedClaimIsRejectedWithoutCallingStorage()
    {
        var store = new SpyStore();
        var result = await new DailyLoginOperations(store, new FixedClock(1735689600000)).ClaimAsync(new FakeContext(null), null!, new DailyLoginClaimRequest { RequestId = "r1" });
        Assert.That(result.ErrorCode, Is.EqualTo(DailyLoginErrorCodes.AuthenticationRequired));
        Assert.That(store.Calls, Is.EqualTo(0));
    }

    [Test]
    public async Task ServerUtcUsesServerClockAndUtcDayKey()
    {
        var result = new DailyLoginOperations(new UnavailableDailyLoginAuthorityStore(), new FixedClock(1735689600000)).GetServerUtc(Context());
        Assert.That(result.Success, Is.True);
        Assert.That(result.ServerUtcMs, Is.EqualTo(1735689600000));
        Assert.That(result.ServerDayKey, Is.EqualTo("2025-01-01"));
    }

    [Test]
    public async Task InvalidRequestIsRejectedWithoutStorage()
    {
        var store = new SpyStore();
        var result = await new DailyLoginOperations(store, new FixedClock(1)).ClaimAsync(Context(), null!, new DailyLoginClaimRequest());
        Assert.That(result.ErrorCode, Is.EqualTo(DailyLoginErrorCodes.InvalidRequest));
        Assert.That(store.Calls, Is.EqualTo(0));
    }

    private static DailyLoginOperations Create() => new(new UnavailableDailyLoginAuthorityStore(), new FixedClock(1735689600000));
    private static FakeContext Context() => new("player");

    private sealed class FixedClock : IDailyLoginClock
    {
        public FixedClock(long value) => UtcNowMs = value;
        public long UtcNowMs { get; }
    }

    private sealed class SpyStore : IDailyLoginAuthorityStore
    {
        public int Calls { get; private set; }
        public Task<DailyLoginClaimResult> ClaimAsync(IExecutionContext context, IGameApiClient apiClient, DailyLoginClaimRequest request, long serverUtcMs, string serverDayKey)
        {
            Calls++;
            return Task.FromResult(new DailyLoginClaimResult { ErrorCode = DailyLoginErrorCodes.StorageUnavailable });
        }
    }

    private sealed class FakeContext : IExecutionContext
    {
        public FakeContext(string? playerId) => PlayerId = playerId!;
        public string ProjectId => "project";
        public string? PlayerId { get; }
        public string EnvironmentId => "environment";
        public string EnvironmentName => "nonprod-validation";
        public string AccessToken => "token";
        public string UserId => null!;
        public string Issuer => null!;
        public string ServiceToken => "service-token";
        public string AnalyticsUserId => null!;
        public string UnityInstallationId => null!;
        public string CorrelationId => null!;
        public string ScopeId => null!;
        public int CallDepth => 0;
        public ISession Session => null!;
    }
}
