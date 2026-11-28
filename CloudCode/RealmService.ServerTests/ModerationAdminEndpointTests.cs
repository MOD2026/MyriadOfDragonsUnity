using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class ModerationAdminEndpointTests
{
    private const string ServiceKey = "moderation-admin-test-key";

    [SetUp]
    public async Task SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", ServiceKey);
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var schema = new NpgsqlCommand("ALTER TABLE safety_mute ADD COLUMN IF NOT EXISTS expires_utc timestamptz NULL; CREATE TABLE IF NOT EXISTS safety_ban(account_id text PRIMARY KEY, expires_utc timestamptz NULL, reason text NOT NULL, created_utc timestamptz NOT NULL DEFAULT now()); CREATE TABLE IF NOT EXISTS moderation_audit(audit_id text PRIMARY KEY, actor text NOT NULL, target text NOT NULL, action text NOT NULL, report_id text NULL, note text NULL, created_utc timestamptz NOT NULL DEFAULT now());", db);
        await schema.ExecuteNonQueryAsync();
        await using var clear = new NpgsqlCommand("TRUNCATE moderation_audit, safety_ban, safety_reports CASCADE", db);
        await clear.ExecuteNonQueryAsync();
        await using var seed = new NpgsqlCommand("INSERT INTO safety_reports(report_id,reporter,reported,reason,note,status,created_utc,request_id,receipt_id) VALUES('report-1','reporter-1','target-1','Harassment','excerpt','Open',now(),'request-1','receipt-1')", db);
        await seed.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task MissingAndWrongServiceKeyReturnUnauthorized()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var missing = factory.CreateClient();
        Assert.That((await missing.GetAsync("/v1/admin/reports?status=open&limit=50")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        using var wrong = factory.CreateClient();
        wrong.DefaultRequestHeaders.Add("X-Service-Key", "wrong");
        Assert.That((await wrong.GetAsync("/v1/admin/reports?status=open&limit=50")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ReportsListAndResolveWritesAudit()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory, "admin-1");
        var listed = await client.GetFromJsonAsync<JsonElement>("/v1/admin/reports?status=open&limit=50");
        var report = listed.GetProperty("reports")[0];
        Assert.That(report.GetProperty("reporter").GetString(), Is.EqualTo("reporter-1"));
        Assert.That(report.GetProperty("target").GetString(), Is.EqualTo("target-1"));
        Assert.That(report.GetProperty("chatExcerpt").GetString(), Is.EqualTo("excerpt"));
        var resolved = await client.PostAsJsonAsync("/v1/admin/reports/report-1/resolve", new { action = "mute", durationHours = 2, note = "reviewed" });
        Assert.That(resolved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var check = new NpgsqlCommand("SELECT COUNT(*) FROM moderation_audit WHERE actor='admin-1' AND target='target-1' AND action='mute' AND report_id='report-1';", db);
        Assert.That(Convert.ToInt32(await check.ExecuteScalarAsync()), Is.EqualTo(1));
    }

    [Test]
    public async Task BanAndUnbanAreAudited()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory, "admin-2");
        var ban = await client.PostAsJsonAsync("/v1/admin/accounts/account-2/ban", new { durationHours = 4, reason = "abuse" });
        Assert.That(ban.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var unban = await client.PostAsync("/v1/admin/accounts/account-2/unban", null);
        Assert.That(unban.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var check = new NpgsqlCommand("SELECT COUNT(*) FROM moderation_audit WHERE actor='admin-2' AND target='account-2' AND action IN ('ban','unban');", db);
        Assert.That(Convert.ToInt32(await check.ExecuteScalarAsync()), Is.EqualTo(2));
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string accountId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", ServiceKey);
        client.DefaultRequestHeaders.Add("X-Account-Id", accountId);
        return client;
    }
}
