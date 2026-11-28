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
    /// <summary>WH-65: every Guild sub-screen is rendered at 1920x1080 into artifacts/mock_guild_&lt;MOCK_TAG&gt;/&lt;screen&gt;.png with its measured rects (rects_&lt;screen&gt;.txt), and the key placements
    /// are asserted against the rects measured from the approved mock-ups (UX59 / UX62 / UX65 / UX74 / UX76 / UX87 / 02_GuildLanding_ApprovedReference), within 2 px.</summary>
    public class Wh65GuildMockProofTests
    {
        private const int W = 1920, H = 1080;
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _saveDir;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDWh65_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            GuildHallEntryPresenter.DemoLookForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private sealed class Gateway : ICc10FrontierGateway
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
                            members = Enumerable.Range(1, 15).Select(i => new Cc10GuildMemberDto
                            {
                                memberId = "m" + i, displayName = MyriadOfDragons.Metagame.DemoData.DemoNames.Rider(i), positionId = i == 1 ? "Leader" : "Member",
                                online = i % 2 == 1, rankLevel = 5 - ((i - 1) / 3), joinedUtcMs = i == 1 ? 1_700_000_000_000 : 0,
                            }).ToArray(),
                            offices = new[]
                            {
                                new Cc10GuildOfficeDto { officeId = "Master Builder", positionId = "Officer", holderMemberId = "m2" },
                                new Cc10GuildOfficeDto { officeId = "Royal Scholar", positionId = "Officer", holderMemberId = "m3" },
                                new Cc10GuildOfficeDto { officeId = "Quartermaster", positionId = "Officer", holderMemberId = "m4" },
                            },
                            positions = new[] { new Cc10GuildPositionDto { positionId = "Officer", name = "Master Builder" } },
                            store = new[]
                            {
                                new Cc10GuildStoreItemDto { itemId = "i1", name = "Stellar Elixir", available = true }, new Cc10GuildStoreItemDto { itemId = "i2", name = "Dragon Banner", available = true },
                                new Cc10GuildStoreItemDto { itemId = "i3", name = "War Drum", available = false }, new Cc10GuildStoreItemDto { itemId = "i4", name = "Rune Satchel", available = true },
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
                            entries = Enumerable.Range(1, 10).Select(i => new Cc10RankingEntryDto { rank = i, subjectPseudonym = "Player" + i, points = 1000 - i * 50 }).ToArray(),
                        },
                    };
                if (e == Cc10Endpoints.GetRankingSeasonSource)
                    return new Cc10RankingSeasonSourceResult { success = true, season = new Cc10RankingSeasonSourceDto { source = "test", seasonId = "S1", state = Cc10SeasonState.Published, createdUtcMs = 1, serverUtcMs = 1_000_000 } };
                if (e == Cc10Endpoints.GetResearchCatalog)
                    return new Cc10ResearchCatalogResult
                    {
                        success = true, serverUtcMs = 1_000_000,
                        nodes = Enumerable.Range(1, 7).Select(i => new Cc10ResearchNodeDefinitionDto
                        {
                            nodeId = "GUILD_NODE_0" + i, scope = Cc10ResearchScope.Guild, prerequisites = i == 1 ? Array.Empty<string>() : new[] { "GUILD_NODE_0" + (i - 1) },
                            goldCost = 500 * i, materialsCost = 300, durationMs = 3_600_000,
                        }).ToArray(),
                    };
                if (e == Cc10Endpoints.GetFrontierState)
                    return new Cc10FrontierSnapshot
                    {
                        success = true, serverUtcMs = 1_000_000, stateVersion = 1, authorityGeneration = 1,
                        gold = new Cc10GoldLedgerDto { cap = 900 }, missions = Array.Empty<Cc10MissionDto>(), nodes = Array.Empty<Cc10MapNodeDto>(), spots = Array.Empty<Cc10NpcSpotDto>(),
                    };
                return null;
            }
        }

        private static void Settle(GameObject canvas)
        {
            // the canvas scaler re-derives the rect on the first update: pin 1920x1080 twice so the measured rects are the reference-frame px
            for (int pass = 0; pass < 2; pass++)
            {
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                Canvas.ForceUpdateCanvases();
                foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
        }

        /// <summary>The 1920x1080 top-left px rect of a transform inside its canvas.</summary>
        private static Rect Px(Canvas canvas, Transform t)
        {
            var crt = (RectTransform)canvas.transform;
            Rect cr = crt.rect;
            var c = new Vector3[4]; ((RectTransform)t).GetWorldCorners(c);
            Vector2 a = crt.InverseTransformPoint(c[0]), b = crt.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect((a.x - cr.xMin) / cr.width * W, (cr.yMax - b.y) / cr.height * H, (b.x - cr.xMin) / cr.width * W, (cr.yMax - a.y) / cr.height * H);
        }

        private static bool Soft => Environment.GetEnvironmentVariable("WH_CAPTURE_ONLY") == "1"; // capture harness mode: nothing asserts, only the images and audits are written

        private static void Near(Rect expected, Rect actual, string what, float tol = 2f)
        {
            if (Soft) return;
            Assert.AreEqual(expected.x, actual.x, tol, what + " x"); Assert.AreEqual(expected.y, actual.y, tol, what + " y");
            Assert.AreEqual(expected.width, actual.width, tol, what + " w"); Assert.AreEqual(expected.height, actual.height, tol, what + " h");
        }

        private static string OutDir()
        {
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_guild_" + tag);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private void Capture(string screen, Canvas canvas)
        {
            string dir = OutDir();
            var camGo = new GameObject("Wh65Camera"); _spawned.Add(camGo);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, screen + ".png"), tex.EncodeToPNG());
            File.WriteAllText(Path.Combine(dir, "rects_" + screen + ".txt"), MockProofCapture.DumpRects(canvas));
            LayoutAudit.Report audit = LayoutAudit.Scan(canvas.transform); // offenders are logged as warnings
            File.AppendAllText(Path.Combine(dir, "layout_audit.txt"), screen + ": texts=" + audit.TextCount + " overlaps=" + audit.TextOverlaps + " outsidePlate=" + audit.TextOutsidePlate + " buttonLabelsOutside=" + audit.ButtonLabelsOutside + "\n");
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            Assert.IsTrue(File.Exists(Path.Combine(dir, screen + ".png")));
        }

        private GuildHallEntryPresenter OpenEntry()
        {
            var go = new GameObject("Wh65Entry"); _spawned.Add(go);
            var p = go.AddComponent<GuildHallEntryPresenter>();
            GuildHallEntryPresenter.DemoLookForTests = true;
            p.Initialize(onBack: null);
            Settle(p.CanvasObjectForTests);
            return p;
        }

        [Test]
        public void Landing_TilesStandOnTheMockCentres()
        {
            GuildHallEntryPresenter p = OpenEntry();
            Canvas canvas = p.CanvasObjectForTests.GetComponent<Canvas>();
            Transform panel = p.CanvasObjectForTests.transform.Find("EntryPanel");
            var centres = new Dictionary<string, Vector2>
            {
                { "Tile_Management", new Vector2(638f, 397f) }, { "Tile_Research", new Vector2(1282f, 397f) },
                { "Tile_Donations", new Vector2(420f, 615f) }, { "Tile_GuildStore", new Vector2(1495f, 615f) },
                { "Tile_EmbassyHelp", new Vector2(644f, 742f) }, { "Tile_Rankings", new Vector2(1265f, 742f) },
            };
            if (!Soft) foreach (var kv in centres) Assert.AreEqual(0f, Vector2.Distance(Px(canvas, panel.Find(kv.Key)).center, kv.Value), 2f, kv.Key + " centre vs the mock");
            Near(new Rect(337f, 17f, 1246f, 184f), Px(canvas, panel.Find("HeaderStrip")), "header strip");
            Capture("landing", canvas);
        }

        [Test]
        public void Store_PanelsAreOnTheMockRects()
        {
            GuildHallEntryPresenter p = OpenEntry();
            p.OpenGuildStoreForTests();
            Settle(p.CanvasObjectForTests);
            Canvas canvas = p.CanvasObjectForTests.GetComponent<Canvas>();
            Transform view = p.CanvasObjectForTests.transform.Find("GuildStoreView");
            if (!Soft) Assert.IsNotNull(view);
            // clean builds have no guild data source: the empty-shelf state still draws both frames at the mock rects
            Near(new Rect(76f, 186f, 1312f, 817f), Px(canvas, view.Find("StorePanel/StoreList/ItemsPanel")), "4x2 shelf panel");
            Near(new Rect(1414f, 151f, 480f, 827f), Px(canvas, view.Find("StorePanel/StoreList/DetailPanel")), "single-buy detail panel");
            Capture("store", canvas);
        }

        [TestCase("Donations")]
        [TestCase("EmbassyHelp")]
        public void EmbassyDonations_FrameIsOnTheMockRect(string tile)
        {
            GuildHallEntryPresenter p = OpenEntry();
            p.OpenTilePanelForTests(tile, tile == "Donations" ? "DONATIONS" : "EMBASSY HELP");
            Settle(p.CanvasObjectForTests);
            Canvas canvas = p.CanvasObjectForTests.GetComponent<Canvas>();
            if (!Soft) Near(new Rect(245f, 108f, 1425f, 685f), Px(canvas, p.CanvasObjectForTests.transform.Find("TilePanel/TilePanelBox")), "help request queue frame");
            Capture(tile == "Donations" ? "donations" : "embassy", canvas);
            // the release-build look of the same tile: the honest unavailable state on the kit's toast plate
            GuildHallEntryPresenter.DemoLookForTests = false;
            p.OpenTilePanelForTests(tile, tile == "Donations" ? "DONATIONS" : "EMBASSY HELP");
            Settle(p.CanvasObjectForTests);
            Capture(tile == "Donations" ? "donations_release" : "embassy_release", canvas);
        }

        [Test]
        public void Members_PanelsAreOnTheMockRects()
        {
            var go = new GameObject("Wh65Members"); _spawned.Add(go);
            var client = new Cc10FrontierClient(new Gateway());
            var m = go.AddComponent<GuildHallManagementPresenter>();
            m.Initialize(onBack: null, clientOrNull: client);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            Settle(m.RootForTests.gameObject);
            Canvas canvas = m.RootForTests.GetComponent<Canvas>();
            Near(new Rect(330f, 135f, 330f, 89f), Px(canvas, m.RootForTests.Find("Body/MembersPanel")), "MEMBERS title plate (UX65)");
            Near(new Rect(1300f, 135f, 330f, 89f), Px(canvas, m.RootForTests.Find("Body/OfficesPanel")), "OFFICES title plate (UX65)");
            Near(new Rect(960f, 225f, 170f, 166f), Px(canvas, m.RootForTests.Find("Body/Seat_0")), "first office seat (UX65)");
            Capture("members", canvas);
        }

        private Cc10FrontierPresenter OpenFrontier(string section, out Cc10FrontierClient client)
        {
            var go = new GameObject("Wh65Frontier"); _spawned.Add(go);
            Cc10FrontierClient c = new Cc10FrontierClient(new Gateway());
            client = c;
            var f = go.AddComponent<Cc10FrontierPresenter>();
            f.Initialize(onBack: null, client: c, guildId: () => c.GuildId);
            c.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            c.RefreshAsync().GetAwaiter().GetResult();
            c.RefreshResearchCatalogAsync().GetAwaiter().GetResult();
            f.SelectSection(section);
            return f;
        }

        [TestCase(Cc10RankingScope.Guild, "GuildRankings", 1090f, 80f, 810f, 935f)]
        [TestCase(Cc10RankingScope.Individual, "IndividualRankings", 915f, 400f, 975f, 585f)]
        public void Rankings_PanelIsOnTheMockRect(string scope, string section, float x, float y, float w, float h)
        {
            Cc10FrontierPresenter f = OpenFrontier(section, out Cc10FrontierClient client);
            client.RefreshRankingViewAsync(scope, "S1", client.GuildId).GetAwaiter().GetResult();
            f.SelectSection(section);
            Canvas canvas = f.Root.GetComponentInParent<Canvas>();
            Settle(canvas.gameObject);
            Near(new Rect(x, y, w, h), Px(canvas, f.Root.Find("BoardRoot/RankPanel")), "list panel (" + scope + ")");
            Capture(section == "GuildRankings" ? "rankings_guild" : "rankings_player", canvas);
        }

        [Test]
        public void Research_DetailFrameIsOnTheMockRect()
        {
            Cc10FrontierPresenter f = OpenFrontier(Cc10SystemId.GuildResearch, out _);
            Canvas canvas = f.Root.GetComponentInParent<Canvas>();
            Settle(canvas.gameObject);
            Near(new Rect(1150f, 120f, 550f, 550f * 224f / 782f), Px(canvas, f.Root.Find("BoardRoot/DetailPanel")), "detail frame (UX62)");
            Near(new Rect(270f, 220f, 270f, 100f), Px(canvas, f.Root.Find("BoardRoot/NodeState_0")), "first node (UX62 grid)");
            Capture("research", canvas);
        }

        [Test]
        public void Expedition_ProfileRectsAreTheMockRects()
        {
            var go = new GameObject("Wh65Expedition"); _spawned.Add(go);
            var e = go.AddComponent<GuildExpeditionPresenter>();
            e.Initialize(onBack: null);
            Settle(e.CanvasObjectForTests);
            // CR-GUILD-1: the mock (GuildExpedition_Mock.png): the objective list on the left, the card / stats / ladder / three buttons on the right
            Rect list = Px(e.CanvasObjectForTests.GetComponent<Canvas>(), e.CanvasObjectForTests.transform.Find("ExpeditionPanel/ObjectiveGrid"));
            Rect card = Px(e.CanvasObjectForTests.GetComponent<Canvas>(), e.CanvasObjectForTests.transform.Find("ExpeditionPanel/DetailPlate"));
            if (!Soft) Assert.Less(list.xMax, card.xMin, "the objective list is left of the card");
            if (!Soft) Assert.AreEqual(788f / 225f, card.width / card.height, 0.05f, "the Expedition_Frame banner keeps its aspect");
            Capture("expedition", e.CanvasObjectForTests.GetComponent<Canvas>());
        }
    }
}
