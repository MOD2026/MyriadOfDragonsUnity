using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

/// <summary>Authenticated, server-derived execution metadata shared by all future authorities.</summary>
public sealed class ServerAuthorityContext
{
    public string AccountId { get; init; } = string.Empty;
    public long ServerUtcMs { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class RequestReplayKey
{
    public string AccountId { get; init; } = string.Empty;
    public string Namespace { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string PayloadHash { get; init; } = string.Empty;
}

public sealed class ReceiptReplayRecord
{
    public RequestReplayKey Key { get; init; } = new();
    public string ReceiptId { get; init; } = string.Empty;
    public long SettledUtcMs { get; init; }
    public string SerializedResponse { get; init; } = string.Empty;
}

/// <summary>Implementations must atomically reserve a key and persist its final receipt.</summary>
public interface IRequestReceiptLedger
{
    Task<MonetizationResult<ReceiptReplayRecord>> FindAsync(RequestReplayKey key, CancellationToken cancellationToken);
    Task<MonetizationResult<bool>> ReserveAsync(RequestReplayKey key, CancellationToken cancellationToken);
    Task<MonetizationResult<bool>> CommitAsync(ReceiptReplayRecord receipt, CancellationToken cancellationToken);
}

/// <summary>CAS contract. A failed compare must not mutate state.</summary>
public interface IStateVersionStore
{
    Task<MonetizationResult<long>> ReadVersionAsync(string accountId, string stateName, CancellationToken cancellationToken);
    Task<MonetizationResult<long>> CompareAndSwapAsync(string accountId, string stateName, long expectedVersion, CancellationToken cancellationToken);
}

/// <summary>Operation boundary requiring rollback or resumable reconciliation on storage failure.</summary>
public interface IRollbackSafeOperation<in TRequest, TResponse>
{
    Task<MonetizationResult<TResponse>> ExecuteAsync(ServerAuthorityContext context, TRequest request, CancellationToken cancellationToken);
}

public enum BetaDependencyState { Unavailable }
public enum BetaAuthorityAssignmentState { FormallyAssignedPendingProductionSchema }

public sealed class BetaDependencyStatusDto
{
    public string CapabilityId { get; init; } = string.Empty;
    public BetaDependencyState State { get; init; }
    public BetaAuthorityAssignmentState AssignmentState { get; init; }
    public string AuthoritativeOwner { get; init; } = string.Empty;
    public string MissingDependency { get; init; } = string.Empty;
    public string RequiredCasBoundary { get; init; } = string.Empty;
    public string ProductionPersistenceSchema { get; init; } = "UNASSIGNED_NOT_PROVIDED";
    public string ReceiptFormat { get; init; } = "UNASSIGNED_NOT_PROVIDED";
    public string FailureStateContract { get; init; } = "Unavailable|Conflict|StorageUnavailable|Invalid";
}

/// <summary>Deterministic status catalog; this is not runtime capability configuration.</summary>
public static class BetaDependencyStatusCatalog
{
    public static IReadOnlyList<BetaDependencyStatusDto> Current { get; } = new[]
    {
        new BetaDependencyStatusDto { CapabilityId = "gold_settlement", State = BetaDependencyState.Unavailable, AssignmentState = BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema, AuthoritativeOwner = "BE + Economy + Platform/SRE", MissingDependency = "Approved server Gold ledger schema and Save-side balance bridge", RequiredCasBoundary = "account + UTC-day ledger version" },
        new BetaDependencyStatusDto { CapabilityId = "card_progression_persistence", State = BetaDependencyState.Unavailable, AssignmentState = BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema, AuthoritativeOwner = "Collection/Save + BE adapter", MissingDependency = "Approved CardProgressionRecord adapter and authoritative persistence store", RequiredCasBoundary = "account + card progression record version" },
        new BetaDependencyStatusDto { CapabilityId = "tavern", State = BetaDependencyState.Unavailable, AssignmentState = BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema, AuthoritativeOwner = "BE Frontier + Product/Economy", MissingDependency = "Approved Tavern level 1-10 table and separate Tavern persistence implementation", RequiredCasBoundary = "account + project/state version" },
        new BetaDependencyStatusDto { CapabilityId = "academy_research", State = BetaDependencyState.Unavailable, AssignmentState = BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema, AuthoritativeOwner = "BE Frontier + MS", MissingDependency = "Approved research catalog/effect source and production persistence authority", RequiredCasBoundary = "account + research/state version" },
        new BetaDependencyStatusDto { CapabilityId = "world_map_placement", State = BetaDependencyState.Unavailable, AssignmentState = BetaAuthorityAssignmentState.FormallyAssignedPendingProductionSchema, AuthoritativeOwner = "BE Frontier", MissingDependency = "Production map catalog/occupancy source and staging deployment configuration", RequiredCasBoundary = "account + mapVersion + occupancyVersion" },
    };
}
