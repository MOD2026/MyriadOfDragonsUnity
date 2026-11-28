using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.Account.Tests;

public sealed class AccountOperationsTests
{
    [Test]
    public async Task UnauthenticatedRequestsFailClosed()
    {
        var ops = new AccountOperations(new RecordingStore());
        var result = await ops.RequestDeletionAsync(new FakeContext(null), null!, new AccountDeletionRequest { RequestId = "r", Confirmation = true });
        Assert.That(result.ErrorCode, Is.EqualTo("AUTHENTICATION_REQUIRED"));
    }

    [Test]
    public async Task InvalidConfirmationAndRequestAreRejected()
    {
        var ops = new AccountOperations(new RecordingStore());
        var result = await ops.RequestExportAsync(new FakeContext("p"), null!, new AccountDataExportRequest { RequestId = "", Confirmation = false });
        Assert.That(result.ErrorCode, Is.EqualTo("INVALID_REQUEST"));
    }

    [Test]
    public async Task DefaultStoreNeverClaimsDeletionOrExportSuccess()
    {
        var ops = new AccountOperations(new UnavailableAccountAuthorityStore(), () => 123);
        var deletion = await ops.RequestDeletionAsync(new FakeContext("p"), null!, new AccountDeletionRequest { RequestId = "d", Confirmation = true });
        var export = await ops.RequestExportAsync(new FakeContext("p"), null!, new AccountDataExportRequest { RequestId = "e", Confirmation = true });
        Assert.That(deletion.Success, Is.False);
        Assert.That(deletion.ErrorCode, Is.EqualTo("STORAGE_UNAVAILABLE"));
        Assert.That(export.Success, Is.False);
        Assert.That(export.ErrorCode, Is.EqualTo("STORAGE_UNAVAILABLE"));
    }

    [Test]
    public async Task StoreReceivesAuthenticatedContextAndServerTime()
    {
        var store = new RecordingStore();
        var ops = new AccountOperations(store, () => 456);
        var result = await ops.GetDeletionStatusAsync(new FakeContext("player"), null!, new AccountDeletionStatusRequest { RequestId = "status" });
        Assert.That(store.PlayerId, Is.EqualTo("player"));
        Assert.That(store.SeenUtcMs, Is.EqualTo(456));
        Assert.That(result.State, Is.EqualTo("Pending"));
    }

    [Test]
    public async Task ClientExportFunctionUsesAuthenticatedContextAndPreservesReplyShape()
    {
        var store = new RecordingStore();
        var module = new AccountModule(store, () => 456);
        var result = await module.RequestAccountDataExport(new FakeContext("export-player"), null!, new AccountDataExportRequest { RequestId = "export-request", Confirmation = true });
        Assert.That(store.PlayerId, Is.EqualTo("export-player"));
        Assert.That(result.Success, Is.True);
        Assert.That(result.RequestId, Is.EqualTo("export-request"));
        Assert.That(result.ServerUtcMs, Is.EqualTo(456));
        Assert.That(result.ReceiptId, Is.EqualTo("receipt"));
    }


    private sealed class RecordingStore : IAccountAuthorityStore
    {
        public string? PlayerId { get; private set; }
        public long SeenUtcMs { get; private set; }
        private AccountAuthorityResult Record(IExecutionContext c, long now, string? id) { PlayerId = c.PlayerId; SeenUtcMs = now; return new AccountAuthorityResult { Success = true, State = "Pending", RequestId = id, ServerUtcMs = now, ReceiptId = "receipt" }; }
        public Task<AccountAuthorityResult> RequestDeletionAsync(IExecutionContext c, IGameApiClient a, AccountDeletionRequest r, long n) => Task.FromResult(Record(c, n, r.RequestId));
        public Task<AccountAuthorityResult> GetDeletionStatusAsync(IExecutionContext c, IGameApiClient a, AccountDeletionStatusRequest r, long n) => Task.FromResult(Record(c, n, r.RequestId));
        public Task<AccountAuthorityResult> RequestExportAsync(IExecutionContext c, IGameApiClient a, AccountDataExportRequest r, long n) => Task.FromResult(Record(c, n, r.RequestId));
    }

    private sealed class FakeContext : IExecutionContext
    {
        public FakeContext(string? playerId) => PlayerId = playerId!;
        public string ProjectId => "project"; public string PlayerId { get; } public string EnvironmentId => "environment"; public string EnvironmentName => "nonprod-validation"; public string AccessToken => "token"; public string ServiceToken => "service"; public string UserId => null!; public string Issuer => null!; public string AnalyticsUserId => null!; public string UnityInstallationId => null!; public string CorrelationId => null!; public string ScopeId => null!; public int CallDepth => 0; public ISession Session => null!;
    }
}
