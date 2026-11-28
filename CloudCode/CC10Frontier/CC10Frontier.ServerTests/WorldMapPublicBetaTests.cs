using System.Linq;
using NUnit.Framework;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

public sealed class WorldMapPublicBetaTests
{
    [Test]
    public void Catalog_IsTwentyNodes_Connected_Symmetric_AndHasEightStarts()
    {
        Assert.That(WorldMapPublicBetaCatalog.Validate(), Is.Null);
        Assert.That(WorldMapPublicBetaCatalog.Nodes.Count, Is.EqualTo(20));
        Assert.That(WorldMapPublicBetaCatalog.Nodes.Count(n => n.StartEligible), Is.EqualTo(8));
        Assert.That(WorldMapPublicBetaCatalog.Nodes.Where(n => n.StartEligible).Select(n => n.RegionId).Distinct().Count(), Is.EqualTo(8));
        Assert.That(WorldMapPublicBetaCatalog.Nodes.SelectMany(n => n.AdjacentNodeIds).Distinct().Count(), Is.GreaterThan(0));
    }

    [Test]
    public async System.Threading.Tasks.Task CatalogRead_IsServerOwned_AndDoesNotMutatePlayerState()
    {
        var h = TestHarness.Build();
        var before = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        var catalog = await h.service.GetWorldMapCatalogAsync(TestHarness.Ctx(), null!);
        var after = await h.service.GetFrontierStateAsync(TestHarness.Ctx(), null!);
        Assert.That(catalog.Success, Is.True);
        Assert.That(catalog.CatalogVersion, Is.EqualTo(WorldMapPublicBetaCatalog.Version));
        Assert.That(after.StateVersion, Is.EqualTo(before.StateVersion));
    }

    [Test]
    public async System.Threading.Tasks.Task PlaceBase_FirstEntry_UsesStartEligibleNode_AndReceipt()
    {
        var h = TestHarness.Build();
        var request = new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "blacktide_isle" };
        var result = await h.service.PlaceWorldMapBaseAsync(TestHarness.Ctx(), null!, request);
        Assert.That(result.Success, Is.True, result.ErrorCode);
        Assert.That(result.BaseNodeId, Is.EqualTo("blacktide_isle"));
        Assert.That(result.Receipt, Is.Not.Null);
        Assert.That(result.Receipt!.GoldDebit, Is.Zero);
    }

    [Test]
    public async System.Threading.Tasks.Task PlaceBase_DuplicateRequest_ReplaysOriginalReceipt()
    {
        var h = TestHarness.Build();
        string requestId = TestHarness.Req("place");
        var request = new PlaceWorldMapBaseRequest { RequestId = requestId, ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" };
        var first = await h.service.PlaceWorldMapBaseAsync(TestHarness.Ctx(), null!, request);
        var replay = await h.service.PlaceWorldMapBaseAsync(TestHarness.Ctx(), null!, request);
        Assert.That(first.Success, Is.True);
        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));
    }

    [Test]
    public async System.Threading.Tasks.Task PlaceBase_StaleCatalog_IsRejectedWithoutMutation()
    {
        var h = TestHarness.Build();
        var result = await h.service.PlaceWorldMapBaseAsync(TestHarness.Ctx(), null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = "stale", NodeId = "stormwatch" });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AuthorityStale));
        var state = await h.service.GetWorldMapStateAsync(TestHarness.Ctx(), null!);
        Assert.That(state.BaseNodeId, Is.Null);
    }

    [Test]
    public async System.Threading.Tasks.Task RelocateBase_RequiresScoutedTarget_AndPersistsCooldown()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        Assert.That((await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" })).Success, Is.True);
        var denied = await h.service.RelocateWorldMapBaseAsync(ctx, null!, new RelocateWorldMapBaseRequest { RequestId = TestHarness.Req("move"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, TargetNodeId = "iceholm_pass" });
        Assert.That(denied.ErrorCode, Is.EqualTo(CC10Errors.NodeUndiscovered));

        var doc = await h.store.LoadAsync<PlayerFrontierState>(ctx, null!, new CC10DocId(CC10DocKind.Player, ctx.PlayerId));
        doc.WorldMapScoutedNodes.Add("iceholm_pass");
        await h.store.SaveAsync(ctx, null!, new CC10DocId(CC10DocKind.Player, ctx.PlayerId), doc);
        var moved = await h.service.RelocateWorldMapBaseAsync(ctx, null!, new RelocateWorldMapBaseRequest { RequestId = TestHarness.Req("move"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, TargetNodeId = "iceholm_pass" });
        Assert.That(moved.Success, Is.True, moved.ErrorCode);
        Assert.That(moved.Receipt!.GoldDebit, Is.EqualTo(100000));
        Assert.That(moved.RelocationCooldownUntilUtcMs, Is.GreaterThan(h.clock.UtcNowMs));
    }

    [Test]
    public async System.Threading.Tasks.Task RelocateBase_CooldownRejectsSecondMutation()
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        await h.service.PlaceWorldMapBaseAsync(ctx, null!, new PlaceWorldMapBaseRequest { RequestId = TestHarness.Req("place"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, NodeId = "stormwatch" });
        var doc = await h.store.LoadAsync<PlayerFrontierState>(ctx, null!, new CC10DocId(CC10DocKind.Player, ctx.PlayerId));
        doc.WorldMapScoutedNodes.Add("iceholm_pass");
        await h.store.SaveAsync(ctx, null!, new CC10DocId(CC10DocKind.Player, ctx.PlayerId), doc);
        var first = await h.service.RelocateWorldMapBaseAsync(ctx, null!, new RelocateWorldMapBaseRequest { RequestId = TestHarness.Req("move"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, TargetNodeId = "iceholm_pass" });
        var second = await h.service.RelocateWorldMapBaseAsync(ctx, null!, new RelocateWorldMapBaseRequest { RequestId = TestHarness.Req("move"), ExpectedCatalogVersion = WorldMapPublicBetaCatalog.Version, TargetNodeId = "stormwatch" });
        Assert.That(first.Success, Is.True);
        Assert.That(second.ErrorCode, Is.EqualTo(CC10Errors.RelocationCooldownActive));
    }
}
