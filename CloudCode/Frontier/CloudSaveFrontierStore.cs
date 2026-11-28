using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudSave.Model;
namespace MyriadOfDragons.CloudCode.Frontier;
public sealed class CloudSaveFrontierStore : IFrontierStore
{
    private const string Key = "frontier_authority_state";
    public async Task<FrontierState> LoadAsync(IExecutionContext context, IGameApiClient apiClient, CancellationToken cancellationToken)
    { var response = await apiClient.CloudSaveData.GetItemsAsync(context, Token(context), Project(context), Player(context), new List<string> { Key }); cancellationToken.ThrowIfCancellationRequested(); if (response.Data.Results.Count == 0) return new FrontierState(); var item = response.Data.Results[0]; var state = JsonConvert.DeserializeObject<FrontierState>(item.Value?.ToString() ?? "") ?? new FrontierState(); state.WriteLock = item.WriteLock; return state; }
    public async Task SaveAsync(IExecutionContext context, IGameApiClient apiClient, FrontierState state, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); var body = new SetItemBody(Key, JsonConvert.SerializeObject(state)); if (state.WriteLock != null) body.WriteLock = state.WriteLock; await apiClient.CloudSaveData.SetItemAsync(context, Token(context), Project(context), Player(context), body); }
    private static string Token(IExecutionContext c) => c.AccessToken ?? throw new InvalidOperationException("AUTHENTICATION_REQUIRED");
    private static string Project(IExecutionContext c) => c.ProjectId ?? throw new InvalidOperationException("PROJECT_REQUIRED");
    private static string Player(IExecutionContext c) => c.PlayerId ?? throw new InvalidOperationException("AUTHENTICATION_REQUIRED");
}
