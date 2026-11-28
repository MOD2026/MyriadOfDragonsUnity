using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class RealmClientRoutes
{
    public static void MapRealmClientRoutes(this WebApplication app)
    {
        app.MapPost("/v1/realm/SafetyReport", async (SafetyReportRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Safety(http, configuration, request, true, ct));
        app.MapPost("/v1/realm/SafetyBlock", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Safety(http, configuration, request, true, ct));
        app.MapPost("/v1/realm/SafetyUnblock", async (SafetyBlockRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Safety(http, configuration, request, false, ct));
        app.MapPost("/v1/realm/MailClaim", async (MailClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await MailClaim(http, configuration, request, ct));
        app.MapPost("/v1/realm/MailInbox", async (MailInboxRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await MailInbox(http, configuration, request, ct));
        app.MapPost("/v1/realm/MailMarkRead", async (MailMarkReadRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await MailMarkRead(http, configuration, request, ct));
        app.MapPost("/v1/realm/DailyLoginClaim", async (DailyClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await DailyLogin(http, configuration, request, ct));
        app.MapPost("/v1/realm/GuildCreate", async (GuildCreateRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.CreateGuildAsync(a, request.Name, request.RequestId, request.Linked, ct)));
        app.MapPost("/v1/realm/GuildJoin", async (GuildJoinRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.JoinGuildAsync(a, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildLeave", async (GuildRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.LeaveGuildAsync(a, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildKick", async (GuildKickRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.KickMemberAsync(a, request.TargetAccountId, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildRole", async (GuildRoleRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.SetRoleAsync(a, request.TargetAccountId, request.GuildId, request.Role, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildTransfer", async (GuildTransferRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.TransferLeadershipAsync(a, request.TargetAccountId, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildRelocationWrit", async (GuildRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.PurchaseRelocationWritAsync(a, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/realm/GuildDonation", async (GuildDonationRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Guild(http, configuration, request, (a, g) => g.DonateAsync(a, request.GuildId, request.Amount, request.RequestId, ct)));
        app.MapPost("/v1/realm/AccountDeletionStatus", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await AccountStatus(http, configuration, request, ct));
        app.MapPost("/v1/realm/AccountDeletionRequest", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await AccountDeletion(http, configuration, request, false, ct));
        app.MapPost("/v1/realm/AccountDeletionCancel", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await AccountDeletion(http, configuration, request, true, ct));
    }

    private static async Task<IResult> Safety(HttpRequest http, IConfiguration configuration, object request, bool enabled, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        RealmMutationResult result = request switch
        {
            SafetyReportRequest r => await new SafetyAuthority(connection).SubmitReportAsync(account, r.ReportedAccountId, r.Reason, r.RequestId, DateTime.UtcNow, ct),
            SafetyBlockRequest r => await new SafetyAuthority(connection).SetBlockAsync(account, r.BlockedAccountId, enabled, ct),
            _ => new RealmMutationResult { Code = RealmResultCode.Conflict }
        };
        return Json(result);
    }

    private static async Task<IResult> MailClaim(HttpRequest http, IConfiguration configuration, MailClaimRequest request, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        return Json(await new MailAuthority(connection).ClaimAttachmentAsync(account, request.AttachmentId, request.RequestId, ct));
    }

    private static async Task<IResult> MailInbox(HttpRequest http, IConfiguration configuration, MailInboxRequest request, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        return Json(new MailInboxReply(await new MailAuthority(connection).ListInboxDetailsAsync(account, request.Page, request.PageSize, ct)));
    }

    private static async Task<IResult> MailMarkRead(HttpRequest http, IConfiguration configuration, MailMarkReadRequest request, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        return Json(await new MailAuthority(connection).MarkReadAsync(account, request.MailId, request.RequestId, ct));
    }

    private static async Task<IResult> DailyLogin(HttpRequest http, IConfiguration configuration, DailyClaimRequest request, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return Json(new DailyLoginRouteReply(await new DailyLoginAuthority(connection).ClaimAsync(account, request.RequestId, DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime, ct), now));
    }

    private static async Task<IResult> Guild<T>(HttpRequest http, IConfiguration configuration, T request, Func<string, PostgresGuildAuthority, Task<RealmMutationResult>> operation)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, 503);
        return Json(await operation(account, new PostgresGuildAuthority(connection)));
    }

    private static async Task<IResult> AccountStatus(HttpRequest http, IConfiguration configuration, AccountRequest request, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new AccountAuthorityResult("Unavailable", "STORAGE_UNAVAILABLE"), 503);
        return Json(await new PostgresAccountAuthority(connection).GetDeletionStatusAsync(account, ct));
    }

    private static async Task<IResult> AccountDeletion(HttpRequest http, IConfiguration configuration, AccountRequest request, bool cancel, CancellationToken ct)
    {
        if (!Authorize(http, configuration, out var account, out var connection)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        if (string.IsNullOrWhiteSpace(connection)) return Json(new AccountAuthorityResult("Unavailable", "STORAGE_UNAVAILABLE"), 503);
        var authority = new PostgresAccountAuthority(connection);
        return Json(cancel ? await authority.CancelDeletionAsync(account, request.RequestId, ct) : await authority.RequestDeletionAsync(account, request.RequestId, ct));
    }

    private static bool Authorize(HttpRequest http, IConfiguration configuration, out string account, out string? connection)
    {
        account = http.Headers.TryGetValue("X-Account-Id", out var value) ? value.ToString() : "";
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        var supplied = http.Headers.TryGetValue("X-Service-Key", out var key) ? key.ToString() : "";
        connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        return !string.IsNullOrWhiteSpace(expected) && string.Equals(expected, supplied, StringComparison.Ordinal);
    }

    private static IResult Json(object value, int statusCode = 200) => Results.Text(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json", statusCode: statusCode);
}

public sealed record GuildDonationRequest(string GuildId, long Amount, string RequestId);
public sealed record DailyLoginRouteReply(RealmMutationResult Result, long ServerUtcMs);
public sealed record MailInboxReply(IReadOnlyList<MailInboxEntry> Messages);
