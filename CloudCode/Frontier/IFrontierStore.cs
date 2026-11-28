using System.Threading;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
namespace MyriadOfDragons.CloudCode.Frontier;
public interface IFrontierStore
{
    Task<FrontierState> LoadAsync(IExecutionContext context, IGameApiClient apiClient, CancellationToken cancellationToken);
    Task SaveAsync(IExecutionContext context, IGameApiClient apiClient, FrontierState state, CancellationToken cancellationToken);
}
