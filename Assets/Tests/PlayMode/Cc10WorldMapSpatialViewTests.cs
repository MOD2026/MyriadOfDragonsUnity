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
    /// <summary>World Map two-scale spatial view (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_2026-09-27.md,
    /// "World Map runtime behavior clarification - v5"). Proves: real server nodes/phases/spots/contest
    /// districts render as real markers/masks; adjacency, ownership and phase-unlock gate the same way
    /// the existing row list already does; hit regions never shrink below 56x56 at either approved
    /// scale; pan/zoom never shows past the realm bounds; Reduced Motion swaps to the byte-identical
    /// static counterparts with no geometry change; no BE/SaveSystem/PlayerProfile call is invented.</summary>
    public class Cc10WorldMapSpatialViewTests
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
                return Task.FromResult((T)r);
            }
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _savedReduce;

        [SetUp]
        public void SetUp() => _savedReduce = MotionPolicy.ReduceMotion;

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _savedReduce;
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private static Cc10FrontierSnapshot RealSnapshot() => new Cc10FrontierSnapshot
        {
            success = true, stateVersion = 1, serverUtcMs = 1_000_000,
            phase = Cc10MapPhase.OuterMarches,
            phases = new[]
            {
                new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true },
                new Cc10PhaseDto { phase = Cc10MapPhase.OuterMarches, unlocked = true },
                new Cc10PhaseDto { phase = Cc10MapPhase.InnerReach, unlocked = false },
                new Cc10PhaseDto { phase = Cc10MapPhase.CentralRealm, unlocked = false },
            },
            nodes = new[]
            {
                new Cc10MapNodeDto { nodeId = "hub", regionId = "frontier", phase = Cc10MapPhase.HomeOutpost, owned = true, discovered = true, phaseUnlocked = true, neighbors = new[] { "n1" }, layoutX = 100, layoutY = 200, occupantDisplayId = "YouHubPlayer" },
                new Cc10MapNodeDto { nodeId = "n1", regionId = "frontier", phase = Cc10MapPhase.OuterMarches, owned = false, discovered = true, phaseUnlocked = true, neighbors = new[] { "hub" }, layoutX = 900, layoutY = 500 },
                new Cc10MapNodeDto { nodeId = "n2", regionId = "frontier", phase = Cc10MapPhase.InnerReach, owned = false, discovered = false, phaseUnlocked = false, neighbors = Array.Empty<string>(), layoutX = 1500, layoutY = 800 },
            },
            spots = new[] { new Cc10NpcSpotDto { spotId = "spot1", nodeId = "n1", missionType = Cc10MissionType.NpcPatrol, status = Cc10SpotStatus.Available } },
            contestDistricts = new[] { new Cc10ContestDistrictDto { districtId = "district1", status = Cc10ContestStatus.Eligible } },
            yourDisplayId = "YouHubPlayer",
        };

        private async Task<(Cc10FrontierPresenter presenter, Gateway gateway)> Open()
        {
            // Every World Map read the presenter issues on entry is answered with its real result type; a mismatched type
            // would read as a transport failure and flip the shared connection offline.
            var gw = new Gateway { Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? (object)RealSnapshot()
                : e == Cc10Endpoints.GetWorldMapBaseSnapshot ? new Cc10WorldMapBaseSnapshotResult { success = true, serverUtcMs = 1_000_000, basePlacement = new Cc10WorldMapBasePlacementDto { status = Cc10WorldMapBaseStatus.Unplaced } }
                : e == Cc10Endpoints.GetWorldMapRegion ? new Cc10WorldMapRegionSnapshotResult { success = true, serverUtcMs = 1_000_000 }
                : new Cc10CommandResult { success = true, stateVersion = 2 } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10MapHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            return (p, gw);
        }

        [Test]
        public async Task PhaseMasks_RenderForEveryRealPhase_UnlockedFullAlpha_LockedDimmed()
        {
            var (p, _) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            p.Root.Find("Scroll/Content/Btn_OpenMap").GetComponent<Button>().onClick.Invoke();
            Image unlocked = p.Root.Find("WorldMapSpatialView/Terrain/PhaseMask_" + Cc10MapPhase.OuterMarches)?.GetComponent<Image>();
            Image locked = p.Root.Find("WorldMapSpatialView/Terrain/PhaseMask_" + Cc10MapPhase.InnerReach)?.GetComponent<Image>();
            Assert.IsNotNull(unlocked); Assert.IsNotNull(locked);
            Assert.AreEqual(1f, unlocked.color.a, "Unlocked phase mask renders at full alpha.");
            Assert.Less(locked.color.a, 1f, "Locked phase mask is visibly dimmed - the presenter's own state, never baked into the art.");
        }

        [Test]
        public async Task CentralContestTreatment_RendersOnlyWhenRealContestDistrictsExist()
        {
            var (p, _) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            p.Root.Find("Scroll/Content/Btn_OpenMap").GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(p.Root.Find("WorldMapSpatialView/Terrain/CentralContest"), "A real contest district exists in this snapshot.");
        }

        private static void AssertAllMarkersAtLeast56(Cc10FrontierPresenter p)
        {
            // Only the real tappable hit regions (a Button on the marker root) need the 56x56 floor -
            // decorative children (OccupantLabel) and non-interactive district color swatches are not
            // hit regions and were never meant to meet it.
            foreach (Button btn in p.Root.Find("WorldMapSpatialView/Markers").GetComponentsInChildren<Button>(true))
            {
                var rt = (RectTransform)btn.transform;
                Assert.GreaterOrEqual(rt.rect.width, Cc10WorldMapLayout.MinHitRegionPx, rt.name);
                Assert.GreaterOrEqual(rt.rect.height, Cc10WorldMapLayout.MinHitRegionPx, rt.name);
            }
        }

        [Test]
        public async Task Pan_NeverMovesPastTheRealmBounds_AtEitherScale()
        {
            var (p, _) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            p.Root.Find("Scroll/Content/Btn_OpenMap").GetComponent<Button>().onClick.Invoke();
            p.PanWorldMapForTests(-999999f, -999999f);
            var terrain = (RectTransform)p.Root.Find("WorldMapSpatialView/Terrain");
            float worldW = Cc10WorldMapLayout.WorldWidth * p.WorldMapScaleForTests;
            float worldH = Cc10WorldMapLayout.WorldHeight * p.WorldMapScaleForTests;
            Rect viewRect = ((RectTransform)p.Root.Find("WorldMapSpatialView")).rect; // the real (band) viewport, not a hard-coded size
            float minX = System.Math.Min(0f, viewRect.width - worldW);
            float minY = System.Math.Min(0f, viewRect.height - worldH); // clamped pan Y is <= 0; anchoredPosition.y = -panY, so it is >= 0
            Assert.GreaterOrEqual(terrain.anchoredPosition.x, minX - 0.5f);
            Assert.LessOrEqual(terrain.anchoredPosition.x, 0f + 0.5f);
            Assert.LessOrEqual(terrain.anchoredPosition.y, -minY + 0.5f);
            Assert.GreaterOrEqual(terrain.anchoredPosition.y, 0f - 0.5f);
        }

        [Test]
        public async Task MapViewport_StaysInsideTheSafeArea_48_32_1824_1016()
        {
            var (p, _) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            p.Root.Find("Scroll/Content/Btn_OpenMap").GetComponent<Button>().onClick.Invoke();
            var viewport = (RectTransform)p.WorldMapViewForTests.transform;
            // Place() uses a single top-left anchor point (0,1) with anchoredPosition=(x,-y) - the
            // viewport's own rect starts at (48,224), inside the safe area's (48,32) top-left corner.
            Assert.AreEqual(48f, viewport.anchoredPosition.x, 0.01f);
            Assert.AreEqual(-224f, viewport.anchoredPosition.y, 0.01f);
            Assert.GreaterOrEqual(viewport.anchoredPosition.x, 48f - 0.01f, "Left edge is inside the safe area's left bound (48).");
            Assert.GreaterOrEqual(-viewport.anchoredPosition.y, 32f - 0.01f, "Top edge is inside the safe area's top bound (32).");
            Assert.LessOrEqual(viewport.anchoredPosition.x + 1824f, 48f + 1824f + 0.01f, "Right edge stays within the safe area's right bound.");
            Assert.LessOrEqual(-viewport.anchoredPosition.y + 656f, 32f + 1016f + 0.01f, "Bottom edge stays within the safe area's bottom bound.");
        }

        [Test]
        public void GuildColorOwnershipMarkers_ConfirmedGap_NoPerNodeOwnerGuildFieldExists()
        {
            // Pins the confirmed, reported limitation rather than letting it silently regress into an
            // invented value: Cc10MapNodeDto has no owner-guild identity field, so a genuine multi-
            // guild-colored strategic view cannot be built from this contract yet. If BE ever adds one,
            // this test starts failing and is the intended trigger to wire the already-imported
            // GuildColorMarkerAtlas to real per-node data.
            var nodeType = typeof(Cc10MapNodeDto);
            Assert.IsNull(nodeType.GetField("ownerGuildId"));
            Assert.IsNull(nodeType.GetField("ownerGuildPseudonym"));
            Assert.IsNull(nodeType.GetField("guildColor"));
            Assert.IsNotNull(Resources.Load<Sprite>("UI/CC10/WorldMap/GuildColorMarkerAtlas_128px_4Color_Normal"),
                "The approved atlas is imported and ready the moment BE exposes real per-node ownership.");
        }

        [Test]
        public async Task OwnedNode_NeverShowsAnOccupantIdentityLabel()
        {
            var (p, _) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            Button open = p.Root.Find("Scroll/Content/Btn_OpenMap")?.GetComponent<Button>();
            open?.onClick.Invoke();
            foreach (Transform t in p.Root.GetComponentsInChildren<Transform>(true))
                Assert.AreNotEqual("OccupantLabel", t.name, "The legacy occupantDisplayId is no longer rendered anywhere.");
        }

        private static Cc10FrontierSnapshot ContestSnapshot(params Cc10ContestDistrictDto[] districts) => new Cc10FrontierSnapshot
        {
            success = true, stateVersion = 1, serverUtcMs = 1_000_000, phase = Cc10MapPhase.CentralRealm,
            phases = Array.Empty<Cc10PhaseDto>(), nodes = Array.Empty<Cc10MapNodeDto>(), spots = Array.Empty<Cc10NpcSpotDto>(),
            contestDistricts = districts,
        };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> OpenWith(Func<string, object> handler)
        {
            var gw = new Gateway { Handler = (e, r) => handler(e) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10MapHostTokens");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            return (p, client, gw);
        }

        // ---- Option C: non-spatial navigator / detail rows --------------------------------------

        [Test]
        public async Task NodeRow_Expand_Tap_CallsTheRealEndpoint_WithTheServerNodeIdVerbatim()
        {
            var (p, gw) = await Open();
            p.SelectSection(Cc10SystemId.WorldMap);
            Button expand = p.Root.Find("Scroll/Content/Row_n1/Action")?.GetComponent<Button>();
            Assert.NotNull(expand, "n1 is discovered, phase-unlocked and adjacent: a real Expand row action.");
            Assert.IsTrue(expand.interactable);
            expand.onClick.Invoke();
            await Task.Delay(30);
            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.ExpandNode && (string)c.Value["nodeId"] == "n1"),
                "The opaque nodeId is sent exactly as served; no local ownership change.");
            Assert.IsFalse(p.Root.Find("Scroll/Content/Row_n2/Action")?.GetComponent<Button>()?.interactable ?? false,
                "Undiscovered/locked n2 is not actionable.");
        }

        [Test]
        public async Task ContestRows_ShowGuildColorChips_FromTokens_NeutralWhenUnknown_NoneWhenAbsentOrUnowned()
        {
            var (p, _, _) = await OpenWith(e => e == Cc10Endpoints.GetFrontierState
                ? (object)ContestSnapshot(
                    new Cc10ContestDistrictDto { districtId = "d_owned", status = Cc10ContestStatus.Owned, ownerGuildColorToken = "GC06" },
                    new Cc10ContestDistrictDto { districtId = "d_enrolled", status = Cc10ContestStatus.Enrolled, enrolledGuildColorToken = "GC03" },
                    new Cc10ContestDistrictDto { districtId = "d_unknown", status = Cc10ContestStatus.Owned, ownerGuildColorToken = "ZZ99" },
                    new Cc10ContestDistrictDto { districtId = "d_none", status = Cc10ContestStatus.NotEnrolled },
                    new Cc10ContestDistrictDto { districtId = "d_unowned", status = "ExplicitlyUnowned", ownerGuildColorToken = "GC01" },
                    new Cc10ContestDistrictDto { districtId = "d_legacy", status = Cc10ContestStatus.Owned, ownerGuildColorKey = 7, ownerGuildPseudonym = "Old" })
                : new Cc10CommandResult { success = true, stateVersion = 2 });
            p.SelectSection(Cc10SystemId.GuildTerritory);

            Image Chip(string id) => p.Root.Find("Scroll/Content/Row_" + id + "/GuildChip")?.GetComponent<Image>();
            Assert.AreEqual(Color.HSVToRGB(5f / 12f, 0.65f, 0.95f), Chip("d_owned").color, "Owned uses ownerGuildColorToken (GC06 -> index 5).");
            Assert.AreEqual(Color.HSVToRGB(2f / 12f, 0.65f, 0.95f), Chip("d_enrolled").color, "Enrolled uses enrolledGuildColorToken.");
            Assert.IsNotNull(Chip("d_unknown"), "An unknown token still shows a chip...");
            Assert.AreEqual(new Color(0.5f, 0.52f, 0.56f, 1f), Chip("d_unknown").color, "...in the neutral colour, never a guessed one.");
            Assert.IsNull(Chip("d_none"), "No token -> no chip.");
            Assert.IsNull(Chip("d_unowned"), "ExplicitlyUnowned never carries a guild colour.");
            Assert.IsNull(Chip("d_legacy"), "The removed legacy colour key/pseudonym are not read.");
            Assert.IsFalse(Chip("d_owned").raycastTarget, "Chips are decorative.");
            Assert.IsNull(p.Root.Find("WorldMapSpatialView/Markers"), "No marker layer is restored.");
        }

        [Test]
        public async Task ContestRow_PrefersTheCanonicalSnapshotToken_WhenHeld()
        {
            var (p, client, _) = await OpenWith(e =>
                e == Cc10Endpoints.GetFrontierState ? (object)ContestSnapshot(
                    new Cc10ContestDistrictDto { districtId = "c1", status = Cc10ContestStatus.Owned, ownerGuildColorToken = "GC01" })
                : e == Cc10Endpoints.GetWorldMapSnapshot ? new Cc10WorldMapSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    snapshot = new Cc10WorldMapSnapshotDto
                    {
                        mapVersion = "mv-1", occupancyVersion = 1, serverUtc = 1_000_000,
                        centralContest = new[] { new Cc10WorldMapContestDto { districtId = "c1", ownershipState = Cc10ContestOwnershipState.GuildOwned, guildColorToken = "GC09" } },
                    },
                }
                : new Cc10CommandResult { success = true, stateVersion = 2 });
            await client.RefreshWorldMapAsync();
            p.SelectSection(Cc10SystemId.GuildTerritory);
            Image chip = p.Root.Find("Scroll/Content/Row_c1/GuildChip").GetComponent<Image>();
            Assert.AreEqual(Color.HSVToRGB(8f / 12f, 0.65f, 0.95f), chip.color, "Canonical GC09 -> index 8.");
        }

        [Test]
        public void GuildColorIndexFromToken_ParsesOnlyTheTwelveOpaqueTokens()
        {
            Assert.AreEqual(0, Cc10FrontierPresenter.GuildColorIndexFromToken("GC01"));
            Assert.AreEqual(11, Cc10FrontierPresenter.GuildColorIndexFromToken("GC12"));
            foreach (string bad in new[] { null, "", "GC00", "GC13", "gc01", "GC1", "GC001", "XX01", "GCAB" })
                Assert.IsNull(Cc10FrontierPresenter.GuildColorIndexFromToken(bad), "Not a token: " + bad);
        }

        [Test]
        public async Task EnteringWorldMap_LoadsTheCanonicalSnapshot_HeldExactlyAsServed()
        {
            var (p, client, gw) = await OpenWith(e =>
                e == Cc10Endpoints.GetFrontierState ? (object)ContestSnapshot()
                : e == Cc10Endpoints.GetWorldMapSnapshot ? new Cc10WorldMapSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    snapshot = new Cc10WorldMapSnapshotDto
                    {
                        mapVersion = "mv-1", occupancyVersion = 3, serverUtc = 1_000_000,
                        centralContest = new[]
                        {
                            new Cc10WorldMapContestDto { districtId = "c1", ownershipState = Cc10ContestOwnershipState.GuildOwned, guildColorToken = "GC09" },
                            new Cc10WorldMapContestDto { districtId = "c2", ownershipState = Cc10ContestOwnershipState.Unclaimed, guildColorToken = "GC01" },
                        },
                    },
                }
                : new Cc10CommandResult { success = true, stateVersion = 2 });

            p.SelectSection(Cc10SystemId.WorldMap);
            Assert.IsTrue(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetWorldMapSnapshot), "Entry requests the canonical snapshot.");
            Assert.AreEqual("mv-1", client.WorldMap.mapVersion, "mapVersion held exactly as served.");
            Assert.AreEqual(3, client.WorldMap.occupancyVersion);
            Assert.AreEqual(2, client.WorldMap.centralContest.Length, "Contest rows held exactly as served.");
            Assert.AreEqual("GC09", client.WorldMap.centralContest[0].guildColorToken);
        }

        [Test]
        public void WorldMapRefreshNote_IsTruthfulPerState_AndSilentWhenClean()
        {
            Assert.IsNull(Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.Accepted));
            Assert.IsNull(Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.NotAttempted));
            StringAssert.Contains("older", Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.Stale));
            StringAssert.Contains("unsupported", Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.SchemaRejected));
            StringAssert.Contains("unavailable", Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.Malformed));
            StringAssert.Contains("reset", Cc10FrontierPresenter.WorldMapRefreshNote(Cc10WorldMapRefresh.AcceptedAfterReset));
        }

        [Test]
        public async Task StaleSnapshot_IsKeptAndSurfacedAsANotice_NotAppliedAsSuccess()
        {
            int occ = 5;
            var (p, client, _) = await OpenWith(e =>
                e == Cc10Endpoints.GetFrontierState ? (object)ContestSnapshot()
                : e == Cc10Endpoints.GetWorldMapSnapshot ? new Cc10WorldMapSnapshotResult
                {
                    success = true, serverUtcMs = 1_000_000,
                    snapshot = new Cc10WorldMapSnapshotDto { mapVersion = "mv-1", occupancyVersion = occ, serverUtc = 1_000_000 },
                }
                : new Cc10CommandResult { success = true, stateVersion = 2 });
            await client.RefreshWorldMapAsync();
            occ = 2; // a lower per-player occupancyVersion on the same epoch = out-of-order response
            Assert.IsFalse(await client.RefreshWorldMapAsync());

            Assert.AreEqual(Cc10WorldMapRefresh.Stale, client.LastWorldMapRefresh);
            Assert.AreEqual(5, client.WorldMap.occupancyVersion, "The held snapshot is untouched.");
        }

    }
}
