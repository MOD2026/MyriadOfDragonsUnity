using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// P2672: click-through proof of the P2665 work at the owner's window size (1257x707). Every action is a real tap: a raycast at the button centre through all canvases (first hit must be the button), then a pointerClick through ExecuteEvents.
    /// </summary>
    public class ClickProofP2672Tests
    {
        private const int AW = 1257, AH = 707;

        internal sealed class Rig : IDisposable
        {
            public MockProofCapture Mp; public RenderTexture Rt; public Camera Cam; public List<Canvas> Canvases = new List<Canvas>(); public List<GraphicRaycaster> Raycasters = new List<GraphicRaycaster>(); public List<GameObject> Hosts = new List<GameObject>();
            public GameObject Host(string name) { var go = new GameObject(name); Hosts.Add(go); return go; }

            public Rig(bool rich, Action<Rig> build)
            {
                Mp = new MockProofCapture(); Mp.SetUp();
                BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(MockProofCapture).GetMethod("OwnerFlags", nonPublic).Invoke(Mp, new object[] { null });
                typeof(MockProofCapture).GetMethod("OwnerProfile", nonPublic).Invoke(Mp, new object[] { rich });
                build(this);
                Prepare();
            }

            public void Prepare()
            {
                if (Rt == null) Rt = new RenderTexture(AW, AH, 24);
                Canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c != null && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace && c.gameObject.activeInHierarchy).ToList();
                foreach (Canvas cv in Canvases)
                {
                    if (cv.renderMode == RenderMode.ScreenSpaceCamera && cv.worldCamera != null) { if (cv.worldCamera.targetTexture == null) cv.worldCamera.targetTexture = Rt; continue; }
                    if (Cam == null) { Cam = new GameObject("AuditCamera").AddComponent<Camera>(); Cam.orthographic = true; Cam.clearFlags = CameraClearFlags.SolidColor; Cam.targetTexture = Rt; }
                    cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = Cam; cv.planeDistance = 1f;
                    foreach (CanvasGroup g in cv.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
                    cv.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                }
                Canvas.ForceUpdateCanvases();
                foreach (Camera rc in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (rc != null && rc.enabled && rc.targetTexture != null) rc.Render();
                Raycasters = new List<GraphicRaycaster>();
                foreach (Canvas cv in Canvases) if (cv != null) Raycasters.AddRange(cv.GetComponentsInChildren<GraphicRaycaster>(true));
            }

            public Button Find(string name) { Prepare(); foreach (Canvas cv in Canvases) foreach (Button b in cv.GetComponentsInChildren<Button>(false)) if (b != null && b.name == name && b.isActiveAndEnabled) return b; return null; }
            public Button FindAny(string name) { foreach (Button b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (b != null && b.name == name) return b; return null; }

            private Camera CamOf(Component c) { Canvas cv = c.GetComponentInParent<Canvas>().rootCanvas; return cv.worldCamera != null ? cv.worldCamera : Cam; }
            public Vector2 Centre(Button b) { RectTransform rt = (RectTransform)b.transform; return CamOf(b).WorldToScreenPoint(rt.TransformPoint(rt.rect.center)); }

            public List<RaycastResult> HitsAt(Vector2 sp)
            {
                var ped = new PointerEventData(null) { position = sp };
                var hits = new List<RaycastResult>();
                foreach (GraphicRaycaster gr in Raycasters) { if (gr == null) continue; var part = new List<RaycastResult>(); gr.Raycast(ped, part); hits.AddRange(part); }
                hits.Sort((a, c) => a.sortingLayer != c.sortingLayer ? c.sortingLayer.CompareTo(a.sortingLayer) : a.sortingOrder != c.sortingOrder ? c.sortingOrder.CompareTo(a.sortingOrder) : c.depth.CompareTo(a.depth));
                return hits;
            }

            public void Tap(Button b, string what)
            {
                Assert.IsNotNull(b, what + ": the button does not exist");
                Prepare();
                Vector2 sp = Centre(b);
                List<RaycastResult> hits = HitsAt(sp);
                if (hits.Count == 0) Assert.Fail(what + ": nothing at the centre " + sp);
                GameObject top = hits[0].gameObject;
                if (!(top.transform == b.transform || top.transform.IsChildOf(b.transform))) Assert.Fail(what + ": the centre hits " + PathOf(top.transform) + ", not the button");
                Assert.IsTrue(b.IsInteractable(), what + ": the button is not interactable");
                var ped = new PointerEventData(EventSystem.current) { position = sp, button = PointerEventData.InputButton.Left, pointerCurrentRaycast = hits[0], pointerPressRaycast = hits[0] };
                ped.pointerPress = top; ped.rawPointerPress = top; ped.pointerEnter = top; ped.clickCount = 1;
                GameObject down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(top); if (down != null) ExecuteEvents.Execute(down, ped, ExecuteEvents.pointerDownHandler);
                GameObject up = ExecuteEvents.GetEventHandler<IPointerUpHandler>(top); if (up != null) ExecuteEvents.Execute(up, ped, ExecuteEvents.pointerUpHandler);
                GameObject click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
                Assert.IsNotNull(click, what + ": nothing under the pointer handles a click");
                ExecuteEvents.Execute(click, ped, ExecuteEvents.pointerClickHandler);
                Prepare();
            }

            public void Dispose()
            {
                try
                {
                    foreach (Camera c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && (c.name == "OwnerCamera" || c.name == "AuditCamera")) { c.targetTexture = null; UnityEngine.Object.DestroyImmediate(c.gameObject); }
                    foreach (Canvas cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (cv != null && cv.transform.parent == null) UnityEngine.Object.DestroyImmediate(cv.gameObject);
                    if (Rt != null) { Rt.Release(); UnityEngine.Object.DestroyImmediate(Rt); }
                    foreach (GameObject h in Hosts) if (h != null) UnityEngine.Object.DestroyImmediate(h);
                    MethodInfo reset = typeof(MockProofCapture).GetMethod("OwnerFlagsReset", BindingFlags.NonPublic | BindingFlags.Static);
                    if (reset != null) reset.Invoke(null, null);
                    Mp.TearDown();
                }
                catch (Exception) { }
            }
        }

        private static string PathOf(Transform t) { string p = t.name; for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p; return p; }
        private static Text TextNamed(Transform root, string name) { foreach (Text t in root.GetComponentsInChildren<Text>(true)) if (t.name == name) return t; return null; }

        // ---------------------------------------------------------------- 1. DRAW AGAIN

        private static void FinishReveal(Transform shopCanvas)
        {
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shopCanvas);
            Assert.IsNotNull(runner, "a reveal runner exists");
            for (int i = 0; i < 12; i++) runner.RevealNextForTests();
            runner.Skip();
            PackOpenKitView.SyncCounterForTests(shopCanvas.Find(PackOpenOverlayPresenter.OverlayRootName));
        }

        private static ShopPresenter BuildShop(Rig r, int gems)
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = gems;
            var shop = r.Host("P2672Shop").AddComponent<ShopPresenter>();
            shop.Initialize(p, onBackToHome: () => { });
            shop.SelectTabForTests(1);
            return shop;
        }

        [Test]
        public void DrawAgain_Tap_DeductsGemsAgain_AndStartsANewReveal()
        {
            ShopPresenter shop = null;
            using (var r = new Rig(true, rr => { shop = BuildShop(rr, 9000); }))
            {
                PlayerProfile p = SaveSystem.CurrentProfile;
                Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId), "the Single Sigil purchase runs");
                int cost = 9000 - p.gems;
                Assert.Greater(cost, 0, "the first draw cost Gems");
                Transform canvas = GameObject.Find("ShopCanvas").transform;
                PackOpenRevealRunner first = PackOpenOverlayPresenter.RevealRunnerForTests(canvas);
                FinishReveal(canvas);
                r.Prepare();
                Button again = r.Find("BtnDrawAgain");
                Assert.IsNotNull(again, "DRAW AGAIN is on the end of the draw");
                Assert.IsTrue(again.interactable, "DRAW AGAIN is enabled with Gems left");
                r.Tap(again, "DRAW AGAIN");
                Assert.AreEqual(9000 - 2 * cost, p.gems, "the second draw took the same Gems again (" + cost + ")");
                PackOpenRevealRunner second = PackOpenOverlayPresenter.RevealRunnerForTests(GameObject.Find("ShopCanvas").transform);
                Assert.IsNotNull(second, "a new reveal overlay is open");
                Assert.AreNotSame(first, second, "the new reveal is a new runner, not the old finished one");
                Transform overlayNow = GameObject.Find("ShopCanvas").transform.Find(PackOpenOverlayPresenter.OverlayRootName);
                Assert.IsNotNull(overlayNow, "the new draw's overlay is the live one");
                Assert.AreEqual(1, GameObject.Find("ShopCanvas").transform.Cast<Transform>().Count(t => t.name == PackOpenOverlayPresenter.OverlayRootName), "exactly one live overlay (the first was closed)");
            }
        }

        [Test]
        public void DrawAgain_WhenPoor_IsDisabled_WithNotEnoughGems_AndSpendsNothing()
        {
            ShopPresenter shop = null;
            using (var r = new Rig(true, rr => { shop = BuildShop(rr, 9000); }))
            {
                PlayerProfile p = SaveSystem.CurrentProfile;
                shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
                int cost = 9000 - p.gems;
                Assert.Greater(cost, 0);
                p.gems = cost;      // exactly one draw: after it the player is broke
                Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId));
                Assert.AreEqual(0, p.gems, "the draw spent the last Gems");
                Transform canvas = GameObject.Find("ShopCanvas").transform;
                FinishReveal(canvas);
                r.Prepare();
                Button again = r.FindAny("BtnDrawAgain");
                Assert.IsNotNull(again, "DRAW AGAIN is there");
                Assert.IsFalse(again.interactable, "DRAW AGAIN is disabled when the Gems are gone");
                Text reason = TextNamed(canvas, "PO_DrawAgainReason");
                Assert.IsNotNull(reason, "the reason label exists");
                StringAssert.Contains("Not enough Gems".ToLowerInvariant(), reason.text.ToLowerInvariant(), "the reason says Not enough Gems: " + reason.text);
                again.onClick.Invoke();      // even a forced click spends nothing
                Assert.AreEqual(0, p.gems, "a click on the disabled button does not spend");
            }
        }

        // ---------------------------------------------------------------- 2. Home recharge "+"

        private void OpenHomeLow(Rig rr, out EmpirePresenter e)
        {
            PlayerProfile lp = SaveSystem.CurrentProfile; lp.stamina = 10; lp.constructionMaterials = 40;
            MyriadOfDragons.Data.SaveManager.SaveData.stamina = 10; MyriadOfDragons.Data.SaveManager.SaveData.constructionMaterials = 40;
            var homeGo = rr.Host("P2672Home"); var home = homeGo.AddComponent<HomePagePresenter>(); home.BuildHomePageUIForTests();
            EmpirePresenter.OpenAsHome = true;
            e = rr.Host("P2672EmpireHome").AddComponent<EmpirePresenter>(); e.Initialize(onBackToHome: () => { });
        }

        [TestCase("HudPlus_Stamina")]
        [TestCase("HudPlus_Materials")]
        public void HomePlus_Tap_OpensShopSupplies(string plus)
        {
            EmpirePresenter e = null;
            using (var r = new Rig(true, rr => OpenHomeLow(rr, out e)))
            {
                Button b = r.Find(plus);
                Assert.IsNotNull(b, plus + " is shown for a low Stamina / Materials balance");
                r.Tap(b, plus);
                ShopPresenter shop = UnityEngine.Object.FindFirstObjectByType<ShopPresenter>();
                Assert.IsNotNull(shop, "the Shop opened");
                Assert.AreEqual(2, shop.ShopTabForTests, "the Shop opened on the SUPPLIES tab");
            }
        }

        [Test]
        public void HomePlus_IsHidden_WhenStaminaAndMaterialsAreFine()
        {
            using (var r = new Rig(true, rr =>
            {
                PlayerProfile lp = SaveSystem.CurrentProfile; lp.stamina = 120; lp.constructionMaterials = 5000;
                MyriadOfDragons.Data.SaveManager.SaveData.stamina = 120; MyriadOfDragons.Data.SaveManager.SaveData.constructionMaterials = 5000;
                rr.Host("P2672Home").AddComponent<HomePagePresenter>().BuildHomePageUIForTests();
                EmpirePresenter.OpenAsHome = true;
                rr.Host("P2672EmpireHome").AddComponent<EmpirePresenter>().Initialize(onBackToHome: () => { });
            }))
            {
                Assert.IsNull(r.Find("HudPlus_Stamina"), "no + for a full Stamina");
                Assert.IsNull(r.Find("HudPlus_Materials"), "no + for plenty of Materials");
            }
        }

        // ---------------------------------------------------------------- 3. Daily Login CLAIM

        [Test]
        public void DailyLogin_TapChip_ThenClaim_GrowsTheBalanceByTheShownAmount_AndCannotRepeat()
        {
            DailyLoginQuestsPresenter p = null;
            bool prior = DailyLoginQuestsPresenter.PopupLayout;
            DailyLoginQuestsPresenter.PopupLayout = true;
            MyriadOfDragons.Metagame.LocalSandboxState sandbox = MyriadOfDragons.Metagame.LocalSandboxState.Load();      // the closed-test sandbox keeps its own claim day on disk: free it for this test and put it back after
            string sandboxClaimDay = sandbox.dailyLoginClaimUtcDate;
            sandbox.dailyLoginClaimUtcDate = string.Empty; sandbox.Save();
            try
            {
                using (var r = new Rig(true, rr => { p = rr.Host("P2672Quests").AddComponent<DailyLoginQuestsPresenter>(); p.Initialize(() => { }, null, null, () => { }); }))
                {
                    PlayerProfile prof = MyriadOfDragons.Data.SaveManager.SaveData;
                    DateTime utc = ServerClock.UtcNow;
                    Assert.IsFalse(DailyLoginQuestsService.IsLoginClaimedToday(prof, utc), "today's login is open");
                    int tier = DailyLoginQuestsService.CurrentLoginTier(prof);
                    int gold0 = prof.gold, gems0 = prof.gems, mats0 = prof.constructionMaterials, sta0 = prof.stamina;
                    Button chipBtn = r.Find("LoginDay_" + tier);
                    Image chipImg = chipBtn.GetComponent<Image>();
                    Vector2 csp = r.Centre(chipBtn);
                    string diag = "chip active=" + chipBtn.gameObject.activeInHierarchy + " raycast=" + chipImg.raycastTarget + " alpha=" + chipImg.color.a + " sprite=" + (chipImg.sprite != null) + " cullTM=" + chipImg.canvasRenderer.cullTransparentMesh + " depth=" + chipImg.depth + " canvasEnabled=" + chipImg.canvas.enabled + " rootCanvas=" + chipImg.canvas.rootCanvas.name + " mode=" + chipImg.canvas.rootCanvas.renderMode + " raycasters=" + r.Raycasters.Count + " centre=" + csp + " hitsAt=" + r.HitsAt(csp).Count + " hitsAtMid=" + r.HitsAt(new Vector2(AW * 0.5f, AH * 0.5f)).Count;
                    Debug.Log("[P2672 diag] " + diag);
                    r.Tap(chipBtn, "today's login chip " + diag);
                    Transform canvas = p.CanvasObjectForTests.transform;
                    var moment = canvas.GetComponentInChildren<DailyLoginClaimMoment>(true);
                    Assert.IsNotNull(moment, "the claim moment opened; status=[" + (TextNamed(canvas, "Status") != null ? TextNamed(canvas, "Status").text : "?") + "] gold " + gold0 + "->" + MyriadOfDragons.Data.SaveManager.SaveData.gold + " claimedToday=" + DailyLoginQuestsService.IsLoginClaimedToday(MyriadOfDragons.Data.SaveManager.SaveData, utc) + " tier=" + tier);
                    moment.Tick(1.6f);      // the count-up is done
                    int shownGold = ShownAmount(canvas, "RewardAmount_Gold"), shownGems = ShownAmount(canvas, "RewardAmount_Gems"), shownMats = ShownAmount(canvas, "RewardAmount_Materials"), shownSta = ShownAmount(canvas, "RewardAmount_Stamina");
                    Assert.Greater(shownGold + shownGems + shownMats + shownSta, 0, "the moment shows a reward amount");
                    prof = MyriadOfDragons.Data.SaveManager.SaveData;
                    Assert.AreEqual(gold0 + shownGold, prof.gold, "Gold grew by the shown amount");
                    Assert.AreEqual(gems0 + shownGems, prof.gems, "Gems grew by the shown amount");
                    Assert.AreEqual(mats0 + shownMats, prof.constructionMaterials, "Materials grew by the shown amount");
                    Assert.AreEqual(sta0 + shownSta, prof.stamina, "Stamina grew by the shown amount");
                    int gold1 = prof.gold, gems1 = prof.gems;
                    Button claim = r.Find("Btn_Claim");
                    Assert.IsNotNull(claim, "the CLAIM button is on the moment");
                    r.Tap(claim, "CLAIM");
                    Assert.IsTrue(moment == null || !moment.gameObject.activeInHierarchy, "CLAIM closes the moment (the screen then returns Home: the popup is torn down)");
                    Assert.IsTrue(DailyLoginQuestsService.IsLoginClaimedToday(MyriadOfDragons.Data.SaveManager.SaveData, utc), "the login is marked claimed");
                    DailyLoginQuestClaimResult again = DailyLoginQuestsService.ClaimLogin(MyriadOfDragons.Data.SaveManager.SaveData, ServerClock.UtcNow);      // the screen is gone after CLAIM; the service is what a second press would reach
                    Assert.AreNotEqual(DailyLoginQuestClaimStatus.Applied, again.Status, "a second claim today is refused");
                    Assert.AreEqual(gold1, MyriadOfDragons.Data.SaveManager.SaveData.gold, "no Gold from a repeat");
                    Assert.AreEqual(gems1, MyriadOfDragons.Data.SaveManager.SaveData.gems, "no Gems from a repeat");
                }
            }
            finally
            {
                DailyLoginQuestsPresenter.PopupLayout = prior;
                MyriadOfDragons.Metagame.LocalSandboxState back = MyriadOfDragons.Metagame.LocalSandboxState.Load(); back.dailyLoginClaimUtcDate = sandboxClaimDay ?? string.Empty; back.Save();
            }
        }

        private static int ShownAmount(Transform root, string name)
        {
            Text t = TextNamed(root, name);
            if (t == null) return 0;
            string d = new string(t.text.Where(char.IsDigit).ToArray());
            return d.Length == 0 ? 0 : int.Parse(d);
        }

        // ---------------------------------------------------------------- 4. Evolution Permit CLAIM WEEKLY

        private sealed class OnePermitGateway : MyriadOfDragons.Empire.IPermitWeekKeyGateway
        {
            public int Claims;
            public System.Threading.Tasks.Task<MyriadOfDragons.Empire.PermitStatusResult> GetStatusAsync(string a, System.Threading.CancellationToken c) { return System.Threading.Tasks.Task.FromResult(new MyriadOfDragons.Empire.PermitStatusResult { currentWeekKey = "p2672w1", claimedThisWeek = Claims > 0, weeklyRate = 1, hoardCap = 9 }); }
            public System.Threading.Tasks.Task<MyriadOfDragons.Empire.PermitClaimResult> ClaimWeeklyAsync(string a, System.Threading.CancellationToken c)
            {
                Claims++;
                return System.Threading.Tasks.Task.FromResult(Claims == 1 ? new MyriadOfDragons.Empire.PermitClaimResult { success = true, granted = 1, balance = 1, weekKey = "p2672w1" } : new MyriadOfDragons.Empire.PermitClaimResult { success = false, alreadyClaimed = true, weekKey = "p2672w1" });
            }
        }

        [Test]
        public void PermitClaimWeekly_Tap_GrowsOwnedByOne_AndTheButtonDisables()
        {
            var gw = new OnePermitGateway();
            ShopPresenter shop = null;
            using (var r = new Rig(false, rr =>
            {
                shop = rr.Host("P2672Permit").AddComponent<ShopPresenter>();
                shop.SetPermitGatewayForTests(gw);
                shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
                shop.SelectTabForTests(2);
            }))
            {
                PlayerProfile p = SaveSystem.CurrentProfile;
                int before = p.ascensionPermitBalance;
                Button claim = r.Find("Btn_PermitClaim");
                Assert.IsNotNull(claim, "CLAIM WEEKLY is on the Supplies page");
                Assert.IsTrue(claim.interactable, "CLAIM WEEKLY is armed before the claim");
                r.Tap(claim, "CLAIM WEEKLY");
                Assert.AreEqual(1, gw.Claims, "the tap reached the claim");
                Assert.AreEqual(before + 1, p.ascensionPermitBalance, "the profile's permits grew by 1");
                Text owned = TextNamed(GameObject.Find("ShopCanvas").transform, "PermitBalance");
                Assert.IsNotNull(owned);
                StringAssert.Contains("Owned: " + (before + 1) + " /", owned.text, "the OWNED line shows the new count: " + owned.text);
                Assert.IsFalse(claim.interactable, "after the claim the button is disabled");
            }
        }
    }
}
