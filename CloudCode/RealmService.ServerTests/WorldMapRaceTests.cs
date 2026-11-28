using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.ServerTests;

/// <summary>Concurrency invariants behind load Scenario C: one relocation winner per cell, one claim winner per reward, no duplicate grants, no deadlock.</summary>
[TestFixture]
[NonParallelizable]
public sealed class WorldMapRaceTests
{
    // A bounded pool, as the service itself uses, so 100 concurrent callers queue instead of exhausting max_connections.
    private static string Connection => RealmConnectionPool.WithDefaults(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);

    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS realm_grant_receipt(receipt_id text PRIMARY KEY,account_id text NOT NULL,request_id text NOT NULL,kind text NOT NULL,payload jsonb NOT NULL,acknowledged boolean NOT NULL DEFAULT false,created_utc timestamptz NOT NULL DEFAULT now(),UNIQUE(account_id,request_id)); ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS claim_receipt_id text NULL; TRUNCATE realm_receipt,realm_base,realm_march_lock,realm_grant_receipt; UPDATE realm_cell SET owner_account_id=NULL WHERE owner_account_id IS NOT NULL", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task HundredConcurrentRelocationsToOneCellHaveExactlyOneWinner()
    {
        var (target, mapVersion, startVersion) = await PickFreeCellAsync(0);
        var authority = new PostgresRealmAuthority(Connection);
        var results = await RunConcurrentlyAsync(100, i => authority.PlaceOrRelocateBaseAsync(new PlaceOrRelocateRequest { AccountId = "race-" + i, TargetLocationId = target, ExpectedMapVersion = mapVersion, RequestId = "race-req-" + i, PayloadHash = "race-hash-" + i }));

        Assert.That(results.Count(r => r.Code == RealmResultCode.Success), Is.EqualTo(1), "exactly one relocation wins");
        Assert.That(results.Count(r => r.Code == RealmResultCode.Occupied), Is.EqualTo(99), "everyone else is told the cell is occupied (not stale, not an error)");
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM realm_cell WHERE location_id=$1 AND owner_account_id IS NOT NULL", target), Is.EqualTo(1L));
        Assert.That(await ScalarAsync(db, "SELECT occupancy_version FROM realm_cell WHERE location_id=$1", target), Is.EqualTo(startVersion + 1), "the cell version moves exactly once");
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM realm_receipt WHERE account_id LIKE 'race-%'"), Is.EqualTo(1L), "one receipt, no duplicate grant of the cell");
    }

    [Test]
    public async Task FiftyAccountsMovingIntoTenFreeCellsFillEachCellOnceAndNeverDeadlock()
    {
        var mapVersion = (long)(await ScalarOnceAsync("SELECT map_version FROM realm_state WHERE realm_id='proof-realm-300'"))!;
        var cells = new List<string>();
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var pick = new NpgsqlCommand("SELECT location_id FROM realm_cell WHERE legal_placement ORDER BY location_id LIMIT 60", db);
            await using var reader = await pick.ExecuteReaderAsync();
            while (await reader.ReadAsync()) cells.Add(reader.GetString(0));
        }

        Assert.That(cells.Count, Is.EqualTo(60));
        var homes = cells.Take(50).ToList();
        var free = cells.Skip(50).ToList();
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            for (var i = 0; i < 50; i++)
            {
                await using var own = new NpgsqlCommand("UPDATE realm_cell SET owner_account_id=$1 WHERE location_id=$2", db);
                own.Parameters.AddWithValue("mover-" + i);
                own.Parameters.AddWithValue(homes[i]);
                await own.ExecuteNonQueryAsync();
            }
        }

        long deadlocksBefore = (long)(await ScalarOnceAsync("SELECT deadlocks FROM pg_stat_database WHERE datname=current_database()"))!;
        var authority = new PostgresRealmAuthority(Connection);
        var results = await RunConcurrentlyAsync(50, i => authority.PlaceOrRelocateBaseAsync(new PlaceOrRelocateRequest { AccountId = "mover-" + i, CurrentLocationId = homes[i], TargetLocationId = free[i % 10], ExpectedMapVersion = mapVersion, RequestId = "move-req-" + i, PayloadHash = "move-hash-" + i }));

        Assert.That(results.Count(r => r.Code == RealmResultCode.Success), Is.EqualTo(10), "one mover per free cell");
        Assert.That(results.Count(r => r.Code == RealmResultCode.Occupied), Is.EqualTo(40));
        Assert.That(results.Count(r => r.Code == RealmResultCode.StaleVersion), Is.Zero, "StaleVersion here would mean a deadlock/serialization retry was exhausted");
        Assert.That((long)(await ScalarOnceAsync("SELECT deadlocks FROM pg_stat_database WHERE datname=current_database()"))! - deadlocksBefore, Is.Zero);
        Assert.That(await ScalarOnceAsync("SELECT count(*) FROM realm_cell WHERE owner_account_id IS NOT NULL"), Is.EqualTo(50L), "no account lost its cell and none holds two");
        Assert.That(await ScalarOnceAsync("SELECT count(DISTINCT owner_account_id) FROM realm_cell WHERE owner_account_id IS NOT NULL"), Is.EqualTo(50L));
    }

    [Test]
    public async Task HundredConcurrentClaimsOfOneRewardGrantItExactlyOnce()
    {
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var zone = new NpgsqlCommand("SELECT location_id FROM realm_cell WHERE zone='Outer' ORDER BY location_id LIMIT 1", db);
            var location = (string)(await zone.ExecuteScalarAsync())!;
            await using var seed = new NpgsqlCommand("INSERT INTO realm_march_lock(cargo_id,owner_account_id,expires_utc,location_id,march_slot,state,start_utc,end_utc) VALUES('race-cargo','race-owner',now() + interval '1 day',$1,1,'Delivered',now() - interval '1 hour',now() - interval '30 minutes')", db);
            seed.Parameters.AddWithValue(location);
            await seed.ExecuteNonQueryAsync();
        }

        var authority = new GrantAuthority(Connection);
        var now = DateTimeOffset.UtcNow;
        // 50 attempts by the owning account with distinct request ids (a double-tap storm) and 50 by other accounts.
        var results = await RunConcurrentlyAsync(100, i => authority.ClaimHotspotAsync(i < 50 ? "race-owner" : "race-other-" + i, "race-cargo", "claim-req-" + i, now, 30));

        Assert.That(results.Count(r => r.Code == "Success"), Is.EqualTo(1), "exactly one claim wins");
        Assert.That(results.Count(r => r.Code == "CONFLICT"), Is.EqualTo(99), "every other claim is refused without an error");
        await using var verify = new NpgsqlConnection(Connection);
        await verify.OpenAsync();
        Assert.That(await ScalarAsync(verify, "SELECT count(*) FROM realm_grant_receipt WHERE kind='hotspot'"), Is.EqualTo(1L), "no duplicate grant");
        Assert.That(await ScalarAsync(verify, "SELECT state FROM realm_march_lock WHERE cargo_id=$1", "race-cargo"), Is.EqualTo("Claimed"));
        var winner = results.Single(r => r.Code == "Success");
        Assert.That(await ScalarAsync(verify, "SELECT claim_receipt_id FROM realm_march_lock WHERE cargo_id=$1", "race-cargo"), Is.EqualTo(winner.ReceiptId));
    }

    private static async Task<(string Location, long MapVersion, long CellVersion)> PickFreeCellAsync(int skip)
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var pick = new NpgsqlCommand("SELECT location_id,occupancy_version FROM realm_cell WHERE legal_placement AND owner_account_id IS NULL ORDER BY location_id OFFSET $1 LIMIT 1", db);
        pick.Parameters.AddWithValue(skip);
        await using var reader = await pick.ExecuteReaderAsync();
        Assert.That(await reader.ReadAsync(), Is.True, "test database must have a legal empty cell");
        var location = reader.GetString(0);
        var version = reader.GetInt64(1);
        await reader.CloseAsync();
        await using var map = new NpgsqlCommand("SELECT map_version FROM realm_state WHERE realm_id='proof-realm-300'", db);
        return (location, (long)(await map.ExecuteScalarAsync())!, version);
    }

    private static async Task<List<T>> RunConcurrentlyAsync<T>(int count, Func<int, Task<T>> operation)
    {
        var start = new TaskCompletionSource();
        var tasks = Enumerable.Range(0, count).Select(i => Task.Run(async () => { await start.Task; return await operation(i); })).ToArray();
        start.SetResult();
        return (await Task.WhenAll(tasks)).ToList();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, string sql, params object[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, db);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter);
        return await command.ExecuteScalarAsync();
    }

    private static async Task<object?> ScalarOnceAsync(string sql)
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        return await ScalarAsync(db, sql);
    }
}
