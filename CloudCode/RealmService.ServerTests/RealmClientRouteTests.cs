using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[NonParallelizable]
public sealed class RealmClientRouteTests
{
    private static readonly string[] MutationRoutes =
    {
        "/v1/realm/SafetyReport", "/v1/realm/SafetyBlock", "/v1/realm/SafetyUnblock", "/v1/realm/MailClaim", "/v1/realm/MailMarkRead",
        "/v1/realm/DailyLoginClaim", "/v1/realm/GuildCreate", "/v1/realm/GuildJoin", "/v1/realm/GuildLeave",
        "/v1/realm/GuildKick", "/v1/realm/GuildRole", "/v1/realm/GuildTransfer", "/v1/realm/GuildRelocationWrit",
        "/v1/realm/GuildDonation", "/v1/realm/AccountDeletionRequest", "/v1/realm/AccountDeletionCancel", "/v1/realm/AccountDeletionStatus"
    };

    [Test]
    public async Task ExactRealmRoutesRequireServiceAuthentication()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        foreach (var route in MutationRoutes)
        {
            var response = await client.PostAsJsonAsync(route, new { requestId = "route-auth" });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), route);
        }
    }

    [Test]
    public async Task ExactRealmRoutesRejectMissingTrustedAccount()
    {
        Environment.SetEnvironmentVariable("REALM_SERVICE_KEY", "route-key");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Service-Key", "route-key");
        foreach (var route in MutationRoutes)
        {
            var response = await client.PostAsJsonAsync(route, new { requestId = "route-account" });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), route);
        }
    }
}
