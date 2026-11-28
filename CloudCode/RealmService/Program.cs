using System.Text.Json;
using MyriadOfDragons.CloudCode.RealmService;

var builder = WebApplication.CreateBuilder(args);
if (string.Equals(builder.Environment.EnvironmentName, "Production", StringComparison.OrdinalIgnoreCase))
{
    StartupConfiguration.ValidateProduction(builder.Configuration);
}
var retention = RealmRetentionPolicy.From(builder.Configuration);
Console.WriteLine($"Realm retention active: chat={retention.ChatDays}d mail={retention.MailDays}d reports={retention.ReportDays}d");
var realmConnection = Environment.GetEnvironmentVariable("REALM_PG_CONN") ?? builder.Configuration.GetConnectionString("Realm");
var runningUnderServerTests = AppContext.BaseDirectory.Contains("RealmService.ServerTests", StringComparison.OrdinalIgnoreCase);
var runningUnderDevelopmentHost = string.Equals(builder.Environment.EnvironmentName, "Development", StringComparison.OrdinalIgnoreCase);
var runningUnderTestOutput = AppContext.BaseDirectory.Contains("\\bin\\run_", StringComparison.OrdinalIgnoreCase) || AppContext.BaseDirectory.Contains("\\bin\\clean", StringComparison.OrdinalIgnoreCase);
var iapJobsEnabled = !runningUnderServerTests && !runningUnderTestOutput && !runningUnderDevelopmentHost && !string.Equals(Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"), "Testing", StringComparison.OrdinalIgnoreCase) && string.Equals(Environment.GetEnvironmentVariable("REALM_IAP_JOBS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("REALM_PLAY_SERVICE_ACCOUNT_JSON"));
if (!string.IsNullOrWhiteSpace(realmConnection) && iapJobsEnabled)
{
    // One bounded Npgsql pool per instance (default 40, REALM_PG_MAX_POOL), so instances cannot exhaust the server's max_connections.
    realmConnection = RealmConnectionPool.WithDefaults(realmConnection);
    builder.Configuration["ConnectionStrings:Realm"] = realmConnection;
}
if (!string.IsNullOrWhiteSpace(realmConnection))
{
    var iapOptions = IapJobRunnerOptions.From(builder.Configuration);
    var packageName = Environment.GetEnvironmentVariable("REALM_PLAY_PACKAGE") ?? "com.myriadofdragons";
    var serviceAccountJson = Environment.GetEnvironmentVariable("REALM_PLAY_SERVICE_ACCOUNT_JSON");
    var verifier = string.IsNullOrWhiteSpace(serviceAccountJson) ? new UnavailablePurchaseVerifier() as IPurchaseVerifier : new GooglePlayPurchaseVerifier(new HttpClient(), packageName, serviceAccountJson);
    var voidSource = verifier as IGoogleVoidedPurchaseSource;
    var authority = new IapAuthority(realmConnection);
    var runner = new IapJobRunner(iapOptions, new SystemServerUtcClock(), new PostgresIapJobLock(realmConnection), (now, ct) => authority.RetryPendingFinishesAsync(verifier, now, ct), async (now, ct) =>
    {
        if (voidSource is null) return 0;
        var voided = await voidSource.GetVoidedPurchasesAsync(now.AddDays(-30), ct);
        return await authority.ProcessVoidedPurchasesAsync(voided, ct);
    });
    builder.Services.AddSingleton(runner);
    builder.Services.AddSingleton<IapBackgroundService>();
    builder.Services.AddHostedService(provider => provider.GetRequiredService<IapBackgroundService>());
    Console.WriteLine($"IAP jobs active: retry={iapOptions.RetryIntervalSeconds}s void={iapOptions.VoidIntervalSeconds}s");
}
var app = builder.Build();
if (string.Equals(Environment.GetEnvironmentVariable("REALM_RUN_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(realmConnection))
{
    var schemaPath = Environment.GetEnvironmentVariable("REALM_SCHEMA_PATH") ?? Path.Combine(AppContext.BaseDirectory, "schema.sql");
    await new MigrationRunner(realmConnection, schemaPath).ApplyAsync();
}
app.UseMiddleware<DatabaseOverloadMiddleware>();
app.UseMiddleware<RequestBodyLimitMiddleware>();
app.UseMiddleware<RateLimitMiddleware>();
app.UseMiddleware<RealmMetricsMiddleware>();
app.MapHealthEndpoints();
app.MapGet("/metrics", (HttpRequest http, IConfiguration config) =>
{
    var expected = config["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
    if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
    return Results.Text(RealmMetrics.Snapshot(), "text/plain");
});
app.MapPost("/v1/realm/place-or-relocate", async (PlaceOrRelocateRequest request, HttpRequest http, IConfiguration config, CancellationToken ct) =>
{
    var expectedKey = config["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
    if (string.IsNullOrWhiteSpace(expectedKey) || !http.Headers.TryGetValue("X-Service-Key", out var suppliedKey) || !string.Equals(expectedKey, suppliedKey.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
    if (!http.Headers.TryGetValue("X-Account-Id", out var suppliedAccount) || string.IsNullOrWhiteSpace(suppliedAccount)) return Results.BadRequest();
    var connection = config.GetConnectionString("Realm");
    if (string.IsNullOrWhiteSpace(connection)) return Results.Text(JsonSerializer.Serialize(new RealmMutationResult { Code = RealmResultCode.Unavailable }, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json");
    request.AccountId = suppliedAccount.ToString();
    var result = await WorldMapEndpoints.PlaceOrRelocateAsync(connection, request, ct);
    return Results.Text(JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json");
});
app.MapGuildEndpoints();
app.MapGuildReadEndpoints();
app.MapAccountEndpoints();
app.MapMailEndpoints();
app.MapDailySafetyEndpoints();
app.MapModerationEndpoints();
app.MapModerationAdminEndpoints();
app.MapWalletEndpoints();
app.MapIapEndpoints();
app.MapWorldMapEndpoints();
app.MapRealmClientRoutes();
app.MapGrantEndpoints();
app.Run();

public partial class Program
{
}
