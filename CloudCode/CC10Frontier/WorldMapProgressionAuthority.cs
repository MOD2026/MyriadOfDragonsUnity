namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>Read-only player progression required by the World Map march queue. No client value is accepted.</summary>
public sealed class WorldMapProgressionSnapshot
{
    public int BarracksLevel { get; set; }
    public int FrontierLogisticsTier { get; set; }
    public int VipTier { get; set; }
    public long StateVersion { get; set; }
    public long ServerUtcMs { get; set; }
}

public interface IReadOnlyWorldMapProgressionAuthority
{
    Task<WorldMapProgressionSnapshot?> ReadAsync(string playerId, CancellationToken cancellationToken = default);
}

/// <summary>Default until the authoritative Empire/Academy/VIP player-state gateway is deployed.</summary>
public sealed class UnavailableWorldMapProgressionAuthority : IReadOnlyWorldMapProgressionAuthority
{
    public Task<WorldMapProgressionSnapshot?> ReadAsync(string playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult<WorldMapProgressionSnapshot?>(null);
}
