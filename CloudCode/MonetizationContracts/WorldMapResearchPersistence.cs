using System;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

/// <summary>
/// Persistence boundary required before World Map placement can be deployed. Implementations must
/// bind every read and write to the authenticated account and atomically persist the receipt with
/// the occupancy mutation. This package intentionally supplies no in-memory or fake implementation.
/// </summary>
public interface IWorldMapPlacementStore
{
    Task<WorldMapLocationDto?> InspectAsync(string accountId, string locationId, CancellationToken cancellationToken);
    Task<WorldMapPlacementReceiptDto?> FindReceiptAsync(string accountId, string requestId, CancellationToken cancellationToken);
    Task<MonetizationResult<WorldMapPlacementResultDto>> CommitAsync(string accountId, WorldMapPlacementRequest request, CancellationToken cancellationToken);
}

/// <summary>Persistence boundary required before Academy Research can be deployed.</summary>
public interface IAcademyResearchStore
{
    Task<ResearchStateDto?> GetStateAsync(string accountId, CancellationToken cancellationToken);
    Task<ResearchActionReceiptDto?> FindReceiptAsync(string accountId, string requestId, CancellationToken cancellationToken);
    Task<MonetizationResult<ResearchActionResultDto>> CommitAsync(string accountId, ResearchCommitRequest request, CancellationToken cancellationToken);
}

public static class WorldMapResearchRequestValidation
{
    public static MonetizationResult<T> ValidateAccount<T>(string authenticatedAccountId)
    {
        return string.IsNullOrWhiteSpace(authenticatedAccountId)
            ? new MonetizationResult<T> { State = MonetizationResultState.Invalid, ErrorCode = "AUTHENTICATION_REQUIRED" }
            : new MonetizationResult<T> { State = MonetizationResultState.Success };
    }

    public static MonetizationResult<WorldMapPlacementResultDto> ValidatePlacement(string authenticatedAccountId, WorldMapPlacementRequest? request)
    {
        var account = ValidateAccount<WorldMapPlacementResultDto>(authenticatedAccountId);
        if (account.State != MonetizationResultState.Success) return account;
        if (request == null || string.IsNullOrWhiteSpace(request.AccountId) || request.AccountId != authenticatedAccountId)
            return Invalid<WorldMapPlacementResultDto>("ACCOUNT_BINDING_REQUIRED");
        if (string.IsNullOrWhiteSpace(request.LocationId) || string.IsNullOrWhiteSpace(request.ChunkId)
            || string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.ExpectedMapVersion)
            || request.ExpectedOccupancyVersion < 0)
            return Invalid<WorldMapPlacementResultDto>("INVALID_REQUEST");
        return new MonetizationResult<WorldMapPlacementResultDto> { State = MonetizationResultState.Success };
    }

    public static MonetizationResult<ResearchActionResultDto> ValidateResearch(string authenticatedAccountId, ResearchCommitRequest? request)
    {
        var account = ValidateAccount<ResearchActionResultDto>(authenticatedAccountId);
        if (account.State != MonetizationResultState.Success) return account;
        if (request == null || string.IsNullOrWhiteSpace(request.AccountId) || request.AccountId != authenticatedAccountId)
            return Invalid<ResearchActionResultDto>("ACCOUNT_BINDING_REQUIRED");
        if (string.IsNullOrWhiteSpace(request.OptionId) || string.IsNullOrWhiteSpace(request.RequestId)
            || string.IsNullOrWhiteSpace(request.ExpectedResearchVersion) || request.ExpectedStateVersion < 0)
            return Invalid<ResearchActionResultDto>("INVALID_REQUEST");
        return new MonetizationResult<ResearchActionResultDto> { State = MonetizationResultState.Success };
    }

    private static MonetizationResult<T> Invalid<T>(string errorCode) => new()
    {
        State = MonetizationResultState.Invalid,
        ErrorCode = errorCode,
    };
}
