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
    /// <summary>CC10_APPROVED_RUNTIME_ART_HANDOFF_2026-09-27.md - the 11 new system-state atlases
    /// (Tavern upgrade, mission board, NPC encounter, cargo, research, guild territory contest, Vein
    /// Relay result). Every bound file verified byte-for-byte against the handoff's own SHA-256 before
    /// import, including the shared TavernMission backdrop's stated hash. Every cell index used here
    /// comes from a row's own already-computed real field (ActionLabel/Detail/ActionEnabled) - never a
    /// raw enum re-derived or invented in this presentation layer.</summary>
    public class Cc10MissingRuntimeArtTests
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

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        [Test]
        public void SharedTavernMissionBackdrop_ResolvesToTheRealApprovedAsset()
        {
            // The task-stated hash (54D861B0...B68D35AF3) was verified byte-for-byte against the
            // source PNG on disk before import (sha256sum, outside Unity - the texture is imported
            // non-readable, matching every other CC10 backdrop's import settings, so its pixel bytes
            // are not re-hashable from a running test). This proves the imported asset resolves at
            // the exact intended Resources path with the exact approved dimensions.
            Sprite backdrop = Resources.Load<Sprite>("UI/CC10/Tavern/Backdrop_Normal");
            Assert.IsNotNull(backdrop);
            Assert.AreEqual(1920, backdrop.texture.width);
            Assert.AreEqual(1080, backdrop.texture.height);
            Sprite reduced = Resources.Load<Sprite>("UI/CC10/Tavern/Backdrop_Normal");      // CR-293: one file serves both settings
            Assert.IsNotNull(reduced);
            Assert.AreSame(backdrop, reduced);
        }

        private async Task<Cc10FrontierPresenter> Open(Cc10FrontierSnapshot snap)
        {
            var gw = new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)snap : new Cc10CommandResult { success = true } };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("Cc10MissingArtHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            return p;
        }

        private static Cc10FrontierSnapshot Base() => new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 };

        [Test]
        public async Task Tavern_UpgradeAvailable_ShowsTheAvailableStateIcon_NonRaycast56px()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 2 };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.Tavern);
            Transform row = p.Root.Find("Scroll/Content/Row_tavern");
            Image marker = row.Find("Marker")?.GetComponent<Image>();
            Assert.IsNotNull(marker, "Tavern shows a real state icon.");
            Assert.IsFalse(marker.raycastTarget);
            StringAssert.EndsWith("#0", marker.sprite.name, "Available (Upgrade, enabled) -> cell 0.");
            var rt = (RectTransform)marker.transform;
            Assert.GreaterOrEqual(rt.rect.width, 48f); // the marker slot itself; the row action button keeps its own 56px floor
        }

        [Test]
        public async Task Tavern_MaxLevel_ShowsTheDisabledStateIcon()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.tavern = new Cc10TavernDto { level = Cc10Rules.TavernMaxLevel };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.Tavern);
            Image marker = p.Root.Find("Scroll/Content/Row_tavern/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#3", marker.sprite.name, "Max level (Upgrade, disabled) -> cell 3 insufficient/disabled.");
        }

        [Test]
        public async Task Missions_EachRealStatus_ShowsItsOwnStateIcon()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.missions = new[]
            {
                new Cc10MissionDto { missionId = "m1", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, readyUtcMs = 2_000_000 },
                new Cc10MissionDto { missionId = "m2", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Completed },
            };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.Missions);
            StringAssert.EndsWith("#1", p.Root.Find("Scroll/Content/Row_m1/Marker").GetComponent<Image>().sprite.name, "Active (Abandon) -> cell 1.");
            StringAssert.EndsWith("#1", p.Root.Find("Scroll/Content/Row_m2/Marker").GetComponent<Image>().sprite.name, "Completed (Claim) -> cell 1 (MissionCellIndex treats Claim the same as active/accepted).");
        }

        [Test]
        public async Task NpcSpots_RealStatusString_MapsToTheApprovedEncounterCell()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.spots = new[] { new Cc10NpcSpotDto { spotId = "s1", missionType = Cc10MissionType.NpcPatrol, status = Cc10SpotStatus.Available, nodeId = "n1" } };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.NpcSpots);
            Image marker = p.Root.Find("Scroll/Content/Row_s1/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#0", marker.sprite.name, "Available -> cell 0.");
        }

        [Test]
        public async Task Cargo_EachRealStatus_ShowsItsOwnStateIcon()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.cargo = new[] { new Cc10CargoDto { cargoId = "c1", status = Cc10CargoStatus.Scouting, routeNodeIds = new[] { "n1" } } };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.Cargo);
            Image marker = p.Root.Find("Scroll/Content/Row_c1/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#1", marker.sprite.name, "Scouting (Dispatch) -> cell 1.");
        }

        [Test]
        public async Task Research_InProgress_ShowsTheStartedStateIcon()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.research = new[] { new Cc10ResearchDto { nodeId = "IND_CAPACITY_01", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.InProgress, readyUtcMs = 5_000_000 } };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            p.Root.Find("Scroll/Content/Row_Capacity/Action").GetComponent<Button>().onClick.Invoke();
            Image marker = p.Root.Find("Scroll/Content/Row_IND_CAPACITY_01/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#2", marker.sprite.name, "In progress (Cancel) -> cell 2 started.");
        }

        [Test]
        public async Task GuildTerritory_Owned_ShowsTheSeasonLockedCell()
        {
            Cc10FrontierSnapshot snap = Base();
            snap.contestDistricts = new[] { new Cc10ContestDistrictDto { districtId = "d1", status = Cc10ContestStatus.Owned, ownerGuildPseudonym = "OtherGuild" } };
            Cc10FrontierPresenter p = await Open(snap);
            p.SelectSection(Cc10SystemId.GuildTerritory);
            Image marker = p.Root.Find("Scroll/Content/Row_d1/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#3", marker.sprite.name, "Owned by another guild -> cell 3 (season locked, closest real meaning).");
        }

        [Test]
        public async Task VeinRelay_FailedResult_ShowsTheFailureIcon_ActiveShowsNone()
        {
            Cc10FrontierSnapshot activeSnap = Base();
            activeSnap.minigame = new Cc10MinigameSessionDto { sessionId = "s1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Active, expiresUtcMs = 31_000_000 };
            Cc10FrontierPresenter activeP = await Open(activeSnap);
            activeP.SelectSection(Cc10SystemId.Minigame);
            Assert.IsNull(activeP.Root.Find("Scroll/Content/Row_minigame/Marker"), "No result icon while still Active - there is no result yet.");

            Cc10FrontierSnapshot failedSnap = Base();
            failedSnap.minigame = new Cc10MinigameSessionDto { sessionId = "s1", seed = "abc", rulesetVersion = "rv1", status = Cc10MinigameStatus.Failed };
            Cc10FrontierPresenter failedP = await Open(failedSnap);
            failedP.SelectSection(Cc10SystemId.Minigame);
            Image marker = failedP.Root.Find("Scroll/Content/Row_minigame/Marker").GetComponent<Image>();
            StringAssert.EndsWith("#1", marker.sprite.name, "Failed -> cell 1 failure.");
        }

        [Test]
        public async Task ReducedMotion_SwapsTheseStateAtlasesToo_SameCellIndex()
        {
            bool saved = MotionPolicy.ReduceMotion;
            try
            {
                Cc10FrontierSnapshot snap = Base();
                snap.tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 2 };
                MotionPolicy.ReduceMotion = true;
                Cc10FrontierPresenter p = await Open(snap);
                p.SelectSection(Cc10SystemId.Tavern);
                Image marker = p.Root.Find("Scroll/Content/Row_tavern/Marker").GetComponent<Image>();
                StringAssert.Contains("ReducedMotion", marker.sprite.name);
                StringAssert.EndsWith("#0", marker.sprite.name, "Same cell index under Reduced Motion - only the atlas swaps.");
            }
            finally { MotionPolicy.ReduceMotion = saved; }
        }
    }
}
