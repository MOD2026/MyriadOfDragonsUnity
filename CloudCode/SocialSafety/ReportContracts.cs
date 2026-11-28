using System;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.SocialSafety;

public enum ReportReason
{
    Harassment,
    HateSpeech,
    Spam,
    Inappropriate,
    Other,
}

public sealed class ReportMessageRequest
{
    public string ReportedAccountRef { get; set; } = string.Empty;
    public string? MessageRef { get; set; }
    public string? Note { get; set; }
    public ReportReason Reason { get; set; }
    public string ClientRequestId { get; set; } = string.Empty;
}

public sealed class ReportResult
{
    public bool Success { get; set; }
    public string? ErrorCode { get; set; }
    public string? ClientRequestId { get; set; }
    public string? ReceiptId { get; set; }
    public long ServerUtcMs { get; set; }
    public bool AutomaticPenaltyApplied { get; set; }
}

public interface ISocialReportStore
{
    Task<ReportResult> SubmitAsync(IExecutionContext context, IGameApiClient apiClient, ReportMessageRequest request, long serverUtcMs);
}

public sealed class UnavailableSocialReportStore : ISocialReportStore
{
    public Task<ReportResult> SubmitAsync(IExecutionContext context, IGameApiClient apiClient, ReportMessageRequest request, long serverUtcMs) =>
        Task.FromResult(new ReportResult { ErrorCode = "STORAGE_UNAVAILABLE", ClientRequestId = request?.ClientRequestId, ServerUtcMs = serverUtcMs, AutomaticPenaltyApplied = false });
}

public sealed class SocialReportOperations
{
    private readonly ISocialReportStore _store;
    private readonly ISocialSafetyClock _clock;

    public SocialReportOperations(ISocialReportStore store, ISocialSafetyClock clock)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public Task<ReportResult> SubmitAsync(IExecutionContext context, IGameApiClient apiClient, ReportMessageRequest request)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Task.FromResult(Failure("AUTHENTICATION_REQUIRED", request?.ClientRequestId));
        if (request == null || string.IsNullOrWhiteSpace(request.ReportedAccountRef) || string.IsNullOrWhiteSpace(request.ClientRequestId) || !Enum.IsDefined(typeof(ReportReason), request.Reason)) return Task.FromResult(Failure("INVALID_REQUEST", request?.ClientRequestId));
        request.ReportedAccountRef = request.ReportedAccountRef.Trim();
        request.MessageRef = string.IsNullOrWhiteSpace(request.MessageRef) ? null : request.MessageRef.Trim();
        request.ClientRequestId = request.ClientRequestId.Trim();
        if (string.Equals(context.PlayerId, request.ReportedAccountRef, StringComparison.Ordinal)) return Task.FromResult(Failure("SELF_TARGET_NOT_ALLOWED", request.ClientRequestId));
        return _store.SubmitAsync(context, apiClient, request, _clock.UtcNowMs);
    }

    private static ReportResult Failure(string error, string? requestId) => new() { ErrorCode = error, ClientRequestId = requestId, AutomaticPenaltyApplied = false, ServerUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
}
