using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class HealthEndpointTests
{
    [Test]
    public async Task HealthIsLivenessOnly()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("status").GetString(), Is.EqualTo("alive"));
    }

    [Test]
    public async Task ReadyChecksDatabaseAndReportsSchemaVersion()
    {
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        Environment.SetEnvironmentVariable("REALM_SCHEMA_VERSION", "beta-2026-10-19");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/ready");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("status").GetString(), Is.EqualTo("ready"));
        Assert.That(body.RootElement.GetProperty("schemaVersion").GetString(), Is.EqualTo("beta-2026-10-19"));
    }

    [Test]
    public async Task ReadyFailsClosedWhenDatabaseIsUnavailable()
    {
        Environment.SetEnvironmentVariable("REALM_PG_CONN", "Host=127.0.0.1;Port=1;Database=missing;Username=missing;Password=missing;Timeout=1");
        Environment.SetEnvironmentVariable("REALM_SCHEMA_VERSION", "beta-2026-10-19");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/ready");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("code").GetString(), Is.EqualTo("STORAGE_UNAVAILABLE"));
    }
}
