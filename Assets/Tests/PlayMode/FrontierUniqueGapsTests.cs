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
    /// <summary>CC12-WH-FRONTIER-UNIQUE-GAPS-093: one Retry owner, Cargo loading/empty/unavailable/stale-selection states,
    /// Cargo processing/lock states, and the Frontier header inside the approved safe area.</summary>
    public sealed class FrontierUniqueGapsTests
    {
        private sealed class Gateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<string> Calls = new List<string>();
            public int Count(string endpoint) => Calls.Count(c => c == endpoint);
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                Calls.Add(endpoint);
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                if (r is Task<T> pending) return pending;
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

        private static Cc10FrontierSnapshot Snap() => new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 };

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, Gateway)> Open(Func<string, Dictionary<string, object>, object> handler)
        {
            var gw = new Gateway { Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? Snap() : handler(e, r) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshAsync();
            var go = new GameObject("GapsHost");
            _spawned.Add(go);
            var p = go.AddComponent<Cc10FrontierPresenter>();
            p.Initialize(null, client);
            return (p, client, gw);
        }

        private static Cc10CargoSelectionCatalogResult Catalog(string[] avatars = null, string[] formations = null, params Cc10MissionDto[] missions) =>
            new Cc10CargoSelectionCatalogResult
            {
                success = true, serverUtcMs = 1_000_000,
                missions = missions.Length > 0 ? missions : new[] { new Cc10MissionDto { missionId = "m1", cargoId = "cargo1" } },
                avatars = avatars ?? new[] { "avatar1" }, formations = formations ?? new[] { "formation1" },
            };

        private static Button Find(Cc10FrontierPresenter p, string path) => p.Root.Find(path)?.GetComponent<Button>();
        private static string Text(Cc10FrontierPresenter p, string path) => p.Root.Find(path)?.GetComponent<Text>()?.text;

        // ---- header inside the approved safe area (48,32,1824,1016) ----

        /// <summary>Rect of a control in canvas units, top-left origin (so right-anchored and stretched controls are measured
        /// where they really are on this canvas).</summary>
        private static Rect InCanvas(Cc10FrontierPresenter p, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 bl = p.Root.InverseTransformPoint(c[0]), tr = p.Root.InverseTransformPoint(c[2]);
            Rect root = p.Root.rect;
            return Rect.MinMaxRect(bl.x - root.xMin, root.yMax - tr.y, tr.x - root.xMin, root.yMax - bl.y);
        }

        [Test]
        public async Task Header_Controls_AreInsideTheApprovedSafeArea()
        {
            var (p, _, _) = await Open((e, r) => new Cc10CommandResult { success = true });
            Canvas.ForceUpdateCanvases();
            float width = p.Root.rect.width, height = p.Root.rect.height;
            foreach (string name in new[] { "Title", "Btn_Back" })
            {
                var rt = (RectTransform)p.Root.Find(name);
                Assert.IsNotNull(rt, name);
                Rect r = InCanvas(p, rt);
                Assert.GreaterOrEqual(r.xMin, 48f - 0.5f, name + " left");
                Assert.GreaterOrEqual(r.yMin, 32f - 0.5f, name + " top");
                Assert.LessOrEqual(r.xMax, width - 48f + 0.5f, name + " right (on this canvas width)");
                Assert.LessOrEqual(r.yMax, height - 32f + 0.5f, name + " bottom");
            }
        }

        [Test]
        public async Task Header_StillClearsTheTabRow_NoOverlap()
        {
            var (p, _, _) = await Open((e, r) => new Cc10CommandResult { success = true });
            Canvas.ForceUpdateCanvases();
            Rect back = InCanvas(p, (RectTransform)p.Root.Find("Btn_Back"));
            foreach (string id in Cc10FrontierPresenter.SectionOrderForTests)
            {
                Rect tab = InCanvas(p, (RectTransform)p.Root.Find("Tab_" + id));
                Assert.IsFalse(back.Overlaps(tab), "the shared Back does not overlap tab " + id);
            }
        }

        // ---- one Retry owner ----

        [Test]
        public async Task Retry_AcademyUnavailable_DoubleTap_RunsOneRead_AndTheOwnerIsBusyWhileItRuns()
        {
            var gate = new TaskCompletionSource<Cc10AcademyResearchResult>();
            var (p, _, gw) = await Open((e, r) =>
                e == Cc10Endpoints.GetAcademyResearch ? (object)gate.Task
                : e == Cc10Endpoints.GetResearchCatalog ? new Cc10ResearchCatalogResult { success = true }
                : new Cc10CommandResult { success = true });
            // First read fails -> the unavailable state with its Retry.
            p.SelectSection(Cc10SystemId.IndividualResearch);
            gate.SetResult(new Cc10AcademyResearchResult { success = false, errorCode = Cc10Errors.StorageUnavailable });
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.IndividualResearch);
            await Task.Delay(60);
            var next = new TaskCompletionSource<Cc10AcademyResearchResult>();
            gw.Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : e == Cc10Endpoints.GetAcademyResearch ? (object)next.Task
                : e == Cc10Endpoints.GetResearchCatalog ? new Cc10ResearchCatalogResult { success = true }
                : new Cc10CommandResult { success = true };
            Button retry = Find(p, "Scroll/Content/Btn_AcademyRetry");
            Assert.IsNotNull(retry, "The unavailable state offers Retry.");
            int before = gw.Count(Cc10Endpoints.GetAcademyResearch);

            retry.onClick.Invoke();
            retry.onClick.Invoke(); // double tap
            await Task.Delay(40);

            Assert.IsTrue(p.RetryInFlightForTests);
            Assert.AreEqual(1, gw.Count(Cc10Endpoints.GetAcademyResearch) - before, "Only one retry read is issued.");
            next.SetResult(new Cc10AcademyResearchResult { success = false, errorCode = Cc10Errors.StorageUnavailable });
            await Task.Delay(60);
            Assert.IsFalse(p.RetryInFlightForTests);
        }

        [Test]
        public async Task Retry_NeverIssuesACommand()
        {
            var (p, c, gw) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)new InvalidOperationException("down") : new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            await p.RetryActiveSection();
            Assert.AreEqual(0, gw.Count(Cc10Endpoints.AcceptCargoParticipants));
            Assert.AreEqual(0, gw.Count(Cc10Endpoints.PlaceWorldMapBase));
            Assert.AreEqual(0, gw.Count(Cc10Endpoints.RelocateWorldMapBase));
            Assert.AreEqual(0, gw.Count(Cc10Endpoints.ContributeTerritory));
        }

        // ---- Cargo states ----

        [Test]
        public async Task Cargo_Loading_ShowsLoading_ThenTheSelection()
        {
            var gate = new TaskCompletionSource<Cc10CargoSelectionCatalogResult>();
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)gate.Task : new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(40);
            Assert.AreEqual("Loading cargo selection...", Text(p, "Scroll/Content/CargoSelectionLoading"));

            gate.SetResult(Catalog());
            await Task.Delay(80);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoChip_Mission_m1"));
        }

        [Test]
        public async Task Cargo_Unavailable_ShowsTheStateWithTheSingleRetryOwner()
        {
            var (p, _, gw) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog
                ? new Cc10CargoSelectionCatalogResult { success = false, errorCode = Cc10Errors.StorageUnavailable } : (object)new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);

            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoSelectionStale"));
            Button retry = Find(p, "Scroll/Content/Btn_CargoRetry");
            Assert.IsNotNull(retry);
            // The retry read stays in flight (pending answer), so the second tap lands while the first still runs.
            var pending = new TaskCompletionSource<Cc10CargoSelectionCatalogResult>();
            gw.Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? Snap()
                : e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)pending.Task
                : new Cc10CommandResult { success = true };
            int before = gw.Count(Cc10Endpoints.GetCargoSelectionCatalog);
            retry.onClick.Invoke();
            retry.onClick.Invoke();
            await Task.Delay(40);
            Assert.AreEqual(1, gw.Count(Cc10Endpoints.GetCargoSelectionCatalog) - before, "A double tap is one retry.");
            pending.SetResult(Catalog());
            await Task.Delay(60);
            Assert.IsFalse(p.RetryInFlightForTests);
        }

        [Test]
        public async Task Cargo_AcceptedEmpty_SaysSo_NeverInventedRows()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog
                ? new Cc10CargoSelectionCatalogResult { success = true, serverUtcMs = 1_000_000 } : (object)new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);
            Assert.AreEqual("No cargo missions are available right now.", Text(p, "Scroll/Content/CargoSelectionEmpty"));
            Assert.IsNull(p.Root.Find("Scroll/Content/Btn_ConfirmCargoParticipants"));
        }

        [Test]
        public async Task Cargo_EmptyAvatarsOrFormations_AreSaidInTheirOwnRow_WhileMissionsStillShow()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog
                ? Catalog(avatars: Array.Empty<string>(), formations: Array.Empty<string>()) : (object)new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoChip_Mission_m1"));
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoRowEmpty_Avatar"));
            Assert.IsNotNull(p.Root.Find("Scroll/Content/CargoRowEmpty_Formation"));
            Assert.IsFalse(Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").interactable);
        }

        [Test]
        public async Task Cargo_StaleSelection_IsPrunedWithANote_WhenTheServerStopsOfferingIt()
        {
            Cc10CargoSelectionCatalogResult served = Catalog(avatars: new[] { "avatar1", "avatar2" });
            var (p, c, _) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)served : new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);
            p.Root.Find("Scroll/Content/CargoChip_Avatar_avatar2").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("avatar2", p.CargoSelectedAvatarIdForTests);

            served = Catalog(avatars: new[] { "avatar1" }); // avatar2 is gone
            await c.RefreshCargoSelectionCatalogAsync();
            await Task.Delay(40);

            Assert.IsNull(p.CargoSelectedAvatarIdForTests, "A selection the server no longer offers is dropped.");
            StringAssert.Contains("changed on the server", Text(p, "Scroll/Content/CargoNote"));
        }

        // ---- Cargo processing and lock states ----

        private async Task<(Cc10FrontierPresenter, Cc10FrontierClient, CargoFakeAuthority)> OpenCargoSelected(Func<Dictionary<string, object>, object> lockHandler)
        {
            var (p, c, gw) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)Catalog() : new Cc10CommandResult { success = true });
            c.CallerAccountId = "me";
            var authority = new CargoFakeAuthority { Handler = (e, r) => e == Cc10CargoWire.GetEligibility ? (object)CargoFakeAuthority.Eligible() : lockHandler(r) };
            c.CargoAuthority = authority;
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);
            Assert.IsTrue((await c.RefreshCargoArmyEligibilityAsync("cargo1", "army1", "formation1")).Accepted);
            p.Root.Find("Scroll/Content/CargoChip_Mission_m1").GetComponent<Button>().onClick.Invoke();
            p.Root.Find("Scroll/Content/CargoChip_Avatar_avatar1").GetComponent<Button>().onClick.Invoke();
            p.Root.Find("Scroll/Content/CargoChip_Formation_formation1").GetComponent<Button>().onClick.Invoke();
            return (p, c, authority);
        }

        [Test]
        public async Task Cargo_NoAuthorityConfigured_ConfirmStaysClosed_EvenWithEverythingSelected()
        {
            var (p, _, _) = await Open((e, r) => e == Cc10Endpoints.GetCargoSelectionCatalog ? (object)Catalog() : new Cc10CommandResult { success = true });
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(80);
            p.SelectSection(Cc10SystemId.Cargo);
            await Task.Delay(60);
            p.Root.Find("Scroll/Content/CargoChip_Mission_m1").GetComponent<Button>().onClick.Invoke();
            p.Root.Find("Scroll/Content/CargoChip_Avatar_avatar1").GetComponent<Button>().onClick.Invoke();
            p.Root.Find("Scroll/Content/CargoChip_Formation_formation1").GetComponent<Button>().onClick.Invoke();

            Assert.IsFalse(Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").interactable);
            Assert.AreEqual(Cc10CargoEligibilityGate.EligibilityUnavailable, Text(p, "Scroll/Content/CargoAuthorityNotice"));
        }

        [Test]
        public async Task Cargo_Processing_ShowsProcessing_DisablesConfirm_AndASecondTapIsIgnored()
        {
            var gate = new TaskCompletionSource<Cc10CargoLockEnvelope>();
            var (p, _, authority) = await OpenCargoSelected(r => gate.Task);
            Button confirm = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            Assert.IsTrue(confirm.interactable);

            confirm.onClick.Invoke();
            await Task.Delay(30);
            Button busy = Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants");
            busy.onClick.Invoke(); // second tap while in flight

            Assert.IsTrue(p.CargoProcessingForTests);
            Assert.IsFalse(busy.interactable, "Confirm is disabled while processing.");
            Assert.AreEqual(Cc10CargoLockProjector.ProcessingText, Text(p, "Scroll/Content/CargoLockStatus"));
            Assert.AreEqual(1, authority.Count(Cc10CargoWire.AcquireLock), "Only one lock request is sent.");

            gate.SetResult(CargoFakeAuthority.Fail(Cc10BeState.Conflict, "PARTICIPANT_LOCKED", "CasConflict"));
            await Task.Delay(80);
            Assert.IsFalse(p.CargoProcessingForTests);
        }

        [Test]
        public async Task Cargo_RejectedConfirm_KeepsTheSelection_AndShowsTheServerReason()
        {
            var (p, _, _) = await OpenCargoSelected(r => CargoFakeAuthority.Fail(Cc10BeState.Conflict, "PARTICIPANT_LOCKED", "CasConflict"));
            Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").onClick.Invoke();
            await Task.Delay(100);
            Assert.AreEqual(Cc10CargoEligibilityGate.Locked, Text(p, "Status"));
            Assert.AreEqual("avatar1", p.CargoSelectedAvatarIdForTests, "A rejected lock keeps the selection.");
        }

        [Test]
        public async Task Cargo_Unavailable_FromBe_ShowsTheServiceCopy_AndClosesConfirm()
        {
            var (p, c, _) = await OpenCargoSelected(r => CargoFakeAuthority.Fail(Cc10BeState.Unavailable, "CAPABILITY_UNAVAILABLE", "CapabilityUnavailable"));
            Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").onClick.Invoke();
            await Task.Delay(100);
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, Text(p, "Status"));
            Assert.IsNull(c.CargoArmyEligibility);
            Assert.IsFalse(Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").interactable, "Fail-closed after an unavailable answer.");
        }

        [Test]
        public async Task Cargo_ConfirmedLock_ShowsLockedForYou_AndAppliedClearsTheSelection()
        {
            var (p, c, _) = await OpenCargoSelected(r => CargoFakeAuthority.Held((string)r["requestId"]));
            Find(p, "Scroll/Content/Btn_ConfirmCargoParticipants").onClick.Invoke();
            await Task.Delay(120);
            Assert.AreEqual("L1", c.CargoParticipantLock.lockId);
            Assert.IsNull(p.CargoSelectedAvatarIdForTests, "An applied lock clears the selection.");
        }
    }
}
