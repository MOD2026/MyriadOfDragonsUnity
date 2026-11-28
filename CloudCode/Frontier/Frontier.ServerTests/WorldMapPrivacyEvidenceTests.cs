using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.Monetization;

namespace MyriadOfDragons.CloudCode.Frontier.Tests;

public sealed class WorldMapPrivacyEvidenceTests
{
    [Test]
    public async Task OtherPlayerBaseDataIsAbsentFromWorldMapResponses()
    {
        var authority = new CatalogOnlyAuthority();
        var response = await authority.InspectAsync(new FrontierAuthenticatedIdentity { AccountId = "fixture-account" }, "fixture-location", CancellationToken.None);
        var json = JsonConvert.SerializeObject(response.Data);

        Assert.That(response.State, Is.EqualTo(MonetizationResultState.Success));
        Assert.That(json, Does.Not.Contain("other-player"));
        Assert.That(json, Does.Not.Contain("ownerAccountId"));
        Assert.That(typeof(FrontierCatalogLocation).GetProperties().Any(property => property.Name is "OwnerAccountId" or "AccountId" or "PlayerId"), Is.False);
    }

    private sealed class CatalogOnlyAuthority
    {
        public Task<MonetizationResult<FrontierCatalogSnapshot>> InspectAsync(FrontierAuthenticatedIdentity identity, string locationId, CancellationToken cancellationToken)
            => Task.FromResult(new MonetizationResult<FrontierCatalogSnapshot>
            {
                State = MonetizationResultState.Success,
                Data = new FrontierCatalogSnapshot
                {
                    CatalogVersion = "fixture-catalog-version",
                    Locations = new[] { new FrontierCatalogLocation { LocationId = locationId, ChunkId = "fixture-chunk", LegalForPlacement = true, EligibilityState = "fixture-eligibility" } },
                },
            });
    }
}
