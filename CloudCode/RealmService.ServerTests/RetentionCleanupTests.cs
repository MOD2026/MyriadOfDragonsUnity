using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class RetentionCleanupTests
{
    [SetUp]
    public async Task SetUp()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE safety_report,safety_reports,mail_attachment,mail_message CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task MailAndReportsUseConfiguredRetentionAndKeepLiveRows()
    {
        var now = new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await ExecuteAsync(db, "INSERT INTO mail_message(message_id,recipient_account_id,category,subject_key,body_key,created_utc,expires_utc) VALUES('old-mail','retention-owner','System','s','b',$1,$2)", now.UtcDateTime.AddDays(-91), now.UtcDateTime.AddDays(30));
            await ExecuteAsync(db, "INSERT INTO mail_message(message_id,recipient_account_id,category,subject_key,body_key,created_utc,expires_utc) VALUES('live-mail','retention-owner','System','s','b',$1,$2)", now.UtcDateTime.AddDays(-1), now.UtcDateTime.AddDays(30));
            await ExecuteAsync(db, "INSERT INTO mail_attachment(attachment_id,message_id,state) VALUES('unclaimed','old-mail','Available')");
            await ExecuteAsync(db, "INSERT INTO safety_report(report_id,reporter_account_id,reported_account_ref,reason,request_id,created_utc) VALUES('old-report','retention-owner','other','Spam','r1',$1)", now.UtcDateTime.AddDays(-181));
            await ExecuteAsync(db, "INSERT INTO safety_reports(report_id,reporter,reported,reason,request_id,receipt_id,created_utc) VALUES('old-report-2','retention-owner','other','Spam','r2','x',$1)", now.UtcDateTime.AddDays(-181));
        }
        var result = await new RetentionCleanupJob(TestDatabase.Connection, new RealmRetentionPolicy(90, 90, 180)).ExecuteAsync(now);
        Assert.That(result.ReportsDeleted, Is.EqualTo(2));
        Assert.That(result.MailDeleted, Is.Zero);
        await using var check = new NpgsqlConnection(TestDatabase.Connection);
        await check.OpenAsync();
        await using var query = new NpgsqlCommand("SELECT count(*) FROM mail_message WHERE message_id='live-mail'", check);
        Assert.That(Convert.ToInt32(await query.ExecuteScalarAsync()), Is.EqualTo(1));
    }

    [Test]
    public async Task ExpiredUnclaimedAttachmentIsRemovedAfterThePostExpiryWindow()
    {
        var now = new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await ExecuteAsync(db, "INSERT INTO mail_message(message_id,recipient_account_id,category,subject_key,body_key,created_utc,expires_utc) VALUES('expired-mail','retention-expired','System','s','b',$1,$2)", now.UtcDateTime.AddDays(-181), now.UtcDateTime.AddDays(-91));
        await ExecuteAsync(db, "INSERT INTO mail_attachment(attachment_id,message_id,state) VALUES('expired-attachment','expired-mail','Available')");
        var result = await new RetentionCleanupJob(TestDatabase.Connection, new RealmRetentionPolicy(90, 90, 180)).ExecuteAsync(now);
        Assert.That(result.MailDeleted, Is.EqualTo(1));
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, string sql, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db);
        for (var index = 0; index < values.Length; index++) command.Parameters.AddWithValue(values[index]);
        await command.ExecuteNonQueryAsync();
    }
}
