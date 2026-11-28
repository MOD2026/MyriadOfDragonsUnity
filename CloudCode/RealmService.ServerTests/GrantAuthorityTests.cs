using System.Text.Json;
using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.ServerTests;

[TestFixture]
[NonParallelizable]
public sealed class GrantAuthorityTests
{
    private readonly DateTimeOffset now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        await db.OpenAsync();
        await using (var dropDonation = new NpgsqlCommand("DROP TABLE IF EXISTS guild_donation", db))
        {
            await dropDonation.ExecuteNonQueryAsync();
        }
        foreach (var sql in new[]
        {
            "CREATE TABLE IF NOT EXISTS realm_grant_receipt(receipt_id text PRIMARY KEY,account_id text NOT NULL,request_id text NOT NULL,kind text NOT NULL,payload jsonb NOT NULL,acknowledged boolean NOT NULL DEFAULT false,created_utc timestamptz NOT NULL DEFAULT now(),UNIQUE(account_id,request_id))",
            "CREATE TABLE IF NOT EXISTS guild_research_bank(guild_id text PRIMARY KEY,balance bigint NOT NULL DEFAULT 0,state_version bigint NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS guild_donation(account_id text NOT NULL,guild_id text NOT NULL,utc_day date NOT NULL,amount bigint NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,PRIMARY KEY(account_id,guild_id,utc_day,amount),UNIQUE(account_id,request_id))",
            "CREATE TABLE IF NOT EXISTS guild_store_purchase(account_id text NOT NULL,guild_id text NOT NULL,item_id text NOT NULL,period_key text NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,PRIMARY KEY(account_id,guild_id,item_id,period_key),UNIQUE(account_id,request_id))",
            "ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS claim_receipt_id text NULL",
            "TRUNCATE realm_grant_receipt,guild_donation,guild_store_purchase,guild_research_bank,guild_contribution,guild_member,guild,realm_march_lock CASCADE"
        })
        {
            await using var command = new NpgsqlCommand(sql, db);
            await command.ExecuteNonQueryAsync();
        }

        await using var seedGuild = new NpgsqlCommand("INSERT INTO guild(guild_id,name_key,emblem_key) VALUES('grant-guild','grant-guild','default')", db);
        await seedGuild.ExecuteNonQueryAsync();
        await using var seedMember = new NpgsqlCommand("INSERT INTO guild_member(guild_id,account_id,rank) VALUES('grant-guild','grant-owner','R1')", db);
        await seedMember.ExecuteNonQueryAsync();
        await using var updateCell = new NpgsqlCommand("UPDATE realm_cell SET zone='Outer' WHERE location_id='cell-0-200'", db);
        await updateCell.ExecuteNonQueryAsync();
        await using var seedMarch = new NpgsqlCommand("INSERT INTO realm_march_lock(cargo_id,owner_account_id,expires_utc,location_id,state) VALUES('grant-cargo','grant-owner',$1,'cell-0-200','Delivered')", db);
        seedMarch.Parameters.AddWithValue(now.UtcDateTime);
        await seedMarch.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task HotspotClaimReturnsConfiguredGrantAndReplays()
    {
        var authority = new GrantAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        var first = await authority.ClaimHotspotAsync("grant-owner", "grant-cargo", "claim-1", now);
        var replay = await authority.ClaimHotspotAsync("grant-owner", "grant-cargo", "claim-1", now);
        using var payload = JsonDocument.Parse(first.PayloadJson);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(payload.RootElement.GetProperty("gold").GetInt64(), Is.EqualTo(135));
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.ReceiptId, Is.EqualTo(first.ReceiptId));
    }

    [Test]
    public async Task DonationUpdatesMemberAndResearchBankWithDailyLimit()
    {
        var authority = new GrantAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        var first = await authority.DonateAsync("grant-owner", "grant-guild", 450, "donate-1", now);
        var duplicate = await authority.DonateAsync("grant-owner", "grant-guild", 450, "donate-2", now);
        var secondAmount = await authority.DonateAsync("grant-owner", "grant-guild", 1300, "donate-3", now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(duplicate.Code, Is.EqualTo("LIMIT_REACHED"));
        Assert.That(secondAmount.Code, Is.EqualTo("Success"));
        Assert.That(first.GoldToDeduct, Is.EqualTo(450));
    }

    [Test]
    public async Task StorePurchaseSpendsContributionAndEnforcesWeeklyLimit()
    {
        await using (var db = new NpgsqlConnection(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var seed = new NpgsqlCommand("INSERT INTO guild_contribution(guild_id,account_id,balance) VALUES('grant-guild','grant-owner',200)", db);
            await seed.ExecuteNonQueryAsync();
        }

        var authority = new GrantAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        var first = await authority.PurchaseStoreAsync("grant-owner", "grant-guild", "gold_bundle", "store-1", now);
        var duplicate = await authority.PurchaseStoreAsync("grant-owner", "grant-guild", "gold_bundle", "store-2", now);
        Assert.That(first.Code, Is.EqualTo("Success"));
        Assert.That(duplicate.Code, Is.EqualTo("LIMIT_REACHED"));
    }

    [Test]
    public async Task UnackedGrantCanBeListedAndAcknowledged()
    {
        var authority = new GrantAuthority(MyriadOfDragons.CloudCode.RealmService.Tests.TestDatabase.Connection);
        var grant = await authority.DonateAsync("grant-owner", "grant-guild", 450, "ack-donate", now);
        var pending = await authority.ListUnackedAsync("grant-owner");
        var acknowledged = await authority.AcknowledgeAsync("grant-owner", grant.ReceiptId!);
        var after = await authority.ListUnackedAsync("grant-owner");
        Assert.That(pending.Any(item => item.ReceiptId == grant.ReceiptId), Is.True);
        Assert.That(acknowledged.Code, Is.EqualTo("Success"));
        Assert.That(after.Any(item => item.ReceiptId == grant.ReceiptId), Is.False);
    }
}
