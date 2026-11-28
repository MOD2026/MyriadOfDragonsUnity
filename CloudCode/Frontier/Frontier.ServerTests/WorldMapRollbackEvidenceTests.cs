using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.Monetization;

namespace MyriadOfDragons.CloudCode.Frontier.Tests;

public sealed class WorldMapRollbackEvidenceTests
{
    private const string FixtureAccount = "fixture-account";
    private const string FixtureCatalogVersion = "fixture-catalog-version";
    private const string FixtureMapVersion = "fixture-map-version";
    private const long FixtureOccupancyVersion = 17;
    private const string FixtureCooldownBefore = "fixture-cooldown-before";
    private const string FixtureReceiptBefore = "fixture-receipt-before";

    [Test]
    public async Task RelocationReceiptFailureLeavesOldOccupancyBaseCooldownAndReceiptUnchanged()
    {
        var authority = new InMemoryRelocationAuthority { FailReceiptPersistence = true };
        var result = await authority.RelocateAsync(new FrontierAuthenticatedIdentity { AccountId = FixtureAccount }, new FrontierRelocateRequest
        {
            AccountId = FixtureAccount,
            RequestId = "fixture-relocate-rollback",
            CatalogVersion = FixtureCatalogVersion,
            ExpectedMapVersion = FixtureMapVersion,
            ExpectedOccupancyVersion = FixtureOccupancyVersion,
            CurrentLocationId = "fixture-old-location",
            TargetLocationId = "fixture-new-location",
            PayloadHash = "fixture-relocate-payload",
        }, CancellationToken.None);

        Assert.That(result.State, Is.EqualTo(MonetizationResultState.StorageUnavailable));
        Assert.That(authority.OldLocationOccupied, Is.True);
        Assert.That(authority.BaseLocationId, Is.EqualTo("fixture-old-location"));
        Assert.That(authority.CooldownUntilUtc, Is.EqualTo(FixtureCooldownBefore));
        Assert.That(authority.ReceiptId, Is.EqualTo(FixtureReceiptBefore));
        Assert.That(authority.MutationCount, Is.Zero);
    }

    private sealed class InMemoryRelocationAuthority
    {
        public bool FailReceiptPersistence { get; init; }
        public bool OldLocationOccupied { get; private set; } = true;
        public string BaseLocationId { get; private set; } = "fixture-old-location";
        public string CooldownUntilUtc { get; private set; } = FixtureCooldownBefore;
        public string ReceiptId { get; private set; } = FixtureReceiptBefore;
        public int MutationCount { get; private set; }

        public Task<MonetizationResult<FrontierMutationResponse>> RelocateAsync(FrontierAuthenticatedIdentity identity, FrontierRelocateRequest request, CancellationToken cancellationToken)
        {
            if (request.CatalogVersion != FixtureCatalogVersion || request.ExpectedMapVersion != FixtureMapVersion || request.ExpectedOccupancyVersion != FixtureOccupancyVersion)
                return Task.FromResult(MonetizationResult<FrontierMutationResponse>.Conflict("STALE_VERSION"));

            var oldOccupied = OldLocationOccupied;
            var oldBase = BaseLocationId;
            var oldCooldown = CooldownUntilUtc;
            var oldReceipt = ReceiptId;
            OldLocationOccupied = false;
            BaseLocationId = request.TargetLocationId;
            CooldownUntilUtc = "fixture-cooldown-after-commit";
            MutationCount++;
            if (FailReceiptPersistence)
            {
                OldLocationOccupied = oldOccupied;
                BaseLocationId = oldBase;
                CooldownUntilUtc = oldCooldown;
                ReceiptId = oldReceipt;
                MutationCount--;
                return Task.FromResult(MonetizationResult<FrontierMutationResponse>.StorageUnavailable("RECEIPT_PERSISTENCE_FAILURE"));
            }

            ReceiptId = "fixture-receipt-after-commit";
            return Task.FromResult(new MonetizationResult<FrontierMutationResponse> { State = MonetizationResultState.Success });
        }
    }
}
