using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudSave.Model;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>
/// Cloud Save-backed CC10 store. Player documents use the caller's OWN player-scoped Cloud Save (AccessToken - never a
/// new PlayerProfile field, a wholly separate item). Guild/board/season documents are cross-account server state, so they
/// use Cloud Save Custom Items under one board id with the ServiceToken for writes (the exact pattern already
/// live-verified for Bazaar: AccessToken gets Unauthorized on Custom Items writes, reads work with either token).
/// Compare-and-swap is the item's own WriteLock: SaveAsync always sends the token this document was loaded with, so a
/// racing writer's save is rejected by Cloud Save itself with 409/Conflict, translated to CC10Errors.Conflict.
/// </summary>
public sealed class CloudSaveCC10Store : ICC10Store
{
    private const string BoardCustomId = "cc10-frontier-board";

    public async Task<T> LoadAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id) where T : FrontierDocBase, new()
    {
        try
        {
            var (value, writeLock) = id.Kind == CC10DocKind.Player
                ? await LoadPlayerItemAsync(context, apiClient, PlayerKey(id.Key))
                : await LoadCustomItemAsync(context, apiClient, BoardKey(id.Kind, id.Key));
            T doc = string.IsNullOrWhiteSpace(value) ? new T() : JsonConvert.DeserializeObject<T>(value) ?? new T();
            doc.VersionToken = writeLock;
            return doc;
        }
        catch (Exception exception) when (exception is not CC10StorageException)
        {
            throw new CC10StorageException(ClassifyStorageError(exception), exception);
        }
    }

    public async Task SaveAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id, T doc) where T : FrontierDocBase
    {
        try
        {
            string json = JsonConvert.SerializeObject(doc);
            if (id.Kind == CC10DocKind.Player)
            {
                await SavePlayerItemAsync(context, apiClient, PlayerKey(id.Key), json, doc.VersionToken);
            }
            else
            {
                await SaveCustomItemAsync(context, apiClient, BoardKey(id.Kind, id.Key), json, doc.VersionToken);
            }
        }
        catch (Exception exception) when (exception is not CC10StorageException)
        {
            throw new CC10StorageException(ClassifyStorageError(exception), exception);
        }
    }

    // Cloud Save item keys must be 1-50 chars, [A-Za-z0-9_-] only - no dots.
    private static string PlayerKey(string playerId) => "cc10_player";

    private static string BoardKey(CC10DocKind kind, string key) =>
        "cc10_" + kind.ToString().ToLowerInvariant() + "_" + CC10Hashing.Sha256Hex(key).Substring(0, 24);

    private async Task<(string? value, string? writeLock)> LoadPlayerItemAsync(IExecutionContext context, IGameApiClient apiClient, string key)
    {
        var response = await apiClient.CloudSaveData.GetItemsAsync(
            context,
            context.AccessToken ?? throw new InvalidOperationException("Missing authenticated access token."),
            context.ProjectId ?? throw new InvalidOperationException("Missing project context."),
            context.PlayerId ?? throw new InvalidOperationException("Missing player context."),
            new List<string> { key });
        if (response.Data.Results.Count == 0)
        {
            return (null, null);
        }

        var item = response.Data.Results[0];
        return (item.Value?.ToString(), item.WriteLock);
    }

    private async Task SavePlayerItemAsync(IExecutionContext context, IGameApiClient apiClient, string key, string json, string? writeLock)
    {
        var body = new SetItemBody(key, json);
        if (writeLock != null)
        {
            body.WriteLock = writeLock;
        }

        await apiClient.CloudSaveData.SetItemAsync(
            context,
            context.AccessToken ?? throw new InvalidOperationException("Missing authenticated access token."),
            context.ProjectId ?? throw new InvalidOperationException("Missing project context."),
            context.PlayerId ?? throw new InvalidOperationException("Missing player context."),
            body);
    }

    private async Task<(string? value, string? writeLock)> LoadCustomItemAsync(IExecutionContext context, IGameApiClient apiClient, string key)
    {
        var response = await apiClient.CloudSaveData.GetCustomItemsAsync(
            context,
            context.AccessToken ?? throw new InvalidOperationException("Missing authenticated access token."),
            context.ProjectId ?? throw new InvalidOperationException("Missing project context."),
            BoardCustomId,
            new List<string> { key });
        if (response.Data.Results.Count == 0)
        {
            return (null, null);
        }

        var item = response.Data.Results[0];
        return (item.Value?.ToString(), item.WriteLock);
    }

    private async Task SaveCustomItemAsync(IExecutionContext context, IGameApiClient apiClient, string key, string json, string? writeLock)
    {
        var body = new SetItemBody(key, json);
        if (writeLock != null)
        {
            body.WriteLock = writeLock;
        }

        await apiClient.CloudSaveData.SetCustomItemAsync(
            context,
            context.ServiceToken ?? throw new InvalidOperationException("Missing service token."),
            context.ProjectId ?? throw new InvalidOperationException("Missing project context."),
            BoardCustomId,
            body);
    }

    private static string ClassifyStorageError(Exception exception)
    {
        string text = exception.GetType().Name + " " + exception.Message;
        return text.IndexOf("409", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Conflict", StringComparison.OrdinalIgnoreCase) >= 0
            ? CC10Errors.Conflict
            : CC10Errors.StorageUnavailable;
    }
}
