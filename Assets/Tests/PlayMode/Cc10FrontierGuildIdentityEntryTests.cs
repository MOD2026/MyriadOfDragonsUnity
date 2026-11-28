using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Consumes WH 0e34c53b (BE ec4b49b3's GetCallerGuildIdentity). Proves the real Empire ->
    /// Frontier entry flow (EmpirePresenter.OpenCc10Frontier/OpenCc10FrontierForTests, the same seam
    /// the real Chip_Frontier tap calls) now refreshes guild identity before the shell is usable, and
    /// that the returned guildId - and ONLY that guildId, never an invented one - reaches the existing
    /// Guild Territory/Guild Research rows. hasGuild=false is asserted as a valid, non-error, real
    /// no-guild state, not a failure this test should treat as broken.</summary>
    public sealed class Cc10FrontierGuildIdentityEntryTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<string> Calls = new List<string>();

            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
                Calls.Add(endpoint);
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                return Task.FromResult((T)r);
            }
        }

        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCc10GuildIdentity_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot
        { success = true, stateVersion = 1, serverUtcMs = 1_000_000, disabledSystems = Array.Empty<string>() };

        [UnityTest]
        public IEnumerator HasGuildTrue_GuildIdReachesGuildTerritoryAndGuildResearch_ThroughTheRealEntryFlow()
        {
            _host = new GameObject("Cc10GuildIdentityHost_Has");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            var gw = new Gateway
            {
                Handler = (e, r) =>
                {
                    if (e == Cc10Endpoints.GetFrontierState) return Snap();
                    if (e == Cc10Endpoints.GetCallerGuildIdentity)
                        return new Cc10GuildIdentityResult { success = true, serverUtcMs = 1_000_000, hasGuild = true, guildId = "guild-real-1" };
                    if (e == Cc10Endpoints.GetGuildState) return new Cc10GuildSnapshot { success = true, territories = Array.Empty<Cc10TerritoryDto>() };
                    return new Cc10CommandResult { success = true, stateVersion = 2 };
                },
            };
            var client = new Cc10FrontierClient(gw);
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierForTests(client);
            Assert.AreEqual(Cc10GuildIdentityRefresh.NotAttempted, client.LastGuildIdentityRefresh,
                "Setup: identity has not been refreshed yet at construction time.");

            bool refreshed = false;
            Task refreshTask = client.RefreshGuildIdentityAsync().ContinueWith(t => refreshed = true);
            while (!refreshed) yield return null;
            bool stateLoaded = false;
            client.RefreshAsync().ContinueWith(t => stateLoaded = true);
            while (!stateLoaded) yield return null;

            Assert.AreEqual(Cc10GuildIdentityRefresh.Accepted, client.LastGuildIdentityRefresh);
            Assert.IsTrue(client.GuildIdentity.hasGuild);
            Assert.AreEqual("guild-real-1", client.GuildId,
                "The guildId came straight from the server's own GetCallerGuildIdentity response - never invented client-side.");

            frontier.SelectSection(Cc10SystemId.GuildTerritory);
            Assert.IsTrue(gw.Calls.Contains(Cc10Endpoints.GetCallerGuildIdentity));

            frontier.SelectSection(Cc10SystemId.GuildResearch);
            frontier.Root.Find("Scroll/Content/Row_Territory/Action").GetComponent<Button>().onClick.Invoke();
            Button start = frontier.Root.Find("Scroll/Content/Row_GUILD_TERRITORY_01/Action")?.GetComponent<Button>();
            Assert.IsNotNull(start, "Guild Research still renders its real catalog row, one domain drill-in away from the hub.");
            Assert.IsTrue(start.interactable, "A real guildId is now present - Guild Research's Start action is no longer disabled for lack of identity.");
        }

        [UnityTest]
        public IEnumerator HasGuildFalse_IsAValidNoGuildState_GuildResearchStaysReadOnly_NoInventedMembership()
        {
            _host = new GameObject("Cc10GuildIdentityHost_None");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            var gw = new Gateway
            {
                Handler = (e, r) =>
                {
                    if (e == Cc10Endpoints.GetFrontierState) return Snap();
                    if (e == Cc10Endpoints.GetCallerGuildIdentity)
                        return new Cc10GuildIdentityResult { success = true, serverUtcMs = 1_000_000, hasGuild = false, guildId = null };
                    return new Cc10CommandResult { success = true, stateVersion = 2 };
                },
            };
            var client = new Cc10FrontierClient(gw);
            Cc10FrontierPresenter frontier = empire.OpenCc10FrontierForTests(client);

            bool refreshed = false;
            client.RefreshGuildIdentityAsync().ContinueWith(t => refreshed = true);
            while (!refreshed) yield return null;
            bool stateLoaded = false;
            client.RefreshAsync().ContinueWith(t => stateLoaded = true);
            while (!stateLoaded) yield return null;

            Assert.AreEqual(Cc10GuildIdentityRefresh.Accepted, client.LastGuildIdentityRefresh,
                "hasGuild=false with success=true is a valid, ACCEPTED answer - not a failure.");
            Assert.IsFalse(client.GuildIdentity.hasGuild);
            Assert.IsNull(client.GuildId, "No guild is real too - this layer must not invent a membership.");

            frontier.SelectSection(Cc10SystemId.GuildResearch);
            frontier.Root.Find("Scroll/Content/Row_Territory/Action").GetComponent<Button>().onClick.Invoke();
            Button start = frontier.Root.Find("Scroll/Content/Row_GUILD_TERRITORY_01/Action")?.GetComponent<Button>();
            Assert.IsNotNull(start);
            Assert.IsFalse(start.interactable, "No real guild - Guild Research's Start action stays disabled, same guard as before this change.");

            frontier.SelectSection(Cc10SystemId.GuildTerritory);
            Assert.IsFalse(gw.Calls.Contains(Cc10Endpoints.GetGuildState),
                "No guildId - the per-guild ledger query is never fired, exactly like before this change; GuildTerritory stays read-only.");
        }

        [UnityTest]
        public IEnumerator FailedIdentityRefresh_FailsClosed_NeverServesAStalePreviousGuildId()
        {
            _host = new GameObject("Cc10GuildIdentityHost_Fail");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);

            bool first = true;
            var gw = new Gateway
            {
                Handler = (e, r) =>
                {
                    if (e == Cc10Endpoints.GetFrontierState) return Snap();
                    if (e == Cc10Endpoints.GetCallerGuildIdentity)
                    {
                        if (first)
                        {
                            first = false;
                            return new Cc10GuildIdentityResult { success = true, serverUtcMs = 1_000_000, hasGuild = true, guildId = "guild-real-1" };
                        }
                        return new Cc10GuildIdentityResult { success = false, errorCode = Cc10Errors.AuthorityUnavailable };
                    }
                    return new Cc10CommandResult { success = true, stateVersion = 2 };
                },
            };
            var client = new Cc10FrontierClient(gw);
            empire.OpenCc10FrontierForTests(client);

            bool refreshed = false;
            client.RefreshGuildIdentityAsync().ContinueWith(t => refreshed = true);
            while (!refreshed) yield return null;
            Assert.AreEqual("guild-real-1", client.GuildId, "Setup: a real guildId is held after the first Accepted refresh.");

            refreshed = false;
            client.RefreshGuildIdentityAsync().ContinueWith(t => refreshed = true);
            while (!refreshed) yield return null;

            Assert.AreEqual(Cc10GuildIdentityRefresh.AuthorityUnavailable, client.LastGuildIdentityRefresh);
            Assert.IsNull(client.GuildId, "A failed refresh must clear the previous guildId, never keep serving a stale one.");
            Assert.IsNull(client.GuildIdentity);
        }
    }
}
