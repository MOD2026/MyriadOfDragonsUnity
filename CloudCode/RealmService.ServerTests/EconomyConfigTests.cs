using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
public sealed class EconomyConfigTests
{
    [Test]
    public void HotspotRowsMatchApprovedTierTable()
    {
        Assert.That(EconomyConfigProvider.HotspotForTier(1), Is.EqualTo(new HotspotEconomyRow(1, 135, 8, 5, 0)));
        Assert.That(EconomyConfigProvider.HotspotForTier(2), Is.EqualTo(new HotspotEconomyRow(2, 225, 15, 15, 0)));
        Assert.That(EconomyConfigProvider.HotspotForTier(3), Is.EqualTo(new HotspotEconomyRow(3, 360, 25, 30, 3)));
        Assert.That(EconomyConfigProvider.HotspotForTier(4), Is.EqualTo(new HotspotEconomyRow(4, 540, 40, 45, 3)));
    }

    [Test]
    public void GuildDonationRowsAndResearchCostsAreConfigured()
    {
        Assert.That(EconomyConfigProvider.DonationForGold(450)?.Contribution, Is.EqualTo(10));
        Assert.That(EconomyConfigProvider.DonationForGold(1300)?.Contribution, Is.EqualTo(25));
        Assert.That(EconomyConfigProvider.DonationForGold(2500)?.Contribution, Is.EqualTo(50));
        Assert.That(EconomyConfigProvider.Current.ResearchTierCosts, Is.EqualTo(new long[] { 4000, 8000, 12000, 18000, 24000, 32000, 42000, 54000, 70000 }));
    }

    [Test]
    public void GuildStoreDoesNotContainEnergyPotion()
    {
        Assert.That(EconomyConfigProvider.Current.GuildStore.Any(row => row.ItemId.Contains("energy", StringComparison.OrdinalIgnoreCase)), Is.False);
    }
}
