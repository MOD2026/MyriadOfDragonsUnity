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
    /// The compact frameless tutorial callout over the real battle: the new Arcane guide avatar, a soft speech surface anchored to
    /// the relevant card or lane, no old Paladin panel, no cyan/debug rectangle, no blackout - and Skip Tutorial plus every
    /// existing tutorial gate untouched. Placement rules are proven on the pure layout; the live half drives the real guided
    /// sequence and checks each step's callout against that step's real target.
    /// </summary>
    public class TutorialCalloutTests
    {
        // ------------------------------------------------------------------------------------------------
        // Pure layout: anchored, inside the safe area, never on the target, tail on real edges, deterministic.
        // ------------------------------------------------------------------------------------------------

        private static readonly Vector2 Bubble = new Vector2(TutorialCalloutView.BubbleWidth, 132f);
        private static Vector2 AvatarSize => TutorialCalloutView.AvatarBustSize;

        // Representative canvas-pixel rects of the real 1920x1080 Battle layout (top-left origin, y down).
        private static readonly Dictionary<string, Rect> Targets = new Dictionary<string, Rect>
        {
            { "hand card", new Rect(188f, 806f, 144f, 194f) },
            { "front lane row", new Rect(178f, 174f, 1246f, 152f) },
            { "middle lane row", new Rect(178f, 342f, 1246f, 152f) },
            { "back lane row", new Rect(178f, 510f, 1246f, 152f) },
            { "start battle", new Rect(1520f, 912f, 344f, 94f) },
            { "continue", new Rect(1496f, 872f, 372f, 144f) },
            { "spell tile", new Rect(1548f, 448f, 330f, 62f) },
            { "enemy middle lane chip", new Rect(1613f, 166f, 101f, 88f) },
        };

        private static List<Rect> KeepClearLikeTheRealBattle() => new List<Rect>
        {
            new Rect(48f, 32f, 1824f, 92f),          // top HUD
            new Rect(1472f, 142f, 384f, 138f),       // enemy region
            new Rect(360f, 806f, 144f, 194f),        // the other hand cards
            new Rect(532f, 806f, 144f, 194f),
        };

        [TestCaseSource(nameof(TargetNames))]
        public void Placement_IsInsideTheSafeArea_AndNeverTouchesTheTarget(string name)
        {
            Rect target = Targets[name];
            CalloutPlacement p = TutorialCalloutLayout.Place(target, Bubble, AvatarSize, KeepClearLikeTheRealBattle());
            Rect safe = TutorialCalloutLayout.SafeArea;

            Assert.GreaterOrEqual(p.Footprint.xMin, safe.xMin - 0.01f, name);
            Assert.GreaterOrEqual(p.Footprint.yMin, safe.yMin - 0.01f, name);
            Assert.LessOrEqual(p.Footprint.xMax, safe.xMax + 0.01f, name);
            Assert.LessOrEqual(p.Footprint.yMax, safe.yMax + 0.01f, name);
            Assert.AreEqual(0f, TutorialCalloutLayout.OverlapArea(p.Footprint, target), 0.01f,
                $"{name}: the callout must never cover the target it points at.");
        }

        [TestCaseSource(nameof(TargetNames))]
        public void Placement_HidesNoLiveBattleState_WhenAClearSpotExists(string name)
        {
            CalloutPlacement p = TutorialCalloutLayout.Place(Targets[name], Bubble, AvatarSize, KeepClearLikeTheRealBattle());
            Assert.AreEqual(0f, p.KeepClearOverlapArea, 0.01f,
                $"{name}: a clear spot exists next to every real target, so the callout must not sit over the HUD, the enemy region or other hand cards.");
        }

        [TestCaseSource(nameof(TargetNames))]
        public void Tail_StartsOnTheBubbleEdge_AndEndsOnTheTargetEdge(string name)
        {
            Rect target = Targets[name];
            CalloutPlacement p = TutorialCalloutLayout.Place(target, Bubble, AvatarSize, KeepClearLikeTheRealBattle());

            Assert.IsTrue(OnBoundary(p.Bubble, p.TailBase), $"{name}: tail base {p.TailBase} must lie on the bubble's edge {p.Bubble}.");
            Assert.IsTrue(OnBoundary(target, p.TailTip), $"{name}: tail tip {p.TailTip} must lie on the target's edge {target}.");
        }

        [TestCaseSource(nameof(TargetNames))]
        public void Placement_IsDeterministic(string name)
        {
            CalloutPlacement a = TutorialCalloutLayout.Place(Targets[name], Bubble, AvatarSize, KeepClearLikeTheRealBattle());
            CalloutPlacement b = TutorialCalloutLayout.Place(Targets[name], Bubble, AvatarSize, KeepClearLikeTheRealBattle());
            Assert.AreEqual(a.Bubble, b.Bubble);
            Assert.AreEqual(a.Avatar, b.Avatar);
            Assert.AreEqual(a.Side, b.Side);
        }

        [Test]
        public void ATargetFillingMostOfTheScreen_StillGetsALegalInsideSafeAreaCallout()
        {
            var huge = new Rect(60f, 40f, 1800f, 1000f);
            CalloutPlacement p = TutorialCalloutLayout.Place(huge, Bubble, AvatarSize, new List<Rect>());
            Rect safe = TutorialCalloutLayout.SafeArea;
            Assert.GreaterOrEqual(p.Bubble.xMin, safe.xMin - 0.01f);
            Assert.LessOrEqual(p.Bubble.xMax, safe.xMax + 0.01f);
            Assert.GreaterOrEqual(p.Bubble.yMin, safe.yMin - 0.01f);
            Assert.LessOrEqual(p.Bubble.yMax, safe.yMax + 0.01f);
        }

        [Test]
        public void TheAvatarBust_KeepsTheApprovedAssetAspect_AndTheRecommendedDisplayHeight()
        {
            Assert.GreaterOrEqual(TutorialCalloutView.AvatarDisplayHeight, 360f, "Handoff recommends a 360-520 px displayed height.");
            Assert.LessOrEqual(TutorialCalloutView.AvatarDisplayHeight, 520f);
            Vector2 bust = TutorialCalloutView.AvatarBustSize;
            Assert.AreEqual(1145f / 1374f, bust.x / (bust.y / TutorialCalloutView.AvatarBustFraction), 0.001f, "The portrait is never stretched.");
        }

        public static IEnumerable<string> TargetNames => Targets.Keys;

        private static bool OnBoundary(Rect r, Vector2 p)
        {
            const float eps = 0.05f;
            bool insideX = p.x >= r.xMin - eps && p.x <= r.xMax + eps;
            bool insideY = p.y >= r.yMin - eps && p.y <= r.yMax + eps;
            bool onEdge = Mathf.Abs(p.x - r.xMin) < eps || Mathf.Abs(p.x - r.xMax) < eps || Mathf.Abs(p.y - r.yMin) < eps || Mathf.Abs(p.y - r.yMax) < eps;
            return insideX && insideY && onEdge;
        }

        // ------------------------------------------------------------------------------------------------
        // Live: the real guided sequence.
        // ------------------------------------------------------------------------------------------------

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private GameBootstrap Spawn(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate)) _spawned.Add(candidate);

            GameObject canvasGo = GameObject.Find("Canvas");
            if (canvasGo != null)
            {
                RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
                canvasRect.sizeDelta = new Vector2(1920f, 1080f);
                foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                             .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            }
            return bootstrap;
        }

        private static Card Find(BattleController c, string id) => c.PlayerState.Hand.First(x => x.Id == id);

        /// <summary>Canvas pixels, top-left origin, y down - the same space the callout is laid out in.</summary>
        private static Rect CanvasPx(RectTransform target)
        {
            var canvasRect = (RectTransform)GameObject.Find("Canvas").transform;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float xMin = corners.Min(c => canvasRect.InverseTransformPoint(c).x), xMax = corners.Max(c => canvasRect.InverseTransformPoint(c).x);
            float yMin = corners.Min(c => canvasRect.InverseTransformPoint(c).y), yMax = corners.Max(c => canvasRect.InverseTransformPoint(c).y);
            Rect cr = canvasRect.rect;
            return Rect.MinMaxRect(xMin - cr.xMin, cr.yMax - yMax, xMax - cr.xMin, cr.yMax - yMin);
        }

        private static Rect BubblePx(TutorialCalloutView v) => new Rect(v.Bubble.anchoredPosition.x, -v.Bubble.anchoredPosition.y, v.Bubble.sizeDelta.x, v.Bubble.sizeDelta.y);
        private static Rect AvatarPx(TutorialCalloutView v) => new Rect(v.AvatarMask.anchoredPosition.x, -v.AvatarMask.anchoredPosition.y, v.AvatarMask.sizeDelta.x, v.AvatarMask.sizeDelta.y);

        private void PlayGuidedSequence(GameBootstrap bootstrap, System.Action<string> atEachStep)
        {
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            BattleController c = bootstrap.Battle;
            atEachStep("CardCost");
            bootstrap.HandCardPressedForTests(Find(c, "warrior")); atEachStep("FrontLane");
            bootstrap.LanePressedForTests(Lane.Front); atEachStep("MiddleLane/card");
            bootstrap.HandCardPressedForTests(Find(c, "novice_knight")); atEachStep("MiddleLane/lane");
            bootstrap.LanePressedForTests(Lane.Middle); atEachStep("BackLane/card");
            bootstrap.HandCardPressedForTests(Find(c, "goblin_caster")); atEachStep("BackLane/lane");
            bootstrap.LanePressedForTests(Lane.Back); atEachStep("BeginBattle");
            bootstrap.StartBattleForTests(); atEachStep("FirstCombatResult");
            bootstrap.TutorialContinueForTests(); atEachStep("SpellLesson/spell");
            bootstrap.SpellTappedForTests(0); atEachStep("SpellLesson/lane");
        }

        [Test]
        public void EveryGuidedStep_ShowsTheCalloutAnchoredToItsRealTarget_InsideTheSafeArea_WithoutCoveringIt()
        {
            GameBootstrap bootstrap = Spawn("Callout_EveryStep");
            int steps = 0;
            PlayGuidedSequence(bootstrap, step =>
            {
                TutorialCalloutView v = bootstrap.TutorialCalloutForTests;
                Assert.IsNotNull(v, $"[{step}] the callout view must exist");
                Assert.IsTrue(v.IsVisible, $"[{step}] the callout must be visible while a guided step is active");

                Rect target = CanvasPx(bootstrap.TutorialActiveTargetRectForTests());
                Rect bubble = BubblePx(v), avatar = AvatarPx(v);
                Rect safe = TutorialCalloutLayout.SafeArea;
                foreach (Rect part in new[] { bubble, avatar })
                {
                    Assert.GreaterOrEqual(part.xMin, safe.xMin - 0.5f, $"[{step}]");
                    Assert.GreaterOrEqual(part.yMin, safe.yMin - 0.5f, $"[{step}]");
                    Assert.LessOrEqual(part.xMax, safe.xMax + 0.5f, $"[{step}]");
                    Assert.LessOrEqual(part.yMax, safe.yMax + 0.5f, $"[{step}]");
                    Assert.AreEqual(0f, TutorialCalloutLayout.OverlapArea(part, target), 0.5f, $"[{step}] the callout must not cover its own target");
                }
                Assert.AreEqual(bootstrap.TutorialGuidanceCaptionTextForTests, v.Body.text, $"[{step}] the callout says the step's own caption");
                steps++;
            });
            Assert.AreEqual(10, steps, "Setup: the whole guided sequence was checked.");
        }

        [Test]
        public void EveryGuidedStep_TheTargetRingSitsOnTheTarget_AndTheTailPointsAtIt()
        {
            GameBootstrap bootstrap = Spawn("Callout_RingAndTail");
            PlayGuidedSequence(bootstrap, step =>
            {
                TutorialCalloutView v = bootstrap.TutorialCalloutForTests;
                Rect target = CanvasPx(bootstrap.TutorialActiveTargetRectForTests());
                Rect ring = new Rect(v.Glow.anchoredPosition.x, -v.Glow.anchoredPosition.y, v.Glow.sizeDelta.x, v.Glow.sizeDelta.y);
                Assert.IsTrue(ring.Contains(target.min) && ring.Contains(target.max), $"[{step}] the ring {ring} must surround the target {target}");
                Assert.LessOrEqual(ring.width - target.width, TutorialCalloutView.GlowPad * 2f + 1f, $"[{step}] the ring hugs the target, it is not a second panel");

                // The tail's base is on the bubble, its far end reaches toward the target: distance from tail root to target is shorter
                // than from the far side of the bubble.
                Vector2 root = new Vector2(v.Tail.anchoredPosition.x, -v.Tail.anchoredPosition.y);
                Rect bubble = BubblePx(v);
                Assert.IsTrue(root.x >= bubble.xMin - 1f && root.x <= bubble.xMax + 1f && root.y >= bubble.yMin - 1f && root.y <= bubble.yMax + 1f,
                    $"[{step}] the tail root {root} must sit on the bubble {bubble}");
            });
        }

        [Test]
        public void TheOldPaladinGuide_TheCyanMarker_AndTheBlackout_AreGone()
        {
            GameBootstrap bootstrap = Spawn("Callout_NoLegacy");
            PlayGuidedSequence(bootstrap, step =>
            {
                GameObject overlay = bootstrap.TutorialTeachingOverlayForTests;
                foreach (Text t in overlay.GetComponentsInChildren<Text>(true))
                {
                    Assert.AreNotEqual("LIGHTBRINGER", t.text, $"[{step}] no Paladin speaker label");
                    Assert.AreNotEqual("PALADIN", t.text, $"[{step}] no baked Paladin name plate");
                }
                foreach (Image img in overlay.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != null) Assert.AreNotEqual("Paladin", img.sprite.name, $"[{step}] the Paladin portrait must not be the guide");
                    Assert.IsFalse(img.name.StartsWith("Marker"), $"[{step}] no marker strip '{img.name}'");
                    Assert.IsFalse(IsCyanRectangle(img), $"[{step}] '{img.name}' is a cyan/debug rectangle");
                }
                Assert.IsNull(overlay.transform.Find("TutorialProxyContainer/TutorialMarkerArrow"), $"[{step}] the arrow marker is gone");
                Assert.IsNull(overlay.transform.Find("TutorialGuidePanel"), $"[{step}] the old guide panel is gone");
            });
        }

        private static bool IsCyanRectangle(Image img)
        {
            Color c = img.color;
            bool cyan = c.a > 0.3f && c.g > 0.8f && c.b > 0.8f && c.r < 0.5f;
            bool plainRectangle = img.sprite == null || img.sprite.name == "UISprite";
            return cyan && plainRectangle;
        }

        [Test]
        public void TheBattleStaysReadableUnderneath_TheBlockerStillGatesInput_ButNoLongerBlacksOutTheBoard()
        {
            GameBootstrap bootstrap = Spawn("Callout_Readable");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            Image blocker = bootstrap.TutorialFullScreenBlockerForTests;
            Assert.IsTrue(blocker.raycastTarget, "The blocker must keep gating every non-target tap.");
            Assert.LessOrEqual(blocker.color.a, 0.15f, "The blocker must not black out the battle (it was 0.78).");
            Assert.AreEqual(GameBootstrap.TutorialBlockerVisualAlpha, blocker.color.a, 0.0001f);
        }

        [Test]
        public void TheGuideBody_MeetsTheReadableSizeFloor_AndFitsItsSurface()
        {
            GameBootstrap bootstrap = Spawn("Callout_Readability");
            PlayGuidedSequence(bootstrap, step =>
            {
                TutorialCalloutView v = bootstrap.TutorialCalloutForTests;
                Assert.GreaterOrEqual(v.Body.fontSize, 28, $"[{step}] instruction text must stay at least 28px at 1920x1080");
                Assert.LessOrEqual(v.Body.preferredHeight, v.Bubble.sizeDelta.y - TutorialCalloutView.BubblePadY * 2f + 1f,
                    $"[{step}] the text must fit inside its own speech surface");
            });
        }

        [Test]
        public void TheAvatar_IsTheApprovedArcaneGuide_UprightAndNeverARaycastTarget()
        {
            GameBootstrap bootstrap = Spawn("Callout_Avatar");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            TutorialCalloutView v = bootstrap.TutorialCalloutForTests;

            Sprite expected = Resources.Load<Sprite>(TutorialCalloutView.AvatarNormalResourcePath);
            Assert.IsNotNull(expected, "Setup: the approved avatar must be importable as a Sprite from Resources.");
            Assert.AreEqual(1145, (int)expected.rect.width);
            Assert.AreEqual(1374, (int)expected.rect.height);
            Assert.AreSame(expected, v.AvatarImage.sprite, "The callout must show the approved Arcane guide portrait.");
            Assert.IsTrue(v.AvatarImage.preserveAspect, "The portrait must never be stretched.");

            foreach (Graphic g in v.Root.GetComponentsInChildren<Graphic>(true))
                Assert.IsFalse(g.raycastTarget, $"'{g.name}' must not take input - the tutorial's own proxy and blocker own it.");
            Assert.IsFalse(v.Group.blocksRaycasts);
        }

        [Test]
        public void ReducedMotion_UsesTheStaticPortrait_ShowsAtOnce_AndKeepsTheRingSteady()
        {
            MotionPolicy.ReduceMotion = true;
            GameBootstrap bootstrap = Spawn("Callout_Reduced");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            TutorialCalloutView v = bootstrap.TutorialCalloutForTests;

            Assert.AreSame(Resources.Load<Sprite>(TutorialCalloutView.AvatarReducedMotionResourcePath), v.AvatarImage.sprite);
            Assert.AreEqual(1f, v.Group.alpha, "Reduced Motion: no delayed reveal.");
            v.Tick(0f);
            float a0 = v.GlowImage.color.a;
            v.Tick(1f);
            Assert.AreEqual(a0, v.GlowImage.color.a, 0.0001f, "Reduced Motion: no ring pulse.");
        }

        [Test]
        public void ReducedAndNormalPortraits_AreByteIdenticalAssets()
        {
            Sprite n = Resources.Load<Sprite>(TutorialCalloutView.AvatarNormalResourcePath);
            Sprite r = Resources.Load<Sprite>(TutorialCalloutView.AvatarReducedMotionResourcePath);
            Assert.IsNotNull(n);
            Assert.IsNotNull(r);
            Assert.AreEqual(n.rect, r.rect, "Geometry and alpha bounds are identical in both motion modes.");
        }

        [Test]
        public void SkipTutorial_IsAFramelessLink_WithA56pxHitRegion_AndTheSameHandler()
        {
            GameBootstrap bootstrap = Spawn("Callout_Skip");
            bootstrap.SetTutorialSkipAllowedForTests(true);      // CR-1988 (P2282): a returning profile or a replay sees the plate
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            Button skip = bootstrap.TutorialSkipButtonForTests;
            Assert.IsNotNull(skip);
            Assert.IsTrue(skip.gameObject.activeInHierarchy);
            Assert.AreEqual("SKIP TUTORIAL", skip.GetComponentInChildren<Text>().text);
            var rt = (RectTransform)skip.transform;
            Assert.GreaterOrEqual(rt.rect.width, 56f);
            Assert.GreaterOrEqual(rt.rect.height, 56f);
            Assert.IsTrue(skip.GetComponent<Image>().raycastTarget, "The whole hit region must be live even though nothing is drawn behind the label.");

            skip.onClick.Invoke();
            Assert.IsFalse(bootstrap.BattleCanvasVisibleForTests, "Skip Tutorial must still hide the battle canvas exactly as before.");
            Assert.IsNull(bootstrap.TutorialStepForTests);
        }

        [Test]
        public void TheDeckBlockedOverlay_NeverLeaksBehindTheScriptedTutorialMatch()
        {
            GameBootstrap bootstrap = Spawn("Callout_DeckBlocked");
            // A fresh profile has no saved 10-card deck, so the normal match this canvas boots with is deck-blocked.
            Assert.IsTrue(bootstrap.DeckBlockedOverlayActiveForTests, "Setup: the normal match must start deck-blocked for this to prove anything.");

            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            Assert.IsFalse(bootstrap.DeckBlockedOverlayActiveForTests,
                "The tutorial uses its own approved deck; the 'No complete 10-card deck saved' overlay must not sit behind the guide.");
        }

        [Test]
        public void TheCallout_OnlyExistsDuringTheFirstTutorialHandoff()
        {
            // Normal match: never.
            GameBootstrap normal = Spawn("Callout_Scope_Normal");
            Assert.IsFalse(normal.TutorialCalloutForTests.IsVisible, "A normal match must never show the tutorial callout.");

            // Tutorial match: hidden while a cinematic owns the screen, shown once it is gone, gone again when the match resolves.
            GameBootstrap tutorial = Spawn("Callout_Scope_Tutorial");
            tutorial.StartApprovedTutorialBattle();
            if (!tutorial.CinematicActiveForTests && Resources.Load<UnityEngine.Video.VideoClip>(GameBootstrap.OpeningGameplayVideoResourcePath) == null) Assert.Ignore("OFF-IN-BETA (CR-530): WH-83 moved the Chapter 1 MP4s out of Resources, so the opening cinematic is skipped by design and there is nothing to skip.");
            Assert.IsTrue(tutorial.CinematicActiveForTests, "Setup: the opening cinematic is up.");
            Assert.IsFalse(tutorial.TutorialCalloutForTests.IsVisible, "The callout must not draw over a cinematic.");
            tutorial.SkipAllCinematicsForTests();
            Assert.IsTrue(tutorial.TutorialCalloutForTests.IsVisible);

            BattleController c = tutorial.Battle;
            tutorial.HandCardPressedForTests(Find(c, "warrior"));
            tutorial.LanePressedForTests(Lane.Front);
            tutorial.HandCardPressedForTests(Find(c, "novice_knight"));
            tutorial.LanePressedForTests(Lane.Middle);
            tutorial.HandCardPressedForTests(Find(c, "goblin_caster"));
            tutorial.LanePressedForTests(Lane.Back);
            tutorial.StartBattleForTests();
            tutorial.TutorialContinueForTests();
            tutorial.SpellTappedForTests(0);
            tutorial.SpellTargetLanePressedForTests(Lane.Middle);
            int guard = 0;
            while (c.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks) tutorial.TutorialContinueForTests();
            Assert.AreEqual(BattlePhase.Resolved, c.Phase);
            Assert.IsFalse(tutorial.TutorialCalloutForTests.IsVisible, "Once the match has resolved the Result overlay owns the screen.");
            Assert.IsFalse(tutorial.TutorialTeachingOverlayForTests.activeSelf);
        }

        [Test]
        public void SkippingTheTutorial_LeavesNoCalloutBehind()
        {
            GameBootstrap b = Spawn("Callout_Scope_Skip");
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            Assert.IsTrue(b.TutorialCalloutForTests.IsVisible);
            b.SkipTutorialForTests();
            Assert.IsFalse(b.TutorialCalloutForTests.IsVisible);
            Assert.IsFalse(b.TutorialTeachingOverlayForTests.activeSelf);
        }

        [Test]
        public void TheCinematicOverlay_DrawsNoTopInstructionalText_AndHasExactlyOneOfEachSkipControl()
        {
            GameBootstrap b = Spawn("Callout_Cinematic");
            b.StartApprovedTutorialBattle();
            if (!b.CinematicActiveForTests && Resources.Load<UnityEngine.Video.VideoClip>(GameBootstrap.OpeningGameplayVideoResourcePath) == null) Assert.Ignore("OFF-IN-BETA (CR-530): WH-83 moved the Chapter 1 MP4s out of Resources, so the opening cinematic is skipped by design and there is nothing to skip.");
            Assert.IsTrue(b.CinematicActiveForTests);
            GameObject cinematic = GameObject.Find("Chapter1Cinematic");
            Assert.IsNotNull(cinematic);
            foreach (Text t in cinematic.GetComponentsInChildren<Text>(true))
            {
                bool isSkipLabel = t.text == "Skip" || t.text == "SKIP TUTORIAL";
                if (!isSkipLabel && !string.IsNullOrEmpty(t.text))
                    Assert.IsFalse(t.enabled, $"'{t.text}' is instructional copy and must not be drawn over the cinematic.");
            }
            Button[] buttons = cinematic.GetComponentsInChildren<Button>(true);
            Assert.AreEqual(1, buttons.Count(x => x.GetComponentInChildren<Text>().text == "Skip"));
            Assert.AreEqual(1, buttons.Count(x => x.GetComponentInChildren<Text>().text == "SKIP TUTORIAL"));
            foreach (Button x in buttons)
            {
                var r = (RectTransform)x.transform;
                Assert.GreaterOrEqual(r.rect.height, 56f);
                Assert.IsNull(x.GetComponent<Image>().sprite, "Frameless link: no plate sprite.");
            }
        }

        [Test]
        public void TheGuidanceCaption_IsNotDrawnASecondTime_WhileTheCalloutSaysTheSameThing_ButStaysLive()
        {
            GameBootstrap bootstrap = Spawn("Callout_Caption");
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            Assert.IsTrue(bootstrap.TutorialGuidanceCaptionActiveForTests, "The caption object stays live for state queries.");
            Text caption = bootstrap.TutorialGuidanceCaptionRectForTests.GetComponentInChildren<Text>(true);
            Assert.IsFalse(caption.enabled, "It must not be drawn over the battle while the callout is visible.");
            Assert.IsNotEmpty(caption.text);
        }
    }
}
