using System.Text.Json;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class ModerationAdminEndpoints
{
    public static void MapModerationAdminEndpoints(this WebApplication app)
    {
        app.MapGet("/v1/admin/reports", async (HttpRequest http, IConfiguration configuration, string? status, int? limit, CancellationToken ct) =>
            await WithAdmin(http, configuration, async (actor, connection) =>
            {
                await EnsureSchema(connection, ct);
                await using var db = new NpgsqlConnection(connection);
                await db.OpenAsync(ct);
                await using var command = new NpgsqlCommand("SELECT report_id,reporter,reported,reason,note,created_utc,status FROM safety_reports WHERE ($1 IS NULL OR LOWER(status)=LOWER($1)) ORDER BY created_utc,report_id LIMIT $2", db);
                command.Parameters.AddWithValue((object?)status ?? DBNull.Value);
                command.Parameters.AddWithValue(Math.Clamp(limit ?? 50, 1, 100));
                var rows = new List<object>();
                await using var reader = await command.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct)) rows.Add(new { reportId = reader.GetString(0), reporter = reader.GetString(1), target = reader.GetString(2), reason = reader.GetString(3), chatExcerpt = reader.IsDBNull(4) ? null : reader.GetString(4), createdUtc = reader.GetDateTime(5), status = reader.GetString(6) });
                return Json(new { reports = rows });
            }, ct));

        app.MapPost("/v1/admin/reports/{id}/resolve", async (HttpRequest http, IConfiguration configuration, string id, ModerationResolveRequest request, CancellationToken ct) =>
            await WithAdmin(http, configuration, async (actor, connection) =>
            {
                if (request.Action is not ("dismiss" or "mute" or "ban")) return Results.BadRequest(new { code = "INVALID_ACTION" });
                await EnsureSchema(connection, ct);
                await using var db = new NpgsqlConnection(connection);
                await db.OpenAsync(ct);
                await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
                await using var find = new NpgsqlCommand("SELECT reported FROM safety_reports WHERE report_id=$1 FOR UPDATE", db, tx); find.Parameters.AddWithValue(id);
                var target = await find.ExecuteScalarAsync(ct) as string;
                if (target is null) return Results.NotFound(new { code = "REPORT_NOT_FOUND" });
                await using var update = new NpgsqlCommand("UPDATE safety_reports SET status=$2 WHERE report_id=$1", db, tx); update.Parameters.AddWithValue(id); update.Parameters.AddWithValue(request.Action == "dismiss" ? "Dismissed" : "Actioned"); await update.ExecuteNonQueryAsync(ct);
                if (request.Action == "mute") { await using var mute = new NpgsqlCommand("INSERT INTO safety_mute(account_id,muted_account_ref,expires_utc) VALUES('moderation',$1,$2) ON CONFLICT(account_id,muted_account_ref) DO UPDATE SET expires_utc=$2", db, tx); mute.Parameters.AddWithValue(target); mute.Parameters.AddWithValue(DateTime.UtcNow.AddHours(Math.Max(1, request.DurationHours ?? 1))); await mute.ExecuteNonQueryAsync(ct); }
                if (request.Action == "ban") { await using var ban = new NpgsqlCommand("INSERT INTO safety_ban(account_id,expires_utc,reason) VALUES($1,$2,$3) ON CONFLICT(account_id) DO UPDATE SET expires_utc=$2,reason=$3", db, tx); ban.Parameters.AddWithValue(target); ban.Parameters.AddWithValue(request.DurationHours is null ? (object)DBNull.Value : DateTime.UtcNow.AddHours(Math.Max(1, request.DurationHours.Value))); ban.Parameters.AddWithValue(request.Note ?? "moderation action"); await ban.ExecuteNonQueryAsync(ct); }
                await using var audit = new NpgsqlCommand("INSERT INTO moderation_audit(audit_id,actor,target,action,report_id,note) VALUES($1,$2,$3,$4,$5,$6)", db, tx); audit.Parameters.AddWithValue(Guid.NewGuid().ToString("N")); audit.Parameters.AddWithValue(actor); audit.Parameters.AddWithValue(target); audit.Parameters.AddWithValue(request.Action); audit.Parameters.AddWithValue(id); audit.Parameters.AddWithValue((object?)request.Note ?? DBNull.Value); await audit.ExecuteNonQueryAsync(ct);
                await tx.CommitAsync(ct);
                return Json(new { code = "OK", reportId = id, target, action = request.Action });
            }, ct));

        app.MapPost("/v1/admin/accounts/{id}/ban", async (HttpRequest http, IConfiguration configuration, string id, ModerationBanRequest request, CancellationToken ct) => await SetBan(http, configuration, id, request, true, ct));
        app.MapPost("/v1/admin/accounts/{id}/unban", async (HttpRequest http, IConfiguration configuration, string id, CancellationToken ct) => await SetBan(http, configuration, id, new ModerationBanRequest(null, "unban"), false, ct));
    }

    private static async Task<IResult> SetBan(HttpRequest http, IConfiguration configuration, string target, ModerationBanRequest request, bool enabled, CancellationToken ct)
    {
        return await WithAdmin(http, configuration, async (actor, connection) =>
        {
            await EnsureSchema(connection, ct);
            await using var db = new NpgsqlConnection(connection); await db.OpenAsync(ct); await using var tx = await db.BeginTransactionAsync(ct);
            if (enabled) { await using var command = new NpgsqlCommand("INSERT INTO safety_ban(account_id,expires_utc,reason) VALUES($1,$2,$3) ON CONFLICT(account_id) DO UPDATE SET expires_utc=$2,reason=$3", db, tx); command.Parameters.AddWithValue(target); command.Parameters.AddWithValue(request.DurationHours is null ? (object)DBNull.Value : DateTime.UtcNow.AddHours(Math.Max(1, request.DurationHours.Value))); command.Parameters.AddWithValue(request.Reason); await command.ExecuteNonQueryAsync(ct); }
            else { await using var command = new NpgsqlCommand("DELETE FROM safety_ban WHERE account_id=$1", db, tx); command.Parameters.AddWithValue(target); await command.ExecuteNonQueryAsync(ct); }
            await using var audit = new NpgsqlCommand("INSERT INTO moderation_audit(audit_id,actor,target,action,note) VALUES($1,$2,$3,$4,$5)", db, tx); audit.Parameters.AddWithValue(Guid.NewGuid().ToString("N")); audit.Parameters.AddWithValue(actor); audit.Parameters.AddWithValue(target); audit.Parameters.AddWithValue(enabled ? "ban" : "unban"); audit.Parameters.AddWithValue(request.Reason); await audit.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return Json(new { code = "OK", accountId = target, banned = enabled });
        }, ct);
    }

    private static async Task<IResult> WithAdmin(HttpRequest http, IConfiguration configuration, Func<string, string, Task<IResult>> operation, CancellationToken ct)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
        var actor = http.Headers["X-Account-Id"].ToString();
        if (string.IsNullOrWhiteSpace(actor)) actor = "service-key-admin";
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        return string.IsNullOrWhiteSpace(connection) ? Results.Json(new { code = "STORAGE_UNAVAILABLE" }, statusCode: 503) : await operation(actor, connection);
    }

    private static async Task EnsureSchema(string connection, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync(ct); await using var command = new NpgsqlCommand("ALTER TABLE safety_mute ADD COLUMN IF NOT EXISTS expires_utc timestamptz NULL; CREATE TABLE IF NOT EXISTS safety_ban(account_id text PRIMARY KEY,expires_utc timestamptz NULL,reason text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now()); CREATE TABLE IF NOT EXISTS moderation_audit(audit_id text PRIMARY KEY,actor text NOT NULL,target text NOT NULL,action text NOT NULL,report_id text NULL,note text NULL,created_utc timestamptz NOT NULL DEFAULT now())", db); await command.ExecuteNonQueryAsync(ct);
    }

    private static IResult Json(object value, int statusCode = StatusCodes.Status200OK)
    {
        return Results.Content(JsonSerializer.Serialize(value), "application/json", statusCode: statusCode);
    }
}

public sealed record ModerationResolveRequest(string Action, int? DurationHours, string? Note);
public sealed record ModerationBanRequest(int? DurationHours, string Reason);
