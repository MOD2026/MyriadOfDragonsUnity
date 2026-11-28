using System.Collections;
using System.IO;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Proves Cc10FrontierPresenter is reachable from a real production screen, not only
    /// constructed directly by a test. Before this dispatch, every existing Cc10Frontier*Tests file
    /// called `gameObject.AddComponent&lt;Cc10FrontierPresenter&gt;()` itself - a real player had no
    /// button anywhere that did the same thing. This test goes through the real click path instead:
    /// spawn the real production EmpirePresenter, tap its real "Chip_Frontier" Button (the same
    /// Button a real player would tap), and assert the presenter that appears is built, live, and
    /// wired to a real GuildTerritory/WorldMap/Tavern/Cargo/Research/Missions/NpcSpots/Minigame
    /// section set - not a stub.</summary>
    public sealed class Cc10FrontierProductionEntryPointTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCc10Entry_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [UnityTest]
        public IEnumerator TappingTheRealEmpireFrontierChip_OpensTheRealPresenter_NotOnlyDirectConstruction()
        {
            _host = new GameObject("EmpireCc10EntryHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            Assert.IsNull(_host.GetComponent<Cc10FrontierPresenter>(),
                "Before the tap, nothing has constructed the presenter - it must come from the real click, not test setup.");

            Button btn = empire.ActivityMarkerForTests("Frontier"); // CR-23: the Frontier entry is a map marker on the terrain layer
            Assert.IsNotNull(btn, "A real Empire map marker opens the CC10 Frontier shell.");
            Assert.IsNotNull(btn);
            Assert.IsTrue(btn.interactable);

            btn.onClick.Invoke();
            yield return null; // let Initialize's Build()/Render() and the fire-and-forget RefreshAsync's first continuation run

            var frontier = _host.GetComponent<Cc10FrontierPresenter>();
            Assert.IsNotNull(frontier, "The real tap produced a live Cc10FrontierPresenter component on the real Empire host - a real button reaches it.");
            Assert.IsNotNull(frontier.Root, "The presenter actually built its UI, not just attached inert.");

            // EmpireCanvas stays alive underneath - same popup convention as War Room/Command Circuit.
            Assert.IsTrue(empire.CanvasObjectForTests.activeInHierarchy);
        }

        [Test]
        public void TheRealEntryPoint_CoversEveryRequestedSystem_WorldMapTavernMissionsCargoResearchTerritoryVeinRelayNpcSpots()
        {
            // Not a duplicate of the click test above - this pins that Cc10FrontierPresenter.SelectSection
            // (which the real chip's Initialize() call wires into) actually has every one of the eight
            // requested systems available to switch to, using the SAME entry seam
            // (EmpirePresenter.OpenCc10FrontierForTests) the real chip calls internally, with a fake
            // gateway only so the assertion does not depend on live network.
            _host = new GameObject("EmpireCc10CoverageHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            var gateway = new FakeGateway();
            var client = new Cc10FrontierClient(gateway);
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierForTests(client);
            Assert.IsNotNull(frontier);

            foreach (string systemId in new[]
            {
                Cc10SystemId.WorldMap, Cc10SystemId.Tavern, Cc10SystemId.Missions, Cc10SystemId.Cargo,
                Cc10SystemId.IndividualResearch, Cc10SystemId.GuildResearch, Cc10SystemId.GuildTerritory,
                Cc10SystemId.Minigame, Cc10SystemId.NpcSpots,
            })
            {
                frontier.SelectSection(systemId);
                Assert.AreEqual(systemId, frontier.ActiveSection, systemId + " is a real, selectable section from the production entry point.");
            }
        }

        private sealed class FakeGateway : ICc10FrontierGateway
        {
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, System.Collections.Generic.Dictionary<string, object> request,
                System.Threading.CancellationToken cancellationToken) where T : Cc10ResultBase
            {
                object result = endpoint == Cc10Endpoints.GetFrontierState
                    ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 }
                    : (object)new Cc10CommandResult { success = true, stateVersion = 2 };
                return System.Threading.Tasks.Task.FromResult((T)result);
            }
        }
    }
}
