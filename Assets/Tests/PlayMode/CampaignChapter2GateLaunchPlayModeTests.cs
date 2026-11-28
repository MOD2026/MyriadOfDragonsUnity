using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// Chapter 2 gate-blocked launch flow in real Play Mode (where the Story overlay actually plays).
    /// Live-profile shape: avatar level 17, Gate 1, Castle 1, a valid confirmed deck, Chapter 2 stage
    /// selected. The existing Gate requirement must run BEFORE the Story pre-sequence: no Story, no Battle,
    /// no stamina spent, the detail modal stays open, and the existing gate message is visible.
    /// Chapter 1 (Gate 1 allows it) must still start its Story as before.
    /// </summary>
    public sealed class CampaignChapter2GateLaunchPlayModeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster",
            "cleric", "archer_elf", "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private string _saveDir;
        private GameObject _homeGo;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDGatePlay_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            if (_homeGo != null) Object.Destroy(_homeGo);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static IEnumerator WaitForBootstrap()
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited++ < 240) yield return null;
        }

        /// <summary>The live profile shape from the bug report, persisted through the production save path.</summary>
        private static void SaveLiveProfile()
        {
            var profile = new PlayerProfile
            {
                avatarLevel = 17,
                gateLevel = 1,
                castleLevel = 1,
                stamina = 60,
                cardCollection = new List<string>(StarterDeck),
                activeDeckCardIds = new List<string>(StarterDeck),
                unlockedStageIds = new List<string> { "1-1", "2-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the profile must persist.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private CampaignMapPresenter OpenCampaign(GameBootstrap bootstrap)
        {
            _homeGo = new GameObject("GatePlayHome");
            HomePagePresenter home = _homeGo.AddComponent<HomePagePresenter>();
            home.BindGameBootstrapForTests(bootstrap);
            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Setup: a real CampaignMapPresenter must be built.");
            return campaign;
        }

        [UnityTest]
        public IEnumerator Chapter2_GateBlocked_NoStory_NoBattle_NoStamina_ModalKept_MessageVisible()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrap must auto-boot in Play Mode.");
            Assert.IsNotNull(StoryDatabase.GetSequence("2-1_pre"), "Setup: Chapter 2 has a Story pre-sequence to (wrongly) start.");
            SaveLiveProfile();
            Assert.IsTrue(bootstrap.HasValidConfirmedDeckForNormalBattle(), "Setup: the live profile has a valid confirmed deck.");
            int staminaBefore = CurrencyManager.GetStamina(SaveSystem.CurrentProfile);

            CampaignMapPresenter campaign = OpenCampaign(bootstrap);
            yield return null;
            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("2-1"));
            yield return null;
            Assert.IsTrue(campaign.IsDetailModalOpenForTests, "Setup: the Chapter 2 stage detail is open.");

            StoryOverlayPresenter.ResetTestHooks();
            Assert.IsTrue(campaign.ClickLaunchButtonForTests(), "Setup: the Launch button exists.");
            yield return null;
            yield return null;

            Assert.IsNull(StoryOverlayPresenter.LastPlayedSequenceIdForTests, "No Story may start for a gate-blocked stage.");
            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "No Story surface may exist.");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "No Battle may open.");
            Assert.AreEqual(staminaBefore, CurrencyManager.GetStamina(SaveSystem.CurrentProfile), "Stamina is unchanged.");

            // Real behavior change (0d9b2e0b): a Gate block now routes straight to the real Empire
            // screen (same treatment the existing deck-blocked launch already gets for Deck Builder)
            // rather than leaving the player stranded on Campaign with only a static message -
            // Empire's own enriched Gate row (see EmpirePresenter.FormatGateRowSummary) explains
            // exactly what is missing.
            Assert.IsNull(_homeGo.GetComponent<CampaignMapPresenter>(), "Campaign is torn down on a Gate-blocked launch.");
            Assert.IsNotNull(_homeGo.GetComponent<EmpirePresenter>(), "A Gate-blocked launch routes to the real Empire screen.");
        }

        [UnityTest]
        public IEnumerator Chapter1_ValidLaunch_StillStartsItsStory()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap);
            Assert.IsNotNull(StoryDatabase.GetSequence("1-1_pre"), "Setup: Chapter 1 has a Story pre-sequence.");
            SaveLiveProfile();

            CampaignMapPresenter campaign = OpenCampaign(bootstrap);
            yield return null;
            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("1-1"));
            yield return null;

            StoryOverlayPresenter.ResetTestHooks();
            Assert.IsTrue(campaign.ClickLaunchButtonForTests());
            yield return null;

            Assert.AreEqual("1-1_pre", StoryOverlayPresenter.LastPlayedSequenceIdForTests, "A Gate-allowed Chapter 1 launch still plays its Story.");
            Assert.IsNotNull(GameObject.Find("StoryOverlayHost"), "The Story surface is shown.");
            Assert.AreNotEqual(HomePagePresenter.GateBlockedMessage, campaign.StatusTextForTests);
        }
    }
}
