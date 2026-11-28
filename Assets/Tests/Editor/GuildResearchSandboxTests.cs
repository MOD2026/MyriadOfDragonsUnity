using NUnit.Framework;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;

public sealed class GuildResearchSandboxTests
{
    [SetUp]
    public void SetUp() { ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { guild_research_sandbox = true }); }

    [TearDown]
    public void TearDown() { ReleaseFlags.SetSnapshotForTests(null); }

    [Test]
    public void NodesHaveExpectedBranchGatesAndRankCosts()
    {
        var nodes = GuildResearchSandbox.DefaultNodes;
        Assert.That(nodes.Count, Is.EqualTo(3));
        Assert.That(nodes.Where(x => x.id == "COOP-01").First().citadelLevelGate, Is.EqualTo(1));
        Assert.That(nodes.Where(x => x.id == "COOP-02").First().citadelLevelGate, Is.EqualTo(1));
        Assert.That(nodes.Where(x => x.id == "DEV-01").First().citadelLevelGate, Is.EqualTo(5));
        Assert.That(GuildResearchSandbox.RankCost(nodes[0], 2), Is.EqualTo(50));
        Assert.That(GuildResearchSandbox.RankCost(nodes[0], 5), Is.GreaterThan(GuildResearchSandbox.RankCost(nodes[0], 4)));
    }

    [Test]
    public void RankCannotExceedNodeCap()
    {
        var node = GuildResearchSandbox.DefaultNodes.First(x => x.id == "COOP-01");
        var session = new GuildResearchSession { citadelLevel = 1, contribution = 20000 };
        for (int i = 0; i < node.rankCap; i++) Assert.That(GuildResearchSandbox.BuyRank(session, node, 5), Is.True);
        Assert.That(GuildResearchSandbox.BuyRank(session, node, 5), Is.False);
        Assert.That(GuildResearchSandbox.CurrentRank(session, node.id), Is.EqualTo(node.rankCap));
    }

    [Test]
    public void CitadelGateAndOfficerRankAreRequired()
    {
        var node = GuildResearchSandbox.DefaultNodes.First(x => x.id == "DEV-01");
        var session = new GuildResearchSession { citadelLevel = 4, contribution = 1000 };
        Assert.That(GuildResearchSandbox.CanBuyRank(session, node, 4), Is.False);
        session.citadelLevel = 5;
        Assert.That(GuildResearchSandbox.CanBuyRank(session, node, 3), Is.False);
        Assert.That(GuildResearchSandbox.CanBuyRank(session, node, 4), Is.True);
    }

    [Test]
    public void EffectsRespectGuildAndCombinedCaps()
    {
        var session = new GuildResearchSession();
        session.ranks.Add(new GuildResearchRank { nodeId = "COOP-02", rank = 5 });
        session.ranks.Add(new GuildResearchRank { nodeId = "DEV-01", rank = 5 });
        Assert.That(GuildResearchSandbox.HelpCapacityBonus(new GuildResearchSession { ranks = new System.Collections.Generic.List<GuildResearchRank> { new GuildResearchRank { nodeId = "COOP-01", rank = 1 } } }), Is.EqualTo(1));
        Assert.That(GuildResearchSandbox.ConstructionMultiplierPercent(session), Is.EqualTo(-5));
        Assert.That(GuildResearchSandbox.ResearchMultiplierPercent(session), Is.EqualTo(-5));
        Assert.That(GuildResearchSandbox.CombinedDurationReductionPercent(-3, -5), Is.EqualTo(-8));
        Assert.That(GuildResearchSandbox.CombinedDurationReductionPercent(-19, -5), Is.EqualTo(-20));
    }

    [Test]
    public void RetainedEffectsChangeTheirConsumers()
    {
        var session = new GuildResearchSession { ranks = new System.Collections.Generic.List<GuildResearchRank>
        {
            new GuildResearchRank { nodeId = "COOP-01", rank = 1 },
            new GuildResearchRank { nodeId = "COOP-02", rank = 1 },
            new GuildResearchRank { nodeId = "DEV-01", rank = 1 }
        }};
        Assert.That(BuildingEffects.EmbassyHelpCharges(1, new GuildResearchSession { ranks = new System.Collections.Generic.List<GuildResearchRank> { new GuildResearchRank { nodeId = "COOP-01", rank = 1 } } }), Is.GreaterThan(EmpireEmbassyHelp.ChargesPerDayForBand(1)));
        Assert.That(GuildResearchSandbox.CombinedDurationReductionPercent(-3, GuildResearchSandbox.ConstructionMultiplierPercent(session)), Is.EqualTo(-4));
        Assert.That(GuildResearchSandbox.CombinedDurationReductionPercent(-3, GuildResearchSandbox.ResearchMultiplierPercent(session)), Is.EqualTo(-4));
    }

    [Test]
    public void FlagOffLeavesRulesInactive()
    {
        ReleaseFlags.SetSnapshotForTests(new ReleaseFlags.Snapshot { guild_research_sandbox = false });
        var node = GuildResearchSandbox.DefaultNodes[0];
        var session = new GuildResearchSession { citadelLevel = 20, contribution = 10000 };
        Assert.That(GuildResearchSandbox.CanBuyRank(session, node, 5), Is.False);
        Assert.That(GuildResearchSandbox.HelpCapacityBonus(session), Is.EqualTo(0));
        Assert.That(GuildResearchSandbox.ConstructionMultiplierPercent(session), Is.EqualTo(0));
    }
}
