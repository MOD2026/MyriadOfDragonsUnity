using MyriadOfDragons.Metagame;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-56: the World Map is now the realm screen on the gateway state. The PlayMode tests in this assembly that drive the older Cc10 map panel (nodes, region snapshot, base placement through Cc10FrontierClient) keep testing that panel: it is switched on for them here. New World Map behaviour is tested in WorldMapGatewayTests and WorldMapScreenTests (EditMode).</summary>
    [SetUpFixture]
    public class LegacyWorldMapPanelSetUp
    {
        [OneTimeSetUp] public void On() { WorldMapServices.LegacyMapForTests = true; }
        [OneTimeTearDown] public void Off() { WorldMapServices.LegacyMapForTests = false; }
    }
}

namespace MyriadOfDragons.Tests.PlayMode
{
    [SetUpFixture]
    public class LegacyWorldMapPanelSetUpPlayModeNamespace
    {
        [OneTimeSetUp] public void On() { MyriadOfDragons.Metagame.WorldMapServices.LegacyMapForTests = true; }
        [OneTimeTearDown] public void Off() { MyriadOfDragons.Metagame.WorldMapServices.LegacyMapForTests = false; }
    }
}
