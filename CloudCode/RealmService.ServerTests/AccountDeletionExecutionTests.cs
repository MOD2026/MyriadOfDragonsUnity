using System.Text.Json;
using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class AccountDeletionExecutionTests
{
    private const string Account = "delete-owner";
    private const string Other = "delete-other";

    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var createClaims = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS realm_hotspot_claim(account_id text NOT NULL,day_key date NOT NULL,hotspot_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,day_key,hotspot_id))", db);
        await createClaims.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand("TRUNCATE deletion_request,data_export_job,wallet_ledger,wallet_paid,mail_receipt,mail_attachment,mail_message,safety_report,safety_reports,safety_block,quest_claim,daily_login_claim,daily_login_progress,iap_grant,iap_receipt,iap_subscription,realm_march_lock,realm_frontier_action,realm_fog,realm_offer,realm_hotspot_acceptance,realm_receipt,realm_base,guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task DueDeletionRemovesOwnedRowsAndPromotesGuildSuccessor()
    {
        await SeedAccountAsync(Account, true);
        await SeedSuccessorAsync();
        var now = DateTimeOffset.UtcNow;
        await SeedDeletionAsync(Account, "Pending", now.AddMinutes(-1));
        var authority = new PostgresAccountAuthority(TestDatabase.Connection);
        var completed = await authority.ExecuteDueDeletionsAsync(now, new CloudSaveDeletionFake(true));
        Assert.That(completed, Is.EqualTo(1));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM wallet_paid WHERE account_id=$1", Account), Is.EqualTo(0));
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM mail_message WHERE recipient_account_id=$1", Account), Is.EqualTo(0));
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM realm_base WHERE account_id=$1", Account), Is.EqualTo(0));
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM guild_member WHERE account_id=$1", Account), Is.EqualTo(0));
        Assert.That(await ScalarAsync(db, "SELECT leader_account_id FROM guild WHERE guild_id='delete-guild'"), Is.EqualTo("delete-successor"));
        Assert.That(await ScalarAsync(db, "SELECT status FROM deletion_request WHERE account_id=$1", Account), Is.EqualTo("Completed"));
    }

    [Test]
    public async Task CancelledDeletionIsUntouched()
    {
        await SeedAccountAsync(Account, false);
        await SeedDeletionAsync(Account, "Cancelled", DateTimeOffset.UtcNow.AddMinutes(-1));
        var completed = await new PostgresAccountAuthority(TestDatabase.Connection).ExecuteDueDeletionsAsync(DateTimeOffset.UtcNow, new CloudSaveDeletionFake(true));
        Assert.That(completed, Is.Zero);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM wallet_paid WHERE account_id=$1", Account), Is.EqualTo(1));
    }

    [Test]
    public async Task SecondRunIsIdempotent()
    {
        await SeedAccountAsync(Account, false);
        await SeedDeletionAsync(Account, "Pending", DateTimeOffset.UtcNow.AddMinutes(-1));
        var authority = new PostgresAccountAuthority(TestDatabase.Connection);
        Assert.That(await authority.ExecuteDueDeletionsAsync(DateTimeOffset.UtcNow, new CloudSaveDeletionFake(true)), Is.EqualTo(1));
        Assert.That(await authority.ExecuteDueDeletionsAsync(DateTimeOffset.UtcNow, new CloudSaveDeletionFake(true)), Is.Zero);
    }

    [Test]
    public async Task CloudSaveFailureLeavesDeletionPendingForRetry()
    {
        await SeedAccountAsync(Account, false);
        await SeedDeletionAsync(Account, "Pending", DateTimeOffset.UtcNow.AddMinutes(-1));
        var authority = new PostgresAccountAuthority(TestDatabase.Connection);
        Assert.That(await authority.ExecuteDueDeletionsAsync(DateTimeOffset.UtcNow, new CloudSaveDeletionFake(false)), Is.Zero);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        Assert.That(await ScalarAsync(db, "SELECT status FROM deletion_request WHERE account_id=$1", Account), Is.EqualTo("Pending"));
        Assert.That(await ScalarAsync(db, "SELECT count(*) FROM wallet_paid WHERE account_id=$1", Account), Is.EqualTo(1));
    }

    [Test]
    public async Task ExportContainsOnlyCallerData()
    {
        await SeedAccountAsync(Account, false);
        await SeedAccountAsync(Other, false);
        var export = await new PostgresAccountAuthority(TestDatabase.Connection).AccountDataExportAsync(Account, "export-1", DateTimeOffset.UtcNow);
        using var json = JsonDocument.Parse(export.Json);
        var wallet = json.RootElement.GetProperty("walletLedger").ToString();
        var mail = json.RootElement.GetProperty("mail").ToString();
        Assert.That(export.State, Is.EqualTo("Ready"));
        Assert.That(wallet, Does.Contain("delete-owner"));
        Assert.That(wallet, Does.Not.Contain("delete-other"));
        Assert.That(mail, Does.Contain("delete-owner"));
        Assert.That(mail, Does.Not.Contain("delete-other"));
    }

    private static async Task SeedAccountAsync(string accountId, bool withGuild)
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await ExecuteAsync(db, "INSERT INTO wallet_paid(account_id,balance) VALUES($1,100)", accountId);
        await ExecuteAsync(db, "INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($2,$1,100,'iap_grant','seed',$3)", accountId, "ledger-" + accountId, "seed-" + accountId);
        await ExecuteAsync(db, "INSERT INTO mail_message(message_id,recipient_account_id,category,subject_key,body_key) VALUES($2,$1,'System','subject','body')", accountId, "mail-" + accountId);
        await ExecuteAsync(db, "INSERT INTO realm_base(account_id,location_id) VALUES($1,'cell-0-200')", accountId);
        await ExecuteAsync(db, "UPDATE realm_cell SET owner_account_id=$1,occupancy_version=occupancy_version+1 WHERE location_id='cell-0-200'", accountId);
        await ExecuteAsync(db, "INSERT INTO safety_report(report_id,reporter_account_id,reported_account_ref,reason,request_id) VALUES($2,$1,'other','Spam',$3)", accountId, "report-" + accountId, "report-request-" + accountId);
        if (withGuild)
        {
            await ExecuteAsync(db, "INSERT INTO guild(guild_id,name_key,emblem_key,leader_account_id) VALUES('delete-guild','delete-guild','emblem',$1)", accountId);
            await ExecuteAsync(db, "INSERT INTO guild_member(guild_id,account_id,rank,linked_account) VALUES('delete-guild',$1,'R5',true)", accountId);
        }
    }

    private static async Task SeedSuccessorAsync()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("INSERT INTO guild_member(guild_id,account_id,rank,linked_account) VALUES('delete-guild','delete-successor','R4',true)", db);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task SeedDeletionAsync(string accountId, string status, DateTimeOffset executeAfter)
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("INSERT INTO deletion_request(account_id,requested_utc,execute_after_utc,status,request_id,receipt_id) VALUES($1,$2,$3,$4,$5,$6)", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(executeAfter.AddDays(-30).UtcDateTime);
        command.Parameters.AddWithValue(executeAfter.UtcDateTime);
        command.Parameters.AddWithValue(status);
        command.Parameters.AddWithValue("delete-request-" + accountId);
        command.Parameters.AddWithValue("delete-receipt-" + accountId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, string sql, params string[] values)
    {
        await using var command = new NpgsqlCommand(sql, db);
        for (var index = 0; index < values.Length; index++)
        {
            command.Parameters.AddWithValue(values[index]);
        }

        return await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, string sql, params string[] values)
    {
        await using var command = new NpgsqlCommand(sql, db);
        for (var index = 0; index < values.Length; index++)
        {
            command.Parameters.AddWithValue(values[index]);
        }

        await command.ExecuteNonQueryAsync();
    }

    private sealed class CloudSaveDeletionFake : ICloudSaveDeletionAdapter
    {
        private readonly bool result;

        public CloudSaveDeletionFake(bool result)
        {
            this.result = result;
        }

        public Task<bool> DeletePlayerDataAsync(string accountId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(result);
        }
    }
}
