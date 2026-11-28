using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-62: the five Guild kits (GuildMembers3DV1, GuildDonationsEmbassy3DV1, GuildRankings3DV1, GuildStore3DV1, GuildResearchExpedition3DV1). Per sub-screen:
    /// LayoutAudit is clean (no overlapping texts, no text outside its plate, no button label outside its button) and every visible sprite of the screen comes from the ONE kit
    /// of that screen (no 2D + 3D mix); offenders are printed with their paths.</summary>
    public class Wh62GuildKitsLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDWh62_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static void Settle(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private static string PathOf(Transform t, Transform root)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static void AssertClean(LayoutAudit.Report r, string what)
        {
            Assert.AreEqual(0, r.TextOverlaps, what + ": overlapping texts");
            Assert.AreEqual(0, r.TextOutsidePlate, what + ": text outside its plate");
            Assert.AreEqual(0, r.ButtonLabelsOutside, what + ": button label outside its button");
        }

        /// <summary>Every visible sprite under <paramref name="root"/> (except the named exclusions: shared Back, backdrops) is a piece of <paramref name="kit"/>.</summary>
        private static void AssertOnlyKit(Transform root, string kit, string what, params string[] skip)
        {
            var offenders = new List<string>();
            int pieces = 0;
            foreach (Image img in root.GetComponentsInChildren<Image>(false))
            {
                if (img.sprite == null || !img.enabled || img.color.a <= 0.01f) continue;
                bool skipped = false;
                for (Transform t = img.transform; t != null && t != root.parent; t = t.parent)
                    foreach (string sk in skip) if (t.name.Contains(sk)) skipped = true;
                if (skipped) continue;
                if (Resources.Load<Sprite>("UI/" + kit + "/pieces/" + img.sprite.name) != null) pieces++;
                else offenders.Add(PathOf(img.transform, root) + " [" + img.sprite.name + "]");
            }
            Assert.Greater(pieces, 0, what + ": no " + kit + " piece is drawn");
            CollectionAssert.IsEmpty(offenders, what + ": sprites that are not " + kit + " pieces: " + string.Join(", ", offenders));
        }


        /// <summary>An in-memory Guild / ranking / research data source (the demo gateway is compiled only in demo builds).</summary>
        internal sealed class Wh62Gateway : ICc10FrontierGateway
        {
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                object r = Answer(endpoint);
                if (r == null) throw new InvalidOperationException("unexpected endpoint " + endpoint);
                return Task.FromResult((T)r);
            }

            private static object Answer(string e)
            {
                if (e == Cc10Endpoints.GetCallerGuildIdentity) return new Cc10GuildIdentityResult { success = true, hasGuild = true, guildId = "g1" };
                if (e == Cc10Endpoints.GetGuildHallManagement)
                    return new Cc10GuildManagementResult
                    {
                        success = true,
                        guild = new Cc10GuildManagementSnapshotDto
                        {
                            members = new[]
                            {
                                new Cc10GuildMemberDto { memberId = "m1", displayName = "Ada", positionId = "Leader", online = true, rankLevel = 5, joinedUtcMs = 1_700_000_000_000 },
                                new Cc10GuildMemberDto { memberId = "m2", displayName = "Bram", positionId = "Officer", online = false, rankLevel = 4 },
                                new Cc10GuildMemberDto { memberId = "m3", displayName = "Cyra", positionId = "Member", online = true, rankLevel = 2 },
                                new Cc10GuildMemberDto { memberId = "m4", displayName = "Dov", positionId = "Member", online = false, rankLevel = 1 },
                            },
                            offices = new[] { new Cc10GuildOfficeDto { officeId = "Master Builder", positionId = "Officer", holderMemberId = "m2" } },
                            positions = new[] { new Cc10GuildPositionDto { positionId = "Officer", name = "Master Builder" } },
                            store = new[]
                            {
                                new Cc10GuildStoreItemDto { itemId = "i1", name = "Stellar Elixir", available = true },
                                new Cc10GuildStoreItemDto { itemId = "i2", name = "Dragon Banner", available = true },
                                new Cc10GuildStoreItemDto { itemId = "i3", name = "War Drum", available = false },
                                new Cc10GuildStoreItemDto { itemId = "i4", name = "Rune Satchel", available = true },
                                new Cc10GuildStoreItemDto { itemId = "i5", name = "Iron Crest", available = false },
                            },
                            memberCap = 30, r4Slots = 3, r4Used = 1,
                        },
                    };
                if (e == Cc10Endpoints.GetRankingView)
                    return new Cc10RankingResult
                    {
                        success = true,
                        view = new Cc10RankingViewDto
                        {
                            seasonId = "S1", state = Cc10SeasonState.Published,
                            entries = new[]
                            {
                                new Cc10RankingEntryDto { rank = 1, subjectPseudonym = "Ada", points = 900 }, new Cc10RankingEntryDto { rank = 2, subjectPseudonym = "Bram", points = 800 },
                                new Cc10RankingEntryDto { rank = 3, subjectPseudonym = "Cyra", points = 700 }, new Cc10RankingEntryDto { rank = 4, subjectPseudonym = "Dov", points = 600 },
                                new Cc10RankingEntryDto { rank = 5, subjectPseudonym = "Eli", points = 500 }, new Cc10RankingEntryDto { rank = 6, subjectPseudonym = "Fay", points = 400 },
                            },
                        },
                    };
                if (e == Cc10Endpoints.GetRankingSeasonSource)
                    return new Cc10RankingSeasonSourceResult
                    {
                        success = true,
                        season = new Cc10RankingSeasonSourceDto { source = "test", seasonId = "S1", state = Cc10SeasonState.Published, createdUtcMs = 1, serverUtcMs = 1_000_000 },
                    };
                if (e == Cc10Endpoints.GetResearchCatalog)
                    return new Cc10ResearchCatalogResult
                    {
                        success = true, serverUtcMs = 1_000_000,
                        nodes = new[]
                        {
                            new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_TERRITORY_01", scope = Cc10ResearchScope.Guild, prerequisites = Array.Empty<string>(), goldCost = 500, materialsCost = 300, durationMs = 3_600_000 },
                            new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_RESEARCH_01", scope = Cc10ResearchScope.Guild, prerequisites = new[] { "GUILD_TERRITORY_01" }, goldCost = 700, materialsCost = 400, durationMs = 7_200_000 },
                            new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_CHRONICLE_01", scope = Cc10ResearchScope.Guild, prerequisites = new[] { "GUILD_RESEARCH_01" }, goldCost = 900, materialsCost = 500, durationMs = 10_800_000 },
                        },
                    };
                if (e == Cc10Endpoints.GetFrontierState)
                    return new Cc10FrontierSnapshot
                    {
                        success = true, serverUtcMs = 1_000_000, stateVersion = 1, authorityGeneration = 1,
                        gold = new Cc10GoldLedgerDto { cap = 900 }, missions = Array.Empty<Cc10MissionDto>(),
                        nodes = Array.Empty<Cc10MapNodeDto>(), spots = Array.Empty<Cc10NpcSpotDto>(),
                    };
                return null;
            }
        }

        private GuildHallEntryPresenter OpenEntry()
        {
            var go = new GameObject("Wh62Entry");
            _spawned.Add(go);
            var p = go.AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: null);
            Settle(p.CanvasObjectForTests);
            return p;
        }

        [Test]
        public void GuildStore_IsOneKit_AndAuditsClean()
        {
            GuildHallEntryPresenter p = OpenEntry();
            p.OpenGuildStoreForTests();
            Settle(p.CanvasObjectForTests);
            Transform view = p.CanvasObjectForTests.transform.Find("GuildStoreView");
            Assert.IsNotNull(view, "the store view is built");
            AssertClean(LayoutAudit.Scan(view), "Guild Store");
            AssertOnlyKit(view, Guild3D.Store, "Guild Store", "Btn_StoreBack");
        }

        [TestCase("Donations")]
        [TestCase("EmbassyHelp")]
        [TestCase("Info")]
        public void DonationsEmbassyModals_AreOneKit_AndAuditClean(string tile)
        {
            GuildHallEntryPresenter p = OpenEntry();
            p.OpenTilePanelForTests(tile, tile.ToUpperInvariant());
            Settle(p.CanvasObjectForTests);
            Transform modal = p.CanvasObjectForTests.transform.Find("TilePanel");
            Assert.IsNotNull(modal, "the " + tile + " modal is built");
            AssertClean(LayoutAudit.Scan(modal), tile);
            AssertOnlyKit(modal, Guild3D.DonationsEmbassy, tile);
        }

        private GuildHallManagementPresenter OpenManagement(bool withData)
        {
            var go = new GameObject("Wh62Management");
            _spawned.Add(go);
            var client = new Cc10FrontierClient(new Wh62Gateway());
            var m = go.AddComponent<GuildHallManagementPresenter>();
            m.Initialize(onBack: null, clientOrNull: client);
            if (withData)
            {
                client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
                client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            }
            Settle(m.RootForTests.gameObject);
            return m;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MembersAndOffices_AreOneKit_AndAuditClean(bool withData)
        {
            GuildHallManagementPresenter m = OpenManagement(withData);
            Transform root = m.RootForTests;
            string what = "Members / Offices (data " + withData + ")";
            AssertClean(LayoutAudit.Scan(root), what);
            AssertOnlyKit(root, Guild3D.Members, what, "Btn_Back", "Backdrop");
            if (withData)
            {
                m.ShowRankAuthorityForTests();
                Settle(m.RootForTests.gameObject);
                Transform overlay = m.RootForTests.Find("RankAuthority");
                Assert.IsNotNull(overlay);
                AssertClean(LayoutAudit.Scan(overlay), "Rank authority");
                AssertOnlyKit(overlay, Guild3D.Members, "Rank authority");
            }
        }

        private Cc10FrontierPresenter OpenFrontier(string section, out Cc10FrontierClient client)
        {
            var go = new GameObject("Wh62Frontier");
            _spawned.Add(go);
            Cc10FrontierClient c = new Cc10FrontierClient(new Wh62Gateway());
            client = c;
            var f = go.AddComponent<Cc10FrontierPresenter>();
            f.Initialize(onBack: null, client: c, guildId: () => c.GuildId);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshAsync().GetAwaiter().GetResult();
            client.RefreshResearchCatalogAsync().GetAwaiter().GetResult();
            f.SelectSection(section);
            return f;
        }

        [TestCase(Cc10RankingScope.Guild, "GuildRankings")]
        [TestCase(Cc10RankingScope.Individual, "IndividualRankings")]
        public void Rankings_AreOneKit_AndAuditClean(string scope, string section)
        {
            Cc10FrontierPresenter f = OpenFrontier(section, out Cc10FrontierClient client);
            client.RefreshRankingViewAsync(scope, "S1", client.GuildId).GetAwaiter().GetResult();
            f.SelectSection(section);
            Settle(f.Root.GetComponentInParent<Canvas>().gameObject);
            Transform board = f.Root.Find("BoardRoot");
            Assert.IsNotNull(board, "the ranking board is drawn on the board root");
            Assert.Greater(board.childCount, 3, "the ranking kit pieces are built");
            AssertClean(LayoutAudit.Scan(board), "Rankings " + scope);
            AssertOnlyKit(board, Guild3D.Rankings, "Rankings " + scope);
        }

        [Test]
        public void GuildResearch_IsOneKit_AndAuditsClean()
        {
            Cc10FrontierPresenter f = OpenFrontier(Cc10SystemId.GuildResearch, out Cc10FrontierClient client);
            Settle(f.Root.GetComponentInParent<Canvas>().gameObject);
            Transform board = f.Root.Find("BoardRoot");
            Assert.IsNotNull(board, "the research board is drawn on the board root");
            Assert.IsNotNull(board.Find("DetailPanel"), "the research detail frame is built");
            AssertClean(LayoutAudit.Scan(board), "Guild Research");
            AssertOnlyKit(board, Guild3D.ResearchExpedition, "Guild Research");
        }

        [Test]
        public void GuildExpedition_IsOneKit_AndAuditsClean()
        {
            var go = new GameObject("Wh62Expedition");
            _spawned.Add(go);
            var e = go.AddComponent<GuildExpeditionPresenter>();
            e.Initialize(onBack: null);
            Settle(e.CanvasObjectForTests);
            Transform canvas = e.CanvasObjectForTests.transform;
            AssertClean(LayoutAudit.Scan(canvas), "Guild Expedition");
            AssertOnlyKit(canvas, Guild3D.ResearchExpedition, "Guild Expedition", "Btn_Back", "Background", "Atmosphere");
        }
    }
}
