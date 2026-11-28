using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>GUILDUI click-through tests at the owner's window size: the Guild Research CONTRIBUTE states (greyed with a reason / rank pips fill and the number counts down),
    /// every Guild Hall tile opens its screen and every screen's BACK or CLOSE returns to the hall. Taps are real: the raycast at the button centre, then pointerDown/Up/Click through ExecuteEvents.</summary>
    public class GuildScreensClickTests
    {
        private const int AW = 1257, AH = 707;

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
                typeof(MockProofCapture).GetMethod("OwnerProfile", nonPublic).Invoke(Mp, new object[] { true });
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

            public IEnumerable<Button> Buttons()
            {
                Prepare();
                foreach (Canvas cv in Canvases) foreach (Button b in cv.GetComponentsInChildren<Button>(false)) if (b != null && b.isActiveAndEnabled) yield return b;
            }

            public Button Find(string name, Func<Button, bool> where = null)
            {
                foreach (Button b in Buttons()) if (b.name == name && (where == null || where(b))) return b;
                return null;
            }

            public Camera CamOf(Component c) { Canvas cv = c.GetComponentInParent<Canvas>().rootCanvas; return cv.worldCamera != null ? cv.worldCamera : Cam; }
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
                Vector2 sp = Centre(b);
                List<RaycastResult> hits = HitsAt(sp);
                if (hits.Count == 0) Assert.Fail(what + ": nothing at the centre " + sp + " (the tap does nothing)");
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
                typeof(MockProofCapture).GetMethod("OwnerFlags", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Mp, new object[] { null });      // a screen change may reset the flags: reapply them for the next tap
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

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p;
            return p;
        }

        private static Transform Named(Scene s, string name)
        {
            foreach (Canvas cv in s.Canvases) foreach (Transform t in cv.GetComponentsInChildren<Transform>(false)) if (t.name == name) return t;
            return null;
        }

        private static string TextOf(Scene s, string name) { Transform t = Named(s, name); Text x = t == null ? null : t.GetComponent<Text>(); return x == null ? null : x.text; }

        private static int FilledPips(Scene s, string parentName)
        {
            Transform p = Named(s, parentName);
            int n = 0;
            if (p == null) return -1;
            foreach (Transform c in p) if (c.name.StartsWith("Pip")) { Image fill = c.Find("Fill").GetComponent<Image>(); if (fill.color.b > 0.9f && fill.color.r < 0.4f) n++; }
            return n;
        }

        private static string ButtonSprite(Button b) { Image i = b.GetComponent<Image>(); return i != null && i.sprite != null ? i.sprite.name : string.Empty; }

        private static void WithSession(int contribution, int citadel, Action body)
        {
            string before = JsonUtility.ToJson(GuildResearchSandbox.LoadSession());
            try
            {
                GuildResearchSession seeded = new GuildResearchSession { contribution = contribution, citadelLevel = citadel };
                GuildResearchSandbox.SaveSession(seeded);
                body();
            }
            finally { GuildResearchSandbox.SaveSession(JsonUtility.FromJson<GuildResearchSession>(before)); }
        }

        private static Scene ResearchScene()
        {
            return new Scene(sc =>
            {
                Canvas cv = UISharedFoundation.CreateScreenCanvas("GuildUiResearchCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(sc.Host("GuildUiResearch").transform, false);
                GuildResearchPresenter.Open(cv.transform, () => { });
            });
        }

        // ---------------------------------------------------------------- guild research

        [Test]
        public void Research_WithNothingToSpend_ButtonIsGrey_ShowsTheReason_AndTheTapExplainsIt()
        {
            WithSession(0, 5, () =>
            {
                using (var s = ResearchScene())
                {
                    Button contribute = s.Find("CONTRIBUTE");
                    Assert.IsNotNull(contribute, "CONTRIBUTE exists");
                    StringAssert.Contains("Grey", ButtonSprite(contribute), "the button wears the disabled (grey) piece when the player cannot afford a rank");
                    StringAssert.Contains("Needs", TextOf(s, "Reason") ?? string.Empty, "the reason is written under the button");
                    StringAssert.Contains("25", TextOf(s, "Reason"), "the reason names the cost");
                    Assert.AreEqual(0, FilledPips(s, "GuildResearchDetail"), "no rank pip is filled yet");
                    s.Tap(contribute, "CONTRIBUTE with 0 contribution");
                    Assert.AreEqual(0, GuildResearchSandbox.LoadSession().contribution, "nothing was spent");
                    Assert.AreEqual(0, GuildResearchSandbox.CurrentRank(GuildResearchSandbox.LoadSession(), "COOP-01"), "no rank was bought");
                    string status = TextOf(s, "ResearchStatus");
                    Assert.IsNotNull(status, "the tap answers with a visible line");
                    StringAssert.Contains("Needs", status);
                    StringAssert.Contains("Grey", ButtonSprite(s.Find("CONTRIBUTE")), "still grey after the tap");
                }
            });
        }

        [Test]
        public void Research_WithEnoughContribution_ButtonIsBlue_TapFillsAPip_AndTheNumberGoesDown()
        {
            WithSession(200, 5, () =>
            {
                using (var s = ResearchScene())
                {
                    Button contribute = s.Find("CONTRIBUTE");
                    StringAssert.Contains("Blue", ButtonSprite(contribute), "the button is blue when a rank can be bought");
                    Assert.AreEqual("200", TextOf(s, "AvailableNumber"));
                    Assert.AreEqual(0, FilledPips(s, "GuildResearchDetail"));
                    s.Tap(contribute, "CONTRIBUTE with 200 contribution");
                    var after = GuildResearchSandbox.LoadSession();
                    Assert.AreEqual(1, GuildResearchSandbox.CurrentRank(after, "COOP-01"), "rank 1 bought");
                    Assert.Less(after.contribution, 200, "the contribution was spent");
                    Assert.AreEqual(after.contribution.ToString("N0"), TextOf(s, "AvailableNumber"), "the visible number shows what is left");
                    Assert.AreEqual(1, FilledPips(s, "GuildResearchDetail"), "one rank pip is filled in the detail panel");
                    Assert.AreEqual(1, FilledPips(s, "COOP-01"), "and in the research row");
                    StringAssert.Contains("rank", (TextOf(s, "ResearchStatus") ?? string.Empty).ToLowerInvariant());
                }
            });
        }

        [Test]
        public void Research_RowTap_SelectsThatResearch_AndTheSecondOneExplainsItsPrerequisite()
        {
            WithSession(500, 5, () =>
            {
                using (var s = ResearchScene())
                {
                    var host = UnityEngine.Object.FindFirstObjectByType<GuildResearchPresenter>();
                    Assert.AreEqual("COOP-01", host.SelectedIdForTests);
                    s.Tap(s.Find("COOP-02"), "research row COOP-02");
                    Assert.AreEqual("COOP-02", host.SelectedIdForTests, "tapping a row selects it");
                    StringAssert.Contains("rank 1 first", TextOf(s, "Reason") ?? string.Empty, "COOP-02 needs COOP-01 first and says so");
                    StringAssert.Contains("Grey", ButtonSprite(s.Find("CONTRIBUTE")));
                    s.Tap(s.Find("DEV-01"), "research row DEV-01");
                    Assert.AreEqual("DEV-01", host.SelectedIdForTests);
                }
            });
        }

        [Test]
        public void Research_Back_ClosesTheScreen()
        {
            WithSession(0, 5, () =>
            {
                int closed = 0;
                using (var s = new Scene(sc =>
                {
                    Canvas cv = UISharedFoundation.CreateScreenCanvas("GuildUiResearchCanvasB", new Vector2(1920, 1080)); cv.transform.SetParent(sc.Host("GuildUiResearchB").transform, false);
                    GuildResearchPresenter.Open(cv.transform, () => closed++);
                }))
                {
                    s.Tap(s.Find("Btn_Back"), "research BACK");
                    Assert.AreEqual(1, closed, "BACK runs the close callback");
                    Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GuildResearchPresenter>(), "the research screen is gone");
                }
            });
        }

        // ---------------------------------------------------------------- guild hall tiles and their screens

        private static Scene HallScene(Action onBack)
        {
            return new Scene(sc => { var g = sc.Host("GuildUiHall").AddComponent<GuildHallEntryPresenter>(); g.Initialize(onBack: onBack); });
        }

        /// <summary>Tile name, a check that its screen is open, the button that closes it (name; null = the one under the screen named by closeUnder), and a check that the hall is back.</summary>
        private static void HallTileOpensAndReturns(string tile, Func<Scene, bool> open, string closeName)
        {
            int leftHall = 0;
            using (var s = HallScene(() => leftHall++))
            {
                Assert.IsNotNull(s.Find(tile), "the hall shows " + tile);
                s.Tap(s.Find(tile), tile);
                Assert.IsTrue(open(s), tile + " opened its screen");
                Button close = FindClose(s, closeName);
                Assert.IsNotNull(close, tile + ": the screen has a BACK/CLOSE (" + closeName + ")");
                s.Tap(close, tile + " close");
                Assert.AreEqual(0, leftHall, tile + ": closing the screen returns to the Guild Hall (it must not leave the hall)");
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GuildResearchPresenter>(), "no research screen is left behind");
                Assert.IsNotNull(s.Find("Tile_Management"), tile + ": the hall tiles are back and tappable");
            }
        }

        private static Button FindClose(Scene s, string name)
        {
            Button best = null;
            foreach (Button b in s.Buttons()) if (b.name == name) best = b;      // the last one in hierarchy order is the one on top
            return best;
        }

        [Test] public void Hall_MembersTile_OpensMembers_AndBackReturns() => HallTileOpensAndReturns("Tile_Management", s => UnityEngine.Object.FindFirstObjectByType<GuildHallManagementPresenter>() != null, "Btn_Back");
        [Test] public void Hall_ResearchTile_OpensResearch_AndBackReturns() => WithSession(0, 5, () => HallTileOpensAndReturns("Tile_Research", s => UnityEngine.Object.FindFirstObjectByType<GuildResearchPresenter>() != null, "Btn_Back"));
        [Test] public void Hall_DonationsTile_OpensDonations_AndCloseReturns() => HallTileOpensAndReturns("Tile_Donations", s => Named(s, "DonationsTitle") != null, "Btn_TilePanelClose");
        [Test] public void Hall_EmbassyTile_OpensEmbassy_AndCloseReturns() => HallTileOpensAndReturns("Tile_EmbassyHelp", s => Named(s, "TilePanelBox") != null && Named(s, "DonationsTitle") == null, "Btn_TilePanelClose");
        [Test] public void Hall_StoreTile_OpensStore_AndBackReturns() => HallTileOpensAndReturns("Tile_GuildStore", s => Named(s, "GuildStoreView") != null, "Btn_StoreBack");
        [Test] public void Hall_RankingsTile_OpensRankings_AndBackReturns() => HallTileOpensAndReturns("Tile_Rankings", s => UnityEngine.Object.FindFirstObjectByType<Cc10FrontierPresenter>() != null, "Btn_Back");
        [Test] public void Hall_ExpeditionButton_OpensExpedition_AndBackReturns() => HallTileOpensAndReturns("Btn_EntryAction", s => UnityEngine.Object.FindFirstObjectByType<GuildExpeditionPresenter>() != null, "Btn_Back");
    }
}
