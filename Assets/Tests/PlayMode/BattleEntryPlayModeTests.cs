using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// <summary>
    /// P0 - REAL PlayMode Battle ENTRY from the metagame, with production's own startup order and NO
    /// scene switch. (CampaignInputPointerSmokeTests loads a second scene in PlayMode, which destroys the
    /// boot-time GameBootstrap and never re-runs GameBootstrapLoader, so it can never prove entry; it also
    /// deliberately removes the stage's Story sequence.) This test instead re-runs GameBootstrapLoader
    /// exactly as a player build does, presses Continue, opens Campaign, taps stage 1-1, taps Launch, lets the
    /// REAL Story overlay play and Skips it with a real pointer click, and then requires that Battle is
    /// actually entered: canvas visible, top-of-stack, no stale Campaign / Story surface, the Battle controls
    /// receive real raycasts, combat really ticks (real coroutine), and Return-to-city then a second entry
    /// both work. Any Error/Exception in the Unity log fails the test (UnityTest default).
    /// </summary>
    public class BattleEntryPlayModeTests
    {
        private string _scratchSaveDir;
        private static int _storyOverlaysSkipped;

        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster",
            "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDBattleEntryPlayMode_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && System.IO.Directory.Exists(_scratchSaveDir))
                System.IO.Directory.Delete(_scratchSaveDir, recursive: true);

            // The session-start loader fires once per run; tearing its bootstrap down would leave every
            // later PlayMode test in the run without a GameBootstrap. Restore a fresh one, exactly as the
            // loader would have made it, so this test is order-independent.
            typeof(GameBootstrapLoader).GetMethod("Bootstrap", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }

        internal static void SaveProfile(bool reduceMotion = false)
        {
            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(StarterDeck),
                activeDeckCardIds = new List<string>(StarterDeck),
                stamina = 20,
                totalMatches = 1, // returning player: a fresh one (0 matches) is sent straight into the tutorial Story on Continue (86fdfbcd)
                settingsReduceMotionEnabled = reduceMotion,
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the profile must save.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        /// <summary>Removes whatever the session-start loader (or a previous test) created, so the
        /// faithful boot below starts from a clean slate and reads the profile saved above.</summary>
        internal static void DestroyEverythingBootstrapMade()
        {
            foreach (string name in new[] { "GameBootstrap", "Canvas", "EventSystem", "CardDatabase", "BattleController", "BattleMusicSource", "StoryOverlayHost" })
            {
                foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g != null && g.name == name).ToList())
                    if (go != null) Object.DestroyImmediate(go);
            }
            foreach (HomePagePresenter home in Object.FindObjectsByType<HomePagePresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (home != null) Object.DestroyImmediate(home.gameObject);
        }

        /// <summary>Runs production's own startup: GameBootstrapLoader.Bootstrap() (private, normally fired
        /// once by [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] when a build starts).</summary>
        internal static IEnumerator BootLikeProduction()
        {
            DestroyEverythingBootstrapMade();
            yield return null;
            MethodInfo bootstrap = typeof(GameBootstrapLoader).GetMethod("Bootstrap", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrapLoader.Bootstrap must exist.");
            bootstrap.Invoke(null, null);

            int frames = 0;
            while ((GameBootstrap.Instance == null || Object.FindFirstObjectByType<StartupSoftLandingPresenter>() == null) && frames++ < 60)
                yield return null;
            Assert.IsTrue(GameBootstrap.Instance != null, "The loader must produce a live GameBootstrap.");
            Assert.IsNotNull(Object.FindFirstObjectByType<StartupSoftLandingPresenter>(), "The loader must put the startup landing in front of Home.");

            // The startup landing is the first surface. Battle (its canvas sorts at 90, above the
            // landing's 0) must therefore start HIDDEN - before Home even exists to hide it.
            Assert.IsFalse(GameBootstrap.Instance.BattleCanvasVisibleForTests,
                "The Battle canvas must not be visible over the startup landing: it sorts above the landing and would cover it / swallow its taps.");
            yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>A real pointer click: raycasts through the target's own canvas at the target's centre
        /// and dispatches through the event system. Fails if anything else would receive the tap.</summary>
        internal static string RealClick(GameObject target, string what)
        {
            Assert.IsNotNull(target, $"Setup: {what} must exist.");
            Assert.IsTrue(target.IsActiveSafe(), $"Setup: {what} must be active.");
            Canvas canvas = target.GetComponentInParent<Canvas>();
            GraphicRaycaster raycaster = canvas != null ? canvas.GetComponent<GraphicRaycaster>() : null;
            Assert.IsNotNull(raycaster, $"Setup: {what} needs a GraphicRaycaster.");
            EventSystem eventSystem = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
            Assert.IsNotNull(eventSystem, "Setup: an EventSystem must exist.");

            var pointer = new PointerEventData(eventSystem)
            {
                position = ((RectTransform)target.transform).TransformPoint(((RectTransform)target.transform).rect.center),
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
                eligibleForClick = true,
            };
            Canvas.ForceUpdateCanvases(); // graphics must have been through a rebuild pass to be raycastable
            var hits = new List<RaycastResult>();
            // Every active canvas's raycaster, top-most canvas first (higher sortingOrder wins; equal orders fall back to Unity's own draw order, Canvas.renderOrder) - what the
            // input module resolves, without needing one to be running in a batch-mode PlayMode session.
            foreach (GraphicRaycaster each in Object.FindObjectsByType<GraphicRaycaster>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                         .Where(r => r.enabled && r.GetComponent<Canvas>() != null && r.GetComponent<Canvas>().enabled)
                         .OrderByDescending(r => r.GetComponent<Canvas>().sortingOrder).ThenByDescending(r => r.GetComponent<Canvas>().renderOrder))
            {
                var perCanvas = new List<RaycastResult>();
                each.Raycast(pointer, perCanvas);
                if (perCanvas.Count > 0) { hits = perCanvas; break; }
            }
            if (hits.Count == 0)
            {
                Graphic graphic = target.GetComponent<Graphic>();
                Debug.Log($"[BattleEntry-DIAG] {what}: screen={Screen.width}x{Screen.height} pointer={pointer.position} " +
                          $"canvas={canvas.name} mode={canvas.renderMode} order={canvas.sortingOrder} enabled={canvas.enabled} " +
                          $"raycasterEnabled={raycaster.enabled} graphic={(graphic != null ? graphic.GetType().Name + " raycastTarget=" + graphic.raycastTarget : "none")} " +
                          $"rectWorld={((RectTransform)target.transform).rect} worldPos={target.transform.position} " +
                          $"allCanvases=[{string.Join(", ", Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(c => c.name + ":" + c.sortingOrder + ":" + c.renderMode))}] " +
                          $"eventSystem={(EventSystem.current != null ? EventSystem.current.name : "null")} module={(EventSystem.current != null && EventSystem.current.currentInputModule != null ? EventSystem.current.currentInputModule.GetType().Name : "none")}");
            }
            Assert.Greater(hits.Count, 0, $"{what}: nothing is under the pointer.");
            GameObject top = hits[0].gameObject;
            Assert.IsTrue(top == target || top.transform.IsChildOf(target.transform) || target.transform.IsChildOf(top.transform),
                $"{what}: a stale layer would swallow the tap - the top raycast hit is '{Path(top)}', not the control.");
            // Mirrors StandaloneInputModule: resolve the click handler first, then execute it. (ExecuteHierarchy
            // reads the clicked object again AFTER the handler runs, which throws in the Editor when the handler
            // destroys its own screen - e.g. Continue replaces the landing with Home - and is not what the module does.)
            string topName = top.name;
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            Assert.IsNotNull(handler, $"{what}: nothing under the pointer handles a click (top hit '{Path(top)}').");
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
            return topName;
        }

        private static string Path(GameObject go)
        {
            string path = go.name;
            for (Transform t = go.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return path;
        }

        internal static IEnumerator WaitUntil(System.Func<bool> condition, int maxFrames, string what)
        {
            int frames = 0;
            while (!condition() && frames++ < maxFrames) yield return null;
            Assert.IsTrue(condition(), $"Timed out after {maxFrames} frames waiting for: {what}");
        }

        private static IEnumerator EnterBattleFromHomeViaCampaign(HomePagePresenter home)
        {
            home.OpenStoryCampaignForTests();
            yield return null;
            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Campaign must open from Home.");
            Assert.IsTrue(campaign.ClickStageNodeForTests("1-1"), "Stage 1-1's node must be clickable.");
            yield return null;

            GameObject launch = GameObject.Find("CampaignMapCanvas/StageDetailModal/DetailPanel/Btn_Launch");
            RealClick(launch, "the Launch Battle button");

            // The real Story pre-sequence for 1-1 plays; complete it with its own Skip control.
            GameObject skip = null;
            int frames = 0;
            while (skip == null && frames++ < 30)
            {
                yield return null;
                GameObject found = GameObject.Find("Btn_Skip");
                if (found != null && found.activeInHierarchy) skip = found;
            }
            if (skip != null)
            {
                RealClick(skip, "the Story Skip button");
                _storyOverlaysSkipped++;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator CampaignStage_ThroughStory_EntersBattle_TicksForReal_ReturnsHome_AndCanEnterAgain()
        {
            _storyOverlaysSkipped = 0;
            SaveProfile();
            yield return BootLikeProduction();

            // Startup landing -> Home, with a real tap on Continue.
            RealClick(GameObject.Find("Btn_Continue"), "the Continue button");
            yield return WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 60, "Home to be built by Continue");
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            yield return null;
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Home is the first surface: Battle starts hidden.");

            // ---- entry #1: Campaign -> Story -> Battle ----
            yield return EnterBattleFromHomeViaCampaign(home);
            yield return WaitUntil(() => bootstrap.BattleCanvasVisibleForTests, 60, "the Battle canvas to become visible after the Story completes");
            yield return null;
            yield return null;

            Assert.AreEqual(1, _storyOverlaysSkipped, "Stage 1-1 has a real Story pre-sequence: the test must have exercised its completion callback, not bypassed it.");
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "Battle must be entered.");
            Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "The Campaign map must be gone once Battle is entered.");
            Assert.IsFalse(Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Any(c => c.name.Contains("StoryOverlay")), "No Story overlay may remain over Battle (stale blocker).");
            Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length, "Exactly one live EventSystem.");
            Assert.IsFalse(home.HomeCanvasObjectForTests != null && home.HomeCanvasObjectForTests.activeSelf, "Home must be hidden while Battle is up.");

            // The Battle controls really receive taps: nothing stale sits above them.
            Button primary = bootstrap.CanvasRaycasterForTests.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>() != null && b.GetComponentInChildren<Text>().text == bootstrap.PrimaryActionLabelForTests);
            Assert.IsNotNull(primary, "The Battle primary action (Start Battle) button must exist and be active.");
            Assert.IsTrue(bootstrap.PrimaryActionButtonInteractableForTests || bootstrap.Battle.Phase == BattlePhase.Formation, "Battle must be interactive.");

            bootstrap.AutoFormationForTests();
            yield return null;
            RealClick(primary.gameObject, "the Start Battle button");
            yield return null;
            Assert.AreEqual(BattlePhase.Combat, bootstrap.Battle.Phase, "A real Start Battle tap must begin Combat.");

            // Real time: the combat loop is a coroutine (2.2 s per tick); it must genuinely advance.
            int startTick = bootstrap.Battle.TickCount;
            float deadline = Time.realtimeSinceStartup + 4.5f;
            while (bootstrap.Battle.TickCount <= startTick && bootstrap.Battle.Phase == BattlePhase.Combat && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(bootstrap.Battle.TickCount > startTick || bootstrap.Battle.Phase != BattlePhase.Combat, "The real combat loop must tick.");

            // ---- play the match to its Result (same production AdvanceCombatTick the loop calls) ----
            int guard = 0;
            while (bootstrap.Battle.Phase == BattlePhase.Combat && guard++ < 400)
            {
                bootstrap.Battle.AdvanceCombatTick();
                bootstrap.RefreshAllForTests();
                if (guard % 20 == 0) yield return null;
            }
            Assert.AreNotEqual(BattlePhase.Combat, bootstrap.Battle.Phase, "The match must resolve to a Result.");
            yield return null;
            yield return null;
            Assert.IsTrue(bootstrap.ResultOverlayActiveForTests, "The Result overlay must be shown.");
            Assert.IsTrue(bootstrap.ReturnToCityButtonActiveForTests, "Return to City must be offered on the Result.");

            // A victory can raise the stage's post-battle Story over the Result; the player taps Skip.
            for (int f = 0; f < 60; f++)
            {
                GameObject postSkip = GameObject.Find("Btn_Skip");
                if (postSkip != null && postSkip.activeInHierarchy)
                {
                    // The Story overlay fades in and only takes raycasts once shown; let it settle.
                    for (int settle = 0; settle < 30; settle++) yield return null;
                    RealClick(postSkip, "the post-battle Story Skip button");
                    yield return null; yield return null;
                    break;
                }
                yield return null;
            }

            // ---- return to city: a real tap on the Result's button ----
            Button back = bootstrap.CanvasRaycasterForTests.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>() != null && b.GetComponentInChildren<Text>().text == bootstrap.ReturnToCityLabelForTests);
            Assert.IsNotNull(back, "The Return to City button must exist and be active.");
            RealClick(back.gameObject, "the Return to City button");
            yield return null;
            yield return null;
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Leaving Battle hides its canvas.");
            Assert.IsTrue(home.HomeCanvasObjectForTests != null && home.HomeCanvasObjectForTests.activeSelf, "Home must be visible again after Return to city.");

            // ---- entry #2: the same flow again (stale state from entry #1 must not block it) ----
            yield return EnterBattleFromHomeViaCampaign(home);
            yield return WaitUntil(() => bootstrap.BattleCanvasVisibleForTests, 60, "Battle to be enterable a second time");
            yield return null;
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "A second entry must also work.");
            Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "No Campaign map may linger after the second entry.");
        }
    }

    internal static class GameObjectSafeExtensions
    {
        /// <summary>activeInHierarchy, spelled so a destroyed object reads as inactive rather than throwing.</summary>
        public static bool IsActiveSafe(this GameObject go) => go != null && go.activeInHierarchy;
    }
}
