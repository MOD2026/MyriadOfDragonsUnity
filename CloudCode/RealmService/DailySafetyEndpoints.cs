using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class DailySafetyEndpoints
{
    public static void MapDailySafetyEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/daily-login/claim", async (DailyClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new DailyLoginAuthority(connection).ClaimAsync(account, request.RequestId, DateTime.UtcNow, ct)));
        app.MapPost("/v1/quest/claim", async (QuestClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new DailyLoginAuthority(connection).ClaimQuestAsync(account, request.QuestId, request.RequestId, DateTime.UtcNow, ct)));
        app.MapPost("/v1/safety/report", async (SafetyReportRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new SafetyAuthority(connection).SubmitReportAsync(account, request.ReportedAccountId, request.Reason, request.ChatExcerpt, request.RequestId, DateTime.UtcNow, ct)));
        app.MapPost("/v1/safety/block", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new SafetyAuthority(connection).SetBlockAsync(account, request.BlockedAccountId, true, ct)));
        app.MapPost("/v1/safety/unblock", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new SafetyAuthority(connection).SetBlockAsync(account, request.BlockedAccountId, false, ct)));
        app.MapPost("/v1/safety/mute", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new SafetyAuthority(connection).SetMuteAsync(account, request.BlockedAccountId, true, ct)));
        app.MapPost("/v1/safety/unmute", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new SafetyAuthority(connection).SetMuteAsync(account, request.BlockedAccountId, false, ct)));
    }

    private static async Task<IResult> Invoke<TRequest>(HttpRequest http, IConfiguration configuration, TRequest request, Func<string, string, Task<RealmMutationResult>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, statusCode: 503);
        return Results.Text(JsonSerializer.Serialize(await operation(account.ToString(), connection)), "application/json");
    }
}

public sealed record DailyClaimRequest(string RequestId);
public sealed record QuestClaimRequest(string QuestId, string RequestId);
public sealed record SafetyReportRequest(string ReportedAccountId, string Reason, string RequestId, string? ChatExcerpt = null);
public sealed record SafetyBlockRequest(string BlockedAccountId);
