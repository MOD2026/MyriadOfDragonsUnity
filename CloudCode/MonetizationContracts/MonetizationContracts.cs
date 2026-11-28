using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum MonetizationResultState { Success, Empty, Unavailable, Invalid, Conflict, Replay, Disabled, Expired, Refunded, StorageUnavailable }

public sealed class MonetizationResult<T>
{
    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public MonetizationResultState State { get; init; }
    [JsonProperty("errorCode", NullValueHandling = NullValueHandling.Ignore)]
    public string? ErrorCode { get; init; }
    [JsonProperty("unavailableReason", NullValueHandling = NullValueHandling.Ignore)]
    public string? UnavailableReason { get; init; }
    [JsonProperty("error", NullValueHandling = NullValueHandling.Ignore)]
    public MonetizationErrorDto? Error { get; init; }
    [JsonProperty("data", NullValueHandling = NullValueHandling.Ignore)]
    public T? Data { get; init; }

    public static MonetizationResult<T> Unavailable(string reason) => new()
    {
        State = MonetizationResultState.Unavailable,
        ErrorCode = "CAPABILITY_UNAVAILABLE",
        UnavailableReason = reason,
        Error = new MonetizationErrorDto
        {
            Reason = MonetizationErrorReason.CapabilityUnavailable,
            Code = reason,
            Retryable = false,
        },
    };

    public static MonetizationResult<T> Invalid(string code) => Failure(MonetizationResultState.Invalid, MonetizationErrorReason.InvalidRequest, code, false);
    public static MonetizationResult<T> Conflict(string code = "CAS_CONFLICT") => Failure(MonetizationResultState.Conflict, MonetizationErrorReason.CasConflict, code, true);
    public static MonetizationResult<T> StorageUnavailable(string code = "STORAGE_UNAVAILABLE") => Failure(MonetizationResultState.StorageUnavailable, MonetizationErrorReason.StorageUnavailable, code, true);
    public static MonetizationResult<T> Replay(T data) => new() { State = MonetizationResultState.Replay, Data = data };
    public static MonetizationResult<T> Disabled(string code = "DISABLED") => Failure(MonetizationResultState.Disabled, MonetizationErrorReason.CapabilityUnavailable, code, false);

    private static MonetizationResult<T> Failure(MonetizationResultState state, MonetizationErrorReason reason, string code, bool retryable) => new()
    {
        State = state,
        ErrorCode = code,
        Error = new MonetizationErrorDto { Reason = reason, Code = code, Retryable = retryable },
    };
}

public sealed class OfferWindowDto
{
    public string OfferId { get; init; } = string.Empty;
    public string WindowId { get; init; } = string.Empty;
    public string Cadence { get; init; } = string.Empty;
    public long StartUtcMs { get; init; }
    public long EndUtcMs { get; init; }
    public string TimeZoneId { get; init; } = "UTC";
    public bool Enabled { get; init; }
}

public sealed class LimitedOfferDto
{
    public string OfferId { get; init; } = string.Empty;
    public string WindowId { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public long PriceMinorUnits { get; init; }
    public IReadOnlyList<string> ProductIds { get; init; } = Array.Empty<string>();
    public int PurchaseLimit { get; init; }
    public OfferWindowDto? Window { get; init; }
}

public sealed class LimitedOfferPurchaseRequest
{
    public string OfferId { get; init; } = string.Empty;
    public string WindowId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
}

public sealed class LimitedOfferReceiptDto
{
    public string ReceiptId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string OfferId { get; init; } = string.Empty;
    public string WindowId { get; init; } = string.Empty;
    public long SettledUtcMs { get; init; }
    public bool Replayed { get; init; }
}

public sealed class MusterSettlementRequest
{
    public string OfferId { get; init; } = "offer_weekly_muster_chest";
    public string WindowId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
}

public sealed class MusterSettlementDto
{
    public LimitedOfferReceiptDto Receipt { get; init; } = new();
    public IReadOnlyList<PackDrawDto> Draws { get; init; } = Array.Empty<PackDrawDto>();
}

public sealed class PackDrawDto
{
    public string CardInstanceId { get; init; } = string.Empty;
    public string CardDefinitionId { get; init; } = string.Empty;
    public int Rarity { get; init; }
    public string DrawKind { get; init; } = string.Empty;
    public bool PityForced { get; init; }
    public bool FloorRerolled { get; init; }
}

public sealed class GemTopupVerificationRequest
{
    public string Platform { get; init; } = string.Empty;
    public string PlatformProductId { get; init; } = string.Empty;
    public string PlatformTransactionId { get; init; } = string.Empty;
    public string SignedReceipt { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
}

public sealed class GemGrantReceiptDto
{
    public string ReceiptId { get; init; } = string.Empty;
    public string PlatformTransactionId { get; init; } = string.Empty;
    public long GemsGranted { get; init; }
    public long SettledUtcMs { get; init; }
    public bool Replayed { get; init; }
}

public sealed class RefundReconciliationRequest
{
    public string Platform { get; init; } = string.Empty;
    public string PlatformTransactionId { get; init; } = string.Empty;
    public string ProviderRefundId { get; init; } = string.Empty;
    public long ObservedUtcMs { get; init; }
}

public sealed class RefundStateDto
{
    public string PlatformTransactionId { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public long ChangedUtcMs { get; init; }
    public string? CompensatingLedgerEntryId { get; init; }
}

public sealed class CardInstanceDto
{
    public string CardInstanceId { get; init; } = string.Empty;
    public string CardDefinitionId { get; init; } = string.Empty;
    public string OwnerAccountId { get; init; } = string.Empty;
    public int CopyCount { get; init; }
    public bool Consumed { get; init; }
    public string ProvenanceReceiptId { get; init; } = string.Empty;
}

public sealed class DuplicateReservationRequest
{
    public string RequestId { get; init; } = string.Empty;
    public IReadOnlyList<string> CardInstanceIds { get; init; } = Array.Empty<string>();
    public long ExpectedStateVersion { get; init; }
}

public sealed class DuplicateReservationDto
{
    public string ReservationId { get; init; } = string.Empty;
    public IReadOnlyList<string> CardInstanceIds { get; init; } = Array.Empty<string>();
    public long ExpiresUtcMs { get; init; }
}

public sealed class EvolutionLedgerEntryDto
{
    public string EntryId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string CardInstanceId { get; init; } = string.Empty;
    public long PermitsDelta { get; init; }
    public IReadOnlyDictionary<string, long> MaterialDeltas { get; init; } = new Dictionary<string, long>();
    public string Reason { get; init; } = string.Empty;
    public long CreatedUtcMs { get; init; }
}

public sealed class StaminaWindowDto
{
    public string WindowId { get; init; } = string.Empty;
    public long StartUtcMs { get; init; }
    public long EndUtcMs { get; init; }
    public int PurchaseIndex { get; init; }
    public int PurchaseLimit { get; init; }
    public bool LimitReached { get; init; }
}

public sealed class StaminaReceiptDto
{
    public string ReceiptId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string SkuId { get; init; } = string.Empty;
    public int GemsSpent { get; init; }
    public int StaminaGranted { get; init; }
    public long SettledUtcMs { get; init; }
    public bool Replayed { get; init; }
}

public sealed class ConstructionSpeedUpRequest
{
    public string ProjectId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public string ProductId { get; init; } = string.Empty;
}

public sealed class ConstructionSpeedUpDto
{
    public bool Enabled { get; init; }
    public string State { get; init; } = "DISABLED_PENDING_APPROVAL";
    public string? ReceiptId { get; init; }
}

public interface IOfferAuthority
{
    Task<MonetizationResult<IReadOnlyList<LimitedOfferDto>>> GetOffersAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<LimitedOfferReceiptDto>> PurchaseAsync(string accountId, LimitedOfferPurchaseRequest request, CancellationToken cancellationToken);
}

public interface IMusterSettlementAuthority
{
    Task<MonetizationResult<MusterSettlementDto>> SettleAsync(string accountId, MusterSettlementRequest request, CancellationToken cancellationToken);
}

public interface IGemTopupAuthority
{
    Task<MonetizationResult<GemGrantReceiptDto>> VerifyAndGrantAsync(string accountId, GemTopupVerificationRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<RefundStateDto>> ReconcileRefundAsync(string accountId, RefundReconciliationRequest request, CancellationToken cancellationToken);
}

public interface ICardOwnershipAuthority
{
    Task<MonetizationResult<IReadOnlyList<CardInstanceDto>>> GetOwnedInstancesAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<DuplicateReservationDto>> ReserveDuplicatesAsync(string accountId, DuplicateReservationRequest request, CancellationToken cancellationToken);
}

public interface IEvolutionLedgerAuthority
{
    Task<MonetizationResult<EvolutionLedgerEntryDto>> AppendAsync(string accountId, EvolutionLedgerEntryDto entry, CancellationToken cancellationToken);
}

public interface IStaminaAuthority
{
    Task<MonetizationResult<StaminaWindowDto>> GetWindowAsync(string accountId, CancellationToken cancellationToken);
    Task<MonetizationResult<StaminaReceiptDto>> PurchaseAsync(string accountId, string skuId, string requestId, long expectedStateVersion, CancellationToken cancellationToken);
}

public interface IConstructionSpeedUpAuthority
{
    Task<MonetizationResult<ConstructionSpeedUpDto>> RequestAsync(string accountId, ConstructionSpeedUpRequest request, CancellationToken cancellationToken);
}

/// <summary>Safe default until each authority is implemented and approved. Never returns success.</summary>
public sealed partial class UnavailableMonetizationAuthority : IOfferAuthority, IMusterSettlementAuthority, IGemTopupAuthority,
    ICardOwnershipAuthority, IEvolutionLedgerAuthority, IStaminaAuthority, IConstructionSpeedUpAuthority, ITavernAuthority
{
    private static MonetizationResult<T> Missing<T>(string capability) => MonetizationResult<T>.Unavailable(capability);

    public Task<MonetizationResult<IReadOnlyList<LimitedOfferDto>>> GetOffersAsync(string accountId, CancellationToken cancellationToken) => Task.FromResult(Missing<IReadOnlyList<LimitedOfferDto>>("trusted_offer_catalog"));
    public Task<MonetizationResult<LimitedOfferReceiptDto>> PurchaseAsync(string accountId, LimitedOfferPurchaseRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<LimitedOfferReceiptDto>("durable_limited_offer_settlement"));
    public Task<MonetizationResult<MusterSettlementDto>> SettleAsync(string accountId, MusterSettlementRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<MusterSettlementDto>("atomic_muster_settlement"));
    public Task<MonetizationResult<GemGrantReceiptDto>> VerifyAndGrantAsync(string accountId, GemTopupVerificationRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<GemGrantReceiptDto>("platform_receipt_verification"));
    public Task<MonetizationResult<RefundStateDto>> ReconcileRefundAsync(string accountId, RefundReconciliationRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<RefundStateDto>("refund_reconciliation"));
    public Task<MonetizationResult<IReadOnlyList<CardInstanceDto>>> GetOwnedInstancesAsync(string accountId, CancellationToken cancellationToken) => Task.FromResult(Missing<IReadOnlyList<CardInstanceDto>>("card_instance_ledger"));
    public Task<MonetizationResult<DuplicateReservationDto>> ReserveDuplicatesAsync(string accountId, DuplicateReservationRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<DuplicateReservationDto>("duplicate_reservation"));
    public Task<MonetizationResult<EvolutionLedgerEntryDto>> AppendAsync(string accountId, EvolutionLedgerEntryDto entry, CancellationToken cancellationToken) => Task.FromResult(Missing<EvolutionLedgerEntryDto>("evolution_permit_material_ledger"));
    public Task<MonetizationResult<StaminaWindowDto>> GetWindowAsync(string accountId, CancellationToken cancellationToken) => Task.FromResult(Missing<StaminaWindowDto>("durable_stamina_window"));
    public Task<MonetizationResult<StaminaReceiptDto>> PurchaseAsync(string accountId, string skuId, string requestId, long expectedStateVersion, CancellationToken cancellationToken) => Task.FromResult(Missing<StaminaReceiptDto>("durable_stamina_settlement"));
    public Task<MonetizationResult<ConstructionSpeedUpDto>> RequestAsync(string accountId, ConstructionSpeedUpRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<ConstructionSpeedUpDto>("construction_speed_up_disabled_pending_approval"));
    public Task<MonetizationResult<IReadOnlyList<TavernProjectRowDto>>> GetTavernProjectsAsync(string accountId, CancellationToken cancellationToken) => Task.FromResult(Missing<IReadOnlyList<TavernProjectRowDto>>("tavern_row_configuration"));
    public Task<MonetizationResult<TavernProjectResultDto>> StartTavernProjectAsync(TavernProjectRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<TavernProjectResultDto>("tavern_persistence_gateway"));
    public Task<MonetizationResult<TavernProjectResultDto>> CollectTavernProjectAsync(TavernCollectRequest request, CancellationToken cancellationToken) => Task.FromResult(Missing<TavernProjectResultDto>("tavern_persistence_gateway"));
}
