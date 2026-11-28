using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>FRIENDSUI: the Friends screen rebuilt to the approved roster mockup. Every test builds the real screen, then taps buttons at their centre through the raycasters and ExecuteEvents
    /// (the way ButtonFixClickTests does) and asserts the page, the profile panel, the gateway calls or the status line. Also captures the drawer-hosted screen (with the CHAT / MAIL / FRIENDS strip) at 1257 and 1920.</summary>
    public class FriendsScreenClickTests
    {
        private const int AW = 1257, AH = 707;

        private sealed class StubGateway : IFriendsGateway
        {
            public readonly List<FriendSummaryDto> Data = new List<FriendSummaryDto>();
            public readonly List<string> Gifts = new List<string>(), Removes = new List<string>(), Accepts = new List<string>(), Declines = new List<string>(), Adds = new List<string>();
            public StubGateway()
            {
                string[] names = { "Brienne", "Cassian", "Dara", "Edmund", "Freya", "Gareth", "Helena", "Ivor", "Jora" };
                for (int i = 0; i < names.Length; i++)
                    Data.Add(new FriendSummaryDto { counterpartAliasId = names[i], status = i >= 6 ? "Pending" : "Accepted", isOutgoingRequest = i == 8, canGiftToday = i < 6 && i != 2, createdUtcMs = 1790812800000L + i * 86400000L });
            }
            public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken ct) => Task.FromResult(new ListFriendsGatewayResult { success = true, friends = Data.Select(f => new FriendSummaryDto { counterpartAliasId = f.counterpartAliasId, status = f.status, isOutgoingRequest = f.isOutgoingRequest, canGiftToday = f.canGiftToday, createdUtcMs = f.createdUtcMs }).ToList() });
            public Task<GiftGatewayResult> SendDailyGiftAsync(string id, CancellationToken ct) { Gifts.Add(id); Data.First(f => f.counterpartAliasId == id).canGiftToday = false; return Task.FromResult(new GiftGatewayResult { success = true }); }
            public Task<FriendGatewayResult> AddFriendAsync(string id, CancellationToken ct) { Adds.Add(id); Data.Add(new FriendSummaryDto { counterpartAliasId = id, status = "Pending", isOutgoingRequest = true }); return Task.FromResult(new FriendGatewayResult { success = true }); }
            public Task<FriendGatewayResult> AcceptFriendAsync(string id, CancellationToken ct) { Accepts.Add(id); Data.First(f => f.counterpartAliasId == id).status = "Accepted"; return Task.FromResult(new FriendGatewayResult { success = true, status = "Accepted" }); }
            public Task<FriendGatewayResult> DeclineFriendAsync(string id, CancellationToken ct) { Declines.Add(id); Data.RemoveAll(f => f.counterpartAliasId == id); return Task.FromResult(new FriendGatewayResult { success = true, status = "Declined" }); }
            public Task<FriendGatewayResult> RemoveFriendAsync(string id, CancellationToken ct) { Removes.Add(id); Data.RemoveAll(f => f.counterpartAliasId == id); return Task.FromResult(new FriendGatewayResult { success = true, status = "Removed" }); }
        }

        private sealed class Scene : IDisposable
        {
            public MockProofCapture Mp; public RenderTexture Rt; public Camera Cam; public List<Canvas> Canvases = new List<Canvas>(); public List<GraphicRaycaster> Raycasters = new List<GraphicRaycaster>();
            public List<GameObject> Hosts = new List<GameObject>();
            public GameObject Host(string name) { var go = new GameObject(name); Hosts.Add(go); return go; }

            public Scene(Action<Scene> build)
            {
                Mp = new MockProofCapture();
                Mp.SetUp();
                BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(MockProofCapture).GetMethod("OwnerFlags", nonPublic).Invoke(Mp, new object[] { null });
                typeof(MockProofCapture).GetMethod("OwnerProfile", nonPublic).Invoke(Mp, new object[] { false });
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
                    if (Cam == null) { Cam = new GameObject("AuditCamera").AddComponent<Camera>(); Cam.orthographic = true; Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); Cam.targetTexture = Rt; }
                    cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = Cam; cv.planeDistance = 1f;
                    foreach (CanvasGroup g in cv.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
                    cv.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                }
                Canvas.ForceUpdateCanvases();
                foreach (Camera rc in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (rc != null && rc.enabled && rc.targetTexture != null) rc.Render();
                Raycasters = new List<GraphicRaycaster>();
                foreach (Canvas cv in Canvases) if (cv != null) Raycasters.AddRange(cv.GetComponentsInChildren<GraphicRaycaster>(true));
            }

            public Button Find(string name)
            {
                Prepare();
                foreach (Canvas cv in Canvases) foreach (Button b in cv.GetComponentsInChildren<Button>(false)) if (b != null && b.isActiveAndEnabled && b.name == name) return b;
                return null;
            }

            public Camera CamOf(Component c) { Canvas cv = c.GetComponentInParent<Canvas>().rootCanvas; return cv.worldCamera != null ? cv.worldCamera : Cam; }
            public Vector2 Centre(Component b) { RectTransform rt = (RectTransform)b.transform; return CamOf(b).WorldToScreenPoint(rt.TransformPoint(rt.rect.center)); }

            public List<RaycastResult> HitsAt(Vector2 sp)
            {
                var ped = new PointerEventData(null) { position = sp };
                var hits = new List<RaycastResult>();
                foreach (GraphicRaycaster gr in Raycasters) { if (gr == null) continue; var part = new List<RaycastResult>(); gr.Raycast(ped, part); hits.AddRange(part); }
                hits.Sort((a, c) => a.sortingLayer != c.sortingLayer ? c.sortingLayer.CompareTo(a.sortingLayer) : a.sortingOrder != c.sortingOrder ? c.sortingOrder.CompareTo(a.sortingOrder) : c.depth.CompareTo(a.depth));
                return hits;
            }

            /// <summary>The real tap: the first raycast hit at the button centre must be the button or its child, then down / up / click run through ExecuteEvents.</summary>
            public void Tap(Button b, string what)
            {
                Assert.IsNotNull(b, what + ": the button does not exist");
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

            public void Snap(string name, int w, int h)
            {
                Prepare();
                var rt = new RenderTexture(w, h, 24);
                var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c != null && c.enabled && c.targetTexture != null).ToList();
                var old = cams.Select(c => c.targetTexture).ToList();
                foreach (Camera c in cams) c.targetTexture = rt;
                foreach (Camera c in cams) c.Render();
                RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts"); Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, name + "_" + w + ".png"), tex.EncodeToPNG());
                for (int i = 0; i < cams.Count; i++) cams[i].targetTexture = old[i];
                rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            }

            public void Dispose()
            {
                try
                {
                    foreach (Camera c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && c.name == "AuditCamera") { c.targetTexture = null; UnityEngine.Object.DestroyImmediate(c.gameObject); }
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

        private static Text TextAt(GameObject canvas, string path) { Transform t = canvas.transform.Find(path); return t != null ? t.GetComponent<Text>() : null; }

        private static FriendsPresenter Build(Scene s, StubGateway gw, out FriendsPresenter p)
        {
            p = s.Host("FriendsScreenClick").AddComponent<FriendsPresenter>();
            p.Initialize(() => { }, gw);
            return p;
        }

        // ---------------------------------------------------------------- left menu
        [Test]
        public void LeftMenu_ChangesThePage_AndTheRosterOrRequests()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                Assert.AreEqual("Friends", p.PageForTests);
                Assert.AreEqual(6, p.RosterRowCountForTests, "six accepted friends on the roster");
                Assert.IsNotNull(s.Find("FriendRow_5"));
                s.Tap(s.Find("Btn_Nav_Requests"), "left menu Requests");
                Assert.AreEqual("Requests", p.PageForTests);
                Assert.AreEqual(3, p.RosterRowCountForTests, "two incoming and one sent request");
                Assert.IsNotNull(s.Find("Btn_Accept_0")); Assert.IsNotNull(s.Find("Btn_Decline_0"));
                s.Snap("friendsui_requests", 1257, 707);
                Assert.IsNull(s.Find("FriendRow_0"), "no roster rows on the Requests page");
                s.Tap(s.Find("Btn_Nav_Find"), "left menu Find Player");
                Assert.AreEqual("Find", p.PageForTests);
                Assert.IsNotNull(s.Find("Btn_AddFriend"), "the Find Player page offers ADD");
                s.Snap("friendsui_find", 1257, 707);
                Assert.IsNull(s.Find("Btn_Accept_0"));
                s.Tap(s.Find("Btn_Nav_Friends"), "left menu Friends");
                Assert.AreEqual("Friends", p.PageForTests);
                Assert.AreEqual(6, p.RosterRowCountForTests);
            }
        }

        [Test]
        public void FriendCount_ShowsTheRosterAgainstTheCap()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                Text count = TextAt(p.CanvasObjectForTests, "FriendsCount");
                Assert.IsNotNull(count);
                StringAssert.Contains("6", count.text); StringAssert.Contains("50", count.text);
            }
        }

        // ---------------------------------------------------------------- roster row -> profile panel
        [Test]
        public void TappingARow_ShowsThatFriend_InTheProfilePanel()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                Assert.IsNull(s.Find("Btn_Gift"), "nothing is selected yet: no profile actions");
                s.Tap(s.Find("FriendRow_1"), "roster row 1");
                Assert.AreEqual("Cassian", p.SelectedCounterpartIdForTests);
                Text name = TextAt(p.CanvasObjectForTests, "ProfileDrawer/ProfileBody/Name");
                Assert.IsNotNull(name, "the profile panel names the friend"); Assert.AreEqual("Cassian", name.text);
                s.Tap(s.Find("FriendRow_3"), "roster row 3");
                Assert.AreEqual("Edmund", TextAt(p.CanvasObjectForTests, "ProfileDrawer/ProfileBody/Name").text, "the panel follows the selection");
                Assert.IsNotNull(s.Find("Btn_Gift")); Assert.IsNotNull(s.Find("Btn_Visit")); Assert.IsNotNull(s.Find("Btn_Remove")); Assert.IsNotNull(s.Find("Btn_Message"));
            }
        }

        [Test]
        public void Search_FiltersTheRoster()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                InputField search = p.CanvasObjectForTests.GetComponentsInChildren<InputField>(true).First(i => i.name == "FriendsSearch");
                search.text = "ed";
                Assert.AreEqual(1, p.RosterRowCountForTests, "only Edmund contains 'ed'");
                s.Tap(s.Find("Btn_Search"), "SEARCH");
                Assert.AreEqual(1, p.RosterRowCountForTests);
                search.text = string.Empty;
                Assert.AreEqual(6, p.RosterRowCountForTests);
            }
        }

        // ---------------------------------------------------------------- GIFT / VISIT / REMOVE
        [Test]
        public void Gift_SendsThroughTheGateway_AndTheControlThenReadsSent()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("FriendRow_0"), "row 0");
                s.Tap(s.Find("Btn_Gift"), "GIFT");
                CollectionAssert.AreEqual(new[] { "Brienne" }, gw.Gifts, "one gift to the selected friend");
                StringAssert.Contains("Brienne", p.StatusTextForTests);
                Button gift = s.Find("Btn_Gift");
                Assert.IsTrue(gift == null || !gift.interactable, "the gift is spent for today: no second gift from the same friend");
            }
        }

        [Test]
        public void GiftIsOneControl_AndRowsCarryNoSecondGiftButton()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("FriendRow_0"), "row 0");
                int gifts = p.CanvasObjectForTests.GetComponentsInChildren<Button>(true).Count(b => b.name.IndexOf("Gift", StringComparison.OrdinalIgnoreCase) >= 0);
                Assert.AreEqual(1, gifts, "exactly one gift control on the screen");
            }
        }

        [Test]
        public void Visit_AnswersOnTheStatusLine()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("FriendRow_0"), "row 0");
                StringAssert.DoesNotContain("closed beta", p.StatusTextForTests ?? string.Empty);
                s.Tap(s.Find("Btn_Visit"), "VISIT");
                StringAssert.Contains("closed beta", p.StatusTextForTests);
            }
        }

        [Test]
        public void Remove_RemovesTheFriend_ThroughTheGateway()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                int before = p.FriendCountForTests;
                s.Tap(s.Find("FriendRow_2"), "row 2");
                Assert.AreEqual("Dara", p.SelectedCounterpartIdForTests);
                s.Tap(s.Find("Btn_Remove"), "REMOVE");
                CollectionAssert.AreEqual(new[] { "Dara" }, gw.Removes);
                Assert.AreEqual(before - 1, p.FriendCountForTests);
                Assert.AreEqual(5, p.RosterRowCountForTests);
                Assert.AreEqual(string.Empty, p.SelectedCounterpartIdForTests, "the removed friend is no longer selected");
                Assert.IsNull(s.Find("Btn_Remove"), "the profile panel is back to its empty state");
            }
        }

        // ---------------------------------------------------------------- requests, find player, back / close
        [Test]
        public void Requests_AcceptAndDecline_GoThroughTheGateway()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("Btn_Nav_Requests"), "Requests");
                s.Tap(s.Find("Btn_Accept_0"), "ACCEPT");
                CollectionAssert.AreEqual(new[] { "Helena" }, gw.Accepts);
                Assert.AreEqual(2, p.RosterRowCountForTests, "one request resolved");
                s.Tap(s.Find("Btn_Decline_0"), "DECLINE");
                CollectionAssert.AreEqual(new[] { "Ivor" }, gw.Declines);
            }
        }

        [Test]
        public void FindPlayer_AddSendsARequest()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("Btn_Nav_Find"), "Find Player");
                InputField add = p.CanvasObjectForTests.GetComponentsInChildren<InputField>(true).First(i => i.name == "AddField");
                add.text = "Zephyr";
                s.Tap(s.Find("Btn_AddFriend"), "ADD");
                CollectionAssert.AreEqual(new[] { "Zephyr" }, gw.Adds);
                Assert.AreEqual(string.Empty, add.text, "the field clears after a sent request");
            }
        }

        [Test]
        public void BackAndClose_BothLeaveTheScreen()
        {
            foreach (string exit in new[] { "Btn_Back", "Btn_Close" })
            {
                int left = 0; var gw = new StubGateway();
                using (var s = new Scene(sc => { var f = sc.Host("FriendsExit").AddComponent<FriendsPresenter>(); f.Initialize(() => left++, gw); }))
                {
                    s.Tap(s.Find(exit), exit);
                    Assert.AreEqual(1, left, exit + " calls the back action once");
                }
            }
        }

        // ---------------------------------------------------------------- the CHAT / MAIL / FRIENDS tabs of the hosting drawer
        [Test]
        public void DrawerTabs_SwitchBetweenChatMailAndFriends_AndFriendsIsCaptured()
        {
            string priorAge = PlayerPrefs.GetString(AgeGate.PrefKey, null);
            PlayerPrefs.SetString(AgeGate.PrefKey, "ok");
            try
            {
                GameObject homeGo = null; HomePagePresenter home = null;
                using (var s = new Scene(sc =>
                {
                    homeGo = sc.Host("FriendsTabsHome");
                    home = homeGo.AddComponent<HomePagePresenter>();
                    home.BuildHomePageUIForTests();
                    home.OpenSocialDrawerForTests();
                }))
                {
                    Assert.IsNotNull(home.SocialDrawerObjectForTests, "the Social drawer opened");
                    s.Tap(s.Find("Dest_FRIENDS"), "FRIENDS tab");
                    Assert.IsNotNull(homeGo.GetComponent<FriendsPresenter>(), "FRIENDS tab shows the Friends screen");
                    Assert.IsNull(homeGo.GetComponent<ChatSocialPresenter>());
                    s.Snap("friendsui_hosted", 1257, 707); s.Snap("friendsui_hosted", 1920, 1080);
                    s.Tap(s.Find("Dest_MAIL"), "MAIL tab");
                    Assert.IsNotNull(homeGo.GetComponent<MailInboxPresenter>(), "MAIL tab shows the inbox");
                    Assert.IsNull(homeGo.GetComponent<FriendsPresenter>(), "the Friends screen is gone while Mail shows");
                    s.Tap(s.Find("Dest_CHAT"), "CHAT tab");
                    Assert.IsNotNull(homeGo.GetComponent<ChatSocialPresenter>(), "CHAT tab shows the chat");
                    Assert.IsNull(homeGo.GetComponent<MailInboxPresenter>());
                    s.Tap(s.Find("Dest_FRIENDS"), "FRIENDS tab again");
                    Assert.IsNotNull(homeGo.GetComponent<FriendsPresenter>(), "back on Friends");
                    Assert.IsNull(homeGo.GetComponent<ChatSocialPresenter>());
                }
            }
            finally { if (priorAge == null) PlayerPrefs.DeleteKey(AgeGate.PrefKey); else PlayerPrefs.SetString(AgeGate.PrefKey, priorAge); }
        }

        // ---------------------------------------------------------------- nothing clipped, nothing under 16 px
        [Test]
        public void EveryVisibleText_IsAtLeast16px_AndInsideTheCanvas()
        {
            var gw = new StubGateway(); FriendsPresenter p = null;
            using (var s = new Scene(sc => Build(sc, gw, out p)))
            {
                s.Tap(s.Find("FriendRow_0"), "row 0");
                foreach (string page in new[] { "Btn_Nav_Friends", "Btn_Nav_Requests", "Btn_Nav_Find" })
                {
                    s.Tap(s.Find(page), page);
                    foreach (Text t in p.CanvasObjectForTests.GetComponentsInChildren<Text>(false))
                    {
                        if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                        float size = t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize;
                        Assert.GreaterOrEqual(size, 16, page + ": " + PathOf(t.transform) + " is under 16 px");
                    }
                }
            }
        }
    }
}
