using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-GUILD-BETA-CLOSE-039: truthful loading / no-guild / unavailable / offline / stale / reconnect
    /// projections for Guild management, over the existing GetCallerGuildIdentity + GetGuildHallManagement DTOs. Nothing
    /// here invents a member, guild, ranking, territory, research effect, reward or currency.</summary>
    public sealed class GuildBetaStateTests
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

        private static Cc10GuildIdentityResult Identity(bool has) =>
            new Cc10GuildIdentityResult { success = true, serverUtcMs = 1, hasGuild = has, guildId = has ? "g1" : null };

        private static Cc10GuildManagementResult Mgmt(Cc10GuildManagementSnapshotDto s = null) =>
            new Cc10GuildManagementResult { success = true, serverUtcMs = 1, guild = s ?? new Cc10GuildManagementSnapshotDto() };

        private async Task<(GuildHallManagementPresenter, Cc10FrontierClient, Gateway, Action)> Open(
            Func<string, Dictionary<string, object>, object> handler, Action onBack = null)
        {
            var gw = new Gateway { Handler = handler };
            var client = new Cc10FrontierClient(gw);
            var go = new GameObject("GuildBetaHost");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            int backs = 0;
            p.Initialize(onBack: () => { backs++; onBack?.Invoke(); }, clientOrNull: client);
            await Task.Delay(80);
            return (p, client, gw, () => { });
        }

        // ---- pure projection ----

        [Test]
        public async Task Classify_NoGuild_IsClaimedOnlyAfterAnAcceptedIdentityRead()
        {
            var gw = new Gateway { Handler = (e, r) => Identity(false) };
            var client = new Cc10FrontierClient(gw);
            Assert.AreEqual(Cc10ViewModels.GuildLoad.Loading, Cc10ViewModels.ClassifyGuild(client), "Before any read the state is Loading - never NoGuild.");
            await client.RefreshGuildIdentityAsync();
            Assert.AreEqual(Cc10ViewModels.GuildLoad.NoGuild, Cc10ViewModels.ClassifyGuild(client));
        }

        [Test]
        public async Task Classify_FailedIdentityRead_IsUnavailableOrOffline_NeverNoGuild()
        {
            var gw = new Gateway { Handler = (e, r) => new Cc10GuildIdentityResult { success = false, errorCode = Cc10Errors.AuthorityUnavailable } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshGuildIdentityAsync();
            Assert.AreEqual(Cc10ViewModels.GuildLoad.Unavailable, Cc10ViewModels.ClassifyGuild(client));

            gw.Handler = (e, r) => new InvalidOperationException("offline");
            await client.RefreshGuildIdentityAsync();
            Assert.AreEqual(Cc10ViewModels.GuildLoad.Offline, Cc10ViewModels.ClassifyGuild(client));
        }

        // ---- presenter states ----

        [Test]
        public async Task NoGuild_ShowsNoGuildYet_AndNeverFetchesManagement()
        {
            var (p, _, gw, _) = await Open((e, r) => e == Cc10Endpoints.GetCallerGuildIdentity ? (object)Identity(false) : Mgmt());
            Assert.AreEqual("No guild yet.", p.StatusTextForTests);
            Assert.IsFalse(gw.Calls.Contains(Cc10Endpoints.GetGuildHallManagement), "No invented guild id is ever queried.");
        }

        [Test]
        public async Task IdentityUnavailable_ShowsUnavailable_NotNoGuild()
        {
            var (p, _, _, _) = await Open((e, r) => new Cc10GuildIdentityResult { success = false, errorCode = Cc10Errors.AuthorityUnavailable });
            Assert.AreEqual(Cc10ViewModels.GuildLoadMessage(Cc10ViewModels.GuildLoad.Unavailable), p.StatusTextForTests);
            Assert.AreNotEqual("No guild yet.", p.StatusTextForTests);
        }

        [Test]
        public async Task ManagementReadRejected_ShowsUnavailable_NotAnEndlessLoading()
        {
            var (p, _, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCallerGuildIdentity
                ? (object)Identity(true)
                : new Cc10GuildManagementResult { success = false, errorCode = Cc10Errors.StorageUnavailable });
            Assert.AreEqual(Cc10ViewModels.GuildLoadMessage(Cc10ViewModels.GuildLoad.Unavailable), p.StatusTextForTests);
            Assert.AreNotEqual("Loading...", p.StatusTextForTests);
        }

        [Test]
        public async Task Offline_ShowsTheOfflineCopy()
        {
            var (p, _, _, _) = await Open((e, r) => new InvalidOperationException("offline"));
            Assert.AreEqual(Cc10Copy.Offline, p.StatusTextForTests);
        }

        [Test]
        public async Task EmptySections_SayNoneReported_NeverInventedRows()
        {
            var (p, _, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCallerGuildIdentity ? (object)Identity(true) : Mgmt());
            Assert.AreEqual(string.Empty, p.StatusTextForTests);
            foreach (string section in new[] { "Members", "Store", "Offices", "Positions", "Research", "Announcements" })
            {
                Assert.IsNotNull(p.RootForTests.Find("Scroll/Content/Empty_" + section), section + " shows an honest empty line.");
                Assert.IsNull(p.RootForTests.Find("Scroll/Content/Row_" + section + "_0"), section + " has no invented row.");
            }
        }

        [Test]
        public async Task OfflineAfterLoad_KeepsTheLastRealData_WithAStaleNote()
        {
            bool down = false;
            var (p, c, _, _) = await Open((e, r) => down ? new InvalidOperationException("offline")
                : e == Cc10Endpoints.GetCallerGuildIdentity ? (object)Identity(true)
                : Mgmt(new Cc10GuildManagementSnapshotDto { members = new[] { new Cc10GuildMemberDto { memberId = "m1", displayName = "Ari" } } }));
            Assert.IsNotNull(p.RootForTests.Find("Scroll/Content/Row_Members_0"));
            Assert.IsNull(p.RootForTests.Find("Scroll/Content/StaleNote"), "Live data carries no stale note.");

            down = true;
            await c.RefreshGuildHallManagementAsync();
            await Task.Delay(30);

            Assert.IsNotNull(p.RootForTests.Find("Scroll/Content/StaleNote"), "Offline data is labelled stale.");
            Assert.AreEqual(Cc10ViewModels.GuildStaleNote, p.RootForTests.Find("Scroll/Content/StaleNote").GetComponent<Text>().text);
            StringAssert.Contains("Ari", p.RootForTests.Find("Scroll/Content/Row_Members_0").GetComponent<Text>().text);
        }

        [Test]
        public async Task Reconnect_ReReadsTheServer_AndClearsTheStaleNote()
        {
            bool down = false;
            int mgmtCalls = 0;
            var (p, c, _, _) = await Open((e, r) =>
            {
                if (down) return new InvalidOperationException("offline");
                if (e == Cc10Endpoints.GetCallerGuildIdentity) return Identity(true);
                mgmtCalls++;
                return Mgmt(new Cc10GuildManagementSnapshotDto { members = new[] { new Cc10GuildMemberDto { memberId = "m1", displayName = "Ari" } } });
            });
            down = true;
            await c.RefreshGuildHallManagementAsync();
            await Task.Delay(30);
            Assert.IsNotNull(p.RootForTests.Find("Scroll/Content/StaleNote"));

            down = false;
            int before = mgmtCalls;
            await c.RefreshAsync(); // any successful server answer brings the connection back
            await c.RefreshGuildHallManagementAsync();
            await Task.Delay(120);

            Assert.Greater(mgmtCalls, before, "Reconnect re-reads management from the server.");
            Assert.IsNull(p.RootForTests.Find("Scroll/Content/StaleNote"));
        }

        [Test]
        public async Task SearchAndSettings_HaveNoEndpoint_SoTheyStayNotAvailable_NeverPlaceholderResults()
        {
            foreach (string section in Cc10ViewModels.Cc10GuildHallSection.Blocked)
            {
                Cc10SectionVm vm = Cc10ViewModels.BuildGuildHallSection(new Cc10FrontierClient(new Gateway { Handler = (e, r) => Identity(false) }), section);
                Assert.AreEqual("Opens later.", vm.Banner, section);
                Assert.AreEqual(0, vm.Rows.Count, section + ": no invented rows.");
            }
            await Task.CompletedTask;
        }

        [Test]
        public async Task Back_ClosesTheScreen_AndInvokesTheCallerOnce()
        {
            int backs = 0;
            var (p, _, _, _) = await Open((e, r) => Identity(false), () => backs++);
            p.RootForTests.Find("Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backs, "Back returns to the caller exactly once.");
            Assert.IsNull(p.RootForTests, "The screen's canvas (and its raycaster) is gone - nothing left to block input.");
        }
    }
}
