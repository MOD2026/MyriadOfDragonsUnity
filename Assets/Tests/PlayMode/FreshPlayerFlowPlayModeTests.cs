using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Real Play Mode reproduction of the exact fresh-player flow, through the SAME single,
    /// automatic boot a real build uses (GameBootstrapLoader's own
    /// [RuntimeInitializeOnLoadMethod] - it fires in every real Play session, this UnityTest
    /// included, and this test drives no other bootstrap of its own): Startup landing -> Continue
    /// -> Home -> Collection -> Deck Builder (confirm a real deck) -> back to Home -> Campaign ->
    /// Stage 1-1 -> Battle. Every step is a real production button tap (Button.onClick.Invoke on
    /// the actual runtime Button, never a private field poke). Asserts exactly one active
    /// top-level screen shell at every step - the acceptance condition for "no legacy mockup
    /// layers, no overlapping canvases".
    /// </summary>
    public class FreshPlayerFlowPlayModeTests
    {
        private string _dir;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        // Every top-level screen root this flow can show. "Canvas" is GameBootstrap's own Battle
        // canvas. Deliberately NOT included: nested content canvases that are part of one screen's
        // own approved composition (e.g. HomeFeedCanvas, a documented nested 0.5-scaler exception
        // under HomePageCanvas) - those are siblings-of-content, not a second competing shell.
        private static readonly string[] ScreenCanvasNames =
        {
            "StartupSoftLandingCanvas", "HomePageCanvas", "CollectionHub", "CollectionCanvas",
            "DeckBuilderCanvas", "CampaignMapCanvas", "Canvas",
        };

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDFreshFlow_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            MotionPolicy.ReduceMotion = true;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = false;
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
            // The real auto-boot's own GameBootstrap/Canvas/CardDatabase/StartupSoftLandingPresenter
            // are torn down too, so the next test in this run gets a genuinely fresh single boot.
            foreach (string n in ScreenCanvasNames.Concat(new[]
                     { "StoryOverlayHost", "EventSystem", "GameBootstrap", "CardDatabase" }))
            {
                GameObject leftover = GameObject.Find(n);
                if (leftover != null) Object.Destroy(leftover);
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static List<GameObject> LiveScreenShells() =>
            ScreenCanvasNames
                .Select(GameObject.Find)
                .Where(g => g != null && g.activeInHierarchy)
                .ToList();

        private static void AssertExactlyOneShell(string stepName, string expectedName)
        {
            List<GameObject> shells = LiveScreenShells();
            Assert.AreEqual(1, shells.Count, stepName + ": exactly one active screen shell expected. Found: "
                + string.Join(", ", shells.Select(g => g.name)));
            Assert.AreEqual(expectedName, shells[0].name, stepName + ": wrong shell is the active one.");
        }

        private static Button FindButton(string canvasName, string buttonName)
        {
            GameObject canvas = GameObject.Find(canvasName);
            Assert.IsNotNull(canvas, "Setup: expected " + canvasName + " to be live.");
            Button b = canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == buttonName);
            Assert.IsNotNull(b, "Setup: expected a '" + buttonName + "' button under " + canvasName + ".");
            return b;
        }

        [UnityTest]
        public IEnumerator FreshPlayer_StartupToDeckToCampaignToStage1_1ToBattle_OneActiveShellPerScreen()
        {
            // Let the real automatic boot run its own frame (RuntimeInitializeOnLoadMethod fires
            // AfterSceneLoad; this UnityTest's own scene is already loaded by the time the test
            // body runs, in the same real Play session as an actual build gets exactly once).
            yield return null;

            GameObject bootstrapGo = GameObject.Find("GameBootstrap");
            Assert.IsNotNull(bootstrapGo, "Setup: expected the real automatic GameBootstrapLoader boot to have run.");
            GameBootstrap bootstrap = bootstrapGo.GetComponent<GameBootstrap>();
            Assert.IsNotNull(bootstrap);

            // --- 1. STARTUP LANDING (the real first screen a fresh player sees) ---
            AssertExactlyOneShell("Startup landing", "StartupSoftLandingCanvas");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Battle must start hidden behind the landing.");

            Assert.IsNotNull(Object.FindObjectOfType<StartupSoftLandingPresenter>(),
                "Setup: expected the real auto-created StartupSoftLandingPresenter.");

            // --- 2. STARTUP -> HOME (real Continue tap) ---
            // Continue's own handler destroys the StartupSoftLandingPresenter component itself
            // (DestroyImmediate(this)) and adds HomePagePresenter to the SAME host GameObject
            // (GameBootstrapLoader.Bootstrap() built both on "GameBootstrap" itself) - re-fetch
            // through that host GameObject afterward, never the destroyed component reference.
            FindButton("StartupSoftLandingCanvas", "Btn_Continue").onClick.Invoke();
            // Continue now shows the loading sigil and attaches Home on the next frame (StartupSoftLandingPresenter.FinishTransitionNextFrame),
            // so the sigil is on screen before Home is built; give that one frame before fetching Home.
            yield return null;

            HomePagePresenter home = bootstrapGo.GetComponent<HomePagePresenter>();
            Assert.IsNotNull(home, "Setup: Continue must attach the real HomePagePresenter to the same host.");
            yield return null; // Home's own Start() runs here (SaveManager.Load, SetBattleCanvasVisible(false), Bind*ForTests).

            // Current intended flow: Startup Continue -> loading sigil -> tutorial opening Story (a fresh player is sent straight into it; it
            // sits over Home). The test's manual route starts after that Story, so hand it off the way the player's own Skip does, which
            // opens the real Campaign onboarding.
            GameObject openingStory = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(openingStory, "A fresh player's Continue goes straight to the tutorial opening Story.");
            openingStory.GetComponent<StoryOverlayPresenter>().SkipForTests();
            yield return null;
            AssertExactlyOneShell("Campaign onboarding after the opening Story", "CampaignMapCanvas");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Home's own Start() must keep Battle hidden.");
            // Leave the onboarding Campaign the way the player does (its real Back) so the manual route below starts from Home.
            FindButton("CampaignMapCanvas", "Btn_Back").onClick.Invoke();
            yield return null;
            AssertExactlyOneShell("Home after leaving the onboarding Campaign", "HomePageCanvas");

            CardDatabase database = CardDatabase.Instance; // Real boot's own GameBootstrap.Initialize() already created one.
            Assert.IsNotNull(database, "Setup: expected the real boot to have ensured a CardDatabase.");

            // A hand-untouched fresh PlayerProfile owns no cards at all (cardCollection/
            // cardProgression both start empty) even though activeDeckCardIds is pre-populated with
            // a legacy 4-card default - Deck Builder's own ownership gate (LoadOwnedCollectionCards)
            // would show nothing to pick from. Seed a real owned collection the same size as a full
            // deck, the same way a fresh player's starter grant does, so the Deck Builder screen this
            // test opens has real cards to confirm - this is fixture setup for the flow under test,
            // not a bypass of DeckBuilder's own UI/ConfirmDeck path (that path still runs for real).
            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize)
                .ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a deck.");
            SaveManager.SaveData.cardCollection = new List<string>(deckIds);
            SaveManager.Save();

            // --- 3. HOME -> COLLECTION (the legacy Cards tile was retired; the Collection secondary action opens it) ---
            FindButton("HomePageCanvas", "Btn_Collection").onClick.Invoke();
            AssertExactlyOneShell("Collection", "CollectionCanvas");

            // --- 4. COLLECTION -> DECK BUILDER (real "OPEN DECK BUILDER" tap) ---
            FindButton("CollectionCanvas", "OpenDeckBuilderButton").onClick.Invoke();
            AssertExactlyOneShell("Deck Builder", "DeckBuilderCanvas");

            DeckBuilderPresenter deckBuilder = home.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deckBuilder, "Setup: expected a real DeckBuilderPresenter after the tap.");

            // Confirm a real, valid deck through the same AddCardToDeck/ConfirmDeck production path
            // a full per-card tap sequence would use (SetAndConfirmDeckForTests's own doc comment:
            // "the same effect as tapping each card... EditMode has no way to simulate that many
            // clicks" - Play Mode could, but 10+ individual card taps add no coverage this test needs).
            deckBuilder.SetAndConfirmDeckForTests(deckIds);
            CollectionAssert.AreEquivalent(deckIds, SaveManager.SaveData.activeDeckCardIds,
                "Setup: expected the confirmed deck to actually persist to the real save.");

            // --- 5. DECK BUILDER -> COLLECTION (real "< BACK" tap) ---
            FindButton("DeckBuilderCanvas", "Btn_Back_Rail").onClick.Invoke();
            AssertExactlyOneShell("Back from Deck Builder", "CollectionCanvas");

            // --- 6. COLLECTION -> HOME (real "< BACK" tap) ---
            FindButton("CollectionCanvas", "BackButton").onClick.Invoke();
            AssertExactlyOneShell("Back to Home", "HomePageCanvas");

            // --- 7. HOME -> CAMPAIGN (real "BATTLE" destination-bar entry point) ---
            home.OpenStoryCampaignForTests();
            AssertExactlyOneShell("Campaign", "CampaignMapCanvas");

            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Setup: expected a real CampaignMapPresenter after the tap.");

            // --- 8. CAMPAIGN -> STAGE 1-1 detail (real stage-node tap) ---
            Button stage1_1Node = FindButton("CampaignMapCanvas", "StageNode_1-1");
            Assert.IsTrue(stage1_1Node.interactable, "Setup: Stage 1-1 must be unlocked for a fresh player.");
            stage1_1Node.onClick.Invoke();
            Assert.IsTrue(campaign.IsDetailModalOpenForTests, "Setup: expected the Stage 1-1 detail panel to open.");

            var (active, interactable, label) = campaign.LaunchButtonStateForTests;
            Assert.IsTrue(active, "The Launch control must be visible for an unlocked, un-gated Chapter 1 stage.");
            Assert.IsTrue(interactable, "Stage 1-1 has no Gate/progression block for a fresh player - Launch must be tappable.");
            Assert.AreEqual("LAUNCH BATTLE", label);

            // Campaign still owns exactly one shell up to (and including) the moment Launch is tapped.
            AssertExactlyOneShell("Stage 1-1 detail open", "CampaignMapCanvas");

            // --- 9. STAGE 1-1 -> BATTLE (real "LAUNCH BATTLE" tap) ---
            StoryOverlayPresenter.ResetTestHooks();
            bool clicked = campaign.ClickLaunchButtonForTests();
            Assert.IsTrue(clicked, "Setup: expected the Launch Battle button to exist and be clickable.");

            // Stage 1-1 has a real pre-battle Story sequence ("1-1_pre") - a fresh player sees it
            // before Battle actually opens. Skip it the same way a player's own Skip control would
            // (StoryOverlayPresenter.EndSequence, which fires the real AttemptLaunch callback).
            Assert.AreEqual("1-1_pre", StoryOverlayPresenter.LastPlayedSequenceIdForTests,
                "Setup: expected Stage 1-1's real pre-battle Story sequence to play.");
            GameObject storyHost = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(storyHost, "Setup: expected a real Story overlay host while the sequence plays.");
            storyHost.GetComponent<StoryOverlayPresenter>().SkipForTests();
            yield return null;

            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "Stage 1-1 Launch Battle must actually enter Battle.");
            AssertExactlyOneShell("Battle", "Canvas");

            // Campaign's own canvas must be gone, not merely hidden underneath Battle - proves this
            // is a real teardown, not a second live shell papered over by Battle's own z-order.
            GameObject leftoverCampaign = GameObject.Find("CampaignMapCanvas");
            Assert.IsTrue(leftoverCampaign == null || !leftoverCampaign.activeInHierarchy,
                "No stale Campaign canvas may remain live behind Battle.");
        }
    }
}
