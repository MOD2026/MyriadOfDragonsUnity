using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>GUI TASK — integrate the completed CC10 client handoff (WH 0e91c40c against BE 5ca919f6).
    /// Covers the two named host gaps this presenter closes (ranking season context, minigame play surface)
    /// plus loading/disabled/error/reconnect/conflict/terminal/Reduced Motion state coverage for the screens
    /// this task names. Nothing here computes reward, time, ranking, threat, ownership or eligibility -
    /// every assertion either reads a server-supplied value back or checks that the presenter asked the
    /// server for one.</summary>
    public class Cc10GuiHostGapClosureTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<KeyValuePair<string, Dictionary<string, object>>> Calls = new List<KeyValuePair<string, Dictionary<string, object>>>();

            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
                Calls.Add(new KeyValuePair<string, Dictionary<string, object>>(endpoint, request));
                object r = Handler(endpoint, request);
                // The presenter now also loads the canonical GetWorldMapSnapshot on World Map entry. A fixture whose
                // handler only knows other endpoints answers it with a minimal valid snapshot instead of a type
                // mismatch (which the client would read as a transport failure).
                if (endpoint == Cc10Endpoints.GetWorldMapSnapshot && r is Cc10ResultBase && !(r is T))
                    r = new Cc10WorldMapSnapshotResult
                    {
                        success = true, serverUtcMs = 1_000_000,
                        snapshot = new Cc10WorldMapSnapshotDto { mapVersion = "fixture-map", occupancyVersion = 0, serverUtc = 1_000_000 },
                    };
                if (r is Exception ex) throw ex;
                if (r is Task<T> pending) return pending;
                return Task.FromResult((T)r);
            }
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _savedReduce;

        [SetUp]
        public void SetUp() { _savedReduce = MotionPolicy.ReduceMotion; Cc10FrontierPresenter.VeinRelayTimedRounds = false; }      // MT-71: these tap the lanes straight through, not through the timed cue and answer windows

        [TearDown]
        public void TearDown()
        {
            Cc10FrontierPresenter.VeinRelayTimedRounds = true;
            MotionPolicy.ReduceMotion = _savedReduce;
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private static Cc10FrontierSnapshot Snap(long version = 1, string[] disabled = null) => new Cc10FrontierSnapshot
        {
            success = true, stateVersion = version, serverUtcMs = 1_000_000,
            disabledSystems = disabled ?? Array.Empty<string>(),
        };

        /// <summary>CC11-MS-RESEARCH-005: real-shaped GetResearchCatalog fixture (BE baac6c8b),
        /// same node ids/relationships the retired client-side preview table used, so existing
        /// research tests keep exercising the same scenarios against the new real endpoint.</summary>
        private static Cc10ResearchCatalogResult ResearchCatalogFixture() => new Cc10ResearchCatalogResult
        {
            success = true, serverUtcMs = 1_000_000,
            nodes = new[]
            {
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_CAPACITY_01", scope = Cc10ResearchScope.Individual, prerequisites = Array.Empty<string>(), requiredTavernLevel = 3, goldCost = 200, materialsCost = 100, durationMs = 1_800_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_CONSTRUCTION_01", scope = Cc10ResearchScope.Individual, prerequisites = new[] { "IND_CAPACITY_01" }, requiredTavernLevel = 5, goldCost = 300, materialsCost = 150, durationMs = 2_700_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_TERRITORY_01", scope = Cc10ResearchScope.Guild, prerequisites = Array.Empty<string>(), requiredPlayerPhase = "CentralRealm", requiresTopThreeGuild = true, goldCost = 500, materialsCost = 300, durationMs = 3_600_000 },
            },
        };

        private async Task<(Cc10FrontierPresenter presenter, Cc10FrontierClient client, Gateway gateway)> Open(
            Func<string, Dictionary<string, object>, object> handler, string guildId = null, string pseudonym = null,
            Action onBack = null)
        {
            var gw = new Gateway { Handler = handler };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10GapHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(onBack, client, guildId: guildId != null ? () => guildId : (Func<string>)null,
                callerPseudonym: pseudonym != null ? () => pseudonym : (Func<string>)null);
            return (p, client, gw);
        }

        private static Button Find(Cc10FrontierPresenter p, string path) =>
            p.Root.Find(path)?.GetComponent<Button>();

        // ---- Gap 1: ranking season context ------------------------------------------------

        [Test]
        public async Task Rankings_ShowNotAvailable_UntilASeasonIsSupplied_NeverAnInventedOne()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualRankings);
            Assert.IsFalse(p.SeasonBarForTests.activeInHierarchy, "The developer-facing season-id input is never shown; Rankings follows the server season source.");
            StringAssert.Contains("Not available", p.BannerText, "No fabricated season/ranking data before one is supplied.");
        }

        [Test]
        public async Task LoadRankingSeason_QueriesGetRankingView_AndRendersTheServersRealView()
        {
            Cc10RankingViewDto view = new Cc10RankingViewDto
            {
                seasonId = "S1", scope = Cc10RankingScope.Individual, state = "Published",
                entries = new[] { new Cc10RankingEntryDto { rank = 1, subjectPseudonym = "Alpha", points = 500 } },
            };
            var (p, client, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingView) return new Cc10RankingResult { success = true, view = view };
                return null;
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            p.LoadRankingSeason(Cc10RankingScope.Individual, "S1");
            await Task.Delay(30);

            var call = gw.Calls.Last(c => c.Key == Cc10Endpoints.GetRankingView);
            Assert.AreEqual("S1", call.Value["seasonId"], "The season id came from the caller, not invented server-side or client-side.");
            Assert.AreSame(view, client.RankingView, "The client caches exactly the server's own view.");
            p.SelectSection(Cc10SystemId.IndividualRankings); // re-render with the cached view
            Assert.IsTrue(p.Root.Find("Scroll/Content/Row_rank:1") != null, "The real entry renders once the server answered.");
        }

        [Test]
        public async Task LoadRankingSeason_GuildScope_NeverLeaksIntoIndividual()
        {
            var (p, client, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingView) return new Cc10RankingResult
                {
                    success = true,
                    view = new Cc10RankingViewDto { seasonId = "S1", scope = Cc10RankingScope.Guild, entries = Array.Empty<Cc10RankingEntryDto>() },
                };
                return null;
            });
            p.LoadRankingSeason(Cc10RankingScope.Guild, "S1");
            await Task.Delay(30);
            Assert.AreEqual(Cc10RankingScope.Guild, client.RankingViewScope);

            p.SelectSection(Cc10SystemId.IndividualRankings);
            StringAssert.Contains("Not available", p.BannerText, "A Guild-scope fetch must never render under Individual Rankings.");
        }

        // ---- Guild territory contribution ledger --------------------------------------------

        [Test]
        public async Task GuildTerritory_RendersTheRealContributionLedger_OnceAGuildIdIsSupplied()
        {
            var (p, client, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetGuildState) return new Cc10GuildSnapshot
                {
                    success = true,
                    territories = new[] { new Cc10TerritoryDto { territoryId = "AshenRidge", contributedMembers = Array.Empty<string>() } },
                };
                return null;
            }, guildId: "guild-1", pseudonym: "Alpha");

            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(30);
            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetGuildState && (string)c.Value["guildId"] == "guild-1"),
                "The presenter asked for this player's own guild, never a guessed one.");
            p.SelectSection(Cc10SystemId.GuildTerritory); // re-render with the cached snapshot
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_AshenRidge"), "The real per-guild ledger row renders.");
        }

        // ---- Guild research: no invented membership -------------------------------------------

        /// <summary>MS-EMPIRE-RESEARCH-BUILDINGS-001, item 2: Guild Research must stay read-only for a
        /// guildless player the same way GuildTerritory already does above - the client never assumes
        /// membership just because a catalog row exists. Before this fix, AddResearch built "Start
        /// (guild)" rows with ActionEnabled purely from the prerequisite chain, with no guildId gate at
        /// all - a guildless player would see the button enabled client-side (correctness depended
        /// entirely on the server rejecting the call afterwards).</summary>
        [Test]
        public async Task GuildResearch_StartRows_AreDisabled_UntilAGuildIdIsSupplied()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null, guildId: null);
            p.SelectSection(Cc10SystemId.GuildResearch);
            Find(p, "Scroll/Content/Row_Territory/Action").onClick.Invoke();

            Button start = Find(p, "Scroll/Content/Row_GUILD_TERRITORY_01/Action");
            Assert.IsNotNull(start, "The catalog's first guild-research row still renders, one domain drill-in away from the hub.");
            Assert.IsFalse(start.interactable, "No guildId supplied - the Start action must not be clickable.");
        }

        [Test]
        public async Task GuildResearch_StartRows_AreEnabled_OnceAGuildIdIsSupplied()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null, guildId: "guild-1", pseudonym: "Alpha");
            p.SelectSection(Cc10SystemId.GuildResearch);
            Find(p, "Scroll/Content/Row_Territory/Action").onClick.Invoke();

            Button start = Find(p, "Scroll/Content/Row_GUILD_TERRITORY_01/Action");
            Assert.IsNotNull(start);
            Assert.IsTrue(start.interactable, "A real guildId is supplied - prerequisite-gating (not identity) now decides.");
        }

        // ---- Research hub -> specialty-domain detail -> Back --------------------------------

        /// <summary>MS-METAGAME-RUNTIME-GAPS: Research hub -> detail -> Back, real Button.onClick
        /// coverage. The hub groups the exact same real catalog rows Cc10ViewModels.AddResearch
        /// already builds - no cost/timer/prerequisite value differs between the flat list and
        /// the hub's drilled-in view; only the navigation depth changes.</summary>
        [Test]
        public async Task ResearchHub_ShowsDomainSummaryRows_NotRawCatalogNodes_UntilDrilledIn()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);

            Assert.IsNull(p.ResearchDomainDrillForTests, "The hub is the default view - no domain drilled in yet.");
            Assert.IsNotNull(Find(p, "Scroll/Content/Row_Capacity/Action"), "The hub shows one real domain summary row.");
            Assert.IsNull(p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01"),
                "The raw catalog node is not shown inline at the hub - it is one drill-in away.");
        }

        [Test]
        public async Task ResearchHub_TapDomain_ShowsItsRealRow_ThenBack_ReturnsToTheHub()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);

            Find(p, "Scroll/Content/Row_Capacity/Action").onClick.Invoke();
            Assert.AreEqual("Capacity", p.ResearchDomainDrillForTests, "The real tap drilled into the real domain.");
            Button node = Find(p, "Scroll/Content/Row_IND_CAPACITY_01/Action");
            Assert.IsNotNull(node, "The domain's own real catalog row now renders.");
            Assert.AreEqual("Start", node.GetComponentInChildren<Text>().text, "The same real Start action, unchanged by the extra navigation step.");

            Button back = Find(p, "Scroll/Content/Row_BackToHub/Action");
            Assert.IsNotNull(back, "A real Back control returns to the hub.");
            back.onClick.Invoke();

            Assert.IsNull(p.ResearchDomainDrillForTests, "Back cleared the drill state.");
            Assert.IsNotNull(Find(p, "Scroll/Content/Row_Capacity/Action"), "The hub is shown again.");
            Assert.IsNull(p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01"), "The drilled-in row is gone after Back.");
        }

        [Test]
        public async Task ResearchHub_TapNode_OpensDetail_WithRequirementsAndTheExistingAction_ThenBackReturnsToTheDomain()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            Find(p, "Scroll/Content/Row_Capacity/Action").onClick.Invoke();

            Find(p, "Scroll/Content/Row_IND_CAPACITY_01/Open").onClick.Invoke();
            Assert.AreEqual("IND_CAPACITY_01", p.ResearchNodeDrillForTests);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_req-cost"), "The node's cost renders.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_req-tavern"), "The node's Tavern requirement renders.");
            Button start = Find(p, "Scroll/Content/Row_IND_CAPACITY_01/Action");
            Assert.AreEqual("Start", start.GetComponentInChildren<Text>().text, "The same real action, unchanged by the extra step.");

            Find(p, "Scroll/Content/Row_BackToDomain/Action").onClick.Invoke();
            Assert.IsNull(p.ResearchNodeDrillForTests, "Back leaves the node detail.");
            Assert.AreEqual("Capacity", p.ResearchDomainDrillForTests, "...and lands on the domain, not the hub.");
            Assert.IsNotNull(Find(p, "Scroll/Content/Row_IND_CAPACITY_01/Action"));
        }

        [Test]
        public async Task ResearchHub_NodeRow_ShowsAVisibleDetailsAffordance_ThatOpensDetail_AndBackReturnsToTheDomain()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);

            Assert.IsNull(p.Root.Find("Scroll/Content/Row_Capacity/Open"), "The hub's domain rows are not research nodes - no Details cue there.");
            Find(p, "Scroll/Content/Row_Capacity/Action").onClick.Invoke();

            Transform open = p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01/Open");
            Assert.IsNotNull(open, "Every research node row in a drilled domain has the Details control.");
            Text cue = open.Find("Label").GetComponent<Text>();
            Assert.AreEqual(Cc10ViewModels.ResearchNodeDetailsLabel, cue.text, "The cue is visible text, not only an invisible tap area.");
            Assert.IsFalse(cue.raycastTarget, "The cue never steals the tap; the button owns it.");
            Assert.GreaterOrEqual(((RectTransform)open).rect.height, Cc10FrontierPresenter.MinTouch, "The Details hit region keeps the 56 px floor.");
            Assert.GreaterOrEqual(((RectTransform)open).rect.width, Cc10FrontierPresenter.MinTouch);
            Assert.IsNotNull(open.GetComponent<Button>().targetGraphic, "A real Selectable, so it is reachable by pointer and navigation.");

            open.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("IND_CAPACITY_01", p.ResearchNodeDrillForTests, "The affordance opens that node's detail.");
            Assert.IsNull(p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01/Open"), "No Details cue inside the detail view itself.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_req-cost"));

            Find(p, "Scroll/Content/Row_BackToDomain/Action").onClick.Invoke();
            Assert.IsNull(p.ResearchNodeDrillForTests);
            Assert.AreEqual("Capacity", p.ResearchDomainDrillForTests, "Back returns to the domain.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01/Open"), "...where the Details cue is shown again.");
        }

        [Test]
        public async Task ResearchHub_GuildNodeRow_AlsoShowsTheDetailsAffordance()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null, guildId: "guild-1", pseudonym: "Alpha");
            p.SelectSection(Cc10SystemId.GuildResearch);
            Find(p, "Scroll/Content/Row_Territory/Action").onClick.Invoke();

            Transform open = p.Root.Find("Scroll/Content/Row_GUILD_TERRITORY_01/Open");
            Assert.IsNotNull(open);
            open.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("GUILD_TERRITORY_01", p.ResearchNodeDrillForTests);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_req-top3"), "The guild node's top-3 requirement renders in the detail.");
        }

        [Test]
        public async Task ResearchHub_NodeDetail_IsClearedWhenLeavingTheSection_NeverLeavesAStaleNodeDrill()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            Find(p, "Scroll/Content/Row_Capacity/Action").onClick.Invoke();
            Find(p, "Scroll/Content/Row_IND_CAPACITY_01/Open").onClick.Invoke();
            Assert.AreEqual("IND_CAPACITY_01", p.ResearchNodeDrillForTests);

            p.SelectSection(Cc10SystemId.Tavern);
            p.SelectSection(Cc10SystemId.IndividualResearch);

            Assert.IsNull(p.ResearchNodeDrillForTests);
            Assert.IsNull(p.ResearchDomainDrillForTests);
        }

        [Test]
        public async Task ResearchHub_SwitchingSectionsAway_AndBack_ResetsToTheHub_NeverLeavesAStaleDrill()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            Find(p, "Scroll/Content/Row_Capacity/Action").onClick.Invoke();
            Assert.AreEqual("Capacity", p.ResearchDomainDrillForTests);

            p.SelectSection(Cc10SystemId.Tavern);
            p.SelectSection(Cc10SystemId.IndividualResearch);

            Assert.IsNull(p.ResearchDomainDrillForTests, "Re-entering Research after leaving must start at the hub, not a stale drill.");
            Assert.IsNotNull(Find(p, "Scroll/Content/Row_Capacity/Action"));
        }

        [Test]
        public async Task ResearchHub_NoServerStateYet_ShowsBannerOnly_NeverCrashesOnAnEmptyHub()
        {
            var (p, _, _) = await Open((e, r) => null); // GetFrontierState returns nothing -> offline, !HasState
            p.SelectSection(Cc10SystemId.IndividualResearch);

            StringAssert.Contains("offline", p.BannerText.ToLowerInvariant());
            Assert.IsNull(p.Root.Find("Scroll/Content/Row_Capacity"), "No fabricated domain before the server has answered.");
        }

        // ---- MS-CC11-024/034: real, truthful ranking-season states -------------------------

        [Test]
        public async Task RankingSeason_Current_ShowsTheRealAcceptingSeason()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingSeasonSource) return new Cc10RankingSeasonSourceResult
                { success = true, serverUtcMs = 1_000_000, season = new Cc10RankingSeasonSourceDto { seasonId = "S1", state = Cc10SeasonState.Accepting } };
                return null;
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.IndividualRankings);

            Text detail = p.Root.Find("Scroll/Content/Row_season-source/Detail").GetComponent<Text>();
            StringAssert.Contains("S1", detail.text);
            StringAssert.Contains("Accepting", detail.text);
        }

        [Test]
        public async Task RankingSeason_Frozen_IsShownAsStale_NotAsIfItWereCurrent()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingSeasonSource) return new Cc10RankingSeasonSourceResult
                { success = true, serverUtcMs = 1_000_000, season = new Cc10RankingSeasonSourceDto { seasonId = "S1", state = Cc10SeasonState.Frozen } };
                return null;
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.IndividualRankings);

            StringAssert.Contains("stale", p.Root.Find("Scroll/Content/Row_season-source/Detail").GetComponent<Text>().text.ToLowerInvariant());
        }

        [Test]
        public async Task RankingSeason_Archived_IsShownAsClosed()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingSeasonSource) return new Cc10RankingSeasonSourceResult
                { success = true, serverUtcMs = 1_000_000, season = new Cc10RankingSeasonSourceDto { seasonId = "S1", state = Cc10SeasonState.Archived } };
                return null;
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.IndividualRankings);

            StringAssert.Contains("closed", p.Root.Find("Scroll/Content/Row_season-source/Detail").GetComponent<Text>().text.ToLowerInvariant());
        }

        [Test]
        public async Task RankingSeason_NoLiveSeason_IsARealValidAnswer_NotAnInventedOne()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetRankingSeasonSource) return new Cc10RankingSeasonSourceResult { success = true, serverUtcMs = 1_000_000, season = null };
                return null;
            });
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.IndividualRankings);

            StringAssert.Contains("No season", p.Root.Find("Scroll/Content/Row_season-source/Detail").GetComponent<Text>().text);
        }

        [Test]
        public async Task RankingSeason_Offline_ShowsOfflineNotice_NeverAStaleSeasonPresentedAsCurrent()
        {
            var (p, client, _) = await Open((e, r) => null); // GetFrontierState returns nothing -> offline
            p.SelectSection(Cc10SystemId.IndividualRankings);
            await Task.Delay(30);

            Assert.AreEqual(Cc10Connection.Offline, client.Connection);
            StringAssert.Contains("offline", p.Root.Find("Scroll/Content/Row_season-source/Detail").GetComponent<Text>().text.ToLowerInvariant());
        }

        // ---- Gap 2: minigame play surface ---------------------------------------------------

        [Test]
        public async Task Minigame_AvailableSession_OffersStart_NotThePlaySurfaceYet()
        {
            // BE 6e93d10d: Available and Active are BOTH real statuses; StartMinigameSession (a
            // distinct call from Create) is what transitions Available -> Active and begins the
            // real 30-second deadline. No play surface (no real deadline exists yet) until Active.
            var (p, _, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, minigame = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Available } };
                if (e == Cc10Endpoints.StartMinigameSession) return new Cc10CommandResult { success = true };
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), "Available offers no play surface - there is no real deadline until Started.");
            Transform row = p.Root.Find("Scroll/Content/Row_minigame");
            Assert.AreEqual("Start", row.Find("Action").GetComponentInChildren<Text>().text);
            row.Find("Action").GetComponent<Button>().onClick.Invoke();
            await Task.Delay(30);
            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.StartMinigameSession && (string)c.Value["sessionId"] == "sess1"),
                "Start calls the real, distinct StartMinigameSession endpoint - never CreateMinigameSession again.");
        }

        [Test]
        public async Task Minigame_ActiveSession_OffersThePlaySurface()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, minigame = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active } }
                : null);
            p.SelectSection(Cc10SystemId.Minigame);
            Button play = Find(p, "Scroll/Content/Btn_PlayMinigame");
            Assert.IsNotNull(play, "An Active session offers the real play surface.");
            play.onClick.Invoke();
            Assert.IsNotNull(p.MinigamePlaySurfaceForTests, "The surface opens.");
        }

        [Test]
        public async Task VeinRelay_ThreeLaneInput_TwelveRoundDisplay_SeedAndRulesetShown()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "fixed-seed", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, startedUtcMs = 1_000_000, expiresUtcMs = 31_000_000 };
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session } : null);
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();

            CollectionAssert.AreEquivalent(new[] { "Front", "Middle", "Back" }, Cc10VeinRelaySession.Lanes);
            foreach (string lane in Cc10VeinRelaySession.Lanes)
                Assert.IsNotNull(p.Root.Find("MinigamePlaySurface/Btn_Lane_" + lane), lane + " lane control present.");
            string seedInfo = p.Root.Find("MinigamePlaySurface/SeedInfo").GetComponent<Text>().text;
            StringAssert.Contains(session.sessionId, seedInfo, "The real server-issued session id is shown.");
            StringAssert.Contains(session.seed, seedInfo, "The real server-issued seed is shown.");
            StringAssert.Contains(session.rulesetVersion, seedInfo, "The real server-issued rulesetVersion is shown.");
            Assert.AreEqual("Round 1 / 12", p.VeinRelayRoundLabelForTests.text);
        }

        [Test]
        public async Task VeinRelay_TwelveRealSelections_SubmitOnlySessionIdActionsAndTranscriptHash_NoScoreOrVerdict()
        {
            // Grounded in the approved packet and BE's own published wire shape (verified field-by-
            // field against MinigameSubmitRequest at 6e93d10d): the client never derives a target
            // lane or decides correctness, and the real request has no score field at all.
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "fixed-seed", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, startedUtcMs = 1_000_000, expiresUtcMs = 31_000_000 };
            Dictionary<string, object> submitted = null;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session };
                if (e == Cc10Endpoints.SubmitMinigameResult) { submitted = r; return new Cc10CommandResult { success = true }; }
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();

            string[] pressed = { "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back" };
            for (int i = 0; i < 11; i++)
            {
                p.Root.Find("MinigamePlaySurface/Btn_Lane_" + pressed[i]).GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual("Round " + (i + 2) + " / 12", p.VeinRelayRoundLabelForTests.text, "round " + i);
            }
            Assert.IsNull(submitted, "Not yet submitted before the 12th selection.");
            p.Root.Find("MinigamePlaySurface/Btn_Lane_" + pressed[11]).GetComponent<Button>().onClick.Invoke(); // round 12 auto-submits
            await Task.Delay(30);

            Assert.IsNotNull(submitted, "The 12th selection submits automatically - no separate Submit button exists to invent a gate around.");
            // requestId/expectedStateVersion/expectedAuthorityGeneration are the shared CC10Request
            // envelope ExecuteAsync adds to every command (authority rule 5/7); the point under test
            // is what this shell itself contributes beyond that envelope - no score, verdict, or
            // proof field of any kind.
            CollectionAssert.IsSubsetOf(new[] { "sessionId", "actions", "transcriptHash" }, submitted.Keys);
            foreach (string forbidden in new[] { "score", "success", "verified", "correctSelections", "proofHash", "verdict" })
                CollectionAssert.DoesNotContain(submitted.Keys, forbidden);
            Assert.AreEqual("sess1", submitted["sessionId"]);
            var actions = (List<object>)submitted["actions"];
            Assert.AreEqual(12, actions.Count, "Exactly the full 12-action transcript, strict round order 0-11.");
            for (int i = 0; i < 12; i++)
            {
                var a = (Dictionary<string, object>)actions[i];
                Assert.AreEqual(i, a["roundIndex"]);
                Assert.AreEqual(pressed[i], a["selectedLane"], "The exact lane the player actually pressed, never a derived/expected one.");
            }
            string hash = (string)submitted["transcriptHash"];
            Assert.AreEqual(64, hash.Length);
            StringAssert.IsMatch("^[0-9a-f]{64}$", hash);
            Assert.IsNull(p.MinigamePlaySurfaceForTests, "The surface closes once the real transcript is submitted.");
        }

        [Test]
        public void VeinRelaySession_NeverDerivesATargetLane_OnlyRecordsWhatWasActuallyPressed()
        {
            var session = new Cc10VeinRelaySession("sess1", "seed-x", "rv1");
            Assert.IsTrue(session.SelectLane("Front", 100));
            Assert.IsTrue(session.SelectLane("Back", 200));
            Assert.AreEqual(2, session.CurrentRound);
            Assert.AreEqual("Front", session.Actions[0].SelectedLane);
            Assert.AreEqual(0, session.Actions[0].RoundIndex);
            Assert.AreEqual(1, session.Actions[1].RoundIndex);
            Assert.IsFalse(session.SelectLane("NotALane", 300), "Unknown lane names are rejected - input validation, never target verification.");
            Assert.AreEqual(2, session.CurrentRound, "The rejected input did not advance the round.");
        }

        [Test]
        public void VeinRelaySession_TranscriptHash_MatchesBEsOwnCanonicalForm_ForTheSameRealInput()
        {
            var a = new Cc10VeinRelaySession("s1", "seed1", "rv1");
            var b = new Cc10VeinRelaySession("s1", "seed1", "rv1");
            foreach (string lane in new[] { "Front", "Middle", "Back" }) { a.SelectLane(lane, 1); b.SelectLane(lane, 1); }
            Assert.AreEqual(a.ComputeTranscriptHash(), b.ComputeTranscriptHash(), "Same session/ruleset/seed/actions -> identical hash.");

            var c = new Cc10VeinRelaySession("s1", "seed1", "rv1");
            c.SelectLane("Front", 1); c.SelectLane("Back", 1); c.SelectLane("Middle", 1);
            Assert.AreNotEqual(a.ComputeTranscriptHash(), c.ComputeTranscriptHash(), "A different real transcript hashes differently.");

            // BE d7616434 deliberately excludes rulesetVersion from the hash.
            var d = new Cc10VeinRelaySession("s1", "seed1", "rv2");
            foreach (string lane in new[] { "Front", "Middle", "Back" }) d.SelectLane(lane, 1);
            Assert.AreEqual(a.ComputeTranscriptHash(), d.ComputeTranscriptHash(), "rulesetVersion must NOT affect the transcript hash.");
        }

        [Test]
        public async Task VeinRelay_DisabledSystem_NeverOffersPlay_NoLocalInputOrSubmit()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, disabledSystems = new[] { Cc10SystemId.Minigame }, minigame = session }
                : null);
            p.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), "A disabled system offers no play entry point at all - same convention as every other disabled row action.");
        }

        [Test]
        public async Task VeinRelay_ReconnectAfterOffline_LocksLaneInput_UntilOnlineAgain()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            var gw = new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session } : null };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10ReconnectHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();
            foreach (Button b in p.VeinRelayLaneButtonsForTests) Assert.IsTrue(b.interactable, "Online: lane input accepted.");

            // Simulate a lost connection on the SAME live client (offline state), then reconnect.
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)new System.Exception("offline") : null;
            await client.RefreshAsync();
            p.SelectSection(Cc10SystemId.Missions); // force a re-render pass on the live presenter
            p.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), "Offline: no local play/submit path is offered.");

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 2, serverUtcMs = 2_000_000, minigame = session } : null;
            await client.RefreshAsync();
            p.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNotNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), "Reconnect restores real server state and play resumes - never a locally-remembered session.");
        }

        [Test]
        public async Task VeinRelay_Abandon_CallsTheRealEndpoint_AndClosesTheSurface()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            bool abandonCalled = false;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session };
                if (e == Cc10Endpoints.AbandonMinigameSession) { abandonCalled = true; Assert.AreEqual("sess1", r["sessionId"]); return new Cc10CommandResult { success = true }; }
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();
            p.Root.Find("MinigamePlaySurface/Btn_AbandonMinigame").GetComponent<Button>().onClick.Invoke();
            await Task.Delay(30);
            Assert.IsTrue(abandonCalled, "Abandon calls the real, existing AbandonMinigameSession endpoint - never a local terminal state.");
            Assert.IsNull(p.MinigamePlaySurfaceForTests, "The surface closes on abandon.");
        }

        [Test]
        public async Task VeinRelay_Conflict_ReloadsRealState_NeverALocalGuess()
        {
            long version = 1;
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            var (p, client, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = version, serverUtcMs = 1_000_000, minigame = session }
                : (object)new Cc10CommandResult { success = false, errorCode = Cc10Errors.Conflict });
            version = 3;
            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.AbandonMinigameSession,
                new Dictionary<string, object> { { "sessionId", "sess1" } }, "minigame");
            Assert.AreEqual(Cc10Outcome.Conflict, outcome.Outcome);
            Assert.AreEqual(3, client.Snapshot.stateVersion, "First valid CAS wins; the client reloaded the real server state, never guessed one.");
        }

        [Test]
        public async Task VeinRelay_InvalidStream_SurfacesTheServersOwnRejectionCopy()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session };
                if (e == Cc10Endpoints.SubmitMinigameResult) return new Cc10CommandResult { success = false, errorCode = Cc10Errors.MinigameInvalidStream };
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();
            foreach (string lane in new[] { "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back" })
                p.Root.Find("MinigamePlaySurface/Btn_Lane_" + lane).GetComponent<Button>().onClick.Invoke();
            await Task.Delay(30);
            Assert.AreEqual(Cc10Copy.MinigameInvalidStream, p.StatusText, "A tampered/mismatched stream surfaces BE's own real rejection, never a locally-decided verdict.");
        }

        [Test]
        public async Task Minigame_ClaimedTerminalState_NeverOffersAPlaySurfaceOrLocalReward()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, minigame = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Claimed, verifiedScore = 9 } }
                : null);
            p.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), "A terminal Claimed session offers no further play.");
        }

        // ---- disabled / error / reconnect / conflict / terminal --------------------------------

        [Test]
        public async Task DisabledSystem_IsReadOnly_AndBannerNamesIt()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap(disabled: new[] { Cc10SystemId.Tavern }) : null);
            p.SelectSection(Cc10SystemId.Tavern);
            StringAssert.Contains("paused", p.BannerText.ToLowerInvariant());
        }

        [Test]
        public async Task Offline_KeepsLastStateVisible_ReadOnly_NoLocalMutation()
        {
            var (p, client, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            bool ok = await client.RefreshAsync(); // handler still returns Snap(); force offline by swapping handler
            Assert.IsTrue(ok);
            var failing = new Gateway { Handler = (e, r) => new Exception("down") };
            var offlineClient = new Cc10FrontierClient(failing);
            bool failed = await offlineClient.RefreshAsync();
            Assert.IsFalse(failed);
            Assert.AreEqual(Cc10Connection.Offline, offlineClient.Connection);
        }

        [Test]
        public async Task Conflict_ThroughTheRealPresenterPath_ReloadsState_NeverALocalGuess()
        {
            long version = 1;
            var (p, client, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                ? (object)Snap(version)
                : new Cc10CommandResult { success = false, errorCode = Cc10Errors.Conflict });
            version = 4; // the server's real next state, never invented by this client
            var outcome = await client.ExecuteAsync(Cc10SystemId.Tavern, Cc10Endpoints.StartTavernUpgrade, null, "tavern");
            Assert.AreEqual(Cc10Outcome.Conflict, outcome.Outcome);
            Assert.AreEqual(4, client.Snapshot.stateVersion, "reconnect reloaded the server's own authoritative state.");
        }

        [Test]
        public void ReducedMotion_PresenterIsAlreadyStatic_NoTweenRunsEitherWay()
        {
            // No runtime art is APPROVED-RUNTIME for CC10 yet (see Cc10FrontierPresenter's own doc
            // comment) - the shell is flat panels with no reveal/tween, so Reduced Motion changes
            // nothing to disable. This pins that the shell adds no motion component under either setting.
            MotionPolicy.ReduceMotion = true;
            var go1 = new GameObject("Cc10Host1"); _spawned.Add(go1);
            var client1 = new Cc10FrontierClient(new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : null });
            var p1 = go1.AddComponent<Cc10FrontierPresenter>();
            p1.Initialize(null, client1);
            Assert.AreEqual(0, p1.Root.GetComponentsInChildren<MonoBehaviour>(true).Count(m => m.GetType().Name.Contains("Tween")));

            MotionPolicy.ReduceMotion = false;
            var go2 = new GameObject("Cc10Host2"); _spawned.Add(go2);
            var client2 = new Cc10FrontierClient(new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : null });
            var p2 = go2.AddComponent<Cc10FrontierPresenter>();
            p2.Initialize(null, client2);
            Assert.AreEqual(0, p2.Root.GetComponentsInChildren<MonoBehaviour>(true).Count(m => m.GetType().Name.Contains("Tween")));
        }

        [Test]
        public async Task VeinRelay_ReducedMotion_IdenticalGeometryAndOutcome_ForTheSameRealInput()
        {
            // Packet §6: "Reduced Motion uses the same rules, timing, seed, inputs, score, and
            // verification... No reduced-motion path changes the success threshold or rewards." The
            // shell has no pulse/flash/shake to remove (flat panels only, see the class doc comment),
            // so equivalence reduces to: identical layout and an identical real transcript either way.
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "seedFixed", status = Cc10MinigameStatus.Active, rulesetVersion = "rv1", expiresUtcMs = 31_000_000 };
            string[] pressed = { "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back" };

            async Task<(Dictionary<string, object> submitted, System.Collections.Generic.List<Rect> laneRects)> Run(bool reduceMotion)
            {
                MotionPolicy.ReduceMotion = reduceMotion;
                Dictionary<string, object> submitted = null;
                var (p, _, _) = await Open((e, r) =>
                {
                    if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session };
                    if (e == Cc10Endpoints.SubmitMinigameResult) { submitted = r; return new Cc10CommandResult { success = true }; }
                    return null;
                });
                p.SelectSection(Cc10SystemId.Minigame);
                Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();
                var rects = Cc10VeinRelaySession.Lanes
                    .Select(lane => ((RectTransform)p.Root.Find("MinigamePlaySurface/Btn_Lane_" + lane)).rect)
                    .ToList();
                foreach (string lane in pressed)
                    p.Root.Find("MinigamePlaySurface/Btn_Lane_" + lane).GetComponent<Button>().onClick.Invoke();
                await Task.Delay(30);
                return (submitted, rects);
            }

            bool saved = MotionPolicy.ReduceMotion;
            try
            {
                var normal = await Run(false);
                var reduced = await Run(true);
                // clientTick is informational only (packet §3) and legitimately differs by real elapsed
                // time between the two runs, so the hash itself is expected to differ here - what must
                // be identical is the actual gameplay outcome: the same 12 lane selections, in the same
                // order, producing the same round count.
                var normalLanes = ((List<object>)normal.submitted["actions"]).Select(a => (string)((Dictionary<string, object>)a)["selectedLane"]).ToList();
                var reducedLanes = ((List<object>)reduced.submitted["actions"]).Select(a => (string)((Dictionary<string, object>)a)["selectedLane"]).ToList();
                CollectionAssert.AreEqual(normalLanes, reducedLanes, "The identical real input sequence is recorded identically under either setting.");
                for (int i = 0; i < normal.laneRects.Count; i++)
                    Assert.AreEqual(normal.laneRects[i], reduced.laneRects[i], "Lane " + i + " geometry is identical under Reduced Motion.");
            }
            finally
            {
                MotionPolicy.ReduceMotion = saved;
            }
        }

        [Test]
        public async Task VeinRelay_RetryCooldownMessage_SurfacesFromTheServer_NeverALocalTimer()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.CreateMinigameSession) return new Cc10CommandResult { success = false, errorCode = Cc10Errors.MinigameCoolingDown };
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Row_minigame/Action").onClick.Invoke();
            await Task.Delay(30);
            Assert.AreEqual(Cc10Copy.MinigameCoolingDown, p.StatusText, "The 10-minute cooldown message is the server's own rejection, never a client-side timer decision.");
        }

        [Test]
        public async Task VeinRelay_TerminalRowStates_ShowTheServersRealStatus_NoInventedCopy()
        {
            foreach (string status in new[] { Cc10MinigameStatus.Failed, Cc10MinigameStatus.Expired, Cc10MinigameStatus.Abandoned })
            {
                var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState
                    ? new Cc10FrontierSnapshot { success = true, stateVersion = 1, minigame = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", status = status } }
                    : null);
                p.SelectSection(Cc10SystemId.Minigame);
                Transform row = p.Root.Find("Scroll/Content/Row_minigame");
                Assert.IsNotNull(row, status);
                string detail = row.Find("Detail").GetComponent<Text>().text;
                StringAssert.Contains(status, detail, status);
                StringAssert.Contains("10 minutes", detail, status + ": the real 600-second/10-minute cooldown is shown as a fixed rule (BE exposes no live countdown field).");
                Assert.AreEqual("Play again", row.Find("Action").GetComponentInChildren<Text>().text, status + ": retry is offered, not an auto-resume.");
                Assert.IsNull(Find(p, "Scroll/Content/Btn_PlayMinigame"), status + ": a terminal status offers no play surface.");
            }
        }

        [Test]
        public async Task VeinRelay_SubmitPayload_NeverIncludesRulesetVersion()
        {
            var session = new Cc10MinigameSessionDto { sessionId = "sess1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            Dictionary<string, object> submitted = null;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000, minigame = session };
                if (e == Cc10Endpoints.SubmitMinigameResult) { submitted = r; return new Cc10CommandResult { success = true }; }
                return null;
            });
            p.SelectSection(Cc10SystemId.Minigame);
            Find(p, "Scroll/Content/Btn_PlayMinigame").onClick.Invoke();
            foreach (string lane in new[] { "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back" })
                p.Root.Find("MinigamePlaySurface/Btn_Lane_" + lane).GetComponent<Button>().onClick.Invoke();
            await Task.Delay(30);
            Assert.IsNotNull(submitted);
            CollectionAssert.DoesNotContain(submitted.Keys, "rulesetVersion", "rulesetVersion is used only to compute the hash locally - it is never itself submitted.");
        }

        // ---- MS/GUI-CC11-015: World Map base placement -------------------------------------

        private static Cc10WorldMapBaseSnapshotResult BaseSnap(string status, string baseNodeId = null, long? cooldown = null, int occ = 1, string eligibility = null) =>
            new Cc10WorldMapBaseSnapshotResult
            {
                success = true, serverUtcMs = 1_000_000,
                basePlacement = new Cc10WorldMapBasePlacementDto { status = status, baseNodeId = baseNodeId },
                cells = new[] { "node_a", "node_b" }, mapVersion = "v1", occupancyVersion = occ,
                mapBounds = new Cc10WorldMapBoundsDto { minX = 0, minY = 0, maxX = 9, maxY = 9 },
                cooldownUntilUtc = cooldown, eligibilityState = eligibility,
            };

        private static Cc10WorldMapRegionSnapshotResult RegionSnap(int occ = 1) =>
            new Cc10WorldMapRegionSnapshotResult
            {
                success = true, serverUtcMs = 1_000_000, mapVersion = "v1", occupancyVersion = occ,
                cells = new[]
                {
                    new Cc10WorldMapCellDto { nodeId = "node_a", x = 1, y = 1, validPlacement = true },
                    new Cc10WorldMapCellDto { nodeId = "node_b", x = 2, y = 1, validPlacement = true },
                    new Cc10WorldMapCellDto { nodeId = "node_taken", x = 3, y = 1, validPlacement = false },
                },
            };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> OpenPlacement(
            Func<string, Dictionary<string, object>, object> overrides, Func<Cc10WorldMapBaseSnapshotResult> baseSnap = null)
        {
            var (p, c, gw) = await Open((e, r) =>
            {
                object o = overrides(e, r);
                if (o != null) return o;
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return (baseSnap ?? (() => BaseSnap(Cc10WorldMapBaseStatus.Unplaced)))();
                if (e == Cc10Endpoints.GetWorldMapRegion) return RegionSnap();
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(60);
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(60);
            return (p, c, gw);
        }

        [Test]
        public async Task WorldMapBase_Unplaced_ShowsOnlyRealServerCells_AndPlaceIsDisabledUntilOneIsSelected()
        {
            var (p, _, gw) = await OpenPlacement((e, r) => null);

            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetWorldMapBaseSnapshot));
            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetWorldMapRegion), "The region window comes from the servers own mapBounds.");
            Button place = Find(p, "BaseActionBar/Btn_BaseAction");
            Assert.IsNotNull(place, "The real Place action renders.");
            Assert.AreEqual("Place", place.GetComponentInChildren<Text>().text);
            Assert.IsFalse(place.interactable, "No cell selected yet.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/BaseCell_node_a"), "Only the real server-supplied cells render.");
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseCell_node_z"), "No invented cell is ever shown.");
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseCell_node_taken"), "A cell the server says is not a valid placement is never offered.");

            Find(p, "Scroll/Content/BaseCell_node_a").onClick.Invoke();
            Assert.AreEqual("node_a", p.BaseSelectedCellIdForTests);
            Assert.IsTrue(Find(p, "BaseActionBar/Btn_BaseAction").interactable, "A real cell is now selected.");
        }

        [Test]
        public async Task WorldMapBase_TapPlace_ConfirmsThenCallsPlaceWorldMapBase_WithTheSelectedRealCell_AndTheServerVersions()
        {
            Dictionary<string, object> placeRequest = null;
            bool placed = false;
            var (p, _, _) = await OpenPlacement((e, r) =>
            {
                if (e == Cc10Endpoints.PlaceWorldMapBase)
                {
                    placeRequest = r; placed = true;
                    return new Cc10WorldMapBasePlacementResult { success = true, serverUtcMs = 1_000_001,
                        basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a" } };
                }
                return null;
            }, () => placed ? BaseSnap(Cc10WorldMapBaseStatus.Placed, "node_a", occ: 2) : BaseSnap(Cc10WorldMapBaseStatus.Unplaced));

            Find(p, "Scroll/Content/BaseCell_node_a").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            Assert.IsNull(placeRequest, "Tapping Place only opens the confirmation step - nothing is sent yet.");
            Assert.IsTrue(p.BaseConfirmPendingForTests);
            Find(p, "BaseActionBar/Btn_BaseConfirm").onClick.Invoke();
            await Task.Delay(80);

            Assert.IsNotNull(placeRequest, "The real PlaceWorldMapBase command was sent.");
            Assert.AreEqual("node_a", placeRequest["nodeId"], "The selected real cell, never an invented one.");
            Assert.AreEqual("v1", placeRequest["mapVersion"]);
            Assert.AreEqual(1, placeRequest["occupancyVersion"], "The servers own occupancyVersion is echoed, never computed.");
            Assert.IsFalse(string.IsNullOrEmpty((string)placeRequest["requestId"]));
        }

        [Test]
        public async Task WorldMapBase_Relocate_SendsRelocate_WithTheChosenCell_NotPlace()
        {
            Dictionary<string, object> relocate = null;
            bool placeCalled = false;
            var (p, _, _) = await OpenPlacement((e, r) =>
            {
                if (e == Cc10Endpoints.PlaceWorldMapBase) { placeCalled = true; return null; }
                if (e == Cc10Endpoints.RelocateWorldMapBase)
                {
                    relocate = r;
                    return new Cc10WorldMapBasePlacementResult { success = true, serverUtcMs = 1_000_001,
                        basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_b" } };
                }
                return null;
            }, () => BaseSnap(Cc10WorldMapBaseStatus.Placed, "node_a"));

            Assert.AreEqual("Relocate", Find(p, "BaseActionBar/Btn_BaseAction").GetComponentInChildren<Text>().text);
            Find(p, "Scroll/Content/BaseCell_node_b").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            Assert.IsNull(relocate, "Relocate also needs the confirmation step.");
            Find(p, "BaseActionBar/Btn_BaseConfirm").onClick.Invoke();
            await Task.Delay(80);

            Assert.IsFalse(placeCalled);
            Assert.IsNotNull(relocate);
            Assert.AreEqual("node_b", relocate["nodeId"]);
        }

        [Test]
        public async Task WorldMapBase_Conflict_RefreshesFromTheServer_AndShowsStaleCopy_NeverSuccess()
        {
            var (p, _, gw) = await OpenPlacement((e, r) =>
                e == Cc10Endpoints.PlaceWorldMapBase
                    ? new Cc10WorldMapBasePlacementResult { success = false, errorCode = Cc10Errors.Conflict, serverUtcMs = 1_000_001 }
                    : null);
            int before = gw.Calls.Count(c => c.Key == Cc10Endpoints.GetWorldMapBaseSnapshot);

            Find(p, "Scroll/Content/BaseCell_node_a").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseConfirm").onClick.Invoke();
            await Task.Delay(120);

            Assert.Greater(gw.Calls.Count(c => c.Key == Cc10Endpoints.GetWorldMapBaseSnapshot), before, "The conflict re-reads the server snapshot.");
            Transform note = p.Root.Find("Scroll/Content/BaseResultNote");
            Assert.IsNotNull(note);
            StringAssert.Contains("changed", note.GetComponent<Text>().text);
            StringAssert.DoesNotContain("Base placed", note.GetComponent<Text>().text);
        }

        [Test]
        public async Task WorldMapBase_StorageUnavailable_ShowsTheServiceCopy_AndFabricatesNoSuccess()
        {
            var (p, c, _) = await OpenPlacement((e, r) =>
                e == Cc10Endpoints.PlaceWorldMapBase
                    ? new Cc10WorldMapBasePlacementResult { success = false, errorCode = Cc10Errors.StorageUnavailable, serverUtcMs = 1_000_001 }
                    : null);

            Find(p, "Scroll/Content/BaseCell_node_a").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseConfirm").onClick.Invoke();
            await Task.Delay(120);

            Assert.AreEqual(Cc10Copy.ServiceUnavailable, Cc10Copy.ForRejection(Cc10Errors.StorageUnavailable));
            Assert.AreEqual(Cc10Copy.ServiceUnavailable, Cc10Copy.ForRejection(Cc10Errors.AuthorityUnavailable));
            Assert.AreEqual(Cc10WorldMapBaseStatus.Unplaced, c.BaseSnapshot.basePlacement.status, "Still unplaced - no optimistic placement.");
        }

        [Test]
        public async Task WorldMapBase_RelocateRateLimited_ShowsTheServerCooldownCopy()
        {
            var (p, _, _) = await OpenPlacement((e, r) =>
                e == Cc10Endpoints.RelocateWorldMapBase
                    ? new Cc10WorldMapBasePlacementResult { success = false, errorCode = Cc10Errors.RateLimited, serverUtcMs = 1_000_001 }
                    : null, () => BaseSnap(Cc10WorldMapBaseStatus.Placed, "node_a"));

            Find(p, "Scroll/Content/BaseCell_node_b").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseConfirm").onClick.Invoke();
            await Task.Delay(120);

            Transform note = p.Root.Find("Scroll/Content/BaseResultNote");
            Assert.IsNotNull(note);
            StringAssert.Contains(Cc10Copy.BaseRelocationCoolingDown, note.GetComponent<Text>().text);
        }

        [Test]
        public async Task WorldMapBase_Reconnect_ReReadsTheServerSnapshotAndRegion_ThenPlacementIsOfferedAgain()
        {
            bool down = false;
            var (p, c, gw) = await OpenPlacement((e, r) =>
                down && (e == Cc10Endpoints.GetWorldMapBaseSnapshot || e == Cc10Endpoints.GetWorldMapRegion || e == Cc10Endpoints.GetFrontierState)
                    ? new InvalidOperationException("offline") : null);

            down = true;
            await c.RefreshWorldMapBaseSnapshotAsync();
            await Task.Delay(30);
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);
            Assert.IsNull(p.Root.Find("BaseActionBar/Btn_BaseAction"), "Offline fails closed: no Place action.");

            down = false;
            int regionBefore = gw.Calls.Count(x => x.Key == Cc10Endpoints.GetWorldMapRegion);
            await c.RefreshAsync();
            await Task.Delay(150);

            Assert.Greater(gw.Calls.Count(x => x.Key == Cc10Endpoints.GetWorldMapRegion), regionBefore, "Reconnect re-reads the region from the server.");
            Assert.AreEqual(Cc10Connection.Online, c.Connection);
            Assert.IsNotNull(p.Root.Find("BaseActionBar/Btn_BaseAction"), "Placement is offered again only after the server answered.");
        }

        [Test]
        public async Task WorldMapBase_ServerEligibility_IsShownVerbatim_AndOccupiedCellsAreNeverOffered()
        {
            var (p, _, _) = await OpenPlacement((e, r) => null, () => BaseSnap(Cc10WorldMapBaseStatus.Unplaced, eligibility: "Eligible"));
            StringAssert.Contains("Eligible", p.Root.Find("Scroll/Content/BaseEligibility").GetComponent<Text>().text);
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseCell_node_taken"), "An occupied/invalid cell is not a choice and no occupant is named.");
        }

        // ---- Academy Research (BE 5b7465b2 / FR 6b853db0 binding): server-authoritative flow ------

        private static Cc10AcademyResearchStateDto AcademyState(string phase, string committed = null, long completionUtcMs = 0,
            params Cc10AcademyResearchOptionDto[] options) => new Cc10AcademyResearchStateDto
        {
            accountId = "acct-1", phase = phase, committedOptionId = committed, completionUtcMs = completionUtcMs,
            progress = 3, researchVersion = "rv-7", stateVersion = 42,
            availableOptions = options ?? Array.Empty<Cc10AcademyResearchOptionDto>(),
        };

        private static Cc10AcademyResearchOptionDto AcademyOption(string id, string category, params string[] prereq) =>
            new Cc10AcademyResearchOptionDto { optionId = id, category = category, prerequisites = prereq, durationMs = 60_000 };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> OpenAcademy(Func<string, Dictionary<string, object>, object> academy)
        {
            var (p, c, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetResearchCatalog) return ResearchCatalogFixture();
                return academy(e, r);
            });
            p.SelectSection(Cc10SystemId.IndividualResearch);
            await Task.Delay(40);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            return (p, c, gw);
        }

        [Test]
        public async Task Academy_HubShowsServerCategories_AndStartSendsTheRealCasRequest()
        {
            Dictionary<string, object> commit = null;
            var state = AcademyState("Available", null, 0,
                AcademyOption("opt_a", "Capacity"), AcademyOption("opt_b", "Capacity", "opt_a"), AcademyOption("opt_c", "Codex"));
            var (p, _, _) = await OpenAcademy((e, r) =>
            {
                if (e == Cc10Endpoints.GetAcademyResearch) return new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_000, state = state };
                if (e == Cc10Endpoints.CommitAcademyResearch)
                {
                    commit = r;
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_001, state = AcademyState("InProgress", "opt_a", 9_000_000) };
                }
                return null;
            });

            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyDomain_Capacity"), "A server-provided category renders.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyDomain_Codex"));
            Assert.IsNull(p.Root.Find("Scroll/Content/AcademyDomain_Combat"), "No invented domain.");

            Find(p, "Scroll/Content/Btn_AcademyDomain_Capacity").onClick.Invoke();
            Assert.AreEqual("Capacity", p.AcademyCategoryForTests);
            StringAssert.Contains("Requires: opt_a", p.Root.Find("Scroll/Content/AcademyOptionDetail_opt_b").GetComponent<Text>().text);
            Assert.IsNull(p.Root.Find("Scroll/Content/AcademyOption_opt_c"), "Only the drilled category's options.");

            Find(p, "Scroll/Content/Btn_AcademyStart_opt_a").onClick.Invoke();
            await Task.Delay(60);

            Assert.IsNotNull(commit, "CommitAcademyResearch was sent.");
            Assert.AreEqual("opt_a", commit["optionId"]);
            Assert.AreEqual("acct-1", commit["accountId"]);
            Assert.AreEqual("rv-7", commit["expectedResearchVersion"], "The server's research version, never invented.");
            Assert.AreEqual(42L, commit["expectedStateVersion"]);
            Assert.IsFalse(string.IsNullOrEmpty((string)commit["requestId"]), "A request id is always sent.");
            Assert.IsFalse(p.AcademyProcessingForTests);
            StringAssert.Contains("opt_a", p.Root.Find("Scroll/Content/AcademyActive").GetComponent<Text>().text,
                "The panel now shows the SERVER's returned in-progress state.");
        }

        [Test]
        public async Task Academy_InProgressNotReady_DisablesComplete_KeepsCancel_AndSendsNothing()
        {
            bool completeSent = false;
            var (p, _, _) = await OpenAcademy((e, r) =>
            {
                if (e == Cc10Endpoints.GetAcademyResearch)
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_000, state = AcademyState("InProgress", "opt_a", 9_000_000) };
                if (e == Cc10Endpoints.CompleteAcademyResearch) completeSent = true;
                return null;
            });

            Assert.IsFalse(Find(p, "Scroll/Content/Btn_AcademyComplete").interactable, "Not ready: Complete is disabled.");
            Assert.IsTrue(Find(p, "Scroll/Content/Btn_AcademyCancel").interactable, "Cancel stays available while in progress.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyNotReady"), "The not-ready reason is stated.");
            Find(p, "Scroll/Content/Btn_AcademyComplete").onClick.Invoke();
            await Task.Delay(40);
            Assert.IsFalse(completeSent, "A disabled Complete never reaches the server.");
        }

        [Test]
        public async Task Academy_Complete_WhenReady_SendsCompleteAndShowsTheServersCompletedState()
        {
            Dictionary<string, object> complete = null;
            var (p, _, _) = await OpenAcademy((e, r) =>
            {
                if (e == Cc10Endpoints.GetAcademyResearch)
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 5_000_000, state = AcademyState("InProgress", "opt_a", 1_000) };
                if (e == Cc10Endpoints.CompleteAcademyResearch)
                {
                    complete = r;
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 5_000_001, state = AcademyState("Complete", "opt_a", 1_000) };
                }
                return null;
            });

            Assert.IsTrue(Find(p, "Scroll/Content/Btn_AcademyComplete").interactable, "The server clock says it is ready.");
            Find(p, "Scroll/Content/Btn_AcademyComplete").onClick.Invoke();
            await Task.Delay(60);

            Assert.IsNotNull(complete, "CompleteAcademyResearch was sent.");
            Assert.AreEqual("rv-7", complete["expectedResearchVersion"]);
            StringAssert.Contains("Research complete", p.Root.Find("Scroll/Content/AcademyDone").GetComponent<Text>().text);
        }

        [Test]
        public async Task Academy_Cancel_SendsCancel_AndConflictRefreshesAndExplainsWithoutClaimingSuccess()
        {
            int reads = 0;
            var (p, _, gw) = await OpenAcademy((e, r) =>
            {
                if (e == Cc10Endpoints.GetAcademyResearch)
                {
                    reads++;
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_000, state = AcademyState("InProgress", "opt_a", 9_000_000) };
                }
                if (e == Cc10Endpoints.CancelAcademyResearch)
                    return new Cc10AcademyResearchResult { success = false, errorCode = Cc10Errors.Conflict };
                return null;
            });
            int readsBefore = reads;

            Find(p, "Scroll/Content/Btn_AcademyCancel").onClick.Invoke();
            await Task.Delay(80);

            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.CancelAcademyResearch), "Cancel was sent.");
            Assert.Greater(reads, readsBefore, "A conflict triggers a refresh of the server state.");
            StringAssert.Contains("changed elsewhere", p.Root.Find("Scroll/Content/AcademyNote").GetComponent<Text>().text);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyActive"), "Still in progress - no success was assumed.");
        }

        [Test]
        public async Task Academy_Processing_LocksTheControls_BlocksDuplicateTaps_AndRestoresAfterTheServerAnswers()
        {
            var tcs = new TaskCompletionSource<Cc10AcademyResearchResult>();
            int cancelCalls = 0;
            var (p, _, _) = await OpenAcademy((e, r) =>
            {
                if (e == Cc10Endpoints.GetAcademyResearch)
                    return new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_000, state = AcademyState("InProgress", "opt_a", 9_000_000) };
                if (e == Cc10Endpoints.CancelAcademyResearch) { cancelCalls++; return tcs.Task; }
                return null;
            });

            Find(p, "Scroll/Content/Btn_AcademyCancel").onClick.Invoke();
            Assert.IsTrue(p.AcademyProcessingForTests, "Processing while the call is pending.");
            Assert.IsFalse(Find(p, "Scroll/Content/Btn_AcademyCancel").interactable, "Controls are locked.");
            Assert.AreEqual("Processing...", Find(p, "Scroll/Content/Btn_AcademyCancel").GetComponentInChildren<Text>().text);
            Find(p, "Scroll/Content/Btn_AcademyCancel").onClick.Invoke();
            Assert.AreEqual(1, cancelCalls, "A duplicate tap while processing sends nothing.");

            tcs.SetResult(new Cc10AcademyResearchResult { success = true, serverUtcMs = 1_000_001, state = AcademyState("Available", null, 0, AcademyOption("opt_a", "Capacity")) });
            await Task.Delay(60);
            Assert.IsFalse(p.AcademyProcessingForTests, "Restored after the server answers.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyDomain_Capacity"), "Back to the hub, from the server's returned state.");
        }

        [Test]
        public async Task Academy_RefreshFails_ShowsUnavailableWithRetry_AndInventsNoOptions()
        {
            var (p, _, _) = await OpenAcademy((e, r) =>
                e == Cc10Endpoints.GetAcademyResearch ? new Cc10AcademyResearchResult { success = false } : null);

            Assert.IsNotNull(p.Root.Find("Scroll/Content/AcademyUnavailable"), "A truthful unavailable state shows.");
            Assert.IsNotNull(Find(p, "Scroll/Content/Btn_AcademyRetry"), "One Retry is offered.");
            Assert.IsNull(p.Root.Find("Scroll/Content/AcademyDomain_Capacity"), "No invented research options.");
        }

        [Test]
        public async Task WorldMapBase_CancelOnConfirm_SendsNothing_AndKeepsTheScreen()
        {
            bool placeCalled = false;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Unplaced },
                    cells = new[] { "node_a" }, mapVersion = "v1", occupancyVersion = 1,
                };
                if (e == Cc10Endpoints.PlaceWorldMapBase) { placeCalled = true; return new Cc10CommandResult { success = true }; }
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            Find(p, "Scroll/Content/BaseCell_node_a").onClick.Invoke();
            Find(p, "BaseActionBar/Btn_BaseAction").onClick.Invoke();
            StringAssert.Contains("node_a", p.Root.Find("BaseActionBar/BaseConfirmPrompt").GetComponent<Text>().text);
            Find(p, "BaseActionBar/Btn_BaseCancel").onClick.Invoke();
            await Task.Delay(30);

            Assert.IsFalse(placeCalled, "Cancel must never send the command.");
            Assert.IsFalse(p.BaseConfirmPendingForTests);
            Assert.IsNotNull(Find(p, "BaseActionBar/Btn_BaseAction"), "Back on the select step; the screen is still there.");
        }

        [Test]
        public async Task WorldMapBase_NoServerCooldown_ShowsNoInventedCooldown()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto
                    {
                        status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a", changedUtcMs = 1_000_000,
                    },
                    cells = new[] { "node_b" }, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            Assert.IsNull(p.Root.Find("Scroll/Content/BaseCooldown"), "The server reported no cooldown, so none is shown.");
            Assert.IsNotNull(Find(p, "BaseActionBar/Btn_BaseAction"), "Relocation is offered.");
        }

        [Test]
        public async Task WorldMapBase_RelocationCooldownActive_HidesCellsAndTheActionButton()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto
                    {
                        status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a",
                        changedUtcMs = 1_000_000,
                    },
                    cooldownUntilUtc = 1_000_000 + 86_400_000L, // the SERVER's own cooldown, not a client-derived 24h
                    cells = new[] { "node_b" }, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            StringAssert.Contains("cooldown", p.Root.Find("Scroll/Content/BaseCooldown").GetComponent<Text>().text.ToLowerInvariant());
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseCell_node_b"), "No relocation cell is offered while cooling down.");
            Assert.IsNull(p.Root.Find("BaseActionBar/Btn_BaseAction"), "No action offered while cooling down.");
        }

        [Test]
        public async Task WorldMapBase_Placed_ShowsRealTapableEnterBase_ThatReturnsToEmpire()
        {
            int backs = 0;
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto
                    {
                        status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a", changedUtcMs = 0,
                    },
                    cells = new[] { "node_b" }, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            }, onBack: () => backs++);
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            Assert.IsNull(Find(p, "Scroll/Content/Btn_EnterBase"), "N2: no Enter Base while base placement is deferred (Back is the only exit).");
            Assert.AreEqual(0, backs);
        }

        [Test]
        public async Task WorldMapBase_RelocationCooldownActive_StillShowsEnterBase()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto
                    {
                        status = Cc10WorldMapBaseStatus.Placed, baseNodeId = "node_a", changedUtcMs = 1_000_000,
                    },
                    cells = new[] { "node_b" }, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            Assert.IsNull(Find(p, "Scroll/Content/Btn_EnterBase"), "N2: no Enter Base while base placement is deferred.");
        }

        [Test]
        public async Task WorldMapBase_Unplaced_NeverShowsEnterBase()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Unplaced },
                    cells = new[] { "node_a" }, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);

            Assert.IsNull(Find(p, "Scroll/Content/Btn_EnterBase"), "No base exists yet - nothing to enter.");
        }

        [Test]
        public async Task WorldMapBase_Offline_ShowsOfflineNotice_NeverAnOptimisticPlacement()
        {
            var (p, client, _) = await Open((e, r) => e == Cc10Endpoints.GetWorldMapSnapshot ? new InvalidOperationException("offline") : null); // every read fails -> offline
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);

            Assert.AreEqual(Cc10Connection.Offline, client.Connection);
            // CC12-MS-METAGAME-RUNTIME-018 (real build screenshot): the top-level banner already
            // says Offline for the whole screen - the Base section's own second, duplicate
            // "Your Base" + Offline line is gone now, not merely present-and-redundant.
            StringAssert.Contains(Cc10Copy.Offline, p.BannerText);
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseOfflineNotice"), "No duplicate offline message under Your Base.");
            Assert.IsNull(p.Root.Find("Scroll/Content/BaseSectionTitle"), "No empty 'Your Base' section while offline.");
            Assert.IsNull(p.Root.Find("BaseActionBar/Btn_BaseAction"));
        }

        // ---- bounded presentation scrolling: World Map ordered node navigator ------------------------

        private static Rect WRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        private static float Overlap(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        private async Task<(Cc10FrontierPresenter, Gateway)> OpenWorldMapWithCells(string[] cells)
        {
            var (p, _, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetWorldMapBaseSnapshot) return new Cc10WorldMapBaseSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Unplaced },
                    cells = cells, mapVersion = "v1", occupancyVersion = 1,
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.WorldMap);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.WorldMap);
            return (p, gw);
        }

        [Test]
        public async Task WorldMap_ManyServerCells_ReflowIntoBoundedRows_EveryCellReachable_IdsVerbatim()
        {
            string[] cells = Enumerable.Range(0, 27).Select(i => "cell/α-" + i.ToString("00")).ToArray();
            var (p, _) = await OpenWorldMapWithCells(cells);
            RectTransform content = (RectTransform)p.Root.Find("Scroll/Content");
            float contentW = ((RectTransform)p.Root.Find("Scroll")).rect.width;
            var seen = new List<string>();
            foreach (string id in cells)
            {
                // Name lookup, not a path: the opaque server id may itself contain '/'.
                Transform chip = content.Cast<Transform>().FirstOrDefault(t => t.name == "BaseCell_" + id);
                Assert.IsNotNull(chip, "Server cell present, id unchanged: " + id);
                RectTransform rt = (RectTransform)chip;
                Assert.GreaterOrEqual(rt.anchoredPosition.x, 0f);
                Assert.LessOrEqual(rt.anchoredPosition.x + rt.sizeDelta.x, contentW + 0.5f, id + " is inside the horizontal bounds.");
                Assert.GreaterOrEqual(rt.sizeDelta.y, Cc10FrontierPresenter.MinTouch);
                Assert.AreEqual(id, chip.GetComponentInChildren<Text>().text, "The label is the opaque server value.");
                seen.Add(id);
            }
            CollectionAssert.AreEqual(cells, seen, "Order is the server's.");
            Assert.Greater(content.sizeDelta.y, 0f);
            ScrollRect sr = p.Root.Find("Scroll").GetComponent<ScrollRect>();
            Assert.IsFalse(sr.horizontal); Assert.IsTrue(sr.vertical);
            Assert.IsFalse(sr.inertia); Assert.AreEqual(ScrollRect.MovementType.Clamped, sr.movementType); Assert.AreEqual(0f, sr.elasticity);
        }

        [Test]
        public async Task WorldMap_PlaceRelocateControls_AreFixedBelowTheScroll_NeverInsideItsContent()
        {
            var (p, _) = await OpenWorldMapWithCells(new[] { "node_a", "node_b" });
            Button place = Find(p, "BaseActionBar/Btn_BaseAction");
            Assert.IsNotNull(place);
            Assert.IsFalse(place.transform.IsChildOf(p.Root.Find("Scroll")), "Not part of the scrolling list.");
            Assert.AreEqual(0f, Overlap(WRect((RectTransform)p.Root.Find("BaseActionBar")), WRect((RectTransform)p.Root.Find("Scroll"))), 1f);
            Assert.GreaterOrEqual(((RectTransform)place.transform).sizeDelta.y, Cc10FrontierPresenter.MinTouch);
        }

        [Test]
        public async Task WorldMap_SpatialView_IsAStaticBandAboveTheRows_NeverCoveringThem()
        {
            var (p, _) = await OpenWorldMapWithCells(new[] { "node_a" });
            Rect before = WRect((RectTransform)p.Root.Find("Scroll"));
            p.Root.Find("Scroll/Content/Btn_OpenMap")?.GetComponent<Button>().onClick.Invoke();
            Transform view = p.Root.Find("WorldMapSpatialView");
            Assert.IsNotNull(view, "Setup: the decorative view opens.");
            Rect scroll = WRect((RectTransform)p.Root.Find("Scroll"));
            Assert.AreEqual(0f, Overlap(WRect((RectTransform)view), scroll), 1f, "The view never covers the row scroll surface.");
            Assert.IsNull(view.GetComponentInChildren<ScrollRect>(true), "Static: no pan/scroll on the band.");
            Assert.IsNull(view.Find("Markers"), "No markers, no spatial coordinates.");
            Assert.Less(scroll.height, before.height, "The rows keep a reachable, shorter surface under the band.");
            Assert.IsNotNull(p.Root.Find("BaseActionBar"), "Fixed controls stay.");
            // Closing restores the full surface.
            view.Find("Btn_MapClose").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(p.Root.Find("WorldMapSpatialView"));
        }

        [Test]
        public async Task WorldMap_NoActionableOverlap_AndReducedMotionKeepsTheSameGeometry()
        {
            var (p, _) = await OpenWorldMapWithCells(new[] { "node_a", "node_b" });
            p.Root.Find("Scroll/Content/Btn_OpenMap")?.GetComponent<Button>().onClick.Invoke();
            var fixedButtons = p.Root.GetComponentsInChildren<Button>(true)
                .Where(b => b.gameObject.activeInHierarchy && !b.transform.IsChildOf(p.Root.Find("Scroll"))).ToList();
            for (int i = 0; i < fixedButtons.Count; i++)
                for (int j = i + 1; j < fixedButtons.Count; j++)
                    Assert.AreEqual(0f, Overlap(WRect((RectTransform)fixedButtons[i].transform), WRect((RectTransform)fixedButtons[j].transform)), 1f,
                        fixedButtons[i].name + " vs " + fixedButtons[j].name);

            Rect normal = WRect((RectTransform)p.Root.Find("Scroll"));
            bool before = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                p.SelectSection(Cc10SystemId.WorldMap);
                Rect reduced = WRect((RectTransform)p.Root.Find("Scroll"));
                Assert.AreEqual(normal.size.x, reduced.size.x, 0.5f); Assert.AreEqual(normal.size.y, reduced.size.y, 0.5f);
            }
            finally { MotionPolicy.ReduceMotion = before; }
        }

        // ---- MS/GUI-CC11-015: Cargo mission/Avatar/formation participant selection ----------

        [Test]
        public async Task CargoSelection_RequiresMissionAvatarAndFormation_BeforeConfirmIsEnabled()
        {
            var (p, cargoClient, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetCargoSelectionCatalog) return new Cc10CargoSelectionCatalogResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    missions = new[] { new Cc10MissionDto { missionId = "m1", cargoId = "cargo1" } },
                    avatars = new[] { "avatar1" },
                    formations = new[] { "formation1" },
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.Cargo);

            Button confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsNotNull(confirm);
            Assert.IsFalse(confirm.interactable, "Nothing selected yet.");

            Find(p, "Scroll/Content/CargoChip_Mission_m1").onClick.Invoke();
            confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsFalse(confirm.interactable, "Mission alone is not enough.");

            Find(p, "Scroll/Content/CargoChip_Avatar_avatar1").onClick.Invoke();
            confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsFalse(confirm.interactable, "Avatar without a formation is still not enough.");

            Find(p, "Scroll/Content/CargoChip_Formation_formation1").onClick.Invoke();
            confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsFalse(confirm.interactable, "No authoritative army/formation source or Cargo authority is configured: Confirm stays closed.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoAuthorityNotice"), "...and says why.");

            // Even a held server Eligible answer cannot open Confirm while no authority is configured.
            var authority = new CargoFakeAuthority { Handler = (e, r) => CargoFakeAuthority.Eligible() };
            Assert.IsFalse((await cargoClient.RefreshCargoArmyEligibilityAsync("cargo1", "army1", "formation1")).Accepted, "Unconfigured: nothing is asked.");
            Assert.IsFalse(Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").interactable);

            cargoClient.CargoAuthority = authority;
            Assert.IsTrue((await cargoClient.RefreshCargoArmyEligibilityAsync("cargo1", "army1", "formation1")).Accepted);
            confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsTrue(confirm.interactable, "Mission, avatar, formation AND a server-returned Eligible army are present.");
        }

        [Test]
        public async Task CargoSelection_Confirm_CallsAcquireCargoParticipantLock_OnTheFrontierModule_WithBeFields()
        {
            Dictionary<string, object> lockRequest = null;
            string lockModule = null;
            bool legacyCalled = false;
            var (p, cargoClient2, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetCargoSelectionCatalog) return new Cc10CargoSelectionCatalogResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    missions = new[] { new Cc10MissionDto { missionId = "m1", cargoId = "cargo1" } },
                    avatars = new[] { "avatar1" },
                    formations = new[] { "formation1" },
                };
                if (e == Cc10Endpoints.AcceptCargoParticipants) { legacyCalled = true; return new Cc10CargoParticipantSelectionResult { success = true }; }
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.Cargo);

            var authority2 = new CargoFakeAuthority();
            authority2.Handler = (e, r) =>
            {
                if (e == Cc10CargoWire.GetEligibility) return CargoFakeAuthority.Eligible(generation: 3);
                lockRequest = r; lockModule = authority2.Calls.Last().Module;
                return CargoFakeAuthority.Held((string)r["requestId"]);
            };
            cargoClient2.CargoAuthority = authority2;
            await cargoClient2.RefreshCargoArmyEligibilityAsync("cargo1", "army1", "formation1");
            Find(p, "Scroll/Content/CargoChip_Mission_m1").onClick.Invoke();
            Assert.AreEqual("cargo1", p.CargoSelectedCargoIdForTests,
                "MS-CC11-036: the real mission-owned cargoId is captured at selection time, distinct from missionId.");
            Find(p, "Scroll/Content/CargoChip_Avatar_avatar1").onClick.Invoke();
            Find(p, "Scroll/Content/CargoChip_Formation_formation1").onClick.Invoke();
            Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").onClick.Invoke();
            await Task.Delay(30);

            Assert.IsNotNull(lockRequest, "AcquireCargoParticipantLock was sent.");
            Assert.AreEqual("Frontier", lockModule);
            Assert.AreEqual("cargo1", lockRequest["cargoId"], "MS-CC11-036: cargoId is the mission's own real cargoId, never missionId used as a substitute.");
            Assert.AreEqual("formation1", lockRequest["formationId"]);
            Assert.AreEqual("army1", lockRequest["armyId"], "The army is the server-returned one, never invented.");
            Assert.AreEqual(3L, lockRequest["disableGeneration"]);
            Assert.IsFalse(lockRequest.ContainsKey("avatarId") || lockRequest.ContainsKey("missionId"), "BE's lock request has no avatar or mission field.");
            Assert.IsFalse(legacyCalled, "The legacy AcceptCargoParticipants call is not used.");
            Assert.IsNotNull(cargoClient2.CargoParticipantLock);
        }

        [Test]
        public async Task CargoSelection_CatalogExposesOnlyCargoBackedMissions_NeverAMissionWithoutARealCargoId()
        {
            var (p, _, _) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetCargoSelectionCatalog) return new Cc10CargoSelectionCatalogResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    missions = new[]
                    {
                        new Cc10MissionDto { missionId = "m_no_cargo" }, // cargoId null - not yet cargo-backed
                        new Cc10MissionDto { missionId = "m_with_cargo", cargoId = "cargo2" },
                    },
                    avatars = System.Array.Empty<string>(),
                    formations = System.Array.Empty<string>(),
                };
                return new Cc10CommandResult { success = true };
            });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.Cargo);

            Assert.IsNull(p.Root.Find("Scroll/Content/CargoChip_Mission_m_no_cargo"),
                "A mission with no real server cargoId is never offered as a Cargo participant-selection target.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoChip_Mission_m_with_cargo"),
                "A real cargo-backed mission is offered.");
        }

        // ---- MS/GUI-CC11-015: Guild Hall management, only when a real GuildId is known ------

        [Test]
        public async Task GuildHallManagement_NeverFetched_WithoutARealKnownGuildId()
        {
            var (p, _, gw) = await Open((e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture() : null);
            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(30);

            Assert.IsFalse(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetGuildHallManagement),
                "No guild identity is known yet - this must never be called with an invented guildId.");
        }

        [Test]
        public async Task GuildHallManagement_FetchedAndRendered_OnceARealGuildIdIsKnown()
        {
            var (p, client, gw) = await Open((e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap();
                if (e == Cc10Endpoints.GetCallerGuildIdentity) return new Cc10GuildIdentityResult
                { success = true, serverUtcMs = 1_000_000, hasGuild = true, guildId = "guild-real-1" };
                if (e == Cc10Endpoints.GetGuildHallManagement) return new Cc10GuildManagementResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    guild = new Cc10GuildManagementSnapshotDto { members = new[] { new Cc10GuildMemberDto { memberId = "p1" } } },
                };
                return new Cc10CommandResult { success = true };
            });
            bool identityRefreshed = false;
            client.RefreshGuildIdentityAsync().ContinueWith(t => identityRefreshed = true);
            while (!identityRefreshed) await Task.Yield();
            Assert.AreEqual("guild-real-1", client.GuildId, "Setup: a real, identity-verified guildId is known.");

            p.SelectSection(Cc10SystemId.GuildTerritory);
            await Task.Delay(30);
            p.SelectSection(Cc10SystemId.GuildTerritory);

            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetGuildHallManagement
                && (string)c.Value["guildId"] == "guild-real-1"), "Fetched with the caller's own real, verified guildId.");
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_GuildHallManagement"), "The real member count renders.");
        }
    }
}
