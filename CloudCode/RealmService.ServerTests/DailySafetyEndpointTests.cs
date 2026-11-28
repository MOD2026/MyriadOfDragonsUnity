using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class DailySafetyEndpointTests
{
    [Test]
    public async Task DailyQuestAndSafetyRoutesAcceptTrustedRequests()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "daily-test-key");
        Environment.SetEnvironmentVariable("REALM_PG_CONN", TestDatabase.Connection);
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "daily-test-key");
        client.DefaultRequestHeaders.Add("X-Account-Id", "daily-account");
        Assert.That((await client.PostAsJsonAsync("/v1/daily-login/claim", new { requestId = "daily-http" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.PostAsJsonAsync("/v1/quest/claim", new { questId = "quest-http", requestId = "quest-http" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.PostAsJsonAsync("/v1/safety/report", new { reportedAccountId = "reported", reason = "Spam", requestId = "report-http" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.PostAsJsonAsync("/v1/safety/block", new { blockedAccountId = "blocked" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.PostAsJsonAsync("/v1/safety/unblock", new { blockedAccountId = "blocked" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
