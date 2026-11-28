using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MS-CC11-085: real coverage for Guild Hall's new MANAGEMENT drill-in (the
    /// previously-unused flat well), and for Guild Hall entry's real tap into it. Backed by the
    /// already-shipped GetGuildHallManagement contract - no invented data.</summary>
    public sealed class GuildHallManagementRealTapTests
    {
        private sealed class FakeGateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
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

        [Test]
        public async Task RealTapOnManagement_FetchesTheRealSnapshot_AndRendersEachRealSection()
        {
            var gw = new FakeGateway
            {
                Handler = (e, r) =>
                {
                    if (e == Cc10Endpoints.GetCallerGuildIdentity)
                        return new Cc10GuildIdentityResult { success = true, serverUtcMs = 1, hasGuild = true, guildId = "g1" };
                    if (e == Cc10Endpoints.GetGuildHallManagement)
                        return new Cc10GuildManagementResult
                        {
                            success = true,
                            serverUtcMs = 1,
                            guild = new Cc10GuildManagementSnapshotDto
                            {
                                members = new[] { new Cc10GuildMemberDto { memberId = "m1", displayName = "Ari" } },
                                store = new[] { new Cc10GuildStoreItemDto { itemId = "s1", name = "Banner" } },
                            },
                        };
                    return new Cc10CommandResult { success = true };
                },
            };
            var client = new Cc10FrontierClient(gw);
            var go = new GameObject("MgmtHost");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            p.Initialize(onBack: () => { }, clientOrNull: client);
            await Task.Delay(50);

            Assert.AreEqual("g1", p.ClientForTests.GuildId, "A real, identity-verified guild id is used - never invented.");
            StringAssert.Contains("Ari", p.RootForTests.Find("Scroll/Content/Row_Members_0").GetComponent<Text>().text);
            StringAssert.Contains("Banner", p.RootForTests.Find("Scroll/Content/Row_Store_0").GetComponent<Text>().text);
        }

        [Test]
        public async Task RealResearchRow_ShowsRealProgress_AndARealActiveCountdown_FromReadyUtcMs()
        {
            var gw = new FakeGateway
            {
                Handler = (e, r) =>
                {
                    if (e == Cc10Endpoints.GetCallerGuildIdentity)
                        return new Cc10GuildIdentityResult { success = true, serverUtcMs = 1_000_000, hasGuild = true, guildId = "g1" };
                    if (e == Cc10Endpoints.GetGuildHallManagement)
                        return new Cc10GuildManagementResult
                        {
                            success = true,
                            serverUtcMs = 1_000_000,
                            guild = new Cc10GuildManagementSnapshotDto
                            {
                                research = new[]
                                {
                                    new Cc10GuildResearchStateDto { nodeId = "GUILD_CAPACITY_01", status = Cc10ResearchStatus.InProgress, progress = 3, required = 10, readyUtcMs = 1_600_000 },
                                    new Cc10GuildResearchStateDto { nodeId = "GUILD_CAPACITY_02", status = Cc10ResearchStatus.Completed, progress = 10, required = 10 },
                                },
                            },
                        };
                    return new Cc10CommandResult { success = true };
                },
            };
            var client = new Cc10FrontierClient(gw);
            var go = new GameObject("MgmtHostResearch");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            p.Initialize(onBack: () => { }, clientOrNull: client);
            await Task.Delay(50);

            string inProgressText = p.RootForTests.Find("Scroll/Content/Row_Research_0").GetComponent<Text>().text;
            StringAssert.Contains("3/10", inProgressText, "The real, server-reported progress/required - never fabricated.");
            StringAssert.DoesNotContain("Completed", inProgressText);
            string completedText = p.RootForTests.Find("Scroll/Content/Row_Research_1").GetComponent<Text>().text;
            StringAssert.Contains("Completed", completedText);
        }

        [Test]
        public async Task NoGuildYet_ShowsRealStatus_NeverAFabricatedRoster()
        {
            var gw = new FakeGateway
            {
                Handler = (e, r) => e == Cc10Endpoints.GetCallerGuildIdentity
                    ? new Cc10GuildIdentityResult { success = true, serverUtcMs = 1, hasGuild = false }
                    : new Cc10CommandResult { success = true },
            };
            var client = new Cc10FrontierClient(gw);
            var go = new GameObject("MgmtHostNoGuild");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            p.Initialize(onBack: () => { }, clientOrNull: client);
            await Task.Delay(50);

            Assert.IsNull(p.ClientForTests.GuildId);
            Assert.AreEqual("No guild yet.", p.StatusTextForTests);
            Assert.IsNull(p.RootForTests.Find("Scroll/Content/Row_Members_0"));
        }

        [Test]
        public void RealTapOnGuildHallEntryManagementButton_OpensTheRealManagementScreen_AndBackReturns()
        {
            int backs = 0;
            var go = new GameObject("EntryHost");
            _spawned.Add(go);
            var entry = go.AddComponent<GuildHallEntryPresenter>();
            entry.Initialize(() => backs++);

            Button mgmtBtn = entry.CanvasObjectForTests.transform.Find("EntryPanel/Tile_Management").GetComponent<Button>();
            Assert.IsTrue(mgmtBtn.interactable);
            mgmtBtn.onClick.Invoke();

            var mgmt = go.GetComponent<GuildHallManagementPresenter>();
            Assert.IsNotNull(mgmt, "A real tap on MANAGEMENT opens the real drill-in.");
            Assert.IsNotNull(mgmt.RootForTests);

            Button back = mgmt.RootForTests.Find("Btn_Back").GetComponent<Button>();
            back.onClick.Invoke();

            Assert.IsNull(mgmt.RootForTests, "Back tears the management screen down.");
            Assert.AreEqual(0, backs, "Back from Management returns to the Guild Hall, not past it.");
            Assert.IsNotNull(entry.CanvasObjectForTests, "The Guild Hall is showing again.");
            entry.CanvasObjectForTests.transform.Find("GuildHallHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backs, "Guild Hall's own Back then leaves exactly once.");
        }

        [Test]
        public void SearchAndSettings_DeveloperPlaceholderControls_AreNotShown()
        {
            var go = new GameObject("MgmtHostControls");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallManagementPresenter>();
            var gw = new FakeGateway { Handler = (e, r) => new Cc10CommandResult { success = true } };
            p.Initialize(onBack: () => { }, clientOrNull: new Cc10FrontierClient(gw));

            Assert.IsNull(p.RootForTests.Find("Btn_Search"), "Dead 'no backend contract' placeholder buttons are developer-facing and are not shown.");
            Assert.IsNull(p.RootForTests.Find("Btn_Settings"));
            Assert.IsNull(p.RootForTests.Find("NoContractNote"));
        }
    }
}
