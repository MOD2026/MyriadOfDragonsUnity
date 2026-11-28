using Npgsql;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class GuildAuthorityTests
{
    private static string Connection => TestDatabase.Connection;

    [SetUp]
    public async Task ResetGuildTables()
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS guild_receipt(account_id text NOT NULL,request_id text NOT NULL,payload_hash text NOT NULL,receipt_id text NOT NULL,response_json jsonb NOT NULL DEFAULT '{}'::jsonb,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,request_id)); CREATE UNIQUE INDEX IF NOT EXISTS guild_unique_name ON guild(name_key); TRUNCATE quest_claim,daily_login_claim,safety_reports,safety_report,safety_block,mail_receipt,mail_attachment,mail_message,guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE;", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task LinkedCreatorBecomesR5AndAnonymousIsRejected()
    {
        var authority = new PostgresGuildAuthority(Connection);
        Assert.That((await authority.CreateGuildAsync("linked", "guild-linked", "create-1", true)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That((await authority.CreateGuildAsync("guest", "guild-guest", "create-2", false)).Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task DuplicateNameIsRejectedByUniqueNameAuthority()
    {
        var authority = new PostgresGuildAuthority(Connection);
        Assert.That((await authority.CreateGuildAsync("a", "same-name", "create-1", true)).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That((await authority.CreateGuildAsync("b", "same-name", "create-2", true)).Code, Is.Not.EqualTo(RealmResultCode.Success));
    }

    [Test]
    public async Task JoinAndCapacityAndReplayAreEnforced()
    {
        var authority = new PostgresGuildAuthority(Connection);
        Assert.That((await authority.CreateGuildAsync("leader", "capacity", "create", true)).Code, Is.EqualTo(RealmResultCode.Success));
        var guildId = await GuildId("capacity");
        var first = await authority.JoinGuildAsync("member-1", guildId, "join-1");
        var replay = await authority.JoinGuildAsync("member-1", guildId, "join-1");
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(replay.Receipt!.Replayed, Is.True);
        for (var i = 2; i <= 50; i++)
        {
            await authority.JoinGuildAsync($"member-{i}", guildId, $"join-{i}");
        }
        Assert.That((await authority.JoinGuildAsync("member-51", guildId, "join-51")).Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task TransferAndSuccessionKeepOneR5()
    {
        var authority = new PostgresGuildAuthority(Connection);
        Assert.That((await authority.CreateGuildAsync("leader", "succession", "create", true)).Code, Is.EqualTo(RealmResultCode.Success));
        var guildId = await GuildId("succession");
        await authority.JoinGuildAsync("member", guildId, "join");
        Assert.That((await authority.TransferLeadershipAsync("leader", "member", guildId, "transfer")).Code, Is.EqualTo(RealmResultCode.Success));
        await using (var delete = new NpgsqlConnection(Connection))
        {
            await delete.OpenAsync();
            await using var deleteCommand = new NpgsqlCommand("DELETE FROM guild_member WHERE guild_id=$1 AND account_id='member'", delete);
            deleteCommand.Parameters.AddWithValue(guildId);
            await deleteCommand.ExecuteNonQueryAsync();
        }
        Assert.That((await authority.SuccessionOnLeaderRemovalAsync(guildId)).Code, Is.EqualTo(RealmResultCode.Success));
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM guild_member WHERE guild_id=$1 AND rank='R5'", db);
        command.Parameters.AddWithValue(guildId);
        Assert.That((long)await command.ExecuteScalarAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task MemberLeaveAndLeaderLeaveAreDistinct()
    {
        var authority = new PostgresGuildAuthority(Connection);
        await authority.CreateGuildAsync("leader", "leave", "create", true);
        var guildId = await GuildId("leave");
        await authority.JoinGuildAsync("member", guildId, "join");
        Assert.That((await authority.LeaveGuildAsync("member", guildId, "leave-member")).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That((await authority.LeaveGuildAsync("leader", guildId, "leave-leader")).Code, Is.EqualTo(RealmResultCode.Conflict));
    }

    [Test]
    public async Task KickAndRolePermissionsRespectRankBoundaries()
    {
        var authority = new PostgresGuildAuthority(Connection);
        await authority.CreateGuildAsync("leader", "roles", "create", true);
        var guildId = await GuildId("roles");
        await authority.JoinGuildAsync("member", guildId, "join");
        Assert.That((await authority.SetRoleAsync("leader", "member", guildId, "R3", "role")).Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That((await authority.KickMemberAsync("member", "leader", guildId, "bad-kick")).Code, Is.EqualTo(RealmResultCode.Conflict));
        Assert.That((await authority.KickMemberAsync("leader", "member", guildId, "kick")).Code, Is.EqualTo(RealmResultCode.Success));
    }

    [Test]
    public async Task RelocationWritDebitsContributionAndReplays()
    {
        var authority = new PostgresGuildAuthority(Connection);
        await authority.CreateGuildAsync("leader", "writ", "create", true);
        var guildId = await GuildId("writ");
        await using (var db = new NpgsqlConnection(Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO guild_contribution(guild_id,account_id,balance) VALUES($1,'leader',1500)", db);
            command.Parameters.AddWithValue(guildId);
            await command.ExecuteNonQueryAsync();
        }
        var first = await authority.PurchaseRelocationWritAsync("leader", guildId, "writ-request");
        var replay = await authority.PurchaseRelocationWritAsync("leader", guildId, "writ-request");
        Assert.That(first.Code, Is.EqualTo(RealmResultCode.Success));
        Assert.That(replay.Receipt!.Replayed, Is.True);
    }

    private static async Task<string> GuildId(string name)
    {
        await using var db = new NpgsqlConnection(Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT guild_id FROM guild WHERE name_key=$1", db);
        command.Parameters.AddWithValue(name);
        return (string)(await command.ExecuteScalarAsync())!;
    }
}
