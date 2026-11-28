using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-356: the Victory result with a first-clear reward row and the LEVEL UP popup (level 31) left open, as in the owner's review.</summary>
    public partial class MockProofCapture
    {
        [Test]
        public void CaptureHomeCity()      // CR-370: Home with the plot markers and walkers on the road graph after 8 s of scene time
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            MyriadOfDragons.UI.ChatLineCache.Put("Guild", new[] { "Ana: rally at the gate", "Bo: scouts are out", "Cy: thanks all!" });      // CR-377: sample lines so the ticker is visible in the capture
            var empire = Host("MockHomeCity").AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            int walkers = empire.LivingSceneForTests != null ? empire.LivingSceneForTests.TickWalkersForTests(8f) : -1;
            UnityEngine.Debug.Log("[CR-370] walkers shown: " + walkers);
            if (empire.LivingSceneForTests != null) UnityEngine.Debug.Log("[CR-374] tags: " + empire.LivingSceneForTests.DebugTagsForTests());
            if (empire.LivingSceneForTests != null)      // CR-377: a ready bubble and a construction timer over two buildings
            {
                empire.LivingSceneForTests.ApplyBubbleForTests("Castle", new MyriadOfDragons.UI.EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.ReadyToCollect });
                empire.LivingSceneForTests.ApplyBubbleForTests("Barracks", new MyriadOfDragons.UI.EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.Construction, TimerText = "02:14" });
            }
            Capture("home_city", empire.CanvasObjectForTests);
            Assert.GreaterOrEqual(walkers, 10, "the walkers are on screen (real walk-sheet frames)");
        }

        [Test]
        public void CaptureCampaignStagePopup()      // CR-374: the flat Campaign map with the stage popup open, at 1920x1080
        {
            var campaign = Host("MockCampaignPopup").AddComponent<MyriadOfDragons.UI.CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => MyriadOfDragons.UI.CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            campaign.OpenStagePopupForTests("1-1");
            Capture("campaign_popup", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureHomeHexActions()      // CR-370: the three hexagon actions over a tapped building
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var empire = Host("MockHomeHex").AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            if (empire.LivingSceneForTests != null) empire.LivingSceneForTests.ShowHexActionsForTests(MyriadOfDragons.Empire.EmpireBuildingKind.Castle);
            Capture("home_hex", empire.CanvasObjectForTests);
        }

        [Test]
        public void CaptureBattleAutoFormation()      // CR-364: the placing screen before any card is placed: AUTO FORMATION beside undo / confirm
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            b.ForceStageBoardForTests = true; b.ForceEnemyRevealForTests = true;
            b.RefreshAllForTests(); b.ApplyStageBackdropForTests("3-14");
            Capture("battle_autoformation", GameObject.Find("Canvas"));
            Assert.IsTrue(b.RecommendedLineupButtonActiveForTests, "AUTO FORMATION is offered before any placement");
            b.AutoFormationForTests();
            Capture("battle_autoformation_after", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureVictory()
        {
            var b = SpawnBattle(10, 10);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("victory_result", GameObject.Find("Canvas"));
            LevelProgress.ShowLevelUp(GameObject.Find("ResultOverlay").transform, 31, null);
            Capture("victory_levelup", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }
    }
}
