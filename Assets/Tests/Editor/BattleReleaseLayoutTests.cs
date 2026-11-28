using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// BATTLE RELEASE LAYOUT PASS - structural/geometry regression coverage for the new
    /// BattlePresentationRoot consolidation. Reuses the same real (post-layout) world-bounds
    /// technique TutorialHandDockGeometryTests already proved out (force a bottom-up
    /// LayoutRebuilder pass against a real 1920x1080 canvas size, then compare
    /// RectTransform.GetWorldCorners() bounds) rather than inventing a second one - this file
    /// only extends that coverage to the whole-screen six-region contract instead of just the
    /// hand dock.
    /// </summary>
    // CR-405: NamedRegions_*, Battle_NeverDrawsArtOnTopOfAnInteractiveControl and SpellList_* asserted the V3 named regions (ActivityRail, the six-row SpellList); Battle V4 (CR-298..CR-343) replaced them and its relationships are asserted in BattleArenaRelationshipTests.
    public class BattleReleaseLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsLayout_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();

            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
            {
                Directory.Delete(_scratchSaveDir, recursive: true);
            }
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
            {
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate))
                        _spawned.Add(candidate);
                }
            }

            // Same two EditMode-only corrections TutorialHandDockGeometryTests already
            // established as necessary (Canvas.scaleFactor needs a real Screen size that does
            // not exist in headless EditMode, and a single root-level rebuild does not resolve
            // every nested LayoutGroup/ContentSizeFitter) - see that file's own comment for why.
            GameObject canvasGo = GameObject.Find("Canvas");
            if (canvasGo != null)
            {
                RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
                canvasRect.sizeDelta = new Vector2(1920f, 1080f);
                foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                             .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            }

            return bootstrap;
        }

        /// <summary>Axis-aligned world-space bounds of a RectTransform, via its own four world
        /// corners - resolution/anchor-independent (same helper as TutorialHandDockGeometryTests).</summary>
        private static Rect WorldBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float xMin = corners.Min(c => c.x);
            float xMax = corners.Max(c => c.x);
            float yMin = corners.Min(c => c.y);
            float yMax = corners.Max(c => c.y);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        private static Rect BattleWorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float xMin = c[0].x, xMax = c[0].x, yMin = c[0].y, yMax = c[0].y;
            for (int i = 1; i < 4; i++)
            {
                if (c[i].x < xMin) xMin = c[i].x;
                if (c[i].x > xMax) xMax = c[i].x;
                if (c[i].y < yMin) yMin = c[i].y;
                if (c[i].y > yMax) yMax = c[i].y;
            }

            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        [Test]
        public void SingleBattlePresentationRoot_OwnsEveryNamedRegion()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_RootOwnershipBootstrap");

            RectTransform root = bootstrap.BattlePresentationRootForTests;
            Assert.IsNotNull(root, "Setup: expected a single BattlePresentationRoot to exist.");

            GameObject canvasGo = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasGo);
            Assert.AreEqual(1, canvasGo.transform.childCount,
                "Canvas must have exactly one direct child - the BattlePresentationRoot. " +
                "No panel (header, board, rail, hand dock, action well, backdrop, or any modal) may sit outside it.");
            Assert.AreSame(root.gameObject, canvasGo.transform.GetChild(0).gameObject);

            foreach (string regionName in new[]
                     {
                         "TopHud", "ActivityRail", "SpellRail", "HandAndPlacementPanel", "PrimaryActionPanel",
                     })
            {
                Transform region = root.Find(regionName);
                Assert.IsNotNull(region, $"Expected named region '{regionName}' to exist as a descendant of BattlePresentationRoot.");
            }

            foreach (Lane lane in System.Enum.GetValues(typeof(Lane)))
            {
                RectTransform playerLane = bootstrap.PlayerLaneButtonRectForTests(lane);
                RectTransform enemyLane = bootstrap.EnemyLaneButtonRectForTests(lane);
                Assert.IsNotNull(playerLane, $"Expected a Player {lane} lane button to exist.");
                Assert.IsNotNull(enemyLane, $"Expected an Enemy {lane} lane button to exist.");
                Assert.IsTrue(playerLane.IsChildOf(root), $"Player {lane} lane button must be inside BattlePresentationRoot.");
                Assert.IsTrue(enemyLane.IsChildOf(root), $"Enemy {lane} lane button must be inside BattlePresentationRoot.");
            }
        }

        [Test]
        public void BackdropImages_NeverBlockRaycasts()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_BackdropRaycastBootstrap");

            // Scoped to this test's own BattlePresentationRoot, not a global GameObject.Find -
            // 18+ other presenters (Shop, DeckBuilder, Mail, etc.) also name a child "Background",
            // and a leftover from an earlier test in the same run could resolve first, making this
            // assertion order-dependent instead of deterministic (real repro, 2026-08-26: passed
            // clean alone/in small groups all night, failed only inside the full 1762-test suite).
            RectTransform root = bootstrap.BattlePresentationRootForTests;
            Transform backgroundTransform = root.Find("Background");
            Assert.IsNotNull(backgroundTransform, "Setup: expected the arena backdrop GameObject to exist.");
            GameObject background = backgroundTransform.gameObject;
            Image backgroundImage = background.GetComponent<Image>();
            Assert.IsNotNull(backgroundImage);
            Assert.IsFalse(backgroundImage.raycastTarget,
                "The full-screen arena backdrop must never intercept a tap meant for a real control drawn above it.");

            // Non-campaign Initialize must draw the owner-approved battle-launch backdrop — a null
            // sprite is the flat-colour silent failure SharedChromeSpriteIntegrityTests exists for.
            Assert.IsNotNull(backgroundImage.sprite,
                "Battle Background Image.sprite is null — flat colour fallback, not the launch art.");
            // CR-129: stale since cd4661c3 (2026-10-11), which bound the approved Battle kit: the kit's clean backdrop is the first choice and the launch backdrop is the fallback when the kit art is missing.
            Sprite kit = Resources.Load<Sprite>("UI/BattleKit/Battle_Backdrop_Clean_1920x1080");
            Sprite expected = kit != null ? kit : Resources.Load<Sprite>(GameBootstrap.BattleLaunchBackdropResourcePath);
            Assert.IsNotNull(expected,
                "Neither the Battle kit backdrop nor the launch backdrop failed to Resources.Load — import/path broken.");
            Assert.AreSame(expected, backgroundImage.sprite,
                "Normal battle must render the approved Battle kit backdrop (the one Battle backdrop), not a silent substitute.");

            // The dim wash (only built when the real backdrop sprite loads) is a sibling Image
            // under the same root with no sprite of its own - same requirement, if present.
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.gameObject == background || image.sprite != null) continue;
                if (image.gameObject.GetComponent<Button>() != null) continue;
                if (image.transform.parent != root) continue; // only the root's own direct children (backdrop/dim), not every plain-color Image screen-wide
                if (image.gameObject.GetComponent<HoldTip>() != null || image.gameObject.GetComponent<ScrollRect>() != null || image.gameObject.name.StartsWith("HandScroll") || image.gameObject.name == "HandViewport") continue;      // hold targets and the hand viewport are the interactive scroll surfaces      // CR-298: PlayerHpHold / EnemyHpHold are the invisible hold-to-show-HP targets: interactive by design, not decoration

                Assert.IsFalse(image.raycastTarget,
                    $"Decorative root-level Image '{image.gameObject.name}' must not block raycasts.");
            }
        }

        [Test]
        public void AutoFormationAndStartBattle_RemainReachableAndReadable_WithinTheActionWell()
        {
            CardDatabase database = SpawnDatabase();
            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;

            List<string> deckIds = database.AllCards
                .Select(c => c.Id)
                .Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster")
                .Take(deckSize)
                .ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a full-size deck.");

            PlayerProfile profile = new PlayerProfile();
            profile.cardCollection = new List<string>(deckIds);
            profile.ApplyDataToEmpire();
            profile.activeDeckCardIds = new List<string>(deckIds);
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the production save path must persist the confirmed deck.");
            SaveSystem.ResetCurrentProfileForTests();

            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_ActionWellBootstrap");

            Assert.IsTrue(bootstrap.RecommendedLineupButtonActiveForTests, "Auto Formation must be reachable for a valid saved deck.");
            Assert.IsTrue(bootstrap.PrimaryActionButtonActiveForTests, "Start Battle must be reachable for a valid saved deck.");

            Transform actionWell = bootstrap.BattlePresentationRootForTests.Find("PrimaryActionPanel");
            Assert.IsNotNull(actionWell, "Setup: expected the action well region to exist.");
            Rect actionWellBounds = WorldBounds((RectTransform)actionWell);

            bootstrap.AutoFormationForTests();

            Assert.IsTrue(bootstrap.PrimaryActionButtonInteractableForTests, "Start Battle must be enabled (readable and usable) once Auto Formation has run.");
            Assert.AreEqual("CONFIRM", bootstrap.PrimaryActionLabelForTests);

            // "Reachable and readable" as real geometry: the same rebuild pass, re-run after
            // Auto Formation changed the board state, confirms the action well's own bounds are
            // unchanged (a fixed region, not something that shifts as the board fills) and still
            // a real, positive-area, on-screen rect - not collapsed or clipped to zero.
            GameObject canvasGo = GameObject.Find("Canvas");
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            Rect actionWellBoundsAfter = WorldBounds((RectTransform)actionWell);
            Assert.Greater(actionWellBoundsAfter.width, 0f);
            Assert.Greater(actionWellBoundsAfter.height, 0f);
            const float tolerance = 0.5f; // fixed-anchor region; allow only sub-pixel float noise between rebuild passes
            Assert.AreEqual(actionWellBounds.x, actionWellBoundsAfter.x, tolerance);
            Assert.AreEqual(actionWellBounds.y, actionWellBoundsAfter.y, tolerance);
            Assert.AreEqual(actionWellBounds.width, actionWellBoundsAfter.width, tolerance);
            Assert.AreEqual(actionWellBounds.height, actionWellBoundsAfter.height, tolerance,
                "The action well's own region bounds must stay fixed regardless of board/formation state.");
        }

        /// <summary>CR-BATTLE-PRESENTATION-VISUAL-PASS-002 follow-up, 2026-09-17 - the right edge
        /// of every right-anchored region (TopHud, ActivityRail, SpellRail, PrimaryActionPanel)
        /// used to sit only 28.8px from the real screen edge at 1920x1080, short of the 48px
        /// horizontal safe-area standard this project's newer approved packages use
        /// (Battle_State_Acceptance_GUI_Handoff.md, Beta_Presenter_Acceptance_GUI_CR_Handoff.md:
        /// "48 px left/right"). Proves the real, post-layout right margin of each region against
        /// the real canvas width rather than a hardcoded anchor fraction, so this stays meaningful
        /// if CanvasWidth or the region's own definition ever changes.</summary>
        [Test]
        public void RightAnchoredRegions_KeepAtLeastTheFortyEightPixelSafeAreaMargin()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_SafeAreaRightMarginBootstrap");
            RectTransform root = bootstrap.BattlePresentationRootForTests;

            GameObject canvasGo = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasGo, "Setup: expected the Battle canvas to exist after Initialize.");
            Rect canvasBounds = WorldBounds(canvasGo.GetComponent<RectTransform>());

            const float requiredMarginPx = 48f;
            foreach (string regionName in new[] { "TopHud", "ActivityRail", "SpellRail", "PrimaryActionPanel" })
            {
                Transform region = root.Find(regionName);
                Assert.IsNotNull(region, $"Setup: expected named region '{regionName}' to exist.");
                Rect bounds = WorldBounds((RectTransform)region);
                float rightMargin = canvasBounds.xMax - bounds.xMax;
                Assert.GreaterOrEqual(rightMargin, requiredMarginPx - 0.5f,
                    $"'{regionName}' has only {rightMargin:F1}px between its right edge and the screen's " +
                    $"real right edge - must be at least the {requiredMarginPx}px horizontal safe-area margin.");
            }
        }

        /// <summary>CC9 dispatch, 2026-09-17 - the vertical counterpart to the right-margin fix
        /// above: TopHud's top edge used to sit only 5.4px from the real screen top at 1920x1080,
        /// short of the 32px vertical safe-area standard. Proves the real, post-layout top margin
        /// at authored 1920x1080 (not a hardcoded anchor fraction) and, separately, that TopHud
        /// still never overlaps the board region it sits directly above - the real risk this fix's
        /// own interior compression (not a pure translation - see TopHudMin/Max's own comment)
        /// had to avoid.</summary>
        [Test]
        public void TopHud_KeepsAtLeastTheThirtyTwoPixelTopSafeAreaMargin_AndNeverOverlapsTheBoard()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_SafeAreaTopMarginBootstrap");
            RectTransform root = bootstrap.BattlePresentationRootForTests;

            GameObject canvasGo = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasGo, "Setup: expected the Battle canvas to exist after Initialize.");
            Rect canvasBounds = WorldBounds(canvasGo.GetComponent<RectTransform>());

            Transform topHud = root.Find("TopHud");
            Assert.IsNotNull(topHud, "Setup: expected TopHud to exist.");
            Rect topHudBounds = WorldBounds((RectTransform)topHud);

            const float requiredMarginPx = 32f;
            float topMargin = canvasBounds.yMax - topHudBounds.yMax;
            Assert.GreaterOrEqual(topMargin, requiredMarginPx - 0.5f,
                $"TopHud has only {topMargin:F1}px between its top edge and the screen's real top " +
                $"edge - must be at least the {requiredMarginPx}px vertical safe-area margin.");

            foreach (Lane lane in System.Enum.GetValues(typeof(Lane)))
            {
                Rect enemyLaneBounds = WorldBounds(bootstrap.EnemyLaneButtonRectForTests(lane));
                Assert.IsFalse(topHudBounds.Overlaps(enemyLaneBounds),
                    $"TopHud must never overlap the Enemy {lane} lane, even after shrinking to meet the top safe-area margin.");
            }
        }

        /// <summary>Same top-margin requirement as above, checked at the worst real device
        /// profile GameBootstrap's own match=0.5 canvas produces (see
        /// SpellList_EveryRowPlusSpacing_FitsItsOwnRealHeight_UnderPhoneCompression's own comment
        /// for the exact 2400x1080 -> ~2147x966 derivation) - "remains readable under compressed
        /// landscape layouts" is only proven by checking compression, not assumed from the
        /// authored-size result alone.</summary>
        [Test]
        public void TopHud_KeepsTheTopSafeAreaMargin_UnderPhoneCompression()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Layout_SafeAreaTopMarginPhoneBootstrap");

            GameObject canvasGo = GameObject.Find("Canvas");
            Assert.IsNotNull(canvasGo, "Setup: expected the Battle canvas to exist after Initialize.");
            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(2147f, 966f);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);

            Rect canvasBounds = WorldBounds(canvasRect);
            RectTransform root = bootstrap.BattlePresentationRootForTests;
            Transform topHud = root.Find("TopHud");
            Assert.IsNotNull(topHud, "Setup: expected TopHud to exist.");
            Rect topHudBounds = WorldBounds((RectTransform)topHud);

            const float requiredMarginPx = 32f;
            float topMargin = canvasBounds.yMax - topHudBounds.yMax;
            Assert.GreaterOrEqual(topMargin, requiredMarginPx - 0.5f,
                $"Under phone compression, TopHud has only {topMargin:F1}px between its top edge and " +
                $"the screen's real top edge - must still be at least the {requiredMarginPx}px margin.");
        }

        /// <summary>Regression for the SpellList row-overflow fix (CR, 2026-08-27): asserts the
        /// RELATIONSHIP (every spell row, plus the spacing between them, fits inside SpellList's
        /// own real height) rather than any magic number, per the project rule against hardcoding
        /// a value that can legitimately change (a longer spell name, a font-size tuning pass, a
        /// fifth spell) and start failing for a reason unrelated to the real regression this
        /// guards - rows spilling outside their own container, which in this exact region means
        /// the player's only combat-time input becoming unreadable or untappable.
        ///
        /// Checked at the worst real device profile GameBootstrap's own match=0.5 canvas produces
        /// (a 2400x1080 phone, which the reworded CanvasOverflowAuditTests reports compresses this
        /// canvas's design-space height to ~966 of its authored 1080 - an 11% loss, the case that
        /// first exposed this bug), not just at authored 1920x1080 - a fix that only holds at
        /// authored size is not a fix, since compression is exactly where this class of bug hides.</summary>
        private CardDatabase SpawnDatabase()
        {
            var go = new GameObject("Layout_CardDatabase");
            _spawned.Add(go);
            CardDatabase database = go.AddComponent<CardDatabase>();
            database.Initialize();
            database = CardDatabase.Instance; // real fix: Initialize() may have destroyed this local instance if a duplicate was already live (see CardDatabase.Initialize's own comment) - always resolve to the survivor.
            return database;
        }
    }
}
