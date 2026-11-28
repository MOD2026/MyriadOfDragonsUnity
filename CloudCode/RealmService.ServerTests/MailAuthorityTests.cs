using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class MailAuthorityTests
{
    private static string Connection => TestDatabase.Connection;

    [SetUp]
    public async Task ResetMailTables()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE quest_claim,daily_login_claim,safety_reports,safety_report,safety_block,mail_receipt,mail_attachment,mail_message,guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task SendListReadAndDeleteAreRecipientScoped()
    {
        var authority = new MailAuthority(Connection);
        var messageId = await authority.SendMailAsync("recipient", null, "System", "subject", "body");
        Assert.That((await authority.ListInboxAsync("recipient", 0, 20)).Single(), Is.EqualTo(messageId));
        await authority.MarkReadAsync("recipient", messageId);
        await authority.DeleteMailAsync("recipient", messageId);
        Assert.That((await authority.ListInboxAsync("recipient", 0, 20)), Is.Empty);
    }

    [Test]
    public async Task UnreadCountTracksReadState()
    {
        var authority = new MailAuthority(Connection);
        var messageId = await authority.SendMailAsync("recipient", null, "System", "subject", "body");
        Assert.That(await authority.GetUnreadCountAsync("recipient"), Is.EqualTo(1));
        await authority.MarkReadAsync("recipient", messageId);
        Assert.That(await authority.GetUnreadCountAsync("recipient"), Is.EqualTo(0));
    }

    [Test]
    public async Task SafetyBlockRejectsPlayerMail()
    {
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO safety_block(account_id,blocked_account_ref) VALUES('recipient','sender')", db);
            await command.ExecuteNonQueryAsync();
        }
        var authority = new MailAuthority(Connection);
        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => authority.SendMailAsync("recipient", "sender", "Player", "subject", "body"));
        Assert.That(exception!.Message, Is.EqualTo("MAIL_BLOCKED"));
    }

    [Test]
    public async Task ClaimAttachmentIsExactlyOnceAndReplays()
    {
        var authority = new MailAuthority(Connection);
        await authority.SendMailAsync("recipient", "sender", "Player", "subject", "body", "attachment");
        var first = await authority.ClaimAttachmentAsync("recipient", "attachment", "claim-1");
        var replay = await authority.ClaimAttachmentAsync("recipient", "attachment", "claim-1");
        var duplicate = await authority.ClaimAttachmentAsync("recipient", "attachment", "claim-2");
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(replay.Receipt!.Replayed, Is.True);
        Assert.That(duplicate.Code, Is.EqualTo(RealmResultCode.Conflict));
    }
}
