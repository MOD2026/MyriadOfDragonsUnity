using System;
using Newtonsoft.Json;

namespace MyriadOfDragons.CloudCode.DailyLogin;

public static class DailyLoginErrorCodes
{
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string AlreadyClaimed = "ALREADY_CLAIMED";
    public const string Conflict = "CONFLICT";
    public const string Disabled = "DISABLED";
    public const string Offline = "OFFLINE";
    public const string StorageUnavailable = "STORAGE_UNAVAILABLE";
}
public static class DailyLoginCycle
{
    public const int Days = 7;
    public static int DayOfCycle(string serverDayKey)
    {
        var day = DateTime.ParseExact(serverDayKey, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);
        return (int)((day.Date - new DateTime(1970, 1, 1)).TotalDays % Days) + 1;
    }
}

public sealed class DailyLoginClaimRequest
{
    [JsonProperty("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonProperty("expectedStateVersion")]
    public long ExpectedStateVersion { get; set; }
}

public sealed class DailyLoginClaimResult
{
    [JsonProperty("success")]
    public bool Success { get; set; }

    [JsonProperty("replayed")]
    public bool Replayed { get; set; }

    [JsonProperty("serverUtcMs")]
    public long ServerUtcMs { get; set; }

    [JsonProperty("serverDayKey")]
    public string ServerDayKey { get; set; } = string.Empty;

    [JsonProperty("dayOfCycle")]
    public int DayOfCycle { get; set; }

    [JsonProperty("stateVersion")]
    public long StateVersion { get; set; }

    [JsonProperty("receiptId")]
    public string? ReceiptId { get; set; }

    [JsonProperty("errorCode")]
    public string? ErrorCode { get; set; }
}

public sealed class DailyLoginServerUtcResult
{
    [JsonProperty("success")]
    public bool Success { get; set; }

    [JsonProperty("serverUtcMs")]
    public long ServerUtcMs { get; set; }

    [JsonProperty("serverDayKey")]
    public string ServerDayKey { get; set; } = string.Empty;

    [JsonProperty("dayOfCycle")]
    public int DayOfCycle { get; set; }

    [JsonProperty("errorCode")]
    public string? ErrorCode { get; set; }
}

public interface IDailyLoginClock
{
    long UtcNowMs { get; }
}

public sealed class SystemDailyLoginClock : IDailyLoginClock
{
    public long UtcNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

public interface IDailyLoginAuthorityStore
{
    System.Threading.Tasks.Task<DailyLoginClaimResult> ClaimAsync(
        Unity.Services.CloudCode.Core.IExecutionContext context,
        Unity.Services.CloudCode.Apis.IGameApiClient apiClient,
        DailyLoginClaimRequest request,
        long serverUtcMs,
        string serverDayKey);
}

public sealed class UnavailableDailyLoginAuthorityStore : IDailyLoginAuthorityStore
{
    public System.Threading.Tasks.Task<DailyLoginClaimResult> ClaimAsync(
        Unity.Services.CloudCode.Core.IExecutionContext context,
        Unity.Services.CloudCode.Apis.IGameApiClient apiClient,
        DailyLoginClaimRequest request,
        long serverUtcMs,
        string serverDayKey)
    {
        return System.Threading.Tasks.Task.FromResult(new DailyLoginClaimResult
        {
            Success = false,
            ServerUtcMs = serverUtcMs,
            ServerDayKey = serverDayKey,
            ErrorCode = DailyLoginErrorCodes.StorageUnavailable
        });
    }
}
