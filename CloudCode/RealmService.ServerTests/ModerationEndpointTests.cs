using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class ModerationEndpointTests
{
    private const string ServiceKey = "moderation-endpoint-test-key";

    [SetUp]
    public async Task SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", ServiceKey);
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        await using var db = new NpgsqlConnection(TestDatabase.Connection);
        await db.OpenAsync();
        await using var schema = new NpgsqlCommand("CREATE TABLE IF NOT EXISTS safety_mute(account_id text NOT NULL,muted_account_ref text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,muted_account_ref))", db);
        await schema.ExecuteNonQueryAsync();
        await using var clear = new NpgsqlCommand("TRUNCATE safety_mute", db);
        await clear.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task MutedAccountIsDeniedAndUnmuteAllowsIt()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO safety_mute(account_id,muted_account_ref) VALUES('moderator','muted-player')", db);
            await command.ExecuteNonQueryAsync();
        }

        using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory, "muted-player");
        var denied = await client.PostAsJsonAsync("/v1/moderation/chat-send-allowed", new { });
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await ReadJsonAsync(denied)).GetProperty("allowed").GetBoolean(), Is.False);

        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("DELETE FROM safety_mute WHERE muted_account_ref='muted-player'", db);
            await command.ExecuteNonQueryAsync();
        }

        var allowed = await client.PostAsJsonAsync("/v1/moderation/chat-send-allowed", new { });
        Assert.That((await ReadJsonAsync(allowed)).GetProperty("allowed").GetBoolean(), Is.True);
    }

    [Test]
    public async Task MissingServiceKeyReturnsUnauthorized()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Account-Id", "player-a");
        var response = await client.PostAsJsonAsync("/v1/moderation/chat-send-allowed", new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task LookupDoesNotLeakAnotherPlayersModerationState()
    {
        await using (var db = new NpgsqlConnection(TestDatabase.Connection))
        {
            await db.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO safety_mute(account_id,muted_account_ref) VALUES('moderator','other-player')", db);
            await command.ExecuteNonQueryAsync();
        }

        using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory, "visible-player");
        var response = await client.PostAsJsonAsync("/v1/moderation/chat-send-allowed", new { });
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body, Does.Not.Contain("other-player"));
        Assert.That(body, Does.Not.Contain("moderator"));
        Assert.That(JsonDocument.Parse(body).RootElement.GetProperty("allowed").GetBoolean(), Is.True);
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string accountId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", ServiceKey);
        client.DefaultRequestHeaders.Add("X-Account-Id", accountId);
        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }
}
