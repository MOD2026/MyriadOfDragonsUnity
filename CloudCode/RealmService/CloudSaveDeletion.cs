namespace MyriadOfDragons.CloudCode.RealmService;

public interface ICloudSaveDeletionAdapter
{
    Task<bool> DeletePlayerDataAsync(string accountId, CancellationToken cancellationToken = default);
}

public sealed class UnavailableCloudSaveDeletionAdapter : ICloudSaveDeletionAdapter
{
    public Task<bool> DeletePlayerDataAsync(string accountId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
