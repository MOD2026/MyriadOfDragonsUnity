using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.Monetization;

namespace MyriadOfDragons.CloudCode.Frontier.Tests;

public sealed class WorldMapVersionEvidenceTests
{
    private const string FixtureAccount = "fixture-account";
    private const string FixtureCatalogVersion = "fixture-catalog-version";
    private const string FixtureMapVersion = "fixture-map-version";
    private const long FixtureOccupancyVersion = 17;

    [Test]
    public async Task StaleCatalogMapOrOccupancyVersionRejectsPlaceAndRelocateWithoutMutation()
    {
        foreach (var mismatch in new[] { "catalog", "map", "occupancy" })
        {
            var authority = new InMemoryVersionAuthority();
            var place = await authority.PlaceAsync(new FrontierAuthenticatedIdentity { AccountId = FixtureAccount },
                PlaceRequest(mismatch), CancellationToken.None);
            var relocate = await authority.RelocateAsync(new FrontierAuthenticatedIdentity { AccountId = FixtureAccount },
                RelocateRequest(mismatch), CancellationToken.None);

            Assert.That(place.State, Is.EqualTo(MonetizationResultState.Conflict), mismatch);
            Assert.That(relocate.State, Is.EqualTo(MonetizationResultState.Conflict), mismatch);
            Assert.That(authority.MutationCount, Is.Zero, mismatch);
            Assert.That(authority.BaseLocationId, Is.EqualTo("fixture-old-location"), mismatch);
        }
    }

    private static FrontierPlaceRequest PlaceRequest(string mismatch) => new()
    {
        AccountId = FixtureAccount,
        RequestId = "fixture-place-" + mismatch,
        CatalogVersion = mismatch == "catalog" ? "stale-catalog-version" : FixtureCatalogVersion,
        ExpectedMapVersion = mismatch == "map" ? "stale-map-version" : FixtureMapVersion,
        ExpectedOccupancyVersion = mismatch == "occupancy" ? FixtureOccupancyVersion - 1 : FixtureOccupancyVersion,
        TargetLocationId = "fixture-new-location",
        PayloadHash = "fixture-place-payload-" + mismatch,
    };

    private static FrontierRelocateRequest RelocateRequest(string mismatch) => new()
    {
        AccountId = FixtureAccount,
        RequestId = "fixture-relocate-" + mismatch,
        CatalogVersion = mismatch == "catalog" ? "stale-catalog-version" : FixtureCatalogVersion,
        ExpectedMapVersion = mismatch == "map" ? "stale-map-version" : FixtureMapVersion,
        ExpectedOccupancyVersion = mismatch == "occupancy" ? FixtureOccupancyVersion - 1 : FixtureOccupancyVersion,
        CurrentLocationId = "fixture-old-location",
        TargetLocationId = "fixture-new-location",
        PayloadHash = "fixture-relocate-payload-" + mismatch,
    };

    private sealed class InMemoryVersionAuthority
    {
        public string BaseLocationId { get; private set; } = "fixture-old-location";
        public int MutationCount { get; private set; }

        public Task<MonetizationResult<FrontierMutationResponse>> PlaceAsync(FrontierAuthenticatedIdentity identity, FrontierPlaceRequest request, CancellationToken cancellationToken)
            => Check(request.CatalogVersion, request.ExpectedMapVersion, request.ExpectedOccupancyVersion);

        public Task<MonetizationResult<FrontierMutationResponse>> RelocateAsync(FrontierAuthenticatedIdentity identity, FrontierRelocateRequest request, CancellationToken cancellationToken)
            => Check(request.CatalogVersion, request.ExpectedMapVersion, request.ExpectedOccupancyVersion);

        private Task<MonetizationResult<FrontierMutationResponse>> Check(string catalogVersion, string mapVersion, long occupancyVersion)
        {
            if (catalogVersion != FixtureCatalogVersion || mapVersion != FixtureMapVersion || occupancyVersion != FixtureOccupancyVersion)
                return Task.FromResult(MonetizationResult<FrontierMutationResponse>.Conflict("STALE_VERSION"));
            MutationCount++;
            BaseLocationId = "fixture-new-location";
            return Task.FromResult(new MonetizationResult<FrontierMutationResponse> { State = MonetizationResultState.Success });
        }
    }
}
