using NUnit.Framework;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class GuildResearchRoutingTests
    {
        [Test]
        public void SandboxOff_UsesExistingCc10Route()
        {
            Assert.AreEqual(GuildHallEntryPresenter.GuildResearchRoute.ExistingCc10, GuildHallEntryPresenter.ResearchRouteFor(false));
        }

        [Test]
        public void SandboxOn_UsesWhRoute()
        {
            Assert.AreEqual(GuildHallEntryPresenter.GuildResearchRoute.WhSandbox, GuildHallEntryPresenter.ResearchRouteFor(true));
        }
    }
}
