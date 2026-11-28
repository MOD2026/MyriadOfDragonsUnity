using NUnit.Framework;
using Npgsql;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class SafetyAuthorityTests
{
    private static string Connection => TestDatabase.Connection;

    [SetUp]
    public async Task ResetSafetyTables()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE safety_reports,safety_report,safety_block", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task ElevenReportsAreRejectedAndReplayReturnsReceipt()
    {
        var authority = new SafetyAuthority(Connection);
        var now = DateTime.UtcNow;
        var first = await authority.SubmitReportAsync("reporter", "reported", "Spam", "report-1", now);
        var replay = await authority.SubmitReportAsync("reporter", "reported", "Spam", "report-1", now);
        Assert.That(replay.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
        for (var i = 2; i <= 10; i++)
        {
            Assert.That((await authority.SubmitReportAsync("reporter", "reported", "Spam", $"report-{i}", now)).Code, Is.EqualTo(RealmResultCode.Success));
        }
        Assert.That((await authority.SubmitReportAsync("reporter", "reported", "Spam", "report-11", now)).Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task BlockAndUnblockArePersisted()
    {
        var authority = new SafetyAuthority(Connection);
        Assert.That((await authority.SetBlockAsync("a", "b", true)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That((await authority.SetBlockAsync("a", "b", false)).Code, Is.EqualTo(RealmResultCode.Success));
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM safety_block WHERE account_id='a' AND blocked_account_ref='b'", db);
        Assert.That((long)await command.ExecuteScalarAsync(), Is.EqualTo(0));
    }
}
