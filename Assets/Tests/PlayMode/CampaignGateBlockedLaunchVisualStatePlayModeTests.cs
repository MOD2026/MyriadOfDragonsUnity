using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// A stage stage order has unlocked but the Gate still blocks must never show the same opaque,
    /// ready-to-tap LAUNCH BATTLE control a genuinely launchable stage shows - a distinct, visibly
    /// blocked state, with the existing click redirect to Empire still firing on a real tap. Stage
    /// order, Gate rules, SaveSystem and the Battle path are all read-only here; nothing in
    /// CampaignMapPresenter/HomePagePresenter's existing ownership of them changes.
    /// </summary>
    public sealed class CampaignGateBlockedLaunchVisualStatePlayModeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf",
            "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private string _saveDir;
        private GameObject _homeGo;
        private GameObject _eventSystem;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDGateVisual_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            if (EventSystem.current == null) _eventSystem = new GameObject("GateVisualEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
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

        /// <summary>Same live-profile premise as EmpireGateUpgradeUnlocksCampaignPlayModeTests/
        /// CampaignChapter2GateLaunchPlayModeTests: "2-1" is legitimately unlocked (stage-order reward
        /// chain), Gate level 1 still blocks Chapter 2. A confirmed starter deck keeps the deck gate out
        /// of the way, so only the Gate visual state is under test.</summary>
        private static void SaveGateBlockedProfile()
        {
            var profile = new PlayerProfile
            {
                gateLevel = 1,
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
            _homeGo = new GameObject("GateVisualHome");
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

        private static void RealClick(Transform target)
        {
            Vector2 pos = CenterOf(target);
            List<RaycastResult> hits = Hits(pos);
            Assert.IsTrue(hits.Count > 0 && (hits[0].gameObject.transform == target || hits[0].gameObject.transform.IsChildOf(target)),
                $"'{target.name}' must be the real top raycast hit at its own centre; got " + (hits.Count > 0 ? hits[0].gameObject.name : "nothing"));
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
        public IEnumerator GateBlockedStage_ShowsTheDistinctBlockedLaunchState_NotTheOpaqueLaunchBattleButton()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrap auto-boots in Play Mode.");
            SaveGateBlockedProfile();

            HomePagePresenter home = OpenHome(bootstrap);
            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, "Setup: Home really builds a CampaignMapPresenter.");
            Assert.IsTrue(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("2-1")),
                "Setup: Stage 2-1 is unlocked by order but still Gate-blocked.");
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("2-1"));
            yield return Settle();

            Transform launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsNotNull(launchBtn, "The stage is order-unlocked, so the Launch control still exists.");
            Text label = launchBtn.Find("Text").GetComponent<Text>();

            // Superseded by ed658304's later, more complete fix (also closes the progression-locked
            // blank-gap case this commit's own diff left open): the distinct state is now a gold-
            // tinted "UPGRADE GATE" label, not a tinted background well - see OpenStageDetails' own
            // comment on launchLabel/gateBlocked.
            Assert.AreEqual("UPGRADE GATE", label.text,
                "A Gate-blocked but order-unlocked stage must not read the same LAUNCH BATTLE label as a real launch.");
            Assert.AreEqual(new Color(1f, 0.86f, 0.4f), label.color,
                "The label must be visibly gold-tinted, not the ordinary launchable text colour.");

            // The existing click redirect must keep firing on a real tap - same behaviour, only the
            // pre-tap appearance changed.
            RealClick(launchBtn);
            yield return new WaitForSeconds(0.05f);
            yield return Settle();

            Assert.IsNull(_homeGo.GetComponent<CampaignMapPresenter>(), "Campaign is torn down on the Gate-blocked redirect.");
            Assert.IsNotNull(_homeGo.GetComponent<EmpirePresenter>(), "A real tap still routes to the real Empire screen.");
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "No Battle is ever revealed by a Gate-blocked launch.");
        }

        [UnityTest]
        public IEnumerator GateAllowedStage_KeepsTheOrdinaryOpaqueLaunchBattleButton()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            SaveGateBlockedProfile(); // gateLevel 1 - Chapter 1 is always Gate-allowed regardless

            HomePagePresenter home = OpenHome(bootstrap);
            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-1")));
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("1-1"));
            yield return Settle();

            Transform launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Text label = launchBtn.Find("Text").GetComponent<Text>();
            Image art = launchBtn.GetComponent<Image>();

            Assert.AreEqual("LAUNCH BATTLE", label.text, "A genuinely launchable stage keeps its ordinary label.");
            Assert.Greater(art.color.a, 0.99f, "An unlocked Launch Battle button is opaque (approved primary-action skin).");
            Assert.AreNotEqual(new Color(1f, 0.86f, 0.4f), label.color, "The unlocked label is not the gold Gate-blocked tint.");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-1")), "It is distinct from the blocked state.");
            Assert.IsTrue(launchBtn.GetComponent<Button>().interactable);
        }
    }
}
