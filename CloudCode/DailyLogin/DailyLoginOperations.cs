using System;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.DailyLogin;

public sealed class DailyLoginOperations
{
    private readonly IDailyLoginAuthorityStore _store;
    private readonly IDailyLoginClock _clock;

    public DailyLoginOperations(IDailyLoginAuthorityStore store, IDailyLoginClock clock)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public DailyLoginServerUtcResult GetServerUtc(IExecutionContext context)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
            return new DailyLoginServerUtcResult { ErrorCode = DailyLoginErrorCodes.AuthenticationRequired };

        long now = _clock.UtcNowMs;
        return new DailyLoginServerUtcResult
        {
            Success = true,
            ServerUtcMs = now,
            ServerDayKey = DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime.ToString("yyyy-MM-dd"),
            DayOfCycle = DailyLoginCycle.DayOfCycle(DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime.ToString("yyyy-MM-dd"))
        };
    }

    public async Task<DailyLoginClaimResult> ClaimAsync(IExecutionContext context, IGameApiClient apiClient, DailyLoginClaimRequest request)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
            return Failure(DailyLoginErrorCodes.AuthenticationRequired);
        if (request == null || string.IsNullOrWhiteSpace(request.RequestId) || request.ExpectedStateVersion < 0)
            return Failure(DailyLoginErrorCodes.InvalidRequest);

        long now = _clock.UtcNowMs;
        string dayKey = DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime.ToString("yyyy-MM-dd");
        var result = await _store.ClaimAsync(context, apiClient, request, now, dayKey);
        result.DayOfCycle = DailyLoginCycle.DayOfCycle(dayKey);
        return result;
    }

    private static DailyLoginClaimResult Failure(string errorCode) => new()
    {
        Success = false,
        ErrorCode = errorCode
    };
}

public sealed class DailyLoginModule
{
    private readonly DailyLoginOperations _operations;

    public DailyLoginModule()
        : this(new UnavailableDailyLoginAuthorityStore(), new SystemDailyLoginClock())
    {
    }

    internal DailyLoginModule(IDailyLoginAuthorityStore store, IDailyLoginClock clock)
    {
        _operations = new DailyLoginOperations(store, clock);
    }

    [CloudCodeFunction("GetDailyLoginServerUtc")]
    public DailyLoginServerUtcResult GetDailyLoginServerUtc(IExecutionContext context, IGameApiClient apiClient)
        => _operations.GetServerUtc(context);

    [CloudCodeFunction("ClaimDailyLogin")]
    public Task<DailyLoginClaimResult> ClaimDailyLogin(IExecutionContext context, IGameApiClient apiClient, DailyLoginClaimRequest request)
        => _operations.ClaimAsync(context, apiClient, request);
}
