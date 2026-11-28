using System.Text.Json;
using System.Globalization;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class GrantEndpoints
{
    public static void MapGrantEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/realm/WorldMarchClaim", async (HotspotClaimRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, async (account, service) => await service.ClaimHotspotAsync(account, request.CargoId, request.RequestId, TestUtcNow(), await new EnvironmentProgressionRead().GetAvatarLevelAsync(account, ct) ?? 0, ct)));
        app.MapPost("/v1/realm/GuildDonate", async (GuildDonateRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.DonateAsync(account, request.GuildId, request.Amount, request.RequestId, TestUtcNow(), ct)));
        app.MapPost("/v1/realm/GuildStorePurchase", async (GuildStorePurchaseRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.PurchaseStoreAsync(account, request.GuildId, request.ItemId, request.RequestId, TestUtcNow(), ct)));
        app.MapPost("/v1/worldmap/march/claim", async (HotspotClaimRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, async (account, service) => await service.ClaimHotspotAsync(account, request.CargoId, request.RequestId, TestUtcNow(), await new EnvironmentProgressionRead().GetAvatarLevelAsync(account, ct) ?? 0, ct)));
        app.MapPost("/v1/guild/donate", async (GuildDonateRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.DonateAsync(account, request.GuildId, request.Amount, request.RequestId, TestUtcNow(), ct)));
        app.MapPost("/v1/guild/store/purchase", async (GuildStorePurchaseRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.PurchaseStoreAsync(account, request.GuildId, request.ItemId, request.RequestId, TestUtcNow(), ct)));
        app.MapPost("/v1/realm/GrantAck", async (GrantAckRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.AcknowledgeAsync(account, request.ReceiptId, ct)));
        app.MapPost("/v1/realm/GrantUnacked", async (GrantUnackedRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) => await Invoke(http, config, request, (account, service) => service.ListUnackedAsync(account, ct)));
    }

    private static DateTimeOffset TestUtcNow()
    {
        var configured = Environment.GetEnvironmentVariable("REALM_TEST_UTC_NOW");
        return DateTimeOffset.TryParse(configured, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value) ? value.ToUniversalTime() : DateTimeOffset.UtcNow;
    }

    private static async Task<IResult> Invoke<TRequest, TResult>(HttpRequest http, IConfiguration config, TRequest request, Func<string, GrantAuthority, Task<TResult>> operation)
    {
        var key = config["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(key) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || supplied != key) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = config.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new { code = "Unavailable" }, statusCode: 503);
        return Results.Text(JsonSerializer.Serialize(await operation(account.ToString(), new GrantAuthority(connection)), new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json");
    }
}

public sealed record HotspotClaimRequest(string CargoId, string RequestId);
public sealed record GuildDonateRequest(string GuildId, long Amount, string RequestId);
public sealed record GuildStorePurchaseRequest(string GuildId, string ItemId, string RequestId);
public sealed record GrantAckRequest(string ReceiptId);
public sealed record GrantUnackedRequest;
