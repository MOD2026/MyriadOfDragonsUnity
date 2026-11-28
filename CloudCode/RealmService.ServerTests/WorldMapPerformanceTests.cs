using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.ServerTests;

/// <summary>Pins the behaviour of the world-map read caches, pool defaults and overload mapping added for the 1,000-player load fixes.</summary>
[TestFixture]
[NonParallelizable]
public sealed class WorldMapPerformanceTests
{
    private static string Connection => MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection;

    [SetUp]
    public async Task SetUp()
    {
        WorldMapCache.Clear();
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS realm_hotspot_claim(account_id text NOT NULL,day_key date NOT NULL,hotspot_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,day_key,hotspot_id)); ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS claim_receipt_id text NULL; CREATE TABLE IF NOT EXISTS realm_grant_receipt(receipt_id text PRIMARY KEY,account_id text NOT NULL,request_id text NOT NULL,kind text NOT NULL,payload jsonb NOT NULL,acknowledged boolean NOT NULL DEFAULT false,created_utc timestamptz NOT NULL DEFAULT now(),UNIQUE(account_id,request_id)); TRUNCATE realm_receipt,realm_base,realm_march_lock; UPDATE realm_cell SET owner_account_id=NULL WHERE owner_account_id IS NOT NULL", db);
        await command.ExecuteNonQueryAsync();
    }

    [TearDown]
    public void TearDown() => WorldMapCache.Clear();

    [Test]
    public async Task ChunkResponseKeepsTheLegacyWireShapeAndIsServedFromTheCache()
    {
        using var client = CreateClient("perf-chunks");
        var response = await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = new[] { new { chunkX = 1, chunkY = 0 }, new { chunkX = 0, chunkY = 0 } } });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        Assert.That(body.RootElement.GetProperty("serverUtcMs").GetInt64(), Is.GreaterThan(0));
        var chunks = body.RootElement.GetProperty("chunks");
        Assert.That(chunks.GetArrayLength(), Is.EqualTo(2));
        Assert.That(chunks[0].GetProperty("chunkX").GetInt32(), Is.EqualTo(1), "request order is preserved");

        // Reference: the exact text the previous per-request serializer produced (anonymous objects, default options).
        var reference = new List<object>();
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            foreach (var (cx, cy) in new[] { (1, 0), (0, 0) })
            {
                var cells = new List<object>();
                await using var query = new NpgsqlCommand("SELECT location_id,x,y,sector,zone,owner_account_id,occupancy_version FROM realm_cell WHERE x >= $1 AND x < $2 AND y >= $3 AND y < $4 ORDER BY y,x", db);
                query.Parameters.AddWithValue(cx * 20);
                query.Parameters.AddWithValue((cx + 1) * 20);
                query.Parameters.AddWithValue(cy * 20);
                query.Parameters.AddWithValue((cy + 1) * 20);
                await using var reader = await query.ExecuteReaderAsync();
                while (await reader.ReadAsync()) cells.Add(new { locationId = reader.GetString(0), x = reader.GetInt32(1), y = reader.GetInt32(2), sector = reader.GetInt32(3), zone = reader.GetString(4), occupancy = reader.IsDBNull(5) ? "Empty" : "Other", version = reader.GetInt64(6) });
                reference.Add(new { chunkX = cx, chunkY = cy, cells });
            }
        }

        Assert.That(chunks.GetRawText(), Is.EqualTo(JsonSerializer.Serialize(reference)));

        // A second read inside the TTL must be answered without the database: drop the table's rows out from under it.
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var rename = new NpgsqlCommand("ALTER TABLE realm_cell RENAME TO realm_cell_hidden", db);
            await rename.ExecuteNonQueryAsync();
            try
            {
                var cached = await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = new[] { new { chunkX = 1, chunkY = 0 } } });
                Assert.That(cached.StatusCode, Is.EqualTo(HttpStatusCode.OK), "served from the cache while the table is unavailable");
                using var cachedBody = JsonDocument.Parse(await cached.Content.ReadAsStringAsync());
                Assert.That(cachedBody.RootElement.GetProperty("chunks")[0].GetProperty("cells").GetArrayLength(), Is.EqualTo(400));
            }
            finally
            {
                await using var restore = new NpgsqlCommand("ALTER TABLE realm_cell_hidden RENAME TO realm_cell", db);
                await restore.ExecuteNonQueryAsync();
            }
        }
    }

    [Test]
    public async Task SuccessfulRelocationInvalidatesTheCachedChunk()
    {
        string location;
        int x, y;
        long mapVersion;
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var pick = new NpgsqlCommand("SELECT location_id,x,y FROM realm_cell WHERE legal_placement AND owner_account_id IS NULL ORDER BY location_id LIMIT 1", db);
            await using (var reader = await pick.ExecuteReaderAsync())
            {
                Assert.That(await reader.ReadAsync(), Is.True, "test database must have a legal empty cell");
                location = reader.GetString(0);
                x = reader.GetInt32(1);
                y = reader.GetInt32(2);
            }

            await using var version = new NpgsqlCommand("SELECT map_version FROM realm_state WHERE realm_id='proof-realm-300'", db);
            mapVersion = (long)(await version.ExecuteScalarAsync())!;
        }

        using var client = CreateClient("perf-relocate");
        var chunk = new { chunkX = x / 20, chunkY = y / 20 };
        string OccupancyOf(JsonDocument doc) => doc.RootElement.GetProperty("chunks")[0].GetProperty("cells").EnumerateArray().First(cell => cell.GetProperty("locationId").GetString() == location).GetProperty("occupancy").GetString()!;
        using (var before = JsonDocument.Parse(await (await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = new[] { chunk } })).Content.ReadAsStringAsync()))
            Assert.That(OccupancyOf(before), Is.EqualTo("Empty"));

        var relocated = await WorldMapEndpoints.PlaceOrRelocateAsync(RealmConnectionPool.WithDefaults(Connection), new PlaceOrRelocateRequest { AccountId = "perf-relocate", TargetLocationId = location, ExpectedMapVersion = mapVersion, RequestId = "perf-relocate-1", PayloadHash = "perf-relocate-1" }, CancellationToken.None);
        Assert.That(relocated.Code, Is.EqualTo(RealmResultCode.Success));

        using var after = JsonDocument.Parse(await (await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = new[] { chunk } })).Content.ReadAsStringAsync());
        Assert.That(OccupancyOf(after), Is.EqualTo("Other"), "the write made by this process must not be hidden by the cache");
    }

    [Test]
    public async Task OverviewIsCachedWithinTtlAndKeepsItsShape()
    {
        var first = await WorldMapCache.GetOverviewAsync(Connection);
        var second = await WorldMapCache.GetOverviewAsync(Connection);
        Assert.That(first, Is.Not.Null);
        Assert.That(second, Is.SameAs(first));
        Assert.That(first!.ChunkCountsByZone.Values.Sum(), Is.GreaterThan(0));
        Assert.That(first.PlayerCount, Is.EqualTo(first.CastleDots.Count));
    }

    [Test]
    public async Task ClaimOfAnUnknownCargoReturnsNotFoundInsteadOfThrowing()
    {
        var authority = new GrantAuthority(Connection);
        var receipt = await authority.ClaimHotspotAsync("perf-claim", "cargo-that-does-not-exist", "perf-claim-1", DateTimeOffset.UtcNow, 30);
        Assert.That(receipt.Code, Is.EqualTo("NOT_FOUND"));

        using var client = CreateClient("perf-claim");
        var response = await client.PostAsJsonAsync("/v1/worldmap/march/claim", new { cargoId = "cargo-that-does-not-exist", requestId = "perf-claim-2" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("NOT_FOUND"));
    }

    [Test]
    public void PoolSizeDefaultIsAppliedOnlyWhenTheConnectionStringDoesNotSetOne()
    {
        Environment.SetEnvironmentVariable("REALM_PG_MAX_POOL", null);
        Assert.That(new NpgsqlConnectionStringBuilder(RealmConnectionPool.WithDefaults("Host=h;Database=d;Username=u")).MaxPoolSize, Is.EqualTo(RealmConnectionPool.DefaultMaxPoolSize));
        Assert.That(new NpgsqlConnectionStringBuilder(RealmConnectionPool.WithDefaults("Host=h;Database=d;Username=u;Maximum Pool Size=7")).MaxPoolSize, Is.EqualTo(7));
        Assert.That(new NpgsqlConnectionStringBuilder(RealmConnectionPool.WithDefaults("Host=h;Database=d;Username=u;MaxPoolSize=9")).MaxPoolSize, Is.EqualTo(9));
        Environment.SetEnvironmentVariable("REALM_PG_MAX_POOL", "12");
        try
        {
            Assert.That(new NpgsqlConnectionStringBuilder(RealmConnectionPool.WithDefaults("Host=h;Database=d;Username=u")).MaxPoolSize, Is.EqualTo(12));
        }
        finally
        {
            Environment.SetEnvironmentVariable("REALM_PG_MAX_POOL", null);
        }

        Assert.That(RealmConnectionPool.WithDefaults("not a connection string ;;="), Is.Not.Null);
    }

    [Test]
    public async Task PoolExhaustionBecomes503WithRetryAfterAndOtherErrorsStillPropagate()
    {
        var middleware = new DatabaseOverloadMiddleware(_ => throw new NpgsqlException("pool exhausted", new TimeoutException()));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(context, NullLogger<DatabaseOverloadMiddleware>.Instance);
        Assert.That(context.Response.StatusCode, Is.EqualTo(503));
        Assert.That(context.Response.Headers["Retry-After"].ToString(), Is.Not.Empty);

        var unrelated = new DatabaseOverloadMiddleware(_ => throw new InvalidOperationException("boom"));
        Assert.ThrowsAsync<InvalidOperationException>(() => unrelated.InvokeAsync(new DefaultHttpContext(), NullLogger<DatabaseOverloadMiddleware>.Instance));
    }

    private static HttpClient CreateClient(string account)
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "world-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", Connection);
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "world-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return client;
    }
}
