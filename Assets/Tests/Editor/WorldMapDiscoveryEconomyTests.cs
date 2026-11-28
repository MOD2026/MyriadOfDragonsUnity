using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-MS-BETA-ECONOMY-CLOSE-030: World Map Discover is zero-cost and zero-reward on the client. The command carries only the
    /// node id, a zero-currency receipt settles nothing, and the client never mutates the local wallet (the server stays the authority).</summary>
    public class WorldMapDiscoveryEconomyTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDDiscEcon_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private sealed class Gateway : ICc10FrontierGateway
        {
            public readonly List<KeyValuePair<string, Dictionary<string, object>>> Calls = new List<KeyValuePair<string, Dictionary<string, object>>>();
            public Func<string, object> Handler;
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                Calls.Add(new KeyValuePair<string, Dictionary<string, object>>(endpoint, request));
                return Task.FromResult((T)Handler(endpoint));
            }
        }

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot
        {
            success = true, serverUtcMs = 1_000_000, stateVersion = 1, authorityGeneration = 1,
            gold = new Cc10GoldLedgerDto { cap = 900 },
            missions = Array.Empty<Cc10MissionDto>(), spots = Array.Empty<Cc10NpcSpotDto>(),
            nodes = new[]
            {
                new Cc10MapNodeDto { nodeId = "hub", discovered = true, owned = true, neighbors = new[] { "patrol_road" } },
                new Cc10MapNodeDto { nodeId = "patrol_road", discovered = false, neighbors = new[] { "hub" } },
            },
        };

        [Test]
        public async Task Discover_SendsOnlyTheNodeId_AndSettlesNothing_AndNeverTouchesTheLocalWallet()
        {
            var gw = new Gateway();
            gw.Handler = e => e == Cc10Endpoints.GetFrontierState
                ? (object)Snap()
                : new Cc10CommandResult
                {
                    success = true, serverUtcMs = 1_000_500, stateVersion = 2,
                    receipt = new Cc10Receipt { receiptId = "d1", action = Cc10Endpoints.DiscoverNode, entityId = "patrol_road" },
                };
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0), () => "req-1");
            Assert.IsTrue(await client.RefreshAsync());

            PlayerProfile p = SaveSystem.CurrentProfile;
            int gold = p.gold, gems = p.gems, stamina = p.stamina, materials = p.constructionMaterials;

            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.DiscoverNode,
                new Dictionary<string, object> { { "nodeId", "patrol_road" } }, "patrol_road");

            Assert.AreEqual(Cc10Outcome.Applied, outcome.Outcome);
            var sent = gw.Calls.Single(c => c.Key == Cc10Endpoints.DiscoverNode).Value;
            CollectionAssert.AreEquivalent(new[] { "nodeId" }, sent.Keys.Where(k => k != "requestId" && k != "expectedStateVersion" && k != "expectedAuthorityGeneration").ToArray(),
                "Discover carries the node id only (plus request/version envelope): no cost, price or currency field.");
            Assert.AreEqual("patrol_road", sent["nodeId"]);

            Cc10Receipt r = outcome.Response.receipt;
            Assert.AreEqual(0, r.goldCredit + r.materialsCredit + r.goldDebit + r.materialsDebit, "A discovery receipt settles zero currency.");
            Assert.AreEqual(gold, p.gold); Assert.AreEqual(gems, p.gems);
            Assert.AreEqual(stamina, p.stamina); Assert.AreEqual(materials, p.constructionMaterials);
        }

        [Test]
        public async Task Discover_Offline_IsRejectedLocally_AndSendsNoCommand()
        {
            var gw = new Gateway();
            gw.Handler = e => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : throw new InvalidOperationException("network");
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0), () => "req-2");
            Assert.IsTrue(await client.RefreshAsync());
            gw.Handler = e => throw new InvalidOperationException("network");
            await client.RefreshAsync();
            gw.Calls.Clear();

            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.DiscoverNode,
                new Dictionary<string, object> { { "nodeId", "patrol_road" } }, "patrol_road");

            Assert.AreEqual(Cc10Outcome.Offline, outcome.Outcome);
            Assert.AreEqual(0, gw.Calls.Count(c => c.Key == Cc10Endpoints.DiscoverNode), "No optimistic command is sent while offline.");
        }
    }
}
