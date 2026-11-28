using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[SetUpFixture]
public sealed class TestDatabaseCleanup
{
    private string? previousIapJobsEnabled;

    [OneTimeSetUp]
    public void DisableHostedIapJobsForTests()
    {
        previousIapJobsEnabled = Environment.GetEnvironmentVariable("REALM_IAP_JOBS_ENABLED");
        Environment.SetEnvironmentVariable("REALM_IAP_JOBS_ENABLED", "false");
    }

    [OneTimeTearDown]
    public void DropRunDatabase()
    {
        TestDatabase.Cleanup();
        Environment.SetEnvironmentVariable("REALM_IAP_JOBS_ENABLED", previousIapJobsEnabled);
    }
}
