using Npgsql;
using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/health", () => Json(new { service = "realm", status = "alive" }));
        app.MapGet("/ready", async (IConfiguration configuration, CancellationToken cancellationToken) =>
        {
            var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
            var schemaVersion = configuration["REALM_SCHEMA_VERSION"] ?? Environment.GetEnvironmentVariable("REALM_SCHEMA_VERSION");
            if (string.IsNullOrWhiteSpace(connection) || string.IsNullOrWhiteSpace(schemaVersion))
            {
                return Json(new { service = "realm", status = "unavailable", code = "UNAVAILABLE", reason = "CONFIGURATION_MISSING", schemaVersion }, 503);
            }

            try
            {
                await using var database = new NpgsqlConnection(connection);
                await database.OpenAsync(cancellationToken);
                await using var command = new NpgsqlCommand("SELECT 1", database);
                var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
                return result == 1
                    ? Json(new { service = "realm", status = "ready", schemaVersion })
                    : Json(new { service = "realm", status = "unavailable", code = "STORAGE_UNAVAILABLE", schemaVersion }, 503);
            }
            catch (Exception)
            {
                return Json(new { service = "realm", status = "unavailable", code = "STORAGE_UNAVAILABLE", schemaVersion }, 503);
            }
        });
    }

    private static IResult Json(object value, int statusCode = 200)
    {
        return Results.Text(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json", statusCode: statusCode);
    }
}
