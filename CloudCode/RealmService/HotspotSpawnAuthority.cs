using System.Security.Cryptography;
using System.Text;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record HotspotSpawnResult(string Code, DateTime Date, int Spawned, int Skipped, bool Replayed);

public sealed class HotspotSpawnAuthority
{
    private readonly string connectionString;

    public HotspotSpawnAuthority(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<HotspotSpawnResult> SpawnHotspotsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var day = nowUtc.UtcDateTime.Date;
        var seed = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"proof-realm-300|{day:yyyy-MM-dd}"))).ToLowerInvariant();
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var existing = new NpgsqlCommand("SELECT count(*) FROM realm_hotspot WHERE day_key=$1::date", db, transaction);
        existing.Parameters.AddWithValue(day);
        if (Convert.ToInt32(await existing.ExecuteScalarAsync(cancellationToken)) > 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return new HotspotSpawnResult("Success", day, 0, 0, true);
        }

        await using var expire = new NpgsqlCommand("DELETE FROM realm_hotspot WHERE day_key<>$1::date", db, transaction);
        expire.Parameters.AddWithValue(day);
        await expire.ExecuteNonQueryAsync(cancellationToken);
        var cells = await ReadCellsAsync(db, transaction, cancellationToken);
        var bases = await ReadPointsAsync(db, transaction, "SELECT c.x,c.y FROM realm_cell c WHERE c.owner_account_id IS NOT NULL", cancellationToken);
        var occupiedEnclavePoints = await ReadPointsAsync(db, transaction, "SELECT origin_x,origin_y FROM realm_enclave_plot WHERE occupied_by_guild_id IS NOT NULL", cancellationToken);
        var selected = new List<CellCandidate>();
        var skipped = 0;
        foreach (var row in EconomyConfigProvider.Current.HotspotSpawns.OrderByDescending(item => item.Tier))
        {
            var totalCells = cells.Count;
            var desired = Math.Max(1, (int)Math.Round(row.BaseCount * totalCells / 160000d, MidpointRounding.AwayFromZero));
            var candidates = cells.Where(cell => cell.Zone == row.Zone && DistanceFromCenter(cell) >= row.MinRadius && DistanceFromCenter(cell) <= row.MaxRadius)
                .Select(cell => new { Cell = cell, Hash = Hash(seed, cell.LocationId) })
                .OrderBy(item => item.Hash, StringComparer.Ordinal)
                .ToList();
            foreach (var candidate in candidates)
            {
                if (selected.Count(item => item.Zone == row.Zone) >= desired) break;
                if (candidate.Cell.Sector < 0 || selected.Any(item => item.Sector == candidate.Cell.Sector)) continue;
                if (bases.Any(point => GridDistance(point, candidate.Cell) <= row.ClearanceCells) || occupiedEnclavePoints.Any(point => GridDistance(point, candidate.Cell) <= row.ClearanceCells)) continue;
                if (selected.Any(item => GridDistance(item, candidate.Cell) <= row.ClearanceCells)) continue;
                selected.Add(candidate.Cell);
            }
            skipped += Math.Max(0, desired - selected.Count(item => item.Zone == row.Zone));
        }

        foreach (var cell in selected)
        {
            var hotspotId = $"{day:yyyyMMdd}-{cell.LocationId}";
            await using var insert = new NpgsqlCommand("INSERT INTO realm_hotspot(day_key,hotspot_id,sector,zone,seed) VALUES($1::date,$2,$3,$4,$5)", db, transaction);
            insert.Parameters.AddWithValue(day);
            insert.Parameters.AddWithValue(hotspotId);
            insert.Parameters.AddWithValue(cell.Sector);
            insert.Parameters.AddWithValue(cell.Zone);
            insert.Parameters.AddWithValue(seed);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return new HotspotSpawnResult("Success", day, selected.Count, skipped, false);
    }

    private static string Hash(string seed, string locationId) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed + "|" + locationId))).ToLowerInvariant();
    private static double DistanceFromCenter(CellCandidate cell) => Math.Sqrt(Math.Pow(cell.X - 199.5, 2) + Math.Pow(cell.Y - 199.5, 2));
    private static double GridDistance((int X, int Y) point, CellCandidate cell) => Math.Max(Math.Abs(point.X - cell.X), Math.Abs(point.Y - cell.Y));
    private static double GridDistance(CellCandidate first, CellCandidate second) => Math.Max(Math.Abs(first.X - second.X), Math.Abs(first.Y - second.Y));

    private static async Task<List<CellCandidate>> ReadCellsAsync(NpgsqlConnection db, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        var result = new List<CellCandidate>();
        await using var command = new NpgsqlCommand("SELECT location_id,x,y,sector,zone FROM realm_cell WHERE legal_placement=true", db, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(new CellCandidate(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetString(4)));
        return result;
    }

    private static async Task<List<(int X, int Y)>> ReadPointsAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        var result = new List<(int X, int Y)>();
        await using var command = new NpgsqlCommand(sql, db, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add((reader.GetInt32(0), reader.GetInt32(1)));
        return result;
    }

    private sealed record CellCandidate(string LocationId, int X, int Y, int Sector, string Zone);
}
