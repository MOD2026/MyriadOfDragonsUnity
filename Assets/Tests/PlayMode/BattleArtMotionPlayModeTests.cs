using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// REAL PlayMode proof of the Battle presentation layers that EditMode can only reach through seams:
    /// (1) the live backdrop / overlay state in a Battle entered from Home (the approved launch backdrop stays
    /// the visible one, the Runtime_GapFill Foundation backdrop stays fallback-only, the state overlay follows the
    /// match, Reduced Motion selects the static siblings, every layer is non-raycast and correctly stacked);
    /// (2) the camera / rail emphasis beats and the per-clash attack / recoil motion actually RUN as real
    /// coroutines - emphasis rises above rest size and settles back to exactly 1 - only on scenery layers and the
    /// clipped rail stage, never on a control, and not at all under Reduced Motion.
    /// Presentation only: the tests read match state and never write it.
    /// </summary>
    public class BattleArtMotionPlayModeTests
    {
        private string _scratchSaveDir;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDBattleArtMotionPlayMode_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            BattleEntryPlayModeTests.DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && System.IO.Directory.Exists(_scratchSaveDir))
                System.IO.Directory.Delete(_scratchSaveDir, recursive: true);
            // Later PlayMode tests rely on the session bootstrap the loader made once; restore it.
            typeof(GameBootstrapLoader).GetMethod("Bootstrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.Invoke(null, null);
        }

        /// <summary>Boots like production, taps Continue, and enters Battle from Home's own To Battle route.</summary>
        private IEnumerator EnterBattleFromHome(System.Action<GameBootstrap> ready, bool reduceMotion = false)
        {
            BattleEntryPlayModeTests.SaveProfile(reduceMotion);
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            BattleEntryPlayModeTests.RealClick(GameObject.Find("Btn_Continue"), "the Continue button");
            yield return BattleEntryPlayModeTests.WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 60, "Home to be built");
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            yield return null;

            home.OnToBattleClickedForTests();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            yield return BattleEntryPlayModeTests.WaitUntil(() => bootstrap.BattleCanvasVisibleForTests, 60, "Battle to become visible");
            yield return null;
            yield return null;
            ready(bootstrap);
        }

        private static float ScaleOf(Transform t) => t != null ? t.localScale.x : 1f;

        // ---------- backdrop + overlays, live ----------

        [UnityTest]
        public IEnumerator LiveBattle_ApprovedBackdropStaysVisible_FoundationIsFallbackOnly_OverlayFollowsTheMatch_AndReducedMotionSelectsStatic()
        {
            MotionPolicy.ReduceMotion = false;
            GameBootstrap bootstrap = null;
            yield return EnterBattleFromHome(b => bootstrap = b);

            Transform root = bootstrap.BattlePresentationRootForTests;
            Image approved = root.Find("Background").GetComponent<Image>();
            Assert.IsNotNull(approved.sprite, "The approved arena / launch backdrop must be loaded.");
            Assert.AreEqual("Battle_Backdrop_Clean_1920x1080", approved.sprite.name,
                "A normal (non-campaign) Battle keeps the owner-approved quiet-centre launch backdrop as the visible backdrop.");

            Image foundation = bootstrap.FoundationBackdropForTests;
            Assert.IsFalse(bootstrap.FoundationFallbackActiveForTests, "The approved backdrop loaded, so the Foundation must not be the active fallback.");
            Assert.IsFalse(foundation.enabled, "Foundation is fallback-only: it must not draw while the approved backdrop is present.");
            Assert.IsNull(foundation.sprite);

            // The state overlay tracks the real match: an empty Formation first, then Placement.
            Assert.AreEqual(BattleAtmosphere.Formation, bootstrap.CurrentAtmosphereForTests);
            Image overlay = bootstrap.StateAtmosphereForTests;
            Assert.IsTrue(overlay.enabled, "The Formation overlay must be shown.");
            Assert.AreEqual("Battle_Formation_Atmosphere_Overlay", overlay.sprite.texture.name);

            bootstrap.AutoFormationForTests();
            yield return null;
            Assert.AreEqual(BattleAtmosphere.Placement, bootstrap.CurrentAtmosphereForTests, "Cards placed -> the Placement overlay.");
            Assert.AreEqual("Battle_Placement_Atmosphere_Overlay", overlay.sprite.texture.name);

            // Reduced Motion swaps the overlay to its static sibling immediately, same state.
            MotionPolicy.ReduceMotion = true;
            bootstrap.RefreshBattleArtForTests();
            Assert.AreEqual(BattleAtmosphere.Placement, bootstrap.CurrentAtmosphereForTests, "Same semantic state under Reduced Motion.");
            Assert.AreEqual("Battle_Placement_Atmosphere_Overlay_ReducedMotion_Static", overlay.sprite.texture.name);
            MotionPolicy.ReduceMotion = false;
            bootstrap.RefreshBattleArtForTests();
            Assert.AreEqual("Battle_Placement_Atmosphere_Overlay", overlay.sprite.texture.name, "And back to the normal overlay.");

            // Non-raycast, and stacked correctly in the live hierarchy.
            Assert.IsFalse(foundation.raycastTarget);
            Assert.IsFalse(overlay.raycastTarget);
            Assert.IsFalse(approved.raycastTarget);
            Assert.AreEqual(0, foundation.transform.GetSiblingIndex(), "Foundation is the bottom layer.");
            Assert.Less(foundation.transform.GetSiblingIndex(), root.Find("Background").GetSiblingIndex());
            Assert.Greater(overlay.transform.GetSiblingIndex(), root.Find("Background").GetSiblingIndex());
            foreach (string panel in new[] { "TopHud", "ActivityRail", "SpellRail", "PrimaryActionPanel" })
                Assert.Less(overlay.transform.GetSiblingIndex(), root.Find(panel).GetSiblingIndex(), $"The overlay sits below {panel}.");
        }

        // ---------- real emphasis / clash motion ----------

        private IEnumerator RunStartAndFirstClash(bool reduceMotion, System.Action<Dictionary<string, float>, float, float> result)
        {
            GameBootstrap bootstrap = null;
            // Reduced Motion comes from the SAVED player setting, applied by Home exactly as in a real session.
            yield return EnterBattleFromHome(b => bootstrap = b, reduceMotion);
            Assert.AreEqual(reduceMotion, MotionPolicy.ReduceMotion, "Setup: Home must have applied the saved Reduce Motion setting.");

            bootstrap.AutoFormationForTests();
            yield return null;

            Transform rail = bootstrap.RailStageForTests;
            Transform background = bootstrap.BattlePresentationRootForTests.Find("Background");
            Transform atmosphere = bootstrap.StateAtmosphereForTests.transform;
            Transform topHud = bootstrap.BattlePresentationRootForTests.Find("TopHud");
            Transform spellRail = bootstrap.BattlePresentationRootForTests.Find("SpellRail");
            Transform primary = bootstrap.BattlePresentationRootForTests.Find("PrimaryActionPanel");
            var lanes = new List<Transform>();
            foreach (Lane lane in System.Enum.GetValues(typeof(Lane)))
            {
                lanes.Add(bootstrap.PlayerLaneSlotForTests(lane));
                lanes.Add(bootstrap.EnemyLaneSlotForTests(lane));
            }

            Button start = bootstrap.CanvasRaycasterForTests.GetComponentsInChildren<Button>(false)
                .First(b => b.GetComponentInChildren<Text>() != null && b.GetComponentInChildren<Text>().text == bootstrap.PrimaryActionLabelForTests);
            BattleEntryPlayModeTests.RealClick(start.gameObject, "the Start Battle button");

            var peak = new Dictionary<string, float>
            {
                ["rail"] = 1f, ["background"] = 1f, ["atmosphere"] = 1f, ["lanes"] = 1f, ["controls"] = 1f,
            };
            int startTick = bootstrap.Battle.TickCount;
            float end = Time.realtimeSinceStartup + 3.2f; // through the first resolved tick (2.2 s) and its clash motion
            while (Time.realtimeSinceStartup < end && bootstrap.Battle.Phase == BattlePhase.Combat)
            {
                peak["rail"] = Mathf.Max(peak["rail"], ScaleOf(rail));
                peak["background"] = Mathf.Max(peak["background"], ScaleOf(background));
                peak["atmosphere"] = Mathf.Max(peak["atmosphere"], ScaleOf(atmosphere));
                foreach (Transform lane in lanes) peak["lanes"] = Mathf.Max(peak["lanes"], ScaleOf(lane));
                // Controls and panels must never be scaled by camera / rail emphasis.
                foreach (Transform control in new[] { topHud, spellRail, primary })
                    peak["controls"] = Mathf.Max(peak["controls"], Mathf.Abs(ScaleOf(control) - 1f) + 1f);
                yield return null;
            }

            // Let every beat finish, then read the resting sizes.
            yield return new WaitForSecondsRealtime(0.8f);
            float restingEmphasis = Mathf.Max(Mathf.Abs(ScaleOf(rail) - 1f), Mathf.Abs(ScaleOf(background) - 1f), Mathf.Abs(ScaleOf(atmosphere) - 1f));
            float restingLanes = lanes.Max(l => Mathf.Abs(ScaleOf(l) - 1f));
            Assert.Greater(bootstrap.Battle.TickCount, startTick, "Setup: at least one real combat tick resolved.");
            result(peak, restingEmphasis, restingLanes);
        }

        [UnityTest]
        public IEnumerator FullMotion_StartEmphasisAndClashMotion_RunAsRealCoroutines_ThenSettleToExactlyRest()
        {
            Dictionary<string, float> peak = null; float restingEmphasis = -1f, restingLanes = -1f;
            yield return RunStartAndFirstClash(false, (p, e, l) => { peak = p; restingEmphasis = e; restingLanes = l; });

            Assert.Greater(peak["rail"], 1.005f, "Start Battle's rail emphasis must really animate the clipped stage.");
            Assert.LessOrEqual(peak["rail"], 1.045f, "Emphasis is a nudge (<= 4%).");
            Assert.Greater(peak["background"], 1.005f, "The camera punch must really animate the scenery.");
            Assert.LessOrEqual(peak["background"], 1.04f);
            Assert.Greater(peak["atmosphere"], 1.005f, "The state overlay is scenery and punches with the backdrop.");
            Assert.Greater(peak["lanes"], 1.005f, "The first clash must show attack / recoil motion on at least one lane.");
            Assert.AreEqual(1f, peak["controls"], 0.0001f, "No HUD panel, spell row or action control may ever be scaled.");

            Assert.AreEqual(0f, restingEmphasis, 0.0001f, "Every emphasis beat must settle back to exactly rest size.");
            Assert.AreEqual(0f, restingLanes, 0.0001f, "Every lane must settle back to exactly rest size.");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_PlaysNoEmphasisAndNoClashMotion_ButTheSameStateAdvances()
        {
            Dictionary<string, float> peak = null; float restingEmphasis = -1f, restingLanes = -1f;
            yield return RunStartAndFirstClash(true, (p, e, l) => { peak = p; restingEmphasis = e; restingLanes = l; });

            Assert.AreEqual(1f, peak["rail"], 0.0001f, "Reduced Motion: no rail emphasis.");
            Assert.AreEqual(1f, peak["background"], 0.0001f, "Reduced Motion: no camera punch.");
            Assert.AreEqual(1f, peak["atmosphere"], 0.0001f);
            Assert.AreEqual(1f, peak["lanes"], 0.0001f, "Reduced Motion: no attack / recoil scaling.");
            Assert.AreEqual(0f, restingEmphasis, 0.0001f);
            Assert.AreEqual(0f, restingLanes, 0.0001f);
        }
    }
}
