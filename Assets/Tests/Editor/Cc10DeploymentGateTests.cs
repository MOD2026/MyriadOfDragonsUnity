using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>Client deployment gate for module "CC10Frontier": while UnityCloudCodeCc10FrontierGateway.ModuleDeployed is
    /// false nothing reaches Cloud Code and every surface keeps its existing unavailable/offline state; flipping it to true
    /// takes the normal call path.</summary>
    public class Cc10DeploymentGateTests
    {
        private sealed class Probe : UnityCloudCodeCc10FrontierGateway
        {
            public int CloudCodeCalls;
            public readonly List<string> Endpoints = new List<string>();
            protected override Task<T> InvokeCloudCodeAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            {
                CloudCodeCalls++;
                Endpoints.Add(endpoint);
                object r = endpoint == Cc10Endpoints.GetFrontierState
                    ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 }
                    : (object)System.Activator.CreateInstance<T>();
                return Task.FromResult((T)r);
            }
        }

        private bool _saved;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _saved = UnityCloudCodeCc10FrontierGateway.ModuleDeployed;
            MyriadOfDragons.Metagame.ReleaseFlags.Snapshot gated = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true);      // a review build so the social screens exist; Mail stays gated off so its gate is the one under test
            gated.mail = false;
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(gated);
            _dir = Path.Combine(Path.GetTempPath(), "MoDCc10Gate_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = _saved;
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static bool Unavailable(string text)
        {
            string t = (text ?? string.Empty).ToLowerInvariant();
            // D441: the player lines no longer say "unavailable"; the gated state is any neutral offline / loading / opens-later / refresh line, and never a finished-looking result.
            return t.Contains("offline") || t.Contains("loading") || t.Contains("opens later") || t.Contains("refresh") || t.Contains("will appear") || t.Contains("reconnect");
        }

        [Test]
        public void TheFlag_DefaultsToFalse() => Assert.IsFalse(_saved, "No dated deployment evidence for CC10Frontier: gated by default.");

        [Test]
        public async Task Gated_EveryClientRead_ReturnsUnavailable_WithZeroCloudCodeInvocations()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = false;
            var g = new Probe();
            var c = new Cc10FrontierClient(g);

            Assert.IsFalse(await c.RefreshAsync());                                         // GetFrontierState
            Assert.IsFalse(await c.RefreshGuildIdentityAsync());                            // GetCallerGuildIdentity
            Assert.IsFalse(await c.RefreshWorldMapAsync());                                 // GetWorldMapSnapshot
            Assert.IsFalse(await c.RefreshWorldMapBaseSnapshotAsync());                     // GetWorldMapBaseSnapshot
            Assert.IsFalse(await c.RefreshWorldMapRegionAsync(0, 0, 9, 9));                 // GetWorldMapRegion
            Assert.IsFalse(await c.RefreshResearchCatalogAsync());                          // GetResearchCatalog
            Assert.IsFalse(await c.RefreshAcademyResearchAsync());                          // GetAcademyResearch
            Assert.IsFalse(await c.RefreshCargoSelectionCatalogAsync());                    // GetCargoSelectionCatalog
            Assert.IsFalse(await c.RefreshRankingSeasonSourceAsync());                      // GetRankingSeasonSource
            Assert.IsFalse(await c.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1")); // GetRankingView
            Assert.IsFalse(await c.RefreshGuildStateAsync("g1"));                           // GetGuildState
            Assert.IsFalse(await c.RefreshGuildHallManagementAsync());                      // GetGuildHallManagement (no guild id)

            Assert.AreEqual(0, g.CloudCodeCalls, "No initialize, sign-in or Cloud Code call is made.");
            Assert.IsNull(c.Snapshot, "Nothing is invented.");
            Assert.IsNull(c.CargoCatalog);
            Assert.IsNull(c.GuildSnapshot);
            Assert.IsNull(c.WorldMap);
            Assert.IsNull(c.RankingView);
        }

        [Test]
        public async Task Gated_Commands_FailClosed_AndSendNothing()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = false;
            var g = new Probe();
            var c = new Cc10FrontierClient(g);
            await c.RefreshAsync();

            Cc10CommandOutcome o = await c.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode, new Dictionary<string, object> { ["nodeId"] = "n" }, "n");
            Cc10BaseCommandOutcome place = await c.PlaceWorldMapBaseAsync("n");

            Assert.AreEqual(Cc10Outcome.Offline, o.Outcome);
            Assert.AreEqual(Cc10Outcome.Offline, place.Outcome);
            Assert.AreEqual(0, g.CloudCodeCalls);
        }

        [Test]
        public async Task Gated_ClientIsOffline_AndEverySurfaceShowsItsExistingUnavailableState()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = false;
            var g = new Probe();
            var c = new Cc10FrontierClient(g);
            await c.RefreshAsync();
            await c.RefreshGuildIdentityAsync();
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);

            // Frontier hub, World Map, Cargo, Research, Territory: the section view-model banners.
            foreach (string section in new[]
            {
                Cc10SystemId.Tavern, Cc10SystemId.Missions, Cc10SystemId.WorldMap, Cc10SystemId.Cargo,
                Cc10SystemId.IndividualResearch, Cc10SystemId.GuildResearch, Cc10SystemId.GuildTerritory,
            })
            {
                Cc10SectionVm vm = section == Cc10SystemId.GuildTerritory
                    ? Cc10ViewModels.BuildGuildTerritory(c, "me")
                    : Cc10ViewModels.Build(c, section, null);
                Assert.IsTrue(Unavailable(vm.Banner), section + " shows an unavailable/offline banner, got '" + vm.Banner + "'.");
                Assert.IsTrue(vm.Rows.All(r => !r.HasAction || !r.ActionEnabled), section + " offers no enabled action.");
            }

            // Rankings: no board is ever shown.
            foreach (string ranking in new[] { Cc10SystemId.IndividualRankings, Cc10SystemId.GuildRankings })
            {
                Cc10SectionVm vm = Cc10ViewModels.BuildRanking(c, ranking, null);
                Assert.IsTrue(Unavailable(vm.Banner), ranking + " shows an unavailable/offline banner, got '" + vm.Banner + "'.");
                Assert.AreEqual(0, vm.Rows.Count);
            }

            // Cargo: Confirm gate stays closed.
            Assert.AreEqual(Cc10CargoGate.Missing, c.EvaluateCargoSelection("c1", "a1", "f1").Gate);
            Assert.AreEqual(0, g.CloudCodeCalls);
        }

        [Test]
        public async Task Gated_GuildHallManagement_ShowsItsExistingUnavailableState()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = false;
            var g = new Probe();
            var c = new Cc10FrontierClient(g);
            var go = new GameObject("GuildHallGateHost"); _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            p.Initialize(null, c);
            await Task.Yield();

            Assert.IsTrue(Unavailable(p.StatusTextForTests), "Guild Hall shows its unavailable/loading state, got '" + p.StatusTextForTests + "'.");
            Assert.AreNotEqual("No guild yet.", p.StatusTextForTests, "A gated module is never reported as 'no guild'.");
            Assert.AreEqual(0, g.CloudCodeCalls);
        }

        [Test]
        public async Task FlippingTheFlagToTrue_TakesTheNormalCallPath()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = true;
            var g = new Probe();
            var c = new Cc10FrontierClient(g);

            Assert.IsTrue(await c.RefreshAsync());
            Assert.AreEqual(1, g.CloudCodeCalls);
            Assert.AreEqual(Cc10Endpoints.GetFrontierState, g.Endpoints[0]);
            Assert.AreEqual(Cc10Connection.Online, c.Connection);
            Assert.IsNotNull(c.Snapshot);
        }

        [Test]
        public async Task FlagIsPerModule_TheMailGateStaysIndependent()
        {
            UnityCloudCodeCc10FrontierGateway.ModuleDeployed = true;
            Assert.IsFalse(UnityCloudCodeMailGateway.ModuleDeployed, "Flipping CC10Frontier does not ungate Mail.");
            var mail = await new UnityCloudCodeMailGateway().CallAsync<FetchMailInboxResult>(MailEndpoints.FetchMailInbox, null, CancellationToken.None);
            Assert.IsFalse(mail.success);
        }
    }
}
