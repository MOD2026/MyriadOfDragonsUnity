using NUnit.Framework;
using MyriadOfDragons.UI;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.Tests
{
    public sealed class ResearchNodePresentationTests
    {
        [Test]
        public void Keys_NormalizeNodeIdsAndPreserveResearchPrefix()
        {
            Assert.AreEqual("research.cs_01.name", ResearchNodePresentation.NameKey("CS-01"));
            Assert.AreEqual("research.community_guild_banner.effect", ResearchNodePresentation.EffectKey("Community|guild_banner"));
        }

        [Test]
        public void PersonalView_PreservesDisplayDataAndState()
        {
            ResearchSandboxNode node = new ResearchSandboxNode { id = "CS-01", branch = "CapacitySupport", prerequisite = "", goldCost = 250, durationSeconds = 1800 };
            ResearchNodePresentation.View view = ResearchNodePresentation.Personal(node, EmpireResearchPresenter.NodeState.Available);
            Assert.AreEqual("CS-01", view.Id);
            Assert.AreEqual(250, view.GoldCost);
            Assert.AreEqual(EmpireResearchPresenter.NodeState.Available, view.State);
            Assert.AreEqual("Capacity_Support", view.IconName);
        }
    }
}
