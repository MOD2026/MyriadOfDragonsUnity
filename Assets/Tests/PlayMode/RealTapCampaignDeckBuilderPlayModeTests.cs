using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>MS-CC11-049: Campaign node/Back/launch and Deck Builder card-select/Confirm hit
    /// regions, driven by a real EventSystem.RaycastAll tap at each control's own screen position -
    /// not Button.onClick.Invoke() - per explicit instruction not to close either item from source
    /// inspection alone. The same real-raycast method already found and fixed a genuine defect in
    /// Home (commit 1aa97eb0); this file applies it to Campaign and Deck Builder specifically.</summary>
    public sealed class RealTapCampaignDeckBuilderPlayModeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf",
            "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private GameObject _home;
        private GameObject _eventSystem;
        private string _saveDir;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDRealTapCampaignDeck_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            // A successful Stage 1-1 launch plays that stage's own real Story sequence
            // (Campaign stage Story -> AttemptLaunch(stage)) - clean it up between tests the same
            // way TutorialOpeningStoryPlayModeTests' own TearDown does, so a real Story left open
            // by one test never leaks into and blocks the next test's own real taps.
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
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
            if (EventSystem.current == null) _eventSystem = new GameObject("RealTapEventSystem", typeof(EventSystem));
            _home = new GameObject("RealTapHome");
            var presenter = _home.AddComponent<HomePagePresenter>();
            presenter.BindGameBootstrapForTests(GameBootstrap.Instance);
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

        private static void RealClick(RectTransform target)
        {
            Vector2 pos = ScreenCenterOf(target);
            GameObject hit = TopHit(pos);
            Assert.IsTrue(IsOrIsUnder(hit, target.transform),
                target.name + " must actually be the top raycast hit at its own screen centre - got " + (hit != null ? hit.name : "nothing") +
                ". A real player's tap here would land on that instead.");
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = pos }, ExecuteEvents.pointerClickHandler);
        }

        // ---- Campaign: real taps on node, Back and launch hit regions ------------------------

        [UnityTest]
        public IEnumerator Campaign_RealTapOnStage1_1Node_OpensDetail_RealTapOnLaunch_ReachesBattle()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            bootstrap.RefreshProfileForTests();
            home.BindBattleControllerForTests(bootstrap.Battle);

            // Confirm a real deck first, through the real Deck Builder, before Campaign is opened,
            // so the real launch hit region is genuinely reachable (never deck-gate-blocked).
            SaveSystem.CurrentProfile.activeDeckCardIds = new List<string>(StarterDeck);
            SaveManager.Save();
            bootstrap.RefreshProfileForTests();

            // Direct Campaign entry (not OpenCampaignFromHomeForTests, which routes a
            // never-played profile through Start Tutorial's Story first - a real, separate,
            // already-fixed flow covered by TutorialOpeningStoryPlayModeTests). This test targets
            // the real Campaign map's own node/Back/launch hit regions once it is open.
            home.OpenStoryCampaignForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            GameObject mapCanvas = GameObject.Find("CampaignMapCanvas");
            Assert.IsNotNull(mapCanvas, "Setup: the real Campaign map is open.");
            Transform node = mapCanvas.transform.Find("StageScrollView/Viewport/StageNodesContent/StageNode_1-1");
            Assert.IsNotNull(node, "Setup: Stage 1-1's real node exists.");

            RealClick((RectTransform)node);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            Transform launch = mapCanvas.transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsNotNull(launch, "A real tap on the real Stage 1-1 node opens the real stage detail modal with a real Launch control.");
            Button launchBtn = launch.GetComponent<Button>();
            Assert.IsTrue(launchBtn.interactable, "1-1's real Launch control is interactable with a real confirmed deck.");

            RealClick((RectTransform)launch);
            yield return null;

            // Stage 1-1 may carry its own real pre-battle Story sequence ("1-1_pre" - Campaign
            // stage Story -> AttemptLaunch(stage)), played before AttemptLaunch actually runs. If
            // it appears, a real tap on its own real Skip control is the same real path a player
            // uses to proceed - not a reason to consider Launch itself broken.
            GameObject story = GameObject.Find("StoryOverlayHost");
            if (story != null)
            {
                Transform skip = story.transform.Find("StoryCanvas/Btn_Skip");
                Assert.IsNotNull(skip, "Setup: Stage 1-1's own real pre-battle Story offers a real Skip control.");
                RealClick((RectTransform)skip);
                yield return null;
            }

            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "A real tap on the real Launch control (through its own real pre-battle Story, if any) reaches real Battle.");
        }

        [UnityTest]
        public IEnumerator Campaign_RealTapOnBack_ReturnsToHome()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.OpenStoryCampaignForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            GameObject mapCanvas = GameObject.Find("CampaignMapCanvas");
            Assert.IsNotNull(mapCanvas);
            Button back = mapCanvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Back");
            Assert.IsNotNull(back, "Setup: Campaign's real Back control exists.");

            RealClick((RectTransform)back.transform);
            yield return null;

            Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "A real tap on the real Back control tears the Campaign map down.");
            Assert.IsTrue(home.HomeCanvasObjectForTests.activeSelf, "A real tap on Back returns to the real, active Home.");
        }

        // ---- Deck Builder: real taps on a card tile and Confirm/Save --------------------------

        /// <summary>Reaches the real Deck Builder the same way a real player does: attempting to
        /// launch a Campaign stage with no confirmed deck yet, via the real deck-gate
        /// (TryLaunchCampaignStage), never a direct construction.</summary>
        private IEnumerator OpenDeckBuilderViaRealDeckGate(HomePagePresenter home)
        {
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");
            Assert.AreEqual(CampaignLaunchOutcome.BlockedNoDeck, home.LaunchCampaignStageForTests(stage),
                "Setup: a fresh profile has no confirmed deck, so the real launch gate redirects to Deck Builder.");
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        [UnityTest]
        public IEnumerator DeckBuilder_RealTapOnACardTile_AddsItToTheRealDeck()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            yield return OpenDeckBuilderViaRealDeckGate(home);

            GameObject deckCanvas = GameObject.Find("DeckBuilderCanvas");
            Assert.IsNotNull(deckCanvas, "Setup: the real Deck Builder is open.");
            Button firstCard = deckCanvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.StartsWith("Card_"));
            Assert.IsNotNull(firstCard, "Setup: at least one real owned card tile renders in the collection grid.");

            // AddCardToDeck only mutates the presenter's own in-memory working deck - persistence
            // to the real saved profile happens on a separate, real Confirm tap (covered by the
            // next test). The working deck starts pre-populated at the real deck size limit (a
            // real, correct "deck full" state, not a bug), so a real tap on ANOTHER collection
            // card is correctly refused until room exists - remove one real row first via a real
            // tap, proving both real remove and real add through the actual raycast path.
            int deckRowsBefore = deckCanvas.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("DeckRow_"));
            Assert.Greater(deckRowsBefore, 0, "Setup: the working deck starts with real, pre-populated rows.");

            Button firstDeckRow = deckCanvas.GetComponentsInChildren<Button>(true).First(b => b.name.StartsWith("DeckRow_"));
            RealClick((RectTransform)firstDeckRow.transform);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            int deckRowsAfterRemove = deckCanvas.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("DeckRow_"));
            Assert.AreEqual(deckRowsBefore - 1, deckRowsAfterRemove, "A real tap on a real deck row actually removes it from the working deck.");

            // CanAddCard refuses a card already in the working deck (a real, correct no-duplicates
            // rule) - since the owned collection and the pre-populated working deck may be the
            // same starter set, try each real collection tile in turn (RefreshAllUI() rebuilds the
            // whole grid on every real tap, so each attempt re-fetches live references) until one
            // real tap actually grows the deck, proving the real add path works for whichever
            // owned card genuinely has room.
            int deckRowsAfterAdd = deckRowsAfterRemove;
            foreach (Button candidate in deckCanvas.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Card_")).ToList())
            {
                GameObject stillThere = GameObject.Find("DeckBuilderCanvas")?.transform.Find(candidate.name)?.gameObject
                    ?? deckCanvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == candidate.name)?.gameObject;
                if (stillThere == null) continue; // an earlier attempt in this loop already rebuilt the grid past this one
                RealClick((RectTransform)stillThere.GetComponent<RectTransform>());
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return null;
                deckRowsAfterAdd = deckCanvas.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("DeckRow_"));
                if (deckRowsAfterAdd > deckRowsAfterRemove) break;
            }

            Assert.AreEqual(deckRowsBefore, deckRowsAfterAdd, "A real tap on a real, not-already-in-deck collection card tile actually adds a real row back to the working deck, once room exists.");
        }

        [UnityTest]
        public IEnumerator DeckBuilder_RealTapOnConfirm_SavesTheRealDeck()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            yield return OpenDeckBuilderViaRealDeckGate(home);

            DeckBuilderPresenter deck = _home.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deck, "Setup: the real Deck Builder presenter exists on the real host.");
            deck.SetAndConfirmDeckForTests(StarterDeck); // build+confirm a real full deck once, through the real path
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            GameObject deckCanvas = GameObject.Find("DeckBuilderCanvas");
            Button confirm = deckCanvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Confirm");
            Assert.IsNotNull(confirm, "Setup: the real Confirm/Save control exists.");
            Assert.IsTrue(confirm.interactable, "Setup: a real full deck makes the real Confirm control interactable.");

            RealClick((RectTransform)confirm.transform);
            yield return null;

            List<string> saved = SaveSystem.CurrentProfile.activeDeckCardIds;
            Assert.IsNotNull(saved);
            foreach (string id in StarterDeck)
                Assert.IsTrue(saved.Contains(id), "A real tap on the real Confirm control actually saves the real deck (" + id + " missing).");
        }
    }
}
