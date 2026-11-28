using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2670: the first campaign battle (1-1, fresh profile) at the owner's 1267x713 window, started exactly like the map does, in real Play Mode. Diagnostics plus the click-through proof.</summary>
    public class FirstBattleGuidedPlayModeTests
    {
        private string _scratchSaveDir;
        protected static int W = 1267, H = 713;
        protected static readonly string[] StarterDeck = { "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier" };

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDFirstBattle_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReleaseFlags.SetTutorialEncountersV2ForTests(true);      // the shipped release_flags.json values (the Editor ignores the file)
            MyriadOfDragons.Metagame.ReleaseFlags.SetBattleV2ForTests(true);
            MyriadOfDragons.Metagame.ReleaseFlags.SetBetaUnlockAllForTests(true);
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = true;
            MyriadOfDragons.Metagame.ReleaseFlags.SetTutorialEncountersV2ForTests(null);
            MyriadOfDragons.Metagame.ReleaseFlags.SetBattleV2ForTests(null);
            MyriadOfDragons.Metagame.ReleaseFlags.SetBetaUnlockAllForTests(null);
            BattleEntryPlayModeTests.DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
            typeof(GameBootstrapLoader).GetMethod("Bootstrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.Invoke(null, null);
        }

        protected static string OutDir()
        {
            string d = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "firstbattle");
            Directory.CreateDirectory(d);
            return d;
        }

        protected static void SaveFreshProfile()
        {
            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(StarterDeck),
                activeDeckCardIds = new List<string>(StarterDeck),
                unlockedStageIds = new List<string> { "1-1" },
                stamina = 20,
                totalMatches = 0,
            };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
        }

        /// <summary>Boots like production, passes Home and the opening story, taps map stage 1-1 and Launch: the owner's route into the first battle.</summary>
        protected static IEnumerator EnterFirstBattleFromMap(System.Action<string> log)
        {
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            GameObject cont = GameObject.Find("Btn_Continue");
            if (cont != null) BattleEntryPlayModeTests.RealClick(cont, "Continue");
            for (int f = 0; f < 90; f++)
            {
                GameObject skip = GameObject.Find("Btn_Skip");
                if (skip != null && skip.activeInHierarchy) { for (int s = 0; s < 20; s++) yield return null; BattleEntryPlayModeTests.RealClick(skip, "Skip"); log("story skipped at frame " + f); yield return null; break; }
                yield return null;
            }
            for (int f = 0; f < 40; f++) yield return null;
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            Assert.IsNotNull(home, "Home");
            home.OpenStoryCampaignForTests();
            yield return null;
            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "campaign");
            Assert.IsTrue(campaign.ClickStageNodeForTests("1-1"), "stage node 1-1");
            yield return null;
            GameObject launch = GameObject.Find("CampaignMapCanvas/StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsNotNull(launch, "Launch"); ExecuteEvents.Execute(launch, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, clickCount = 1 }, ExecuteEvents.pointerClickHandler);      // the Play Mode screen is 640x480: a raycast cannot reach a 1920x1080 map button, so the real click handler is invoked directly
            for (int f = 0; f < 60; f++)
            {
                GameObject skip = GameObject.Find("Btn_Skip");
                if (skip != null && skip.activeInHierarchy) { for (int s = 0; s < 30; s++) yield return null; BattleEntryPlayModeTests.RealClick(skip, "Story skip"); log("pre-story skipped"); yield return null; break; }
                if (GameBootstrap.Instance != null && GameBootstrap.Instance.BattleCanvasVisibleForTests) break;
                yield return null;
            }
            yield return BattleEntryPlayModeTests.WaitUntil(() => GameBootstrap.Instance.BattleCanvasVisibleForTests, 120, "battle canvas visible");
        }

        protected static string Dump(GameBootstrap b)
        {
            var sb = new StringBuilder();
            var ps = b.Battle.PlayerState;
            sb.AppendLine($"screen={Screen.width}x{Screen.height} profile={b.LayoutProfileForTests} phase={b.Battle.Phase} tutorialMatch={b.IsTutorialMatch} tutorialStep={b.TutorialStepForTests} routeStage={b.TutorialRouteStageId}");
            sb.AppendLine($"resource={ps.Resource} hand={ps.Hand.Count} [{string.Join(",", ps.Hand.Select(c => c.Id + ":" + c.ResourceCost + ":" + c.Attack + "/" + c.Health))}] enemyHp={b.Battle.EnemyState.AvatarHealth} playerHp={ps.AvatarHealth} clash={b.Battle.TickCount} spells={b.Battle.Spellbook.Count} resText='{b.ResourceOrEnergyTextForTests}'");
            sb.AppendLine($"tutorialOverlayActive={(b.TutorialTeachingOverlayForTests != null && b.TutorialTeachingOverlayForTests.activeSelf)} blocker={(b.TutorialFullScreenBlockerForTests != null ? b.TutorialFullScreenBlockerForTests.raycastTarget + "/" + b.TutorialFullScreenBlockerForTests.gameObject.activeInHierarchy : "none")} coach={(MyriadOfDragons.UI.GuidedTutorial.BattleCoach.Current != null)}");
            Canvas canvas = b.CanvasRaycasterForTests.GetComponent<Canvas>();
            var rt = (RectTransform)canvas.transform;
            sb.AppendLine("--- active graphics with raycastTarget covering >25% of canvas, and yellowish graphics ---");
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.gameObject.activeInHierarchy) continue;
                var r = (RectTransform)g.transform;
                var corners = new Vector3[4]; r.GetWorldCorners(corners);
                float w = (corners[2].x - corners[0].x), h = (corners[2].y - corners[0].y);
                var cr = new Vector3[4]; rt.GetWorldCorners(cr);
                float cw = cr[2].x - cr[0].x, ch = cr[2].y - cr[0].y;
                bool big = w * h > 0.25f * cw * ch;
                Color c = g.color;
                bool yellow = c.a > 0.05f && c.r > 0.7f && c.g > 0.55f && c.b < 0.5f;
                if ((big && g.raycastTarget) || yellow) sb.AppendLine($"  {PathOf(g.gameObject)} {g.GetType().Name} rt={g.raycastTarget} color={c} size={w:F0}x{h:F0}");
            }
            RectTransform tgt = b.TutorialActiveTargetRectForTests();
            if (tgt != null) sb.AppendLine("target=" + PathOf(tgt.gameObject) + " " + RectPx(rt, tgt));
            if (b.TutorialCalloutForTests != null && b.TutorialCalloutForTests.IsVisible) sb.AppendLine("bubble=" + RectPx(rt, b.TutorialCalloutForTests.Bubble) + " ring=" + RectPx(rt, b.TutorialCalloutForTests.Glow));
            sb.AppendLine("--- hand tray buttons (canvas px, top-left origin) ---");
            var cr2 = new Vector3[4]; rt.GetWorldCorners(cr2); float cw2 = cr2[2].x - cr2[0].x, ch2 = cr2[2].y - cr2[0].y;
            foreach (Button bt in canvas.GetComponentsInChildren<Button>(true))
            {
                string pth = PathOf(bt.gameObject);
                if (!(pth.Contains("Hand") || pth.Contains("Tray") || pth.Contains("Card"))) continue;
                var c4 = new Vector3[4]; ((RectTransform)bt.transform).GetWorldCorners(c4);
                float a = 1f; for (Transform t = bt.transform; t != null; t = t.parent) { var g = t.GetComponent<CanvasGroup>(); if (g != null) a *= g.alpha; }
                Image im = bt.targetGraphic as Image;
                sb.AppendLine($"  {pth} active={bt.gameObject.activeInHierarchy} x={(c4[0].x - cr2[0].x) / cw2 * 1920f:F0} y={(1f - (c4[2].y - cr2[0].y) / ch2) * 1080f:F0} w={(c4[2].x - c4[0].x) / cw2 * 1920f:F0} h={(c4[2].y - c4[0].y) / ch2 * 1080f:F0} groupAlpha={a:F2} image={(im != null ? (im.sprite != null ? im.sprite.name : "nosprite") + "/" + im.color.a.ToString("F2") : "none")}");
            }
            sb.AppendLine("--- hand-ish objects ---");
            foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true))
                if (t.name.ToLowerInvariant().Contains("hand") && t.parent != null && !t.parent.name.ToLowerInvariant().Contains("hand"))
                    sb.AppendLine($"  {PathOf(t.gameObject)} active={t.gameObject.activeInHierarchy} cg={(t.GetComponent<CanvasGroup>() != null ? t.GetComponent<CanvasGroup>().alpha + "/" + t.GetComponent<CanvasGroup>().interactable : "-")} rect={((RectTransform)t).rect.size}");
            return sb.ToString();
        }

        protected static string RectPx(RectTransform canvasRect, RectTransform r)
        {
            var cc = new Vector3[4]; canvasRect.GetWorldCorners(cc); var c4 = new Vector3[4]; r.GetWorldCorners(c4);
            float cw = cc[2].x - cc[0].x, ch = cc[2].y - cc[0].y;
            return $"x={(c4[0].x - cc[0].x) / cw * 1920f:F0} y={(1f - (c4[2].y - cc[0].y) / ch) * 1080f:F0} w={(c4[2].x - c4[0].x) / cw * 1920f:F0} h={(c4[2].y - c4[0].y) / ch * 1080f:F0}";
        }

        protected static string PathOf(GameObject go)
        {
            string p = go.name; for (Transform t = go.transform.parent; t != null; t = t.parent) p = t.name + "/" + p; return p;
        }

        /// <summary>Forces the editor game window to the owner's 1267x713 so Screen.width, the compact battle layout, the canvas scaler and the figure sync all behave exactly as in the Windows build.</summary>
        protected static IEnumerator UseOwnerWindow()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)W, (uint)H, "owner");
#endif
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreEqual(W, Screen.width, "the game window must be 1267 wide");
        }

        protected static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(System.IO.Path.Combine(OutDir(), name + "_" + W + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        /// <summary>One real tap on the current tutorial target: raycasts through the battle canvas at the target centre, requires that the card, lane or the tutorial's own proxy on top of it is hit, and dispatches the click like the input module.</summary>
        protected static string TapTarget(GameBootstrap b, string what)
        {
            RectTransform target = b.TutorialActiveTargetRectForTests();
            Assert.IsNotNull(target, what + ": the tutorial must name a target");
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4]; target.GetWorldCorners(corners);
            Vector2 pos = (corners[0] + corners[2]) * 0.5f;
            Assert.IsTrue(pos.x > 0 && pos.y > 0 && pos.x < W && pos.y < H, what + ": target centre " + pos + " is on the 1267x713 window");
            var ev = new PointerEventData(EventSystem.current) { position = pos, button = PointerEventData.InputButton.Left, clickCount = 1, eligibleForClick = true };
            var hits = new List<RaycastResult>();
            foreach (GraphicRaycaster gr in Object.FindObjectsByType<GraphicRaycaster>(FindObjectsInactive.Exclude).Where(r => r.enabled).OrderByDescending(r => r.GetComponent<Canvas>().sortingOrder))
            {
                var per = new List<RaycastResult>(); gr.Raycast(ev, per);
                if (per.Count > 0) { hits = per; break; }
            }
            Assert.Greater(hits.Count, 0, what + ": nothing under the pointer at " + pos);
            GameObject top = hits[0].gameObject;
            bool ok = top.name == "TutorialActionProxy" || top.transform.IsChildOf(target) || target.IsChildOf(top.transform);
            Assert.IsTrue(ok, what + ": the tap lands on '" + PathOf(top) + "', not on the target '" + PathOf(target.gameObject) + "'");
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            Assert.IsNotNull(handler, what + ": the hit has no click handler");
            string hitPath = PathOf(top);
            ExecuteEvents.Execute(handler, ev, ExecuteEvents.pointerClickHandler);
            return hitPath;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FirstBattle_FromMap_IsGuided_AndTapCardThenLanePlacesAUnit([Values(1267, 1920)] int width)
        {
            W = width; H = width == 1267 ? 713 : 1080;
            LogAssert.ignoreFailingMessages = true;      // the offline Cloud Code 404 logs are not this test's subject
            yield return UseOwnerWindow();
            SaveFreshProfile();
            var log = new StringBuilder();
            yield return EnterFirstBattleFromMap(s => log.AppendLine(s));
            GameBootstrap b = GameBootstrap.Instance;
            for (int f = 0; f < 120; f++) yield return null;

            Assert.IsTrue(b.IsTutorialMatch, "a map launch of 1-1 on a fresh profile runs the guided encounter");
            Assert.AreEqual("1-1", b.TutorialRouteStageId);
            Assert.AreEqual(TutorialStep.CardCost, b.TutorialStepForTests, "the first step: tap a card");
            Assert.AreEqual(0, b.Battle.Spellbook.Count, "1-1 shows no spell");
            Assert.AreEqual(BattlePhase.Formation, b.Battle.Phase);
            var ps = b.Battle.PlayerState;
            int cheapest = ps.Hand.Min(c => c.ResourceCost);
            Assert.GreaterOrEqual(ps.Resource, 2 * cheapest, "the starting Resource buys at least two cards");
            Assert.IsNotNull(b.TutorialCalloutForTests, "the guide callout exists");
            Assert.IsTrue(b.TutorialCalloutForTests.IsVisible, "the guide callout is on screen");
            Assert.IsNotNull(b.TutorialActionProxyForTests, "the tutorial proxy covers the highlighted card");
            log.AppendLine("callout: " + b.TutorialCalloutForTests.Body.text);
            log.AppendLine(Dump(b)); yield return Shot("guided_1_card");

            int handBefore = ps.Hand.Count;
            log.AppendLine("tap card via " + TapTarget(b, "the highlighted card"));
            yield return null; yield return null;
            Assert.AreEqual(TutorialStep.FrontLane, b.TutorialStepForTests, "tapping the card moves to the lane step");
            log.AppendLine("callout: " + b.TutorialCalloutForTests.Body.text);
            yield return Shot("guided_2_lane");

            log.AppendLine("tap lane via " + TapTarget(b, "the highlighted Front lane"));
            yield return null; yield return null;
            Assert.AreEqual(1, ps.Lanes[Lane.Front].Cards.Count, "the tapped lane holds the placed unit");
            Assert.AreEqual(handBefore - 1, ps.Hand.Count);
            Assert.AreEqual(TutorialStep.MiddleLane, b.TutorialStepForTests, "the next step follows the placement");
            yield return Shot("guided_3_placed");

            for (int round = 0; round < 2; round++)
            {
                TapTarget(b, "card " + round); yield return null; yield return null;
                TapTarget(b, "lane " + round); yield return null; yield return null;
            }
            Assert.AreEqual(TutorialStep.BeginBattle, b.TutorialStepForTests, "three units are placed: Start Battle is next");
            log.AppendLine("callout: " + b.TutorialCalloutForTests.Body.text);
            yield return Shot("guided_4_ready");

            TapTarget(b, "Start Battle"); yield return null; yield return null;
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase);
            Assert.AreEqual(TutorialStep.FirstCombatResult, b.TutorialStepForTests);
            log.AppendLine("callout: " + b.TutorialCalloutForTests.Body.text);
            for (int f = 0; f < 30; f++) yield return null;
            log.AppendLine("--- at the first clash result ---"); log.AppendLine(Dump(b)); { var cb = b.TutorialContinueButtonForTests; log.AppendLine("continue button active=" + cb.gameObject.activeInHierarchy + " " + RectPx((RectTransform)b.CanvasRaycasterForTests.transform, (RectTransform)cb.transform) + " parent=" + PathOf(cb.gameObject)); }
            yield return Shot("guided_5_clash");

            int taps = 0;
            TapTarget(b, "continue");      // first clash result -> (no spell in 1-1) the finish step
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot("guided_6_finish");
            TapTarget(b, "finish");      // the finish step plays the remaining clashes at the normal pace
            float t0 = Time.realtimeSinceStartup; bool shotMid = false;
            while (b.Battle.Phase == BattlePhase.Combat && Time.realtimeSinceStartup - t0 < 60f)
            {
                if (!shotMid && Time.realtimeSinceStartup - t0 > 6f) { shotMid = true; yield return Shot("guided_6b_mid"); }
                yield return null;
            }
            log.AppendLine("finish seconds=" + (Time.realtimeSinceStartup - t0).ToString("F1"));
            log.AppendLine("phase after taps=" + b.Battle.Phase + " step=" + b.TutorialStepForTests + " tick=" + b.Battle.TickCount + " caption=" + b.TutorialCalloutForTests.Body.text);
            log.AppendLine("continue taps=" + taps + " clashes=" + b.Battle.TickCount + " enemyHp=" + b.Battle.EnemyState.AvatarHealth);
            for (int f = 0; f < 90; f++) yield return null;
            yield return Shot("guided_7_end");
            File.WriteAllText(System.IO.Path.Combine(OutDir(), "guided_" + W + ".txt"), log.ToString());
            Debug.Log("[FIRSTBATTLE] " + log);
        }

        /// <summary>Plays the guided encounter to its result with real taps on whatever the guide highlights; returns the steps it went through.</summary>
        protected static IEnumerator PlayGuidedToEnd(GameBootstrap b, List<string> steps, StringBuilder log)
        {
            float deadline = Time.realtimeSinceStartup + 150f;
            string last = null;
            while (b.Battle.Phase != BattlePhase.Resolved && Time.realtimeSinceStartup < deadline)
            {
                string step = b.TutorialStepForTests.ToString();
                if (step != last) { steps.Add(step); last = step; log.AppendLine("step " + step + " callout='" + (b.TutorialCalloutForTests.IsVisible ? b.TutorialCalloutForTests.Body.text : "-") + "' resource=" + b.Battle.PlayerState.Resource + " spells=" + b.Battle.Spellbook.Count + " clash=" + b.Battle.TickCount); }
                if (b.TutorialActiveTargetRectForTests() != null) { TapTarget(b, "step " + step); for (int f = 0; f < 4; f++) yield return null; }
                else for (int f = 0; f < 10; f++) yield return null;
            }
            Assert.AreEqual(BattlePhase.Resolved, b.Battle.Phase, "the guided encounter ends: steps " + string.Join(">", steps));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FirstBattle_Stages12And13_AreGuided_WithTheRightSpellRail([Values("1-2", "1-3")] string stageId)
        {
            LogAssert.ignoreFailingMessages = true;
            W = 1267; H = 713;
            yield return UseOwnerWindow();
            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(StarterDeck), activeDeckCardIds = new List<string>(StarterDeck),
                unlockedStageIds = new List<string> { "1-1", "1-2", "1-3" }, stamina = 20, totalMatches = 1,
                claimedStageRewardIds = new List<string> { "1-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile)); SaveSystem.ResetCurrentProfileForTests();
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            BattleEntryPlayModeTests.RealClick(GameObject.Find("Btn_Continue"), "Continue");
            yield return BattleEntryPlayModeTests.WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 90, "Home");
            for (int f = 0; f < 30; f++) yield return null;
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
            Assert.IsNotNull(stage);
            Assert.AreEqual(CampaignLaunchOutcome.Launched, home.LaunchCampaignStageForTests(stage, null), "the map launch of " + stageId);
            GameBootstrap b = GameBootstrap.Instance;
            for (int f = 0; f < 90; f++) yield return null;
            var log = new StringBuilder();
            Assert.IsTrue(b.IsTutorialMatch, stageId + " runs the guided encounter from the map");
            Assert.AreEqual(stageId, b.TutorialRouteStageId);
            Assert.AreEqual(stageId == "1-2" ? 1 : b.Battle.Spellbook.Count, b.Battle.Spellbook.Count);
            if (stageId == "1-3") Assert.Greater(b.Battle.Spellbook.Count, 1, "1-3 shows the full spell rail");
            else Assert.AreEqual(1, b.Battle.Spellbook.Count, "1-2 shows exactly one spell");
            yield return Shot("stage" + stageId.Replace("-", "") + "_start");
            var steps = new List<string>();
            yield return PlayGuidedToEnd(b, steps, log);
            log.AppendLine("steps: " + string.Join(">", steps) + " clashes=" + b.Battle.TickCount);
            File.WriteAllText(System.IO.Path.Combine(OutDir(), "stage" + stageId.Replace("-", "") + ".txt"), log.ToString());
            if (stageId == "1-2") CollectionAssert.Contains(steps, "SpellLesson", "1-2 teaches its one spell");
            else CollectionAssert.Contains(steps, "ReinforceLesson", "1-3 teaches the reinforcement window");
        }
    }
}
