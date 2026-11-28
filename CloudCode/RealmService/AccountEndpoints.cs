using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/account/delete/request", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) => await Invoke(http, configuration, request, (account, service) => service.RequestDeletionAsync(account, request.RequestId, cancellationToken)));
        app.MapPost("/v1/account/delete/cancel", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) => await Invoke(http, configuration, request, (account, service) => service.CancelDeletionAsync(account, request.RequestId, cancellationToken)));
        app.MapPost("/v1/account/delete/status", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) => await Invoke(http, configuration, request, (account, service) => service.GetDeletionStatusAsync(account, cancellationToken)));
        app.MapPost("/v1/account/export/request", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) => await Invoke(http, configuration, request, (account, service) => service.RequestDataExportAsync(account, request.RequestId, cancellationToken)));
        app.MapPost("/v1/account/export/data", async (AccountRequest request, HttpRequest http, IConfiguration configuration, CancellationToken cancellationToken) => await InvokeExport(http, configuration, request, (account, service) => service.AccountDataExportAsync(account, request.RequestId, DateTimeOffset.UtcNow, cancellationToken)));
    }

    private static async Task<IResult> InvokeExport(HttpRequest http, IConfiguration configuration, AccountRequest request, Func<string, PostgresAccountAuthority, Task<AccountDataExport>> operation)
    {
        var expectedKey = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expectedKey) || !http.Headers.TryGetValue("X-Service-Key", out var key) || key != expectedKey) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.StatusCode(503);
        var result = await operation(account.ToString(), new PostgresAccountAuthority(connection));
        return Results.Text(JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json");
    }

    private static async Task<IResult> Invoke(HttpRequest http, IConfiguration configuration, AccountRequest request, Func<string, PostgresAccountAuthority, Task<AccountAuthorityResult>> operation)
    {
        var expectedKey = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expectedKey) || !http.Headers.TryGetValue("X-Service-Key", out var key) || key != expectedKey) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.StatusCode(503);
        return Results.Ok(await operation(account.ToString(), new PostgresAccountAuthority(connection)));
    }
}

public sealed record AccountRequest(string RequestId);
