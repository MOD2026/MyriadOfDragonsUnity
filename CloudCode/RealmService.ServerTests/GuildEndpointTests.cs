using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class GuildEndpointTests
{
    [SetUp]
    public async Task ResetGuilds()
    {
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE", db);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task MissingServiceKeyReturns401()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/v1/guild/create", new { name = "x", requestId = "r", linked = true });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task CreateJoinAndReplayUseTrustedHeaders()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", "http-leader");
        var name = "http-guild-" + Guid.NewGuid().ToString("N");
        var create = await client.PostAsJsonAsync("/v1/guild/create", new { name, requestId = "http-create", linked = true });
        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await create.Content.ReadFromJsonAsync<RealmMutationResult>();
        Assert.That(body!.Receipt, Is.Not.Null);
        var replay = await client.PostAsJsonAsync("/v1/guild/create", new { name, requestId = "http-create", linked = true });
        var replayBody = await replay.Content.ReadFromJsonAsync<RealmMutationResult>();
        Assert.That(replayBody!.Receipt!.ReceiptId, Is.EqualTo(body.Receipt!.ReceiptId));
        Assert.That(replayBody.Code, Is.EqualTo(body.Code));
        await using var db = new NpgsqlConnection(Environment.GetEnvironmentVariable("REALM_PG_CONN"));
        await db.OpenAsync();
        await using var lookup = new NpgsqlCommand("SELECT guild_id FROM guild WHERE leader_account_id='http-leader' ORDER BY created_utc DESC LIMIT 1", db);
        var guildId = (string)(await lookup.ExecuteScalarAsync())!;
        client.DefaultRequestHeaders.Remove("X-Account-Id");
        client.DefaultRequestHeaders.Add("X-Account-Id", "http-member");
        var join = await client.PostAsJsonAsync("/v1/guild/join", new { guildId, requestId = "http-join" });
        Assert.That(join.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
