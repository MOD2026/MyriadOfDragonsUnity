using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class WorldMapEndpointTests
{
    [SetUp]
    public async Task Reset()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var createClaims = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS realm_hotspot_claim(account_id text NOT NULL,day_key date NOT NULL,hotspot_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,day_key,hotspot_id))", db);
        await createClaims.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand("TRUNCATE realm_fog,realm_offer,realm_frontier_action,realm_receipt,realm_base,realm_hotspot,realm_hotspot_claim,realm_march_lock; UPDATE realm_cell SET owner_account_id=NULL,occupancy_version=0;", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task StateLazilyAccruesAndReturnsServerState()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO realm_frontier_action(account_id,current_action,last_accrual_utc) VALUES('world-state',58,now()-interval '60 minutes')", db);
            await command.ExecuteNonQueryAsync();
        }
        using var client = CreateClient("world-state");
        var response = await client.PostAsJsonAsync("/v1/worldmap/state", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("frontierAction").GetProperty("current").GetInt32(), Is.EqualTo(60));
        Assert.That(body.RootElement.GetProperty("frontierAction").GetProperty("cap").GetInt32(), Is.EqualTo(60));
        Assert.That(body.RootElement.GetProperty("serverUtcMs").GetInt64(), Is.GreaterThan(0));
    }

    [Test]
    public async Task PlacementOfferReturnsExactlyThreeAndReplaysUntilExpiry()
    {
        using var client = CreateClient("world-offer");
        var first = await client.PostAsJsonAsync("/v1/worldmap/placement-offer", new { sector = 0 });
        var firstJson = await first.Content.ReadAsStringAsync();
        var replay = await client.PostAsJsonAsync("/v1/worldmap/placement-offer", new { sector = 0 });
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(firstJson);
        using var replayBody = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("candidates").GetArrayLength(), Is.EqualTo(3));
        Assert.That(replayBody.RootElement.GetProperty("offerId").GetString(), Is.EqualTo(body.RootElement.GetProperty("offerId").GetString()));
    }

    [Test]
    public async Task ScoutDebitsActionAndReplaysReceipt()
    {
        using var client = CreateClient("world-scout");
        var request = new { locationId = "cell-0-0", requestId = "scout-1", expectedStateVersion = 0 };
        var first = await client.PostAsJsonAsync("/v1/worldmap/scout", request);
        var replay = await client.PostAsJsonAsync("/v1/worldmap/scout", request);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        using var replayBody = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
        Assert.That(replayBody.RootElement.GetProperty("receiptId").GetString(), Is.EqualTo(firstBody.RootElement.GetProperty("receiptId").GetString()));
        using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT current_action FROM realm_frontier_action WHERE account_id='world-scout'", db);
        Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.EqualTo(58));
    }

    [Test]
    public async Task ScoutRejectsConflictingRequestPayload()
    {
        using var client = CreateClient("world-conflict");
        await client.PostAsJsonAsync("/v1/worldmap/scout", new { locationId = "cell-0-0", requestId = "scout-conflict", expectedStateVersion = 0 });
        var response = await client.PostAsJsonAsync("/v1/worldmap/scout", new { locationId = "cell-1-1", requestId = "scout-conflict", expectedStateVersion = 0 });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("CONFLICT"));
    }

    [Test]
    public async Task MissingServiceKeyIsUnauthorized()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "world-test-key");
        using var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Account-Id", "world-auth");
        var response = await client.PostAsJsonAsync("/v1/worldmap/state", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task PlaceOrRelocateRequiresServiceKey()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "world-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Account-Id", "place-auth");
        var response = await client.PostAsJsonAsync("/v1/realm/place-or-relocate", new { accountId = "place-auth", targetLocationId = "cell-0-200", requestId = "place-auth-missing" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task PlaceOrRelocateRejectsWrongServiceKey()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "world-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "wrong-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", "place-auth");
        var response = await client.PostAsJsonAsync("/v1/realm/place-or-relocate", new { accountId = "place-auth", targetLocationId = "cell-0-200", requestId = "place-auth-wrong" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task PlaceOrRelocateUsesAuthenticatedAccountHeader()
    {
        using var client = CreateClient("place-authenticated");
        var response = await client.PostAsJsonAsync("/v1/realm/place-or-relocate", new { accountId = "different-account", targetLocationId = "cell-0-200", requestId = "place-authenticated-1" });
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Not.Contain("different-account"));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT owner_account_id FROM realm_cell WHERE location_id='cell-0-200'", db);
        Assert.That(await command.ExecuteScalarAsync(), Is.Not.EqualTo("different-account"));
    }

    [Test]
    public async Task StateReportsNpcTierFromProgressionRead()
    {
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "10");
        using var client = CreateClient("world-tier-state");
        var response = await client.PostAsJsonAsync("/v1/worldmap/state", new { });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("npcTier").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public async Task HotspotAndMarchRejectTierTwoAtLevelNineAndAcceptAtTenWithReplay()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO realm_hotspot(day_key,hotspot_id,sector,zone,seed) VALUES(current_date,'tier-mid',0,'Mid','seed'); INSERT INTO realm_base(account_id,location_id) VALUES('world-tier-high','cell-0-0')", db);
            await command.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "9");
        using var low = CreateClient("world-tier-low");
        var rejectedHotspot = await low.PostAsJsonAsync("/v1/worldmap/hotspot/accept", new { hotspotId = "tier-mid", requestId = "tier-low-hotspot" });
        var rejectedMarch = await low.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "tier-cargo-low", locationId = "cell-70-200", requestId = "tier-low-march" });
        Assert.That(await rejectedHotspot.Content.ReadAsStringAsync(), Does.Contain("NOT_ELIGIBLE"));
        Assert.That(await rejectedMarch.Content.ReadAsStringAsync(), Does.Contain("NOT_ELIGIBLE"));
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "10");
        using var high = CreateClient("world-tier-high");
        var accepted = await high.PostAsJsonAsync("/v1/worldmap/hotspot/accept", new { hotspotId = "tier-mid", requestId = "tier-high-hotspot" });
        Assert.That(await accepted.Content.ReadAsStringAsync(), Does.Contain("Receipt"));
        var acceptedMarch = await high.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "tier-cargo-high", locationId = "cell-70-200", requestId = "tier-high-march" });
        Assert.That(await acceptedMarch.Content.ReadAsStringAsync(), Does.Contain("Receipt"));
        var replay = await high.PostAsJsonAsync("/v1/worldmap/hotspot/accept", new { hotspotId = "tier-mid", requestId = "tier-high-hotspot" });
        Assert.That(await replay.Content.ReadAsStringAsync(), Does.Contain("replayed"));
    }

    [Test]
    public async Task OverviewReturnsVersionedChunkCountsAndPlayerCount()
    {
        using var client = CreateClient("world-overview");
        var response = await client.PostAsJsonAsync("/v1/worldmap/overview", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("mapVersion").GetInt64(), Is.GreaterThanOrEqualTo(1));
        Assert.That(body.RootElement.GetProperty("serverUtcMs").GetInt64(), Is.GreaterThan(0));
        Assert.That(body.RootElement.GetProperty("chunkCountsByZone").EnumerateObject(), Is.Not.Empty);
        Assert.That(body.RootElement.GetProperty("castleDots").ValueKind, Is.EqualTo(JsonValueKind.Array));
    }

    [Test]
    public async Task ChunksAcceptNineAndRejectTheTenthWithConfiguredLimit()
    {
        using var client = CreateClient("world-chunks");
        var nine = Enumerable.Range(0, 9).Select(index => new { chunkX = index % 3, chunkY = index / 3 }).ToArray();
        var accepted = await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = nine });
        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var acceptedBody = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        Assert.That(acceptedBody.RootElement.GetProperty("chunks").GetArrayLength(), Is.EqualTo(9));
        var ten = Enumerable.Range(0, 10).Select(index => new { chunkX = index % 5, chunkY = index / 5 }).ToArray();
        var rejected = await client.PostAsJsonAsync("/v1/worldmap/chunks", new { chunks = ten });
        using var rejectedBody = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        Assert.That(rejectedBody.RootElement.GetProperty("errorCode").GetString(), Is.EqualTo("TOO_MANY_CHUNKS"));
        Assert.That(rejectedBody.RootElement.GetProperty("maxChunksPerCall").GetInt32(), Is.EqualTo(9));
    }

    [Test]
    public async Task TileReturnsOpaquePublicStateWithoutReceiptMutation()
    {
        using var client = CreateClient("world-tile");
        var response = await client.PostAsJsonAsync("/v1/worldmap/tile", new { locationId = "cell-0-0" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("locationId").GetString(), Is.EqualTo("cell-0-0"));
        Assert.That(body.RootElement.GetProperty("occupancy").GetString(), Is.EqualTo("Empty"));
        Assert.That(body.RootElement.GetProperty("actions").GetArrayLength(), Is.EqualTo(0));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM realm_receipt WHERE account_id='world-tile'", db);
        Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.EqualTo(0));
    }

    [Test]
    public async Task MarchStartRecallAndArrivalUseServerStateAndOwner()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('march-owner','cell-0-0')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "0");
        using var client = CreateClient("march-owner");
        var start = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "march-cargo", locationId = "cell-1-0", requestId = "march-start", slot = 1, kind = "hotspot" });
        Assert.That(await start.Content.ReadAsStringAsync(), Does.Contain("durationSeconds"));
        var state = await client.PostAsJsonAsync("/v1/worldmap/state", new { });
        Assert.That(await state.Content.ReadAsStringAsync(), Does.Contain("march-cargo"));
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var markScouting = new NpgsqlCommand("UPDATE realm_march_lock SET state='Scouting' WHERE cargo_id='march-cargo'", db);
            await markScouting.ExecuteNonQueryAsync();
        }
        var recall = await client.PostAsJsonAsync("/v1/worldmap/march/recall", new { cargoId = "march-cargo", requestId = "march-recall", slot = 1, locationId = "cell-1-0" });
        Assert.That(await recall.Content.ReadAsStringAsync(), Does.Contain("Abandoned"));
    }

    [Test]
    public async Task CargoRaidLimitDoesNotAffectOtherMarchKinds()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('raid-owner','cell-0-0')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "30");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "4");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "3");
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_DAY", "2026-10-19");
        using var client = CreateClient("raid-owner");
        for (var i = 0; i < 2; i++)
        {
            var response = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "raid-" + i, locationId = "cell-1-0", requestId = "raid-request-" + i, slot = i + 1, kind = "cargoRaid" });
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Success"));
        }
        var third = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "raid-2", locationId = "cell-1-0", requestId = "raid-request-2", slot = 3, kind = "cargoRaid" });
        Assert.That(await third.Content.ReadAsStringAsync(), Does.Contain("CARGO_RAID_LIMIT"));
        var ordinary = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "ordinary", locationId = "cell-1-0", requestId = "ordinary-request", slot = 3, kind = "hotspot" });
        Assert.That(await ordinary.Content.ReadAsStringAsync(), Does.Contain("Success"));
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_DAY", null);
    }

    [Test]
    public async Task ArrivalUsesServerEndTimeAndIsIdempotent()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('arrival-owner','cell-0-0')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "1");
        using var owner = CreateClient("arrival-owner");
        await owner.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "arrival-cargo", locationId = "cell-1-0", requestId = "arrival-start", slot = 1, kind = "scoutEscort" });
        var early = await owner.PostAsJsonAsync("/v1/worldmap/march/arrive", new { cargoId = "arrival-cargo", requestId = "arrival-early", slot = 1, locationId = "cell-1-0" });
        Assert.That(await early.Content.ReadAsStringAsync(), Does.Contain("NOT_READY"));
        using var other = CreateClient("arrival-other");
        var denied = await other.PostAsJsonAsync("/v1/worldmap/march/arrive", new { cargoId = "arrival-cargo", requestId = "arrival-other", slot = 1, locationId = "cell-1-0" });
        Assert.That(await denied.Content.ReadAsStringAsync(), Does.Contain("FORBIDDEN"));
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var expire = new NpgsqlCommand("UPDATE realm_march_lock SET end_utc=now()-interval '1 second',expires_utc=now()-interval '1 second' WHERE cargo_id='arrival-cargo'", db);
            await expire.ExecuteNonQueryAsync();
        }
        var arrived = await owner.PostAsJsonAsync("/v1/worldmap/march/arrive", new { cargoId = "arrival-cargo", requestId = "arrival-complete", slot = 1, locationId = "cell-1-0" });
        Assert.That(await arrived.Content.ReadAsStringAsync(), Does.Contain("Delivered"));
        var replay = await owner.PostAsJsonAsync("/v1/worldmap/march/arrive", new { cargoId = "arrival-cargo", requestId = "arrival-complete", slot = 1, locationId = "cell-1-0" });
        Assert.That(await replay.Content.ReadAsStringAsync(), Does.Contain("replayed"));
    }

    [Test]
    public async Task SameAccountParallelStartsRespectOneFreeSlot()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('parallel-owner','cell-0-0')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "0");
        using var client = CreateClient("parallel-owner");
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "parallel-a", locationId = "cell-1-0", requestId = "parallel-a", slot = 1, kind = "hotspot" }),
            client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "parallel-b", locationId = "cell-2-0", requestId = "parallel-b", slot = 1, kind = "hotspot" }));
        var bodies = await Task.WhenAll(responses.Select(x => x.Content.ReadAsStringAsync()));
        Assert.That(bodies.Count(x => x.Contains("Success")), Is.EqualTo(1));
        Assert.That(bodies.Count(x => x.Contains("SLOT_LOCKED") || x.Contains("SLOT_OCCUPIED")), Is.EqualTo(1));
    }

    [Test]
    public async Task SlotCapUsesAccountProgressionAndNamesSlotLocked()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('slot-level-one','cell-0-0'),('slot-level-thirty','cell-0-1')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "0");
        using var levelOne = CreateClient("slot-level-one");
        var locked = await levelOne.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "slot-locked", locationId = "cell-1-0", requestId = "slot-locked-request", slot = 2, kind = "hotspot" });
        var lockedBody = await locked.Content.ReadAsStringAsync();
        Assert.That(lockedBody, Is.EqualTo("{\"errorCode\":\"NOT_ELIGIBLE\",\"reason\":\"SLOT_LOCKED\",\"maxSlots\":1,\"requestId\":\"slot-locked-request\"}"));
        using var academy = CreateClient("slot-level-thirty");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "10");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "0");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "0");
        var baseState = await academy.PostAsJsonAsync("/v1/worldmap/state", new { });
        Assert.That(await baseState.Content.ReadAsStringAsync(), Does.Contain("\"maxSlots\":3"));
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "1");
        var academyState = await academy.PostAsJsonAsync("/v1/worldmap/state", new { });
        Assert.That(await academyState.Content.ReadAsStringAsync(), Does.Contain("\"maxSlots\":4"));
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "30");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "4");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "3");
        for (var slot = 1; slot <= 5; slot++)
        {
            var response = await academy.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "slot-all-" + slot, locationId = "cell-1-0", requestId = "slot-all-request-" + slot, slot, kind = "hotspot" });
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Success"));
        }
    }

    [Test]
    public async Task CargoRaidResetsOnInjectedNextUtcDay()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES('raid-reset','cell-0-0')", db);
            await seed.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "1");
        Environment.SetEnvironmentVariable("REALM_TEST_BARRACKS_LEVEL", "30");
        Environment.SetEnvironmentVariable("REALM_TEST_FRONTIER_LOGISTICS_LEVEL", "4");
        Environment.SetEnvironmentVariable("REALM_TEST_VIP_TIER", "3");
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_DAY", "2026-10-19");
        using var client = CreateClient("raid-reset");
        for (var i = 0; i < 2; i++)
        {
            var response = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "reset-raid-" + i, locationId = "cell-1-0", requestId = "reset-request-" + i, slot = i + 1, kind = "cargoRaid" });
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Success"));
        }
        var refused = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "reset-raid-2", locationId = "cell-1-0", requestId = "reset-request-2", slot = 3, kind = "cargoRaid" });
        Assert.That(await refused.Content.ReadAsStringAsync(), Does.Contain("CARGO_RAID_LIMIT"));
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_DAY", "2026-10-20");
        var nextDay = await client.PostAsJsonAsync("/v1/worldmap/march/start", new { cargoId = "reset-raid-next", locationId = "cell-1-0", requestId = "reset-request-next", slot = 3, kind = "cargoRaid" });
        Assert.That(await nextDay.Content.ReadAsStringAsync(), Does.Contain("Success"));
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_DAY", null);
    }

    private static HttpClient CreateClient(string account)
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "world-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "world-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return client;
    }
}
