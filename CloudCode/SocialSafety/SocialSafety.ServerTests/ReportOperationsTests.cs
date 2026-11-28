using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.SocialSafety.Tests;

public sealed class ReportOperationsTests
{
    [Test]
    public async Task UnauthenticatedReportIsRejected()
    {
        var result = await Create().SubmitAsync(new FakeContext(null), null!, Valid());
        Assert.That(result.ErrorCode, Is.EqualTo("AUTHENTICATION_REQUIRED"));
    }

    [Test]
    public async Task ClientTextIsNotPartOfTheRequestContract()
    {
        var request = Valid();
        var store = new RecordingStore();
        var result = await new SocialReportOperations(store, new FakeClock(42)).SubmitAsync(new FakeContext("reporter"), null!, request);
        Assert.That(result.Success, Is.True);
        Assert.That(store.ServerUtcMs, Is.EqualTo(42));
        Assert.That(store.Reporter, Is.EqualTo("reporter"));
        Assert.That(store.MessageRef, Is.EqualTo("message-1"));
    }

    [Test]
    public async Task DefaultStoreFailsClosedAndAppliesNoPenalty()
    {
        var result = await Create().SubmitAsync(new FakeContext("reporter"), null!, Valid());
        Assert.That(result.ErrorCode, Is.EqualTo("STORAGE_UNAVAILABLE"));
        Assert.That(result.AutomaticPenaltyApplied, Is.False);
    }

    [Test]
    public async Task InvalidReasonAndSelfReportAreRejected()
    {
        var invalid = Valid(); invalid.Reason = (ReportReason)999;
        var self = Valid(); self.ReportedAccountRef = "reporter";
        Assert.That((await Create().SubmitAsync(new FakeContext("reporter"), null!, invalid)).ErrorCode, Is.EqualTo("INVALID_REQUEST"));
        Assert.That((await Create().SubmitAsync(new FakeContext("reporter"), null!, self)).ErrorCode, Is.EqualTo("SELF_TARGET_NOT_ALLOWED"));
    }

    private static SocialReportOperations Create() => new(new UnavailableSocialReportStore(), new FakeClock(1));
    private static ReportMessageRequest Valid() => new() { ReportedAccountRef = "target", MessageRef = "message-1", Reason = ReportReason.Harassment, ClientRequestId = "request-1" };

    private sealed class RecordingStore : ISocialReportStore
    {
        public string? Reporter { get; private set; } public string? MessageRef { get; private set; } public long ServerUtcMs { get; private set; }
        public Task<ReportResult> SubmitAsync(IExecutionContext context, IGameApiClient apiClient, ReportMessageRequest request, long serverUtcMs) { Reporter = context.PlayerId; MessageRef = request.MessageRef; ServerUtcMs = serverUtcMs; return Task.FromResult(new ReportResult { Success = true, ClientRequestId = request.ClientRequestId, ReceiptId = "receipt-1", ServerUtcMs = serverUtcMs }); }
    }

    private sealed class FakeClock : ISocialSafetyClock { public FakeClock(long now) => UtcNowMs = now; public long UtcNowMs { get; } }
    private sealed class FakeContext : IExecutionContext
    {
        public FakeContext(string? playerId) => PlayerId = playerId!;
        public string ProjectId => "project"; public string PlayerId { get; } public string EnvironmentId => "environment"; public string EnvironmentName => "nonprod-validation"; public string AccessToken => "token"; public string UserId => null!; public string Issuer => null!; public string ServiceToken => "service"; public string AnalyticsUserId => null!; public string UnityInstallationId => null!; public string CorrelationId => null!; public string ScopeId => null!; public int CallDepth => 0; public ISession Session => null!;
    }
}
