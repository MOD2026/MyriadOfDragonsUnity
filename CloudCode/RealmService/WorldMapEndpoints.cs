using System.Text.Json;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class WorldMapEndpoints
{
    public static void MapWorldMapEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/worldmap/state", async (WorldMapStateRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, async (account, connection) => await GetStateAsync(connection, account, await new EnvironmentProgressionRead().GetSnapshotAsync(account, ct), ct)));
        app.MapPost("/v1/worldmap/overview", async (WorldMapOverviewRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => GetOverviewAsync(connection, ct)));
        app.MapPost("/v1/worldmap/tile", async (WorldMapTileRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => GetTileAsync(connection, account, request.LocationId, ct)));
        app.MapPost("/v1/worldmap/chunks", async (WorldMapChunksRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => GetChunksAsync(connection, request, ct)));
        app.MapPost("/v1/worldmap/placement-offer", async (WorldMapOfferRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => GetOfferAsync(connection, account, request.Sector, ct)));
        app.MapPost("/v1/worldmap/scout", async (WorldMapScoutRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => ScoutAsync(connection, account, request, ct)));
        app.MapPost("/v1/worldmap/hotspot/accept", async (WorldMapHotspotRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, async (account, connection) => await AcceptHotspotAsync(connection, account, request, await new EnvironmentProgressionRead().GetAvatarLevelAsync(account, ct) ?? 0, ct)));
        app.MapPost("/v1/worldmap/march/start", async (WorldMapMarchRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, async (account, connection) => await StartMarchAsync(connection, account, request, await new EnvironmentProgressionRead().GetSnapshotAsync(account, ct), ct)));
        app.MapPost("/v1/worldmap/march/recall", async (WorldMapMarchLifecycleRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new PostgresRealmAuthority(connection).RecallMarchAsync(account, request.CargoId, request.RequestId, ct)));
        app.MapPost("/v1/worldmap/march/arrive", async (WorldMapMarchLifecycleRequest request, HttpRequest http, IConfiguration configuration, CancellationToken ct) => await Invoke(http, configuration, request, (account, connection) => new PostgresRealmAuthority(connection).ResolveArrivedMarchAsync(account, request.CargoId, request.RequestId, ct)));
    }

    /// <summary>The place-or-relocate write plus the cache invalidation that keeps this process's map reads honest.</summary>
    public static async Task<RealmMutationResult> PlaceOrRelocateAsync(string connection, PlaceOrRelocateRequest request, CancellationToken ct)
    {
        var placed = await new PostgresRealmAuthority(connection).PlaceOrRelocateBaseAsync(request, ct);
        if (placed.Code == RealmResultCode.Success) WorldMapCache.Invalidate(connection);
        return placed;
    }

    private static async Task<IResult> Invoke<TRequest>(HttpRequest http, IConfiguration configuration, TRequest request, Func<string, string, Task<object>> operation)
    {
        var expected = configuration["REALM_SERVICE_KEY"] ?? Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        if (string.IsNullOrWhiteSpace(expected) || !http.Headers.TryGetValue("X-Service-Key", out var supplied) || !string.Equals(expected, supplied.ToString(), StringComparison.Ordinal)) return Results.Unauthorized();
        if (!http.Headers.TryGetValue("X-Account-Id", out var account) || string.IsNullOrWhiteSpace(account)) return Results.BadRequest();
        var connection = configuration.GetConnectionString("Realm") ?? Environment.GetEnvironmentVariable("REALM_PG_CONN");
        if (string.IsNullOrWhiteSpace(connection)) return Results.Json(new { errorCode = "AUTHORITY_UNAVAILABLE" }, statusCode: 503);
        var result = await operation(account.ToString(), connection);
        return result is IResult prepared ? prepared : Results.Text(JsonSerializer.Serialize(result), "application/json");
    }

    private static async Task<object> GetStateAsync(string connection, string accountId, ProgressionSnapshot progression, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await using var ensureAction = new NpgsqlCommand("INSERT INTO realm_frontier_action(account_id,current_action,last_accrual_utc) VALUES($1,60,now()) ON CONFLICT DO NOTHING", db, tx);
        ensureAction.Parameters.AddWithValue(accountId);
        await ensureAction.ExecuteNonQueryAsync(ct);
        await using var action = new NpgsqlCommand("SELECT current_action,last_accrual_utc FROM realm_frontier_action WHERE account_id=$1 FOR UPDATE", db, tx);
        action.Parameters.AddWithValue(accountId);
        await using var reader = await action.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var current = reader.GetInt32(0);
        var last = reader.GetDateTime(1).ToUniversalTime();
        await reader.CloseAsync();
        var intervals = Math.Max(0, (long)(DateTime.UtcNow - last).TotalMinutes / 30);
        var accrued = Math.Min(60, current + (int)intervals);
        if (accrued != current) { await using var update = new NpgsqlCommand("UPDATE realm_frontier_action SET current_action=$2,last_accrual_utc=last_accrual_utc+($3 * INTERVAL '30 minutes'),version=version+1 WHERE account_id=$1", db, tx); update.Parameters.AddWithValue(accountId); update.Parameters.AddWithValue(accrued); update.Parameters.AddWithValue(intervals); await update.ExecuteNonQueryAsync(ct); }
        await using var baseCommand = new NpgsqlCommand("SELECT location_id,cooldown_until_utc FROM realm_base WHERE account_id=$1", db, tx); baseCommand.Parameters.AddWithValue(accountId); await using var baseReader = await baseCommand.ExecuteReaderAsync(ct); string? location = null; DateTime? cooldown = null; if (await baseReader.ReadAsync(ct)) { location = baseReader.GetString(0); cooldown = baseReader.IsDBNull(1) ? null : baseReader.GetDateTime(1); } await baseReader.CloseAsync();
        await using var scouts = new NpgsqlCommand("SELECT count(*) FROM realm_fog WHERE account_id=$1 AND revealed_utc::date=current_date", db, tx); scouts.Parameters.AddWithValue(accountId); var scoutCount = Convert.ToInt32(await scouts.ExecuteScalarAsync(ct));
        var marches = new List<object>();
        await using var marchQuery = new NpgsqlCommand("SELECT cargo_id,march_slot,state,start_utc,end_utc,location_id FROM realm_march_lock WHERE owner_account_id=$1 AND expires_utc>now() ORDER BY march_slot,cargo_id", db, tx);
        marchQuery.Parameters.AddWithValue(accountId);
        await using var marchReader = await marchQuery.ExecuteReaderAsync(ct);
        while (await marchReader.ReadAsync(ct))
        {
            marches.Add(new { cargoId = marchReader.GetString(0), slot = marchReader.IsDBNull(1) ? 0 : marchReader.GetInt32(1), state = marchReader.GetString(2), startUtcMs = marchReader.IsDBNull(3) ? (long?)null : new DateTimeOffset(marchReader.GetDateTime(3)).ToUnixTimeMilliseconds(), endUtcMs = marchReader.IsDBNull(4) ? (long?)null : new DateTimeOffset(marchReader.GetDateTime(4)).ToUnixTimeMilliseconds(), locationId = marchReader.IsDBNull(5) ? null : marchReader.GetString(5) });
        }
        await marchReader.CloseAsync();
        await tx.CommitAsync(ct);
        var maxSlots = MaxSlots(progression);
        return new { accountId, baseLocationId = location, npcTier = AvatarTier(progression.AvatarLevel ?? 0), maxSlots, frontierAction = new { current = accrued, cap = 60, nextAccrualUtcMs = DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeMilliseconds() }, scoutsToday = scoutCount, relocationCooldownUntilUtcMs = cooldown is null ? (long?)null : new DateTimeOffset(cooldown.Value).ToUnixTimeMilliseconds(), marches, slotsAvailable = Math.Max(0, maxSlots - marches.Count), serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }

    private static int AvatarTier(int level) => level >= 30 ? 4 : level >= 20 ? 3 : level >= 10 ? 2 : 1;
    private static int MaxSlots(ProgressionSnapshot progression)
    {
        var barracks = progression.BarracksLevel ?? 0;
        var slots = barracks >= 30 ? 5 : barracks >= 20 ? 4 : barracks >= 10 ? 3 : barracks >= 5 ? 2 : barracks >= 1 ? 1 : 0;
        var academy = progression.AcademyFrontierLogisticsLevel ?? 0;
        var vip = progression.VipTier ?? 0;
        if (academy >= 1 && slots >= 3) slots = Math.Max(slots, 4);
        if (academy >= 4 && vip >= 3 && slots >= 4) slots = 5;
        if (vip < 1) slots = Math.Min(slots, 3);
        return Math.Min(5, slots);
    }

    private static async Task<object> GetOverviewAsync(string connection, CancellationToken ct)
    {
        var snapshot = await WorldMapCache.GetOverviewAsync(connection);
        if (snapshot is null) return new { errorCode = "AUTHORITY_UNAVAILABLE" };
        var serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new { realmId = "proof-realm-300", mapVersion = snapshot.MapVersion, occupancyVersion = snapshot.OccupancyVersion, serverUtcMs, nextRefreshUtcMs = serverUtcMs + 60000, chunkCountsByZone = snapshot.ChunkCountsByZone, playerCount = snapshot.PlayerCount, castleDots = snapshot.CastleDots };
    }

    private static async Task<object> GetChunksAsync(string connection, WorldMapChunksRequest request, CancellationToken ct)
    {
        var maximum = ReadMaxChunks();
        if (request.Chunks is null || request.Chunks.Count == 0) return new { errorCode = "INVALID_REQUEST" };
        if (request.Chunks.Count > maximum) return new { errorCode = "TOO_MANY_CHUNKS", maxChunksPerCall = maximum };
        var distinct = request.Chunks.Distinct().ToList();
        var fragments = await WorldMapCache.GetChunkFragmentsAsync(connection, distinct);
        return new ChunksJsonResult(fragments, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    private static int ReadMaxChunks()
    {
        return int.TryParse(Environment.GetEnvironmentVariable("REALM_MAX_CHUNKS_PER_CALL"), out var value) && value > 0 ? value : 9;
    }

    private static async Task<object> GetTileAsync(string connection, string accountId, string locationId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(locationId)) return new { errorCode = "INVALID_REQUEST" };
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT c.sector,c.zone,c.occupancy_version,c.owner_account_id,EXISTS(SELECT 1 FROM realm_enclave_plot p WHERE p.origin_x=c.x AND p.origin_y=c.y) FROM realm_cell c WHERE c.location_id=$1", db);
        command.Parameters.AddWithValue(locationId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return new { errorCode = "INVALID_REQUEST" };
        var sector = reader.GetInt32(0);
        var zone = reader.GetString(1);
        var version = reader.GetInt64(2);
        var owner = reader.IsDBNull(3) ? null : reader.GetString(3);
        var enclave = reader.GetBoolean(4);
        var occupancy = owner is null ? "Empty" : owner == accountId ? "Own" : "Other";
        return new { locationId, occupancy, sector, zone, enclave, actions = Array.Empty<string>(), version, serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }

    private static async Task<object> AcceptHotspotAsync(string connection, string accountId, WorldMapHotspotRequest request, int avatarLevel, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.HotspotId) || string.IsNullOrWhiteSpace(request.RequestId)) return new { errorCode = "INVALID_REQUEST" };
        await using var replayDb = new NpgsqlConnection(connection); await replayDb.OpenAsync(ct); await using var replayCommand = new NpgsqlCommand("SELECT receipt_id,payload_hash FROM realm_receipt WHERE account_id=$1 AND request_id=$2", replayDb); replayCommand.Parameters.AddWithValue(accountId); replayCommand.Parameters.AddWithValue(request.RequestId); await using var replayReader = await replayCommand.ExecuteReaderAsync(ct); if (await replayReader.ReadAsync(ct)) { var receiptId = replayReader.GetString(0); var payload = replayReader.GetString(1); await replayReader.CloseAsync(); return payload == request.HotspotId ? new { code = "Success", requestId = request.RequestId, receiptId, replayed = true } : new { errorCode = "CONFLICT", requestId = request.RequestId }; } await replayReader.CloseAsync();
      var result = await new PostgresRealmAuthority(connection).AcceptHotspotWithTierAsync(accountId, request.HotspotId, request.RequestId, avatarLevel, ct);
        if (result.Code == RealmResultCode.Success && result.Receipt is not null) { await using var receiptDb = new NpgsqlConnection(connection); await receiptDb.OpenAsync(ct); await using var receipt = new NpgsqlCommand("INSERT INTO realm_receipt(account_id,request_id,payload_hash,receipt_id,response_json) VALUES($1,$2,$3,$4,'{}') ON CONFLICT DO NOTHING", receiptDb); receipt.Parameters.AddWithValue(accountId); receipt.Parameters.AddWithValue(request.RequestId); receipt.Parameters.AddWithValue(request.HotspotId); receipt.Parameters.AddWithValue(result.Receipt.ReceiptId); await receipt.ExecuteNonQueryAsync(ct); }
        return result.Code == RealmResultCode.AlreadyClaimed ? new { errorCode = "ALREADY_CLAIMED", requestId = request.RequestId } : result.Code == RealmResultCode.Conflict ? new { errorCode = "NOT_ELIGIBLE", requiredTier = await RequiredTierForHotspot(connection, request.HotspotId, ct), requestId = request.RequestId } : result;
    }

    private static async Task<object> StartMarchAsync(string connection, string accountId, WorldMapMarchRequest request, ProgressionSnapshot progression, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CargoId) || string.IsNullOrWhiteSpace(request.LocationId) || string.IsNullOrWhiteSpace(request.RequestId)) return new { errorCode = "INVALID_REQUEST" };
        var required = await RequiredTierForLocation(connection, request.LocationId, ct);
        if ((progression.AvatarLevel ?? 0) < NpcTier.MinimumLevel(required)) return new { errorCode = "NOT_ELIGIBLE", requiredTier = required, requestId = request.RequestId };
        var maxSlots = MaxSlots(progression);
        if (request.Slot > maxSlots) return new { errorCode = "NOT_ELIGIBLE", reason = "SLOT_LOCKED", maxSlots, requestId = request.RequestId };
        return await new PostgresRealmAuthority(connection).StartMarchAsync(accountId, request.CargoId, request.RequestId, request.Slot, request.LocationId, request.Kind, progression, maxSlots, DateTimeOffset.UtcNow, ct);
    }

    private static async Task<int> RequiredTierForHotspot(string connection, string hotspotId, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync(ct); await using var command = new NpgsqlCommand("SELECT zone FROM realm_hotspot WHERE day_key=current_date AND hotspot_id=$1", db); command.Parameters.AddWithValue(hotspotId); return NpcTier.RequiredForZone(await command.ExecuteScalarAsync(ct) as string ?? "Central");
    }

    private static async Task<int> RequiredTierForLocation(string connection, string locationId, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync(ct); await using var command = new NpgsqlCommand("SELECT zone FROM realm_cell WHERE location_id=$1", db); command.Parameters.AddWithValue(locationId); return NpcTier.RequiredForZone(await command.ExecuteScalarAsync(ct) as string ?? "Central");
    }

    private static async Task<object> GetOfferAsync(string connection, string accountId, int sector, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await using var existing = new NpgsqlCommand("SELECT offer_id,candidates,expires_utc FROM realm_offer WHERE account_id=$1 AND used=false AND expires_utc>now() FOR UPDATE", db, tx); existing.Parameters.AddWithValue(accountId); await using var er = await existing.ExecuteReaderAsync(ct); if (await er.ReadAsync(ct)) { var json = er.GetFieldValue<JsonDocument>(1).RootElement.Clone(); var result = new { offerId = er.GetString(0), candidates = json, expiresUtcMs = new DateTimeOffset(er.GetDateTime(2)).ToUnixTimeMilliseconds(), serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }; await er.CloseAsync(); await tx.CommitAsync(ct); return result; } await er.CloseAsync();
        await using var query = new NpgsqlCommand("SELECT location_id,x,y FROM realm_cell WHERE sector=$1 AND legal_placement=true AND owner_account_id IS NULL ORDER BY location_id LIMIT 3 FOR UPDATE SKIP LOCKED", db, tx); query.Parameters.AddWithValue(sector); await using var reader = await query.ExecuteReaderAsync(ct); var candidates = new List<object>(); while (await reader.ReadAsync(ct)) candidates.Add(new { locationId = reader.GetString(0), x = reader.GetInt32(1), y = reader.GetInt32(2) }); await reader.CloseAsync(); if (candidates.Count != 3) { await tx.RollbackAsync(ct); return new { errorCode = "AUTHORITY_UNAVAILABLE", serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }; }
        var offerId = Guid.NewGuid().ToString("N"); var expires = DateTime.UtcNow.AddMinutes(10); var candidateJson = JsonSerializer.Serialize(candidates); await using var insert = new NpgsqlCommand("INSERT INTO realm_offer(account_id,offer_id,sector,candidates,expires_utc) VALUES($1,$2,$3,$4::jsonb,$5)", db, tx); insert.Parameters.AddWithValue(accountId); insert.Parameters.AddWithValue(offerId); insert.Parameters.AddWithValue(sector); insert.Parameters.AddWithValue(candidateJson); insert.Parameters.AddWithValue(expires); await insert.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return new { offerId, candidates, expiresUtcMs = new DateTimeOffset(expires).ToUnixTimeMilliseconds(), serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
    }

    private static async Task<object> ScoutAsync(string connection, string accountId, WorldMapScoutRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.LocationId)) return new { errorCode = "INVALID_REQUEST" };
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync(ct); await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var payloadHash = request.LocationId;
        await using var replay = new NpgsqlCommand("SELECT payload_hash,response_json FROM realm_receipt WHERE account_id=$1 AND request_id=$2 FOR UPDATE", db, tx); replay.Parameters.AddWithValue(accountId); replay.Parameters.AddWithValue(request.RequestId); await using var replayReader = await replay.ExecuteReaderAsync(ct); if (await replayReader.ReadAsync(ct)) { var storedHash = replayReader.GetString(0); var storedResponse = replayReader.GetFieldValue<JsonDocument>(1).RootElement.Clone(); await replayReader.CloseAsync(); if (!string.Equals(storedHash, payloadHash, StringComparison.Ordinal)) { await tx.RollbackAsync(ct); return new { errorCode = "CONFLICT", requestId = request.RequestId }; } await tx.CommitAsync(ct); return storedResponse; } await replayReader.CloseAsync();
        await using var validLocation = new NpgsqlCommand("SELECT 1 FROM realm_cell WHERE location_id=$1", db, tx); validLocation.Parameters.AddWithValue(request.LocationId); if (await validLocation.ExecuteScalarAsync(ct) is null) { await tx.RollbackAsync(ct); return new { errorCode = "INVALID_REQUEST", requestId = request.RequestId }; }
        await using var ensureAction = new NpgsqlCommand("INSERT INTO realm_frontier_action(account_id,current_action,last_accrual_utc) VALUES($1,60,now()) ON CONFLICT DO NOTHING", db, tx); ensureAction.Parameters.AddWithValue(accountId); await ensureAction.ExecuteNonQueryAsync(ct);
        await using var action = new NpgsqlCommand("SELECT current_action FROM realm_frontier_action WHERE account_id=$1 FOR UPDATE", db, tx); action.Parameters.AddWithValue(accountId); var current = Convert.ToInt32(await action.ExecuteScalarAsync(ct));
        if (current < 2) { await tx.RollbackAsync(ct); return new { errorCode = "NOT_ENOUGH_ACTION" }; }
        await using var count = new NpgsqlCommand("SELECT count(*) FROM realm_fog WHERE account_id=$1 AND revealed_utc::date=current_date", db, tx); count.Parameters.AddWithValue(accountId); if (Convert.ToInt32(await count.ExecuteScalarAsync(ct)) >= 2) { await tx.RollbackAsync(ct); return new { errorCode = "NOT_ELIGIBLE" }; }
        await using var insert = new NpgsqlCommand("INSERT INTO realm_fog(account_id,location_id) VALUES($1,$2) ON CONFLICT DO NOTHING", db, tx); insert.Parameters.AddWithValue(accountId); insert.Parameters.AddWithValue(request.LocationId); await insert.ExecuteNonQueryAsync(ct); await using var debit = new NpgsqlCommand("UPDATE realm_frontier_action SET current_action=current_action-2,version=version+1 WHERE account_id=$1", db, tx); debit.Parameters.AddWithValue(accountId); await debit.ExecuteNonQueryAsync(ct); var response = new { code = "Success", requestId = request.RequestId, receiptId = Guid.NewGuid().ToString("N"), revealRadius = 1, serverUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }; var responseJson = JsonSerializer.Serialize(response); await using var receipt = new NpgsqlCommand("INSERT INTO realm_receipt(account_id,request_id,payload_hash,receipt_id,response_json) VALUES($1,$2,$3,$4,$5::jsonb) ON CONFLICT DO NOTHING", db, tx); receipt.Parameters.AddWithValue(accountId); receipt.Parameters.AddWithValue(request.RequestId); receipt.Parameters.AddWithValue(payloadHash); receipt.Parameters.AddWithValue(response.receiptId); receipt.Parameters.AddWithValue(responseJson); await receipt.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return response;
    }
}

public sealed record WorldMapStateRequest;
public sealed record WorldMapOverviewRequest;
public sealed record WorldMapTileRequest(string LocationId);
public sealed record WorldMapOfferRequest(int Sector);
public sealed record WorldMapScoutRequest(string LocationId, string RequestId, long ExpectedStateVersion);
public sealed record WorldMapHotspotRequest(string HotspotId, string RequestId);
public sealed record WorldMapMarchRequest(string CargoId, string LocationId, string RequestId, int Slot = 1, string Kind = "hotspot");
public sealed record WorldMapChunkKey(int ChunkX, int ChunkY);
public sealed record WorldMapChunksRequest(IReadOnlyList<WorldMapChunkKey> Chunks);
