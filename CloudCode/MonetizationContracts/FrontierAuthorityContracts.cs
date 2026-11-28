using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum FrontierMutationKind { Place, Relocate }
public enum FrontierAuthorityOutcome { Committed, Replay, Conflict, Occupied, StaleVersion, CooldownActive, Unavailable, StorageFailure, EmergencyDisabled }
public enum FrontierParticipantLockState { Unknown, Available, Held, Expired, Released }

public sealed class FrontierAuthenticatedIdentity
{
    public string AccountId { get; init; } = string.Empty;
    public long ServerUtcMs { get; init; }
}

public sealed class FrontierCatalogSnapshot
{
    public string CatalogVersion { get; init; } = string.Empty;
    public IReadOnlyList<FrontierCatalogLocation> Locations { get; init; } = Array.Empty<FrontierCatalogLocation>();
}

public sealed class FrontierCatalogLocation
{
    public string LocationId { get; init; } = string.Empty;
    public string ChunkId { get; init; } = string.Empty;
    public bool LegalForPlacement { get; init; }
    public string EligibilityState { get; init; } = string.Empty;
}

public sealed class FrontierPlaceRequest
{
    public string AccountId { get; init; } = string.Empty; // claimed value; never authoritative
    public string RequestId { get; init; } = string.Empty;
    public string CatalogVersion { get; init; } = string.Empty;
    public string ExpectedMapVersion { get; init; } = string.Empty;
    public long ExpectedOccupancyVersion { get; init; }
    public string TargetLocationId { get; init; } = string.Empty;
    public string? ParticipantLockId { get; init; }
    public string PayloadHash { get; init; } = string.Empty;
}

public sealed class FrontierRelocateRequest
{
    public string AccountId { get; init; } = string.Empty; // claimed value; never authoritative
    public string RequestId { get; init; } = string.Empty;
    public string CatalogVersion { get; init; } = string.Empty;
    public string ExpectedMapVersion { get; init; } = string.Empty;
    public long ExpectedOccupancyVersion { get; init; }
    public string CurrentLocationId { get; init; } = string.Empty;
    public string TargetLocationId { get; init; } = string.Empty;
    public string? ParticipantLockId { get; init; }
    public string PayloadHash { get; init; } = string.Empty;
}

public sealed class FrontierReceipt
{
    public string AccountId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string ReceiptId { get; init; } = string.Empty;
    public string PayloadHash { get; init; } = string.Empty;
    public FrontierMutationKind Mutation { get; init; }
    public long ServerUtcMs { get; init; }
    public string MapVersion { get; init; } = string.Empty;
    public long OccupancyVersion { get; init; }
    public string? CooldownUntilUtc { get; init; }
}

public sealed class FrontierMutationResponse
{
    public FrontierAuthorityOutcome Outcome { get; init; }
    public string? ErrorCode { get; init; }
    public FrontierReceipt? Receipt { get; init; }
    public string? CatalogVersion { get; init; }
    public string? MapVersion { get; init; }
    public long? OccupancyVersion { get; init; }
    public string? BaseLocationId { get; init; }
    public string? CooldownUntilUtc { get; init; }
    public long? DisableGeneration { get; init; }
}

public sealed class FrontierParticipantLock
{
    public string LockId { get; init; } = string.Empty;
    public string OwnerAccountId { get; init; } = string.Empty;
    public string CargoId { get; init; } = string.Empty;
    public string ArmyId { get; init; } = string.Empty;
    public string FormationId { get; init; } = string.Empty;
    public FrontierParticipantLockState State { get; init; }
    public long ExpiresUtcMs { get; init; }
    public long StateVersion { get; init; }
}

public sealed class FrontierAuthorityConfiguration
{
    public string CatalogSource { get; init; } = string.Empty;
    public string OccupancyStore { get; init; } = string.Empty;
    public string ReceiptStore { get; init; } = string.Empty;
    public string EmergencyControlSource { get; init; } = string.Empty;
    public string? CooldownPolicy { get; init; }
    public string? ReceiptRetentionPolicy { get; init; }
    public bool IsComplete => !string.IsNullOrWhiteSpace(CatalogSource)
        && !string.IsNullOrWhiteSpace(OccupancyStore)
        && !string.IsNullOrWhiteSpace(ReceiptStore)
        && !string.IsNullOrWhiteSpace(EmergencyControlSource)
        && !string.IsNullOrWhiteSpace(CooldownPolicy)
        && !string.IsNullOrWhiteSpace(ReceiptRetentionPolicy);
}

/// <summary>Provider-neutral transaction boundary. Implementations must use one serializable transaction.</summary>
public interface IFrontierAuthority
{
    Task<MonetizationResult<FrontierCatalogSnapshot>> InspectAsync(FrontierAuthenticatedIdentity identity, string locationId, CancellationToken cancellationToken);
    Task<MonetizationResult<FrontierMutationResponse>> PlaceAsync(FrontierAuthenticatedIdentity identity, FrontierPlaceRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<FrontierMutationResponse>> RelocateAsync(FrontierAuthenticatedIdentity identity, FrontierRelocateRequest request, CancellationToken cancellationToken);
}

public static class FrontierAuthorityContractRules
{
    public static string EffectiveAccount(FrontierAuthenticatedIdentity identity) => identity?.AccountId ?? string.Empty;

    public static string? ValidateIdentity(FrontierAuthenticatedIdentity identity, string claimedAccountId)
    {
        if (identity == null || string.IsNullOrWhiteSpace(identity.AccountId)) return "AUTHENTICATION_REQUIRED";
        return !string.IsNullOrWhiteSpace(claimedAccountId) && claimedAccountId != identity.AccountId
            ? "ACCOUNT_BINDING_REQUIRED"
            : null;
    }

    public static string? ValidatePlace(FrontierAuthenticatedIdentity identity, FrontierPlaceRequest? request)
    {
        var identityError = request == null ? "INVALID_REQUEST" : ValidateIdentity(identity, request.AccountId);
        if (identityError != null) return identityError;
        return string.IsNullOrWhiteSpace(request!.RequestId) || string.IsNullOrWhiteSpace(request.CatalogVersion)
            || string.IsNullOrWhiteSpace(request.ExpectedMapVersion) || request.ExpectedOccupancyVersion < 0
            || string.IsNullOrWhiteSpace(request.TargetLocationId) || string.IsNullOrWhiteSpace(request.PayloadHash)
            ? "INVALID_REQUEST" : null;
    }

    public static string? ValidateRelocate(FrontierAuthenticatedIdentity identity, FrontierRelocateRequest? request)
    {
        var identityError = request == null ? "INVALID_REQUEST" : ValidateIdentity(identity, request.AccountId);
        if (identityError != null) return identityError;
        return string.IsNullOrWhiteSpace(request!.RequestId) || string.IsNullOrWhiteSpace(request.CatalogVersion)
            || string.IsNullOrWhiteSpace(request.ExpectedMapVersion) || request.ExpectedOccupancyVersion < 0
            || string.IsNullOrWhiteSpace(request.CurrentLocationId) || string.IsNullOrWhiteSpace(request.TargetLocationId)
            || request.CurrentLocationId == request.TargetLocationId || string.IsNullOrWhiteSpace(request.PayloadHash)
            ? "INVALID_REQUEST" : null;
    }

    public static bool IsReplayCompatible(FrontierReceipt receipt, string accountId, string payloadHash)
        => receipt.AccountId == accountId && receipt.PayloadHash == payloadHash;
}
