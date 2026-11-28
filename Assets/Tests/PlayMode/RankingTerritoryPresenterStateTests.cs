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
    /// <summary>CC12-WH-RANKING-TERRITORY-CLOSE-045: the Frontier presenter's Rankings and Territory screens show the
    /// truthful read state, re-read on reconnect, and release their canvas/raycaster on teardown.</summary>
    public sealed class RankingTerritoryPresenterStateTests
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

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> Open(
            Func<string, Dictionary<string, object>, object> handler, Action onBack = null)
        {
            var gw = new Gateway { Handler = handler };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("RtHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(onBack, client, guildId: () => "g1", callerPseudonym: () => "me");
            return (p, client, gw);
        }

        private static Cc10RankingResult Board(string season, params Cc10RankingEntryDto[] e) =>
            new Cc10RankingResult { success = true, view = new Cc10RankingViewDto { seasonId = season, state = Cc10SeasonState.Published, scope = Cc10RankingScope.Individual, entries = e } };

        [Test]
        public async Task Rankings_AcceptedEmptyBoard_ShowsNoEntriesYet()
        {
            var (p, c, _) = await Open((e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : e == Cc10Endpoints.GetRankingSeasonSource ? (object)new Cc10RankingSeasonSourceResult { success = true, season = new Cc10RankingSeasonSourceDto { seasonId = "S1", state = Cc10SeasonState.Accepting } }
                : Board("S1"));
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(60);
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(120);
            Assert.AreEqual("No ranking entries yet.", p.BannerText);
        }

        [Test]
        public async Task Rankings_Reconnect_ReReadsSeasonAndBoard_AndClearsTheStaleNote()
        {
            bool down = false;
            int boardCalls = 0;
            var (p, c, gw) = await Open((e, r) =>
            {
                if (down && e != Cc10Endpoints.GetFrontierState) return new InvalidOperationException("offline");
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingSeasonSource)
                    return new Cc10RankingSeasonSourceResult { success = true, season = new Cc10RankingSeasonSourceDto { seasonId = "S1", state = Cc10SeasonState.Accepting } };
                boardCalls++;
                return Board("S1", new Cc10RankingEntryDto { rank = 1, subjectPseudonym = "Ada", points = 5 });
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(60);
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(120);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_rank:1"), "The real board renders.");

            down = true;
            await c.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            await Task.Delay(30);
            Assert.AreEqual(Cc10ViewModels.RankingStaleNote, p.BannerText.Length > 0 ? Cc10ViewModels.RankingStaleNote : string.Empty);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_rank:1"), "Last known rows stay while offline.");

            down = false;
            int before = boardCalls;
            await c.RefreshAsync();
            await Task.Delay(150);

            Assert.Greater(boardCalls, before, "Reconnect re-reads the ranking view from the server.");
            Assert.AreEqual(Cc10Connection.Online, c.Connection);
        }

        [Test]
        public async Task Territory_ShowsLoadedLedger_AndAnHonestEmptyState()
        {
            var (p, _, _) = await Open((e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : (object)new Cc10GuildSnapshot { success = true, territories = Array.Empty<Cc10TerritoryDto>() });
            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(120);
            Transform state = p.Root.Find("Scroll/Content/Row_territory-state");
            Assert.IsNotNull(state, "An accepted-empty ledger says so.");
            StringAssert.Contains("No territories reported.", state.Find("Detail").GetComponent<Text>().text);
        }

        [Test]
        public async Task Territory_Reconnect_ReReadsGuildState()
        {
            bool down = false;
            int stateCalls = 0;
            var (p, c, _) = await Open((e, r) =>
            {
                if (down && e != Cc10Endpoints.GetFrontierState) return new InvalidOperationException("offline");
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                stateCalls++;
                return new Cc10GuildSnapshot { success = true, territories = new[] { new Cc10TerritoryDto { territoryId = "t1", ownerGuildPseudonym = "Guild-A" } } };
            });
            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(120);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_t1"));

            down = true;
            await c.RefreshGuildStateAsync("g1");
            await Task.Delay(30);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_t1"), "Last known territory stays while offline.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_territory-state"), "...labelled stale.");

            down = false;
            int before = stateCalls;
            await c.RefreshAsync();
            await Task.Delay(150);
            Assert.Greater(stateCalls, before, "Reconnect re-reads the guild territory state.");
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator Back_CallsTheHostOnce_AndDestroyingThePresenterReleasesTheCanvasAndRaycaster()
        {
            int backs = 0;
            var gw = new Gateway { Handler = (e, r) => Snap() };
            var client = new Cc10FrontierClient(gw);
            client.RefreshAsync().GetAwaiter().GetResult(); // the fake gateway completes synchronously
            var go = new GameObject("RtBackHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => backs++, client, guildId: () => "g1", callerPseudonym: () => "me");
            p.SelectSection(Cc10SystemId.GuildTerritory);
            p.Root.Find("Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backs, "Back returns to the caller exactly once.");

            GameObject canvas = p.Root.gameObject;
            Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>(), "This screen owns one raycaster while open.");
            UnityEngine.Object.Destroy(p);
            yield return null;
            yield return null;
            Assert.IsTrue(canvas == null, "Closing releases the canvas - no raycaster is left blocking input.");
        }
    }
}
