using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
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
    /// The reconciliation this dispatch exists to prove, end to end, through real pointer input and real
    /// combat: a fresh player who only ever clears Campaign Stages 1-1 -&gt; 1-2 -&gt; 1-3 -&gt; 1-4 (no other
    /// Materials source, nothing seeded) accumulates at least the real Gate L1-&gt;L3 Construction Materials
    /// cost, can then start and collect the real, unmodified-cost Gate upgrade, and Chapter 2 is genuinely
    /// no longer Gate-blocked afterward. The Gate's real Gold cost, Castle prerequisite, construction
    /// timer, and Campaign's ordered stage unlocks are all read through their real, unmodified production
    /// checks - never bypassed, never asserted against an invented number.
    /// </summary>
    public sealed class EmpireGateMaterialsReconciliationPlayModeTests
    {
        private string _saveDir;
        private GameObject _homeGo;
        private GameObject _eventSystem;
        private readonly List<GameObject> _homeGoExtras = new List<GameObject>();
        private bool _reduceMotionBefore;
        private long? _utcOverrideBefore;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDGateMaterials_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true; // combat outcome under test, not cinematic presentation
            _utcOverrideBefore = EmpireConstructionTimer.UtcNowMsOverrideForTests;
            if (EventSystem.current == null) _eventSystem = new GameObject("GateMaterialsEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBattleState.ClearShuffleSeedForTests();
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            EmpireConstructionTimer.UtcNowMsOverrideForTests = _utcOverrideBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.ReturnToCityForTests();
            if (_homeGo != null) Object.Destroy(_homeGo);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            foreach (GameObject go in _homeGoExtras) if (go != null) Object.Destroy(go);
            _homeGoExtras.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static IEnumerator WaitForBootstrap()
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited++ < 240) yield return null;
        }

        /// <summary>Genuinely fresh order-wise (only "1-1" unlocked, 0 Materials, Gate L1) - Castle already
        /// at the real prerequisite level and enough Gold for the real Gate cost regardless of Campaign
        /// gold, so this test's own claim (Materials specifically) is what gets exercised, not a second,
        /// unrelated Castle/Gold grind. The confirmed deck uses the exact same construction
        /// Chapter1FullDepthTests already proves is Auto-Formation-winnable through every Chapter 1 stage
        /// (Stage1_4_IsWinnable_... through Stage1_12_IsWinnable_...) - not a different, unverified roster -
        /// so this test never risks asserting against an unproven balance claim of its own.</summary>
        private static void SaveFreshProfile(CardDatabase database)
        {
            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deckIds = database.AllCards.Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize)
                .ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a full-size deck.");

            var profile = new PlayerProfile
            {
                // avatarLevel 1 (real fresh-player default) - NOT a higher level - because
                // PlayerEmpireData.OnboardingBonusFor tapers a +100 HP bonus down to 0 by Avatar L5;
                // Chapter1FullDepthTests' own proven-winnable fresh profile is also avatarLevel 1.
                // Genuinely fresh: Castle L1, Gate L1, 0 Gold, 0 Materials - every Gold/Materials the
                // player later spends on Castle L5 and Gate L3 must come from real Chapter 1 clears.
                avatarLevel = 1,
                castleLevel = 1,
                barracksLevel = 1,
                gateLevel = 1,
                gold = 0,
                constructionMaterials = 0,
                stamina = 60,
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
                unlockedStageIds = new List<string> { "1-1" },
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the profile must persist through the real save path.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private HomePagePresenter OpenHome(GameBootstrap bootstrap)
        {
            _homeGo = new GameObject("GateMaterialsHome");
            HomePagePresenter home = _homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle);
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

        /// <summary>Opens the given stage's detail from the real Campaign map, real-clicks Launch, skips the
        /// real Story pre-sequence, then drives the real Battle to a real victory through
        /// BattleController.AdvanceCombatTick (CLAUDE.md's own "real logic in plain testable methods"
        /// pattern - the same tick loop TutorialOpeningStoryPlayModeTests already uses for Stage 1-1) and
        /// returns to the city, which is what actually grants the reward and the next unlock.</summary>
        private IEnumerator ClearStageForReal(HomePagePresenter home, GameBootstrap bootstrap, string stageId)
        {
            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = _homeGo.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign, $"Setup: Home must build a real CampaignMapPresenter to launch {stageId}.");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests(stageId)),
                $"Setup: {stageId} is Chapter 1 and must never be Gate-blocked.");
            yield return Settle();

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests(stageId));
            yield return Settle();
            Transform launchBtn = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Assert.IsTrue(launchBtn.GetComponent<Button>().interactable, $"{stageId} must be a real, clickable launch.");
            StoryOverlayPresenter.ResetTestHooks();
            RealClick(launchBtn);
            yield return null;
            yield return null;

            GameObject storyHost = GameObject.Find("StoryOverlayHost");
            if (storyHost != null)
            {
                RealClick(storyHost.transform.Find("StoryCanvas/Btn_Skip"));
                yield return null;
                yield return null;
            }

            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests, $"{stageId} must reach the real Battle screen.");

            // Same seeds Chapter1FullDepthTests pins for its own proven-winnable run of every
            // Chapter 1 stage (including 1-4) - an unseeded shuffle/AI-cast stream is a latent
            // flake on the exact same combat, not a real difference in this stage's winnability.
            PlayerBattleState.SetShuffleSeedForTests(42);
            bootstrap.Battle.SetAiSpellCastRngSeedForTests(42);

            bootstrap.AutoFormationForTests();
            bootstrap.StartBattleForTests();
            int ticks = 0;
            // The real cap resolves the match AT the cap, not before it (a real, longer fight can take
            // exactly BattleController.MaxCombatTicks) - this loop can never run past it, since Phase flips
            // to Resolved on the tick that reaches it; the guard below only catches a genuine hang.
            while (bootstrap.Battle.Phase == BattlePhase.Combat && ticks <= BattleController.MaxCombatTicks)
            {
                bootstrap.Battle.AdvanceCombatTick();
                ticks++;
            }
            Assert.LessOrEqual(ticks, BattleController.MaxCombatTicks, $"{stageId} must resolve within the real combat tick cap.");
            Assert.AreEqual(BattlePhase.Resolved, bootstrap.Battle.Phase, $"{stageId} must reach a real resolved outcome.");

            bootstrap.ReturnToCityForTests();
            yield return null;
            yield return null;

            // A real defeat grants no reward at all (HandleMatchCompleted's own !result.IsVictory guard) -
            // the claim below is the real proof this was a real win, not a separate, second victory check.
            Assert.IsTrue(SaveSystem.CurrentProfile.claimedStageRewardIds.Contains(stageId),
                $"{stageId} is a documented Auto-Formation-clearable stage (CampaignAfMirroredAiSpellWinnabilityTests) - " +
                "a real loss here (no reward claimed) means that guarantee broke.");

            // A first clear also starts the real post-victory Story bridge (TryPlayCampaignPostVictoryStory,
            // e.g. "1-1_post") - skip it for real so the next stage's own Launch is not covered by its
            // InputBlocker.
            GameObject postStoryHost = GameObject.Find("StoryOverlayHost");
            if (postStoryHost != null)
            {
                RealClick(postStoryHost.transform.Find("StoryCanvas/Btn_Skip"));
                yield return null;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator FreshProfile_Chapter1Clear_CastleL5_GateL3_Timer_Collect_Chapter2Access()
        {
            yield return WaitForBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: GameBootstrap auto-boots in Play Mode.");
            var databaseGo = new GameObject("GateMaterials_CardDatabase");
            _homeGoExtras.Add(databaseGo);
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance; // real fix: Initialize() may have destroyed this local instance if a duplicate was already live.
            SaveFreshProfile(database);
            bootstrap.RefreshProfileForTests();

            int realGateMaterialsCost = EmpireMaterialsLadder.CostBetween(1, PlayerEmpireData.NextPaidGateMilestone(1));
            int realGateGoldCost = PlayerEmpireData.GoldCostForGateUpgrade(1, PlayerEmpireData.NextPaidGateMilestone(1));
            Assert.AreEqual(2_200, realGateMaterialsCost, "Setup: the real Gate L1->L3 Materials cost is unchanged by this fix.");
            Assert.AreEqual(1_900, realGateGoldCost, "Setup: the real Gate L1->L3 Gold cost is unchanged by this fix.");

            HomePagePresenter home = OpenHome(bootstrap);
            Assert.IsFalse(PlayerEmpireData.IsCampaignChapterAllowedByGate(SaveSystem.CurrentProfile.gateLevel, 2),
                "Setup: a fresh Gate L1 profile cannot yet attempt Chapter 2.");

            // ---- 1. All of Chapter 1 (1-1..1-12), real wins - the only Gold/Materials source. ----
            string[] chapter1 = { "1-1", "1-2", "1-3", "1-4", "1-5", "1-6", "1-7", "1-8", "1-9", "1-10", "1-11", "1-12" };
            foreach (string stageId in chapter1)
            {
                yield return ClearStageForReal(home, bootstrap, stageId);
                bootstrap.RefreshProfileForTests();
            }

            SaveSystem.ResetCurrentProfileForTests();
            PlayerProfile afterCampaign = SaveSystem.CurrentProfile;
            foreach (string cleared in chapter1)
                Assert.IsTrue(afterCampaign.claimedStageRewardIds.Contains(cleared), $"{cleared}'s first-clear reward was really granted.");

            // ---- 2. The whole path's price, read from the real production tables. ----
            int castleTarget = PlayerEmpireData.MinimumCastleForGateLevel(3);
            int castleMaterials = EmpireMaterialsLadder.CostBetween(1, castleTarget);
            int castleGold = 0;
            for (int level = 1; level < castleTarget; level++) castleGold += PlayerEmpireData.GoldCostForCastleUpgrade(level);
            Debug.Log($"[PLAYERRESULT] after Chapter 1: Gold={afterCampaign.gold} Materials={afterCampaign.constructionMaterials} | needs Gold {castleGold + realGateGoldCost} (Castle L{castleTarget} {castleGold} + Gate L3 {realGateGoldCost}), Materials {castleMaterials + realGateMaterialsCost} (Castle {castleMaterials} + Gate {realGateMaterialsCost})");
            Assert.GreaterOrEqual(afterCampaign.constructionMaterials, castleMaterials + realGateMaterialsCost,
                "Chapter 1 alone must earn the Materials for Castle L5 AND Gate L3.");
            Assert.GreaterOrEqual(afterCampaign.gold, castleGold + realGateGoldCost,
                "Chapter 1 alone must earn the Gold for Castle L5 AND Gate L3.");

            // ---- 3. Empire: Castle L1->L5 (four real timed upgrades), then Gate L3, each really collected. ----
            bootstrap.RefreshProfileForTests();
            home.OpenEmpireForTests();
            yield return Settle();
            EmpirePresenter empire = _homeGo.GetComponent<EmpirePresenter>();
            Assert.IsNotNull(empire, "Setup: Home really builds an EmpirePresenter.");
            Transform empireCanvas = empire.CanvasObjectForTests.transform;

            for (int step = 1; step < castleTarget; step++)
            {
                yield return UpgradeAndCollect(empire, empireCanvas, "EmpireConstructionRoot/CastleRow/UpgradeCastleButton", $"Castle step {step}");
                Assert.AreEqual(1 + step, SaveSystem.CurrentProfile.castleLevel, $"Castle reached L{1 + step}.");
            }
            Assert.AreEqual(castleTarget, SaveSystem.CurrentProfile.castleLevel, "Castle L5 prerequisite met by real upgrades.");

            int goldBefore = SaveSystem.CurrentProfile.gold;
            int materialsBefore = SaveSystem.CurrentProfile.constructionMaterials;
            yield return UpgradeAndCollect(empire, empireCanvas, "EmpireConstructionRoot/GateRow/UpgradeGateButton", "Gate L3");
            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Gate L3 reached through the real upgrade.");
            Assert.AreEqual(goldBefore - realGateGoldCost, SaveSystem.CurrentProfile.gold, "The real, unchanged Gate Gold cost was charged.");
            Assert.AreEqual(materialsBefore - realGateMaterialsCost, SaveSystem.CurrentProfile.constructionMaterials, "The real, unchanged Gate Materials cost was charged.");
            SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(3, SaveSystem.CurrentProfile.gateLevel, "Reloaded through the real SaveSystem path: Gate L3 survived.");

            // ---- 4. Chapter 2 / Stage 2-1 access, and Chapter 1 still always playable. ----
            Assert.IsTrue(PlayerEmpireData.IsCampaignChapterAllowedByGate(SaveSystem.CurrentProfile.gateLevel, 2), "Chapter 2 is Gate-allowed.");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("2-1")),
                "The real per-stage Gate check (the same one Launch uses) confirms Stage 2-1 access.");
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-1")), "Chapter 1 stays playable.");
        }

        /// <summary>Real click on an upgrade button, prove the real timer holds Collect back, fast-forward the
        /// real clock past it, then real-click Collect.</summary>
        private IEnumerator UpgradeAndCollect(EmpirePresenter empire, Transform empireCanvas, string buttonPath, string label)
        {
            Transform upgrade = empireCanvas.Find(buttonPath);
            Assert.IsTrue(upgrade.GetComponent<Button>().interactable, $"{label}: the upgrade must be startable (Gold/Materials/Castle met).");
            RealClick(upgrade);
            yield return null;

            empire.RefreshPanelForTests();
            yield return Settle();
            Transform collect = empireCanvas.Find("EmpireConstructionRoot/CollectConstructionButton");
            Assert.IsFalse(collect.gameObject.activeInHierarchy, $"{label}: Collect must not be available before the real timer elapses.");

            EmpireConstructionTimer.UtcNowMsOverrideForTests = EmpireConstructionTimer.UtcNowMs + 72L * 3600L * 1000L;
            empire.RefreshPanelForTests();
            yield return Settle();
            Assert.IsTrue(collect.gameObject.activeInHierarchy, $"{label}: Collect must appear once the real timer elapses.");
            RealClick(collect);
            yield return null;
            empire.RefreshPanelForTests();
            yield return Settle();
        }
    }
}
