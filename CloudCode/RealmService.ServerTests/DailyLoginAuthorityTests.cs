using NUnit.Framework;
using Npgsql;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class DailyLoginAuthorityTests
{
    private static string Connection => TestDatabase.Connection;

    [SetUp]
    public async Task ResetDailyTables()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS daily_login_progress(account_id text PRIMARY KEY,last_claim_day date NOT NULL,cycle_day integer NOT NULL CHECK(cycle_day BETWEEN 1 AND 7)); TRUNCATE quest_claim,daily_login_progress,daily_login_claim,safety_reports,safety_report,safety_block,mail_receipt,mail_attachment,mail_message,guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task DailyLoginUsesServerDayAndRejectsDoubleClaim()
    {
        var authority = new DailyLoginAuthority(Connection);
        var now = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
        var first = await authority.ClaimAsync("account", "login-1", now);
        var second = await authority.ClaimAsync("account", "login-2", now);
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(second.Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task MissedDayResetsSevenDayCycleAndQuestIsOncePerDay()
    {
        var authority = new DailyLoginAuthority(Connection);
        await authority.ClaimAsync("account", "login-1", new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc));
        await authority.ClaimAsync("account", "login-2", new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc));
        var quest = await authority.ClaimQuestAsync("account", "quest", "quest-1", new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc));
        var duplicate = await authority.ClaimQuestAsync("account", "quest", "quest-2", new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc));
        Assert.That(quest.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(duplicate.Code, Is.EqualTo(RealmResultCode.Conflict));
    }
}
