using MyriadOfDragons.CloudCode.RealmService;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class StartupConfigurationTests
{
    [Test]
    public void ProductionConfigurationListsAllRequiredVariables()
    {
        var missing = StartupConfiguration.MissingProductionVariables(new ConfigurationBuilder().Build(), _ => null);
        Assert.That(missing, Is.EquivalentTo(new[] { "REALM_SERVICE_KEY", "REALM_PG_CONN", "REALM_SERVICE_URL", "REALM_PLAY_SERVICE_ACCOUNT_JSON", "REALM_PLAY_PACKAGE" }));
    }
}
