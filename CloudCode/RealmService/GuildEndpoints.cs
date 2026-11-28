using Microsoft.AspNetCore.Http;
using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class GuildEndpoints
{
    public static void MapGuildEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/guild/create", async (GuildCreateRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.CreateGuildAsync(account, request.Name, request.RequestId, request.Linked, ct)));
        app.MapPost("/v1/guild/join", async (GuildJoinRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.JoinGuildAsync(account, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/guild/leave", async (GuildRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.LeaveGuildAsync(account, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/guild/kick", async (GuildKickRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.KickMemberAsync(account, request.TargetAccountId, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/guild/role", async (GuildRoleRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.SetRoleAsync(account, request.TargetAccountId, request.GuildId, request.Role, request.RequestId, ct)));
        app.MapPost("/v1/guild/transfer", async (GuildTransferRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.TransferLeadershipAsync(account, request.TargetAccountId, request.GuildId, request.RequestId, ct)));
        app.MapPost("/v1/guild/writ", async (GuildRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) =>
            await Invoke(http, configuration, request, (account, guild) => guild.PurchaseRelocationWritAsync(account, request.GuildId, request.RequestId, ct)));
    }

    private static async Task<IResult> Invoke<T>(HttpRequest http, IConfiguration configuration, T request, Func<string, PostgresGuildAuthority, Task<RealmMutationResult>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal))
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

        return Map(await operation(account.ToString(), new PostgresGuildAuthority(connection)));
    }

    private static IResult Map(RealmMutationResult result)
    {
        var status = result.Code switch
        {
            RealmResultCode.Conflict or RealmResultCode.Occupied or RealmResultCode.StaleVersion or RealmResultCode.CooldownActive => 409,
            RealmResultCode.StorageFailure or RealmResultCode.Unavailable => 503,
            _ => 200
        };
        return Results.Text(JsonSerializer.Serialize(result), "application/json", statusCode: status);
    }
}

public sealed record GuildCreateRequest(string Name, string RequestId, bool Linked);
public sealed record GuildRequest(string GuildId, string RequestId);
public sealed record GuildJoinRequest(string GuildId, string RequestId);
public sealed record GuildKickRequest(string GuildId, string TargetAccountId, string RequestId);
public sealed record GuildRoleRequest(string GuildId, string TargetAccountId, string Role, string RequestId);
public sealed record GuildTransferRequest(string GuildId, string TargetAccountId, string RequestId);
