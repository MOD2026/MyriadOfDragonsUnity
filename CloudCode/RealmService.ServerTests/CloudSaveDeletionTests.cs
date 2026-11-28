using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

public sealed class CloudSaveDeletionTests
{
    [Test]
    public async Task DefaultCloudSaveDeletionAdapterFailsClosed()
    {
        var adapter = new UnavailableCloudSaveDeletionAdapter();
        Assert.That(await adapter.DeletePlayerDataAsync("account"), Is.False);
    }
}
