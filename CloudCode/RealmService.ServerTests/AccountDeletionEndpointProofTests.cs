using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class AccountDeletionEndpointProofTests
{
    private const string Key = "account-proof-key";

    [SetUp]
    public async Task SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", Key);
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "60");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "60");
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE deletion_request,data_export_job,wallet_ledger,wallet_paid,realm_base CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task RequestGraceCancelAndDuePurgeAnonymisesLedger()
    {
        using var client = CreateClient("proof-cancel");
        var request = await client.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "proof-request" });
        var pending = await request.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(request.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(pending!.State, Is.EqualTo("Pending"));
        Assert.That(pending.GraceEndsUtcMs, Is.GreaterThan(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

        var cancel = await client.PostAsJsonAsync("/v1/realm/AccountDeletionCancel", new { requestId = "proof-cancel" });
        var cancelled = await cancel.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(cancelled!.State, Is.EqualTo("Cancelled"));

        await SeedPlayerAsync("proof-purge");
        using var purgeClient = CreateClient("proof-purge");
        var purgeRequest = await purgeClient.PostAsJsonAsync("/v1/realm/AccountDeletionRequest", new { requestId = "purge-request" });
        var purgePending = await purgeRequest.Content.ReadFromJsonAsync<AccountAuthorityResult>();
        Assert.That(purgePending!.State, Is.EqualTo("Pending"));
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var expire = new NpgsqlCommand("UPDATE deletion_request SET execute_after_utc=now()-INTERVAL '1 second' WHERE account_id='proof-purge'", db);
            await expire.ExecuteNonQueryAsync();
        }

        var completed = await new PostgresAccountAuthority(TestDatabase.Connection).ExecuteDueDeletionsAsync(DateTimeOffset.UtcNow, new CloudSaveDeletionFake(true));
        Assert.That(completed, Is.EqualTo(1));
        await using var verify = new NpgsqlConnection(TestDatabase.Connection);
        await verify.OpenAsync();
        Assert.That(await ScalarAsync(verify, "SELECT count(*) FROM realm_base WHERE account_id='proof-purge'"), Is.EqualTo(0));
        Assert.That(await ScalarAsync(verify, "SELECT count(*) FROM wallet_paid WHERE account_id='proof-purge'"), Is.EqualTo(0));
        Assert.That(await ScalarAsync(verify, "SELECT count(*) FROM wallet_ledger WHERE account_id LIKE 'deleted:%' AND ref_id='proof-ref'"), Is.EqualTo(1));
    }

    [Test]
    public async Task ExportEndpointIsCallerScopedAndRateLimited()
    {
        await SeedExportRowsAsync("export-owner", "export-other");
        using var client = CreateClient("export-owner");
        var first = await client.PostAsJsonAsync("/v1/account/export/data", new { requestId = "export-proof" });
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await first.Content.ReadFromJsonAsync<AccountDataExport>();
        Assert.That(body!.State, Is.EqualTo("Ready"));
        Assert.That(body.Json, Does.Contain("export-owner"));
        Assert.That(body.Json, Does.Not.Contain("export-other"));
        using var exported = JsonDocument.Parse(body.Json);
        foreach (var field in new[] { "accountId", "profile", "deck", "walletLedger", "purchases", "iapGrants", "subscriptions", "mail", "chatSent", "safetyReports", "guildMembership", "dailyLogin", "quests", "worldMap", "consent", "ageBand" })
        {
            Assert.That(exported.RootElement.TryGetProperty(field, out _), Is.True, $"Export field missing: {field}");
        }
        Assert.That(exported.RootElement.GetProperty("accountId").GetString(), Is.EqualTo("export-owner"));
        Assert.That(exported.RootElement.GetProperty("worldMap").GetProperty("base").GetArrayLength(), Is.EqualTo(0));

        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "1");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "1");
        using var limited = CreateClient("export-limited");
        var allowed = await limited.PostAsJsonAsync("/v1/account/export/data", new { requestId = "export-limit-1" });
        var rejected = await limited.PostAsJsonAsync("/v1/account/export/data", new { requestId = "export-limit-2" });
        Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await rejected.Content.ReadAsStringAsync()), Does.Contain("RATE_LIMITED"));
    }

    private static HttpClient CreateClient(string account)
    {
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", Key);
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return client;
    }

    private static async Task SeedPlayerAsync(string account)
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var wallet = new NpgsqlCommand("INSERT INTO wallet_paid(account_id,balance) VALUES($1,100)", db);
        wallet.Parameters.AddWithValue(account);
        await wallet.ExecuteNonQueryAsync();
        await using var ledger = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,100,'iap_grant','proof-ref',$3)", db);
        ledger.Parameters.AddWithValue("entry-" + account);
        ledger.Parameters.AddWithValue(account);
        ledger.Parameters.AddWithValue("request-" + account);
        await ledger.ExecuteNonQueryAsync();
        await using var baseRow = new NpgsqlCommand("INSERT INTO realm_base(account_id,location_id) VALUES($1,'cell-0-200')", db);
        baseRow.Parameters.AddWithValue(account);
        await baseRow.ExecuteNonQueryAsync();
        await using var cell = new NpgsqlCommand("UPDATE realm_cell SET owner_account_id=$1,occupancy_version=occupancy_version+1 WHERE location_id='cell-0-200'", db);
        cell.Parameters.AddWithValue(account);
        await cell.ExecuteNonQueryAsync();
    }

    private static async Task SeedExportRowsAsync(string owner, string other)
    {
        await SeedExportRowAsync(owner, "owner");
        await SeedExportRowAsync(other, "other");
    }

    private static async Task SeedExportRowAsync(string account, string suffix)
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var wallet = new NpgsqlCommand("INSERT INTO wallet_paid(account_id,balance) VALUES($1,10)", db);
        wallet.Parameters.AddWithValue(account);
        await wallet.ExecuteNonQueryAsync();
        await using var ledger = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,10,'iap_grant',$3,$4)", db);
        ledger.Parameters.AddWithValue("export-entry-" + suffix);
        ledger.Parameters.AddWithValue(account);
        ledger.Parameters.AddWithValue("export-ref-" + suffix);
        ledger.Parameters.AddWithValue("export-request-" + suffix);
        await ledger.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection db, string sql)
    {
        await using var command = new NpgsqlCommand(sql, db);
        return await command.ExecuteScalarAsync();
    }

    private sealed class CloudSaveDeletionFake : ICloudSaveDeletionAdapter
    {
        private readonly bool result;
        public CloudSaveDeletionFake(bool result) => this.result = result;
        public Task<bool> DeletePlayerDataAsync(string accountId, CancellationToken cancellationToken = default) => Task.FromResult(result);
    }
}
