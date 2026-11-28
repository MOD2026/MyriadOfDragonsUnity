using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The real Empire progression state: the Gate row must clearly show Gold, Construction Materials
    /// (cost and current balance for both), the build timer once queued, and exactly why Upgrade is
    /// unavailable when it is - all without changing the real Gate L1-&gt;L3 cost
    /// (EmpireMaterialsLadder.CostBetween(1,3) = 2,200) or its Castle prerequisite
    /// (PlayerEmpireData.MinimumCastleForGateLevel(3) = 5). Also covers the two other requirements this
    /// dispatch closes: Stage 1-1 stays battle-ready from a genuinely fresh profile with the starter
    /// deck, and the approved early-Campaign Construction Materials income that previously did not
    /// exist at all.
    /// </summary>
    public class EmpireGateRowClarityAndMaterialsIncomeTests
    {
        private static readonly string[] StarterDeck =
        {
            "warrior", "novice_knight", "goblin_caster", "cleric", "archer_elf",
            "fox", "bunny", "forest", "tribal_warrior", "undead_soldier",
        };

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGateClarity_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            // CR-123: with the living-scene art present the classic Castle / Barracks / Gate rows are never built; these tests are about those rows, so they ask for the classic map
            EmpirePresenter.ForceClassicMapForTests = true;
        }

        [TearDown]
        public void TearDown()
        {
            EmpirePresenter.ForceClassicMapForTests = false;
            EmpireConstructionTimer.ClearTestClock();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private void SaveProfile(System.Action<PlayerProfile> configure)
        {
            var profile = new PlayerProfile();
            configure(profile);
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: profile must persist.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private Text GateRow(EmpirePresenter presenter)
        {
            Text row = presenter.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/GateRow/RowSummary")?.GetComponent<Text>();
            Assert.IsNotNull(row, "the classic map builds EmpireConstructionRoot/GateRow/RowSummary (EmpirePresenter.ForceClassicMapForTests)");
            return row;
        }

        private CardDatabase SpawnDatabase()
        {
            var go = new GameObject("GateClarity_CardDatabase");
            _spawned.Add(go);
            CardDatabase database = go.AddComponent<CardDatabase>();
            database.Initialize();
            return CardDatabase.Instance; // survivor, per this codebase's own established fix
        }

        // ---------------------------------------------------------------- Gate row clarity

        [Test]
        public void GateRow_ShowsGoldAndMaterialsCostAndCurrentBalance_AndTheCastlePrerequisiteReason()
        {
            int nextMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int expectedGold = PlayerEmpireData.GoldCostForGateUpgrade(1, nextMilestone);
            int expectedMaterials = EmpireMaterialsLadder.CostBetween(1, nextMilestone);
            Assert.AreEqual(2_200, expectedMaterials, "Setup: Gate L1->L3's real Materials cost is unchanged by this fix.");

            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = 1; p.gold = 0; p.constructionMaterials = 0; });

            var go = new GameObject("GateClarity_Host1");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Text gateRow = GateRow(presenter);
            Assert.IsNotNull(gateRow);
            StringAssert.Contains($"{expectedGold:N0} Gold (have 0)", gateRow.text, "Real Gold cost and current balance are both shown.");
            StringAssert.Contains($"{expectedMaterials:N0} Materials (have 0)", gateRow.text, "Real Materials cost and current balance are both shown.");
            // Fresh Castle L1 cannot even start the L1->L3 upgrade (needs L5) - that must be the stated
            // reason, matching the exact order EmpireConstructionRules.TryStart itself checks it in.
            StringAssert.Contains("Requires Castle Lv 5 (have Lv 1)", gateRow.text);
        }

        [Test]
        public void GateRow_ShowsInsufficientGoldReason_OnceCastlePrerequisiteIsMet()
        {
            int nextMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int requiredCastle = PlayerEmpireData.MinimumCastleForGateLevel(nextMilestone);
            int expectedMaterials = EmpireMaterialsLadder.CostBetween(1, nextMilestone);

            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = requiredCastle; p.gold = 0; p.constructionMaterials = expectedMaterials; });

            var go = new GameObject("GateClarity_Host2");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Text gateRow = GateRow(presenter);
            StringAssert.DoesNotContain("Requires Castle Lv", gateRow.text, "The Castle prerequisite is already met.");
            StringAssert.Contains("Locked: need", gateRow.text);
            StringAssert.Contains("more Gold", gateRow.text);
        }

        [Test]
        public void GateRow_ShowsInsufficientMaterialsReason_OnceCastleAndGoldAreMet()
        {
            int nextMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int requiredCastle = PlayerEmpireData.MinimumCastleForGateLevel(nextMilestone);
            int expectedGold = PlayerEmpireData.GoldCostForGateUpgrade(1, nextMilestone);

            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = requiredCastle; p.gold = expectedGold; p.constructionMaterials = 0; });

            var go = new GameObject("GateClarity_Host3");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Text gateRow = GateRow(presenter);
            StringAssert.DoesNotContain("Requires Castle Lv", gateRow.text);
            StringAssert.DoesNotContain("more Gold", gateRow.text);
            StringAssert.Contains("Locked: need", gateRow.text);
            StringAssert.Contains("more Materials", gateRow.text);
        }

        [Test]
        public void GateRow_ShowsNoUnavailableReason_AndNoTimer_WhenTheUpgradeIsAffordableAndIdle()
        {
            int nextMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int requiredCastle = PlayerEmpireData.MinimumCastleForGateLevel(nextMilestone);
            int expectedGold = PlayerEmpireData.GoldCostForGateUpgrade(1, nextMilestone);
            int expectedMaterials = EmpireMaterialsLadder.CostBetween(1, nextMilestone);

            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = requiredCastle; p.gold = expectedGold; p.constructionMaterials = expectedMaterials; });

            var go = new GameObject("GateClarity_Host4");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Text gateRow = GateRow(presenter);
            StringAssert.DoesNotContain("Locked:", gateRow.text, "A fully affordable, idle upgrade states no blocking reason.");
            StringAssert.DoesNotContain("left", gateRow.text, "No timer until a project is actually queued.");
        }

        [Test]
        public void GateRow_ShowsTheRealBuildTimer_OnceGateIsQueued()
        {
            int nextMilestone = PlayerEmpireData.NextPaidGateMilestone(1);
            int requiredCastle = PlayerEmpireData.MinimumCastleForGateLevel(nextMilestone);
            int expectedGold = PlayerEmpireData.GoldCostForGateUpgrade(1, nextMilestone);
            int expectedMaterials = EmpireMaterialsLadder.CostBetween(1, nextMilestone);

            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = requiredCastle; p.gold = expectedGold + 10; p.constructionMaterials = expectedMaterials + 10; });

            var go = new GameObject("GateClarity_Host5");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Button upgradeGate = presenter.CanvasObjectForTests.transform
                .Find("EmpireConstructionRoot/GateRow/UpgradeGateButton")?.GetComponent<Button>();
            Assert.IsNotNull(upgradeGate);
            Assert.IsTrue(upgradeGate.interactable);
            upgradeGate.onClick.Invoke();
            presenter.RefreshPanelForTests();

            Assert.AreEqual(EmpireConstructionStatus.Building, SaveSystem.CurrentProfile.empireConstruction.status,
                "Setup: the real timed construction queue started - costs and duration are unchanged.");
            Text gateRow = GateRow(presenter);
            StringAssert.Contains("▶ QUEUE ·", gateRow.text);
            StringAssert.Contains("left", gateRow.text, "The real build timer is stated on the row itself.");
        }

        [Test]
        public void ClassicMap_ShowsBothConstructionSlots_NotSlotZeroOnly()
        {
            SaveProfile(p => { p.gateLevel = 1; p.castleLevel = 5; p.barracksLevel = 1; p.gold = 1_000_000; p.constructionMaterials = 1_000_000; });

            var go = new GameObject("GateClarity_HostSlots");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null);

            Transform root = presenter.CanvasObjectForTests.transform.Find("EmpireConstructionRoot");
            root.Find("GateRow/UpgradeGateButton").GetComponent<Button>().onClick.Invoke();
            root.Find("BarracksRow/UpgradeBarracksButton").GetComponent<Button>().onClick.Invoke();
            presenter.RefreshPanelForTests();

            Assert.AreEqual(2, EmpireConstructionSlots.ActiveCount(EmpireConstructionSlots.OfProfile(SaveSystem.CurrentProfile)), "Setup: both free slots are running");
            string status = presenter.QueueStatusTextForTests;
            StringAssert.Contains("Gate", status); StringAssert.Contains("Barracks", status);
            StringAssert.Contains("▶ QUEUE ·", GateRow(presenter).text);
            StringAssert.Contains("▶ QUEUE ·", root.Find("BarracksRow/RowSummary").GetComponent<Text>().text);
            Assert.IsFalse(root.Find("CastleRow/UpgradeCastleButton").GetComponent<Button>().interactable, "both slots busy: no third project");
        }

        // ---------------------------------------------------------------- Stage 1-1 stays battle-ready

        [Test]
        public void FreshProfile_Stage1_1_LaunchesToBattle_NeedingNoGateOrMaterials()
        {
            CardDatabase database = SpawnDatabase();

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(StarterDeck),
                activeDeckCardIds = new List<string>(StarterDeck),
            };
            Assert.AreEqual(1, profile.gateLevel, "Setup: a genuinely fresh profile's Gate level.");
            Assert.AreEqual(0, profile.constructionMaterials, "Setup: a genuinely fresh profile owns no Materials.");
            Assert.AreEqual(1, profile.unlockedStageIds.Count, "Setup: only Stage 1-1 is unlocked by default.");
            Assert.AreEqual("1-1", profile.unlockedStageIds[0]);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var bootstrapGo = new GameObject("GateClarity_Bootstrap");
            _spawned.Add(bootstrapGo);
            GameBootstrap bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
            bootstrap.Initialize();

            var homeGo = new GameObject("GateClarity_Home");
            _spawned.Add(homeGo);
            var home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(bootstrap.Battle);
            home.BindGameBootstrapForTests(bootstrap);

            home.OpenStoryCampaignForTests();
            CampaignMapPresenter campaign = home.GetComponent<CampaignMapPresenter>();
            Assert.IsNotNull(campaign);
            Assert.IsFalse(CampaignMapPresenter.IsStageBlockedByGateForTests(CampaignMapPresenter.GetStageForTests("1-1")),
                "Stage 1-1 (Chapter 1) is never Gate-blocked for the default Gate level.");

            campaign.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("1-1"));
            Assert.IsTrue(campaign.ClickLaunchButtonForTests());
            Assert.IsTrue(bootstrap.BattleCanvasVisibleForTests,
                "Stage 1-1 must remain playable from a fresh profile with the starter deck, needing no Gate upgrade or Construction Materials.");
        }

        // ---------------------------------------------------------------- Materials income

        [Test]
        public void EarlyChapter1StageClears_GrantConstructionMaterials_TowardTheRealGateCost()
        {
            var profile = new PlayerProfile { unlockedStageIds = new List<string> { "1-1" } };
            int before = profile.constructionMaterials;
            Assert.AreEqual(0, before);

            int total = 0;
            foreach (string stageId in new[] { "1-1", "1-2", "1-3", "1-4" })
            {
                CampaignStageData stage = CampaignMapPresenter.GetStageForTests(stageId);
                Assert.Greater(stage.materialsReward, 0, $"{stageId} must grant a real, positive Materials reward.");
                total += stage.materialsReward;
                HomePagePresenter.ApplyFirstClearRewards(profile, stage);
            }

            Assert.AreEqual(before + total, profile.constructionMaterials,
                "Materials accumulate exactly by the sum of each early stage's own reward - no bonus, no shortcut.");
            Assert.Greater(profile.constructionMaterials, 0, "A legitimate acquisition path now exists.");

            // The reconciliation this table exists for: a fresh player who only ever clears 1-1..1-4 (no
            // other Materials source) must have already earned at least the real Gate L1->L3 cost.
            int realGateMaterialsCost = EmpireMaterialsLadder.CostBetween(1, PlayerEmpireData.NextPaidGateMilestone(1));
            Assert.GreaterOrEqual(profile.constructionMaterials, realGateMaterialsCost,
                $"Chapter 1's first four stages alone must reach the real Gate L1->L3 Materials cost ({realGateMaterialsCost:N0}) - " +
                $"the progression gap is not closed otherwise.");

            // ApplyFirstClearRewards is the real, unconditional reward-mutation sequence
            // (HandleMatchCompleted's own claimedStageRewardIds.Contains(...) check is the dedup
            // authority that decides whether to call it again at all - proven directly here, the same
            // guard every other reward field already relies on).
            Assert.IsTrue(profile.claimedStageRewardIds.Contains("1-1"));
        }

        [Test]
        public void FullChapter1_PaysTheWholePathToChapter2_CastleL5_ThenGateL3()
        {
            // Gate L3 needs Castle L5, so the honest Chapter-1-only path is four Castle steps + the Gate step.
            int castleMaterials = EmpireMaterialsLadder.CostBetween(1, PlayerEmpireData.MinimumCastleForGateLevel(3));
            int gateMaterials = EmpireMaterialsLadder.CostBetween(1, PlayerEmpireData.NextPaidGateMilestone(1));
            int castleGold = 0;
            for (int level = 1; level < PlayerEmpireData.MinimumCastleForGateLevel(3); level++)
                castleGold += PlayerEmpireData.GoldCostForCastleUpgrade(level);
            int gateGold = PlayerEmpireData.GoldCostForGateUpgrade(1, PlayerEmpireData.NextPaidGateMilestone(1));

            var profile = new PlayerProfile();
            int startGold = profile.gold;
            for (int n = 1; n <= 12; n++)
                HomePagePresenter.ApplyFirstClearRewards(profile, CampaignMapPresenter.GetStageForTests("1-" + n));

            Assert.GreaterOrEqual(profile.constructionMaterials, castleMaterials + gateMaterials,
                "Clearing Chapter 1 must earn the Materials for Castle L5 AND Gate L3, or Chapter 2 is unreachable.");
            Assert.GreaterOrEqual(profile.gold, castleGold + gateGold,
                "Clearing Chapter 1 must also earn the Gold for that path (starting Gold " + startGold + " included).");
        }

        [Test]
        public void GateL1ToL3Cost_And_CastlePrerequisite_AreUnchangedByThisFix()
        {
            // Locks the exact real numbers this whole dispatch is required to preserve.
            Assert.AreEqual(2_200, EmpireMaterialsLadder.CostBetween(1, 3));
            Assert.AreEqual(1_900, PlayerEmpireData.GoldCostForGateUpgrade(1, 3));
            Assert.AreEqual(5, PlayerEmpireData.MinimumCastleForGateLevel(3));
        }
    }
}
