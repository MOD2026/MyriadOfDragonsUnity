using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

public sealed class TavernStateDto
{
    public string AccountId { get; init; } = string.Empty;
    public IReadOnlyList<TavernProjectRowDto> Projects { get; init; } = Array.Empty<TavernProjectRowDto>();
    public long StateVersion { get; init; }
    public long ServerUtcMs { get; init; }
    public long DisableGeneration { get; init; }
}

public interface ITavernRowConfigurationProvider
{
    Task<MonetizationResult<IReadOnlyList<TavernProjectRowDto>>> GetApprovedRowsAsync(CancellationToken cancellationToken);
}

/// <summary>Persistence owner supplies the schema and atomic CAS/receipt implementation.</summary>
public interface ITavernStateStore
{
    Task<MonetizationResult<TavernStateDto>> LoadAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<TavernStateDto>> CompareAndSwapAsync(string accountId, TavernStateDto expected, TavernStateDto replacement, CancellationToken cancellationToken);
}

/// <summary>Rows are accepted only when the complete approved 1-10 table is supplied.</summary>
public static class TavernConfigurationValidator
{
    public static MonetizationResult<IReadOnlyList<TavernProjectRowDto>> Validate(IReadOnlyList<TavernProjectRowDto>? rows)
    {
        if (rows == null || rows.Count == 0)
            return MonetizationResult<IReadOnlyList<TavernProjectRowDto>>.Unavailable("TAVERN_CONFIGURATION_UNAVAILABLE");

        var levels = rows.Where(row => row != null).Select(row => row.TargetLevel).ToArray();
        if (levels.Length != 10 || levels.Distinct().Count() != 10 || levels.Any(level => level < 1 || level > 10))
            return MonetizationResult<IReadOnlyList<TavernProjectRowDto>>.Invalid("TAVERN_CONFIGURATION_INCOMPLETE");

        if (rows.Any(row => string.IsNullOrWhiteSpace(row.ProjectId)
            || string.IsNullOrWhiteSpace(row.BuildingId)
            || row.GoldCost < 0
            || row.MaterialsCost < 0
            || row.DurationSeconds < 0))
            return MonetizationResult<IReadOnlyList<TavernProjectRowDto>>.Invalid("TAVERN_CONFIGURATION_INCOMPLETE");

        return new MonetizationResult<IReadOnlyList<TavernProjectRowDto>>
        {
            State = MonetizationResultState.Success,
            Data = rows,
        };
    }
}

/// <summary>Explicit deployment injection point. The default Frontier module supplies an unavailable authority.</summary>
public sealed class TavernDeploymentConfiguration
{
    public ITavernRowConfigurationProvider? RowProvider { get; init; }
    public ITavernStateStore? StateStore { get; init; }
    public bool IsComplete => RowProvider != null && StateStore != null;
}

