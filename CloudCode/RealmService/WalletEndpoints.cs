using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class WalletEndpoints
{
    public static void MapWalletEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/wallet/balance", async (WalletBalanceRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, wallet) => wallet.GetWalletBalanceAsync(account, ct)));
        app.MapPost("/v1/wallet/spend", async (WalletSpendRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, wallet) => wallet.SpendPaidAsync(account, request.Amount, request.Reason, request.RequestId, ct)));
        app.MapPost("/v1/wallet/receipt", async (WalletReceiptRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, wallet) => wallet.LookupReceiptAsync(account, request.RequestId, ct)));
    }

    private static async Task<IResult> Invoke<TRequest, TResult>(HttpRequest http, IConfiguration configuration, TRequest request, Func<string, WalletAuthority, Task<TResult>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new { code = "Unavailable" }, statusCode: 503);
        return Results.Text(JsonSerializer.Serialize(await operation(account.ToString(), new WalletAuthority(connection)), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }), "application/json");
    }
}

public sealed record WalletBalanceRequest;
public sealed record WalletSpendRequest(long Amount, string Reason, string RequestId);
public sealed record WalletReceiptRequest(string RequestId);
