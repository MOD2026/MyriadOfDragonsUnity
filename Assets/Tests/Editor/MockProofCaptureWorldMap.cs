using MyriadOfDragons.Frontier;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>WORLDMAP: Owner_WorldMap at 1257 and 1920 on the shipped flags (closed-test sandbox, the local demo gateway): the rich review profile and a fresh one.</summary>
    public partial class MockProofCapture
    {
        private GameObject BuildOwnerWorldMap()
        {
            var p = Host("OwnerWorldMap").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, new Cc10FrontierClient(new DemoCc10FrontierGateway()));
            p.SelectSection(Cc10SystemId.WorldMap);
            return OwnerCanvasOf(p.Root);
        }

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WorldMap(int w, int h) => OwnerRun("worldmap", w, h, true, BuildOwnerWorldMap);

        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WorldMapFresh(int w, int h) => OwnerRun("worldmap_fresh", w, h, false, BuildOwnerWorldMap);

        // the same map with the gates as they are for a real player (unlock-all off): locked nodes and their checklists
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WorldMapGated(int w, int h) => OwnerRun("worldmap_gated", w, h, false, () =>
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetBetaUnlockAllForTests(false);
            GameObject c = BuildOwnerWorldMap();
            return c;
        });

        // a locked chapter selected under the real gates: its requirement checklist and the disabled EXPAND
        [TestCase(W1, H1)] [TestCase(W2, H2)]
        public void Owner_WorldMapLockedNode(int w, int h) => OwnerRun("worldmap_locked", w, h, false, () =>
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetBetaUnlockAllForTests(false);
            GameObject c = BuildOwnerWorldMap();
            c.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Node_chapter2").onClick.Invoke();
            return c;
        });
    }
}
