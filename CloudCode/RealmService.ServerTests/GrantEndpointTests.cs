using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class GrantEndpointTests
{
    private static readonly DateTimeOffset DayOne = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [SetUp]
    public async Task SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_NOW", DayOne.ToString("O"));
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "30");

        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        foreach (var sql in new[]
        {
            "CREATE TABLE IF NOT EXISTS realm_grant_receipt(receipt_id text PRIMARY KEY,account_id text NOT NULL,request_id text NOT NULL,kind text NOT NULL,payload jsonb NOT NULL,acknowledged boolean NOT NULL DEFAULT false,created_utc timestamptz NOT NULL DEFAULT now(),UNIQUE(account_id,request_id))",
            "CREATE TABLE IF NOT EXISTS guild_research_bank(guild_id text PRIMARY KEY,balance bigint NOT NULL DEFAULT 0,state_version bigint NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS guild_donation(account_id text NOT NULL,guild_id text NOT NULL,utc_day date NOT NULL,amount bigint NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,PRIMARY KEY(account_id,guild_id,utc_day,amount),UNIQUE(account_id,request_id))",
            "CREATE TABLE IF NOT EXISTS guild_store_purchase(account_id text NOT NULL,guild_id text NOT NULL,item_id text NOT NULL,period_key text NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,PRIMARY KEY(account_id,guild_id,item_id,period_key),UNIQUE(account_id,request_id))",
            "ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS claim_receipt_id text NULL",
            "TRUNCATE realm_grant_receipt,guild_donation,guild_store_purchase,guild_research_bank,guild_contribution,guild_member,guild,realm_march_lock CASCADE",
            "TRUNCATE daily_login_claim,quest_claim CASCADE",
            "INSERT INTO guild(guild_id,name_key,emblem_key) VALUES('http-grant-guild','http-grant-guild','default')",
            "INSERT INTO guild_member(guild_id,account_id,rank) VALUES('http-grant-guild','http-owner','R1')",
            "UPDATE realm_cell SET zone='Outer' WHERE location_id='cell-0-200'",
            "INSERT INTO realm_march_lock(cargo_id,owner_account_id,expires_utc,location_id,state) VALUES('http-cargo','http-owner',$1,'cell-0-200','Delivered')"
        })
        {
            await using var command = new NpgsqlCommand(sql, db);
            if (sql.StartsWith("INSERT INTO realm_march_lock", StringComparison.Ordinal)) command.Parameters.AddWithValue(DayOne.UtcDateTime);
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task<(HttpClient Client, WebApplicationFactory<Program> Factory)> CreateClientAsync(string account)
    {
        var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return (client, factory);
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string route, object body)
    {
        using var response = await client.PostAsJsonAsync(route, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Test]
    public async Task HttpRoutesSupportClaimDonationStoreListAndAckReplay()
    {
        var pair = await CreateClientAsync("http-owner");
        using var pairClient = pair.Client;
        using var pairFactory = pair.Factory;
        var claim = await PostAsync(pair.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "http-claim" });
        var replay = await PostAsync(pair.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "http-claim" });
        Assert.That(claim.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(replay.GetProperty("receiptId").GetString(), Is.EqualTo(claim.GetProperty("receiptId").GetString()));

        var donation = await PostAsync(pair.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "http-donation" });
        Assert.That(donation.GetProperty("code").GetString(), Is.EqualTo("Success"));
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("UPDATE guild_contribution SET balance=200 WHERE guild_id='http-grant-guild' AND account_id='http-owner'", db);
            await seed.ExecuteNonQueryAsync();
        }
        var store = await PostAsync(pair.Client, "/v1/guild/store/purchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "http-store" });
        Assert.That(store.GetProperty("code").GetString(), Is.EqualTo("Success"));
        var pending = await PostAsync(pair.Client, "/v1/realm/GrantUnacked", new { });
        Assert.That(pending.GetArrayLength(), Is.GreaterThan(0));
        var receiptId = store.GetProperty("receiptId").GetString();
        var ack = await PostAsync(pair.Client, "/v1/realm/GrantAck", new { receiptId });
        Assert.That(ack.GetProperty("code").GetString(), Is.EqualTo("Success"));
    }

    [Test]
    public async Task ClaimRejectsBeforeArrivalAndForAnotherAccount()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE realm_march_lock SET state='Active' WHERE cargo_id='http-cargo'", db);
            await command.ExecuteNonQueryAsync();
        }
        var pair = await CreateClientAsync("http-owner");
        using var pairClient = pair.Client;
        using var pairFactory = pair.Factory;
        var before = await PostAsync(pair.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "before-arrival" });
        Assert.That(before.GetProperty("code").GetString(), Is.EqualTo("CONFLICT"));
        var other = await CreateClientAsync("http-other");
        using var otherClient = other.Client;
        using var otherFactory = other.Factory;
        var foreign = await PostAsync(other.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "foreign-claim" });
        Assert.That(foreign.GetProperty("code").GetString(), Is.EqualTo("CONFLICT"));
    }

    [Test]
    public async Task ClaimRejectsTierAboveAccountAndAcceptsAtRequiredLevel()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var updateCell = new NpgsqlCommand("UPDATE realm_cell SET zone='Mid' WHERE location_id='cell-0-200'", db);
            await updateCell.ExecuteNonQueryAsync();
            await using var updateMarch = new NpgsqlCommand("UPDATE realm_march_lock SET state='Delivered' WHERE cargo_id='http-cargo'", db);
            await updateMarch.ExecuteNonQueryAsync();
        }
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "9");
        var pair = await CreateClientAsync("http-owner");
        using var pairClient = pair.Client;
        using var pairFactory = pair.Factory;
        var refused = await PostAsync(pair.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "tier-nine" });
        Assert.That(refused.GetProperty("code").GetString(), Is.EqualTo("NOT_ELIGIBLE"));
        Environment.SetEnvironmentVariable("REALM_TEST_AVATAR_LEVEL", "10");
        var accepted = await PostAsync(pair.Client, "/v1/worldmap/march/claim", new { cargoId = "http-cargo", requestId = "tier-ten" });
        Assert.That(accepted.GetProperty("code").GetString(), Is.EqualTo("Success"));
    }

    [Test]
    public async Task DonationRejectsDuplicateAndInvalidAmountAndResetsByUtcDay()
    {
        var pair = await CreateClientAsync("http-owner");
        using var pairClient = pair.Client;
        using var pairFactory = pair.Factory;
        var first = await PostAsync(pair.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "day-one-a" });
        var duplicate = await PostAsync(pair.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "day-one-b" });
        var invalid = await PostAsync(pair.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 451, requestId = "invalid-amount" });
        Assert.That(first.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(duplicate.GetProperty("code").GetString(), Is.EqualTo("LIMIT_REACHED"));
        Assert.That(invalid.GetProperty("code").GetString(), Is.EqualTo("INVALID_AMOUNT"));
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_NOW", DayOne.AddDays(1).ToString("O"));
        var nextDay = await PostAsync(pair.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "day-two-a" });
        Assert.That(nextDay.GetProperty("code").GetString(), Is.EqualTo("Success"));
    }

    [Test]
    public async Task StoreRejectsInsufficientContributionAndResetsAtNextIsoWeek()
    {
        var pair = await CreateClientAsync("http-owner");
        using var pairClient = pair.Client;
        using var pairFactory = pair.Factory;
        var insufficient = await PostAsync(pair.Client, "/v1/guild/store/purchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "store-empty" });
        Assert.That(insufficient.GetProperty("code").GetString(), Is.EqualTo("INSUFFICIENT_CONTRIBUTION"));
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO guild_contribution(guild_id,account_id,balance) VALUES('http-grant-guild','http-owner',200)", db);
            await seed.ExecuteNonQueryAsync();
        }
        var first = await PostAsync(pair.Client, "/v1/guild/store/purchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "store-week-one" });
        var over = await PostAsync(pair.Client, "/v1/guild/store/purchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "store-week-one-over" });
        Assert.That(first.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(over.GetProperty("code").GetString(), Is.EqualTo("LIMIT_REACHED"));
        Environment.SetEnvironmentVariable("REALM_TEST_UTC_NOW", DayOne.AddDays(7).ToString("O"));
        var nextWeek = await PostAsync(pair.Client, "/v1/guild/store/purchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "store-week-two" });
        Assert.That(nextWeek.GetProperty("code").GetString(), Is.EqualTo("INSUFFICIENT_CONTRIBUTION"));
    }

    [Test]
    public async Task GrantAckCannotAcknowledgeAnotherAccountsGrant()
    {
        var owner = await CreateClientAsync("http-owner");
        using var ownerClient = owner.Client;
        using var ownerFactory = owner.Factory;
        var donation = await PostAsync(owner.Client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "owned-grant" });
        var other = await CreateClientAsync("http-other");
        using var otherClient = other.Client;
        using var otherFactory = other.Factory;
        var ack = await PostAsync(other.Client, "/v1/realm/GrantAck", new { receiptId = donation.GetProperty("receiptId").GetString() });
        Assert.That(ack.GetProperty("code").GetString(), Is.EqualTo("NOT_FOUND"));
    }

    [Test]
    public async Task RealmGrantFunctionAliasesReplayAndEnforceOwnership()
    {
        var owner = await CreateClientAsync("http-owner");
        using var ownerClient = owner.Client;
        using var ownerFactory = owner.Factory;
        var claim = await PostAsync(owner.Client, "/v1/realm/WorldMarchClaim", new { cargoId = "http-cargo", requestId = "realm-claim" });
        var claimReplay = await PostAsync(owner.Client, "/v1/realm/WorldMarchClaim", new { cargoId = "http-cargo", requestId = "realm-claim" });
        Assert.That(claim.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(claimReplay.GetProperty("receiptId").GetString(), Is.EqualTo(claim.GetProperty("receiptId").GetString()));

        var other = await CreateClientAsync("http-other");
        using var otherClient = other.Client;
        using var otherFactory = other.Factory;
        var foreignClaim = await PostAsync(other.Client, "/v1/realm/WorldMarchClaim", new { cargoId = "http-cargo", requestId = "realm-foreign" });
        Assert.That(foreignClaim.GetProperty("code").GetString(), Is.EqualTo("CONFLICT"));

        var donation = await PostAsync(owner.Client, "/v1/realm/GuildDonate", new { guildId = "http-grant-guild", amount = 450, requestId = "realm-donation" });
        var donationReplay = await PostAsync(owner.Client, "/v1/realm/GuildDonate", new { guildId = "http-grant-guild", amount = 450, requestId = "realm-donation" });
        Assert.That(donation.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(donationReplay.GetProperty("receiptId").GetString(), Is.EqualTo(donation.GetProperty("receiptId").GetString()));

        var foreignDonation = await PostAsync(other.Client, "/v1/realm/GuildDonate", new { guildId = "http-grant-guild", amount = 1300, requestId = "realm-foreign-donation" });
        Assert.That(foreignDonation.GetProperty("code").GetString(), Is.EqualTo("FORBIDDEN"));

        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var seed = new NpgsqlCommand("UPDATE guild_contribution SET balance=200 WHERE guild_id='http-grant-guild' AND account_id='http-owner'", db);
        await seed.ExecuteNonQueryAsync();
        var purchase = await PostAsync(owner.Client, "/v1/realm/GuildStorePurchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "realm-store" });
        var purchaseReplay = await PostAsync(owner.Client, "/v1/realm/GuildStorePurchase", new { guildId = "http-grant-guild", itemId = "gold_bundle", requestId = "realm-store" });
        Assert.That(purchase.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(purchaseReplay.GetProperty("receiptId").GetString(), Is.EqualTo(purchase.GetProperty("receiptId").GetString()));
    }

    [Test]
    public async Task GrantAckReplayIsIdempotent()
    {
        var owner = await CreateClientAsync("http-owner");
        using var client = owner.Client;
        using var factory = owner.Factory;

        var donation = await PostAsync(client, "/v1/guild/donate", new { guildId = "http-grant-guild", amount = 450, requestId = "ack-grant" });
        var receiptId = donation.GetProperty("receiptId").GetString();
        var ack = await PostAsync(client, "/v1/realm/GrantAck", new { receiptId });
        var ackReplay = await PostAsync(client, "/v1/realm/GrantAck", new { receiptId });
        Assert.That(ack.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(ackReplay.GetProperty("code").GetString(), Is.EqualTo("Success"));
    }
}
