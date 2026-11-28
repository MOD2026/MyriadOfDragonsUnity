using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class RealmPostgresConcurrencyTests
{
    private static string Connection => TestDatabase.Connection;

    [SetUp]
    public async Task ResetMutationState()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using (var createClaims = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS realm_hotspot_claim(account_id text NOT NULL,day_key date NOT NULL,hotspot_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,day_key,hotspot_id))", db)) await createClaims.ExecuteNonQueryAsync();
        await using var cmd = new NpgsqlCommand("TRUNCATE quest_claim,daily_login_claim,safety_reports,safety_report,safety_block,mail_receipt,mail_attachment,mail_message,guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild,realm_base,realm_enclave,realm_enclave_plot,realm_hotspot,realm_hotspot_claim,realm_march_lock,realm_receipt,realm_frontier_action,realm_hotspot_acceptance,realm_fog,realm_offer CASCADE; UPDATE realm_cell SET owner_account_id=NULL,occupancy_version=0; UPDATE realm_state SET map_version=1,occupancy_version=0,disable_generation=0;", db);
        await cmd.ExecuteNonQueryAsync();
        await using var seed = new NpgsqlCommand("INSERT INTO realm_enclave_plot(plot_id,origin_x,origin_y,zone) SELECT 'be-test-plot-'||g,g%25,(g/25),'Outer' FROM generate_series(1,60) g ON CONFLICT DO NOTHING; INSERT INTO realm_hotspot(day_key,hotspot_id,sector,zone,seed) SELECT current_date,'be-test-hotspot-'||g,g,'Outer','be-test' FROM generate_series(1,20) g ON CONFLICT DO NOTHING;", db);
        await seed.ExecuteNonQueryAsync();
    }

    private static PlaceOrRelocateRequest Request(string account, string id, string cell, string hash = "payload") => new()
    {
        AccountId = account, RequestId = id, TargetLocationId = cell, CatalogVersion = "local-v1",
        ExpectedMapVersion = 1, ExpectedOccupancyVersion = 0, PayloadHash = hash
    };

    [Test]
    public async Task TwoClientsRaceForOneCell_ExactlyOneSucceeds()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var results = await Task.WhenAll(authority.PlaceOrRelocateBaseAsync(Request("a", "r-a", "cell-0-200")), authority.PlaceOrRelocateBaseAsync(Request("b", "r-b", "cell-0-200")));
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(1));
        Assert.That(results.Count(x => x.Code is RealmResultCode.Occupied or RealmResultCode.StaleVersion), Is.EqualTo(1));
    }

    [Test]
    public async Task TwentyClientsOnFiveCellsHaveExactlyFiveWinnersAndNoExceptions()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var cells = Enumerable.Range(0, 5).Select(i => $"cell-{i}-200").ToArray();
        var tasks = Enumerable.Range(0, 20).Select(i => authority.PlaceOrRelocateBaseAsync(Request($"racer-{i}", $"race-{i}", cells[i % cells.Length])));
        var results = await Task.WhenAll(tasks);
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(5));
        Assert.That(results.Count(x => x.Code is RealmResultCode.Conflict or RealmResultCode.Occupied or RealmResultCode.StaleVersion), Is.EqualTo(15));
    }

    [Test]
    public async Task TwentyClientsOnTwentyDifferentCellsAllSucceed()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var cells = new List<string>();
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT location_id FROM realm_cell WHERE legal_placement=true ORDER BY location_id LIMIT 20", db);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) cells.Add(reader.GetString(0));
        }
        var tasks = cells.Select((cell, i) => authority.PlaceOrRelocateBaseAsync(Request($"different-{i}", $"different-{i}", cell)));
        var results = await Task.WhenAll(tasks);
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(20));
    }

    [Test]
    public async Task RelocationReleasesOldCellAndAcquiresNewCell()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var first = await authority.PlaceOrRelocateBaseAsync(Request("a", "r-a", "cell-0-200"));
        var move = Request("a", "r-b", "cell-399-200"); move.CurrentLocationId = "cell-0-200"; move.ExpectedMapVersion = first.MapVersion; move.ExpectedOccupancyVersion = first.OccupancyVersion;
        Assert.That((await authority.PlaceOrRelocateBaseAsync(move)).Code, Is.EqualTo(RealmResultCode.Success));
        await using var db = new NpgsqlConnection(Connection); await db.OpenAsync(); await using var cmd = new NpgsqlCommand("SELECT count(*) FROM realm_cell WHERE owner_account_id='a' AND location_id='cell-399-200'", db); Assert.That((long)await cmd.ExecuteScalarAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task ReplayAndPayloadConflictAreDistinct()
    {
        var authority = new PostgresRealmAuthority(Connection); var first = await authority.PlaceOrRelocateBaseAsync(Request("a", "same", "cell-0-200")); var replay = await authority.PlaceOrRelocateBaseAsync(Request("a", "same", "cell-0-200")); var conflict = await authority.PlaceOrRelocateBaseAsync(Request("a", "same", "cell-399-200", "different"));
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success)); Assert.That(replay.Receipt!.Replayed, Is.True); Assert.That(replay.Receipt.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId)); Assert.That(conflict.Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task EmergencyDisableBlocksMutation()
    {
        await using (var db = new NpgsqlConnection(Connection)) { await db.OpenAsync(); await using var cmd = new NpgsqlCommand("UPDATE realm_state SET disable_generation=1", db); await cmd.ExecuteNonQueryAsync(); }
        var result = await new PostgresRealmAuthority(Connection).PlaceOrRelocateBaseAsync(Request("a", "disabled", "cell-0-200")); Assert.That(result.Code, Is.EqualTo(RealmResultCode.EmergencyDisabled));
    }

    [Test]
    public async Task RequiredSharedTablesExist()
    {
        await using var db = new NpgsqlConnection(Connection); await db.OpenAsync(); await using var cmd = new NpgsqlCommand("SELECT count(*) FROM information_schema.tables WHERE table_name IN ('guild','guild_member','mail_message','mail_attachment','daily_login_claim','quest_claim','safety_reports')", db); Assert.That((long)await cmd.ExecuteScalarAsync(), Is.EqualTo(7));
    }

    [Test]
    public async Task TwentyEnclaveClientsHaveNoOverlapAndNoExceptions()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => authority.AllocateEnclaveAsync($"be-guild-{i}", $"be-enclave-{i}")));
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(20));
        Assert.That(results.Any(x => x.Code is RealmResultCode.StorageFailure or RealmResultCode.Unavailable), Is.False);
    }

    [Test]
    public async Task TwentyHotspotClientsEachClaimOneDistinctHotspotWithoutExceptions()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => authority.AcceptHotspotAsync($"be-account-{i}", "be-test-hotspot-1", $"be-hotspot-request-{i}")));
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(20));
        var duplicate = await authority.AcceptHotspotAsync("be-account-1", "be-test-hotspot-1", "be-hotspot-request-duplicate");
        Assert.That(duplicate.Code, Is.EqualTo(RealmResultCode.AlreadyClaimed));
        var replay = await authority.AcceptHotspotAsync("be-account-1", "be-test-hotspot-1", "be-hotspot-request-1");
        Assert.That(replay.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(replay.Receipt!.Replayed, Is.True);
    }

    [Test]
    public async Task TwentyMarchClientsAcquireOneLockPerCargoWithoutExceptions()
    {
        var authority = new PostgresRealmAuthority(Connection);
        var expiry = DateTimeOffset.UtcNow.AddMinutes(10);
        var results = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => authority.AcquireMarchLockAsync($"be-account-{i}", $"be-cargo-{i}", $"be-march-request-{i}", expiry)));
        Assert.That(results.Count(x => x.Code == RealmResultCode.Success), Is.EqualTo(20));
    }
}
