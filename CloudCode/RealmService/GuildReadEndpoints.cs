using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class GuildReadEndpoints
{
    public static void MapGuildReadEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/realm/GuildGetMine", async (GuildGetMineRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, account => new GuildReadAuthority(account.connection).GetMineAsync(account.accountId, ct)));
        app.MapPost("/v1/realm/GuildList", async (GuildListRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, account => new GuildReadAuthority(account.connection).ListAsync(request.Page, request.PageSize, request.Query, ct)));
    }

    private static async Task<IResult> Invoke(HttpRequest http, IConfiguration config, Func<(string accountId, string connection), Task<object>> operation)
    {
        var expected = config["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || supplied != expected) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = config.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new { code = "Unavailable" }, statusCode: 503);
        return Results.Text(JsonSerializer.Serialize(await operation((account.ToString(), connection))), "application/json");
    }
}

public sealed record GuildGetMineRequest;
public sealed record GuildListRequest(int Page, int PageSize, string? Query);
