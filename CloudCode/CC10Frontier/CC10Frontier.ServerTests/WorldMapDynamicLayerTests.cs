using System.Linq;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public sealed class WorldMapDynamicLayerTests
{
    [Test]
    public async System.Threading.Tasks.Task Scout_UsesFrontierActionAndReturnsReceipt()
    {
        var h = TestHarness.Build(); var ctx = TestHarness.Ctx();
        await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" });
        var result = await h.service.ScoutWorldMapNodeAsync(ctx, null!, new ScoutWorldMapNodeRequest { RequestId = TestHarness.Req("scout"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "glenhollow" });
        Assert.That(result.Success, Is.True, result.ErrorCode);
        Assert.That(result.Receipt, Is.Not.Null);
    }

    [Test]
    public async System.Threading.Tasks.Task Scout_DuplicateRequest_ReplaysAndDoesNotSpendTwice()
    {
        var h = TestHarness.Build(); var ctx = TestHarness.Ctx();
        await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" });
        string id = TestHarness.Req("scout");
        var request = new ScoutWorldMapNodeRequest { RequestId = id, ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "glenhollow" };
        var first = await h.service.ScoutWorldMapNodeAsync(ctx, null!, request);
        var replay = await h.service.ScoutWorldMapNodeAsync(ctx, null!, request);
        Assert.That(first.Success, Is.True);
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    [Test]
    public async System.Threading.Tasks.Task Scout_SecondDailyScoutIsAllowed_ThirdIsRejected()
    {
        var h = TestHarness.Build(); var ctx = TestHarness.Ctx();
        await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" });
        var first = await h.service.ScoutWorldMapNodeAsync(ctx, null!, new ScoutWorldMapNodeRequest { RequestId = TestHarness.Req("scout"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "glenhollow" });
        var second = await h.service.ScoutWorldMapNodeAsync(ctx, null!, new ScoutWorldMapNodeRequest { RequestId = TestHarness.Req("scout"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "blacktide_isle" });
        var third = await h.service.ScoutWorldMapNodeAsync(ctx, null!, new ScoutWorldMapNodeRequest { RequestId = TestHarness.Req("scout"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "ruined_shrine" });
        Assert.That(first.Success, Is.True); Assert.That(second.Success, Is.True); Assert.That(third.ErrorCode, Is.EqualTo(CC10Errors.DailyLimitReached));
    }

    [Test]
    public async System.Threading.Tasks.Task DailyMarkers_AreExactlyThreeAndDeterministicForUtcDay()
    {
        var h = TestHarness.Build(); var ctx = TestHarness.Ctx();
        await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" });
        var first = await h.service.GetWorldMapDailyMarkersAsync(ctx, null!);
        var second = await h.service.GetWorldMapDailyMarkersAsync(ctx, null!);
        Assert.That(first.Success, Is.True); Assert.That(first.Markers, Has.Count.EqualTo(3));
        Assert.That(first.Markers.Select(m => m.MarkerId), Is.EqualTo(second.Markers.Select(m => m.MarkerId)));
    }

    [Test]
    public async System.Threading.Tasks.Task MarchStartRemainsFailClosedWithoutProgressionAuthority()
    {
        var result = await TestHarness.Build().service.StartWorldMapMarchAsync(TestHarness.Ctx(), null!, new StartWorldMapMarchRequest { RequestId = TestHarness.Req("march"), Slot = 1, CargoId = "cargo" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));
    }

    [Test]
    public async System.Threading.Tasks.Task MarkerAcceptanceRemainsFailClosedWithoutAtomicTavernSettlementAuthority()
    {
        var result = await TestHarness.Build().service.AcceptWorldMapMarkerAsync(
            TestHarness.Ctx(), null!, new AcceptWorldMapMarkerRequest { RequestId = TestHarness.Req("marker"), MarkerId = "opaque-marker" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityUnavailable));
        Assert.That(result.Receipt, Is.Null);
    }

    [Test]
    public void ProgressionAuthorityDefaultIsUnavailable()
    {
        var authority = new UnavailableWorldMapProgressionAuthority();
        Assert.That(authority.ReadAsync("player-1").GetAwaiter().GetResult(), Is.Null);
    }

    [Test]
    public async System.Threading.Tasks.Task RaidStateNeverExceedsTwoPerUtcDay()
    {
        var result = await TestHarness.Build().service.GetWorldMapRaidStateAsync(TestHarness.Ctx(), null!);
        Assert.That(result.Success, Is.True);
        Assert.That(result.MaximumRaidsPerUtcDay, Is.EqualTo(2));
        Assert.That(result.SeededRaidsToday, Is.LessThanOrEqualTo(2));
    }
}
