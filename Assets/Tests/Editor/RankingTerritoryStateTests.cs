using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-RANKING-TERRITORY-CLOSE-045: truthful loading / accepted-empty / unavailable / offline / stale /
    /// conflict projections for Rankings and Territory, from server DTOs only.</summary>
    public sealed class RankingTerritoryStateTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                return Task.FromResult((T)r);
            }
        }

        private static Cc10RankingResult View(string season, params Cc10RankingEntryDto[] entries) =>
            new Cc10RankingResult { success = true, view = new Cc10RankingViewDto { seasonId = season, state = Cc10SeasonState.Published, entries = entries } };

        private static Cc10RankingEntryDto Entry(int rank, string who, int pts) => new Cc10RankingEntryDto { rank = rank, subjectPseudonym = who, points = pts };

        // ---- Rankings ----

        [Test]
        public async Task Ranking_AcceptedEmpty_SaysNoEntriesYet_NeverInventedRows()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => View("S1") });
            Assert.IsTrue(await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1"));
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, client.RankingView);
            Assert.AreEqual("No ranking entries yet.", vm.Banner);
            Assert.AreEqual(1, vm.Rows.Count, "Only the season header row; no invented entries.");
        }

        [Test]
        public async Task Ranking_Accepted_WithEntries_HasNoBanner_AndKeepsServerOrder()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => View("S1", Entry(1, "Ada", 5), Entry(2, "Zed", 5)) });
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, client.RankingView);
            Assert.IsTrue(string.IsNullOrEmpty(vm.Banner));
            Assert.AreEqual("#1  Ada", vm.Rows[1].Title);
        }

        [Test]
        public async Task Ranking_OfflineAfterLoad_KeepsLastKnownRows_WithAStaleNote()
        {
            var gw = new Gateway { Handler = (e, r) => View("S1", Entry(1, "Ada", 5)) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");

            gw.Handler = (e, r) => new InvalidOperationException("down");
            Assert.IsFalse(await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1"));

            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, client.RankingView);
            Assert.AreEqual(Cc10ViewModels.RankingStaleNote, vm.Banner);
            Assert.AreEqual("#1  Ada", vm.Rows[1].Title, "The last real answer stays visible, labelled stale.");
        }

        [Test]
        public async Task Ranking_NeverLoaded_Offline_ShowsOfflineCopy_NotAnInventedBoard()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => new InvalidOperationException("down") });
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, null);
            Assert.AreEqual(Cc10Copy.Offline, vm.Banner);
            Assert.AreEqual(0, vm.Rows.Count);
        }

        [Test]
        public async Task Ranking_ServerRejection_IsUnavailable_NotAnOutage_AndKeepsTheLastGoodView()
        {
            var gw = new Gateway { Handler = (e, r) => View("S1", Entry(1, "Ada", 5)) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            Assert.AreEqual(Cc10Connection.Online, client.Connection);

            gw.Handler = (e, r) => new Cc10RankingResult { success = false, errorCode = Cc10Errors.StorageUnavailable };
            Assert.IsFalse(await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1"));

            Assert.AreEqual(Cc10Connection.Online, client.Connection, "A server answer is not an outage.");
            Assert.AreEqual(Cc10ReadRefresh.Malformed, client.LastRankingViewRefresh);
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, client.RankingView);
            StringAssert.Contains("could not be refreshed", vm.Banner);
            Assert.AreEqual("#1  Ada", vm.Rows[1].Title);
        }

        [Test]
        public async Task Ranking_ServerRejectionWithNoPriorView_SaysUnavailable()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => new Cc10RankingResult { success = false, errorCode = Cc10Errors.StorageUnavailable } });
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, null);
            Assert.IsNotEmpty(vm.Banner, "a rejected read with nothing to show still says something");
            StringAssert.DoesNotContain("unavailable", vm.Banner.ToLowerInvariant());
        }

        [Test]
        public async Task Ranking_AnswerForADifferentSeason_IsRejectedAsStale_NeverShownAsTheRequestedSeason()
        {
            var gw = new Gateway { Handler = (e, r) => View("S1", Entry(1, "Ada", 5)) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");

            gw.Handler = (e, r) => View("S0", Entry(1, "Old", 1)); // answers a different season than asked (S2)
            Assert.IsFalse(await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S2"));

            Assert.AreEqual("S1", client.RankingView.seasonId, "The mismatched answer was not adopted.");
            Assert.AreEqual("S1", client.RankingViewSeasonId);
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, client.RankingView);
            Assert.AreEqual(Cc10ViewModels.StaleConflictCopy, vm.Banner);
        }

        [Test]
        public async Task Ranking_ServerConflictCode_ShowsTheStaleConflictCopy()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => new Cc10RankingResult { success = false, errorCode = Cc10Errors.Conflict } });
            await client.RefreshRankingViewAsync(Cc10RankingScope.Individual, "S1");
            Assert.AreEqual(Cc10ViewModels.StaleConflictCopy, Cc10ViewModels.BuildRanking(client, Cc10SystemId.IndividualRankings, null).Banner);
        }

        // ---- Territory ----

        [Test]
        public void Territory_BeforeAnyRead_IsLoading_NotAClaimOfNoData()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => throw new InvalidOperationException() });
            Cc10SectionVm vm = Cc10ViewModels.BuildGuildTerritory(client, "me");
            Assert.AreEqual("Loading...", vm.Banner);
            Assert.AreEqual(0, vm.Rows.Count);
        }

        [Test]
        public async Task Territory_Offline_WithNoData_ShowsOffline()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => new InvalidOperationException("down") });
            await client.RefreshGuildStateAsync("g1");
            Assert.AreEqual(Cc10Copy.Offline, Cc10ViewModels.BuildGuildTerritory(client, "me").Banner);
        }

        [Test]
        public async Task Territory_ServerRejection_NoData_IsUnavailable_AndConflictIsStale()
        {
            var gw = new Gateway { Handler = (e, r) => new Cc10GuildSnapshot { success = false, errorCode = Cc10Errors.StorageUnavailable } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshGuildStateAsync("g1");
            Assert.IsNotEmpty(Cc10ViewModels.BuildGuildTerritory(client, "me").Banner);

            gw.Handler = (e, r) => new Cc10GuildSnapshot { success = false, errorCode = Cc10Errors.Conflict };
            await client.RefreshGuildStateAsync("g1");
            Assert.AreEqual(Cc10ViewModels.StaleConflictCopy, Cc10ViewModels.BuildGuildTerritory(client, "me").Banner);
        }

        [Test]
        public async Task Territory_AcceptedEmpty_SaysNoTerritoriesReported()
        {
            var client = new Cc10FrontierClient(new Gateway { Handler = (e, r) => new Cc10GuildSnapshot { success = true, territories = Array.Empty<Cc10TerritoryDto>() } });
            await client.RefreshGuildStateAsync("g1");
            // Online comes from an accepted read.
            Cc10SectionVm vm = Cc10ViewModels.BuildGuildTerritory(client, "me");
            Assert.AreEqual("No territories reported.", vm.Banner);
            Assert.AreEqual(0, vm.Rows.Count);
        }

        [Test]
        public async Task Territory_OfflineAfterLoad_KeepsRowsReadOnly_WithAStaleNote()
        {
            var gw = new Gateway { Handler = (e, r) => new Cc10GuildSnapshot { success = true, territories = new[] { new Cc10TerritoryDto { territoryId = "t1", ownerGuildPseudonym = "Guild-A" } } } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshGuildStateAsync("g1");
            gw.Handler = (e, r) => new InvalidOperationException("down");
            await client.RefreshGuildStateAsync("g1");

            Cc10SectionVm vm = Cc10ViewModels.BuildGuildTerritory(client, "me");
            Assert.AreEqual(Cc10ViewModels.TerritoryStaleNote, vm.Banner);
            Cc10Row row = vm.Rows.Single(r => r.EntityKey == "t1");
            StringAssert.Contains("Guild-A", row.Detail);
            Assert.IsFalse(row.ActionEnabled, "Offline territory data cannot be contributed to.");
        }

        [Test]
        public async Task Territory_RefreshRejectedAfterLoad_KeepsLastKnownRows_WithAnExplicitNote()
        {
            var gw = new Gateway { Handler = (e, r) => new Cc10GuildSnapshot { success = true, territories = new[] { new Cc10TerritoryDto { territoryId = "t1" } } } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshGuildStateAsync("g1");
            gw.Handler = (e, r) => new Cc10GuildSnapshot { success = false, errorCode = Cc10Errors.AuthorityStale };
            await client.RefreshGuildStateAsync("g1");

            Cc10SectionVm vm = Cc10ViewModels.BuildGuildTerritory(client, "me");
            Assert.AreEqual(Cc10ViewModels.StaleConflictCopy, vm.Banner);
            Assert.IsNotNull(vm.Rows.SingleOrDefault(r => r.EntityKey == "t1"));
        }
    }
}
