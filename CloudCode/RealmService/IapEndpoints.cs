using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class IapEndpoints
{
    public static void MapIapEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/iap/redeem", async (IapRedeemRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, service) => service.RedeemAsync(account, request.ReceiptToken, request.ProductId, request.RequestId, CreateVerifier(configuration), DateTimeOffset.UtcNow, ct)));
        app.MapPost("/v1/iap/monthly/claim", async (IapClaimRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, service) => service.ClaimMonthlyAsync(account, request.RequestId, DateTimeOffset.UtcNow, ct)));
        app.MapPost("/v1/iap/refund", async (IapRefundRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, service) => service.RevokeAsync(account, request.ReceiptId, ct)));
    }

    private static IPurchaseVerifier CreateVerifier(IConfiguration configuration)
    {
        var secret = configuration["REALM_PLAY_SERVICE_ACCOUNT_JSON"] ?? Environment.GetEnvironmentVariable("REALM_PLAY_SERVICE_ACCOUNT_JSON");
        var packageName = configuration["REALM_PLAY_PACKAGE"] ?? Environment.GetEnvironmentVariable("REALM_PLAY_PACKAGE") ?? "com.myriadofdragons";
        return string.IsNullOrWhiteSpace(secret) ? new UnavailablePurchaseVerifier() : new GooglePlayPurchaseVerifier(new HttpClient { Timeout = TimeSpan.FromSeconds(5) }, packageName, secret);
    }

    private static async Task<IResult> Invoke<TRequest>(HttpRequest http, IConfiguration configuration, TRequest request, Func<string, IapAuthority, Task<IapMutationResult>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new { code = "Unavailable" }, statusCode: 503);
        var result = await operation(account.ToString(), new IapAuthority(connection));
        return Results.Text(JsonSerializer.Serialize(result, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }), "application/json");
    }
}

public sealed record IapRedeemRequest(string ReceiptToken, string ProductId, string RequestId);
public sealed record IapClaimRequest(string RequestId);
public sealed record IapRefundRequest(string ReceiptId);
