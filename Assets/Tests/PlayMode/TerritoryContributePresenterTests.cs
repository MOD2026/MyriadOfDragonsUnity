using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-TERRITORY-CONTRIBUTE-CLOSE-054: tapping Contribute on the Territory screen shows only what the
    /// server answered, never a locally applied contribution.</summary>
    public sealed class TerritoryContributePresenterTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<string> Calls = new List<string>();
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                Calls.Add(endpoint);
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                return Task.FromResult((T)r);
            }
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private static Cc10GuildSnapshot Ledger(bool contributed) => new Cc10GuildSnapshot
        {
            success = true,
            territories = new[] { new Cc10TerritoryDto { territoryId = "t1", ownerGuildPseudonym = "Guild-A", contributedMembers = contributed ? new[] { "me" } : Array.Empty<string>() } },
        };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> Open(Func<string, Dictionary<string, object>, object> contribute, Func<bool> contributed = null)
        {
            var gw = new Gateway
            {
                Handler = (e, r) =>
                    e == Cc10Endpoints.GetFrontierState ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 }
                    : e == Cc10Endpoints.GetGuildState ? Ledger(contributed != null && contributed())
                    : e == Cc10Endpoints.ContributeTerritory ? contribute(e, r)
                    : new Cc10CommandResult { success = true },
            };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("TerrHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client, guildId: () => "g1", callerPseudonym: () => "me");
            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(100);
            return (p, client, gw);
        }

        private static Button Action(Cc10FrontierPresenter p) => p.Root.Find("Scroll/Content/Row_t1/Action").GetComponent<Button>();
        private static string Status(Cc10FrontierPresenter p) => p.Root.Find("Status").GetComponent<Text>().text;

        [Test]
        public async Task Rejected_ShowsTheServerCopy_AndTheRowStaysContributable()
        {
            var (p, c, _) = await Open((e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.NotEligible });
            Assert.IsTrue(Action(p).interactable);

            Action(p).onClick.Invoke();
            await Task.Delay(100);

            Assert.AreEqual(Cc10Copy.NotEligible, Status(p));
            Assert.IsTrue(Action(p).interactable, "A rejected contribution does not disable the row.");
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length);
        }

        [Test]
        public async Task Unavailable_ShowsTheServiceCopy()
        {
            var (p, _, _) = await Open((e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.AuthorityUnavailable });
            Action(p).onClick.Invoke();
            await Task.Delay(100);
            Assert.AreEqual(Cc10Copy.ServiceUnavailable, Status(p));
        }

        [Test]
        public async Task Conflict_ReReadsTheLedger_ShowsConflictCopy_AndTheRowFollowsTheServer()
        {
            bool serverHasIt = false;
            var (p, _, gw) = await Open((e, r) => { serverHasIt = true; return new Cc10CommandResult { success = false, errorCode = Cc10Errors.Conflict }; }, () => serverHasIt);
            int before = gw.Calls.Count(x => x == Cc10Endpoints.GetGuildState);

            Action(p).onClick.Invoke();
            await Task.Delay(150);

            Assert.AreEqual(Cc10Copy.Conflict, Status(p));
            Assert.Greater(gw.Calls.Count(x => x == Cc10Endpoints.GetGuildState), before);
            Assert.IsFalse(Action(p).interactable, "The server ledger now says already contributed.");
        }

        [Test]
        public async Task Accepted_RowFollowsTheServerLedger_NotALocalGuess()
        {
            bool serverHasIt = false;
            var (p, _, _) = await Open((e, r) => { serverHasIt = true; return new Cc10CommandResult { success = true, serverUtcMs = 1_000_001 }; }, () => serverHasIt);
            Action(p).onClick.Invoke();
            await Task.Delay(150);
            Assert.AreEqual(string.Empty, Status(p), "An applied command shows no error text.");
            Assert.IsFalse(Action(p).interactable);
        }

        [Test]
        public async Task LostResponse_ThenReconnect_ShowsTheServerTruth_NotAnAssumedSuccess()
        {
            bool down = false, serverCommitted = false;
            var (p, c, gw) = await Open((e, r) => { serverCommitted = true; return new InvalidOperationException("response lost"); }, () => serverCommitted);
            gw.Handler = (e, r) =>
            {
                if (e == Cc10Endpoints.ContributeTerritory) { serverCommitted = true; return new InvalidOperationException("response lost"); }
                if (down) return new InvalidOperationException("offline");
                return e == Cc10Endpoints.GetFrontierState ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 }
                    : (object)Ledger(serverCommitted);
            };

            Action(p).onClick.Invoke();
            await Task.Delay(100);
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length, "The lost response is not assumed to be a success.");

            await c.RefreshAsync(); // reconnect
            await Task.Delay(200);

            Assert.AreEqual(Cc10Connection.Online, c.Connection);
            Assert.AreEqual("me", c.GuildSnapshot.territories[0].contributedMembers.Single(), "The reconnect re-read shows what the server really holds.");
            Assert.IsFalse(Action(p).interactable);
        }
    }
}
