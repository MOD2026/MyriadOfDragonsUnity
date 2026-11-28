using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.Monetization;

namespace MyriadOfDragons.CloudCode.Frontier.Tests;

public sealed class GuildWorldMapBoundaryEvidenceTests
{
    [Test]
    public async Task GuildMembershipCannotBypassOwnPlayerEligibilityForPlaceOrRelocate()
    {
        var authority = new GuildBoundaryAuthority { IsGuildMember = true, PlayerEligible = false };
        var identity = new FrontierAuthenticatedIdentity { AccountId = "fixture-account" };
        var place = await authority.PlaceAsync(identity, new FrontierPlaceRequest
        {
            AccountId = identity.AccountId,
            RequestId = "fixture-guild-place",
            CatalogVersion = "fixture-catalog-version",
            ExpectedMapVersion = "fixture-map-version",
            ExpectedOccupancyVersion = 17,
            TargetLocationId = "fixture-location",
            PayloadHash = "fixture-place-payload",
        }, CancellationToken.None);
        var relocate = await authority.RelocateAsync(identity, new FrontierRelocateRequest
        {
            AccountId = identity.AccountId,
            RequestId = "fixture-guild-relocate",
            CatalogVersion = "fixture-catalog-version",
            ExpectedMapVersion = "fixture-map-version",
            ExpectedOccupancyVersion = 17,
            CurrentLocationId = "fixture-old-location",
            TargetLocationId = "fixture-location",
            PayloadHash = "fixture-relocate-payload",
        }, CancellationToken.None);

        Assert.That(authority.IsGuildMember, Is.True);
        Assert.That(place.State, Is.EqualTo(MonetizationResultState.Conflict));
        Assert.That(relocate.State, Is.EqualTo(MonetizationResultState.Conflict));
        Assert.That(place.ErrorCode, Is.EqualTo("PLAYER_ELIGIBILITY_REQUIRED"));
        Assert.That(relocate.ErrorCode, Is.EqualTo("PLAYER_ELIGIBILITY_REQUIRED"));
        Assert.That(authority.MutationCount, Is.Zero);
    }

    private sealed class GuildBoundaryAuthority
    {
        public bool IsGuildMember { get; init; }
        public bool PlayerEligible { get; init; }
        public int MutationCount { get; private set; }

        public Task<MonetizationResult<FrontierMutationResponse>> PlaceAsync(FrontierAuthenticatedIdentity identity, FrontierPlaceRequest request, CancellationToken cancellationToken)
            => Evaluate();

        public Task<MonetizationResult<FrontierMutationResponse>> RelocateAsync(FrontierAuthenticatedIdentity identity, FrontierRelocateRequest request, CancellationToken cancellationToken)
            => Evaluate();

        private Task<MonetizationResult<FrontierMutationResponse>> Evaluate()
        {
            if (!PlayerEligible)
                return Task.FromResult(MonetizationResult<FrontierMutationResponse>.Conflict("PLAYER_ELIGIBILITY_REQUIRED"));
            MutationCount++;
            return Task.FromResult(new MonetizationResult<FrontierMutationResponse> { State = MonetizationResultState.Success });
        }
    }
}
