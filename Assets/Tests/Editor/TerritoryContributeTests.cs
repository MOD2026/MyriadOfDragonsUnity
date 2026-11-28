using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-TERRITORY-CONTRIBUTE-CLOSE-054: the ContributeTerritory command through the generic action path.
    /// Every outcome is the server's own answer; a failure never mutates the ledger locally.</summary>
    public sealed class TerritoryContributeTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<KeyValuePair<string, Dictionary<string, object>>> Calls = new List<KeyValuePair<string, Dictionary<string, object>>>();
            public int Count(string endpoint) => Calls.Count(c => c.Key == endpoint);
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                Calls.Add(new KeyValuePair<string, Dictionary<string, object>>(endpoint, request));
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                if (r is Task<T> pending) return pending;
                return Task.FromResult((T)r);
            }
        }

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot { success = true, stateVersion = 5, authorityGeneration = 2, serverUtcMs = 1_000_000 };

        private static Cc10GuildSnapshot Ledger(bool contributed) => new Cc10GuildSnapshot
        {
            success = true,
            territories = new[]
            {
                new Cc10TerritoryDto
                {
                    territoryId = "territory.ember", ownerGuildPseudonym = "Guild-A",
                    contributedMembers = contributed ? new[] { "me" } : Array.Empty<string>(),
                },
            },
        };

        private static async Task<(Cc10FrontierClient, Gateway)> Open(Func<string, Dictionary<string, object>, object> contribute, Func<bool> contributed = null)
        {
            var gw = new Gateway();
            gw.Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : e == Cc10Endpoints.GetGuildState ? Ledger(contributed != null && contributed())
                : e == Cc10Endpoints.ContributeTerritory ? contribute(e, r)
                : throw new InvalidOperationException(e);
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            await client.RefreshGuildStateAsync("g1");
            return (client, gw);
        }

        private static Task<Cc10CommandOutcome> Contribute(Cc10FrontierClient c) =>
            c.ExecuteAsync(Cc10SystemId.GuildTerritory, Cc10Endpoints.ContributeTerritory,
                new Dictionary<string, object> { ["territoryId"] = "territory.ember" }, "territory.ember");

        private static Cc10Row Row(Cc10FrontierClient c) =>
            Cc10ViewModels.BuildGuildTerritory(c, "me").Rows.Single(r => r.EntityKey == "territory.ember");

        [Test]
        public async Task Rejected_ShowsTheServersCopy_AndTheLedgerIsNotMutatedLocally()
        {
            var (c, _) = await Open((e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.NotEligible, serverUtcMs = 1_000_001 });
            Assert.IsTrue(Row(c).ActionEnabled);

            Cc10CommandOutcome o = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.Rejected, o.Outcome);
            Assert.AreEqual(Cc10Copy.NotEligible, o.Message);
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length, "No contribution is recorded locally.");
            Assert.IsTrue(Row(c).ActionEnabled, "The server did not accept it, so the row is unchanged.");
        }

        [Test]
        public async Task Rejected_ClearsTheRequestId_SoARetryIsANewRequest()
        {
            var (c, gw) = await Open((e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.NotEligible });
            await Contribute(c);
            await Contribute(c);
            var ids = gw.Calls.Where(x => x.Key == Cc10Endpoints.ContributeTerritory).Select(x => (string)x.Value["requestId"]).ToArray();
            Assert.AreEqual(2, ids.Length);
            Assert.AreNotEqual(ids[0], ids[1]);
        }

        [Test]
        public async Task Unavailable_ShowsTheServiceCopy_NoLocalChange_AndTheRetryReplaysTheSameRequestId()
        {
            var (c, gw) = await Open((e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.StorageUnavailable });

            Cc10CommandOutcome o = await Contribute(c);
            Assert.AreEqual(Cc10Outcome.Rejected, o.Outcome);
            Assert.AreEqual(Cc10Copy.ServiceUnavailable, o.Message);
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length);

            await Contribute(c);
            var ids = gw.Calls.Where(x => x.Key == Cc10Endpoints.ContributeTerritory).Select(x => (string)x.Value["requestId"]).ToArray();
            Assert.AreEqual(ids[0], ids[1], "The server could not say whether it committed: the retry replays the same id.");
        }

        [Test]
        public async Task Conflict_ReReadsTheServerLedger_AndShowsTheConflictCopy_NeverSuccess()
        {
            bool serverHasIt = false;
            var (c, gw) = await Open((e, r) => { serverHasIt = true; return new Cc10CommandResult { success = false, errorCode = Cc10Errors.Conflict }; }, () => serverHasIt);
            int before = gw.Count(Cc10Endpoints.GetGuildState);

            Cc10CommandOutcome o = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.Conflict, o.Outcome);
            Assert.AreEqual(Cc10Copy.Conflict, o.Message);
            Assert.Greater(gw.Count(Cc10Endpoints.GetGuildState), before, "The ledger is re-read from the server after a conflict.");
            Assert.IsFalse(Row(c).ActionEnabled, "The row now reflects what the server holds (already contributed), not a local guess.");
        }

        [Test]
        public async Task Accepted_ReReadsTheLedger_SoTheRowReflectsTheServer_AndAReplayIsRecognised()
        {
            bool serverHasIt = false;
            var (c, gw) = await Open((e, r) => { serverHasIt = true; return new Cc10CommandResult { success = true, serverUtcMs = 1_000_001 }; }, () => serverHasIt);
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length);

            Cc10CommandOutcome o = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.Applied, o.Outcome);
            Assert.AreEqual("me", c.GuildSnapshot.territories[0].contributedMembers.Single(), "Only the server's re-read ledger carries the contribution.");
            Assert.IsFalse(Row(c).ActionEnabled);
        }

        [Test]
        public async Task Offline_IsRejectedBeforeAnyRequest_AndChangesNothing()
        {
            var (c, gw) = await Open((e, r) => throw new InvalidOperationException("must not be called"));
            gw.Handler = (e, r) => new InvalidOperationException("down");
            await c.RefreshAsync(); // connection drops
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);

            Cc10CommandOutcome o = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.Offline, o.Outcome);
            Assert.AreEqual(Cc10Copy.Offline, o.Message);
            Assert.AreEqual(0, gw.Count(Cc10Endpoints.ContributeTerritory), "No request is sent while offline.");
            Assert.IsFalse(Row(c).ActionEnabled, "The row is read-only offline.");
        }

        [Test]
        public async Task LostResponse_GoesOffline_KeepsTheRequestId_AndChangesNothingLocally()
        {
            var (c, gw) = await Open((e, r) => new InvalidOperationException("response lost"));

            Cc10CommandOutcome o = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.Failed, o.Outcome);
            Assert.AreEqual(Cc10Copy.ConnectionLost, o.Message);
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);
            Assert.AreEqual(0, c.GuildSnapshot.territories[0].contributedMembers.Length, "A lost response is never assumed to be a success.");

            gw.Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : e == Cc10Endpoints.GetGuildState ? Ledger(false)
                : new Cc10CommandResult { success = true, replayed = true };
            await c.RefreshAsync();
            await Contribute(c);
            var ids = gw.Calls.Where(x => x.Key == Cc10Endpoints.ContributeTerritory).Select(x => (string)x.Value["requestId"]).ToArray();
            Assert.AreEqual(ids[0], ids[1], "After reconnecting, the retry replays the original request id.");
        }

        [Test]
        public async Task Duplicate_WhileInFlight_IsBlocked_AndOnlyOneRequestIsSent()
        {
            var gate = new TaskCompletionSource<Cc10CommandResult>();
            var (c, gw) = await Open((e, r) => gate.Task);

            Task<Cc10CommandOutcome> first = Contribute(c);
            Cc10CommandOutcome second = await Contribute(c);

            Assert.AreEqual(Cc10Outcome.InFlight, second.Outcome);
            Assert.AreEqual(Cc10Copy.InFlight, second.Message);
            Assert.AreEqual(1, gw.Count(Cc10Endpoints.ContributeTerritory));

            gate.SetResult(new Cc10CommandResult { success = false, errorCode = Cc10Errors.NotEligible });
            await first;
        }

        [Test]
        public async Task DuplicateAfterAccept_ServerReplay_IsReportedAsAlreadyRecorded_NotAsANewContribution()
        {
            var (c, _) = await Open((e, r) => new Cc10CommandResult { success = true, replayed = true, serverUtcMs = 1_000_001 });
            Cc10CommandOutcome o = await Contribute(c);
            Assert.AreEqual(Cc10Outcome.Replayed, o.Outcome);
            Assert.AreEqual(Cc10Copy.AlreadyRecorded, o.Message);
        }
    }
}
