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
    public class Cc10FrontierPresenterPlayModeTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, object> Handler;
            public int CommandCalls;

            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
                if (endpoint != Cc10Endpoints.GetFrontierState) CommandCalls++;
                object r = Handler(endpoint);
                if (r is Exception ex) throw ex;
                if (r is Task<T> pending) return pending;
                return Task.FromResult((T)r);
            }
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp] public void SetUp() { Cc10FrontierPresenter.MissionsAsPopup = false; }      // MT-72: these tests look at the earlier Missions screen

        [TearDown]
        public void TearDown()
        {
            Cc10FrontierPresenter.MissionsAsPopup = true;
            foreach (GameObject go in _spawned)
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot
        {
            success = true, stateVersion = 1, serverUtcMs = 1_000_000,
            missions = new[] { new Cc10MissionDto { missionId = "m1", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, readyUtcMs = 1_060_000 } },
        };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> Open(Func<string, object> handler,
            bool loadState = true, Action onBack = null)
        {
            var gw = new Gateway { Handler = handler };
            var client = new Cc10FrontierClient(gw);
            if (loadState) await client.RefreshAsync();
            var go = new GameObject("Cc10Host");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(onBack, client);
            return (p, client, gw);
        }

        private static Button Find(Cc10FrontierPresenter p, string name) =>
            p.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        [Test]
        public async Task Builds_AllSectionTabs_WithTouchSizedHitAreas()
        {
            var (p, _, _) = await Open(e => Snap());
            foreach (string sys in new[]
                     {
                         Cc10SystemId.Missions, Cc10SystemId.WorldMap, Cc10SystemId.IndividualRankings, // D79: three tabs
                     })
            {
                Button tab = Find(p, "Tab_" + sys);
                Assert.IsNotNull(tab, "missing tab " + sys);
                var rt = (RectTransform)tab.transform;
                Assert.GreaterOrEqual(rt.rect.height, Cc10FrontierPresenter.MinTouch, sys + " height");
                Assert.GreaterOrEqual(rt.rect.width, Cc10FrontierPresenter.MinTouch, sys + " width");
            }
        }

        [Test]
        public async Task Back_InvokesCallback()
        {
            int backs = 0;
            var (p, _, _) = await Open(e => Snap(), onBack: () => backs++);
            Find(p, "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, backs);
        }

        /// <summary>Journal reached the same way as every other section (its own peer Tab_, not a nested/modal
        /// screen), rendered with the existing row-list, entries shown newest-first with the server's own kind/
        /// entityId/receiptId verbatim, and never actionable. Selecting the WorldMap tab afterwards is "Back to
        /// the live World Map" in this topology - Journal never traps the player away from it.</summary>
        [Test]
        public async Task Journal_ReachableAsAPeerTab_ShowsEntriesVerbatimNewestFirst_AndWorldMapTabReturnsToIt()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.journal = new[]
            {
                new Cc10JournalEntryDto { serverUtcMs = 1_000_000, kind = "MissionClaimed", entityId = "m1", receiptId = "r1" },
                new Cc10JournalEntryDto { serverUtcMs = 2_000_000, kind = "CargoDelivered", entityId = "c1", receiptId = "r2" },
            };
            var (p, _, _) = await Open(e => snap);

            Assert.IsNull(Find(p, "Tab_" + Cc10SystemId.Journal), "D79: Journal is a RECENT RESULTS strip under Missions, not a tab");
            p.SelectSection(Cc10SystemId.Journal); // the section itself stays reachable
            Assert.AreEqual(Cc10SystemId.Journal, p.ActiveSection);

            Text title = p.Root.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(t => t.transform.parent != null && t.transform.parent.name == "Row_r2" && t.name == "Title");
            Assert.IsNotNull(title, "newest entry (r2) renders first");
            Assert.AreEqual("CargoDelivered", title.text, "server kind shown verbatim");
            Assert.IsNull(Find(p, "Action"), "journal rows are never actionable");

            Button tab = Find(p, "Tab_" + Cc10SystemId.WorldMap);
            tab.onClick.Invoke();
            Assert.AreEqual(Cc10SystemId.WorldMap, p.ActiveSection, "back to the live World Map, no dead end");
        }

        [Test]
        public async Task Offline_ShowsBanner_AndActionButtonIsNotInteractable()
        {
            var (p, client, gw) = await Open(e => Snap());
            p.SelectSection(Cc10SystemId.Missions);
            Assert.IsTrue(Find(p, "Action").interactable);

            gw.Handler = e => new InvalidOperationException("network");
            await client.RefreshAsync();

            Assert.AreEqual(Cc10Copy.Offline, p.BannerText);
            Assert.IsFalse(Find(p, "Action").interactable);
        }

        [Test]
        public async Task NeverLoaded_ShowsOfflineBanner_NoRows()
        {
            var (p, _, _) = await Open(e => new InvalidOperationException("down"), loadState: false);
            Assert.IsNotEmpty(p.BannerText);
            Assert.IsNull(Find(p, "Action"));
        }

        [Test]
        public async Task DoubleClick_SendsOneCommand()
        {
            var tcs = new TaskCompletionSource<Cc10CommandResult>();
            var (p, client, gw) = await Open(e => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : tcs.Task);
            p.SelectSection(Cc10SystemId.Missions);
            Button action = Find(p, "Action");

            action.onClick.Invoke();
            action.onClick.Invoke();
            Assert.AreEqual(1, gw.CommandCalls, "second tap while in flight is swallowed");

            tcs.SetResult(new Cc10CommandResult { success = true, receipt = new Cc10Receipt { receiptId = "r" }, stateVersion = 2 });
            await Task.Yield();
        }

        [Test]
        public async Task Reconnect_RerendersFromServer()
        {
            var (p, client, gw) = await Open(e => Snap());
            p.SelectSection(Cc10SystemId.Missions);
            gw.Handler = e => new InvalidOperationException("network");
            await client.RefreshAsync();
            Assert.IsFalse(Find(p, "Action").interactable);

            gw.Handler = e => Snap();
            await client.RefreshAsync();
            Assert.IsTrue(Find(p, "Action").interactable);
            Assert.IsEmpty(p.BannerText);
        }

        [Test]
        public async Task DisabledSystem_ShowsPausedBanner_OtherSectionsStayLive()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.disabledSystems = new[] { Cc10SystemId.Missions };
            var (p, _, _) = await Open(e => snap);
            p.SelectSection(Cc10SystemId.Missions);
            Assert.AreEqual(Cc10Copy.SystemDisabled, p.BannerText);
            Assert.IsFalse(Find(p, "Action").interactable);

            p.SelectSection(Cc10SystemId.Tavern);
            Assert.IsEmpty(p.BannerText);
        }

        [Test]
        public async Task UnsupportedQuerySection_ShowsUnavailable_NeverAnEmptyLiveList()
        {
            var (p, _, _) = await Open(e => Snap());
            p.SelectSection(Cc10SystemId.GuildRankings);
            StringAssert.Contains("Not available", p.BannerText);
        }

        [Test]
        public async Task WorldMapSection_RendersPhaseAndNodeRows()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.phases = new[] { new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true } };
            snap.nodes = new[] { new Cc10MapNodeDto { nodeId = "hub", owned = true, discovered = true } };
            // SelectSection(WorldMap) also fires a real RefreshWorldMapBaseSnapshotAsync() (MS-CC11-024/034,
            // re-request on every re-entry) - the handler must answer that endpoint too, or the client casts
            // this test's Cc10FrontierSnapshot to the wrong result type, throws, and the shared Connection
            // flips to Offline for every section (a real production behaviour: one endpoint's failure is
            // treated as a whole-backend outage, same as every other Refresh*Async method in the client).
            var (p, _, _) = await Open(e => e == Cc10Endpoints.GetWorldMapBaseSnapshot
                ? new Cc10WorldMapBaseSnapshotResult { success = true, cells = Array.Empty<string>() }
                : e == Cc10Endpoints.GetWorldMapSnapshot
                    ? new Cc10WorldMapSnapshotResult { success = true, snapshot = new Cc10WorldMapSnapshotDto { mapVersion = "v1" } }
                    : (object)snap);
            p.SelectSection(Cc10SystemId.WorldMap);
            Assert.IsEmpty(p.BannerText);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_phase:HomeOutpost"));
            Assert.IsNotNull(p.Root.Find("Scroll/Content/Row_hub"));
        }

        [Test]
        public async Task MinigameSection_VerifiedShowsClaim_ClickSendsClaimEndpoint()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.minigame = new Cc10MinigameSessionDto { sessionId = "s1", status = Cc10MinigameStatus.Verified, verifiedScore = 10 };
            var (p, _, gw) = await Open(e => e == Cc10Endpoints.GetFrontierState ? (object)snap : new Cc10CommandResult { success = true, receipt = new Cc10Receipt { receiptId = "r1" } });
            p.SelectSection(Cc10SystemId.Minigame);
            Button claim = Find(p, "Action");
            Assert.IsNotNull(claim);
            claim.onClick.Invoke();
            await Task.Yield();
            await Task.Yield();
            Assert.AreEqual(1, gw.CommandCalls);
        }

        /// <summary>D10: the Frontier shell must not duplicate Guild Management - no Guild Hall tab and no guild sub-tab row.</summary>
        [Test]
        public async Task FrontierTabStrip_HasNoGuildHallTab_AndNoGuildSubTabBar()
        {
            var (p, _, _) = await Open(e => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = true });
            Assert.IsNull(p.Root.Find("Tab_" + Cc10SystemId.GuildHallManagement), "Guild Management is not a Frontier tab");
            Assert.IsNull(p.GuildHallSubTabBarForTests, "no second row of guild sub-tabs");
            CollectionAssert.DoesNotContain(Cc10FrontierPresenter.SectionOrderForTests, Cc10SystemId.GuildHallManagement);
            Assert.AreEqual(3, Cc10FrontierPresenter.SectionOrderForTests.Count, "D79: the Frontier hub has three tabs (Missions, World Map, Rankings)");
            foreach (string gone in new[] { Cc10SystemId.GuildRankings, Cc10SystemId.GuildResearch, Cc10SystemId.GuildTerritory,
                                            Cc10SystemId.IndividualResearch, Cc10SystemId.Cargo, Cc10SystemId.Minigame })
                Assert.IsNull(p.Root.Find("Tab_" + gone), gone + " is reached from its natural home, not a Frontier tab");
        }
    }
}
