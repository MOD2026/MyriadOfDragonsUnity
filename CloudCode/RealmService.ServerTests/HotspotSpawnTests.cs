using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.ServerTests;

[TestFixture]
[NonParallelizable]
public sealed class HotspotSpawnTests
{
    private static readonly DateTimeOffset DayOne = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await db.OpenAsync();
        foreach (var sql in new[]
        {
            "CREATE TABLE IF NOT EXISTS realm_hotspot_claim(account_id text NOT NULL,day_key date NOT NULL,hotspot_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,day_key,hotspot_id))",
            "TRUNCATE realm_hotspot_claim,realm_hotspot",
            "UPDATE realm_cell SET owner_account_id=NULL"
        })
        {
            await using var command = new NpgsqlCommand(sql, db);
            await command.ExecuteNonQueryAsync();
        }
    }

    [Test]
    public async Task SpawnUsesConfiguredCountsAndIsIdempotentForUtcDay()
    {
        var authority = new HotspotSpawnAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        var first = await authority.SpawnHotspotsAsync(DayOne);
        var second = await authority.SpawnHotspotsAsync(DayOne.AddHours(4));
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(first.Spawned, Is.GreaterThan(0));
        Assert.That(first.Spawned, Is.LessThanOrEqualTo(400));
        Assert.That(second.Spawned, Is.EqualTo(0));
    }

    [Test]
    public async Task NextUtcDayExpiresPreviousSetAndUsesDifferentSeed()
    {
        var authority = new HotspotSpawnAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await authority.SpawnHotspotsAsync(DayOne);
        var next = await authority.SpawnHotspotsAsync(DayOne.AddDays(1));
        Assert.That(next.Replayed, Is.False);
        await using var db = new NpgsqlConnection(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await db.OpenAsync();
        await using var count = new NpgsqlCommand("SELECT count(*) FROM realm_hotspot WHERE day_key=$1", db);
        count.Parameters.AddWithValue(DayOne.UtcDateTime.Date);
        Assert.That(Convert.ToInt32(await count.ExecuteScalarAsync()), Is.EqualTo(0));
    }

    [Test]
    public async Task SameHotspotCanBeClaimedOncePerAccountPerDay()
    {
        var authority = new HotspotSpawnAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await authority.SpawnHotspotsAsync(DayOne);
        await using var db = new NpgsqlConnection(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await db.OpenAsync();
        await using (var seed = new NpgsqlCommand("INSERT INTO realm_hotspot(day_key,hotspot_id,sector,zone,seed) VALUES(current_date,'spawn-claim-hotspot',0,'Outer','test') ON CONFLICT DO NOTHING", db)) await seed.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand("SELECT hotspot_id FROM realm_hotspot WHERE day_key=current_date ORDER BY hotspot_id LIMIT 1", db);
        var hotspotId = (string)(await command.ExecuteScalarAsync())!;
        var first = await new PostgresRealmAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection).AcceptHotspotAsync("spawn-owner", hotspotId, "spawn-claim-1");
        var second = await new PostgresRealmAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection).AcceptHotspotAsync("spawn-owner", hotspotId, "spawn-claim-2");
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(second.Code, Is.EqualTo(RealmResultCode.AlreadyClaimed));
    }
}
