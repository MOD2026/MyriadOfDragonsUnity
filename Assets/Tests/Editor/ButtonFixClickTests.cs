using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// BTNFIX click-through tests at the owner's window size (1257x707). Each test builds a real screen through the MockProofCapture Owner_ builders (by reflection, like ButtonAuditTests), raycasts at the button CENTRE through every GraphicRaycaster
    /// (sorted the way the EventSystem sorts), asserts the first hit is the button (or one of its children) and then sends a real pointerClick through ExecuteEvents, asserting a visible effect (page changed, state changed, popup opened), not just "no exception".
    /// </summary>
    public class ButtonFixClickTests
    {
        private const int AW = 1257, AH = 707;

        [SetUp, TearDown]
        public void NoStoryOverlayLeftBehind()
        {      // P2677: a Story overlay (and the STORY test seam) from one test must never be on screen in the next
            AvatarPresenter.StoryPlayerOverrideForTests = null; EmpireHomeHint.ResetForTests();
            foreach (GameObject h in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (h != null && h.name == "StoryOverlayHost") UnityEngine.Object.DestroyImmediate(h);
        }

        private sealed class Scene : IDisposable
        {
            public MockProofCapture Mp; public RenderTexture Rt; public Camera Cam; public List<Canvas> Canvases = new List<Canvas>(); public List<GraphicRaycaster> Raycasters = new List<GraphicRaycaster>();

            public List<GameObject> Hosts = new List<GameObject>();
            public GameObject Host(string name) { var go = new GameObject(name); Hosts.Add(go); return go; }

            /// <summary>A screen built by the test itself (so it can wire callbacks and read presenter state), under the flags and profile the owner harness uses.</summary>
            public Scene(bool richProfile, Action<Scene> build)
            {
                Mp = new MockProofCapture();
                Mp.SetUp();
                BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(MockProofCapture).GetMethod("OwnerFlags", nonPublic).Invoke(Mp, new object[] { null });
                typeof(MockProofCapture).GetMethod("OwnerProfile", nonPublic).Invoke(Mp, new object[] { richProfile });
                build(this);
                Prepare();
            }

            public Scene(string owner, params object[] extra)
            {
                Mp = new MockProofCapture();
                Mp.SetUp();
                MethodInfo m = typeof(MockProofCapture).GetMethod("Owner_" + owner, BindingFlags.Public | BindingFlags.Instance);
                Assert.IsNotNull(m, "no Owner_" + owner + " builder");
                ParameterInfo[] ps = m.GetParameters();
                var args = new object[ps.Length];
                int e = 0;
                for (int i = 0; i < ps.Length; i++) args[i] = ps[i].Name == "w" ? AW : ps[i].Name == "h" ? AH : extra[e++];
                try { m.Invoke(Mp, args); }
                catch (TargetInvocationException tie) { throw new Exception("builder " + owner + " threw " + tie.InnerException, tie.InnerException); }
                typeof(MockProofCapture).GetMethod("OwnerFlags", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Mp, new object[] { null });      // the builder resets the shipped flags when it returns; a tap must run under them again (Dispose resets)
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
                foreach (Camera rc in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (rc != null && rc.enabled && rc.targetTexture != null) rc.Render();      // a render pass is what registers the graphics with their canvas (depth) so the raycaster sees them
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

            /// <summary>The real tap: the first raycast hit at the button centre must be the button or its child, then pointerClick runs through ExecuteEvents up the hierarchy.</summary>
            public void Tap(Button b, string what)
            {
                Vector2 sp = Centre(b);
                List<RaycastResult> hits = HitsAt(sp);
                if (hits.Count == 0) Assert.Fail(what + ": nothing at the centre " + sp + " (the tap does nothing)" + "\n" + Diag(this, b));
                GameObject top = hits[0].gameObject;
                if (!(top.transform == b.transform || top.transform.IsChildOf(b.transform))) Assert.Fail(what + ": the centre hits " + PathOf(top.transform) + ", not the button" + "\n" + Diag(this, b));
                Assert.IsTrue(b.IsInteractable(), what + ": the button is not interactable");
                var ped = new PointerEventData(EventSystem.current) { position = sp, button = PointerEventData.InputButton.Left, pointerCurrentRaycast = hits[0], pointerPressRaycast = hits[0] };
                ped.pointerPress = top; ped.rawPointerPress = top; ped.pointerEnter = top; ped.clickCount = 1;
                GameObject down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(top); if (down != null) ExecuteEvents.Execute(down, ped, ExecuteEvents.pointerDownHandler);
                GameObject up = ExecuteEvents.GetEventHandler<IPointerUpHandler>(top); if (up != null) ExecuteEvents.Execute(up, ped, ExecuteEvents.pointerUpHandler);
                GameObject click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);      // found first, then executed: a click that destroys its own screen must not be walked after (ExecuteHierarchy touches the destroyed object)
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

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p;
            return p;
        }

        /// <summary>Why a tap at the centre of this button may do nothing (written to artifacts/btnfix_diag.txt).</summary>
        private static string Diag(Scene s, Button b)
        {
            var sb = new StringBuilder();
            Vector2 sp = s.Centre(b);
            sb.AppendLine("BUTTON " + PathOf(b.transform) + " interactable=" + b.IsInteractable() + " centre=" + sp + " rect=" + ((RectTransform)b.transform).rect);
            Graphic tg = b.targetGraphic;
            sb.AppendLine("  targetGraphic=" + (tg == null ? "NULL" : tg.GetType().Name + " raycastTarget=" + tg.raycastTarget + " enabled=" + tg.enabled + " alpha=" + tg.color.a + " cull=" + tg.canvasRenderer.cull + " cullTransparentMesh=" + tg.canvasRenderer.cullTransparentMesh + " depth=" + tg.depth));
            foreach (Graphic g in b.GetComponentsInChildren<Graphic>(true)) sb.AppendLine("  graphic " + PathOf(g.transform) + " " + g.GetType().Name + " raycast=" + g.raycastTarget + " enabled=" + g.enabled + " active=" + g.gameObject.activeInHierarchy + " alpha=" + g.color.a + " cullTM=" + g.canvasRenderer.cullTransparentMesh);
            for (Transform q = b.transform.parent; q != null; q = q.parent)
            {
                RectMask2D rm = q.GetComponent<RectMask2D>(); Mask mk = q.GetComponent<Mask>(); CanvasGroup cg = q.GetComponent<CanvasGroup>();
                if (rm != null || mk != null || (cg != null && (!cg.blocksRaycasts || !cg.interactable))) sb.AppendLine("  ancestor " + q.name + (rm != null ? " RectMask2D rect=" + RectOf((RectTransform)q) : "") + (mk != null ? " Mask" : "") + (cg != null ? " cg(blocks=" + cg.blocksRaycasts + ",inter=" + cg.interactable + ",alpha=" + cg.alpha + ")" : ""));
            }
            List<RaycastResult> hits = s.HitsAt(sp);
            sb.AppendLine("  hits(" + hits.Count + "): " + string.Join(" > ", hits.Take(5).Select(h => PathOf(h.gameObject.transform) + "[o" + h.sortingOrder + ",d" + h.depth + "]").ToArray()));
            return sb.ToString();
        }

        private static string RectOf(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return c[0] + ".." + c[2]; }

        private static void Dump(string text) { string d = Path.Combine(Directory.GetCurrentDirectory(), "artifacts"); Directory.CreateDirectory(d); File.AppendAllText(Path.Combine(d, "btnfix_diag.txt"), text); }

        private static Text TextNamed(Transform root, string name) { foreach (Text t in root.GetComponentsInChildren<Text>(true)) if (t.name == name) return t; return null; }
        private static T Presenter<T>() where T : UnityEngine.Object { return UnityEngine.Object.FindFirstObjectByType<T>(); }

        // ---------------------------------------------------------------- A. Shop GEMS tab

        [Test]
        public void ShopGems_EveryTabHit_IsWired_AndTheCurrentTabIsNotDead()
        {
            var switched = new List<int>();
            ShopGemsPresenter g = null;
            using (var s = new Scene(false, sc => { g = sc.Host("BtnfixShopGems").AddComponent<ShopGemsPresenter>(); g.Initialize(onTab: i => switched.Add(i)); }))
            {
                for (int i = 0; i < 3; i++) s.Tap(s.Find("TabHit_" + i), "shop gems TabHit_" + i);
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, switched, "tabs 0..2 switch their page");
                Assert.AreEqual(0, g.GemsTabTapCountForTests);
                Button gems = s.Find("TabHit_3");
                Assert.IsNotNull(gems, "the GEMS tab hit exists");
                s.Tap(gems, "shop gems TabHit_3");
                Assert.AreEqual(1, g.GemsTabTapCountForTests, "tapping the current GEMS tab is handled (it was a dead tap)");
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, switched, "the current tab does not switch to another page");
            }
        }

        // ---------------------------------------------------------------- B. Shop supplies CLAIM WEEKLY

        private sealed class StubPermitGateway : MyriadOfDragons.Empire.IPermitWeekKeyGateway
        {
            public int Claims;
            public System.Threading.Tasks.Task<MyriadOfDragons.Empire.PermitStatusResult> GetStatusAsync(string a, System.Threading.CancellationToken c) { return System.Threading.Tasks.Task.FromResult(new MyriadOfDragons.Empire.PermitStatusResult { currentWeekKey = "w1", claimedThisWeek = Claims > 0, weeklyRate = 3, hoardCap = 9 }); }
            public System.Threading.Tasks.Task<MyriadOfDragons.Empire.PermitClaimResult> ClaimWeeklyAsync(string a, System.Threading.CancellationToken c) { Claims++; return System.Threading.Tasks.Task.FromResult(new MyriadOfDragons.Empire.PermitClaimResult { success = true, granted = 3, balance = 3, weekKey = "w1" }); }
        }

        [Test]
        public void ShopSupplies_ClaimWeekly_CentreTapClaims()
        {
            var gw = new StubPermitGateway();
            ShopPresenter shop = null;
            using (var s = new Scene(false, sc =>
            {
                shop = sc.Host("BtnfixShop").AddComponent<ShopPresenter>();
                shop.SetPermitGatewayForTests(gw);
                shop.Initialize(MyriadOfDragons.Save.SaveSystem.CurrentProfile, onBackToHome: () => { });
                shop.SelectTabForTests(2);
            }))
            {
                Button claim = s.Find("Btn_PermitClaim");
                Assert.IsNotNull(claim, "the CLAIM WEEKLY button is on the Supplies page");
                s.Tap(claim, "CLAIM WEEKLY");
                Assert.AreEqual(1, gw.Claims, "the tap reaches the claim");
                Assert.IsFalse(claim.interactable, "after the claim the button is spent");
                Text status = TextNamed(claim.transform.parent, "PermitStatus");
                Assert.IsNotNull(status);
                Assert.IsTrue(status.text.Contains("Granted 3") || status.text == MyriadOfDragons.UI.StringTable.T("shoppresenter.weekly_claimed", "This week's claim is taken."), "the status says the claim happened: " + status.text);
            }
        }

        // ---------------------------------------------------------------- B. Formation SAVE / RECOMMENDED (text-only buttons had no graphic)

        [Test]
        public void Formation_Recommended_And_Save_CentreTaps_Work()
        {
            using (var s = new Scene("Formation"))
            {
                DeckBuilderPresenter d = Presenter<DeckBuilderPresenter>();
                Assert.IsNotNull(d);
                s.Tap(s.Find("Btn_Recommended"), "RECOMMENDED");
                Assert.Greater(d.FormationPreviewForTests.AllPlaced.Count(), 0, "RECOMMENDED fills the formation board");
                MyriadOfDragons.Save.PlayerProfile pr = MyriadOfDragons.Data.SaveManager.SaveData;
                pr.activeDeckCardIds.Clear();
                s.Tap(s.Find("Btn_SaveFormation"), "SAVE");
                Assert.Greater(pr.activeDeckCardIds.Count, 0, "SAVE writes the deck");
            }
        }

        // ---------------------------------------------------------------- B. Avatar EDIT DECK (the host assigns the callback after Initialize) and STORY

        [Test]
        public void Avatar_EditDeck_ArmedByALateCallback_AndTapOpensTheDeckBuilder()
        {
            int deck = 0;
            AvatarPresenter a = null;
            using (var s = new Scene(true, sc =>
            {
                a = sc.Host("BtnfixAvatar").AddComponent<AvatarPresenter>();
                a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
                a.OnOpenDeckBuilder = () => deck++;
                a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(2);
            }))
            {
                Button edit = s.Find(AvatarPresenter.EditDeckButtonName);
                Assert.IsNotNull(edit, "EDIT DECK exists on the Deck tab");
                s.Tap(edit, "EDIT DECK");
                Assert.AreEqual(1, deck, "EDIT DECK opens the deck builder");
            }
        }

        [Test]
        public void Avatar_Story_Tap_OpensTheStory_AboveTheAvatar()
        {
            AvatarPresenter a = null;
            using (var s = new Scene(true, sc =>
            {
                a = sc.Host("BtnfixAvatarStory").AddComponent<AvatarPresenter>();
                a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
                a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(0);
            }))
            {
                Button pill = s.Find(AvatarPresenter.StoryPillName);
                Assert.IsNotNull(pill, "the STORY pill exists");
                Canvas avatarCanvas = a.CanvasObjectForTests.GetComponent<Canvas>();
                s.Tap(pill, "STORY");
                Assert.AreEqual("intro_prologue", MyriadOfDragons.Story.StoryOverlayPresenter.LastPlayedSequenceIdForTests, "STORY plays the intro story (EditMode records it instead of drawing it)");
                Assert.Greater(MyriadOfDragons.Story.StoryOverlayPresenter.StoryCanvasSortingOrder, avatarCanvas.sortingOrder, "the story canvas draws above the Avatar canvas");
            }
        }

        // ---------------------------------------------------------------- B. Guild expedition rows

        [Test]
        public void GuildExpedition_VisibleObjectiveRows_SelectOnCentreTap()
        {
            using (var s = new Scene("GuildExpedition"))
            {
                var visible = new List<Button>();
                foreach (Button b in s.Buttons()) if (b.name.StartsWith("Select_") && s.HitsAt(s.Centre(b)).Count > 0) visible.Add(b);
                Assert.Greater(visible.Count, 1, "at least two objective rows are inside the scroll window");
                Button second = visible[1];
                Text title = TextNamed(second.transform.root, "SelectedObjective");
                string before = title.text;
                s.Tap(second, second.name);
                Assert.AreNotEqual(before, title.text, "the selected objective changes");
            }
        }

        // ---------------------------------------------------------------- guild research / academy

        private static Text ResearchStatus(Scene s) { foreach (Canvas cv in s.Canvases) foreach (Text t in cv.GetComponentsInChildren<Text>(true)) if (t.name == "ResearchStatus") return t; return null; }

        [Test]
        public void GuildResearch_Contribute_CentreTap_BuysARank_AndShowsTheResult()
        {
            string beforeJson = JsonUtility.ToJson(MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession());
            try
            {
                using (var s = new Scene(true, sc =>
                {
                    var seeded = MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession(); seeded.contribution = 200; MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(seeded);
                    GameObject host = sc.Host("BtnfixGuildResearch"); Canvas cv = MyriadOfDragons.UI.UISharedFoundation.CreateScreenCanvas("BtnfixGuildResearchCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false);
                    GuildResearchPresenter.Open(cv.transform, () => { });
                }))
                {
                    Button contribute = s.Buttons().First(b => b.name == "CONTRIBUTE");
                    int before = MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession().contribution;
                    s.Tap(contribute, "CONTRIBUTE");
                    var after = MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession();
                    Assert.Less(after.contribution, before, "CONTRIBUTE spends Guild Contribution");
                    Assert.Greater(after.ranks.Count, 0, "CONTRIBUTE buys a rank");
                    Text status = ResearchStatus(s);
                    Assert.IsNotNull(status, "the screen redraws with a result line");
                    StringAssert.Contains("rank", status.text.ToLowerInvariant());
                }
            }
            finally { MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(JsonUtility.FromJson<MyriadOfDragons.Empire.GuildResearchSession>(beforeJson)); }
        }

        [Test]
        public void GuildResearch_Contribute_WithNothingToSpend_SaysSo()
        {
            string beforeJson = JsonUtility.ToJson(MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession());
            try
            {
                using (var s = new Scene(true, sc =>
                {
                    var seeded = MyriadOfDragons.Empire.GuildResearchSandbox.LoadSession(); seeded.contribution = 0; MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(seeded);
                    GameObject host = sc.Host("BtnfixGuildResearch0"); Canvas cv = MyriadOfDragons.UI.UISharedFoundation.CreateScreenCanvas("BtnfixGuildResearchCanvas0", new Vector2(1920, 1080)); cv.transform.SetParent(host.transform, false);
                    GuildResearchPresenter.Open(cv.transform, () => { });
                }))
                {
                    s.Tap(s.Buttons().First(b => b.name == "CONTRIBUTE"), "CONTRIBUTE");
                    Assert.IsNotNull(ResearchStatus(s), "a tap with nothing to spend still answers with a status line");
                }
            }
            finally { MyriadOfDragons.Empire.GuildResearchSandbox.SaveSession(JsonUtility.FromJson<MyriadOfDragons.Empire.GuildResearchSession>(beforeJson)); }
        }

        [Test]
        public void AcademyResearch_Start_CentreTap_StartsAResearch_AndTheCardSaysSo()
        {
            using (var s = new Scene("AcademyResearch"))
            {
                EmpireResearchPresenter ep = Presenter<EmpireResearchPresenter>();
                FieldInfo pf = typeof(EmpireResearchPresenter).GetField("_profile", BindingFlags.NonPublic | BindingFlags.Instance);
                MyriadOfDragons.Save.PlayerProfile pr = (MyriadOfDragons.Save.PlayerProfile)pf.GetValue(ep);
                int slotsBefore = pr.research.activeSlots.Count;
                Button start = s.Buttons().FirstOrDefault(b => b.name == "START");
                Assert.IsNotNull(start, "at least one research can be started with the owner profile");
                Transform card = start.transform.parent;
                string nodeId = card.name.Substring("ResearchNode_".Length);
                var node = MyriadOfDragons.Empire.AcademyResearchSandbox.DefaultNodes.First(n => n.id == nodeId);
                long goldBefore = pr.gold;
                string why = "node " + nodeId + " canStart=" + MyriadOfDragons.Empire.AcademyResearchSandbox.CanStart(pr, node) + " gold=" + pr.gold + " cost=" + node.goldCost + " slots=" + slotsBefore;
                s.Tap(start, "START");
                why += " | after: slots=" + pr.research.activeSlots.Count + " gold=" + pr.gold + " goldBefore=" + goldBefore + " sameProfile=" + ReferenceEquals(pr, MyriadOfDragons.Data.SaveManager.SaveData);
                Assert.AreEqual(slotsBefore + 1, pr.research.activeSlots.Count, "START puts the research in a slot: " + why);
                Text state = TextNamed(card, "State");
                Assert.IsNotNull(state, "the card has a state line");
                Assert.AreEqual(EmpireResearchPresenter.StateText(EmpireResearchPresenter.NodeState.InProgress), state.text, "the card now says IN PROGRESS");
            }
        }

        // ---------------------------------------------------------------- C. report reasons, guild panels, vein relay, campaign

        [Test]
        public void AccountReport_EveryReasonRow_SelectsItself_OnCentreTap()
        {
            using (var s = new Scene("AccountReport"))
            {
                ReportBlockModal m = Presenter<ReportBlockModal>();
                Assert.IsNotNull(m);
                for (int i = 0; i < 4; i++)
                {
                    s.Tap(s.Find("Reason_" + i), "reason " + i);
                    Assert.AreEqual(i, m.SelectedReasonForTests, "tapping the centre of reason " + i + " selects reason " + i + " (not its neighbour)");
                }
            }
        }

        [Test]
        public void GuildHall_TilePanel_CloseThenBack_BothReachableByRealClicks()
        {
            int back = 0;
            using (var s = new Scene(false, sc => { var p = sc.Host("BtnfixGuildHall").AddComponent<GuildHallEntryPresenter>(); p.Initialize(onBack: () => back++); p.OpenTilePanelForTests("Donations", "DONATIONS"); }))
            {
                Button close = s.Find("Btn_TilePanelClose");
                Assert.IsNotNull(close, "the tile panel has its own CLOSE");
                s.Tap(close, "tile panel CLOSE");
                Assert.IsNull(GameObject.Find("TilePanel"), "CLOSE removes the tile panel");
                s.Tap(s.Find("Btn_Back"), "guild hall BACK");
                Assert.AreEqual(1, back, "BACK leaves the guild hall");
            }
        }

        [Test]
        public void VeinRelay_PlaySurface_CloseIsReachable_ThenBackIsTheFirstHit()
        {
            using (var s = new Scene("VeinRelay"))
            {
                Button close = s.Find("Btn_CloseMinigamePlaySurface");
                Assert.IsNotNull(close);
                s.Tap(close, "play surface Close");
                Assert.IsNull(s.Find("Btn_CloseMinigamePlaySurface"), "Close removes the play surface");
                Button back = s.Find("Btn_Back");
                Assert.IsNotNull(back);
                var hits = s.HitsAt(s.Centre(back));
                Assert.Greater(hits.Count, 0, "BACK is reachable once the play surface is closed");
                Assert.IsTrue(hits[0].gameObject.transform == back.transform || hits[0].gameObject.transform.IsChildOf(back.transform), "BACK is the first hit: " + hits[0].gameObject.name);
            }
        }

        [TestCase(0)] [TestCase(1)]
        public void Campaign_StageButtons_CentreTap_OpensThePopup_AndPlayLaunches(int which)
        {
            var launched = new List<string>();
            CampaignMapPresenter c = null;
            using (var s = new Scene(true, sc =>
            {
                c = sc.Host("BtnfixCampaign").AddComponent<CampaignMapPresenter>();
                c.Initialize(() => { }, st => { launched.Add(st.stageId); return CampaignLaunchOutcome.Launched; });
                c.OpenChapterViewForTests(1);
            }))
            {
                var unlocked = MyriadOfDragons.Save.SaveSystem.CurrentProfile.unlockedStageIds;
                var ids = new List<string>();
                foreach (Button b in s.Buttons()) if (b.name.StartsWith("Stage_1-") && unlocked.Contains(b.name.Substring(6)) && s.HitsAt(s.Centre(b)).Count > 0) ids.Add(b.name.Substring(6));
                Assert.Greater(ids.Count, 0, "the owner profile has unlocked stages on the chapter map");
                string id = which == 0 ? ids[0] : ids[ids.Count - 1];
                Button stage = s.Find("Stage_" + id);
                s.Tap(stage, "stage " + id);
                Assert.IsNotNull(c.StagePopupForTests, "tapping stage " + id + " opens its popup");
                Assert.IsTrue(c.StagePopupForTests.activeInHierarchy);
                s.Prepare();
                Button play = s.Find("Btn_Play");
                Assert.IsNotNull(play, "the popup has PLAY");
                s.Tap(play, "PLAY");
                CollectionAssert.AreEqual(new[] { id }, launched, "PLAY launches the tapped stage");
            }
        }

        // ---------------------------------------------------------------- chat translate (async)

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator Chat_Translate_CentreTap_ShowsTheTranslation()
        {
            using (var s = new Scene("Chat"))
            {
                Button tr = null;
                foreach (Button b in s.Buttons()) if (b.name == "Btn_Translate" && s.HitsAt(s.Centre(b)).Count > 0) { tr = b; break; }
                Assert.IsNotNull(tr, "a visible Translate icon exists in the thread window");
                s.Tap(tr, "TRANSLATE");
                string label = MyriadOfDragons.UI.StringTable.T("chatsocialpresenter.machine_translation", "Machine translation");
                bool shown = false;
                for (int i = 0; i < 120 && !shown; i++)
                {
                    foreach (Text t in tr.transform.parent.GetComponentsInChildren<Text>(true)) if (t.text != null && t.text.Contains(label)) shown = true;
                    if (!shown) yield return null;
                }
                Assert.IsTrue(shown, "the bubble shows the machine translation");
            }
        }

        // ---------------------------------------------------------------- P2673

        /// <summary>P2673: the STORY pill, tapped by a real pointer click, builds the Story overlay: its canvas is active, sorted above the Avatar canvas, and it prints the first line (speaker + the revealed text of line 1).</summary>
        [Test]
        public void P2673_Avatar_StoryTap_DrawsTheOverlay_AboveTheAvatar_WithItsFirstLine()
        {
            AvatarPresenter a = null; MyriadOfDragons.Story.StoryOverlayPresenter story = null;
            AvatarPresenter.StoryPlayerOverrideForTests = seq => story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(seq, () => { });
            try
            {
                using (var s = new Scene(true, sc =>
                {
                    a = sc.Host("P2673AvatarStory").AddComponent<AvatarPresenter>();
                    a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
                    a.SetSummaryVisibleForTests(false); a.ShowAvatarTab(0);
                }))
                {
                    Button pill = s.Find(AvatarPresenter.StoryPillName);
                    Assert.IsNotNull(pill, "the STORY pill exists");
                    Canvas avatarCanvas = a.CanvasObjectForTests.GetComponent<Canvas>();
                    s.Tap(pill, "STORY");
                    Assert.IsNotNull(story, "the tap built the Story overlay");
                    GameObject canvasObj = story.CanvasObjectForTests;
                    Assert.IsNotNull(canvasObj, "the overlay has its canvas");
                    Assert.IsTrue(canvasObj.activeInHierarchy, "the Story canvas is active");
                    Canvas storyCanvas = canvasObj.GetComponent<Canvas>();
                    Assert.Greater(storyCanvas.sortingOrder, avatarCanvas.sortingOrder, "the Story canvas sorts above the Avatar canvas (" + storyCanvas.sortingOrder + " vs " + avatarCanvas.sortingOrder + ")");
                    StoryRevealFirstLine(story);
                    MyriadOfDragons.Story.StorySequence seq = MyriadOfDragons.Story.StoryDatabase.GetSequence("intro_prologue");
                    string full = string.IsNullOrEmpty(seq.lines[0].localizationKey) ? seq.lines[0].text : MyriadOfDragons.UI.StringTable.T(seq.lines[0].localizationKey, seq.lines[0].text);
                    Text content = TextNamed(canvasObj.transform, "DialogueContentText");
                    Assert.IsNotNull(content, "the overlay has its dialogue text");
                    Assert.IsTrue(content.isActiveAndEnabled && canvasObj.activeInHierarchy, "the dialogue text is active");
                    Assert.AreEqual(full, content.text, "the dialogue text shows the first line of the intro");
                    Dump("P2673 story: canvas order " + storyCanvas.sortingOrder + " > avatar " + avatarCanvas.sortingOrder + "; first line = " + full + "\n");
                }
            }
            finally { AvatarPresenter.StoryPlayerOverrideForTests = null; if (story != null) UnityEngine.Object.DestroyImmediate(story.gameObject); }
        }

        /// <summary>The overlay types a line out frame by frame; EditMode has no frames, so this does what the first tap does: shows the whole first line.</summary>
        internal static void StoryRevealFirstLine(MyriadOfDragons.Story.StoryOverlayPresenter story)
        {
            BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
            var reveal = (MyriadOfDragons.Story.StoryLineReveal)typeof(MyriadOfDragons.Story.StoryOverlayPresenter).GetField("_reveal", f).GetValue(story);
            var content = (Text)typeof(MyriadOfDragons.Story.StoryOverlayPresenter).GetField("dialogueContentText", f).GetValue(story);
            if (reveal != null) { reveal.Complete(); content.text = reveal.VisibleText; }
        }

        /// <summary>P2673: START -> timer -> COLLECT by real taps. START costs nothing, the panel names the Gold COLLECT pays before the tap, and COLLECT pays exactly that.</summary>
        [Test]
        public void P2673_Avatar_Training_Start_Timer_Collect_PaysTheShownGold()
        {
            AvatarPresenter a = null;
            using (var s = new Scene(true, sc =>
            {
                MyriadOfDragons.Data.SaveManager.SaveData.avatarLevel = 1;      // level 1 -> 2 is a rewarded level (100 Gold), 6 h
                a = sc.Host("P2673AvatarTrain").AddComponent<AvatarPresenter>();
                a.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
            }))
            {
                PlayerProfile p = MyriadOfDragons.Data.SaveManager.SaveData;
                int expectedGold = MyriadOfDragons.UI.LevelProgress.GoldFor(2);
                Assert.Greater(expectedGold, 0, "level 2 pays Gold (the test needs a rewarded level)");
                Transform root = a.CanvasObjectForTests.transform;
                Text reward = TextNamed(root, "TrainingReward");
                Assert.IsNotNull(reward, "the START panel has a reward line");
                Assert.AreEqual("Reward on collect: " + expectedGold + " Gold", reward.text, "the reward line names the Gold before START");
                Text timer = TextNamed(root, "TrainingTimer");
                int goldBefore = p.gold, gemsBefore = p.gems;
                Button start = s.Find(AvatarPresenter.TrainingButtonName);
                Assert.IsNotNull(start, "the training button exists");
                Assert.AreEqual("START", TextNamed(start.transform, "Label").text);
                s.Tap(start, "START");
                Assert.IsTrue(MyriadOfDragons.Empire.AvatarTraining.IsTraining(p), "START begins the timer");
                StringAssert.Contains("left", timer.text, "the timer line counts down (" + timer.text + ")");
                Assert.AreEqual("COLLECT", TextNamed(TrainingButton(s).transform, "Label").text, "the button now reads COLLECT");
                Assert.AreEqual(goldBefore, p.gold, "START deducts no Gold");
                Assert.AreEqual(gemsBefore, p.gems, "START deducts no Gems");
                // an unfinished timer cannot be collected: the tap changes nothing
                s.Tap(TrainingButton(s), "COLLECT (too early)");
                Assert.AreEqual(1, p.avatarLevel, "COLLECT before the timer ends does not level up");
                // the clock passes: the start minute moves back 7 hours (the step takes 6)
                foreach (ResearchItemProgress item in p.research.items) if (item.itemId == MyriadOfDragons.Empire.AvatarTraining.ItemId) item.completedRank -= 7 * 60;
                a.RefreshTrainingForTests();
                Assert.AreEqual("Training complete", timer.text, "the timer line reads complete");
                s.Tap(TrainingButton(s), "COLLECT");
                PlayerProfile after = MyriadOfDragons.Data.SaveManager.SaveData;
                Assert.AreEqual(2, after.avatarLevel, "COLLECT raises the level");
                Assert.AreEqual(goldBefore + expectedGold, after.gold, "COLLECT pays exactly the Gold the panel named");
                Dump("P2673 training: START cost 0 gold/0 gems, collect paid " + expectedGold + " gold, level 1 -> " + after.avatarLevel + "\n");
            }
        }

        private static Button TrainingButton(Scene s) => s.Find(AvatarPresenter.TrainingButtonName);

        /// <summary>The first visible button (the centre hits the button itself) whose face carries the rarity cue "R" (the Rare badge), among buttons whose name starts with <paramref name="prefix"/> ("" = any).</summary>
        private static string RareDiag(Scene s, string prefix)
        {
            var sb = new StringBuilder("RAREDIAG " + prefix + ":");
            int n = 0;
            foreach (Button b in s.Buttons())
            {
                if (!b.name.StartsWith(prefix)) continue;
                string cue = "-"; foreach (Text t in b.GetComponentsInChildren<Text>(true)) if (t.name == "EvolutionStars") cue = "'" + t.text + "'";
                List<RaycastResult> h = s.HitsAt(s.Centre(b));
                if (n++ < 14) sb.Append(" [" + b.name + " cue=" + cue + " hit=" + (h.Count > 0 ? h[0].gameObject.name : "none") + " inter=" + b.IsInteractable() + "]");
            }
            return sb + " total=" + n + "\n";
        }

        private static Button VisibleRareButton(Scene s, string prefix, bool needInteractable = false)
        {
            Dump(RareDiag(s, prefix));
            foreach (Button b in s.Buttons())
            {
                if (!b.name.StartsWith(prefix)) continue;
                if (needInteractable && !b.IsInteractable()) continue;
                bool rare = false;
                foreach (Text t in b.GetComponentsInChildren<Text>(true)) if (t.name == "EvolutionStars" && t.text != null && t.text.StartsWith("R")) rare = true;
                if (!rare) continue;
                List<RaycastResult> hits = s.HitsAt(s.Centre(b));
                if (hits.Count > 0 && (hits[0].gameObject.transform == b.transform || hits[0].gameObject.transform.IsChildOf(b.transform))) return b;
            }
            return null;
        }

        [Test]
        public void P2673_Cards_RareTile_CentreTap_SelectsItAndShowsItsDetail()
        {
            CollectionPresenter c = null;
            using (var s = new Scene(true, sc => { c = sc.Host("P2673Cards").AddComponent<CollectionPresenter>(); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { }); c.SetSearchTextForTests("warrior"); }))      // the search puts the Rare Warrior in the window whatever the sort order
            {
                Button rare = VisibleRareButton(s, "");
                Assert.IsNotNull(rare, "a visible Rare (R) card exists in the Cards list window");
                string before = c.SelectedCardIdForTests;
                s.Tap(rare, "Cards R tile " + rare.name);
                Assert.IsNotNull(c.SelectedCardIdForTests, "the tap selects a card");
                Assert.IsFalse(string.IsNullOrEmpty(c.DetailBodyTextForTests), "the detail text shows");
                Dump("P2673 cards: tapped " + rare.name + " (selected " + before + " -> " + c.SelectedCardIdForTests + ")\n" + c.DetailBodyTextForTests + "\n");
            }
        }

        [Test] public void P2673_Deck_RareRows_CentreTap_RemoveThenAdd() { using (var s = new Scene("Deck")) DeckRareTaps(s, "Deck"); }
        [Test] public void P2673_BarracksDeck_RareRows_CentreTap_RemoveThenAdd() { using (var s = new Scene("BarracksDeck")) DeckRareTaps(s, "BarracksDeck"); }

        private static int Count(Scene s, string prefix) { int n = 0; foreach (Button b in s.Buttons()) if (b.name.StartsWith(prefix)) n++; return n; }

        /// <summary>One visible R row in the active deck (tap removes it) and one visible R card in the owned list (tap adds it), each through the real pointer.</summary>
        private static void DeckRareTaps(Scene s, string label)
        {
            var notes = new StringBuilder("P2673 " + label + ":");
            UnityEngine.Object.FindFirstObjectByType<DeckBuilderPresenter>().ShowOnlyRarityForTests(3);      // only Rare (R) cards in the owned list: an R card is in the visible window without scrolling
            Button row = VisibleRareButton(s, "DeckRow_");
            if (row != null)
            {
                int before = Count(s, "DeckRow_");
                string name = row.name;
                s.Tap(row, label + " deck R row " + name);
                int afterRemove = Count(s, "DeckRow_");
                Assert.AreEqual(before - 1, afterRemove, label + ": tapping the R deck row removes it from the deck");
                notes.Append(" R deck row " + name + " tapped, rows " + before + " -> " + afterRemove + ";");
            }
            else notes.Append(" no visible R deck row (the active deck shows none);");
            Button cell = VisibleRareButton(s, "Card_", true);
            if (cell == null)
            {      // the R cards sit further down the owned list: scroll the list a step at a time (real scroll position) until one is inside the window
                Button any = null; foreach (Button q in s.Buttons()) if (q.name.StartsWith("Card_")) { any = q; break; }
                ScrollRect sr = any != null ? any.GetComponentInParent<ScrollRect>() : null;
                if (sr != null) for (float v = 1f; v >= -0.001f && cell == null; v -= 0.04f) { sr.verticalNormalizedPosition = Mathf.Max(0f, v); s.Prepare(); cell = VisibleRareButton(s, "Card_", true); }
                notes.Append(" (scrolled the owned list to reach it)");
            }
            Assert.IsNotNull(cell, label + ": a visible, addable R card exists in the owned list window");
            int rowsBefore = Count(s, "DeckRow_");
            string cellName = cell.name;
            s.Tap(cell, label + " owned R card " + cellName);
            int rowsAfter = Count(s, "DeckRow_");
            Assert.AreEqual(rowsBefore + 1, rowsAfter, label + ": tapping the R owned card adds a deck row");
            notes.Append(" R owned card " + cellName + " tapped, rows " + rowsBefore + " -> " + rowsAfter + ".\n");
            Dump(notes.ToString());
        }

        /// <summary>P2673: the chat opens at the newest message, and after every row is translated (rows grow) the newest row is still whole inside the window.</summary>
        [Test]
        public void P2673_Chat_NewestRow_FullyVisible_OnOpen_AndAfterTranslate()
        {
            ChatSocialPresenter c = null;
            using (var s = new Scene(false, sc => { c = sc.Host("P2673Chat").AddComponent<ChatSocialPresenter>(); c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway()); }))
            {
                s.Prepare();
                string open = ChatBottomReport(c);
                AssertNewestRowInside(c, "on open");
                foreach (Button b in c.CanvasObjectForTests.GetComponentsInChildren<Button>(true)) if (b.name == "Btn_Translate") b.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                AssertNewestRowInside(c, "after translating every row");
                Dump("P2673 chat: " + open + " | after translate " + ChatBottomReport(c) + "\n");
            }
        }

        private static string ChatBottomReport(ChatSocialPresenter c)
        {
            var cn = c.ThreadContentForTests; var vp = c.ThreadViewportForTests;
            return "rows=" + cn.childCount + " content h=" + cn.rect.height + " viewport h=" + vp.rect.height + " slack=" + c.ThreadScrollSlackForTests;
        }

        private static void AssertNewestRowInside(ChatSocialPresenter c, string when)
        {
            RectTransform cn = c.ThreadContentForTests, vp = c.ThreadViewportForTests;
            Assert.Greater(cn.childCount, 0, "the thread has rows");
            var rc = new Vector3[4]; var vc = new Vector3[4];
            ((RectTransform)cn.GetChild(cn.childCount - 1)).GetWorldCorners(rc); vp.GetWorldCorners(vc);
            Assert.GreaterOrEqual(rc[0].y, vc[0].y - 0.01f, "newest row bottom edge is inside the window " + when + " (" + ChatBottomReport(c) + ")");
        }

        // ---------------------------------------------------------------- P2676: sandbox Guild Contribution

        /// <summary>Runs body with a brand-new sandbox guild state (no starter grant yet, nothing bought) and puts the player's own sandbox file back afterwards.</summary>
        private static void WithFreshSandboxGuild(Action body)
        {
            MyriadOfDragons.Metagame.LocalSandboxState before = MyriadOfDragons.Metagame.LocalSandboxState.Load();
            string researchBefore = JsonUtility.ToJson(before.guildResearch); bool grantedBefore = before.guildStarterGranted;
            try
            {
                MyriadOfDragons.Metagame.LocalSandboxState fresh = MyriadOfDragons.Metagame.LocalSandboxState.Load();
                fresh.guildResearch = new MyriadOfDragons.Empire.GuildResearchSession(); fresh.guildStarterGranted = false; fresh.Save();
                body();
            }
            finally
            {
                MyriadOfDragons.Metagame.LocalSandboxState restore = MyriadOfDragons.Metagame.LocalSandboxState.Load();
                restore.guildResearch = JsonUtility.FromJson<MyriadOfDragons.Empire.GuildResearchSession>(researchBefore); restore.guildStarterGranted = grantedBefore; restore.Save();
            }
        }

        private static string TextByName(Scene s, string name)
        {
            foreach (Canvas cv in s.Canvases) foreach (Text t in cv.GetComponentsInChildren<Text>(false)) if (t.name == name) return t.text;
            return null;
        }

        private static Scene GuildResearchOpened()
        {
            return new Scene(true, sc => { Canvas cv = UISharedFoundation.CreateScreenCanvas("P2676ResearchCanvas", new Vector2(1920, 1080)); cv.transform.SetParent(sc.Host("P2676Research").transform, false); GuildResearchPresenter.Open(cv.transform, () => { }); });
        }

        private static int PipsFilled(Scene s, string parentName)
        {
            foreach (Canvas cv in s.Canvases) foreach (Transform p in cv.GetComponentsInChildren<Transform>(false))
                if (p.name == parentName) { int n = 0; foreach (Transform c in p) if (c.name.StartsWith("Pip")) { Image fill = c.Find("Fill").GetComponent<Image>(); if (fill.color.b > 0.9f && fill.color.r < 0.4f) n++; } return n; }
            return -1;
        }

        [Test]
        public void P2676_NewSandboxGuild_ResearchShows200_AndContributeSpendsTheQuotedCost_AndFillsAPip()
        {
            WithFreshSandboxGuild(() =>
            {
                using (var s = GuildResearchOpened())
                {
                    Assert.AreEqual("200", TextByName(s, "AvailableNumber"), "a new sandbox guild starts with the 200 starter Guild Contribution");
                    string quoted = TextByName(s, "Cost");
                    StringAssert.Contains("25", quoted ?? string.Empty, "the detail quotes the cost of the next rank: " + quoted);
                    Assert.AreEqual(0, PipsFilled(s, "GuildResearchDetail"), "no pip filled yet");
                    Button contribute = s.Find("CONTRIBUTE");
                    Assert.IsNotNull(contribute);
                    s.Tap(contribute, "CONTRIBUTE");
                    Assert.AreEqual(175, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "CONTRIBUTE spent exactly the quoted 25");
                    Assert.AreEqual("175", TextByName(s, "AvailableNumber"), "the header shows what is left");
                    Assert.AreEqual(1, PipsFilled(s, "GuildResearchDetail"), "one pip is filled");
                    Dump("P2676 research: new sandbox 200, quoted '" + quoted + "', after CONTRIBUTE balance 175, pips 1\n");
                }
                Assert.AreEqual(175, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "the starter grant is one-time: reopening does not add 200 again");
            });
        }

        [Test]
        public void P2676_Donate_CreditsTen_ShowsItOnThePlate_AndResearchAndStoreReadTheSameBalance()
        {
            WithFreshSandboxGuild(() =>
            {
                GuildHallEntryPresenter hall = null;
                using (var s = new Scene(true, sc => { hall = sc.Host("P2676Hall").AddComponent<GuildHallEntryPresenter>(); hall.Initialize(onBack: () => { }); hall.OpenTilePanelForTests("Donations", "DONATIONS"); }))
                {
                    Assert.AreEqual(200, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "starter 200 before any donation");
                    Button donate = s.Find("Btn_Donate");
                    Assert.IsNotNull(donate, "DONATE exists");
                    s.Tap(donate, "DONATE");
                    s.Tap(s.Find("Btn_DonateConfirm"), "CONFIRM");      // P2689: DONATE previews, CONFIRM credits
                    Assert.AreEqual(210, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "one DONATE credits +10 at once");
                    string plate = null;
                    foreach (Canvas cv in s.Canvases) foreach (Transform pl in cv.GetComponentsInChildren<Transform>(false)) if (pl.name == "InfoPlate_2") foreach (Text t in pl.GetComponentsInChildren<Text>(false)) if (t.text != null && t.text.StartsWith("+")) plate = t.text;
                    Assert.AreEqual("+10", plate, "the CREDITED plate shows +10 (the sentence under it says Guild Contribution)");
                    hall.OpenGuildStoreForTests();
                    s.Prepare();
                    string pill = null;
                    foreach (Canvas cv in s.Canvases) foreach (Transform t in cv.GetComponentsInChildren<Transform>(false)) if (t.name == "ContributionCounter") { Transform v = t.Find("Value"); if (v != null) pill = v.GetComponent<Text>().text; }
                    Assert.AreEqual("210", pill, "the Guild Store pill reads the same balance");
                    Dump("P2676 donate: balance 210, plate '" + plate + "', store pill " + pill + "\n");
                }
                using (var s2 = GuildResearchOpened())
                    Assert.AreEqual("210", TextByName(s2, "AvailableNumber"), "the Research header reads the same balance");
            });
        }

        [Test]
        public void P2689_Donate_ShowsPreview_NothingCredited_ConfirmCreditsTen()
        {
            WithFreshSandboxGuild(() =>
            {
                using (var s = new Scene(true, sc => { var hall = sc.Host("P2689Hall").AddComponent<GuildHallEntryPresenter>(); hall.Initialize(onBack: () => { }); hall.OpenTilePanelForTests("Donations", "DONATIONS"); }))
                {
                    int before = MyriadOfDragons.Empire.GuildResearchSandbox.Balance();
                    s.Tap(s.Find("Btn_Donate"), "DONATE");
                    Assert.AreEqual(before, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "DONATE only previews: nothing is credited");
                    Assert.IsNotNull(s.Find("Btn_DonateConfirm"), "CONFIRM is offered");
                    Assert.IsNotNull(s.Find("Btn_DonateCancel"), "CANCEL is offered");
                    string preview = null;
                    foreach (Canvas cv in s.Canvases) foreach (Text t in cv.GetComponentsInChildren<Text>(false)) if (t.name == "DonationsNote") preview = t.text;
                    Assert.IsTrue(preview != null && preview.Contains("+10") && preview.Contains("7 left"), "the preview names the +10 credit and the charges left: " + preview);
                    s.Tap(s.Find("Btn_DonateCancel"), "CANCEL");
                    Assert.AreEqual(before, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "CANCEL credits nothing");
                    Assert.IsNotNull(s.Find("Btn_Donate"), "DONATE is back after CANCEL");
                    s.Tap(s.Find("Btn_Donate"), "DONATE");
                    s.Tap(s.Find("Btn_DonateConfirm"), "CONFIRM");
                    Assert.AreEqual(before + 10, MyriadOfDragons.Empire.GuildResearchSandbox.Balance(), "CONFIRM credits +10");
                    Assert.IsNotNull(s.Find("Btn_Donate"), "the screen is back to DONATE after the credit");
                }
            });
        }

        // ---------------------------------------------------------------- P2682: building panels, Formation, Training Grounds copy

        private static string AllText(Scene s) => string.Join(" | ", s.Canvases.SelectMany(c => c.GetComponentsInChildren<Text>(false)).Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)).Select(t => t.name + "=" + t.text.Replace("\n", " / ")).ToArray());

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)]
        public void P2682_BuildingPanel_NoDoubleDash_NoUninformativeNext_NoUnitlessTime(int kind)
        {
            using (var s = new Scene("BuildingKind", kind))
            {
                string all = AllText(s);
                Assert.IsFalse(all.Contains("- -") || all.Contains("--"), "no doubled dash: " + all);
                Assert.IsFalse(all.ToLowerInvariant().Contains("no change"), "no 'no change' line: " + all);
                Assert.IsFalse(all.Contains(" · "), "no middle-dot separator (the face draws it as a dash): " + all);
                Text next = null; foreach (Text t in s.Canvases.SelectMany(c => c.GetComponentsInChildren<Text>(false))) if (t.name == "NextEffectValue") next = t;
                if (next != null && next.isActiveAndEnabled) StringAssert.StartsWith("NEXT (LEVEL ", next.text, "a shown NEXT line names its level once");
                Text dur = null; foreach (Text t in s.Canvases.SelectMany(c => c.GetComponentsInChildren<Text>(false))) if (t.name == "Duration") dur = t;
                if (dur != null && !string.IsNullOrEmpty(dur.text) && dur.text != "READY") StringAssert.IsMatch(@"(min|\d h|\d d| s)", dur.text, "a duration carries its unit: " + dur.text);
            }
        }

        [Test]
        public void P2682_GuildHall_OneLevelLabel_NoMaxLevelNextToIt_NoEmptyThirdChip()
        {
            using (var s = new Scene("BuildingKind", (int)MyriadOfDragons.Empire.EmpireBuildingKind.GuildHall))
            {
                string all = AllText(s);
                StringAssert.Contains("NOT UPGRADABLE", all.ToUpperInvariant(), "the cost chip says the building has no upgrade");
                Assert.IsFalse(all.ToUpperInvariant().Contains("MAX LEVEL"), "no MAX LEVEL beside STRUCTURE LEVEL 1: " + all);
                foreach (Transform t in s.Canvases.SelectMany(c => c.GetComponentsInChildren<Transform>(false))) if (t.name == "StackClip") { var r = (RectTransform)t; Transform full = t.Find("Stack_Rows5"); Assert.Less(r.rect.height, ((RectTransform)full).rect.height * 0.5f, "the clip shows two of the five chip rows, not three (clip " + r.rect.height + " of " + ((RectTransform)full).rect.height + ")"); }
                Dump("P2682 guildhall: " + all + "\n");
            }
        }

        [Test]
        public void P2682_Storage_FormattedNumbers_OneSentence()
        {
            using (var s = new Scene("BuildingKind", (int)MyriadOfDragons.Empire.EmpireBuildingKind.Storage))
            {
                string cur = TextByName(s, "CurrentEffectValue");
                StringAssert.Contains("Holds", cur); StringAssert.Contains(",", cur, "thousands separators: " + cur);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(cur, @"\d{5,}"), "no raw run of five digits: " + cur);
                Dump("P2682 storage: " + cur + " || " + TextByName(s, "NextEffectValue") + "\n");
            }
        }

        [Test]
        public void P2682_Embassy_NoDoubleDash()
        {
            using (var s = new Scene("BuildingKind", (int)MyriadOfDragons.Empire.EmpireBuildingKind.Embassy))
            {
                string cur = TextByName(s, "CurrentEffectValue");
                StringAssert.Contains("each saves", cur); Assert.IsFalse(cur.Contains("-"), "no dash at all: " + cur);
                Dump("P2682 embassy: " + cur + "\n");
            }
        }

        [Test]
        public void P2682_Formation_DeckCountsAgree_AndTheVsBoxIsExplained()
        {
            using (var s = new Scene("Formation"))
            {
                string board = TextByName(s, "FormationDeckSummary"), strip = TextByName(s, "FormationDeckCardCount");
                StringAssert.StartsWith("ON BOARD ", board); StringAssert.StartsWith("DECK CARDS ", strip);
                Assert.AreEqual("?", TextByName(s, "FormationEnemyValue"));
                StringAssert.Contains("ENEMY", TextByName(s, "FormationClashLabel"), "the VS box label says what the two plates are");
                Dump("P2682 formation: " + board + " vs " + strip + "; clash label " + TextByName(s, "FormationClashLabel") + "\n");
            }
        }

        [Test]
        public void P2682_TrainingGrounds_NoDuplicateTime_ConsistentRule_FormattedGold_OneXpStory()
        {
            using (var s = new Scene("TrainingGrounds"))
            {
                string status = TextByName(s, "StatusLine"), dur = TextByName(s, "DurationLine");
                StringAssert.StartsWith("Training time", dur);
                Assert.AreEqual("Status: Ready to start", status, "the status does not repeat the time shown above it");
                string how = TextByName(s, "HowTwo");
                StringAssert.Contains("no daily limit", how, "levels above 30 say they have no daily limit: " + how);
                Dump("P2682 training avatar: " + dur + " / " + status + " / " + how + "\n");
            }
            using (var s = new Scene("TrainingGroundsCards"))
            {
                StringAssert.Contains(",", TextByName(s, "CardGold"), "Gold has thousands separators: " + TextByName(s, "CardGold"));
                string button = null; foreach (Text t in s.Canvases.SelectMany(c => c.GetComponentsInChildren<Text>(false))) if (t.transform.parent != null && t.transform.parent.name == "Btn_TG_CardTrain") button = t.text;
                string note = TextByName(s, "CardNote");
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(button ?? string.Empty, @"\+(\d+) XP");
                Assert.IsTrue(m.Success, "button: " + button);
                StringAssert.Contains("+" + m.Groups[1].Value + " XP", note, "the note names the same total as the button (" + button + " / " + note + ")");
                StringAssert.Contains("base", note);
                Dump("P2682 training cards: " + button + " / " + note + " / " + TextByName(s, "CardGold") + "\n");
            }
        }

        // ---------------------------------------------------------------- P2686: the Empire home rail (WORLD MAP, CHAT) and the first-visit hint

        private static Button HomeRailHit(Scene s, string label) => s.Find("RailHit_" + label);

        private static string ButtonList(Scene s) => string.Join(", ", s.Buttons().Select(b => b.name).Distinct().Take(60).ToArray());

        [Test]
        public void P2686_EmpireHome_Rail_HasWorldMapAndChat_VisibleAndTappable_WithTheChatDot()
        {
            using (var s = new Scene("Home"))
            {
                string all = AllText(s);
                StringAssert.Contains("WORLD MAP", all, "the rail names WORLD MAP: " + all);
                StringAssert.Contains("CHAT", all, "the rail names CHAT");
                Button wm = HomeRailHit(s, "WORLD MAP"), chat = HomeRailHit(s, "CHAT"), shop = HomeRailHit(s, "SHOP");
                Assert.IsNotNull(wm, "a WORLD MAP rail button exists: " + ButtonList(s));
                Assert.IsNotNull(chat, "a CHAT rail button exists");
                Assert.IsNotNull(shop, "the SHOP button is still there");
                foreach (Button b in new[] { wm, chat })
                {
                    List<RaycastResult> hits = s.HitsAt(s.Centre(b));
                    Assert.Greater(hits.Count, 0, b.name + ": something is under the centre (it is on screen)");
                    Assert.IsTrue(hits[0].gameObject.transform == b.transform || hits[0].gameObject.transform.IsChildOf(b.transform), b.name + ": the centre hits " + PathOf(hits[0].gameObject.transform));
                    Vector2 c = s.Centre(b); Assert.IsTrue(c.x > 0 && c.y > 0 && c.x < AW && c.y < AH, b.name + " is inside the 1257x707 window (" + c + ")");
                }
                Assert.IsNotNull(GameObject.Find("RailChatDot") ?? s.Canvases.SelectMany(cv => cv.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "RailChatDot")?.gameObject, "the CHAT unread dot object exists");
                Dump("P2686 rail: WORLD MAP and CHAT present; buttons " + ButtonList(s) + "\n");
            }
        }

        [Test]
        public void P2686_EmpireHome_WorldMapButton_OpensTheMap_AndBackReturnsHome()
        {
            using (var s = new Scene("Home"))
            {
                Button wm = HomeRailHit(s, "WORLD MAP");
                Assert.IsNotNull(wm, "WORLD MAP button");
                s.Tap(wm, "WORLD MAP");
                var map = UnityEngine.Object.FindFirstObjectByType<MyriadOfDragons.Frontier.Cc10FrontierPresenter>();
                Assert.IsNotNull(map, "the world map screen opened");
                Button back = null; foreach (Button b in s.Buttons()) if (b.name == "Btn_Back" || b.name.IndexOf("Back", System.StringComparison.OrdinalIgnoreCase) >= 0) { back = b; break; }
                Assert.IsNotNull(back, "the map has a Back button: " + ButtonList(s));
                s.Tap(back, "Back from the world map");
                { var mp = UnityEngine.Object.FindFirstObjectByType<MyriadOfDragons.Frontier.Cc10FrontierPresenter>(); Dump("P2686 after map Back: map presenter " + (mp == null ? "gone" : "alive enabled=" + mp.enabled) + "; Btn_Back count " + s.Buttons().Count(b => b.name == "Btn_Back") + "\n"); }
                s.Prepare();
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<MyriadOfDragons.Frontier.Cc10FrontierPresenter>(), "the map presenter is gone after Back");
                // the map's Back destroys its presenter and then runs the Home callback (ShowHomeCanvas + Empire teardown). EditMode never runs OnDestroy, so the map's canvas objects outlive the presenter here (a harness artifact): the proof is the callback's effect, not the leftover canvas.
                EmpirePresenter emp = UnityEngine.Object.FindFirstObjectByType<EmpirePresenter>();
                Assert.IsTrue(emp == null || !emp.IsBuilt, "the Empire shell the map was opened over is torn down: Back handed control to Home");
                Dump("P2686 world map: opened and Back returned to the Home rail\n");
            }
        }

        [Test]
        public void P2686_EmpireHome_ChatButton_OpensChat_AndBackReturns()
        {
            using (var s = new Scene("Home"))
            {
                Button chat = HomeRailHit(s, "CHAT");
                Assert.IsNotNull(chat, "CHAT button");
                s.Tap(chat, "CHAT");
                s.Prepare();
                var drawer = GameObject.Find("SocialDrawer");
                Assert.IsNotNull(drawer, "the Social drawer (Chat tab) opened");
                Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<ChatSocialPresenter>(), "the chat presenter is live");
                Button back = null; foreach (Button b in s.Buttons()) if (b.name.IndexOf("Back", System.StringComparison.OrdinalIgnoreCase) >= 0) { back = b; break; }
                Assert.IsNotNull(back, "chat has a Back button: " + ButtonList(s));
                s.Tap(back, "Back from chat");
                s.Prepare();
                Assert.IsTrue(GameObject.Find("SocialDrawer") == null || !GameObject.Find("SocialDrawer").activeInHierarchy, "the drawer is closed after Back");
                Dump("P2686 chat: opened and Back closed it\n");
            }
        }

        [Test]
        public void P2686_EmpireHome_FirstHint_PointsAtStoryThenBuild_IsDismissible_AndLeavesNoBlocker()
        {
            EmpireHomeHint.ResetForTests();
            using (var s = new Scene("Home"))
            {
                Transform hint = s.Canvases.SelectMany(cv => cv.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == EmpireHomeHint.RootName);
                Assert.IsNotNull(hint, "the first-visit hint is on the Home");
                var h = hint.GetComponent<EmpireHomeHint>();
                Assert.AreEqual(0, h.StepForTests); StringAssert.Contains("STORY", h.CalloutForTests.Body.text);
                AssertNoBlocker(hint, "step 1");
                s.Tap(h.NextButtonForTests, "NEXT");
                s.Prepare();
                { var rr = (RectTransform)h.NextButtonForTests.transform; var cc = new Vector3[4]; rr.GetWorldCorners(cc); Vector2 sp0 = s.Centre(h.NextButtonForTests); Dump("P2686 hint step2 button: corners " + cc[0] + ".." + cc[2] + " centre " + sp0 + " hits " + s.HitsAt(sp0).Count + " canvas " + h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.name + " active " + h.NextButtonForTests.gameObject.activeInHierarchy + " contains " + RectTransformUtility.RectangleContainsScreenPoint(rr, sp0, h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.worldCamera) + " group " + string.Join(",", h.NextButtonForTests.GetComponentsInParent<CanvasGroup>().Select(g => g.name + ":" + g.blocksRaycasts + "/" + g.alpha).ToArray()) + " lossy " + rr.lossyScale.x.ToString("F6") + " anchored " + rr.anchoredPosition + " pos " + rr.position.ToString("F4") + " canvasScale " + h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.transform.lossyScale.x.ToString("F6") + " canvasMode " + h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.renderMode + " cam " + (h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.worldCamera == null ? "none" : h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.worldCamera.name + " ortho " + h.NextButtonForTests.GetComponentInParent<Canvas>().rootCanvas.worldCamera.orthographic) + " sibling " + h.NextButtonForTests.transform.GetSiblingIndex() + "/" + h.transform.childCount + " rectSize " + rr.rect.size + " imgEnabled " + h.NextButtonForTests.targetGraphic.enabled + " cr " + h.NextButtonForTests.targetGraphic.canvasRenderer.cull + " alpha " + h.NextButtonForTests.targetGraphic.canvasRenderer.GetAlpha() + "\n"); }
                Assert.AreEqual(1, h.StepForTests); StringAssert.Contains("BUILD", h.CalloutForTests.Body.text);
                AssertNoBlocker(hint, "step 2");
                h.NextButtonForTests.transform.localScale = Vector3.one;      // EditMode never runs Start(), so the global PressFeedback has no rest scale and the first tap left this button at scale 0
                s.Tap(h.NextButtonForTests, "GOT IT");
                Assert.IsTrue(hint == null, "GOT IT removes the hint");
                Assert.IsTrue(EmpireHomeHint.Seen, "and it will not show again");
                Assert.IsNull(s.Canvases.SelectMany(cv => cv.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name.IndexOf("InputBlocker", System.StringComparison.OrdinalIgnoreCase) >= 0), "no InputBlocker is left on the Home");
                Assert.IsNotNull(HomeRailHit(s, "SHOP"), "the rail still answers");
            }
            EmpireHomeHint.ResetForTests();
        }

        [Test]
        public void P2686_EmpireHome_FirstHint_Skip_Dismisses()
        {
            EmpireHomeHint.ResetForTests();
            using (var s = new Scene("Home"))
            {
                Transform hint = s.Canvases.SelectMany(cv => cv.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == EmpireHomeHint.RootName);
                Assert.IsNotNull(hint);
                Button skip = s.Find(EmpireHomeHint.SkipButtonName);
                Assert.IsNotNull(skip, "SKIP exists");
                s.Tap(skip, "SKIP");
                Assert.IsTrue(hint == null, "SKIP removes the hint");
                Assert.IsTrue(EmpireHomeHint.Seen);
            }
            EmpireHomeHint.ResetForTests();
        }

        private static void AssertNoBlocker(Transform hint, string when)
        {
            foreach (Graphic g in hint.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget || !g.isActiveAndEnabled) continue;
                var r = (RectTransform)g.transform;
                Assert.IsTrue(g.GetComponentInParent<Button>() != null, when + ": a raycast-target graphic outside a button would block taps: " + PathOf(g.transform));
                Assert.Less(r.rect.width * r.rect.height, 400f * 120f, when + ": a button-sized target only: " + PathOf(g.transform));
            }
        }
    }
}
