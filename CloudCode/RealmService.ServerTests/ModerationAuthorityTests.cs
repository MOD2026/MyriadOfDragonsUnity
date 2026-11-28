using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
public sealed class ModerationAuthorityTests
{
    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var schema = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS safety_mute(account_id text NOT NULL,muted_account_ref text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,muted_account_ref))", db);
        await schema.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand("TRUNCATE safety_mute,safety_reports,safety_block CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task ReportStoresReporterTargetReasonAndChatExcerpt()
    {
        var authority = new SafetyAuthority(TestDatabase.Connection);
        var result = await authority.SubmitReportAsync("reporter", "target", "Harassment", "server-captured excerpt", "moderation-1", DateTime.UtcNow);
        Assert.That(result.Code, Is.EqualTo(RealmResultCode.Success));
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT reporter,reported,reason,note FROM safety_reports WHERE request_id='moderation-1'", db);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.That(await reader.ReadAsync(), Is.True);
        Assert.That(reader.GetString(0), Is.EqualTo("reporter"));
        Assert.That(reader.GetString(1), Is.EqualTo("target"));
        Assert.That(reader.GetString(2), Is.EqualTo("Harassment"));
        Assert.That(reader.GetString(3), Is.EqualTo("server-captured excerpt"));
    }

    [Test]
    public async Task BlockAndMutePreventChatSendForTheTarget()
    {
        var authority = new SafetyAuthority(TestDatabase.Connection);
        Assert.That((await authority.SetBlockAsync("target", "sender", true)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(await authority.IsChatSendAllowedAsync("sender", "target"), Is.False);
        Assert.That((await authority.SetBlockAsync("target", "sender", false)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(await authority.IsChatSendAllowedAsync("sender", "target"), Is.True);
        Assert.That((await authority.SetMuteAsync("target", "sender", true)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(await authority.IsChatSendAllowedAsync("sender", "target"), Is.False);
    }
}
