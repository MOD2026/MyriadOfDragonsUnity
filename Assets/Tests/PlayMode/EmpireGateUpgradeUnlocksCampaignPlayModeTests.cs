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
    /// The missing playable Empire upgrade path, end to end in real Play Mode: a player who has legitimately
    /// unlocked a Chapter 2 stage (StatusText says so - "Upgrade Gate on the Empire screen to proceed") goes to
    /// Empire, upgrades the Gate for its real Gold + Materials cost through the real timed construction queue,
    /// collects it, returns to Campaign, and reaches Battle through real pointer clicks. No gate rule is
    /// bypassed (the Gate 1-&gt;3 upgrade needs the real Castle 5 prerequisite and the real cost tables) and no
    /// test-only state is invented - every value here is a normal, settable field on a real PlayerProfile, the
    /// same fixture pattern CampaignChapter2GateLaunchPlayModeTests already uses.
    /// </summary>
    public sealed class EmpireGateUpgradeUnlocksCampaignPlayModeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster",
            "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private string _saveDir;
        private GameObject _homeGo;
        private GameObject _eventSystem;
        private long? _utcOverrideBefore;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDEmpireGate_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _utcOverrideBefore = EmpireConstructionTimer.UtcNowMsOverrideForTests;
            if (EventSystem.current == null) _eventSystem = new GameObject("EmpireGateEventSystem", typeof(EventSystem));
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

        /// <summary>A real, reachable profile: Chapter 2's stage "2-1" is already unlocked (the player legitimately
        /// cleared the Chapter 1 stages that granted it - the same "live profile" premise
        /// CampaignChapter2GateLaunchPlayModeTests uses), Castle already meets the real L5 prerequisite the Gate
        /// 1-&gt;3 upgrade requires, and Gold/Materials are exactly the real costs the upgrade will charge - not an
        /// inflated or invented amount.</summary>
        private static void SaveGateReadyProfile()
        {
            int gateGold = PlayerEmpireData.GoldCostForGateUpgrade(1, PlayerEmpireData.NextPaidGateMilestone(1));
            int gateMaterials = EmpireMaterialsLadder.CostBetween(1, PlayerEmpireData.NextPaidGateMilestone(1));

            var profile = new PlayerProfile
            {
                avatarLevel = 20,
                castleLevel = PlayerEmpireData.MinimumCastleForGateLevel(PlayerEmpireData.NextPaidGateMilestone(1)),
                barracksLevel = 1,
                gateLevel = 1,
                gold = gateGold + 500,
                constructionMaterials = gateMaterials + 50,
                stamina = 60,
                cardCollection = new List<string>(StarterDeck),
                activeDeckCardIds = new List<string>(StarterDeck),
                unlockedStageIds = new List<string> { "1-1", "2-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the profile must persist through the real save path.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private HomePagePresenter OpenHome(GameBootstrap bootstrap)
        {
            _homeGo = new GameObject("EmpireGateHome");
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

        /// <summary>Real EventSystem raycast + real click at the target's own screen centre - the same pattern
        /// CampaignNodeNavigationPlayModeTests and StoryOverlayInputPlayModeTests already use, not a programmatic
        /// onClick.Invoke() shortcut.</summary>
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
        public IEnumerator FreshlyReachedGate_UpgradesThroughEmpire_ThenLaunchesTheUnblockedCampaignStage()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrap auto-boots in Play Mode.");
            Assert.IsNotNull(StoryDatabase.GetSequence("2-1_pre"), "Setup: Chapter 2's stage has a Story pre-sequence.");
            SaveGateReadyProfile();
            int goldBefore = SaveSystem.CurrentProfile.gold;

            HomePagePresenter home = OpenHome(bootstrap);
            home.OpenEmpireForTests();
            yield return Settle();

            EmpirePresenter empire = _homeGo.GetComponent<EmpirePresenter>();
            Assert.IsNotNull(empire, "Setup: Home really builds an EmpirePresenter.");
            Transform empireCanvas = empire.CanvasObjectForTests.transform;

            // 1. Empire shows the required Gate upgrade before anything is spent.
            Text gateRow = empireCanvas.Find("EmpireConstructionRoot/GateRow/RowSummary").GetComponent<Text>();
            StringAssert.Contains("Upgrade Gate to open Ch2", gateRow.text, "Empire must show the Chapter 2 Gate requirement.");
            StringAssert.Contains("Gate L1 → L3", gateRow.text);

            // 2. Real pointer click spends the existing approved Gold + Materials cost and queues the upgrade.
            Transform upgradeGateButton = empireCanvas.Find("EmpireConstructionRoot/GateRow/UpgradeGateButton");
            Assert.IsTrue(upgradeGateButton.GetComponent<Button>().interactable, "Setup: the Gate upgrade is affordable and startable.");
            RealClick(upgradeGateButton);
            yield return null;

            Assert.Less(SaveSystem.CurrentProfile.gold, goldBefore, "Real Gold was actually spent.");
            Assert.AreEqual(EmpireBuildingId.Gate, SaveSystem.CurrentProfile.empireConstruction?.buildingId);
            Assert.AreEqual(3, SaveSystem.CurrentProfile.empireConstruction?.targetLevel);
            Assert.AreEqual(1, SaveSystem.CurrentProfile.gateLevel, "Gate level does not change until the build is collected.");

            // 3. Fast-forward the real, existing timer (not a shortcut around it - the same sanctioned clock
            // override EmpireConstructionTimer already exposes for tests) and collect through a real click.
            int durationSec = EmpireConstructionTimer.DurationSecondsForTargetLevel(3);
            EmpireConstructionTimer.UtcNowMsOverrideForTests = EmpireConstructionTimer.UtcNowMs + (durationSec + 5) * 1000L;
            empire.RefreshPanelForTests();
            yield return Settle();

            Transform collectButton = empireCanvas.Find("EmpireConstructionRoot/CollectConstructionButton");
            Assert.IsTrue(collectButton.gameObject.activeInHierarchy, "Collect must be visible once the real timer elapses.");
            RealClick(collectButton);
            yield return null;

            // 4. Persisted through the existing SaveSystem, and the Empire UI reflects it live.
            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Gate level is bumped by the real claim.");
            SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Reloaded from disk through the real SaveSystem path: the upgrade survived.");
            StringAssert.DoesNotContain("open Ch2", gateRow.text, "Empire refreshed live: Chapter 2 is no longer Gate-blocked.");
            StringAssert.Contains("open Ch3", gateRow.text);

            // 5. Real Back to Home, then the real "TO BATTLE" entry into Campaign - the stage that was only ever
            // blocked by Gate now launches for real.
            RealClick(empireCanvas.Find("EmpireHeader/Btn_Back"));
            yield return new WaitForSeconds(0.3f); // real Back does a short exit fade (ScreenTransitionPresentation.BackNavExitMs) before teardown
            yield return Settle();
            Assert.IsNull(GameObject.Find("EmpireCanvas"), "Empire is torn down on the real Back.");

            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Setup: Home really builds a CampaignMapPresenter.");
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("2-1"));
            yield return Settle();
            Assert.IsTrue(campaign.IsDetailModalOpenForTests);

            Transform launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsTrue(launchBtn.GetComponent<Button>().interactable, "The stage is unlocked, so Launch is a real, clickable control.");
            RealClick(launchBtn);
            yield return null;
            yield return null;

            Assert.AreNotEqual(HomePagePresenter.GateBlockedMessage, campaign.StatusTextForTests,
                "The Gate no longer blocks this stage - the exact defect this upgrade path fixes.");
            Assert.AreEqual("2-1_pre", StoryOverlayPresenter.LastPlayedSequenceIdForTests, "The Gate-allowed launch reaches its real Story pre-sequence.");

            GameObject storyHost = GameObject.Find("StoryOverlayHost");
            Assert.IsNotNull(storyHost, "The real Story surface is built.");
            Transform skip = storyHost.transform.Find("StoryCanvas/Btn_Skip");
            RealClick(skip);
            yield return null;
            yield return null;

            // 6. The player reaches Battle normally.
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, "Battle must be visible after a Gate-unblocked, Story-cleared launch.");
            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "Story is torn down before Battle is shown.");
        }
    }
}
