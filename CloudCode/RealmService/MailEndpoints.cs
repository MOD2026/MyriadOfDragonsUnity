using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class MailEndpoints
{
    public static void MapMailEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/mail/send", async (MailSendRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, mail) =>
                mail.SendMailAsync(request.RecipientAccountId, account, request.Category, request.SubjectKey, request.BodyKey, request.AttachmentId, ct)));
        app.MapPost("/v1/mail/inbox", async (MailInboxRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, async (account, mail) =>
                new MailListResult(await mail.ListInboxAsync(account, request.Page, request.PageSize, ct))));
        app.MapPost("/v1/mail/read", async (MailMessageRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, async (account, mail) =>
            {
                await mail.MarkReadAsync(account, request.MessageId, ct);
                return new MailMutationResult(RealmResultCode.Success);
            }));
        app.MapPost("/v1/mail/claim", async (MailClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, mail) =>
                mail.ClaimAttachmentAsync(account, request.AttachmentId, request.RequestId, ct)));
        app.MapPost("/v1/mail/delete", async (MailMessageRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, async (account, mail) =>
            {
                await mail.DeleteMailAsync(account, request.MessageId, ct);
                return new MailMutationResult(RealmResultCode.Success);
            }));
        app.MapPost("/v1/mail/unread", async (MailUnreadRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, async (account, mail) =>
                new MailUnreadResult(await mail.GetUnreadCountAsync(account, ct))));
    }

    private static async Task<IResult> Invoke<TRequest, TResult>(HttpRequest http, IConfiguration configuration, TRequest request, Func<string, MailAuthority, Task<TResult>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) ||
            !http.Headers.TryGetValue("X-Service-Key", out var supplied) ||
            !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal))
        {
            return Results.Unauthorized();
        }
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account))
        {
            return Results.BadRequest();
        }
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection))
        {
            return Results.Json(new RealmMutationResult { Code = RealmResultCode.Unavailable }, statusCode: 503);
        }
        try
        {
            var result = await operation(account.ToString(), new MailAuthority(connection));
            return Results.Text(JsonSerializer.Serialize(result), "application/json");
        }
        catch (InvalidOperationException exception) when (exception.Message == "MAIL_BLOCKED")
        {
            return Results.Conflict();
        }
    }
}

public sealed record MailSendRequest(string RecipientAccountId, string Category, string SubjectKey, string BodyKey, string? AttachmentId);
public sealed record MailInboxRequest(int Page, int PageSize);
public sealed record MailMessageRequest(string MessageId);
public sealed record MailMarkReadRequest(string MailId, string RequestId);
public sealed record MailClaimRequest(string AttachmentId, string RequestId);
public sealed record MailUnreadRequest;
public sealed record MailListResult(IReadOnlyList<string> MessageIds);
public sealed record MailMutationResult(RealmResultCode Code);
public sealed record MailUnreadResult(int UnreadCount);
