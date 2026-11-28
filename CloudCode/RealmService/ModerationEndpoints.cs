namespace MyriadOfDragons.CloudCode.RealmService;

public static class ModerationEndpoints
{
    public static void MapModerationEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/moderation/chat-send-allowed", async (HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) =>
        {
            var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
            if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
            if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
            var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
            if (string.IsNullOrWhiteSpace(connection)) return Results.Text("{\"allowed\":false,\"code\":\"STORAGE_UNAVAILABLE\"}", "application/json", statusCode: 503);
            try
            {
                var muted = await new SafetyAuthority(connection).IsAccountMutedAsync(account.ToString(), cancellationToken);
                return Results.Text($"{{\"allowed\":{(!muted ? "true" : "false")},\"code\":\"{(muted ? "CHAT_BLOCKED_OR_MUTED" : "OK")}\"}}", "application/json");
            }
            catch
            {
                return Results.Text("{\"allowed\":false,\"code\":\"STORAGE_UNAVAILABLE\"}", "application/json", statusCode: 503);
            }
        });
    }
}
