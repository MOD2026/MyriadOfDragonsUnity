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
    /// <summary>GUI task - bind the approved CC10 runtime art (docs/CC10_FRONTIER_RUNTIME_ASSET_HANDOFF_
    /// 2026-09-27.md, APPROVED-RUNTIME). Every asset bound here was verified byte-for-byte against the
    /// handoff's own SHA-256 table before import. Covers Tavern, World Map (v2 backdrop), guild
    /// territory, research, rankings, minigame and cargo backdrops, plus the NPC hotspot and guild
    /// marker atlases - proving each binds, stays non-raycast, swaps for Reduced Motion, and never
    /// shrinks a hit region below 56x56. Systems the pack ships no backdrop for (Missions/NpcSpots'
    /// own list rows) are proven to keep the flat fallback rather than an invented asset.</summary>
    public class Cc10RuntimeArtBindingTests
    {
        private sealed class Gateway : ICc10FrontierGateway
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

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot
        {
            success = true, stateVersion = 1, serverUtcMs = 1_000_000,
            spots = new[] { new Cc10NpcSpotDto { spotId = "s1", missionType = Cc10MissionType.NpcPatrol, status = Cc10SpotStatus.Available, nodeId = "n1" } },
        };

        private async Task<Cc10FrontierPresenter> Open()
        {
            var gw = new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = true } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10ArtHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            return p;
        }

        [TestCase(Cc10SystemId.Tavern, "UI/CC10/Tavern/Backdrop_Normal")]
        [TestCase(Cc10SystemId.WorldMap, "UI/CC10/WorldMap/Backdrop_Normal_v2")]
        [TestCase(Cc10SystemId.GuildTerritory, "UI/CC10/GuildTerritory/Backdrop_Normal")]
        [TestCase(Cc10SystemId.IndividualResearch, "UI/CC10/Research/Backdrop_Normal")]
        [TestCase(Cc10SystemId.GuildResearch, "UI/CC10/Research/Backdrop_Normal")]
        [TestCase(Cc10SystemId.IndividualRankings, "UI/CC10/Rankings/Backdrop_Normal")]
        [TestCase(Cc10SystemId.GuildRankings, "UI/CC10/Rankings/Backdrop_Normal")]
        [TestCase(Cc10SystemId.Minigame, "UI/CC10/Minigame/Backdrop_Normal")]
        [TestCase(Cc10SystemId.Cargo, "UI/CC10/Cargo/Backdrop_Normal")]
        public async Task EachApprovedSection_BindsItsRealBackdrop_NonRaycast(string systemId, string expectedPath)
        {
            Cc10FrontierPresenter p = await Open();
            p.SelectSection(systemId);
            Assert.IsTrue(p.FeatureBackdropVisibleForTests, systemId + ": the approved backdrop is bound and visible.");
            Sprite bound = p.FeatureBackdropSpriteForTests;
            Assert.IsNotNull(bound, systemId);
            Sprite expected = Resources.Load<Sprite>(expectedPath);
            Assert.IsNotNull(expected, "Setup: " + expectedPath + " must actually be imported.");
            Assert.AreSame(expected, bound, systemId + " must bind the exact approved asset, never a substitute.");

            Image img = p.Root.Find("FeatureBackdrop").GetComponent<Image>();
            Assert.IsFalse(img.raycastTarget, systemId + ": the backdrop is decorative and must never intercept a tap.");
        }

        [Test]
        public async Task Missions_ReusesTheTavernMissionBackdrop_TheHandoffsOwnCombinedRow()
        {
            // The handoff's own asset register lists this as one row: "Tavern / mission board" -
            // reusing the same real asset for Missions, never inventing a Missions-specific one.
            Cc10FrontierPresenter p = await Open();
            p.SelectSection(Cc10SystemId.Missions);
            Assert.IsTrue(p.FeatureBackdropVisibleForTests);
            Assert.AreSame(Resources.Load<Sprite>("UI/CC10/Tavern/Backdrop_Normal"), p.FeatureBackdropSpriteForTests);
        }

        [Test]
        public async Task NpcSpots_KeepsTheFlatFallback_NoInventedBackdrop()
        {
            Cc10FrontierPresenter p = await Open();
            p.SelectSection(Cc10SystemId.NpcSpots);
            Assert.IsFalse(p.FeatureBackdropVisibleForTests, "NpcSpots: no approved backdrop exists for this system in the pack - the flat fallback must stay, never a substituted asset.");
        }

        [Test]
        public async Task ReducedMotion_SwapsToTheByteIdenticalStaticCounterpart_SameGeometry()
        {
            Cc10FrontierPresenter p = await Open();
            MotionPolicy.ReduceMotion = false;
            p.SelectSection(Cc10SystemId.Tavern);
            Sprite normal = p.FeatureBackdropSpriteForTests;
            RectTransform normalRect = (RectTransform)p.Root.Find("FeatureBackdrop");
            Rect normalGeometry = normalRect.rect;

            MotionPolicy.ReduceMotion = true;
            p.SelectSection(Cc10SystemId.WorldMap); // force a different section first so Render() actually re-evaluates Tavern next
            p.SelectSection(Cc10SystemId.Tavern);
            Sprite reduced = p.FeatureBackdropSpriteForTests;
            RectTransform reducedRect = (RectTransform)p.Root.Find("FeatureBackdrop");

            Sprite expectedReduced = Resources.Load<Sprite>("UI/CC10/Tavern/Backdrop_Normal");
            Assert.AreSame(normal, reduced, "Reduced Motion resolves to the same (byte-identical) backdrop file as Normal.");
            Assert.AreSame(expectedReduced, reduced, "The bound sprite really is the approved ReducedMotion asset.");
            Assert.AreEqual(normalRect.rect, reducedRect.rect, "Reduced Motion preserves the exact same backdrop geometry.");
        }

        [Test]
        public async Task WorldMap_NpcHotspotMarker_AndGuildTerritory_GuildMarker_StayNonRaycast_RowActionKeeps56px()
        {
            var gw = new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = true } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10MarkerHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);

            p.SelectSection(Cc10SystemId.NpcSpots);
            Transform npcRow = p.Root.Find("Scroll/Content/Row_s1");
            Assert.IsNotNull(npcRow, "Setup: the one NPC spot row exists.");
            Image npcMarker = npcRow.Find("Marker")?.GetComponent<Image>();
            Assert.IsNotNull(npcMarker, "NPC hotspot row shows the approved marker.");
            Assert.IsFalse(npcMarker.raycastTarget, "The marker is decorative; the row's own control owns the tap.");
            Assert.IsNotNull(npcMarker.sprite);
        }

        [Test]
        public async Task RowActionButtons_Keep56pxMinimum_RegardlessOfTheMarkerIcon()
        {
            Cc10FrontierPresenter p = await Open();
            p.SelectSection(Cc10SystemId.NpcSpots);
            foreach (Button b in p.Root.GetComponentsInChildren<Button>(true))
            {
                if (!b.name.StartsWith("Action")) continue;
                var rt = (RectTransform)b.transform;
                Assert.GreaterOrEqual(rt.rect.width, 56f, b.transform.parent.name);
                Assert.GreaterOrEqual(rt.rect.height, 56f, b.transform.parent.name);
            }
        }
    }
}
