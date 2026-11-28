using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
namespace MyriadOfDragons.CloudCode.Account;
public interface IAccountAuthorityStore { Task<AccountAuthorityResult> RequestDeletionAsync(IExecutionContext context, IGameApiClient apiClient, AccountDeletionRequest request, long serverUtcMs); Task<AccountAuthorityResult> GetDeletionStatusAsync(IExecutionContext context, IGameApiClient apiClient, AccountDeletionStatusRequest request, long serverUtcMs); Task<AccountAuthorityResult> RequestExportAsync(IExecutionContext context, IGameApiClient apiClient, AccountDataExportRequest request, long serverUtcMs); }
public sealed class UnavailableAccountAuthorityStore : IAccountAuthorityStore
{
    private static AccountAuthorityResult Unavailable(string? requestId, long now) => new() { State = "Unavailable", ErrorCode = "STORAGE_UNAVAILABLE", RequestId = requestId, ServerUtcMs = now };
    public Task<AccountAuthorityResult> RequestDeletionAsync(IExecutionContext c, IGameApiClient a, AccountDeletionRequest r, long n) => Task.FromResult(Unavailable(r?.RequestId, n));
    public Task<AccountAuthorityResult> GetDeletionStatusAsync(IExecutionContext c, IGameApiClient a, AccountDeletionStatusRequest r, long n) => Task.FromResult(Unavailable(r?.RequestId, n));
    public Task<AccountAuthorityResult> RequestExportAsync(IExecutionContext c, IGameApiClient a, AccountDataExportRequest r, long n) => Task.FromResult(Unavailable(r?.RequestId, n));
}
