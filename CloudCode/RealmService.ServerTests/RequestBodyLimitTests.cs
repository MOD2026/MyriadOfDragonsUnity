using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
[NonParallelizable]
public sealed class RequestBodyLimitTests
{
    [SetUp]
    public void SetUp()
    {
        Environment.SetEnvironmentVariable("REALM_MAX_BODY_BYTES", "65536");
        Environment.SetEnvironmentVariable("REALM_MAX_BODY_BYTES_V1_REALM_GRANTUNACKED", null);
    }

    [Test]
    public async Task DefaultLimitReturns413WithStandardEnvelope()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var content = new StringContent(new string('x', 65537), System.Text.Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/realm/GrantUnacked", content);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("errorCode").GetString(), Is.EqualTo("REQUEST_BODY_TOO_LARGE"));
        Assert.That(body.RootElement.GetProperty("maxBytes").GetInt64(), Is.EqualTo(65536));
    }

    [Test]
    public async Task RouteOverrideAllowsConfiguredLargerPayload()
    {
        Environment.SetEnvironmentVariable("REALM_MAX_BODY_BYTES_V1_REALM_GRANTUNACKED", "131072");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var content = new StringContent(new string('x', 65537), System.Text.Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/realm/GrantUnacked", content);
        Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }
}
