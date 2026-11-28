using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// Chapter 1 tutorial presentation in real Play Mode: Home "Start Tutorial" -> the approved opening Story
    /// (StoryDatabase "intro_prologue", copy untouched) built as a real surface with readable dialogue,
    /// AdvanceRegion and Skip -> the real Campaign map at Stage 1-1. The normal deck gate remains in
    /// the path; this lesson ends only after the real Campaign 1-1 victory.
    /// </summary>
    public sealed class TutorialOpeningStoryPlayModeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf",
            "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };
        private string _saveDir;
        private GameObject _home;
        private GameObject _eventSystem;
        private bool _reduceMotionBefore;

        private static Rect WorldRect(RectTransform rect)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDTutStory_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true;   // the tutorial battle's cinematic is not what these tests drive
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
            if (_home != null) Object.Destroy(_home);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator OpenHome()
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited++ < 240) yield return null;
            Assert.IsNotNull(GameBootstrap.Instance, "Setup: GameBootstrap auto-boots in Play Mode.");
            if (EventSystem.current == null) _eventSystem = new GameObject("TutStoryEventSystem", typeof(EventSystem));
            _home = new GameObject("TutStoryHome");
            var presenter = _home.AddComponent<HomePagePresenter>();
            presenter.BindGameBootstrapForTests(GameBootstrap.Instance);
            // Emulates the downstream consumer of the Story completion event (FR owns the real one): Home itself no longer routes
            // Story completion into Campaign, so these Stage 1-1 flows start from the published event.
            presenter.TutorialStoryCompleted += presenter.EnterCampaignOnboardingForTests;
            presenter.BuildHomePageUIForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static GameObject TopHit(Vector2 screen)
        {
            var data = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static Vector2 ScreenCenterOf(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        private static bool IsOrIsUnder(GameObject hit, Transform owner) => hit != null && (hit.transform == owner || hit.transform.IsChildOf(owner));

        /// <summary>The first-run tutorial entry on Home is the Campaign/Story pillar (the retired WELCOME card's START TUTORIAL lives there).</summary>
        private Button StartTutorialButton() =>
            GameObject.Find("HomePageCanvas")?.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Pillar_0_CAMPAIGN_STORY");

        private static void Click(GameObject hit, Vector2 pos) =>
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = pos }, ExecuteEvents.pointerClickHandler);

        /// <summary>How many dialogue lines StartStory's prelude drain already revealed via its final,
        /// fused beat-clearing tap (0 or 1 - see StartStory's own comment). Callers that loop per
        /// dialogue line must start counting from this index, not always 1.</summary>
        private int _startStoryRevealedLines;

        /// <summary>Taps the real Start Tutorial control and waits for the Story surface. Also waits out
        /// the Reduced Motion static-cinematic prelude beat (Story runtime correction 2026-09-29: Reduced
        /// Motion now shows the approved held first frame instead of skipping the prelude outright,
        /// auto-completing the same way a fully-played clip would) so these dialogue/Skip/battle-handoff
        /// tests - which set ReduceMotion specifically to keep the cinematic out of their own way - land
        /// on ordinary line-by-line dialogue, not mid-prelude.</summary>
        /// <summary>MS-CC11-004: waits for the real Story surface an OnStartTutorialClicked call
        /// already opened (via a caller other than the Start Tutorial button, e.g.
        /// OpenCampaignFromHomeForTests) and taps its real Skip control, the same real handoff
        /// path Skip_TearsDownTheStory_ThenEntersRealCampaignStage1_1Once exercises directly. A
        /// no-op if no Story surface ever opened (e.g. onboarding was already complete).</summary>
        private IEnumerator SkipStoryIfPresent()
        {
            float waited = 0f;
            while (GameObject.Find("StoryOverlayHost") == null && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            GameObject host = GameObject.Find("StoryOverlayHost");
            if (host == null) yield break;

            yield return DrainTutorialPrelude();
            host = GameObject.Find("StoryOverlayHost");
            if (host == null) yield break; // the drain's own final tap may have completed the whole sequence already

            Transform skip = host.transform.Find("StoryCanvas/Btn_Skip");
            Vector2 pos = ScreenCenterOf((RectTransform)skip);
            Click(TopHit(pos), pos);
            yield return null;

            waited = 0f;
            while (GameObject.Find("CampaignMapCanvas") == null && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator StartStory()
        {
            Button start = StartTutorialButton();
            Assert.IsNotNull(start, "Setup: the first-run Home offers Start Tutorial.");
            start.onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return DrainTutorialPrelude();
        }

        /// <summary>Drain every prelude clip beat (opening, then the optional bridge clip if
        /// present) fully to "None" (ordinary dialogue). Each beat auto-completes on its own
        /// (static-held under Reduced Motion), but the SAME real Continue/AdvanceRegion tap these
        /// tests already use for dialogue is still what starts the NEXT beat's clip ("natural
        /// completion only reveals the live beat and never starts the next clip directly" -
        /// BeginTutorialPreludeIfNeeded's own doc comment). The one tap that clears the LAST beat
        /// to "None" is the same production action that also reveals dialogue line 1
        /// (AdvanceDialogue falls through to currentLineIndex++ in that same call) -
        /// _startStoryRevealedLines records whether that happened, so callers that count per-line
        /// taps start from the right index. A no-op if no Story surface exists yet, or if it has
        /// no prelude to drain (e.g. entered via a caller other than the Start Tutorial button).</summary>
        private IEnumerator DrainTutorialPrelude()
        {
            _startStoryRevealedLines = 0;
            StoryOverlayPresenter presenter = GameObject.Find("StoryOverlayHost")?.GetComponent<StoryOverlayPresenter>();
            int guard = 0;
            while (presenter != null && presenter.TutorialPreludeBeatForTests != "None" && guard++ < 6)
            {
                float waited = 0f;
                while (presenter.TutorialPreludeActiveForTests && waited < 5f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (presenter.TutorialPreludeBeatForTests == "None") break;
                Transform advance = presenter.transform.Find("StoryCanvas/" + StoryOverlayPresenter.AdvanceRegionName);
                Vector2 pos = ScreenCenterOf((RectTransform)advance);
                Click(TopHit(pos), pos);
                yield return null;
                if (presenter.TutorialPreludeBeatForTests == "None") _startStoryRevealedLines = 1;
            }
        }

        [UnityTest]
        public IEnumerator StartTutorial_BuildsTheApprovedOpeningStory_ReadableAndTappable_BeforeAnyBattle()
        {
            yield return OpenHome();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            StorySequence approved = StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId);
            Assert.IsNotNull(approved, "Setup: the approved opening Story exists.");
            yield return StartStory();

            Assert.AreEqual(HomePagePresenter.TutorialOpeningStoryId, StoryOverlayPresenter.LastPlayedSequenceIdForTests);
            GameObject host = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(host, "The Story surface is really built in Play Mode.");
            Transform canvas = host.transform.Find("StoryCanvas");
            Assert.IsTrue(canvas.gameObject.activeInHierarchy);

            Text content = canvas.Find("DialoguePanel/DialogueContentText").GetComponent<Text>();
            Assert.AreEqual(approved.lines[_startStoryRevealedLines].text, content.text, "The approved copy is shown unchanged.");
            Assert.IsTrue(content.enabled && content.color.a > 0.9f && content.gameObject.activeInHierarchy, "Dialogue is visible.");
            Assert.GreaterOrEqual(content.fontSize, 22, "Dialogue meets the 22px type floor.");
            Assert.IsFalse(content.raycastTarget, "Dialogue text never owns a tap.");

            Transform advance = canvas.Find(StoryOverlayPresenter.AdvanceRegionName);
            Transform skip = canvas.Find("Btn_Skip");
            Assert.IsTrue(IsOrIsUnder(TopHit(ScreenCenterOf((RectTransform)advance)), advance), "AdvanceRegion owns the panel tap.");
            Assert.IsTrue(IsOrIsUnder(TopHit(ScreenCenterOf((RectTransform)skip)), skip), "Skip is above the blocker.");

            Assert.IsTrue(_home.GetComponent<HomePagePresenter>().TutorialStoryPendingForTests);
            Assert.IsFalse(bootstrap.IsTutorialMatch, "No tutorial battle has started while the Story is up.");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Battle is not shown under the Story.");
        }

        [UnityTest]
        public IEnumerator Skip_TearsDownTheStory_ThenEntersRealCampaignStage1_1Once()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(GameBootstrap.Instance.Battle);
            yield return StartStory();

            Transform skip = GameObject.Find("StoryOverlayHost").transform.Find("StoryCanvas/Btn_Skip");
            Vector2 pos = ScreenCenterOf((RectTransform)skip);
            Click(TopHit(pos), pos);
            yield return null;
            // MS-CC11-004: Poll rather than a fixed frame count - the real handoff (EndSequence ->
            // Home's OnTutorialStoryCompleted -> StoryGameplayHandoffAdapter.AcceptStoryCompletion
            // -> BeginCampaignOnboarding -> OpenStoryCampaign) is unchanged production behavior,
            // but StartStory's drain above now spends real wall-clock time before this point, so a
            // fixed 2-frame wait is no longer a reliable margin.
            float waited = 0f;
            while (GameObject.Find("CampaignMapCanvas") == null && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "The Story host is destroyed after Skip.");
            Assert.IsFalse(home.TutorialStoryPendingForTests);
            Assert.IsFalse(GameBootstrap.Instance.IsTutorialMatch,
                "Skip enters real Campaign Stage 1-1, never GameBootstrap's offline scripted tutorial battle.");
            Assert.IsTrue(home.CampaignOnboardingActiveForTests);
            Assert.IsNotNull(home.GetComponent<CampaignMapPresenter>(), "The Story handoff opens the real Campaign map.");
            Assert.IsTrue(HasNode(GameObject.Find("CampaignMapCanvas").transform, "StageNode_1-1"), "Stage 1-1 is what onboarding shows.");
        }

        [UnityTest]
        public IEnumerator Advance_ThroughEveryLine_CompletesOnce_AndEntersRealCampaignStage1_1()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(GameBootstrap.Instance.Battle);
            StorySequence approved = StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId);
            yield return StartStory();

            Transform canvas = GameObject.Find("StoryOverlayHost").transform.Find("StoryCanvas");
            Transform advance = canvas.Find(StoryOverlayPresenter.AdvanceRegionName);
            Text content = canvas.Find("DialoguePanel/DialogueContentText").GetComponent<Text>();

            // StartStory's prelude drain may already have revealed line _startStoryRevealedLines via its
            // own fused final tap (see StartStory's comment) - count remaining per-line taps from there.
            for (int i = 1 + _startStoryRevealedLines; i < approved.lines.Count; i++)
            {
                Vector2 pos = ScreenCenterOf((RectTransform)advance);
                Click(TopHit(pos), pos);
                Assert.AreEqual(approved.lines[i].text, content.text, "Line " + (i + 1) + " shows its approved copy.");
                Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "Campaign entry waits until the last line is advanced.");
            }

            Vector2 last = ScreenCenterOf((RectTransform)advance);
            Click(TopHit(last), last);
            yield return null;
            // Poll rather than a fixed frame count - see Skip's identical comment above.
            float waited = 0f;
            while (GameObject.Find("CampaignMapCanvas") == null && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNull(GameObject.Find("StoryOverlayHost"));
            Assert.IsFalse(GameBootstrap.Instance.IsTutorialMatch,
                "The full line-by-line Continue path also enters real Campaign Stage 1-1, never the offline scripted battle.");
            Assert.IsTrue(home.CampaignOnboardingActiveForTests);
            Assert.IsNotNull(home.GetComponent<CampaignMapPresenter>());
            Assert.IsTrue(HasNode(GameObject.Find("CampaignMapCanvas").transform, "StageNode_1-1"));
        }

        [UnityTest]
        public IEnumerator SecondTapWhileTheStoryPlays_DoesNotStackAnotherStory()
        {
            yield return OpenHome();
            yield return StartStory();
            _home.GetComponent<HomePagePresenter>().StartTutorialForTests();
            yield return null;
            int hosts = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g != null && g.name == "StoryOverlayHost");
            Assert.AreEqual(1, hosts, "Only one Story surface exists.");
        }

        /// <summary>The reported "stuck at Upgrade Gate, cannot enter Battle" state: a STALE profile that already lists Stage
        /// 2-1 as unlocked (so the Campaign frontier is Chapter 2) with a zeroed Gate level and no deck. Onboarding must
        /// still land on Chapter 1 / Stage 1-1, show a real LAUNCH BATTLE (never UPGRADE GATE), keep that button the top
        /// raycast hit (no dimmer/stale canvas over it), redirect to Deck Builder for the missing deck, return to
        /// Campaign after Confirm with 1-1 launchable, and reach Battle.</summary>
        private static bool HasNode(Transform root, string nodeName) =>
            root != null && root.GetComponentsInChildren<Transform>(true).Any(t => t.name == nodeName);

        [UnityTest]
        public IEnumerator StaleFrontierProfile_Onboarding_StillLandsOnStage1_1_AndReachesBattle()
        {
            yield return OpenHome();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            var stale = new PlayerProfile { unlockedStageIds = new List<string> { "1-1", "2-1" } };
            Assert.IsTrue(SaveSystem.Save(stale));
            SaveSystem.ResetCurrentProfileForTests();
            SaveSystem.CurrentProfile.gateLevel = 0; // migration would floor it to 1 on load; keep it stale in memory
            bootstrap.RefreshProfileForTests();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle);

            home.OpenCampaignFromHomeForTests();
            // MS-CC11-004: same real Story-first handoff as FreshProfile's own test - skip it
            // before the Campaign map exists.
            yield return SkipStoryIfPresent();

            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Onboarding opens the real Campaign map.");
            Transform mapCanvas = GameObject.Find("CampaignMapCanvas").transform;
            Assert.IsTrue(HasNode(mapCanvas, "StageNode_1-1"), "Chapter 1 / Stage 1-1 is what onboarding shows.");
            Assert.IsFalse(HasNode(mapCanvas, "StageNode_2-1"), "A stale Chapter 2 frontier must not replace Chapter 1 during onboarding.");

            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(stage), "Stage 1-1 is never Gate-blocked, even at Gate 0.");
            campaign.OpenStageDetailsForTests(stage);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            Transform launch = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsNotNull(launch, "The stage detail offers a launch control.");
            Assert.IsTrue(launch.GetComponent<Button>().interactable, "1-1 launch is interactable.");
            Assert.AreEqual("LAUNCH BATTLE", launch.GetComponentInChildren<Text>().text, "Never UPGRADE GATE for Stage 1-1.");
            if (EventSystem.current == null) _eventSystem = new GameObject("StaleEventSystem", typeof(EventSystem));
            GameObject top = TopHit(ScreenCenterOf((RectTransform)launch));
            Assert.IsTrue(IsOrIsUnder(top, launch), "No dimmer, popup or stale canvas may sit over the launch button; got " + (top != null ? top.name : "nothing"));

            // Missing deck -> Deck Builder -> Confirm -> back to Campaign -> 1-1 launchable -> Battle.
            Assert.AreEqual(CampaignLaunchOutcome.BlockedNoDeck, home.LaunchCampaignStageForTests(stage, campaign));
            DeckBuilderPresenter deck = home.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deck, "The missing deck redirects to the real Deck Builder.");
            deck.SetAndConfirmDeckForTests(StarterDeck);
            bootstrap.RefreshProfileForTests();
            Assert.IsTrue(bootstrap.HasValidConfirmedDeckForNormalBattle());
            Button back = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.GetComponentsInChildren<Text>(true).Any(t => t.text == "< BACK"));
            Assert.IsNotNull(back);
            back.onClick.Invoke();
            yield return null;

            campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Deck Builder Back returns to Campaign.");
            Assert.IsTrue(HasNode(GameObject.Find("CampaignMapCanvas").transform, "StageNode_1-1"), "Stage 1-1 is still there after Deck Builder.");
            Assert.AreEqual(CampaignLaunchOutcome.Launched, home.LaunchCampaignStageForTests(stage, campaign), "1-1 launches after Confirm.");
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "The player is in Battle.");
        }

        [UnityTest]
        public IEnumerator FreshProfile_OnboardingUsesRealDeckGateCampaignLaunchAndStage1_1Victory()
        {
            yield return OpenHome();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            // GameBootstrap persists via DontDestroyOnLoad (efb29ed8) and may be a leftover
            // instance from an earlier PlayMode test in this same session, whose cached
            // _profile/_empireData predates this test's own [SetUp] reset. Resync it the same
            // way a real scene reload would (see RefreshProfileForTests' own comment).
            bootstrap.RefreshProfileForTests();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle);

            home.OpenCampaignFromHomeForTests();
            // MS-CC11-004: OpenCampaignFromHome's onboarding-incomplete branch now plays the real
            // opening Story first (via OnStartTutorialClicked -> StoryGameplayHandoffAdapter) -
            // skip it the same real way a player would before the Campaign map exists.
            yield return SkipStoryIfPresent();

            Assert.IsTrue(home.CampaignOnboardingActiveForTests);
            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Story handoff must build the real Campaign map.");
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");
            Assert.IsNotNull(stage);

            // GameBootstrap boots and caches its own profile reference before this test's [SetUp] isolation
            // takes effect (it is a scene-persistent singleton, not per-test) - resync it the same way a real
            // scene reload would (see GameBootstrap.RefreshProfileForTests' own comment) before trusting any
            // deck/economy check against the profile this test actually owns.
            bootstrap.RefreshProfileForTests();

            // The fresh-player command-centre requirement this whole lesson exists to prove: Stage 1-1 shows
            // deck guidance, never Gate/Materials framing - Chapter 1 needs neither.
            Assert.AreEqual(HomePagePresenter.CampaignOnboardingDeckCopy, campaign.StatusTextForTests,
                "A fresh, deck-less player must see deck guidance for Stage 1-1, not a Gate/Materials prompt.");

            Assert.AreEqual(CampaignLaunchOutcome.BlockedNoDeck,
                home.LaunchCampaignStageForTests(stage, campaign),
                "The fresh profile must take the real starter-deck gate.");
            DeckBuilderPresenter deck = home.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deck, "Blocked Campaign launch must open the real Deck Builder.");
            deck.SetAndConfirmDeckForTests(StarterDeck);
            bootstrap.RefreshProfileForTests();
            Assert.IsTrue(bootstrap.HasValidConfirmedDeckForNormalBattle());

            Button back = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.GetComponentsInChildren<Text>(true).Any(t => t.text == "< BACK"));
            Assert.IsNotNull(back, "The real Deck Builder back control must remain available.");
            back.onClick.Invoke();
            yield return null;

            campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Onboarding must return to the real Campaign map.");
            Assert.AreEqual(CampaignLaunchOutcome.Launched,
                home.LaunchCampaignStageForTests(stage, campaign));
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests);
            yield return null;
            Assert.IsTrue(bootstrap.CampaignGuidanceActive,
                "Stage 1-1 must expose the real-Campaign guidance adapter, not offline tutorial state.");
            Assert.AreEqual(
                "Your saved 10-card deck fills the hand below. Tap Auto Formation for an optional basic three-lane squad, or place manually: tap a hand card, then an empty lane slot - Resource is spent as normal.",
                bootstrap.TutorialGuidanceCaptionTextForTests,
                "The locked generic Campaign onboarding caption must remain unchanged.");
            Assert.IsTrue(bootstrap.CampaignGuidanceOverlayActiveForTests,
                "Live Campaign guidance must use its separate overlay layer.");
            Assert.IsNotNull(bootstrap.CampaignGuidanceSuggestedHandCardId,
                "Real hand guidance must suggest an affordable card from the saved deck.");
            // The overlay prints the card's display name ("Fox charmer"); the adapter reports its id ("fox_charmer"): compare by display name.
            string suggestedId = bootstrap.CampaignGuidanceSuggestedHandCardId;
            string suggestedName = MyriadOfDragons.Cards.CardDatabase.Instance?.GetCard(suggestedId)?.DisplayName ?? suggestedId.Replace('_', ' ');
            StringAssert.Contains(suggestedName.ToLowerInvariant(), bootstrap.CampaignGuidanceOverlayTextForTests.ToLowerInvariant(),
                "The live overlay must name the adapter's suggested real hand card.");
            Canvas.ForceUpdateCanvases();
            Assert.IsFalse(
                WorldRect(bootstrap.CampaignGuidanceOverlayRectForTests).Overlaps(
                    WorldRect(bootstrap.TutorialGuidanceCaptionRectForTests)),
                "The live guidance overlay must not overlap the locked generic caption.");
            // The overlay is hidden (inactive) after Return; FindObjectsByType skips inactive objects unless asked, so include them.
            Assert.AreEqual(1,
                Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Count(g => g != null && g.name == "CampaignGuidanceOverlay"),
                "The real Battle surface must contain exactly one live guidance overlay.");
            Assert.IsTrue(bootstrap.CampaignGuidanceSuggestedLane.HasValue,
                "Real hand guidance must suggest a currently legal lane.");
            Assert.IsFalse(bootstrap.IsTutorialMatch,
                "Campaign guidance must preserve the production Campaign Battle path.");

            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            int ticks = 0;
            while (bootstrap.Battle.Phase == BattlePhase.Combat)
            {
                bootstrap.Battle.AdvanceCombatTick();
                Assert.Less(++ticks, BattleController.MaxCombatTicks);
            }

            Assert.AreEqual(BattlePhase.Resolved, bootstrap.Battle.Phase);
            int resultWait = 0;
            while (!bootstrap.CampaignGuidanceReadyForRewardReturn && resultWait++ < 60)
                yield return null;
            Assert.IsTrue(bootstrap.CampaignGuidanceReadyForRewardReturn,
                "The real result overlay must expose reward-return readiness.");
            Assert.IsFalse(bootstrap.CampaignGuidanceOverlayActiveForTests,
                "The live overlay is hidden while the Result overlay (which carries the return action) is visible.");
            Assert.IsTrue(SaveManager.SaveData.claimedStageRewardIds.Contains("1-1"));
            Assert.IsTrue(SaveManager.SaveData.unlockedStageIds.Contains("1-2"));
            bootstrap.ReturnToCityForTests();
            yield return null;
            Assert.IsFalse(bootstrap.CampaignGuidanceOverlayActiveForTests,
                "Returning to Empire must hide the live guidance overlay.");
            // The overlay is hidden (inactive) after Return; FindObjectsByType skips inactive objects unless asked, so include them.
            Assert.AreEqual(1,
                Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Count(g => g != null && g.name == "CampaignGuidanceOverlay"),
                "Return must not leave duplicate or stale Campaign guidance canvases/layers.");
            Assert.IsFalse(home.CampaignOnboardingActiveForTests,
                "The first onboarding lesson ends after the real Stage 1-1 victory.");
        }
    }
}
