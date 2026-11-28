using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class RateLimitTests
{
    private readonly Dictionary<string, string?> originalEnvironment = new();

    [SetUp]
    public void SetUp()
    {
        foreach (var key in new[] { "REALM_RATE_LIMIT_CAPACITY", "REALM_RATE_LIMIT_PER_MINUTE", "REALM_STRICT_RATE_LIMIT_CAPACITY", "REALM_STRICT_RATE_LIMIT_PER_MINUTE", "REALM_MAP_READ_RATE_LIMIT_CAPACITY", "REALM_MAP_READ_RATE_LIMIT_PER_MINUTE" })
        {
            originalEnvironment[key] = Environment.GetEnvironmentVariable(key);
        }

        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "2");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "2");
        Environment.SetEnvironmentVariable("REALM_STRICT_RATE_LIMIT_CAPACITY", "10");
        Environment.SetEnvironmentVariable("REALM_STRICT_RATE_LIMIT_PER_MINUTE", "10");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var pair in originalEnvironment)
        {
            Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }
    }

    [Test]
    public async Task BurstReturns429WithRetryAfter()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "rate-burst");
        Assert.That((await SendAsync(client)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await SendAsync(client)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        using var limited = await SendAsync(client);
        Assert.That(limited.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        using var body = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("errorCode").GetString(), Is.EqualTo("RATE_LIMITED"));
        Assert.That(body.RootElement.GetProperty("retryAfterSeconds").GetInt32(), Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public async Task TokenRefillsAfterConfiguredInterval()
    {
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "1");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "120");
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "rate-refill");
        Assert.That((await SendAsync(client)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await SendAsync(client)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        await Task.Delay(600);
        Assert.That((await SendAsync(client)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task PlayersHaveIndependentBuckets()
    {
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "1");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "1");
        using var factory = CreateFactory();
        using var first = CreateClient(factory, "rate-first");
        using var second = CreateClient(factory, "rate-second");
        Assert.That((await SendAsync(first)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await SendAsync(first)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await SendAsync(second)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task StrictRoutesUseStricterBucket()
    {
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "10");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "10");
        Environment.SetEnvironmentVariable("REALM_STRICT_RATE_LIMIT_CAPACITY", "1");
        Environment.SetEnvironmentVariable("REALM_STRICT_RATE_LIMIT_PER_MINUTE", "1");
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "rate-strict");
        Assert.That((await SendAsync(client, "/v1/realm/GuildDonate")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await SendAsync(client, "/v1/realm/GuildDonate")).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task WorldMapReadRoutesUseConfiguredReadBucket()
    {
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_CAPACITY", "10");
        Environment.SetEnvironmentVariable("REALM_RATE_LIMIT_PER_MINUTE", "10");
        Environment.SetEnvironmentVariable("REALM_MAP_READ_RATE_LIMIT_CAPACITY", "1");
        Environment.SetEnvironmentVariable("REALM_MAP_READ_RATE_LIMIT_PER_MINUTE", "1");
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "rate-map-read");
        Assert.That((await SendAsync(client, "/v1/worldmap/overview")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await SendAsync(client, "/v1/worldmap/overview")).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task WorldMapRead121stRequestIsRejectedAtTheConfiguredMinuteLimit()
    {
        Environment.SetEnvironmentVariable("REALM_MAP_READ_RATE_LIMIT_CAPACITY", "120");
        Environment.SetEnvironmentVariable("REALM_MAP_READ_RATE_LIMIT_PER_MINUTE", "120");
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "rate-map-121st-" + Guid.NewGuid().ToString("N"));
        HttpStatusCode last = HttpStatusCode.OK;
        for (var index = 0; index < 121; index++)
        {
            using var response = await SendAsync(client, "/v1/worldmap/chunks", "{\"chunks\":[]}");
            last = response.StatusCode;
        }

        Assert.That(last, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        return new WebApplicationFactory<Program>();
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string accountId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Account-Id", accountId);
        return client;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path = "/v1/guild/create", string body = "{}")
    {
        return client.PostAsync(path, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
    }
}
