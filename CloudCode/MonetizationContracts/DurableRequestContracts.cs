using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MyriadOfDragons.CloudCode.Monetization;

/// <summary>Stable failure vocabulary that clients may safely map to loading/error UI.</summary>
public enum MonetizationErrorReason
{
    None,
    AuthenticationRequired,
    InvalidRequest,
    RequestConflict,
    CasConflict,
    StorageUnavailable,
    CapabilityUnavailable,
}

public sealed class MonetizationErrorDto
{
    [JsonProperty("reason")]
    [JsonConverter(typeof(StringEnumConverter))]
    public MonetizationErrorReason Reason { get; init; }
    [JsonProperty("code")]
    public string Code { get; init; } = string.Empty;
    [JsonProperty("retryable")]
    public bool Retryable { get; init; }
}

/// <summary>Durable record used to replay the exact committed response for a requestId.</summary>
public sealed class DurableRequestRecord
{
    public string AccountId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string Capability { get; init; } = string.Empty;
    public string ReceiptId { get; init; } = string.Empty;
    public long SettledUtcMs { get; init; }
    public string SerializedResponse { get; init; } = string.Empty;
}

public interface IDurableRequestReplayStore
{
    Task<DurableRequestRecord?> FindAsync(string accountId, string capability, string requestId, CancellationToken cancellationToken);
    Task<bool> ReserveAsync(string accountId, string capability, string requestId, CancellationToken cancellationToken);
    Task SaveReceiptAsync(DurableRequestRecord record, CancellationToken cancellationToken);
}

/// <summary>Common CAS boundary. Implementations must leave state unchanged when the expected version mismatches.</summary>
public interface IVersionedStateStore
{
    Task<MonetizationResult<long>> GetVersionAsync(string accountId, string stateName, CancellationToken cancellationToken);
    Task<MonetizationResult<long>> CompareAndSwapVersionAsync(string accountId, string stateName, long expectedVersion, CancellationToken cancellationToken);
}
