using System.Buffers;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

/// <summary>
/// Process-local, single-flight read caches for the world map. Chunk and overview data are identical for every
/// player (occupancy is only "Empty"/"Other"), so one database round trip per TTL window serves every caller instead
/// of one per request. Staleness is bounded by the TTL (and by <see cref="Invalidate"/> for writes made by this
/// process); clients already carry the per-cell <c>version</c> and the authority re-checks versions on every mutation.
/// </summary>
public static class WorldMapCache
{
    public const int MaxCachedChunkIndex = 63;
    private static readonly ConcurrentDictionary<string, Item<byte[]>> Chunks = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Item<OverviewSnapshot?>> Overviews = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Item<Dictionary<string, int>>> ZoneChunkCounts = new(StringComparer.Ordinal);

    private sealed record Item<T>(long CreatedMs, Task<T> Value);
    public sealed record OverviewSnapshot(long MapVersion, long OccupancyVersion, Dictionary<string, int> ChunkCountsByZone, int PlayerCount, List<object> CastleDots);

    public static long ChunkTtlMs => ReadMs("REALM_MAP_CHUNK_CACHE_MS", 2000);
    public static long OverviewTtlMs => ReadMs("REALM_MAP_OVERVIEW_CACHE_MS", 5000);
    // The number of 20x20 chunks per zone is a property of the map, not of play; refresh it rarely and on a map_version change.
    private static long ZoneCountsTtlMs => ReadMs("REALM_MAP_ZONE_COUNTS_CACHE_MS", 600000);

    /// <summary>Drops cached map data for a database after this process changed occupancy.</summary>
    public static void Invalidate(string connection)
    {
        Clear();
    }

    public static void Clear()
    {
        Chunks.Clear();
        Overviews.Clear();
        ZoneChunkCounts.Clear();
    }

    private static long ReadMs(string name, long fallback) => long.TryParse(Environment.GetEnvironmentVariable(name), out var value) && value >= 0 ? value : fallback;

    // ------------------------------------------------------------------ chunks

    /// <summary>Returns the pre-serialized JSON object for each requested chunk, in request order.</summary>
    public static async Task<byte[][]> GetChunkFragmentsAsync(string connection, IReadOnlyList<WorldMapChunkKey> keys)
    {
        var ttl = ChunkTtlMs;
        var now = Environment.TickCount64;
        var results = new Task<byte[]>[keys.Count];
        var owned = new List<(int Index, WorldMapChunkKey Key, string CacheKey, Item<byte[]> Item, TaskCompletionSource<byte[]> Source)>();
        var uncached = new List<(int Index, WorldMapChunkKey Key)>();
        for (var index = 0; index < keys.Count; index++)
        {
            var key = keys[index];
            if (ttl == 0 || key.ChunkX < 0 || key.ChunkY < 0 || key.ChunkX > MaxCachedChunkIndex || key.ChunkY > MaxCachedChunkIndex)
            {
                uncached.Add((index, key));
                continue;
            }

            var cacheKey = connection + "\u001f" + key.ChunkX + "," + key.ChunkY;
            while (true)
            {
                var found = Chunks.TryGetValue(cacheKey, out var existing);
                if (found && now - existing!.CreatedMs < ttl) { results[index] = existing.Value; break; }
                var source = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                var fresh = new Item<byte[]>(now, source.Task);
                if (found ? Chunks.TryUpdate(cacheKey, fresh, existing!) : Chunks.TryAdd(cacheKey, fresh))
                {
                    owned.Add((index, key, cacheKey, fresh, source));
                    results[index] = source.Task;
                    break;
                }
            }
        }

        if (owned.Count > 0 || uncached.Count > 0)
        {
            var wanted = owned.Select(o => o.Key).Concat(uncached.Select(u => u.Key)).ToList();
            try
            {
                // Cache fills are shared by concurrent callers, so they must not be cancelled by one caller's disconnect.
                var fragments = await FetchFragmentsAsync(connection, wanted, CancellationToken.None);
                foreach (var o in owned) o.Source.SetResult(fragments[(o.Key.ChunkX, o.Key.ChunkY)]);
                foreach (var u in uncached) results[u.Index] = Task.FromResult(fragments[(u.Key.ChunkX, u.Key.ChunkY)]);
            }
            catch (Exception exception)
            {
                foreach (var o in owned)
                {
                    Chunks.TryRemove(new KeyValuePair<string, Item<byte[]>>(o.CacheKey, o.Item));
                    o.Source.SetException(exception);
                }
                throw;
            }
        }

        await Task.WhenAll(results);
        return results.Select(task => task.Result).ToArray();
    }

    private static async Task<Dictionary<(int, int), byte[]>> FetchFragmentsAsync(string connection, List<WorldMapChunkKey> keys, CancellationToken ct)
    {
        var distinct = keys.Distinct().ToList();
        var cells = distinct.ToDictionary(key => (key.ChunkX, key.ChunkY), _ => new List<CellRow>());
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync(ct);
        var values = string.Join(",", distinct.Select((_, index) => $"(@cx{index},@cy{index})"));
        await using var command = new NpgsqlCommand($"WITH requested(chunk_x,chunk_y) AS (VALUES {values}) SELECT r.chunk_x,r.chunk_y,c.location_id,c.x,c.y,c.sector,c.zone,c.owner_account_id IS NOT NULL,c.occupancy_version FROM requested r JOIN realm_cell c ON c.x >= r.chunk_x * 20 AND c.x < (r.chunk_x + 1) * 20 AND c.y >= r.chunk_y * 20 AND c.y < (r.chunk_y + 1) * 20 ORDER BY r.chunk_y,r.chunk_x,c.y,c.x", db);
        for (var index = 0; index < distinct.Count; index++)
        {
            command.Parameters.AddWithValue($"cx{index}", distinct[index].ChunkX);
            command.Parameters.AddWithValue($"cy{index}", distinct[index].ChunkY);
        }

        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                cells[(reader.GetInt32(0), reader.GetInt32(1))].Add(new CellRow(reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetString(6), reader.GetBoolean(7), reader.GetInt64(8), null, null));
            }
        }

        return cells.ToDictionary(pair => pair.Key, pair => SerializeChunk(pair.Key.Item1, pair.Key.Item2, pair.Value));
    }

    private readonly record struct CellRow(string LocationId, int X, int Y, int Sector, string Zone, bool Owned, long Version, string? OwnerName, string? GuildTag);

    /// <summary>Same wire shape as the previous per-request serializer: {"chunkX","chunkY","cells":[{locationId,x,y,sector,zone,occupancy,version}]}.</summary>
    private static byte[] SerializeChunk(int chunkX, int chunkY, List<CellRow> cells)
    {
        var buffer = new ArrayBufferWriter<byte>(cells.Count * 112 + 64);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("chunkX", chunkX);
            writer.WriteNumber("chunkY", chunkY);
            writer.WriteStartArray("cells");
            foreach (var cell in cells)
            {
                writer.WriteStartObject();
                writer.WriteString("locationId", cell.LocationId);
                writer.WriteNumber("x", cell.X);
                writer.WriteNumber("y", cell.Y);
                writer.WriteNumber("sector", cell.Sector);
                writer.WriteString("zone", cell.Zone);
                writer.WriteString("occupancy", cell.Owned ? "Other" : "Empty");
                writer.WriteNumber("version", cell.Version);
                if (cell.OwnerName is not null) writer.WriteString("ownerName", cell.OwnerName);
                if (cell.GuildTag is not null) writer.WriteString("guildTag", cell.GuildTag);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    // ------------------------------------------------------------------ overview

    public static async Task<OverviewSnapshot?> GetOverviewAsync(string connection)
    {
        var ttl = OverviewTtlMs;
        if (ttl == 0) return await LoadOverviewAsync(connection);
        var now = Environment.TickCount64;
        Task<OverviewSnapshot?> task;
        while (true)
        {
            var found = Overviews.TryGetValue(connection, out var existing);
            if (found && now - existing!.CreatedMs < ttl) { task = existing.Value; break; }
            var completion = new TaskCompletionSource<OverviewSnapshot?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var item = new Item<OverviewSnapshot?>(now, completion.Task);
            if (found ? Overviews.TryUpdate(connection, item, existing!) : Overviews.TryAdd(connection, item))
            {
                task = completion.Task;
                _ = FillOverviewAsync(connection, item, completion);
                break;
            }
        }

        return await task;
    }

    private static async Task FillOverviewAsync(string connection, Item<OverviewSnapshot?> item, TaskCompletionSource<OverviewSnapshot?> completion)
    {
        try
        {
            var loaded = await LoadOverviewAsync(connection);
            if (loaded is null) Overviews.TryRemove(new KeyValuePair<string, Item<OverviewSnapshot?>>(connection, item));
            completion.SetResult(loaded);
        }
        catch (Exception exception)
        {
            Overviews.TryRemove(new KeyValuePair<string, Item<OverviewSnapshot?>>(connection, item));
            completion.SetException(exception);
        }
    }

    private static async Task<OverviewSnapshot?> LoadOverviewAsync(string connection)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        long mapVersion;
        long occupancyVersion;
        await using (var state = new NpgsqlCommand("SELECT map_version,occupancy_version FROM realm_state WHERE realm_id='proof-realm-300'", db))
        await using (var reader = await state.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync()) return null;
            mapVersion = reader.GetInt64(0);
            occupancyVersion = reader.GetInt64(1);
        }

        var chunkCounts = await GetZoneChunkCountsAsync(db, connection, mapVersion);
        int playerCount;
        await using (var players = new NpgsqlCommand("SELECT count(*) FROM realm_base", db)) playerCount = Convert.ToInt32(await players.ExecuteScalarAsync());
        var dots = new List<object>();
        await using (var castles = new NpgsqlCommand("SELECT b.location_id,c.x,c.y FROM realm_base b JOIN realm_cell c ON c.location_id=b.location_id ORDER BY b.location_id", db))
        await using (var reader = await castles.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync()) dots.Add(new { locationId = reader.GetString(0), x = reader.GetInt32(1), y = reader.GetInt32(2) });
        }

        return new OverviewSnapshot(mapVersion, occupancyVersion, chunkCounts, playerCount, dots);
    }

    private static async Task<Dictionary<string, int>> GetZoneChunkCountsAsync(NpgsqlConnection db, string connection, long mapVersion)
    {
        var key = connection + "\u001f" + mapVersion;
        var now = Environment.TickCount64;
        if (ZoneChunkCounts.TryGetValue(key, out var existing) && now - existing.CreatedMs < ZoneCountsTtlMs && existing.Value.IsCompletedSuccessfully) return existing.Value.Result;
        // Distinct (zone, chunk) pairs first so the aggregate sorts at most a few thousand rows instead of the whole 160k-row table.
        var counts = new Dictionary<string, int>();
        await using var zones = new NpgsqlCommand("SELECT zone,count(*) FROM (SELECT DISTINCT zone,x/20 AS cx,y/20 AS cy FROM realm_cell) t GROUP BY zone ORDER BY zone", db);
        await using var reader = await zones.ExecuteReaderAsync();
        while (await reader.ReadAsync()) counts[reader.GetString(0)] = reader.GetInt32(1);
        ZoneChunkCounts[key] = new Item<Dictionary<string, int>>(now, Task.FromResult(counts));
        return counts;
    }
}

/// <summary>Writes cached chunk fragments straight to the response body: no per-request copy of the (hundreds of KB) payload.</summary>
internal sealed class ChunksJsonResult : IResult
{
    private static readonly byte[] Prefix = Encoding.UTF8.GetBytes("{\"chunks\":[");
    private static readonly byte[] Comma = { (byte)',' };
    private readonly byte[][] fragments;
    private readonly long serverUtcMs;

    public ChunksJsonResult(byte[][] fragments, long serverUtcMs)
    {
        this.fragments = fragments;
        this.serverUtcMs = serverUtcMs;
    }

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var suffix = Encoding.UTF8.GetBytes("],\"serverUtcMs\":" + serverUtcMs + "}");
        long length = Prefix.Length + suffix.Length + Math.Max(0, fragments.Length - 1);
        foreach (var fragment in fragments) length += fragment.Length;
        httpContext.Response.ContentType = "application/json; charset=utf-8";
        httpContext.Response.ContentLength = length;
        var writer = httpContext.Response.BodyWriter;
        writer.Write(Prefix);
        for (var index = 0; index < fragments.Length; index++)
        {
            if (index > 0) writer.Write(Comma);
            writer.Write(fragments[index]);
        }

        writer.Write(suffix);
        await writer.FlushAsync(httpContext.RequestAborted);
    }
}
