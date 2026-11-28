using System;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
namespace MyriadOfDragons.CloudCode.Account;
public sealed class AccountOperations
{
    private readonly IAccountAuthorityStore _store; private readonly Func<long> _utcNowMs;
    public AccountOperations(IAccountAuthorityStore store, Func<long>? utcNowMs = null) { _store = store ?? throw new ArgumentNullException(nameof(store)); _utcNowMs = utcNowMs ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); }
    public Task<AccountAuthorityResult> RequestDeletionAsync(IExecutionContext c, IGameApiClient a, AccountDeletionRequest r) { if (!Authenticated(c)) return Task.FromResult(Failure("AUTHENTICATION_REQUIRED", r?.RequestId)); if (r == null || string.IsNullOrWhiteSpace(r.RequestId) || !r.Confirmation || r.ExpectedStateVersion < 0) return Task.FromResult(Failure("INVALID_REQUEST", r?.RequestId)); return _store.RequestDeletionAsync(c, a, r, _utcNowMs()); }
    public Task<AccountAuthorityResult> GetDeletionStatusAsync(IExecutionContext c, IGameApiClient a, AccountDeletionStatusRequest r) { if (!Authenticated(c)) return Task.FromResult(Failure("AUTHENTICATION_REQUIRED", r?.RequestId)); if (r == null || string.IsNullOrWhiteSpace(r.RequestId)) return Task.FromResult(Failure("INVALID_REQUEST", r?.RequestId)); return _store.GetDeletionStatusAsync(c, a, r, _utcNowMs()); }
    public Task<AccountAuthorityResult> RequestExportAsync(IExecutionContext c, IGameApiClient a, AccountDataExportRequest r) { if (!Authenticated(c)) return Task.FromResult(Failure("AUTHENTICATION_REQUIRED", r?.RequestId)); if (r == null || string.IsNullOrWhiteSpace(r.RequestId) || !r.Confirmation) return Task.FromResult(Failure("INVALID_REQUEST", r?.RequestId)); return _store.RequestExportAsync(c, a, r, _utcNowMs()); }
    private static bool Authenticated(IExecutionContext? c) => c != null && !string.IsNullOrWhiteSpace(c.PlayerId);
    private static AccountAuthorityResult Failure(string code, string? id) => new() { State = "Rejected", ErrorCode = code, RequestId = id, ServerUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
}
public sealed class AccountModule
{
    private readonly AccountOperations _operations; public AccountModule() : this(new UnavailableAccountAuthorityStore()) { } public AccountModule(IAccountAuthorityStore store, Func<long>? utcNowMs = null) => _operations = new AccountOperations(store, utcNowMs);
    [CloudCodeFunction("RequestAccountDeletion")] public Task<AccountAuthorityResult> RequestAccountDeletion(IExecutionContext c, IGameApiClient a, AccountDeletionRequest r) => _operations.RequestDeletionAsync(c, a, r);
    [CloudCodeFunction("GetAccountDeletionStatus")] public Task<AccountAuthorityResult> GetAccountDeletionStatus(IExecutionContext c, IGameApiClient a, AccountDeletionStatusRequest r) => _operations.GetDeletionStatusAsync(c, a, r);
    [CloudCodeFunction("RequestAccountDataExport")] public Task<AccountAuthorityResult> RequestAccountDataExport(IExecutionContext c, IGameApiClient a, AccountDataExportRequest r) => _operations.RequestExportAsync(c, a, r);
}
