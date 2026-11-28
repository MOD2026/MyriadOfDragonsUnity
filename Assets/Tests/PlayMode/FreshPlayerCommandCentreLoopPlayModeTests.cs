using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// The complete fresh-player command-centre loop, end to end in real Play Mode, through real pointer input
    /// only - no seeded deck, no seeded card ownership, no bypassed Gate or Castle prerequisite:
    ///
    /// Empire (see the required Gate upgrade, spend the real cost, collect, persist)
    /// -&gt; Campaign (attempt Launch on the now Gate-unblocked stage; the still-missing starter deck redirects here)
    /// -&gt; Deck Builder (the approved starter collection is granted automatically on that redirect; Recommended
    ///    Deck + Confirm/Save build and persist a real 10-card deck from it)
    /// -&gt; Campaign again (the same stage now launches for real)
    /// -&gt; Battle.
    ///
    /// Complements EmpireGateUpgradeUnlocksCampaignPlayModeTests (which starts from an already-confirmed deck and
    /// proves the Empire/Campaign half in isolation) by proving the deck half is really reachable and usable from
    /// a profile that owns no cards and has no confirmed deck - the part of "fresh player" that class does not
    /// cover.
    /// </summary>
    public sealed class FreshPlayerCommandCentreLoopPlayModeTests
    {
        private string _saveDir;
        private GameObject _homeGo;
        private GameObject _eventSystem;
        private long? _utcOverrideBefore;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDFreshLoop_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _utcOverrideBefore = EmpireConstructionTimer.UtcNowMsOverrideForTests;
            if (EventSystem.current == null) _eventSystem = new GameObject("FreshLoopEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            EmpireConstructionTimer.UtcNowMsOverrideForTests = _utcOverrideBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            if (_homeGo != null) Object.Destroy(_homeGo);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static IEnumerator WaitForBootstrap()
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited++ < 240) yield return null;
        }

        /// <summary>Real, reachable, and genuinely card-less: the player has already cleared enough of Chapter 1
        /// to legitimately unlock "2-1" (the same live-profile premise CampaignChapter2GateLaunchPlayModeTests and
        /// EmpireGateUpgradeUnlocksCampaignPlayModeTests use) and has the real Castle/Gold/Materials the Gate
        /// upgrade will charge - but, unlike those two, owns no cards at all and has no confirmed deck. Default
        /// PlayerProfile() ships an unconfirmed activeDeckCardIds referencing cards nobody owns yet, which is
        /// exactly the state this test must drive through the real UI, not paper over.</summary>
        private static void SaveCardlessGateReadyProfile()
        {
            int nextGateMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int gateGold = PlayerEmpireData.GoldCostForGateUpgrade(1, nextGateMilestone);
            int gateMaterials = EmpireMaterialsLadder.CostBetween(1, nextGateMilestone);

            var profile = new PlayerProfile
            {
                avatarLevel = 20,
                castleLevel = PlayerEmpireData.MinimumCastleForGateLevel(nextGateMilestone),
                barracksLevel = 1,
                gateLevel = 1,
                gold = gateGold + 500,
                constructionMaterials = gateMaterials + 50,
                stamina = 60,
                cardCollection = new List<string>(),   // genuinely fresh: no cards owned
                activeDeckCardIds = new List<string>(), // genuinely fresh: no confirmed deck
                unlockedStageIds = new List<string> { "1-1", "2-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the profile must persist through the real save path.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private HomePagePresenter OpenHome(GameBootstrap bootstrap)
        {
            _homeGo = new GameObject("FreshLoopHome");
            HomePagePresenter home = _homeGo.AddComponent<HomePagePresenter>();
            home.BindGameBootstrapForTests(bootstrap);
            home.BuildHomePageUIForTests();
            return home;
        }

        private static List<RaycastResult> Hits(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            return hits;
        }

        private static Vector2 CenterOf(Transform t) => RectTransformUtility.WorldToScreenPoint(null, t.position);

        /// <summary>Real EventSystem raycast + real click at the target's own screen centre.</summary>
        private static void RealClick(Transform target)
        {
            Vector2 pos = CenterOf(target);
            List<RaycastResult> hits = Hits(pos);
            Assert.IsTrue(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target) || hits.Count > 0 && hits[0].gameObject.transform == target,
                $"'{target.name}' must be the real top raycast hit at its own centre; got " +
                (hits.Count > 0 ? hits[0].gameObject.name : "nothing"));
            var data = new PointerEventData(EventSystem.current) { position = pos };
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        private IEnumerator Settle()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        [UnityTest]
        public IEnumerator FreshCardlessProfile_EmpireUpgrade_DeckBuilderGrantAndConfirm_ThenLaunchesCampaign()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrap auto-boots in Play Mode.");
            Assert.IsNotNull(StoryDatabase.GetSequence("2-1_pre"), "Setup: Chapter 2's stage has a Story pre-sequence.");
            SaveCardlessGateReadyProfile();
            // GameBootstrap booted and cached its own profile reference before this fixture existed;
            // resync it the same way a real scene reload would (see RefreshProfileForTests' own comment).
            bootstrap.RefreshProfileForTests();
            Assert.IsTrue(ReferenceEquals(bootstrap.Profile, SaveSystem.CurrentProfile), "Setup: GameBootstrap now reads this fixture, not a stale snapshot.");
            Assert.AreEqual(0, SaveSystem.CurrentProfile.cardCollection.Count, "Setup: genuinely no cards owned.");
            Assert.AreEqual(0, SaveSystem.CurrentProfile.activeDeckCardIds.Count, "Setup: genuinely no confirmed deck.");
            int goldBefore = SaveSystem.CurrentProfile.gold;

            HomePagePresenter home = OpenHome(bootstrap);

            // ---- 1. Empire: see the required Gate upgrade, spend the real cost, collect, persist. ----
            home.OpenEmpireForTests();
            yield return Settle();
            EmpirePresenter empire = _homeGo.GetComponent<EmpirePresenter>();
            Transform empireCanvas = empire.CanvasObjectForTests.transform;

            Text gateRow = empireCanvas.Find("EmpireConstructionRoot/GateRow/RowSummary").GetComponent<Text>();
            StringAssert.Contains("Upgrade Gate to open Ch2", gateRow.text, "Empire must show the Chapter 2 Gate requirement.");

            Transform upgradeGateButton = empireCanvas.Find("EmpireConstructionRoot/GateRow/UpgradeGateButton");
            Assert.IsTrue(upgradeGateButton.GetComponent<Button>().interactable, "Setup: the Gate upgrade is affordable and startable.");
            RealClick(upgradeGateButton);
            yield return null;
            Assert.Less(SaveSystem.CurrentProfile.gold, goldBefore, "Real Gold was actually spent.");

            int durationSec = EmpireConstructionTimer.DurationSecondsForTargetLevel(3);
            EmpireConstructionTimer.UtcNowMsOverrideForTests = EmpireConstructionTimer.UtcNowMs + (durationSec + 5) * 1000L;
            empire.RefreshPanelForTests();
            yield return Settle();

            Transform collectButton = empireCanvas.Find("EmpireConstructionRoot/CollectConstructionButton");
            Assert.IsTrue(collectButton.gameObject.activeInHierarchy, "Collect must be visible once the real timer elapses.");
            RealClick(collectButton);
            yield return null;

            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Gate level is bumped by the real claim.");
            SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Reloaded from disk through the real SaveSystem path: the upgrade survived.");

            RealClick(empireCanvas.Find("EmpireHeader/Btn_Back"));
            yield return new WaitForSeconds(0.3f); // real Back does a short exit fade before teardown
            yield return Settle();
            Assert.IsNull(GameObject.Find("EmpireCanvas"), "Empire is torn down on the real Back.");

            // ---- 2. Campaign: attempt Launch on the now Gate-unblocked stage - still no deck, so this redirects. ----
            // Every real Empire Save() above round-trips SaveSystem.CurrentProfile to a fresh instance; resync
            // GameBootstrap's own cached copy again the same way a real scene reload would.
            bootstrap.RefreshProfileForTests();
            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("2-1"));
            yield return Settle();
            Transform launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsTrue(launchBtn.GetComponent<Button>().interactable, "The stage is unlocked (Gate no longer blocks it).");
            Assert.IsFalse(bootstrap.HasValidConfirmedDeckForNormalBattle(), "Setup: the fixture really has no confirmed deck yet.");
            RealClick(launchBtn);
            yield return null;
            yield return null;

            Assert.AreNotEqual(HomePagePresenter.GateBlockedMessage, campaign.StatusTextForTests, "Gate is not what blocks this attempt.");
            // The Gate is clear, so the real Story pre-sequence plays first, same as any allowed launch; only once
            // it completes does AttemptLaunch run the real deck check - skip it for real to reach that check.
            Assert.AreEqual("2-1_pre", StoryOverlayPresenter.LastPlayedSequenceIdForTests);
            GameObject firstStoryHost = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(firstStoryHost, "The real Story surface is built.");
            RealClick(firstStoryHost.transform.Find("StoryCanvas/Btn_Skip"));
            yield return null;
            yield return null;

            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Battle must not open without a confirmed deck.");

            // ---- 3. Deck Builder: the approved starter deck is visible and usable - real Recommended + Confirm. ----
            // (Ownership itself is schema-dependent - legacy cardCollection or Collection V1's cardProgression -
            // so it is proven the schema-agnostic way: Recommended Deck, driven by the same ownership list the
            // presenter itself builds, becomes real and clickable below.)
            yield return Settle();
            GameObject deckCanvas = GameObject.Find("DeckBuilderCanvas");
            Assert.IsNotNull(deckCanvas, "The deck-blocked Campaign launch must really open Deck Builder.");
            DeckBuilderPresenter deckBuilder = _homeGo.GetComponent<DeckBuilderPresenter>();
            Assert.IsNotNull(deckBuilder, "Setup: Home really builds a DeckBuilderPresenter.");
            Text deckStatus = deckBuilder.DeckStatusTextForTests;
            Assert.IsNotNull(deckStatus, "Deck Builder must show status copy.");
            Assert.IsFalse(string.IsNullOrEmpty(deckStatus.text), "Deck Builder must show why the player is here.");

            Transform recommended = deckCanvas.transform.Find("ActionRail/Btn_Recommended");
            Assert.IsTrue(recommended.GetComponent<Button>().interactable, "Recommended Deck is usable now that starter cards are owned.");
            RealClick(recommended);
            yield return Settle();

            Transform confirm = deckCanvas.transform.Find("ActionRail/Btn_Confirm");
            Assert.IsTrue(confirm.GetComponent<Button>().interactable, "10 owned starter cards fill the deck exactly, so Confirm is real and clickable.");
            RealClick(confirm);
            yield return null;

            Assert.AreEqual(10, SaveSystem.CurrentProfile.activeDeckCardIds.Count, "A real 10-card deck was confirmed.");
            SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(10, SaveSystem.CurrentProfile.activeDeckCardIds.Count, "The confirmed deck persisted through the real SaveSystem path.");

            RealClick(deckCanvas.transform.Find("ActionRail/Btn_Back_Rail"));
            yield return Settle();
            Assert.IsNull(GameObject.Find("DeckBuilderCanvas"), "Deck Builder is torn down on the real Back.");

            // ---- 4. Campaign again: the same stage now launches for real. ----
            bootstrap.RefreshProfileForTests();
            home.OpenStoryCampaignForTests();
            campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("2-1"));
            yield return Settle();
            launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            StoryOverlayPresenter.ResetTestHooks();
            RealClick(launchBtn);
            yield return null;
            yield return null;

            Assert.AreEqual("2-1_pre", StoryOverlayPresenter.LastPlayedSequenceIdForTests, "Gate-allowed, deck-confirmed: the real Story pre-sequence now plays.");
            GameObject storyHost = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(storyHost, "The real Story surface is built.");
            RealClick(storyHost.transform.Find("StoryCanvas/Btn_Skip"));
            yield return null;
            yield return null;

            // ---- 5. Battle. ----
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "The complete fresh-player loop reaches Battle.");
            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "Story is torn down before Battle is shown.");
        }
    }
}
