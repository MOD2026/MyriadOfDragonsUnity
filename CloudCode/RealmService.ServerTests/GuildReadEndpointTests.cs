using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class GuildReadEndpointTests
{
    [SetUp]
    public async Task SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var research = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS guild_research_bank(guild_id text PRIMARY KEY,balance bigint NOT NULL DEFAULT 0,state_version bigint NOT NULL DEFAULT 1)", db);
        await research.ExecuteNonQueryAsync();
        await using var truncate = new NpgsqlCommand("TRUNCATE guild_writ_receipt,guild_contribution,guild_receipt,guild_member,guild CASCADE", db);
        await truncate.ExecuteNonQueryAsync();
        foreach (var guild in new[] { ("read-a", "alpha"), ("read-b", "beta"), ("read-c", "gamma") })
        {
            await using var insert = new NpgsqlCommand("INSERT INTO guild(guild_id,name_key,emblem_key,leader_account_id) VALUES($1,$2,'default',$1)", db);
            insert.Parameters.AddWithValue(guild.Item1);
            insert.Parameters.AddWithValue(guild.Item2);
            await insert.ExecuteNonQueryAsync();
            await using var member = new NpgsqlCommand("INSERT INTO guild_member(guild_id,account_id,rank) VALUES($1,$1,'R5')", db);
            member.Parameters.AddWithValue(guild.Item1);
            await member.ExecuteNonQueryAsync();
        }
    }

    private static async Task<(HttpClient Client, WebApplicationFactory<Program> Factory)> ClientAsync(string account)
    {
        var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", account);
        return (client, factory);
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string route, object body)
    {
        using var response = await client.PostAsJsonAsync(route, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Test]
    public async Task GuildlessAccountGetsEmptyMine()
    {
        var pair = await ClientAsync("read-lonely");
        using var client = pair.Client;
        using var factory = pair.Factory;
        var result = await PostAsync(client, "/v1/realm/GuildGetMine", new { });
        Assert.That(result.GetProperty("code").GetString(), Is.EqualTo("Success"));
        Assert.That(result.GetProperty("guild").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(result.GetProperty("members").GetArrayLength(), Is.EqualTo(0));
    }

    [Test]
    public async Task GuildListClampsPagingAndReturnsCountsAndLeader()
    {
        var pair = await ClientAsync("read-lonely");
        using var client = pair.Client;
        using var factory = pair.Factory;
        var result = await PostAsync(client, "/v1/realm/GuildList", new { page = 1, pageSize = 2, query = "" });
        Assert.That(result.GetProperty("total").GetInt32(), Is.EqualTo(3));
        Assert.That(result.GetProperty("guilds").GetArrayLength(), Is.EqualTo(2));
        Assert.That(result.GetProperty("guilds")[0].GetProperty("memberCount").GetInt32(), Is.EqualTo(1));
        Assert.That(result.GetProperty("guilds")[0].GetProperty("leaderAccountId").GetString(), Is.Not.Null);
    }

    [Test]
    public async Task MineIsAccountScopedAndReturnsMembersAndState()
    {
        var pair = await ClientAsync("read-a");
        using var client = pair.Client;
        using var factory = pair.Factory;
        var mine = await PostAsync(client, "/v1/realm/GuildGetMine", new { });
        Assert.That(mine.GetProperty("guild").GetProperty("guildId").GetString(), Is.EqualTo("read-a"));
        Assert.That(mine.GetProperty("members").GetArrayLength(), Is.EqualTo(1));
        Assert.That(mine.GetProperty("guild").GetProperty("myRank").GetString(), Is.EqualTo("R5"));
        Assert.That(mine.GetProperty("storeLimits").GetArrayLength(), Is.GreaterThan(0));
    }
}
