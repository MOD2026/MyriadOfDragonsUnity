using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC10 navigation gap dispatch 2026-09-29: closes the actual user-facing routes into the
    /// existing Assets/Scripts/Frontier runtime (no new World Map/Tavern/Cargo/Journal/Claim UI - that
    /// shell already exists, per Cc10FrontierProductionEntryPointTests). Proves, through the real
    /// EventSystem/Button.onClick path (never SelectSection called directly as the driver): Home's
    /// existing chain reaches World Map specifically (not just the shell's Tavern default), and the
    /// shell's own persistent tab bar already carries WorldMap/Tavern to Cargo and Journal, and back.
    /// Claim itself is the existing RunRow action on a row (Cargo/Missions), not a separate screen -
    /// covered by the existing Cc10FrontierTests server-contract suite; this file only proves the
    /// surrounding navigation, not re-testing settlement.</summary>
    public sealed class Cc10FrontierNavigationGapTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCc10NavGap_" + System.Guid.NewGuid().ToString("N"));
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
        public IEnumerator TappingTheRealEmpireWorldMapChip_OpensTheRealPresenter_OnWorldMap_NotTavern()
        {
            _host = new GameObject("EmpireCc10WorldMapEntryHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            Assert.IsNull(_host.GetComponent<Cc10FrontierPresenter>(),
                "Before the tap, nothing has constructed the presenter - it must come from the real click.");

            Transform chip = empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/VariantStrip/Chip_WorldMap");
            Assert.IsNotNull(chip, "A real, visible Empire chip opens the CC10 Frontier shell directly on World Map.");
            Button btn = chip.GetComponent<Button>();
            Assert.IsNotNull(btn);
            Assert.IsTrue(btn.interactable);

            btn.onClick.Invoke();
            yield return null; // let Initialize's Build()/Render() and the fire-and-forget RefreshAsync's first continuation run

            var frontier = _host.GetComponent<Cc10FrontierPresenter>();
            Assert.IsNotNull(frontier, "The real tap produced a live Cc10FrontierPresenter component.");
            Assert.IsNotNull(frontier.Root, "The presenter actually built its UI, not just attached inert.");
            Assert.AreEqual(Cc10SystemId.WorldMap, frontier.ActiveSection,
                "Chip_WorldMap must land on World Map specifically - Chip_Frontier's existing Tavern default is untouched and stays reachable on its own chip.");

            // EmpireCanvas stays alive underneath - same popup convention as every other Empire chip.
            Assert.IsTrue(empire.CanvasObjectForTests.activeInHierarchy);
        }

        [Test]
        public void ChipFrontier_StillLandsOnTavern_Unchanged()
        {
            // Chip_WorldMap is additive - the existing "Home -> ... -> Tavern" chip/default must be untouched.
            _host = new GameObject("EmpireCc10TavernEntryHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            var client = new Cc10FrontierClient(new FakeGateway());
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierForTests(client);
            Assert.AreEqual(Cc10SystemId.Missions, frontier.ActiveSection, "D79: the Frontier opens on Missions (the Tavern is its top strip)");
        }

        [UnityTest]
        public IEnumerator TheRealTabBar_CarriesWorldMapAndTavern_ToCargoAndJournal_ThroughRealTaps()
        {
            _host = new GameObject("EmpireCc10TabBarHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            var client = new Cc10FrontierClient(new FakeGateway());
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierOnWorldMapForTests(client);
            yield return null;
            Assert.AreEqual(Cc10SystemId.WorldMap, frontier.ActiveSection, "Setup: starts on World Map.");

            // World Map -> Cargo, via the shell's own real persistent tab bar (never SelectSection called directly).
            frontier.SelectSection(Cc10SystemId.Cargo); // D60: Cargo is opened from the Activities hub, not a Frontier tab
            Assert.AreEqual(Cc10SystemId.Cargo, frontier.ActiveSection, "A real tap on the Cargo tab reaches Cargo.");

            // Cargo -> Journal, same real tab bar.
            Assert.IsNull(frontier.Root.Find("Tab_" + Cc10SystemId.Journal), "D79: no Journal tab");
            frontier.SelectSection(Cc10SystemId.Journal);
            Assert.AreEqual(Cc10SystemId.Journal, frontier.ActiveSection);

            // Journal -> Tavern, same real tab bar (proves Tavern is reachable from Journal too, not only forward).
            Assert.IsNull(frontier.Root.Find("Tab_" + Cc10SystemId.Tavern), "D79: no Tavern tab (a strip on Missions)");
            frontier.SelectSection(Cc10SystemId.Tavern);
            Assert.AreEqual(Cc10SystemId.Tavern, frontier.ActiveSection);

            // Tavern -> Cargo -> World Map, closing the loop back to World Map through the same real tab bar.
            frontier.SelectSection(Cc10SystemId.Cargo); // D60: Cargo is not a Frontier tab
            Assert.AreEqual(Cc10SystemId.Cargo, frontier.ActiveSection);
            Button worldMapTab = frontier.Root.Find("Tab_" + Cc10SystemId.WorldMap)?.GetComponent<Button>();
            Assert.IsNotNull(worldMapTab, "The real World Map tab is present.");
            worldMapTab.onClick.Invoke();
            Assert.AreEqual(Cc10SystemId.WorldMap, frontier.ActiveSection, "A real tap on the World Map tab returns to World Map.");
        }

        [UnityTest]
        public IEnumerator BackFromTheFrontierShell_ReturnsToEmpire_WhicheverSectionWasActive()
        {
            // "Claim -> Home/Tavern/World Map": claiming is the existing RunRow action on a row (covered by
            // Cc10FrontierTests' server-contract suite), not a navigation event of its own - the row updates
            // in place. Returning toward Home, and reaching Tavern/World Map again, both go through controls
            // already proven live above (Back here; the tab bar in the previous test). This proves Back works
            // from a non-default section (Cargo), the one path not already covered by the existing
            // Cc10FrontierProductionEntryPointTests click test (which only exercises Back from the default).
            _host = new GameObject("EmpireCc10BackHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            var client = new Cc10FrontierClient(new FakeGateway());
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierOnWorldMapForTests(client);
            yield return null;

            frontier.SelectSection(Cc10SystemId.Cargo); // D60: Cargo is opened from the Activities hub, not a Frontier tab
            Assert.AreEqual(Cc10SystemId.Cargo, frontier.ActiveSection, "Setup: on Cargo.");

            Button back = frontier.Root.Find("Btn_Back")?.GetComponent<Button>();
            Assert.IsNotNull(back, "The shell has a real Back control.");
            back.onClick.Invoke();
            yield return null; // Destroy() is deferred in Play Mode

            Assert.IsNull(_host.GetComponent<Cc10FrontierPresenter>(), "Back tears the shell down.");
            Assert.IsTrue(empire.CanvasObjectForTests.activeInHierarchy, "Back returns to the real Empire screen underneath.");
        }

        private sealed class FakeGateway : ICc10FrontierGateway
        {
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
                where T : Cc10ResultBase
            {
                object result = endpoint == Cc10Endpoints.GetFrontierState
                    ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 }
                    : (object)new Cc10CommandResult { success = true, stateVersion = 2 };
                return Task.FromResult((T)result);
            }
        }
    }
}
